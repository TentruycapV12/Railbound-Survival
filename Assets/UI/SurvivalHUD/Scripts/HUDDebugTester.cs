using UnityEngine;

namespace Railbound.UI.SurvivalHUD
{
    /// <summary>
    /// Play-Mode and Inspector testing harness for SurvivalHUDController.
    /// Supports live Inspector sliders, ContextMenu presets, and keyboard hotkeys
    /// to verify every survival mechanic (Health damage, Infection/Acid Rain, Stamina Cap,
    /// Hunger/Thirst low warnings, Raw Meat consumption, Sanity Trauma, and Memory Retention).
    /// </summary>
    public class HUDDebugTester : MonoBehaviour
    {
        [Header("Target HUD")]
        [SerializeField] private SurvivalHUDController hudController;

        [Header("Live Inspector Sliders")]
        [Range(0f, 100f)] [SerializeField] private float health = 72f;
        [Range(0f, 100f)] [SerializeField] private float stamina = 82f;
        [Range(0f, 100f)] [SerializeField] private float hunger = 74f;
        [Range(0f, 100f)] [SerializeField] private float thirst = 78f;
        [Range(0f, 100f)] [SerializeField] private float sanity = 85f;

        [Header("Status Hazards & Knowledge")]
        [SerializeField] private bool isInfected;
        [SerializeField] private bool isInAcidRain;
        [Range(0, 12)] [SerializeField] private int recipesBelowThresholdCount = 0;
        [SerializeField] private bool enableRetentionAlert = true;

        [Header("Locomotive Motion Simulation")]
        [SerializeField] private bool simulateTrainRumble = true;
        [Range(0f, 1f)] [SerializeField] private float trainRumbleIntensity = 0.2f;
        [SerializeField] private float staminaSprintDrainRate = 28f;
        [SerializeField] private float staminaRegenRate = 18f;

        [Header("Controls & On-Screen Legend")]
        [SerializeField] private bool enableHotkeys = true;
        [SerializeField] private bool showHotkeyOverlay = true;

        private bool _isSyncingFromHud;
        private bool _dirty = true;
        private float _joltDirection = 1f;
        private GUIStyle _boxStyle;
        private GUIStyle _labelStyle;

        private void Reset()
        {
            hudController = GetComponent<SurvivalHUDController>();
        }

        private void Awake()
        {
            if (hudController == null)
                hudController = GetComponent<SurvivalHUDController>();
        }

        private void OnEnable()
        {
            if (hudController != null)
                hudController.OnStatsModified += HandleHudStatsModified;
        }

        private void OnDisable()
        {
            if (hudController != null)
                hudController.OnStatsModified -= HandleHudStatsModified;
        }

        private void Start()
        {
            PushStatsToHud(snapImmediately: true);
        }

        private void OnValidate()
        {
            _dirty = true;
            if (Application.isPlaying && hudController != null && !_isSyncingFromHud)
            {
                PushStatsToHud(snapImmediately: false);
            }
        }

        private void Update()
        {
            if (hudController == null) return;

            if (enableHotkeys)
                HandleHotkeys();

            if (_dirty)
                PushStatsToHud(snapImmediately: false);

            hudController.SetTrainRumble(simulateTrainRumble ? trainRumbleIntensity : 0f);
        }

        private void HandleHotkeys()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            // F1: Take 15 Damage
            if (Input.GetKeyDown(KeyCode.F1))
                TestTakeDamage();

            // F2: Heal 20 HP
            if (Input.GetKeyDown(KeyCode.F2))
            {
                health = Mathf.Clamp(health + 20f, 0f, 100f);
                _dirty = true;
            }

            // F3: Toggle Infection (Toxic Green pulse)
            if (Input.GetKeyDown(KeyCode.F3))
            {
                isInfected = !isInfected;
                _dirty = true;
            }

            // F4: Toggle Acid Rain (Acid Yellow pulse)
            if (Input.GetKeyDown(KeyCode.F4))
            {
                isInAcidRain = !isInAcidRain;
                _dirty = true;
            }

            // F5: Trigger Low Hunger & Thirst (<25%) -> Stamina Cap + Bottle Shake
            if (Input.GetKeyDown(KeyCode.F5))
                TestStarveAndDehydrate();

