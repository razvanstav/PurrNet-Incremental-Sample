using System.Collections.Generic;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static ProgressiveSample.WorkshopMenuWindow;

namespace ProgressiveSample
{
    public class SettingsModalUI : MonoBehaviour
    {
        public static SettingsModalUI Instance { get; private set; }

        private GameObject _modalRoot;
        private TMP_Text _telemetryText;
        private float _fpsTimer;
        private int _fpsFrames;
        private float _currentFps = 60f;

        private readonly List<(Button Btn, Image Bg, TMP_Text Label, System.Func<bool> IsActive, bool RequiresVsyncOff)> _toggleButtons = new();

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

            if (CoreVictoryUI.BlocksGameInput) return;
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
            if (MissionMapUI.IsOpen) MissionMapUI.Instance.Hide();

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

            if (!WorkshopUI.MenuOpen && InputManager.Instance != null)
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

            if (PlayerPrefs.HasKey("Setting_ResPreset") || PlayerPrefs.HasKey("Setting_ScreenMode"))
                ApplyDisplayResolution();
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

            _modalRoot = new GameObject("CS_TacticalSettingsModal", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(targetCanvas.transform, false);
            Stretch(_modalRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _modalRoot.GetComponent<Image>().color = new Color(.055f, .075f, .065f, .72f);
            var win = CreateWindow(_modalRoot.transform, Page.Settings, Hide, out var header);

            // Live Display Telemetry in Header
            _telemetryText = CreateText(header.transform, "Telemetry", "", 13.5f, TextAlignmentOptions.Right);
            _telemetryText.fontStyle = FontStyles.Normal;
            _telemetryText.color = WorkshopUI.Muted;
            SetRect(_telemetryText.rectTransform, new Vector2(0.47f, 0f), new Vector2(0.93f, 1f), Vector2.zero, new Vector2(-12f, 0f));

            // LEFT COLUMN: VIDEO & REZOLUȚIE 4K
            var leftCol = CreateBox(win.transform, "VideoColumn",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, WorkshopUI.Panel);
            SetRect(leftCol.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0.50f, 1f), new Vector2(16f, 44f), new Vector2(-8f, -72f));
            WorkshopUI.Round(leftCol.GetComponent<Image>());
            AddTopStrip(leftCol.transform, WorkshopUI.Honey);

            var vTitle = CreateText(leftCol.transform, "Title", "Afișare", 21f, TextAlignmentOptions.Left);
            vTitle.fontStyle = FontStyles.Bold;
            vTitle.color = WorkshopUI.Honey;
            SetRect(vTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -38f), new Vector2(-16f, -8f));

            BuildOptionRow(leftCol.transform, -52f, "Rezoluție", new (string, System.Action, System.Func<bool>)[]
            {
                ("Nativă", () => { _selectedResPreset = 0; ApplyDisplayResolution(); }, () => _selectedResPreset == 0),
                ("4K UHD", () => { _selectedResPreset = 1; ApplyDisplayResolution(); }, () => _selectedResPreset == 1),
                ("2K QHD", () => { _selectedResPreset = 2; ApplyDisplayResolution(); }, () => _selectedResPreset == 2),
                ("1080p",  () => { _selectedResPreset = 3; ApplyDisplayResolution(); }, () => _selectedResPreset == 3)
            });

            BuildOptionRow(leftCol.transform, -142f, "Mod de afișare", new (string, System.Action, System.Func<bool>)[]
            {
                ("Fără margini", () => { _fullscreenModeIdx = 0; ApplyDisplayResolution(); }, () => _fullscreenModeIdx == 0),
                ("Ecran complet", () => { _fullscreenModeIdx = 1; ApplyDisplayResolution(); }, () => _fullscreenModeIdx == 1),
                ("Fereastră",  () => { _fullscreenModeIdx = 2; ApplyDisplayResolution(); }, () => _fullscreenModeIdx == 2)
            });

            BuildOptionRow(leftCol.transform, -232f, "Netezirea marginilor", new (string, System.Action, System.Func<bool>)[]
            {
                ("Oprit", () => { _msaaLevel = 0; ApplyQualityAndAudio(); }, () => _msaaLevel == 0),
                ("2x",  () => { _msaaLevel = 2; ApplyQualityAndAudio(); }, () => _msaaLevel == 2),
                ("4x",  () => { _msaaLevel = 4; ApplyQualityAndAudio(); }, () => _msaaLevel == 4),
                ("8x",  () => { _msaaLevel = 8; ApplyQualityAndAudio(); }, () => _msaaLevel == 8)
            });

