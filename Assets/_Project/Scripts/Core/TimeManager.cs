using UnityEngine;
using TrainSimulator.Network;

namespace TrainSimulator.Core
{
    public class TimeManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameBalanceConfig config;
        [SerializeField] private Light directionalLight;
        [SerializeField] private Transform bloodMoonVisual;
        [SerializeField] private Transform followTarget;

        [Header("State")]
        [SerializeField] private int currentDay = 1;
        [SerializeField] private float phaseTimer = 40f; // Starts ~08:00 into the 240s day
        [SerializeField] private bool isNight = false;
        [SerializeField] private bool isFastForward = false;

        [Header("Atmosphere Settings")]
        [SerializeField] private Color dayFogColor = new Color(0.227451f, 0.282353f, 0.337255f); // #3A4856
        [SerializeField] private Color nightFogColor = new Color(0.18f, 0.035f, 0.045f);
        [SerializeField] private Color dayLightColor = new Color(0.68f, 0.76f, 0.85f);
        [SerializeField] private Color nightLightColor = new Color(0.56f, 0.11f, 0.13f);
        [SerializeField] private float dayFogDensity = 0.048f;
        [SerializeField] private float nightFogDensity = 0.056f;
        [SerializeField] private float ambientIntensity = 0.2f;

        public int CurrentDay => currentDay;
        public bool IsNight => isNight;
        public bool IsFastForward => isFastForward;
        public float CurrentHour24 { get; private set; } = 8f;
        public float PhaseTimer => phaseTimer;

        public void Initialize(GameBalanceConfig balanceConfig, Light sunLight)
        {
            config = balanceConfig;
            directionalLight = sunLight;
            ApplyAtmosphere();
        }

        public void SetBloodMoonVisual(Transform moon, Transform trainTransform)
        {
            bloodMoonVisual = moon;
            followTarget = trainTransform;
        }

