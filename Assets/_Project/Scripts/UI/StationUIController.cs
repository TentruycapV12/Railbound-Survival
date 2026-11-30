using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Player;
using TrainSimulator.Train;
using TrainSimulator.World;

namespace TrainSimulator.UI
{
    public class StationUIController : MonoBehaviour
    {
        [Header("UI Containers")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Text titleText;
        [SerializeField] private Text subtitleText;
        [SerializeField] private Text inventoryStatusText;
        [SerializeField] private Transform contentContainer;
        [SerializeField] private Button closeButton;

        [Header("Data & Scene References")]
        [SerializeField] private List<CraftingRecipeData> allRecipes = new List<CraftingRecipeData>();
        [SerializeField] private TrainSimulator.Player.Inventory inventory;
        [SerializeField] private TrainStats trainStats;
        [SerializeField] private TrainController trainController;
        [SerializeField] private TrackGenerator trackGenerator;
        [SerializeField] private TimeManager timeManager;

        private StationType activeStation;
        private Font uiFont;
        private int openedFrame = -1;

        public void InitializeRefs(
            GameObject root, Text title, Text subtitle, Text invStatus, Transform container, Button closeBtn,
            List<CraftingRecipeData> recipes, TrainSimulator.Player.Inventory inv, TrainStats tStats,
            TrainController tc = null, TrackGenerator tg = null, TimeManager tm = null)
        {
            panelRoot = root;
            titleText = title;
            subtitleText = subtitle;
            inventoryStatusText = invStatus;
            contentContainer = container;
            closeButton = closeBtn;
            allRecipes = recipes ?? new List<CraftingRecipeData>();
            inventory = inv;
            trainStats = tStats;
            trainController = tc;
            trackGenerator = tg;
            timeManager = tm;
        }

        /// <summary>
        /// Points the station menus at the inventory of the player controlled on this machine
        /// (co-op players are spawned at runtime, so the scene reference is stale).
        /// </summary>
        public void BindLocalPlayer(TrainSimulator.Player.Inventory inv)
        {
            inventory = inv;
            RefreshIfOpen();
        }

        private void Awake()
        {
            uiFont = Font.CreateDynamicFontFromOSFont(new string[] { "Segoe UI", "Arial" }, 20);
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void OnEnable()
        {
            EventBus.OnStationOpened += OpenStation;
            EventBus.OnInventoryChanged += RefreshIfOpen;
        }

        private void OnDisable()
        {
            EventBus.OnStationOpened -= OpenStation;
            EventBus.OnInventoryChanged -= RefreshIfOpen;
        }

        private void Start()
        {
            if (trainController == null) trainController = FindObjectOfType<TrainController>();
            if (trackGenerator == null) trackGenerator = FindObjectOfType<TrackGenerator>();
            if (timeManager == null) timeManager = FindObjectOfType<TimeManager>();

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void Update()
        {
            if (panelRoot != null && panelRoot.activeSelf)
            {
                if (Time.frameCount <= openedFrame) return;

                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.E))
                {
                    Close();
                }
            }
        }

        private void OpenStation(StationType station)
        {
            activeStation = station;
            openedFrame = Time.frameCount;
            if (panelRoot != null) panelRoot.SetActive(true);
            RebuildContent();
        }

        public void Close()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
            EventBus.RaiseStationClosed();
        }

        private void RefreshIfOpen()
        {
            if (panelRoot != null && panelRoot.activeSelf)
            {
                RebuildContent();
            }
        }

        private void RebuildContent()
        {
            if (contentContainer == null) return;
            for (int i = contentContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(contentContainer.GetChild(i).gameObject);
            }

            if (inventoryStatusText != null && inventory != null)
            {
                inventoryStatusText.text =
                    $"BAG: Wood:{GetInv(ResourceType.Wood)} | Coal:{GetInv(ResourceType.Coal)} | Ore:{GetInv(ResourceType.IronOre)} | " +
                    $"Ingot:{GetInv(ResourceType.IronIngot)} | Cry:{GetInv(ResourceType.BlueCrystal)} | Ammo:{GetInv(ResourceType.ShotgunAmmo)} | " +
                    $"Food:{GetInv(ResourceType.Food)} | Med:{GetInv(ResourceType.Medkit)}";
            }

            switch (activeStation)
            {
                case StationType.Firebox:
                    BuildFireboxUI();
                    break;
                case StationType.Furnace:
                    BuildRecipeListUI("SMELTER FURNACE", "Smelt Iron Ore & Coal into Iron Ingots", StationType.Furnace);
                    break;
                case StationType.Workbench:
                    BuildRecipeListUI("WORKBENCH & ANVIL", "Forge weapons, ammo & advanced tools", StationType.Workbench);
                    break;
                case StationType.Bookshelf:
                    BuildBookshelfUI();
                    break;
                case StationType.MapTable:
                    BuildMapTableUI();
                    break;
                case StationType.Trader:
                    BuildTraderUI();
                    break;
            }
        }

