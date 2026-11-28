using System.Collections.Generic;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProgressiveSample
{
    public class UpgradeShopView : MonoBehaviour
    {
        public static int CurrentBuyMultiplier { get; private set; } = 1;

        [SerializeField] private GameObject _panel;
        [SerializeField] private Transform _entriesContainer;
        [SerializeField] private UpgradeEntryView _entryPrefab;
        [SerializeField] private GameObject _winPanel;

        private readonly List<UpgradeEntryView> _entries = new();
        private PlayerUpgrades _upgrades;
        private bool _initialized;
        private bool _headerLocalized;
        private TMP_Text _buyModeButtonLabel;
        private int _openedFrame = -1;

        public bool IsOpen => _panel != null && _panel.activeSelf;
        public int OpenedFrame => _openedFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            CurrentBuyMultiplier = 1;
        }

        private void Awake()
        {
            InstanceHandler.RegisterInstance(this);
            if (_panel) _panel.SetActive(false);
            if (_winPanel) _winPanel.SetActive(false);
        }

        private void OnEnable()
        {
            if (InputManager.Instance != null && IsOpen)
                InputManager.Instance.EnableMenuControls();
        }

        private void OnDisable()
        {
            if (InputManager.Instance != null)
                InputManager.Instance.EnableGameControls();
        }

        private void OnDestroy()
        {
            InstanceHandler.UnregisterInstance<UpgradeShopView>();
            Unsubscribe();
        }

        public void Setup()
        {
            if (!_initialized)
            {
                if (InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades))
                {
                    _upgrades = upgrades;
                    _upgrades.onUpgradesChanged += Refresh;
                    PopulateEntries();
                    _initialized = true;
                }
            }

            LocalizeExistingShopTexts();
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
            if (!_panel) return;
            if (ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen)
                ResearchAndPrestigeUI.Instance.Hide();
            if (PlayerSuck.LocalInstance != null)
                PlayerSuck.LocalInstance.ForceCancelSuck();
            _openedFrame = Time.frameCount;
            _panel.SetActive(true);
            if (InputManager.Instance != null)
                InputManager.Instance.EnableMenuControls();
            Refresh();
        }

        public void Hide()
        {
            if (!_panel) return;
            _panel.SetActive(false);
            bool otherModalOpen = ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen;
            if (!otherModalOpen && InputManager.Instance != null)
                InputManager.Instance.EnableGameControls();
        }

        public void ShowWinPanel()
        {
            if (_winPanel)
            {
                _winPanel.SetActive(true);
                var winTexts = _winPanel.GetComponentsInChildren<TMP_Text>(true);
                foreach (var t in winTexts)
                {
                    if (t.text.Contains("Win") || t.text.Contains("Victory"))
                        t.text = "OBIECTIV ATINS: 1,000,000 Cr!";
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

            if (_buyModeButtonLabel != null)
                _buyModeButtonLabel.text = CurrentBuyMultiplier >= 100 ? "Cumpără: MAX" : $"Cumpără: x{CurrentBuyMultiplier}";

            Refresh();
        }

        private void LocalizeExistingShopTexts()
        {
            if (_headerLocalized || _panel == null) return;
            _headerLocalized = true;

            var texts = _panel.GetComponentsInChildren<TMP_Text>(true);
            foreach (var txt in texts)
            {
                if (_entriesContainer != null && txt.transform.IsChildOf(_entriesContainer)) continue;
                string lower = txt.text.Trim().ToLowerInvariant();
                if (lower.Contains("upgrade") || lower.Contains("shop"))
                {
                    txt.text = "TERMINAL TOCĂTOR & ECHIPAMENT";
                }
                else if (lower == "close" || lower == "exit")
                {
                    var rt = txt.rectTransform;
                    if (rt != null && rt.rect.width > 90f)
                        txt.text = "ÎNCHIDE [ESC / TAB]";
                }
            }

            BuildBuyMultiplierToggleBtn();
        }

        private void BuildBuyMultiplierToggleBtn()
        {
            if (_panel == null) return;

            // Attach inside the modal window child (left of the 40x40 'X' close button) so it never overlaps the Credits HUD
            Transform modalParent = _panel.transform.childCount > 0 ? _panel.transform.GetChild(0) : _panel.transform;
            var btnObj = new GameObject("BuyMultiplierButton", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(modalParent, false);
            var rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-78f, -18f);
            rt.sizeDelta = new Vector2(172f, 38f);

            var img = btnObj.GetComponent<Image>();
            img.color = new Color(0.16f, 0.42f, 0.62f, 0.95f);

            var labelObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObj.transform.SetParent(btnObj.transform, false);
            var lrt = labelObj.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;

            _buyModeButtonLabel = labelObj.GetComponent<TextMeshProUGUI>();
            var refTmp = _panel.GetComponentInChildren<TMP_Text>(true);
            if (refTmp != null) _buyModeButtonLabel.font = refTmp.font;
            _buyModeButtonLabel.alignment = TextAlignmentOptions.Center;
            _buyModeButtonLabel.fontSize = 18f;
            _buyModeButtonLabel.fontStyle = FontStyles.Bold;
            _buyModeButtonLabel.color = Color.white;
            _buyModeButtonLabel.text = "Cumpără: x1";

            btnObj.GetComponent<Button>().onClick.AddListener(CycleBuyMultiplier);
        }

        private void PopulateEntries()
        {
            foreach (var entry in _entries)
                if (entry) Destroy(entry.gameObject);
            foreach (Transform entry in _entriesContainer)
                Destroy(entry.gameObject);
            _entries.Clear();

            if (_upgrades == null) return;

            var list = _upgrades.allDefinitions;
            for (int i = 0; i < list.Count; i++)
            {
                var def = list[i];
                if (def == null) continue;
                var entry = Instantiate(_entryPrefab, _entriesContainer);
                entry.Initialize(def, _upgrades);
                _entries.Add(entry);
            }
        }

        private void Refresh()
        {
            if (_upgrades == null || !IsOpen) return;

            if (_upgrades.gameWon && _winPanel && !_winPanel.activeSelf)
                ShowWinPanel();

            BigDouble credits = _upgrades.currentCredits;
            foreach (var entry in _entries)
                entry.RefreshBig(credits);
        }

        private void Unsubscribe()
        {
            if (_upgrades != null)
                _upgrades.onUpgradesChanged -= Refresh;
        }
    }
}
