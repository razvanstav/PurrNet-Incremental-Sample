using System.Collections.Generic;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProgressiveSample
{
    /// <summary>
    /// Counter-Strike 2 inspired Tactical Lab & Franchise Modal ([R]):
    /// Matches UpgradeShopView's 1220x650 dark-glass window with instant [TAB] switch back to Magazin.
    /// Left: 6 compact numbered Research cards ([1]-[6] quick buy, JC).
    /// Right: Crisp Refinery readout + Franchise Prestige card with progress bar & 2-click confirm.
    /// </summary>
    public class ResearchAndPrestigeUI : MonoBehaviour
    {
        public static ResearchAndPrestigeUI Instance { get; private set; }

        private GameObject _modalRoot;
        private TMP_FontAsset _font;
        private TMP_Text _headerWalletText;
        private TMP_Text _refineryBadgeText;
        private Image _refineryBadgeBg;
        private TMP_Text _refineryStatsText;
        private TMP_Text _prestigeStatsText;
        private Image _prestigeProgressFill;
        private TMP_Text _prestigeProgressLabel;
        private Button _prestigeButton;
        private Image _prestigeButtonBg;
        private TMP_Text _prestigeButtonLabel;
        private bool _confirmingPrestige;
        private float _confirmResetTimer;
        private bool _confirmingWipeSave;
        private float _confirmWipeTimer;
        private TMP_Text _saveBtnLabel;
        private TMP_Text _wipeBtnLabel;
        private Image _wipeBtnBg;
        private float _saveFlashTimer;
        private float _dynamicRefreshTimer;

        private readonly List<ResearchRowUI> _rows = new();

        private static readonly string[] CompactResearchEffects =
        {
            "-14% căldură OC  •  +22% răcire / niv",
            "+1.5x Crit măcinare  •  +3% șansă JC / niv",
            "+25% viteză & cargo Drone / niv",
            "Deblochează & accelerează topirea Aliajelor",
            "+15% bonus suplimentar la valuri BOOM",
            "+6% venit global per Acțiune (AC) / niv"
        };

        private struct ResearchRowUI
        {
            public ResearchId Id;
            public Image BgImage;
            public TMP_Text TitleText;
            public TMP_Text LevelText;
            public TMP_Text EffectText;
            public Button BuyButton;
            public Image PriceBg;
            public TMP_Text CostText;
        }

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
            BuildModalUI();

            if (ResearchManager.Instance != null)
                ResearchManager.Instance.OnResearchChanged += RefreshIfOpen;
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.OnResearchTokensChanged += OnTokensChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            if (ResearchManager.Instance != null)
                ResearchManager.Instance.OnResearchChanged -= RefreshIfOpen;
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.OnResearchTokensChanged -= OnTokensChanged;

            if (_modalRoot != null)
                Destroy(_modalRoot);
        }

        private void OnTokensChanged(long _) => RefreshIfOpen();

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.rKey.wasPressedThisFrame)
                {
                    Toggle();
                    return;
                }
                if (IsOpen && kb.escapeKey.wasPressedThisFrame)
                {
                    Hide();
                    return;
                }
                if (IsOpen)
                {
                    int digit = ReadPressedDigit1To6(kb);
                    if (digit > 0 && digit <= _rows.Count && ResearchManager.Instance != null)
                    {
                        if (ResearchManager.Instance.TryPurchase(_rows[digit - 1].Id))
                            RefreshContent();
                    }
                }
            }

            if (IsOpen)
            {
                if (_confirmingPrestige)
                {
                    _confirmResetTimer -= Time.unscaledDeltaTime;
                    if (_confirmResetTimer <= 0f)
                    {
                        _confirmingPrestige = false;
                        RefreshContent();
                    }
                }

                if (_confirmingWipeSave)
                {
                    _confirmWipeTimer -= Time.unscaledDeltaTime;
                    if (_confirmWipeTimer <= 0f)
                    {
                        _confirmingWipeSave = false;
                        UpdateUtilityButtons();
                    }
                }

                if (_saveFlashTimer > 0f)
                {
                    _saveFlashTimer -= Time.unscaledDeltaTime;
                    if (_saveFlashTimer <= 0f)
                        UpdateUtilityButtons();
                }

                _dynamicRefreshTimer -= Time.unscaledDeltaTime;
                if (_dynamicRefreshTimer <= 0f)
                {
                    _dynamicRefreshTimer = 0.2f;
                    RefreshDynamicPanels();
                }
            }
        }

        private static int ReadPressedDigit1To6(Keyboard kb)
        {
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 1;
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 2;
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 3;
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) return 4;
            if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) return 5;
            if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame) return 6;
            return 0;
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

            _confirmingPrestige = false;
            _confirmingWipeSave = false;
            UpdateUtilityButtons();
            _modalRoot.SetActive(true);
            _modalRoot.transform.SetAsLastSibling();

            if (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen)
                shop.Hide();

            if (PlayerSuck.LocalInstance != null)
                PlayerSuck.LocalInstance.ForceCancelSuck();

            if (InputManager.Instance != null)
                InputManager.Instance.EnableMenuControls();

            RefreshContent();
        }

        public void Hide()
        {
            if (_modalRoot == null) return;
            _confirmingPrestige = false;
            _modalRoot.SetActive(false);

            bool shopStillOpen = InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen;
            if (!shopStillOpen && InputManager.Instance != null)
                InputManager.Instance.EnableGameControls();
        }

        private void RefreshIfOpen()
        {
            if (IsOpen) RefreshContent();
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

            // Fullscreen dark tactical glass backdrop
            _modalRoot = new GameObject("CS_TacticalLabModal", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(targetCanvas.transform, false);
            Stretch(_modalRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _modalRoot.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.08f, 0.78f);

            // Unified 1220 x 650 window matching UpgradeShopView
            var win = CreateBox(_modalRoot.transform, "Window",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1220f, 650f),
                new Color(0.065f, 0.082f, 0.115f, 0.97f));

            // 3px Cyan accent bar
            var accentTop = CreateBox(win.transform, "TopAccent",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3f),
                new Color(0.22f, 0.74f, 0.97f, 1f));
            accentTop.GetComponent<Image>().raycastTarget = false;

            // Header bar (56px)
            var header = CreateBox(win.transform, "Header",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -3f), new Vector2(0f, 56f),
                new Color(0.085f, 0.108f, 0.150f, 1f));

            // Tab 1: MAGAZIN [TAB] (Instant switch)
            var tabShopBtn = CreateButton(header.transform, "TabShopBtn", "MAGAZIN  [TAB]",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(16f, 0f), new Vector2(185f, 44f),
                new Color(0.10f, 0.13f, 0.19f, 0.9f), out TMP_Text tabShopTxt);
            tabShopTxt.color = new Color(0.68f, 0.78f, 0.90f);
            tabShopBtn.onClick.AddListener(() =>
            {
                if (InstanceHandler.TryGetInstance(out UpgradeShopView shop))
                    shop.Show();
            });

            // Tab 2: LABORATOR [R] (Active)
            var tabLab = CreateBox(header.transform, "TabLab",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(209f, 0f), new Vector2(185f, 0f),
                new Color(0.14f, 0.17f, 0.23f, 1f));
            var tabLabTxt = CreateText(tabLab.transform, "Label", "LABORATOR  [R]", 15.5f, TextAlignmentOptions.Center);
            tabLabTxt.color = new Color(0.32f, 0.85f, 1.00f);
            Stretch(tabLabTxt.rectTransform, 0f, 0f, 0f, 0f);
            var tabLabBar = CreateBox(tabLab.transform, "ActiveBar",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 3f),
                new Color(0.22f, 0.74f, 0.97f, 1f));
            tabLabBar.GetComponent<Image>().raycastTarget = false;

            // Wallet center
            _headerWalletText = CreateText(header.transform, "Wallet", "0 Cr  •  0 JC  •  0 AC", 17f, TextAlignmentOptions.Center);
            SetRect(_headerWalletText.rectTransform, new Vector2(0.34f, 0f), new Vector2(0.88f, 1f), Vector2.zero, Vector2.zero);

            // Close button [X]
            var closeBtn = CreateButton(header.transform, "CloseBtn", "X",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-14f, 0f), new Vector2(38f, 38f),
                new Color(0.68f, 0.20f, 0.22f, 1f), out _);
            closeBtn.onClick.AddListener(Hide);

            // Left Column: CERCETARE PERMANENTĂ (JC)
            var leftCol = CreateBox(win.transform, "ResearchColumn",
                new Vector2(0f, 0f), new Vector2(0.57f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.088f, 0.110f, 0.152f, 0.94f));
            SetRect(leftCol.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0.57f, 1f), new Vector2(16f, 44f), new Vector2(-8f, -72f));

            var leftAccent = CreateBox(leftCol.transform, "Accent",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3f), new Color(0.22f, 0.74f, 0.97f, 1f));
            leftAccent.GetComponent<Image>().raycastTarget = false;

            var leftHeader = CreateText(leftCol.transform, "ColTitle", "CERCETARE PERMANENTĂ (JC)  —  PĂSTRATĂ LA PRESTIGIU", 13.5f, TextAlignmentOptions.Left);
            leftHeader.color = new Color(0.32f, 0.85f, 1.00f);
            SetRect(leftHeader.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -36f), new Vector2(-14f, -6f));

            var defs = ResearchManager.Definitions;
            _rows.Clear();
            float rowHeight = 72f;
            float spacing = 8f;

            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                var row = CreateBox(leftCol.transform, $"ResearchRow_{def.Id}",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -44f - i * (rowHeight + spacing)), new Vector2(-20f, rowHeight),
                    new Color(0.12f, 0.15f, 0.21f, 0.98f));

                var btn = row.AddComponent<Button>();
                ResearchId capturedId = def.Id;
                btn.onClick.AddListener(() =>
                {
                    if (ResearchManager.Instance != null && ResearchManager.Instance.TryPurchase(capturedId))
                        RefreshContent();
                });

                // Keycap [1..6]
                var keyBg = CreateBox(row.transform, "KeyBadge",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(10f, 0f), new Vector2(26f, 26f),
                    new Color(0.16f, 0.22f, 0.30f, 1f));
                keyBg.GetComponent<Image>().raycastTarget = false;
                var keyTxt = CreateText(keyBg.transform, "Num", (i + 1).ToString(), 13f, TextAlignmentOptions.Center);
                keyTxt.color = new Color(0.32f, 0.85f, 1.00f);
                Stretch(keyTxt.rectTransform, 0f, 0f, 0f, 0f);

                var titleTxt = CreateText(row.transform, "Title", def.TitleRO.ToUpperInvariant(), 14.5f, TextAlignmentOptions.Left);
                SetRect(titleTxt.rectTransform, new Vector2(0f, 0.50f), new Vector2(0.68f, 1f), new Vector2(46f, 0f), new Vector2(-4f, -6f));

                var lvlTxt = CreateText(row.transform, "Level", "LV 0/5", 12.5f, TextAlignmentOptions.Right);
                lvlTxt.color = new Color(0.62f, 0.72f, 0.84f);
                SetRect(lvlTxt.rectTransform, new Vector2(0.60f, 0.50f), new Vector2(0.79f, 1f), Vector2.zero, new Vector2(-6f, -6f));

                string compactEffect = i < CompactResearchEffects.Length ? CompactResearchEffects[i] : def.DescriptionRO;
                var effectTxt = CreateText(row.transform, "Effect", compactEffect, 12.5f, TextAlignmentOptions.Left);
                effectTxt.fontStyle = FontStyles.Normal;
                effectTxt.color = new Color(0.74f, 0.83f, 0.93f);
                SetRect(effectTxt.rectTransform, new Vector2(0f, 0f), new Vector2(0.79f, 0.50f), new Vector2(46f, 6f), new Vector2(-6f, 0f));

                var priceChip = CreateBox(row.transform, "PriceChip",
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-12f, 0f), new Vector2(104f, 38f),
                    new Color(0.12f, 0.48f, 0.68f, 1f));
                priceChip.GetComponent<Image>().raycastTarget = false;
                var costTxt = CreateText(priceChip.transform, "Cost", "2 JC", 14.5f, TextAlignmentOptions.Center);
                Stretch(costTxt.rectTransform, 4f, 0f, -4f, 0f);

                _rows.Add(new ResearchRowUI
                {
                    Id = def.Id,
                    BgImage = row.GetComponent<Image>(),
                    TitleText = titleTxt,
                    LevelText = lvlTxt,
                    EffectText = effectTxt,
                    BuyButton = btn,
                    PriceBg = priceChip.GetComponent<Image>(),
                    CostText = costTxt
                });
            }

            // Right Top: RAFINĂRIE ALIAJE
            var refCard = CreateBox(win.transform, "RefineryCard",
                new Vector2(0.57f, 0.54f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.088f, 0.110f, 0.152f, 0.94f));
            SetRect(refCard.GetComponent<RectTransform>(), new Vector2(0.57f, 0.56f), new Vector2(1f, 1f), new Vector2(8f, 8f), new Vector2(-16f, -72f));

            var refAccent = CreateBox(refCard.transform, "Accent",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3f), new Color(0.98f, 0.57f, 0.24f, 1f));
            refAccent.GetComponent<Image>().raycastTarget = false;

            var refTitle = CreateText(refCard.transform, "RefTitle", "RAFINĂRIE AUTOMATĂ DE ALIAJE", 14f, TextAlignmentOptions.Left);
            refTitle.color = new Color(0.98f, 0.65f, 0.28f);
            SetRect(refTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0.72f, 1f), new Vector2(16f, -38f), new Vector2(-6f, -8f));

            var refBadge = CreateBox(refCard.transform, "StatusBadge",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-14f, -12f), new Vector2(108f, 24f),
                new Color(0.45f, 0.22f, 0.16f, 1f));
            refBadge.GetComponent<Image>().raycastTarget = false;
            _refineryBadgeBg = refBadge.GetComponent<Image>();
            _refineryBadgeText = CreateText(refBadge.transform, "Txt", "BLOCATĂ", 12f, TextAlignmentOptions.Center);
            Stretch(_refineryBadgeText.rectTransform, 0f, 0f, 0f, 0f);

            _refineryStatsText = CreateText(refCard.transform, "RefineryStats", "", 14.5f, TextAlignmentOptions.TopLeft);
            _refineryStatsText.fontStyle = FontStyles.Normal;
            SetRect(_refineryStatsText.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 14f), new Vector2(-16f, -48f));

            // Right Bottom: PRESTIGIU FRANCIZĂ (AC)
            var presCard = CreateBox(win.transform, "PrestigeCard",
                new Vector2(0.57f, 0f), new Vector2(1f, 0.56f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.110f, 0.098f, 0.088f, 0.96f));
            SetRect(presCard.GetComponent<RectTransform>(), new Vector2(0.57f, 0f), new Vector2(1f, 0.56f), new Vector2(8f, 44f), new Vector2(-16f, -6f));

            var presAccent = CreateBox(presCard.transform, "Accent",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3f), new Color(0.96f, 0.72f, 0.14f, 1f));
            presAccent.GetComponent<Image>().raycastTarget = false;

            var presTitle = CreateText(presCard.transform, "PresTitle", "FRANCIZĂ CORPORATIVĂ (PRESTIGIU)", 14f, TextAlignmentOptions.Left);
            presTitle.color = new Color(1.00f, 0.82f, 0.25f);
            SetRect(presTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -38f), new Vector2(-16f, -8f));

            _prestigeStatsText = CreateText(presCard.transform, "PrestigeStats", "", 14.5f, TextAlignmentOptions.TopLeft);
            _prestigeStatsText.fontStyle = FontStyles.Normal;
            SetRect(_prestigeStatsText.rectTransform, new Vector2(0f, 0.44f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-16f, -44f));

            // Progress bar toward 100K Cr
            var barBg = CreateBox(presCard.transform, "ProgressBG",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 78f), new Vector2(-32f, 22f),
                new Color(0.18f, 0.16f, 0.14f, 1f));
            barBg.GetComponent<Image>().raycastTarget = false;

            var barFill = CreateBox(barBg.transform, "Fill",
                Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.96f, 0.68f, 0.14f, 1f));
            _prestigeProgressFill = barFill.GetComponent<Image>();
            _prestigeProgressFill.raycastTarget = false;

            _prestigeProgressLabel = CreateText(barBg.transform, "Label", "0%  (0 / 100K Cr)", 12.5f, TextAlignmentOptions.Center);
            Stretch(_prestigeProgressLabel.rectTransform, 6f, 0f, -6f, 0f);

            _prestigeButton = CreateButton(presCard.transform, "PrestigeBtn", "LANSARE FRANCIZĂ",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(-32f, 48f),
                new Color(0.84f, 0.54f, 0.10f, 1f), out _prestigeButtonLabel);
            _prestigeButtonBg = _prestigeButton.GetComponent<Image>();
            _prestigeButton.onClick.AddListener(OnPrestigeClicked);

            // Footer strip (34px) with quick Save & 2-click Wipe Save buttons
            var footer = CreateBox(win.transform, "Footer",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 34f),
                new Color(0.05f, 0.065f, 0.095f, 1f));
            var footerTxt = CreateText(footer.transform, "Hint",
                "[1-6] Cercetare   •   [TAB] Magazin   •   JC & AC sunt permanente   •   [ESC] Închide",
                12.5f, TextAlignmentOptions.Left);
            footerTxt.fontStyle = FontStyles.Normal;
            footerTxt.color = new Color(0.66f, 0.75f, 0.86f);
            Stretch(footerTxt.rectTransform, 16f, 0f, -270f, 0f);

            var saveBtn = CreateButton(footer.transform, "SaveBtn", "SALVEAZĂ [F5]",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-142f, 0f), new Vector2(118f, 24f),
                new Color(0.14f, 0.36f, 0.28f, 1f), out _saveBtnLabel);
            _saveBtnLabel.fontSize = 11.5f;
            saveBtn.onClick.AddListener(OnSaveClicked);

            var wipeBtn = CreateButton(footer.transform, "WipeBtn", "RESET SALVARE",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-14f, 0f), new Vector2(120f, 24f),
                new Color(0.36f, 0.16f, 0.18f, 1f), out _wipeBtnLabel);
            _wipeBtnBg = wipeBtn.GetComponent<Image>();
            _wipeBtnLabel.fontSize = 11.5f;
            wipeBtn.onClick.AddListener(OnWipeSaveClicked);

            _modalRoot.SetActive(false);
        }

        private void OnSaveClicked()
        {
            if (SaveManager.Instance != null)
                SaveManager.Instance.SaveGame();
            _saveFlashTimer = 1.6f;
            UpdateUtilityButtons();
        }

        private void OnWipeSaveClicked()
        {
            if (!_confirmingWipeSave)
            {
                _confirmingWipeSave = true;
                _confirmWipeTimer = 3.5f;
                UpdateUtilityButtons();
                return;
            }

            _confirmingWipeSave = false;
            if (!InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades))
                upgrades = FindFirstObjectByType<PlayerUpgrades>();
            if (SaveManager.Instance != null)
                SaveManager.Instance.ResetSaveData(upgrades);

            UpdateUtilityButtons();
            RefreshContent();
        }

        private void UpdateUtilityButtons()
        {
            if (_saveBtnLabel != null)
                _saveBtnLabel.text = _saveFlashTimer > 0f ? "SALVAT ✓" : "SALVEAZĂ [F5]";

            if (_wipeBtnLabel != null && _wipeBtnBg != null)
            {
                _wipeBtnLabel.text = _confirmingWipeSave ? "CONFIRMĂ WIPE?" : "RESET SALVARE";
                _wipeBtnBg.color = _confirmingWipeSave
                    ? new Color(0.80f, 0.18f, 0.16f, 1f)
                    : new Color(0.36f, 0.16f, 0.18f, 1f);
            }
        }

        private void OnPrestigeClicked()
        {
            if (PrestigeManager.Instance == null || !PrestigeManager.Instance.CanPrestige)
                return;

            if (!_confirmingPrestige)
            {
                _confirmingPrestige = true;
                _confirmResetTimer = 4.0f;
                RefreshDynamicPanels();
                return;
            }

            _confirmingPrestige = false;
            if (PrestigeManager.Instance.TryExecuteFranchisePrestige())
                Hide();
        }

        private void RefreshContent()
        {
            var econ = EconomyManager.Instance;
            var resMgr = ResearchManager.Instance;
            if (econ == null || resMgr == null) return;

            long jc = econ.ResearchTokens;
            var defs = ResearchManager.Definitions;

            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                var def = defs[(int)row.Id];
                int lvl = resMgr.GetLevel(row.Id);
                bool maxed = resMgr.IsMaxed(row.Id);

                row.LevelText.text = $"LV {lvl}/{def.MaxLevel}";

                if (maxed)
                {
                    row.CostText.text = "MAX";
                    row.PriceBg.color = new Color(0.62f, 0.48f, 0.12f, 1f);
                    row.BgImage.color = new Color(0.10f, 0.15f, 0.14f, 0.88f);
                    row.BuyButton.interactable = false;
                }
                else
                {
                    long cost = resMgr.GetNextCostJc(row.Id);
                    bool affordable = jc >= cost;
                    row.CostText.text = $"{cost} JC";
                    row.PriceBg.color = affordable ? new Color(0.12f, 0.52f, 0.74f, 1f) : new Color(0.20f, 0.24f, 0.31f, 1f);
                    row.CostText.color = affordable ? Color.white : new Color(0.62f, 0.68f, 0.76f, 1f);
                    row.BgImage.color = affordable ? new Color(0.13f, 0.17f, 0.24f, 0.98f) : new Color(0.095f, 0.115f, 0.155f, 0.72f);
                    row.BuyButton.interactable = affordable;
                }
            }

            RefreshDynamicPanels();
        }

        private void RefreshDynamicPanels()
        {
            var econ = EconomyManager.Instance;
            if (econ == null) return;

            if (_headerWalletText != null)
            {
                _headerWalletText.text =
                    $"<color=#FBBF24>{econ.Credits.Format()} Cr</color>   •   <color=#38BDF8>{econ.ResearchTokens} JC</color>   •   <color=#FFD166>{econ.CorporateShares.Format()} AC (x{econ.PrestigeGlobalMultiplierBig.Format(2, false)})</color>";
            }

            if (_refineryStatsText != null)
            {
                int refLvl = ResearchManager.AlloyRefineryLevel;
                var refCtrl = AlloyRefineryController.Instance;
                long crafted = refCtrl != null ? refCtrl.TotalAlloysCrafted : 0;

                if (refLvl <= 0)
                {
                    if (_refineryBadgeText != null) _refineryBadgeText.text = "BLOCATĂ";
                    if (_refineryBadgeBg != null) _refineryBadgeBg.color = new Color(0.46f, 0.20f, 0.18f, 1f);
                    _refineryStatsText.text =
                        "Deblocare:  <b>[4] Cuptor Industrial (3 JC)</b>\n" +
                        "Efect:  Topește automat Silozul în <b>8 Aliaje</b> (x1.65 – x3.60)\n" +
                        "<color=#94A3B8>Zero acțiune manuală — funcționează lângă Tocător.</color>";
                }
                else
                {
                    float interval = refCtrl != null ? refCtrl.SmeltIntervalSeconds : 4f;
                    if (_refineryBadgeText != null) _refineryBadgeText.text = $"ACTIVĂ LV {refLvl}";
                    if (_refineryBadgeBg != null) _refineryBadgeBg.color = new Color(0.11f, 0.50f, 0.28f, 1f);
                    _refineryStatsText.text =
                        $"Ciclu topire:  <b>{interval:F1}s</b>   •   Calitate:  <color=#56F08A><b>+{Mathf.RoundToInt((refLvl - 1) * 20f)}%</b></color>\n" +
                        $"Aliaje produse:  <color=#FFD166><b>{crafted}</b></color>   •   Rețete active:  <b>8 / 8</b>\n" +
                        "<color=#94A3B8>Prioritate automată pe cel mai valoros material din Siloz.</color>";
                }
            }

            if (_prestigeStatsText != null && PrestigeManager.Instance != null)
            {
                var pm = PrestigeManager.Instance;
                BigDouble claimable = pm.CalculateClaimableShares();
                double bonusPct = ResearchManager.ShareBonusPerAc * 100.0;
                BigDouble nextMult = BigDouble.One + ((econ.CorporateShares + claimable) * ResearchManager.ShareBonusPerAc);

                _prestigeStatsText.text =
                    $"Francize:  <b>{pm.PrestigeCount}</b>   •   Acțiuni:  <color=#FFD166><b>{econ.CorporateShares.Format()} AC</b></color>\n" +
                    $"Multiplicator global:  <color=#56F08A><b>x{econ.PrestigeGlobalMultiplierBig.Format(2, false)}</b></color>  (+{bonusPct:F0}% / AC)\n" +
                    $"<color=#94A3B8>Reset: Credite, Siloz, Magazin   |   Păstrează: JC & AC</color>";

                float prog = Mathf.Clamp01(pm.ProgressNormalized);
                if (_prestigeProgressFill != null)
                    _prestigeProgressFill.rectTransform.anchorMax = new Vector2(prog, 1f);
                if (_prestigeProgressLabel != null)
                {
                    _prestigeProgressLabel.text = prog >= 1f
                        ? $"PRAG ATINS  ({econ.TotalCreditsRun.Format()} Cr)"
                        : $"{Mathf.RoundToInt(prog * 100f)}%  ({econ.TotalCreditsRun.Format()} / 100K Cr)";
                }

                if (_prestigeButton != null && _prestigeButtonLabel != null)
                {
                    bool can = pm.CanPrestige;
                    _prestigeButton.interactable = can;
                    if (!can)
                    {
                        _prestigeButtonBg.color = new Color(0.24f, 0.22f, 0.20f, 1f);
                        _prestigeButtonLabel.text = "NECESITĂ 100K Cr ÎN RUN";
                    }
                    else if (_confirmingPrestige)
                    {
                        _prestigeButtonBg.color = new Color(0.84f, 0.26f, 0.16f, 1f);
                        _prestigeButtonLabel.text = $"CONFIRMĂ RESET?  (+{claimable.Format()} AC → x{nextMult.Format(2, false)})";
                    }
                    else
                    {
                        _prestigeButtonBg.color = new Color(0.86f, 0.56f, 0.10f, 1f);
                        _prestigeButtonLabel.text = $"LANSARE FRANCIZĂ  (+{claimable.Format()} AC)";
                    }
                }
            }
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
            labelTxt = CreateText(go.transform, "Label", label, 14.5f, TextAlignmentOptions.Center);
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
