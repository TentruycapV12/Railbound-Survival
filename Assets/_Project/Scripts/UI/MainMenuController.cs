using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TrainSimulator.Core;
using TrainSimulator.Network;

namespace TrainSimulator.UI
{
    /// <summary>
    /// Full-screen RAILBOUND SURVIVAL Main Menu matching the dark industrial riveted-steel
    /// aesthetic: Top-left RAILBOUND SURVIVAL title, 5 left navigation buttons (CHƠI NGAY,
    /// TÌM PHÒNG, KHO TRI THỨC, CÀI ĐẶT, THOÁT), bottom-right TÀI LIỆU CHIẾN DỊCH card,
    /// and dramatic 3D locomotive vista on LobbyCamera.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public class MainMenuController : MonoBehaviour
    {
        public static MainMenuController Instance { get; private set; }

        private Canvas menuCanvas;
        private GameObject coopModal;
        private GameObject knowledgeModal;
        private GameObject settingsModal;
        private GameObject loreModal;
        private GameObject menuCampfireProps;

        private TMP_InputField joinCodeField;
        private TMP_Text coopStatusText;
        private TMP_Text volumeValText;
        private TMP_Text sensValText;

        private bool isOpen = true;
        private bool hudHiddenApplied = false;

        public bool IsOpen => isOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void EnsureExists()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("RailboundMainMenu");
            go.AddComponent<MainMenuController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildUI();
            NetworkLobbyUI.SuppressPreGameOnGUI = true;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            NetworkManager nm = NetworkManager.Singleton;
            bool alreadyInSession = nm != null && nm.IsListening;
            SetMenuOpen(!alreadyInSession, force: true);
            if (!alreadyInSession)
                SetupLobbyCameraVista();
        }

        private void Update()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (isOpen && nm != null && nm.IsListening)
            {
                // Connected as Host or Client via Relay: enter gameplay cleanly
                SetMenuOpen(false);
                return;
            }