            BuildOptionRow(leftCol.transform, -322f, "Sincronizare verticală", new (string, System.Action, System.Func<bool>)[]
            {
                ("Pornit",    () => { _vsyncEnabled = true;  ApplyQualityAndAudio(); }, () => _vsyncEnabled),
                ("Oprit", () => { _vsyncEnabled = false; ApplyQualityAndAudio(); }, () => !_vsyncEnabled)
            });

            BuildOptionRow(leftCol.transform, -412f, "Limită FPS · cu sincronizarea oprită", new (string, System.Action, System.Func<bool>)[]
            {
                ("60",  () => { _fpsCap = 60;  ApplyQualityAndAudio(); }, () => _fpsCap == 60),
                ("120", () => { _fpsCap = 120; ApplyQualityAndAudio(); }, () => _fpsCap == 120),
                ("144", () => { _fpsCap = 144; ApplyQualityAndAudio(); }, () => _fpsCap == 144),
                ("Fără limită", () => { _fpsCap = 0;   ApplyQualityAndAudio(); }, () => _fpsCap == 0)
            }, requiresVsyncOff: true);

            // RIGHT COLUMN: CAMERĂ, AUDIO & GAMEPLAY
            var rightCol = CreateBox(win.transform, "GameplayColumn",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, WorkshopUI.Panel);
            SetRect(rightCol.GetComponent<RectTransform>(), new Vector2(0.50f, 0f), new Vector2(1f, 1f), new Vector2(8f, 44f), new Vector2(-16f, -72f));
            WorkshopUI.Round(rightCol.GetComponent<Image>());
            AddTopStrip(rightCol.transform, WorkshopUI.Mint);

            var gTitle = CreateText(rightCol.transform, "Title", "În joc", 21f, TextAlignmentOptions.Left);
            gTitle.fontStyle = FontStyles.Bold;
            gTitle.color = WorkshopUI.Mint;
            SetRect(gTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -38f), new Vector2(-16f, -8f));

            BuildOptionRow(rightCol.transform, -52f, "Distanța camerei", new (string, System.Action, System.Func<bool>)[]
            {
                ("Aproape",   () => ApplyDefaultZoom(0.75f), () => Mathf.Abs(_defaultZoom - 0.75f) < 0.05f),
                ("Normal",    () => ApplyDefaultZoom(1.00f), () => Mathf.Abs(_defaultZoom - 1.00f) < 0.05f),
                ("Larg",      () => ApplyDefaultZoom(1.40f), () => Mathf.Abs(_defaultZoom - 1.40f) < 0.05f),
                ("Panoramic", () => ApplyDefaultZoom(1.90f), () => Mathf.Abs(_defaultZoom - 1.90f) < 0.05f)
            });

            BuildOptionRow(rightCol.transform, -130f, "Volum", new (string, System.Action, System.Func<bool>)[]
            {
                ("0%",   () => { _masterVolume = 0f;    ApplyQualityAndAudio(); }, () => _masterVolume <= 0.01f),
                ("25%",  () => { _masterVolume = 0.25f; ApplyQualityAndAudio(); }, () => Mathf.Abs(_masterVolume - 0.25f) < 0.05f),
                ("50%",  () => { _masterVolume = 0.50f; ApplyQualityAndAudio(); }, () => Mathf.Abs(_masterVolume - 0.50f) < 0.05f),
                ("75%",  () => { _masterVolume = 0.75f; ApplyQualityAndAudio(); }, () => Mathf.Abs(_masterVolume - 0.75f) < 0.05f),
                ("100%", () => { _masterVolume = 1.00f; ApplyQualityAndAudio(); }, () => _masterVolume >= 0.95f)
            });

            BuildOptionRow(rightCol.transform, -208f, "Radar", new (string, System.Action, System.Func<bool>)[]
            {
                ("Vizibil", () => { TacticalRadarUI.Instance?.SetRadarVisible(true);  RefreshButtonStates(); }, () => TacticalRadarUI.Instance == null || TacticalRadarUI.Instance.IsRadarVisible),
                ("Ascuns",  () => { TacticalRadarUI.Instance?.SetRadarVisible(false); RefreshButtonStates(); }, () => TacticalRadarUI.Instance != null && !TacticalRadarUI.Instance.IsRadarVisible)
            });

