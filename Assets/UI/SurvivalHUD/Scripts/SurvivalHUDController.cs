using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Railbound.UI.SurvivalHUD
{
    /// <summary>
    /// Master controller for the Railbound Survival bottom-left Industrial Bio-Horror HUD.
    /// Coordinates smooth liquid interpolation, steam-pressure Stamina Cap locking,
    /// Infection/Acid Rain border warnings, Hunger/Thirst low-threshold alerts and raw-meat
    /// consumption, Sanity trauma effects (lock icon, veins, screen glitch, Perlin shake),
    /// and the toggleable Memory Retention breathing pulse alert.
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
        [SerializeField] private float staminaArcRatio = 0.75f; // 270 / 360 degrees
        [SerializeField] private float needleStartAngleZ = 195f; // 5:30 o'clock, matching Origin360.Bottom + 15° Z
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
        [SerializeField] private Color hungerBodyColor = new Color(0.875f, 0.522f, 0.090f, 1f);        // #DF8517 Warm Amber
        [SerializeField] private Color hungerSurfaceColor = new Color(1.000f, 0.851f, 0.573f, 1f);     // #FFD992 Golden Foam
        [SerializeField] private Color hungerBackColor = new Color(0.541f, 0.271f, 0.039f, 1f);        // #8A450A Burnt Amber
        [SerializeField] private Color hungerWarningBodyColor = new Color(0.878f, 0.263f, 0.094f, 1f); // #E04318 Urgent Alert
        [SerializeField] private Color hungerWarningSurfaceColor = new Color(1.000f, 0.651f, 0.451f, 1f);
        [SerializeField] private Color hungerWarningBackColor = new Color(0.478f, 0.102f, 0.031f, 1f);

        [SerializeField] private Color thirstBodyColor = new Color(0.102f, 0.525f, 0.659f, 1f);        // #1A86A8 Ocean Blue
        [SerializeField] private Color thirstSurfaceColor = new Color(0.486f, 0.894f, 0.961f, 1f);     // #7CE4F5 Cyan Foam
        [SerializeField] private Color thirstBackColor = new Color(0.051f, 0.275f, 0.369f, 1f);        // #0D465E Deep Sea
        [SerializeField] private Color thirstWarningBodyColor = new Color(0.761f, 0.275f, 0.310f, 1f); // Dehydration Alert Tint

        [Header("4. Sanity (Aetherium Vial) & Trauma")]
        [SerializeField] private LiquidWobbleDriver sanityLiquidDriver;
        [SerializeField] private Image sanityFillImage;
        [SerializeField] private CanvasGroup sanityVeinsGroup;
        [SerializeField] private CanvasGroup screenGlitchOverlay;
        [SerializeField] private GameObject traumaLockIcon;
        [SerializeField] private float sanityTraumaThreshold = 30f;

        [Header("Sanity Palette")]
        [SerializeField] private Color sanityNormalBodyColor = new Color(0.537f, 0.204f, 0.855f, 1f);   // #8934DA Aetherium Violet
        [SerializeField] private Color sanityNormalSurfaceColor = new Color(0.875f, 0.588f, 1.000f, 1f);// #DF96FF Amethyst Rim
        [SerializeField] private Color sanityNormalBackColor = new Color(0.278f, 0.071f, 0.471f, 1f);   // #471278 Royal Violet
        [SerializeField] private Color sanityDarkBodyColor = new Color(0.137f, 0.031f, 0.220f, 1f);     // #230838 Corrupted Violet-Black
        [SerializeField] private Color sanityDarkSurfaceColor = new Color(0.424f, 0.157f, 0.620f, 1f);
        [SerializeField] private Color sanityDarkBackColor = new Color(0.063f, 0.012f, 0.110f, 1f);

        [Header("5. Memory Retention Alert")]
        [Tooltip("Toggleable from Game Settings to hide/show the recipe retention reminder.")]
        [SerializeField] private bool enableRetentionAlert = true;
        [SerializeField] private CanvasGroup retentionAlertGroup;
        [SerializeField] private TMP_Text retentionCountText;
        [SerializeField] private float retentionPulseSpeed = 2.5f;

        [Header("Animation & Perlin Shake Settings")]
        [SerializeField] private RectTransform hudShakeContainer;
        [SerializeField] private float liquidLerpSpeed = 6f;
        [SerializeField] private float maxShakeIntensity = 7f;
        [SerializeField] private float shakeFrequency = 24f;

        /// <summary>Fired when HUD helper methods (such as ConsumeFood) mutate stats locally.</summary>
        public event Action<SurvivalStatsData> OnStatsModified;

        /// <summary>Fired when raw meat is consumed, passing the applied Sanity penalty.</summary>
        public event Action<float> OnRawMeatConsumed;

        private SurvivalStatsData _targetStats = SurvivalStatsData.CreateDefault();
        private bool _hasInitializedDisplay;

        private Vector2 _originalHudPos;
        private Vector2 _originalHungerPos;
        private Vector2 _originalThirstPos;

        // Smoothed display values (0..1)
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
            if (hudShakeContainer != null)
                _originalHudPos = hudShakeContainer.anchoredPosition;

            if (hungerContainer != null)
                _originalHungerPos = hungerContainer.anchoredPosition;

            if (thirstContainer != null)
                _originalThirstPos = thirstContainer.anchoredPosition;

            // Default hidden states before first stats packet arrives
            if (healthWarningBorder != null)
                healthWarningBorder.color = new Color(1f, 1f, 1f, 0f);

            if (sanityVeinsGroup != null)
                sanityVeinsGroup.alpha = 0f;

            if (screenGlitchOverlay != null)
                screenGlitchOverlay.alpha = 0f;

            if (traumaLockIcon != null)
                traumaLockIcon.SetActive(false);

            if (retentionAlertGroup != null)
                retentionAlertGroup.alpha = 0f;
        }

        /// <summary>
        /// Feeds a new SurvivalStatsData snapshot from PlayerStats or NetworkVariable callback.
        /// </summary>
        public void UpdateStats(SurvivalStatsData newStats, bool snapImmediately = false)
        {
            newStats.ClampAll();

            // Inject an organic slosh impulse whenever Health drops noticeably (damage hit)
            if (_hasInitializedDisplay && newStats.currentHealth < _lastTargetHealth - 0.5f)
            {
                float dropRatio = (_lastTargetHealth - newStats.currentHealth) / Mathf.Max(1f, newStats.maxHealth);
                float dir = (UnityEngine.Random.value > 0.5f ? 1f : -1f);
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
                ApplyFillVisuals();
            }
        }

        /// <summary>
        /// Convenience bridge for integrating with existing PlayerStats/EventBus float tuples.
        /// </summary>
        public void ApplyPlayerStats(
            float health, float maxHealth,
            float stamina, float maxStamina,
            float hunger, float thirst,
            float sanity)
        {
            SurvivalStatsData stats = _targetStats;
            stats.currentHealth = health;
            stats.maxHealth = maxHealth;
            stats.currentStamina = stamina;
            stats.maxStamina = maxStamina;
            stats.currentHunger = hunger;
            stats.currentThirst = thirst;
            stats.currentSanity = sanity;
            UpdateStats(stats);
        }

        /// <summary>
        /// Consumes food to restore Hunger. Eating raw meat reduces Sanity and triggers
        /// a visceral Aetherium vial jolt.
        /// </summary>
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

        /// <summary>
        /// Restores Thirst and adds a gentle slosh impulse to the water bottle.
        /// </summary>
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

        /// <summary>
        /// Toggles the Memory Retention reminder alert (intended for the Settings menu).
        /// </summary>
        public void SetRetentionAlertEnabled(bool isEnabled)
        {
            enableRetentionAlert = isEnabled;
            if (!isEnabled && retentionAlertGroup != null)
                retentionAlertGroup.alpha = 0f;
        }

        /// <summary>
        /// Broadcasts horizontal player acceleration, dodge impulses, or train jolts
        /// to all glass liquid vessels in the HUD.
        /// </summary>
        public void AddMotionImpulse(float horizontalVelocityOrImpulse)
        {
            if (healthLiquidDriver != null) healthLiquidDriver.AddMotionImpulse(horizontalVelocityOrImpulse);
            if (sanityLiquidDriver != null) sanityLiquidDriver.AddMotionImpulse(horizontalVelocityOrImpulse * 0.85f);
            if (hungerLiquidDriver != null) hungerLiquidDriver.AddMotionImpulse(horizontalVelocityOrImpulse * 0.9f);
            if (thirstLiquidDriver != null) thirstLiquidDriver.AddMotionImpulse(horizontalVelocityOrImpulse * 1.1f);
        }

        /// <summary>
        /// Sets continuous ambient rail vibration on all liquid containers while the train moves.
        /// </summary>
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
            // 1. Health
            float targetHealthNorm = _targetStats.HealthNormalized;
            _displayHealth = Mathf.Lerp(_displayHealth, targetHealthNorm, dt * liquidLerpSpeed);

            // 2. Hunger & Thirst
            float targetHungerNorm = _targetStats.HungerNormalized;
            float targetThirstNorm = _targetStats.ThirstNormalized;
            _displayHunger = Mathf.Lerp(_displayHunger, targetHungerNorm, dt * liquidLerpSpeed);
            _displayThirst = Mathf.Lerp(_displayThirst, targetThirstNorm, dt * liquidLerpSpeed);

            // 3. Stamina & Nutrition-based Stamina Cap
            float effectiveMaxRatio = EffectiveMaxStaminaRatio;
            float targetStaminaNorm = Mathf.Min(_targetStats.StaminaNormalized, effectiveMaxRatio);
            float targetCapRatio = 1f - effectiveMaxRatio;

            _displayStamina = Mathf.Lerp(_displayStamina, targetStaminaNorm, dt * (liquidLerpSpeed * 1.5f));
            _displayStaminaCap = Mathf.Lerp(_displayStaminaCap, targetCapRatio, dt * liquidLerpSpeed);

            // 4. Sanity
            float targetSanityNorm = _targetStats.SanityNormalized;
            _displaySanity = Mathf.Lerp(_displaySanity, targetSanityNorm, dt * liquidLerpSpeed);

            ApplyFillVisuals();
        }

        private void ApplyFillVisuals()
        {
            // Health
            if (healthLiquidDriver != null)
                healthLiquidDriver.SetFill(_displayHealth);
            else if (healthFillImage != null)
                healthFillImage.fillAmount = _displayHealth;

            // Hunger
            if (hungerLiquidDriver != null)
                hungerLiquidDriver.SetFill(_displayHunger);
            else if (hungerFillImage != null)
                hungerFillImage.fillAmount = _displayHunger;

            // Thirst
            if (thirstLiquidDriver != null)
                thirstLiquidDriver.SetFill(_displayThirst);
            else if (thirstFillImage != null)
                thirstFillImage.fillAmount = _displayThirst;

            // Stamina 270° arc & reverse Stamina Cap overlay
            if (staminaFillImage != null)
                staminaFillImage.fillAmount = _displayStamina * staminaArcRatio;

            if (staminaCapOverlay != null)
                staminaCapOverlay.fillAmount = _displayStaminaCap * staminaArcRatio;

            // Rotating brass gauge needle aligned with the tip of the Stamina arc
            if (staminaNeedle != null)
            {
                float angleZ = needleStartAngleZ - (_displayStamina * staminaArcRatio * 360f);
                staminaNeedle.localEulerAngles = new Vector3(0f, 0f, angleZ);
            }

            // Sanity
            if (sanityLiquidDriver != null)
                sanityLiquidDriver.SetFill(_displaySanity);
            else if (sanityFillImage != null)
                sanityFillImage.fillAmount = _displaySanity;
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
                // Alternate smoothly between Toxic Green and Acid Yellow when both hazards apply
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
            // Hunger warning below 25%: gentle Perlin shake + urgent amber-red color pulse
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
                Color body = Color.Lerp(hungerBodyColor, hungerWarningBodyColor, warnPulse);
                Color surf = Color.Lerp(hungerSurfaceColor, hungerWarningSurfaceColor, warnPulse);
                Color back = Color.Lerp(hungerBackColor, hungerWarningBackColor, warnPulse);
                hungerLiquidDriver.SetLiquidColors(body, surf, back);
            }

            // Thirst warning below 25%: subtle shake + dehydration tint pulse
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
                Color body = Color.Lerp(thirstBodyColor, thirstWarningBodyColor, warnPulse);
                thirstLiquidDriver.SetLiquidColors(body, thirstSurfaceColor, thirstBackColor);
            }
        }

        private void UpdateSanityEffects(float dt)
        {
            bool isTraumatized = _targetStats.currentSanity <= sanityTraumaThreshold;

            // 1. Toggle Trauma Lock icon (temporary inability to read complex books/blueprints)
            if (traumaLockIcon != null && traumaLockIcon.activeSelf != isTraumatized)
                traumaLockIcon.SetActive(isTraumatized);

            // 2. Compute trauma intensity (0 above 30%, ramps from 0.25 at 30% up to 1.0 at 0%)
            float rawRatio = isTraumatized
                ? Mathf.Clamp01(1f - (_targetStats.currentSanity / Mathf.Max(1f, sanityTraumaThreshold)))
                : 0f;
            float traumaIntensity = isTraumatized ? Mathf.Lerp(0.25f, 1f, rawRatio) : 0f;

            // 3. Darken Aetherium violet crystal liquid toward violet-black as Sanity falls
            if (sanityLiquidDriver != null)
            {
                float darkenT = isTraumatized ? Mathf.Lerp(0.35f, 1f, rawRatio) : Mathf.Clamp01((50f - _targetStats.currentSanity) / 50f) * 0.25f;
                Color body = Color.Lerp(sanityNormalBodyColor, sanityDarkBodyColor, darkenT);
                Color surf = Color.Lerp(sanityNormalSurfaceColor, sanityDarkSurfaceColor, darkenT);
                Color back = Color.Lerp(sanityNormalBackColor, sanityDarkBackColor, darkenT);
                sanityLiquidDriver.SetLiquidColors(body, surf, back);
            }

            // 4. Creeping bio-horror veins on HUD
            if (sanityVeinsGroup != null)
            {
                float pulse = 0.82f + Mathf.Sin(Time.time * 4.2f) * 0.18f;
                float targetVeinsAlpha = traumaIntensity * pulse;
                sanityVeinsGroup.alpha = Mathf.Lerp(sanityVeinsGroup.alpha, targetVeinsAlpha, dt * 4.5f);
            }

            // 5. Full-screen peripheral veins/noise dread overlay
            if (screenGlitchOverlay != null)
            {
                float glitchFlicker = UnityEngine.Random.value > 0.92f ? 1.35f : 0.78f;
                float targetScreenAlpha = traumaIntensity * 0.55f * glitchFlicker;
                screenGlitchOverlay.alpha = Mathf.Lerp(screenGlitchOverlay.alpha, targetScreenAlpha, dt * 8f);
            }

            // 6. Perlin Noise panic tremor across entire HUD cluster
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

            // Slow breathing pulse so the reminder is noticeable yet non-intrusive
            float breath = (Mathf.Sin(Time.time * retentionPulseSpeed) + 1f) * 0.5f;
            float targetAlpha = Mathf.Lerp(0.35f, 1f, breath);
            retentionAlertGroup.alpha = Mathf.Lerp(retentionAlertGroup.alpha, targetAlpha, dt * 8f);
        }
    }
}
