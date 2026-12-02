using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProgressiveSample
{
    public partial class RuntimeHUDBuilder : MonoBehaviour
    {
        private TMP_FontAsset _font;
        private GameObject _overlay;
        private TMP_Text _economyRateText;
        private TMP_Text _marketTickerText;
        private TMP_Text _marketBoardText;
        private GameObject _controlsHelp;
        private TMP_Text _siloHeaderText;
        private Button _coilLink, _ingotLink, _capacitorLink, _plateLink;
        private TMP_Text _siloBreakdownText;
        private ResourceType _fieldResource;
        private RectTransform _stationRect;
        private RectTransform _contractRect;
        private Image _siloFillImage;
        private TMP_Text _overclockHeaderText;
        private Image _heatFillImage;
        private TMP_Text _contractText;
        private GameObject _missionCard;
        private TMP_Text _missionTitle, _missionAction, _missionProgress;
        private RectTransform _landmarkTag;
        private RectTransform[] _landmarkObstacles;
        private TMP_Text _landmarkName;
        private Camera _worldCamera;
        private MissionObjective _currentMission;
        private TMP_Text _biomeHeaderText;
        private TMP_Text _biomeSubText;
        private TMP_Text _playerLevelText;
        private GameObject _eventPill;
        private TMP_Text _eventPillText;
        private GameObject _toastBanner;
        private TMP_Text _toastBannerText;
        private float _toastBannerTimer;
        private float _telemetryRefreshTimer;

        private void Start()
        {
            BuildOverlayUI();

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnOfflineProgressGranted += ShowOfflineBanner;
                if (SaveManager.Instance.TryConsumePendingOfflineProgress(out BigDouble earned, out double secs))
                    ShowOfflineBanner(earned, secs);
            }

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
            string jcPart = info.RewardJc > 0 ? $" · +{info.RewardJc} JC" : "";
            ShowToast($"Contract încheiat · {info.TitleRO}{jcPart}", 3.8f);
        }

        private void HandleGoldenMeteorSpawned(Vector3 meteorPos)
        {
            ShowToast("Meteorit de aur · Urmează fasciculul auriu pentru jetoane.", 4.2f);
        }

        private void HandlePrestigeCompleted(BigDouble sharesGained, int totalPrestiges)
        {
            string multStr = EconomyManager.Instance != null
                ? EconomyManager.Instance.PrestigeGlobalMultiplierBig.Format(2, false)
                : "1.0";
            ShowToast($"Franciza {totalPrestiges}   ·   <color=#F0C982>+{sharesGained.Format()} AC</color>   ·   <color=#ABD9BD>x{multStr}</color>", 4.5f);
        }

        private void HandleCoreAscensionCompleted(BigDouble shardsGained, int totalAscensions)
        {
            string multStr = EconomyManager.Instance != null
                ? EconomyManager.Instance.CoreAscensionMultiplierBig.Format(2, false)
                : "1.0";
            ShowToast($"<color=#D3ADE1>Ascensiunea {totalAscensions}</color>   ·   +{shardsGained.Format()} FM   ·   <color=#ABD9BD>x{multStr}</color>", 5.0f);
        }

        private void Update()
        {
            HandleGlobalShortcuts();
            bool showHud = !WorkshopUI.MenuOpen;
            RefreshHudCursor(showHud);
            if (_overlay != null && _overlay.activeSelf != showHud)
                _overlay.SetActive(showHud);

            _telemetryRefreshTimer -= Time.unscaledDeltaTime;
            if (_telemetryRefreshTimer <= 0f)
            {
                _telemetryRefreshTimer = 0.2f;
                if (showHud) RefreshTelemetry();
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

            if (kb.f1Key.wasPressedThisFrame && !WorkshopUI.MenuOpen && _controlsHelp != null)
                _controlsHelp.SetActive(!_controlsHelp.activeSelf);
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

            _font = WorkshopUI.BodyFont;

            var root = new GameObject("Gameplay HUD", typeof(RectTransform));
            root.transform.SetParent(targetCanvas.transform, false);
            _overlay = root;
            if (InstanceHandler.TryGetInstance(out UpgradeShopView shopView) && shopView.transform.parent == targetCanvas.transform)
                root.transform.SetSiblingIndex(shopView.transform.GetSiblingIndex());
            else
                root.transform.SetSiblingIndex(Mathf.Max(0, targetCanvas.transform.childCount - 2));
            Stretch(root.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

            var topLeft = new Vector2(0f, 1f);
            var topCenter = new Vector2(0.5f, 1f);

            var backpack = CreatePanel(root.transform, "Rucsac", Vector2.zero, Vector2.zero, new Vector2(300f, 88f));
            backpack.AddComponent<BackpackHud>();

            var station = CreatePanel(root.transform, "Tocător", topLeft, new Vector2(22f, -20f), new Vector2(346f, 140f));
            _stationRect = station.GetComponent<RectTransform>();
            _siloHeaderText = CreateText(station.transform, "SiloHeader", "", 20f, TextAlignmentOptions.Left);
            PlaceLine(_siloHeaderText.rectTransform, -9f, 26f);
            _siloFillImage = CreateProgressBar(station.transform, "SiloBar", -39f, WorkshopUI.Mint);
            _siloBreakdownText = CreateText(station.transform, "SiloBreakdown", "", 16f, TextAlignmentOptions.Left);
            _siloBreakdownText.color = WorkshopUI.Muted;
            PlaceLine(_siloBreakdownText.rectTransform, -112f, 21f);
            _overclockHeaderText = CreateText(station.transform, "Shredder", "", 17f, TextAlignmentOptions.Left);
            PlaceLine(_overclockHeaderText.rectTransform, -50f, 24f);
            _heatFillImage = CreateProgressBar(station.transform, "HeatBar", -77f, WorkshopUI.Honey);
            _coilLink = MissionMapUI.CreateMaterialLink(station.transform, 4f, ResourceType.Copper);
            _coilLink.gameObject.SetActive(false);
            _ingotLink = MissionMapUI.CreateMaterialLink(station.transform, 4f, ResourceType.Gold);
            _ingotLink.gameObject.SetActive(false);
            _capacitorLink = MissionMapUI.CreateMaterialLink(station.transform, 4f, ResourceType.Crystal);
            _capacitorLink.gameObject.SetActive(false);
            _plateLink = MissionMapUI.CreateMaterialLink(station.transform, 4f, ResourceType.Meteorite);
            _plateLink.gameObject.SetActive(false);
            var contract = CreatePanel(root.transform, "Contract", topLeft, new Vector2(22f, -169f), new Vector2(346f, 72f));
            _contractRect = contract.GetComponent<RectTransform>();
            BuildFleetHud();

            var biome = BuildRegionReadout(root.transform);
            var wallet = BuildWallet(root.transform, hudView);
            BuildQuestTracker(root.transform);

            var tag = CreatePanel(root.transform, "Reper pe teren", Vector2.one * .5f, Vector2.zero, new Vector2(182f, 28f));
            _landmarkTag = (RectTransform)tag.transform;
            _landmarkTag.pivot = new Vector2(.5f, 0f);
            _landmarkName = CreateText(tag.transform, "Reper", "", 15f, TextAlignmentOptions.Center);
            _landmarkName.color = TacticalRadarUI.ObjectiveColor;
            Stretch(_landmarkName.rectTransform, 8f, 1f, -8f, -1f);
            var tip = new GameObject("Vârf reper", typeof(RectTransform), typeof(Image));
            var tipRect = (RectTransform)tip.transform;
            tipRect.SetParent(_landmarkTag, false);
            tipRect.anchorMin = tipRect.anchorMax = new Vector2(.5f, 0f);
            tipRect.sizeDelta = new Vector2(7f, 7f);
            tipRect.localRotation = Quaternion.Euler(0, 0, 45f);
            tip.GetComponent<Image>().color = TacticalRadarUI.ObjectiveColor;
            tip.GetComponent<Image>().raycastTarget = false;
            tag.SetActive(false);

            BuildCommandHelp(root.transform);

            _toastBanner = CreatePanel(root.transform, "Notificare", topCenter, new Vector2(0f, -124f), new Vector2(432f, 56f));
            _toastBannerText = CreateText(_toastBanner.transform, "ToastText", "", 18f, TextAlignmentOptions.Center);
            Stretch(_toastBannerText.rectTransform, 14f, 3f, -14f, -3f);
            _toastBanner.SetActive(false);
            _landmarkObstacles = new[] {
                (RectTransform)_missionCard.transform, (RectTransform)wallet.transform, (RectTransform)biome.transform,
                _stationRect, _contractRect, (RectTransform)_eventPill.transform, (RectTransform)_toastBanner.transform,
                (RectTransform)_controlsHelp.transform, (RectTransform)backpack.transform
            };
            RefreshTelemetry();
        }

        private void ShowOfflineBanner(BigDouble earned, double seconds)
        {
            int mins = Mathf.Max(1, Mathf.RoundToInt((float)(seconds / 60.0)));
            ShowToast($"În absență ({mins} min) · <color=#F0C982>+{earned.Format()} Cr</color>", 5.5f);
        }

        private void RefreshTelemetry()
        {
            var econ = EconomyManager.Instance;
            var player = PlayerSuck.LocalInstance;
            Vector3 playerPos = player ? player.transform.position : Vector3.zero;
            _fieldResource = player ? BiomeRingCatalog.GetAtPosition(playerPos).ResourceType : ResourceType.Wood;

            if (econ != null && _economyRateText != null)
            {
                string acTag = econ.CorporateShares > BigDouble.Zero
                    ? $"   ·   <color=#F0C982>{econ.CorporateShares.Format()} AC</color>"
                    : "";
                string fmTag = econ.CoreShards > BigDouble.Zero
                    ? $"   ·   <color=#D3ADE1>{econ.CoreShards.Format()} FM</color>"
                    : "";
                string tokens = econ.ResearchTokens > 0 ? $"   ·   {new BigDouble(econ.ResearchTokens).Format()} JC" : "";
                _economyRateText.text = econ.CreditsPerSecond > BigDouble.Zero || tokens.Length + acTag.Length + fmTag.Length > 0
                    ? $"<color=#ABD9BD>+{econ.CreditsPerSecond.Format()} Cr/s</color>{tokens}{acTag}{fmTag}" : "";

            }

            bool forest = _fieldResource == ResourceType.Wood;
            var forge = AlloyRefineryController.Instance;
            bool nearBaseForge = forest && player && forge && AlloyRefineryController.WithinForgeRange(playerPos, forge.BaseForgePosition);
            bool showCoil = ForestExpedition.Instance && ForestExpedition.Instance.CopperUnlocked &&
                (_fieldResource == ResourceType.Copper || nearBaseForge ||
                 (_currentMission.UsesCopperCoils && _currentMission.Ring == BiomeRingCatalog.GetByResource(_fieldResource).RingNumber));
            bool showIngot = _fieldResource == ResourceType.Gold && CopperExpedition.Instance && CopperExpedition.Instance.GoldUnlocked;
            bool showCapacitor = _fieldResource == ResourceType.Crystal && GoldExpedition.Instance && GoldExpedition.Instance.CrystalUnlocked;
            bool showPlate = _fieldResource == ResourceType.Meteorite && CoreExpedition.Instance && CoreExpedition.Instance.Open;
            if (_coilLink.gameObject.activeSelf != showCoil || _ingotLink.gameObject.activeSelf != showIngot ||
                _capacitorLink.gameObject.activeSelf != showCapacitor || _plateLink.gameObject.activeSelf != showPlate)
            {
                _coilLink.gameObject.SetActive(showCoil);
                _ingotLink.gameObject.SetActive(showIngot);
                _capacitorLink.gameObject.SetActive(showCapacitor);
                _plateLink.gameObject.SetActive(showPlate);
                float partWidth = showIngot ? 107f : showCapacitor ? 151f : showPlate ? 158f : 0f;
                ((RectTransform)_coilLink.transform).anchoredPosition = new Vector2(-10f - partWidth, -4f);
                var heading = _siloHeaderText.rectTransform;
                heading.offsetMax = new Vector2(-16f - partWidth - (showCoil ? 102f : 0f), heading.offsetMax.y);
                _siloHeaderText.enableAutoSizing = showCoil || partWidth > 0f;
                _siloHeaderText.fontSizeMin = 14;
                _siloHeaderText.fontSizeMax = 20;
            }
            if (econ && forest && _siloHeaderText && _siloFillImage)
            {
                float fill = Mathf.Clamp01(econ.SiloFillNormalized);
                _siloFillImage.rectTransform.anchorMax = new Vector2(fill, 1f);
                string siloLabel = econ.IsSiloFull ? "Siloz plin" : "Siloz";
                _siloHeaderText.text = $"{siloLabel}   {new BigDouble(econ.TotalSiloStored).Format()} / {new BigDouble(econ.MaxSiloCapacity).Format()}";
                _siloHeaderText.color = econ.IsSiloFull ? WorkshopUI.Honey : WorkshopUI.Cream;
                _siloFillImage.color = Color.Lerp(WorkshopUI.Mint, WorkshopUI.Honey, fill);

                if (_siloBreakdownText != null)
                {
                    double timber = econ.GetSiloAmount(ResourceType.Wood);
                    _siloBreakdownText.gameObject.SetActive(timber >= .5);
                    if (timber >= .5) _siloBreakdownText.text = $"Lemn în siloz   {MachineStatus.Quantity(timber)}";
                }
            }

            var shredder = MegaShredderController.Instance;
            if (forest && shredder && _overclockHeaderText && _heatFillImage)
            {
                _heatFillImage.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(shredder.HeatNormalized), 1f);
                string ocTag;
                if (shredder.IsOverheated)
                {
                    ocTag = "<color=#F0A18B>Răcire</color>";
                    _heatFillImage.color = new Color32(240, 161, 139, 255);
                }
                else if (shredder.IsOverclockActive)
                {
                    ocTag = "<color=#F0C982>Overclock ×2,5</color>";
                    _heatFillImage.color = WorkshopUI.Honey;
                }
                else
                {
                    ocTag = "[F] Overclock";
                    _heatFillImage.color = WorkshopUI.Mint;
                }

                _overclockHeaderText.text = $"{shredder.EffectiveRpm:0} rpm   ·   {shredder.UnitsPerSecond:0.#}/s   ·   {ocTag}";
            }

            if (_contractRect)
            {
                if (!forest && econ) RefreshIndustryStation(econ);
                _heatFillImage.transform.parent.gameObject.SetActive(forest);
                if (forest) _siloFillImage.transform.parent.gameObject.SetActive(true);
                bool hasMeter = _siloFillImage.transform.parent.gameObject.activeSelf;
                bool hasStock = _siloBreakdownText.gameObject.activeSelf;
                float stateY = hasMeter ? -50f : -35f;
                float detailY = forest ? -86f : stateY - 24f;
                float height = hasStock ? 30f - detailY : 42f - stateY;
                if (_overclockHeaderText.rectTransform.anchoredPosition.y != stateY)
                    PlaceLine(_overclockHeaderText.rectTransform, stateY, 24f);
                if (_stationRect.rect.height != height)
                {
                    _stationRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                    _contractRect.anchoredPosition = new Vector2(22f, -29f - height);
                }
                if (hasStock && _siloBreakdownText.rectTransform.anchoredPosition.y != detailY)
                    PlaceLine(_siloBreakdownText.rectTransform, detailY, 22f);
                RefreshFleetHud();
            }

            RefreshMission();

            if (player) RefreshBiomeTelemetry(playerPos);

            RefreshEventPill(playerPos, player);

            if (_marketTickerText != null && MarketManager.Instance != null)
            {
                var market = MarketManager.Instance;
                var boom = ResourceCatalog.Get(market.CurrentBoomResource);
                string hex = ColorUtility.ToHtmlStringRGB(Color.Lerp(boom.PrimaryColor, WorkshopUI.Cream, 0.35f));
                int secLeft = Mathf.CeilToInt(market.SecondsUntilNextCycle);
                _marketTickerText.text =
                    $"Piață   <color=#{hex}>{boom.ShortNameRO} ×{market.CurrentBoomMultiplier:0.##}</color>   ·   {secLeft} s";

                if (_controlsHelp.activeInHierarchy && econ != null)
                {
                    var sb = new System.Text.StringBuilder("Cotații   ");
                    for (int i = 0; i < ResourceCatalog.ResourceCount; i++)
                    {
                        var rType = (ResourceType)i;
                        if (!market.HasQuote(rType)) continue;
                        var rInfo = ResourceCatalog.Get(rType);
                        float m = econ.GetMarketMultiplier(rType);
                        if (i > 0) sb.Append("  ");
                        bool isBoom = rType == market.CurrentBoomResource;
                        string colHex = isBoom ? "ABD9BD" : (m >= 1.0f ? "E4DBCE" : "F0A18B");
                        sb.Append($"<color=#{colHex}>{rInfo.ShortNameRO} ×{m:0.##}</color>");
                    }
                    if (forest && DroneFleetManager.HasForestryDrone)
                        sb.Append($"\nTransport de lemn · {DroneFleetManager.ForestryDroneCount}/{PlayerUpgrades.DroneCount} drone");
                    _marketBoardText.text = sb.ToString();
                }
            }
        }

        private void RefreshIndustryStation(EconomyManager economy)
        {
            var status = ReadFieldStation(economy);
            _siloHeaderText.text = status.Name;
            _siloHeaderText.color = WorkshopUI.Cream;
            _overclockHeaderText.text = status.State;
            _siloBreakdownText.text = status.Detail;
            _siloBreakdownText.gameObject.SetActive(!string.IsNullOrEmpty(status.Detail));
            _siloFillImage.transform.parent.gameObject.SetActive(status.Progress >= 0);
            _siloFillImage.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(status.Progress), 1f);
            _siloFillImage.color = status.Accent;
        }

        private MachineStatus ReadFieldStation(EconomyManager economy)
        {
            var relays = FieldRelayManager.Instance;
            if (relays && relays.TryGetIndustryStatus(_fieldResource, out var industry)) return industry;
            var finale = CoreExpedition.Instance;
            switch (_fieldResource)
            {
                case ResourceType.Copper when EconomyManager.RoutesToCopperForge(ResourceType.Copper):
                    var forge = AlloyRefineryController.Instance;
                    bool working = forge && forge.IsForgingCoils;
                    string state = economy.CopperCoils == int.MaxValue ? "Stoc de bobine plin" :
                        working ? "Produce bobine" : "Așteaptă cupru brut";
                    return new MachineStatus("Forjă de cupru", "", state,
                        $"Cupru {MachineStatus.Quantity(economy.CopperOre)}   ·   Bobine {MachineStatus.Quantity(economy.CopperCoils)}",
                        WorkshopUI.Honey, working ? forge.SmeltProgressNormalized : -1f);
                case ResourceType.Meteorite when finale && finale.Open && PlayerUpgrades.PiercingTier < 6:
                    return new MachineStatus("Transport de meteorit", "", finale.DrillMaterialsReady ? "Comandă livrată" : "Comandă pentru perforarea T6",
                        finale.MeteoriteProgress, WorkshopUI.Honey, (float)(finale.CaptureState().meteoriteDelivered / CoreExpedition.MeteoriteDeliveryGoal));
                case ResourceType.CoreMatter when finale && finale.Open:
                    return finale.ReadReactor();
                default:
                    string resource = ResourceCatalog.Get(_fieldResource).ShortNameRO;
                    var player = PlayerSuck.LocalInstance;
                    return new MachineStatus(_fieldResource == ResourceType.Meteorite ? "Transport de meteorit" : $"Extracție · {resource}", "",
                        $"{resource} în rucsac   {MachineStatus.Quantity(player ? player.GetCarriedUnits(_fieldResource) : 0)}",
                        $"În siloz   {MachineStatus.Quantity(economy.GetSiloAmount(_fieldResource))}", WorkshopUI.Muted);
            }
        }

        private void RefreshMission()
        {
            if (!_missionCard) return;
            bool available = ExpeditionJournal.TryGetFieldObjective(out _currentMission);
            if (_missionCard.activeSelf != available) _missionCard.SetActive(available);
            if (!available) return;

            RefreshQuestTracker();
        }

        private void LateUpdate()
        {
            if (!_landmarkTag || !_overlay.activeSelf) return;
            if (!_worldCamera) _worldCamera = Camera.main;
            var viewport = _currentMission.HasTarget && _worldCamera
                ? _worldCamera.WorldToViewportPoint(_currentMission.Position + Vector3.up * 2.45f)
                : Vector3.back;
            bool visible = viewport.z > 0f && viewport.x > .10f && viewport.x < .90f &&
                viewport.y > .14f && viewport.y < .82f;
            if (visible)
            {
                _landmarkTag.anchorMin = _landmarkTag.anchorMax = (Vector2)viewport;
                var label = _landmarkTag.rect;
                label.position += (Vector2)_landmarkTag.localPosition;
                label.yMin -= 5f; // Include the pointer below the text.
                foreach (var panel in _landmarkObstacles)
                {
                    if (!panel.gameObject.activeSelf) continue;
                    var panelBounds = panel.rect;
                    panelBounds.position += (Vector2)panel.localPosition;
                    if (!label.Overlaps(panelBounds)) continue;
                    visible = false;
                    break;
                }
            }
            if (_landmarkTag.gameObject.activeSelf != visible) _landmarkTag.gameObject.SetActive(visible);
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
                string location = hasPlayer ? $" · {BiomeRingCatalog.FormatDistanceRO(distMeters)} {dir}" : "";
                text = $"<color=#F0C982>Meteorit de aur{location} · {secs} s</color>";
            }

            if (combo >= 2)
            {
                if (text.Length > 0) text += "   |   ";
                text += $"<color=#ABD9BD>Combo ×{events.ComboYieldMultiplier:0.#}</color>";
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
            string hex = ColorUtility.ToHtmlStringRGB(Color.Lerp(ring.FrontierGlowColor, WorkshopUI.Cream, 0.25f));

            _biomeHeaderText.text = ring.BiomeNameRO;

            int tier = PlayerUpgrades.PiercingTier;
            _playerLevelText.text = $"<color=#{hex}>Inel {ring.RingNumber}</color>   ·   Perforare T{tier}   ·   Deschise {ExpeditionJournal.UnlockedRing}/{BiomeRingCatalog.RingCount}";
            string dir = BiomeRingCatalog.GetCardinalDirectionRO(playerPos, center);
            string distStr = BiomeRingCatalog.FormatDistanceRO(dist);
            double depthYield = BiomeRingCatalog.GetDepthYieldMultiplier(ring, dist);
            string depthTag = depthYield >= 1.15 ? $" · <color=#ABD9BD>Recoltă ×{depthYield:0.#}</color>" : "";
            string tierStatus = tier < ring.RequiredPiercingTier
                ? $" · <color=#F0A18B>Necesită T{ring.RequiredPiercingTier}</color>"
                : "";

            var res = ResourceCatalog.Get(ring.ResourceType);
            string resourceUse = ring.ResourceType switch
            {
                ResourceType.Copper when EconomyManager.RoutesToCopperForge(ResourceType.Copper) => $"{AlloyRefineryController.CopperPerCoil} cupru / bobină",
                ResourceType.Gold when EconomyManager.RoutesToGoldMint(ResourceType.Gold) => $"[V] Detector și sită · {EconomyManager.GoldPerIngot} aur / lingou",
                ResourceType.Crystal when EconomyManager.RoutesToCapacitorPress(ResourceType.Crystal) => $"[V] Fațete · {EconomyManager.CrystalPerCapacitor} cristale / condensator",
                ResourceType.Meteorite when CoreExpedition.Instance && CoreExpedition.Instance.Open => "[V] Prinde sau lasă blocul în crater",
                ResourceType.CoreMatter when CoreExpedition.Instance && CoreExpedition.Instance.AcceptsMatter => "Materie pentru reactor",
                _ => $"{res.ShortNameRO} ({new BigDouble(res.BaseValueCr).Format()} Cr)"
            };
            string baseLocation = dist < 2f ? "La bază" : $"Bază {distStr} {dir}";
            _biomeSubText.text = $"{baseLocation} · {resourceUse}{depthTag}{tierStatus}";

        }

        private void ShowToast(string message, float duration)
        {
            if (_toastBanner == null || _toastBannerText == null) return;
            _toastBannerText.text = message;
            _toastBanner.SetActive(true);
            _toastBannerTimer = duration;
        }

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = panel.GetComponent<Image>();
            image.color = WorkshopUI.Panel;
            image.raycastTarget = false;
            WorkshopUI.Round(image);
            return panel;
        }

        private static void PlaceLine(RectTransform rt, float yOffset, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, yOffset);
            rt.sizeDelta = new Vector2(-32f, height);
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
            bgRt.sizeDelta = new Vector2(-32f, 5f);

            var bgImg = bg.GetComponent<Image>();
            bgImg.color = WorkshopUI.Raised;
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
            tmp.fontStyle = FontStyles.Normal;
            tmp.alignment = align;
            tmp.color = WorkshopUI.Cream;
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
