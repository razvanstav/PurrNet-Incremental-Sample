using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProgressiveSample
{
    [Serializable]
    public sealed class GoldIndustryState
    {
        public double ore;
        public int ingots;
        public double mintSeconds;
        public bool extractorBuilt;
        public double extractorOre;
        public long extractorLifetimeCoils;
    }

    [Serializable]
    public sealed class CrystalIndustryState
    {
        public double ore;
        public int capacitors;
        public double pressSeconds;
        public bool goldDrillBuilt;
        public double goldDrillSeconds;
        public long drillLifetimeIngots;
        public double towerSeconds;
    }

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
        public double CopperOre { get; private set; }
        public int CopperCoils { get; private set; }
        public int CopperForgeTier { get; private set; }
        public bool HasCopperWedge { get; private set; }
        public int NextCopperForgeCost => CopperForgeTier switch { 0 => 40, 1 => 160, _ => 0 };
        public const int GoldPerIngot = 6;
        public const int ExtractorIngotCost = 1;
        public const double IngotSeconds = 3.0;
        public const double ExtractorCopperPerSecond = 1.0;
        private GoldIndustryState _gold = new();
        public double GoldOre => _gold.ore;
        public int GoldIngots => _gold.ingots;
        public bool CopperExtractorBuilt => _gold.extractorBuilt;
        public long CopperExtractorLifetimeCoils => _gold.extractorLifetimeCoils;
        public int GoldMintPresses => GoldExpedition.Instance != null && GoldExpedition.Instance.InstalledConductors > 0 ? 2 : 1;
        public const int CrystalPerCapacitor = 5;
        public const double CapacitorSeconds = 3;
        public const double FocusedCapacitorSeconds = 1.8;
        public double CapacitorCycleSeconds => CrystalExpedition.Instance != null && CrystalExpedition.Instance.InstalledTowers >= 2
            ? FocusedCapacitorSeconds : CapacitorSeconds;
        public const double GoldDrillSecondsPerIngot = 8;
        public const double TowerPulseSeconds = 8;
        public const int CrystalPerTowerPulse = 2;
        private CrystalIndustryState _crystal = new();
        public double CrystalOre => _crystal.ore;
        public int PhotonicCapacitors => _crystal.capacitors;
        internal bool IsChargingCapacitor => PhotonicCapacitors < int.MaxValue && CrystalOre >= CrystalPerCapacitor;
        internal float CapacitorCharge => Mathf.Clamp01((float)(_crystal.pressSeconds / CapacitorSeconds));
        public bool GoldDrillBuilt => _crystal.goldDrillBuilt;
        public long GoldDrillLifetimeIngots => _crystal.drillLifetimeIngots;

        public static bool RoutesToGoldMint(ResourceType type) =>
            type == ResourceType.Gold && CopperExpedition.Instance != null && CopperExpedition.Instance.GoldUnlocked &&
            GoldExpedition.Instance != null && !GoldExpedition.Instance.CrystalUnlocked;

        public static bool RoutesToCapacitorPress(ResourceType type) =>
            type == ResourceType.Crystal && GoldExpedition.Instance != null && GoldExpedition.Instance.CrystalUnlocked &&
            CrystalExpedition.Instance != null && !CrystalExpedition.Instance.MeteoriteUnlocked;

        public static bool BypassesSilo(ResourceType type) =>
            RoutesToCopperForge(type) || RoutesToGoldMint(type) || RoutesToCapacitorPress(type) ||
            (type == ResourceType.CoreMatter && CoreExpedition.Instance?.AcceptsMatter == true);

        internal bool TrySpendResonatorParts(int coils, int ingots, int capacitors)
        {
            if (CopperCoils < coils || GoldIngots < ingots || PhotonicCapacitors < capacitors) return false;
            CopperCoils -= coils;
            _gold.ingots -= ingots;
            _crystal.capacitors -= capacitors;
            OnSiloChanged?.Invoke();
            return true;
        }

        public static bool RoutesToCopperForge(ResourceType type) =>
            type == ResourceType.Copper && ForestExpedition.Instance != null && ForestExpedition.Instance.CopperUnlocked &&
            (CopperExpedition.Instance == null || !CopperExpedition.Instance.GoldUnlocked ||
             (Instance != null && Instance.CopperCoils < FieldRelayManager.QuarryRelayCost &&
              (FieldRelayManager.Instance == null || !FieldRelayManager.Instance.QuarryRelayBuilt)));

        private void ReturnSurplusCopperToSilo()
        {
            if (CopperOre <= 0 || CopperExpedition.Instance == null || !CopperExpedition.Instance.GoldUnlocked ||
                RoutesToCopperForge(ResourceType.Copper)) return;
            double transfer = Math.Min(CopperOre, MaxSiloCapacity - TotalSiloStored);
            if (transfer <= 0) return;
            CopperOre -= transfer;
            _siloAmounts[(int)ResourceType.Copper] += transfer;
            OnSiloChanged?.Invoke();
        }

        public void RestoreCopper(double ore, int coils, int forgeTier = 0, bool hasWedge = false)
        {
            CopperOre = double.IsFinite(ore) ? Math.Max(0.0, ore) : 0.0;
            CopperCoils = Math.Max(0, coils);
            CopperForgeTier = Mathf.Clamp(forgeTier, 0, 2);
            HasCopperWedge = hasWedge;
            if (RoutesToCopperForge(ResourceType.Copper))
            {
                CopperOre += GetSiloAmount(ResourceType.Copper);
                _siloAmounts[(int)ResourceType.Copper] = 0.0;
            }
            OnSiloChanged?.Invoke();
        }

        internal int ForgeCopperCoils(int maxCount)
        {
            int capacity = Math.Min(maxCount, int.MaxValue - CopperCoils);
            if (CopperExpedition.Instance != null && CopperExpedition.Instance.GoldUnlocked)
                capacity = Math.Min(capacity, FieldRelayManager.QuarryRelayCost - CopperCoils);
            int count = (int)Math.Min(capacity, Math.Floor(CopperOre / AlloyRefineryController.CopperPerCoil));
            if (count <= 0) return 0;
            CopperOre -= count * (double)AlloyRefineryController.CopperPerCoil;
            CopperCoils += count;
            OnSiloChanged?.Invoke();
            return count;
        }

        public bool TrySpendCopperCoils(int amount)
        {
            if (amount <= 0 || CopperCoils < amount) return false;
            CopperCoils -= amount;
            OnSiloChanged?.Invoke();
            return true;
        }

        internal bool TryEquipCopperWedge()
        {
            if (HasCopperWedge || CopperCoils < 1) return false;
            HasCopperWedge = true;
            return TrySpendCopperCoils(1);
        }

        public bool TryUseCopperWedge()
        {
            if (!HasCopperWedge) return false;
            HasCopperWedge = false;
            SaveManager.Instance?.SaveGame();
            return true;
        }

        internal bool TryUpgradeCopperForge()
        {
            int cost = NextCopperForgeCost;
            if (cost <= 0 || CopperCoils < cost) return false;
            CopperForgeTier++;
            return TrySpendCopperCoils(cost);
        }

        public bool TryBuildCopperExtractor()
        {
            var chapter = GoldExpedition.Instance;
            var relays = FieldRelayManager.Instance;
            return !CopperExtractorBuilt && chapter && relays && relays.TryDeployGoldRelay(chapter.GoldEntryPosition);
        }

        internal void CommissionCopperExtractor()
        {
            _gold.extractorBuilt = true;
            OnSiloChanged?.Invoke();
        }

        public bool TrySpendGoldMaterials(int ingots, int coils)
        {
            if (ingots < 0 || coils < 0 || (ingots == 0 && coils == 0) || _gold.ingots < ingots || CopperCoils < coils)
                return false;
            _gold.ingots -= ingots;
            CopperCoils -= coils;
            OnSiloChanged?.Invoke();
            return true;
        }

        internal GoldIndustryState CaptureGoldIndustry() => _gold;

        internal CrystalIndustryState CaptureCrystalIndustry() => _crystal;

        internal void RestoreCrystalIndustry(CrystalIndustryState state)
        {
            _crystal = state ?? new CrystalIndustryState();
            _crystal.ore = double.IsFinite(_crystal.ore) ? Math.Max(0, _crystal.ore) : 0;
            _crystal.capacitors = Math.Max(0, _crystal.capacitors);
            _crystal.drillLifetimeIngots = Math.Max(0, _crystal.drillLifetimeIngots);
            _crystal.pressSeconds = RestoreCycle(_crystal.pressSeconds, CapacitorSeconds);
            _crystal.goldDrillSeconds = _crystal.goldDrillBuilt ? RestoreCycle(_crystal.goldDrillSeconds, GoldDrillSecondsPerIngot) : 0;
            _crystal.towerSeconds = RestoreCycle(_crystal.towerSeconds, TowerPulseSeconds);
            if (RoutesToCapacitorPress(ResourceType.Crystal))
            {
                _crystal.ore += GetSiloAmount(ResourceType.Crystal);
                _siloAmounts[(int)ResourceType.Crystal] = 0;
            }
            OnSiloChanged?.Invoke();
        }

        private static double RestoreCycle(double elapsed, double cycle) =>
            double.IsFinite(elapsed) && elapsed >= 0 && elapsed < cycle ? elapsed : 0;

        internal void CommissionGoldDrill()
        {
            _crystal.goldDrillBuilt = true;
            OnSiloChanged?.Invoke();
        }

        public bool TrySpendCrystalMaterials(int capacitors, int ingots)
        {
            if (capacitors < 0 || ingots < 0 || (capacitors == 0 && ingots == 0) ||
                PhotonicCapacitors < capacitors || GoldIngots < ingots) return false;
            _crystal.capacitors -= capacitors;
            _gold.ingots -= ingots;
            OnSiloChanged?.Invoke();
            return true;
        }

        private int PressCrystal(double seconds)
        {
            int available = (int)Math.Min(int.MaxValue - PhotonicCapacitors, Math.Floor(CrystalOre / CrystalPerCapacitor));
            if (available == 0) return 0;
            // Save work in base-press seconds so installing the lens preserves a partly formed capacitor.
            _crystal.pressSeconds += seconds * (CapacitorSeconds / CapacitorCycleSeconds);
            int made = (int)Math.Min(available, Math.Floor(_crystal.pressSeconds / CapacitorSeconds));
            _crystal.capacitors += made;
            _crystal.ore -= (double)made * CrystalPerCapacitor;
            _crystal.pressSeconds = made == available ? 0 : _crystal.pressSeconds - made * CapacitorSeconds;
            return made;
        }

        internal void AdvanceCrystalIndustry(double seconds)
        {
            if (!(seconds > 0) || !double.IsFinite(seconds)) return;
            int ingots = 0;
            if (GoldDrillBuilt && GoldIngots < int.MaxValue)
            {
                _crystal.goldDrillSeconds += seconds;
                ingots = (int)Math.Min(int.MaxValue - GoldIngots, Math.Floor(_crystal.goldDrillSeconds / GoldDrillSecondsPerIngot));
                _gold.ingots += ingots;
                _crystal.goldDrillSeconds = GoldIngots == int.MaxValue ? 0 : _crystal.goldDrillSeconds - ingots * GoldDrillSecondsPerIngot;
                _crystal.drillLifetimeIngots += Math.Min((long)ingots, long.MaxValue - _crystal.drillLifetimeIngots);
            }

            int towers = GoldDrillBuilt && CrystalExpedition.Instance != null ? CrystalExpedition.Instance.InstalledTowers : 0;
            int made = 0;
            bool received = false;
            // Handle deliveries in time order; an offline press cannot process a pulse before it arrives.
            if (towers > 0)
            {
                double toPulse = TowerPulseSeconds - _crystal.towerSeconds;
                while (seconds >= toPulse)
                {
                    made += PressCrystal(toPulse);
                    seconds -= toPulse;
                    _crystal.ore += towers * CrystalPerTowerPulse;
                    received = true;
                    _crystal.towerSeconds = 0;
                    toPulse = TowerPulseSeconds;
                }
                _crystal.towerSeconds += seconds;
            }
            made += PressCrystal(seconds);
            if (made > 0 || ingots > 0 || received)
            {
                AlloyRefineryController.Instance?.RecordWorkshopAlloys((long)made + ingots);
                OnSiloChanged?.Invoke();
            }
        }

        internal void RestoreGoldIndustry(GoldIndustryState state)
        {
            _gold = state ?? new GoldIndustryState();
            _gold.ore = double.IsFinite(_gold.ore) ? Math.Max(0, _gold.ore) : 0;
            _gold.ingots = Math.Max(0, _gold.ingots);
            _gold.mintSeconds = double.IsFinite(_gold.mintSeconds) ? Math.Clamp(_gold.mintSeconds, 0, IngotSeconds) : 0;
            _gold.extractorLifetimeCoils = Math.Max(0, _gold.extractorLifetimeCoils);
            _gold.extractorOre = _gold.extractorBuilt && double.IsFinite(_gold.extractorOre) ?
                Math.Clamp(_gold.extractorOre, 0, AlloyRefineryController.CopperPerCoil) : 0;
            if (RoutesToGoldMint(ResourceType.Gold))
            {
                _gold.ore += GetSiloAmount(ResourceType.Gold);
                _siloAmounts[(int)ResourceType.Gold] = 0;
            }
            OnSiloChanged?.Invoke();
        }

        internal void AdvanceGoldIndustry(double seconds)
        {
            if (!(seconds > 0) || !double.IsFinite(seconds)) return;
            int ingots = 0;
            int coils = 0;
            if (RoutesToGoldMint(ResourceType.Gold) && _gold.ore >= GoldPerIngot && _gold.ingots < int.MaxValue)
            {
                // Progress is stored in single-press work seconds, including across installation and reload.
                _gold.mintSeconds += seconds * GoldMintPresses;
                int available = (int)Math.Min(int.MaxValue - _gold.ingots, Math.Floor(_gold.ore / GoldPerIngot));
                ingots = (int)Math.Min(available, Math.Floor(_gold.mintSeconds / IngotSeconds));
                _gold.ingots += ingots;
                _gold.ore -= (double)ingots * GoldPerIngot;
                _gold.mintSeconds = ingots == available ? 0 : _gold.mintSeconds - ingots * IngotSeconds;
            }

            if (_gold.extractorBuilt && CopperCoils < int.MaxValue)
            {
                const int perCoil = AlloyRefineryController.CopperPerCoil;
                _gold.extractorOre += seconds * ExtractorCopperPerSecond;
                coils = (int)Math.Min(int.MaxValue - CopperCoils, Math.Floor(_gold.extractorOre / perCoil));
                CopperCoils += coils;
                _gold.extractorOre = CopperCoils == int.MaxValue ? 0 : _gold.extractorOre - (double)coils * perCoil;
                _gold.extractorLifetimeCoils += Math.Min((long)coils, long.MaxValue - _gold.extractorLifetimeCoils);
            }

            if (ingots > 0 || coils > 0)
            {
                AlloyRefineryController.Instance?.RecordWorkshopAlloys((long)ingots + coils);
                OnSiloChanged?.Invoke();
            }
        }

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
            ReturnSurplusCopperToSilo();
            if (_gold.ore > 0 && GoldExpedition.Instance != null && GoldExpedition.Instance.CrystalUnlocked &&
                TotalSiloStored < MaxSiloCapacity)
            {
                double transfer = Math.Min(_gold.ore, MaxSiloCapacity - TotalSiloStored);
                _gold.ore -= transfer;
                _siloAmounts[(int)ResourceType.Gold] += transfer;
                OnSiloChanged?.Invoke();
            }
            AdvanceGoldIndustry(Time.deltaTime);
            AdvanceCrystalIndustry(Time.deltaTime);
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

            if (type == ResourceType.CoreMatter && CoreExpedition.Instance?.AcceptsMatter == true)
            {
                CoreExpedition.Instance.ReceiveMatter(amount);
                OnSiloChanged?.Invoke();
                return amount;
            }

            if (RoutesToCopperForge(type))
            {
                CopperOre += amount;
                OnSiloChanged?.Invoke();
                return amount;
            }

            if (RoutesToGoldMint(type))
            {
                _gold.ore += amount;
                OnSiloChanged?.Invoke();
                return amount;
            }

            if (RoutesToCapacitorPress(type))
            {
                _crystal.ore += amount;
                OnSiloChanged?.Invoke();
                return amount;
            }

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
            if (type == ResourceType.Meteorite) CoreExpedition.Instance?.RecordMeteoriteDelivery(accepted);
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
            ReturnSurplusCopperToSilo();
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
            HasCopperWedge = false;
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
