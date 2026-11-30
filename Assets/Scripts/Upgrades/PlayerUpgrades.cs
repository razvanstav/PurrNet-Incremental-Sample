using System;
using System.Collections.Generic;
using PurrNet;
using UnityEngine;

namespace ProgressiveSample
{
    public class PlayerUpgrades : NetworkIdentity
    {
        [SerializeField] private UpgradeDefinition[] _definitions;
        [SerializeField] private Base _base;

        private readonly List<UpgradeDefinition> _allDefinitions = new();
        private readonly List<UpgradeDefinition> _runtimeOwnedDefs = new();
        private readonly Dictionary<UpgradeType, int> _levels = new();
        private bool _catalogBuilt;
        private bool _subscribedToBase;
        private EconomyManager _subscribedEconomy;

        // Player Harvesting & Movement Stats
        public static float Damage { get; private set; } = 5f;
        public static float DashDistance { get; private set; } = 20f;
        public static float MoveSpeed { get; private set; } = 8f;
        public static float InventorySpace { get; private set; } = 8f;
        public static float WoodPerTree { get; private set; } = 2f;
        public static float VacuumRange { get; private set; } = 8f;
        public static float VacuumForceMultiplier { get; private set; } = 1f;
        public static int PiercingTier { get; private set; } = 1;

        // Mega-Shredder & Silo Stats
        public static float ShredderRpm { get; private set; } = 60f;
        public static float SiloCapacity { get; private set; } = 30f;
        public static float ShredderBlades { get; private set; } = 1f;
        public static float ShredValueMultiplier { get; private set; } = 1f;
        public static float ShredCritChance { get; private set; } = 0.05f;

        // Autonomous Drone Fleet & Field Automation Stats
        public static int DroneCount { get; private set; } = 0;
        public static float DroneSpeedMultiplier { get; private set; } = 1f;
        public static int DroneRingReach { get; private set; } = 1;
        public static float ShockwaveRadius { get; private set; } = 0f;
        public static int FieldRelayCount { get; private set; } = 0;

        public event Action onUpgradesChanged;

        public IReadOnlyList<UpgradeDefinition> allDefinitions
        {
            get
            {
                EnsureCatalogBuilt();
                return _allDefinitions;
            }
        }

        public UpgradeDefinition[] definitions => _definitions;
        public bool gameWon => CoreExpedition.Instance?.Won == true;

        public BigDouble currentCredits => EconomyManager.Instance != null
            ? EconomyManager.Instance.Credits
            : new BigDouble(_base != null ? _base.woodCount : 0);

        public int currentWood => currentCredits.ToIntSafe();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Damage = 5f;
            DashDistance = 20f;
            MoveSpeed = 8f;
            InventorySpace = 8f;
            WoodPerTree = 2f;
            VacuumRange = 8f;
            VacuumForceMultiplier = 1f;
            PiercingTier = 1;
            ShredderRpm = 60f;
            SiloCapacity = 30f;
            ShredderBlades = 1f;
            ShredValueMultiplier = 1f;
            ShredCritChance = 0.05f;
            DroneCount = 0;
            DroneSpeedMultiplier = 1f;
            DroneRingReach = 1;
            ShockwaveRadius = 0f;
            FieldRelayCount = 0;
        }

        private void Awake()
        {
            EnsureCatalogBuilt();
            RefreshCache();
        }

        private void Start()
        {
            EnsureEconomySubscription();
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            EnsureCatalogBuilt();
            InstanceHandler.RegisterInstance(this);

            if (_base != null && !_subscribedToBase)
            {
                _base.onWoodChanged += HandleBaseWoodChanged;
                _subscribedToBase = true;
            }

            EnsureEconomySubscription();
            RefreshCache();

            if (SaveManager.Instance != null)
                SaveManager.Instance.LoadIfAvailable(this);
        }

        public void EnsureEconomySubscription()
        {
            var econ = EconomyManager.Instance;
            if (econ == null || _subscribedEconomy == econ)
                return;

            if (_subscribedEconomy != null)
                _subscribedEconomy.OnCreditsChanged -= HandleEconomyCreditsChanged;

            _subscribedEconomy = econ;
            _subscribedEconomy.OnCreditsChanged += HandleEconomyCreditsChanged;
            onUpgradesChanged?.Invoke();
        }

        private void HandleBaseWoodChanged(int _) => onUpgradesChanged?.Invoke();
        private void HandleEconomyCreditsChanged(BigDouble _) => onUpgradesChanged?.Invoke();

