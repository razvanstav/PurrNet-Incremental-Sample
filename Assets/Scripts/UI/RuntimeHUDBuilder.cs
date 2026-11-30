using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProgressiveSample
{
    /// <summary>
    /// Counter-Strike 2 inspired compact Tactical HUD:
    /// Sharp translucent dark-slate panels with colored accent strips, crisp numeric readouts,
    /// zero text walls, [B]/[TAB] Buy Menu shortcut, Golden Meteor compass & Dash Combo badge.
    /// </summary>
    public class RuntimeHUDBuilder : MonoBehaviour
    {
        private TMP_FontAsset _font;
        private TMP_Text _economyRateText;
        private TMP_Text _marketTickerText;
        private TMP_Text _marketBoardText;
        private TMP_Text _siloHeaderText;
        private TMP_Text _siloBreakdownText;
        private Image _siloFillImage;
        private TMP_Text _overclockHeaderText;
        private Image _heatFillImage;
        private TMP_Text _compactLoadoutText;
        private TMP_Text _contractText;
        private GameObject _forestObjectiveCard;
        private TMP_Text _forestObjectiveTitle;
        private TMP_Text _forestObjectiveText;
        private float _copperSummaryUntil = -1f;
        private TMP_Text _biomeHeaderText;
        private TMP_Text _biomeSubText;
        private GameObject _eventPill;
        private TMP_Text _eventPillText;
        private GameObject _toastBanner;
        private TMP_Text _toastBannerText;
        private float _toastBannerTimer;
        private float _telemetryRefreshTimer;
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
            {
                PrestigeManager.Instance.OnPrestigeCompleted += HandlePrestigeCompleted;
                PrestigeManager.Instance.OnCoreAscensionCompleted += HandleCoreAscensionCompleted;
            }
            if (WorldEventManager.Instance != null)
                WorldEventManager.Instance.OnGoldenMeteorSpawned += HandleGoldenMeteorSpawned;
            if (ContractManager.Instance != null)
                ContractManager.Instance.OnContractCompleted += HandleContractCompleted;
        }

        private void OnDestroy()
        {
            if (SaveManager.Instance != null)
                SaveManager.Instance.OnOfflineProgressGranted -= ShowOfflineBanner;
            if (MarketManager.Instance != null)
                MarketManager.Instance.OnMarketWaveChanged -= HandleMarketWaveChanged;
            if (PrestigeManager.Instance != null)
            {
                PrestigeManager.Instance.OnPrestigeCompleted -= HandlePrestigeCompleted;
                PrestigeManager.Instance.OnCoreAscensionCompleted -= HandleCoreAscensionCompleted;
            }
            if (WorldEventManager.Instance != null)
                WorldEventManager.Instance.OnGoldenMeteorSpawned -= HandleGoldenMeteorSpawned;
            if (ContractManager.Instance != null)
                ContractManager.Instance.OnContractCompleted -= HandleContractCompleted;
        }

        private void HandleContractCompleted(ContractInfo info)
        {
            string jcPart = info.RewardJc > 0 ? $"  •  <color=#38BDF8>+{info.RewardJc} JC</color>" : "";
            ShowToast($"<color=#56F08A>✓ MISIUNE COMPLETĂ:</color> {info.TitleRO}{jcPart}", 3.8f);
        }

        private void HandleGoldenMeteorSpawned(Vector3 meteorPos)
        {
            ShowToast("<color=#FFD166>★ METEORIT DE AUR</color> detectat! Urmează fasciculul auriu pentru JC bonus!", 4.2f);
        }

        private void HandlePrestigeCompleted(BigDouble sharesGained, int totalPrestiges)
        {
            string multStr = EconomyManager.Instance != null
                ? EconomyManager.Instance.PrestigeGlobalMultiplierBig.Format(2, false)
                : "1.0";
            ShowToast($"FRANCIZĂ #{totalPrestiges}  •  <color=#FFD166>+{sharesGained.Format()} AC</color>  •  <color=#56F08A>x{multStr}</color>", 4.5f);
        }

        private void HandleCoreAscensionCompleted(BigDouble shardsGained, int totalAscensions)
        {
            string multStr = EconomyManager.Instance != null
                ? EconomyManager.Instance.CoreAscensionMultiplierBig.Format(2, false)
                : "1.0";
            ShowToast($"<color=#C084FC>★ ASCENSIUNE MIEZ #{totalAscensions}</color>  •  +{shardsGained.Format()} FM  •  <color=#56F08A>x{multStr}</color>", 5.0f);
        }

        private void HandleMarketWaveChanged(ResourceType boomRes, float mult)
        {
            var res = ResourceCatalog.Get(boomRes);
            string hex = ColorUtility.ToHtmlStringRGB(res.PrimaryColor);
            ShowToast($"BURSĂ BOOM  •  <color=#{hex}>{res.ShortNameRO.ToUpperInvariant()}</color>  <color=#56F08A>x{mult:F2}</color>", 3.2f);
        }

        private void Update()
        {
            HandleGlobalShortcuts();

            _telemetryRefreshTimer -= Time.unscaledDeltaTime;
            if (_telemetryRefreshTimer <= 0f)
            {
                _telemetryRefreshTimer = 0.1f;
                RefreshTelemetry();
            }

            if (_toastBannerTimer > 0f)
            {
                _toastBannerTimer -= Time.unscaledDeltaTime;
                if (_toastBannerTimer <= 0f && _toastBanner != null)
                    _toastBanner.SetActive(false);
            }
        }

        private void HandleGlobalShortcuts()
        {
            if (CoreVictoryUI.BlocksGameInput) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            // Open or close CS-style Buy Menu from anywhere with TAB or B
            if (kb.tabKey.wasPressedThisFrame || kb.bKey.wasPressedThisFrame)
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

            var root = new GameObject("CS_TacticalHUD", typeof(RectTransform));
            root.transform.SetParent(targetCanvas.transform, false);
            if (InstanceHandler.TryGetInstance(out UpgradeShopView shopView) && shopView.transform.parent == targetCanvas.transform)
                root.transform.SetSiblingIndex(shopView.transform.GetSiblingIndex());
            else
                root.transform.SetSiblingIndex(Mathf.Max(0, targetCanvas.transform.childCount - 2));

            Stretch(root.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

            // 1. TOP-LEFT: Compact Tactical Industrial Block (328 x 154)
            var leftCard = CreatePanel(root.transform, "IndustrialCard",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -20f), new Vector2(328f, 154f),
                new Color(0.065f, 0.082f, 0.115f, 0.86f));
            AddLeftAccent(leftCard.transform, new Color(0.96f, 0.65f, 0.14f, 1f));

            _siloHeaderText = CreateText(leftCard.transform, "SiloHeader", "SILOZ  0/30", 14f, TextAlignmentOptions.Left);
            PlaceLine(_siloHeaderText.rectTransform, -8f, 20f);
            _siloFillImage = CreateProgressBar(leftCard.transform, "SiloBar", -30f, new Color(0.20f, 0.82f, 0.52f));

            _siloBreakdownText = CreateText(leftCard.transform, "SiloBreakdown", "Siloz gol — taie și aspiră resurse", 11.5f, TextAlignmentOptions.Left);
            _siloBreakdownText.fontStyle = FontStyles.Normal;
            _siloBreakdownText.color = new Color(0.68f, 0.78f, 0.88f);
            PlaceLine(_siloBreakdownText.rectTransform, -44f, 18f);

            _overclockHeaderText = CreateText(leftCard.transform, "OcHeader", "60 RPM  •  [F] OC", 14f, TextAlignmentOptions.Left);
            PlaceLine(_overclockHeaderText.rectTransform, -68f, 20f);
            _heatFillImage = CreateProgressBar(leftCard.transform, "HeatBar", -90f, new Color(0.22f, 0.76f, 0.98f));

            _compactLoadoutText = CreateText(leftCard.transform, "Loadout", "RUCSAC 0/8 | DRONE 0/12", 13f, TextAlignmentOptions.Left);
            _compactLoadoutText.color = new Color(0.76f, 0.85f, 0.94f);
            _compactLoadoutText.enableAutoSizing = true;
            _compactLoadoutText.fontSizeMin = 10.5f;
            _compactLoadoutText.fontSizeMax = 13f;
            PlaceLine(_compactLoadoutText.rectTransform, -118f, 24f);

            // 1b. TOP-LEFT (below Industrial): Compact CS Tactical Mission Card (328 x 52)
            var contractCard = CreatePanel(root.transform, "ContractCard",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -182f), new Vector2(328f, 52f),
                new Color(0.065f, 0.082f, 0.115f, 0.86f));
            AddLeftAccent(contractCard.transform, new Color(0.34f, 0.86f, 0.56f, 1f));
            _contractText = CreateText(contractCard.transform, "ContractText", "MISIUNE #1: Taie 5 noduri [0/5]", 13f, TextAlignmentOptions.Left);
            Stretch(_contractText.rectTransform, 14f, 4f, -10f, -4f);

            // 2. TOP-CENTER: Sleek Biome Compass Pill (460 x 52)
            var biomeCard = CreatePanel(root.transform, "BiomeCompassCard",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -18f), new Vector2(460f, 52f),
                new Color(0.065f, 0.082f, 0.115f, 0.86f));
            AddTopAccent(biomeCard.transform, new Color(0.32f, 0.85f, 0.45f, 1f));

            _biomeHeaderText = CreateText(biomeCard.transform, "BiomeHeader", "INEL 1  •  CODRUL DE BIOMASĂ", 14.5f, TextAlignmentOptions.Center);
            SetRect(_biomeHeaderText.rectTransform, new Vector2(0f, 0.48f), new Vector2(1f, 1f), new Vector2(10f, 0f), new Vector2(-10f, -4f));

            _biomeSubText = CreateText(biomeCard.transform, "BiomeSub", "BAZĂ 0m  •  PENETRARE T1", 12.5f, TextAlignmentOptions.Center);
            _biomeSubText.fontStyle = FontStyles.Normal;
            _biomeSubText.color = new Color(0.76f, 0.84f, 0.94f);
            SetRect(_biomeSubText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.48f), new Vector2(10f, 3f), new Vector2(-10f, 0f));

            // 2b. Dynamic Active Event / Dash Combo Pill (only visible when Combo >= 2 or Golden Meteor is active!)
            _eventPill = CreatePanel(root.transform, "ActiveEventPill",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -76f), new Vector2(350f, 30f),
                new Color(0.16f, 0.12f, 0.05f, 0.92f));
            AddLeftAccent(_eventPill.transform, new Color(1.00f, 0.80f, 0.18f, 1f));
            _eventPillText = CreateText(_eventPill.transform, "EventText", "", 13.5f, TextAlignmentOptions.Center);
            Stretch(_eventPillText.rectTransform, 10f, 0f, -10f, 0f);
            _eventPill.SetActive(false);

            // 3. TOP-RIGHT: Compact Rate + Live Market Board (below native Credits display, 314 x 96)
            var rightCard = CreatePanel(root.transform, "EconomyMarketCard",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, -124f), new Vector2(314f, 96f),
                new Color(0.065f, 0.082f, 0.115f, 0.86f));
            AddRightAccent(rightCard.transform, new Color(0.22f, 0.74f, 0.97f, 1f));

            _economyRateText = CreateText(rightCard.transform, "Rate", "+0/s  •  0 JC", 14f, TextAlignmentOptions.Right);
            SetRect(_economyRateText.rectTransform, new Vector2(0f, 0.64f), new Vector2(1f, 1f), new Vector2(10f, 0f), new Vector2(-14f, -4f));

            _marketTickerText = CreateText(rightCard.transform, "Market", "BURSĂ: LEMN x1.85 (45s)", 12.5f, TextAlignmentOptions.Right);
            _marketTickerText.fontStyle = FontStyles.Normal;
            _marketTickerText.color = new Color(0.84f, 0.90f, 0.96f);
            SetRect(_marketTickerText.rectTransform, new Vector2(0f, 0.34f), new Vector2(1f, 0.66f), new Vector2(10f, 0f), new Vector2(-14f, 0f));

            _marketBoardText = CreateText(rightCard.transform, "MarketBoard", "", 11f, TextAlignmentOptions.Right);
            _marketBoardText.fontStyle = FontStyles.Normal;
            _marketBoardText.color = new Color(0.68f, 0.78f, 0.88f);
            SetRect(_marketBoardText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.36f), new Vector2(10f, 4f), new Vector2(-14f, 0f));

            _forestObjectiveCard = CreatePanel(root.transform, "ForestObjective",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, -228f), new Vector2(314f, 106f),
                new Color(0.065f, 0.082f, 0.115f, 0.94f));
            Color objectiveColor = new Color(0.68f, 0.90f, 1.00f);
            AddRightAccent(_forestObjectiveCard.transform, objectiveColor);
            _forestObjectiveTitle = CreateText(_forestObjectiveCard.transform, "Title", "DRUMUL SPRE CUPRU", 12f, TextAlignmentOptions.Left);
            _forestObjectiveTitle.color = objectiveColor;
            SetRect(_forestObjectiveTitle.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(12f, -24f), new Vector2(-12f, -5f));
            _forestObjectiveText = CreateText(_forestObjectiveCard.transform, "NextStep", "", 15f, TextAlignmentOptions.Left);
            _forestObjectiveText.enableAutoSizing = true;
            _forestObjectiveText.fontSizeMin = 12f;
            _forestObjectiveText.fontSizeMax = 15f;
            SetRect(_forestObjectiveText.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 6f), new Vector2(-12f, -25f));
            _forestObjectiveCard.SetActive(false);

            // 4. BOTTOM-RIGHT: Minimal Single-Line CS Keycap Strip (910 x 32)
            var controlsBar = CreatePanel(root.transform, "ControlsStrip",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-20f, 18f), new Vector2(910f, 32f),
                new Color(0.055f, 0.070f, 0.100f, 0.80f));

            var hintTxt = CreateText(controlsBar.transform, "Hint",
                "[SPACE] DASH  •  [RMB] ASPIRĂ  •  [SCROLL] ZOOM  •  [G] RELEU  •  [H] BAZĂ  •  [M] RADAR  •  [F] OC  •  [B] SHOP  •  [R] LAB  •  [O] SETĂRI",
                11.5f, TextAlignmentOptions.Center);
            hintTxt.fontStyle = FontStyles.Normal;
            hintTxt.color = new Color(0.80f, 0.86f, 0.94f);
            Stretch(hintTxt.rectTransform, 8f, 0f, -8f, 0f);

            // 5. Compact Toast Banner (below Event Pill)
            _toastBanner = CreatePanel(root.transform, "ToastBanner",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -112f), new Vector2(470f, 38f),
                new Color(0.09f, 0.24f, 0.18f, 0.94f));
            _toastBannerText = CreateText(_toastBanner.transform, "ToastText", "", 14f, TextAlignmentOptions.Center);
            Stretch(_toastBannerText.rectTransform, 12f, 0f, -12f, 0f);
            _toastBanner.SetActive(false);
        }

        private void ShowOfflineBanner(BigDouble earned, double seconds)
        {
            int mins = Mathf.Max(1, Mathf.RoundToInt((float)(seconds / 60.0)));
            ShowToast($"OFFLINE ({mins}m)  •  <color=#FFD166>+{earned.Format()} Cr</color>", 5.5f);
        }

        private void RefreshTelemetry()
        {
            var econ = EconomyManager.Instance;
            var shredder = MegaShredderController.Instance;

            if (econ != null && _economyRateText != null)
            {
                string acTag = econ.CorporateShares > BigDouble.Zero
                    ? $"  •  <color=#FFD166>{econ.CorporateShares.Format()} AC</color>"
                    : "";
                string fmTag = econ.CoreShards > BigDouble.Zero
                    ? $"  •  <color=#C084FC>{econ.CoreShards.Format()} FM</color>"
                    : "";
                _economyRateText.text =
                    $"<color=#56F08A>+{econ.CreditsPerSecond.Format()}/s</color>  •  <color=#38BDF8>{econ.ResearchTokens} JC</color>{acTag}{fmTag}";
            }

            if (econ != null && _siloHeaderText != null && _siloFillImage != null)
            {
                float fill = Mathf.Clamp01(econ.SiloFillNormalized);
                _siloFillImage.rectTransform.anchorMax = new Vector2(fill, 1f);
                if (econ.IsSiloFull)
                {
                    _siloHeaderText.text = $"<color=#FF6B6B>SILOZ PLIN  {Mathf.RoundToInt((float)econ.TotalSiloStored)}/{Mathf.RoundToInt((float)econ.MaxSiloCapacity)}</color>";
                    _siloFillImage.color = new Color(0.95f, 0.28f, 0.24f);
                }
                else
                {
                    _siloHeaderText.text = $"SILOZ  {econ.TotalSiloStored:F0}/{econ.MaxSiloCapacity:F0}";
                    _siloFillImage.color = Color.Lerp(new Color(0.20f, 0.82f, 0.52f), new Color(0.96f, 0.72f, 0.18f), fill);
                }

                if (_siloBreakdownText != null)
                {
                    var sb = new System.Text.StringBuilder(64);
                    int shown = 0;
                    for (int i = ResourceCatalog.ResourceCount - 1; i >= 0 && shown < 4; i--)
                    {
                        double amt = econ.GetSiloAmount((ResourceType)i);
                        if (amt < 0.5) continue;
                        var resInfo = ResourceCatalog.Get((ResourceType)i);
                        string hex = ColorUtility.ToHtmlStringRGB(resInfo.PrimaryColor);
                        if (shown > 0) sb.Append("  •  ");
                        sb.Append($"<color=#{hex}>{resInfo.ShortNameRO} {new BigDouble(amt).Format()}</color>");
                        shown++;
                    }
                    _siloBreakdownText.text = shown > 0 ? sb.ToString() :
                        DroneFleetManager.ForestryDroneCount == 2 ? "Dronele aduc lemnul de la gater" :
                        DroneFleetManager.HasForestryDrone ? "Drona aduce lemnul la tocător" : "Siloz gol — colectează din pădure";
                }
            }

            if (shredder != null && _overclockHeaderText != null && _heatFillImage != null)
            {
                _heatFillImage.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(Mathf.Max(0.02f, shredder.HeatNormalized)), 1f);
                string ocTag;
                if (shredder.IsOverheated)
                {
                    ocTag = "<color=#FF5544>RĂCIRE</color>";
                    _heatFillImage.color = new Color(0.95f, 0.25f, 0.20f);
                }
                else if (shredder.IsOverclockActive)
                {
                    ocTag = "<color=#FBBF24>OC x2.5</color>";
                    _heatFillImage.color = new Color(1.00f, 0.55f, 0.12f);
                }
                else
                {
                    ocTag = "<color=#38BDF8>[F] OC</color>";
                    _heatFillImage.color = new Color(0.22f, 0.78f, 1.00f);
                }

                _overclockHeaderText.text = $"{shredder.EffectiveRpm:F0} RPM ({shredder.UnitsPerSecond:F1}/s)  •  {ocTag}";
            }

            Vector3 playerPos = Vector3.zero;
            bool hasPlayer = PlayerSuck.LocalInstance != null;
            if (_compactLoadoutText != null)
            {
                string bagStr = hasPlayer
                    ? $"RUCSAC {PlayerSuck.LocalInstance.currentCapacity}/{PlayerSuck.LocalInstance.maxCapacity}"
                    : "RUCSAC 0/8";
                int drones = PlayerUpgrades.DroneCount;
                string droneStr = drones > 0
                    ? $"<color=#34D399>DRONE {drones}/12</color>"
                    : "DRONE 0/12";
                if (DroneFleetManager.HasForestryDrone)
                    droneStr += $" · {DroneFleetManager.ForestryDroneCount} la lemn";
                string relayStr = "";
                if (PlayerUpgrades.FieldRelayCount > 0)
                {
                    int activeR = FieldRelayManager.Instance != null ? FieldRelayManager.Instance.ActiveRelayCount : 0;
                    relayStr = $" | <color=#38BDF8>REL {activeR}/{PlayerUpgrades.FieldRelayCount}</color>";
                }
                _compactLoadoutText.text = $"{bagStr} | {droneStr}{relayStr}";
            }

            if (_contractText != null && ContractManager.Instance != null)
                _contractText.text = ContractManager.Instance.GetCompactHudLine();

            RefreshForestObjective();

            if (hasPlayer)
            {
                playerPos = PlayerSuck.LocalInstance.transform.position;
                RefreshBiomeTelemetry(playerPos);
            }

            RefreshEventPill(playerPos, hasPlayer);

            if (_marketTickerText != null && MarketManager.Instance != null)
            {
                var market = MarketManager.Instance;
                var boom = ResourceCatalog.Get(market.CurrentBoomResource);
                string hex = ColorUtility.ToHtmlStringRGB(boom.PrimaryColor);
                int secLeft = Mathf.CeilToInt(market.SecondsUntilNextCycle);
                _marketTickerText.text =
                    $"BURSĂ: <color=#{hex}><b>{boom.ShortNameRO.ToUpperInvariant()} x{market.CurrentBoomMultiplier:F2}</b></color> ({secLeft}s)";

                if (_marketBoardText != null && econ != null)
                {
                    int unlocked = Mathf.Clamp(PlayerUpgrades.PiercingTier, 1, ResourceCatalog.ResourceCount);
                    var sb = new System.Text.StringBuilder(96);
                    for (int i = 0; i < unlocked; i++)
                    {
                        var rType = (ResourceType)i;
                        var rInfo = ResourceCatalog.Get(rType);
                        float m = econ.GetMarketMultiplier(rType);
                        if (i > 0) sb.Append("  ");
                        bool isBoom = rType == market.CurrentBoomResource;
                        string colHex = isBoom ? "56F08A" : (m >= 1.0f ? "CBD5E1" : "F87171");
                        string shortTag = rInfo.ShortNameRO.Length >= 3 ? rInfo.ShortNameRO.Substring(0, 3) : rInfo.ShortNameRO;
                        sb.Append($"<color=#{colHex}>{shortTag}:x{m:F2}</color>");
                    }
                    _marketBoardText.text = sb.ToString();
                }
            }
        }

        private void RefreshForestObjective()
        {
            if (_forestObjectiveCard == null) return;
            var expedition = ForestExpedition.Instance;
            if (expedition == null) return;

            string title = "DRUMUL SPRE CUPRU";
            string objective = expedition.ObjectiveText;
            if (expedition.CopperUnlocked)
            {
                if (_copperSummaryUntil < 0f)
                    _copperSummaryUntil = Time.unscaledTime + 45f;
                var copper = CopperExpedition.Instance;
                title = copper != null && copper.GoldUnlocked ? "DRUM DESCHIS SPRE AUR" : "CARIERA DE CUPRU";
                objective = copper != null ? copper.ObjectiveText : "";
                var gold = GoldExpedition.Instance;
                if (copper != null && copper.GoldUnlocked && gold != null)
                {
                    var crystal = CrystalExpedition.Instance;
                    if (gold.CrystalUnlocked && crystal != null)
                    {
                        title = crystal.MeteoriteUnlocked ? "CENTURA DE IMPACT" : "CAVERNELE DE CRISTAL";
                        objective = crystal.ObjectiveText;
                        if (crystal.MeteoriteUnlocked && CoreExpedition.Instance != null)
                        {
                            title = "ULTIMA LIVRARE";
                            objective = CoreExpedition.Instance.ObjectiveText;
                        }
                    }
                    else
                    {
                        title = "SEIFURILE AURIFERE";
                        objective = gold.ObjectiveText;
                    }
                }
                else if (expedition.CopperSeconds > 0f && Time.unscaledTime < _copperSummaryUntil)
                {
                    if (expedition.FirstFlightSeconds > 0f) title += $" · Zbor {FormatSplit(expedition.FirstFlightSeconds)}";
                    title += $" · Colos {FormatSplit(expedition.CopperSeconds)}";
                }
            }
            else
            {
                _copperSummaryUntil = -1f;
                if (expedition.FirstFlightSeconds > 0f)
                    title += $"   ·   PRIMUL ZBOR {FormatSplit(expedition.FirstFlightSeconds)}";
            }
            bool visible = !string.IsNullOrEmpty(objective);
            if (_forestObjectiveCard.activeSelf != visible)
                _forestObjectiveCard.SetActive(visible);
            if (visible)
            {
                _forestObjectiveTitle.text = title;
                _forestObjectiveText.text = objective;
            }
        }

        private static string FormatSplit(float activeSeconds)
        {
            int seconds = Mathf.FloorToInt(activeSeconds);
            return $"{seconds / 60}:{seconds % 60:00}";
        }

        private void RefreshEventPill(Vector3 playerPos, bool hasPlayer)
        {
            if (_eventPill == null || _eventPillText == null) return;
            var events = WorldEventManager.Instance;
            if (events == null)
            {
                _eventPill.SetActive(false);
                return;
            }

            bool hasMeteor = events.HasActiveMeteor;
            int combo = events.ComboCount;

            if (!hasMeteor && combo < 2)
            {
                if (_eventPill.activeSelf) _eventPill.SetActive(false);
                return;
            }

            string text = "";
            if (hasMeteor)
            {
                Vector3 mPos = events.ActiveMeteorPosition;
                float distMeters = hasPlayer
                    ? new Vector2(mPos.x - playerPos.x, mPos.z - playerPos.z).magnitude
                    : 0f;
                string dir = hasPlayer ? BiomeRingCatalog.GetCardinalDirectionRO(playerPos, mPos) : "";
                int secs = Mathf.CeilToInt(events.ActiveMeteorSecondsLeft);
                text = $"<color=#FFD166>★ METEORIT AUR  {BiomeRingCatalog.FormatDistanceRO(distMeters)} {dir} ({secs}s)</color>";
            }

            if (combo >= 2)
            {
                if (text.Length > 0) text += "   |   ";
                text += $"<color=#56F08A>COMBO x{events.ComboYieldMultiplier:F1}</color>";
            }

            _eventPillText.text = text;
            if (!_eventPill.activeSelf) _eventPill.SetActive(true);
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

            _biomeHeaderText.text = $"<color=#{hex}>INEL {ring.RingNumber}</color>  •  {ring.BiomeNameRO.ToUpperInvariant()}";

            int tier = PlayerUpgrades.PiercingTier;
            string dir = BiomeRingCatalog.GetCardinalDirectionRO(playerPos, center);
            string distStr = BiomeRingCatalog.FormatDistanceRO(dist);
            double depthYield = BiomeRingCatalog.GetDepthYieldMultiplier(ring, dist);
            string depthTag = depthYield >= 1.15 ? $"   •   <color=#56F08A>LOOT x{depthYield:F1}</color>" : "";
            string tierStatus = tier < ring.RequiredPiercingTier
                ? $"<color=#FF6B6B>CERE T{ring.RequiredPiercingTier}!</color>"
                : $"<color=#38BDF8>T{tier}/6</color>";

            string resourceUse = EconomyManager.RoutesToCapacitorPress(ring.ResourceType)
                ? $"{EconomyManager.CrystalPerCapacitor} cristale / condensator"
                : $"{res.ShortNameRO} ({new BigDouble(res.BaseValueCr).Format()} Cr)";
            _biomeSubText.text = $"BAZĂ {distStr} {dir}   •   {resourceUse}{depthTag}   •   {tierStatus}";

            if (_lastPlayerRingNumber > 0 && _lastPlayerRingNumber != ring.RingNumber && _toastBannerTimer <= 0f)
            {
                string warn = tier < ring.RequiredPiercingTier
                    ? $"  •  <color=#FF6B6B>CERE PENETRARE T{ring.RequiredPiercingTier}</color>"
                    : $"  •  {resourceUse}";
                ShowToast($"<color=#{hex}>INEL {ring.RingNumber}: {ring.BiomeNameRO.ToUpperInvariant()}</color>{warn}", 3.0f);
            }
            _lastPlayerRingNumber = ring.RingNumber;
        }

        private void ShowToast(string message, float duration)
        {
            if (_toastBanner == null || _toastBannerText == null) return;
            _toastBannerText.text = message;
            _toastBanner.SetActive(true);
            _toastBannerTimer = duration;
        }

        private GameObject CreatePanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = bg;
            img.raycastTarget = false;
            return go;
        }

        private static void AddLeftAccent(Transform parent, Color c)
        {
            var go = new GameObject("AccentL", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(3f, 0f);
            var img = go.GetComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
        }

        private static void AddRightAccent(Transform parent, Color c)
        {
            var go = new GameObject("AccentR", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(3f, 0f);
            var img = go.GetComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
        }

        private static void AddTopAccent(Transform parent, Color c)
        {
            var go = new GameObject("AccentT", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 2f);
            var img = go.GetComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
        }

        private static void PlaceLine(RectTransform rt, float yOffset, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(4f, yOffset);
            rt.sizeDelta = new Vector2(-24f, height);
        }

        private Image CreateProgressBar(Transform parent, string name, float yOffset, Color fillColor)
        {
            var bg = new GameObject(name + "_BG", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(parent, false);
            var bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 1f);
            bgRt.anchorMax = new Vector2(1f, 1f);
            bgRt.pivot = new Vector2(0.5f, 1f);
            bgRt.anchoredPosition = new Vector2(4f, yOffset);
            bgRt.sizeDelta = new Vector2(-24f, 10f);

            var bgImg = bg.GetComponent<Image>();
            bgImg.color = new Color(0.15f, 0.19f, 0.26f, 0.95f);
            bgImg.raycastTarget = false;

            var fill = new GameObject(name + "_Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(bg.transform, false);
            var fillRt = fill.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            var fillImg = fill.GetComponent<Image>();
            fillImg.color = fillColor;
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
