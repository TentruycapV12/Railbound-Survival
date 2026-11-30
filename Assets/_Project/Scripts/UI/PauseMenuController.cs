using System;
using System.IO;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Player;
using TrainSimulator.Train;

namespace TrainSimulator.UI
{
    /// <summary>
    /// In-game Pause Menu toggled by [ESC] (TẠM DỪNG [ESC]) matching the industrial riveted steel
    /// layout: TIẾP TỤC, LƯU TIẾN TRÌNH, SỔ TAY TRI THỨC, CÀI ĐẶT, RỜI PHÒNG, THOÁT GAME.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class PauseMenuController : MonoBehaviour
    {
        public static PauseMenuController Instance { get; private set; }

        private Canvas pauseCanvas;
        private GameObject mainPanel;
        private GameObject settingsModal;
        private GameObject knowledgeModal;
        private TMP_Text statusToastText;

        private UnityEngine.UI.Slider volumeSlider;
        private TMP_Text volumeValText;
        private UnityEngine.UI.Slider sensSlider;
        private TMP_Text sensValText;

        private bool isPaused = false;
        private bool otherUiWasOpenLastFrame = false;

        public bool IsPaused => isPaused;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureExists()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("RailboundPauseMenu");
            go.AddComponent<PauseMenuController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += HandleSceneLoaded;
            BuildUI();
            ApplySavedSettings();
            SetPaused(false, force: true);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                Instance = null;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Time.timeScale = 1f;
            SetPaused(false, force: true);
            TrainVisualRebuilder.UpgradeSceneTrainIfNeeded();
            TrainSimulator.World.ResourceModelBuilder.UpgradeAllSceneResourceNodes();
            RailboundHUDBridge.AttachToScene();
            MainMenuController.EnsureExists();
        }

        private void Update()
        {
            bool inMainMenu = MainMenuController.Instance != null && MainMenuController.Instance.IsOpen;
            bool isGameOver = GameManager.Instance != null && GameManager.Instance.IsGameOver;
            bool inLobby = NetSession.IsInLobby && (MainMenuController.Instance == null || MainMenuController.Instance.IsOpen);

            if (inMainMenu || isGameOver || inLobby)
            {
                if (isPaused) SetPaused(false);
                otherUiWasOpenLastFrame = false;
                return;
            }

            bool otherUiOpenNow = GameManager.Instance != null && GameManager.Instance.IsUIOpen && !isPaused;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (isPaused)
                {
                    if (settingsModal != null && settingsModal.activeSelf)
                    {
                        settingsModal.SetActive(false);
                    }
                    else if (knowledgeModal != null && knowledgeModal.activeSelf)
                    {
                        knowledgeModal.SetActive(false);
                    }
                    else
                    {
                        SetPaused(false);
                    }
                }
                else if (!otherUiOpenNow && !otherUiWasOpenLastFrame)
                {
                    SetPaused(true);
                }
            }

