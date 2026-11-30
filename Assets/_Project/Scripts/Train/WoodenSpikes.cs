using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.AI;
using TrainSimulator.Network;

namespace TrainSimulator.Train
{
    public class WoodenSpikes : MonoBehaviour
    {
        [SerializeField] private float hp = 120f;
        [SerializeField] private float damagePerTick = 25f;
        [SerializeField] private float radius = 1.65f;
        [SerializeField] private float cooldown = 0.85f;

        private float timer = 0f;

        /// <summary>Id given by the host in a co-op session (0 when placed offline).</summary>
        public int NetId { get; set; }

        public void Initialize(float maxHp, float dmg)
        {
            hp = maxHp;
            damagePerTick = dmg;
        }

        private void Update()
        {
            // On clients the spikes are only a visual: the host deals the damage and removes them.
            if (NetSession.IsReplica) return;

            if (timer > 0f)
            {
                timer -= Time.deltaTime;
                return;
            }

            Collider[] hits = Physics.OverlapSphere(transform.position, radius, ~0, QueryTriggerInteraction.Collide);
            bool triggered = false;
            foreach (var c in hits)
            {
                EnemyAI enemy = c.GetComponent<EnemyAI>() ?? c.GetComponentInParent<EnemyAI>();
                if (enemy != null && !enemy.IsDead)
                {
                    Vector3 pushDir = (enemy.transform.position - transform.position);
                    pushDir.y = 0f;
                    enemy.TakeDamage(damagePerTick, pushDir.normalized * 1.2f, NetSession.NoClient);
                    triggered = true;
                }
            }

            if (triggered)
            {
                timer = cooldown;
                hp -= 15f;
                if (SoundManager.Instance != null) SoundManager.Instance.PlayChopWood();
                if (hp <= 0f)
                {
                    if (NetSession.IsServer && NetSession.Ready)
                    {
                        NetSession.Shared.BroadcastSpikesRemoved(NetId);
                    }
                    Destroy(gameObject);
                }
            }
        }

        public static GameObject SpawnSpikes(Vector3 groundPos, Quaternion rot, Material woodMat, float maxHp, float dmg)
        {
            GameObject root = new GameObject("WoodenSpikes");
            root.transform.position = groundPos;
            root.transform.rotation = rot;

            // Base beam
            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            beam.transform.localScale = new Vector3(1.8f, 0.18f, 0.28f);
            if (woodMat != null) beam.GetComponent<Renderer>().sharedMaterial = woodMat;

            // 5 sharpened angled stakes
            for (int i = -2; i <= 2; i++)
            {
                GameObject stake = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stake.transform.SetParent(root.transform, false);
                stake.transform.localPosition = new Vector3(i * 0.36f, 0.45f, 0.15f);
                stake.transform.localRotation = Quaternion.Euler(32f, 0f, (i % 2 == 0 ? 8f : -8f));
                stake.transform.localScale = new Vector3(0.11f, 0.55f, 0.11f);
                if (woodMat != null) stake.GetComponent<Renderer>().sharedMaterial = woodMat;
                Destroy(stake.GetComponent<Collider>());
            }

            WoodenSpikes ws = root.AddComponent<WoodenSpikes>();
            ws.Initialize(maxHp, dmg);
            return root;
        }
    }
}
