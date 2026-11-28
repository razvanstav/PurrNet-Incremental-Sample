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
    public class GameSaveData
    {
        public int version = 1;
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

        public string SaveFilePath => Path.Combine(Application.persistentDataPath, SaveFileName);
        public event Action<BigDouble, double> OnOfflineProgressGranted; // (creditsEarned, elapsedSeconds)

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

        public void LoadIfAvailable(PlayerUpgrades upgrades)
        {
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

                if (upgrades != null && data.upgradeLevels != null)
                {
                    upgrades.ApplySavedLevels(data.upgradeLevels);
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

            // Drain any resources left in the Silo at current Shredder RPM while away
            double ratePerSec = (PlayerUpgrades.ShredderRpm / 60.0) * Mathf.Max(1f, PlayerUpgrades.ShredderBlades);
            double maxProcessable = ratePerSec * elapsed;

            EconomyManager.Instance.ConsumeAndShredFromSilo(
                maxProcessable,
                PlayerUpgrades.ShredValueMultiplier,
                PlayerUpgrades.ShredCritChance,
                5.0,
                out BigDouble earnedFromSilo,
                out _,
                out _,
                out _);

            if (earnedFromSilo > BigDouble.Zero)
            {
                OnOfflineProgressGranted?.Invoke(earnedFromSilo, elapsed);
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
                    version = 1,
                    lastSaveUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    credits = econ.Credits,
                    totalCreditsRun = econ.TotalCreditsRun,
                    totalCreditsAllTime = econ.TotalCreditsAllTime,
                    researchTokens = econ.ResearchTokens,
                    corporateShares = econ.CorporateShares,
                    coreShards = econ.CoreShards,
                    totalItemsShredded = econ.TotalItemsShredded,
                    siloAmounts = new double[ResourceCatalog.ResourceCount]
                };

                for (int i = 0; i < ResourceCatalog.ResourceCount; i++)
                    data.siloAmounts[i] = econ.GetSiloAmount((ResourceType)i);

                if (!PurrNet.InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades))
                    upgrades = FindFirstObjectByType<PlayerUpgrades>();
                if (upgrades != null)
                {
                    upgrades.CollectSavedLevels(data.upgradeLevels);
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

            if (upgrades != null)
                upgrades.ResetAllLevels();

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
