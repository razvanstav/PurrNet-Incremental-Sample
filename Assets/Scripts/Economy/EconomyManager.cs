using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProgressiveSample
{
    /// <summary>
    /// Central solo economy state: Credits (Cr), Research Tokens (JC), Prestige currencies (AC, FM),
    /// Raw Silo buffer per resource, Market multipliers, and live Cr/sec rolling rate.
    /// </summary>
    public class EconomyManager : MonoBehaviour
    {
        public static EconomyManager Instance { get; private set; }

        private BigDouble _credits = BigDouble.Zero;
        private BigDouble _totalCreditsRun = BigDouble.Zero;
        private BigDouble _totalCreditsAllTime = BigDouble.Zero;
        private long _researchTokens;
        private BigDouble _corporateShares = BigDouble.Zero;
        private BigDouble _coreShards = BigDouble.Zero;
        private BigDouble _totalItemsShredded = BigDouble.Zero;

        private readonly double[] _siloAmounts = new double[ResourceCatalog.ResourceCount];
        private readonly float[] _marketMultipliers = new float[ResourceCatalog.ResourceCount];

        // Rolling income window (3 seconds) for smooth live Cr/sec display
        private struct IncomeSample
        {
            public float Time;
            public BigDouble Amount;
        }

        private readonly Queue<IncomeSample> _incomeWindow = new();
        private const float IncomeWindowSeconds = 3.0f;
        private BigDouble _cachedCreditsPerSec = BigDouble.Zero;
        private float _rateRefreshTimer;

        public BigDouble Credits => _credits;
        public BigDouble TotalCreditsRun => _totalCreditsRun;
        public BigDouble TotalCreditsAllTime => _totalCreditsAllTime;
        public long ResearchTokens => _researchTokens;
        public BigDouble CorporateShares => _corporateShares;
        public BigDouble CoreShards => _coreShards;
        public BigDouble TotalItemsShredded => _totalItemsShredded;
        public BigDouble CreditsPerSecond => _cachedCreditsPerSec;

        public double TotalSiloStored
        {
            get
            {
                double sum = 0.0;
                for (int i = 0; i < _siloAmounts.Length; i++)
                    sum += _siloAmounts[i];
                return sum;
            }
        }

        public double MaxSiloCapacity => Mathf.Max(25f, PlayerUpgrades.SiloCapacity);

        public float SiloFillNormalized =>
            MaxSiloCapacity <= 0.0 ? 0f : Mathf.Clamp01((float)(TotalSiloStored / MaxSiloCapacity));

        public bool IsSiloFull => TotalSiloStored >= MaxSiloCapacity - 0.001;

        public BigDouble ShareOnlyMultiplierBig =>
            BigDouble.One + (_corporateShares * ResearchManager.ShareBonusPerAc);

        public BigDouble CoreAscensionMultiplierBig =>
            _coreShards > BigDouble.Zero
                ? BigDouble.Pow(BigDouble.One + _coreShards, 1.5)
                : BigDouble.One;

        public BigDouble PrestigeGlobalMultiplierBig =>
            ShareOnlyMultiplierBig * CoreAscensionMultiplierBig;

        public double PrestigeGlobalMultiplier
        {
            get
            {
                double val = PrestigeGlobalMultiplierBig.ToDouble();
                return double.IsNaN(val) || double.IsInfinity(val) ? double.MaxValue : val;
            }
        }

        public event Action<BigDouble> OnCreditsChanged;
        public event Action<long> OnResearchTokensChanged;
        public event Action OnSiloChanged;
        public event Action<BigDouble, bool, int> OnShredProcessed; // (creditsEarned, isCrit, jcBonus)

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
            for (int i = 0; i < _marketMultipliers.Length; i++)
                _marketMultipliers[i] = 1.0f;
        }

        private void Update()
        {
            _rateRefreshTimer -= Time.unscaledDeltaTime;
            if (_rateRefreshTimer <= 0f)
            {
                _rateRefreshTimer = 0.2f;
                RecalculateRollingRate();
            }
        }

        public float GetMarketMultiplier(ResourceType type) =>
            _marketMultipliers[Mathf.Clamp((int)type, 0, _marketMultipliers.Length - 1)];

        public void SetMarketMultiplier(ResourceType type, float mult)
        {
            _marketMultipliers[Mathf.Clamp((int)type, 0, _marketMultipliers.Length - 1)] = Mathf.Clamp(mult, 0.40f, 6.00f);
        }

        public double GetSiloAmount(ResourceType type) =>
            _siloAmounts[Mathf.Clamp((int)type, 0, _siloAmounts.Length - 1)];

        public double TryConsumeResourceFromSilo(ResourceType type, double amount)
        {
            if (amount <= 0.0) return 0.0;
            int idx = Mathf.Clamp((int)type, 0, _siloAmounts.Length - 1);
            double avail = _siloAmounts[idx];
            if (avail <= 0.0001) return 0.0;

            double taken = Math.Min(avail, amount);
            _siloAmounts[idx] -= taken;
            if (_siloAmounts[idx] < 0.0001) _siloAmounts[idx] = 0.0;
            OnSiloChanged?.Invoke();
            return taken;
        }

        /// <summary>
        /// Deposits raw resource units into the Shredder Silo.
        /// When allowSingleStackOverflow is true (used for already-launched compressed stacks),
        /// accepts the full stack so high-tier drops never lose overflow units.
        /// Returns the actual amount accepted.
        /// </summary>
        public double DepositToSilo(ResourceType type, double amount, bool allowSingleStackOverflow = false)
        {
            if (amount <= 0.0 || double.IsNaN(amount) || double.IsInfinity(amount)) return 0.0;

            double accepted;
            if (allowSingleStackOverflow)
            {
                accepted = amount;
            }
            else
            {
                double freeSpace = Math.Max(0.0, MaxSiloCapacity - TotalSiloStored);
                accepted = Math.Min(amount, freeSpace);
                if (accepted <= 0.0) return 0.0;
            }

            _siloAmounts[Mathf.Clamp((int)type, 0, _siloAmounts.Length - 1)] += accepted;
            OnSiloChanged?.Invoke();
            return accepted;
        }

        /// <summary>
        /// Consumes up to maxUnits across all resources currently stored in the Silo,
        /// converting them into Credits via base values, Shredder multiplier, Market, Prestige, and Crit rolls.
        /// </summary>
        public double ConsumeAndShredFromSilo(
            double maxUnits,
            double shredValueMultiplier,
            float critChance,
            double critMultiplier,
            out BigDouble totalEarned,
            out bool triggeredCrit,
            out int researchGained,
            out ResourceType dominantType,
            float jcDropChanceOnCrit = 0.12f)
        {
            totalEarned = BigDouble.Zero;
            triggeredCrit = false;
            researchGained = 0;
            dominantType = ResourceType.Wood;

            if (maxUnits <= 0.0 || TotalSiloStored <= 0.0001)
                return 0.0;

            double remaining = maxUnits;
            double consumedTotal = 0.0;
            double highestTypeConsumed = 0.0;

            // Process higher-tier resources first when available so valuable hauls pay immediately
            for (int i = _siloAmounts.Length - 1; i >= 0 && remaining > 0.0001; i--)
            {
                double avail = _siloAmounts[i];
                if (avail <= 0.0001) continue;

                double take = Math.Min(avail, remaining);
                _siloAmounts[i] -= take;
                if (_siloAmounts[i] < 0.0001) _siloAmounts[i] = 0.0;

                remaining -= take;
                consumedTotal += take;

                if (take >= highestTypeConsumed)
                {
                    highestTypeConsumed = take;
                    dominantType = (ResourceType)i;
                }

                var info = ResourceCatalog.Get((ResourceType)i);
                BigDouble unitValue = new BigDouble(info.BaseValueCr * shredValueMultiplier * _marketMultipliers[i])
                                      * PrestigeGlobalMultiplierBig;

                totalEarned += new BigDouble(take) * unitValue;
            }

            if (consumedTotal <= 0.0) return 0.0;

            if (UnityEngine.Random.value < critChance)
            {
                triggeredCrit = true;
                totalEarned *= critMultiplier;
                if (UnityEngine.Random.value < jcDropChanceOnCrit)
                    researchGained = 1;
            }

            _totalItemsShredded += consumedTotal;
            AddCredits(totalEarned, countAsIncome: true);
            if (researchGained > 0)
                AddResearchTokens(researchGained);

            OnSiloChanged?.Invoke();
            OnShredProcessed?.Invoke(totalEarned, triggeredCrit, researchGained);
            return consumedTotal;
        }

        /// <summary>
        /// Deterministic expected-value shredding used for offline progress so multi-hour hauls
        /// don't swing wildly on a single crit coin flip.
        /// </summary>
        public double ConsumeAndShredOffline(
            double maxUnits,
            double shredValueMultiplier,
            float critChance,
            double critMultiplier,
            out BigDouble totalEarned)
        {
            totalEarned = BigDouble.Zero;
            if (maxUnits <= 0.0 || TotalSiloStored <= 0.0001)
                return 0.0;

            double remaining = maxUnits;
            double consumedTotal = 0.0;
            double expectedCritMult = 1.0 + Mathf.Clamp01(critChance) * Math.Max(0.0, critMultiplier - 1.0);
            BigDouble prestigeMult = PrestigeGlobalMultiplierBig;

            for (int i = _siloAmounts.Length - 1; i >= 0 && remaining > 0.0001; i--)
            {
                double avail = _siloAmounts[i];
                if (avail <= 0.0001) continue;

                double take = Math.Min(avail, remaining);
                _siloAmounts[i] -= take;
                if (_siloAmounts[i] < 0.0001) _siloAmounts[i] = 0.0;

                remaining -= take;
                consumedTotal += take;

                var info = ResourceCatalog.Get((ResourceType)i);
                BigDouble unitValue = new BigDouble(info.BaseValueCr * shredValueMultiplier * _marketMultipliers[i] * expectedCritMult)
                                      * prestigeMult;
                totalEarned += new BigDouble(take) * unitValue;
            }

            if (consumedTotal <= 0.0) return 0.0;

            _totalItemsShredded += consumedTotal;
            AddCredits(totalEarned, countAsIncome: false);
            OnSiloChanged?.Invoke();
            return consumedTotal;
        }

        public void AddCredits(BigDouble amount, bool countAsIncome = false)
        {
            if (amount <= BigDouble.Zero) return;

            _credits += amount;
            _totalCreditsRun += amount;
            _totalCreditsAllTime += amount;

            if (countAsIncome)
            {
                _incomeWindow.Enqueue(new IncomeSample
                {
                    Time = Time.unscaledTime,
                    Amount = amount
                });
                RecalculateRollingRate();
            }

            OnCreditsChanged?.Invoke(_credits);
        }

        public bool TrySpendCredits(BigDouble cost)
        {
            if (cost < BigDouble.Zero) return false;
            if (_credits < cost) return false;

            _credits -= cost;
            if (_credits < BigDouble.Zero)
                _credits = BigDouble.Zero;

            OnCreditsChanged?.Invoke(_credits);
            return true;
        }

        public void AddResearchTokens(long amount)
        {
            if (amount <= 0) return;
            _researchTokens += amount;
            OnResearchTokensChanged?.Invoke(_researchTokens);
        }

        public bool TrySpendResearchTokens(long cost)
        {
            if (cost < 0 || _researchTokens < cost) return false;
            _researchTokens -= cost;
            OnResearchTokensChanged?.Invoke(_researchTokens);
            return true;
        }

        public void AddCorporateShares(BigDouble amount)
        {
            if (amount <= BigDouble.Zero) return;
            _corporateShares += amount;
        }

        public void AddCoreShards(BigDouble amount)
        {
            if (amount <= BigDouble.Zero) return;
            _coreShards += amount;
        }

        public void ResetRunForPrestige()
        {
            _credits = BigDouble.Zero;
            _totalCreditsRun = BigDouble.Zero;
            Array.Clear(_siloAmounts, 0, _siloAmounts.Length);
            _incomeWindow.Clear();
            _cachedCreditsPerSec = BigDouble.Zero;

            OnCreditsChanged?.Invoke(_credits);
            OnSiloChanged?.Invoke();
        }

        public void ResetForCoreAscension()
        {
            _corporateShares = BigDouble.Zero;
            ResetRunForPrestige();
        }

        private void RecalculateRollingRate()
        {
            float cutoff = Time.unscaledTime - IncomeWindowSeconds;
            while (_incomeWindow.Count > 0 && _incomeWindow.Peek().Time < cutoff)
                _incomeWindow.Dequeue();

            BigDouble sum = BigDouble.Zero;
            foreach (var sample in _incomeWindow)
                sum += sample.Amount;

            _cachedCreditsPerSec = sum / IncomeWindowSeconds;
        }

        public void LoadState(
            BigDouble credits,
            BigDouble totalRun,
            BigDouble totalAllTime,
            long researchTokens,
            BigDouble shares,
            BigDouble shards,
            BigDouble totalShredded,
            double[] silo)
        {
            _credits = BigDouble.Max(BigDouble.Zero, credits.Normalized());
            _totalCreditsRun = BigDouble.Max(BigDouble.Zero, totalRun.Normalized());
            _totalCreditsAllTime = BigDouble.Max(BigDouble.Zero, totalAllTime.Normalized());
            _researchTokens = Math.Max(0L, researchTokens);
            _corporateShares = BigDouble.Max(BigDouble.Zero, shares.Normalized());
            _coreShards = BigDouble.Max(BigDouble.Zero, shards.Normalized());
            _totalItemsShredded = BigDouble.Max(BigDouble.Zero, totalShredded.Normalized());

            _incomeWindow.Clear();
            _cachedCreditsPerSec = BigDouble.Zero;

            Array.Clear(_siloAmounts, 0, _siloAmounts.Length);
            if (silo != null)
            {
                int count = Mathf.Min(_siloAmounts.Length, silo.Length);
                for (int i = 0; i < count; i++)
                {
                    double v = silo[i];
                    _siloAmounts[i] = (double.IsNaN(v) || double.IsInfinity(v) || v < 0.0) ? 0.0 : v;
                }
            }

            OnCreditsChanged?.Invoke(_credits);
            OnResearchTokensChanged?.Invoke(_researchTokens);
            OnSiloChanged?.Invoke();
        }
    }
}
