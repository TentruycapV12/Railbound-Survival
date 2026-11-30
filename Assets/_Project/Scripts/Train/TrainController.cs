using System.Collections.Generic;
using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Network;

namespace TrainSimulator.Train
{
    [DefaultExecutionOrder(-50)]
    public class TrainController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameBalanceConfig config;
        [SerializeField] private TrainStats stats;
        [SerializeField] private ParticleSystem chimneySmoke;
        [SerializeField] private Renderer throttleIndicatorLamp;
        [SerializeField] private List<Transform> wheels = new List<Transform>();

        [Header("Track Limits (Stage 2 5-Day Route)")]
        [SerializeField] private float minTrackZ = -20f;
        [SerializeField] private float maxTrackZ = 5000f;
        [SerializeField] private float wheelRadius = 0.48f;

        [Header("Runtime State")]
        [SerializeField] private ThrottleLevel currentThrottle = ThrottleLevel.Stop;
        [SerializeField] private float currentSpeed = 0f;

        private bool isStationAutoBraking = false;
        private float stationBrakeTargetZ = 0f;
        private System.Action onStationArrivedCallback;

        // Client replica state (last values received from the host)
        private bool hasNetState = false;
        private float netZ = 0f;
        private float netSpeed = 0f;
        private float netSampleTime = 0f;

        public ThrottleLevel CurrentThrottle => currentThrottle;
        public float CurrentSpeed => currentSpeed;
        public bool IsMoving => currentSpeed > 0.05f;
        public bool IsStationAutoBraking => isStationAutoBraking;
        public Vector3 LastFrameDelta { get; private set; }
        public TrainStats Stats => stats;

        public void Initialize(GameBalanceConfig balanceConfig, TrainStats trainStats)
        {
            config = balanceConfig;
            stats = trainStats;
        }

        public void SetVisualRefs(ParticleSystem smoke, Renderer lamp, List<Transform> wheelTransforms)
        {
            chimneySmoke = smoke;
            throttleIndicatorLamp = lamp;
            wheels = wheelTransforms ?? new List<Transform>();
            UpdateThrottleLamp();
        }

        private void Awake()
        {
            if (stats == null) stats = GetComponent<TrainStats>();
        }

        private void Start()
        {
            GameObject onboardProps = GameObject.Find("TrainAndTrackProps/TrainOnboardProps");
            if (onboardProps != null) onboardProps.transform.SetParent(transform, true);

            UpdateThrottleLamp();
            if (stats != null)
            {
                EventBus.RaiseTrainStatsChanged(stats.Fuel, stats.Pressure, stats.Durability, currentSpeed);
            }
        }

        private void Update()
        {
            LastFrameDelta = Vector3.zero;
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;
            if (stats == null) return;

            // The train stays parked until a session is hosted or joined.
            if (NetSession.IsInLobby) return;

            if (GameManager.Instance == null || !GameManager.Instance.IsUIOpen)
            {
                if (Input.GetKeyDown(KeyCode.T))
                {
                    if (isStationAutoBraking)
                        EventBus.RaiseNotification("Approaching Station — Auto-braking engaged.");
                    else
                        CycleThrottle();
                }
            }

            float dt = Time.deltaTime;

            if (NetSession.IsReplica)
            {
                UpdateReplica(dt);
                return;
            }

            if (isStationAutoBraking)
            {
                float remaining = stationBrakeTargetZ - transform.position.z;
                if (remaining <= 0.08f)
                {
                    FinishStationBraking();
                }
                else
                {
                    float slowSpd = config != null ? config.slowSpeed : 5.5f;
                    float fullSpd = config != null ? config.fullSpeed : 12.5f;
                    float accel = config != null ? config.acceleration : 3.5f;
                    float baseDecel = config != null ? Mathf.Max(2.2f, config.deceleration * 0.55f) : 2.75f;
                    float reqDecel = (currentSpeed * currentSpeed) / (2f * Mathf.Max(0.25f, remaining));
                    float effDecel = Mathf.Max(baseDecel, reqDecel);

                    float cruiseCap = Mathf.Lerp(slowSpd, fullSpd, Mathf.Clamp01(remaining / 70f));
                    float brakeCap = Mathf.Sqrt(2f * effDecel * remaining);
                    float minApproach = remaining > 0.4f ? 0.8f : 0.3f;
                    float targetSpd = Mathf.Max(minApproach, Mathf.Min(cruiseCap, brakeCap));

                    float rate = targetSpd > currentSpeed ? accel * 0.85f : Mathf.Max(effDecel, 2.5f);
                    currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpd, rate * dt);

                    float stepZ = currentSpeed * dt;
                    if (stepZ >= remaining - 0.04f)
                    {
                        FinishStationBraking();
                    }
                    else
                    {
                        float nextZ = Mathf.Min(maxTrackZ, transform.position.z + stepZ);
                        Vector3 newPos = new Vector3(transform.position.x, transform.position.y, nextZ);
                        LastFrameDelta = newPos - transform.position;
                        transform.position = newPos;
                        SpinWheels(dt);
                    }
                }

                UpdateSmokeAndAudio();
                stats.TickTrainStats(IsMoving, currentThrottle, dt);
                EventBus.RaiseTrainStatsChanged(stats.Fuel, stats.Pressure, stats.Durability, currentSpeed);
                return;
            }