        private void BuildFireboxUI()
        {
            if (titleText != null) titleText.text = "LOCOMOTIVE FIREBOX";
            float fuel = trainStats != null ? trainStats.Fuel : 0f;
            float maxF = trainStats != null ? trainStats.MaxFuel : 100f;
            if (subtitleText != null) subtitleText.text = $"Boiler Fuel: {fuel:0} / {maxF:0}   —   Click a fuel source to burn:";

            CreateActionRow($"Load Wood (+5 Fuel)   [Available: {GetInv(ResourceType.Wood)}]", GetInv(ResourceType.Wood) >= 1 && fuel < maxF, () => LoadFuel(ResourceType.Wood));
            CreateActionRow($"Load Coal (+15 Fuel)   [Available: {GetInv(ResourceType.Coal)}]", GetInv(ResourceType.Coal) >= 1 && fuel < maxF, () => LoadFuel(ResourceType.Coal));
            CreateActionRow($"Load Blue Crystal (+35 Fuel)   [Available: {GetInv(ResourceType.BlueCrystal)}]", GetInv(ResourceType.BlueCrystal) >= 1 && fuel < maxF, () => LoadFuel(ResourceType.BlueCrystal));
        }

        private void LoadFuel(ResourceType type)
        {
            if (inventory == null || trainStats == null) return;
            if (trainStats.Fuel >= trainStats.MaxFuel - 0.01f)
            {
                EventBus.RaiseNotification("Firebox fuel is already full!");
                return;
            }
            if (inventory.TryConsumeResource(type, 1))
            {
                trainStats.AddFuel(type);
                if (SoundManager.Instance != null) SoundManager.Instance.PlayThrottle();
                RebuildContent();
            }
        }

        private void BuildRecipeListUI(string header, string sub, StationType filter)
        {
            if (titleText != null) titleText.text = header;
            int unlockedTier = GameManager.Instance != null ? GameManager.Instance.UnlockedTechTier : 1;
            if (subtitleText != null) subtitleText.text = $"{sub}   (Unlocked Tech Tier: {unlockedTier})";

            foreach (CraftingRecipeData recipe in allRecipes)
            {
                if (recipe == null || recipe.stationType != filter) continue;

                bool tierOk = unlockedTier >= recipe.tierRequired;
                bool hasMats = inventory != null && inventory.HasIngredients(recipe.ingredients);

                string matList = "Cost: ";
                for (int i = 0; i < recipe.ingredients.Count; i++)
                {
                    var ing = recipe.ingredients[i];
                    if (i > 0) matList += "  +  ";
                    matList += $"{ing.amount}x {ing.type} (Have {GetInv(ing.type)})";
                }

                string tierTag = tierOk ? "" : $"  [LOCKED: Read Bookshelf for Tier {recipe.tierRequired}]";
                string statusTag = (tierOk && hasMats) ? "  [READY]" : (tierOk ? "  [MISSING MATS]" : "");
                string label = $"{recipe.displayName}{tierTag}{statusTag}\n{matList}";

                CraftingRecipeData captured = recipe;
                CreateActionRow(label, tierOk && hasMats, () => ExecuteRecipe(captured));
            }
        }

