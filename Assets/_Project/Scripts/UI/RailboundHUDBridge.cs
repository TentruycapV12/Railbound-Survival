using Railbound.UI.RailboundHUD;
using UnityEngine;
using UnityEngine.SceneManagement;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Player;
using TrainSimulator.Train;

namespace TrainSimulator.UI
{
    /// <summary>
    /// Connects real gameplay PlayerStats, Inventory, and TrainController to the
    /// RailboundHUD_Canvas (SurvivalHUDController + HotbarController).
    /// Fixes missing Health bar after death/respawn and keeps the 1-9 hotbar synced.
    /// </summary>
    public class RailboundHUDBridge : MonoBehaviour
    {
        public static RailboundHUDBridge Instance { get; private set; }

        [SerializeField] private SurvivalHUDController survivalHud;
        [SerializeField] private HotbarController hotbarController;

        private PlayerStats localStats;
        private TrainSimulator.Player.Inventory localInventory;
        private TrainController trainController;

        private Sprite iconAxe;
        private Sprite iconShotgun;
        private Sprite iconFood;
        private Sprite iconMedkit;
        private Sprite iconCrystal;
        private Sprite iconNotebook;

        private Sprite iconPickaxe;
        private Sprite iconWrench;
        private Sprite iconFlashlight;

        private bool wasDead = false;
        private bool syncingSlot = false;
        private Canvas hudCanvas;
        private Canvas legacyHudCanvas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureBridgeExists()
        {
            AttachToScene();
        }

        public static void AttachToScene()
        {
            if (Instance != null) return;
            SurvivalHUDController hud = FindAnyObjectByType<SurvivalHUDController>(FindObjectsInactive.Include);
            if (hud == null) return;

            Canvas c = hud.GetComponentInParent<Canvas>();
            GameObject host = c != null ? c.gameObject : hud.gameObject;
            RailboundHUDBridge bridge = host.GetComponent<RailboundHUDBridge>();
            if (bridge == null)
                bridge = host.AddComponent<RailboundHUDBridge>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            hudCanvas = GetComponent<Canvas>() ?? GetComponentInChildren<Canvas>(true);
            CacheDependencies();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void CacheDependencies()
        {
            if (survivalHud == null)
                survivalHud = GetComponentInChildren<SurvivalHUDController>(true);
            if (hotbarController == null)
                hotbarController = GetComponentInChildren<HotbarController>(true);
            if (trainController == null)
                trainController = FindAnyObjectByType<TrainController>();

            HUDController legacyHud = FindAnyObjectByType<HUDController>(FindObjectsInactive.Include);
            if (legacyHud != null)
                legacyHudCanvas = legacyHud.GetComponentInParent<Canvas>();

            HUDDebugTester tester = GetComponent<HUDDebugTester>();
            if (tester != null)
            {
                iconAxe = tester.SampleAxeIcon;
                iconShotgun = tester.SampleShotgunIcon;
                iconFood = tester.SampleCookedMeatIcon;
                iconMedkit = tester.SampleCanteenIcon;
                iconCrystal = tester.SampleAetheriumIcon;
                iconNotebook = tester.SampleNotebookIcon;
                tester.enabled = false;
            }

            if (iconPickaxe == null) iconPickaxe = CreateToolIconSprite(ToolType.Pickaxe);
            if (iconWrench == null) iconWrench = CreateToolIconSprite(ToolType.RepairHammer);
            if (iconFlashlight == null) iconFlashlight = CreateToolIconSprite(ToolType.Flashlight);
        }

        public void SetGameplayHudVisible(bool visible)
        {
            if (hudCanvas == null) hudCanvas = GetComponent<Canvas>() ?? GetComponentInChildren<Canvas>(true);
            if (hudCanvas != null && hudCanvas.enabled != visible)
                hudCanvas.enabled = visible;

            if (legacyHudCanvas == null)
            {
                HUDController legacyHud = FindAnyObjectByType<HUDController>(FindObjectsInactive.Include);
                if (legacyHud != null) legacyHudCanvas = legacyHud.GetComponentInParent<Canvas>();
            }
            if (legacyHudCanvas != null && legacyHudCanvas.enabled != visible)
                legacyHudCanvas.enabled = visible;
        }

        private void OnEnable()
        {
            EventBus.OnPlayerStatsChanged += HandlePlayerStatsChanged;
            EventBus.OnInventoryChanged += RefreshHotbarItems;
            EventBus.OnHotbarChanged += HandleCoreHotbarChanged;
            SceneManager.sceneLoaded += HandleSceneLoaded;

            if (hotbarController != null)
                hotbarController.OnSlotSelected += HandleRailboundSlotSelected;
        }

        private void OnDisable()
        {
            EventBus.OnPlayerStatsChanged -= HandlePlayerStatsChanged;
            EventBus.OnInventoryChanged -= RefreshHotbarItems;
            EventBus.OnHotbarChanged -= HandleCoreHotbarChanged;
            SceneManager.sceneLoaded -= HandleSceneLoaded;

            if (hotbarController != null)
                hotbarController.OnSlotSelected -= HandleRailboundSlotSelected;
        }

        private void HandleSceneLoaded(Scene s, LoadSceneMode mode)
        {
            CacheDependencies();
            ResolveLocalPlayer();
            PushCurrentStats(snapImmediately: true);
            RefreshHotbarItems();
        }

        private void Start()
        {
            CacheDependencies();
            ResolveLocalPlayer();
            PushCurrentStats(snapImmediately: true);
            RefreshHotbarItems();
        }

        public void BindLocalPlayer(PlayerStats stats, TrainSimulator.Player.Inventory inv)
        {
            localStats = stats;
            localInventory = inv;
            wasDead = localStats != null && localStats.IsDead;
            PushCurrentStats(snapImmediately: true);
            RefreshHotbarItems();
        }

        private void ResolveLocalPlayer()
        {
            if (localStats == null || !localStats.gameObject.activeInHierarchy || !localStats.enabled)
            {
                PlayerStats[] all = FindObjectsByType<PlayerStats>(FindObjectsInactive.Exclude);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].enabled)
                    {
                        localStats = all[i];
                        break;
                    }
                }
            }

