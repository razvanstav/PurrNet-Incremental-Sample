using System.Collections.Generic;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static ProgressiveSample.WorkshopMenuWindow;

namespace ProgressiveSample
{
    public class ResearchAndPrestigeUI : MonoBehaviour
    {
        public static ResearchAndPrestigeUI Instance { get; private set; }

        private GameObject _modalRoot;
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
        private TMP_Text _coreStatsText;
        private Image _coreProgressFill;
        private TMP_Text _coreProgressLabel;
        private Button _coreButton;
        private Image _coreButtonBg;
        private TMP_Text _coreButtonLabel;
        private bool _confirmingCoreAscension;
        private float _confirmCoreTimer;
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
            "−14% căldură · +22% răcire",
            "+1,5× la lovituri critice · +3% șansă de JC",
            "+25% viteză și capacitate pentru drone",
            "Activează și accelerează topirea aliajelor",
            "+15% la creșterile de pe bursă",
            "+6% venit pentru fiecare acțiune",
            $"+25% rază · +20% din impact · copaci până la {PlayerDash.MaxWoodShockRadius:0} m",
            "+35% fragmente la ascensiune · +20% rază pentru relee"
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
            public WorkshopPartIcon Illustration;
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
            if (CoreVictoryUI.BlocksGameInput) return;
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
                    int digit = ReadPressedDigit1To8(kb);
                    if (digit > 0 && digit <= _rows.Count && ResearchManager.Instance != null)
                    {
                        BuyResearch(digit - 1);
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

                if (_confirmingCoreAscension)
                {
                    _confirmCoreTimer -= Time.unscaledDeltaTime;
                    if (_confirmCoreTimer <= 0f)
                    {
                        _confirmingCoreAscension = false;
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

        private static int ReadPressedDigit1To8(Keyboard kb)
        {
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 1;
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 2;
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 3;
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) return 4;
            if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) return 5;
            if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame) return 6;
            if (kb.digit7Key.wasPressedThisFrame || kb.numpad7Key.wasPressedThisFrame) return 7;
            if (kb.digit8Key.wasPressedThisFrame || kb.numpad8Key.wasPressedThisFrame) return 8;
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
            _confirmingCoreAscension = false;
            _confirmingWipeSave = false;
            UpdateUtilityButtons();
            _modalRoot.SetActive(true);
            _modalRoot.transform.SetAsLastSibling();
            if (MissionMapUI.IsOpen) MissionMapUI.Instance.Hide();

            if (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen)
                shop.Hide();
            if (SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen)
                SettingsModalUI.Instance.Hide();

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
            _confirmingCoreAscension = false;
            _modalRoot.SetActive(false);

            if (!WorkshopUI.MenuOpen && InputManager.Instance != null)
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

            _modalRoot = new GameObject("CS_TacticalLabModal", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(targetCanvas.transform, false);
            Stretch(_modalRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _modalRoot.GetComponent<Image>().color = new Color(.055f, .075f, .065f, .72f);
            var win = CreateWindow(_modalRoot.transform, Page.Lab, Hide, out var header);

            _headerWalletText = CreateText(header.transform, "Wallet", "0 Cr  •  0 JC  •  0 AC", 15.5f, TextAlignmentOptions.Center);
            SetRect(_headerWalletText.rectTransform, new Vector2(0.47f, 0f), new Vector2(0.93f, 1f), Vector2.zero, Vector2.zero);

            // Close button [X]
            // Left Column: CERCETARE PERMANENTĂ (JC)
            var leftCol = CreateBox(win.transform, "ResearchColumn",
                new Vector2(0f, 0f), new Vector2(0.57f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, WorkshopUI.Panel);
            SetRect(leftCol.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0.57f, 1f), new Vector2(16f, 44f), new Vector2(-8f, -72f));

            var leftAccent = CreateBox(leftCol.transform, "Accent",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3f), WorkshopUI.Mint);
            leftAccent.GetComponent<Image>().raycastTarget = false;

            var leftHeader = CreateText(leftCol.transform, "ColTitle", "Cercetare permanentă", 20f, TextAlignmentOptions.Left);
            leftHeader.fontStyle = FontStyles.Bold;
            leftHeader.color = WorkshopUI.Mint;
            SetRect(leftHeader.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -36f), new Vector2(-14f, -6f));

            var defs = ResearchManager.Definitions;
            _rows.Clear();
            float rowHeight = 56f;
            float spacing = 5f;

            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                var row = CreateBox(leftCol.transform, $"ResearchRow_{def.Id}",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -39f - i * (rowHeight + spacing)), new Vector2(-20f, rowHeight),
                    WorkshopUI.Raised);

