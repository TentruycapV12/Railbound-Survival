#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Railbound.UI.RailboundHUD.Editor
{
    /// <summary>
    /// One-click Editor builder (Tools/Railbound/Build Complete HUD) that generates the complete
    /// Industrial Bio-Horror sprite & URP LiquidWave material suite, constructs the unified
    /// 1920x1080 Canvas containing both the Bottom-Left Survival HUD and the seamless 1x9
    /// Bottom-Center Hotbar, and automatically wires every SerializeField.
    /// </summary>
    public static class RailboundHUDBuilder
    {
        private const string RootFolder = "Assets/UI/RailboundHUD";
        private const string ArtFolder = RootFolder + "/Art";
        private const string MaterialsFolder = RootFolder + "/Materials";
        private const string ShaderAssetPath = RootFolder + "/Shaders/UI_LiquidWave.shader";
        private const string LiquidShaderName = "Railbound/RailboundHUD_LiquidWave";
        private const string CanvasName = "RailboundHUD_Canvas";

        // Palette calibrated directly from the Railbound Survival HUD + Hotbar reference image
        private static readonly Color BrassHighlight = Hex("#E2CB8E");
        private static readonly Color BrassMid       = Hex("#8C6E42");
        private static readonly Color BrassShadow    = Hex("#3C2A1D");
        private static readonly Color BrassDarkLip   = Hex("#1D1612");
        private static readonly Color CorkLight      = Hex("#8E613B");
        private static readonly Color CorkDark       = Hex("#4A2E19");

        private static readonly Color HealthBody     = Hex("#8A0B20");
        private static readonly Color HealthSurface  = Hex("#D5637C");
        private static readonly Color HealthBack     = Hex("#460410");

        private static readonly Color StaminaFillHi  = Hex("#E0C37B");
        private static readonly Color StaminaFillMid = Hex("#C9A761");
        private static readonly Color StaminaFillLo  = Hex("#8A6832");
        private static readonly Color CapRedLight    = Hex("#821B28");
        private static readonly Color CapRedDark     = Hex("#28070C");

        private static readonly Color HungerBody     = Hex("#DF8517");
        private static readonly Color HungerSurface  = Hex("#FFD992");
        private static readonly Color HungerBack     = Hex("#8A450A");

        private static readonly Color ThirstBody     = Hex("#1A86A8");
        private static readonly Color ThirstSurface  = Hex("#7CE4F5");
        private static readonly Color ThirstBack     = Hex("#0D465E");

        private static readonly Color SanityBody     = Hex("#8934DA");
        private static readonly Color SanitySurface  = Hex("#DF96FF");
        private static readonly Color SanityBack     = Hex("#471278");

        private static readonly Color VeinsViolet    = Hex("#7D26AC");
        private static readonly Color VeinsCrimson   = Hex("#4E1248");
        private static readonly Color LockPewterHi   = Hex("#C5BCB2");
        private static readonly Color LockPewterLo   = Hex("#7D736A");
        private static readonly Color BlueprintCyan  = Hex("#A3CDD9");
        private static readonly Color BlueprintGlow  = Hex("#59B3CC");

        // Hotbar 1-9 sampled palette
        private static readonly Color SlotBgDark     = Hex("#242E25");
        private static readonly Color SlotFrameEdge  = Hex("#55594B");
        private static readonly Color SlotGoldHi     = Hex("#ECD794");
        private static readonly Color SlotGoldMid    = Hex("#C7A85E");
        private static readonly Color SlotGoldShadow = Hex("#7C6534");
        private static readonly Color BloodStainHi   = Hex("#7D0E16");
        private static readonly Color BloodStainDark = Hex("#45060A");
        private static readonly Color DurabilityBg   = Hex("#141913");

        [MenuItem("Tools/Railbound/Build Complete HUD")]
        public static void BuildCompleteHUD()
        {
            EnsureFolder(RootFolder);
            EnsureFolder(ArtFolder);
            EnsureFolder(MaterialsFolder);

            Dictionary<string, Sprite> sprites = GenerateAndLoadSprites();
            Dictionary<string, Material> materials = CreateOrUpdateLiquidMaterials();
            TMP_FontAsset tmpFont = ResolveOrCreateTMPFont();

            // 1. Canvas Setup (Scale With Screen Size, 1920x1080, Match 0.5)
            GameObject canvasGo = FindOrCreateCanvas();
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100f;

            // Clean idempotent rebuild of managed children
            DestroyChildIfExists(canvasGo.transform, "Screen_SanityGlitchOverlay");
            DestroyChildIfExists(canvasGo.transform, "SurvivalHUD_Root");
            DestroyChildIfExists(canvasGo.transform, "Hotbar_Root");

            // 2. Full-screen peripheral Sanity overlay (behind HUD so HUD stays crisp)
            GameObject screenOverlayGo = CreateUIObject("Screen_SanityGlitchOverlay", canvasGo.transform);
            SetStretchFull(screenOverlayGo.GetComponent<RectTransform>());
            AddUIImage(screenOverlayGo, sprites["spr_screen_sanity_vignette"], Color.white);
            CanvasGroup screenGlitchGroup = screenOverlayGo.AddComponent<CanvasGroup>();
            screenGlitchGroup.alpha = 0f;
            screenGlitchGroup.interactable = false;
            screenGlitchGroup.blocksRaycasts = false;

            // 3. Part A — Bottom-Left Survival HUD
            SurvivalHUDController hudController = BuildSurvivalHUDCluster(canvasGo.transform, sprites, materials, tmpFont, screenGlitchGroup);

            // 4. Part B — Seamless 1x9 Bottom-Center Hotbar
            HotbarController hotbarController = BuildHotbar1To9(canvasGo.transform, sprites, tmpFont);

            // 5. Unified Debug Tester (HUD + Hotbar + 6 preloaded sample icons)
            HUDDebugTester debugTester = canvasGo.GetComponent<HUDDebugTester>();
            if (debugTester == null)
                debugTester = canvasGo.AddComponent<HUDDebugTester>();

            SerializedObject testerSo = new SerializedObject(debugTester);
            testerSo.FindProperty("hudController").objectReferenceValue = hudController;
            testerSo.FindProperty("hotbarController").objectReferenceValue = hotbarController;
            testerSo.FindProperty("sampleAxeIcon").objectReferenceValue = sprites["icon_item_axe"];
            testerSo.FindProperty("sampleShotgunIcon").objectReferenceValue = sprites["icon_item_shotgun"];
            testerSo.FindProperty("sampleCookedMeatIcon").objectReferenceValue = sprites["icon_item_cooked_meat"];
            testerSo.FindProperty("sampleCanteenIcon").objectReferenceValue = sprites["icon_item_canteen"];
            testerSo.FindProperty("sampleAetheriumIcon").objectReferenceValue = sprites["icon_item_aetherium"];
            testerSo.FindProperty("sampleNotebookIcon").objectReferenceValue = sprites["icon_item_notebook"];
            testerSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(debugTester);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = canvasGo;

            Debug.Log("[RailboundHUDBuilder] Built complete Survival HUD + seamless 1x9 Hotbar under RailboundHUD_Canvas and wired all references.");
        }

        // =====================================================================
        // PART A: SURVIVAL HUD (BOTTOM-LEFT)
        // =====================================================================

        private static SurvivalHUDController BuildSurvivalHUDCluster(
            Transform canvasTransform,
            Dictionary<string, Sprite> sprites,
            Dictionary<string, Material> materials,
            TMP_FontAsset tmpFont,
            CanvasGroup screenGlitchGroup)
        {
            GameObject hudRootGo = CreateUIObject("SurvivalHUD_Root", canvasTransform);
            SetBottomLeft(hudRootGo.GetComponent<RectTransform>(), new Vector2(40f, 34f), new Vector2(520f, 320f));
            SurvivalHUDController controller = hudRootGo.AddComponent<SurvivalHUDController>();

            GameObject shakeGo = CreateUIObject("HUD_ShakeContainer", hudRootGo.transform);
            RectTransform shakeRt = shakeGo.GetComponent<RectTransform>();
            SetBottomLeft(shakeRt, Vector2.zero, new Vector2(520f, 320f));

            // Core Health & 270° Stamina Gauge
            GameObject coreGo = CreateUIObject("Core_HealthStamina", shakeGo.transform);
            SetBottomLeftCentered(coreGo.GetComponent<RectTransform>(), new Vector2(148f, 132f), new Vector2(260f, 260f));

            GameObject stamBgGo = CreateUIObject("Stamina_Background", coreGo.transform);
            SetCentered(stamBgGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(256f, 256f), 15f);
            Image stamBgImg = AddUIImage(stamBgGo, sprites["spr_stamina_arc_bg"], Color.white);
            stamBgImg.type = Image.Type.Filled;
            stamBgImg.fillMethod = Image.FillMethod.Radial360;
            stamBgImg.fillOrigin = (int)Image.Origin360.Bottom;
            stamBgImg.fillClockwise = true;
            stamBgImg.fillAmount = 0.75f;

            GameObject stamFillGo = CreateUIObject("Stamina_Fill", coreGo.transform);
            SetCentered(stamFillGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(256f, 256f), 15f);
            Image stamFillImg = AddUIImage(stamFillGo, sprites["spr_stamina_arc_fill"], Color.white);
            stamFillImg.type = Image.Type.Filled;
            stamFillImg.fillMethod = Image.FillMethod.Radial360;
            stamFillImg.fillOrigin = (int)Image.Origin360.Bottom;
            stamFillImg.fillClockwise = true;
            stamFillImg.fillAmount = 0.62f;

            GameObject stamCapGo = CreateUIObject("Stamina_CapOverlay", coreGo.transform);
            SetCentered(stamCapGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(256f, 256f), 15f);
            Image stamCapImg = AddUIImage(stamCapGo, sprites["spr_stamina_cap_striped"], Color.white);
            stamCapImg.type = Image.Type.Filled;
            stamCapImg.fillMethod = Image.FillMethod.Radial360;
            stamCapImg.fillOrigin = (int)Image.Origin360.Right;
            stamCapImg.fillClockwise = false;
            stamCapImg.fillAmount = 0f;

            GameObject stamNeedleGo = CreateUIObject("Stamina_Needle", coreGo.transform);
            RectTransform stamNeedleRt = stamNeedleGo.GetComponent<RectTransform>();
            SetCentered(stamNeedleRt, Vector2.zero, new Vector2(64f, 256f), -25f);
            AddUIImage(stamNeedleGo, sprites["spr_stamina_needle"], Color.white);

            GameObject healthMaskGo = CreateUIObject("Health_Mask", coreGo.transform);
            SetCentered(healthMaskGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(142f, 142f));
            AddUIImage(healthMaskGo, sprites["spr_health_mask"], Color.white);
            healthMaskGo.AddComponent<Mask>().showMaskGraphic = false;

            GameObject healthLiquidGo = CreateUIObject("Health_LiquidFill", healthMaskGo.transform);
            SetCentered(healthLiquidGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(148f, 148f));
            Image healthFillImg = AddUIImage(healthLiquidGo, sprites["spr_white_square"], Color.white);
            healthFillImg.material = materials["Mat_HealthLiquid"];
            LiquidWobbleDriver healthWobble = healthLiquidGo.AddComponent<LiquidWobbleDriver>();

            GameObject healthFrameGo = CreateUIObject("Health_GlassFrame", coreGo.transform);
            SetCentered(healthFrameGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(174f, 174f));
            AddUIImage(healthFrameGo, sprites["spr_health_glass_frame"], Color.white);

            GameObject healthWarnGo = CreateUIObject("Health_StatusWarning", coreGo.transform);
            SetCentered(healthWarnGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(192f, 192f));
            Image healthWarnImg = AddUIImage(healthWarnGo, sprites["spr_health_warning_ring"], new Color(1f, 1f, 1f, 0f));

            // Sanity Test-Tube (Upper-Left)
            GameObject sanityGo = CreateUIObject("Sub_Sanity", shakeGo.transform);
            SetBottomLeftCentered(sanityGo.GetComponent<RectTransform>(), new Vector2(54f, 224f), new Vector2(50f, 142f), -36f);

            GameObject sanityVeinsGo = CreateUIObject("Sanity_VeinsOverlay", sanityGo.transform);
            SetCentered(sanityVeinsGo.GetComponent<RectTransform>(), new Vector2(18f, -18f), new Vector2(210f, 220f), 36f);
            AddUIImage(sanityVeinsGo, sprites["spr_sanity_veins_hud"], Color.white);
            CanvasGroup sanityVeinsGroup = sanityVeinsGo.AddComponent<CanvasGroup>();
            sanityVeinsGroup.alpha = 0f;
            sanityVeinsGroup.interactable = false;
            sanityVeinsGroup.blocksRaycasts = false;

            GameObject sanityMaskGo = CreateUIObject("Sanity_Mask", sanityGo.transform);
            SetCentered(sanityMaskGo.GetComponent<RectTransform>(), new Vector2(0f, -10f), new Vector2(36f, 112f));
            AddUIImage(sanityMaskGo, sprites["spr_sanity_vial_mask"], Color.white);
            sanityMaskGo.AddComponent<Mask>().showMaskGraphic = false;

            GameObject sanityLiquidGo = CreateUIObject("Sanity_LiquidFill", sanityMaskGo.transform);
            SetCentered(sanityLiquidGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(44f, 118f));
            Image sanityFillImg = AddUIImage(sanityLiquidGo, sprites["spr_white_square"], Color.white);
            sanityFillImg.material = materials["Mat_SanityLiquid"];
            LiquidWobbleDriver sanityWobble = sanityLiquidGo.AddComponent<LiquidWobbleDriver>();

            GameObject sanityFrameGo = CreateUIObject("Sanity_Frame", sanityGo.transform);
            SetCentered(sanityFrameGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(52f, 146f));
            AddUIImage(sanityFrameGo, sprites["spr_sanity_vial_frame"], Color.white);

            GameObject traumaLockGo = CreateUIObject("TraumaLock_Icon", sanityGo.transform);
            SetCentered(traumaLockGo.GetComponent<RectTransform>(), new Vector2(-42f, 22f), new Vector2(30f, 34f), 36f);
            AddUIImage(traumaLockGo, sprites["spr_trauma_lock"], Color.white);
            traumaLockGo.SetActive(false);

            // Hunger (Drumstick) & Thirst (Water Bottle) — Lower-Right of Health Globe
            GameObject hungerThirstGo = CreateUIObject("Sub_HungerThirst", shakeGo.transform);
            SetBottomLeft(hungerThirstGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(520f, 320f));

            GameObject thirstGo = CreateUIObject("Thirst_Container", hungerThirstGo.transform);
            RectTransform thirstRt = thirstGo.GetComponent<RectTransform>();
            SetBottomLeftCentered(thirstRt, new Vector2(264f, 92f), new Vector2(58f, 116f), -30f);

            GameObject thirstMaskGo = CreateUIObject("Thirst_Mask", thirstGo.transform);
            SetCentered(thirstMaskGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(58f, 116f));
            AddUIImage(thirstMaskGo, sprites["spr_thirst_bottle_mask"], Color.white);
            thirstMaskGo.AddComponent<Mask>().showMaskGraphic = false;

            GameObject thirstLiquidGo = CreateUIObject("Thirst_LiquidFill", thirstMaskGo.transform);
            SetCentered(thirstLiquidGo.GetComponent<RectTransform>(), new Vector2(0f, -8f), new Vector2(116f, 108f), 30f);
            Image thirstFillImg = AddUIImage(thirstLiquidGo, sprites["spr_white_square"], Color.white);
            thirstFillImg.material = materials["Mat_ThirstLiquid"];
            LiquidWobbleDriver thirstWobble = thirstLiquidGo.AddComponent<LiquidWobbleDriver>();

            GameObject thirstFrameGo = CreateUIObject("Thirst_Frame", thirstGo.transform);
            SetCentered(thirstFrameGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(58f, 116f));
            AddUIImage(thirstFrameGo, sprites["spr_thirst_bottle_frame"], Color.white);

            GameObject hungerGo = CreateUIObject("Hunger_Container", hungerThirstGo.transform);
            RectTransform hungerRt = hungerGo.GetComponent<RectTransform>();
            SetBottomLeftCentered(hungerRt, new Vector2(332f, 86f), new Vector2(92f, 144f), -38f);

            GameObject hungerMaskGo = CreateUIObject("Hunger_Mask", hungerGo.transform);
            SetCentered(hungerMaskGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(92f, 144f));
            AddUIImage(hungerMaskGo, sprites["spr_hunger_drumstick_mask"], Color.white);
            hungerMaskGo.AddComponent<Mask>().showMaskGraphic = false;

            GameObject hungerLiquidGo = CreateUIObject("Hunger_LiquidFill", hungerMaskGo.transform);
            SetCentered(hungerLiquidGo.GetComponent<RectTransform>(), new Vector2(0f, -4f), new Vector2(158f, 140f), 38f);
            Image hungerFillImg = AddUIImage(hungerLiquidGo, sprites["spr_white_square"], Color.white);
            hungerFillImg.material = materials["Mat_HungerLiquid"];
            LiquidWobbleDriver hungerWobble = hungerLiquidGo.AddComponent<LiquidWobbleDriver>();

            GameObject hungerFrameGo = CreateUIObject("Hunger_Frame", hungerGo.transform);
            SetCentered(hungerFrameGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(92f, 144f));
            AddUIImage(hungerFrameGo, sprites["spr_hunger_drumstick_frame"], Color.white);

            // Memory Retention Alert — Positioned cleanly at right edge above Slot 1 (matching reference)
            GameObject retentionGo = CreateUIObject("Alert_MemoryRetention", shakeGo.transform);
            SetBottomLeftCentered(retentionGo.GetComponent<RectTransform>(), new Vector2(464f, 118f), new Vector2(68f, 68f));
            CanvasGroup retentionGroup = retentionGo.AddComponent<CanvasGroup>();
            retentionGroup.alpha = 0f;
            retentionGroup.interactable = false;
            retentionGroup.blocksRaycasts = false;

            GameObject retentionIconGo = CreateUIObject("Retention_Icon", retentionGo.transform);
            SetCentered(retentionIconGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(64f, 64f));
            AddUIImage(retentionIconGo, sprites["spr_retention_blueprint"], Color.white);

            GameObject retentionBadgeGo = CreateUIObject("Retention_CountBadge", retentionGo.transform);
            SetCentered(retentionBadgeGo.GetComponent<RectTransform>(), new Vector2(24f, 22f), new Vector2(26f, 26f));
            AddUIImage(retentionBadgeGo, sprites["spr_health_mask"], new Color(0.09f, 0.19f, 0.24f, 0.94f));

            GameObject retentionTextGo = CreateUIObject("Retention_CountText", retentionBadgeGo.transform);
            SetStretchFull(retentionTextGo.GetComponent<RectTransform>());
            TextMeshProUGUI retentionTmp = AddTMPText(retentionTextGo, tmpFont, "0", 16f, FontStyles.Bold, TextAlignmentOptions.Center, Hex("#D8F3FA"));

            // Wire SurvivalHUDController SerializeFields
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("healthLiquidDriver").objectReferenceValue = healthWobble;
            so.FindProperty("healthFillImage").objectReferenceValue = healthFillImg;
            so.FindProperty("healthWarningBorder").objectReferenceValue = healthWarnImg;
            so.FindProperty("staminaFillImage").objectReferenceValue = stamFillImg;
            so.FindProperty("staminaCapOverlay").objectReferenceValue = stamCapImg;
            so.FindProperty("staminaNeedle").objectReferenceValue = stamNeedleRt;
            so.FindProperty("hungerLiquidDriver").objectReferenceValue = hungerWobble;
            so.FindProperty("hungerFillImage").objectReferenceValue = hungerFillImg;
            so.FindProperty("hungerContainer").objectReferenceValue = hungerRt;
            so.FindProperty("thirstLiquidDriver").objectReferenceValue = thirstWobble;
            so.FindProperty("thirstFillImage").objectReferenceValue = thirstFillImg;
            so.FindProperty("thirstContainer").objectReferenceValue = thirstRt;
            so.FindProperty("sanityLiquidDriver").objectReferenceValue = sanityWobble;
            so.FindProperty("sanityFillImage").objectReferenceValue = sanityFillImg;
            so.FindProperty("sanityVeinsGroup").objectReferenceValue = sanityVeinsGroup;
            so.FindProperty("screenGlitchOverlay").objectReferenceValue = screenGlitchGroup;
            so.FindProperty("traumaLockIcon").objectReferenceValue = traumaLockGo;
            so.FindProperty("retentionAlertGroup").objectReferenceValue = retentionGroup;
            so.FindProperty("retentionCountText").objectReferenceValue = retentionTmp;
            so.FindProperty("hudShakeContainer").objectReferenceValue = shakeRt;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);

            return controller;
        }

        // =====================================================================
        // PART B: SEAMLESS 1x9 HOTBAR (BOTTOM-CENTER / OFFSET RIGHT OF HUD)
        // =====================================================================

        private static HotbarController BuildHotbar1To9(
            Transform canvasTransform,
            Dictionary<string, Sprite> sprites,
            TMP_FontAsset tmpFont)
        {
            const float slotSize = 76f;
            const float barWidth = slotSize * HotbarController.SlotCount; // 684px seamless 1x9 row

            GameObject hotbarRootGo = CreateUIObject("Hotbar_Root", canvasTransform);
            RectTransform hotbarRootRt = hotbarRootGo.GetComponent<RectTransform>();
            hotbarRootRt.anchorMin = new Vector2(0.5f, 0f);
            hotbarRootRt.anchorMax = new Vector2(0.5f, 0f);
            hotbarRootRt.pivot = new Vector2(0.5f, 0f);
            // Offset slightly right of Bottom-Center so it sits cleanly beside the Survival HUD
            hotbarRootRt.anchoredPosition = new Vector2(64f, 34f);
            hotbarRootRt.sizeDelta = new Vector2(barWidth, slotSize + 38f);

            AudioSource audioSrc = hotbarRootGo.AddComponent<AudioSource>();
            audioSrc.playOnAwake = false;
            audioSrc.spatialBlend = 0f;

            HotbarController hotbarCtrl = hotbarRootGo.AddComponent<HotbarController>();

            // Floating Selected Item Name Banner (above the Hotbar, holds 2s then fades out)
            GameObject itemNameBannerGo = CreateUIObject("ItemName_Banner", hotbarRootGo.transform);
            RectTransform bannerRt = itemNameBannerGo.GetComponent<RectTransform>();
            bannerRt.anchorMin = new Vector2(0.5f, 1f);
            bannerRt.anchorMax = new Vector2(0.5f, 1f);
            bannerRt.pivot = new Vector2(0.5f, 1f);
            bannerRt.anchoredPosition = new Vector2(0f, 0f);
            bannerRt.sizeDelta = new Vector2(440f, 30f);

            CanvasGroup itemNameGroup = itemNameBannerGo.AddComponent<CanvasGroup>();
            itemNameGroup.alpha = 0f;
            itemNameGroup.interactable = false;
            itemNameGroup.blocksRaycasts = false;

            GameObject itemNameTextGo = CreateUIObject("ItemName_Text", itemNameBannerGo.transform);
            SetStretchFull(itemNameTextGo.GetComponent<RectTransform>());
            TextMeshProUGUI itemNameTmp = AddTMPText(itemNameTextGo, tmpFont, "", 19f, FontStyles.Normal, TextAlignmentOptions.Center, Hex("#EDE3C6"));
            itemNameTmp.outlineWidth = 0.22f;
            itemNameTmp.outlineColor = new Color32(12, 12, 10, 220);

            // Hotbar Bar Container (houses the 1x9 HorizontalLayoutGroup + top-layer golden selection frame)
            GameObject barFrameGo = CreateUIObject("Hotbar_BarFrame", hotbarRootGo.transform);
            RectTransform barFrameRt = barFrameGo.GetComponent<RectTransform>();
            barFrameRt.anchorMin = new Vector2(0.5f, 0f);
            barFrameRt.anchorMax = new Vector2(0.5f, 0f);
            barFrameRt.pivot = new Vector2(0.5f, 0f);
            barFrameRt.anchoredPosition = Vector2.zero;
            barFrameRt.sizeDelta = new Vector2(barWidth, slotSize);

            // Seamless 1x9 HorizontalLayoutGroup (Spacing = 0, single continuous horizontal row)
            GameObject slotsRowGo = CreateUIObject("Hotbar_SlotsRow", barFrameGo.transform);
            SetStretchFull(slotsRowGo.GetComponent<RectTransform>());
            HorizontalLayoutGroup hlg = slotsRowGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 0f;
            hlg.padding = new RectOffset(0, 0, 0, 0);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            HotbarSlotUI[] slotUIs = new HotbarSlotUI[HotbarController.SlotCount];

            for (int i = 0; i < HotbarController.SlotCount; i++)
            {
                int keyNum = i + 1;
                GameObject slotGo = CreateUIObject($"Hotbar_Slot_{keyNum}", slotsRowGo.transform);
                LayoutElement le = slotGo.AddComponent<LayoutElement>();
                le.preferredWidth = slotSize;
                le.preferredHeight = slotSize;

                HotbarSlotUI slotUI = slotGo.AddComponent<HotbarSlotUI>();

                // 1. Frosted dark-olive glass & weathered brass border backdrop
                Image bgImg = AddUIImage(slotGo, sprites["spr_hotbar_slot_bg"], Color.white);

                // 2. Item_Icon (Preserve Aspect = true)
                GameObject iconGo = CreateUIObject("Item_Icon", slotGo.transform);
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = Vector2.zero;
                iconRt.anchorMax = Vector2.one;
                iconRt.offsetMin = new Vector2(9f, 12f);
                iconRt.offsetMax = new Vector2(-9f, -9f);
                Image iconImg = AddUIImage(iconGo, null, Color.white);
                iconImg.preserveAspect = true;
                iconImg.enabled = false;

                // 3. BloodStain_Overlay (crimson monster blood splatter in corner for uncleaned weapons)
                GameObject bloodGo = CreateUIObject("BloodStain_Overlay", slotGo.transform);
                SetStretchFull(bloodGo.GetComponent<RectTransform>());
                Image bloodImg = AddUIImage(bloodGo, sprites["spr_hotbar_bloodstain"], new Color(1f, 1f, 1f, 0.90f));
                bloodImg.enabled = false;

                // 4. Durability_Bar (slim bar hugging bottom edge, auto-hidden if item has no durability)
                GameObject durRootGo = CreateUIObject("Durability_Bar", slotGo.transform);
                RectTransform durRootRt = durRootGo.GetComponent<RectTransform>();
                durRootRt.anchorMin = new Vector2(0f, 0f);
                durRootRt.anchorMax = new Vector2(1f, 0f);
                durRootRt.pivot = new Vector2(0.5f, 0f);
                durRootRt.offsetMin = new Vector2(7f, 6f);
                durRootRt.offsetMax = new Vector2(-7f, 11f);
                AddUIImage(durRootGo, sprites["spr_white_square"], DurabilityBg);

                GameObject durFillGo = CreateUIObject("Durability_Fill", durRootGo.transform);
                SetStretchFull(durFillGo.GetComponent<RectTransform>());
                Image durFillImg = AddUIImage(durFillGo, sprites["spr_white_square"], SlotGoldMid);
                durFillImg.type = Image.Type.Filled;
                durFillImg.fillMethod = Image.FillMethod.Horizontal;
                durFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
                durFillImg.fillAmount = 1f;
                durRootGo.SetActive(false);

                // 5. Shortcut Key Label (1–9, top-left corner)
                GameObject keyNumGo = CreateUIObject("Shortcut_Number", slotGo.transform);
                RectTransform keyNumRt = keyNumGo.GetComponent<RectTransform>();
                keyNumRt.anchorMin = new Vector2(0f, 1f);
                keyNumRt.anchorMax = new Vector2(0f, 1f);
                keyNumRt.pivot = new Vector2(0f, 1f);
                keyNumRt.anchoredPosition = new Vector2(6f, -4f);
                keyNumRt.sizeDelta = new Vector2(22f, 20f);
                TextMeshProUGUI keyNumTmp = AddTMPText(keyNumGo, tmpFont, keyNum.ToString(), 14f, FontStyles.Bold, TextAlignmentOptions.TopLeft, Hex("#BEB596"));

                // 6. StackCount_Text (bottom-right corner for consumables & ammo)
                GameObject stackGo = CreateUIObject("StackCount_Text", slotGo.transform);
                RectTransform stackRt = stackGo.GetComponent<RectTransform>();
                stackRt.anchorMin = new Vector2(1f, 0f);
                stackRt.anchorMax = new Vector2(1f, 0f);
                stackRt.pivot = new Vector2(1f, 0f);
                stackRt.anchoredPosition = new Vector2(-6f, 11f);
                stackRt.sizeDelta = new Vector2(36f, 22f);
                TextMeshProUGUI stackTmp = AddTMPText(stackGo, tmpFont, "", 15f, FontStyles.Bold, TextAlignmentOptions.BottomRight, Hex("#F2EBDA"));
                stackTmp.outlineWidth = 0.25f;
                stackTmp.outlineColor = new Color32(10, 10, 8, 230);
                stackTmp.enabled = false;

                // 7. Per-slot fallback selected border
                GameObject selFrameGo = CreateUIObject("Selected_Frame", slotGo.transform);
                SetStretchFull(selFrameGo.GetComponent<RectTransform>());
                Image selFrameImg = AddUIImage(selFrameGo, sprites["spr_hotbar_slot_selected"], Color.white);
                selFrameImg.enabled = false;

                // Wire HotbarSlotUI SerializeFields
                SerializedObject slotSo = new SerializedObject(slotUI);
                slotSo.FindProperty("backgroundImage").objectReferenceValue = bgImg;
                slotSo.FindProperty("selectedFrameImage").objectReferenceValue = selFrameImg;
                slotSo.FindProperty("shortcutNumberText").objectReferenceValue = keyNumTmp;
                slotSo.FindProperty("itemIcon").objectReferenceValue = iconImg;
                slotSo.FindProperty("bloodStainOverlay").objectReferenceValue = bloodImg;
                slotSo.FindProperty("stackCountText").objectReferenceValue = stackTmp;
                slotSo.FindProperty("durabilityBarRoot").objectReferenceValue = durRootGo;
                slotSo.FindProperty("durabilityFillImage").objectReferenceValue = durFillImg;
                slotSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(slotUI);

                slotUIs[i] = slotUI;
            }

            // Top-layer raised glowing brass-gold Selection Overlay (draws OVER adjacent slot seams!)
            GameObject selOverlayGo = CreateUIObject("SelectionHighlight_Overlay", barFrameGo.transform);
            RectTransform selOverlayRt = selOverlayGo.GetComponent<RectTransform>();
            SetCentered(selOverlayRt, new Vector2(-barWidth * 0.5f + slotSize * 0.5f, 0f), new Vector2(slotSize + 8f, slotSize + 8f));
            AddUIImage(selOverlayGo, sprites["spr_hotbar_slot_selected"], Color.white);

            // Wire HotbarController SerializeFields
            SerializedObject ctrlSo = new SerializedObject(hotbarCtrl);
            SerializedProperty slotsProp = ctrlSo.FindProperty("slots");
            slotsProp.arraySize = HotbarController.SlotCount;
            for (int i = 0; i < HotbarController.SlotCount; i++)
                slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = slotUIs[i];

            ctrlSo.FindProperty("selectionOverlay").objectReferenceValue = selOverlayRt;
            ctrlSo.FindProperty("itemNameText").objectReferenceValue = itemNameTmp;
            ctrlSo.FindProperty("itemNameGroup").objectReferenceValue = itemNameGroup;
            ctrlSo.FindProperty("audioSource").objectReferenceValue = audioSrc;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hotbarCtrl);

            return hotbarCtrl;
        }

        // =====================================================================
        // HIERARCHY & UI HELPERS
        // =====================================================================

        private static GameObject FindOrCreateCanvas()
        {
            GameObject existing = GameObject.Find(CanvasName);
            if (existing != null && existing.GetComponent<Canvas>() != null)
            {
                if (existing.GetComponent<CanvasScaler>() == null) existing.AddComponent<CanvasScaler>();
                if (existing.GetComponent<GraphicRaycaster>() == null) existing.AddComponent<GraphicRaycaster>();
                return existing;
            }

            GameObject go = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(go, "Create RailboundHUD_Canvas");
            return go;
        }

        private static void DestroyChildIfExists(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            if (child != null)
                Undo.DestroyObjectImmediate(child.gameObject);
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Image AddUIImage(GameObject go, Sprite sprite, Color color)
        {
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI AddTMPText(
            GameObject go, TMP_FontAsset font, string text,
            float fontSize, FontStyles style, TextAlignmentOptions alignment, Color color)
        {
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void SetStretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetBottomLeft(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void SetBottomLeftCentered(RectTransform rt, Vector2 centerPos, Vector2 size, float rotZ = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = centerPos;
            rt.sizeDelta = size;
            rt.localEulerAngles = new Vector3(0f, 0f, rotZ);
        }

        private static void SetCentered(RectTransform rt, Vector2 localPos, Vector2 size, float rotZ = 0f)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = localPos;
            rt.sizeDelta = size;
            rt.localEulerAngles = new Vector3(0f, 0f, rotZ);
        }

        private static TMP_FontAsset ResolveOrCreateTMPFont()
        {
            try
            {
                if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
                    return TMP_Settings.defaultFontAsset;
            }
            catch { }

            string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset");
            foreach (string guid in guids)
            {
                TMP_FontAsset found = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (found != null) return found;
            }

            string fallbackPath = ArtFolder + "/RailboundHUD_TMPFont.asset";
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fallbackPath);
            if (existing != null) return existing;

            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (builtinFont == null) return null;

            TMP_FontAsset generated = TMP_FontAsset.CreateFontAsset(builtinFont);
            if (generated == null) return null;

            generated.name = "RailboundHUD_TMPFont";
            AssetDatabase.CreateAsset(generated, fallbackPath);
            if (generated.material != null) AssetDatabase.AddObjectToAsset(generated.material, generated);
            if (generated.atlasTextures != null && generated.atlasTextures.Length > 0 && generated.atlasTextures[0] != null)
                AssetDatabase.AddObjectToAsset(generated.atlasTextures[0], generated);

            AssetDatabase.SaveAssets();
            return generated;
        }

        // =====================================================================
        // URP LIQUID MATERIAL CREATION
        // =====================================================================

        private static Dictionary<string, Material> CreateOrUpdateLiquidMaterials()
        {
            Shader liquidShader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderAssetPath);
            if (liquidShader == null)
                liquidShader = Shader.Find(LiquidShaderName);
            if (liquidShader == null)
            {
                AssetDatabase.Refresh();
                liquidShader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderAssetPath) ?? Shader.Find(LiquidShaderName);
            }
            if (liquidShader == null)
            {
                Debug.LogWarning($"[RailboundHUDBuilder] Shader '{ShaderAssetPath}' not found. Falling back to UI/Default.");
                liquidShader = Shader.Find("UI/Default");
            }

            var mats = new Dictionary<string, Material>
            {
                ["Mat_HealthLiquid"] = CreateLiquidMaterial("Mat_HealthLiquid", liquidShader, HealthBody, HealthSurface, HealthBack, 0.72f, 0.036f, 6.2f, 2.7f, 0.036f),
                ["Mat_SanityLiquid"] = CreateLiquidMaterial("Mat_SanityLiquid", liquidShader, SanityBody, SanitySurface, SanityBack, 0.85f, 0.025f, 7.5f, 3.2f, 0.042f),
                ["Mat_HungerLiquid"] = CreateLiquidMaterial("Mat_HungerLiquid", liquidShader, HungerBody, HungerSurface, HungerBack, 0.74f, 0.030f, 5.8f, 2.5f, 0.034f),
                ["Mat_ThirstLiquid"] = CreateLiquidMaterial("Mat_ThirstLiquid", liquidShader, ThirstBody, ThirstSurface, ThirstBack, 0.78f, 0.032f, 6.8f, 3.1f, 0.034f)
            };

            AssetDatabase.SaveAssets();
            return mats;
        }

        private static Material CreateLiquidMaterial(
            string matName, Shader shader,
            Color body, Color surface, Color backWave,
            float fill, float amp, float freq, float speed, float surfaceThick)
        {
            string path = $"{MaterialsFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_Color")) mat.SetColor("_Color", body);
            if (mat.HasProperty("_SurfaceColor")) mat.SetColor("_SurfaceColor", surface);
            if (mat.HasProperty("_BackWaveColor")) mat.SetColor("_BackWaveColor", backWave);
            if (mat.HasProperty("_FillAmount")) mat.SetFloat("_FillAmount", fill);
            if (mat.HasProperty("_WaveAmplitude")) mat.SetFloat("_WaveAmplitude", amp);
            if (mat.HasProperty("_WaveFrequency")) mat.SetFloat("_WaveFrequency", freq);
            if (mat.HasProperty("_WaveSpeed")) mat.SetFloat("_WaveSpeed", speed);
            if (mat.HasProperty("_SurfaceThickness")) mat.SetFloat("_SurfaceThickness", surfaceThick);
            if (mat.HasProperty("_Wobble")) mat.SetFloat("_Wobble", 0f);
            if (mat.HasProperty("_DepthDarkening")) mat.SetFloat("_DepthDarkening", 0.42f);
            if (mat.HasProperty("_InnerGlow")) mat.SetFloat("_InnerGlow", 0.28f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================
        // PROCEDURAL INDUSTRIAL BIO-HORROR SPRITE SUITE (HUD + HOTBAR + 6 ITEMS)
        // =====================================================================

        private static Dictionary<string, Sprite> GenerateAndLoadSprites()
        {
            var paths = new List<string>
            {
                // Survival HUD sprites
                SavePng("spr_white_square.png", DrawSolidSquare(32, Color.white)),
                SavePng("spr_health_mask.png", DrawCircleMask(256, 0.485f)),
                SavePng("spr_health_glass_frame.png", DrawHealthGlassFrame(256)),
                SavePng("spr_health_warning_ring.png", DrawSoftGlowRing(256, 0.445f, 0.055f)),
                SavePng("spr_stamina_arc_bg.png", DrawStaminaTrackBg(512)),
                SavePng("spr_stamina_arc_fill.png", DrawStaminaArcFill(512)),
                SavePng("spr_stamina_cap_striped.png", DrawStaminaCapStriped(512)),
                SavePng("spr_stamina_needle.png", DrawStaminaNeedle(64, 256)),
                SavePng("spr_hunger_drumstick_mask.png", DrawDrumstick(256, isMask: true)),
                SavePng("spr_hunger_drumstick_frame.png", DrawDrumstick(256, isMask: false)),
                SavePng("spr_thirst_bottle_mask.png", DrawWaterBottle(256, isMask: true)),
                SavePng("spr_thirst_bottle_frame.png", DrawWaterBottle(256, isMask: false)),
                SavePng("spr_sanity_vial_mask.png", DrawSanityVial(128, 256, isMask: true)),
                SavePng("spr_sanity_vial_frame.png", DrawSanityVial(128, 256, isMask: false)),
                SavePng("spr_sanity_veins_hud.png", DrawSanityHudVeins(512)),
                SavePng("spr_screen_sanity_vignette.png", DrawScreenSanityVignette(512)),
                SavePng("spr_trauma_lock.png", DrawTraumaLockIcon(128)),
                SavePng("spr_retention_blueprint.png", DrawRetentionBlueprintIcon(128)),

                // Hotbar 1-9 frame, selector & bloodstain sprites
                SavePng("spr_hotbar_slot_bg.png", DrawHotbarSlotBg(128)),
                SavePng("spr_hotbar_slot_selected.png", DrawHotbarSelectedFrame(128)),
                SavePng("spr_hotbar_bloodstain.png", DrawBloodStainOverlay(128)),

                // 6 Sample Hotbar Item Icons
                SavePng("icon_item_axe.png", DrawItemAxe(128)),
                SavePng("icon_item_shotgun.png", DrawItemShotgun(128)),
                SavePng("icon_item_cooked_meat.png", DrawItemCookedMeat(128)),
                SavePng("icon_item_canteen.png", DrawItemCanteen(128)),
                SavePng("icon_item_aetherium.png", DrawItemAetherium(128)),
                SavePng("icon_item_notebook.png", DrawItemNotebook(128))
            };

            AssetDatabase.Refresh();

            var result = new Dictionary<string, Sprite>();
            foreach (string assetPath in paths)
            {
                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = 100f;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.mipmapEnabled = false;
                    importer.alphaIsTransparency = true;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }

                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sp != null)
                    result[Path.GetFileNameWithoutExtension(assetPath)] = sp;
            }

            return result;
        }

        // --- HOTBAR UI SPRITES ---

        private static Texture2D DrawHotbarSlotBg(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    float edgeDist = Mathf.Min(Mathf.Min(nx, 1f - nx), Mathf.Min(ny, 1f - ny));
                    float grime = Mathf.PerlinNoise(nx * 14f + 3f, ny * 14f + 9f);

                    Color col;
                    if (edgeDist < 0.032f)
                    {
                        // Tarnished iron-brass outer seam
                        float bevel = (ny > 0.5f ? 0.65f : 0.35f) + (grime - 0.5f) * 0.2f;
                        col = Color.Lerp(BrassDarkLip, SlotFrameEdge, bevel);
                        col.a = 0.98f;
                    }
                    else if (edgeDist < 0.060f)
                    {
                        // Inner recessed shadow lip
                        col = Color.Lerp(new Color(0.08f, 0.10f, 0.08f, 0.94f), SlotBgDark, Mathf.InverseLerp(0.032f, 0.060f, edgeDist));
                    }
                    else
                    {
                        // Smoky frosted dark-olive glass interior with subtle vertical vignette
                        float centerV = 1f - Mathf.Abs(ny - 0.5f) * 0.65f;
                        col = Color.Lerp(new Color(0.11f, 0.14f, 0.11f, 0.88f), SlotBgDark, centerV * 0.8f + grime * 0.25f);
                        // Faint diagonal glass specular sheen
                        float sheen = Mathf.Clamp01(1f - Mathf.Abs((nx + ny) - 1.32f) * 7f) * 0.08f;
                        col = AlphaBlend(col, new Color(0.92f, 0.95f, 0.88f, sheen));
                        col.a = 0.88f;
                    }

                    px[y * size + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawHotbarSelectedFrame(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    float edgeDist = Mathf.Min(Mathf.Min(nx, 1f - nx), Mathf.Min(ny, 1f - ny));
                    Color outCol = Color.clear;

                    // Outer soft golden glow halo (0 .. 0.025)
                    if (edgeDist < 0.025f)
                    {
                        float haloA = Mathf.InverseLerp(0f, 0.025f, edgeDist) * 0.55f;
                        outCol = new Color(SlotGoldHi.r, SlotGoldHi.g, SlotGoldHi.b, haloA);
                    }
                    // Thick raised double-beveled luminous brass-gold border (0.022 .. 0.095)
                    else if (edgeDist < 0.098f)
                    {
                        float tBand = Mathf.InverseLerp(0.025f, 0.098f, edgeDist);
                        float crown = Mathf.Sin(tBand * Mathf.PI);
                        float light = Mathf.Clamp01((-nx * 0.45f + ny * 0.65f) + 0.55f);
                        Color gold = Color.Lerp(SlotGoldShadow, SlotGoldMid, crown * 0.6f + light * 0.4f);
                        gold = Color.Lerp(gold, SlotGoldHi, Mathf.Pow(crown * light, 1.5f) * 0.95f);
                        gold.a = 1f;
                        outCol = gold;
                    }
                    // Subtle warm golden inner rim reflection (0.098 .. 0.165)
                    else if (edgeDist < 0.165f)
                    {
                        float innerA = (1f - Mathf.InverseLerp(0.098f, 0.165f, edgeDist)) * 0.30f;
                        outCol = new Color(SlotGoldHi.r, SlotGoldHi.g, SlotGoldHi.b, innerA);
                    }

                    px[y * size + x] = outCol;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawBloodStainOverlay(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];

            // Concentrated dark crimson monster-blood splatter at right & upper-right corner
            Vector2[] drops =
            {
                new Vector2(0.84f, 0.82f), new Vector2(0.74f, 0.88f), new Vector2(0.88f, 0.68f),
                new Vector2(0.68f, 0.78f), new Vector2(0.80f, 0.56f), new Vector2(0.90f, 0.44f),
                new Vector2(0.72f, 0.66f), new Vector2(0.60f, 0.86f), new Vector2(0.86f, 0.30f)
            };
            float[] radii = { 0.13f, 0.075f, 0.085f, 0.055f, 0.052f, 0.045f, 0.036f, 0.032f, 0.038f };

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    float edge = Mathf.Min(Mathf.Min(nx, 1f - nx), Mathf.Min(ny, 1f - ny));
                    if (edge < 0.04f) { px[y * size + x] = Color.clear; continue; }

                    float noise = Mathf.PerlinNoise(nx * 22f + 4f, ny * 22f + 11f) * 0.045f;
                    float maxA = 0f;
                    for (int i = 0; i < drops.Length; i++)
                    {
                        float d = Vector2.Distance(new Vector2(nx, ny), drops[i]) - noise;
                        float a = 1f - SmoothStep(radii[i] * 0.55f, radii[i], d);
                        if (a > maxA) maxA = a;
                    }

                    // Drip streak downwards from main blotch
                    float drip = SegmentAlpha(nx, ny, 0.84f, 0.80f, 0.85f, 0.42f, 0.022f) * 0.75f;
                    maxA = Mathf.Clamp01(Mathf.Max(maxA, drip));

                    Color col = Color.Lerp(BloodStainDark, BloodStainHi, Mathf.PerlinNoise(nx * 15f, ny * 15f));
                    col.a = maxA * 0.88f;
                    px[y * size + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        // --- 6 SAMPLE HOTBAR ITEM ICONS ---

        private static Texture2D DrawItemAxe(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    Color outCol = Color.clear;

                    // Wooden handle (diagonal bottom-left -> top-right)
                    float handleD = SegmentDist(u, v, -0.58f, -0.68f, 0.28f, 0.56f);
                    if (handleD < 0.105f)
                    {
                        float a = 1f - SmoothStep(0.075f, 0.105f, handleD);
                        float grain = Mathf.PerlinNoise(u * 18f, v * 18f);
                        Color wood = Color.Lerp(Hex("#4A2E1A"), Hex("#875A36"), 0.5f + grain * 0.4f);
                        outCol = AlphaBlend(outCol, new Color(wood.r, wood.g, wood.b, a));
                    }

                    // Scrap iron axe blade (flared curved wedge on upper-right side of handle)
                    float dBladeCore = RoundedBoxSDF(u - 0.34f, v - 0.26f, 0.30f, 0.26f, 0.08f);
                    float dCutout = Mathf.Sqrt((u - 0.08f) * (u - 0.08f) + (v - 0.02f) * (v - 0.02f)) - 0.26f;
                    float bladeSdf = Mathf.Max(dBladeCore, -dCutout);
                    if (bladeSdf < 0.03f)
                    {
                        float a = 1f - SmoothStep(-0.02f, 0.03f, bladeSdf);
                        float sheen = Mathf.Clamp01((u - 0.15f) * 1.6f);
                        Color iron = Color.Lerp(Hex("#3E4347"), Hex("#9AA3A8"), sheen);
                        // Crimson blood edge along cutting blade
                        if (u > 0.44f && v < 0.44f && v > 0.04f)
                            iron = Color.Lerp(iron, Hex("#9B111E"), SmoothStep(0.44f, 0.58f, u) * 0.9f);
                        outCol = AlphaBlend(outCol, new Color(iron.r, iron.g, iron.b, a));
                    }

                    px[y * size + x] = outCol;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawItemShotgun(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    Color outCol = Color.clear;

                    // Wooden buttstock (bottom-left)
                    float stockD = SegmentDist(u, v, -0.72f, -0.58f, -0.18f, -0.12f);
                    if (stockD < 0.145f)
                    {
                        float a = 1f - SmoothStep(0.11f, 0.145f, stockD);
                        Color wood = Color.Lerp(Hex("#3B2113"), Hex("#7D4A2B"), Mathf.Clamp01(v + 0.7f));
                        outCol = AlphaBlend(outCol, new Color(wood.r, wood.g, wood.b, a));
                    }

                    // Double steel barrels (diagonal center -> top-right)
                    float b1 = SegmentDist(u, v, -0.16f, -0.06f, 0.74f, 0.56f);
                    float b2 = SegmentDist(u, v, -0.12f, -0.15f, 0.70f, 0.45f);
                    float bd = Mathf.Min(b1, b2);
                    if (bd < 0.068f)
                    {
                        float a = 1f - SmoothStep(0.045f, 0.068f, bd);
                        float hi = b1 < b2 ? 0.75f : 0.45f;
                        Color steel = Color.Lerp(Hex("#25292D"), Hex("#8A949C"), hi);
                        outCol = AlphaBlend(outCol, new Color(steel.r, steel.g, steel.b, a));
                    }

                    // Wooden fore-end grip under barrels
                    float gripD = SegmentDist(u, v, 0.02f, -0.08f, 0.34f, 0.14f);
                    if (gripD < 0.082f)
                    {
                        float a = 1f - SmoothStep(0.055f, 0.082f, gripD);
                        Color wood = Hex("#633920");
                        outCol = AlphaBlend(outCol, new Color(wood.r, wood.g, wood.b, a));
                    }

                    px[y * size + x] = outCol;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawItemCookedMeat(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    // Rotated juicy seared steak silhouette
                    float ru = u * 0.85f + v * 0.52f;
                    float rv = -u * 0.52f + v * 0.85f;
                    float dSteak = RoundedBoxSDF(ru, rv, 0.54f, 0.36f, 0.24f);
                    Color outCol = Color.clear;

                    if (dSteak < 0.03f)
                    {
                        float a = 1f - SmoothStep(-0.02f, 0.03f, dSteak);
                        float crust = SmoothStep(-0.14f, 0f, dSteak);
                        float marble = Mathf.PerlinNoise(ru * 9f + 4f, rv * 9f + 2f);
                        Color meat = Color.Lerp(Hex("#B85035"), Hex("#6E2418"), crust * 0.85f);
                        meat = Color.Lerp(meat, Hex("#E39E76"), SmoothStep(0.68f, 0.85f, marble) * 0.45f);

                        // Diagonal seared grill char marks
                        float grill = Mathf.Abs(Mathf.Sin((ru * 3.8f + rv * 1.4f) * Mathf.PI));
                        if (grill < 0.24f && dSteak < -0.06f)
                            meat = Color.Lerp(meat, Hex("#2E100A"), 0.72f);

                        outCol = new Color(meat.r, meat.g, meat.b, a);
                    }

                    px[y * size + x] = outCol;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawItemCanteen(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    Color outCol = Color.clear;

                    // Military brushed-steel canteen body
                    float dBody = RoundedBoxSDF(u, v + 0.14f, 0.48f, 0.52f, 0.28f);
                    float dCap = RoundedBoxSDF(u, v - 0.56f, 0.15f, 0.14f, 0.04f);
                    float d = Mathf.Min(dBody, dCap);

                    if (d < 0.03f)
                    {
                        float a = 1f - SmoothStep(-0.02f, 0.03f, d);
                        float cylLight = Mathf.Clamp01(1f - Mathf.Abs(u + 0.16f) * 1.55f);
                        float scratch = Mathf.PerlinNoise(u * 20f, v * 8f);
                        Color metal = Color.Lerp(Hex("#323532"), Hex("#8C9289"), cylLight * 0.82f + scratch * 0.15f);
                        // Canvas strap belt across center
                        if (Mathf.Abs(v + 0.12f) < 0.10f && dBody < -0.02f)
                            metal = Color.Lerp(Hex("#4A4435"), Hex("#6E6550"), cylLight * 0.6f);
                        outCol = new Color(metal.r, metal.g, metal.b, a);
                    }

                    px[y * size + x] = outCol;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawItemAetherium(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    Color outCol = Color.clear;

                    // Outer violet glow aura
                    float r = Mathf.Sqrt(u * u + v * v);
                    float glow = Mathf.Exp(-r * r * 3.2f) * 0.45f;
                    outCol = new Color(SanityBody.r, SanityBody.g, SanityBody.b, glow);

                    // 3 faceted glowing crystal shards (center tall + left & right side shards)
                    float sCenter = Mathf.Abs(u * 2.5f) + Mathf.Abs(v - 0.02f) * 1.15f - 0.82f;
                    float lu = (u + 0.28f) * 0.90f - (v + 0.15f) * 0.42f;
                    float lv = (u + 0.28f) * 0.42f + (v + 0.15f) * 0.90f;
                    float sLeft = Mathf.Abs(lu * 3.1f) + Mathf.Abs(lv) * 1.45f - 0.68f;
                    float ru = (u - 0.28f) * 0.90f + (v + 0.18f) * 0.42f;
                    float rv = -(u - 0.28f) * 0.42f + (v + 0.18f) * 0.90f;
                    float sRight = Mathf.Abs(ru * 3.1f) + Mathf.Abs(rv) * 1.45f - 0.65f;

                    float dCrystal = Mathf.Min(sCenter, Mathf.Min(sLeft, sRight));
                    if (dCrystal < 0.04f)
                    {
                        float a = 1f - SmoothStep(-0.02f, 0.04f, dCrystal);
                        float facet = u < 0f ? 0.85f : 0.35f;
                        Color c = Color.Lerp(SanityBack, SanityBody, facet);
                        c = Color.Lerp(c, SanitySurface, Mathf.Clamp01((v + 0.5f) * 0.8f * (1f - Mathf.Abs(u) * 1.5f)));
                        outCol = AlphaBlend(outCol, new Color(c.r, c.g, c.b, a));
                    }

                    px[y * size + x] = outCol;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawItemNotebook(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    // Slightly angled leather survival journal
                    float ru = u * 0.94f + v * 0.34f;
                    float rv = -u * 0.34f + v * 0.94f;
                    Color outCol = Color.clear;

                    // Cream parchment page block sticking slightly out on right/bottom
                    float dPages = RoundedBoxSDF(ru - 0.05f, rv + 0.05f, 0.46f, 0.58f, 0.05f);
                    if (dPages < 0.025f)
                    {
                        float a = 1f - SmoothStep(-0.02f, 0.025f, dPages);
                        outCol = AlphaBlend(outCol, new Color(0.84f, 0.78f, 0.64f, a));
                    }

                    // Stitched weathered leather cover
                    float dCover = RoundedBoxSDF(ru, rv, 0.46f, 0.58f, 0.06f);
                    if (dCover < 0.025f)
                    {
                        float a = 1f - SmoothStep(-0.02f, 0.025f, dCover);
                        float grain = Mathf.PerlinNoise(ru * 14f + 2f, rv * 14f + 5f);
                        float spine = SmoothStep(-0.46f, -0.26f, ru);
                        Color leather = Color.Lerp(Hex("#341C11"), Hex("#6E442C"), spine * 0.75f + grain * 0.25f);

                        // Brass clasp strap on right side
                        if (Mathf.Abs(rv) < 0.11f && ru > 0.22f)
                            leather = Color.Lerp(BrassShadow, BrassHighlight, Mathf.Clamp01(0.5f - rv * 2f));

                        outCol = AlphaBlend(outCol, new Color(leather.r, leather.g, leather.b, a));
                    }

                    px[y * size + x] = outCol;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        // --- SURVIVAL HUD SPRITES ---

        private static Texture2D DrawSolidSquare(int size, Color col)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = col;
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawCircleMask(int size, float radius)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float inv = 1f / size;
            float aa = 1.6f * inv;

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * inv - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * inv - 0.5f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    px[y * size + x] = new Color(1f, 1f, 1f, 1f - SmoothStep(radius - aa, radius + aa, d));
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawSoftGlowRing(int size, float ringRadius, float width)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float inv = 1f / size;

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * inv - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * inv - 0.5f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float dist = Mathf.Abs(r - ringRadius) / width;
                    float a = r > 0.495f ? 0f : Mathf.Exp(-dist * dist * 1.85f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawHealthGlassFrame(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float inv = 1f / size;
            float aa = 1.5f * inv;

            const float innerR = 0.395f;
            const float outerR = 0.488f;

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * inv - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * inv - 0.5f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    Color outCol = Color.clear;

                    if (r >= innerR - aa && r <= outerR + aa)
                    {
                        float ringA = SmoothStep(innerR - aa, innerR + aa, r) * (1f - SmoothStep(outerR - aa, outerR + aa, r));
                        float tBand = Mathf.InverseLerp(innerR, outerR, r);
                        float crown = Mathf.Sin(tBand * Mathf.PI);
                        float dirLight = Mathf.Clamp01((-nx * 0.65f + ny * 0.76f) / Mathf.Max(r, 0.001f) * 0.5f + 0.5f);
                        float patina = Mathf.PerlinNoise(nx * 18f + 4f, ny * 18f + 9f);

                        Color metal = Color.Lerp(BrassShadow, BrassMid, crown * 0.65f + dirLight * 0.35f);
                        metal = Color.Lerp(metal, BrassHighlight, Mathf.Pow(crown * dirLight, 2.2f) * 0.85f);
                        metal = Color.Lerp(metal, BrassDarkLip, (1f - crown) * 0.65f + (patina - 0.5f) * 0.25f);

                        float angle = Mathf.Atan2(ny, nx);
                        float sector = Mathf.Round(angle / (Mathf.PI * 0.25f)) * (Mathf.PI * 0.25f);
                        float rDist = Mathf.Sqrt((nx - Mathf.Cos(sector) * 0.442f) * (nx - Mathf.Cos(sector) * 0.442f)
                                               + (ny - Mathf.Sin(sector) * 0.442f) * (ny - Mathf.Sin(sector) * 0.442f));
                        if (rDist < 0.017f)
                            metal = Color.Lerp(BrassDarkLip, BrassHighlight, Mathf.Clamp01(1f - rDist / 0.017f) * 0.85f);

                        outCol = new Color(metal.r, metal.g, metal.b, ringA);
                    }

                    if (r < innerR)
                    {
                        float innerEdge = SmoothStep(innerR - 0.055f, innerR, r);
                        outCol = AlphaBlend(outCol, new Color(0.06f, 0.04f, 0.04f, innerEdge * 0.55f));

                        float gDist = Mathf.Sqrt((nx + 0.13f) * (nx + 0.13f) * 1.15f + (ny - 0.14f) * (ny - 0.14f) * 1.35f);
                        float crescent = (1f - SmoothStep(0.11f, 0.20f, gDist)) * SmoothStep(0.24f, 0.37f, r);
                        if (nx < 0.08f && ny > -0.02f && crescent > 0.001f)
                            outCol = AlphaBlend(outCol, new Color(0.96f, 0.93f, 0.86f, crescent * 0.36f));

                        float s1 = SegmentAlpha(nx, ny, -0.22f, 0.08f, -0.04f, 0.21f, 0.0032f);
                        float s2 = SegmentAlpha(nx, ny, 0.09f, -0.18f, 0.23f, -0.06f, 0.0028f);
                        float scratch = Mathf.Clamp01(s1 + s2) * 0.22f;
                        if (scratch > 0.001f)
                            outCol = AlphaBlend(outCol, new Color(0.92f, 0.90f, 0.85f, scratch));
                    }

                    px[y * size + x] = outCol;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawStaminaTrackBg(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float inv = 1f / size;
            float aa = 1.6f * inv;

            const float rInner = 0.340f, rChannelIn = 0.362f, rChannelOut = 0.452f, rOuter = 0.476f;

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * inv - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * inv - 0.5f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r < rInner - aa || r > rOuter + aa) { px[y * size + x] = Color.clear; continue; }

                    float alpha = SmoothStep(rInner - aa, rInner + aa, r) * (1f - SmoothStep(rOuter - aa, rOuter + aa, r));
                    float dirLight = Mathf.Clamp01((-nx * 0.6f + ny * 0.8f) / Mathf.Max(r, 0.001f) * 0.5f + 0.5f);
                    float grime = Mathf.PerlinNoise(nx * 24f + 7f, ny * 24f + 3f);

                    Color col;
                    if (r < rChannelIn || r > rChannelOut)
                        col = Color.Lerp(BrassShadow, BrassHighlight, dirLight * 0.72f + (grime - 0.5f) * 0.18f);
                    else
                    {
                        col = Color.Lerp(BrassDarkLip, new Color(0.16f, 0.12f, 0.09f, 1f), grime * 0.55f);
                        float angleDeg = Mathf.Atan2(ny, nx) * Mathf.Rad2Deg;
                        if (Mathf.Abs(Mathf.Repeat(angleDeg + 7.5f, 15f) - 7.5f) < 0.75f && r > 0.422f)
                            col = Color.Lerp(col, BrassMid, 0.55f);
                    }

                    col.a = alpha;
                    px[y * size + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawStaminaArcFill(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float inv = 1f / size;
            float aa = 1.6f * inv;

            const float rIn = 0.365f, rOut = 0.449f;

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * inv - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * inv - 0.5f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r < rIn - aa || r > rOut + aa) { px[y * size + x] = Color.clear; continue; }

                    float alpha = SmoothStep(rIn - aa, rIn + aa, r) * (1f - SmoothStep(rOut - aa, rOut + aa, r));
                    float sheen = Mathf.Sin(Mathf.InverseLerp(rIn, rOut, r) * Mathf.PI);
                    float grain = Mathf.PerlinNoise(nx * 28f + 11f, ny * 28f + 5f);

                    Color col = Color.Lerp(StaminaFillLo, StaminaFillMid, sheen);
                    col = Color.Lerp(col, StaminaFillHi, Mathf.Pow(sheen, 2.5f) * 0.8f + (grain - 0.5f) * 0.12f);
                    col.a = alpha * 0.96f;
                    px[y * size + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawStaminaCapStriped(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float inv = 1f / size;
            float aa = 1.6f * inv;

            const float rIn = 0.363f, rOut = 0.451f;

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * inv - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * inv - 0.5f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r < rIn - aa || r > rOut + aa) { px[y * size + x] = Color.clear; continue; }

                    float alpha = SmoothStep(rIn - aa, rIn + aa, r) * (1f - SmoothStep(rOut - aa, rOut + aa, r));
                    float stripeT = SmoothStep(-0.18f, 0.18f, Mathf.Sin((nx + ny) * 145f));
                    Color col = Color.Lerp(CapRedDark, CapRedLight, stripeT);
                    float edge = Mathf.Min(Mathf.InverseLerp(rIn, rIn + 0.014f, r), 1f - Mathf.InverseLerp(rOut - 0.014f, rOut, r));
                    col = Color.Lerp(BrassDarkLip, col, Mathf.Clamp01(edge));
                    col.a = alpha * 0.96f;
                    px[y * size + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawStaminaNeedle(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float ny = (y + 0.5f) / h - 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float nx = ((x + 0.5f) / w - 0.5f) * ((float)w / h);
                    Color col = Color.clear;

                    if (ny >= 0.300f && ny <= 0.495f)
                    {
                        float t = Mathf.InverseLerp(0.305f, 0.492f, ny);
                        float halfW = Mathf.Lerp(0.022f, 0.0025f, t);
                        float ax = Mathf.Abs(nx);
                        if (ax <= halfW + 0.005f)
                        {
                            float a = 1f - SmoothStep(halfW - 0.005f, halfW + 0.005f, ax);
                            Color c = Color.Lerp(BrassShadow, BrassHighlight, nx < 0f ? 0.85f : 0.35f);
                            if (ny < 0.340f) c = Color.Lerp(BrassDarkLip, BrassHighlight, Mathf.Clamp01(1f - ax / 0.024f));
                            col = new Color(c.r, c.g, c.b, a);
                        }
                    }

                    px[y * w + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawDrumstick(int size, bool isMask)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float inv = 1f / size;
            float aa = 2.2f * inv;

            for (int y = 0; y < size; y++)
            {
                float v = ((y + 0.5f) * inv) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) * inv) * 2f - 1f;
                    float d = DrumstickSDF(u, v);

                    if (isMask)
                    {
                        px[y * size + x] = new Color(1f, 1f, 1f, 1f - SmoothStep(-0.085f - aa, -0.085f + aa, d));
                    }
                    else
                    {
                        Color outCol = Color.clear;
                        if (d >= -0.095f - aa && d <= 0.040f + aa)
                        {
                            float ringA = SmoothStep(-0.095f - aa, -0.095f + aa, d) * (1f - SmoothStep(0.040f - aa, 0.040f + aa, d));
                            float crown = Mathf.Sin(Mathf.InverseLerp(-0.095f, 0.040f, d) * Mathf.PI);
                            float light = Mathf.Clamp01(-u * 0.45f + v * 0.55f + 0.55f);
                            Color metal = Color.Lerp(BrassShadow, BrassMid, crown * 0.65f + light * 0.35f);
                            metal = Color.Lerp(metal, BrassHighlight, Mathf.Pow(crown * light, 2f) * 0.85f);
                            metal = Color.Lerp(metal, BrassDarkLip, (1f - crown) * 0.7f);
                            outCol = new Color(metal.r, metal.g, metal.b, ringA);
                        }

                        if (d < -0.085f)
                        {
                            outCol = AlphaBlend(outCol, new Color(0.08f, 0.05f, 0.03f, SmoothStep(-0.18f, -0.085f, d) * 0.48f));
                            float gd = Mathf.Sqrt((u + 0.14f) * (u + 0.14f) * 2.1f + (v - 0.40f) * (v - 0.40f) * 1.7f);
                            outCol = AlphaBlend(outCol, new Color(1f, 0.96f, 0.88f, (1f - SmoothStep(0.16f, 0.34f, gd)) * 0.34f));
                        }

                        px[y * size + x] = outCol;
                    }
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static float DrumstickSDF(float u, float v)
        {
            float dBulb = (Mathf.Sqrt((u / 0.52f) * (u / 0.52f) + ((v - 0.28f) / 0.54f) * ((v - 0.28f) / 0.54f)) - 1f) * 0.50f;
            float dShaft = SegmentDist(u, v, 0f, 0.04f, 0f, -0.58f) - 0.135f;
            float dKnobL = Mathf.Sqrt((u + 0.155f) * (u + 0.155f) + (v + 0.68f) * (v + 0.68f)) - 0.165f;
            float dKnobR = Mathf.Sqrt((u - 0.155f) * (u - 0.155f) + (v + 0.68f) * (v + 0.68f)) - 0.165f;
            return SmoothMin(SmoothMin(dBulb, dShaft, 0.16f), SmoothMin(dKnobL, dKnobR, 0.08f), 0.10f);
        }

        private static Texture2D DrawWaterBottle(int size, bool isMask)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float inv = 1f / size;
            float aa = 2.4f * inv;

            for (int y = 0; y < size; y++)
            {
                float v = ((y + 0.5f) * inv) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) * inv) * 2f - 1f;
                    float dBottle = SmoothMin(RoundedBoxSDF(u, v + 0.17f, 0.42f, 0.55f, 0.16f), RoundedBoxSDF(u, v - 0.48f, 0.21f, 0.18f, 0.05f), 0.08f);

                    if (isMask)
                    {
                        float a = v > 0.48f ? 0f : 1f - SmoothStep(-0.08f - aa, -0.08f + aa, dBottle);
                        px[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                    else
                    {
                        Color outCol = Color.clear;
                        float dCork = RoundedBoxSDF(u, v - 0.72f, 0.18f, 0.14f, 0.04f);
                        if (dCork < aa && v > 0.56f)
                        {
                            Color cork = Color.Lerp(CorkDark, CorkLight, Mathf.Clamp01(-u * 1.4f + 0.55f));
                            outCol = AlphaBlend(outCol, new Color(cork.r, cork.g, cork.b, 1f - SmoothStep(-aa, aa, dCork)));
                        }

                        if (dBottle >= -0.085f - aa && dBottle <= 0.035f + aa)
                        {
                            float m = SmoothStep(-0.085f - aa, -0.085f + aa, dBottle) * (1f - SmoothStep(0.035f - aa, 0.035f + aa, dBottle));
                            float crown = Mathf.Sin(Mathf.InverseLerp(-0.085f, 0.035f, dBottle) * Mathf.PI);
                            Color rim = Color.Lerp(BrassShadow, BrassHighlight, crown * 0.55f + Mathf.Clamp01(-u * 0.8f + v * 0.35f + 0.55f) * 0.45f);
                            outCol = AlphaBlend(outCol, new Color(rim.r, rim.g, rim.b, m));
                        }

                        float dCollar = RoundedBoxSDF(u, v - 0.54f, 0.26f, 0.075f, 0.025f);
                        if (dCollar < aa)
                        {
                            Color collar = Color.Lerp(BrassShadow, BrassHighlight, Mathf.Clamp01(-u * 1.5f + 0.6f));
                            outCol = AlphaBlend(outCol, new Color(collar.r, collar.g, collar.b, 1f - SmoothStep(-aa, aa, dCollar)));
                        }

                        if (dBottle < -0.085f && v < 0.48f)
                        {
                            outCol = AlphaBlend(outCol, new Color(0.05f, 0.08f, 0.10f, SmoothStep(-0.17f, -0.085f, dBottle) * 0.45f));
                            float streak = (1f - SmoothStep(0.03f, 0.11f, Mathf.Abs(u + 0.19f))) * SmoothStep(-0.56f, -0.40f, v) * (1f - SmoothStep(0.24f, 0.36f, v));
                            outCol = AlphaBlend(outCol, new Color(0.92f, 0.98f, 1f, streak * 0.34f));
                        }

                        px[y * size + x] = outCol;
                    }
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawSanityVial(int w, int h, bool isMask)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];
            const float aa = 0.03f;

            for (int y = 0; y < h; y++)
            {
                float v = ((y + 0.5f) / h) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float u = ((x + 0.5f) / w) * 2f - 1f;
                    float dTube = RoundedBoxSDF(u, v + 0.10f, 0.58f, 0.74f, 0.34f);

                    if (isMask)
                    {
                        float a = v > 0.52f ? 0f : 1f - SmoothStep(-0.10f - aa, -0.10f + aa, dTube);
                        px[y * w + x] = new Color(1f, 1f, 1f, a);
                    }
                    else
                    {
                        Color outCol = Color.clear;
                        float dCork = RoundedBoxSDF(u, v - 0.77f, 0.48f, 0.14f, 0.06f);
                        if (dCork < aa && v > 0.62f)
                        {
                            Color cork = Color.Lerp(CorkDark, CorkLight, Mathf.Clamp01(-u * 0.9f + 0.55f));
                            outCol = AlphaBlend(outCol, new Color(cork.r, cork.g, cork.b, 1f - SmoothStep(-aa, aa, dCork)));
                        }

                        if (dTube >= -0.10f - aa && dTube <= 0.05f + aa)
                        {
                            float m = SmoothStep(-0.10f - aa, -0.10f + aa, dTube) * (1f - SmoothStep(0.05f - aa, 0.05f + aa, dTube));
                            float crown = Mathf.Sin(Mathf.InverseLerp(-0.10f, 0.05f, dTube) * Mathf.PI);
                            Color rim = Color.Lerp(BrassShadow, BrassHighlight, crown * 0.5f + Mathf.Clamp01(-u * 0.6f + 0.55f) * 0.5f);
                            outCol = AlphaBlend(outCol, new Color(rim.r, rim.g, rim.b, m));
                        }

                        float dCollar = RoundedBoxSDF(u, v - 0.60f, 0.68f, 0.085f, 0.04f);
                        if (dCollar < aa)
                        {
                            Color collar = Color.Lerp(BrassShadow, BrassHighlight, Mathf.Clamp01(-u * 0.9f + 0.55f));
                            outCol = AlphaBlend(outCol, new Color(collar.r, collar.g, collar.b, 1f - SmoothStep(-aa, aa, dCollar)));
                        }

                        if (dTube < -0.10f && v < 0.52f)
                        {
                            float streak = (1f - SmoothStep(0.06f, 0.18f, Mathf.Abs(u + 0.25f))) * SmoothStep(-0.72f, -0.55f, v) * (1f - SmoothStep(0.36f, 0.48f, v));
                            outCol = AlphaBlend(outCol, new Color(0.95f, 0.90f, 1f, streak * 0.38f));
                            float diamond = Mathf.Abs(u) * 2.2f + Mathf.Abs(v + 0.06f) * 0.95f;
                            outCol = AlphaBlend(outCol, new Color(0.92f, 0.72f, 1f, (1f - SmoothStep(0.32f, 0.48f, diamond)) * 0.24f));
                        }

                        px[y * w + x] = outCol;
                    }
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawSanityHudVeins(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];

            DrawOrganicTendril(px, size, new Vector2(0.32f, 0.80f), new Vector2(0.18f, 0.45f), 11f, 0.011f, VeinsViolet);
            DrawOrganicTendril(px, size, new Vector2(0.36f, 0.76f), new Vector2(0.68f, 0.84f), 17f, 0.010f, VeinsViolet);
            DrawOrganicTendril(px, size, new Vector2(0.24f, 0.58f), new Vector2(0.14f, 0.22f), 23f, 0.009f, VeinsCrimson);
            DrawOrganicTendril(px, size, new Vector2(0.20f, 0.48f), new Vector2(0.42f, 0.24f), 29f, 0.008f, VeinsViolet);
            DrawOrganicTendril(px, size, new Vector2(0.45f, 0.78f), new Vector2(0.62f, 0.62f), 37f, 0.007f, VeinsCrimson);
            DrawOrganicTendril(px, size, new Vector2(0.26f, 0.34f), new Vector2(0.50f, 0.14f), 43f, 0.007f, VeinsViolet);

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawScreenSanityVignette(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float inv = 1f / size;

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * inv * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * inv * 2f - 1f;
                    float vig = SmoothStep(0.68f, 1.32f, Mathf.Sqrt(nx * nx * 0.85f + ny * ny * 1.15f));
                    float n1 = Mathf.PerlinNoise(nx * 5.5f + 12f, ny * 5.5f + 7f);
                    float n2 = Mathf.PerlinNoise(nx * 18f + 3f, ny * 18f + 19f);
                    float veinWeb = Mathf.Pow(1f - Mathf.Abs(n1 * 2f - 1f), 5f);

                    Color col = Color.Lerp(new Color(0.14f, 0.02f, 0.18f, 1f), VeinsViolet, veinWeb * 0.75f);
                    col = Color.Lerp(col, new Color(0.32f, 0.03f, 0.12f, 1f), n2 * 0.3f);
                    col.a = Mathf.Clamp01(vig * (0.62f + veinWeb * 0.45f));
                    px[y * size + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawTraumaLockIcon(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float inv = 1f / size;
            float aa = 2.5f * inv;

            for (int y = 0; y < size; y++)
            {
                float v = ((y + 0.5f) * inv) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) * inv) * 2f - 1f;
                    Color outCol = Color.clear;

                    float sr = Mathf.Sqrt(u * u + (v - 0.18f) * (v - 0.18f));
                    bool inArch = v >= 0.18f && Mathf.Abs(sr - 0.34f) < 0.085f + aa;
                    bool inLegs = v >= -0.05f && v < 0.18f && Mathf.Abs(Mathf.Abs(u) - 0.34f) < 0.085f + aa;
                    if (inArch || inLegs)
                    {
                        float d = inArch ? Mathf.Abs(sr - 0.34f) : Mathf.Abs(Mathf.Abs(u) - 0.34f);
                        Color c = Color.Lerp(LockPewterLo, LockPewterHi, Mathf.Clamp01(v * 0.5f + 0.6f));
                        outCol = AlphaBlend(outCol, new Color(c.r, c.g, c.b, 1f - SmoothStep(0.085f - aa, 0.085f + aa, d)));
                    }

                    float dBody = RoundedBoxSDF(u, v + 0.34f, 0.54f, 0.42f, 0.11f);
                    if (dBody < aa)
                    {
                        Color c = Color.Lerp(LockPewterLo, LockPewterHi, Mathf.Clamp01(-u * 0.35f + (v + 0.34f) * 0.45f + 0.65f));
                        float kh = Mathf.Min(Mathf.Sqrt(u * u + (v + 0.25f) * (v + 0.25f)) - 0.11f, RoundedBoxSDF(u, v + 0.42f, 0.055f, 0.14f, 0.02f));
                        if (kh < 0f) c = new Color(0.11f, 0.09f, 0.10f, 1f);
                        outCol = AlphaBlend(outCol, new Color(c.r, c.g, c.b, 1f - SmoothStep(-aa, aa, dBody)));
                    }

                    px[y * size + x] = outCol;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawRetentionBlueprintIcon(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float inv = 1f / size;
            float aa = 2.6f * inv;

            for (int y = 0; y < size; y++)
            {
                float v = ((y + 0.5f) * inv) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) * inv) * 2f - 1f;
                    float auraA = Mathf.Exp(-(u * u + v * v) * 2.8f) * 0.28f;
                    Color outCol = new Color(BlueprintGlow.r, BlueprintGlow.g, BlueprintGlow.b, auraA);

                    float dSheet = RoundedBoxSDF(u + 0.12f, v - 0.02f, 0.52f, 0.48f, 0.06f);
                    outCol = AlphaBlend(outCol, new Color(BlueprintGlow.r, BlueprintGlow.g, BlueprintGlow.b, (1f - SmoothStep(-aa, aa, dSheet)) * 0.22f));
                    outCol = AlphaBlend(outCol, new Color(BlueprintCyan.r, BlueprintCyan.g, BlueprintCyan.b, (1f - SmoothStep(0.032f - aa, 0.032f + aa, Mathf.Abs(dSheet))) * 0.95f));

                    if (dSheet < -0.05f)
                    {
                        float lines = Mathf.Clamp01(
                            SegmentAlpha(u, v, -0.48f, 0.22f, 0.18f, 0.22f, 0.022f)
                          + SegmentAlpha(u, v, -0.48f, 0.02f, 0.06f, 0.02f, 0.020f)
                          + SegmentAlpha(u, v, -0.48f, -0.18f, -0.02f, -0.18f, 0.020f)
                          + SegmentAlpha(u, v, -0.22f, 0.34f, -0.22f, -0.30f, 0.018f)) * 0.75f;
                        outCol = AlphaBlend(outCol, new Color(BlueprintCyan.r, BlueprintCyan.g, BlueprintCyan.b, lines));
                    }

                    outCol = AlphaBlend(outCol, new Color(0.88f, 0.96f, 1f, SegmentAlpha(u, v, 0.10f, 0.10f, 0.62f, 0.64f, 0.055f) * 0.95f));

                    float gx = u - 0.32f, gy = v + 0.34f;
                    float gr = Mathf.Sqrt(gx * gx + gy * gy);
                    float gearOuter = 0.26f + 0.065f * Mathf.Clamp(Mathf.Sin(Mathf.Atan2(gy, gx) * 8f) * 2.4f, -1f, 1f);
                    if (gr < gearOuter + aa && gr > 0.09f - aa)
                    {
                        float gMask = (1f - SmoothStep(gearOuter - aa, gearOuter + aa, gr)) * SmoothStep(0.09f - aa, 0.09f + aa, gr);
                        outCol = AlphaBlend(outCol, new Color(BlueprintCyan.r, BlueprintCyan.g, BlueprintCyan.b, gMask));
                    }

                    px[y * size + x] = outCol;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static void DrawOrganicTendril(Color[] px, int size, Vector2 start, Vector2 end, float seed, float width, Color tint)
        {
            const int steps = 90;
            Vector2 dir = end - start;
            Vector2 perp = new Vector2(-dir.y, dir.x).normalized;

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector2 p = Vector2.Lerp(start, end, t) + perp * (Mathf.Sin(t * Mathf.PI * 3f + seed) * 0.045f * Mathf.Sin(t * Mathf.PI));
                float r = width * Mathf.Lerp(1.2f, 0.25f, t);

                int minX = Mathf.Max(0, Mathf.FloorToInt((p.x - r * 2.5f) * size));
                int maxX = Mathf.Min(size - 1, Mathf.CeilToInt((p.x + r * 2.5f) * size));
                int minY = Mathf.Max(0, Mathf.FloorToInt((p.y - r * 2.5f) * size));
                int maxY = Mathf.Min(size - 1, Mathf.CeilToInt((p.y + r * 2.5f) * size));

                for (int y = minY; y <= maxY; y++)
                {
                    float ny = (y + 0.5f) / size;
                    for (int x = minX; x <= maxX; x++)
                    {
                        float nx = (x + 0.5f) / size;
                        float d = Vector2.Distance(new Vector2(nx, ny), p);
                        float a = Mathf.Exp(-(d * d) / (r * r * 1.4f)) * 0.42f;
                        if (a > 0.002f)
                            px[y * size + x] = AlphaBlend(px[y * size + x], new Color(tint.r, tint.g, tint.b, a));
                    }
                }
            }
        }

        // =====================================================================
        // MATH & ASSET UTILITIES
        // =====================================================================

        private static float RoundedBoxSDF(float x, float y, float bx, float by, float radius)
        {
            float qx = Mathf.Abs(x) - bx + radius;
            float qy = Mathf.Abs(y) - by + radius;
            return Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                 + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        private static float SegmentDist(float px, float py, float ax, float ay, float bx, float by)
        {
            float pax = px - ax, pay = py - ay;
            float bax = bx - ax, bay = by - ay;
            float h = Mathf.Clamp01((pax * bax + pay * bay) / Mathf.Max(bax * bax + bay * bay, 1e-6f));
            float dx = pax - bax * h;
            float dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static float SegmentAlpha(float px, float py, float ax, float ay, float bx, float by, float halfWidth)
        {
            return 1f - SmoothStep(halfWidth * 0.4f, halfWidth, SegmentDist(px, py, ax, ay, bx, by));
        }

        private static float SmoothMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(edge1 - edge0, 1e-6f));
            return t * t * (3f - 2f * t);
        }

        private static Color AlphaBlend(Color dst, Color src)
        {
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 1e-5f) return Color.clear;
            return new Color(
                (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA,
                (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA,
                (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA,
                outA);
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }

        private static string SavePng(string fileName, Texture2D tex)
        {
            string assetPath = $"{ArtFolder}/{fileName}";
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return assetPath;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
            string folderName = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folderName);
        }
    }
}
#endif
