#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Railbound.UI.SurvivalHUD.Editor
{
    /// <summary>
    /// One-click Editor builder (Tools/Railbound/Build Survival HUD) that procedurally
    /// generates Industrial Bio-Horror sprites & URP liquid materials calibrated to the
    /// Railbound Survival reference palette, constructs the full Bottom-Left HUD Canvas
    /// hierarchy, and automatically wires every SerializeField on SurvivalHUDController
    /// and HUDDebugTester.
    /// </summary>
    public static class SurvivalHUDBuilder
    {
        private const string RootFolder = "Assets/UI/SurvivalHUD";
        private const string ArtFolder = RootFolder + "/Art";
        private const string MaterialsFolder = RootFolder + "/Materials";
        private const string LiquidShaderName = "Railbound/UI_LiquidWave";
        private const string CanvasName = "HUD_Canvas";

        // Palette sampled directly from the Railbound Survival HUD reference artwork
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

        [MenuItem("Tools/Railbound/Build Survival HUD")]
        public static void BuildSurvivalHUD()
        {
            EnsureFolder(RootFolder);
            EnsureFolder(ArtFolder);
            EnsureFolder(MaterialsFolder);

            // 1. Generate Industrial Bio-Horror sprites & URP LiquidWave materials
            Dictionary<string, Sprite> sprites = GenerateAndLoadSprites();
            Dictionary<string, Material> materials = CreateOrUpdateLiquidMaterials();
            TMP_FontAsset tmpFont = ResolveOrCreateTMPFont();

            // 2. Find or create HUD_Canvas (Scale With Screen Size, 1920x1080, Match 0.5)
            GameObject canvasGo = FindOrCreateHUDCanvas();
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100f;

            // Remove previous generated children for a clean idempotent rebuild
            DestroyChildIfExists(canvasGo.transform, "Screen_SanityGlitchOverlay");
            DestroyChildIfExists(canvasGo.transform, "SurvivalHUD_Root");

            // 3. Full-screen peripheral Sanity veins/glitch overlay (behind HUD so HUD stays readable)
            GameObject screenOverlayGo = CreateUIObject("Screen_SanityGlitchOverlay", canvasGo.transform);
            RectTransform screenOverlayRt = screenOverlayGo.GetComponent<RectTransform>();
            SetStretchFull(screenOverlayRt);
            Image screenOverlayImg = AddUIImage(screenOverlayGo, sprites["spr_screen_sanity_vignette"], Color.white);
            screenOverlayImg.preserveAspect = false;
            CanvasGroup screenGlitchGroup = screenOverlayGo.AddComponent<CanvasGroup>();
            screenGlitchGroup.alpha = 0f;
            screenGlitchGroup.interactable = false;
            screenGlitchGroup.blocksRaycasts = false;

            // 4. SurvivalHUD_Root anchored strictly Bottom-Left (Pivot 0,0, Pos 40,40)
            GameObject hudRootGo = CreateUIObject("SurvivalHUD_Root", canvasGo.transform);
            RectTransform hudRootRt = hudRootGo.GetComponent<RectTransform>();
            hudRootRt.anchorMin = Vector2.zero;
            hudRootRt.anchorMax = Vector2.zero;
            hudRootRt.pivot = Vector2.zero;
            hudRootRt.anchoredPosition = new Vector2(40f, 40f);
            hudRootRt.sizeDelta = new Vector2(490f, 320f);

            SurvivalHUDController controller = hudRootGo.AddComponent<SurvivalHUDController>();
            HUDDebugTester debugTester = hudRootGo.AddComponent<HUDDebugTester>();

            // 5. HUD_ShakeContainer (Perlin Noise trauma shake parent)
            GameObject shakeGo = CreateUIObject("HUD_ShakeContainer", hudRootGo.transform);
            RectTransform shakeRt = shakeGo.GetComponent<RectTransform>();
            SetBottomLeft(shakeRt, Vector2.zero, new Vector2(490f, 320f));

            // =================================================================
            // COMPONENT 1 & 2: Core_HealthStamina (Center-Left Focal Point)
            // =================================================================
            GameObject coreGo = CreateUIObject("Core_HealthStamina", shakeGo.transform);
            RectTransform coreRt = coreGo.GetComponent<RectTransform>();
            SetBottomLeftCentered(coreRt, new Vector2(148f, 132f), new Vector2(260f, 260f));

            // 2a. Stamina_Background (270° brass channel, 5:30 o'clock CW -> 2:30 o'clock)
            GameObject stamBgGo = CreateUIObject("Stamina_Background", coreGo.transform);
            RectTransform stamBgRt = stamBgGo.GetComponent<RectTransform>();
            SetCentered(stamBgRt, Vector2.zero, new Vector2(256f, 256f), 15f);
            Image stamBgImg = AddUIImage(stamBgGo, sprites["spr_stamina_arc_bg"], Color.white);
            stamBgImg.type = Image.Type.Filled;
            stamBgImg.fillMethod = Image.FillMethod.Radial360;
            stamBgImg.fillOrigin = (int)Image.Origin360.Bottom;
            stamBgImg.fillClockwise = true;
            stamBgImg.fillAmount = 0.75f;

            // 2b. Stamina_Fill (Steam pressure fill sweeping CW from 5:30 o'clock)
            GameObject stamFillGo = CreateUIObject("Stamina_Fill", coreGo.transform);
            RectTransform stamFillRt = stamFillGo.GetComponent<RectTransform>();
            SetCentered(stamFillRt, Vector2.zero, new Vector2(256f, 256f), 15f);
            Image stamFillImg = AddUIImage(stamFillGo, sprites["spr_stamina_arc_fill"], Color.white);
            stamFillImg.type = Image.Type.Filled;
            stamFillImg.fillMethod = Image.FillMethod.Radial360;
            stamFillImg.fillOrigin = (int)Image.Origin360.Bottom;
            stamFillImg.fillClockwise = true;
            stamFillImg.fillAmount = 0.62f;

            // 2c. Stamina_CapOverlay (Crimson diagonal stripes sweeping CCW from 2:30 o'clock!)
            // Origin360.Right + 15° Z lands on exact 2:30 o'clock end of the 270° arc.
            GameObject stamCapGo = CreateUIObject("Stamina_CapOverlay", coreGo.transform);
            RectTransform stamCapRt = stamCapGo.GetComponent<RectTransform>();
            SetCentered(stamCapRt, Vector2.zero, new Vector2(256f, 256f), 15f);
            Image stamCapImg = AddUIImage(stamCapGo, sprites["spr_stamina_cap_striped"], Color.white);
            stamCapImg.type = Image.Type.Filled;
            stamCapImg.fillMethod = Image.FillMethod.Radial360;
            stamCapImg.fillOrigin = (int)Image.Origin360.Right;
            stamCapImg.fillClockwise = false;
            stamCapImg.fillAmount = 0f;

            // 2d. Stamina_Needle (Ornate brass pressure pointer tracking tip of Stamina arc)
            GameObject stamNeedleGo = CreateUIObject("Stamina_Needle", coreGo.transform);
            RectTransform stamNeedleRt = stamNeedleGo.GetComponent<RectTransform>();
            SetCentered(stamNeedleRt, Vector2.zero, new Vector2(64f, 256f), -25f);
            AddUIImage(stamNeedleGo, sprites["spr_stamina_needle"], Color.white);

            // 1a. Health_Mask (Circular glass interior mask)
            GameObject healthMaskGo = CreateUIObject("Health_Mask", coreGo.transform);
            RectTransform healthMaskRt = healthMaskGo.GetComponent<RectTransform>();
            SetCentered(healthMaskRt, Vector2.zero, new Vector2(142f, 142f));
            AddUIImage(healthMaskGo, sprites["spr_health_mask"], Color.white);
            Mask healthMask = healthMaskGo.AddComponent<Mask>();
            healthMask.showMaskGraphic = false;

            // 1b. Health_LiquidFill (Deep crimson blood with 2-layer wave shader + wobble physics)
            GameObject healthLiquidGo = CreateUIObject("Health_LiquidFill", healthMaskGo.transform);
            RectTransform healthLiquidRt = healthLiquidGo.GetComponent<RectTransform>();
            SetCentered(healthLiquidRt, Vector2.zero, new Vector2(148f, 148f));
            Image healthFillImg = AddUIImage(healthLiquidGo, sprites["spr_white_square"], Color.white);
            healthFillImg.material = materials["Mat_HealthLiquid"];
            LiquidWobbleDriver healthWobble = healthLiquidGo.AddComponent<LiquidWobbleDriver>();

            // 1c. Health_GlassFrame (Weathered riveted brass rim + scratched glass specular dome)
            GameObject healthFrameGo = CreateUIObject("Health_GlassFrame", coreGo.transform);
            RectTransform healthFrameRt = healthFrameGo.GetComponent<RectTransform>();
            SetCentered(healthFrameRt, Vector2.zero, new Vector2(174f, 174f));
            AddUIImage(healthFrameGo, sprites["spr_health_glass_frame"], Color.white);

            // 1d. Health_StatusWarning (Outer pulsing toxic green / acid yellow rim)
            GameObject healthWarnGo = CreateUIObject("Health_StatusWarning", coreGo.transform);
            RectTransform healthWarnRt = healthWarnGo.GetComponent<RectTransform>();
            SetCentered(healthWarnRt, Vector2.zero, new Vector2(192f, 192f));
            Image healthWarnImg = AddUIImage(healthWarnGo, sprites["spr_health_warning_ring"], new Color(1f, 1f, 1f, 0f));

            // =================================================================
            // COMPONENT 4: Sub_Sanity (Tilted Aetherium Test-Tube, Upper-Left)
            // =================================================================
            GameObject sanityGo = CreateUIObject("Sub_Sanity", shakeGo.transform);
            RectTransform sanityRt = sanityGo.GetComponent<RectTransform>();
            SetBottomLeftCentered(sanityRt, new Vector2(54f, 224f), new Vector2(50f, 142f), -36f);

            // 4a. Sanity_VeinsOverlay (Placed behind vial rim, creeps around left brass arc)
            GameObject sanityVeinsGo = CreateUIObject("Sanity_VeinsOverlay", sanityGo.transform);
            RectTransform sanityVeinsRt = sanityVeinsGo.GetComponent<RectTransform>();
            SetCentered(sanityVeinsRt, new Vector2(18f, -18f), new Vector2(210f, 220f), 36f);
            AddUIImage(sanityVeinsGo, sprites["spr_sanity_veins_hud"], Color.white);
            CanvasGroup sanityVeinsGroup = sanityVeinsGo.AddComponent<CanvasGroup>();
            sanityVeinsGroup.alpha = 0f;
            sanityVeinsGroup.interactable = false;
            sanityVeinsGroup.blocksRaycasts = false;

            // 4b. Sanity_Mask + Sanity_LiquidFill (Glowing violet Aetherium essence)
            GameObject sanityMaskGo = CreateUIObject("Sanity_Mask", sanityGo.transform);
            RectTransform sanityMaskRt = sanityMaskGo.GetComponent<RectTransform>();
            SetCentered(sanityMaskRt, new Vector2(0f, -10f), new Vector2(36f, 112f));
            AddUIImage(sanityMaskGo, sprites["spr_sanity_vial_mask"], Color.white);
            Mask sanityMask = sanityMaskGo.AddComponent<Mask>();
            sanityMask.showMaskGraphic = false;

            GameObject sanityLiquidGo = CreateUIObject("Sanity_LiquidFill", sanityMaskGo.transform);
            RectTransform sanityLiquidRt = sanityLiquidGo.GetComponent<RectTransform>();
            SetCentered(sanityLiquidRt, Vector2.zero, new Vector2(44f, 118f));
            Image sanityFillImg = AddUIImage(sanityLiquidGo, sprites["spr_white_square"], Color.white);
            sanityFillImg.material = materials["Mat_SanityLiquid"];
            LiquidWobbleDriver sanityWobble = sanityLiquidGo.AddComponent<LiquidWobbleDriver>();

            // 4c. Sanity_Frame (Glass test-tube with weathered brass cap & cork)
            GameObject sanityFrameGo = CreateUIObject("Sanity_Frame", sanityGo.transform);
            RectTransform sanityFrameRt = sanityFrameGo.GetComponent<RectTransform>();
            SetCentered(sanityFrameRt, Vector2.zero, new Vector2(52f, 146f));
            AddUIImage(sanityFrameGo, sprites["spr_sanity_vial_frame"], Color.white);

            // 4d. TraumaLock_Icon (Counter-rotated +36° so padlock stays upright to upper-left of vial)
            GameObject traumaLockGo = CreateUIObject("TraumaLock_Icon", sanityGo.transform);
            RectTransform traumaLockRt = traumaLockGo.GetComponent<RectTransform>();
            SetCentered(traumaLockRt, new Vector2(-42f, 22f), new Vector2(30f, 34f), 36f);
            AddUIImage(traumaLockGo, sprites["spr_trauma_lock"], Color.white);
            traumaLockGo.SetActive(false);

            // =================================================================
            // COMPONENT 3: Sub_HungerThirst (Lower-Right beside Health Globe)
            // =================================================================
            GameObject hungerThirstGo = CreateUIObject("Sub_HungerThirst", shakeGo.transform);
            RectTransform hungerThirstRt = hungerThirstGo.GetComponent<RectTransform>();
            SetBottomLeft(hungerThirstRt, Vector2.zero, new Vector2(490f, 320f));

            // 3a. Thirst_Container (Tilted corked glass water bottle nestled by Health globe)
            GameObject thirstGo = CreateUIObject("Thirst_Container", hungerThirstGo.transform);
            RectTransform thirstRt = thirstGo.GetComponent<RectTransform>();
            SetBottomLeftCentered(thirstRt, new Vector2(264f, 92f), new Vector2(58f, 116f), -30f);

            GameObject thirstMaskGo = CreateUIObject("Thirst_Mask", thirstGo.transform);
            RectTransform thirstMaskRt = thirstMaskGo.GetComponent<RectTransform>();
            SetCentered(thirstMaskRt, Vector2.zero, new Vector2(58f, 116f));
            AddUIImage(thirstMaskGo, sprites["spr_thirst_bottle_mask"], Color.white);
            Mask thirstMask = thirstMaskGo.AddComponent<Mask>();
            thirstMask.showMaskGraphic = false;

            // Counter-rotate liquid by +30° inside mask so water horizon stays level with gravity!
            GameObject thirstLiquidGo = CreateUIObject("Thirst_LiquidFill", thirstMaskGo.transform);
            RectTransform thirstLiquidRt = thirstLiquidGo.GetComponent<RectTransform>();
            SetCentered(thirstLiquidRt, new Vector2(0f, -8f), new Vector2(116f, 108f), 30f);
            Image thirstFillImg = AddUIImage(thirstLiquidGo, sprites["spr_white_square"], Color.white);
            thirstFillImg.material = materials["Mat_ThirstLiquid"];
            LiquidWobbleDriver thirstWobble = thirstLiquidGo.AddComponent<LiquidWobbleDriver>();

            GameObject thirstFrameGo = CreateUIObject("Thirst_Frame", thirstGo.transform);
            RectTransform thirstFrameRt = thirstFrameGo.GetComponent<RectTransform>();
            SetCentered(thirstFrameRt, Vector2.zero, new Vector2(58f, 116f));
            AddUIImage(thirstFrameGo, sprites["spr_thirst_bottle_frame"], Color.white);

            // 3b. Hunger_Container (Tilted brass-rimmed chicken drumstick glass flask)
            GameObject hungerGo = CreateUIObject("Hunger_Container", hungerThirstGo.transform);
            RectTransform hungerRt = hungerGo.GetComponent<RectTransform>();
            SetBottomLeftCentered(hungerRt, new Vector2(332f, 86f), new Vector2(92f, 144f), -38f);

            GameObject hungerMaskGo = CreateUIObject("Hunger_Mask", hungerGo.transform);
            RectTransform hungerMaskRt = hungerMaskGo.GetComponent<RectTransform>();
            SetCentered(hungerMaskRt, Vector2.zero, new Vector2(92f, 144f));
            AddUIImage(hungerMaskGo, sprites["spr_hunger_drumstick_mask"], Color.white);
            Mask hungerMask = hungerMaskGo.AddComponent<Mask>();
            hungerMask.showMaskGraphic = false;

            // Counter-rotate liquid by +38° inside drumstick mask so amber fluid obeys gravity!
            GameObject hungerLiquidGo = CreateUIObject("Hunger_LiquidFill", hungerMaskGo.transform);
            RectTransform hungerLiquidRt = hungerLiquidGo.GetComponent<RectTransform>();
            SetCentered(hungerLiquidRt, new Vector2(0f, -4f), new Vector2(158f, 140f), 38f);
            Image hungerFillImg = AddUIImage(hungerLiquidGo, sprites["spr_white_square"], Color.white);
            hungerFillImg.material = materials["Mat_HungerLiquid"];
            LiquidWobbleDriver hungerWobble = hungerLiquidGo.AddComponent<LiquidWobbleDriver>();

            GameObject hungerFrameGo = CreateUIObject("Hunger_Frame", hungerGo.transform);
            RectTransform hungerFrameRt = hungerFrameGo.GetComponent<RectTransform>();
            SetCentered(hungerFrameRt, Vector2.zero, new Vector2(92f, 144f));
            AddUIImage(hungerFrameGo, sprites["spr_hunger_drumstick_frame"], Color.white);

            // =================================================================
            // COMPONENT 5: Alert_MemoryRetention (Detached on Far Right Edge)
            // =================================================================
            GameObject retentionGo = CreateUIObject("Alert_MemoryRetention", shakeGo.transform);
            RectTransform retentionRt = retentionGo.GetComponent<RectTransform>();
            SetBottomLeftCentered(retentionRt, new Vector2(436f, 76f), new Vector2(68f, 68f));
            CanvasGroup retentionGroup = retentionGo.AddComponent<CanvasGroup>();
            retentionGroup.alpha = 0f; // Hidden by default until recipesBelowThresholdCount > 0
            retentionGroup.interactable = false;
            retentionGroup.blocksRaycasts = false;

            GameObject retentionIconGo = CreateUIObject("Retention_Icon", retentionGo.transform);
            RectTransform retentionIconRt = retentionIconGo.GetComponent<RectTransform>();
            SetCentered(retentionIconRt, Vector2.zero, new Vector2(64f, 64f));
            AddUIImage(retentionIconGo, sprites["spr_retention_blueprint"], Color.white);

            GameObject retentionBadgeGo = CreateUIObject("Retention_CountBadge", retentionGo.transform);
            RectTransform retentionBadgeRt = retentionBadgeGo.GetComponent<RectTransform>();
            SetCentered(retentionBadgeRt, new Vector2(24f, 22f), new Vector2(26f, 26f));
            AddUIImage(retentionBadgeGo, sprites["spr_health_mask"], new Color(0.09f, 0.19f, 0.24f, 0.94f));

            GameObject retentionTextGo = CreateUIObject("Retention_CountText", retentionBadgeGo.transform);
            RectTransform retentionTextRt = retentionTextGo.GetComponent<RectTransform>();
            SetStretchFull(retentionTextRt);
            TextMeshProUGUI retentionTmp = retentionTextGo.AddComponent<TextMeshProUGUI>();
            if (tmpFont != null)
                retentionTmp.font = tmpFont;
            retentionTmp.text = "0";
            retentionTmp.fontSize = 16f;
            retentionTmp.fontStyle = FontStyles.Bold;
            retentionTmp.alignment = TextAlignmentOptions.Center;
            retentionTmp.color = Hex("#D8F3FA");
            retentionTmp.raycastTarget = false;

            // =================================================================
            // AUTO-WIRE ALL SERIALIZEFIELDS ON CONTROLLER & DEBUG TESTER
            // =================================================================
            WireControllerFields(
                controller,
                healthWobble, healthFillImg, healthWarnImg,
                stamFillImg, stamCapImg, stamNeedleRt,
                hungerWobble, hungerFillImg, hungerRt,
                thirstWobble, thirstFillImg, thirstRt,
                sanityWobble, sanityFillImg, sanityVeinsGroup, screenGlitchGroup, traumaLockGo,
                retentionGroup, retentionTmp,
                shakeRt);

            SerializedObject testerSo = new SerializedObject(debugTester);
            testerSo.FindProperty("hudController").objectReferenceValue = controller;
            testerSo.ApplyModifiedPropertiesWithoutUndo();

            Undo.RegisterCreatedObjectUndo(hudRootGo, "Build Railbound Survival HUD");
            Undo.RegisterCreatedObjectUndo(screenOverlayGo, "Build Railbound Survival HUD");

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = hudRootGo;

            Debug.Log("[SurvivalHUDBuilder] Built complete Industrial Bio-Horror Survival HUD under HUD_Canvas and wired all references.");
        }

        private static void WireControllerFields(
            SurvivalHUDController controller,
            LiquidWobbleDriver healthDriver, Image healthFill, Image healthWarn,
            Image staminaFill, Image staminaCap, RectTransform staminaNeedle,
            LiquidWobbleDriver hungerDriver, Image hungerFill, RectTransform hungerContainer,
            LiquidWobbleDriver thirstDriver, Image thirstFill, RectTransform thirstContainer,
            LiquidWobbleDriver sanityDriver, Image sanityFill, CanvasGroup sanityVeins, CanvasGroup screenGlitch, GameObject traumaLock,
            CanvasGroup retentionGroup, TMP_Text retentionText,
            RectTransform shakeContainer)
        {
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("healthLiquidDriver").objectReferenceValue = healthDriver;
            so.FindProperty("healthFillImage").objectReferenceValue = healthFill;
            so.FindProperty("healthWarningBorder").objectReferenceValue = healthWarn;

            so.FindProperty("staminaFillImage").objectReferenceValue = staminaFill;
            so.FindProperty("staminaCapOverlay").objectReferenceValue = staminaCap;
            so.FindProperty("staminaNeedle").objectReferenceValue = staminaNeedle;

            so.FindProperty("hungerLiquidDriver").objectReferenceValue = hungerDriver;
            so.FindProperty("hungerFillImage").objectReferenceValue = hungerFill;
            so.FindProperty("hungerContainer").objectReferenceValue = hungerContainer;

            so.FindProperty("thirstLiquidDriver").objectReferenceValue = thirstDriver;
            so.FindProperty("thirstFillImage").objectReferenceValue = thirstFill;
            so.FindProperty("thirstContainer").objectReferenceValue = thirstContainer;

            so.FindProperty("sanityLiquidDriver").objectReferenceValue = sanityDriver;
            so.FindProperty("sanityFillImage").objectReferenceValue = sanityFill;
            so.FindProperty("sanityVeinsGroup").objectReferenceValue = sanityVeins;
            so.FindProperty("screenGlitchOverlay").objectReferenceValue = screenGlitch;
            so.FindProperty("traumaLockIcon").objectReferenceValue = traumaLock;

            so.FindProperty("retentionAlertGroup").objectReferenceValue = retentionGroup;
            so.FindProperty("retentionCountText").objectReferenceValue = retentionText;

            so.FindProperty("hudShakeContainer").objectReferenceValue = shakeContainer;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
        }

        // =====================================================================
        // HIERARCHY & UI HELPERS
        // =====================================================================

        private static GameObject FindOrCreateHUDCanvas()
        {
            GameObject existing = GameObject.Find(CanvasName);
            if (existing != null && existing.GetComponent<Canvas>() != null)
            {
                if (existing.GetComponent<CanvasScaler>() == null)
                    existing.AddComponent<CanvasScaler>();
                if (existing.GetComponent<GraphicRaycaster>() == null)
                    existing.AddComponent<GraphicRaycaster>();
                return existing;
            }

            GameObject go = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(go, "Create HUD_Canvas");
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
            // 1. Safely check TMP_Settings without throwing if Essentials aren't imported
            try
            {
                if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
                    return TMP_Settings.defaultFontAsset;
            }
            catch
            {
                // Fall through to project search
            }

            // 2. Search project assets for any existing TMP_FontAsset
            string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TMP_FontAsset found = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (found != null)
                    return found;
            }

            // 3. Create and persist a clean dynamic fallback font from Unity's built-in LegacyRuntime.ttf
            string fallbackAssetPath = ArtFolder + "/SurvivalHUD_TMPFont.asset";
            TMP_FontAsset existingFallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fallbackAssetPath);
            if (existingFallback != null)
                return existingFallback;

            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtinFont == null)
                builtinFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            if (builtinFont == null)
                return null;

            TMP_FontAsset generated = TMP_FontAsset.CreateFontAsset(builtinFont);
            if (generated == null)
                return null;

            generated.name = "SurvivalHUD_TMPFont";
            AssetDatabase.CreateAsset(generated, fallbackAssetPath);
            if (generated.material != null)
                AssetDatabase.AddObjectToAsset(generated.material, generated);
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
            Shader liquidShader = Shader.Find(LiquidShaderName);
            if (liquidShader == null)
            {
                AssetDatabase.Refresh();
                liquidShader = Shader.Find(LiquidShaderName);
            }

            if (liquidShader == null)
            {
                Debug.LogWarning($"[SurvivalHUDBuilder] Shader '{LiquidShaderName}' not found yet. Falling back to UI/Default.");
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
        // PROCEDURAL INDUSTRIAL BIO-HORROR SPRITE SUITE
        // =====================================================================

        private static Dictionary<string, Sprite> GenerateAndLoadSprites()
        {
            var paths = new List<string>
            {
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
                SavePng("spr_retention_blueprint.png", DrawRetentionBlueprintIcon(128))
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
                    float a = 1f - SmoothStep(radius - aa, radius + aa, d);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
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
                    float a = Mathf.Exp(-dist * dist * 1.85f);
                    if (r > 0.495f) a = 0f;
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

                    // 1. Thick beveled weathered brass ring
                    if (r >= innerR - aa && r <= outerR + aa)
                    {
                        float maskIn = SmoothStep(innerR - aa, innerR + aa, r);
                        float maskOut = 1f - SmoothStep(outerR - aa, outerR + aa, r);
                        float ringA = maskIn * maskOut;

                        float tBand = Mathf.InverseLerp(innerR, outerR, r);
                        float crown = Mathf.Sin(tBand * Mathf.PI); // domed metallic profile
                        float dirLight = Mathf.Clamp01((-nx * 0.65f + ny * 0.76f) / Mathf.Max(r, 0.001f) * 0.5f + 0.5f);
                        float patinaNoise = Mathf.PerlinNoise(nx * 18f + 4f, ny * 18f + 9f);

                        Color metal = Color.Lerp(BrassShadow, BrassMid, crown * 0.65f + dirLight * 0.35f);
                        metal = Color.Lerp(metal, BrassHighlight, Mathf.Pow(crown * dirLight, 2.2f) * 0.85f);
                        metal = Color.Lerp(metal, BrassDarkLip, (1f - crown) * 0.65f + (patinaNoise - 0.5f) * 0.25f);

                        // 8 small industrial brass rivets evenly spaced along the bezel
                        float angle = Mathf.Atan2(ny, nx);
                        float sector = Mathf.Round(angle / (Mathf.PI * 0.25f)) * (Mathf.PI * 0.25f);
                        float rx = Mathf.Cos(sector) * 0.442f;
                        float ry = Mathf.Sin(sector) * 0.442f;
                        float rDist = Mathf.Sqrt((nx - rx) * (nx - rx) + (ny - ry) * (ny - ry));
                        if (rDist < 0.017f)
                        {
                            float rivetDome = Mathf.Clamp01(1f - rDist / 0.017f);
                            metal = Color.Lerp(BrassDarkLip, BrassHighlight, rivetDome * 0.85f);
                        }

                        outCol = new Color(metal.r, metal.g, metal.b, ringA);
                    }

                    // 2. Curved glass dome specular crescent + rim shading + hairline scratches inside orb
                    if (r < innerR)
                    {
                        // Subtle dark refraction rim inside glass wall
                        float innerEdge = SmoothStep(innerR - 0.055f, innerR, r);
                        Color glassShadow = new Color(0.06f, 0.04f, 0.04f, innerEdge * 0.55f);
                        outCol = AlphaBlend(outCol, glassShadow);

                        // Upper-left crescent glass highlight
                        float gx = nx + 0.13f;
                        float gy = ny - 0.14f;
                        float gDist = Mathf.Sqrt(gx * gx * 1.15f + gy * gy * 1.35f);
                        float crescent = (1f - SmoothStep(0.11f, 0.20f, gDist)) * SmoothStep(0.24f, 0.37f, r);
                        if (nx < 0.08f && ny > -0.02f && crescent > 0.001f)
                        {
                            Color spec = new Color(0.96f, 0.93f, 0.86f, crescent * 0.36f);
                            outCol = AlphaBlend(outCol, spec);
                        }

                        // Subtle small highlight dot top-left
                        float dotDist = Mathf.Sqrt((nx + 0.17f) * (nx + 0.17f) + (ny - 0.17f) * (ny - 0.17f));
                        float dotA = (1f - SmoothStep(0.015f, 0.048f, dotDist)) * 0.28f;
                        outCol = AlphaBlend(outCol, new Color(1f, 0.98f, 0.92f, dotA));

                        // Scratched glass hairlines
                        float s1 = SegmentAlpha(nx, ny, -0.22f, 0.08f, -0.04f, 0.21f, 0.0032f);
                        float s2 = SegmentAlpha(nx, ny, 0.09f, -0.18f, 0.23f, -0.06f, 0.0028f);
                        float s3 = SegmentAlpha(nx, ny, -0.16f, -0.14f, -0.06f, -0.20f, 0.0025f);
                        float scratch = Mathf.Clamp01(s1 + s2 + s3) * 0.22f;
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

            const float rInner = 0.340f;
            const float rChannelIn = 0.362f;
            const float rChannelOut = 0.452f;
            const float rOuter = 0.476f;

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * inv - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * inv - 0.5f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r < rInner - aa || r > rOuter + aa)
                    {
                        px[y * size + x] = Color.clear;
                        continue;
                    }

                    float alpha = SmoothStep(rInner - aa, rInner + aa, r) * (1f - SmoothStep(rOuter - aa, rOuter + aa, r));
                    float dirLight = Mathf.Clamp01((-nx * 0.6f + ny * 0.8f) / Mathf.Max(r, 0.001f) * 0.5f + 0.5f);
                    float grime = Mathf.PerlinNoise(nx * 24f + 7f, ny * 24f + 3f);

                    Color col;
                    if (r < rChannelIn || r > rChannelOut)
                    {
                        // Weathered brass gauge rails
                        col = Color.Lerp(BrassShadow, BrassHighlight, dirLight * 0.72f + (grime - 0.5f) * 0.18f);
                    }
                    else
                    {
                        // Dark soot interior channel with radial pressure ticks every 15°
                        col = Color.Lerp(BrassDarkLip, new Color(0.16f, 0.12f, 0.09f, 1f), grime * 0.55f);
                        float angleDeg = Mathf.Atan2(ny, nx) * Mathf.Rad2Deg;
                        float tickPhase = Mathf.Abs(Mathf.Repeat(angleDeg + 7.5f, 15f) - 7.5f);
                        if (tickPhase < 0.75f && r > 0.422f)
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

            const float rIn = 0.365f;
            const float rOut = 0.449f;

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * inv - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * inv - 0.5f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r < rIn - aa || r > rOut + aa)
                    {
                        px[y * size + x] = Color.clear;
                        continue;
                    }

                    float alpha = SmoothStep(rIn - aa, rIn + aa, r) * (1f - SmoothStep(rOut - aa, rOut + aa, r));
                    float band = Mathf.InverseLerp(rIn, rOut, r);
                    float sheen = Mathf.Sin(band * Mathf.PI);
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

            const float rIn = 0.363f;
            const float rOut = 0.451f;

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * inv - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * inv - 0.5f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r < rIn - aa || r > rOut + aa)
                    {
                        px[y * size + x] = Color.clear;
                        continue;
                    }

                    float alpha = SmoothStep(rIn - aa, rIn + aa, r) * (1f - SmoothStep(rOut - aa, rOut + aa, r));
                    // 45° diagonal crimson-maroon hazard stripes matching reference gauge cap
                    float stripeWave = Mathf.Sin((nx + ny) * 145f);
                    float stripeT = SmoothStep(-0.18f, 0.18f, stripeWave);
                    Color col = Color.Lerp(CapRedDark, CapRedLight, stripeT);

                    // Subtle darkened border along inner/outer lip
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
                float ny = (y + 0.5f) / h - 0.5f; // -0.5 .. +0.5 (+Y is needle tip)
                for (int x = 0; x < w; x++)
                {
                    float nx = ((x + 0.5f) / w - 0.5f) * ((float)w / h);
                    Color col = Color.clear;

                    // Needle spans from r = 0.305 to r = 0.492 along +Y
                    if (ny >= 0.300f && ny <= 0.495f)
                    {
                        float t = Mathf.InverseLerp(0.305f, 0.492f, ny);
                        float halfW = Mathf.Lerp(0.022f, 0.0025f, t);
                        float ax = Mathf.Abs(nx);
                        float aa = 0.005f;
                        if (ax <= halfW + aa)
                        {
                            float a = 1f - SmoothStep(halfW - aa, halfW + aa, ax);
                            float sideLight = nx < 0f ? 0.85f : 0.35f;
                            Color c = Color.Lerp(BrassShadow, BrassHighlight, sideLight);
                            // Decorative brass ring collar near base of needle
                            if (ny < 0.340f)
                                c = Color.Lerp(BrassDarkLip, BrassHighlight, Mathf.Clamp01(1f - ax / 0.024f));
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
                float v = ((y + 0.5f) * inv) * 2f - 1f; // -1 .. +1
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) * inv) * 2f - 1f; // -1 .. +1
                    float d = DrumstickSDF(u, v);

                    if (isMask)
                    {
                        float a = 1f - SmoothStep(-0.085f - aa, -0.085f + aa, d);
                        px[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                    else
                    {
                        Color outCol = Color.clear;

                        // Weathered brass outer bezel tracing drumstick contour
                        if (d >= -0.095f - aa && d <= 0.040f + aa)
                        {
                            float maskIn = SmoothStep(-0.095f - aa, -0.095f + aa, d);
                            float maskOut = 1f - SmoothStep(0.040f - aa, 0.040f + aa, d);
                            float ringA = maskIn * maskOut;

                            float tBand = Mathf.InverseLerp(-0.095f, 0.040f, d);
                            float crown = Mathf.Sin(tBand * Mathf.PI);
                            float light = Mathf.Clamp01(-u * 0.45f + v * 0.55f + 0.55f);
                            float patina = Mathf.PerlinNoise(u * 8f + 3f, v * 8f + 7f);

                            Color metal = Color.Lerp(BrassShadow, BrassMid, crown * 0.65f + light * 0.35f);
                            metal = Color.Lerp(metal, BrassHighlight, Mathf.Pow(crown * light, 2f) * 0.85f);
                            metal = Color.Lerp(metal, BrassDarkLip, (1f - crown) * 0.7f + (patina - 0.5f) * 0.22f);
                            outCol = new Color(metal.r, metal.g, metal.b, ringA);
                        }

                        // Curved glass sheen & rim vignette inside drumstick chamber
                        if (d < -0.085f)
                        {
                            float rim = SmoothStep(-0.18f, -0.085f, d);
                            outCol = AlphaBlend(outCol, new Color(0.08f, 0.05f, 0.03f, rim * 0.48f));

                            // Upper-left bulb specular arc
                            float gx = (u + 0.14f) * 1.45f;
                            float gy = (v - 0.40f) * 1.30f;
                            float gd = Mathf.Sqrt(gx * gx + gy * gy);
                            float spec = (1f - SmoothStep(0.16f, 0.34f, gd)) * 0.34f;
                            outCol = AlphaBlend(outCol, new Color(1f, 0.96f, 0.88f, spec));

                            // Subtle glass scratches
                            float s = SegmentAlpha(u, v, -0.18f, 0.18f, 0.10f, 0.36f, 0.008f) * 0.22f;
                            outCol = AlphaBlend(outCol, new Color(0.95f, 0.92f, 0.85f, s));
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
            // Upper meaty bulb (slightly taller oval)
            float bx = u / 0.52f;
            float by = (v - 0.28f) / 0.54f;
            float dBulb = (Mathf.Sqrt(bx * bx + by * by) - 1f) * 0.50f;

            // Tapered bone shaft connecting bulb to knobs
            float dShaft = SegmentDist(u, v, 0f, 0.04f, 0f, -0.58f) - 0.135f;

            // Dual bone condyle knobs at bottom end
            float dKnobL = Mathf.Sqrt((u + 0.155f) * (u + 0.155f) + (v + 0.68f) * (v + 0.68f)) - 0.165f;
            float dKnobR = Mathf.Sqrt((u - 0.155f) * (u - 0.155f) + (v + 0.68f) * (v + 0.68f)) - 0.165f;
            float dKnobs = SmoothMin(dKnobL, dKnobR, 0.08f);

            float dUpper = SmoothMin(dBulb, dShaft, 0.16f);
            return SmoothMin(dUpper, dKnobs, 0.10f);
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

                    // Bottle body rounded box + neck
                    float dBody = RoundedBoxSDF(u, v + 0.17f, 0.42f, 0.55f, 0.16f);
                    float dNeck = RoundedBoxSDF(u, v - 0.48f, 0.21f, 0.18f, 0.05f);
                    float dBottle = SmoothMin(dBody, dNeck, 0.08f);

                    if (isMask)
                    {
                        float a = 1f - SmoothStep(-0.08f - aa, -0.08f + aa, dBottle);
                        if (v > 0.48f) a = 0f;
                        px[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                    else
                    {
                        Color outCol = Color.clear;

                        // Cork stopper protruding at top
                        float dCork = RoundedBoxSDF(u, v - 0.72f, 0.18f, 0.14f, 0.04f);
                        if (dCork < aa && v > 0.56f)
                        {
                            float ca = 1f - SmoothStep(-aa, aa, dCork);
                            float corkGrain = Mathf.PerlinNoise(u * 20f + 2f, v * 20f + 5f);
                            float cLight = Mathf.Clamp01(-u * 1.4f + 0.55f);
                            Color cork = Color.Lerp(CorkDark, CorkLight, cLight * 0.75f + corkGrain * 0.25f);
                            outCol = AlphaBlend(outCol, new Color(cork.r, cork.g, cork.b, ca));
                        }

                        // Glass / brass bottle contour
                        if (dBottle >= -0.085f - aa && dBottle <= 0.035f + aa)
                        {
                            float mIn = SmoothStep(-0.085f - aa, -0.085f + aa, dBottle);
                            float mOut = 1f - SmoothStep(0.035f - aa, 0.035f + aa, dBottle);
                            float tBand = Mathf.InverseLerp(-0.085f, 0.035f, dBottle);
                            float crown = Mathf.Sin(tBand * Mathf.PI);
                            float light = Mathf.Clamp01(-u * 0.8f + v * 0.35f + 0.55f);
                            Color rim = Color.Lerp(BrassShadow, BrassHighlight, crown * 0.55f + light * 0.45f);
                            outCol = AlphaBlend(outCol, new Color(rim.r, rim.g, rim.b, mIn * mOut));
                        }

                        // Brass collar band around bottle neck
                        float dCollar = RoundedBoxSDF(u, v - 0.54f, 0.26f, 0.075f, 0.025f);
                        if (dCollar < aa)
                        {
                            float ca = 1f - SmoothStep(-aa, aa, dCollar);
                            float light = Mathf.Clamp01(-u * 1.5f + 0.6f);
                            Color collar = Color.Lerp(BrassShadow, BrassHighlight, light);
                            outCol = AlphaBlend(outCol, new Color(collar.r, collar.g, collar.b, ca));
                        }

                        // Vertical glass highlight streak inside bottle
                        if (dBottle < -0.085f && v < 0.48f)
                        {
                            float rimDark = SmoothStep(-0.17f, -0.085f, dBottle);
                            outCol = AlphaBlend(outCol, new Color(0.05f, 0.08f, 0.10f, rimDark * 0.45f));

                            float streak = (1f - SmoothStep(0.03f, 0.11f, Mathf.Abs(u + 0.19f)))
                                         * SmoothStep(-0.56f, -0.40f, v)
                                         * (1f - SmoothStep(0.24f, 0.36f, v));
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
            float aa = 0.03f;

            for (int y = 0; y < h; y++)
            {
                float v = ((y + 0.5f) / h) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float u = ((x + 0.5f) / w) * 2f - 1f;
                    float dTube = RoundedBoxSDF(u, v + 0.10f, 0.58f, 0.74f, 0.34f);

                    if (isMask)
                    {
                        float a = 1f - SmoothStep(-0.10f - aa, -0.10f + aa, dTube);
                        if (v > 0.52f) a = 0f;
                        px[y * w + x] = new Color(1f, 1f, 1f, a);
                    }
                    else
                    {
                        Color outCol = Color.clear;

                        // Cork cap at top of test-tube
                        float dCork = RoundedBoxSDF(u, v - 0.77f, 0.48f, 0.14f, 0.06f);
                        if (dCork < aa && v > 0.62f)
                        {
                            float ca = 1f - SmoothStep(-aa, aa, dCork);
                            float light = Mathf.Clamp01(-u * 0.9f + 0.55f);
                            Color cork = Color.Lerp(CorkDark, CorkLight, light);
                            outCol = AlphaBlend(outCol, new Color(cork.r, cork.g, cork.b, ca));
                        }

                        // Tube rim (aged glass + brass lip)
                        if (dTube >= -0.10f - aa && dTube <= 0.05f + aa)
                        {
                            float mIn = SmoothStep(-0.10f - aa, -0.10f + aa, dTube);
                            float mOut = 1f - SmoothStep(0.05f - aa, 0.05f + aa, dTube);
                            float tBand = Mathf.InverseLerp(-0.10f, 0.05f, dTube);
                            float crown = Mathf.Sin(tBand * Mathf.PI);
                            float light = Mathf.Clamp01(-u * 0.6f + 0.55f);
                            Color rim = Color.Lerp(BrassShadow, BrassHighlight, crown * 0.5f + light * 0.5f);
                            outCol = AlphaBlend(outCol, new Color(rim.r, rim.g, rim.b, mIn * mOut));
                        }

                        // Brass collar ring at neck
                        float dCollar = RoundedBoxSDF(u, v - 0.60f, 0.68f, 0.085f, 0.04f);
                        if (dCollar < aa)
                        {
                            float ca = 1f - SmoothStep(-aa, aa, dCollar);
                            float light = Mathf.Clamp01(-u * 0.9f + 0.55f);
                            Color collar = Color.Lerp(BrassShadow, BrassHighlight, light);
                            outCol = AlphaBlend(outCol, new Color(collar.r, collar.g, collar.b, ca));
                        }

                        // Inner glass reflection & faint Aetherium crystal facet gleam
                        if (dTube < -0.10f && v < 0.52f)
                        {
                            float streak = (1f - SmoothStep(0.06f, 0.18f, Mathf.Abs(u + 0.25f)))
                                         * SmoothStep(-0.72f, -0.55f, v)
                                         * (1f - SmoothStep(0.36f, 0.48f, v));
                            outCol = AlphaBlend(outCol, new Color(0.95f, 0.90f, 1f, streak * 0.38f));

                            // Subtle Aetherium shard silhouette gleam inside vial
                            float diamond = Mathf.Abs(u) * 2.2f + Mathf.Abs(v + 0.06f) * 0.95f;
                            float facet = (1f - SmoothStep(0.32f, 0.48f, diamond)) * 0.24f;
                            outCol = AlphaBlend(outCol, new Color(0.92f, 0.72f, 1f, facet));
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

            // Branching organic violet-crimson tendrils creeping along the left side of the HUD
            DrawOrganicTendril(px, size, new Vector2(0.32f, 0.80f), new Vector2(0.18f, 0.45f), 11f, 0.011f, VeinsViolet);
            DrawOrganicTendril(px, size, new Vector2(0.36f, 0.76f), new Vector2(0.68f, 0.84f), 17f, 0.010f, VeinsViolet);
            DrawOrganicTendril(px, size, new Vector2(0.24f, 0.58f), new Vector2(0.14f, 0.22f), 23f, 0.009f, VeinsCrimson);
            DrawOrganicTendril(px, size, new Vector2(0.20f, 0.48f), new Vector2(0.42f, 0.24f), 29f, 0.008f, VeinsViolet);
            DrawOrganicTendril(px, size, new Vector2(0.45f, 0.78f), new Vector2(0.62f, 0.62f), 37f, 0.007f, VeinsCrimson);
            DrawOrganicTendril(px, size, new Vector2(0.26f, 0.34f), new Vector2(0.50f, 0.14f), 43f, 0.007f, VeinsViolet);
            DrawOrganicTendril(px, size, new Vector2(0.18f, 0.66f), new Vector2(0.08f, 0.40f), 51f, 0.006f, VeinsCrimson);

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawScreenSanityVignette(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float inv = 1f / size;

            // Peripheral dark-violet bio-horror vignette + subtle dread noise (center stays 100% clear)
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * inv * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * inv * 2f - 1f;
                    float edgeDist = Mathf.Sqrt(nx * nx * 0.85f + ny * ny * 1.15f);
                    float vig = SmoothStep(0.68f, 1.32f, edgeDist);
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

                    // Padlock shackle arch (top half)
                    float sr = Mathf.Sqrt(u * u + (v - 0.18f) * (v - 0.18f));
                    bool inArch = v >= 0.18f && Mathf.Abs(sr - 0.34f) < 0.085f + aa;
                    bool inLegs = v >= -0.05f && v < 0.18f && Mathf.Abs(Mathf.Abs(u) - 0.34f) < 0.085f + aa;
                    if (inArch || inLegs)
                    {
                        float d = inArch ? Mathf.Abs(sr - 0.34f) : Mathf.Abs(Mathf.Abs(u) - 0.34f);
                        float a = 1f - SmoothStep(0.085f - aa, 0.085f + aa, d);
                        Color c = Color.Lerp(LockPewterLo, LockPewterHi, Mathf.Clamp01(v * 0.5f + 0.6f));
                        outCol = AlphaBlend(outCol, new Color(c.r, c.g, c.b, a));
                    }

                    // Padlock solid body (bottom half)
                    float dBody = RoundedBoxSDF(u, v + 0.34f, 0.54f, 0.42f, 0.11f);
                    if (dBody < aa)
                    {
                        float a = 1f - SmoothStep(-aa, aa, dBody);
                        float light = Mathf.Clamp01(-u * 0.35f + (v + 0.34f) * 0.45f + 0.65f);
                        Color c = Color.Lerp(LockPewterLo, LockPewterHi, light);

                        // Dark keyhole cutout
                        float khCircle = Mathf.Sqrt(u * u + (v + 0.25f) * (v + 0.25f)) - 0.11f;
                        float khSlot = RoundedBoxSDF(u, v + 0.42f, 0.055f, 0.14f, 0.02f);
                        float kh = Mathf.Min(khCircle, khSlot);
                        if (kh < 0f)
                            c = new Color(0.11f, 0.09f, 0.10f, 1f);

                        outCol = AlphaBlend(outCol, new Color(c.r, c.g, c.b, a));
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
                    Color outCol = Color.clear;

                    // Soft cyan backlight aura matching reference icon
                    float auraD = Mathf.Sqrt(u * u + v * v);
                    float auraA = Mathf.Exp(-auraD * auraD * 2.8f) * 0.28f;
                    outCol = new Color(BlueprintGlow.r, BlueprintGlow.g, BlueprintGlow.b, auraA);

                    // Blueprint sheet frame (left-center)
                    float dSheet = RoundedBoxSDF(u + 0.12f, v - 0.02f, 0.52f, 0.48f, 0.06f);
                    float sheetOutline = 1f - SmoothStep(0.032f - aa, 0.032f + aa, Mathf.Abs(dSheet));
                    float sheetFill = (1f - SmoothStep(-aa, aa, dSheet)) * 0.22f;
                    outCol = AlphaBlend(outCol, new Color(BlueprintGlow.r, BlueprintGlow.g, BlueprintGlow.b, sheetFill));
                    outCol = AlphaBlend(outCol, new Color(BlueprintCyan.r, BlueprintCyan.g, BlueprintCyan.b, sheetOutline * 0.95f));

                    // Technical schematic lines inside blueprint
                    if (dSheet < -0.05f)
                    {
                        float l1 = SegmentAlpha(u, v, -0.48f, 0.22f, 0.18f, 0.22f, 0.022f);
                        float l2 = SegmentAlpha(u, v, -0.48f, 0.02f, 0.06f, 0.02f, 0.020f);
                        float l3 = SegmentAlpha(u, v, -0.48f, -0.18f, -0.02f, -0.18f, 0.020f);
                        float l4 = SegmentAlpha(u, v, -0.22f, 0.34f, -0.22f, -0.30f, 0.018f);
                        float lines = Mathf.Clamp01(l1 + l2 + l3 + l4) * 0.75f;
                        outCol = AlphaBlend(outCol, new Color(BlueprintCyan.r, BlueprintCyan.g, BlueprintCyan.b, lines));
                    }

                    // Drafting pencil diagonal (upper-right)
                    float pencil = SegmentAlpha(u, v, 0.10f, 0.10f, 0.62f, 0.64f, 0.055f);
                    outCol = AlphaBlend(outCol, new Color(0.88f, 0.96f, 1f, pencil * 0.95f));

                    // 8-tooth precision cogwheel / gear (bottom-right)
                    float gx = u - 0.32f;
                    float gy = v + 0.34f;
                    float gr = Mathf.Sqrt(gx * gx + gy * gy);
                    float ga = Mathf.Atan2(gy, gx);
                    float gearOuter = 0.26f + 0.065f * Mathf.Clamp(Mathf.Sin(ga * 8f) * 2.4f, -1f, 1f);
                    if (gr < gearOuter + aa && gr > 0.09f - aa)
                    {
                        float gMask = (1f - SmoothStep(gearOuter - aa, gearOuter + aa, gr))
                                    * SmoothStep(0.09f - aa, 0.09f + aa, gr);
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
            Vector2 dir = (end - start);
            Vector2 perp = new Vector2(-dir.y, dir.x).normalized;

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float wiggle = Mathf.Sin(t * Mathf.PI * 3f + seed) * 0.045f * Mathf.Sin(t * Mathf.PI);
                Vector2 p = Vector2.Lerp(start, end, t) + perp * wiggle;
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
            float d = SegmentDist(px, py, ax, ay, bx, by);
            return 1f - SmoothStep(halfWidth * 0.4f, halfWidth, d);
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