        protected override void OnDespawned()
        {
            base.OnDespawned();
            UnsubscribeEvents();
            InstanceHandler.UnregisterInstance<PlayerUpgrades>();
            ResetStatics();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            UnsubscribeEvents();
            for (int i = 0; i < _runtimeOwnedDefs.Count; i++)
            {
                if (_runtimeOwnedDefs[i] != null)
                    Destroy(_runtimeOwnedDefs[i]);
            }
            _runtimeOwnedDefs.Clear();
        }

        private void UnsubscribeEvents()
        {
            if (_base != null && _subscribedToBase)
            {
                _base.onWoodChanged -= HandleBaseWoodChanged;
                _subscribedToBase = false;
            }

            if (_subscribedEconomy != null)
            {
                _subscribedEconomy.OnCreditsChanged -= HandleEconomyCreditsChanged;
                _subscribedEconomy = null;
            }
        }

        private void EnsureCatalogBuilt()
        {
            if (_catalogBuilt) return;
            _catalogBuilt = true;

            _allDefinitions.Clear();

            // 1. Clone serialized definitions so we NEVER mutate ScriptableObject assets on disk!
            if (_definitions != null)
            {
                for (int i = 0; i < _definitions.Length; i++)
                {
                    var sourceDef = _definitions[i];
                    if (sourceDef == null || sourceDef.upgradeType == UpgradeType.WinGame) continue;

                    var def = Instantiate(sourceDef);
                    def.name = sourceDef.name + "_Runtime";
                    _runtimeOwnedDefs.Add(def);

                    LocalizeAndRebalanceBaseDef(def);

                    _allDefinitions.Add(def);
                }
            }

            // 2. Append Phase 1 Vacuum & Mega-Shredder Upgrades in Romanian
            AddIfMissing(UpgradeDefinition.CreateRuntime(
                "Rază Aspirator (Vortex)",
                UpgradeType.VacuumRange,
                statBase: 8f, statMult: 1.4f, statPower: 1.0f,
                costBase: 25f, costMult: 1.40f, maxLevel: 35, milestoneEvery10: false));

            AddIfMissing(UpgradeDefinition.CreateRuntime(
                "Forță Tracțiune Aspirator",
                UpgradeType.VacuumForce,
                statBase: 1.0f, statMult: 0.25f, statPower: 1.05f,
                costBase: 35f, costMult: 1.45f, maxLevel: 30, milestoneEvery10: false));

            AddIfMissing(UpgradeDefinition.CreateRuntime(
                "Turație Tocător (RPM)",
                UpgradeType.ShredderRpm,
                statBase: 60f, statMult: 28f, statPower: 1.18f,
                costBase: 18f, costMult: 1.38f));

            AddIfMissing(UpgradeDefinition.CreateRuntime(
                "Capacitate Siloz Brut",
                UpgradeType.SiloCapacity,
                statBase: 30f, statMult: 22f, statPower: 1.25f,
                costBase: 22f, costMult: 1.36f));

            AddIfMissing(UpgradeDefinition.CreateRuntime(
                "Lame Paralele Tocător",
                UpgradeType.ShredderBlades,
                statBase: 1f, statMult: 1f, statPower: 1.0f,
                costBase: 180f, costMult: 3.4f, maxLevel: 7, milestoneEvery10: false));

            AddIfMissing(UpgradeDefinition.CreateRuntime(
                "Valoare & Crit Măcinare",
                UpgradeType.ShredValue,
                statBase: 1.0f, statMult: 0.35f, statPower: 1.15f,
                costBase: 45f, costMult: 1.48f));

            AddIfMissing(UpgradeDefinition.CreateRuntime(
                "Nivel Penetrare Inele",
                UpgradeType.PiercingTier,
                statBase: 1f, statMult: 1f, statPower: 1.0f,
                costBase: 250f, costMult: 14.0f, maxLevel: 5, milestoneEvery10: false));

            AddIfMissing(UpgradeDefinition.CreateRuntime(
                "Flotă Drone Recoltoare",
                UpgradeType.DroneCount,
                statBase: 0f, statMult: 1f, statPower: 1.0f,
                costBase: 120f, costMult: 2.35f, maxLevel: 12, milestoneEvery10: false));

            AddIfMissing(UpgradeDefinition.CreateRuntime(
                "Propulsie & Laser Drone",
                UpgradeType.DroneSpeed,
                statBase: 1.0f, statMult: 0.28f, statPower: 1.10f,
                costBase: 160f, costMult: 1.50f, maxLevel: 30, milestoneEvery10: false));

            AddIfMissing(UpgradeDefinition.CreateRuntime(
                "Radar Drone (Inele)",
                UpgradeType.DroneRingReach,
                statBase: 1f, statMult: 1f, statPower: 1.0f,
                costBase: 450f, costMult: 10.0f, maxLevel: 5, milestoneEvery10: false));

            AddIfMissing(UpgradeDefinition.CreateRuntime(
                "Undă de Șoc (Dash AoE)",
                UpgradeType.ShockwaveRadius,
                statBase: 0f, statMult: 1.4f, statPower: 1.0f,
                costBase: 65f, costMult: 1.52f, maxLevel: 12, milestoneEvery10: false));

            AddIfMissing(UpgradeDefinition.CreateRuntime(
                "Relee Extracție Câmp [G]",
                UpgradeType.FieldRelayCount,
                statBase: 0f, statMult: 1f, statPower: 1.0f,
                costBase: 350f, costMult: 3.2f, maxLevel: 6, milestoneEvery10: false));

        }