            if (stats.Fuel <= 0f && currentThrottle != ThrottleLevel.Stop)
            {
                currentThrottle = ThrottleLevel.Stop;
                UpdateThrottleLamp();
                NetSession.Notify("Out of fuel! Train stopped.");
            }

            float targetSpeed = 0f;
            if (stats.Fuel > 0f && currentThrottle != ThrottleLevel.Stop)
            {
                float baseSpeed = currentThrottle == ThrottleLevel.Slow
                    ? (config != null ? config.slowSpeed : 5.5f)
                    : (config != null ? config.fullSpeed : 12.5f);
                targetSpeed = baseSpeed * stats.GetPressureSpeedMultiplier();
            }

            float normalAccel = config != null ? config.acceleration : 3.5f;
            float normalDecel = config != null ? config.deceleration : 5.0f;
            float normalRate = targetSpeed > currentSpeed ? normalAccel : normalDecel;
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, normalRate * dt);

            if (currentSpeed > 0.001f)
            {
                float nextZ = transform.position.z + currentSpeed * dt;
                if (nextZ >= maxTrackZ)
                {
                    nextZ = maxTrackZ;
                    currentSpeed = 0f;
                    currentThrottle = ThrottleLevel.Stop;
                    UpdateThrottleLamp();
                    EventBus.RaiseNotification("Reached end of Stage 1 test track.");
                }
                else if (nextZ < minTrackZ)
                {
                    nextZ = minTrackZ;
                    currentSpeed = 0f;
                }

                Vector3 newPos = new Vector3(transform.position.x, transform.position.y, nextZ);
                LastFrameDelta = newPos - transform.position;
                transform.position = newPos;
                SpinWheels(dt);
            }

            UpdateSmokeAndAudio();

            stats.TickTrainStats(IsMoving, currentThrottle, dt);
            EventBus.RaiseTrainStatsChanged(stats.Fuel, stats.Pressure, stats.Durability, currentSpeed);
        }

        /// <summary>
        /// Client side: adopt the host's train state. Position is eased in UpdateReplica.
        /// </summary>
        public void ApplyNetworkState(float z, float speed, ThrottleLevel throttle, bool autoBraking)
        {
            netZ = z;
            netSpeed = Mathf.Max(0f, speed);
            netSampleTime = Time.time;
            hasNetState = true;

            currentSpeed = netSpeed;
            isStationAutoBraking = autoBraking;
            if (throttle != currentThrottle)
            {
                currentThrottle = throttle;
                UpdateThrottleLamp();
                if (SoundManager.Instance != null) SoundManager.Instance.PlayThrottle();
            }
        }

        /// <summary>
        /// Client side: jump straight to the host's position (used once when joining a session).
        /// </summary>
        public void SnapToNetworkState()
        {
            if (!hasNetState) return;
            transform.position = new Vector3(transform.position.x, transform.position.y, netZ);
            LastFrameDelta = Vector3.zero;
            Physics.SyncTransforms();
        }

        private void UpdateReplica(float dt)
        {
            if (hasNetState)
            {
                float age = Mathf.Min(0.5f, Time.time - netSampleTime);
                float nextZ = TrainReplicaMotion.Step(transform.position.z, netZ, netSpeed, age, dt);
                Vector3 newPos = new Vector3(transform.position.x, transform.position.y, nextZ);
                LastFrameDelta = newPos - transform.position;
                transform.position = newPos;
                if (currentSpeed > 0.001f) SpinWheels(dt);
            }

            UpdateSmokeAndAudio();
            EventBus.RaiseTrainStatsChanged(stats.Fuel, stats.Pressure, stats.Durability, currentSpeed);
        }

        private void SpinWheels(float dt)
        {
            float degPerSec = (currentSpeed / Mathf.Max(0.1f, wheelRadius)) * Mathf.Rad2Deg;
            for (int i = 0; i < wheels.Count; i++)
            {
                if (wheels[i] != null)
                {
                    wheels[i].Rotate(Vector3.right, degPerSec * dt, Space.Self);
                }
            }
        }

        private void FinishStationBraking()
        {
            float clampedZ = Mathf.Clamp(stationBrakeTargetZ, minTrackZ, maxTrackZ);
            Vector3 newPos = new Vector3(transform.position.x, transform.position.y, clampedZ);
            LastFrameDelta = newPos - transform.position;
            transform.position = newPos;

            currentSpeed = 0f;
            currentThrottle = ThrottleLevel.Stop;
            isStationAutoBraking = false;
            UpdateThrottleLamp();

            if (SoundManager.Instance != null) SoundManager.Instance.PlaySteamHiss();

            System.Action callback = onStationArrivedCallback;
            onStationArrivedCallback = null;
            callback?.Invoke();
        }

        public void BeginStationBraking(float targetStopZ, System.Action onArrived = null)
        {
            // Only the authority drives the train; clients follow the synced position.
            if (NetSession.IsReplica) return;

            onStationArrivedCallback = onArrived;
            float clampedTarget = Mathf.Clamp(targetStopZ, minTrackZ, maxTrackZ);
            if (transform.position.z >= clampedTarget - 0.08f)
            {
                stationBrakeTargetZ = clampedTarget;
                FinishStationBraking();
                UpdateSmokeAndAudio();
                return;
            }

            isStationAutoBraking = true;
            stationBrakeTargetZ = clampedTarget;
            if (currentThrottle == ThrottleLevel.Stop)
            {
                currentThrottle = ThrottleLevel.Slow;
                UpdateThrottleLamp();
            }
        }

        public void CancelStationBraking()
        {
            isStationAutoBraking = false;
            onStationArrivedCallback = null;
        }

        private void UpdateSmokeAndAudio()
        {
            float fullSpd = config != null ? config.fullSpeed : 12.5f;
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.UpdateTrainAudio(currentSpeed, fullSpd);
            }

            if (chimneySmoke != null)
            {
                var emission = chimneySmoke.emission;
                if (stats.Fuel <= 0f)
                {
                    emission.rateOverTime = 0f;
                }
                else if (currentThrottle == ThrottleLevel.Full)
                {
                    emission.rateOverTime = 26f;
                }
                else if (currentThrottle == ThrottleLevel.Slow)
                {
                    emission.rateOverTime = 16f;
                }
                else
                {
                    emission.rateOverTime = 5f;
                }
            }
        }

        public void CycleThrottle()
        {
            if (isStationAutoBraking)
            {
                EventBus.RaiseNotification("Approaching Station — Auto-braking engaged.");
                return;
            }

            // Clients ask the host to move the lever; the new throttle comes back synced.
            if (NetSession.IsReplica)
            {
                if (NetSession.Ready) NetSession.Shared.RequestCycleThrottleServerRpc();
                return;
            }

            if (stats != null && stats.Fuel <= 0f)
            {
                currentThrottle = ThrottleLevel.Stop;
                UpdateThrottleLamp();
                EventBus.RaiseNotification("Cannot start train — Fuel is empty! Load Wood/Coal/Crystal.");
                return;
            }

            int next = ((int)currentThrottle + 1) % 3;
            currentThrottle = (ThrottleLevel)next;
            UpdateThrottleLamp();

            if (SoundManager.Instance != null) SoundManager.Instance.PlayThrottle();

            string label = currentThrottle == ThrottleLevel.Stop ? "STOP"
                : (currentThrottle == ThrottleLevel.Slow ? "SLOW" : "FULL");
            NetSession.Notify($"Throttle set to: {label}");
        }

        public void SetThrottle(ThrottleLevel level)
        {
            if (level != ThrottleLevel.Stop && stats != null && stats.Fuel <= 0f)
            {
                currentThrottle = ThrottleLevel.Stop;
                UpdateThrottleLamp();
                return;
            }
            currentThrottle = level;
            UpdateThrottleLamp();
        }

        private void UpdateThrottleLamp()
        {
            if (!Application.isPlaying || throttleIndicatorLamp == null) return;
            Color col = currentThrottle == ThrottleLevel.Stop
                ? new Color(0.95f, 0.15f, 0.15f)
                : (currentThrottle == ThrottleLevel.Slow ? new Color(1.0f, 0.78f, 0.12f) : new Color(0.18f, 0.95f, 0.32f));
            Material mat = throttleIndicatorLamp.material;
            mat.SetColor("_BaseColor", col);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", col * 2.2f);
        }
    }
}
