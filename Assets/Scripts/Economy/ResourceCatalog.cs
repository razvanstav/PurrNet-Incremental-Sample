using UnityEngine;

namespace ProgressiveSample
{
    public enum ResourceType
    {
        Wood = 0,       // Inel 1: Codrul de Biomasa
        Copper = 1,     // Inel 2: Cariera de Calcar & Cupru
        Gold = 2,       // Inel 3: Seifurile Aurifere
        Crystal = 3,    // Inel 4: Cavernele de Cristal Neon
        Meteorite = 4,  // Inel 5: Centura de Impact Obsidian
        CoreMatter = 5  // Inel 6: Miezul Planetar Cuantic
    }

    public enum AlloyType
    {
        DenseBriquette = 0,
        CopperCoil = 1,
        PureBronzeCoin = 2,
        ImperialBullion = 3,
        PhotonicCapacitor = 4,
        OverchargedCell = 5,
        OrbitalTitaniumPlate = 6,
        SingularityCore = 7
    }

    public readonly struct ResourceInfo
    {
        public readonly ResourceType Type;
        public readonly string NameRO;
        public readonly string ShortNameRO;
        public readonly double BaseValueCr;
        public readonly float Weight;
        public readonly int RequiredPiercingTier;
        public readonly int RingIndex;
        public readonly Color PrimaryColor;
        public readonly Color EmissionColor;

        public ResourceInfo(
            ResourceType type,
            string nameRO,
            string shortNameRO,
            double baseValueCr,
            float weight,
            int requiredPiercingTier,
            int ringIndex,
            Color primaryColor,
            Color emissionColor)
        {
            Type = type;
            NameRO = nameRO;
            ShortNameRO = shortNameRO;
            BaseValueCr = baseValueCr;
            Weight = weight;
            RequiredPiercingTier = requiredPiercingTier;
            RingIndex = ringIndex;
            PrimaryColor = primaryColor;
            EmissionColor = emissionColor;
        }
    }

    public static class ResourceCatalog
    {
        public const int ResourceCount = 6;
        public const int AlloyCount = 8;

        private static readonly ResourceInfo[] Resources =
        {
            new(
                ResourceType.Wood,
                "Biomasă Lemnoasă",
                "Lemn",
                2.0,
                1.0f,
                1,
                1,
                new Color(0.58f, 0.37f, 0.20f),
                new Color(0.18f, 0.10f, 0.03f)),
            new(
                ResourceType.Copper,
                "Minereu de Cupru",
                "Cupru",
                32.0,
                2.2f,
                2,
                2,
                new Color(0.85f, 0.46f, 0.22f),
                new Color(0.32f, 0.12f, 0.04f)),
            new(
                ResourceType.Gold,
                "Aur & Monede Antice",
                "Aur",
                650.0,
                1.6f,
                3,
                3,
                new Color(1.00f, 0.82f, 0.18f),
                new Color(0.55f, 0.40f, 0.05f)),
            new(
                ResourceType.Crystal,
                "Cristal Energetic",
                "Cristal",
                15000.0,
                2.0f,
                4,
                4,
                new Color(0.18f, 0.92f, 1.00f),
                new Color(0.10f, 0.70f, 0.95f)),
            new(
                ResourceType.Meteorite,
                "Fragment de Meteorit",
                "Meteorit",
                450000.0,
                4.2f,
                5,
                5,
                new Color(0.32f, 0.25f, 0.42f),
                new Color(0.95f, 0.30f, 0.08f)),
            new(
                ResourceType.CoreMatter,
                "Materie de Miez",
                "Miez",
                25000000.0,
                3.5f,
                6,
                6,
                new Color(0.75f, 0.22f, 1.00f),
                new Color(0.85f, 0.35f, 1.00f))
        };

        // Compression stack thresholds (keeps physical loot count around 8-14 objects per drop!)
        public static readonly double[] CompressionTierMultipliers =
        {
            1.0,
            10.0,
            100.0,
            2500.0,
            100000.0,
            5000000.0
        };

        public static readonly float[] CompressionTierScales =
        {
            1.00f,
            1.20f,
            1.38f,
            1.56f,
            1.75f,
            1.95f
        };

        public static readonly Color[] CompressionTierRimColors =
        {
            new(0.00f, 0.00f, 0.00f), // Tier 0: natural
            new(0.45f, 0.25f, 0.10f), // Tier 1: bronze glow
            new(0.90f, 0.70f, 0.12f), // Tier 2: golden glow
            new(0.15f, 0.85f, 1.00f), // Tier 3: cyan crystal glow
            new(0.85f, 0.20f, 1.00f), // Tier 4: plasma violet glow
            new(1.00f, 0.95f, 0.55f)  // Tier 5: solar singularity glow
        };

        public static ResourceInfo Get(ResourceType type)
        {
            int idx = Mathf.Clamp((int)type, 0, Resources.Length - 1);
            if (ForestArtStyle.Detailed)
            {
                if (type == ResourceType.Crystal) return Amethyst;
                if (type == ResourceType.CoreMatter) return ConfinedCore;
            }
            return Resources[idx];
        }

        private static readonly ResourceInfo Amethyst = WithPigment(ResourceType.Crystal,
            new Color(.73f, .52f, .95f), new Color(.48f, .29f, .76f));
        private static readonly ResourceInfo ConfinedCore = WithPigment(ResourceType.CoreMatter,
            new Color(.24f, .88f, .86f), new Color(.12f, .73f, .76f));

        private static ResourceInfo WithPigment(ResourceType type, Color pigment, Color glow)
        {
            var r = Resources[(int)type];
            return new ResourceInfo(type, r.NameRO, r.ShortNameRO, r.BaseValueCr, r.Weight,
                r.RequiredPiercingTier, r.RingIndex, pigment, glow);
        }
    }
}
