using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using TrainSimulator.World;

namespace TrainSimulator.Core
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [SerializeField] private GameBalanceConfig balanceConfig;
        public GameBalanceConfig BalanceConfig => balanceConfig;

        public bool IsUIOpen { get; private set; }
        public bool IsGameOver { get; private set; }
        public int UnlockedTechTier { get; private set; } = 1;
        public int ZombiesKilled { get; private set; } = 0;
        public int ResourcesHarvested { get; private set; } = 0;
        public bool IsInSafeOutpost { get; set; } = false;

        public void Initialize(GameBalanceConfig config)
        {
            balanceConfig = config;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // A fresh run (first load or restart) starts with every node standing and every chest full.
            ResourceNode.ResetKnownState();
            SupplyChest.ResetKnownState();
        }

        private void Start()
        {
            SetCursorLocked(true);
        }

        private void OnEnable()
        {
            EventBus.OnStationOpened += HandleStationOpened;
            EventBus.OnStationClosed += HandleStationClosed;
            EventBus.OnGameOver += HandleGameOver;
        }

        private void OnDisable()
        {
            EventBus.OnStationOpened -= HandleStationOpened;
            EventBus.OnStationClosed -= HandleStationClosed;
            EventBus.OnGameOver -= HandleGameOver;
        }

        private void Update()
        {
            if (IsGameOver && Input.GetKeyDown(KeyCode.R))
            {
                // Leave the co-op session first so the reloaded scene starts back in the lobby.
                NetworkManager nm = NetworkManager.Singleton;
                if (nm != null && nm.IsListening)
                {
                    nm.Shutdown();
                }
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        private void HandleStationOpened(StationType station)
        {
            IsUIOpen = true;
            SetCursorLocked(false);
        }

        private void HandleStationClosed()
        {
            IsUIOpen = false;
            SetCursorLocked(true);
        }

        private void HandleGameOver(string reason)
        {
            IsGameOver = true;
            IsUIOpen = true;
            SetCursorLocked(false);
        }

        public void UnlockTier(int tier)
        {
            if (tier > UnlockedTechTier)
            {
                UnlockedTechTier = tier;
                EventBus.RaiseNotification($"Unlocked Tech Tier {tier} Blueprints!");
            }
        }

        public void RegisterEnemyKilled()
        {
            ZombiesKilled++;
            EventBus.RaiseEnemyKilled(ZombiesKilled);
        }

        public void RegisterResourceHarvested(int amount)
        {
            ResourcesHarvested += Mathf.Max(0, amount);
        }

        public void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public void SetUIOpen(bool open)
        {
            IsUIOpen = open;
            SetCursorLocked(!open);
        }
    }
}
