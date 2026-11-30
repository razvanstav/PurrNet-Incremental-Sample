using System.Collections.Generic;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProgressiveSample
{
    /// <summary>
    /// Counter-Strike 2 inspired Video, Camera & Gameplay Settings Modal ([O]):
    /// Unified 1220x650 dark-slate window with instant 3-tab switching ([TAB] Magazin / [R] Laborator / [O] Setări).
    /// Lets players switch 4K/2K/1080p/Native, Fullscreen/Borderless/Windowed, VSync, FPS Cap, MSAA,
    /// Camera Default Zoom, Master Audio Volume, Radar visibility, and Auto-Magnet directly in-game.
    /// </summary>
    public class SettingsModalUI : MonoBehaviour
    {
        public static SettingsModalUI Instance { get; private set; }

        private GameObject _modalRoot;
        private TMP_FontAsset _font;
        private TMP_Text _telemetryText;
        private float _fpsTimer;
        private int _fpsFrames;
        private float _currentFps = 60f;

        private readonly List<(Button Btn, Image Bg, System.Func<bool> IsActive)> _toggleButtons = new();

        private int _selectedResPreset; // 0 = Native, 1 = 4K, 2 = 2K, 3 = 1080p
        private int _fullscreenModeIdx; // 0 = Borderless, 1 = Exclusive, 2 = Windowed
        private bool _vsyncEnabled = true;
        private int _fpsCap = 0; // 0 = Unlimited, 60, 120, 144
        private int _msaaLevel = 4; // 0, 2, 4, 8
        private float _defaultZoom = 1f;
        private float _masterVolume = 1f;

        public bool IsOpen => _modalRoot != null && _modalRoot.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            LoadAndApplySavedSettings();
            BuildModalUI();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            if (_modalRoot != null)
                Destroy(_modalRoot);
        }

        private void Update()
        {
            _fpsFrames++;
            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 0.45f)
            {
                _currentFps = _fpsFrames / _fpsTimer;
                _fpsFrames = 0;
                _fpsTimer = 0f;
                if (IsOpen)
                    RefreshTelemetry();
            }

            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.oKey.wasPressedThisFrame)
            {
                Toggle();
                return;
            }

            if (IsOpen && kb.escapeKey.wasPressedThisFrame)
            {
                Hide();
            }
        }

        public void Toggle()
        {
            if (IsOpen) Hide();
            else Show();
        }

        public void Show()
        {
            if (_modalRoot == null) BuildModalUI();
            if (_modalRoot == null) return;

            _modalRoot.SetActive(true);
            _modalRoot.transform.SetAsLastSibling();

            if (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen)
                shop.Hide();
            if (ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen)
                ResearchAndPrestigeUI.Instance.Hide();
            if (PlayerSuck.LocalInstance != null)
                PlayerSuck.LocalInstance.ForceCancelSuck();
            if (InputManager.Instance != null)
                InputManager.Instance.EnableMenuControls();

            RefreshButtonStates();
            RefreshTelemetry();
        }

        public void Hide()
        {
            if (_modalRoot == null) return;
            _modalRoot.SetActive(false);

            bool otherOpen = (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen) ||
                             (ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen);
            if (!otherOpen && InputManager.Instance != null)
                InputManager.Instance.EnableGameControls();
        }

        private void LoadAndApplySavedSettings()
        {
            _selectedResPreset = PlayerPrefs.GetInt("Setting_ResPreset", 0);
            _fullscreenModeIdx = PlayerPrefs.GetInt("Setting_ScreenMode", 0);
            _vsyncEnabled = PlayerPrefs.GetInt("Setting_VSync", 1) != 0;
            _fpsCap = PlayerPrefs.GetInt("Setting_FpsCap", 0);
            _msaaLevel = PlayerPrefs.GetInt("Setting_MSAA", 4);
            _defaultZoom = PlayerPrefs.GetFloat("Setting_DefaultZoomScale", 1.0f);
            _masterVolume = PlayerPrefs.GetFloat("Setting_MasterVol", 1.0f);
            PlayerSuck.AutoMagnetEnabled = PlayerPrefs.GetInt("Setting_AutoMagnet", 1) != 0;

            ApplyQualityAndAudio();
        }

        private void ApplyDisplayResolution()
        {
            FullScreenMode mode = _fullscreenModeIdx switch
            {
                1 => FullScreenMode.ExclusiveFullScreen,
                2 => FullScreenMode.Windowed,
                _ => FullScreenMode.FullScreenWindow
            };

            int targetW;
            int targetH;
            switch (_selectedResPreset)
            {
                case 1: targetW = 3840; targetH = 2160; break;
                case 2: targetW = 2560; targetH = 1440; break;
                case 3: targetW = 1920; targetH = 1080; break;
                default:
                    targetW = Display.main != null && Display.main.systemWidth > 0 ? Display.main.systemWidth : 3840;
                    targetH = Display.main != null && Display.main.systemHeight > 0 ? Display.main.systemHeight : 2160;
                    break;
            }

#if !UNITY_EDITOR
            Screen.SetResolution(targetW, targetH, mode);
#endif
            PlayerPrefs.SetInt("Setting_ResPreset", _selectedResPreset);
            PlayerPrefs.SetInt("Setting_ScreenMode", _fullscreenModeIdx);
            PlayerPrefs.Save();
            RefreshButtonStates();
            RefreshTelemetry();
        }

        private void ApplyQualityAndAudio()
        {
            QualitySettings.vSyncCount = _vsyncEnabled ? 1 : 0;
            Application.targetFrameRate = _vsyncEnabled ? -1 : (_fpsCap > 0 ? _fpsCap : -1);
            QualitySettings.antiAliasing = _msaaLevel;
            AudioListener.volume = Mathf.Clamp01(_masterVolume);

            PlayerPrefs.SetInt("Setting_VSync", _vsyncEnabled ? 1 : 0);
            PlayerPrefs.SetInt("Setting_FpsCap", _fpsCap);
            PlayerPrefs.SetInt("Setting_MSAA", _msaaLevel);
            PlayerPrefs.SetFloat("Setting_MasterVol", _masterVolume);
            PlayerPrefs.Save();
            RefreshButtonStates();
            RefreshTelemetry();
        }

        private void ApplyDefaultZoom(float zoomScale)
        {
            _defaultZoom = zoomScale;
            PlayerPrefs.SetFloat("Setting_DefaultZoomScale", _defaultZoom);
            PlayerPrefs.Save();

            if (PlayerCamera.TryGetLocal(out var cam))
                cam.SetZoomScale(_defaultZoom);

            RefreshButtonStates();
        }

        private void BuildModalUI()
        {
            if (_modalRoot != null) return;

            Canvas targetCanvas = null;
            if (InstanceHandler.TryGetInstance(out HUDView hudView))
                targetCanvas = hudView.GetComponentInParent<Canvas>();
            if (targetCanvas == null)
                targetCanvas = FindFirstObjectByType<Canvas>();
            if (targetCanvas == null) return;

            var anyTmp = targetCanvas.GetComponentInChildren<TMP_Text>(true);
            if (anyTmp != null) _font = anyTmp.font;

            _modalRoot = new GameObject("CS_TacticalSettingsModal", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(targetCanvas.transform, false);
            Stretch(_modalRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _modalRoot.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.08f, 0.78f);

            var win = CreateBox(_modalRoot.transform, "Window",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1220f, 650f),
                new Color(0.065f, 0.082f, 0.115f, 0.97f));

            var accentTop = CreateBox(win.transform, "TopAccent",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3f),
                new Color(0.32f, 0.88f, 0.66f, 1f));
            accentTop.GetComponent<Image>().raycastTarget = false;

            // Unified 3-Tab Header (56px)
            var header = CreateBox(win.transform, "Header",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -3f), new Vector2(0f, 56f),
                new Color(0.085f, 0.108f, 0.150f, 1f));

            // Tab 1: MAGAZIN [TAB]
            var tabShopBtn = CreateButton(header.transform, "TabShopBtn", "MAGAZIN  [TAB]",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(16f, 0f), new Vector2(158f, 44f),
                new Color(0.10f, 0.13f, 0.19f, 0.9f), out TMP_Text t1);
            t1.color = new Color(0.68f, 0.78f, 0.90f);
            t1.fontSize = 14f;
            tabShopBtn.onClick.AddListener(() =>
            {
                if (InstanceHandler.TryGetInstance(out UpgradeShopView shop))
                    shop.Show();
            });

            // Tab 2: LABORATOR [R]
            var tabLabBtn = CreateButton(header.transform, "TabLabBtn", "LABORATOR  [R]",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(180f, 0f), new Vector2(162f, 44f),
                new Color(0.10f, 0.13f, 0.19f, 0.9f), out TMP_Text t2);
            t2.color = new Color(0.68f, 0.78f, 0.90f);
            t2.fontSize = 14f;
            tabLabBtn.onClick.AddListener(() =>
            {
                if (ResearchAndPrestigeUI.Instance != null)
                    ResearchAndPrestigeUI.Instance.Show();
            });

            // Tab 3: SETĂRI [O] (Active)
            var tabSet = CreateBox(header.transform, "TabSettings",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(348f, 0f), new Vector2(140f, 0f),
                new Color(0.14f, 0.17f, 0.23f, 1f));
            var tabSetTxt = CreateText(tabSet.transform, "Label", "SETĂRI  [O]", 14.5f, TextAlignmentOptions.Center);
            tabSetTxt.color = new Color(0.36f, 0.92f, 0.68f);
            Stretch(tabSetTxt.rectTransform, 0f, 0f, 0f, 0f);
            var tabBar = CreateBox(tabSet.transform, "ActiveBar",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 3f),
                new Color(0.32f, 0.88f, 0.66f, 1f));
            tabBar.GetComponent<Image>().raycastTarget = false;

            // Live Display Telemetry in Header
            _telemetryText = CreateText(header.transform, "Telemetry", "", 13.5f, TextAlignmentOptions.Right);
            _telemetryText.fontStyle = FontStyles.Normal;
            _telemetryText.color = new Color(0.76f, 0.86f, 0.96f);
            SetRect(_telemetryText.rectTransform, new Vector2(0.42f, 0f), new Vector2(0.93f, 1f), Vector2.zero, new Vector2(-12f, 0f));

            var closeBtn = CreateButton(header.transform, "CloseBtn", "X",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-14f, 0f), new Vector2(38f, 38f),
                new Color(0.68f, 0.20f, 0.22f, 1f), out _);
            closeBtn.onClick.AddListener(Hide);

            // LEFT COLUMN: VIDEO & REZOLUȚIE 4K
            var leftCol = CreateBox(win.transform, "VideoColumn",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.088f, 0.110f, 0.152f, 0.94f));
            SetRect(leftCol.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0.50f, 1f), new Vector2(16f, 44f), new Vector2(-8f, -72f));
            AddTopStrip(leftCol.transform, new Color(0.22f, 0.74f, 0.97f, 1f));

            var vTitle = CreateText(leftCol.transform, "Title", "VIDEO & CALITATE 4K", 14.5f, TextAlignmentOptions.Left);
            vTitle.color = new Color(0.32f, 0.85f, 1.00f);
            SetRect(vTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -38f), new Vector2(-16f, -8f));

            BuildOptionRow(leftCol.transform, -52f, "REZOLUȚIE ECRAN", new (string, System.Action, System.Func<bool>)[]
            {
                ("NATIVĂ", () => { _selectedResPreset = 0; ApplyDisplayResolution(); }, () => _selectedResPreset == 0),
                ("4K UHD", () => { _selectedResPreset = 1; ApplyDisplayResolution(); }, () => _selectedResPreset == 1),
                ("2K QHD", () => { _selectedResPreset = 2; ApplyDisplayResolution(); }, () => _selectedResPreset == 2),
                ("1080p",  () => { _selectedResPreset = 3; ApplyDisplayResolution(); }, () => _selectedResPreset == 3)
            });

            BuildOptionRow(leftCol.transform, -142f, "MOD AFIȘARE", new (string, System.Action, System.Func<bool>)[]
            {
                ("BORDERLESS", () => { _fullscreenModeIdx = 0; ApplyDisplayResolution(); }, () => _fullscreenModeIdx == 0),
                ("FULLSCREEN", () => { _fullscreenModeIdx = 1; ApplyDisplayResolution(); }, () => _fullscreenModeIdx == 1),
                ("FEREASTRĂ",  () => { _fullscreenModeIdx = 2; ApplyDisplayResolution(); }, () => _fullscreenModeIdx == 2)
            });

            BuildOptionRow(leftCol.transform, -232f, "ANTI-ALIASING (MSAA)", new (string, System.Action, System.Func<bool>)[]
            {
                ("OFF", () => { _msaaLevel = 0; ApplyQualityAndAudio(); }, () => _msaaLevel == 0),
                ("2x",  () => { _msaaLevel = 2; ApplyQualityAndAudio(); }, () => _msaaLevel == 2),
                ("4x",  () => { _msaaLevel = 4; ApplyQualityAndAudio(); }, () => _msaaLevel == 4),
                ("8x",  () => { _msaaLevel = 8; ApplyQualityAndAudio(); }, () => _msaaLevel == 8)
            });

            BuildOptionRow(leftCol.transform, -322f, "VSYNC", new (string, System.Action, System.Func<bool>)[]
            {
                ("ACTIVAT",    () => { _vsyncEnabled = true;  ApplyQualityAndAudio(); }, () => _vsyncEnabled),
                ("DEZACTIVAT", () => { _vsyncEnabled = false; ApplyQualityAndAudio(); }, () => !_vsyncEnabled)
            });

            BuildOptionRow(leftCol.transform, -412f, "LIMITĂ FPS (CÂND VSYNC = OFF)", new (string, System.Action, System.Func<bool>)[]
            {
                ("60",  () => { _fpsCap = 60;  ApplyQualityAndAudio(); }, () => _fpsCap == 60),
                ("120", () => { _fpsCap = 120; ApplyQualityAndAudio(); }, () => _fpsCap == 120),
                ("144", () => { _fpsCap = 144; ApplyQualityAndAudio(); }, () => _fpsCap == 144),
                ("MAX", () => { _fpsCap = 0;   ApplyQualityAndAudio(); }, () => _fpsCap == 0)
            });

            // RIGHT COLUMN: CAMERĂ, AUDIO & GAMEPLAY
            var rightCol = CreateBox(win.transform, "GameplayColumn",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.088f, 0.110f, 0.152f, 0.94f));
            SetRect(rightCol.GetComponent<RectTransform>(), new Vector2(0.50f, 0f), new Vector2(1f, 1f), new Vector2(8f, 44f), new Vector2(-16f, -72f));
            AddTopStrip(rightCol.transform, new Color(0.32f, 0.88f, 0.66f, 1f));

            var gTitle = CreateText(rightCol.transform, "Title", "CAMERĂ, AUDIO & ASISTENȚĂ", 14.5f, TextAlignmentOptions.Left);
            gTitle.color = new Color(0.36f, 0.92f, 0.68f);
            SetRect(gTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -38f), new Vector2(-16f, -8f));

            BuildOptionRow(rightCol.transform, -52f, "ZOOM IMPLICIT CAMERĂ (SAU SCROLL)", new (string, System.Action, System.Func<bool>)[]
            {
                ("APROAPE",   () => ApplyDefaultZoom(0.75f), () => Mathf.Abs(_defaultZoom - 0.75f) < 0.05f),
                ("NORMAL",    () => ApplyDefaultZoom(1.00f), () => Mathf.Abs(_defaultZoom - 1.00f) < 0.05f),
                ("LARG",      () => ApplyDefaultZoom(1.40f), () => Mathf.Abs(_defaultZoom - 1.40f) < 0.05f),
                ("PANORAMIC", () => ApplyDefaultZoom(1.90f), () => Mathf.Abs(_defaultZoom - 1.90f) < 0.05f)
            });

            BuildOptionRow(rightCol.transform, -142f, "VOLUM AUDIO MASTER", new (string, System.Action, System.Func<bool>)[]
            {
                ("0%",   () => { _masterVolume = 0f;    ApplyQualityAndAudio(); }, () => _masterVolume <= 0.01f),
                ("25%",  () => { _masterVolume = 0.25f; ApplyQualityAndAudio(); }, () => Mathf.Abs(_masterVolume - 0.25f) < 0.05f),
                ("50%",  () => { _masterVolume = 0.50f; ApplyQualityAndAudio(); }, () => Mathf.Abs(_masterVolume - 0.50f) < 0.05f),
                ("75%",  () => { _masterVolume = 0.75f; ApplyQualityAndAudio(); }, () => Mathf.Abs(_masterVolume - 0.75f) < 0.05f),
                ("100%", () => { _masterVolume = 1.00f; ApplyQualityAndAudio(); }, () => _masterVolume >= 0.95f)
            });

            BuildOptionRow(rightCol.transform, -232f, "RADAR TACTIC MINIMAP [M]", new (string, System.Action, System.Func<bool>)[]
            {
                ("VIZIBIL", () => { TacticalRadarUI.Instance?.SetRadarVisible(true);  RefreshButtonStates(); }, () => TacticalRadarUI.Instance == null || TacticalRadarUI.Instance.IsRadarVisible),
                ("ASCUNS",  () => { TacticalRadarUI.Instance?.SetRadarVisible(false); RefreshButtonStates(); }, () => TacticalRadarUI.Instance != null && !TacticalRadarUI.Instance.IsRadarVisible)
            });

            BuildOptionRow(rightCol.transform, -322f, "AUTO-MAGNET LOOT LA MERS", new (string, System.Action, System.Func<bool>)[]
            {
                ("ACTIVAT",    () => { PlayerSuck.AutoMagnetEnabled = true;  PlayerPrefs.SetInt("Setting_AutoMagnet", 1); PlayerPrefs.Save(); RefreshButtonStates(); }, () => PlayerSuck.AutoMagnetEnabled),
                ("DEZACTIVAT", () => { PlayerSuck.AutoMagnetEnabled = false; PlayerPrefs.SetInt("Setting_AutoMagnet", 0); PlayerPrefs.Save(); RefreshButtonStates(); }, () => !PlayerSuck.AutoMagnetEnabled)
            });

            // Note box at bottom of right column
            var noteBox = CreateBox(rightCol.transform, "NoteBox",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -412f), new Vector2(-32f, 92f),
                new Color(0.065f, 0.085f, 0.125f, 0.95f));
            var noteTxt = CreateText(noteBox.transform, "NoteText",
                "<color=#38BDF8>NOTĂ 4K & CONTROALE NOI:</color>\n" +
                "<size=88%>• În Unity Editor rezoluția depinde de fereastra Game (debifează Low Res Aspect Ratios); în build .exe se aplică instant.\n" +
                "• <b>[G]</b> Plasează Releu Extracție  •  <b>[H]</b> Teleport Bază  •  <b>[M]</b> Scară Radar  •  <b>[SCROLL]</b> Zoom</size>",
                12.5f, TextAlignmentOptions.TopLeft);
            noteTxt.fontStyle = FontStyles.Normal;
            noteTxt.color = new Color(0.80f, 0.87f, 0.95f);
            Stretch(noteTxt.rectTransform, 12f, 8f, -12f, -8f);

            // Footer strip (34px)
            var footer = CreateBox(win.transform, "Footer",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 34f),
                new Color(0.05f, 0.065f, 0.095f, 1f));
            var footerTxt = CreateText(footer.transform, "Hint",
                "Setările se salvează automat   •   [TAB] Magazin   •   [R] Laborator   •   [O / ESC] Închide",
                12.5f, TextAlignmentOptions.Center);
            footerTxt.fontStyle = FontStyles.Normal;
            footerTxt.color = new Color(0.66f, 0.75f, 0.86f);
            Stretch(footerTxt.rectTransform, 12f, 0f, -12f, 0f);

            _modalRoot.SetActive(false);
        }

        private void BuildOptionRow(Transform parent, float yPos, string label, (string Text, System.Action OnClick, System.Func<bool> IsActive)[] options)
        {
            var row = new GameObject($"Row_{label}", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var rt = row.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, yPos);
            rt.sizeDelta = new Vector2(-32f, 76f);

            var lbl = CreateText(row.transform, "Lbl", label, 12.5f, TextAlignmentOptions.Left);
            lbl.color = new Color(0.68f, 0.78f, 0.90f);
            SetRect(lbl.rectTransform, new Vector2(0f, 0.62f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            int count = options.Length;
            float gap = 8f;
            float frac = 1f / count;

            for (int i = 0; i < count; i++)
            {
                var opt = options[i];
                var btnGo = CreateBox(row.transform, $"Opt_{opt.Text}",
                    new Vector2(i * frac, 0f), new Vector2((i + 1) * frac, 0.56f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, new Color(0.14f, 0.18f, 0.25f, 1f));
                SetRect(btnGo.GetComponent<RectTransform>(),
                    new Vector2(i * frac, 0f),
                    new Vector2((i + 1) * frac, 0.56f),
                    new Vector2(i == 0 ? 0f : gap * 0.5f, 0f),
                    new Vector2(i == count - 1 ? 0f : -gap * 0.5f, 0f));

                var btn = btnGo.AddComponent<Button>();
                System.Action captured = opt.OnClick;
                btn.onClick.AddListener(() => captured?.Invoke());

                var txt = CreateText(btnGo.transform, "Txt", opt.Text, 13f, TextAlignmentOptions.Center);
                Stretch(txt.rectTransform, 4f, 0f, -4f, 0f);

                _toggleButtons.Add((btn, btnGo.GetComponent<Image>(), opt.IsActive));
            }
        }

        private void RefreshButtonStates()
        {
            for (int i = 0; i < _toggleButtons.Count; i++)
            {
                var item = _toggleButtons[i];
                bool active = item.IsActive != null && item.IsActive();
                item.Bg.color = active
                    ? new Color(0.12f, 0.52f, 0.42f, 1f)
                    : new Color(0.13f, 0.16f, 0.23f, 0.95f);
            }
        }

        private void RefreshTelemetry()
        {
            if (_telemetryText == null) return;
            string modeTag = Screen.fullScreenMode switch
            {
                FullScreenMode.ExclusiveFullScreen => "Fullscreen",
                FullScreenMode.Windowed => "Windowed",
                _ => "Borderless"
            };
            _telemetryText.text =
                $"ACTIV: <color=#56F08A><b>{Screen.width}×{Screen.height}</b></color> ({modeTag})  •  <color=#FBBF24>{Mathf.RoundToInt(_currentFps)} FPS</color>  •  MSAA {(QualitySettings.antiAliasing > 0 ? QualitySettings.antiAliasing + "x" : "OFF")}";
        }

        private static void AddTopStrip(Transform parent, Color c)
        {
            var go = new GameObject("Accent", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 3f);
            var img = go.GetComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
        }

        private GameObject CreateBox(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = bg;
            return go;
        }

        private Button CreateButton(Transform parent, string name, string label, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color bg, out TMP_Text labelTxt)
        {
            var go = CreateBox(parent, name, aMin, aMax, pivot, pos, size, bg);
            var btn = go.AddComponent<Button>();
            labelTxt = CreateText(go.transform, "Label", label, 14f, TextAlignmentOptions.Center);
            Stretch(labelTxt.rectTransform, 6f, 2f, -6f, -2f);
            return btn;
        }

        private TMP_Text CreateText(Transform parent, string name, string content, float fontSize, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = align;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }

        private static void SetRect(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }
    }
}