        private void ExecuteRecipe(CraftingRecipeData recipe)
        {
            if (recipe == null || inventory == null) return;
            int unlockedTier = GameManager.Instance != null ? GameManager.Instance.UnlockedTechTier : 1;
            if (unlockedTier < recipe.tierRequired)
            {
                EventBus.RaiseNotification($"Read the Blueprint Bookshelf to unlock Tier {recipe.tierRequired}!");
                return;
            }

            if (!inventory.ConsumeIngredients(recipe.ingredients))
            {
                EventBus.RaiseNotification("Missing required materials!");
                return;
            }

            if (SoundManager.Instance != null) SoundManager.Instance.PlayCraftForge();

            if (recipe.outputsResource)
            {
                inventory.AddResource(recipe.outputResource, recipe.outputResourceAmount);
            }
            if (recipe.outputTool != null)
            {
                inventory.EquipCraftedTool(recipe.outputTool);
            }

            RebuildContent();
        }

        private void BuildBookshelfUI()
        {
            if (titleText != null) titleText.text = "BLUEPRINT BOOKSHELF";
            int tier = GameManager.Instance != null ? GameManager.Instance.UnlockedTechTier : 1;
            if (subtitleText != null) subtitleText.text = $"Engineering Journals   |   Current Tech Tier: {tier}";

            CreateActionRow(
                tier >= 2 ? "Tier 2 Firearms & Metallurgy — ALREADY UNLOCKED" : "Study Tech Journal: Unlock Tier 2 Blueprints (Double Shotgun & Crystal Refining)",
                tier < 2,
                () =>
                {
                    NetSession.UnlockTier(2);
                    if (SoundManager.Instance != null) SoundManager.Instance.PlayCraftForge();
                    RebuildContent();
                }
            );
        }

        private void BuildMapTableUI()
        {
            if (titleText != null) titleText.text = "ROUTE MAP TABLE (5-DAY JOURNEY)";
            float trainZ = trainController != null ? trainController.transform.position.z : 0f;
            float totalDist = trackGenerator != null ? trackGenerator.TotalRouteDistance : 4500f;
            float pct = Mathf.Clamp01(trainZ / Mathf.Max(1f, totalDist)) * 100f;
            int day = timeManager != null ? timeManager.CurrentDay : 1;
            bool safe = GameManager.Instance != null && GameManager.Instance.IsInSafeOutpost;

            if (subtitleText != null)
            {
                subtitleText.text = $"Distance: {trainZ:0}m / {totalDist:0}m ({pct:0.0}%)  |  Day {day}/5  |  {(safe ? "INSIDE SAFE OUTPOST" : "DEAD ZONE")}";
            }

            // Progress Bar Visual Row
            int bars = 20;
            int filled = Mathf.RoundToInt((pct / 100f) * bars);
            string progBar = "[";
            for (int i = 0; i < bars; i++) progBar += (i < filled ? "#" : "-");
            progBar += $"]  {pct:0.0}% -> DAY 5 CRIMSON LEVIATHAN BOSS GATE";
            CreateInfoRow(progBar, new Color(0.14f, 0.22f, 0.34f, 0.95f));

            if (trackGenerator != null)
            {
                int shown = 0;
                foreach (var stop in trackGenerator.RouteStops)
                {
                    if (stop.zPosition < trainZ - 25f) continue;
                    float delta = stop.zPosition - trainZ;
                    string status = delta <= 25f ? "CURRENT LOCATION" : $"in {delta:0}m";
                    string desc = stop.stopType == StopType.ResourceClearing
                        ? "Pine Trees, Coal, Iron Ore & Blue Crystals"
                        : (stop.stopType == StopType.AbandonedVillage
                            ? "Supply Chest (Food/Medkit/Ammo/Blueprints) — Danger: Mutants"
                            : "Safe Zone Lights & Outpost Merchant (Zombie-Free)");
                    Color col = stop.stopType == StopType.SafeOutpost
                        ? new Color(0.14f, 0.34f, 0.22f, 0.95f)
                        : (stop.stopType == StopType.AbandonedVillage ? new Color(0.32f, 0.20f, 0.14f, 0.95f) : new Color(0.18f, 0.24f, 0.28f, 0.95f));
                    CreateInfoRow($"Stop #{stop.index + 1}: {stop.stopType}  ({status})\n{desc}", col);
                    shown++;
                    if (shown >= 4) break;
                }
            }
        }

