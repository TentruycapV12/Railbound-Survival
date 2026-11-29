using UnityEngine;
using UnityEngine.UI;
using TrainSimulator.Core;
using TrainSimulator.Player;
using TrainSimulator.Train;

namespace TrainSimulator.UI
{
    public class HUDController : MonoBehaviour
    {
        [Header("Train HUD (Top-Left)")]
        [SerializeField] private Image fuelFill;
        [SerializeField] private Text fuelText;
        [SerializeField] private Image pressureFill;
        [SerializeField] private Text pressureText;
        [SerializeField] private Image durabilityFill;
        [SerializeField] private Text durabilityText;
        [SerializeField] private Text clockSpeedText;
        [SerializeField] private Text routeInfoText;

        [Header("Player HUD (Bottom-Left)")]
        [SerializeField] private Image healthFill;
        [SerializeField] private Text healthText;
        [SerializeField] private Image staminaFill;
        [SerializeField] private Text staminaText;
        [SerializeField] private Image hungerFill;
        [SerializeField] private Text hungerText;
        [SerializeField] private Image sanityFill;
        [SerializeField] private Text sanityText;

        [Header("Hotbar & Inventory (Bottom-Right)")]
        [SerializeField] private Image[] hotbarBackgrounds = new Image[4];
        [SerializeField] private Text[] hotbarLabels = new Text[4];
        [SerializeField] private Text inventorySummaryText;

        [Header("Center & Overlay")]
        [SerializeField] private GameObject promptContainer;
        [SerializeField] private Text promptText;
        [SerializeField] private Text notificationText;
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private Text gameOverReasonText;

        [Header("Scene References")]
        [SerializeField] private TrainSimulator.Player.Inventory inventory;
        [SerializeField] private InteractionSystem interactionSystem;
        [SerializeField] private PlayerToolController toolController;
        [SerializeField] private TimeManager timeManager;
        [SerializeField] private TrainController trainController;

        private float notificationTimer = 0f;
        private readonly Color activeSlotColor = new Color(0.86f, 0.56f, 0.14f, 0.96f);
        private readonly Color inactiveSlotColor = new Color(0.12f, 0.14f, 0.17f, 0.90f);

        public void InitializeRefs(
            Image fFill, Text fTxt, Image pFill, Text pTxt, Image dFill, Text dTxt, Text clkTxt, Text rtTxt,
            Image hpFill, Text hpTxt, Image stFill, Text stTxt, Image huFill, Text huTxt, Image saFill, Text saTxt,
            Image[] hbBgs, Text[] hbLbls, Text invTxt,
            GameObject prmptBox, Text prmptTxt, Text notifTxt, GameObject goPanel, Text goReason,
            TrainSimulator.Player.Inventory inv, InteractionSystem inter, PlayerToolController tCtrl, TimeManager tm, TrainController tc)
        {
            fuelFill = fFill; fuelText = fTxt;
            pressureFill = pFill; pressureText = pTxt;
            durabilityFill = dFill; durabilityText = dTxt;
            clockSpeedText = clkTxt; routeInfoText = rtTxt;
            healthFill = hpFill; healthText = hpTxt;
            staminaFill = stFill; staminaText = stTxt;
            hungerFill = huFill; hungerText = huTxt;
            sanityFill = saFill; sanityText = saTxt;
            hotbarBackgrounds = hbBgs; hotbarLabels = hbLbls;
            inventorySummaryText = invTxt;
            promptContainer = prmptBox; promptText = prmptTxt; notificationText = notifTxt;
            gameOverPanel = goPanel; gameOverReasonText = goReason;
            inventory = inv; interactionSystem = inter; toolController = tCtrl;
            timeManager = tm; trainController = tc;
        }

        /// <summary>
        /// Points the HUD at the player controlled on this machine. Needed in co-op, where the
        /// player is spawned at runtime and the scene's original player object is disabled.
        /// </summary>
        public void BindLocalPlayer(TrainSimulator.Player.Inventory inv, InteractionSystem inter, PlayerToolController tCtrl)
        {
            inventory = inv;
            interactionSystem = inter;
            toolController = tCtrl;
            RefreshHotbarAndInventory();
        }

        private void OnEnable()
        {
            EventBus.OnTimeUpdated += HandleTimeUpdated;
            EventBus.OnTrainStatsChanged += HandleTrainStats;
            EventBus.OnPlayerStatsChanged += HandlePlayerStats;
            EventBus.OnInventoryChanged += RefreshHotbarAndInventory;
            EventBus.OnHotbarChanged += HandleHotbarChanged;
            EventBus.OnNotification += HandleNotification;
            EventBus.OnGameOver += HandleGameOver;
            EventBus.OnRouteUpdated += HandleRouteUpdated;
            EventBus.OnEnemyKilled += HandleEnemyKilled;
        }

