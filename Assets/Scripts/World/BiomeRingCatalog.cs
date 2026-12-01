using UnityEngine;

namespace ProgressiveSample
{
    public readonly struct BiomeRingInfo
    {
        public readonly int RingNumber; // 1..6
        public readonly ResourceType ResourceType;
        public readonly string BiomeNameRO;
        public readonly float InnerRadius;
        public readonly float OuterRadius;
        public readonly int NodeMaxHealth;
        public readonly int RequiredPiercingTier;
        public readonly double YieldMultiplier;
        public readonly float MinSpacing;
        public readonly Color GroundTint;
        public readonly Color FrontierGlowColor;

        public BiomeRingInfo(
            int ringNumber,
            ResourceType resourceType,
            string biomeNameRO,
            float innerRadius,
            float outerRadius,
            int nodeMaxHealth,
            int requiredPiercingTier,
            double yieldMultiplier,
            float minSpacing,
            Color groundTint,
            Color frontierGlowColor)
        {
            RingNumber = ringNumber;
            ResourceType = resourceType;
            BiomeNameRO = biomeNameRO;
            InnerRadius = innerRadius;
            OuterRadius = outerRadius;
            NodeMaxHealth = nodeMaxHealth;
            RequiredPiercingTier = requiredPiercingTier;
            YieldMultiplier = yieldMultiplier;
            MinSpacing = minSpacing;
            GroundTint = groundTint;
            FrontierGlowColor = frontierGlowColor;
        }
    }

    /// <summary>
    /// Defines the 6 concentric planetary biome rings radiating from the central Mega-Shredder Base
    /// across a massive 5 km diameter world (2,500 m radius).
    /// </summary>
    public static class BiomeRingCatalog
    {
        public const int RingCount = 6;
        public const float TransitionBlendWidth = 18f;
        public const float WorldOuterRadius = 2500f;
        public const float PlayerBoundaryRadius = 2520f;

        internal static int AccessibleRing
        {
            get
            {
                if (ForestExpedition.Instance != null && !ForestExpedition.Instance.CopperUnlocked) return 1;
                if (CopperExpedition.Instance != null && !CopperExpedition.Instance.GoldUnlocked) return 2;
                if (GoldExpedition.Instance != null && !GoldExpedition.Instance.CrystalUnlocked) return 3;
                if (CrystalExpedition.Instance != null && !CrystalExpedition.Instance.MeteoriteUnlocked) return 4;
                if (CoreExpedition.Instance != null && PlayerUpgrades.PiercingTier < Rings[^1].RequiredPiercingTier) return 5;
                return RingCount;
            }
        }

        public static float AccessibleRadius
        {
            get
            {
                int ring = AccessibleRing;
                return ring == RingCount ? PlayerBoundaryRadius : Rings[ring - 1].OuterRadius;
            }
        }

        private static readonly BiomeRingInfo[] Rings =
        {
            new(
                ringNumber: 1,
                resourceType: ResourceType.Wood,
                biomeNameRO: "Codrul de Biomasă",
                innerRadius: 0f,
                outerRadius: 160f,
                nodeMaxHealth: 10,
                requiredPiercingTier: 1,
                yieldMultiplier: 1.0,
                minSpacing: 2.6f,
                groundTint: new Color(0.24f, 0.44f, 0.22f),
                frontierGlowColor: new Color(0.32f, 0.85f, 0.36f)),
            new(
                ringNumber: 2,
                resourceType: ResourceType.Copper,
                biomeNameRO: "Cariera de Calcar & Cupru",
                innerRadius: 160f,
                outerRadius: 380f,
                nodeMaxHealth: 65,
                requiredPiercingTier: 2,
                yieldMultiplier: 1.4,
                minSpacing: 3.1f,
                groundTint: new Color(0.49f, 0.35f, 0.25f),
                frontierGlowColor: new Color(0.95f, 0.52f, 0.20f)),
            new(
                ringNumber: 3,
                resourceType: ResourceType.Gold,
                biomeNameRO: "Seifurile Aurifere",
                innerRadius: 380f,
                outerRadius: 680f,
                nodeMaxHealth: 420,
                requiredPiercingTier: 3,
                yieldMultiplier: 1.85,
                minSpacing: 3.4f,
                groundTint: new Color(0.56f, 0.47f, 0.24f),
                frontierGlowColor: new Color(1.00f, 0.84f, 0.20f)),
            new(
                ringNumber: 4,
                resourceType: ResourceType.Crystal,
                biomeNameRO: "Cavernele de Cristal Neon",
                innerRadius: 680f,
                outerRadius: 1080f,
                nodeMaxHealth: 650,
                requiredPiercingTier: 4,
                yieldMultiplier: 2.4,
                minSpacing: 3.6f,
                groundTint: new Color(0.14f, 0.26f, 0.36f),
                frontierGlowColor: new Color(0.16f, 0.92f, 1.00f)),
            new(
                ringNumber: 5,
                resourceType: ResourceType.Meteorite,
                biomeNameRO: "Centura de Impact Obsidian",
                innerRadius: 1080f,
                outerRadius: 1600f,
                nodeMaxHealth: 2400,
                requiredPiercingTier: 5,
                yieldMultiplier: 3.2,
                minSpacing: 4.0f,
                groundTint: new Color(0.18f, 0.14f, 0.22f),
                frontierGlowColor: new Color(1.00f, 0.34f, 0.12f)),
            new(
                ringNumber: 6,
                resourceType: ResourceType.CoreMatter,
                biomeNameRO: "Miezul Planetar Cuantic",
                innerRadius: 1600f,
                outerRadius: WorldOuterRadius,
                nodeMaxHealth: 9500,
                requiredPiercingTier: 6,
                yieldMultiplier: 5.0,
                minSpacing: 4.4f,
                groundTint: new Color(0.22f, 0.10f, 0.34f),
                frontierGlowColor: new Color(0.82f, 0.30f, 1.00f))
        };

