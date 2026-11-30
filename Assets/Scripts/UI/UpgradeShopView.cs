using System.Collections.Generic;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProgressiveSample
{
    /// <summary>
    /// Counter-Strike 2 inspired 4-column Tactical Buy Menu:
    /// Clean numbered categories (1. JUCĂTOR, 2. ASPIRATOR, 3. TOCĂTOR, 4. DRONE),
    /// compact scannable cards with zero text clutter, 1-click buy or CS keyboard buy (1-4 -> 1-6),
    /// [Q] multiplier toggle, and instant tab switch to [R] Laborator & Franciză.
    /// </summary>
    public class UpgradeShopView : MonoBehaviour
    {
        public static int CurrentBuyMultiplier { get; private set; } = 1;

        [SerializeField] private GameObject _panel;
        [SerializeField] private Transform _entriesContainer;
        [SerializeField] private UpgradeEntryView _entryPrefab;
        [SerializeField] private GameObject _winPanel;

        private PlayerUpgrades _upgrades;
        private bool _initialized;
        private int _openedFrame = -1;

        // Tactical CS-style Buy Menu runtime hierarchy
        private GameObject _tacticalRoot;
        private TMP_FontAsset _font;
        private TMP_Text _walletText;
        private TMP_Text _buyMultLabel;
        private TMP_Text _footerHintText;
        private int _selectedColumn = -1; // -1 = none, 0..3 = keyboard-focused column

        private readonly List<ColumnUI> _columns = new();
        private readonly List<CardUI> _allCards = new();

        private class ColumnUI
        {
            public int Index;
            public string Title;
            public Color Accent;
            public Image HeaderBg;
            public Image TopAccent;
            public readonly List<CardUI> Cards = new();
        }

        private class CardUI
        {
            public int ColumnIndex;
            public int SlotNumber; // 1..6
            public UpgradeType Type;
            public string ShortTitle;
            public Button Button;
            public Image BgImage;
            public Image KeyBadgeBg;
            public TMP_Text KeyBadgeText;
            public TMP_Text TitleText;
            public TMP_Text LevelText;
            public TMP_Text StatText;
            public Image PriceBg;
            public TMP_Text PriceText;
        }

        private struct CategorySpec
        {
            public string Title;
            public Color Accent;
            public (UpgradeType Type, string ShortTitle)[] Items;
        }

        private static readonly CategorySpec[] Categories =
        {
            new()
            {
                Title = "1 · JUCĂTOR",
                Accent = new Color(0.96f, 0.65f, 0.14f, 1f),
                Items = new[]
                {
                    (UpgradeType.Damage, "IMPACT DASH"),
                    (UpgradeType.DashDistance, "PROPULSIE"),
                    (UpgradeType.MoveSpeed, "VITEZĂ"),
                    (UpgradeType.InventorySpace, "RUCSAC"),
                    (UpgradeType.WoodPerTree, "RANDAMENT"),
                    (UpgradeType.PiercingTier, "PENETRARE")
                }
            },
            new()
            {
                Title = "2 · VORTEX & ȘOC",
                Accent = new Color(0.22f, 0.74f, 0.97f, 1f),
                Items = new[]
                {
                    (UpgradeType.VacuumRange, "RAZĂ VORTEX"),
                    (UpgradeType.VacuumForce, "TRACȚIUNE"),
                    (UpgradeType.ShockwaveRadius, "UNDĂ ȘOC DASH"),
                    (UpgradeType.WinGame, "CONTRACT 1M")
                }
            },
            new()
            {
                Title = "3 · TOCĂTOR",
                Accent = new Color(0.98f, 0.57f, 0.24f, 1f),
                Items = new[]
                {
                    (UpgradeType.ShredderRpm, "TURAȚIE RPM"),
                    (UpgradeType.SiloCapacity, "SILOZ BRUT"),
                    (UpgradeType.ShredderBlades, "LAME PARALELE"),
                    (UpgradeType.ShredValue, "VALOARE & CRIT")
                }
            },
            new()
            {
                Title = "4 · AUTOMATIZARE",
                Accent = new Color(0.20f, 0.83f, 0.60f, 1f),
                Items = new[]
                {
                    (UpgradeType.DroneCount, "FLOTĂ DRONE"),
                    (UpgradeType.DroneSpeed, "LASER & VITEZĂ"),
                    (UpgradeType.DroneRingReach, "RADAR INELE"),
                    (UpgradeType.FieldRelayCount, "RELEE CÂMP [G]")
                }
            }
        };

        public bool IsOpen => _tacticalRoot != null && _tacticalRoot.activeSelf;
        public int OpenedFrame => _openedFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            CurrentBuyMultiplier = 1;
        }

        private void Awake()
        {
            InstanceHandler.RegisterInstance(this);
            HideLegacyShopVisuals();
            if (_winPanel) _winPanel.SetActive(false);
        }

        private void HideLegacyShopVisuals()
        {
            if (_panel == null) return;

            if (_panel == gameObject)
            {
                // _panel is our own host GameObject in GameScene: keep host active so Update() always runs,
                // while disabling the legacy full-screen Image and legacy child panels.
                if (TryGetComponent<Image>(out var rootImg))
                    rootImg.enabled = false;

                for (int i = 0; i < transform.childCount; i++)
                {
                    var child = transform.GetChild(i).gameObject;
                    if (child != _tacticalRoot && child != _winPanel)
                        child.SetActive(false);
                }
            }
            else
            {
                _panel.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (InputManager.Instance != null && IsOpen)
                InputManager.Instance.EnableMenuControls();
        }

        private void OnDisable()
        {
            if (IsOpen && InputManager.Instance != null)
                InputManager.Instance.EnableGameControls();
        }

        private void OnDestroy()
        {
            InstanceHandler.UnregisterInstance<UpgradeShopView>();
            Unsubscribe();
            if (_tacticalRoot != null)
                Destroy(_tacticalRoot);
        }

        private void Update()
        {
            if (!IsOpen) return;

            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.qKey.wasPressedThisFrame)
            {
                CycleBuyMultiplier();
                return;
            }

            if (kb.backspaceKey.wasPressedThisFrame || kb.digit0Key.wasPressedThisFrame)
            {
                _selectedColumn = -1;
                Refresh();
                return;
            }

            int digit = ReadPressedDigit1To6(kb);
            if (digit > 0)
            {
                if (_selectedColumn < 0)
                {
                    if (digit <= _columns.Count)
                    {
                        _selectedColumn = digit - 1;
                        Refresh();
                    }
                }
                else
                {
                    var col = _columns[_selectedColumn];
                    if (digit <= col.Cards.Count)
                    {
                        BuyCard(col.Cards[digit - 1].Type);
                    }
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

        public void Setup()
        {
            if (!_initialized)
            {
                if (!InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades))
                    upgrades = FindFirstObjectByType<PlayerUpgrades>();

                if (upgrades != null)
                {
                    _upgrades = upgrades;
                    _upgrades.onUpgradesChanged += Refresh;
                    _initialized = true;
                }
            }

            EnsureTacticalMenuBuilt();
            Refresh();
        }

        public void Toggle()
        {
            if (IsOpen)
                Hide();
            else
            {
                Setup();
                Show();
            }
        }

        public void Show()
        {
            Setup();
            if (_tacticalRoot == null) return;

            HideLegacyShopVisuals();

            _openedFrame = Time.frameCount;
            _selectedColumn = -1;
            _tacticalRoot.SetActive(true);
            _tacticalRoot.transform.SetAsLastSibling();

            if (ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen)
                ResearchAndPrestigeUI.Instance.Hide();
            if (SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen)
                SettingsModalUI.Instance.Hide();
            if (PlayerSuck.LocalInstance != null)
                PlayerSuck.LocalInstance.ForceCancelSuck();

            if (InputManager.Instance != null)
                InputManager.Instance.EnableMenuControls();

            Refresh();
        }

        public void Hide()
        {
            HideLegacyShopVisuals();
            if (_tacticalRoot) _tacticalRoot.SetActive(false);
            _selectedColumn = -1;

            bool otherModalOpen = (ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen) ||
                                  (SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen);
            if (!otherModalOpen && InputManager.Instance != null)
                InputManager.Instance.EnableGameControls();
        }

        public void HideWinPanel()
        {
            if (_winPanel)
                _winPanel.SetActive(false);
        }

        public void ShowWinPanel()
        {
            if (_winPanel)
            {
                _winPanel.SetActive(true);
                _winPanel.transform.SetAsLastSibling();
                var winTexts = _winPanel.GetComponentsInChildren<TMP_Text>(true);
                foreach (var t in winTexts)
                {
                    if (t.text.Contains("Win") || t.text.Contains("Victory"))
                        t.text = "CONTRACT ATINS: 1,000,000 Cr!";
                }
            }
        }

        public void CycleBuyMultiplier()
        {
            CurrentBuyMultiplier = CurrentBuyMultiplier switch
            {
                1 => 5,
                5 => 10,
                10 => 100,
                _ => 1
            };

            UpdateBuyMultLabel();
            Refresh();
        }

        private void UpdateBuyMultLabel()
        {
            if (_buyMultLabel != null)
                _buyMultLabel.text = CurrentBuyMultiplier >= 100 ? "[Q] MAX" : $"[Q] x{CurrentBuyMultiplier}";
        }

        private void BuyCard(UpgradeType type)
        {
            if (_upgrades == null) return;
            _upgrades.TryPurchaseUpgrade(type, CurrentBuyMultiplier);
            Refresh();
        }

        private void EnsureTacticalMenuBuilt()
        {
            if (_tacticalRoot != null) return;

            Canvas targetCanvas = GetComponentInParent<Canvas>();
            if (targetCanvas == null && InstanceHandler.TryGetInstance(out HUDView hudView))
                targetCanvas = hudView.GetComponentInParent<Canvas>();
            if (targetCanvas == null)
                targetCanvas = FindFirstObjectByType<Canvas>();
            if (targetCanvas == null) return;

            var anyTmp = targetCanvas.GetComponentInChildren<TMP_Text>(true);
            if (anyTmp != null) _font = anyTmp.font;

            // Fullscreen dark tactical glass backdrop
            _tacticalRoot = new GameObject("CS_TacticalBuyMenu", typeof(RectTransform), typeof(Image));
            _tacticalRoot.transform.SetParent(targetCanvas.transform, false);
            Stretch(_tacticalRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _tacticalRoot.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.08f, 0.78f);

            // Main CS2-style container (1220 x 650)
            var win = CreateBox(_tacticalRoot.transform, "Window",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1220f, 650f),
                new Color(0.065f, 0.082f, 0.115f, 0.97f));

            // Crisp 3px CS amber top accent bar
            var accentTop = CreateBox(win.transform, "TopAccent",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3f),
                new Color(0.96f, 0.65f, 0.14f, 1f));
            accentTop.GetComponent<Image>().raycastTarget = false;

            // Header bar (58px)
            var header = CreateBox(win.transform, "Header",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -3f), new Vector2(0f, 56f),
                new Color(0.085f, 0.108f, 0.150f, 1f));

            // Tab 1: MAGAZIN (Active)
            var tabShop = CreateBox(header.transform, "TabShop",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(16f, 0f), new Vector2(158f, 0f),
                new Color(0.14f, 0.17f, 0.23f, 1f));
            var tabShopTxt = CreateText(tabShop.transform, "Label", "MAGAZIN  [TAB]", 14.5f, TextAlignmentOptions.Center);
            tabShopTxt.color = new Color(0.98f, 0.78f, 0.25f);
            Stretch(tabShopTxt.rectTransform, 0f, 0f, 0f, 0f);
            var tabShopBar = CreateBox(tabShop.transform, "ActiveBar",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 3f),
                new Color(0.96f, 0.65f, 0.14f, 1f));
            tabShopBar.GetComponent<Image>().raycastTarget = false;

            // Tab 2: LABORATOR [R] (Instant Switch)
            var tabLabBtn = CreateButton(header.transform, "TabLabBtn", "LABORATOR  [R]",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(180f, 0f), new Vector2(162f, 44f),
                new Color(0.10f, 0.13f, 0.19f, 0.9f), out TMP_Text tabLabTxt);
            tabLabTxt.color = new Color(0.68f, 0.78f, 0.90f);
            tabLabTxt.fontSize = 14f;
            tabLabBtn.onClick.AddListener(() =>
            {
                if (ResearchAndPrestigeUI.Instance != null)
                    ResearchAndPrestigeUI.Instance.Show();
            });

            // Tab 3: SETĂRI [O] (Instant Switch)
            var tabSetBtn = CreateButton(header.transform, "TabSettingsBtn", "SETĂRI  [O]",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(348f, 0f), new Vector2(132f, 44f),
                new Color(0.10f, 0.13f, 0.19f, 0.9f), out TMP_Text tabSetTxt);
            tabSetTxt.color = new Color(0.68f, 0.78f, 0.90f);
            tabSetTxt.fontSize = 14f;
            tabSetBtn.onClick.AddListener(() =>
            {
                if (SettingsModalUI.Instance != null)
                    SettingsModalUI.Instance.Show();
            });

            // Center Wallet Chip
            _walletText = CreateText(header.transform, "Wallet", "0 Cr  •  0 JC", 16f, TextAlignmentOptions.Center);
            var wRt = _walletText.rectTransform;
            wRt.anchorMin = new Vector2(0.41f, 0f);
            wRt.anchorMax = new Vector2(0.81f, 1f);
            wRt.offsetMin = Vector2.zero;
            wRt.offsetMax = Vector2.zero;

            // Right: Buy Multiplier Button [Q]
            var multBtn = CreateButton(header.transform, "BuyMultBtn", "[Q] x1",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-64f, 0f), new Vector2(116f, 38f),
                new Color(0.15f, 0.36f, 0.56f, 1f), out _buyMultLabel);
            multBtn.onClick.AddListener(CycleBuyMultiplier);
            UpdateBuyMultLabel();

            // Right: Close [X]
            var closeBtn = CreateButton(header.transform, "CloseBtn", "X",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-14f, 0f), new Vector2(38f, 38f),
                new Color(0.68f, 0.20f, 0.22f, 1f), out _);
            closeBtn.onClick.AddListener(Hide);

            // 4 CS2 Columns Container
            var gridRoot = new GameObject("ColumnsRoot", typeof(RectTransform));
            gridRoot.transform.SetParent(win.transform, false);
            Stretch(gridRoot.GetComponent<RectTransform>(), 16f, 44f, -16f, -72f);

            _columns.Clear();
            _allCards.Clear();

            float colGap = 12f;
            float totalWidth = 1220f - 32f;
            float colWidth = (totalWidth - colGap * (Categories.Length - 1)) / Categories.Length;

            for (int c = 0; c < Categories.Length; c++)
            {
                var spec = Categories[c];
                float xPos = c * (colWidth + colGap);

                var colGo = CreateBox(gridRoot.transform, $"Col_{c + 1}",
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(xPos, 0f), new Vector2(colWidth, 0f),
                    new Color(0.088f, 0.110f, 0.152f, 0.94f));

                var colAccent = CreateBox(colGo.transform, "Accent",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(0f, 3f), spec.Accent);
                colAccent.GetComponent<Image>().raycastTarget = false;

                var colHeader = CreateBox(colGo.transform, "ColHeader",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -3f), new Vector2(0f, 36f),
                    new Color(0.11f, 0.14f, 0.20f, 0.95f));

                var colTitle = CreateText(colHeader.transform, "Title", spec.Title, 14.5f, TextAlignmentOptions.Left);
                colTitle.color = spec.Accent;
                Stretch(colTitle.rectTransform, 12f, 0f, -10f, 0f);

                var colUi = new ColumnUI
                {
                    Index = c,
                    Title = spec.Title,
                    Accent = spec.Accent,
                    HeaderBg = colHeader.GetComponent<Image>(),
                    TopAccent = colAccent.GetComponent<Image>()
                };

                float cardHeight = 72f;
                float cardGap = 7f;
                float topStart = -46f;

                for (int i = 0; i < spec.Items.Length; i++)
                {
                    var item = spec.Items[i];
                    float yPos = topStart - i * (cardHeight + cardGap);

                    // Push WinGame capstone slightly lower in Col 2 for crisp visual separation
                    if (item.Type == UpgradeType.WinGame)
                        yPos = topStart - 4 * (cardHeight + cardGap);

                    var cardGo = CreateBox(colGo.transform, $"Card_{item.Type}",
                        new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, yPos), new Vector2(-16f, cardHeight),
                        new Color(0.12f, 0.15f, 0.21f, 0.98f));

                    var btn = cardGo.AddComponent<Button>();
                    var colors = btn.colors;
                    colors.highlightedColor = new Color(1.12f, 1.12f, 1.16f, 1f);
                    colors.pressedColor = new Color(0.88f, 0.90f, 0.95f, 1f);
                    colors.disabledColor = new Color(0.75f, 0.78f, 0.82f, 0.85f);
                    btn.colors = colors;

                    UpgradeType capturedType = item.Type;
                    btn.onClick.AddListener(() => BuyCard(capturedType));

                    // Keycap badge [1..6] on the left
                    var keyBg = CreateBox(cardGo.transform, "KeyBadge",
                        new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                        new Vector2(8f, 0f), new Vector2(24f, 24f),
                        new Color(0.17f, 0.21f, 0.29f, 1f));
                    keyBg.GetComponent<Image>().raycastTarget = false;
                    var keyTxt = CreateText(keyBg.transform, "KeyNum", (i + 1).ToString(), 12.5f, TextAlignmentOptions.Center);
                    keyTxt.color = new Color(0.74f, 0.82f, 0.92f);
                    Stretch(keyTxt.rectTransform, 0f, 0f, 0f, 0f);

                    // Top row: Short Title + Level Badge
                    var titleTxt = CreateText(cardGo.transform, "Title", item.ShortTitle, 13.5f, TextAlignmentOptions.Left);
                    SetRect(titleTxt.rectTransform, new Vector2(0f, 0.52f), new Vector2(0.72f, 1f), new Vector2(38f, 0f), new Vector2(-4f, -6f));

                    var lvlTxt = CreateText(cardGo.transform, "Level", "LV 0", 11.5f, TextAlignmentOptions.Right);
                    lvlTxt.color = new Color(0.62f, 0.72f, 0.84f);
                    SetRect(lvlTxt.rectTransform, new Vector2(0.70f, 0.52f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(-10f, -6f));

                    // Bottom row: Stat change + Price Chip
                    var statTxt = CreateText(cardGo.transform, "Stat", "5 → 8", 12.5f, TextAlignmentOptions.Left);
                    statTxt.fontStyle = FontStyles.Normal;
                    statTxt.color = new Color(0.80f, 0.88f, 0.96f);
                    SetRect(statTxt.rectTransform, new Vector2(0f, 0f), new Vector2(0.61f, 0.50f), new Vector2(38f, 7f), new Vector2(-4f, 0f));

                    var priceChip = CreateBox(cardGo.transform, "PriceChip",
                        new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                        new Vector2(-8f, 8f), new Vector2(96f, 26f),
                        new Color(0.11f, 0.48f, 0.28f, 1f));
                    priceChip.GetComponent<Image>().raycastTarget = false;
                    var priceTxt = CreateText(priceChip.transform, "Price", "12 Cr", 13f, TextAlignmentOptions.Center);
                    Stretch(priceTxt.rectTransform, 4f, 0f, -4f, 0f);

                    var cardUi = new CardUI
                    {
                        ColumnIndex = c,
                        SlotNumber = i + 1,
                        Type = item.Type,
                        ShortTitle = item.ShortTitle,
                        Button = btn,
                        BgImage = cardGo.GetComponent<Image>(),
                        KeyBadgeBg = keyBg.GetComponent<Image>(),
                        KeyBadgeText = keyTxt,
                        TitleText = titleTxt,
                        LevelText = lvlTxt,
                        StatText = statTxt,
                        PriceBg = priceChip.GetComponent<Image>(),
                        PriceText = priceTxt
                    };

                    colUi.Cards.Add(cardUi);
                    _allCards.Add(cardUi);
                }

                _columns.Add(colUi);
            }

            // Bottom Footer Strip (32px)
            var footer = CreateBox(win.transform, "Footer",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 34f),
                new Color(0.05f, 0.065f, 0.095f, 1f));

            _footerHintText = CreateText(footer.transform, "Hint",
                "[CLICK] Cumpără   •   [1-4] Categorie → [1-6] Buy rapid   •   [Q] Multiplicator   •   [R] Laborator   •   [ESC] Închide",
                12.5f, TextAlignmentOptions.Center);
            _footerHintText.fontStyle = FontStyles.Normal;
            _footerHintText.color = new Color(0.66f, 0.75f, 0.86f);
            Stretch(_footerHintText.rectTransform, 12f, 0f, -12f, 0f);

            _tacticalRoot.SetActive(false);
        }

        private void Refresh()
        {
            if (!IsOpen || _upgrades == null) return;

            if (_upgrades.gameWon && _winPanel && !_winPanel.activeSelf)
                ShowWinPanel();

            BigDouble credits = _upgrades.currentCredits;
            var econ = EconomyManager.Instance;
            if (_walletText != null)
            {
                long jc = econ != null ? econ.ResearchTokens : 0;
                string acPart = econ != null && econ.CorporateShares > BigDouble.Zero
                    ? $"  •  <color=#FFD166>{econ.CorporateShares.Format()} AC</color>"
                    : "";
                string fmPart = econ != null && econ.CoreShards > BigDouble.Zero
                    ? $"  •  <color=#C084FC>{econ.CoreShards.Format()} FM</color>"
                    : "";
                _walletText.text = $"<color=#FBBF24>{credits.Format()} Cr</color>  •  <color=#38BDF8>{jc} JC</color>{acPart}{fmPart}";
            }

            // Highlight keyboard-selected column
            for (int c = 0; c < _columns.Count; c++)
            {
                bool focused = (_selectedColumn == c);
                _columns[c].HeaderBg.color = focused
                    ? new Color(0.20f, 0.25f, 0.34f, 1f)
                    : new Color(0.11f, 0.14f, 0.20f, 0.95f);
            }

            if (_footerHintText != null)
            {
                _footerHintText.text = _selectedColumn >= 0
                    ? $"<color=#FBBF24>CATEGORIA {_selectedColumn + 1} SELECTATĂ</color>  —  Apasă [1-{_columns[_selectedColumn].Cards.Count}] pentru cumpărare rapidă  •  [0 / Backspace] Înapoi  •  [Q] Cantitate"
                    : "[CLICK] Cumpără   •   [1-4] Categorie → [1-6] Buy rapid   •   [Q] Multiplicator   •   [R] Laborator   •   [ESC] Închide";
            }

            for (int i = 0; i < _allCards.Count; i++)
                RefreshCard(_allCards[i], credits);
        }

        private void RefreshCard(CardUI card, BigDouble credits)
        {
            var def = _upgrades.GetDefinition(card.Type);
            if (def == null)
            {
                card.Button.interactable = false;
                return;
            }

            bool colFocused = (_selectedColumn == card.ColumnIndex);
            card.KeyBadgeBg.color = colFocused
                ? new Color(0.96f, 0.65f, 0.14f, 1f)
                : new Color(0.16f, 0.20f, 0.28f, 1f);
            card.KeyBadgeText.color = colFocused
                ? new Color(0.06f, 0.08f, 0.12f, 1f)
                : new Color(0.70f, 0.78f, 0.88f, 1f);

            int level = _upgrades.GetLevel(card.Type);
            bool maxed = _upgrades.IsMaxed(def);

            card.LevelText.text = def.maxLevel > 0 ? $"LV {level}/{def.maxLevel}" : $"LV {level}";

            if (card.Type == UpgradeType.WinGame)
            {
                if (level > 0)
                {
                    card.StatText.text = "COMPLET";
                    card.PriceText.text = "OK";
                    card.PriceBg.color = new Color(0.75f, 0.56f, 0.12f, 1f);
                    card.BgImage.color = new Color(0.14f, 0.17f, 0.13f, 0.92f);
                    card.Button.interactable = false;
                }
                else
                {
                    BigDouble winCost = def.GetCostBig(0);
                    bool canAfford = credits >= winCost;
                    card.StatText.text = "PRAG 1M Cr";
                    card.PriceText.text = $"{winCost.Format()} Cr";
                    card.PriceBg.color = canAfford ? new Color(0.85f, 0.60f, 0.10f, 1f) : new Color(0.22f, 0.26f, 0.34f, 1f);
                    card.BgImage.color = canAfford ? new Color(0.19f, 0.17f, 0.11f, 0.98f) : new Color(0.11f, 0.13f, 0.17f, 0.75f);
                    card.Button.interactable = canAfford;
                }
                return;
            }

            float current = def.GetStatValue(level);
            if (maxed)
            {
                card.StatText.text = FormatCompactStat(card.Type, current);
                card.PriceText.text = "MAX";
                card.PriceBg.color = new Color(0.62f, 0.48f, 0.12f, 1f);
                card.BgImage.color = new Color(0.10f, 0.15f, 0.14f, 0.88f);
                card.Button.interactable = false;
                return;
            }

            int targetCount = CurrentBuyMultiplier;
            int maxLvl = def.maxLevel > 0 ? def.maxLevel : level + targetCount;
            int maxDesired = Mathf.Min(targetCount, Mathf.Max(1, maxLvl - level));

            int previewLevels = 1;
            BigDouble previewCost = def.GetCostBig(level);
            bool affordable = credits >= previewCost;

            if (maxDesired > 1 && affordable)
            {
                BigDouble running = previewCost;
                for (int step = 1; step < maxDesired; step++)
                {
                    BigDouble nextStepCost = def.GetCostBig(level + step);
                    if (credits < running + nextStepCost)
                        break;
                    running += nextStepCost;
                    previewLevels++;
                }
                previewCost = running;
            }

            float nextVal = def.GetStatValue(level + previewLevels);
            string plusTag = previewLevels > 1 ? $" <color=#38BDF8>+{previewLevels}</color>" : "";
            string starTag = (def.grantMilestoneEvery10 && ((level / 10) < ((level + previewLevels) / 10))) ? " <color=#FBBF24>★</color>" : "";

            card.StatText.text = $"{FormatCompactStat(card.Type, current)} → {FormatCompactStat(card.Type, nextVal)}{plusTag}{starTag}";
            card.PriceText.text = $"{previewCost.Format()} Cr";
            card.PriceBg.color = affordable ? new Color(0.10f, 0.52f, 0.28f, 1f) : new Color(0.20f, 0.24f, 0.31f, 1f);
            card.PriceText.color = affordable ? Color.white : new Color(0.62f, 0.68f, 0.76f, 1f);
            card.BgImage.color = affordable
                ? new Color(0.13f, 0.17f, 0.24f, 0.98f)
                : new Color(0.095f, 0.115f, 0.155f, 0.72f);
            card.Button.interactable = affordable;
        }

        private static string FormatCompactStat(UpgradeType type, float value)
        {
            switch (type)
            {
                case UpgradeType.PiercingTier:
                {
                    int tier = Mathf.Clamp(Mathf.RoundToInt(value), 1, BiomeRingCatalog.RingCount);
                    var res = ResourceCatalog.Get(BiomeRingCatalog.GetByIndex(tier - 1).ResourceType);
                    return $"T{tier} {res.ShortNameRO}";
                }
                case UpgradeType.DroneRingReach:
                {
                    int reach = Mathf.Clamp(Mathf.RoundToInt(value), 1, BiomeRingCatalog.RingCount);
                    return $"Inel {reach}";
                }
                case UpgradeType.DroneCount:
                case UpgradeType.FieldRelayCount:
                    return $"{Mathf.RoundToInt(value)}";
                case UpgradeType.ShredValue:
                case UpgradeType.DroneSpeed:
                case UpgradeType.VacuumForce:
                    return $"x{value:F2}";
                case UpgradeType.ShredderRpm:
                    return $"{Mathf.RoundToInt(value)}";
                case UpgradeType.VacuumRange:
                case UpgradeType.ShockwaveRadius:
                    return $"{value:F1}m";
                default:
                    if (value >= 1000f)
                        return new BigDouble(value).Format();
                    return Mathf.Abs(value - Mathf.Round(value)) < 0.05f
                        ? Mathf.RoundToInt(value).ToString()
                        : value.ToString("F1");
            }
        }

        private void Unsubscribe()
        {
            if (_upgrades != null)
                _upgrades.onUpgradesChanged -= Refresh;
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