        private void OnDisable()
        {
            EventBus.OnTimeUpdated -= HandleTimeUpdated;
            EventBus.OnTrainStatsChanged -= HandleTrainStats;
            EventBus.OnPlayerStatsChanged -= HandlePlayerStats;
            EventBus.OnInventoryChanged -= RefreshHotbarAndInventory;
            EventBus.OnHotbarChanged -= HandleHotbarChanged;
            EventBus.OnNotification -= HandleNotification;
            EventBus.OnGameOver -= HandleGameOver;
            EventBus.OnRouteUpdated -= HandleRouteUpdated;
            EventBus.OnEnemyKilled -= HandleEnemyKilled;
        }

        private void Start()
        {
            EnhanceTextCrispness();
            if (GetComponent<TrainSimulator.UI.Inventory.SurvivalInventoryUI>() != null)
            {
                Transform oldStats = transform.Find("PlayerHUD_BottomLeft");
                if (oldStats != null) oldStats.gameObject.SetActive(false);
            }
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (promptContainer != null) promptContainer.SetActive(false);
            if (notificationText != null) notificationText.text = "[E] Interact  |  [T] Throttle  |  [F] Eat  |  [H] Heal  |  [F1] Speed";
            notificationTimer = 6f;
            RefreshHotbarAndInventory();
        }

        private void EnhanceTextCrispness()
        {
            Transform survivalRoot = transform.Find("SurvivalInventoryRoot");
            Text[] allTexts = GetComponentsInChildren<Text>(true);
            foreach (Text t in allTexts)
            {
                if (t == null) continue;
                if (survivalRoot != null && t.transform.IsChildOf(survivalRoot)) continue;
                t.fontSize = Mathf.Max(t.fontSize, 20);
                t.fontStyle = FontStyle.Bold;
                Outline ol = t.GetComponent<Outline>();
                if (ol == null) ol = t.gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(0f, 0f, 0f, 0.92f);
                ol.effectDistance = new Vector2(1.4f, -1.4f);
            }
        }

        private void Update()
        {
            if (promptText != null)
            {
                string prompt = string.Empty;
                if (GameManager.Instance == null || !GameManager.Instance.IsUIOpen)
                {
                    if (interactionSystem != null && !string.IsNullOrEmpty(interactionSystem.CurrentPrompt))
                        prompt = interactionSystem.CurrentPrompt;
                    else if (toolController != null && !string.IsNullOrEmpty(toolController.LookTargetPrompt))
                        prompt = toolController.LookTargetPrompt;
                }

                promptText.text = prompt;
                bool show = !string.IsNullOrEmpty(prompt);
                if (promptContainer != null) promptContainer.SetActive(show);
                else promptText.gameObject.SetActive(show);
            }

            if (notificationTimer > 0f)
            {
                notificationTimer -= Time.deltaTime;
                if (notificationTimer <= 0f && notificationText != null)
                    notificationText.text = string.Empty;
            }
        }

        private void HandleTimeUpdated(int day, float hour24, bool isNight)
        {
            if (clockSpeedText == null) return;
            int h = Mathf.FloorToInt(hour24);
            int m = Mathf.FloorToInt((hour24 - h) * 60f);
            float spd = trainController != null ? trainController.CurrentSpeed : 0f;
            string thr = trainController != null ? trainController.CurrentThrottle.ToString().ToUpper() : "STOP";
            string phase = isNight ? "BLOOD MOON" : "DAY";
            string ff = (timeManager != null && timeManager.IsFastForward) ? " [x15]" : "";
            clockSpeedText.text = $"DAY {day}/5  {h:00}:{m:00} ({phase}){ff}\nTHR: {thr}  |  SPD: {spd:0.0} m/s  [T]";
        }

        private void HandleRouteUpdated(float progress01, float distM, string nextStop, bool inSafeZone)
        {
            if (routeInfoText == null) return;
            string safeTag = inSafeZone ? "  [SAFE OUTPOST]" : "";
            routeInfoText.text = $"ROUTE: {(progress01 * 100f):0}% ({distM:0}m)  |  Next: {nextStop}{safeTag}";
            routeInfoText.color = inSafeZone ? new Color(0.45f, 0.95f, 0.55f) : new Color(0.82f, 0.90f, 1.0f);
        }

