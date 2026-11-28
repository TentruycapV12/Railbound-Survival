using System.Collections.Generic;
using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Train;

namespace TrainSimulator.World
{
    /// <summary>
    /// Spawns or relocates the Japanese Station prefab each morning at 06:00 AM ahead of the Gevo locomotive,
    /// smoothly brakes the train to align with the platform, unlocks daytime safe-zone protection, and activates station terminals.
    /// </summary>
    public class StationArrivalController : MonoBehaviour
    {
        [Header("Core & Train References")]
        [SerializeField] private TimeManager timeManager;
        [SerializeField] private TrackGenerator trackSystem;
        [SerializeField] private TrainController trainController;
        [SerializeField] private TrainCarBuilder trainCarBuilder;
        [SerializeField] private Transform trainRoot;
        [SerializeField] private GameObject stationPrefab;

        [Header("Daily Station Placement")]
        [SerializeField] private float arrivalHour24 = 6.0f;
        [SerializeField] private float safeBrakeDistanceAheadOfNose = 85.0f;
        [SerializeField] private float locomotiveNoseOffsetZ = 21.5f;
        [SerializeField] private float platformStopAlignmentOffsetZ = 14.5f;
        [SerializeField] private float stationLeftEdgeX = -2.18f;
        [SerializeField] private float stationGroundY = 0.0f;
        [SerializeField] private float stationSafeZoneRadius = 45.0f;

        [Header("Active Runtime State")]
        [SerializeField] private GameObject activeStationInstance;
        [SerializeField] private int lastTriggeredDay = 0;

        private readonly List<StationServicePoint> cachedServicePoints = new List<StationServicePoint>();
        private bool hasArrivedAtCurrentStation = false;

        public bool IsStationSafeZoneActive { get; private set; }
        public bool HasArrivedAtCurrentStation => hasArrivedAtCurrentStation;
        public GameObject ActiveStationInstance => activeStationInstance;

        /// <summary>Day of the station currently in the world (0 before the first one).</summary>
        public int CurrentStationDay => lastTriggeredDay;

        /// <summary>World Z of the current station, used to place it identically for players who join late.</summary>
        public float CurrentStationZ => activeStationInstance != null ? activeStationInstance.transform.position.z : 0f;

        public void EditorAssignReferences(
            TimeManager tm,
            TrackGenerator trackGen,
            TrainController tc,
            TrainCarBuilder carBuilder,
            Transform trainTr,
            GameObject prefab,
            GameObject initialDay1Station)
        {
            timeManager = tm;
            trackSystem = trackGen;
            trainController = tc;
            trainCarBuilder = carBuilder;
            trainRoot = trainTr;
            stationPrefab = prefab;
            activeStationInstance = initialDay1Station;
        }

        private void OnEnable()
        {
            EventBus.OnTimeUpdated += HandleTimeUpdated;
            EventBus.OnDayPhaseChanged += HandleDayPhaseChanged;
        }

        private void OnDisable()
        {
            EventBus.OnTimeUpdated -= HandleTimeUpdated;
            EventBus.OnDayPhaseChanged -= HandleDayPhaseChanged;
        }

        private void Start()
        {
            ResolveMissingReferences();
            CalibrateLocomotiveNoseOffset();

            if (activeStationInstance == null)
            {
                activeStationInstance = GameObject.Find("JapaneseStation_Day1");
            }

            if (activeStationInstance != null)
            {
                CacheServicePoints(activeStationInstance);
                if (timeManager != null && timeManager.CurrentDay <= 1 && !timeManager.IsNight && timeManager.CurrentHour24 >= arrivalHour24)
                {
                    lastTriggeredDay = Mathf.Max(1, timeManager.CurrentDay);
                    hasArrivedAtCurrentStation = true;
                    SetStationServicesUnlocked(true);
                }
            }

            UpdateSafeZoneState();
        }

        private void Update()
        {
            UpdateSafeZoneState();
        }

        private void ResolveMissingReferences()
        {
            if (timeManager == null) timeManager = FindAnyObjectByType<TimeManager>();
            if (trackSystem == null) trackSystem = FindAnyObjectByType<TrackGenerator>();
            if (trainController == null) trainController = FindAnyObjectByType<TrainController>();
            if (trainCarBuilder == null) trainCarBuilder = FindAnyObjectByType<TrainCarBuilder>();
            if (trainRoot == null && trainController != null) trainRoot = trainController.transform;
        }

        private void CalibrateLocomotiveNoseOffset()
        {
            if (trainRoot == null) return;
            Transform gevoTr = trainRoot.Find("Locomotive/Gevo_Model");
            if (gevoTr == null) gevoTr = trainRoot.Find("Locomotive");
            if (gevoTr == null) return;

            Renderer[] renderers = gevoTr.GetComponentsInChildren<Renderer>(true);
            float maxOffsetZ = float.MinValue;
            foreach (Renderer r in renderers)
            {
                if (r == null || !r.enabled) continue;
                float worldMaxZ = r.bounds.max.z - trainRoot.position.z;
                if (worldMaxZ > maxOffsetZ) maxOffsetZ = worldMaxZ;
            }

            if (maxOffsetZ > 10f && maxOffsetZ < 35f)
            {
                locomotiveNoseOffsetZ = maxOffsetZ;
            }
        }

        private void HandleDayPhaseChanged(bool isNight)
        {
            if (isNight)
            {
                IsStationSafeZoneActive = false;
                SetStationServicesUnlocked(false);
            }
        }

