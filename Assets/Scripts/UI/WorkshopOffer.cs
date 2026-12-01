using UnityEngine;

namespace ProgressiveSample
{
    // Both shop layouts quote the same purchase the controller will attempt.
    internal readonly struct WorkshopOffer
    {
        public readonly string Level;
        public readonly string Effect;
        public readonly string Price;
        public readonly bool CanBuy;
        public readonly bool HasMission;

        private WorkshopOffer(string level, string effect, string price, bool canBuy = false, bool hasMission = false)
        {
            Level = level;
            Effect = effect;
            Price = price;
            CanBuy = canBuy;
            HasMission = hasMission;
        }

        public static WorkshopOffer Read(PlayerUpgrades upgrades, UpgradeDefinition def, BigDouble credits)
        {
            var type = def.upgradeType;
            int level = upgrades.GetLevel(type);
            int shown = def.maxLevel > 0 ? Mathf.Min(level, def.maxLevel) : level;
            float current = def.GetStatValue(shown);
            bool piercing = type == UpgradeType.PiercingTier;
            string rank = piercing ? $"Perforare T{Mathf.RoundToInt(current)}/{BiomeRingCatalog.RingCount}" :
                def.maxLevel > 0 ? $"Nivel piesă {shown}/{def.maxLevel}" : $"Nivel piesă {shown}";
            if (type == UpgradeType.ShockwaveRadius)
            {
                int targets = PlayerUpgrades.NodesAtShockwaveLevel(shown);
                int nextTargets = PlayerUpgrades.NodesAtShockwaveLevel(shown + 1);
                rank += targets != nextTargets ? $" · {targets} → {nextTargets} ținte" : $" · {targets} ținte";
            }

            if (upgrades.IsMaxed(def))
                return new WorkshopOffer(rank, Value(type, current) + Unit(type), "Maxim");

            BigDouble cost = def.GetCostBig(level);
            string condition = upgrades.GetExpeditionLock(type, level);
            if (condition != null)
            {
                string reward = piercing && level < BiomeRingCatalog.RingCount - 2
                    ? $"Misiunea deschide inelul {Mathf.Min(ExpeditionJournal.UnlockedRing + 1, BiomeRingCatalog.RingCount)}"
                    : $"Apoi {ExpeditionJournal.CreditAmount(cost)} Cr";
                return new WorkshopOffer(rank, WithDetail(condition, reward), "Hartă [K]", hasMission: true);
            }

            bool affordable = credits >= cost;
            int nextLevel = level + 1;
            float next = def.GetStatValue(nextLevel);
            if (type == UpgradeType.SiloCapacity) rank += " · extinde și rucsacul";
            string effect = $"{Value(type, current)} → {Value(type, next)}{Unit(type)}";
            if (!affordable)
                effect = WithDetail(effect, $"Mai ai nevoie de {ExpeditionJournal.CreditAmount(cost - credits.Floor())} Cr");
            else if (def.grantMilestoneEvery10 && nextLevel % 10 == 0)
                effect = WithDetail(effect, "Include bonusul de treaptă");

            string price = piercing || upgrades.IsDroneRepair(type) ? ExpeditionJournal.CreditAmount(cost) : cost.Format();
            return new WorkshopOffer(rank, effect, $"{price} Cr", affordable);
        }

        private static string WithDetail(string text, string detail) =>
            $"{text}\n<size=82%>{detail}</size>";

        private static string Unit(UpgradeType type) => type switch
        {
            UpgradeType.Damage => " daune",
            UpgradeType.InventorySpace => " locuri",
            UpgradeType.DashDistance or UpgradeType.MoveSpeed => " m/s",
            UpgradeType.VacuumRange or UpgradeType.ShockwaveRadius => " m",
            UpgradeType.ShredderRpm => " rpm",
            _ => ""
        };

        private static string Value(UpgradeType type, float value)
        {
            switch (type)
            {
                case UpgradeType.PiercingTier:
                case UpgradeType.DroneRingReach:
                    return $"Inel {Mathf.Clamp(Mathf.RoundToInt(value), 1, BiomeRingCatalog.RingCount)}";
                case UpgradeType.Damage:
                    return Mathf.Max(1, Mathf.RoundToInt(value)).ToString();
                case UpgradeType.InventorySpace:
                    return System.Math.Min(int.MaxValue, System.Math.Round(value)).ToString("0");
                case UpgradeType.ShredValue:
                case UpgradeType.DroneSpeed:
                case UpgradeType.VacuumForce:
                    return $"×{value:0.##}";
                case UpgradeType.ShredderRpm:
                    return value.ToString("0");
                default:
                    return value >= 1000f ? new BigDouble(value).Format() : value.ToString("0.#");
            }
        }
    }
}