        private void HandleTrainStats(float fuel, float pressure, float durability, float speed)
        {
            float maxF = (trainController != null && trainController.Stats != null) ? trainController.Stats.MaxFuel : 100f;
            float maxP = (trainController != null && trainController.Stats != null) ? trainController.Stats.MaxPressure : 100f;
            float maxD = (trainController != null && trainController.Stats != null) ? trainController.Stats.MaxDurability : 1000f;

            if (fuelFill != null) fuelFill.fillAmount = Mathf.Clamp01(fuel / maxF);
            if (fuelText != null) fuelText.text = $"FUEL: {fuel:0} / {maxF:0}";

            if (pressureFill != null)
            {
                pressureFill.fillAmount = Mathf.Clamp01(pressure / maxP);
                pressureFill.color = pressure >= 95f ? new Color(0.95f, 0.2f, 0.2f) : new Color(0.92f, 0.65f, 0.14f);
            }
            if (pressureText != null)
            {
                string warn = pressure >= 95f ? " [DANGER!]" : "";
                pressureText.text = $"PRESSURE: {pressure:0} / {maxP:0}{warn}";
            }

            if (durabilityFill != null) durabilityFill.fillAmount = Mathf.Clamp01(durability / maxD);
            if (durabilityText != null) durabilityText.text = $"DURABILITY: {durability:0} / {maxD:0}";
        }

        private void HandlePlayerStats(float hp, float stamina, float hunger, float sanity)
        {
            if (healthFill != null) healthFill.fillAmount = Mathf.Clamp01(hp / 100f);
            if (healthText != null) healthText.text = $"HP: {hp:0} / 100";

            if (staminaFill != null) staminaFill.fillAmount = Mathf.Clamp01(stamina / 100f);
            if (staminaText != null) staminaText.text = $"STAMINA: {stamina:0} / 100";

            if (hungerFill != null) hungerFill.fillAmount = Mathf.Clamp01(hunger / 100f);
            if (hungerText != null) hungerText.text = $"HUNGER: {hunger:0} / 100";

            if (sanityFill != null) sanityFill.fillAmount = Mathf.Clamp01(sanity / 100f);
            if (sanityText != null) sanityText.text = $"SANITY: {sanity:0} / 100";
        }

        private void HandleHotbarChanged(int activeIndex)
        {
            RefreshHotbarAndInventory();
        }

        private void HandleEnemyKilled(int kills)
        {
            RefreshHotbarAndInventory();
        }

        private void RefreshHotbarAndInventory()
        {
            if (inventory == null) return;

            for (int i = 0; i < 4; i++)
            {
                if (hotbarBackgrounds != null && i < hotbarBackgrounds.Length && hotbarBackgrounds[i] != null)
                {
                    hotbarBackgrounds[i].color = (i == inventory.ActiveSlotIndex) ? activeSlotColor : inactiveSlotColor;
                }
                if (hotbarLabels != null && i < hotbarLabels.Length && hotbarLabels[i] != null)
                {
                    ToolItemData tool = (inventory.Hotbar != null && i < inventory.Hotbar.Length) ? inventory.Hotbar[i] : null;
                    string label = tool != null ? tool.displayName : "Empty";
                    hotbarLabels[i].text = $"[{i + 1}]\n{label}";
                }
            }

            if (inventorySummaryText != null)
            {
                int kills = GameManager.Instance != null ? GameManager.Instance.ZombiesKilled : 0;
                inventorySummaryText.text =
                    $"Wood:{inventory.GetCount(ResourceType.Wood)} | Coal:{inventory.GetCount(ResourceType.Coal)} | Ore:{inventory.GetCount(ResourceType.IronOre)} | Ingot:{inventory.GetCount(ResourceType.IronIngot)} | Cry:{inventory.GetCount(ResourceType.BlueCrystal)}\n" +
                    $"Ammo:{inventory.GetCount(ResourceType.ShotgunAmmo)} | Food[F]:{inventory.GetCount(ResourceType.Food)} | Med[H]:{inventory.GetCount(ResourceType.Medkit)} | Kills:{kills}";
            }
        }

        private void HandleNotification(string msg)
        {
            if (notificationText == null) return;
            notificationText.text = msg;
            notificationTimer = 3.5f;
        }

        private void HandleGameOver(string reason)
        {
            if (gameOverPanel != null) gameOverPanel.SetActive(true);
            if (gameOverReasonText != null) gameOverReasonText.text = $"{reason}\nPress [R] to Restart";
        }
    }
}