            if (localInventory == null && localStats != null)
                localInventory = localStats.GetComponent<TrainSimulator.Player.Inventory>();

            if (localInventory == null)
                localInventory = NetSession.LocalInventory;

            if (localInventory == null)
            {
                TrainSimulator.Player.Inventory[] invs = FindObjectsByType<TrainSimulator.Player.Inventory>(FindObjectsInactive.Exclude);
                if (invs.Length > 0) localInventory = invs[0];
            }
        }

        private void Update()
        {
            if (localStats == null || !localStats.enabled || localInventory == null)
                ResolveLocalPlayer();

            if (hotbarController != null)
            {
                bool uiOpen = GameManager.Instance != null && GameManager.Instance.IsUIOpen;
                hotbarController.InputEnabled = !uiOpen && !NetSession.IsInLobby;
            }

            if (survivalHud != null)
            {
                float rumble = (trainController != null && trainController.IsMoving)
                    ? Mathf.Clamp01(trainController.CurrentSpeed / 12.5f) * 0.45f
                    : 0f;
                survivalHud.SetTrainRumble(rumble);
            }

            if (localStats != null)
            {
                bool isDeadNow = localStats.IsDead;
                if (wasDead && !isDeadNow)
                {
                    // Player just respawned/revived: immediately snap health globe back to revived HP
                    survivalHud?.EnsureHealthVisualActive();
                    PushCurrentStats(snapImmediately: true);
                }
                else
                {
                    PushCurrentStats(snapImmediately: false);
                }
                wasDead = isDeadNow;
            }
        }

        private void HandlePlayerStatsChanged(float hp, float stamina, float hunger, float sanity)
        {
            if (survivalHud == null) return;

            float maxHp = localStats != null ? localStats.MaxHealth : 100f;
            float maxStam = localStats != null ? localStats.MaxStamina : 100f;
            float maxHung = localStats != null ? localStats.MaxHunger : 100f;
            float maxSan = localStats != null ? localStats.MaxSanity : 100f;

            bool snap = wasDead && hp > 0.1f;
            if (snap)
            {
                wasDead = false;
                survivalHud.EnsureHealthVisualActive();
            }

            SurvivalStatsData data = new SurvivalStatsData
            {
                currentHealth = hp,
                maxHealth = maxHp,
                currentStamina = stamina,
                maxStamina = maxStam,
                currentHunger = hunger,
                maxHunger = maxHung,
                currentThirst = 100f,
                maxThirst = 100f,
                currentSanity = sanity,
                maxSanity = maxSan,
                isInfected = false,
                isInAcidRain = false,
                recipesBelowThresholdCount = 0
            };

            survivalHud.UpdateStats(data, snapImmediately: snap);
        }

        private void PushCurrentStats(bool snapImmediately)
        {
            if (survivalHud == null || localStats == null) return;

            survivalHud.EnsureHealthVisualActive();
            SurvivalStatsData data = new SurvivalStatsData
            {
                currentHealth = localStats.Health,
                maxHealth = localStats.MaxHealth,
                currentStamina = localStats.Stamina,
                maxStamina = localStats.MaxStamina,
                currentHunger = localStats.Hunger,
                maxHunger = localStats.MaxHunger,
                currentThirst = 100f,
                maxThirst = 100f,
                currentSanity = localStats.Sanity,
                maxSanity = localStats.MaxSanity,
                isInfected = false,
                isInAcidRain = false,
                recipesBelowThresholdCount = 0
            };

            survivalHud.UpdateStats(data, snapImmediately);
        }

        private void HandleCoreHotbarChanged(int activeIndex)
        {
            if (hotbarController == null || syncingSlot) return;
            syncingSlot = true;
            if (activeIndex >= 0 && activeIndex < HotbarController.SlotCount && hotbarController.SelectedIndex != activeIndex)
                hotbarController.SelectSlot(activeIndex, playSound: false, showName: true);
            syncingSlot = false;
        }

        private void HandleRailboundSlotSelected(int index, HotbarItemData item)
        {
            if (syncingSlot || localInventory == null) return;
            syncingSlot = true;

            if (index >= 0 && index < 4)
            {
                if (localInventory.ActiveSlotIndex != index)
                    localInventory.SelectSlot(index);
            }
            else if (index == 4 && localStats != null && localInventory.GetCount(ResourceType.Food) > 0 && localStats.Hunger < localStats.MaxHunger - 1f)
            {
                if (localInventory.TryConsumeResource(ResourceType.Food, 1))
                {
                    localStats.RestoreHunger(35f);
                    if (SoundManager.Instance != null) SoundManager.Instance.PlayEatHeal();
                    EventBus.RaiseNotification("Đã ăn thực phẩm (+35 Đói)");
                }
            }
            else if (index == 5 && localStats != null && localInventory.GetCount(ResourceType.Medkit) > 0 && localStats.Health < localStats.MaxHealth - 1f)
            {
                if (localInventory.TryConsumeResource(ResourceType.Medkit, 1))
                {
                    localStats.Heal(45f);
                    if (SoundManager.Instance != null) SoundManager.Instance.PlayEatHeal();
                    EventBus.RaiseNotification("Đã dùng Medkit (+45 Máu)");
                }
            }

            syncingSlot = false;
        }

        public void RefreshHotbarItems()
        {
            if (hotbarController == null) return;
            if (localInventory == null) ResolveLocalPlayer();
            if (localInventory == null) return;

            for (int i = 0; i < HotbarController.SlotCount; i++)
                hotbarController.ClearSlot(i);

            ToolItemData[] tools = localInventory.Hotbar;
            if (tools != null)
            {
                for (int i = 0; i < Mathf.Min(4, tools.Length); i++)
                {
                    ToolItemData t = tools[i];
                    if (t == null) continue;

                    Sprite icon = ResolveToolSprite(t);
                    int stack = t.isRanged ? Mathf.Max(1, localInventory.GetCount(ResourceType.ShotgunAmmo)) : 1;
                    hotbarController.SetSlotItem(i, new HotbarItemData
                    {
                        itemId = t.toolType.ToString(),
                        displayName = t.displayName,
                        icon = icon,
                        stackCount = stack,
                        maxStack = t.isRanged ? 64 : 1,
                        hasDurability = false,
                        showCountWhenSingle = t.isRanged
                    });
                }
            }

            int foodCount = localInventory.GetCount(ResourceType.Food);
            if (foodCount > 0)
            {
                hotbarController.SetSlotItem(4, new HotbarItemData
                {
                    itemId = "food",
                    displayName = "Thức ăn [F / 5]",
                    icon = iconFood,
                    stackCount = foodCount,
                    maxStack = 20,
                    showCountWhenSingle = true
                });
            }

            int medCount = localInventory.GetCount(ResourceType.Medkit);
            if (medCount > 0)
            {
                hotbarController.SetSlotItem(5, new HotbarItemData
                {
                    itemId = "medkit",
                    displayName = "Thuốc cứu thương [H / 6]",
                    icon = iconMedkit,
                    stackCount = medCount,
                    maxStack = 20,
                    showCountWhenSingle = true
                });
            }

            int cryCount = localInventory.GetCount(ResourceType.BlueCrystal);
            if (cryCount > 0)
            {
                hotbarController.SetSlotItem(6, new HotbarItemData
                {
                    itemId = "crystal",
                    displayName = "Huyết Tinh Thạch",
                    icon = iconCrystal,
                    stackCount = cryCount,
                    maxStack = 99,
                    showCountWhenSingle = true
                });
            }

            hotbarController.SetSlotItem(7, new HotbarItemData
            {
                itemId = "notebook",
                displayName = "Sổ Tay Sinh Tồn [Tab]",
                icon = iconNotebook,
                stackCount = 1,
                maxStack = 1
            });

            if (localInventory.ActiveSlotIndex >= 0 && localInventory.ActiveSlotIndex < 4)
            {
                syncingSlot = true;
                hotbarController.SelectSlot(localInventory.ActiveSlotIndex, playSound: false, showName: false, snapOverlay: true);
                syncingSlot = false;
            }
        }

        private Sprite ResolveToolSprite(ToolItemData tool)
        {
            if (tool == null) return iconAxe;
            switch (tool.toolType)
            {
                case ToolType.Shotgun:
                    return iconShotgun != null ? iconShotgun : iconAxe;
                case ToolType.Pickaxe:
                    return iconPickaxe != null ? iconPickaxe : iconAxe;
                case ToolType.RepairHammer:
                    return iconWrench != null ? iconWrench : iconAxe;
                case ToolType.Flashlight:
                    return iconFlashlight != null ? iconFlashlight : iconAxe;
                default:
                    return iconAxe;
            }
        }

        private static Sprite CreateToolIconSprite(ToolType toolType)
        {
            const int s = 64;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color[] px = new Color[s * s];
            tex.SetPixels(px);

            Color wood = new Color(0.55f, 0.36f, 0.20f, 1f);
            Color steel = new Color(0.72f, 0.76f, 0.80f, 1f);
            Color darkSteel = new Color(0.32f, 0.35f, 0.38f, 1f);
            Color brass = new Color(0.86f, 0.68f, 0.30f, 1f);
            Color glow = new Color(1.0f, 0.92f, 0.52f, 1f);

            void DrawSeg(Vector2 a, Vector2 b, float r, Color c)
            {
                int steps = Mathf.CeilToInt(Vector2.Distance(a, b) * 2f) + 1;
                for (int i = 0; i <= steps; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(p.x - r));
                    int x1 = Mathf.Min(s - 1, Mathf.CeilToInt(p.x + r));
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(p.y - r));
                    int y1 = Mathf.Min(s - 1, Mathf.CeilToInt(p.y + r));
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                            if (Vector2.Distance(new Vector2(x, y), p) <= r)
                                tex.SetPixel(x, y, c);
                }
            }

            if (toolType == ToolType.Pickaxe)
            {
                DrawSeg(new Vector2(14, 12), new Vector2(48, 48), 3.0f, wood);
                DrawSeg(new Vector2(28, 52), new Vector2(54, 34), 4.2f, steel);
                DrawSeg(new Vector2(22, 48), new Vector2(28, 52), 2.5f, darkSteel);
                DrawSeg(new Vector2(54, 34), new Vector2(56, 26), 2.5f, darkSteel);
            }
            else if (toolType == ToolType.RepairHammer)
            {
                DrawSeg(new Vector2(14, 14), new Vector2(46, 46), 3.6f, new Color(0.68f, 0.22f, 0.16f, 1f));
                DrawSeg(new Vector2(36, 48), new Vector2(52, 34), 6.2f, steel);
                DrawSeg(new Vector2(44, 46), new Vector2(52, 54), 4.0f, darkSteel);
            }
            else
            {
                DrawSeg(new Vector2(16, 16), new Vector2(42, 42), 5.5f, darkSteel);
                DrawSeg(new Vector2(38, 38), new Vector2(48, 48), 7.5f, brass);
                DrawSeg(new Vector2(47, 47), new Vector2(53, 53), 5.5f, glow);
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
