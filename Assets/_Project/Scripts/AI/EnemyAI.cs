using UnityEngine;
using TrainSimulator.Core;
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
        private PlayerStats playerStats;
        private Inventory playerInventory;
        private BarricadeSlot[] barricades;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashIsMoving = Animator.StringToHash("IsMoving");
        private static readonly int HashAttack = Animator.StringToHash("Attack");
        private static readonly int HashIsDead = Animator.StringToHash("IsDead");

        private float attackTimer = 0f;
        private float groanTimer = 2f;
        private bool isDead = false;

        public bool IsDead => isDead;
        public float CurrentHP => currentHP;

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
        }

        private void SetMoveAnim(float speed)
        {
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
            if (useAnimatorController && animator != null)
                animator.SetTrigger(HashAttack);
            else if (procAnim != null)
                procAnim.TriggerAttack();
        }

        private void Start()
        {
            trainController = FindObjectOfType<TrainController>();
            playerStats = FindObjectOfType<PlayerStats>();
            playerInventory = FindObjectOfType<Inventory>();
            barricades = FindObjectsOfType<BarricadeSlot>();
            groanTimer = Random.Range(1.5f, 6.0f);
        }

        private void Update()
        {
            if (isDead) return;
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

            float dt = Time.deltaTime;
            if (attackTimer > 0f) attackTimer -= dt;

            groanTimer -= dt;
            if (groanTimer <= 0f)
            {
                groanTimer = Random.Range(4.5f, 9.0f);
                if (SoundManager.Instance != null && playerStats != null &&
                    Vector3.Distance(transform.position, playerStats.transform.position) < 28f)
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
            // 1. If Player is outside train (ground) or very close (<2.5m)
            if (playerStats != null)
            {
                Vector3 pPos = playerStats.transform.position;
                float distToPlayer = Vector3.Distance(transform.position, pPos);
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
                            playerStats.TakeDamage(dmgToPlayer);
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

        public void TakeDamage(float dmg, Vector3 knockImpulse)
        {
            if (isDead) return;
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
            isDead = true;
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

            if (playerInventory != null)
            {
                int roll = Random.Range(0, 3);
                ResourceType drop = roll == 0 ? ResourceType.Coal : (roll == 1 ? ResourceType.IronOre : ResourceType.Wood);
                playerInventory.AddResource(drop, 1);
            }

            Destroy(gameObject, 4.5f);
        }
    }
}