        private void AddIfMissing(UpgradeDefinition runtimeDef)
        {
            for (int i = 0; i < _allDefinitions.Count; i++)
            {
                if (_allDefinitions[i].upgradeType == runtimeDef.upgradeType)
                {
                    Destroy(runtimeDef);
                    return;
                }
            }
            _runtimeOwnedDefs.Add(runtimeDef);
            _allDefinitions.Add(runtimeDef);
        }

        private static void LocalizeAndRebalanceBaseDef(UpgradeDefinition def)
        {
            switch (def.upgradeType)
            {
                case UpgradeType.Damage:
                    def.title = "Forță Impact (Dash)";
                    def.statBase = 5f;
                    def.statMult = 3.5f;
                    def.statPower = 1.65f;
                    def.costBase = 12f;
                    def.costMult = 1.38f;
                    break;
                case UpgradeType.DashDistance:
                    def.title = "Propulsie Dash";
                    def.statBase = 20f;
                    def.statMult = 5.5f;
                    def.statPower = 1.15f;
                    def.costBase = 20f;
                    def.costMult = 1.42f;
                    def.maxLevel = 30;
                    def.grantMilestoneEvery10 = false;
                    break;
                case UpgradeType.MoveSpeed:
                    def.title = "Viteză Deplasare";
                    def.statBase = 8f;
                    def.statMult = 1.6f;
                    def.statPower = 1.12f;
                    def.costBase = 16f;
                    def.costMult = 1.38f;
                    def.maxLevel = 35;
                    def.grantMilestoneEvery10 = false;
                    break;
                case UpgradeType.InventorySpace:
                    def.title = "Capacitate Rucsac (Sloturi)";
                    def.statBase = Mathf.Max(6f, def.statBase);
                    def.costBase = 15f;
                    def.costMult = 1.36f;
                    break;
                case UpgradeType.WoodPerTree:
                    def.title = "Randament Recoltare (Cantitate)";
                    def.statBase = Mathf.Max(2f, def.statBase);
                    def.statMult = Mathf.Max(1.5f, def.statMult);
                    def.statPower = 1.15f;
                    def.costBase = 24f;
                    def.costMult = 1.42f;
                    break;
            }
        }

        private void RefreshCache()
        {
            EnsureCatalogBuilt();
            Damage = Mathf.Max(1f, GetStatValue(UpgradeType.Damage));
            DashDistance = Mathf.Max(8f, GetStatValue(UpgradeType.DashDistance));
            MoveSpeed = Mathf.Max(5f, GetStatValue(UpgradeType.MoveSpeed));
            InventorySpace = Mathf.Max(5f, GetStatValue(UpgradeType.InventorySpace));
            WoodPerTree = Mathf.Max(1f, GetStatValue(UpgradeType.WoodPerTree));

            VacuumRange = Mathf.Max(8f, GetStatValue(UpgradeType.VacuumRange));
            VacuumForceMultiplier = Mathf.Max(1f, GetStatValue(UpgradeType.VacuumForce));
            ShredderRpm = Mathf.Max(60f, GetStatValue(UpgradeType.ShredderRpm));
            SiloCapacity = Mathf.Max(30f, GetStatValue(UpgradeType.SiloCapacity));
            ShredderBlades = Mathf.Max(1f, GetStatValue(UpgradeType.ShredderBlades));
            ShredValueMultiplier = Mathf.Max(1f, GetStatValue(UpgradeType.ShredValue));

            int valLvl = GetLevel(UpgradeType.ShredValue);
            ShredCritChance = Mathf.Clamp(0.05f + valLvl * 0.015f, 0.05f, 0.55f);
            PiercingTier = Mathf.Max(1, 1 + GetLevel(UpgradeType.PiercingTier));

            DroneCount = Mathf.Clamp(GetLevel(UpgradeType.DroneCount), 0, 12);
            DroneSpeedMultiplier = Mathf.Max(1f, GetStatValue(UpgradeType.DroneSpeed));
            DroneRingReach = Mathf.Clamp(1 + GetLevel(UpgradeType.DroneRingReach), 1, BiomeRingCatalog.RingCount);
            ShockwaveRadius = Mathf.Max(0f, GetStatValue(UpgradeType.ShockwaveRadius));
            FieldRelayCount = Mathf.Clamp(GetLevel(UpgradeType.FieldRelayCount), 0, 6);
        }

