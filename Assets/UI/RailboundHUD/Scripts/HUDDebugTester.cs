using UnityEngine;

namespace Railbound.UI.RailboundHUD
{
    /// <summary>
    /// Unified Inspector + Play Mode debug tester for both SurvivalHUDController
    /// and HotbarController (1–9). Pre-loads 6 authentic Railbound sample items
    /// (Bloody Scrap Axe, 2-Shell Shotgun, Roasted Meat x3, Water Canteen,
    /// Aetherium Crystal, Survival Notebook) and binds non-conflicting hotkeys.
    /// </summary>
    public class HUDDebugTester : MonoBehaviour
    {
        [Header("Target Controllers")]
        [SerializeField] private SurvivalHUDController hudController;
        [SerializeField] private HotbarController hotbarController;

        [Header("Sample Item Icons (Auto-Wired by RailboundHUDBuilder)")]
        [SerializeField] private Sprite sampleAxeIcon;
        [SerializeField] private Sprite sampleShotgunIcon;
        [SerializeField] private Sprite sampleCookedMeatIcon;
        [SerializeField] private Sprite sampleCanteenIcon;
        [SerializeField] private Sprite sampleAetheriumIcon;
        [SerializeField] private Sprite sampleNotebookIcon;
        [SerializeField] private bool populateSampleHotbarOnStart = true;

        [Header("Live Survival Sliders")]
        [Range(0f, 100f)] [SerializeField] private float health = 72f;
        [Range(0f, 100f)] [SerializeField] private float stamina = 82f;
        [Range(0f, 100f)] [SerializeField] private float hunger = 74f;
        [Range(0f, 100f)] [SerializeField] private float thirst = 78f;
        [Range(0f, 100f)] [SerializeField] private float sanity = 85f;

        [Header("Hazards & Knowledge")]
        [SerializeField] private bool isInfected;
        [SerializeField] private bool isInAcidRain;
        [Range(0, 12)] [SerializeField] private int recipesBelowThresholdCount = 2;
        [SerializeField] private bool enableRetentionAlert = true;

        [Header("Locomotive Motion Simulation")]
        [SerializeField] private bool simulateTrainRumble = true;
        [Range(0f, 1f)] [SerializeField] private float trainRumbleIntensity = 0.2f;
        [SerializeField] private float staminaSprintDrainRate = 28f;
        [SerializeField] private float staminaRegenRate = 18f;

        [Header("Controls & On-Screen Legend")]
        [SerializeField] private bool enableHotkeys = false;
        [SerializeField] private bool showHotkeyOverlay = false;

        public Sprite SampleAxeIcon => sampleAxeIcon;
        public Sprite SampleShotgunIcon => sampleShotgunIcon;
        public Sprite SampleCookedMeatIcon => sampleCookedMeatIcon;
        public Sprite SampleCanteenIcon => sampleCanteenIcon;
        public Sprite SampleAetheriumIcon => sampleAetheriumIcon;
        public Sprite SampleNotebookIcon => sampleNotebookIcon;

        private bool _isSyncingFromHud;
        private bool _dirty = true;
        private float _joltDirection = 1f;
        private string _lastActionFeedback = string.Empty;
        private GUIStyle _boxStyle;
        private GUIStyle _labelStyle;

        private void Awake()
        {
            if (hudController == null)
                hudController = GetComponentInChildren<SurvivalHUDController>();
            if (hotbarController == null)
                hotbarController = GetComponentInChildren<HotbarController>();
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
            // When the real gameplay HUD bridge is present, yield control to real PlayerStats & Inventory
            if (GetComponent<TrainSimulator.UI.RailboundHUDBridge>() != null)
            {
                enableHotkeys = false;
                populateSampleHotbarOnStart = false;
                enabled = false;
                return;
            }

            PushStatsToHud(snapImmediately: true);

            if (populateSampleHotbarOnStart && hotbarController != null)
                PopulateSampleHotbarItems();
        }

        private void OnValidate()
        {
            _dirty = true;
            if (Application.isPlaying && hudController != null && !_isSyncingFromHud)
                PushStatsToHud(snapImmediately: false);
        }

        private void Update()
        {
            if (TrainSimulator.UI.RailboundHUDBridge.Instance != null)
            {
                enabled = false;
                return;
            }
            if (hudController == null) return;

            if (enableHotkeys)
                HandleHotkeys();

            if (_dirty)
                PushStatsToHud(snapImmediately: false);

            hudController.SetTrainRumble(simulateTrainRumble ? trainRumbleIntensity : 0f);
        }

