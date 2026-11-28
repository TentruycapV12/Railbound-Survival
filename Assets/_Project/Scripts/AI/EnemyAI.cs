using System.Collections.Generic;
using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Player;
using TrainSimulator.Train;

namespace TrainSimulator.AI
{
    public class EnemyAI : MonoBehaviour
    {
        [Header("Stats")]
        [SerializeField] private float maxHP = 80f;
        [SerializeField] private float currentHP = 80f;
        [SerializeField] private float chaseSpeed = 3.5f;
        [SerializeField] private float attackInterval = 1.35f;
        [SerializeField] private float dmgToPlayer = 12f;
        [SerializeField] private float dmgToBarricade = 18f;
        [SerializeField] private float dmgToTrain = 8f;

        private ZombieProceduralAnimator procAnim;
        private Animator animator;
        private bool useAnimatorController;
        private TrainController trainController;
        private BarricadeSlot[] barricades;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashIsMoving = Animator.StringToHash("IsMoving");
        private static readonly int HashAttack = Animator.StringToHash("Attack");
        private static readonly int HashIsDead = Animator.StringToHash("IsDead");

        private float attackTimer = 0f;
        private float groanTimer = 2f;
        private bool isDead = false;
        private ulong lastAttackerClientId = NetSession.NoClient;

        // Puppet (client copy of a host-run enemy) interpolation targets
        private bool hasPuppetTarget = false;
        private Vector3 puppetTargetPos;
        private float puppetTargetYaw;
        private bool puppetMoving;
        private byte puppetAttackSeq;

        /// <summary>Every enemy alive on this machine (host-run ones and client puppets).</summary>
        private static readonly List<EnemyAI> registry = new List<EnemyAI>();
        public static IReadOnlyList<EnemyAI> All => registry;

        public bool IsDead => isDead;
        public float CurrentHP => currentHP;

        /// <summary>Id given by the host in a co-op session (0 = not assigned).</summary>
        public int NetId { get; set; }

        /// <summary>True for a client-side copy that is driven by host snapshots and runs no AI.</summary>
        public bool IsPuppet { get; private set; }

        /// <summary>True while the enemy walked this frame (sent to clients for animation).</summary>
        public bool IsMovingNow { get; private set; }

        /// <summary>Incremented on every attack swing (sent to clients to trigger the animation).</summary>
        public byte AttackSeq { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            registry.Clear();
        }

        public void Initialize(GameBalanceConfig cfg)
        {
            if (cfg != null)
            {
                maxHP = cfg.zombieMaxHP;
                currentHP = maxHP;
                chaseSpeed = cfg.zombieChaseSpeed;
                dmgToPlayer = cfg.zombieDamageToPlayer;
                dmgToBarricade = cfg.zombieDamageToBarricade;
                dmgToTrain = cfg.zombieDamageToTrain;
            }
        }

        /// <summary>Turns this instance into a client puppet of the host enemy with the given id.</summary>
        public void ConfigureAsPuppet(int netId)
        {
            NetId = netId;
            IsPuppet = true;
        }

        private void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            useAnimatorController = animator != null && animator.runtimeAnimatorController != null;
            if (useAnimatorController)
            {
                animator.enabled = true;
                animator.applyRootMotion = false;
            }
            else
            {
                procAnim = GetComponent<ZombieProceduralAnimator>();
                if (procAnim == null) procAnim = gameObject.AddComponent<ZombieProceduralAnimator>();
            }
            currentHP = maxHP;
            registry.Add(this);
        }

        private void OnDestroy()
        {
            registry.Remove(this);
        }

        private void SetMoveAnim(float speed)
        {
            IsMovingNow = speed > 0.05f;
            if (useAnimatorController && animator != null)
            {
                animator.SetFloat(HashSpeed, speed);
                animator.SetBool(HashIsMoving, speed > 0.05f);
            }
            else if (procAnim != null)
            {
                procAnim.MoveSpeed = speed;
            }
        }

        private void TriggerAttackAnim()
        {
            unchecked { AttackSeq++; }
            PlayAttackAnim();
        }

        private void PlayAttackAnim()
        {
            if (useAnimatorController && animator != null)
                animator.SetTrigger(HashAttack);
            else if (procAnim != null)
                procAnim.TriggerAttack();
        }

        private void Start()
        {
            trainController = FindObjectOfType<TrainController>();
            barricades = FindObjectsOfType<BarricadeSlot>();
            groanTimer = Random.Range(1.5f, 6.0f);
        }

