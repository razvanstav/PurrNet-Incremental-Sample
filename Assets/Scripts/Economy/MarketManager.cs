using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ProgressiveSample
{
    /// <summary>
    /// Drives live galactic resource market waves (45s cycles):
    /// Picks a BOOM among resources the shredder can currently sell and varies the other sale prices.
    /// </summary>
    public class MarketManager : MonoBehaviour
    {
        public static MarketManager Instance { get; private set; }

        public const float CycleDurationSeconds = 45f;

        private float _cycleTimer = CycleDurationSeconds;
        private ResourceType _boomResource = ResourceType.Wood;
        private float _boomMultiplier = 1.85f;
        private int _saleableMask;
        private readonly ResourceType[] _candidates = new ResourceType[ResourceCatalog.ResourceCount];

        public ResourceType CurrentBoomResource => _boomResource;
        public float CurrentBoomMultiplier => _boomMultiplier;
        public float SecondsUntilNextCycle => Mathf.Max(0f, _cycleTimer);
        internal bool HasQuote(ResourceType type) => (_saleableMask & (1 << (int)type)) != 0;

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
            RollNextWave(ReadSaleableMask(), notifyToast: false);
        }

        private void Update()
        {
            int saleable = ReadSaleableMask();
            if (saleable != _saleableMask)
            {
                bool newListing = _saleableMask != 0 && (saleable & ~_saleableMask) != 0;
                RollNextWave(saleable, notifyToast: newListing);
                return;
            }

            _cycleTimer -= Time.deltaTime;
            if (_cycleTimer <= 0f)
            {
                RollNextWave(saleable, notifyToast: true);
            }
        }

        public void ForceNextWave()
        {
            RollNextWave(ReadSaleableMask(), notifyToast: true);
        }

        private static int ReadSaleableMask()
        {
            int reach = Mathf.Min(PlayerUpgrades.PiercingTier, BiomeRingCatalog.AccessibleRing);
            int mask = 1 << (int)ResourceType.Wood;
            for (int i = 1; i < reach; i++)
                if (!EconomyManager.BypassesSilo((ResourceType)i)) mask |= 1 << i;
            return mask;
        }

        private void RollNextWave(int saleable, bool notifyToast)
        {
            var econ = EconomyManager.Instance;
            if (econ == null) return;

            _cycleTimer = CycleDurationSeconds;
            bool hadWave = _saleableMask != 0;
            _saleableMask = saleable;
            int count = 0;
            for (int i = 0; i < ResourceCatalog.ResourceCount; i++)
            {
                var type = (ResourceType)i;
                if (HasQuote(type) && (!hadWave || type != _boomResource))
                    _candidates[count++] = type;
            }
            if (count > 0) _boomResource = _candidates[Random.Range(0, count)];
            float rawBoom = Random.Range(1.65f, 2.50f) * ResearchManager.MarketBoomBonusMultiplier;
            _boomMultiplier = Mathf.Round(rawBoom * 20f) / 20f; // Crisp 0.05 increments (e.g. 2.15x)

            for (int i = 0; i < ResourceCatalog.ResourceCount; i++)
            {
                var type = (ResourceType)i;
                if (type == _boomResource)
                {
                    econ.SetMarketMultiplier(type, _boomMultiplier);
                }
                else if (HasQuote(type))
                {
                    float raw = Random.Range(0.85f, 1.30f);
                    float snapped = Mathf.Round(raw * 20f) / 20f;
                    econ.SetMarketMultiplier(type, snapped);
                }
                else econ.SetMarketMultiplier(type, 1f);
            }

            if (notifyToast)
                OnMarketWaveChanged?.Invoke(_boomResource, _boomMultiplier);
        }
    }
}
