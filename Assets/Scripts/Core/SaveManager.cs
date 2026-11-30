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
    public class GameSaveData
    {
        public int version = 3;
        public long lastSaveUnixSeconds;
        public BigDouble credits;
        public BigDouble totalCreditsRun;
        public BigDouble totalCreditsAllTime;
        public long researchTokens;
        public BigDouble corporateShares;
        public BigDouble coreShards;
        public BigDouble totalItemsShredded;
        public double[] siloAmounts = new double[ResourceCatalog.ResourceCount];
        public List<SavedNodeLevel> upgradeLevels = new();
        public List<SavedNodeLevel> researchLevels = new();
        public List<SavedVector3> fieldRelays = new();
        public int prestigeCount;
        public int coreAscensionCount;
        public long totalAlloysCrafted;
        public int completedContracts;
        public long nodesHarvested;
        public long meteorsSmashed;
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
        private PlayerUpgrades _boundUpgrades;
        private readonly List<SavedNodeLevel> _lastKnownUpgradeLevels = new();
        private readonly List<SavedNodeLevel> _lastKnownResearchLevels = new();
        private BigDouble _pendingOfflineCredits = BigDouble.Zero;
        private double _pendingOfflineSeconds;

        public string SaveFilePath => Path.Combine(Application.persistentDataPath, SaveFileName);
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

        public void LoadIfAvailable(PlayerUpgrades upgrades)
        {
            if (upgrades != null)
                BindUpgrades(upgrades);

            if (_loaded) return;
            _loaded = true;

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

                if (FieldRelayManager.Instance != null && data.fieldRelays != null)
                    FieldRelayManager.Instance.LoadSavedPositions(data.fieldRelays);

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

                    ProcessOfflineProgress(data.lastSaveUnixSeconds);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Nu s-a putut încărca salvarea: {ex.Message}");
            }
        }

        private void ProcessOfflineProgress(long lastSaveUnixSeconds)
        {
            if (lastSaveUnixSeconds <= 0 || EconomyManager.Instance == null)
                return;

            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            double elapsed = Math.Clamp(now - lastSaveUnixSeconds, 0.0, MaxOfflineSeconds);
            if (elapsed < 10.0)
                return;

            // 1. Drain any resources left in the Silo + passive Autonomous Drone deliveries while away
            double ratePerSec = (PlayerUpgrades.ShredderRpm / 60.0) * Mathf.Max(1f, PlayerUpgrades.ShredderBlades);
            double maxProcessable = ratePerSec * elapsed;

            double droneUnitsPerSec = DroneFleetManager.EstimatePassiveUnitsPerSecond(out ResourceType droneRes);
            if (droneUnitsPerSec > 0.0)
            {
                double producedOffline = droneUnitsPerSec * elapsed;
                // Cap total offline drone deposit to what Shredder + Silo could handle during elapsed time
                double maxAccept = maxProcessable + EconomyManager.Instance.MaxSiloCapacity;
                double toDeposit = Math.Min(producedOffline, maxAccept);
                if (toDeposit > 0.0)
                    EconomyManager.Instance.DepositToSilo(droneRes, toDeposit, allowSingleStackOverflow: true);
            }

            EconomyManager.Instance.ConsumeAndShredOffline(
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
        }

        public void SaveGame()
        {
            if (!_loaded || EconomyManager.Instance == null)
                return;

            try
            {
                var econ = EconomyManager.Instance;
                var data = new GameSaveData
                {
                    version = 3,
                    lastSaveUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    credits = econ.Credits,
                    totalCreditsRun = econ.TotalCreditsRun,
                    totalCreditsAllTime = econ.TotalCreditsAllTime,
                    researchTokens = econ.ResearchTokens,
                    corporateShares = econ.CorporateShares,
                    coreShards = econ.CoreShards,
                    totalItemsShredded = econ.TotalItemsShredded,
                    siloAmounts = new double[ResourceCatalog.ResourceCount],
                    prestigeCount = PrestigeManager.Instance != null ? PrestigeManager.Instance.PrestigeCount : 0,
                    coreAscensionCount = PrestigeManager.Instance != null ? PrestigeManager.Instance.CoreAscensionCount : 0,
                    totalAlloysCrafted = AlloyRefineryController.Instance != null ? AlloyRefineryController.Instance.TotalAlloysCrafted : 0,
                    completedContracts = ContractManager.Instance != null ? ContractManager.Instance.CompletedCount : 0,
                    nodesHarvested = ContractManager.Instance != null ? ContractManager.Instance.NodesHarvested : 0,
                    meteorsSmashed = ContractManager.Instance != null ? ContractManager.Instance.MeteorsSmashed : 0
                };

                if (FieldRelayManager.Instance != null)
                    FieldRelayManager.Instance.CollectSavedPositions(data.fieldRelays);

                for (int i = 0; i < ResourceCatalog.ResourceCount; i++)
                    data.siloAmounts[i] = econ.GetSiloAmount((ResourceType)i);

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

                string json = JsonUtility.ToJson(data, true);
                string tempPath = SaveFilePath + ".tmp";
                File.WriteAllText(tempPath, json);
                if (File.Exists(SaveFilePath))
                    File.Delete(SaveFilePath);
                File.Move(tempPath, SaveFilePath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Eroare la salvare: {ex.Message}");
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
            _pendingOfflineCredits = BigDouble.Zero;
            _pendingOfflineSeconds = 0.0;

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
                FieldRelayManager.Instance.ResetAllRelays();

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
            }
        }
    }
}