        private void Update()
        {
            if (isDead) return;
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

            float dt = Time.deltaTime;

            if (IsPuppet)
            {
                UpdatePuppet(dt);
                return;
            }

            // A host-run enemy left over on a machine that became a client waits to be cleaned up,
            // and nothing attacks while the crew is still in the lobby.
            if (NetSession.IsReplica || NetSession.IsInLobby) return;

            if (attackTimer > 0f) attackTimer -= dt;

            PlayerStats nearestPlayer = PlayerRegistry.FindNearestAlive(transform.position, out float distToPlayer);

            groanTimer -= dt;
            if (groanTimer <= 0f)
            {
                groanTimer = Random.Range(4.5f, 9.0f);
                if (SoundManager.Instance != null && nearestPlayer != null && distToPlayer < 28f)
                {
                    SoundManager.Instance.PlayZombieGroan();
                }
            }

            // Repelled by Safe Outpost
            if (GameManager.Instance != null && GameManager.Instance.IsInSafeOutpost)
            {
                Vector3 away = transform.position - (trainController != null ? trainController.transform.position : Vector3.zero);
                away.y = 0f;
                if (away.sqrMagnitude < 0.1f) away = Vector3.right;
                MoveToward(transform.position + away.normalized * 10f, dt);
                if (away.magnitude > 40f) Destroy(gameObject);
                return;
            }

            // Target selection:
            // 1. The nearest living player, if they are outside the train (ground) or very close (<2.6m)
            if (nearestPlayer != null)
            {
                Vector3 pPos = nearestPlayer.transform.position;
                bool playerOutside = pPos.y < 0.72f;
                if (playerOutside || distToPlayer < 2.6f)
                {
                    if (distToPlayer > 1.85f)
                    {
                        MoveToward(pPos, dt);
                    }
                    else
                    {
                        FaceTarget(pPos);
                        SetMoveAnim(0f);
                        if (attackTimer <= 0f)
                        {
                            attackTimer = attackInterval;
                            TriggerAttackAnim();
                            nearestPlayer.TakeDamage(dmgToPlayer);
                            if (SoundManager.Instance != null) SoundManager.Instance.PlayZombieGroan();
                        }
                    }
                    return;
                }
            }

            // 2. Otherwise target nearest intact BarricadeSlot on the train
            BarricadeSlot nearestBarricade = FindNearestIntactBarricade();
            if (nearestBarricade != null)
            {
                Vector3 bPos = nearestBarricade.transform.position;
                // Stand slightly outside the train wall along X
                float sideX = bPos.x >= 0f ? bPos.x + 1.15f : bPos.x - 1.15f;
                Vector3 standPos = new Vector3(sideX, 0f, bPos.z);
                float dist = Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z), new Vector3(standPos.x, 0f, standPos.z));