            // F6: Eat Cooked Food + Drink Water
            if (Input.GetKeyDown(KeyCode.F6))
                TestConsumeCookedMeal();

            // F7: Eat Raw Meat (Hunger up, Sanity drops!)
            if (Input.GetKeyDown(KeyCode.F7))
                TestConsumeRawMeat();

            // F8: Trigger Sanity Trauma (<30%)
            if (Input.GetKeyDown(KeyCode.F8))
                TestTriggerSanityTrauma();

            // F9: Recover Sanity
            if (Input.GetKeyDown(KeyCode.F9))
            {
                sanity = 90f;
                _dirty = true;
            }

            // F10: Cycle forgotten recipes count (<30% retention)
            if (Input.GetKeyDown(KeyCode.F10))
            {
                recipesBelowThresholdCount = recipesBelowThresholdCount switch
                {
                    0 => 1,
                    1 => 2,
                    2 => 5,
                    _ => 0
                };
                _dirty = true;
            }

            // F11: Toggle Settings Retention Alert bool
            if (Input.GetKeyDown(KeyCode.F11))
            {
                enableRetentionAlert = !enableRetentionAlert;
                hudController.SetRetentionAlertEnabled(enableRetentionAlert);
                _dirty = true;
            }

            // J: Simulate train rail jolt / dodge slosh
            if (Input.GetKeyDown(KeyCode.J))
                TestTrainJoltImpulse();

            // R: Full Reset
            if (Input.GetKeyDown(KeyCode.R))
                TestResetAllStats();

            // H: Toggle hotkey legend
            if (Input.GetKeyDown(KeyCode.H))
                showHotkeyOverlay = !showHotkeyOverlay;

            // Hold LeftShift or Space: Sprint / Dodge Stamina drain & regen up to Stamina Cap
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.Space))
            {
                stamina = Mathf.Max(0f, stamina - staminaSprintDrainRate * Time.deltaTime);
                hudController.AddMotionImpulse(Mathf.Sin(Time.time * 12f) * 3.5f * Time.deltaTime * 20f);
                _dirty = true;
            }
            else
            {
                float maxAllowedStamina = hudController.EffectiveMaxStaminaRatio * 100f;
                if (stamina < maxAllowedStamina)
                {
                    stamina = Mathf.Min(maxAllowedStamina, stamina + staminaRegenRate * Time.deltaTime);
                    _dirty = true;
                }
            }