                WorkshopUI.Round(row.GetComponent<Image>());
                var btn = row.AddComponent<Button>();
                int rowIndex = i;
                btn.onClick.AddListener(() => BuyResearch(rowIndex));
                var art = WorkshopPartIcon.Add(row.transform, 17 + (int)def.Id, new Vector2(32f, -28f), 48);

                // Keycap [1..8]
                var keyBg = CreateBox(row.transform, "KeyBadge",
                    Vector2.zero, Vector2.zero, Vector2.zero,
                    new Vector2(3f, 2f), new Vector2(15f, 15f),
                    WorkshopUI.Panel);
                keyBg.GetComponent<Image>().raycastTarget = false;
                var keyTxt = CreateText(keyBg.transform, "Num", (i + 1).ToString(), 11f, TextAlignmentOptions.Center);
                keyTxt.color = WorkshopUI.Mint;
                Stretch(keyTxt.rectTransform, 0f, 0f, 0f, 0f);

                var titleTxt = CreateText(row.transform, "Title", def.TitleRO, 17f, TextAlignmentOptions.Left);
                titleTxt.fontStyle = FontStyles.Bold;
                SetRect(titleTxt.rectTransform, new Vector2(0f, 0.50f), new Vector2(0.65f, 1f), new Vector2(68f, 0f), new Vector2(-4f, -4f));

                var lvlTxt = CreateText(row.transform, "Level", "Niv. 0/5", 13f, TextAlignmentOptions.Right);
                lvlTxt.color = WorkshopUI.Muted;
                SetRect(lvlTxt.rectTransform, new Vector2(0.60f, 0.50f), new Vector2(0.79f, 1f), Vector2.zero, new Vector2(-6f, -4f));

                string compactEffect = i < CompactResearchEffects.Length ? CompactResearchEffects[i] : def.DescriptionRO;
                var effectTxt = CreateText(row.transform, "Effect", compactEffect, 14f, TextAlignmentOptions.Left);
                effectTxt.fontStyle = FontStyles.Normal;
                effectTxt.color = WorkshopUI.Muted;
                SetRect(effectTxt.rectTransform, new Vector2(0f, 0f), new Vector2(0.79f, 0.50f), new Vector2(68f, 4f), new Vector2(-6f, 0f));

                var priceChip = CreateBox(row.transform, "PriceChip",
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-10f, 0f), new Vector2(96f, 32f),
                    new Color(0.12f, 0.48f, 0.68f, 1f));
                WorkshopUI.Round(priceChip.GetComponent<Image>());
                priceChip.GetComponent<Image>().raycastTarget = false;
                var costTxt = CreateText(priceChip.transform, "Cost", "2 JC", 15f, TextAlignmentOptions.Center);
                Stretch(costTxt.rectTransform, 4f, 0f, -4f, 0f);