        private void HandleTimeUpdated(int day, float hour24, bool isNight)
        {
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

            // Clients wait for the host to say where the station is, so every machine
            // places it at exactly the same spot the host's train will stop at.
            if (NetSession.IsReplica || NetSession.IsInLobby) return;

            if (!isNight && day > lastTriggeredDay && hour24 >= arrivalHour24)
            {
                TriggerDailyStationArrival(day);
            }
        }

        [ContextMenu("Trigger Daily 06:00 AM Station Arrival")]
        public void TriggerDailyStationArrivalFromMenu()
        {
            int nextDay = timeManager != null ? Mathf.Max(lastTriggeredDay + 1, timeManager.CurrentDay) : lastTriggeredDay + 1;
            TriggerDailyStationArrival(nextDay);
        }

        public void TriggerDailyStationArrival(int day)
        {
            // Only the authority decides where the daily station appears.
            if (NetSession.IsReplica) return;

            ResolveMissingReferences();

            // Compute safe braking position ahead of Gevo nose, flush to left side of track
            float trainZ = trainRoot != null ? trainRoot.position.z : 0f;
            float noseZ = trainZ + locomotiveNoseOffsetZ;
            float stationZ = noseZ + safeBrakeDistanceAheadOfNose;

            if (!SpawnStationAt(day, stationZ)) return;

            if (NetSession.IsServer && NetSession.Ready)
            {
                NetSession.Shared.BroadcastStationSpawned(day, stationZ);
            }

            // Smoothly brake/approach the train so the Gevo locomotive aligns alongside the platform
            float targetTrainStopZ = stationZ - platformStopAlignmentOffsetZ;
            if (trainController != null)
            {
                NetSession.Notify($"06:00 AM — Station ahead ({safeBrakeDistanceAheadOfNose:0}m)! Train braking for arrival.");
                trainController.BeginStationBraking(targetTrainStopZ, OnTrainArrivedAtStation);
            }
            else
            {
                OnTrainArrivedAtStation();
            }
        }

        /// <summary>
        /// Replaces the previous day's station with a new, still locked one at the given Z.
        /// </summary>
        private bool SpawnStationAt(int day, float stationZ)
        {
            lastTriggeredDay = day;
            hasArrivedAtCurrentStation = false;
            IsStationSafeZoneActive = false;

            if (activeStationInstance != null)
            {
                Destroy(activeStationInstance);
                activeStationInstance = null;
                cachedServicePoints.Clear();
            }

            if (stationPrefab == null)
            {
                Debug.LogWarning("[StationArrivalController] stationPrefab is not assigned; cannot spawn daily station.");
                return false;
            }

            Vector3 spawnPos = new Vector3(stationLeftEdgeX, stationGroundY, stationZ);
            activeStationInstance = Instantiate(stationPrefab, spawnPos, Quaternion.identity);
            activeStationInstance.name = $"JapaneseStation_Day{day}";

            CacheServicePoints(activeStationInstance);
            SetStationServicesUnlocked(false);
            return true;
        }

        /// <summary>
        /// Client side: the host placed (and possibly already docked at) the station for this day.
        /// </summary>
        public void ApplyNetworkStation(int day, float stationZ, bool docked)
        {
            ResolveMissingReferences();

            bool sameStation = activeStationInstance != null && day == lastTriggeredDay &&
                               Mathf.Abs(activeStationInstance.transform.position.z - stationZ) < 0.05f;
            if (!sameStation)
            {
                if (!SpawnStationAt(day, stationZ)) return;
            }

            if (docked && !hasArrivedAtCurrentStation)
            {
                OnTrainArrivedAtStation();
            }
        }

        private void OnTrainArrivedAtStation()
        {
            hasArrivedAtCurrentStation = true;
            SetStationServicesUnlocked(true);

            if (NetSession.IsServer && NetSession.Ready)
            {
                NetSession.Shared.BroadcastStationDocked(lastTriggeredDay, CurrentStationZ);
            }

            if (trainCarBuilder != null)
            {
                trainCarBuilder.enabled = true;
                if (!trainCarBuilder.gameObject.activeSelf)
                {
                    trainCarBuilder.gameObject.SetActive(true);
                }
            }

            UpdateSafeZoneState();
            EventBus.RaiseNotification("06:00 AM - Train Arrived at Station");
        }

        private void UpdateSafeZoneState()
        {
            bool daytime = timeManager == null || !timeManager.IsNight;
            bool safe = false;

            if (daytime && activeStationInstance != null && hasArrivedAtCurrentStation)
            {
                float stationZ = activeStationInstance.transform.position.z;
                float trainZ = trainRoot != null ? trainRoot.position.z + platformStopAlignmentOffsetZ : stationZ;
                if (Mathf.Abs(trainZ - stationZ) <= stationSafeZoneRadius)
                {
                    safe = true;
                }
            }

            IsStationSafeZoneActive = safe;

            // Backup sync if scene has no TrackGenerator driving GameManager.IsInSafeOutpost
            if (trackSystem == null && GameManager.Instance != null)
            {
                GameManager.Instance.IsInSafeOutpost = safe;
            }
        }

        private void CacheServicePoints(GameObject stationObj)
        {
            cachedServicePoints.Clear();
            if (stationObj == null) return;
            stationObj.GetComponentsInChildren(true, cachedServicePoints);
        }

        private void SetStationServicesUnlocked(bool unlocked)
        {
            for (int i = 0; i < cachedServicePoints.Count; i++)
            {
                if (cachedServicePoints[i] != null)
                {
                    cachedServicePoints[i].SetUnlocked(unlocked);
                }
            }
        }
    }
}
