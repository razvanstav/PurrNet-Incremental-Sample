using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProgressiveSample
{
    public enum ResearchId
    {
        CoolingTurbines = 0,
        CriticalCatalyst = 1,
        DroneOverdrive = 2,
        AlloySmelterTech = 3,
        MarketInsider = 4,
        ShareholderSynergy = 5,
        ShockwaveResonance = 6,
        CoreMastery = 7
    }

    public readonly struct ResearchDefinition
    {
        public readonly ResearchId Id;
        public readonly string TitleRO;
        public readonly string DescriptionRO;
        public readonly int MaxLevel;
        public readonly int[] CostsJc;

        public ResearchDefinition(ResearchId id, string titleRO, string descriptionRO, int[] costsJc)
        {
            Id = id;
            TitleRO = titleRO;
            DescriptionRO = descriptionRO;
            CostsJc = costsJc;
            MaxLevel = costsJc.Length;
        }
    }

    /// <summary>
    /// Permanent Research Tech Tree funded by Research Tokens (JC).
    /// Research levels survive Franchise Prestige resets!
    /// </summary>
    public class ResearchManager : MonoBehaviour
    {
        public static ResearchManager Instance { get; private set; }

        private static readonly ResearchDefinition[] Catalog =
        {
            new(
                ResearchId.CoolingTurbines,
                "Turbine Criogenice",
                "-14% încălzire Overclock și +22% răcire per nivel",
                new[] { 2, 5, 12, 28, 60 }),
            new(
                ResearchId.CriticalCatalyst,
                "Catalizator Critic",
                "+1.5x multiplicator Crit măcinare și +3% șansă JC per nivel",
                new[] { 3, 7, 16, 35, 75 }),
            new(
                ResearchId.DroneOverdrive,
                "AI Neural Drone",
                "+25% viteză zbor și capacitate cargo pentru toate dronele",
                new[] { 4, 10, 22, 48, 100 }),
            new(
                ResearchId.AlloySmelterTech,
                "Cuptor Industrial de Aliaje",
                "Deblochează & accelerează Rafinăria Automată de Aliaje (+65%..+250% valoare)",
                new[] { 3, 8, 18, 40, 90 }),
            new(
                ResearchId.MarketInsider,
                "Algoritm Bursier",
                "+15% bonus suplimentar la valurile BOOM de pe Bursă",
                new[] { 3, 8, 18, 42, 95 }),
            new(
                ResearchId.ShareholderSynergy,
                "Sinergie Franciză (AC)",
                "+6% venit global per Acțiune Corporativă (AC) per nivel",
                new[] { 5, 14, 32, 70, 150 }),
            new(
                ResearchId.ShockwaveResonance,
                "Rezonanță Undă Șoc",
                $"+25% rază și +20% din impact la loviturile secundare pe nivel. La copaci, raza ajunge până la {PlayerDash.MaxWoodShockRadius:0} m.",
                new[] { 4, 10, 24, 52, 115 }),
            new(
                ResearchId.CoreMastery,
                "Măiestrie Miez & Relee",
                "+35% Fragmente Miez (FM) la Ascensiune & +20% rază Relee per nivel",
                new[] { 6, 16, 38, 85, 180 })
        };

        private readonly int[] _levels = new int[Catalog.Length];

        // Cached static multipliers for fast O(1) reads across all systems
        public static float OverclockHeatRateMult { get; private set; } = 1f;
        public static float OverclockCoolRateMult { get; private set; } = 1f;
        public static double CritDamageMultiplier { get; private set; } = 5.0;
        public static float JcDropChanceOnCrit { get; private set; } = 0.12f;
        public static float DroneResearchMultiplier { get; private set; } = 1f;
        public static int AlloyRefineryLevel { get; private set; } = 0;
        public static float MarketBoomBonusMultiplier { get; private set; } = 1f;
        public static double ShareBonusPerAc { get; private set; } = 0.10;
        public static float ShockwaveRadiusMultiplier { get; private set; } = 1f;
        public static float ShockwaveDamageMultiplier { get; private set; } = 0.70f;
        public static double CoreShardGainMultiplier { get; private set; } = 1.0;
        public static float RelayRangeMultiplier { get; private set; } = 1f;

        public static IReadOnlyList<ResearchDefinition> Definitions => Catalog;
        public event Action OnResearchChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
            ResetCachedMultipliers();
        }

        private static void ResetCachedMultipliers()
        {
            OverclockHeatRateMult = 1f;
            OverclockCoolRateMult = 1f;
            CritDamageMultiplier = 5.0;
            JcDropChanceOnCrit = 0.12f;
            DroneResearchMultiplier = 1f;
            AlloyRefineryLevel = 0;
            MarketBoomBonusMultiplier = 1f;
            ShareBonusPerAc = 0.10;
            ShockwaveRadiusMultiplier = 1f;
            ShockwaveDamageMultiplier = 0.70f;
            CoreShardGainMultiplier = 1.0;
            RelayRangeMultiplier = 1f;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            RefreshMultipliers();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public int GetLevel(ResearchId id)
        {
            int idx = Mathf.Clamp((int)id, 0, _levels.Length - 1);
            return _levels[idx];
        }

        public bool IsMaxed(ResearchId id)
        {
            int idx = Mathf.Clamp((int)id, 0, Catalog.Length - 1);
            return _levels[idx] >= Catalog[idx].MaxLevel;
        }

        public long GetNextCostJc(ResearchId id)
        {
            int idx = Mathf.Clamp((int)id, 0, Catalog.Length - 1);
            int lvl = _levels[idx];
            if (lvl >= Catalog[idx].MaxLevel) return 0;
            return Catalog[idx].CostsJc[lvl];
        }

        public bool TryPurchase(ResearchId id)
        {
            if (IsMaxed(id) || EconomyManager.Instance == null)
                return false;

            long cost = GetNextCostJc(id);
            if (!EconomyManager.Instance.TrySpendResearchTokens(cost))
                return false;

            _levels[(int)id]++;
            ProceduralAudioBank.PlayBuySuccess();
            RefreshMultipliers();
            OnResearchChanged?.Invoke();
            return true;
        }

        private void RefreshMultipliers()
        {
            int cool = _levels[(int)ResearchId.CoolingTurbines];
            int crit = _levels[(int)ResearchId.CriticalCatalyst];
            int drone = _levels[(int)ResearchId.DroneOverdrive];
            int alloy = _levels[(int)ResearchId.AlloySmelterTech];
            int market = _levels[(int)ResearchId.MarketInsider];
            int share = _levels[(int)ResearchId.ShareholderSynergy];
            int shock = _levels[(int)ResearchId.ShockwaveResonance];
            int core = _levels[(int)ResearchId.CoreMastery];

            OverclockHeatRateMult = Mathf.Max(0.25f, 1f - cool * 0.14f);
            OverclockCoolRateMult = 1f + cool * 0.22f;
            CritDamageMultiplier = 5.0 + crit * 1.5;
            JcDropChanceOnCrit = Mathf.Clamp(0.12f + crit * 0.03f, 0.12f, 0.45f);
            DroneResearchMultiplier = 1f + drone * 0.25f;
            AlloyRefineryLevel = alloy;
            MarketBoomBonusMultiplier = 1f + market * 0.15f;
            ShareBonusPerAc = 0.10 + share * 0.06;
            ShockwaveRadiusMultiplier = 1f + shock * 0.25f;
            ShockwaveDamageMultiplier = 0.70f + shock * 0.20f;
            CoreShardGainMultiplier = 1.0 + core * 0.35;
            RelayRangeMultiplier = 1f + core * 0.20f;
        }

        public void CollectSavedLevels(List<SavedNodeLevel> target)
        {
            if (target == null) return;
            target.Clear();
            for (int i = 0; i < _levels.Length; i++)
            {
                if (_levels[i] > 0)
                    target.Add(new SavedNodeLevel { id = i, level = _levels[i] });
            }
        }

        public void ApplySavedLevels(List<SavedNodeLevel> saved)
        {
            Array.Clear(_levels, 0, _levels.Length);
            if (saved != null)
            {
                for (int i = 0; i < saved.Count; i++)
                {
                    int id = saved[i].id;
                    if (id >= 0 && id < Catalog.Length)
                        _levels[id] = Mathf.Clamp(saved[i].level, 0, Catalog[id].MaxLevel);
                }
            }

            RefreshMultipliers();
            OnResearchChanged?.Invoke();
        }

        public void ResetAllResearch()
        {
            Array.Clear(_levels, 0, _levels.Length);
            RefreshMultipliers();
            OnResearchChanged?.Invoke();
        }
    }
}
