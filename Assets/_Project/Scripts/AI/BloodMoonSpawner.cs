using System.Collections.Generic;
using UnityEngine;
using TrainSimulator.Core;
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

        public EnemyAI SpawnZombie(Vector3 worldPos)
        {
            if (zombiePrefab == null) return null;
            worldPos.y = EnemyAI.SampleGroundHeight(worldPos);
            GameObject zGo = Instantiate(zombiePrefab, worldPos, Quaternion.identity);
            zGo.name = "BloodMoon_Zombie";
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
            activeZombies.Add(ai);
            return ai;
        }
    }
}