        [ContextMenu("Hotbar: Populate 6 Sample Items")]
        public void PopulateSampleHotbarItems()
        {
            if (hotbarController == null) return;

            for (int i = 0; i < HotbarController.SlotCount; i++)
                hotbarController.ClearSlot(i);

            // Slot 1: Bloody Scrap Axe (low red durability + monster blood stain)
            hotbarController.SetSlotItem(0, new HotbarItemData
            {
                itemId = "axe_scrap",
                displayName = "Rìu Phế Liệu",
                icon = sampleAxeIcon,
                stackCount = 1,
                maxStack = 1,
                hasDurability = true,
                currentDurability = 26f,
                maxDurability = 100f,
                isBloodStained = true,
                showCountWhenSingle = false
            });

            // Slot 2: Double-Barrel Shotgun (2 shells, high durability)
            hotbarController.SetSlotItem(1, new HotbarItemData
            {
                itemId = "shotgun_double",
                displayName = "Shotgun Hai Nòng",
                icon = sampleShotgunIcon,
                stackCount = 2,
                maxStack = 2,
                hasDurability = true,
                currentDurability = 82f,
                maxDurability = 100f,
                isBloodStained = false,
                showCountWhenSingle = true
            });

            // Slot 3: Roasted Meat x3
            hotbarController.SetSlotItem(2, new HotbarItemData
            {
                itemId = "meat_cooked",
                displayName = "Thịt Nướng",
                icon = sampleCookedMeatIcon,
                stackCount = 3,
                maxStack = 10,
                hasDurability = false,
                isBloodStained = false
            });

            // Slot 4: Filtered Water Canteen
            hotbarController.SetSlotItem(3, new HotbarItemData
            {
                itemId = "canteen_water",
                displayName = "Bi Đông Nước",
                icon = sampleCanteenIcon,
                stackCount = 1,
                maxStack = 1,
                hasDurability = false,
                isBloodStained = false
            });

            // Slot 5: Aetherium Crystal (Huyết Tinh Thạch)
            hotbarController.SetSlotItem(4, new HotbarItemData
            {
                itemId = "aetherium_crystal",
                displayName = "Huyết Tinh Thạch",
                icon = sampleAetheriumIcon,
                stackCount = 1,
                maxStack = 5,
                hasDurability = false,
                isBloodStained = false
            });

            // Slot 6: Survival Notebook (Sổ tay sinh tồn)
            hotbarController.SetSlotItem(5, new HotbarItemData
            {
                itemId = "survival_notebook",
                displayName = "Sổ Tay Sinh Tồn",
                icon = sampleNotebookIcon,
                stackCount = 1,
                maxStack = 1,
                hasDurability = false,
                isBloodStained = false
            });

            hotbarController.SelectSlot(0, playSound: false, showName: true, snapOverlay: true);
        }

        private void HandleHotkeys()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F1)) TestTakeDamage();
            if (Input.GetKeyDown(KeyCode.F2)) { health = Mathf.Clamp(health + 20f, 0f, 100f); _dirty = true; }
            if (Input.GetKeyDown(KeyCode.F3)) { isInfected = !isInfected; _dirty = true; }
            if (Input.GetKeyDown(KeyCode.F4)) { isInAcidRain = !isInAcidRain; _dirty = true; }
            if (Input.GetKeyDown(KeyCode.F5)) TestStarveAndDehydrate();
            if (Input.GetKeyDown(KeyCode.F6)) TestConsumeCookedMeal();
            if (Input.GetKeyDown(KeyCode.F7)) TestConsumeRawMeat();
            if (Input.GetKeyDown(KeyCode.F8)) TestTriggerSanityTrauma();
            if (Input.GetKeyDown(KeyCode.F9)) { sanity = 90f; _dirty = true; }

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

            if (Input.GetKeyDown(KeyCode.F11))
            {
                enableRetentionAlert = !enableRetentionAlert;
                hudController.SetRetentionAlertEnabled(enableRetentionAlert);
                _dirty = true;
            }

            // Hotbar debug actions (non-conflicting with 1–9 and scroll wheel)
            if (Input.GetKeyDown(KeyCode.U)) TestUseSelectedHotbarItem();
            if (Input.GetKeyDown(KeyCode.B)) TestToggleSelectedBloodStain();
            if (Input.GetKeyDown(KeyCode.V)) TestDamageSelectedDurability();

            if (Input.GetKeyDown(KeyCode.J)) TestTrainJoltImpulse();
            if (Input.GetKeyDown(KeyCode.R)) TestResetAll();
            if (Input.GetKeyDown(KeyCode.H)) showHotkeyOverlay = !showHotkeyOverlay;

            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.Space))
            {
                stamina = Mathf.Max(0f, stamina - staminaSprintDrainRate * Time.deltaTime);
                hudController.AddMotionImpulse(Mathf.Sin(Time.time * 12f) * 70f * Time.deltaTime);
                _dirty = true;
            }
            else
            {
                float maxAllowed = hudController.EffectiveMaxStaminaRatio * 100f;
                if (stamina < maxAllowed)
                {
                    stamina = Mathf.Min(maxAllowed, stamina + staminaRegenRate * Time.deltaTime);
                    _dirty = true;
                }
            }
