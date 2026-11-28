using Unity.Netcode;
using UnityEngine;
using TrainSimulator.Core;

namespace TrainSimulator.Network
{
    // Clock, train motion, boiler and hull.
    public partial class SharedTrainNetworkManager
    {
        // --- Clock (day number travels in SyncedDay) ---
        public NetworkVariable<float> PhaseTimer = new NetworkVariable<float>(
            40f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<bool> IsNight = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<bool> FastForward = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // --- Train ---
        public NetworkVariable<float> TrainZ = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<float> TrainSpeed = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<int> Throttle = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<bool> AutoBraking = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<float> Fuel = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<float> Pressure = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<float> Durability = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // The clock is resent twice a second; clients run it forward themselves in between.
        private const float ClockSyncInterval = 0.5f;
        private float clockSyncTimer = 0f;

        // Last values a client applied, so it only reacts to real changes.
        private float appliedPhaseTimer = float.NaN;
        private bool appliedIsNight;
        private bool appliedFastForward;
        private int appliedDay = -1;
        private float appliedTrainZ = float.NaN;
        private float appliedTrainSpeed = float.NaN;
        private int appliedThrottle = -1;
        private bool appliedAutoBraking;

        // ------------------------------------------------------------------
        // Host: publish the simulation
        // ------------------------------------------------------------------

        private void ServerPushState(bool force)
        {
            if (timeManager != null)
            {
                bool phaseChanged = IsNight.Value != timeManager.IsNight || SyncedDay.Value != timeManager.CurrentDay
                                    || FastForward.Value != timeManager.IsFastForward;

                SyncedDay.Value = timeManager.CurrentDay;
                IsNight.Value = timeManager.IsNight;
                FastForward.Value = timeManager.IsFastForward;

                clockSyncTimer -= Time.unscaledDeltaTime;
                if (force || phaseChanged || clockSyncTimer <= 0f)
                {
                    clockSyncTimer = ClockSyncInterval;
                    PhaseTimer.Value = timeManager.PhaseTimer;
                    SyncedHour24.Value = timeManager.CurrentHour24;
                }
            }

            if (trainController != null)
            {
                TrainZ.Value = trainController.transform.position.z;
                TrainSpeed.Value = trainController.CurrentSpeed;
                Throttle.Value = (int)trainController.CurrentThrottle;
                AutoBraking.Value = trainController.IsStationAutoBraking;
            }

            if (trainStats != null)
            {
                // Rounded so tiny per-frame changes do not flood the network.
                Fuel.Value = Mathf.Round(trainStats.Fuel * 10f) / 10f;
                Pressure.Value = Mathf.Round(trainStats.Pressure * 10f) / 10f;
                Durability.Value = Mathf.Round(trainStats.Durability);
            }

            if (stationArrivalController != null)
            {
                StationArrived.Value = stationArrivalController.HasArrivedAtCurrentStation
                                       && stationArrivalController.IsStationSafeZoneActive;
            }
        }

        // ------------------------------------------------------------------
        // Client: mirror the host
        // ------------------------------------------------------------------

        private void ClientApplyState(bool force)
        {
            if (timeManager != null)
            {
                bool clockChanged = force
                                    || PhaseTimer.Value != appliedPhaseTimer
                                    || IsNight.Value != appliedIsNight
                                    || FastForward.Value != appliedFastForward
                                    || SyncedDay.Value != appliedDay;
                if (clockChanged)
                {
                    appliedPhaseTimer = PhaseTimer.Value;
                    appliedIsNight = IsNight.Value;
                    appliedFastForward = FastForward.Value;
                    appliedDay = SyncedDay.Value;
                    timeManager.ApplyNetworkState(appliedDay, appliedPhaseTimer, appliedIsNight, appliedFastForward);
                }
            }

            if (trainController != null)
            {
                bool trainChanged = force
                                    || TrainZ.Value != appliedTrainZ
                                    || TrainSpeed.Value != appliedTrainSpeed
                                    || Throttle.Value != appliedThrottle
                                    || AutoBraking.Value != appliedAutoBraking;
                if (trainChanged)
                {
                    appliedTrainZ = TrainZ.Value;
                    appliedTrainSpeed = TrainSpeed.Value;
                    appliedThrottle = Throttle.Value;
                    appliedAutoBraking = AutoBraking.Value;
                    trainController.ApplyNetworkState(appliedTrainZ, appliedTrainSpeed,
                        (ThrottleLevel)Mathf.Clamp(appliedThrottle, 0, 2), appliedAutoBraking);
                }
            }

            if (trainStats != null)
            {
                trainStats.ApplyNetworkState(Fuel.Value, Pressure.Value, Durability.Value);
            }
        }

        // ------------------------------------------------------------------
        // Requests from clients
        // ------------------------------------------------------------------

        [ServerRpc(RequireOwnership = false)]
        public void RequestCycleThrottleServerRpc()
        {
            ResolveSceneReferences();
            if (trainController != null) trainController.CycleThrottle();
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestToggleFastForwardServerRpc()
        {
            ResolveSceneReferences();
            if (timeManager != null) timeManager.ToggleFastForward();
        }

        /// <summary>The client already took one unit of fuel out of its bag; refund it if the firebox is full.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void RequestAddFuelServerRpc(int resourceType, ServerRpcParams rpcParams = default)
        {
            ResolveSceneReferences();
            ResourceType type = (ResourceType)resourceType;
            if (type != ResourceType.Wood && type != ResourceType.Coal && type != ResourceType.BlueCrystal) return;

            if (trainStats == null || !trainStats.AddFuel(type))
            {
                GrantResourceTo(rpcParams.Receive.SenderClientId, type, 1);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestReleasePressureServerRpc()
        {
            ResolveSceneReferences();
            if (trainStats != null) trainStats.ReleasePressure();
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestRepairTrainServerRpc(float amount)
        {
            ResolveSceneReferences();
            if (trainStats != null) trainStats.Repair(Mathf.Clamp(amount, 0f, 250f));
        }
    }
}