        private void BuildTraderUI()
        {
            if (titleText != null) titleText.text = "SAFE OUTPOST MERCHANT";
            if (subtitleText != null) subtitleText.text = "Protected Zone — Exchange resources for ammunition & rations:";

            CreateActionRow($"Trade 2 Coal  ->  6x Shotgun Shells   [Coal: {GetInv(ResourceType.Coal)}]", GetInv(ResourceType.Coal) >= 2, () =>
            {
                if (inventory.TryConsumeResource(ResourceType.Coal, 2))
                {
                    inventory.AddResource(ResourceType.ShotgunAmmo, 6);
                    if (SoundManager.Instance != null) SoundManager.Instance.PlayCraftForge();
                    RebuildContent();
                }
            });

            CreateActionRow($"Trade 2 Wood  ->  1x Canned Food   [Wood: {GetInv(ResourceType.Wood)}]", GetInv(ResourceType.Wood) >= 2, () =>
            {
                if (inventory.TryConsumeResource(ResourceType.Wood, 2))
                {
                    inventory.AddResource(ResourceType.Food, 1);
                    if (SoundManager.Instance != null) SoundManager.Instance.PlayEatHeal();
                    RebuildContent();
                }
            });

            CreateActionRow($"Trade 1 Iron Ingot  ->  1x Medkit   [Ingot: {GetInv(ResourceType.IronIngot)}]", GetInv(ResourceType.IronIngot) >= 1, () =>
            {
                if (inventory.TryConsumeResource(ResourceType.IronIngot, 1))
                {
                    inventory.AddResource(ResourceType.Medkit, 1);
                    if (SoundManager.Instance != null) SoundManager.Instance.PlayEatHeal();
                    RebuildContent();
                }
            });

            CreateActionRow($"Trade 1 Blue Crystal  ->  12x Shells + 2x Medkit   [Cry: {GetInv(ResourceType.BlueCrystal)}]", GetInv(ResourceType.BlueCrystal) >= 1, () =>
            {
                if (inventory.TryConsumeResource(ResourceType.BlueCrystal, 1))
                {
                    inventory.AddResource(ResourceType.ShotgunAmmo, 12);
                    inventory.AddResource(ResourceType.Medkit, 2);
                    if (SoundManager.Instance != null) SoundManager.Instance.PlayCraftForge();
                    RebuildContent();
                }
            });
        }

        private int GetInv(ResourceType t) => inventory != null ? inventory.GetCount(t) : 0;

        private void CreateInfoRow(string label, Color bgCol)
        {
            GameObject row = new GameObject("InfoRow", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            row.transform.SetParent(contentContainer, false);
            LayoutElement le = row.GetComponent<LayoutElement>();
            le.preferredHeight = 68f;
            le.flexibleWidth = 1f;
            row.GetComponent<Image>().color = bgCol;

            GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(row.transform, false);
            RectTransform rt = txtGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(16f, 6f); rt.offsetMax = new Vector2(-16f, -6f);
            Text txt = txtGo.GetComponent<Text>();
            txt.font = uiFont; txt.fontSize = 18; txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.text = label;
        }

        private void CreateActionRow(string label, bool interactable, UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnGo = new GameObject("ActionRow", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGo.transform.SetParent(contentContainer, false);

            LayoutElement le = btnGo.GetComponent<LayoutElement>();
            le.preferredHeight = 72f;
            le.flexibleWidth = 1f;

            Image bg = btnGo.GetComponent<Image>();
            bg.color = interactable ? new Color(0.16f, 0.36f, 0.22f, 0.96f) : new Color(0.24f, 0.14f, 0.14f, 0.90f);

            Outline border = btnGo.AddComponent<Outline>();
            border.effectColor = interactable ? new Color(0.38f, 0.78f, 0.48f, 0.8f) : new Color(0.55f, 0.25f, 0.25f, 0.7f);
            border.effectDistance = new Vector2(1.5f, -1.5f);

            Button btn = btnGo.GetComponent<Button>();
            btn.interactable = interactable;
            btn.onClick.AddListener(onClick);

            GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(btnGo.transform, false);
            RectTransform rt = txtGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(16f, 6f);
            rt.offsetMax = new Vector2(-16f, -6f);

            Text txt = txtGo.GetComponent<Text>();
            txt.font = uiFont;
            txt.fontSize = 19;
            txt.color = interactable ? Color.white : new Color(0.86f, 0.72f, 0.72f);
            txt.alignment = TextAnchor.MiddleLeft;
            txt.text = label;
        }
    }
}
