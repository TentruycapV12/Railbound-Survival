using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Player;

namespace TrainSimulator.UI.Inventory
{
    public class SurvivalInventoryUI : MonoBehaviour
    {
        public enum InventoryTab
        {
            Storage = 0,     // KHO ĐỒ
            Backpack = 1,    // HÀNH TRANG
            Upgrade = 2,     // NÂNG CẤP
            Knowledge = 3    // TRI THỨC
        }

        [Header("Core References")]
        [SerializeField] private PlayerInventorySystem inventorySystem;
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private TimeManager timeManager;

        [Header("Root Panels")]
        [SerializeField] private GameObject inventoryOverlayRoot;
        [SerializeField] private GameObject gaugesRoot;
        [SerializeField] private bool alwaysShowGauges = true;

        [Header("Top-Left Info & Equipment")]
        [SerializeField] private Text playersCountText;
        [SerializeField] private Text dayCycleText;
        [SerializeField] private InventorySlotUI chestArmorSlot;
        [SerializeField] private InventorySlotUI backpackSlot;
        [SerializeField] private InventorySlotUI glovesSlot;

        [Header("Bottom-Left Survival Gauges")]
        [SerializeField] private Image staminaRing;
        [SerializeField] private Text staminaValueText;
        [SerializeField] private Image healthRing;
        [SerializeField] private Text healthValueText;
        [SerializeField] private Image hungerRing;
        [SerializeField] private Text hungerValueText;
        [SerializeField] private Image sanityRing;
        [SerializeField] private Text sanityValueText;

        [Header("Bottom-Center Survival Notebook")]
        [SerializeField] private Image memoryProgressFill;
        [SerializeField] private Text memoryPercentText;
        [SerializeField] private Image forgeSketchImage;

        [Header("Right Panel Tabs & Views")]
        [SerializeField] private Button[] tabButtons = new Button[4];
        [SerializeField] private Image[] tabBackgrounds = new Image[4];
        [SerializeField] private GameObject storageTabContent;
        [SerializeField] private GameObject backpackTabContent;
        [SerializeField] private GameObject upgradeTabContent;
        [SerializeField] private GameObject knowledgeTabContent;

        [Header("Right Panel Grids (4x2)")]
        [SerializeField] private InventorySlotUI[] craftedSlotsUI = new InventorySlotUI[8];
        [SerializeField] private InventorySlotUI[] materialSlotsUI = new InventorySlotUI[8];
        [SerializeField] private InventorySlotUI[] extraBackpackSlotsUI = new InventorySlotUI[8];
        [SerializeField] private Text backpackStatsSummaryText;
        [SerializeField] private Transform upgradeListContainer;
        [SerializeField] private Text knowledgeBodyText;

        [Header("Tooltip")]
        [SerializeField] private GameObject tooltipRoot;
        [SerializeField] private RectTransform tooltipRect;
        [SerializeField] private Text tooltipTitleText;
        [SerializeField] private Text tooltipBodyText;

        private InventoryTab activeTab = InventoryTab.Storage;
        private bool isOpen = false;
        private Font uiFont;

        private static readonly Color TabActiveColor = new Color(0.28f, 0.23f, 0.18f, 0.98f);
        private static readonly Color TabInactiveColor = new Color(0.11f, 0.12f, 0.14f, 0.92f);

        public bool IsOpen => isOpen;