#endif
        }

        [ContextMenu("Test: Take 15 Damage (F1)")]
        public void TestTakeDamage()
        {
            health = Mathf.Clamp(health - 15f, 0f, 100f);
            _dirty = true;
            PushStatsToHud(false);
        }

        [ContextMenu("Test: Starve & Dehydrate -> Lock Stamina Cap (F5)")]
        public void TestStarveAndDehydrate()
        {
            hunger = 18f;
            thirst = 20f;
            _dirty = true;
            PushStatsToHud(false);
        }

        [ContextMenu("Test: Consume Cooked Food + Water (F6)")]
        public void TestConsumeCookedMeal()
        {
            if (hudController == null) return;
            hudController.ConsumeFood(25f, isRawMeat: false);
            hudController.ConsumeWater(25f);
        }

        [ContextMenu("Test: Consume Raw Meat (-Sanity) (F7)")]
        public void TestConsumeRawMeat()
        {
            if (hudController == null) return;
            hudController.ConsumeFood(20f, isRawMeat: true);
        }

        [ContextMenu("Test: Trigger Sanity Trauma < 30% (F8)")]
        public void TestTriggerSanityTrauma()
        {
            sanity = 16f;
            _dirty = true;
            PushStatsToHud(false);
        }

        [ContextMenu("Test: Train Rail Jolt Slosh (J)")]
        public void TestTrainJoltImpulse()
        {
            if (hudController == null) return;
            _joltDirection = -_joltDirection;
            hudController.AddMotionImpulse(_joltDirection * 10f);
        }

        [ContextMenu("Test: Reset All Stats (R)")]
        public void TestResetAllStats()
        {
            health = 100f;
            stamina = 100f;
            hunger = 100f;
            thirst = 100f;
            sanity = 100f;
            isInfected = false;
            isInAcidRain = false;
            recipesBelowThresholdCount = 0;
            enableRetentionAlert = true;
            _dirty = true;
            PushStatsToHud(false);
        }

        private void PushStatsToHud(bool snapImmediately)
        {
            if (hudController == null) return;

            hudController.SetRetentionAlertEnabled(enableRetentionAlert);

            var data = new SurvivalStatsData
            {
                currentHealth = health,
                maxHealth = 100f,
                currentStamina = stamina,
                maxStamina = 100f,
                currentHunger = hunger,
                maxHunger = 100f,
                currentThirst = thirst,
                maxThirst = 100f,
                currentSanity = sanity,
                maxSanity = 100f,
                isInfected = isInfected,
                isInAcidRain = isInAcidRain,
                recipesBelowThresholdCount = recipesBelowThresholdCount
            };

            hudController.UpdateStats(data, snapImmediately);
            _dirty = false;
        }

        private void HandleHudStatsModified(SurvivalStatsData updated)
        {
            _isSyncingFromHud = true;
            health = updated.currentHealth;
            stamina = updated.currentStamina;
            hunger = updated.currentHunger;
            thirst = updated.currentThirst;
            sanity = updated.currentSanity;
            isInfected = updated.isInfected;
            isInAcidRain = updated.isInAcidRain;
            recipesBelowThresholdCount = updated.recipesBelowThresholdCount;
            _isSyncingFromHud = false;
        }

        private void OnGUI()
        {
            if (!showHotkeyOverlay || hudController == null) return;

            if (_boxStyle == null)
            {
                _boxStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.UpperLeft,
                    padding = new RectOffset(10, 10, 8, 8)
                };
                _labelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    richText = true
                };
                _labelStyle.normal.textColor = new Color(0.92f, 0.89f, 0.82f, 1f);
            }

            const float width = 340f;
            const float height = 278f;
            Rect rect = new Rect(Screen.width - width - 16f, 16f, width, height);

            GUI.color = new Color(0.08f, 0.07f, 0.06f, 0.84f);
            GUI.Box(rect, GUIContent.none, _boxStyle);
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, rect.height - 16f));
            GUILayout.Label("<b><color=#E0C37B>RAILBOUND SURVIVAL HUD — DEBUG TESTER</color></b>", _labelStyle);
            GUILayout.Label($"HP: {health:0} | STM: {stamina:0} (Cap: {hudController.EffectiveMaxStaminaRatio * 100f:0}%)", _labelStyle);
            GUILayout.Label($"HNG: {hunger:0} | THR: {thirst:0} | SAN: {sanity:0} | Mem<30%: {recipesBelowThresholdCount}", _labelStyle);
            GUILayout.Space(4f);
            GUILayout.Label("<b>[F1 / F2]</b> Damage -15 / Heal +20", _labelStyle);
            GUILayout.Label($"<b>[F3]</b> Toggle Infection ({(isInfected ? "<color=#6BD632>ON</color>" : "OFF")})", _labelStyle);
            GUILayout.Label($"<b>[F4]</b> Toggle Acid Rain ({(isInAcidRain ? "<color=#D9E61A>ON</color>" : "OFF")})", _labelStyle);
            GUILayout.Label("<b>[F5]</b> Starve/Dehydrate (20% -> Lock Stamina Cap)", _labelStyle);
            GUILayout.Label("<b>[F6]</b> Eat Cooked Food & Drink Water (+25)", _labelStyle);
            GUILayout.Label("<b>[F7]</b> Eat Raw Meat (+20 Hunger, -15 Sanity)", _labelStyle);
            GUILayout.Label("<b>[F8 / F9]</b> Sanity Trauma (16%) / Recover (90%)", _labelStyle);
            GUILayout.Label($"<b>[F10 / F11]</b> Cycle Retention ({recipesBelowThresholdCount}) / Setting ({(enableRetentionAlert ? "ON" : "OFF")})", _labelStyle);
            GUILayout.Label("<b>[Shift/Space]</b> Drain Stamina   <b>[J]</b> Train Jolt   <b>[R]</b> Reset   <b>[H]</b> Hide", _labelStyle);
            GUILayout.EndArea();
        }
    }
}
