using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Railbound.UI.RailboundHUD
{
    /// <summary>
    /// Controls the Bottom-Left Industrial Bio-Horror Survival HUD cluster:
    /// Health liquid globe + Infection/Acid Rain warning rim, 270° Steam-Pressure Stamina arc
    /// + nutrition-driven reverse Stamina Cap overlay, Hunger (drumstick) & Thirst (water bottle)
    /// with low-threshold warnings and ConsumeFood(amount, isRawMeat), Aetherium Sanity test-tube
    /// with trauma effects (<30%), and toggleable Memory Retention breathing pulse alert.
    /// </summary>
    public class SurvivalHUDController : MonoBehaviour
    {
        [Header("1. Health & Hazard Status")]
        [SerializeField] private LiquidWobbleDriver healthLiquidDriver;
        [SerializeField] private Image healthFillImage;
        [SerializeField] private Image healthWarningBorder;
        [SerializeField] private Color infectionColor = new Color(0.420f, 0.839f, 0.196f, 1f);  // #6BD632 Toxic Green
        [SerializeField] private Color acidRainColor = new Color(0.851f, 0.902f, 0.102f, 1f);   // #D9E61A Acid Lime-Yellow
        [SerializeField] private float warningPulseSpeed = 6f;

        [Header("2. Stamina (270° Steam Pressure Arc)")]
        [SerializeField] private Image staminaFillImage;
        [SerializeField] private Image staminaCapOverlay;
        [SerializeField] private RectTransform staminaNeedle;
        [Range(0.1f, 1f)]
        [SerializeField] private float staminaArcRatio = 0.75f;
        [SerializeField] private float needleStartAngleZ = 195f;
        [Range(0.1f, 0.9f)]
        [SerializeField] private float nutritionCapThreshold = 0.50f;
        [Range(0.1f, 0.9f)]
        [SerializeField] private float minStaminaCapRatio = 0.40f;

        [Header("3. Hunger (Drumstick) & Thirst (Water Bottle)")]
        [SerializeField] private LiquidWobbleDriver hungerLiquidDriver;
        [SerializeField] private Image hungerFillImage;
        [SerializeField] private RectTransform hungerContainer;
        [SerializeField] private LiquidWobbleDriver thirstLiquidDriver;
        [SerializeField] private Image thirstFillImage;
        [SerializeField] private RectTransform thirstContainer;
        [SerializeField] private float lowNutritionThreshold = 25f;
        [SerializeField] private float lowNutritionShakeIntensity = 3.2f;
        [SerializeField] private float lowNutritionShakeFrequency = 22f;
        [SerializeField] private float rawMeatSanityPenalty = 15f;

        [Header("Hunger & Thirst Palette")]
        [SerializeField] private Color hungerBodyColor = new Color(0.875f, 0.522f, 0.090f, 1f);        // #DF8517
        [SerializeField] private Color hungerSurfaceColor = new Color(1.000f, 0.851f, 0.573f, 1f);     // #FFD992
        [SerializeField] private Color hungerBackColor = new Color(0.541f, 0.271f, 0.039f, 1f);        // #8A450A
        [SerializeField] private Color hungerWarningBodyColor = new Color(0.878f, 0.263f, 0.094f, 1f); // #E04318
        [SerializeField] private Color hungerWarningSurfaceColor = new Color(1.000f, 0.651f, 0.451f, 1f);
        [SerializeField] private Color hungerWarningBackColor = new Color(0.478f, 0.102f, 0.031f, 1f);

        [SerializeField] private Color thirstBodyColor = new Color(0.102f, 0.525f, 0.659f, 1f);        // #1A86A8
        [SerializeField] private Color thirstSurfaceColor = new Color(0.486f, 0.894f, 0.961f, 1f);     // #7CE4F5
        [SerializeField] private Color thirstBackColor = new Color(0.051f, 0.275f, 0.369f, 1f);        // #0D465E
        [SerializeField] private Color thirstWarningBodyColor = new Color(0.761f, 0.275f, 0.310f, 1f);

        [Header("4. Sanity (Aetherium Vial) & Trauma")]
        [SerializeField] private LiquidWobbleDriver sanityLiquidDriver;
        [SerializeField] private Image sanityFillImage;
        [SerializeField] private CanvasGroup sanityVeinsGroup;
        [SerializeField] private CanvasGroup screenGlitchOverlay;
        [SerializeField] private GameObject traumaLockIcon;
        [SerializeField] private float sanityTraumaThreshold = 30f;

        [Header("Sanity Palette")]
        [SerializeField] private Color sanityNormalBodyColor = new Color(0.537f, 0.204f, 0.855f, 1f);   // #8934DA
        [SerializeField] private Color sanityNormalSurfaceColor = new Color(0.875f, 0.588f, 1.000f, 1f);// #DF96FF
        [SerializeField] private Color sanityNormalBackColor = new Color(0.278f, 0.071f, 0.471f, 1f);   // #471278
        [SerializeField] private Color sanityDarkBodyColor = new Color(0.137f, 0.031f, 0.220f, 1f);     // #230838
        [SerializeField] private Color sanityDarkSurfaceColor = new Color(0.424f, 0.157f, 0.620f, 1f);
        [SerializeField] private Color sanityDarkBackColor = new Color(0.063f, 0.012f, 0.110f, 1f);

        [Header("5. Memory Retention Alert")]
        [SerializeField] private bool enableRetentionAlert = true;
        [SerializeField] private CanvasGroup retentionAlertGroup;
        [SerializeField] private TMP_Text retentionCountText;
        [SerializeField] private float retentionPulseSpeed = 2.5f;

        [Header("Animation & Perlin Shake Settings")]
        [SerializeField] private RectTransform hudShakeContainer;
        [SerializeField] private float liquidLerpSpeed = 6f;
        [SerializeField] private float maxShakeIntensity = 7f;
        [SerializeField] private float shakeFrequency = 24f;

        public event Action<SurvivalStatsData> OnStatsModified;
        public event Action<float> OnRawMeatConsumed;

        private SurvivalStatsData _targetStats = SurvivalStatsData.CreateDefault();
        private bool _hasInitializedDisplay;

        private Vector2 _originalHudPos;
        private Vector2 _originalHungerPos;
        private Vector2 _originalThirstPos;

        private float _displayHealth = 1f;
        private float _displayStamina = 1f;
        private float _displayStaminaCap;
        private float _displayHunger = 1f;
        private float _displayThirst = 1f;
        private float _displaySanity = 1f;

        private float _lastTargetHealth = 100f;
        private int _lastDisplayedRetentionCount = -1;

        public SurvivalStatsData CurrentStats => _targetStats;
        public bool IsRetentionAlertEnabled => enableRetentionAlert;
        public bool IsTraumatized => _targetStats.currentSanity <= sanityTraumaThreshold;
        public float EffectiveMaxStaminaRatio => _targetStats.ComputeEffectiveMaxStaminaRatio(nutritionCapThreshold, minStaminaCapRatio);

        private void Awake()
        {
            if (hudShakeContainer != null) _originalHudPos = hudShakeContainer.anchoredPosition;
            if (hungerContainer != null) _originalHungerPos = hungerContainer.anchoredPosition;
            if (thirstContainer != null) _originalThirstPos = thirstContainer.anchoredPosition;

            if (healthWarningBorder != null) healthWarningBorder.color = new Color(1f, 1f, 1f, 0f);
            if (sanityVeinsGroup != null) sanityVeinsGroup.alpha = 0f;
            if (screenGlitchOverlay != null) screenGlitchOverlay.alpha = 0f;
            if (traumaLockIcon != null) traumaLockIcon.SetActive(false);
            if (retentionAlertGroup != null) retentionAlertGroup.alpha = 0f;
        }

        public void UpdateStats(SurvivalStatsData newStats, bool snapImmediately = false)
        {
            newStats.ClampAll();

            if (_hasInitializedDisplay && newStats.currentHealth < _lastTargetHealth - 0.5f)
            {
                float dropRatio = (_lastTargetHealth - newStats.currentHealth) / Mathf.Max(1f, newStats.maxHealth);
                float dir = UnityEngine.Random.value > 0.5f ? 1f : -1f;
                if (healthLiquidDriver != null)
                    healthLiquidDriver.AddMotionImpulse(dir * Mathf.Lerp(4f, 12f, dropRatio));
            }

            _lastTargetHealth = newStats.currentHealth;
            _targetStats = newStats;

            if (snapImmediately || !_hasInitializedDisplay)
            {
                _displayHealth = _targetStats.HealthNormalized;
                _displayHunger = _targetStats.HungerNormalized;
                _displayThirst = _targetStats.ThirstNormalized;
                _displaySanity = _targetStats.SanityNormalized;

                float maxRatio = EffectiveMaxStaminaRatio;
                _displayStamina = Mathf.Min(_targetStats.StaminaNormalized, maxRatio);
                _displayStaminaCap = 1f - maxRatio;

                _hasInitializedDisplay = true;
                EnsureHealthVisualActive();
                ApplyFillVisuals();
            }
        }

        public void EnsureHealthVisualActive()
        {
            if (healthFillImage != null)
            {
                if (!healthFillImage.gameObject.activeSelf)
                    healthFillImage.gameObject.SetActive(true);
                healthFillImage.enabled = true;
                Color c = healthFillImage.color;
                if (c.a < 0.99f)
                {
                    c.a = 1f;
                    healthFillImage.color = c;
                }
            }
            if (healthLiquidDriver != null)
            {
                healthLiquidDriver.enabled = true;
            }
        }

        public void ConsumeFood(float amount, bool isRawMeat)
        {
            if (amount <= 0f) return;

            SurvivalStatsData updated = _targetStats;
            updated.currentHunger = Mathf.Clamp(updated.currentHunger + amount, 0f, updated.maxHunger);

            if (hungerLiquidDriver != null)
                hungerLiquidDriver.AddMotionImpulse(5.5f);

            if (isRawMeat)
            {
                updated.currentSanity = Mathf.Clamp(updated.currentSanity - rawMeatSanityPenalty, 0f, updated.maxSanity);
                if (sanityLiquidDriver != null)
                    sanityLiquidDriver.AddMotionImpulse(-9f);

                OnRawMeatConsumed?.Invoke(rawMeatSanityPenalty);
            }

            UpdateStats(updated);
            OnStatsModified?.Invoke(_targetStats);
        }

        public void ConsumeWater(float amount)
        {
            if (amount <= 0f) return;

            SurvivalStatsData updated = _targetStats;
            updated.currentThirst = Mathf.Clamp(updated.currentThirst + amount, 0f, updated.maxThirst);
            if (thirstLiquidDriver != null)
                thirstLiquidDriver.AddMotionImpulse(5.5f);

            UpdateStats(updated);
            OnStatsModified?.Invoke(_targetStats);
        }

        public void SetRetentionAlertEnabled(bool isEnabled)
        {
            enableRetentionAlert = isEnabled;
            if (!isEnabled && retentionAlertGroup != null)
                retentionAlertGroup.alpha = 0f;
        }

        public void AddMotionImpulse(float horizontalVelocityOrImpulse)
        {
            if (healthLiquidDriver != null) healthLiquidDriver.AddMotionImpulse(horizontalVelocityOrImpulse);
            if (sanityLiquidDriver != null) sanityLiquidDriver.AddMotionImpulse(horizontalVelocityOrImpulse * 0.85f);
            if (hungerLiquidDriver != null) hungerLiquidDriver.AddMotionImpulse(horizontalVelocityOrImpulse * 0.9f);
            if (thirstLiquidDriver != null) thirstLiquidDriver.AddMotionImpulse(horizontalVelocityOrImpulse * 1.1f);
        }

        public void SetTrainRumble(float intensity)
        {
            if (healthLiquidDriver != null) healthLiquidDriver.SetTrainRumble(intensity);
            if (sanityLiquidDriver != null) sanityLiquidDriver.SetTrainRumble(intensity * 0.8f);
            if (hungerLiquidDriver != null) hungerLiquidDriver.SetTrainRumble(intensity * 0.9f);
            if (thirstLiquidDriver != null) thirstLiquidDriver.SetTrainRumble(intensity * 1.15f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            UpdateLiquidFills(dt);
            UpdateHealthWarnings(dt);
            UpdateNutritionWarnings(dt);
            UpdateSanityEffects(dt);
            UpdateMemoryRetentionAlert(dt);
        }

        private void UpdateLiquidFills(float dt)
        {
            _displayHealth = Mathf.Lerp(_displayHealth, _targetStats.HealthNormalized, dt * liquidLerpSpeed);
            _displayHunger = Mathf.Lerp(_displayHunger, _targetStats.HungerNormalized, dt * liquidLerpSpeed);
            _displayThirst = Mathf.Lerp(_displayThirst, _targetStats.ThirstNormalized, dt * liquidLerpSpeed);

            float effectiveMaxRatio = EffectiveMaxStaminaRatio;
            float targetStaminaNorm = Mathf.Min(_targetStats.StaminaNormalized, effectiveMaxRatio);
            float targetCapRatio = 1f - effectiveMaxRatio;

            _displayStamina = Mathf.Lerp(_displayStamina, targetStaminaNorm, dt * (liquidLerpSpeed * 1.5f));
            _displayStaminaCap = Mathf.Lerp(_displayStaminaCap, targetCapRatio, dt * liquidLerpSpeed);

            _displaySanity = Mathf.Lerp(_displaySanity, _targetStats.SanityNormalized, dt * liquidLerpSpeed);

            ApplyFillVisuals();
        }

        private void ApplyFillVisuals()
        {
            if (healthLiquidDriver != null) healthLiquidDriver.SetFill(_displayHealth);
            else if (healthFillImage != null) healthFillImage.fillAmount = _displayHealth;

            if (hungerLiquidDriver != null) hungerLiquidDriver.SetFill(_displayHunger);
            else if (hungerFillImage != null) hungerFillImage.fillAmount = _displayHunger;

            if (thirstLiquidDriver != null) thirstLiquidDriver.SetFill(_displayThirst);
            else if (thirstFillImage != null) thirstFillImage.fillAmount = _displayThirst;

            if (staminaFillImage != null)
                staminaFillImage.fillAmount = _displayStamina * staminaArcRatio;

            if (staminaCapOverlay != null)
                staminaCapOverlay.fillAmount = _displayStaminaCap * staminaArcRatio;

            if (staminaNeedle != null)
            {
                float angleZ = needleStartAngleZ - (_displayStamina * staminaArcRatio * 360f);
                staminaNeedle.localEulerAngles = new Vector3(0f, 0f, angleZ);
            }

            if (sanityLiquidDriver != null) sanityLiquidDriver.SetFill(_displaySanity);
            else if (sanityFillImage != null) sanityFillImage.fillAmount = _displaySanity;
        }

        private void UpdateHealthWarnings(float dt)
        {
            if (healthWarningBorder == null) return;

            bool hasDanger = _targetStats.isInfected || _targetStats.isInAcidRain;
            if (!hasDanger)
            {
                Color c = healthWarningBorder.color;
                c.a = Mathf.Lerp(c.a, 0f, dt * 8f);
                healthWarningBorder.color = c;
                return;
            }

            Color baseColor;
            if (_targetStats.isInfected && _targetStats.isInAcidRain)
            {
                float blend = (Mathf.Sin(Time.time * 2.5f) + 1f) * 0.5f;
                baseColor = Color.Lerp(infectionColor, acidRainColor, blend);
            }
            else
            {
                baseColor = _targetStats.isInAcidRain ? acidRainColor : infectionColor;
            }

            float pulse = (Mathf.Sin(Time.time * warningPulseSpeed) + 1f) * 0.5f;
            baseColor.a = Mathf.Lerp(0.22f, 0.95f, pulse);
            healthWarningBorder.color = baseColor;
        }

        private void UpdateNutritionWarnings(float dt)
        {
            bool hungerLow = _targetStats.currentHunger < lowNutritionThreshold;
            float hungerSeverity = hungerLow
                ? Mathf.Clamp01(1f - (_targetStats.currentHunger / Mathf.Max(1f, lowNutritionThreshold)))
                : 0f;

            if (hungerContainer != null)
            {
                if (hungerLow)
                {
                    float t = Time.time * lowNutritionShakeFrequency;
                    float amp = lowNutritionShakeIntensity * Mathf.Lerp(0.45f, 1f, hungerSeverity);
                    float ox = (Mathf.PerlinNoise(t, 13.7f) * 2f - 1f) * amp;
                    float oy = (Mathf.PerlinNoise(27.3f, t) * 2f - 1f) * amp;
                    hungerContainer.anchoredPosition = _originalHungerPos + new Vector2(ox, oy);
                }
                else
                {
                    hungerContainer.anchoredPosition = Vector2.Lerp(hungerContainer.anchoredPosition, _originalHungerPos, dt * 10f);
                }
            }

            if (hungerLiquidDriver != null)
            {
                float warnPulse = hungerLow ? Mathf.Lerp(0.4f, 1f, (Mathf.Sin(Time.time * 5.5f) + 1f) * 0.5f) : 0f;
                hungerLiquidDriver.SetLiquidColors(
                    Color.Lerp(hungerBodyColor, hungerWarningBodyColor, warnPulse),
                    Color.Lerp(hungerSurfaceColor, hungerWarningSurfaceColor, warnPulse),
                    Color.Lerp(hungerBackColor, hungerWarningBackColor, warnPulse));
            }

            bool thirstLow = _targetStats.currentThirst < lowNutritionThreshold;
            float thirstSeverity = thirstLow
                ? Mathf.Clamp01(1f - (_targetStats.currentThirst / Mathf.Max(1f, lowNutritionThreshold)))
                : 0f;

            if (thirstContainer != null)
            {
                if (thirstLow)
                {
                    float t = Time.time * (lowNutritionShakeFrequency * 0.95f);
                    float amp = lowNutritionShakeIntensity * Mathf.Lerp(0.4f, 0.95f, thirstSeverity);
                    float ox = (Mathf.PerlinNoise(t + 5.1f, 41.2f) * 2f - 1f) * amp;
                    float oy = (Mathf.PerlinNoise(63.8f, t + 5.1f) * 2f - 1f) * amp;
                    thirstContainer.anchoredPosition = _originalThirstPos + new Vector2(ox, oy);
                }
                else
                {
                    thirstContainer.anchoredPosition = Vector2.Lerp(thirstContainer.anchoredPosition, _originalThirstPos, dt * 10f);
                }
            }

            if (thirstLiquidDriver != null)
            {
                float warnPulse = thirstLow ? Mathf.Lerp(0.25f, 0.7f, (Mathf.Sin(Time.time * 5.0f) + 1f) * 0.5f) : 0f;
                thirstLiquidDriver.SetLiquidColors(
                    Color.Lerp(thirstBodyColor, thirstWarningBodyColor, warnPulse),
                    thirstSurfaceColor,
                    thirstBackColor);
            }
        }

        private void UpdateSanityEffects(float dt)
        {
            bool isTraumatized = _targetStats.currentSanity <= sanityTraumaThreshold;

            if (traumaLockIcon != null && traumaLockIcon.activeSelf != isTraumatized)
                traumaLockIcon.SetActive(isTraumatized);

            float rawRatio = isTraumatized
                ? Mathf.Clamp01(1f - (_targetStats.currentSanity / Mathf.Max(1f, sanityTraumaThreshold)))
                : 0f;
            float traumaIntensity = isTraumatized ? Mathf.Lerp(0.25f, 1f, rawRatio) : 0f;

            if (sanityLiquidDriver != null)
            {
                float darkenT = isTraumatized
                    ? Mathf.Lerp(0.35f, 1f, rawRatio)
                    : Mathf.Clamp01((50f - _targetStats.currentSanity) / 50f) * 0.25f;

                sanityLiquidDriver.SetLiquidColors(
                    Color.Lerp(sanityNormalBodyColor, sanityDarkBodyColor, darkenT),
                    Color.Lerp(sanityNormalSurfaceColor, sanityDarkSurfaceColor, darkenT),
                    Color.Lerp(sanityNormalBackColor, sanityDarkBackColor, darkenT));
            }

            if (sanityVeinsGroup != null)
            {
                float pulse = 0.82f + Mathf.Sin(Time.time * 4.2f) * 0.18f;
                sanityVeinsGroup.alpha = Mathf.Lerp(sanityVeinsGroup.alpha, traumaIntensity * pulse, dt * 4.5f);
            }

            if (screenGlitchOverlay != null)
            {
                float glitchFlicker = UnityEngine.Random.value > 0.92f ? 1.35f : 0.78f;
                screenGlitchOverlay.alpha = Mathf.Lerp(screenGlitchOverlay.alpha, traumaIntensity * 0.55f * glitchFlicker, dt * 8f);
            }

            if (hudShakeContainer != null)
            {
                if (traumaIntensity > 0.01f)
                {
                    float t = Time.time * shakeFrequency;
                    float offsetX = (Mathf.PerlinNoise(t, 0.37f) * 2f - 1f) * maxShakeIntensity * traumaIntensity;
                    float offsetY = (Mathf.PerlinNoise(19.13f, t) * 2f - 1f) * maxShakeIntensity * traumaIntensity;
                    hudShakeContainer.anchoredPosition = _originalHudPos + new Vector2(offsetX, offsetY);
                }
                else
                {
                    hudShakeContainer.anchoredPosition = Vector2.Lerp(hudShakeContainer.anchoredPosition, _originalHudPos, dt * 10f);
                }
            }
        }

        private void UpdateMemoryRetentionAlert(float dt)
        {
            if (retentionAlertGroup == null) return;

            bool shouldShow = enableRetentionAlert && _targetStats.recipesBelowThresholdCount > 0;
            if (!shouldShow)
            {
                retentionAlertGroup.alpha = Mathf.Lerp(retentionAlertGroup.alpha, 0f, dt * 5f);
                return;
            }

            if (retentionCountText != null && _lastDisplayedRetentionCount != _targetStats.recipesBelowThresholdCount)
            {
                _lastDisplayedRetentionCount = _targetStats.recipesBelowThresholdCount;
                retentionCountText.text = _lastDisplayedRetentionCount.ToString();
            }

            float breath = (Mathf.Sin(Time.time * retentionPulseSpeed) + 1f) * 0.5f;
            float targetAlpha = Mathf.Lerp(0.35f, 1f, breath);
            retentionAlertGroup.alpha = Mathf.Lerp(retentionAlertGroup.alpha, targetAlpha, dt * 8f);
        }
    }
}
