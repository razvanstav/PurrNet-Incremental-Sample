using System.Collections.Generic;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProgressiveSample
{
    /// <summary>
    /// Sleek runtime modal toggled via [R] containing:
    /// Left: Permanent Research Lab (JC Tech Tree)
    /// Right: Alloy Refinery Status & Franchise Prestige (AC) with 2-click safety confirmation.
    /// </summary>
    public class ResearchAndPrestigeUI : MonoBehaviour
    {
        public static ResearchAndPrestigeUI Instance { get; private set; }

        private GameObject _modalRoot;
        private TMP_FontAsset _font;
        private TMP_Text _headerWalletText;
        private TMP_Text _refineryStatusText;
        private TMP_Text _prestigeStatsText;
        private Button _prestigeButton;
        private TMP_Text _prestigeButtonLabel;
        private bool _confirmingPrestige;
        private float _confirmResetTimer;

        private readonly List<ResearchRowUI> _rows = new();

        private struct ResearchRowUI
        {
            public ResearchId Id;
            public TMP_Text TitleText;
            public TMP_Text DescText;
            public Button BuyButton;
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
                }
                else if (kb.escapeKey.wasPressedThisFrame && IsOpen)
                {
                    Hide();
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

                // Live refresh prestige progress & alloy counts while modal is open
                RefreshDynamicPanels();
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

            // Close UpgradeShopView if open so modals never stack
            if (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen)
                shop.Hide();

            if (PlayerSuck.LocalInstance != null)
                PlayerSuck.LocalInstance.ForceCancelSuck();

            _confirmingPrestige = false;
            _modalRoot.SetActive(true);
            _modalRoot.transform.SetAsLastSibling();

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

            // Fullscreen dimmed backdrop
            _modalRoot = new GameObject("ResearchPrestigeModal", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(targetCanvas.transform, false);
            var rootRt = _modalRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            _modalRoot.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.09f, 0.78f);

            // Central window (960 x 590)
            var win = CreateBox(_modalRoot.transform, "Window",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(960f, 590f),
                new Color(0.09f, 0.12f, 0.18f, 0.98f));

            // Header bar
            var header = CreateBox(win.transform, "Header",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 58f),
                new Color(0.13f, 0.18f, 0.26f, 1f));

            var title = CreateText(header.transform, "Title",
                "LABORATOR CERCETARE (JC)  •  RAFINĂRIE  •  FRANCIZĂ (AC)", 18f, TextAlignmentOptions.Left);
            SetRect(title.rectTransform, new Vector2(0f, 0f), new Vector2(0.70f, 1f), new Vector2(20f, 0f), Vector2.zero);
            title.color = new Color(0.98f, 0.84f, 0.35f);

            _headerWalletText = CreateText(header.transform, "Wallet", "0 JC  •  0 AC", 16f, TextAlignmentOptions.Right);
            SetRect(_headerWalletText.rectTransform, new Vector2(0.62f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-64f, 0f));
            _headerWalletText.color = new Color(0.52f, 0.88f, 1f);

            // Close button [X]
            var closeBtn = CreateButton(header.transform, "CloseBtn", "X",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-12f, 0f), new Vector2(38f, 38f),
                new Color(0.72f, 0.22f, 0.22f, 1f), out _);
            closeBtn.onClick.AddListener(Hide);

            // Left Column: 6 Research Rows
            var leftCol = CreateBox(win.transform, "ResearchColumn",
                new Vector2(0f, 0f), new Vector2(0.58f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.07f, 0.09f, 0.14f, 0.65f));
            SetRect(leftCol.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0.58f, 1f), new Vector2(16f, 16f), new Vector2(-8f, -72f));

            var defs = ResearchManager.Definitions;
            _rows.Clear();
            float rowHeight = 76f;
            float spacing = 6f;

            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                var row = CreateBox(leftCol.transform, $"ResearchRow_{def.Id}",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -10f - i * (rowHeight + spacing)), new Vector2(-18f, rowHeight),
                    new Color(0.12f, 0.16f, 0.24f, 0.94f));

                var titleTxt = CreateText(row.transform, "Title", def.TitleRO, 15.5f, TextAlignmentOptions.Left);
                SetRect(titleTxt.rectTransform, new Vector2(0f, 0.52f), new Vector2(0.70f, 1f), new Vector2(12f, 0f), new Vector2(-6f, -4f));

                var descTxt = CreateText(row.transform, "Desc", def.DescriptionRO, 12.5f, TextAlignmentOptions.Left);
                descTxt.color = new Color(0.75f, 0.84f, 0.94f);
                descTxt.fontStyle = FontStyles.Normal;
                SetRect(descTxt.rectTransform, new Vector2(0f, 0f), new Vector2(0.70f, 0.54f), new Vector2(12f, 4f), new Vector2(-6f, 0f));

                var buyBtn = CreateButton(row.transform, "BuyBtn", "2 JC",
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-10f, 0f), new Vector2(132f, 46f),
                    new Color(0.16f, 0.48f, 0.72f, 1f), out TMP_Text costTxt);

                ResearchId capturedId = def.Id;
                buyBtn.onClick.AddListener(() =>
                {
                    if (ResearchManager.Instance != null && ResearchManager.Instance.TryPurchase(capturedId))
                        RefreshContent();
                });

                _rows.Add(new ResearchRowUI
                {
                    Id = def.Id,
                    TitleText = titleTxt,
                    DescText = descTxt,
                    BuyButton = buyBtn,
                    CostText = costTxt
                });
            }

            // Right Column Top: Alloy Refinery Card
            var refCard = CreateBox(win.transform, "RefineryCard",
                new Vector2(0.58f, 0.52f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.11f, 0.14f, 0.21f, 0.92f));
            SetRect(refCard.GetComponent<RectTransform>(), new Vector2(0.58f, 0.54f), new Vector2(1f, 1f), new Vector2(8f, 8f), new Vector2(-16f, -72f));

            _refineryStatusText = CreateText(refCard.transform, "RefineryStatus", "", 13.5f, TextAlignmentOptions.TopLeft);
            _refineryStatusText.fontStyle = FontStyles.Normal;
            SetRect(_refineryStatusText.rectTransform, Vector2.zero, Vector2.one, new Vector2(14f, 10f), new Vector2(-14f, -10f));

            // Right Column Bottom: Franchise Prestige Card
            var presCard = CreateBox(win.transform, "PrestigeCard",
                new Vector2(0.58f, 0f), new Vector2(1f, 0.54f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.16f, 0.13f, 0.10f, 0.94f));
            SetRect(presCard.GetComponent<RectTransform>(), new Vector2(0.58f, 0f), new Vector2(1f, 0.54f), new Vector2(8f, 16f), new Vector2(-16f, -6f));

            _prestigeStatsText = CreateText(presCard.transform, "PrestigeStats", "", 14f, TextAlignmentOptions.TopLeft);
            _prestigeStatsText.fontStyle = FontStyles.Normal;
            SetRect(_prestigeStatsText.rectTransform, new Vector2(0f, 0.28f), new Vector2(1f, 1f), new Vector2(14f, 4f), new Vector2(-14f, -12f));

            _prestigeButton = CreateButton(presCard.transform, "PrestigeBtn", "LANSARE FRANCIZĂ",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(310f, 50f),
                new Color(0.82f, 0.52f, 0.10f, 1f), out _prestigeButtonLabel);
            _prestigeButton.onClick.AddListener(OnPrestigeClicked);

            _modalRoot.SetActive(false);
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
            {
                Hide();
            }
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

                row.TitleText.text = $"{def.TitleRO} <size=80%><color=#94A3B8>[Niv. {lvl}/{def.MaxLevel}]</color></size>";

                if (maxed)
                {
                    row.CostText.text = "MAX";
                    row.BuyButton.interactable = false;
                }
                else
                {
                    long cost = resMgr.GetNextCostJc(row.Id);
                    row.CostText.text = $"{cost} JC";
                    row.BuyButton.interactable = jc >= cost;
                }
            }

            RefreshDynamicPanels();
        }

        private void RefreshDynamicPanels()
        {
            var econ = EconomyManager.Instance;
            if (econ == null) return;

            if (_headerWalletText != null)
                _headerWalletText.text = $"{econ.ResearchTokens} JC  •  {econ.CorporateShares.Format()} AC";

            if (_refineryStatusText != null)
            {
                int refLvl = ResearchManager.AlloyRefineryLevel;
                var refCtrl = AlloyRefineryController.Instance;
                long crafted = refCtrl != null ? refCtrl.TotalAlloysCrafted : 0;

                if (refLvl <= 0)
                {
                    _refineryStatusText.text =
                        "<color=#FFB703><b>RAFINĂRIE DE ALIAJE (BLOCATĂ)</b></color>\n\n" +
                        "Cercetează <b>Cuptor Industrial de Aliaje (3 JC)</b> din stânga pentru a topi automat resursele din Siloz în cele 8 Aliaje premium (valoare x1.65 – x3.60!).";
                }
                else
                {
                    float interval = refCtrl != null ? refCtrl.SmeltIntervalSeconds : 4f;
                    _refineryStatusText.text =
                        $"<color=#56F08A><b>RAFINĂRIE DE ALIAJE — ACTIVĂ (Niv. {refLvl}/5)</b></color>\n" +
                        $"Ciclu topire: <b>{interval:F1}s</b>  •  Bonus calitate: <b>+{Mathf.RoundToInt((refLvl - 1) * 20f)}%</b>\n" +
                        $"Aliaje produse total: <color=#FFD166><b>{crafted}</b></color>\n" +
                        "<size=86%><color=#94A3B8>Topire automată: Brichete → Bobine Cupru → Lingouri → Condensatoare → Plăci Titan → Nuclee Singularitate.</color></size>";
                }
            }

            if (_prestigeStatsText != null && PrestigeManager.Instance != null)
            {
                var pm = PrestigeManager.Instance;
                BigDouble claimable = pm.CalculateClaimableShares();
                double bonusPct = ResearchManager.ShareBonusPerAc * 100.0;
                double nextMult = 1.0 + (econ.CorporateShares + claimable).ToDouble() * ResearchManager.ShareBonusPerAc;

                _prestigeStatsText.text =
                    $"<color=#FFD166><b>PRESTIGIU FRANCIZĂ (ACȚIUNI CORPORATIVE)</b></color>\n" +
                    $"Francize lansate: <b>{pm.PrestigeCount}</b>  •  Acțiuni: <b>{econ.CorporateShares.Format()} AC</b>\n" +
                    $"Multiplicator global actual: <color=#56F08A><b>x{econ.PrestigeGlobalMultiplier:F2}</b></color> (+{bonusPct:F0}% / AC)\n" +
                    $"Progres prag (100K Cr): <b>{Mathf.RoundToInt(pm.ProgressNormalized * 100f)}%</b> ({econ.TotalCreditsRun.Format()} Cr)\n" +
                    $"<size=85%><color=#CBD5E1>Resetează Creditele, Silozul și upgrade-urile; PĂSTREAZĂ toate Cercetările (JC) și Acțiunile (AC)!</color></size>";

                if (_prestigeButton != null && _prestigeButtonLabel != null)
                {
                    bool can = pm.CanPrestige;
                    _prestigeButton.interactable = can;
                    if (!can)
                    {
                        _prestigeButtonLabel.text = "Necesită 100K Cr în sesiune";
                    }
                    else if (_confirmingPrestige)
                    {
                        _prestigeButtonLabel.text = $"CONFIRMĂ RESET? (+{claimable.Format()} AC → x{nextMult:F2})";
                    }
                    else
                    {
                        _prestigeButtonLabel.text = $"LANSARE FRANCIZĂ (+{claimable.Format()} AC)";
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
            SetRect(labelTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f));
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

        private static void SetRect(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }
    }
}