        private void Start()
        {
            if (directionalLight == null)
            {
                directionalLight = RenderSettings.sun;
                if (directionalLight == null)
                {
                    Light found = FindObjectOfType<Light>();
                    if (found != null && found.type == LightType.Directional)
                        directionalLight = found;
                }
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            UpdateClockValues();
            ApplyAtmosphere();
            EventBus.RaiseTimeUpdated(currentDay, CurrentHour24, isNight);
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

            // The shared clock does not run until a session is hosted or joined.
            if (NetSession.IsInLobby) return;

            if (Input.GetKeyDown(KeyCode.F1))
            {
                if (NetSession.IsReplica)
                {
                    if (NetSession.Ready) NetSession.Shared.RequestToggleFastForwardServerRpc();
                }
                else
                {
                    ToggleFastForward();
                }
            }

            float dayDur = config != null ? config.dayDurationSeconds : 240f;
            float nightDur = config != null ? config.nightDurationSeconds : 120f;
            float mult = isFastForward ? (config != null ? config.fastForwardMultiplier : 15f) : 1f;

            if (NetSession.IsReplica)
            {
                // Clients only extrapolate between server samples and never cross a day/night
                // boundary on their own: the host decides when the phase flips.
                float limit = (isNight ? nightDur : dayDur) - 0.001f;
                phaseTimer = Mathf.Min(limit, phaseTimer + Time.deltaTime * mult);
                UpdateClockValues();
                ApplyAtmosphere();
                EventBus.RaiseTimeUpdated(currentDay, CurrentHour24, isNight);
                return;
            }

            phaseTimer += Time.deltaTime * mult;

            if (!isNight && phaseTimer >= dayDur)
            {
                phaseTimer -= dayDur;
                isNight = true;
                EventBus.RaiseDayPhaseChanged(true);
                EventBus.RaiseNotification(NightfallMessage);
            }
            else if (isNight && phaseTimer >= nightDur)
            {
                phaseTimer -= nightDur;
                isNight = false;
                currentDay++;
                EventBus.RaiseDayPhaseChanged(false);
                EventBus.RaiseNotification(DawnMessage(currentDay));
            }

            UpdateClockValues();
            ApplyAtmosphere();
            EventBus.RaiseTimeUpdated(currentDay, CurrentHour24, isNight);
        }

        private const string NightfallMessage = "Nightfall — Blood Moon rises!";
        private static string DawnMessage(int day) => $"Day {day} — Dawn breaks.";

        /// <summary>Toggles x15 time. Only the authority (offline game or host) may call this.</summary>
        public void ToggleFastForward()
        {
            isFastForward = !isFastForward;
            NetSession.Notify(isFastForward ? "Time Fast-Forward ON (x15)" : "Time Speed Normal (x1)");
        }

        /// <summary>
        /// Client side: adopt the host's clock. Raises the same day/night events the
        /// local simulation would have raised, so the HUD, spawner and station logic react.
        /// </summary>
        public void ApplyNetworkState(int day, float timer, bool night, bool fastForward)
        {
            bool phaseChanged = night != isNight;
            currentDay = Mathf.Max(1, day);
            phaseTimer = Mathf.Max(0f, timer);
            isNight = night;
            isFastForward = fastForward;

            UpdateClockValues();
            if (Application.isPlaying) ApplyAtmosphere();

            if (phaseChanged)
            {
                EventBus.RaiseDayPhaseChanged(isNight);
                EventBus.RaiseNotification(isNight ? NightfallMessage : DawnMessage(currentDay));
            }
            EventBus.RaiseTimeUpdated(currentDay, CurrentHour24, isNight);
        }

        private void UpdateClockValues()
        {
            float dayDur = config != null ? config.dayDurationSeconds : 240f;
            float nightDur = config != null ? config.nightDurationSeconds : 120f;

            if (!isNight)
            {
                float t = Mathf.Clamp01(phaseTimer / dayDur);
                CurrentHour24 = 6f + t * 12f; // 06:00 -> 18:00
            }
            else
            {
                float t = Mathf.Clamp01(phaseTimer / nightDur);
                CurrentHour24 = (18f + t * 12f) % 24f; // 18:00 -> 06:00
            }
        }

        private void ApplyAtmosphere()
        {
            float nightBlend = isNight ? 1f : 0f;
            float dayDur = config != null ? config.dayDurationSeconds : 240f;
            float nightDur = config != null ? config.nightDurationSeconds : 120f;

            // Smooth dusk/dawn transition at edges
            if (!isNight)
            {
                float t = phaseTimer / dayDur;
                if (t < 0.08f) nightBlend = 1f - (t / 0.08f);
                else if (t > 0.92f) nightBlend = (t - 0.92f) / 0.08f;
                else nightBlend = 0f;
            }
            else
            {
                float t = phaseTimer / nightDur;
                if (t < 0.1f) nightBlend = 0.5f + 0.5f * (t / 0.1f);
                else if (t > 0.9f) nightBlend = 0.5f + 0.5f * ((1f - t) / 0.1f);
                else nightBlend = 1f;
            }

            RenderSettings.fogColor = Color.Lerp(dayFogColor, nightFogColor, nightBlend);
            RenderSettings.fogDensity = Mathf.Lerp(dayFogDensity, nightFogDensity, nightBlend);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientIntensity = Mathf.Lerp(ambientIntensity, ambientIntensity * 0.7f, nightBlend);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.14f, 0.18f, 0.22f), new Color(0.12f, 0.03f, 0.035f), nightBlend);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.095f, 0.125f, 0.155f), new Color(0.08f, 0.02f, 0.025f), nightBlend);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.04f, 0.045f, 0.045f), new Color(0.035f, 0.01f, 0.012f), nightBlend);

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = RenderSettings.fogColor;
            }

            if (directionalLight != null)
            {
                directionalLight.color = Color.Lerp(dayLightColor, nightLightColor, nightBlend);
                directionalLight.intensity = Mathf.Lerp(0.95f, 0.42f, nightBlend);
                directionalLight.shadows = LightShadows.Soft;
                float sunAngle = isNight ? Mathf.Lerp(175f, 350f, phaseTimer / nightDur) : Mathf.Lerp(22f, 160f, phaseTimer / dayDur);
                directionalLight.transform.rotation = Quaternion.Euler(sunAngle, -35f, 0f);
            }

            if (bloodMoonVisual != null)
            {
                bloodMoonVisual.gameObject.SetActive(nightBlend > 0.15f);
                Vector3 anchor = followTarget != null ? followTarget.position : Vector3.zero;
                bloodMoonVisual.position = anchor + new Vector3(-35f, 75f, 120f);
            }
        }
    }
}
