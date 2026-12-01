using System.Collections.Generic;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static ProgressiveSample.WorkshopMenuWindow;

namespace ProgressiveSample
{
    public class UpgradeShopView : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private Transform _entriesContainer;
        [SerializeField] private UpgradeEntryView _entryPrefab;
        [SerializeField] private GameObject _winPanel;

        private PlayerUpgrades _upgrades;
        private bool _initialized;
        private int _openedFrame = -1;
        private string _dronePurchaseLock;
        private string _drillPurchaseLock;
        private float _nextLockCheck;

        private GameObject _tacticalRoot;
        private TMP_Text _walletText;
        private TMP_Text _footerHintText;
        private RawImage _cabinet;
        private int _categoryIndex;
        private bool _itemShortcuts;
        private readonly List<CategoryUI> _categories = new();

        private class CategoryUI
        {
            public Image Tab;
            public TMP_Text Title;
            public TMP_Text Key;
            public GameObject Group;
            public readonly List<CardUI> Cards = new();
        }

        private class CardUI
        {
            public UpgradeType Type;
            public string ShortTitle;
            public Button Button;
            public Image KeyBadgeBg;
            public TMP_Text TitleText;
            public TMP_Text LevelText;
            public TMP_Text StatText;
            public Image PriceBg;
            public Button MapButton;
            public TMP_Text PriceText;
            public WorkshopPartIcon Illustration;
        }

        internal struct CategorySpec
        {
            public string Title;
            public Color Accent;
            public (UpgradeType Type, string ShortTitle)[] Items;
        }

        internal static readonly CategorySpec[] Categories =
        {
            new()
            {
                Title = "Explorator",
                Accent = WorkshopUI.Honey,
                Items = new[]
                {
                    (UpgradeType.Damage, "Impact"),
                    (UpgradeType.DashDistance, "Propulsie"),
                    (UpgradeType.MoveSpeed, "Viteză"),
                    (UpgradeType.InventorySpace, "Rucsac"),
                    (UpgradeType.WoodPerTree, "Randament"),
                    (UpgradeType.PiercingTier, "Perforare")
                }
            },
            new()
            {
                Title = "Aspirator",
                Accent = new Color32(172, 206, 229, 255),
                Items = new[]
                {
                    (UpgradeType.VacuumRange, "Rază de aspirare"),
                    (UpgradeType.VacuumForce, "Tracțiune"),
                    (UpgradeType.ShockwaveRadius, "Undă de șoc")
                }
            },
            new()
            {
                Title = "Tocător",
                Accent = new Color32(248, 169, 119, 255),
                Items = new[]
                {
                    (UpgradeType.ShredderRpm, "Turație"),
                    (UpgradeType.SiloCapacity, "Siloz"),
                    (UpgradeType.ShredderBlades, "Lame paralele"),
                    (UpgradeType.ShredValue, "Valoare și critice")
                }
            },
            new()
            {
                Title = "Automatizare",
                Accent = WorkshopUI.Mint,
                Items = new[]
                {
                    (UpgradeType.DroneCount, "Flotă de drone"),
                    (UpgradeType.DroneSpeed, "Laser și viteză"),
                    (UpgradeType.DroneRingReach, "Raza dronelor"),
                    (UpgradeType.FieldRelayCount, "Relee de teren")
                }
            }
        };

        public bool IsOpen => _tacticalRoot != null && _tacticalRoot.activeSelf;
        public int OpenedFrame => _openedFrame;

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

            if (_upgrades != null && Time.unscaledTime >= _nextLockCheck)
            {
                _nextLockCheck = Time.unscaledTime + .25f;
                if (_dronePurchaseLock != _upgrades.GetExpeditionLock(UpgradeType.DroneCount) ||
                    _drillPurchaseLock != _upgrades.GetExpeditionLock(UpgradeType.PiercingTier))
                    Refresh();
            }

