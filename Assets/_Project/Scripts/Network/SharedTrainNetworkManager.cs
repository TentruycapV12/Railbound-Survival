using Unity.Netcode;
using UnityEngine;
using TrainSimulator.AI;
using TrainSimulator.Core;
using TrainSimulator.Train;
using TrainSimulator.World;

namespace TrainSimulator.Network
{
    /// <summary>
    /// The one network object that carries the crew's shared world in co-op.
    /// The host simulates the train, the clock, enemies and every shared object; this class
    /// publishes that state and receives the requests clients make to change it.
    ///
    /// It is split over several files:
    ///   SharedTrainNetworkManager.cs          lifecycle, notifications, shared stockpile, wagons
    ///   SharedTrainNetworkManager.Train.cs    clock, train motion, boiler and hull
    ///   SharedTrainNetworkManager.World.cs    resource nodes, chests, barricades, spikes, station
    ///   SharedTrainNetworkManager.Enemies.cs  enemy replication and combat
    /// </summary>
    public partial class SharedTrainNetworkManager : NetworkBehaviour
    {
        public static SharedTrainNetworkManager Instance { get; private set; }

        [Header("Shared Resource Costs")]
        [SerializeField] private int boxcarWoodCost = 45;
        [SerializeField] private int boxcarOreCost = 15;

        [Header("Scene & Prefab References")]
        [SerializeField] private GameObject boxcarWagonPrefab;
        [SerializeField] private TrainController trainController;
        [SerializeField] private TrainCarBuilder trainCarBuilder;
        [SerializeField] private StationArrivalController stationArrivalController;

        private TrainStats trainStats;
        private TimeManager timeManager;
        private BloodMoonSpawner enemySpawner;