                if (dist > 0.9f)
                {
                    MoveToward(standPos, dt);
                }
                else
                {
                    FaceTarget(bPos);
                    SetMoveAnim(0f);
                    if (attackTimer <= 0f)
                    {
                        attackTimer = attackInterval;
                        TriggerAttackAnim();
                        nearestBarricade.TakeDamage(dmgToBarricade);
                    }
                }
                return;
            }

            // 3. No barricades intact -> attack train hull or reach player inside workshop
            if (trainController != null)
            {
                Vector3 hullTarget = trainController.transform.position + new Vector3(transform.position.x >= 0f ? 2.1f : -2.1f, 0f, 1.0f);
                float dist = Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z), new Vector3(hullTarget.x, 0f, hullTarget.z));
                if (dist > 1.3f)
                {
                    MoveToward(hullTarget, dt);
                }
                else
                {
                    FaceTarget(trainController.transform.position);
                    SetMoveAnim(0f);
                    if (attackTimer <= 0f)
                    {
                        attackTimer = attackInterval * 1.25f;
                        TriggerAttackAnim();
                        if (trainController.Stats != null)
                        {
                            trainController.Stats.ApplyDamage(dmgToTrain, "Mutant clawed the train!");
                        }
                    }
                }
            }
        }

        /// <summary>Client side: latest state of this enemy from the host.</summary>
        public void ApplyPuppetState(Vector3 pos, float yaw, float hp, bool moving, byte attackSeq)
        {
            if (!hasPuppetTarget)
            {
                // First sample: appear in place instead of sliding in from the spawn point.
                transform.position = pos;
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                puppetAttackSeq = attackSeq;
                hasPuppetTarget = true;
            }

            puppetTargetPos = pos;
            puppetTargetYaw = yaw;
            puppetMoving = moving;
            currentHP = hp;

            if (attackSeq != puppetAttackSeq)
            {
                puppetAttackSeq = attackSeq;
                PlayAttackAnim();
            }
        }

        private void UpdatePuppet(float dt)
        {
            if (!hasPuppetTarget) return;

            float blend = 1f - Mathf.Exp(-12f * dt);
            transform.position = Vector3.Lerp(transform.position, puppetTargetPos, blend);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, puppetTargetYaw, 0f), blend);
            SetMoveAnim(puppetMoving ? chaseSpeed : 0f);
        }

        private BarricadeSlot FindNearestIntactBarricade()
        {
            if (barricades == null || barricades.Length == 0)
                barricades = FindObjectsOfType<BarricadeSlot>();

            BarricadeSlot best = null;
            float bestDist = float.MaxValue;
            foreach (var b in barricades)
            {
                if (b == null || !b.HasBarricade) continue;
                float d = Vector3.Distance(transform.position, b.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = b;
                }
            }
            return best;
        }

        private void MoveToward(Vector3 target, float dt)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            dir.Normalize();

            Vector3 next = transform.position + dir * (chaseSpeed * dt);
            next.y = SampleGroundHeight(next);
            transform.position = next;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 8f);
            SetMoveAnim(chaseSpeed);
        }

        public static float SampleGroundHeight(Vector3 pos)
        {
            Terrain t = Terrain.activeTerrain;
            if (t != null && t.terrainData != null)
            {
                Vector3 tp = t.transform.position;
                Vector3 ts = t.terrainData.size;
                if (pos.x >= tp.x && pos.x <= tp.x + ts.x && pos.z >= tp.z && pos.z <= tp.z + ts.z)
                    return Mathf.Max(0f, t.SampleHeight(pos) + tp.y);
            }
            return TrainSimulator.World.TrackGenerator.EvaluateValleyHeight(pos.x, pos.z);
        }

        private void FaceTarget(Vector3 target)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(dir.normalized);
        }

        /// <summary>Damage dealt by the player controlled on this machine.</summary>
        public void TakeDamage(float dmg, Vector3 knockImpulse)
        {
            TakeDamage(dmg, knockImpulse, NetSession.LocalClientId);
        }

        /// <summary>
        /// Damage with an explicit attacker (NetSession.NoClient for traps), who receives the drop on a kill.
        /// </summary>
        public void TakeDamage(float dmg, Vector3 knockImpulse, ulong attackerClientId)
        {
            if (isDead) return;

            if (IsPuppet)
            {
                // A client only reports the hit; the host owns the enemy's health.
                if (NetSession.Ready) NetSession.Shared.RequestDamageEnemyServerRpc(NetId, dmg, knockImpulse);
                if (SoundManager.Instance != null) SoundManager.Instance.PlayZombieGroan();
                return;
            }

            lastAttackerClientId = attackerClientId;
            currentHP -= dmg;
            knockImpulse.y = 0f;
            transform.position += knockImpulse * 0.35f;

            if (SoundManager.Instance != null) SoundManager.Instance.PlayZombieGroan();

            if (currentHP <= 0f)
            {
                Die();
            }
        }

        private void Die()
        {
            PlayDeath();

            ResourceType drop = RollDrop();
            if (NetSession.IsServer && NetSession.Ready)
            {
                NetSession.Shared.BroadcastEnemyDied(NetId);
                if (lastAttackerClientId != NetSession.NoClient)
                {
                    NetSession.Shared.GrantResourceTo(lastAttackerClientId, drop, 1);
                }
            }
            else
            {
                Inventory inv = NetSession.LocalInventory != null ? NetSession.LocalInventory : FindObjectOfType<Inventory>();
                if (inv != null) inv.AddResource(drop, 1);
            }
        }

        private static ResourceType RollDrop()
        {
            int roll = Random.Range(0, 3);
            return roll == 0 ? ResourceType.Coal : (roll == 1 ? ResourceType.IronOre : ResourceType.Wood);
        }

        /// <summary>Client side: the host reported this enemy dead.</summary>
        public void DiePuppet()
        {
            if (isDead) return;
            PlayDeath();
        }

        /// <summary>Death animation, colliders off, kill counter, delayed cleanup. Same on every machine.</summary>
        private void PlayDeath()
        {
            isDead = true;
            IsMovingNow = false;
            if (useAnimatorController && animator != null)
            {
                animator.SetFloat(HashSpeed, 0f);
                animator.SetBool(HashIsMoving, false);
                animator.SetBool(HashIsDead, true);
            }
            else if (procAnim != null)
            {
                procAnim.IsDead = true;
            }
            foreach (Collider c in GetComponentsInChildren<Collider>())
                c.enabled = false;

            if (GameManager.Instance != null) GameManager.Instance.RegisterEnemyKilled();

            Destroy(gameObject, 4.5f);
        }
    }
}