                _rows.Add(new ResearchRowUI
                {
                    Id = def.Id,
                    Illustration = art,
                    BgImage = row.GetComponent<Image>(),
                    TitleText = titleTxt,
                    LevelText = lvlTxt,
                    EffectText = effectTxt,
                    BuyButton = btn,
                    PriceBg = priceChip.GetComponent<Image>(),
                    CostText = costTxt
                });
            }

            // Right Top: RAFINĂRIE ALIAJE (0.70 .. 1.0)
            var refCard = CreateBox(win.transform, "RefineryCard",
                new Vector2(0.57f, 0.70f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, WorkshopUI.Panel);
            SetRect(refCard.GetComponent<RectTransform>(), new Vector2(0.57f, 0.70f), new Vector2(1f, 1f), new Vector2(8f, 6f), new Vector2(-16f, -72f));

            var refAccent = CreateBox(refCard.transform, "Accent",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3f), new Color(0.98f, 0.57f, 0.24f, 1f));
            refAccent.GetComponent<Image>().raycastTarget = false;

            var refTitle = CreateText(refCard.transform, "RefTitle", "Rafinărie de aliaje", 19f, TextAlignmentOptions.Left);
            refTitle.fontStyle = FontStyles.Bold;
            refTitle.color = WorkshopUI.Honey;
            SetRect(refTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0.72f, 1f), new Vector2(14f, -34f), new Vector2(-6f, -6f));

            var refBadge = CreateBox(refCard.transform, "StatusBadge",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-12f, -9f), new Vector2(102f, 22f),
                new Color(0.45f, 0.22f, 0.16f, 1f));
            refBadge.GetComponent<Image>().raycastTarget = false;
            _refineryBadgeBg = refBadge.GetComponent<Image>();
            _refineryBadgeText = CreateText(refBadge.transform, "Txt", "Blocată", 11.5f, TextAlignmentOptions.Center);
            Stretch(_refineryBadgeText.rectTransform, 0f, 0f, 0f, 0f);

            _refineryStatsText = CreateText(refCard.transform, "RefineryStats", "", 15f, TextAlignmentOptions.TopLeft);
            _refineryStatsText.fontStyle = FontStyles.Normal;
            SetRect(_refineryStatsText.rectTransform, Vector2.zero, Vector2.one, new Vector2(14f, 8f), new Vector2(-14f, -38f));

            // Right Middle: PRESTIGIU FRANCIZĂ (AC) (0.35 .. 0.70)
            var presCard = CreateBox(win.transform, "PrestigeCard",
                new Vector2(0.57f, 0.35f), new Vector2(1f, 0.70f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, WorkshopUI.Panel);
            SetRect(presCard.GetComponent<RectTransform>(), new Vector2(0.57f, 0.36f), new Vector2(1f, 0.70f), new Vector2(8f, 4f), new Vector2(-16f, -4f));

            var presAccent = CreateBox(presCard.transform, "Accent",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3f), new Color(0.96f, 0.72f, 0.14f, 1f));
            presAccent.GetComponent<Image>().raycastTarget = false;

            var presTitle = CreateText(presCard.transform, "PresTitle", "Franciză", 19f, TextAlignmentOptions.Left);
            presTitle.fontStyle = FontStyles.Bold;
            presTitle.color = WorkshopUI.Honey;
            SetRect(presTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -32f), new Vector2(-14f, -6f));

            _prestigeStatsText = CreateText(presCard.transform, "PrestigeStats", "", 15f, TextAlignmentOptions.TopLeft);
            _prestigeStatsText.fontStyle = FontStyles.Normal;
            SetRect(_prestigeStatsText.rectTransform, new Vector2(0f, 0.42f), new Vector2(1f, 1f), new Vector2(14f, 0f), new Vector2(-14f, -34f));

            var barBg = CreateBox(presCard.transform, "ProgressBG",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 54f), new Vector2(-28f, 18f),
                new Color(0.18f, 0.16f, 0.14f, 1f));
            barBg.GetComponent<Image>().raycastTarget = false;

            var barFill = CreateBox(barBg.transform, "Fill",
                Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color32(113, 81, 31, 255));
            _prestigeProgressFill = barFill.GetComponent<Image>();
            _prestigeProgressFill.raycastTarget = false;

            _prestigeProgressLabel = CreateText(barBg.transform, "Label", "0%  (0 / 100K Cr)", 11.5f, TextAlignmentOptions.Center);
            Stretch(_prestigeProgressLabel.rectTransform, 6f, 0f, -6f, 0f);

            _prestigeButton = CreateButton(presCard.transform, "PrestigeBtn", "Deschide o franciză",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 10f), new Vector2(-28f, 38f),
                new Color(0.84f, 0.54f, 0.10f, 1f), out _prestigeButtonLabel);
            _prestigeButtonLabel.fontSize = 16f;
            _prestigeButtonBg = _prestigeButton.GetComponent<Image>();
            _prestigeButton.onClick.AddListener(OnPrestigeClicked);

            // Right Bottom: Ascensiunea miezului (0.0 .. 0.36)
            var coreCard = CreateBox(win.transform, "CoreAscensionCard",
                new Vector2(0.57f, 0f), new Vector2(1f, 0.36f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.115f, 0.082f, 0.145f, 0.96f));
            SetRect(coreCard.GetComponent<RectTransform>(), new Vector2(0.57f, 0f), new Vector2(1f, 0.36f), new Vector2(8f, 44f), new Vector2(-16f, -4f));

            var coreAccent = CreateBox(coreCard.transform, "Accent",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3f), new Color(0.78f, 0.38f, 1.00f, 1f));
            coreAccent.GetComponent<Image>().raycastTarget = false;

            var coreTitle = CreateText(coreCard.transform, "CoreTitle", "Ascensiunea miezului", 19f, TextAlignmentOptions.Left);
            coreTitle.fontStyle = FontStyles.Bold;
            coreTitle.color = new Color32(216, 186, 233, 255);
            SetRect(coreTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -32f), new Vector2(-14f, -6f));

            _coreStatsText = CreateText(coreCard.transform, "CoreStats", "", 15f, TextAlignmentOptions.TopLeft);
            _coreStatsText.fontStyle = FontStyles.Normal;
            SetRect(_coreStatsText.rectTransform, new Vector2(0f, 0.42f), new Vector2(1f, 1f), new Vector2(14f, 0f), new Vector2(-14f, -34f));

            var coreBarBg = CreateBox(coreCard.transform, "CoreProgressBG",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 54f), new Vector2(-28f, 18f),
                new Color(0.18f, 0.13f, 0.24f, 1f));
            coreBarBg.GetComponent<Image>().raycastTarget = false;

            var coreBarFill = CreateBox(coreBarBg.transform, "Fill",
                Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color32(106, 68, 128, 255));
            _coreProgressFill = coreBarFill.GetComponent<Image>();
            _coreProgressFill.raycastTarget = false;

            _coreProgressLabel = CreateText(coreBarBg.transform, "Label", "0%  (0 / 50 AC)", 11.5f, TextAlignmentOptions.Center);
            Stretch(_coreProgressLabel.rectTransform, 6f, 0f, -6f, 0f);

            _coreButton = CreateButton(coreCard.transform, "CoreBtn", "Pornește ascensiunea",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 10f), new Vector2(-28f, 38f),
                new Color(0.56f, 0.24f, 0.78f, 1f), out _coreButtonLabel);
            _coreButtonLabel.fontSize = 16f;
            _coreButtonBg = _coreButton.GetComponent<Image>();
            _coreButton.onClick.AddListener(OnCoreAscensionClicked);

            // Footer strip (34px) with quick Save & 2-click Wipe Save buttons
            var footer = CreateBox(win.transform, "Footer",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 34f),
                WorkshopUI.Ink);
            var footerTxt = CreateText(footer.transform, "Hint",
                "Tastele 1–8 cumpără cercetări.",
                12f, TextAlignmentOptions.Left);
            footerTxt.fontStyle = FontStyles.Normal;
            footerTxt.color = WorkshopUI.Muted;
            Stretch(footerTxt.rectTransform, 16f, 0f, -310f, 0f);

            var saveBtn = CreateButton(footer.transform, "SaveBtn", "Salvează · F5",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-170f, 0f), new Vector2(118f, 28f),
                new Color(0.14f, 0.36f, 0.28f, 1f), out _saveBtnLabel);
            _saveBtnLabel.fontSize = 14f;
            saveBtn.onClick.AddListener(OnSaveClicked);

            var wipeBtn = CreateButton(footer.transform, "WipeBtn", "Șterge salvarea",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-14f, 0f), new Vector2(148f, 28f),
                new Color(0.36f, 0.16f, 0.18f, 1f), out _wipeBtnLabel);
            _wipeBtnBg = wipeBtn.GetComponent<Image>();
            _wipeBtnLabel.fontSize = 14f;
            wipeBtn.onClick.AddListener(OnWipeSaveClicked);

            _modalRoot.SetActive(false);
        }

        private void BuyResearch(int index)
        {
            var row = _rows[index];
            if (!ResearchManager.Instance || !ResearchManager.Instance.TryPurchase(row.Id)) return;
            row.Illustration.Purchased();
            RefreshContent();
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
                _saveBtnLabel.text = _saveFlashTimer > 0f ? "Salvat" : "Salvează · F5";

            if (_wipeBtnLabel != null && _wipeBtnBg != null)
            {
                _wipeBtnLabel.text = _confirmingWipeSave ? "Confirmi ștergerea?" : "Șterge salvarea";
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

        private void OnCoreAscensionClicked()
        {
            if (PrestigeManager.Instance == null || !PrestigeManager.Instance.CanCoreAscend)
                return;

            if (!_confirmingCoreAscension)
            {
                _confirmingCoreAscension = true;
                _confirmCoreTimer = 4.0f;
                RefreshDynamicPanels();
                return;
            }

            _confirmingCoreAscension = false;
            if (PrestigeManager.Instance.TryExecuteCoreAscension())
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

                row.LevelText.text = $"Niv. {lvl}/{def.MaxLevel}";

                if (maxed)
                {
                    row.CostText.text = "Maxim";
                    row.CostText.color = WorkshopUI.Mint;
                    row.PriceBg.color = WorkshopUI.Panel;
                    row.BgImage.color = WorkshopUI.Raised;
                    row.BuyButton.interactable = false;
                }
                else
                {
                    long cost = resMgr.GetNextCostJc(row.Id);
                    bool affordable = jc >= cost;
                    row.CostText.text = $"{cost} JC";
                    row.PriceBg.color = affordable ? WorkshopUI.Honey : WorkshopUI.Panel;
                    row.CostText.color = affordable ? WorkshopUI.Ink : WorkshopUI.Muted;
                    row.BgImage.color = WorkshopUI.Raised;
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
                string fmStr = econ.CoreShards > BigDouble.Zero
                    ? $"  •  <color=#DBBEEB>{econ.CoreShards.Format()} FM</color>"
                    : "";
                _headerWalletText.text =
                    $"<color=#F6CD80>{econ.Credits.Format()} Cr</color>  •  <color=#ADDCCD>{econ.ResearchTokens} JC</color>  •  <color=#FFD166>{econ.CorporateShares.Format()} AC</color>{fmStr}  <color=#ADDCCD>(x{econ.PrestigeGlobalMultiplierBig.Format(2, false)})</color>";
            }

            if (_refineryStatsText != null)
            {
                int refLvl = AlloyRefineryController.FurnaceLevel;
                var refCtrl = AlloyRefineryController.Instance;
                long crafted = refCtrl != null ? refCtrl.TotalAlloysCrafted : 0;

                if (refLvl <= 0)
                {
                    if (_refineryBadgeText != null) _refineryBadgeText.text = "Blocată";
                    if (_refineryBadgeBg != null) _refineryBadgeBg.color = new Color(0.46f, 0.20f, 0.18f, 1f);
                    _refineryStatsText.text = "Cercetează Cuptorul industrial pentru a topi automat resursele din siloz.";
                }
                else
                {
                    float interval = refCtrl != null ? refCtrl.SmeltIntervalSeconds : 4f;
                    string activeRec = refCtrl != null ? refCtrl.ActiveRecipeNameRO : "—";
                    string progress = refCtrl && refCtrl.IsSmelting ? $"   ·   {refCtrl.SmeltProgressNormalized:P0}" : "";
                    if (_refineryBadgeText != null) _refineryBadgeText.text = $"Nivel {refLvl}";
                    if (_refineryBadgeBg != null) _refineryBadgeBg.color = new Color(0.11f, 0.50f, 0.28f, 1f);
                    _refineryStatsText.text = $"{activeRec}{progress}\n{interval:0.#} s pe ciclu   ·   {crafted} aliaje produse";
                }
            }

            if (_prestigeStatsText != null && PrestigeManager.Instance != null)
            {
                var pm = PrestigeManager.Instance;
                BigDouble claimable = pm.CalculateClaimableShares();
                double bonusPct = ResearchManager.ShareBonusPerAc * 100.0;

                _prestigeStatsText.text =
                    $"{pm.PrestigeCount} francize   ·   +{bonusPct:F0}% venit pe acțiune\n" +
                    "Reiei creditele, silozul și îmbunătățirile de la zero. Cercetarea rămâne.";

                float prog = Mathf.Clamp01(pm.ProgressNormalized);
                if (_prestigeProgressFill != null)
                    _prestigeProgressFill.rectTransform.anchorMax = new Vector2(prog, 1f);
                if (_prestigeProgressLabel != null)
                {
                    _prestigeProgressLabel.text = prog >= 1f
                        ? $"Prag atins · {econ.TotalCreditsRun.Format()} Cr"
                        : $"{econ.TotalCreditsRun.Format()} / 100k Cr";
                }

                if (_prestigeButton != null && _prestigeButtonLabel != null)
                {
                    bool can = pm.CanPrestige;
                    _prestigeButton.interactable = can;
                    _prestigeButtonLabel.color = can && !_confirmingPrestige ? WorkshopUI.Ink : WorkshopUI.Cream;
                    if (!can)
                    {
                        _prestigeButtonBg.color = new Color(0.24f, 0.22f, 0.20f, 1f);
                        _prestigeButtonLabel.text = "Deschide o franciză";
                    }
                    else if (_confirmingPrestige)
                    {
                        _prestigeButtonBg.color = new Color(0.84f, 0.26f, 0.16f, 1f);
                        _prestigeButtonLabel.text = $"Confirmi resetarea pentru {claimable.Format()} AC?";
                    }
                    else
                    {
                        _prestigeButtonBg.color = WorkshopUI.Honey;
                        _prestigeButtonLabel.text = $"Deschide o franciză  (+{claimable.Format()} AC)";
                    }
                }
            }

            if (_coreStatsText != null && PrestigeManager.Instance != null)
            {
                var pm = PrestigeManager.Instance;
                BigDouble claimFm = pm.CalculateClaimableCoreShards();

                _coreStatsText.text =
                    $"{pm.CoreAscensionCount} ascensiuni   ·   {econ.CoreShards.Format()} FM\n" +
                    "Reiei progresul francizei și consumi toate acțiunile. Păstrezi cercetarea și fragmentele.";

                float coreProg = Mathf.Clamp01(pm.CoreAscensionProgressNormalized);
                if (_coreProgressFill != null)
                    _coreProgressFill.rectTransform.anchorMax = new Vector2(coreProg, 1f);
                if (_coreProgressLabel != null)
                {
                    _coreProgressLabel.text = coreProg >= 1f
                        ? $"Prag atins · {econ.CorporateShares.Format()} AC"
                        : $"{econ.CorporateShares.Format()} / 50 AC";
                }

                if (_coreButton != null && _coreButtonLabel != null)
                {
                    bool canCore = pm.CanCoreAscend;
                    _coreButton.interactable = canCore;
                    _coreButtonLabel.color = canCore && !_confirmingCoreAscension ? WorkshopUI.Ink : WorkshopUI.Cream;
                    if (!canCore)
                    {
                        _coreButtonBg.color = new Color(0.22f, 0.18f, 0.28f, 1f);
                        _coreButtonLabel.text = "Pornește ascensiunea";
                    }
                    else if (_confirmingCoreAscension)
                    {
                        _coreButtonBg.color = new Color(0.84f, 0.22f, 0.34f, 1f);
                        _coreButtonLabel.text = $"Confirmi resetarea pentru {claimFm.Format()} FM?";
                    }
                    else
                    {
                        _coreButtonBg.color = WorkshopUI.Honey;
                        _coreButtonLabel.text = $"Pornește ascensiunea  (+{claimFm.Format()} FM)";
                    }
                }
            }
        }

    }
}
