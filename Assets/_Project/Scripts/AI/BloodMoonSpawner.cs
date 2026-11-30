using System.Collections.Generic;
using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Train;

namespace TrainSimulator.AI
{
    public class BloodMoonSpawner : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameBalanceConfig config;
        [SerializeField] private TimeManager timeManager;
        [SerializeField] private TrainController trainController;
        [SerializeField] private GameObject zombiePrefab;

        [Header("Wave Settings")]
        [SerializeField] private float spawnInterval = 6.5f;
        [SerializeField] private float spawnMinDist = 18f;
        [SerializeField] private float spawnMaxDist = 30f;

        private readonly List<EnemyAI> activeZombies = new List<EnemyAI>();
        private float spawnTimer = 2f;

        public int ActiveZombieCount
        {
            get
            {
                activeZombies.RemoveAll(z => z == null || z.IsDead);
                return activeZombies.Count;
            }
        }

        public void Initialize(GameBalanceConfig balanceConfig, TimeManager tm, TrainController tc, GameObject zPrefab)
        {
            config = balanceConfig;
            timeManager = tm;
            trainController = tc;
            zombiePrefab = zPrefab;
        }

        private void Start()
        {
            if (timeManager == null) timeManager = FindObjectOfType<TimeManager>();
            if (trainController == null) trainController = FindObjectOfType<TrainController>();
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;
            if (timeManager == null || zombiePrefab == null) return;

            // Waves are run by the authority only; clients show puppets of the host's enemies.
            if (NetSession.IsInLobby || NetSession.IsReplica) return;

            activeZombies.RemoveAll(z => z == null || z.IsDead);

            if (!timeManager.IsNight) return;
            if (GameManager.Instance != null && GameManager.Instance.IsInSafeOutpost) return;

            int baseWave = config != null ? config.baseNightWaveSize : 4;
            int maxConcurrent = baseWave + Mathf.Max(0, timeManager.CurrentDay - 1) * 2;

            if (activeZombies.Count >= maxConcurrent) return;

            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                spawnTimer = spawnInterval;
                Vector3 center = trainController != null ? trainController.transform.position : Vector3.zero;
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(spawnMinDist, spawnMaxDist);
                Vector3 pos = new Vector3(center.x + Mathf.Cos(angle) * dist, 0f, center.z + Mathf.Sin(angle) * dist);
                // Keep zombies outside the tracks X corridor
                if (Mathf.Abs(pos.x) < 4.5f) pos.x = pos.x >= 0f ? 6.5f : -6.5f;
                SpawnZombie(pos);
            }
        }

        /// <summary>Spawns a host-run (or offline) enemy. Does nothing on a client.</summary>
        public EnemyAI SpawnZombie(Vector3 worldPos)
        {
            if (NetSession.IsReplica) return null;

            worldPos.y = EnemyAI.SampleGroundHeight(worldPos);
            EnemyAI ai = CreateZombie(worldPos, Quaternion.identity, "BloodMoon_Zombie");
            if (ai != null) activeZombies.Add(ai);
            return ai;
        }

        /// <summary>Client side: creates the local copy of a host enemy.</summary>
        public EnemyAI SpawnPuppet(int netId, Vector3 worldPos, float yaw)
        {
            EnemyAI ai = CreateZombie(worldPos, Quaternion.Euler(0f, yaw, 0f), $"BloodMoon_Zombie_Puppet_{netId}");
            if (ai != null) ai.ConfigureAsPuppet(netId);
            return ai;
        }

        private EnemyAI CreateZombie(Vector3 worldPos, Quaternion rot, string objectName)
        {
            if (zombiePrefab == null) return null;

            GameObject zGo = Instantiate(zombiePrefab, worldPos, rot);
            zGo.name = objectName;
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0)
            {
                foreach (Transform ch in zGo.GetComponentsInChildren<Transform>(true))
                    ch.gameObject.layer = enemyLayer;
            }

            if (zGo.GetComponent<Collider>() == null)
            {
                CapsuleCollider cc = zGo.AddComponent<CapsuleCollider>();
                cc.center = new Vector3(0f, 0.9f, 0f);
                cc.radius = 0.42f;
                cc.height = 1.8f;
            }

            EnemyAI ai = zGo.GetComponent<EnemyAI>() ?? zGo.AddComponent<EnemyAI>();
            ai.Initialize(config);
            ZombieModelRebuilder.UpgradeZombieInstance(zGo);
            return ai;
        }
    }
}