            if (CoreVictoryUI.BlocksGameInput) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.backspaceKey.wasPressedThisFrame || kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame)
            {
                SelectCategory(_categoryIndex, false);
                return;
            }

            int digit = ReadPressedDigit1To6(kb);
            if (digit == 0) return;
            if (!_itemShortcuts)
            {
                if (digit <= _categories.Count) SelectCategory(digit - 1, true);
                return;
            }

            var cards = _categories[_categoryIndex].Cards;
            if (digit <= cards.Count && cards[digit - 1].Button.interactable)
                BuyCard(cards[digit - 1].Type);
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
                Show();
        }

        public void Show()
        {
            Setup();
            if (_tacticalRoot == null) return;

            HideLegacyShopVisuals();

            _openedFrame = Time.frameCount;
            _tacticalRoot.SetActive(true);
            _tacticalRoot.transform.SetAsLastSibling();
            if (MissionMapUI.IsOpen) MissionMapUI.Instance.Hide();

            if (ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen)
                ResearchAndPrestigeUI.Instance.Hide();
            if (SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen)
                SettingsModalUI.Instance.Hide();
            if (PlayerSuck.LocalInstance != null)
                PlayerSuck.LocalInstance.ForceCancelSuck();

            if (InputManager.Instance != null)
                InputManager.Instance.EnableMenuControls();

            SelectCategory(0, false);
        }

        public void Hide()
        {
            HideLegacyShopVisuals();
            if (_tacticalRoot) _tacticalRoot.SetActive(false);

            if (!WorkshopUI.MenuOpen && InputManager.Instance != null)
                InputManager.Instance.EnableGameControls();
        }

        public void HideWinPanel()
        {
            if (_winPanel)
                _winPanel.SetActive(false);
        }

        private void BuyCard(UpgradeType type)
        {
            if (_upgrades == null) return;
            int before = _upgrades.GetLevel(type);
            _upgrades.TryPurchaseUpgrade(type);
            if (_upgrades.GetLevel(type) > before)
            {
                foreach (var card in _categories[_categoryIndex].Cards)
                    if (card.Type == type) card.Illustration.Purchased();
            }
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

            _tacticalRoot = new GameObject("CS_TacticalBuyMenu", typeof(RectTransform), typeof(Image));
            _tacticalRoot.transform.SetParent(targetCanvas.transform, false);
            Stretch(_tacticalRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _tacticalRoot.GetComponent<Image>().color = new Color(.055f, .075f, .065f, .72f);
            var win = CreateWindow(_tacticalRoot.transform, Page.Shop, Hide, out var header);

            _walletText = CreateText(header.transform, "Wallet", "0 Cr", 16f, TextAlignmentOptions.Right);
            SetRect(_walletText.rectTransform, Vector2.zero, Vector2.one, new Vector2(555f, 0f), new Vector2(-60f, 0f));

            var sidebar = CreateBox(win.transform, "Categories", Vector2.zero, Vector2.up, Vector2.zero,
                Vector2.zero, Vector2.zero, WorkshopUI.Panel);
            SetRect((RectTransform)sidebar.transform, Vector2.zero, Vector2.up, new Vector2(16f, 44f), new Vector2(322f, -72f));
            WorkshopUI.Round(sidebar.GetComponent<Image>());
            var mural = new GameObject("Planșa atelierului", typeof(RectTransform), typeof(RawImage));
            mural.transform.SetParent(sidebar.transform, false);
            _cabinet = mural.GetComponent<RawImage>();
            _cabinet.texture = Resources.Load<Texture2D>("WorkshopCabinets");
            _cabinet.raycastTarget = false;
            SetRect(_cabinet.rectTransform, Vector2.up, Vector2.one, new Vector2(8f, -153f), new Vector2(-8f, -8f));

            var categoryIcons = Resources.Load<Texture2D>("WorkshopCategories");
            for (int c = 0; c < Categories.Length; c++)
                BuildCategory(sidebar.transform, win.transform, c, categoryIcons);

            var footer = CreateBox(win.transform, "Footer",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 34f),
                WorkshopUI.Ink);

            _footerHintText = CreateText(footer.transform, "Hint",
                "Clic pentru cumpărare   ·   Tastele 1–4 aleg categoria",
                14f, TextAlignmentOptions.Center);
            _footerHintText.fontStyle = FontStyles.Normal;
            _footerHintText.color = WorkshopUI.Muted;
            Stretch(_footerHintText.rectTransform, 12f, 0f, -12f, 0f);

            _tacticalRoot.SetActive(false);
        }

        private void BuildCategory(Transform sidebar, Transform window, int index, Texture2D icons)
        {
            var spec = Categories[index];
            var tab = CreateBox(sidebar, $"Category_{index + 1}", Vector2.up, Vector2.one, new Vector2(.5f, 1f),
                new Vector2(0f, -174f - index * 84f), new Vector2(-20f, 72f), WorkshopUI.Raised);
            var tabImage = tab.GetComponent<Image>();
            WorkshopUI.Round(tabImage);
            var tabButton = tab.AddComponent<Button>();
            tabButton.onClick.AddListener(() => SelectCategory(index, true));

            if (icons)
            {
                var art = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                art.transform.SetParent(tab.transform, false);
                var icon = art.GetComponent<RawImage>();
                icon.texture = icons;
                float tileWidth = (float)icons.height / icons.width;
                icon.uvRect = new Rect(index * tileWidth, 0f, tileWidth, 1f);
                icon.raycastTarget = false;
                SetRect(icon.rectTransform, new Vector2(0f, .5f), new Vector2(0f, .5f),
                    new Vector2(6f, -23f), new Vector2(52f, 23f));
            }
            var number = CreateText(tab.transform, "Shortcut", (index + 1).ToString(), 15f, TextAlignmentOptions.Right);
            SetRect(number.rectTransform, Vector2.right, Vector2.one, new Vector2(-26f, 0f), new Vector2(-10f, 0f));
            var title = CreateText(tab.transform, "Label", spec.Title, 20f, TextAlignmentOptions.Left);
            Stretch(title.rectTransform, icons ? 60f : 14f, 0f, -28f, 0f);

            var group = CreateBox(window, $"Upgrades_{index + 1}", Vector2.zero, Vector2.one, new Vector2(.5f, .5f),
                Vector2.zero, Vector2.zero, WorkshopUI.Panel);
            SetRect((RectTransform)group.transform, Vector2.zero, Vector2.one, new Vector2(334f, 44f), new Vector2(-16f, -72f));
            WorkshopUI.Round(group.GetComponent<Image>());

            var groupTitle = CreateText(group.transform, "Title", spec.Title, 22f, TextAlignmentOptions.Left);
            groupTitle.fontStyle = FontStyles.Bold;
            groupTitle.color = spec.Accent;
            SetRect(groupTitle.rectTransform, Vector2.up, Vector2.one, new Vector2(22f, -45f), new Vector2(-150f, -5f));

            var category = new CategoryUI { Tab = tabImage, Title = title, Key = number, Group = group };
            int firstTile = index switch { 0 => 0, 1 => 6, 2 => 9, _ => 13 };
            for (int i = 0; i < spec.Items.Length; i++)
                category.Cards.Add(BuildCard(group.transform, spec.Items[i], i, firstTile + i));
            _categories.Add(category);
            group.SetActive(false);
        }

        private CardUI BuildCard(Transform parent, (UpgradeType Type, string ShortTitle) item, int index, int tile)
        {
            int column = index % 2;
            float top = -54f - index / 2 * 156f;
            var row = CreateBox(parent, $"Card_{item.Type}", Vector2.up, Vector2.one, Vector2.up,
                Vector2.zero, Vector2.zero, WorkshopUI.Raised);
            SetRect((RectTransform)row.transform, new Vector2(column * .5f, 1f), new Vector2((column + 1) * .5f, 1f),
                new Vector2(column == 0 ? 12 : 5, top - 145), new Vector2(column == 0 ? -5 : -12, top));
            WorkshopUI.Round(row.GetComponent<Image>());
            var button = row.AddComponent<Button>();
            button.onClick.AddListener(() => BuyCard(item.Type));

            var icon = WorkshopPartIcon.Add(row.transform, tile, new Vector2(46f, -45f), 72);
            var key = CreateBox(row.transform, "KeyBadge", Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-9f, -8f), new Vector2(23f, 22f), WorkshopUI.Panel);
            var keyImage = key.GetComponent<Image>();
            WorkshopUI.Round(keyImage);
            keyImage.raycastTarget = false;
            var keyNumber = CreateText(key.transform, "KeyNum", (index + 1).ToString(), 14f, TextAlignmentOptions.Center);
            Stretch(keyNumber.rectTransform, 0f, 0f, 0f, 0f);

            var title = CreateText(row.transform, "Title", item.ShortTitle, 20f, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            SetRect(title.rectTransform, Vector2.up, Vector2.one, new Vector2(96f, -45f), new Vector2(-39f, -8f));
            var level = CreateText(row.transform, "Level", "", 14f, TextAlignmentOptions.Left);
            level.color = WorkshopUI.Muted;
            SetRect(level.rectTransform, Vector2.up, Vector2.one, new Vector2(96f, -73f), new Vector2(-12f, -44f));
            var effect = CreateText(row.transform, "Stat", "", 17f, TextAlignmentOptions.Left);
            effect.color = WorkshopUI.Cream;
            SetRect(effect.rectTransform, Vector2.zero, Vector2.right, new Vector2(13f, 6f), new Vector2(-121f, 63f));
            effect.enableAutoSizing = true;
            effect.fontSizeMin = 14f;
            effect.fontSizeMax = 17f;

            var right = Vector2.right;
            var price = CreateBox(row.transform, "PriceChip", right, right, right,
                new Vector2(-11f, 16f), new Vector2(105f, 35f), WorkshopUI.Panel);
            var priceImage = price.GetComponent<Image>();
            WorkshopUI.Round(priceImage);
            priceImage.raycastTarget = false;
            var mapButton = price.AddComponent<Button>();
            mapButton.transition = Selectable.Transition.None;
            mapButton.onClick.AddListener(() => MissionMapUI.Instance?.Show());
            mapButton.enabled = false;
            var amount = CreateText(price.transform, "Price", "", 16f, TextAlignmentOptions.Center);
            amount.fontStyle = FontStyles.Bold;
            amount.enableAutoSizing = true;
            amount.fontSizeMin = 12f;
            amount.fontSizeMax = 16f;
            Stretch(amount.rectTransform, 4f, 0f, -4f, 0f);

            return new CardUI { Type = item.Type, ShortTitle = item.ShortTitle, Button = button, KeyBadgeBg = keyImage,
                TitleText = title, LevelText = level, StatText = effect, PriceBg = priceImage, PriceText = amount,
                MapButton = mapButton, Illustration = icon };
        }

        private void SelectCategory(int index, bool itemShortcuts)
        {
            _categoryIndex = index;
            _itemShortcuts = itemShortcuts;
            var current = _categories[index];
            _cabinet.uvRect = new Rect((index % 2) * .5f, (1 - index / 2) * .5f, .5f, .5f);

            for (int c = 0; c < _categories.Count; c++)
            {
                var category = _categories[c];
                bool active = c == index;
                category.Group.SetActive(active);
                category.Tab.color = active ? WorkshopUI.Honey : WorkshopUI.Raised;
                category.Title.color = active ? WorkshopUI.Ink : WorkshopUI.Cream;
                category.Title.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
                category.Key.color = active ? WorkshopUI.Ink : Categories[c].Accent;
            }
            foreach (var card in current.Cards)
                card.KeyBadgeBg.gameObject.SetActive(itemShortcuts);
            _footerHintText.text = itemShortcuts
                ? $"Tastele 1–{current.Cards.Count} cumpără   ·   0 revine la categorii"
                : "Clic pentru cumpărare   ·   Tastele 1–4 aleg categoria";
            Refresh();
        }

        private void Refresh()
        {
            if (!IsOpen || _upgrades == null || _categories.Count == 0) return;
            _dronePurchaseLock = _upgrades.GetExpeditionLock(UpgradeType.DroneCount);
            _drillPurchaseLock = _upgrades.GetExpeditionLock(UpgradeType.PiercingTier);
            BigDouble credits = _upgrades.currentCredits;
            _walletText.text = $"{ExpeditionJournal.CreditAmount(credits.Floor())} Cr";
            _walletText.color = WorkshopUI.Honey;
            foreach (var card in _categories[_categoryIndex].Cards)
                RefreshCard(card, credits);
        }

        private void RefreshCard(CardUI card, BigDouble credits)
        {
            var def = _upgrades.GetDefinition(card.Type);
            if (def == null)
            {
                card.Button.interactable = false;
                return;
            }

            var offer = WorkshopOffer.Read(_upgrades, def, credits);
            card.TitleText.text = _upgrades.IsDroneRepair(card.Type) ? "Repară drona" : card.ShortTitle;
            card.LevelText.text = offer.Level;
            card.StatText.text = offer.Effect;
            card.PriceText.text = offer.Price;
            card.Button.interactable = offer.CanBuy;
            card.MapButton.enabled = offer.HasMission && MissionMapUI.Instance != null;
            card.PriceBg.raycastTarget = card.MapButton.enabled;
            card.PriceBg.color = offer.CanBuy ? WorkshopUI.Honey : WorkshopUI.Panel;
            card.PriceText.color = offer.CanBuy ? WorkshopUI.Ink :
                offer.HasMission || _upgrades.IsMaxed(def) ? WorkshopUI.Mint : WorkshopUI.Muted;
        }

        private void Unsubscribe()
        {
            if (_upgrades != null)
                _upgrades.onUpgradesChanged -= Refresh;
        }

    }
}