            otherUiWasOpenLastFrame = otherUiOpenNow;
        }

        public void SetPaused(bool paused, bool force = false)
        {
            if (!force && isPaused == paused) return;
            isPaused = paused;

            if (pauseCanvas != null)
                pauseCanvas.gameObject.SetActive(isPaused);

            if (mainPanel != null) mainPanel.SetActive(true);
            if (settingsModal != null) settingsModal.SetActive(false);
            if (knowledgeModal != null) knowledgeModal.SetActive(false);
            if (statusToastText != null) statusToastText.text = string.Empty;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetUIOpen(isPaused);
            }
            else
            {
                Cursor.lockState = isPaused ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = isPaused;
            }

            if (!NetSession.IsOnline)
            {
                Time.timeScale = isPaused ? 0f : 1f;
            }
            else
            {
                Time.timeScale = 1f;
            }
        }

        private void BuildUI()
        {
            RailboundMenuTheme.EnsureEventSystem();
            pauseCanvas = RailboundMenuTheme.CreateMenuCanvas("RailboundPauseMenu_Canvas", 120);
            pauseCanvas.transform.SetParent(transform, false);

            // Subtle dark dim backdrop
            RectTransform dimRt = RailboundMenuTheme.CreateStretch("Backdrop", pauseCanvas.transform, Vector2.zero, Vector2.zero);
            UnityEngine.UI.Image dimImg = dimRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            dimImg.color = new Color(0.02f, 0.02f, 0.03f, 0.68f);

            // Center Industrial Steel Panel matching Screenshot 2
            RectTransform panelRt = RailboundMenuTheme.CreateRect(
                "PausePanel", pauseCanvas.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(540f, 700f));
            mainPanel = panelRt.gameObject;

            UnityEngine.UI.Image panelImg = panelRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            panelImg.sprite = RailboundMenuTheme.GetSteelPanelSprite();
            panelImg.type = UnityEngine.UI.Image.Type.Sliced;
            panelImg.color = Color.white;

            // Header bar: TẠM DỪNG [ESC]
            RectTransform headerRt = RailboundMenuTheme.CreateRect(
                "HeaderPlate", panelRt,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(-24f, 78f));
            UnityEngine.UI.Image headerImg = headerRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            headerImg.sprite = RailboundMenuTheme.GetBrassHeaderSprite();
            headerImg.type = UnityEngine.UI.Image.Type.Sliced;
            headerImg.color = Color.white;

            RailboundMenuTheme.AddText(
                headerRt, "HeaderText", "TẠM DỪNG [ESC]", 34f, FontStyles.Bold,
                TextAlignmentOptions.Center, RailboundMenuTheme.GoldText,
                new Vector2(16f, 6f), new Vector2(-16f, -6f));

            // 6 Vertical Menu Buttons
            string[] labels =
            {
                "TIẾP TỤC",
                "LƯU TIẾN TRÌNH",
                "SỔ TAY TRI THỨC",
                "CÀI ĐẶT",
                "RỜI PHÒNG",
                "THOÁT GAME"
            };
            UnityEngine.Events.UnityAction[] actions =
            {
                () => SetPaused(false),
                SaveProgress,
                () => { if (knowledgeModal != null) knowledgeModal.SetActive(true); },
                OpenSettings,
                LeaveRoomToMainMenu,
                QuitGame
            };

            float startY = -124f;
            float spacing = 82f;
            for (int i = 0; i < labels.Length; i++)
            {
                RailboundMenuTheme.CreateIndustrialButton(
                    panelRt,
                    $"Btn_{i}",
                    labels[i],
                    null,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, startY - i * spacing),
                    new Vector2(360f, 68f),
                    actions[i]);
            }

            // Toast line + Footer hint
            RectTransform toastRt = RailboundMenuTheme.CreateRect(
                "ToastArea", panelRt,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 44f), new Vector2(460f, 30f));
            statusToastText = RailboundMenuTheme.AddText(
                toastRt, "ToastText", string.Empty, 16f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Color(0.56f, 0.92f, 0.62f),
                Vector2.zero, Vector2.zero);

            RectTransform footerRt = RailboundMenuTheme.CreateRect(
                "FooterArea", panelRt,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(360f, 28f));
            RailboundMenuTheme.AddText(
                footerRt, "FooterText", "[ESC] Đóng Menu", 18f, FontStyles.Normal,
                TextAlignmentOptions.Center, RailboundMenuTheme.MutedSubtext,
                Vector2.zero, Vector2.zero);

            BuildSettingsModal(pauseCanvas.transform);
            BuildKnowledgeModal(pauseCanvas.transform);
        }

        private void BuildSettingsModal(Transform parent)
        {
            RectTransform modalRt = RailboundMenuTheme.CreateRect(
                "SettingsModal", parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(580f, 440f));
            settingsModal = modalRt.gameObject;
            UnityEngine.UI.Image bg = modalRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = RailboundMenuTheme.GetSteelPanelSprite();
            bg.type = UnityEngine.UI.Image.Type.Sliced;

            RectTransform hdr = RailboundMenuTheme.CreateRect(
                "Header", modalRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(-24f, 68f));
            UnityEngine.UI.Image hdrImg = hdr.gameObject.AddComponent<UnityEngine.UI.Image>();
            hdrImg.sprite = RailboundMenuTheme.GetBrassHeaderSprite();
            hdrImg.type = UnityEngine.UI.Image.Type.Sliced;
            RailboundMenuTheme.AddText(hdr, "Title", "CÀI ĐẶT", 30f, FontStyles.Bold, TextAlignmentOptions.Center, RailboundMenuTheme.GoldText, Vector2.zero, Vector2.zero);

            (volumeSlider, volumeValText) = CreateSettingRow(modalRt, "Âm lượng tổng", -125f, 0f, 1f, PlayerPrefs.GetFloat("Settings_Volume", 1f), val =>
            {
                AudioListener.volume = val;
                PlayerPrefs.SetFloat("Settings_Volume", val);
                if (volumeValText != null) volumeValText.text = $"{Mathf.RoundToInt(val * 100f)}%";
            });

            (sensSlider, sensValText) = CreateSettingRow(modalRt, "Độ nhạy chuột", -215f, 0.25f, 2.5f, PlayerPrefs.GetFloat("Settings_Sensitivity", 1f), val =>
            {
                PlayerPrefs.SetFloat("Settings_Sensitivity", val);
                if (sensValText != null) sensValText.text = $"{val:0.00}x";
            });

            RailboundMenuTheme.CreateIndustrialButton(
                modalRt, "BtnBack", "LƯU & QUAY LẠI", null,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 34f), new Vector2(280f, 62f),
                () =>
                {
                    PlayerPrefs.Save();
                    settingsModal.SetActive(false);
                });

            settingsModal.SetActive(false);
        }

        private (UnityEngine.UI.Slider, TMP_Text) CreateSettingRow(
            Transform parent, string label, float yPos, float minVal, float maxVal, float initial,
            UnityEngine.Events.UnityAction<float> onChanged)
        {
            RectTransform row = RailboundMenuTheme.CreateRect(
                $"Row_{label}", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, yPos), new Vector2(460f, 70f));

            RectTransform lblRt = RailboundMenuTheme.CreateRect("Label", row, new Vector2(0f, 1f), new Vector2(0.75f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 28f));
            RailboundMenuTheme.AddText(lblRt, "Txt", label, 20f, FontStyles.Bold, TextAlignmentOptions.Left, RailboundMenuTheme.WarmIvory, Vector2.zero, Vector2.zero);

            RectTransform valRt = RailboundMenuTheme.CreateRect("Value", row, new Vector2(0.75f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 28f));
            TMP_Text valText = RailboundMenuTheme.AddText(valRt, "Txt", "", 20f, FontStyles.Bold, TextAlignmentOptions.Right, RailboundMenuTheme.GoldText, Vector2.zero, Vector2.zero);

            RectTransform sliderRt = RailboundMenuTheme.CreateRect("Slider", row, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(0f, 26f));
            UnityEngine.UI.Image trackBg = sliderRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            trackBg.color = new Color(0.06f, 0.07f, 0.08f, 0.95f);

            RectTransform fillArea = RailboundMenuTheme.CreateStretch("FillArea", sliderRt, new Vector2(6f, 6f), new Vector2(-6f, -6f));
            RectTransform fillRt = RailboundMenuTheme.CreateStretch("Fill", fillArea, Vector2.zero, Vector2.zero);
            fillRt.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0.78f, 0.56f, 0.22f, 1f);

            RectTransform handleArea = RailboundMenuTheme.CreateStretch("HandleArea", sliderRt, new Vector2(8f, 0f), new Vector2(-8f, 0f));
            RectTransform handleRt = RailboundMenuTheme.CreateRect("Handle", handleArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 30f));
            UnityEngine.UI.Image handleImg = handleRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            handleImg.color = RailboundMenuTheme.GoldText;

            UnityEngine.UI.Slider slider = sliderRt.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImg;
            slider.minValue = minVal;
            slider.maxValue = maxVal;
            slider.value = Mathf.Clamp(initial, minVal, maxVal);
            slider.onValueChanged.AddListener(onChanged);
            onChanged(slider.value);

            return (slider, valText);
        }

        private void BuildKnowledgeModal(Transform parent)
        {
            RectTransform modalRt = RailboundMenuTheme.CreateRect(
                "KnowledgeModal", parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(680f, 560f));
            knowledgeModal = modalRt.gameObject;
            UnityEngine.UI.Image bg = modalRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = RailboundMenuTheme.GetSteelPanelSprite();
            bg.type = UnityEngine.UI.Image.Type.Sliced;

            RectTransform hdr = RailboundMenuTheme.CreateRect(
                "Header", modalRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(-24f, 68f));
            UnityEngine.UI.Image hdrImg = hdr.gameObject.AddComponent<UnityEngine.UI.Image>();
            hdrImg.sprite = RailboundMenuTheme.GetBrassHeaderSprite();
            hdrImg.type = UnityEngine.UI.Image.Type.Sliced;
            RailboundMenuTheme.AddText(hdr, "Title", "SỔ TAY TRI THỨC", 30f, FontStyles.Bold, TextAlignmentOptions.Center, RailboundMenuTheme.GoldText, Vector2.zero, Vector2.zero);

            string body =
                "<b><color=#EDD090>1. VẬN HÀNH ĐOÀN TÀU</color></b>\n" +
                "• [T] hoặc Cần gạt buồng lái: Chuyển tốc độ (Dừng / Chậm / Tối đa).\n" +
                "• Nạp Gỗ (+5), Than (+15), Huyết Tinh Thạch (+35) vào Lò đốt.\n" +
                "• Giữ Áp suất ở mức 60–85; vượt 95 quá 10 giây sẽ nổ ống hơi!\n\n" +
                "<b><color=#EDD090>2. SINH TỒN & CHIẾN ĐẤU</color></b>\n" +
                "• [1–4] Chọn Rìu, Cuốc, Búa sửa chữa, Đèn pin / Shotgun. [L] Bật/tắt đèn.\n" +
                "• [Tab / I] Mở Túi đồ & Chế tạo. [F] Ăn thức ăn. [H] Dùng thuốc.\n" +
                "• Dùng Búa [Chuột trái] sửa tàu & đóng ván cửa sổ; [Chuột phải] đặt chông.\n\n" +
                "<b><color=#EDD090>3. ĐÊM TRĂNG MÁU (18:00 – 06:00)</color></b>\n" +
                "• Đứng gần đèn dầu hoặc bếp lò trên tàu để hồi Tinh thần (Sanity).\n" +
                "• Sống sót qua 5 ngày để tới ga cuối đối đầu Crimson Leviathan.";

            RailboundMenuTheme.AddText(
                modalRt, "BodyText", body, 19f, FontStyles.Normal,
                TextAlignmentOptions.TopLeft, RailboundMenuTheme.WarmIvory,
                new Vector2(44f, 100f), new Vector2(-44f, -96f));

            RailboundMenuTheme.CreateIndustrialButton(
                modalRt, "BtnClose", "ĐÓNG SỔ TAY", null,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(260f, 58f),
                () => knowledgeModal.SetActive(false));

            knowledgeModal.SetActive(false);
        }

        private void OpenSettings()
        {
            if (settingsModal == null) return;
            if (volumeSlider != null) volumeSlider.value = PlayerPrefs.GetFloat("Settings_Volume", 1f);
            if (sensSlider != null) sensSlider.value = PlayerPrefs.GetFloat("Settings_Sensitivity", 1f);
            settingsModal.SetActive(true);
        }

        private void ApplySavedSettings()
        {
            AudioListener.volume = PlayerPrefs.GetFloat("Settings_Volume", 1f);
        }

        [Serializable]
        private struct SaveSnapshot
        {
            public int day;
            public float trainZ;
            public float fuel;
            public float pressure;
            public float durability;
            public string savedAt;
        }

        private void SaveProgress()
        {
            TimeManager tm = FindAnyObjectByType<TimeManager>();
            TrainController tc = FindAnyObjectByType<TrainController>();
            TrainStats ts = tc != null ? tc.Stats : FindAnyObjectByType<TrainStats>();

            SaveSnapshot snap = new SaveSnapshot
            {
                day = tm != null ? tm.CurrentDay : 1,
                trainZ = tc != null ? tc.transform.position.z : 0f,
                fuel = ts != null ? ts.Fuel : 45f,
                pressure = ts != null ? ts.Pressure : 35f,
                durability = ts != null ? ts.Durability : 1000f,
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };

            string path = Path.Combine(Application.persistentDataPath, "railbound_save.json");
            File.WriteAllText(path, JsonUtility.ToJson(snap, true));

            string msg = $"Đã lưu tiến trình (Ngày {snap.day}/5 — {snap.trainZ:0}m)";
            if (statusToastText != null) statusToastText.text = msg;
            EventBus.RaiseNotification(msg);
        }

        private void LeaveRoomToMainMenu()
        {
            Time.timeScale = 1f;
            SetPaused(false);

            NetworkManager nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
            {
                nm.Shutdown();
            }

            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void QuitGame()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