        /// <summary>
        /// Normalized 0..1 progress from a ring's inner border toward its outer frontier.
        /// Deeper exploration rewards larger nodes and significantly richer yields.
        /// </summary>
        public static float GetDepthProgress(BiomeRingInfo ring, float distanceFromCenter)
        {
            float effectiveInner = ring.RingNumber == 1 ? 14f : ring.InnerRadius;
            float span = Mathf.Max(1f, ring.OuterRadius - effectiveInner);
            return Mathf.Clamp01((distanceFromCenter - effectiveInner) / span);
        }

        public static double GetDepthYieldMultiplier(BiomeRingInfo ring, float distanceFromCenter)
        {
            float depth = GetDepthProgress(ring, distanceFromCenter);
            return 1.0 + depth * 1.5; // x1.0 near inner edge -> x2.5 near outer edge
        }

        public static float GetDepthHealthMultiplier(BiomeRingInfo ring, float distanceFromCenter)
        {
            float depth = GetDepthProgress(ring, distanceFromCenter);
            if (ring.ResourceType == ResourceType.Copper)
                return 1f + 10f * depth;
            if (ring.ResourceType == ResourceType.Gold)
                return 1f + 5f * depth;
            if (ring.ResourceType == ResourceType.Crystal)
                return 1f + 4f * depth;
            return 1.0f + depth * 1.0f; // x1.0 -> x2.0
        }

        public static float GetDepthScaleMultiplier(BiomeRingInfo ring, float distanceFromCenter)
        {
            float depth = GetDepthProgress(ring, distanceFromCenter);
            return 0.92f + depth * 0.68f; // 0.92x -> 1.60x
        }

        public static string FormatDistanceRO(float meters)
        {
            if (meters >= 1000f)
                return $"{meters / 1000f:F2}km";
            return $"{Mathf.RoundToInt(meters)}m";
        }

        public static BiomeRingInfo GetByIndex(int zeroBasedIndex)
        {
            return Rings[Mathf.Clamp(zeroBasedIndex, 0, Rings.Length - 1)];
        }

        public static BiomeRingInfo GetByResource(ResourceType type)
        {
            return GetByIndex((int)type);
        }

        public static BiomeRingInfo GetAtDistance(float distanceFromCenter)
        {
            float d = Mathf.Max(0f, distanceFromCenter);
            for (int i = 0; i < Rings.Length - 1; i++)
            {
                if (d < Rings[i].OuterRadius)
                    return Rings[i];
            }
            return Rings[^1];
        }

        public static BiomeRingInfo GetAtPosition(Vector3 position)
        {
            var center = ProceduralWorldRings.Instance ? ProceduralWorldRings.Instance.WorldCenter : Vector3.zero;
            return GetAtDistance(new Vector2(position.x - center.x, position.z - center.z).magnitude);
        }

        /// <summary>
        /// Selects which ring's resource spawns at a given radial distance, allowing a smooth
        /// organic blend right across frontier borders.
        /// </summary>
        public static BiomeRingInfo SampleSpawnRing(float distanceFromCenter, float random01)
        {
            float d = Mathf.Max(0f, distanceFromCenter);
            for (int i = 0; i < Rings.Length - 1; i++)
            {
                float border = Rings[i].OuterRadius;
                if (d < border - TransitionBlendWidth)
                    return Rings[i];

                if (d < border + TransitionBlendWidth)
                {
                    float t = Mathf.InverseLerp(border - TransitionBlendWidth, border + TransitionBlendWidth, d);
                    return random01 < t ? Rings[i + 1] : Rings[i];
                }
            }

            return Rings[^1];
        }

        public static string GetCardinalDirectionRO(Vector3 fromWorldPos, Vector3 toTargetPos)
        {
            Vector2 delta = new(toTargetPos.x - fromWorldPos.x, toTargetPos.z - fromWorldPos.z);
            if (delta.sqrMagnitude < 4f) return "ACASĂ";

            float angle = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg; // 0 = N (+Z), 90 = E (+X)
            if (angle < 0f) angle += 360f;

            int sector = Mathf.RoundToInt(angle / 45f) % 8;
            return sector switch
            {
                0 => "N",
                1 => "NE",
                2 => "E",
                3 => "SE",
                4 => "S",
                5 => "SV",
                6 => "V",
                7 => "NV",
                _ => "N"
            };
        }
    }
}
