using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Karhutla
{
    /// <summary>
    /// Sistem Main Menu, Pause Menu (Esc), dan Settings Menu prosedural (UIFactory).
    /// Tidak memerlukan prefab/aset eksternal.
    ///
    /// - Main Menu: Continue (aktif jika GameSaveSystem.HasSave), New Game, Settings, Quit.
    /// - Pause Menu (Esc saat gameplay bebas): Resume, Save Game, Load Game, Settings, Return to Main Menu.
    /// - Settings Menu: Master/BGM/SFX Volume, Sensitivitas Kamera, Invert Y, Mouse Look, Fullscreen, Kualitas Grafis.
    /// </summary>
    public class GameMenuUI : MonoBehaviour
    {
        public static GameMenuUI Instance { get; private set; }

        [Header("Opsi Main Menu")]
        public bool showMainMenuOnStart = true;

        private enum MenuPage { None, MainMenu, PauseMenu, Settings }
        private MenuPage currentPage = MenuPage.None;
        private MenuPage returnPage = MenuPage.MainMenu;

        private static bool skipMainMenuOnce = false;

        public bool IsMenuOpen => currentPage != MenuPage.None;

        private GameObject overlayPanel;
        private GameObject mainMenuBox;
        private GameObject pauseMenuBox;
        private GameObject settingsBox;

        private Button btnContinue;
        private Text continueLabel;
        private Button btnPauseLoad;
        private Text pauseLoadLabel;
        private Text pauseStatusText;

        // Settings labels
        private Text masterValText;
        private Text bgmValText;
        private Text sfxValText;
        private Text sensValText;
        private Text invertYBtnText;
        private Text mouseLookBtnText;
        private Text fullscreenBtnText;
        private Text qualityBtnText;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            GameSettings.EnsureLoaded();
            BuildUI();

            if (showMainMenuOnStart && !skipMainMenuOnce)
            {
                OpenMainMenu();
            }
            else
            {
                skipMainMenuOnce = false;
                CloseAllMenus();
            }
        }

        private void OnDestroy()
        {
            if (Time.timeScale == 0f) Time.timeScale = 1f;
            if (Instance == this) Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            skipMainMenuOnce = false;
        }

        private void Update()
        {
            if (GameInput.EscapePressed)
            {
                if (currentPage == MenuPage.Settings)
                {
                    AudioManager.Instance?.PlayUiClick();
                    if (returnPage == MenuPage.MainMenu) OpenMainMenu();
                    else OpenPauseMenu();
                    return;
                }

                if (currentPage == MenuPage.PauseMenu)
                {
                    AudioManager.Instance?.PlayUiClick();
                    CloseAllMenus();
                    return;
                }
            }

            if (currentPage == MenuPage.None && GameInput.PausePressed && CanOpenPauseMenu())
            {
                AudioManager.Instance?.PlayUiClick();
                OpenPauseMenu();
            }
        }

        private bool CanOpenPauseMenu()
        {
            if (GameState.InputLocked) return false;
            if (Time.frameCount == GameState.LockChangedFrame) return false;
            if (!MenuScreenRegistry.IsFree(null)) return false;
            if (DialogueManager.Instance != null && DialogueManager.Instance.IsActive) return false;
            if (TimeActivityManager.Instance != null && TimeActivityManager.Instance.IsPending) return false;
            if (ModalManager.Instance != null && ModalManager.Instance.IsOpen) return false;
            if (EndingManager.Instance != null && EndingManager.Instance.IsEndingActive) return false;
            return true;
        }

        // ================= Navigasi Menu =================

        public void OpenMainMenu()
        {
            currentPage = MenuPage.MainMenu;
            returnPage = MenuPage.MainMenu;
            overlayPanel.SetActive(true);
            mainMenuBox.SetActive(true);
            pauseMenuBox.SetActive(false);
            settingsBox.SetActive(false);

            bool hasSave = GameSaveSystem.HasSave;
            btnContinue.interactable = hasSave;
            continueLabel.text = hasSave ? "Lanjutkan Permainan (Continue)" : "Lanjutkan (Belum Ada Save)";
            continueLabel.color = hasSave ? Color.white : new Color(0.6f, 0.6f, 0.6f);

            Time.timeScale = 0f;
            GameState.SetInputLocked(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void OpenPauseMenu()
        {
            currentPage = MenuPage.PauseMenu;
            returnPage = MenuPage.PauseMenu;
            overlayPanel.SetActive(true);
            mainMenuBox.SetActive(false);
            pauseMenuBox.SetActive(true);
            settingsBox.SetActive(false);

            bool hasSave = GameSaveSystem.HasSave;
            btnPauseLoad.interactable = hasSave;
            pauseLoadLabel.color = hasSave ? Color.white : new Color(0.6f, 0.6f, 0.6f);
            if (pauseStatusText != null)
            {
                var tm = TimeManager.Instance;
                pauseStatusText.text = tm != null ? ("Hari " + tm.Day + "  •  " + tm.Period) : "Permainan Dijeda";
            }

            Time.timeScale = 0f;
            GameState.SetInputLocked(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void OpenSettings()
        {
            returnPage = currentPage == MenuPage.MainMenu ? MenuPage.MainMenu : MenuPage.PauseMenu;
            currentPage = MenuPage.Settings;
            overlayPanel.SetActive(true);
            mainMenuBox.SetActive(false);
            pauseMenuBox.SetActive(false);
            settingsBox.SetActive(true);
            RefreshSettingsLabels();
        }

        public void CloseAllMenus()
        {
            currentPage = MenuPage.None;
            if (overlayPanel != null) overlayPanel.SetActive(false);
            Time.timeScale = 1f;
            GameState.SetInputLocked(false);
            GameSettings.Apply();
        }

        // ================= Aksi Tombol =================

        private void OnContinueClicked()
        {
            AudioManager.Instance?.PlayUiClick();
            if (!GameSaveSystem.HasSave) return;
            if (GameSaveSystem.Instance != null) GameSaveSystem.Instance.Load(false);
            CloseAllMenus();
        }

        private void OnNewGameClicked()
        {
            AudioManager.Instance?.PlayUiClick();
            GameSaveSystem.ClearSavedData();
            skipMainMenuOnce = true;
            Time.timeScale = 1f;
            GameState.SetInputLocked(false);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void OnSaveClicked()
        {
            AudioManager.Instance?.PlayUiClick();
            if (GameSaveSystem.Instance != null) GameSaveSystem.Instance.Save(false);
            bool hasSave = GameSaveSystem.HasSave;
            btnPauseLoad.interactable = hasSave;
            pauseLoadLabel.color = hasSave ? Color.white : new Color(0.6f, 0.6f, 0.6f);
        }

        private void OnLoadClicked()
        {
            AudioManager.Instance?.PlayUiClick();
            if (!GameSaveSystem.HasSave) return;
            if (GameSaveSystem.Instance != null) GameSaveSystem.Instance.Load(false);
            CloseAllMenus();
        }

        private void OnQuitClicked()
        {
            AudioManager.Instance?.PlayUiClick();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ================= Pembuatan UI Prosedural =================

        private void BuildUI()
        {
            var canvasRt = UIFactory.Canvas.transform;
            var overlayRt = UIFactory.CreatePanel(canvasRt, "GameMenuOverlay", new Color(0.03f, 0.04f, 0.06f, 0.88f));
            UIFactory.Stretch(overlayRt, 0f, 0f, 0f, 0f);
            overlayRt.GetComponent<Image>().raycastTarget = true;
            overlayPanel = overlayRt.gameObject;

            BuildMainMenuBox(overlayRt);
            BuildPauseMenuBox(overlayRt);
            BuildSettingsBox(overlayRt);
        }

        private void BuildMainMenuBox(Transform parent)
        {
            var box = UIFactory.CreatePanel(parent, "MainMenuBox", new Color(0.08f, 0.11f, 0.15f, 0.96f));
            UIFactory.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 520f));
            mainMenuBox = box.gameObject;

            var title = UIFactory.CreateText(box, "Title", 42, TextAnchor.UpperCenter, new Color(1f, 0.82f, 0.35f));
            title.fontStyle = FontStyle.Bold;
            title.text = "KARHUTLA";
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -35f), new Vector2(500f, 55f));

            var sub = UIFactory.CreateText(box, "Subtitle", 19, TextAnchor.UpperCenter, new Color(0.78f, 0.86f, 0.94f));
            sub.text = "Simulasi Kehidupan Desa & Bertahan Hidup";
            UIFactory.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(500f, 34f));

            btnContinue = UIFactory.CreateButton(box, "BtnContinue", "Lanjutkan Permainan", new Color(0.18f, 0.45f, 0.32f), 22, OnContinueClicked);
            UIFactory.Place(btnContinue.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(400f, 56f));
            continueLabel = btnContinue.GetComponentInChildren<Text>();

            var btnNew = UIFactory.CreateButton(box, "BtnNewGame", "Permainan Baru (New Game)", new Color(0.22f, 0.35f, 0.55f), 22, OnNewGameClicked);
            UIFactory.Place(btnNew.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -242f), new Vector2(400f, 56f));

            var btnSet = UIFactory.CreateButton(box, "BtnSettings", "Pengaturan (Settings)", new Color(0.28f, 0.30f, 0.36f), 22, () => { AudioManager.Instance?.PlayUiClick(); OpenSettings(); });
            UIFactory.Place(btnSet.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -314f), new Vector2(400f, 56f));

            var btnQuit = UIFactory.CreateButton(box, "BtnQuit", "Keluar (Quit)", new Color(0.52f, 0.20f, 0.20f), 22, OnQuitClicked);
            UIFactory.Place(btnQuit.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -386f), new Vector2(400f, 56f));

            var foot = UIFactory.CreateText(box, "Footer", 15, TextAnchor.LowerCenter, new Color(0.7f, 0.7f, 0.7f));
            foot.text = "Klik tombol untuk memilih. Tekan [Esc] saat bermain untuk Pause Menu.";
            UIFactory.Place(foot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(500f, 30f));
        }

        private void BuildPauseMenuBox(Transform parent)
        {
            var box = UIFactory.CreatePanel(parent, "PauseMenuBox", new Color(0.08f, 0.11f, 0.15f, 0.96f));
            UIFactory.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 540f));
            pauseMenuBox = box.gameObject;

            var title = UIFactory.CreateText(box, "Title", 34, TextAnchor.UpperCenter, new Color(1f, 0.85f, 0.35f));
            title.fontStyle = FontStyle.Bold;
            title.text = "JEDA PERMAINAN";
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(460f, 45f));

            pauseStatusText = UIFactory.CreateText(box, "Status", 18, TextAnchor.UpperCenter, new Color(0.8f, 0.88f, 0.96f));
            UIFactory.Place(pauseStatusText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -75f), new Vector2(460f, 30f));

            var btnResume = UIFactory.CreateButton(box, "BtnResume", "Lanjutkan (Resume)", new Color(0.18f, 0.48f, 0.30f), 22, () => { AudioManager.Instance?.PlayUiClick(); CloseAllMenus(); });
            UIFactory.Place(btnResume.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -135f), new Vector2(380f, 52f));

            var btnSave = UIFactory.CreateButton(box, "BtnSave", "Simpan Permainan (Save)", new Color(0.22f, 0.36f, 0.56f), 22, OnSaveClicked);
            UIFactory.Place(btnSave.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(380f, 52f));

            btnPauseLoad = UIFactory.CreateButton(box, "BtnLoad", "Muat Permainan (Load)", new Color(0.22f, 0.36f, 0.56f), 22, OnLoadClicked);
            UIFactory.Place(btnPauseLoad.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -265f), new Vector2(380f, 52f));
            pauseLoadLabel = btnPauseLoad.GetComponentInChildren<Text>();

            var btnSet = UIFactory.CreateButton(box, "BtnSettings", "Pengaturan (Settings)", new Color(0.28f, 0.30f, 0.36f), 22, () => { AudioManager.Instance?.PlayUiClick(); OpenSettings(); });
            UIFactory.Place(btnSet.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(380f, 52f));

            var btnMain = UIFactory.CreateButton(box, "BtnMainMenu", "Kembali ke Menu Utama", new Color(0.52f, 0.22f, 0.22f), 22, () => { AudioManager.Instance?.PlayUiClick(); OpenMainMenu(); });
            UIFactory.Place(btnMain.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -395f), new Vector2(380f, 52f));

            var foot = UIFactory.CreateText(box, "Footer", 15, TextAnchor.LowerCenter, new Color(0.75f, 0.75f, 0.75f));
            foot.text = "Tekan [Esc] untuk kembali bermain.";
            UIFactory.Place(foot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(460f, 28f));
        }

        private void BuildSettingsBox(Transform parent)
        {
            var box = UIFactory.CreatePanel(parent, "SettingsBox", new Color(0.08f, 0.11f, 0.15f, 0.97f));
            UIFactory.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 600f));
            settingsBox = box.gameObject;

            var title = UIFactory.CreateText(box, "Title", 32, TextAnchor.UpperCenter, new Color(1f, 0.85f, 0.35f));
            title.fontStyle = FontStyle.Bold;
            title.text = "PENGATURAN (SETTINGS)";
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(600f, 44f));

            float y = -95f;
            float step = -56f;

            masterValText = CreateStepRow(box, "Volume Master", y,
                () => { GameSettings.SetMasterVolume(GameSettings.MasterVolume - 0.1f); RefreshSettingsLabels(); },
                () => { GameSettings.SetMasterVolume(GameSettings.MasterVolume + 0.1f); RefreshSettingsLabels(); });
            y += step;

            bgmValText = CreateStepRow(box, "Volume Musik (BGM)", y,
                () => { GameSettings.SetBgmVolume(GameSettings.BgmVolume - 0.1f); RefreshSettingsLabels(); },
                () => { GameSettings.SetBgmVolume(GameSettings.BgmVolume + 0.1f); RefreshSettingsLabels(); });
            y += step;

            sfxValText = CreateStepRow(box, "Volume Efek (SFX)", y,
                () => { GameSettings.SetSfxVolume(GameSettings.SfxVolume - 0.1f); RefreshSettingsLabels(); },
                () => { GameSettings.SetSfxVolume(GameSettings.SfxVolume + 0.1f); RefreshSettingsLabels(); });
            y += step;

            sensValText = CreateStepRow(box, "Sensitivitas Kamera", y,
                () => { GameSettings.SetCameraSensitivity(GameSettings.CameraSensitivity - 0.03f); RefreshSettingsLabels(); },
                () => { GameSettings.SetCameraSensitivity(GameSettings.CameraSensitivity + 0.03f); RefreshSettingsLabels(); });
            y += step;

            invertYBtnText = CreateToggleRow(box, "Balik Sumbu Y Kamera", y,
                () => { GameSettings.SetInvertY(!GameSettings.InvertY); RefreshSettingsLabels(); });
            y += step;

            mouseLookBtnText = CreateToggleRow(box, "Putar Kamera dengan Mouse", y,
                () => { GameSettings.SetMouseLook(!GameSettings.MouseLook); RefreshSettingsLabels(); });
            y += step;

            fullscreenBtnText = CreateToggleRow(box, "Mode Layar Penuh", y,
                () => { GameSettings.ToggleFullscreen(); RefreshSettingsLabels(); });
            y += step;

            qualityBtnText = CreateToggleRow(box, "Kualitas Grafis", y,
                () =>
                {
                    int len = Mathf.Max(1, QualitySettings.names.Length);
                    GameSettings.SetQualityLevel((GameSettings.QualityLevel + 1) % len);
                    RefreshSettingsLabels();
                });

            var btnBack = UIFactory.CreateButton(box, "BtnBack", "Kembali", new Color(0.25f, 0.35f, 0.50f), 22, () =>
            {
                AudioManager.Instance?.PlayUiClick();
                if (returnPage == MenuPage.MainMenu) OpenMainMenu();
                else OpenPauseMenu();
            });
            UIFactory.Place(btnBack.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(260f, 48f));
        }

        private Text CreateStepRow(Transform parent, string label, float yPos, UnityEngine.Events.UnityAction onMinus, UnityEngine.Events.UnityAction onPlus)
        {
            var lbl = UIFactory.CreateText(parent, "Lbl_" + label, 20, TextAnchor.MiddleLeft, Color.white);
            lbl.text = label;
            UIFactory.Place(lbl.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(40f, yPos), new Vector2(280f, 40f));

            var minus = UIFactory.CreateButton(parent, "Minus_" + label, "-", new Color(0.28f, 0.30f, 0.35f), 22, () => { AudioManager.Instance?.PlayUiClick(); onMinus(); });
            UIFactory.Place(minus.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-210f, yPos), new Vector2(46f, 38f));

            var val = UIFactory.CreateText(parent, "Val_" + label, 20, TextAnchor.MiddleCenter, new Color(0.8f, 0.95f, 1f));
            UIFactory.Place(val.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-95f, yPos), new Vector2(110f, 38f));

            var plus = UIFactory.CreateButton(parent, "Plus_" + label, "+", new Color(0.28f, 0.30f, 0.35f), 22, () => { AudioManager.Instance?.PlayUiClick(); onPlus(); });
            UIFactory.Place(plus.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-40f, yPos), new Vector2(46f, 38f));

            return val;
        }

        private Text CreateToggleRow(Transform parent, string label, float yPos, UnityEngine.Events.UnityAction onClick)
        {
            var lbl = UIFactory.CreateText(parent, "Lbl_" + label, 20, TextAnchor.MiddleLeft, Color.white);
            lbl.text = label;
            UIFactory.Place(lbl.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(40f, yPos), new Vector2(320f, 40f));

            var btn = UIFactory.CreateButton(parent, "Toggle_" + label, "OFF", new Color(0.25f, 0.35f, 0.45f), 19, () => { AudioManager.Instance?.PlayUiClick(); onClick(); });
            UIFactory.Place(btn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-40f, yPos), new Vector2(215f, 38f));
            return btn.GetComponentInChildren<Text>();
        }

        private void RefreshSettingsLabels()
        {
            if (masterValText != null) masterValText.text = Mathf.RoundToInt(GameSettings.MasterVolume * 100f) + "%";
            if (bgmValText != null) bgmValText.text = Mathf.RoundToInt(GameSettings.BgmVolume * 100f) + "%";
            if (sfxValText != null) sfxValText.text = Mathf.RoundToInt(GameSettings.SfxVolume * 100f) + "%";
            if (sensValText != null) sensValText.text = GameSettings.CameraSensitivity.ToString("0.00");
            if (invertYBtnText != null) invertYBtnText.text = GameSettings.InvertY ? "YA (Aktif)" : "TIDAK";
            if (mouseLookBtnText != null) mouseLookBtnText.text = GameSettings.MouseLook ? "YA (Bebas)" : "TIDAK (4 Arah)";
            if (fullscreenBtnText != null) fullscreenBtnText.text = Screen.fullScreen ? "Layar Penuh" : "Jendela";
            if (qualityBtnText != null)
            {
                string[] qNames = QualitySettings.names;
                qualityBtnText.text = (qNames != null && qNames.Length > 0)
                    ? qNames[Mathf.Clamp(GameSettings.QualityLevel, 0, qNames.Length - 1)]
                    : ("Level " + GameSettings.QualityLevel);
            }
        }
    }
}