            if (isOpen)
            {
                if (!hudHiddenApplied)
                {
                    SetGameplayHudVisible(false);
                    hudHiddenApplied = true;
                }

                if (GameManager.Instance != null && !GameManager.Instance.IsUIOpen)
                    GameManager.Instance.SetUIOpen(true);

                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;

                UpdateCoopStatusText();

                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    if (coopModal != null && coopModal.activeSelf) coopModal.SetActive(false);
                    else if (knowledgeModal != null && knowledgeModal.activeSelf) knowledgeModal.SetActive(false);
                    else if (settingsModal != null && settingsModal.activeSelf) settingsModal.SetActive(false);
                    else if (loreModal != null && loreModal.activeSelf) loreModal.SetActive(false);
                }
            }
        }

        public void SetMenuOpen(bool open, bool force = false)
        {
            if (!force && isOpen == open) return;
            isOpen = open;
            hudHiddenApplied = !open;

            if (menuCanvas != null)
                menuCanvas.gameObject.SetActive(isOpen);

            SetGameplayHudVisible(!isOpen);

            if (menuCampfireProps != null)
                menuCampfireProps.SetActive(isOpen);

            if (!isOpen)
            {
                if (coopModal != null) coopModal.SetActive(false);
                if (knowledgeModal != null) knowledgeModal.SetActive(false);
                if (settingsModal != null) settingsModal.SetActive(false);
                if (loreModal != null) loreModal.SetActive(false);

                if (GameManager.Instance != null)
                    GameManager.Instance.SetUIOpen(false);
                else
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
            else
            {
                if (GameManager.Instance != null)
                    GameManager.Instance.SetUIOpen(true);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void SetGameplayHudVisible(bool visible)
        {
            RailboundHUDBridge.AttachToScene();
            if (RailboundHUDBridge.Instance != null)
                RailboundHUDBridge.Instance.SetGameplayHudVisible(visible);
        }

        private void SetupLobbyCameraVista()
        {
            GameObject camGo = GameObject.Find("LobbyCamera");
            if (camGo == null) return;

            camGo.transform.position = new Vector3(-9.6f, 3.2f, 29.8f);
            camGo.transform.LookAt(new Vector3(0.4f, 2.0f, 12.5f));
            Camera cam = camGo.GetComponent<Camera>();
            if (cam != null) cam.fieldOfView = 50f;

            CreateMenuCampfireVista();
        }

        private void CreateMenuCampfireVista()
        {
            if (menuCampfireProps != null) return;
            menuCampfireProps = new GameObject("MenuCampfire_Vista");
            menuCampfireProps.transform.position = new Vector3(-4.4f, 0.05f, 21.6f);

            Material matWood = ProceduralMeshFactory.CreateURPLitMaterial("Mat_MenuLog", new Color(0.24f, 0.14f, 0.08f), 0f, 0.18f);
            Material matEmber = ProceduralMeshFactory.CreateURPLitMaterial("Mat_MenuEmber", new Color(0.95f, 0.35f, 0.05f), 0.1f, 0.4f, null, null, new Color(2.6f, 0.72f, 0.12f));

            for (int i = 0; i < 4; i++)
            {
                ProceduralMeshFactory.CreatePart(
                    $"Log_{i}", menuCampfireProps.transform, PrimitiveType.Cylinder,
                    new Vector3(Mathf.Cos(i * 1.57f) * 0.22f, 0.08f, Mathf.Sin(i * 1.57f) * 0.22f),
                    new Vector3(0.14f, 0.42f, 0.14f),
                    Quaternion.Euler(72f, i * 45f, 12f),
                    matWood, keepCollider: false);
            }

            ProceduralMeshFactory.CreatePart(
                "EmberCore", menuCampfireProps.transform, PrimitiveType.Sphere,
                new Vector3(0f, 0.14f, 0f), new Vector3(0.32f, 0.22f, 0.32f), Quaternion.identity,
                matEmber, keepCollider: false);

            GameObject fireLightGo = new GameObject("FireLight");
            fireLightGo.transform.SetParent(menuCampfireProps.transform, false);
            fireLightGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            Light fl = fireLightGo.AddComponent<Light>();
            fl.type = LightType.Point;
            fl.color = new Color(1.0f, 0.52f, 0.18f);
            fl.intensity = 5.5f;
            fl.range = 10f;
        }

        // =====================================================================
        // ACTIONS
        // =====================================================================

        private void StartSoloJourney()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm != null && !nm.IsListening)
            {
                UnityTransport utp = nm.GetComponent<UnityTransport>();
                if (utp != null)
                {
                    utp.SetConnectionData("127.0.0.1", 7777);
                }

                if (nm.StartHost())
                {
                    SetMenuOpen(false);
                    return;
                }
            }

            // Fallback offline activation if NetworkManager is unavailable
            GameObject scenePlayer = GameObject.Find("Player");
            if (scenePlayer != null) scenePlayer.SetActive(true);
            SetMenuOpen(false);
        }

        private void UpdateCoopStatusText()
        {
            if (coopModal == null || !coopModal.activeSelf || coopStatusText == null) return;
            NetworkLobbyUI lobby = FindAnyObjectByType<NetworkLobbyUI>();
            if (lobby == null)
            {
                coopStatusText.text = "Không tìm thấy NetworkLobbyUI trong Scene.";
                return;
            }

            if (!string.IsNullOrEmpty(lobby.StatusMessage))
                coopStatusText.text = lobby.StatusMessage;
            else if (lobby.IsServicesReady)
                coopStatusText.text = "Sẵn sàng kết nối Unity Relay (Co-op tối đa 5 người).";
            else
                coopStatusText.text = "Đang khởi tạo dịch vụ mạng...";
        }

        private void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // =====================================================================
        // UI CONSTRUCTION (MATCHING SCREENSHOT 3)
        // =====================================================================

        private void BuildUI()
        {
            RailboundMenuTheme.EnsureEventSystem();
            menuCanvas = RailboundMenuTheme.CreateMenuCanvas("RailboundMainMenu_Canvas", 95);
            menuCanvas.transform.SetParent(transform, false);

            // Subtle left-side dark gradient vignette so text & buttons pop over the 3D scene
            RectTransform vignetteRt = RailboundMenuTheme.CreateRect(
                "LeftVignette", menuCanvas.transform,
                new Vector2(0f, 0f), new Vector2(0.45f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero);
            vignetteRt.offsetMin = Vector2.zero;
            vignetteRt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image vigImg = vignetteRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            vigImg.sprite = CreateLeftGradientSprite();
            vigImg.color = Color.white;
            vigImg.raycastTarget = false;

            // Top-Left Title: RAILBOUND / SURVIVAL
            RectTransform titleBox = RailboundMenuTheme.CreateRect(
                "TitleBlock", menuCanvas.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(68f, -54f), new Vector2(680f, 200f));

            RectTransform mainTitleRt = RailboundMenuTheme.CreateRect(
                "Title_RAILBOUND", titleBox,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(0f, 110f));
            TMP_Text mainTitle = RailboundMenuTheme.AddText(
                mainTitleRt, "Txt", "RAILBOUND", 86f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Color(0.84f, 0.67f, 0.44f, 1f),
                Vector2.zero, Vector2.zero);
            mainTitle.characterSpacing = 4f;
            mainTitle.outlineWidth = 0.28f;
            mainTitle.outlineColor = new Color32(18, 12, 10, 245);

            RectTransform subTitleRt = RailboundMenuTheme.CreateRect(
                "Title_SURVIVAL", titleBox,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(46f, -94f), new Vector2(-46f, 76f));
            TMP_Text subTitle = RailboundMenuTheme.AddText(
                subTitleRt, "Txt", "SURVIVAL", 54f, FontStyles.Bold | FontStyles.Italic,
                TextAlignmentOptions.Left, RailboundMenuTheme.CrimsonTitle,
                Vector2.zero, Vector2.zero);
            subTitle.characterSpacing = 8f;
            subTitle.outlineWidth = 0.26f;
            subTitle.outlineColor = new Color32(10, 4, 4, 245);

            // Left Stack of 5 Industrial Buttons
            (string title, string sub, UnityEngine.Events.UnityAction cb)[] items =
            {
                ("CHƠI NGAY", "Bắt đầu hành trình", StartSoloJourney),
                ("TÌM PHÒNG", "Chơi cùng đồng đội", () => { if (coopModal != null) coopModal.SetActive(true); }),
                ("KHO TRI THỨC", "Sổ tay sinh tồn", () => { if (knowledgeModal != null) knowledgeModal.SetActive(true); }),
                ("CÀI ĐẶT", "Settings", OpenSettings),
                ("THOÁT", "Exit", QuitGame)
            };

            float btnStartY = -310f;
            float btnStep = 122f;
            for (int i = 0; i < items.Length; i++)
            {
                RailboundMenuTheme.CreateIndustrialButton(
                    menuCanvas.transform,
                    $"MainBtn_{i}",
                    items[i].title,
                    items[i].sub,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(82f, btnStartY - i * btnStep),
                    new Vector2(390f, 104f),
                    items[i].cb);
            }

            // Bottom-Right Campaign Document Card: TÀI LIỆU CHIẾN DỊCH
            RectTransform cardRt = RailboundMenuTheme.CreateRect(
                "CampaignDocumentCard", menuCanvas.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-24f, 24f), new Vector2(280f, 200f));
            cardRt.localEulerAngles = new Vector3(0f, 0f, -3.5f);

            UnityEngine.UI.Image cardImg = cardRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            cardImg.sprite = RailboundMenuTheme.GetCampaignCardSprite();
            cardImg.color = Color.white;

            UnityEngine.UI.Button cardBtn = cardRt.gameObject.AddComponent<UnityEngine.UI.Button>();
            cardBtn.targetGraphic = cardImg;
            cardBtn.onClick.AddListener(() => { if (loreModal != null) loreModal.SetActive(true); });

            TMP_Text cardHeader = RailboundMenuTheme.AddText(
                cardRt, "CardTitle", "TÀI LIỆU\nCHIẾN DỊCH", 23f, FontStyles.Bold,
                TextAlignmentOptions.TopLeft, new Color(0.14f, 0.10f, 0.08f, 1f),
                new Vector2(54f, 80f), new Vector2(-16f, -20f));
            cardHeader.outlineWidth = 0f;

            TMP_Text cardSub = RailboundMenuTheme.AddText(
                cardRt, "CardSub", "Nhật ký đoàn tàu...", 16f, FontStyles.Italic,
                TextAlignmentOptions.TopLeft, new Color(0.24f, 0.18f, 0.13f, 1f),
                new Vector2(54f, 16f), new Vector2(-16f, -104f));
            cardSub.outlineWidth = 0f;

            BuildCoopModal(menuCanvas.transform);
            BuildKnowledgeModal(menuCanvas.transform);
            BuildSettingsModal(menuCanvas.transform);
            BuildLoreModal(menuCanvas.transform);
        }

        private void BuildCoopModal(Transform parent)
        {
            RectTransform rt = RailboundMenuTheme.CreateRect(
                "CoopLobbyModal", parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(600f, 520f));
            coopModal = rt.gameObject;
            UnityEngine.UI.Image bg = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = RailboundMenuTheme.GetSteelPanelSprite();
            bg.type = UnityEngine.UI.Image.Type.Sliced;

            RectTransform hdr = RailboundMenuTheme.CreateRect("Header", rt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(-24f, 70f));
            UnityEngine.UI.Image hdrImg = hdr.gameObject.AddComponent<UnityEngine.UI.Image>();
            hdrImg.sprite = RailboundMenuTheme.GetBrassHeaderSprite();
            hdrImg.type = UnityEngine.UI.Image.Type.Sliced;
            RailboundMenuTheme.AddText(hdr, "Title", "CHƠI CÙNG ĐỒNG ĐỘI (CO-OP)", 28f, FontStyles.Bold, TextAlignmentOptions.Center, RailboundMenuTheme.GoldText, Vector2.zero, Vector2.zero);

            RailboundMenuTheme.CreateIndustrialButton(
                rt, "BtnHost", "TẠO PHÒNG MỚI (HOST)", "Tối đa 5 người chơi qua Unity Relay",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -110f), new Vector2(440f, 92f),
                () =>
                {
                    NetworkLobbyUI lobby = FindAnyObjectByType<NetworkLobbyUI>();
                    if (lobby != null) lobby.StartHostFromMenu();
                });

            RectTransform codeLblRt = RailboundMenuTheme.CreateRect("CodeLabel", rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -222f), new Vector2(440f, 30f));
            RailboundMenuTheme.AddText(codeLblRt, "Txt", "HOẶC NHẬP MÃ PHÒNG (6 KÝ TỰ):", 18f, FontStyles.Bold, TextAlignmentOptions.Left, RailboundMenuTheme.WarmIvory, Vector2.zero, Vector2.zero);

            // TMP InputField for 6-character Join Code
            RectTransform inputRt = RailboundMenuTheme.CreateRect("JoinCodeInput", rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -258f), new Vector2(440f, 54f));
            UnityEngine.UI.Image inputBg = inputRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            inputBg.color = new Color(0.06f, 0.07f, 0.08f, 0.96f);

            RectTransform textArea = RailboundMenuTheme.CreateStretch("TextArea", inputRt, new Vector2(12f, 6f), new Vector2(-12f, -6f));
            TMP_Text inputText = RailboundMenuTheme.AddText(textArea, "Text", "", 26f, FontStyles.Bold, TextAlignmentOptions.Center, RailboundMenuTheme.GoldText, Vector2.zero, Vector2.zero);
            TMP_Text placeholder = RailboundMenuTheme.AddText(textArea, "Placeholder", "NHẬP MÃ PHÒNG...", 22f, FontStyles.Italic, TextAlignmentOptions.Center, new Color(0.5f, 0.48f, 0.44f, 0.7f), Vector2.zero, Vector2.zero);

            joinCodeField = inputRt.gameObject.AddComponent<TMP_InputField>();
            joinCodeField.textViewport = textArea;
            joinCodeField.textComponent = inputText;
            joinCodeField.placeholder = placeholder;
            joinCodeField.characterLimit = 6;
            joinCodeField.onValueChanged.AddListener(v =>
            {
                string up = (v ?? string.Empty).ToUpperInvariant();
                if (up != v) joinCodeField.text = up;
            });

            RailboundMenuTheme.CreateIndustrialButton(
                rt, "BtnJoin", "THAM GIA PHÒNG", null,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -328f), new Vector2(320f, 68f),
                () =>
                {
                    NetworkLobbyUI lobby = FindAnyObjectByType<NetworkLobbyUI>();
                    if (lobby != null && joinCodeField != null)
                        lobby.StartJoinFromMenu(joinCodeField.text);
                });

            RectTransform statusRt = RailboundMenuTheme.CreateRect("Status", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 86f), new Vector2(520f, 36f));
            coopStatusText = RailboundMenuTheme.AddText(statusRt, "Txt", "", 16f, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.68f, 0.88f, 0.96f), Vector2.zero, Vector2.zero);

            RailboundMenuTheme.CreateIndustrialButton(
                rt, "BtnClose", "QUAY LẠI", null,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 20f), new Vector2(240f, 54f),
                () => coopModal.SetActive(false));

            coopModal.SetActive(false);
        }

        private void BuildKnowledgeModal(Transform parent)
        {
            RectTransform rt = RailboundMenuTheme.CreateRect("MainKnowledgeModal", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 560f));
            knowledgeModal = rt.gameObject;
            UnityEngine.UI.Image bg = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = RailboundMenuTheme.GetSteelPanelSprite();
            bg.type = UnityEngine.UI.Image.Type.Sliced;

            RectTransform hdr = RailboundMenuTheme.CreateRect("Header", rt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(-24f, 68f));
            UnityEngine.UI.Image hdrImg = hdr.gameObject.AddComponent<UnityEngine.UI.Image>();
            hdrImg.sprite = RailboundMenuTheme.GetBrassHeaderSprite();
            hdrImg.type = UnityEngine.UI.Image.Type.Sliced;
            RailboundMenuTheme.AddText(hdr, "Title", "KHO TRI THỨC — SỔ TAY SINH TỒN", 28f, FontStyles.Bold, TextAlignmentOptions.Center, RailboundMenuTheme.GoldText, Vector2.zero, Vector2.zero);

            string body =
                "<b><color=#EDD090>ĐOÀN TÀU BỌC THÉP</color></b>\n" +
                "• Đầu tàu: Điều khiển cần gạt [T], van xả áp suất, lò đốt nhiên liệu & Bàn bản đồ.\n" +
                "• Toa chế tạo: Lò nung quặng sắt, Bàn rèn vũ khí/đạn, Giá sách mở khóa công nghệ.\n" +
                "• Đuôi tàu: Kho tiếp tế và Trạm nối toa mở rộng (15 Gỗ + 5 Quặng sắt).\n\n" +
                "<b><color=#EDD090>CHU KỲ NGÀY / ĐÊM TRĂNG MÁU</color></b>\n" +
                "• Ban ngày (06:00–18:00): Dừng tàu chặt gỗ, đào than, quặng sắt & tinh thể năng lượng.\n" +
                "• Ban đêm (18:00–06:00): Đóng ván gia cố cửa sổ, đặt chông gỗ & chống trả xác sống.\n\n" +
                "<b><color=#EDD090>PHÍM TẮT</color></b>\n" +
                "• WASD Di chuyển | Shift Chạy | Space Nhảy | E Tương tác | Tab Túi đồ | ESC Tạm dừng.";

            RailboundMenuTheme.AddText(rt, "Body", body, 19f, FontStyles.Normal, TextAlignmentOptions.TopLeft, RailboundMenuTheme.WarmIvory, new Vector2(46f, 96f), new Vector2(-46f, -94f));

            RailboundMenuTheme.CreateIndustrialButton(
                rt, "BtnClose", "ĐÓNG", null,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 24f), new Vector2(240f, 56f),
                () => knowledgeModal.SetActive(false));

            knowledgeModal.SetActive(false);
        }

        private void BuildSettingsModal(Transform parent)
        {
            RectTransform rt = RailboundMenuTheme.CreateRect("MainSettingsModal", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580f, 420f));
            settingsModal = rt.gameObject;
            UnityEngine.UI.Image bg = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = RailboundMenuTheme.GetSteelPanelSprite();
            bg.type = UnityEngine.UI.Image.Type.Sliced;

            RectTransform hdr = RailboundMenuTheme.CreateRect("Header", rt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(-24f, 68f));
            UnityEngine.UI.Image hdrImg = hdr.gameObject.AddComponent<UnityEngine.UI.Image>();
            hdrImg.sprite = RailboundMenuTheme.GetBrassHeaderSprite();
            hdrImg.type = UnityEngine.UI.Image.Type.Sliced;
            RailboundMenuTheme.AddText(hdr, "Title", "CÀI ĐẶT", 28f, FontStyles.Bold, TextAlignmentOptions.Center, RailboundMenuTheme.GoldText, Vector2.zero, Vector2.zero);

            volumeValText = BuildSlider(rt, "Âm lượng", -120f, 0f, 1f, PlayerPrefs.GetFloat("Settings_Volume", 1f), v =>
            {
                AudioListener.volume = v;
                PlayerPrefs.SetFloat("Settings_Volume", v);
                if (volumeValText != null) volumeValText.text = $"{Mathf.RoundToInt(v * 100f)}%";
            });

            sensValText = BuildSlider(rt, "Độ nhạy chuột", -210f, 0.25f, 2.5f, PlayerPrefs.GetFloat("Settings_Sensitivity", 1f), v =>
            {
                PlayerPrefs.SetFloat("Settings_Sensitivity", v);
                if (sensValText != null) sensValText.text = $"{v:0.00}x";
            });

            RailboundMenuTheme.CreateIndustrialButton(
                rt, "BtnSave", "LƯU & ĐÓNG", null,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(260f, 58f),
                () =>
                {
                    PlayerPrefs.Save();
                    settingsModal.SetActive(false);
                });

            settingsModal.SetActive(false);
        }

        private TMP_Text BuildSlider(
            Transform parent, string label, float yPos, float minVal, float maxVal, float initial,
            UnityEngine.Events.UnityAction<float> onChanged)
        {
            RectTransform row = RailboundMenuTheme.CreateRect($"Row_{label}", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, yPos), new Vector2(450f, 68f));
            RectTransform lblRt = RailboundMenuTheme.CreateRect("Label", row, new Vector2(0f, 1f), new Vector2(0.7f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 28f));
            RailboundMenuTheme.AddText(lblRt, "Txt", label, 20f, FontStyles.Bold, TextAlignmentOptions.Left, RailboundMenuTheme.WarmIvory, Vector2.zero, Vector2.zero);

            RectTransform valRt = RailboundMenuTheme.CreateRect("Val", row, new Vector2(0.7f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 28f));
            TMP_Text valText = RailboundMenuTheme.AddText(valRt, "Txt", "", 20f, FontStyles.Bold, TextAlignmentOptions.Right, RailboundMenuTheme.GoldText, Vector2.zero, Vector2.zero);

            RectTransform sRt = RailboundMenuTheme.CreateRect("Slider", row, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(0f, 26f));
            sRt.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0.06f, 0.07f, 0.08f, 0.95f);

            RectTransform fillArea = RailboundMenuTheme.CreateStretch("FillArea", sRt, new Vector2(6f, 6f), new Vector2(-6f, -6f));
            RectTransform fillRt = RailboundMenuTheme.CreateStretch("Fill", fillArea, Vector2.zero, Vector2.zero);
            fillRt.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0.78f, 0.56f, 0.22f, 1f);

            RectTransform handleArea = RailboundMenuTheme.CreateStretch("HandleArea", sRt, new Vector2(8f, 0f), new Vector2(-8f, 0f));
            RectTransform handleRt = RailboundMenuTheme.CreateRect("Handle", handleArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 30f));
            UnityEngine.UI.Image hImg = handleRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            hImg.color = RailboundMenuTheme.GoldText;

            UnityEngine.UI.Slider sl = sRt.gameObject.AddComponent<UnityEngine.UI.Slider>();
            sl.fillRect = fillRt;
            sl.handleRect = handleRt;
            sl.targetGraphic = hImg;
            sl.minValue = minVal;
            sl.maxValue = maxVal;
            sl.value = Mathf.Clamp(initial, minVal, maxVal);
            sl.onValueChanged.AddListener(onChanged);
            onChanged(sl.value);
            return valText;
        }

        private void BuildLoreModal(Transform parent)
        {
            RectTransform rt = RailboundMenuTheme.CreateRect("CampaignLoreModal", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 440f));
            loreModal = rt.gameObject;
            UnityEngine.UI.Image bg = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = RailboundMenuTheme.GetSteelPanelSprite();
            bg.type = UnityEngine.UI.Image.Type.Sliced;

            RectTransform hdr = RailboundMenuTheme.CreateRect("Header", rt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(-24f, 68f));
            UnityEngine.UI.Image hdrImg = hdr.gameObject.AddComponent<UnityEngine.UI.Image>();
            hdrImg.sprite = RailboundMenuTheme.GetBrassHeaderSprite();
            hdrImg.type = UnityEngine.UI.Image.Type.Sliced;
            RailboundMenuTheme.AddText(hdr, "Title", "TÀI LIỆU CHIẾN DỊCH", 28f, FontStyles.Bold, TextAlignmentOptions.Center, RailboundMenuTheme.GoldText, Vector2.zero, Vector2.zero);

            string lore =
                "<b><color=#EDD090>NHẬT KÝ ĐOÀN TÀU SỐ 09 — VÙNG CHẾT</color></b>\n\n" +
                "Đại dịch tinh thể ký sinh đỏ (<i>Huyết Thạch</i>) đã nhấn chìm vùng thung lũng thông vào màn sương vĩnh cửu. " +
                "Đoàn tàu bọc thép này là chuyến tàu cuối cùng mang lõi năng lượng hướng về thành trì nhân loại.\n\n" +
                "<b>Mục tiêu chiến dịch:</b>\n" +
                "• Vượt qua hành trình 5 ngày (4.500m) qua các điểm dừng bỏ hoang và trạm an toàn.\n" +
                "• Bảo vệ độ bền đầu tàu, gia cố toa xe và đánh bại Crimson Leviathan ở ga cuối.";

            RailboundMenuTheme.AddText(rt, "Body", lore, 19f, FontStyles.Normal, TextAlignmentOptions.TopLeft, RailboundMenuTheme.WarmIvory, new Vector2(46f, 92f), new Vector2(-46f, -96f));

            RailboundMenuTheme.CreateIndustrialButton(
                rt, "BtnClose", "ĐÓNG NHẬT KÝ", null,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 24f), new Vector2(260f, 56f),
                () => loreModal.SetActive(false));

            loreModal.SetActive(false);
        }

        private void OpenSettings()
        {
            if (settingsModal != null) settingsModal.SetActive(true);
        }

        private static Sprite CreateLeftGradientSprite()
        {
            const int w = 64, h = 4;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];
            for (int x = 0; x < w; x++)
            {
                float t = 1f - (x / (float)(w - 1));
                float a = Mathf.Pow(t, 1.35f) * 0.78f;
                Color c = new Color(0.02f, 0.03f, 0.04f, a);
                for (int y = 0; y < h; y++)
                    px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