#endif
        }

        [ContextMenu("Survival: Take 15 Damage (F1)")]
        public void TestTakeDamage()
        {
            health = Mathf.Clamp(health - 15f, 0f, 100f);
            _dirty = true;
            PushStatsToHud(false);
        }

        [ContextMenu("Survival: Starve & Dehydrate -> Lock Stamina Cap (F5)")]
        public void TestStarveAndDehydrate()
        {
            hunger = 18f;
            thirst = 20f;
            _dirty = true;
            PushStatsToHud(false);
        }

        [ContextMenu("Survival: Eat Cooked Meal + Water (F6)")]
        public void TestConsumeCookedMeal()
        {
            if (hudController == null) return;
            hudController.ConsumeFood(25f, isRawMeat: false);
            hudController.ConsumeWater(25f);
        }

        [ContextMenu("Survival: Eat Raw Meat (-Sanity) (F7)")]
        public void TestConsumeRawMeat()
        {
            if (hudController == null) return;
            hudController.ConsumeFood(20f, isRawMeat: true);
        }

        [ContextMenu("Survival: Trigger Sanity Trauma < 30% (F8)")]
        public void TestTriggerSanityTrauma()
        {
            sanity = 16f;
            _dirty = true;
            PushStatsToHud(false);
        }

        [ContextMenu("Hotbar: Use Active Slot Item (U)")]
        public void TestUseSelectedHotbarItem()
        {
            if (hotbarController == null || hudController == null) return;

            int idx = hotbarController.SelectedIndex;
            HotbarItemData item = hotbarController.SelectedItem;
            if (item.IsEmpty)
            {
                _lastActionFeedback = $"Ô {idx + 1} đang trống.";
                return;
            }

            switch (item.itemId)
            {
                case "axe_scrap":
                    hotbarController.ModifySlotDurability(idx, -12f);
                    hudController.AddMotionImpulse(8f);
                    _lastActionFeedback = "Vung Rìu (-12 độ bền)";
                    break;

                case "shotgun_double":
                    if (item.stackCount > 0)
                    {
                        hotbarController.ModifySlotDurability(idx, -6f);
                        hotbarController.ConsumeStack(idx, 1);
                        hudController.AddMotionImpulse(-12f);
                        _lastActionFeedback = "Bắn Shotgun (-1 đạn)";
                    }
                    break;

                case "meat_cooked":
                    hudController.ConsumeFood(25f, isRawMeat: false);
                    hotbarController.ConsumeStack(idx, 1);
                    _lastActionFeedback = "Ăn Thịt Nướng (+25 Đói)";
                    break;

                case "canteen_water":
                    hudController.ConsumeWater(30f);
                    _lastActionFeedback = "Uống nước từ Bi đông (+30 Khát)";
                    break;

                case "aetherium_crystal":
                    sanity = Mathf.Clamp(sanity + 22f, 0f, 100f);
                    _dirty = true;
                    _lastActionFeedback = "Hấp thụ Huyết Tinh Thạch (+22 Sanity)";
                    break;

                case "survival_notebook":
                    if (hudController.IsTraumatized)
                    {
                        _lastActionFeedback = "<color=#E06C75>Sang chấn! Không thể đọc Sổ tay (<30% Sanity)</color>";
                    }
                    else
                    {
                        recipesBelowThresholdCount = 0;
                        _dirty = true;
                        _lastActionFeedback = "Ôn tập Sổ tay (Khôi phục độ nhớ công thức)";
                    }
                    break;

                default:
                    _lastActionFeedback = $"Sử dụng {item.displayName}";
                    break;
            }
        }

        [ContextMenu("Hotbar: Toggle Blood Stain on Active Slot (B)")]
        public void TestToggleSelectedBloodStain()
        {
            if (hotbarController == null) return;
            int idx = hotbarController.SelectedIndex;
            HotbarItemData item = hotbarController.SelectedItem;
            if (item.IsEmpty) return;

            bool nextState = !item.isBloodStained;
            hotbarController.SetSlotBloodStained(idx, nextState);
            _lastActionFeedback = nextState ? $"{item.displayName}: Dính máu quái!" : $"{item.displayName}: Đã vệ sinh sạch.";
        }

        [ContextMenu("Hotbar: Damage Active Slot Durability -18 (V)")]
        public void TestDamageSelectedDurability()
        {
            if (hotbarController == null) return;
            hotbarController.ModifySlotDurability(hotbarController.SelectedIndex, -18f);
        }

        [ContextMenu("Survival: Train Rail Jolt Slosh (J)")]
        public void TestTrainJoltImpulse()
        {
            if (hudController == null) return;
            _joltDirection = -_joltDirection;
            hudController.AddMotionImpulse(_joltDirection * 10f);
        }

        [ContextMenu("Reset All Stats & Hotbar (R)")]
        public void TestResetAll()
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
            _lastActionFeedback = "Đã reset toàn bộ HUD & Hotbar.";
            _dirty = true;
            PushStatsToHud(false);
            PopulateSampleHotbarItems();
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

            const float width = 368f;
            const float height = 342f;
            // Positioned bottom-right so it never covers the top-right 5-Player Co-op Lobby UI
            Rect rect = new Rect(Screen.width - width - 16f, Screen.height - height - 16f, width, height);

            GUI.color = new Color(0.08f, 0.08f, 0.07f, 0.85f);
            GUI.Box(rect, GUIContent.none, _boxStyle);
            GUI.color = Color.white;

            string activeSlotName = hotbarController != null && !hotbarController.SelectedItem.IsEmpty
                ? $"#{hotbarController.SelectedIndex + 1} {hotbarController.SelectedItem.displayName}"
                : $"#{(hotbarController != null ? hotbarController.SelectedIndex + 1 : 1)} (Trống)";

            GUILayout.BeginArea(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, rect.height - 16f));
            GUILayout.Label("<b><color=#ECD794>RAILBOUND COMPLETE HUD — DEBUG TESTER</color></b>", _labelStyle);
            GUILayout.Label($"HP: {health:0} | STM: {stamina:0} (Cap: {hudController.EffectiveMaxStaminaRatio * 100f:0}%) | HNG: {hunger:0} | THR: {thirst:0}", _labelStyle);
            GUILayout.Label($"SAN: {sanity:0} | Mem<30%: {recipesBelowThresholdCount} | Hotbar: <b>{activeSlotName}</b>", _labelStyle);
            GUILayout.Space(4f);
            GUILayout.Label("<b>[1–9 / Scroll]</b> Đổi ô Hotbar   <b>[U]</b> Dùng vật phẩm ô đang cầm", _labelStyle);
            GUILayout.Label("<b>[B]</b> Dính/Rửa máu vũ khí   <b>[V]</b> Giảm độ bền -18", _labelStyle);
            GUILayout.Label("<b>[F1 / F2]</b> Mất 15 HP / Hồi 20 HP", _labelStyle);
            GUILayout.Label($"<b>[F3]</b> Nhiễm trùng ({(isInfected ? "<color=#6BD632>ON</color>" : "OFF")})   <b>[F4]</b> Mưa axit ({(isInAcidRain ? "<color=#D9E61A>ON</color>" : "OFF")})", _labelStyle);
            GUILayout.Label("<b>[F5]</b> Đói & Khát 20% (Khóa Stamina Cap + Rung)", _labelStyle);
            GUILayout.Label("<b>[F6 / F7]</b> Ăn đồ chín + Nước / Ăn Thịt sống (-Sanity)", _labelStyle);
            GUILayout.Label("<b>[F8 / F9]</b> Sanity Sang chấn (16%) / Hồi Sanity (90%)", _labelStyle);
            GUILayout.Label($"<b>[F10 / F11]</b> Đổi Retention ({recipesBelowThresholdCount}) / Settings ({(enableRetentionAlert ? "ON" : "OFF")})", _labelStyle);
            GUILayout.Label("<b>[Shift/Space]</b> Rút Stamina  <b>[J]</b> Rung tàu  <b>[R]</b> Reset  <b>[H]</b> Ẩn", _labelStyle);

            if (!string.IsNullOrEmpty(_lastActionFeedback))
            {
                GUILayout.Space(4f);
                GUILayout.Label($"<color=#A3CDD9>» {_lastActionFeedback}</color>", _labelStyle);
            }
            GUILayout.EndArea();
        }
    }
}