        public void InitializeRefs(
            GameObject overlayRoot, GameObject gaugeContainer,
            Text playersTxt, Text dayTxt,
            InventorySlotUI chestSlot, InventorySlotUI packSlot, InventorySlotUI glvSlot,
            Image stamRing, Text stamTxt, Image hpRing, Text hpTxt,
            Image hungRing, Text hungTxt, Image sanRing, Text sanTxt,
            Image memFill, Text memTxt, Image sketchImg,
            Button[] tabs, Image[] tabBgs,
            GameObject storageView, GameObject backpackView, GameObject upgradeView, GameObject knowledgeView,
            InventorySlotUI[] craftedUI, InventorySlotUI[] materialUI, InventorySlotUI[] extraUI,
            Text bpSummary, Transform upgContainer, Text knowText,
            GameObject tipRoot, RectTransform tipRect, Text tipTitle, Text tipBody,
            PlayerInventorySystem invSys, PlayerStats stats, TimeManager tm)
        {
            inventoryOverlayRoot = overlayRoot;
            gaugesRoot = gaugeContainer;
            playersCountText = playersTxt;
            dayCycleText = dayTxt;
            chestArmorSlot = chestSlot;
            backpackSlot = packSlot;
            glovesSlot = glvSlot;
            staminaRing = stamRing;
            staminaValueText = stamTxt;
            healthRing = hpRing;
            healthValueText = hpTxt;
            hungerRing = hungRing;
            hungerValueText = hungTxt;
            sanityRing = sanRing;
            sanityValueText = sanTxt;
            memoryProgressFill = memFill;
            memoryPercentText = memTxt;
            forgeSketchImage = sketchImg;
            tabButtons = tabs;
            tabBackgrounds = tabBgs;
            storageTabContent = storageView;
            backpackTabContent = backpackView;
            upgradeTabContent = upgradeView;
            knowledgeTabContent = knowledgeView;
            craftedSlotsUI = craftedUI;
            materialSlotsUI = materialUI;
            extraBackpackSlotsUI = extraUI;
            backpackStatsSummaryText = bpSummary;
            upgradeListContainer = upgContainer;
            knowledgeBodyText = knowText;
            tooltipRoot = tipRoot;
            tooltipRect = tipRect;
            tooltipTitleText = tipTitle;
            tooltipBodyText = tipBody;
            inventorySystem = invSys;
            playerStats = stats;
            timeManager = tm;
        }

        public void BindLocalPlayer(PlayerInventorySystem invSys, PlayerStats stats)
        {
            if (inventorySystem != null)
                inventorySystem.OnInventoryUpdated -= RefreshAll;

            inventorySystem = invSys;
            playerStats = stats;

            if (inventorySystem != null)
                inventorySystem.OnInventoryUpdated += RefreshAll;

            RefreshAll();
            RefreshStatsFromPlayer();
        }

        private void Awake()
        {
            uiFont = Font.CreateDynamicFontFromOSFont(new string[] { "Segoe UI", "Arial" }, 18);
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void OnEnable()
        {
            EventBus.OnPlayerStatsChanged += HandlePlayerStatsChanged;
            EventBus.OnTimeUpdated += HandleTimeUpdated;
            if (inventorySystem != null)
                inventorySystem.OnInventoryUpdated += RefreshAll;
        }

        private void OnDisable()
        {
            EventBus.OnPlayerStatsChanged -= HandlePlayerStatsChanged;
            EventBus.OnTimeUpdated -= HandleTimeUpdated;
            if (inventorySystem != null)
                inventorySystem.OnInventoryUpdated -= RefreshAll;
        }

        private void Start()
        {
            ResolveMissingReferences();
            WireCallbacks();
            SetOpen(false, force: true);
            if (gaugesRoot != null)
                gaugesRoot.SetActive(alwaysShowGauges);
            RefreshAll();
            RefreshStatsFromPlayer();
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver)
            {
                if (isOpen) SetOpen(false);
                return;
            }

            // Do not hijack Tab/I while another station UI is open unless closing our own
            bool otherUiOpen = GameManager.Instance != null && GameManager.Instance.IsUIOpen && !isOpen;
            if (!otherUiOpen && (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.I)))
            {
                SetOpen(!isOpen);
            }
            else if (isOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                SetOpen(false);
            }

            if (isOpen)
            {
                UpdateTopLeftHeader();
                UpdateTooltipPosition();
            }

            if (playerStats == null)
            {
                ResolveLocalPlayerStats();
            }
            else
            {
                RefreshStatsFromPlayer();
            }
        }

        public void SetOpen(bool open, bool force = false)
        {
            if (!force && isOpen == open) return;
            isOpen = open;

            if (inventoryOverlayRoot != null)
                inventoryOverlayRoot.SetActive(isOpen);

            if (gaugesRoot != null)
                gaugesRoot.SetActive(alwaysShowGauges || isOpen);

            Transform trainHud = transform.Find("TrainHUD_TopLeft");
            if (trainHud != null) trainHud.gameObject.SetActive(!isOpen);

            Transform hotbarHud = transform.Find("Hotbar_BottomRight");
            if (hotbarHud != null) hotbarHud.gameObject.SetActive(!isOpen);

            if (tooltipRoot != null && !isOpen)
                tooltipRoot.SetActive(false);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetUIOpen(isOpen);
            }
            else
            {
                Cursor.lockState = isOpen ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = isOpen;
            }

