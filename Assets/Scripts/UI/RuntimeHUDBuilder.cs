using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProgressiveSample
{
    /// <summary>
    /// Automatically builds and updates the Romanian incremental HUD overlay on top of the scene Canvas:
    /// Live Cr/sec & Research Tokens, Silo Capacity Bar, Shredder RPM & Overclock Heat Bar, Backpack units,
    /// Quick Controls Banner, and TAB/ESC Terminal toggle.
    /// </summary>
    public class RuntimeHUDBuilder : MonoBehaviour
    {
        private TMP_FontAsset _font;
        private TMP_Text _economyRateText;
        private TMP_Text _siloHeaderText;
        private Image _siloFillImage;
        private TMP_Text _overclockHeaderText;
        private Image _heatFillImage;
        private TMP_Text _backpackDetailText;
        private TMP_Text _droneStatusText;
        private TMP_Text _marketTickerText;
        private TMP_Text _biomeHeaderText;
        private TMP_Text _biomeSubText;
        private GameObject _offlineBanner;
        private TMP_Text _offlineBannerText;
        private float _offlineBannerTimer;
        private int _lastPlayerRingNumber = -1;

        private void Start()
        {
            BuildOverlayUI();

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnOfflineProgressGranted += ShowOfflineBanner;
                if (SaveManager.Instance.TryConsumePendingOfflineProgress(out BigDouble earned, out double secs))
                    ShowOfflineBanner(earned, secs);
            }

            if (MarketManager.Instance != null)
                MarketManager.Instance.OnMarketWaveChanged += HandleMarketWaveChanged;
            if (PrestigeManager.Instance != null)
                PrestigeManager.Instance.OnPrestigeCompleted += HandlePrestigeCompleted;
        }

        private void OnDestroy()
        {
            if (SaveManager.Instance != null)
                SaveManager.Instance.OnOfflineProgressGranted -= ShowOfflineBanner;
            if (MarketManager.Instance != null)
                MarketManager.Instance.OnMarketWaveChanged -= HandleMarketWaveChanged;
            if (PrestigeManager.Instance != null)
                PrestigeManager.Instance.OnPrestigeCompleted -= HandlePrestigeCompleted;
        }

        private void HandlePrestigeCompleted(BigDouble sharesGained, int totalPrestiges)
        {
            double mult = EconomyManager.Instance != null ? EconomyManager.Instance.PrestigeGlobalMultiplier : 1.0;
            ShowToast($"FRANCIZĂ #{totalPrestiges} LANSATĂ! <color=#FFD166>+{sharesGained.Format()} AC</color> — Multiplicator global <color=#56F08A>x{mult:F2}</color>!", 5.0f);
        }

        private void HandleMarketWaveChanged(ResourceType boomRes, float mult)
        {
            var res = ResourceCatalog.Get(boomRes);
            string hex = ColorUtility.ToHtmlStringRGB(res.PrimaryColor);
            ShowToast($"BURSĂ GALACTICĂ: Cerere mare pentru <color=#{hex}>{res.ShortNameRO}</color> — <color=#56F08A>x{mult:F2}!</color>", 3.8f);
        }

        private void Update()
        {
            HandleGlobalShortcuts();
            RefreshTelemetry();

            if (_offlineBannerTimer > 0f)
            {
                _offlineBannerTimer -= Time.unscaledDeltaTime;
                if (_offlineBannerTimer <= 0f && _offlineBanner != null)
                    _offlineBanner.SetActive(false);
            }
        }

        private void HandleGlobalShortcuts()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            // Open or close Terminal from anywhere with TAB (and close with ESC or E while open)
            if (kb.tabKey.wasPressedThisFrame)
            {
                if (InstanceHandler.TryGetInstance(out UpgradeShopView shop))
                    shop.Toggle();
            }
            else if (kb.escapeKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)
            {
                if (InstanceHandler.TryGetInstance(out UpgradeShopView shop) &&
                    shop.IsOpen &&
                    shop.OpenedFrame != Time.frameCount)
                {
                    shop.Hide();
                }
            }
        }

        private void BuildOverlayUI()
        {
            Canvas targetCanvas = null;
            if (InstanceHandler.TryGetInstance(out HUDView hudView))
                targetCanvas = hudView.GetComponentInParent<Canvas>();
            if (targetCanvas == null)
                targetCanvas = FindFirstObjectByType<Canvas>();
            if (targetCanvas == null) return;

            var anyTmp = targetCanvas.GetComponentInChildren<TMP_Text>(true);
            if (anyTmp != null) _font = anyTmp.font;

            var root = new GameObject("RuntimeRomanianHUD", typeof(RectTransform));
            root.transform.SetParent(targetCanvas.transform, false);
            // Place strictly before UpgradeShopView so menus always render on top of the HUD
            if (InstanceHandler.TryGetInstance(out UpgradeShopView shopView) && shopView.transform.parent == targetCanvas.transform)
                root.transform.SetSiblingIndex(shopView.transform.GetSiblingIndex());
            else
                root.transform.SetSiblingIndex(Mathf.Max(0, targetCanvas.transform.childCount - 2));

            var rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // 1. Top-Right Live Income & Research Telemetry Pill (right below HUDView's Credits display)
            var econCard = CreatePanel(root.transform, "EconomyTelemetryCard",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -132f), new Vector2(340f, 62f),
                new Color(0.08f, 0.11f, 0.16f, 0.86f));

            _economyRateText = CreateText(econCard.transform, "EconomyRateText",
                "+0.00 Cr/sec\nJetoane Cercetare: 0 JC", 16.5f, TextAlignmentOptions.Right);
            SetStretch(_economyRateText.rectTransform, 14f, 8f, -14f, -8f);

            // 1b. Live Galactic Market Ticker Card (right below Economy Telemetry)
            var marketCard = CreatePanel(root.transform, "MarketTickerCard",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -202f), new Vector2(360f, 66f),
                new Color(0.08f, 0.12f, 0.18f, 0.86f));

            _marketTickerText = CreateText(marketCard.transform, "MarketTickerText",
                "BURSĂ: Lemn x1.85 (45s)", 13.5f, TextAlignmentOptions.Right);
            SetStretch(_marketTickerText.rectTransform, 12f, 5f, -12f, -5f);

            // 2. Top-Left Shredder, Silo & Drone Fleet Industrial Panel
            var shredPanel = CreatePanel(root.transform, "ShredderHUDPanel",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -24f), new Vector2(390f, 174f),
                new Color(0.08f, 0.11f, 0.16f, 0.88f));

            // Silo label + bar
            _siloHeaderText = CreateText(shredPanel.transform, "SiloHeader",
                "SILOZ TOCĂTOR: 0 / 30 (0%)", 15.5f, TextAlignmentOptions.Left);
            var siloHeaderRt = _siloHeaderText.rectTransform;
            siloHeaderRt.anchorMin = new Vector2(0f, 1f);
            siloHeaderRt.anchorMax = new Vector2(1f, 1f);
            siloHeaderRt.pivot = new Vector2(0.5f, 1f);
            siloHeaderRt.anchoredPosition = new Vector2(0f, -10f);
            siloHeaderRt.sizeDelta = new Vector2(-28f, 24f);

            _siloFillImage = CreateProgressBar(shredPanel.transform, "SiloBar", -38f, new Color(0.22f, 0.82f, 0.52f));

            // Overclock / RPM label + heat bar
            _overclockHeaderText = CreateText(shredPanel.transform, "OverclockHeader",
                "60 RPM (1.0/s)  •  [F] Overclock GATA", 15f, TextAlignmentOptions.Left);
            var ocHeaderRt = _overclockHeaderText.rectTransform;
            ocHeaderRt.anchorMin = new Vector2(0f, 1f);
            ocHeaderRt.anchorMax = new Vector2(1f, 1f);
            ocHeaderRt.pivot = new Vector2(0.5f, 1f);
            ocHeaderRt.anchoredPosition = new Vector2(0f, -72f);
            ocHeaderRt.sizeDelta = new Vector2(-28f, 24f);

            _heatFillImage = CreateProgressBar(shredPanel.transform, "HeatBar", -100f, new Color(0.20f, 0.78f, 1.00f));

            // Backpack exact stack summary
            _backpackDetailText = CreateText(shredPanel.transform, "BackpackDetail",
                "Rucsac: 0 / 6 sloturi (0 resurse)", 14f, TextAlignmentOptions.Left);
            var bpRt = _backpackDetailText.rectTransform;
            bpRt.anchorMin = new Vector2(0f, 1f);
            bpRt.anchorMax = new Vector2(1f, 1f);
            bpRt.pivot = new Vector2(0.5f, 1f);
            bpRt.anchoredPosition = new Vector2(0f, -120f);
            bpRt.sizeDelta = new Vector2(-28f, 22f);
            _backpackDetailText.color = new Color(0.78f, 0.86f, 0.95f);

            // Autonomous Drone Fleet summary
            _droneStatusText = CreateText(shredPanel.transform, "DroneStatus",
                "Drone: 0/12  •  Deblochează în Terminal [TAB]", 13.5f, TextAlignmentOptions.Left);
            var drRt = _droneStatusText.rectTransform;
            drRt.anchorMin = new Vector2(0f, 1f);
            drRt.anchorMax = new Vector2(1f, 1f);
            drRt.pivot = new Vector2(0.5f, 1f);
            drRt.anchoredPosition = new Vector2(0f, -144f);
            drRt.sizeDelta = new Vector2(-28f, 22f);
            _droneStatusText.color = new Color(0.55f, 0.92f, 0.82f);

            // 3. Bottom-Right Controls Strip in Romanian (clear of Bottom-Left capacity bar)
            var controlsBar = CreatePanel(root.transform, "ControlsHintBar",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-24f, 20f), new Vector2(650f, 52f),
                new Color(0.06f, 0.08f, 0.12f, 0.80f));

            var hintTxt = CreateText(controlsBar.transform, "ControlsHintText",
                "[WASD] Deplasare  •  [Space / Click-Stânga] Dash  •  [Click-Dreapta] Aspirator\n[F] Overclock  •  [TAB / E] Upgrade-uri  •  [R] Cercetare & Prestigiu  •  [F5] Salvează",
                13.5f, TextAlignmentOptions.Center);
            hintTxt.color = new Color(0.84f, 0.90f, 0.98f);
            SetStretch(hintTxt.rectTransform, 10f, 2f, -10f, -2f);

            // 4. Top-Center Biome Ring & Base Compass Pill
            var biomeCard = CreatePanel(root.transform, "BiomeCompassCard",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -18f), new Vector2(480f, 58f),
                new Color(0.08f, 0.11f, 0.16f, 0.86f));

            _biomeHeaderText = CreateText(biomeCard.transform, "BiomeHeaderText",
                "INELUL 1: Codrul de Biomasă  •  Lemn (2 Cr)", 15.5f, TextAlignmentOptions.Center);
            var bhRt = _biomeHeaderText.rectTransform;
            bhRt.anchorMin = new Vector2(0f, 0.5f);
            bhRt.anchorMax = new Vector2(1f, 1f);
            bhRt.offsetMin = new Vector2(12f, 0f);
            bhRt.offsetMax = new Vector2(-12f, -4f);

            _biomeSubText = CreateText(biomeCard.transform, "BiomeSubText",
                "Bază: 0m (ACASĂ)  •  Penetrare: Tier 1/6", 13.5f, TextAlignmentOptions.Center);
            _biomeSubText.color = new Color(0.80f, 0.88f, 0.96f);
            var bsRt = _biomeSubText.rectTransform;
            bsRt.anchorMin = new Vector2(0f, 0f);
            bsRt.anchorMax = new Vector2(1f, 0.5f);
            bsRt.offsetMin = new Vector2(12f, 4f);
            bsRt.offsetMax = new Vector2(-12f, 0f);

            // 5. Offline Progress / Biome Entry Toast Banner (Top-Center below Biome pill, hidden by default)
            _offlineBanner = CreatePanel(root.transform, "OfflineProgressBanner",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -84f), new Vector2(540f, 52f),
                new Color(0.12f, 0.34f, 0.24f, 0.94f));
            _offlineBannerText = CreateText(_offlineBanner.transform, "OfflineText", "", 15.5f, TextAlignmentOptions.Center);
            SetStretch(_offlineBannerText.rectTransform, 14f, 6f, -14f, -6f);
            _offlineBanner.SetActive(false);
        }

        private void ShowOfflineBanner(BigDouble earned, double seconds)
        {
            if (_offlineBanner == null || _offlineBannerText == null) return;
            int mins = Mathf.Max(1, Mathf.RoundToInt((float)(seconds / 60.0)));
            _offlineBannerText.text = $"Tocătorul a procesat Silozul cât ai lipsit ({mins} min): <color=#FFD166>+{earned.Format()} Cr</color>!";
            _offlineBanner.SetActive(true);
            _offlineBannerTimer = 6.5f;
        }

        private void RefreshTelemetry()
        {
            var econ = EconomyManager.Instance;
            var shredder = MegaShredderController.Instance;

            if (econ != null && _economyRateText != null)
            {
                string prestigeTag = econ.CorporateShares > BigDouble.Zero
                    ? $"   •   <color=#FFD166>{econ.CorporateShares.Format()} AC (x{econ.PrestigeGlobalMultiplier:F2})</color>"
                    : "";
                _economyRateText.text =
                    $"<color=#56F08A>+{econ.CreditsPerSecond.Format()} Cr/sec</color>   •   Total: {econ.TotalCreditsRun.Format()} Cr\n" +
                    $"<color=#7DD3FC>Cercetare: {econ.ResearchTokens} JC</color>{prestigeTag}";
            }

            if (econ != null && _siloHeaderText != null && _siloFillImage != null)
            {
                float fill = econ.SiloFillNormalized;
                _siloFillImage.fillAmount = fill;

                if (econ.IsSiloFull)
                {
                    _siloHeaderText.text = $"<color=#FF6B6B>SILOZ PLIN: {Mathf.RoundToInt((float)econ.TotalSiloStored)} / {Mathf.RoundToInt((float)econ.MaxSiloCapacity)} (100%)</color>";
                    _siloFillImage.color = new Color(0.95f, 0.30f, 0.26f);
                }
                else
                {
                    _siloHeaderText.text = $"SILOZ BRUT: {econ.TotalSiloStored:F0} / {econ.MaxSiloCapacity:F0} ({Mathf.RoundToInt(fill * 100f)}%)";
                    _siloFillImage.color = Color.Lerp(new Color(0.22f, 0.82f, 0.52f), new Color(0.96f, 0.72f, 0.18f), fill);
                }
            }

            if (shredder != null && _overclockHeaderText != null && _heatFillImage != null)
            {
                float heat = shredder.HeatNormalized;
                _heatFillImage.fillAmount = Mathf.Max(0.02f, heat);

                string ocState;
                if (shredder.IsOverheated)
                {
                    ocState = "<color=#FF5544>[SUPRAÎNCĂLZIT]</color>";
                    _heatFillImage.color = new Color(0.95f, 0.25f, 0.20f);
                }
                else if (shredder.IsOverclockActive)
                {
                    ocState = "<color=#FFB703>[OVERCLOCK x2.5 ACTIV]</color>";
                    _heatFillImage.color = new Color(1.00f, 0.55f, 0.12f);
                }
                else
                {
                    ocState = "<color=#7DD3FC>[F] Overclock</color>";
                    _heatFillImage.color = new Color(0.22f, 0.78f, 1.00f);
                }

                _overclockHeaderText.text = $"{shredder.EffectiveRpm:F0} RPM ({shredder.UnitsPerSecond:F1}/s)  •  {ocState}";
            }

            if (_backpackDetailText != null && PlayerSuck.LocalInstance != null)
            {
                var suck = PlayerSuck.LocalInstance;
                _backpackDetailText.text =
                    $"Rucsac: {suck.currentCapacity} / {suck.maxCapacity} sloturi ({new BigDouble(suck.TotalCarriedUnits).Format()} resurse)";

                RefreshBiomeTelemetry(suck.transform.position);
            }

            if (_droneStatusText != null)
            {
                int drones = PlayerUpgrades.DroneCount;
                if (drones <= 0)
                {
                    _droneStatusText.text = "<color=#94A3B8>Drone: 0/12  •  Cumpără în Terminal [TAB]</color>";
                }
                else
                {
                    int maxRing = DroneFleetManager.GetEffectiveMaxRing();
                    var res = ResourceCatalog.Get(BiomeRingCatalog.GetByIndex(maxRing - 1).ResourceType);
                    _droneStatusText.text =
                        $"<color=#56F08A>Drone: {drones}/12 active</color>  •  Radar: Inel {maxRing} ({res.ShortNameRO})";
                }
            }

            if (_marketTickerText != null && MarketManager.Instance != null && econ != null)
            {
                var market = MarketManager.Instance;
                var boomInfo = ResourceCatalog.Get(market.CurrentBoomResource);
                string hex = ColorUtility.ToHtmlStringRGB(boomInfo.PrimaryColor);
                int secLeft = Mathf.CeilToInt(market.SecondsUntilNextCycle);

                int unlocked = Mathf.Clamp(PlayerUpgrades.PiercingTier, 1, ResourceCatalog.ResourceCount);
                int startIdx = Mathf.Max(0, unlocked - 3);
                string rates = "";
                for (int i = startIdx; i < unlocked; i++)
                {
                    var rt = (ResourceType)i;
                    var ri = ResourceCatalog.Get(rt);
                    float m = econ.GetMarketMultiplier(rt);
                    if (i > startIdx) rates += "  •  ";
                    rates += $"{ri.ShortNameRO} x{m:F2}";
                }

                _marketTickerText.text =
                    $"<color=#FFD166>BURSĂ BOOM:</color> <color=#{hex}>{boomInfo.ShortNameRO} x{market.CurrentBoomMultiplier:F2}</color> ({secLeft}s)\n" +
                    $"<size=82%><color=#CBD5E1>{rates}</color></size>";
            }
        }

        private void RefreshBiomeTelemetry(Vector3 playerPos)
        {
            if (_biomeHeaderText == null || _biomeSubText == null) return;

            Vector3 center = ProceduralWorldRings.Instance != null
                ? ProceduralWorldRings.Instance.WorldCenter
                : Vector3.zero;

            float dist = new Vector2(playerPos.x - center.x, playerPos.z - center.z).magnitude;
            var ring = BiomeRingCatalog.GetAtDistance(dist);
            var res = ResourceCatalog.Get(ring.ResourceType);
            string hex = ColorUtility.ToHtmlStringRGB(ring.FrontierGlowColor);

            _biomeHeaderText.text =
                $"<color=#{hex}>INELUL {ring.RingNumber}: {ring.BiomeNameRO}</color>  •  {res.ShortNameRO} ({new BigDouble(res.BaseValueCr).Format()} Cr)";

            int tier = PlayerUpgrades.PiercingTier;
            string dir = BiomeRingCatalog.GetCardinalDirectionRO(playerPos, center);
            string tierStatus = tier < ring.RequiredPiercingTier
                ? $"<color=#FF6B6B>CERE PENETRARE {ring.RequiredPiercingTier} (ai {tier})!</color>"
                : $"<color=#7DD3FC>Penetrare: Tier {tier}/6</color>";

            _biomeSubText.text = $"Bază: {Mathf.RoundToInt(dist)}m ({dir})  •  {tierStatus}";

            if (_lastPlayerRingNumber > 0 && _lastPlayerRingNumber != ring.RingNumber && _offlineBannerTimer <= 0f)
            {
                string warn = tier < ring.RequiredPiercingTier
                    ? $" — <color=#FF6B6B>Atenție: necesită Penetrare {ring.RequiredPiercingTier}!</color>"
                    : $" — {res.ShortNameRO} ({new BigDouble(res.BaseValueCr).Format()} Cr/u)";
                ShowToast($"Ai intrat în <color=#{hex}>Inelul {ring.RingNumber}: {ring.BiomeNameRO}</color>{warn}", 3.4f);
            }
            _lastPlayerRingNumber = ring.RingNumber;
        }

        private void ShowToast(string message, float duration)
        {
            if (_offlineBanner == null || _offlineBannerText == null) return;
            _offlineBannerText.text = message;
            _offlineBanner.SetActive(true);
            _offlineBannerTimer = duration;
        }

        private GameObject CreatePanel(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = false;
            return go;
        }

        private Image CreateProgressBar(Transform parent, string name, float yOffset, Color fillColor)
        {
            var bg = new GameObject(name + "_BG", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(parent, false);
            var bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 1f);
            bgRt.anchorMax = new Vector2(1f, 1f);
            bgRt.pivot = new Vector2(0.5f, 1f);
            bgRt.anchoredPosition = new Vector2(0f, yOffset);
            bgRt.sizeDelta = new Vector2(-28f, 14f);

            var bgImg = bg.GetComponent<Image>();
            bgImg.color = new Color(0.18f, 0.22f, 0.30f, 0.95f);
            bgImg.raycastTarget = false;

            var fill = new GameObject(name + "_Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(bg.transform, false);
            var fillRt = fill.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            var fillImg = fill.GetComponent<Image>();
            fillImg.color = fillColor;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = 0;
            fillImg.fillAmount = 0f;
            fillImg.raycastTarget = false;

            return fillImg;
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

        private static void SetStretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }
    }
}
