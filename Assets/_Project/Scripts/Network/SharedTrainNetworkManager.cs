using UnityEngine;
using Unity.Netcode;
using TrainSimulator.Core;
using TrainSimulator.Train;
using TrainSimulator.World;

namespace TrainSimulator.Network
{
    /// <summary>
    /// Authoritative server state for 5-player co-op: shared Wood/Ore stockpile,
    /// synchronized Boxcar Wagon construction (45 Wood + 15 Ore), and 06:00 AM Japanese Station arrival.
    /// </summary>
    public class SharedTrainNetworkManager : NetworkBehaviour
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

        private int lastStationSyncDay = 0;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            ResolveSceneReferences();

            if (IsServer)
            {
                SharedWood.Value = 50;
                SharedOre.Value = 20;
                StationArrived.Value = false;
                UpdateConnectedCount();

                if (NetworkManager.Singleton != null)
                {
                    NetworkManager.Singleton.OnClientConnectedCallback += OnClientChanged;
                    NetworkManager.Singleton.OnClientDisconnectCallback += OnClientChanged;
                }

                EventBus.OnTimeUpdated += HandleServerTimeUpdated;
            }
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();

            if (IsServer)
            {
                if (NetworkManager.Singleton != null)
                {
                    NetworkManager.Singleton.OnClientConnectedCallback -= OnClientChanged;
                    NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientChanged;
                }
                EventBus.OnTimeUpdated -= HandleServerTimeUpdated;
            }
        }

        private void ResolveSceneReferences()
        {
            if (trainController == null) trainController = FindAnyObjectByType<TrainController>();
            if (trainCarBuilder == null) trainCarBuilder = FindAnyObjectByType<TrainCarBuilder>();
            if (stationArrivalController == null) stationArrivalController = FindAnyObjectByType<StationArrivalController>();
        }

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

        private void HandleServerTimeUpdated(int day, float hour24, bool isNight)
        {
            if (!IsServer) return;

            SyncedDay.Value = day;
            SyncedHour24.Value = hour24;

            if (!isNight && day > lastStationSyncDay && hour24 >= 6.0f)
            {
                lastStationSyncDay = day;
                StationArrived.Value = true;
                SyncStationArrivalClientRpc(day, true);
            }
            else if (isNight && StationArrived.Value)
            {
                StationArrived.Value = false;
                SyncStationArrivalClientRpc(day, false);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestBuildBoxcarServerRpc(ServerRpcParams rpcParams = default)
        {
            ResolveSceneReferences();

            if (SharedWood.Value < boxcarWoodCost || SharedOre.Value < boxcarOreCost)
            {
                NotifyClientRpc($"Need {boxcarWoodCost} Wood + {boxcarOreCost} Ore in Shared Stockpile! (Have {SharedWood.Value}W, {SharedOre.Value}O)");
                return;
            }

            if (boxcarWagonPrefab == null)
            {
                NotifyClientRpc("BoxcarWagon_Prefab is not assigned on SharedTrainNetworkManager!");
                return;
            }

            SharedWood.Value -= boxcarWoodCost;
            SharedOre.Value -= boxcarOreCost;

            Transform leadCoupler = trainCarBuilder != null && trainCarBuilder.CurrentTailCoupler != null
                ? trainCarBuilder.CurrentTailCoupler
                : (trainController != null ? trainController.transform : null);

            Vector3 spawnPos = leadCoupler != null
                ? new Vector3(
                    trainController != null ? trainController.transform.position.x : 0f,
                    trainController != null ? trainController.transform.position.y : 0f,
                    leadCoupler.position.z - 6.84f)
                : new Vector3(0f, 0f, -26f);

            Quaternion spawnRot = trainController != null ? trainController.transform.rotation : Quaternion.identity;

            GameObject wagon = Instantiate(boxcarWagonPrefab, spawnPos, spawnRot);
            NetworkObject netObj = wagon.GetComponent<NetworkObject>();
            if (netObj != null)
            {
                netObj.Spawn(true);
            }

            if (trainController != null)
            {
                wagon.transform.SetParent(trainController.transform, true);
            }

            Transform rearCoupler = wagon.transform.Find("RearCoupler");
            if (trainCarBuilder != null && rearCoupler != null)
            {
                trainCarBuilder.transform.position = rearCoupler.position + new Vector3(-2.30f, -0.22f, 0.10f);
            }

            NotifyClientRpc($"Built Boxcar Wagon! (-{boxcarWoodCost}W, -{boxcarOreCost}O | Remaining: {SharedWood.Value}W, {SharedOre.Value}O)");
        }

        [ClientRpc]
        private void SyncStationArrivalClientRpc(int day, bool arrived)
        {
            ResolveSceneReferences();

            if (arrived)
            {
                if (!IsServer && stationArrivalController != null && !stationArrivalController.HasArrivedAtCurrentStation)
                {
                    stationArrivalController.TriggerDailyStationArrival(day);
                }
                EventBus.RaiseNotification($"06:00 AM (Day {day}) — Japanese Station arrival synced!");
            }
        }

        [ClientRpc]
        private void NotifyClientRpc(string message)
        {
            EventBus.RaiseNotification(message);
        }
    }
}