        public int GetLevel(UpgradeType type) =>
            _levels.TryGetValue(type, out int lvl) ? lvl : 0;

        public bool IsMaxed(UpgradeDefinition def)
        {
            if (def == null) return true;
            int lvl = GetLevel(def.upgradeType);
            if (def.upgradeType == UpgradeType.WinGame) return lvl > 0;
            return def.maxLevel > 0 && lvl >= def.maxLevel;
        }

        public float GetStatValue(UpgradeType type)
        {
            var def = GetDefinition(type);
            return def == null ? 0f : def.GetStatValue(GetLevel(type));
        }

        public UpgradeDefinition GetDefinition(UpgradeType type)
        {
            EnsureCatalogBuilt();
            for (int i = 0; i < _allDefinitions.Count; i++)
                if (_allDefinitions[i] != null && _allDefinitions[i].upgradeType == type)
                    return _allDefinitions[i];
            return null;
        }

        internal static BigDouble CopperPriceMultiplier(UpgradeType type, int level)
        {
            if (ForestExpedition.Instance == null || !ForestExpedition.Instance.CopperUnlocked) return BigDouble.One;
            int threshold = type switch
            {
                UpgradeType.Damage or UpgradeType.WoodPerTree or UpgradeType.InventorySpace => WorkshopCap(type, 3),
                UpgradeType.ShockwaveRadius => 3,
                _ => int.MaxValue
            };
            if (threshold == int.MaxValue || level < threshold) return BigDouble.One;
            return 3d * BigDouble.Pow(1.18, Mathf.Min(level - threshold, 10));
        }

        // Workshop tiers: expedition start, repaired drone, first root, second root.
        private static int WorkshopCap(UpgradeType type, int tier) => type switch
        {
            UpgradeType.ShredderRpm => 2 + tier,
            UpgradeType.ShredderBlades => tier == 3 && ForestExpedition.Instance != null &&
                ForestExpedition.Instance.LoggingCampBuilt ? 2 : tier >= 2 ? 1 : 0,
            UpgradeType.DroneCount => Mathf.Max(1, tier),
            UpgradeType.DroneSpeed or UpgradeType.DroneRingReach => tier == 0 ? 0 : int.MaxValue,
            UpgradeType.Damage => tier == 0 ? 3 : 2 + 2 * tier,
            UpgradeType.WoodPerTree or UpgradeType.InventorySpace or UpgradeType.MoveSpeed => 2 + tier,
            UpgradeType.ShredValue => Mathf.Max(2, 1 + tier),
            UpgradeType.WinGame => 0,
            _ => int.MaxValue
        };

        public string GetExpeditionLock(UpgradeType type) => GetExpeditionLock(type, GetLevel(type));

        public string GetExpeditionLock(UpgradeType type, int level)
        {
            var expedition = ForestExpedition.Instance;
            if (expedition == null) return null;
            if (type == UpgradeType.DroneCount && level == 0 && !expedition.CanRepairDrone)
            {
                if (expedition.Stage != ForestStage.AtBase) return "Adu șasiul la bază";
                return expedition.NeedsBiomass ? "Încarcă motorul" : "Vino la atelier";
            }
            if (type == UpgradeType.PiercingTier && !expedition.CopperUnlocked)
                return "Doboară Colosul";
            if (type == UpgradeType.PiercingTier && CopperExpedition.Instance != null && !CopperExpedition.Instance.GoldUnlocked)
                return "Deschide Monolitul de Cupru";
            if (type == UpgradeType.PiercingTier && GoldExpedition.Instance != null && !GoldExpedition.Instance.CrystalUnlocked)
                return "Deschide Obeliscul Aurifer";
            if (type == UpgradeType.PiercingTier && CrystalExpedition.Instance != null && !CrystalExpedition.Instance.MeteoriteUnlocked)
                return "Învinge Hidra Prismatică";
            if (!expedition.WorkshopLimited) return null;
            int tier = expedition.Stage < ForestStage.Repaired ? 0 : 1 + expedition.SeveredRoots;
            if (level < WorkshopCap(type, tier)) return null;
            for (int next = tier + 1; next <= 3; next++)
            {
                if (level >= WorkshopCap(type, next)) continue;
                return next switch
                {
                    1 => "Repară drona",
                    2 => "Taie rădăcina 1",
                    _ => "Taie rădăcina 2"
                };
            }
            return "Doboară Colosul";
        }

