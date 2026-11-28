using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ProgressiveSample
{
    /// <summary>
    /// Drives live galactic resource market waves (45s cycles):
    /// picks a BOOM resource among unlocked rings (1.65x - 2.50x value) and gently fluctuates
    /// other resources (0.85x - 1.30x) via EconomyManager.SetMarketMultiplier.
    /// </summary>
    public class MarketManager : MonoBehaviour
    {
        public static MarketManager Instance { get; private set; }

        public const float CycleDurationSeconds = 45f;

        private float _cycleTimer = CycleDurationSeconds;
        private ResourceType _boomResource = ResourceType.Wood;
        private float _boomMultiplier = 1.85f;
        private int _lastUnlockedCount = 1;
        private bool _initialized;

        public ResourceType CurrentBoomResource => _boomResource;
        public float CurrentBoomMultiplier => _boomMultiplier;
        public float SecondsUntilNextCycle => Mathf.Max(0f, _cycleTimer);

        public event Action<ResourceType, float> OnMarketWaveChanged;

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

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            RollNextWave(notifyToast: false);
        }

        private void Update()
        {
            int unlockedNow = Mathf.Clamp(PlayerUpgrades.PiercingTier, 1, ResourceCatalog.ResourceCount);
            if (!_initialized)
            {
                _lastUnlockedCount = unlockedNow;
                RollNextWave(notifyToast: false);
                return;
            }

            // Immediately refresh market when player unlocks a new Ring (or loads a save with higher PiercingTier)
            if (unlockedNow != _lastUnlockedCount)
            {
                bool upgraded = unlockedNow > _lastUnlockedCount;
                _lastUnlockedCount = unlockedNow;
                RollNextWave(notifyToast: upgraded);
                return;
            }

            _cycleTimer -= Time.deltaTime;
            if (_cycleTimer <= 0f)
            {
                RollNextWave(notifyToast: true);
            }
        }

        public void ForceNextWave()
        {
            RollNextWave(notifyToast: true);
        }

        private void RollNextWave(bool notifyToast)
        {
            var econ = EconomyManager.Instance;
            if (econ == null) return;

            _initialized = true;
            _cycleTimer = CycleDurationSeconds;

            int unlockedCount = Mathf.Clamp(PlayerUpgrades.PiercingTier, 1, ResourceCatalog.ResourceCount);
            _lastUnlockedCount = unlockedCount;

            // Pick a booming resource among unlocked rings (avoid repeating if multiple rings are unlocked)
            int chosenIdx = Random.Range(0, unlockedCount);
            if (unlockedCount > 1 && chosenIdx == (int)_boomResource)
                chosenIdx = (chosenIdx + Random.Range(1, unlockedCount)) % unlockedCount;

            _boomResource = (ResourceType)chosenIdx;
            float rawBoom = Random.Range(1.65f, 2.50f) * ResearchManager.MarketBoomBonusMultiplier;
            _boomMultiplier = Mathf.Round(rawBoom * 20f) / 20f; // Crisp 0.05 increments (e.g. 2.15x)

            for (int i = 0; i < ResourceCatalog.ResourceCount; i++)
            {
                var type = (ResourceType)i;
                if (type == _boomResource)
                {
                    econ.SetMarketMultiplier(type, _boomMultiplier);
                }
                else
                {
                    float raw = Random.Range(0.85f, 1.30f);
                    float snapped = Mathf.Round(raw * 20f) / 20f;
                    econ.SetMarketMultiplier(type, snapped);
                }
            }

            if (notifyToast)
                OnMarketWaveChanged?.Invoke(_boomResource, _boomMultiplier);
        }
    }
}