        public NetworkVariable<int> SharedWood = new NetworkVariable<int>(
            50, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<int> SharedOre = new NetworkVariable<int>(
            20, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<int> ConnectedPlayerCount = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<bool> StationArrived = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<int> SyncedDay = new NetworkVariable<int>(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<float> SyncedHour24 = new NetworkVariable<float>(
            8f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Number of wagons coupled so far; every machine builds wagons until it matches.</summary>
        public NetworkVariable<int> WagonCount = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Highest blueprint tier the crew has unlocked.</summary>
        public NetworkVariable<int> TechTier = new NetworkVariable<int>(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public int BoxcarWoodCost => boxcarWoodCost;
        public int BoxcarOreCost => boxcarOreCost;

        /// <summary>Client side: true once the host's train and clock have been applied locally.</summary>
        public bool ReplicaStateApplied { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            ResolveSceneReferences();
            AssignBarricadeIndices();
            ReplicaStateApplied = false;

            WagonCount.OnValueChanged += HandleWagonCountChanged;
            TechTier.OnValueChanged += HandleTechTierChanged;

            if (IsServer)
            {
                SharedWood.Value = 50;
                SharedOre.Value = 20;
                StationArrived.Value = stationArrivalController != null && stationArrivalController.HasArrivedAtCurrentStation;
                WagonCount.Value = trainCarBuilder != null ? trainCarBuilder.CoupledWagonCount : 0;
                TechTier.Value = GameManager.Instance != null ? GameManager.Instance.UnlockedTechTier : 1;
                UpdateConnectedCount();
                ServerPushState(true);

                if (NetworkManager.Singleton != null)
                {
                    NetworkManager.Singleton.OnClientConnectedCallback += OnClientChanged;
                    NetworkManager.Singleton.OnClientDisconnectCallback += OnClientChanged;
                }

                EventBus.OnGameOver += HandleServerGameOver;
            }
            else
            {
                // This machine stops simulating the shared world and mirrors the host instead.
                RemoveLocallySimulatedEnemies();
                ClientApplyState(true);
                if (trainController != null) trainController.SnapToNetworkState();
                HandleWagonCountChanged(0, WagonCount.Value);
                HandleTechTierChanged(1, TechTier.Value);
                ReplicaStateApplied = true;

                RequestFullStateServerRpc();
            }
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();

            WagonCount.OnValueChanged -= HandleWagonCountChanged;
            TechTier.OnValueChanged -= HandleTechTierChanged;

            if (IsServer)
            {
                if (NetworkManager.Singleton != null)
                {
                    NetworkManager.Singleton.OnClientConnectedCallback -= OnClientChanged;
                    NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientChanged;
                }
                EventBus.OnGameOver -= HandleServerGameOver;
            }

            puppetsById.Clear();
            spikesById.Clear();
            ReplicaStateApplied = false;
        }

        private void ResolveSceneReferences()
        {
            if (trainController == null) trainController = FindAnyObjectByType<TrainController>();
            if (trainCarBuilder == null) trainCarBuilder = FindAnyObjectByType<TrainCarBuilder>(FindObjectsInactive.Include);
            if (stationArrivalController == null) stationArrivalController = FindAnyObjectByType<StationArrivalController>();
            if (timeManager == null) timeManager = FindAnyObjectByType<TimeManager>();
            if (enemySpawner == null) enemySpawner = FindAnyObjectByType<BloodMoonSpawner>();
            if (trainStats == null && trainController != null) trainStats = trainController.Stats;
            if (trainStats == null) trainStats = FindAnyObjectByType<TrainStats>();
        }

        private void Update()
        {
            if (!IsSpawned) return;

            if (IsServer)
            {
                ServerPushState(false);
                ServerEnemyTick(Time.deltaTime);
            }
            else
            {
                ClientApplyState(false);
            }
        }

        // ------------------------------------------------------------------
        // Players
        // ------------------------------------------------------------------

        private void OnClientChanged(ulong _)
        {
            if (IsServer) UpdateConnectedCount();
        }

        private void UpdateConnectedCount()
        {
            if (NetworkManager.Singleton != null)
            {
                ConnectedPlayerCount.Value = NetworkManager.Singleton.ConnectedClientsIds.Count;
            }
        }

        private ClientRpcParams TargetClient(ulong clientId)
        {
            return new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            };
        }

        private bool IsLocalClient(ulong clientId)
        {
            return NetworkManager != null && clientId == NetworkManager.LocalClientId;
        }

        // ------------------------------------------------------------------
        // Notifications and game over
        // ------------------------------------------------------------------

        /// <summary>Host only: shows a message on every machine.</summary>
        public void BroadcastNotification(string message)
        {
            if (!IsServer) return;
            EventBus.RaiseNotification(message);
            NotifyClientRpc(message);
        }

        /// <summary>Host only: shows a message to one player.</summary>
        public void NotifyPlayer(ulong clientId, string message)
        {
            if (!IsServer) return;
            if (IsLocalClient(clientId))
                EventBus.RaiseNotification(message);
            else
                NotifyClientRpc(message, TargetClient(clientId));
        }

        [ClientRpc]
        private void NotifyClientRpc(string message, ClientRpcParams clientRpcParams = default)
        {
            if (IsServer) return; // the host already showed it
            EventBus.RaiseNotification(message);
        }

        private void HandleServerGameOver(string reason)
        {
            if (!IsServer) return;
            GameOverClientRpc(reason);
        }

        [ClientRpc]
        private void GameOverClientRpc(string reason)
        {
            if (IsServer) return;
            EventBus.RaiseGameOver(reason);
        }

        // ------------------------------------------------------------------
        // Personal rewards decided by the host
        // ------------------------------------------------------------------

        /// <summary>Host only: puts a resource into one player's own bag.</summary>
        public void GrantResourceTo(ulong clientId, ResourceType type, int amount, bool countAsHarvest = false)
        {
            if (!IsServer || amount <= 0) return;
            if (IsLocalClient(clientId))
                ApplyGrantLocally((int)type, amount, countAsHarvest);
            else
                GrantResourceClientRpc((int)type, amount, countAsHarvest, TargetClient(clientId));
        }

        [ClientRpc]
        private void GrantResourceClientRpc(int resourceType, int amount, bool countAsHarvest, ClientRpcParams clientRpcParams = default)
        {
            if (IsServer) return;
            ApplyGrantLocally(resourceType, amount, countAsHarvest);
        }

        private static void ApplyGrantLocally(int resourceType, int amount, bool countAsHarvest)
        {
            if (NetSession.LocalInventory != null)
            {
                NetSession.LocalInventory.AddResource((ResourceType)resourceType, amount);
            }
            if (countAsHarvest && GameManager.Instance != null)
            {
                GameManager.Instance.RegisterResourceHarvested(amount);
            }
        }

        // ------------------------------------------------------------------
        // Tech tier
        // ------------------------------------------------------------------

        [ServerRpc(RequireOwnership = false)]
        public void RequestUnlockTierServerRpc(int tier)
        {
            ServerUnlockTier(tier);
        }

        private void ServerUnlockTier(int tier)
        {
            if (!IsServer || tier <= TechTier.Value) return;
            TechTier.Value = tier;
            if (GameManager.Instance != null) GameManager.Instance.UnlockTier(tier);
        }

        private void HandleTechTierChanged(int previous, int current)
        {
            if (GameManager.Instance != null) GameManager.Instance.UnlockTier(current);
        }

        // ------------------------------------------------------------------
        // Shared stockpile and wagons
        // ------------------------------------------------------------------

        /// <summary>
        /// A player hands Wood/Ore to the crew stockpile; the wagon is built as soon as it covers the cost.
        /// </summary>
        [ServerRpc(RequireOwnership = false)]
        public void RequestContributeAndBuildBoxcarServerRpc(int wood, int ore, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            ResolveSceneReferences();

            SharedWood.Value += Mathf.Clamp(wood, 0, 9999);
            SharedOre.Value += Mathf.Clamp(ore, 0, 9999);

            if (!SharedStockpileMath.CanAfford(SharedWood.Value, SharedOre.Value, boxcarWoodCost, boxcarOreCost))
            {
                BroadcastNotification(
                    $"Crew stockpile: {SharedWood.Value}/{boxcarWoodCost} Wood, {SharedOre.Value}/{boxcarOreCost} Ore — not enough for a Boxcar Wagon yet.");
                return;
            }

            if (trainCarBuilder == null)
            {
                NotifyPlayer(sender, "No Boxcar coupler station available on train!");
                return;
            }

            GameObject wagon = trainCarBuilder.BuildBoxcarLocal(null);
            if (wagon == null)
            {
                NotifyPlayer(sender, "Boxcar prefab is not assigned!");
                return;
            }

            SharedWood.Value -= boxcarWoodCost;
            SharedOre.Value -= boxcarOreCost;
            WagonCount.Value = trainCarBuilder.CoupledWagonCount;
            AssignBarricadeIndices();

            BroadcastNotification(
                $"Built & coupled {wagon.name}! (-{boxcarWoodCost} Wood, -{boxcarOreCost} Ore | Stockpile: {SharedWood.Value}W, {SharedOre.Value}O)");
        }

        private void HandleWagonCountChanged(int previous, int current)
        {
            // The host has already built its wagon; clients catch up here (also right after joining).
            ResolveSceneReferences();
            if (trainCarBuilder == null) return;
            if (trainCarBuilder.CoupledWagonCount < current)
            {
                trainCarBuilder.SyncWagonCount(current);
                AssignBarricadeIndices();
            }
        }
    }
}
