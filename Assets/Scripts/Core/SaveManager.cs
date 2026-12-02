using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProgressiveSample
{
    [Serializable]
    public struct SavedNodeLevel
    {
        public int id;
        public int level;
    }

    [Serializable]
    public struct SavedVector3
    {
        public float x;
        public float y;
        public float z;
    }

    [Serializable]
    public sealed class SavedBackpack
    {
        // The indices keep exact slot order while recurring stacks share one description on disk.
        public PlayerSuck.CapturedStack[] stacks;
        public int[] order;
    }

    [Serializable]
    public struct SavedQuarryDelivery
    {
        public Vector3 position;
        public double units;
    }

    [Serializable]
    public class GameSaveData
    {
        public int version = 10;
        public long lastSaveUnixSeconds;
        public BigDouble credits;
        public BigDouble totalCreditsRun;
        public BigDouble totalCreditsAllTime;
        public long researchTokens;
        public BigDouble corporateShares;
        public BigDouble coreShards;
        public BigDouble totalItemsShredded;
        public double[] siloAmounts = new double[ResourceCatalog.ResourceCount];
        public SavedBackpack backpack;
        public double[] incomingDepotUnits;
        public List<SavedQuarryDelivery> incomingQuarryDeliveries = new();
        public List<SavedNodeLevel> upgradeLevels = new();
        public List<SavedNodeLevel> researchLevels = new();
        public List<SavedVector3> fieldRelays = new();
        public RelayConstructionState relayConstruction;
        public int prestigeCount;
        public int coreAscensionCount;
        public long totalAlloysCrafted;
        public int completedContracts;
        public long nodesHarvested;
        public long meteorsSmashed;
        public ForestExpeditionState forestExpedition;
        public CopperExpeditionState copperExpedition;
        public GoldExpeditionState goldExpedition;
        public GoldIndustryState goldIndustry;
        public CrystalExpeditionState crystalExpedition;
        public CrystalIndustryState crystalIndustry;
        public CoreExpeditionState coreExpedition;
        public double copperOre;
        public int copperCoils;
        public int copperForgeTier;
        public bool hasCopperWedge;
        public bool quarryRelayBuilt;
        public SavedVector3 quarryRelayPosition;
        public SavedVector3 goldRelayPosition;
        public SavedVector3 crystalRelayPosition;
    }

    /// <summary>
    /// Atomic JSON auto-save & offline silo-processing calculator for Solo mode.
    /// </summary>
    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        private const string SaveFileName = "tocatorul_planetar_solo_save.json";
        private const float AutoSaveInterval = 25f;
        private const double MaxOfflineSeconds = 12.0 * 3600.0;

        private float _autoSaveTimer = AutoSaveInterval;
        private bool _loaded;
        private bool _restoring;
        private SavedBackpack _deferredBackpack;
        private double[] _deferredDeliveries;
        private readonly List<SavedQuarryDelivery> _deferredQuarryDeliveries = new();
        private PlayerUpgrades _boundUpgrades;
        private readonly List<SavedNodeLevel> _lastKnownUpgradeLevels = new();
        private readonly List<SavedNodeLevel> _lastKnownResearchLevels = new();
        private BigDouble _pendingOfflineCredits = BigDouble.Zero;
        private double _pendingOfflineSeconds;

        public string SaveFilePath
        {
            get
            {
#if UNITY_EDITOR
                string playtestPath = UnityEditor.SessionState.GetString("ForestPlaytest.SavePath", "");
                if (!string.IsNullOrEmpty(playtestPath)) return playtestPath;
#endif
                return Path.Combine(Application.persistentDataPath, SaveFileName);
            }
        }
        public event Action<BigDouble, double> OnOfflineProgressGranted; // (creditsEarned, elapsedSeconds)

        public bool TryConsumePendingOfflineProgress(out BigDouble creditsEarned, out double elapsedSeconds)
        {
            if (_pendingOfflineCredits > BigDouble.Zero)
            {
                creditsEarned = _pendingOfflineCredits;
                elapsedSeconds = _pendingOfflineSeconds;
                _pendingOfflineCredits = BigDouble.Zero;
                _pendingOfflineSeconds = 0.0;
                return true;
            }

            creditsEarned = BigDouble.Zero;
            elapsedSeconds = 0.0;
            return false;
        }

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

        private void Update()
        {
            if (!_loaded) return;
            SettleDeferredDeliveries();

            _autoSaveTimer -= Time.unscaledDeltaTime;
            if (_autoSaveTimer <= 0f)
            {
                _autoSaveTimer = AutoSaveInterval;
                SaveGame();
            }

            // Developer quick-save shortcut: F5
            var kb = Keyboard.current;
            if (kb != null && kb.f5Key.wasPressedThisFrame)
            {
                SaveGame();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && _loaded)
                SaveGame();
        }

        private void OnApplicationQuit()
        {
            if (_loaded)
                SaveGame();
        }

        private void OnDestroy()
        {
            UnbindUpgrades();
            if (Instance == this)
                Instance = null;
        }

        private void BindUpgrades(PlayerUpgrades upgrades)
        {
            if (upgrades == null || _boundUpgrades == upgrades)
                return;

            UnbindUpgrades();
            _boundUpgrades = upgrades;
            _boundUpgrades.onUpgradesChanged += CacheUpgradeLevels;
            CacheUpgradeLevels();
        }

        private void UnbindUpgrades()
        {
            if (_boundUpgrades != null)
            {
                _boundUpgrades.onUpgradesChanged -= CacheUpgradeLevels;
                _boundUpgrades = null;
            }
        }

        private void CacheUpgradeLevels()
        {
            if (_boundUpgrades != null)
                _boundUpgrades.CollectSavedLevels(_lastKnownUpgradeLevels);
        }

        internal void RememberBackpack(PlayerSuck player)
        {
            if (_loaded) _deferredBackpack = player.CaptureBackpack();
        }

        internal void RestoreDeferredBackpack(PlayerSuck player)
        {
            if (_deferredBackpack == null || !player) return;
            var cargo = _deferredBackpack;
            _deferredBackpack = null;
            player.RestoreBackpack(cargo);
        }

        internal void RememberDepot(Base depot)
        {
            if (!_loaded) return;
            _deferredDeliveries ??= new double[ResourceCatalog.ResourceCount];
            depot.CollectIncomingUnits(_deferredDeliveries, _deferredQuarryDeliveries);
        }

        private void SettleDeferredDeliveries()
        {
            var economy = EconomyManager.Instance;
            if (_deferredDeliveries == null || !economy) return;
            var amounts = _deferredDeliveries;
            for (int i = 0; i < Math.Min(ResourceCatalog.ResourceCount, amounts.Length); i++)
            {
                double delivered = amounts[i];
                amounts[i] = 0;
                if (double.IsFinite(delivered) && delivered > 0)
                    economy.DepositToSilo((ResourceType)i, delivered, allowSingleStackOverflow: true);
            }
            _deferredDeliveries = null;
            while (_deferredQuarryDeliveries.Count > 0)
            {
                var delivery = _deferredQuarryDeliveries[0];
                _deferredQuarryDeliveries.RemoveAt(0);
                CopperExpedition.Instance?.ReceiveQuarryShipment(delivery.position, delivery.units);
            }
        }

        internal void ClearDeferredCargo()
        {
            _deferredBackpack = null;
            _deferredDeliveries = null;
            _deferredQuarryDeliveries.Clear();
        }

        public void LoadIfAvailable(PlayerUpgrades upgrades)
        {
            if (upgrades != null)
                BindUpgrades(upgrades);

            if (_loaded) return;
            _loaded = true;
            _restoring = true;

            try
            {
                if (!File.Exists(SaveFilePath))
                    return;

                string json = File.ReadAllText(SaveFilePath);
                if (string.IsNullOrWhiteSpace(json))
                    return;

                var data = JsonUtility.FromJson<GameSaveData>(json);
                if (data == null)
                    return;

                var depot = FindAnyObjectByType<Base>();
                if (depot) depot.ClearFlyingLootForReset();
                _deferredDeliveries = data.incomingDepotUnits;
                _deferredQuarryDeliveries.Clear();
                if (data.incomingQuarryDeliveries != null)
                    _deferredQuarryDeliveries.AddRange(data.incomingQuarryDeliveries);
                _deferredBackpack = data.backpack ?? new SavedBackpack();
                RestoreDeferredBackpack(PlayerSuck.LocalInstance);

                if (data.upgradeLevels != null)
                {
                    _lastKnownUpgradeLevels.Clear();
                    _lastKnownUpgradeLevels.AddRange(data.upgradeLevels);
                }

                if (data.researchLevels != null)
                {
                    _lastKnownResearchLevels.Clear();
                    _lastKnownResearchLevels.AddRange(data.researchLevels);
                    if (ResearchManager.Instance != null)
                        ResearchManager.Instance.ApplySavedLevels(data.researchLevels);
                }

                if (PrestigeManager.Instance != null)
                    PrestigeManager.Instance.LoadState(data.prestigeCount, data.coreAscensionCount);

                if (AlloyRefineryController.Instance != null)
                    AlloyRefineryController.Instance.LoadStats(data.totalAlloysCrafted);

                if (ContractManager.Instance != null)
                    ContractManager.Instance.LoadState(data.completedContracts, data.nodesHarvested, data.meteorsSmashed);

                if (upgrades != null && data.upgradeLevels != null)
                {
                    upgrades.ApplySavedLevels(data.upgradeLevels);
                    CacheUpgradeLevels();
                }

                var expedition = ForestExpedition.Instance;
                if (expedition != null)
                {
                    var state = data.forestExpedition;
                    if (state == null || data.version < 4)
                    {
                        state = new ForestExpeditionState
                        {
                            legacyWorkshop = data.version < 4 &&
                                (data.totalCreditsAllTime > BigDouble.Zero || data.upgradeLevels?.Count > 0 ||
                                 data.prestigeCount > 0 || data.coreAscensionCount > 0)
                        };
                        if (data.prestigeCount > 0 || data.coreAscensionCount > 0 ||
                            data.upgradeLevels?.Exists(n => n.id == (int)UpgradeType.PiercingTier && n.level > 0) == true)
                            state.stage = ForestStage.Copper;
                        else if (data.upgradeLevels?.Exists(n => n.id == (int)UpgradeType.DroneCount && n.level > 0) == true)
                            state.stage = ForestStage.Repaired;
                    }
                    expedition.RestoreState(state);
                    if (expedition.CopperUnlocked && upgrades != null)
                        upgrades.UnlockCopper();
                }

                var quarry = CopperExpedition.Instance;
                if (quarry != null)
                {
                    var state = data.copperExpedition;
                    if (data.version < 6 && data.upgradeLevels?.Exists(n =>
                        n.id == (int)UpgradeType.PiercingTier && n.level >= 2) == true)
                    {
                        // Preserve gold and later biomes that were reachable on earlier versions.
                        state ??= new CopperExpeditionState();
                        state.goldUnlocked = true;
                    }
                    quarry.RestoreState(state);
                    if (quarry.GoldUnlocked && upgrades != null)
                        upgrades.UnlockGold();
                }

                var gold = GoldExpedition.Instance;
                bool alreadyReachedCrystal = data.version < 6 && data.upgradeLevels?.Exists(n =>
                    n.id == (int)UpgradeType.PiercingTier && n.level >= 3) == true;
                if (gold != null)
                {
                    // JsonUtility can materialize a missing inline class as a default-valued instance.
                    var state = data.version < 6
                        ? new GoldExpeditionState { crystalUnlocked = alreadyReachedCrystal }
                        : data.goldExpedition;
                    gold.RestoreState(state);
                    if (gold.CrystalUnlocked && upgrades != null) upgrades.UnlockCrystal();
                }

                var crystal = CrystalExpedition.Instance;
                bool alreadyReachedMeteorite = data.version < 7 && data.upgradeLevels?.Exists(n =>
                    n.id == (int)UpgradeType.PiercingTier && n.level >= 4) == true;
                if (crystal != null)
                {
                    var state = data.version < 7
                        ? new CrystalExpeditionState { meteoriteUnlocked = alreadyReachedMeteorite }
                        : data.crystalExpedition;
                    crystal.RestoreState(state);
                    if (crystal.MeteoriteUnlocked && upgrades != null) upgrades.UnlockMeteorite();
                }

                CoreExpedition.Instance?.RestoreState(data.coreExpedition);

                if (FieldRelayManager.Instance != null)
                {
                    FieldRelayManager.Instance.ClearConstruction();
                    FieldRelayManager.Instance.LoadSavedPositions(data.fieldRelays);
                    var p = data.quarryRelayPosition;
                    FieldRelayManager.Instance.RestoreQuarryRelay(data.quarryRelayBuilt, new Vector3(p.x, p.y, p.z));
                }

                if (EconomyManager.Instance != null)
                {
                    EconomyManager.Instance.LoadState(
                        data.credits,
                        data.totalCreditsRun,
                        data.totalCreditsAllTime,
                        data.researchTokens,
                        data.corporateShares,
                        data.coreShards,
                        data.totalItemsShredded,
                        data.siloAmounts);
                    EconomyManager.Instance.RestoreCopper(data.copperOre, data.copperCoils, data.copperForgeTier, data.hasCopperWedge);
                    EconomyManager.Instance.RestoreGoldIndustry(data.version < 6 ? null : data.goldIndustry);
                    EconomyManager.Instance.RestoreCrystalIndustry(data.version < 7 ? null : data.crystalIndustry);
                    CoreExpedition.Instance?.MoveLegacyMatter(EconomyManager.Instance, data.version < 10);
                    SettleDeferredDeliveries();
                    double offlineSeconds = ProcessOfflineProgress(data.lastSaveUnixSeconds);
                    if (data.version >= 7) EconomyManager.Instance.AdvanceCrystalIndustry(offlineSeconds);
                    if (CoreExpedition.Instance && CoreExpedition.Instance.Open)
                        CoreExpedition.Instance.Salvage.Advance(offlineSeconds);
                    // Grandfather completed chapters only after simulating the equipment held on the old version.
                    if (data.version < 6 && expedition != null && expedition.CopperUnlocked && !expedition.LoggingCampBuilt)
                    {
                        var clearedForest = expedition.CaptureState();
                        clearedForest.loggingCampBuilt = true;
                        clearedForest.loggingLoads = ForestExpedition.LoggingLoadsRequired;
                        expedition.RestoreState(clearedForest);
                    }
                    if (alreadyReachedCrystal)
                        EconomyManager.Instance.RestoreGoldIndustry(new GoldIndustryState { extractorBuilt = true });
                    if (alreadyReachedMeteorite)
                        EconomyManager.Instance.RestoreCrystalIndustry(new CrystalIndustryState { goldDrillBuilt = true });
                    var relays = FieldRelayManager.Instance;
                    if (EconomyManager.Instance.CopperExtractorBuilt && relays != null && !relays.QuarryRelayBuilt && quarry != null)
                        relays.RestoreQuarryRelay(true, quarry.MonolithPosition - Vector3.forward * 50f);
                    var p = data.goldRelayPosition;
                    relays?.RestoreGoldRelay(new Vector3(p.x, p.y, p.z));
                    var c = data.crystalRelayPosition;
                    relays?.RestoreCrystalRelay(new Vector3(c.x, c.y, c.z));
                    relays?.RestoreConstruction(data.relayConstruction);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Nu s-a putut încărca salvarea: {ex.Message}");
            }
            finally { _restoring = false; }
        }

        private double ProcessOfflineProgress(long lastSaveUnixSeconds)
        {
            if (lastSaveUnixSeconds <= 0 || EconomyManager.Instance == null)
                return 0;

            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            double elapsed = Math.Clamp(now - lastSaveUnixSeconds, 0.0, MaxOfflineSeconds);
            if (elapsed < 10.0)
            {
                EconomyManager.Instance.AdvanceGoldIndustry(elapsed);
                return elapsed;
            }

            // Share a single processing and storage budget across all silo-bound drone cargo.
            double ratePerSec = (PlayerUpgrades.ShredderRpm / 60.0) * Mathf.Max(1f, PlayerUpgrades.ShredderBlades);
            double maxProcessable = ratePerSec * elapsed;

            var econ = EconomyManager.Instance;
            double[] rates = DroneFleetManager.EstimatePassiveRates();
            double siloRate = 0.0;
            for (int i = 0; i < rates.Length; i++)
            {
                if (!EconomyManager.BypassesSilo((ResourceType)i)) siloRate += rates[i];
            }

            double available = Math.Max(0.0, maxProcessable + econ.MaxSiloCapacity - econ.TotalSiloStored);
            double siloSeconds = siloRate > 0.0 ? Math.Min(elapsed, available / siloRate) : 0.0;
            double loggingWood = ForestLoggingCamp.AdvanceOffline(elapsed, siloSeconds);
            for (int i = 0; i < rates.Length; i++)
            {
                var resource = (ResourceType)i;
                double seconds = EconomyManager.BypassesSilo(resource) ? elapsed : siloSeconds;
                double units = resource == ResourceType.Wood
                    ? Math.Max(0.0, rates[i] - ForestLoggingCamp.WorkforceWoodRate) * seconds + loggingWood
                    : rates[i] * seconds;
                if (units <= 0.0) continue;
                double accepted = econ.DepositToSilo(resource, units, allowSingleStackOverflow: true);
                if (resource == ResourceType.Wood && loggingWood > 0.0 && accepted > 0.0)
                    ForestLoggingCamp.NotifyOfflineDelivery(Math.Min(loggingWood, accepted));
            }
            AlloyRefineryController.Instance?.ProcessOfflineCopper(elapsed);
            econ.AdvanceGoldIndustry(elapsed);

            econ.ConsumeAndShredOffline(
                maxProcessable,
                PlayerUpgrades.ShredValueMultiplier,
                PlayerUpgrades.ShredCritChance,
                ResearchManager.CritDamageMultiplier,
                out BigDouble earnedFromSilo);

            if (earnedFromSilo > BigDouble.Zero)
            {
                if (OnOfflineProgressGranted != null)
                {
                    OnOfflineProgressGranted.Invoke(earnedFromSilo, elapsed);
                }
                else
                {
                    _pendingOfflineCredits += earnedFromSilo;
                    _pendingOfflineSeconds = elapsed;
                }
            }
            return elapsed;
        }

        public void SaveGame()
        {
            if (!_loaded || _restoring || EconomyManager.Instance == null || ForestExpedition.Instance == null ||
                CopperExpedition.Instance == null || GoldExpedition.Instance == null || CrystalExpedition.Instance == null ||
                FieldRelayManager.Instance == null)
                return;

            try
            {
                var econ = EconomyManager.Instance;
                var data = new GameSaveData
                {
                    forestExpedition = ForestExpedition.Instance.CaptureState(),
                    copperExpedition = CopperExpedition.Instance.CaptureState(),
                    goldExpedition = GoldExpedition.Instance.CaptureState(),
                    goldIndustry = econ.CaptureGoldIndustry(),
                    crystalExpedition = CrystalExpedition.Instance.CaptureState(),
                    coreExpedition = CoreExpedition.Instance?.CaptureState(),
                    crystalIndustry = econ.CaptureCrystalIndustry(),
                    copperOre = econ.CopperOre,
                    copperCoils = econ.CopperCoils,
                    copperForgeTier = econ.CopperForgeTier,
                    hasCopperWedge = econ.HasCopperWedge,
                    lastSaveUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    credits = econ.Credits,
                    totalCreditsRun = econ.TotalCreditsRun,
                    totalCreditsAllTime = econ.TotalCreditsAllTime,
                    researchTokens = econ.ResearchTokens,
                    corporateShares = econ.CorporateShares,
                    coreShards = econ.CoreShards,
                    totalItemsShredded = econ.TotalItemsShredded,
                    siloAmounts = new double[ResourceCatalog.ResourceCount],
                    backpack = PlayerSuck.LocalInstance ? PlayerSuck.LocalInstance.CaptureBackpack() : _deferredBackpack,
                    incomingDepotUnits = new double[ResourceCatalog.ResourceCount],
                    prestigeCount = PrestigeManager.Instance != null ? PrestigeManager.Instance.PrestigeCount : 0,
                    coreAscensionCount = PrestigeManager.Instance != null ? PrestigeManager.Instance.CoreAscensionCount : 0,
                    totalAlloysCrafted = AlloyRefineryController.Instance != null ? AlloyRefineryController.Instance.TotalAlloysCrafted : 0,
                    completedContracts = ContractManager.Instance != null ? ContractManager.Instance.CompletedCount : 0,
                    nodesHarvested = ContractManager.Instance != null ? ContractManager.Instance.NodesHarvested : 0,
                    meteorsSmashed = ContractManager.Instance != null ? ContractManager.Instance.MeteorsSmashed : 0
                };

                var relays = FieldRelayManager.Instance;
                relays.CollectSavedPositions(data.fieldRelays);
                data.relayConstruction = relays.CaptureConstruction();
                data.quarryRelayBuilt = relays.QuarryRelayBuilt;
                Vector3 quarryPosition = relays.QuarryRelayPosition;
                data.quarryRelayPosition = new SavedVector3 { x = quarryPosition.x, y = quarryPosition.y, z = quarryPosition.z };
                Vector3 goldPosition = relays.GoldRelayPosition;
                data.goldRelayPosition = new SavedVector3 { x = goldPosition.x, y = goldPosition.y, z = goldPosition.z };
                Vector3 crystalPosition = relays.CrystalRelayPosition;
                data.crystalRelayPosition = new SavedVector3 { x = crystalPosition.x, y = crystalPosition.y, z = crystalPosition.z };

                for (int i = 0; i < ResourceCatalog.ResourceCount; i++)
                    data.siloAmounts[i] = econ.GetSiloAmount((ResourceType)i);
                if (_deferredDeliveries != null)
                    Array.Copy(_deferredDeliveries, data.incomingDepotUnits, Math.Min(_deferredDeliveries.Length, ResourceCatalog.ResourceCount));
                var depot = FindAnyObjectByType<Base>();
                data.incomingQuarryDeliveries.AddRange(_deferredQuarryDeliveries);
                if (depot) depot.CollectIncomingUnits(data.incomingDepotUnits, data.incomingQuarryDeliveries);

                if (ResearchManager.Instance != null)
                {
                    ResearchManager.Instance.CollectSavedLevels(data.researchLevels);
                    _lastKnownResearchLevels.Clear();
                    _lastKnownResearchLevels.AddRange(data.researchLevels);
                }
                else if (_lastKnownResearchLevels.Count > 0)
                {
                    data.researchLevels.AddRange(_lastKnownResearchLevels);
                }

                PlayerUpgrades upgrades = _boundUpgrades;
                if (upgrades == null && !PurrNet.InstanceHandler.TryGetInstance(out upgrades))
                    upgrades = FindFirstObjectByType<PlayerUpgrades>();

                if (upgrades != null)
                {
                    upgrades.CollectSavedLevels(data.upgradeLevels);
                    _lastKnownUpgradeLevels.Clear();
                    _lastKnownUpgradeLevels.AddRange(data.upgradeLevels);
                }
                else if (_lastKnownUpgradeLevels.Count > 0)
                {
                    // Preserve cached levels if PlayerUpgrades was already destroyed during OnApplicationQuit
                    data.upgradeLevels.AddRange(_lastKnownUpgradeLevels);
                }

                WriteSaveFile(SaveFilePath, JsonUtility.ToJson(data, (data.backpack?.order?.Length ?? 0) < 1000));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Eroare la salvare: {ex.Message}");
            }
        }

        private static void WriteSaveFile(string path, string json)
        {
            string tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tempPath, json);
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        if (File.Exists(path))
                            File.Replace(tempPath, path, null);
                        else
                            File.Move(tempPath, path);
                        break;
                    }
                    catch (IOException) when (attempt < 3 && File.Exists(tempPath))
                    {
                        // Antivirus or indexing can briefly hold the destination on Windows.
                        System.Threading.Thread.Sleep(10 * (attempt + 1));
                    }
                }
            }
            finally
            {
                File.Delete(tempPath);
            }
        }

        public void ResetSaveData(PlayerUpgrades upgrades)
        {
            try
            {
                if (File.Exists(SaveFilePath))
                    File.Delete(SaveFilePath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Eroare la ștergerea salvării: {ex.Message}");
            }

            _lastKnownUpgradeLevels.Clear();
            _lastKnownResearchLevels.Clear();
            ClearDeferredCargo();
            _pendingOfflineCredits = BigDouble.Zero;
            _pendingOfflineSeconds = 0.0;

            ForestExpedition.Instance?.ResetProgress();
            CopperExpedition.Instance?.ResetProgress();
            GoldExpedition.Instance?.ResetProgress();
            CrystalExpedition.Instance?.ResetProgress();
            CoreExpedition.Instance?.RestoreState(null);
            if (upgrades != null)
                upgrades.ResetAllLevels();

            if (ResearchManager.Instance != null)
                ResearchManager.Instance.ResetAllResearch();

            if (PrestigeManager.Instance != null)
                PrestigeManager.Instance.ResetState();

            if (AlloyRefineryController.Instance != null)
                AlloyRefineryController.Instance.ResetStats();

            if (ContractManager.Instance != null)
                ContractManager.Instance.ResetState();

            if (WorldEventManager.Instance != null)
                WorldEventManager.Instance.ResetForPrestige();

            if (PlayerSuck.LocalInstance != null)
                PlayerSuck.LocalInstance.ClearCapturedItems();

            var baseObj = FindFirstObjectByType<Base>();
            if (baseObj != null)
                baseObj.ClearFlyingLootForReset();

            if (PurrNet.InstanceHandler.TryGetInstance(out UpgradeShopView shop))
                shop.HideWinPanel();

            if (MegaShredderController.Instance != null)
                MegaShredderController.Instance.ResetRuntimeState();

            if (DroneFleetManager.Instance != null)
                DroneFleetManager.Instance.ResetFleet();

            if (FieldRelayManager.Instance != null)
            {
                FieldRelayManager.Instance.ClearConstruction();
                FieldRelayManager.Instance.ResetAllRelays();
                FieldRelayManager.Instance.RestoreQuarryRelay(false, Vector3.zero);
            }

            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.LoadState(
                    BigDouble.Zero,
                    BigDouble.Zero,
                    BigDouble.Zero,
                    0,
                    BigDouble.Zero,
                    BigDouble.Zero,
                    BigDouble.Zero,
                    null);
                EconomyManager.Instance.RestoreCopper(0, 0);
                EconomyManager.Instance.RestoreGoldIndustry(null);
                EconomyManager.Instance.RestoreCrystalIndustry(null);
                FieldRelayManager.Instance?.RestoreGoldRelay(Vector3.zero);
                FieldRelayManager.Instance?.RestoreCrystalRelay(Vector3.zero);
            }
        }
    }
}
