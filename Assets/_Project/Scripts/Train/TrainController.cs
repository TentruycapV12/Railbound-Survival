using System.Collections.Generic;
using UnityEngine;
using TrainSimulator.Core;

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

        public ThrottleLevel CurrentThrottle => currentThrottle;
        public float CurrentSpeed => currentSpeed;
        public bool IsMoving => currentSpeed > 0.05f;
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

            if (GameManager.Instance == null || !GameManager.Instance.IsUIOpen)
            {
                if (Input.GetKeyDown(KeyCode.T))
                {
                    CycleThrottle();
                }
            }

            float dt = Time.deltaTime;

            if (stats.Fuel <= 0f && currentThrottle != ThrottleLevel.Stop)
            {
                currentThrottle = ThrottleLevel.Stop;
                UpdateThrottleLamp();
                EventBus.RaiseNotification("Out of fuel! Train stopped.");
            }

            float targetSpeed = 0f;
            if (stats.Fuel > 0f && currentThrottle != ThrottleLevel.Stop)
            {
                float baseSpeed = currentThrottle == ThrottleLevel.Slow
                    ? (config != null ? config.slowSpeed : 5.5f)
                    : (config != null ? config.fullSpeed : 12.5f);
                targetSpeed = baseSpeed * stats.GetPressureSpeedMultiplier();
            }

            float accel = config != null ? config.acceleration : 3.5f;
            float decel = config != null ? config.deceleration : 5.0f;
            float rate = targetSpeed > currentSpeed ? accel : decel;
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, rate * dt);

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

                // Spin wheels around X axis
                float degPerSec = (currentSpeed / Mathf.Max(0.1f, wheelRadius)) * Mathf.Rad2Deg;
                for (int i = 0; i < wheels.Count; i++)
                {
                    if (wheels[i] != null)
                    {
                        wheels[i].Rotate(Vector3.right, degPerSec * dt, Space.Self);
                    }
                }
            }

            UpdateSmokeAndAudio();

            stats.TickTrainStats(IsMoving, currentThrottle, dt);
            EventBus.RaiseTrainStatsChanged(stats.Fuel, stats.Pressure, stats.Durability, currentSpeed);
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
            EventBus.RaiseNotification($"Throttle set to: {label}");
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