            if (isOpen)
            {
                ResolveMissingReferences();
                RefreshAll();
            }
        }

        public void SelectTab(InventoryTab tab)
        {
            activeTab = tab;
            if (storageTabContent != null) storageTabContent.SetActive(tab == InventoryTab.Storage);
            if (backpackTabContent != null) backpackTabContent.SetActive(tab == InventoryTab.Backpack);
            if (upgradeTabContent != null) upgradeTabContent.SetActive(tab == InventoryTab.Upgrade);
            if (knowledgeTabContent != null) knowledgeTabContent.SetActive(tab == InventoryTab.Knowledge);

            if (tabBackgrounds != null)
            {
                for (int i = 0; i < tabBackgrounds.Length; i++)
                {
                    if (tabBackgrounds[i] != null)
                        tabBackgrounds[i].color = (i == (int)tab) ? TabActiveColor : TabInactiveColor;
                }
            }

            RefreshActiveTabContent();
        }

        private void WireCallbacks()
        {
            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    if (tabButtons[i] == null) continue;
                    int idx = i;
                    tabButtons[i].onClick.RemoveAllListeners();
                    tabButtons[i].onClick.AddListener(() => SelectTab((InventoryTab)idx));
                }
            }

            WireEquipSlot(chestArmorSlot, EquipSlotType.ChestArmor);
            WireEquipSlot(backpackSlot, EquipSlotType.Backpack);
            WireEquipSlot(glovesSlot, EquipSlotType.Gloves);

            WireGridSlots(craftedSlotsUI, isCrafted: true, isExtra: false);
            WireGridSlots(materialSlotsUI, isCrafted: false, isExtra: false);
            WireGridSlots(extraBackpackSlotsUI, isCrafted: false, isExtra: true);
        }

        private void WireEquipSlot(InventorySlotUI slotUI, EquipSlotType slotType)
        {
            if (slotUI == null) return;
            slotUI.SetupCallbacks(
                (_, btn) =>
                {
                    if (inventorySystem != null && (btn == PointerEventData.InputButton.Left || btn == PointerEventData.InputButton.Right))
                        inventorySystem.TryUnequipToInventory(slotType);
                },
                ShowTooltip,
                HideTooltip);
        }

        private void WireGridSlots(InventorySlotUI[] slots, bool isCrafted, bool isExtra)
        {
            if (slots == null) return;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                int index = i;
                slots[i].SetupCallbacks(
                    (_, btn) => HandleGridSlotClick(isCrafted, isExtra, index, btn),
                    ShowTooltip,
                    HideTooltip);
            }
        }

        private void HandleGridSlotClick(bool isCrafted, bool isExtra, int index, PointerEventData.InputButton button)
        {
            if (inventorySystem == null) return;

            if (button == PointerEventData.InputButton.Left || button == PointerEventData.InputButton.Right)
            {
                if (inventorySystem.TryEquipFromGrid(isCrafted, index, isExtra))
                {
                    HideTooltip(null);
                }
            }
        }

        private void ResolveMissingReferences()
        {
            if (timeManager == null)
                timeManager = FindAnyObjectByType<TimeManager>();

            if (inventorySystem == null)
            {
                PlayerInventorySystem[] systems = FindObjectsByType<PlayerInventorySystem>(FindObjectsInactive.Exclude);
                for (int i = 0; i < systems.Length; i++)
                {
                    if (!NetSession.IsOnline || systems[i].IsOwner)
                    {
                        BindLocalPlayer(systems[i], systems[i].GetComponent<PlayerStats>());
                        break;
                    }
                }
            }

            if (playerStats == null)
                ResolveLocalPlayerStats();
        }

        private void ResolveLocalPlayerStats()
        {
            if (inventorySystem != null)
            {
                playerStats = inventorySystem.GetComponent<PlayerStats>();
                if (playerStats != null) return;
            }

            PlayerStats[] allStats = FindObjectsByType<PlayerStats>(FindObjectsInactive.Exclude);
            for (int i = 0; i < allStats.Length; i++)
            {
                if (allStats[i].enabled)
                {
                    playerStats = allStats[i];
                    return;
                }
            }
        }

        public void RefreshAll()
        {
            UpdateTopLeftHeader();
            RefreshEquipmentSlots();
            RefreshNotebook();
            SelectTab(activeTab);
        }

        private void UpdateTopLeftHeader()
        {
            if (playersCountText != null)
            {
                int count = 1;
                if (NetSession.IsOnline && NetSession.Ready && NetSession.Shared != null)
                {
                    count = Mathf.Max(1, NetSession.Shared.ConnectedPlayerCount.Value);
                }
                else if (PlayerRegistry.All.Count > 0)
                {
                    count = PlayerRegistry.All.Count;
                }
                playersCountText.text = $"{count} NGƯỜI CHƠI";
            }

            if (dayCycleText != null)
            {
                int day = timeManager != null ? timeManager.CurrentDay : 1;
                bool isNight = timeManager != null && timeManager.IsNight;
                string moonName = isNight ? "Trăng Đỏ" : "Trăng Xanh";
                dayCycleText.text = $"Ngày {day}: {moonName}";
            }
        }

        private void HandleTimeUpdated(int day, float hour24, bool isNight)
        {
            if (dayCycleText != null)
            {
                string moonName = isNight ? "Trăng Đỏ" : "Trăng Xanh";
                dayCycleText.text = $"Ngày {day}: {moonName}";
            }
        }

        private void HandlePlayerStatsChanged(float hp, float stamina, float hunger, float sanity)
        {
            float maxHp = playerStats != null ? playerStats.MaxHealth : 100f;
            float maxStam = playerStats != null ? playerStats.MaxStamina : 100f;
            float maxHung = playerStats != null ? playerStats.MaxHunger : 100f;
            float maxSan = playerStats != null ? playerStats.MaxSanity : 100f;
            ApplyGaugeValues(hp, maxHp, stamina, maxStam, hunger, maxHung, sanity, maxSan);
        }

        private void RefreshStatsFromPlayer()
        {
            if (playerStats == null) return;
            ApplyGaugeValues(
                playerStats.Health, playerStats.MaxHealth,
                playerStats.Stamina, playerStats.MaxStamina,
                playerStats.Hunger, playerStats.MaxHunger,
                playerStats.Sanity, playerStats.MaxSanity);
        }

        private void ApplyGaugeValues(
            float hp, float maxHp,
            float stamina, float maxStam,
            float hunger, float maxHung,
            float sanity, float maxSan)
        {
            if (staminaRing != null) staminaRing.fillAmount = Mathf.Clamp01(stamina / Mathf.Max(1f, maxStam));
            if (staminaValueText != null) staminaValueText.text = Mathf.RoundToInt(stamina).ToString();

            if (healthRing != null) healthRing.fillAmount = Mathf.Clamp01(hp / Mathf.Max(1f, maxHp));
            if (healthValueText != null) healthValueText.text = Mathf.RoundToInt(hp).ToString();

            if (hungerRing != null) hungerRing.fillAmount = Mathf.Clamp01(hunger / Mathf.Max(1f, maxHung));
            if (hungerValueText != null) hungerValueText.text = Mathf.RoundToInt(hunger).ToString();

            if (sanityRing != null) sanityRing.fillAmount = Mathf.Clamp01(sanity / Mathf.Max(1f, maxSan));
            if (sanityValueText != null) sanityValueText.text = Mathf.RoundToInt(sanity).ToString();
        }

        private void RefreshEquipmentSlots()
        {
            if (inventorySystem == null) return;

            if (chestArmorSlot != null)
                chestArmorSlot.Bind(inventorySystem.EquippedChestArmor, inventorySystem.EquippedChestArmor != null ? 1 : 0, "GIÁP NGỰC");

            if (backpackSlot != null)
                backpackSlot.Bind(inventorySystem.EquippedBackpack, inventorySystem.EquippedBackpack != null ? 1 : 0, "BA LÔ");

            if (glovesSlot != null)
                glovesSlot.Bind(inventorySystem.EquippedGloves, inventorySystem.EquippedGloves != null ? 1 : 0, "GĂNG TAY");
        }

        private void RefreshNotebook()
        {
            float memory = inventorySystem != null ? inventorySystem.LongTermMemory : 65f;
            if (memoryProgressFill != null)
                memoryProgressFill.fillAmount = Mathf.Clamp01(memory / 100f);

            if (memoryPercentText != null)
                memoryPercentText.text = $"Độ nhớ: {Mathf.RoundToInt(memory)}%";
        }

        private void RefreshActiveTabContent()
        {
            if (inventorySystem == null) return;

            switch (activeTab)
            {
                case InventoryTab.Storage:
                    BindGrid(craftedSlotsUI, inventorySystem.CraftedSlots, craftedSlotsUI.Length);
                    BindGrid(materialSlotsUI, inventorySystem.MaterialSlots, materialSlotsUI.Length);
                    break;

                case InventoryTab.Backpack:
                    BindGrid(extraBackpackSlotsUI, inventorySystem.ExtraBackpackSlots, inventorySystem.ActiveExtraSlotCount);
                    if (backpackStatsSummaryText != null)
                    {
                        backpackStatsSummaryText.text =
                            $"Sức chứa mở rộng: {inventorySystem.ActiveExtraSlotCount}/{PlayerInventorySystem.ExpandedExtraSlots} ô\n" +
                            $"Giảm sát thương giáp: {(inventorySystem.ArmorDamageReduction * 100f):0}%\n" +
                            $"Tốc độ thu thập: {(inventorySystem.GatherSpeedMultiplier * 100f):0}%";
                    }
                    break;

                case InventoryTab.Upgrade:
                    RebuildUpgradeList();
                    break;

                case InventoryTab.Knowledge:
                    RefreshKnowledgeText();
                    break;
            }
        }

        private static void BindGrid(InventorySlotUI[] uiSlots, IReadOnlyList<InventorySlotData> dataSlots, int activeLimit)
        {
            if (uiSlots == null || dataSlots == null) return;
            for (int i = 0; i < uiSlots.Length; i++)
            {
                if (uiSlots[i] == null) continue;
                bool unlocked = i < activeLimit;
                uiSlots[i].gameObject.SetActive(unlocked);
                if (!unlocked) continue;

                if (i < dataSlots.Count && !dataSlots[i].IsEmpty)
                    uiSlots[i].Bind(dataSlots[i].item, dataSlots[i].count);
                else
                    uiSlots[i].Bind(null, 0);
            }
        }

        private void RebuildUpgradeList()
        {
            if (upgradeListContainer == null || inventorySystem == null) return;

            for (int i = upgradeListContainer.childCount - 1; i >= 0; i--)
                Destroy(upgradeListContainer.GetChild(i).gameObject);

            IReadOnlyList<InventoryItemData> db = inventorySystem.ItemDatabase;
            for (int i = 0; i < db.Count; i++)
            {
                InventoryItemData item = db[i];
                if (item == null || item.craftIngredients == null || item.craftIngredients.Count == 0)
                    continue;

                CreateCraftRow(item);
            }
        }

        private void CreateCraftRow(InventoryItemData item)
        {
            GameObject rowGo = new GameObject($"Craft_{item.itemId}", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(upgradeListContainer, false);
            Image bg = rowGo.GetComponent<Image>();
            bg.color = new Color(0.14f, 0.14f, 0.16f, 0.92f);

            LayoutElement le = rowGo.AddComponent<LayoutElement>();
            le.preferredHeight = 64f;

            HorizontalLayoutGroup hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 8, 6, 6);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            // Icon
            GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(rowGo.transform, false);
            iconGo.GetComponent<RectTransform>().sizeDelta = new Vector2(46f, 46f);
            Image iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = item.icon;
            iconImg.preserveAspect = true;

            // Text
            GameObject txtGo = new GameObject("Info", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(rowGo.transform, false);
            txtGo.GetComponent<RectTransform>().sizeDelta = new Vector2(250f, 50f);
            Text txt = txtGo.GetComponent<Text>();
            txt.font = uiFont;
            txt.fontSize = 14;
            txt.color = new Color(0.92f, 0.89f, 0.82f);

            string cost = "";
            for (int i = 0; i < item.craftIngredients.Count; i++)
            {
                CraftIngredient ing = item.craftIngredients[i];
                if (ing.item == null) continue;
                int owned = inventorySystem.GetItemCount(ing.item);
                if (i > 0) cost += " | ";
                cost += $"{ing.item.itemName}: {owned}/{ing.amount}";
            }
            txt.text = $"<b>{item.itemName}</b>\n<size=12>{cost}</size>";

            // Craft button
            bool canCraft = inventorySystem.CanQuickCraft(item);
            GameObject btnGo = new GameObject("CraftBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(rowGo.transform, false);
            btnGo.GetComponent<RectTransform>().sizeDelta = new Vector2(96f, 38f);
            Image btnImg = btnGo.GetComponent<Image>();
            btnImg.color = canCraft ? new Color(0.55f, 0.34f, 0.14f, 0.96f) : new Color(0.20f, 0.20f, 0.22f, 0.80f);

            Button btn = btnGo.GetComponent<Button>();
            btn.interactable = canCraft;
            btn.onClick.AddListener(() =>
            {
                inventorySystem.TryQuickCraft(item);
                RebuildUpgradeList();
            });

            GameObject btnTxtGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            btnTxtGo.transform.SetParent(btnGo.transform, false);
            RectTransform btnTxtRt = btnTxtGo.GetComponent<RectTransform>();
            btnTxtRt.anchorMin = Vector2.zero;
            btnTxtRt.anchorMax = Vector2.one;
            btnTxtRt.offsetMin = Vector2.zero;
            btnTxtRt.offsetMax = Vector2.zero;
            Text btnTxt = btnTxtGo.GetComponent<Text>();
            btnTxt.font = uiFont;
            btnTxt.fontSize = 14;
            btnTxt.fontStyle = FontStyle.Bold;
            btnTxt.alignment = TextAnchor.MiddleCenter;
            btnTxt.color = Color.white;
            btnTxt.text = "CHẾ TẠO";
        }

        private void RefreshKnowledgeText()
        {
            if (knowledgeBodyText == null || inventorySystem == null) return;
            float mem = inventorySystem.LongTermMemory;
            string lines = $"<b>MỨC ĐỘ GHI NHỚ HIỆN TẠI: {mem:0}%</b>\n\n";
            lines += "• [0%] Lò hơi & Than đá: Giữ áp suất ổn định tránh nổ nồi hơi.\n";
            lines += mem >= 25f
                ? "• [25%] Rèn cơ bản: Dùng Quặng sắt + Phế liệu để đúc Rìu và Súng kíp.\n"
                : "• [25%] <i>(Chưa mở khóa)</i>\n";
            lines += mem >= 50f
                ? "• [50%] Đạn đồng - bạc: Hiệu quả cao trước sinh vật Trăng Đỏ.\n"
                : "• [50%] <i>(Chưa mở khóa)</i>\n";
            lines += mem >= 75f
                ? "• [75%] Huyết tinh thạch: Kết tinh năng lượng giúp cường hóa trang bị cấp cao.\n"
                : "• [75%] <i>(Chưa mở khóa)</i>\n";
            knowledgeBodyText.text = lines;
        }

        private void ShowTooltip(InventorySlotUI slotUI, InventoryItemData item, int count)
        {
            if (tooltipRoot == null || item == null) return;
            tooltipRoot.SetActive(true);
            if (tooltipTitleText != null)
                tooltipTitleText.text = count > 1 ? $"{item.itemName} (x{count})" : item.itemName;

            if (tooltipBodyText != null)
            {
                string slotInfo = item.equipSlot != EquipSlotType.None ? $"[Trang bị: {item.equipSlot}]\n" : "";
                tooltipBodyText.text = $"{slotInfo}{item.description}";
            }
            UpdateTooltipPosition();
        }

        private void HideTooltip(InventorySlotUI _)
        {
            if (tooltipRoot != null)
                tooltipRoot.SetActive(false);
        }

        private void UpdateTooltipPosition()
        {
            if (tooltipRoot == null || !tooltipRoot.activeSelf || tooltipRect == null) return;
            Vector2 pos = Input.mousePosition;
            pos.x += 18f;
            pos.y -= 18f;
            float maxX = Screen.width - tooltipRect.sizeDelta.x - 12f;
            float minY = tooltipRect.sizeDelta.y + 12f;
            pos.x = Mathf.Clamp(pos.x, 12f, Mathf.Max(12f, maxX));
            pos.y = Mathf.Clamp(pos.y, minY, Screen.height - 12f);
            tooltipRect.position = pos;
        }
    }
}
