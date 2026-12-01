using UnityEngine;

namespace ProgressiveSample
{
    public enum UpgradeType
    {
        Damage = 0,
        DashDistance = 1,
        MoveSpeed = 2,
        InventorySpace = 3,
        WoodPerTree = 4,
        WinGame = 5,
        // Extended Phase 1 Solo Incremental Stats
        VacuumRange = 6,
        VacuumForce = 7,
        ShredderRpm = 8,
        SiloCapacity = 9,
        ShredderBlades = 10,
        ShredValue = 11,
        PiercingTier = 12,
        // Phase 3 Autonomous Drone Fleet Stats
        DroneCount = 13,
        DroneSpeed = 14,
        DroneRingReach = 15,
        // Phase 6 Shockwave Cleave & Field Extraction Relays
        ShockwaveRadius = 16,
        FieldRelayCount = 17
    }

    [CreateAssetMenu(menuName = "Upgrades/Upgrade Definition")]
    public class UpgradeDefinition : ScriptableObject
    {
        public string title;
        public UpgradeType upgradeType;

        [Header("Stat  ·  value = statBase + statMult * level ^ statPower")]
        public float statBase;
        public float statMult;
        public float statPower = 1f;

        [Header("Cost  ·  cost = ceil( costBase * costMult ^ level )")]
        public float costBase = 100f;
        public float costMult = 1.5f;

        [Header("Optional Limits & Milestones")]
        public int maxLevel = 0; // 0 = unlimited
        public bool grantMilestoneEvery10 = true;

        public int GetCost(int level) => GetCostBig(level).ToIntSafe();

        public BigDouble GetCostBig(int level)
        {
            BigDouble raw = new BigDouble(costBase) * BigDouble.Pow(costMult, level);
            raw *= PlayerUpgrades.CopperPriceMultiplier(upgradeType, level);
            return raw.Ceiling();
        }

        public float GetStatValue(int level)
        {
            if (maxLevel > 0) level = Mathf.Min(level, maxLevel);
            float raw = statBase + statMult * Mathf.Pow(level, statPower);
            if (grantMilestoneEvery10 && level >= 10 &&
                upgradeType != UpgradeType.WinGame &&
                upgradeType != UpgradeType.PiercingTier &&
                upgradeType != UpgradeType.DroneCount &&
                upgradeType != UpgradeType.DroneRingReach &&
                upgradeType != UpgradeType.FieldRelayCount)
            {
                int milestones = level / 10;
                raw *= Mathf.Pow(1.35f, milestones);
            }
            if (upgradeType == UpgradeType.InventorySpace)
                return (float)System.Math.Min(int.MaxValue, (double)raw + PlayerUpgrades.SiloBagSlots);
            return raw;
        }

        public static UpgradeDefinition CreateRuntime(
            string titleRo,
            UpgradeType type,
            float statBase,
            float statMult,
            float statPower,
            float costBase,
            float costMult,
            int maxLevel = 0,
            bool milestoneEvery10 = true)
        {
            var def = CreateInstance<UpgradeDefinition>();
            def.name = $"RuntimeUpgrade_{type}";
            def.title = titleRo;
            def.upgradeType = type;
            def.statBase = statBase;
            def.statMult = statMult;
            def.statPower = statPower;
            def.costBase = costBase;
            def.costMult = costMult;
            def.maxLevel = maxLevel;
            def.grantMilestoneEvery10 = milestoneEvery10;
            return def;
        }
    }
}