            BuildOptionRow(rightCol.transform, -286f, "Colectare automată în mers", new (string, System.Action, System.Func<bool>)[]
            {
                ("Pornit",    () => { PlayerSuck.AutoMagnetEnabled = true;  PlayerPrefs.SetInt("Setting_AutoMagnet", 1); PlayerPrefs.Save(); RefreshButtonStates(); }, () => PlayerSuck.AutoMagnetEnabled),
                ("Oprit", () => { PlayerSuck.AutoMagnetEnabled = false; PlayerPrefs.SetInt("Setting_AutoMagnet", 0); PlayerPrefs.Save(); RefreshButtonStates(); }, () => !PlayerSuck.AutoMagnetEnabled)
            });

            BuildOptionRow(rightCol.transform, -364f, "Animații în joc", new (string, System.Action, System.Func<bool>)[]
            {
                ("Complete", () => { WorkshopUI.SetReducedMotion(false); RefreshButtonStates(); }, () => !WorkshopUI.ReducedMotion),
                ("Reduse", () => { WorkshopUI.SetReducedMotion(true); RefreshButtonStates(); }, () => WorkshopUI.ReducedMotion)
            });

            BuildOptionRow(rightCol.transform, -442f, "Aspectul planetei · de la repornire", new (string, System.Action, System.Func<bool>)[]
            {
                ("Clasic", () => { ForestArtStyle.ChooseForNextSession(false); RefreshButtonStates(); }, () => !ForestArtStyle.Preferred),
                ("Detaliat", () => { ForestArtStyle.ChooseForNextSession(true); RefreshButtonStates(); }, () => ForestArtStyle.Preferred)
            });

            // Footer strip (34px)
            var footer = CreateBox(win.transform, "Footer",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 34f),
                WorkshopUI.Ink);
            var footerTxt = CreateText(footer.transform, "Hint",
                "Setările se salvează automat.",
                12.5f, TextAlignmentOptions.Center);
            footerTxt.fontStyle = FontStyles.Normal;
            footerTxt.color = WorkshopUI.Muted;
            Stretch(footerTxt.rectTransform, 12f, 0f, -12f, 0f);

            _modalRoot.SetActive(false);
        }

        private void BuildOptionRow(Transform parent, float yPos, string label, (string Text, System.Action OnClick, System.Func<bool> IsActive)[] options, bool requiresVsyncOff = false)
        {
            var row = new GameObject($"Row_{label}", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var rt = row.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, yPos);
            rt.sizeDelta = new Vector2(-32f, 76f);

            var lbl = CreateText(row.transform, "Lbl", label, 17f, TextAlignmentOptions.Left);
            lbl.color = WorkshopUI.Cream;
            SetRect(lbl.rectTransform, new Vector2(0f, 0.62f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            int count = options.Length;
            float gap = 8f;
            float frac = 1f / count;

            for (int i = 0; i < count; i++)
            {
                var opt = options[i];
                var btnGo = CreateBox(row.transform, $"Opt_{opt.Text}",
                    new Vector2(i * frac, 0f), new Vector2((i + 1) * frac, 0.56f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, WorkshopUI.Raised);
                SetRect(btnGo.GetComponent<RectTransform>(),
                    new Vector2(i * frac, 0f),
                    new Vector2((i + 1) * frac, 0.56f),
                    new Vector2(i == 0 ? 0f : gap * 0.5f, 0f),
                    new Vector2(i == count - 1 ? 0f : -gap * 0.5f, 0f));

                WorkshopUI.Round(btnGo.GetComponent<Image>());
                var btn = btnGo.AddComponent<Button>();
                System.Action captured = opt.OnClick;
                btn.onClick.AddListener(() => captured?.Invoke());

                var txt = CreateText(btnGo.transform, "Txt", opt.Text, 16f, TextAlignmentOptions.Center);
                Stretch(txt.rectTransform, 4f, 0f, -4f, 0f);

                _toggleButtons.Add((btn, btnGo.GetComponent<Image>(), txt, opt.IsActive, requiresVsyncOff));
            }
        }

        private void RefreshButtonStates()
        {
            for (int i = 0; i < _toggleButtons.Count; i++)
            {
                var item = _toggleButtons[i];
                bool active = item.IsActive != null && item.IsActive();
                bool available = !item.RequiresVsyncOff || !_vsyncEnabled;
                item.Btn.interactable = available;
                item.Bg.color = active && available ? WorkshopUI.Honey : WorkshopUI.Raised;
                item.Label.color = active && available ? WorkshopUI.Ink : available ? WorkshopUI.Cream : WorkshopUI.Muted;
                item.Label.fontStyle = active && available ? FontStyles.Bold : FontStyles.Normal;
            }
        }

        private void RefreshTelemetry()
        {
            if (_telemetryText == null) return;
            _telemetryText.text = $"{Screen.width} × {Screen.height}    ·    {Mathf.RoundToInt(_currentFps)} FPS";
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

    }
}