        public bool IsDroneRepair(UpgradeType type) =>
            type == UpgradeType.DroneCount && GetLevel(type) == 0 &&
            ForestExpedition.Instance != null && ForestExpedition.Instance.Stage == ForestStage.AtBase;

        public void UnlockCopper() => GrantPiercingLevel(1);
        public void UnlockGold() => GrantPiercingLevel(2);
        public void UnlockCrystal() => GrantPiercingLevel(3);
        public void UnlockMeteorite() => GrantPiercingLevel(4);

        private void GrantPiercingLevel(int level)
        {
            if (GetLevel(UpgradeType.PiercingTier) >= level) return;
            _levels[UpgradeType.PiercingTier] = level;
            RefreshCache();
            onUpgradesChanged?.Invoke();
        }

        public void TryPurchaseUpgrade(UpgradeType type, int count = 1)
        {
            var def = GetDefinition(type);
            if (def == null) return;

            int bought = 0;
            bool repairing = IsDroneRepair(type);
            int maxIterations = repairing ? 1 : Mathf.Clamp(count, 1, 250);

            for (int i = 0; i < maxIterations; i++)
            {
                if (IsMaxed(def) || GetExpeditionLock(type) != null) break;

                int level = GetLevel(type);
                BigDouble cost = def.GetCostBig(level);

                bool paid = EconomyManager.Instance != null
                    ? EconomyManager.Instance.TrySpendCredits(cost)
                    : (_base != null && _base.TrySpendWood(cost.ToIntSafe()));

                if (!paid) break;

                _levels[type] = level + 1;
                bought++;

            }

            if (bought > 0)
            {
                ProceduralAudioBank.PlayBuySuccess();
                RefreshCache();
                if (repairing)
                    ForestExpedition.Instance.OnDronePurchased();
                onUpgradesChanged?.Invoke();
            }
        }

        public void CollectSavedLevels(List<SavedNodeLevel> targetList)
        {
            if (targetList == null) return;
            targetList.Clear();
            foreach (var kvp in _levels)
            {
                if (kvp.Value > 0)
                    targetList.Add(new SavedNodeLevel { id = (int)kvp.Key, level = kvp.Value });
            }
        }

        public void ApplySavedLevels(List<SavedNodeLevel> saved)
        {
            _levels.Clear();
            if (saved != null)
            {
                for (int i = 0; i < saved.Count; i++)
                {
                    if (Enum.IsDefined(typeof(UpgradeType), saved[i].id) && saved[i].level > 0)
                        _levels[(UpgradeType)saved[i].id] = saved[i].level;
                }
            }

            RefreshCache();
            onUpgradesChanged?.Invoke();
        }

        public void ResetAllLevels()
        {
            var forest = ForestExpedition.Instance;
            int keepDrones = forest != null && (forest.LoggingCampBuilt || forest.CopperUnlocked)
                ? Mathf.Min(GetLevel(UpgradeType.DroneCount), forest.LoggingCampBuilt ? 2 : 1) : 0;
            _levels.Clear();
            if (keepDrones > 0)
                _levels[UpgradeType.DroneCount] = keepDrones;
            if (CrystalExpedition.Instance != null && CrystalExpedition.Instance.MeteoriteUnlocked)
                _levels[UpgradeType.PiercingTier] = 4;
            else if (GoldExpedition.Instance != null && GoldExpedition.Instance.CrystalUnlocked)
                _levels[UpgradeType.PiercingTier] = 3;
            else if (CopperExpedition.Instance != null && CopperExpedition.Instance.GoldUnlocked)
                _levels[UpgradeType.PiercingTier] = 2;
            else if (ForestExpedition.Instance != null && ForestExpedition.Instance.CopperUnlocked)
                _levels[UpgradeType.PiercingTier] = 1;
            RefreshCache();
            onUpgradesChanged?.Invoke();
        }
    }
}
