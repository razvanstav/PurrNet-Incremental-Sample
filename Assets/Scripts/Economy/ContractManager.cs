using System;
using UnityEngine;

namespace ProgressiveSample
{
    public enum ContractGoalType
    {
        HarvestNodes = 0,
        EarnCreditsRun = 1,
        UnlockPiercingTier = 2,
        DeployDrones = 3,
        SmashGoldenMeteors = 4,
        CraftAlloys = 5,
        CompletePrestige = 6
    }

    public readonly struct ContractInfo
    {
        public readonly string TitleRO;
        public readonly ContractGoalType GoalType;
        public readonly double TargetValue;
        public readonly double RewardCredits;
        public readonly int RewardJc;

        public ContractInfo(string titleRO, ContractGoalType goalType, double targetValue, double rewardCredits, int rewardJc)
        {
            TitleRO = titleRO;
            GoalType = goalType;
            TargetValue = targetValue;
            RewardCredits = rewardCredits;
            RewardJc = rewardJc;
        }
    }

    /// <summary>
    /// Counter-Strike style sequential Tactical Contracts (Misiuni):
    /// Gives crisp, 1-line objectives with automatic Credits + JC payouts,
    /// transitioning into infinite scaling contracts once all curated milestones are cleared.
    /// </summary>
    public class ContractManager : MonoBehaviour
    {
        public static ContractManager Instance { get; private set; }

        private static readonly ContractInfo[] CuratedContracts =
        {
            new("Recoltează 5 noduri",            ContractGoalType.HarvestNodes,       5,       35,      1),
            new("Câștigă 150 Cr",                 ContractGoalType.EarnCreditsRun,     150,     75,      1),
            new("Recoltează 15 noduri",           ContractGoalType.HarvestNodes,       15,      140,     1),
            new("Pune în funcțiune prima dronă",  ContractGoalType.DeployDrones,       1,       220,     2),
            new("Obține perforare T2",            ContractGoalType.UnlockPiercingTier, 2,       450,     2),
            new("Sparge 1 Meteorit de Aur",       ContractGoalType.SmashGoldenMeteors, 1,       800,     3),
            new("Câștigă 5.000 Cr",               ContractGoalType.EarnCreditsRun,     5000,    1800,    3),
            new("Obține perforare T3",            ContractGoalType.UnlockPiercingTier, 3,       4500,    4),
            new("Produce 5 Aliaje [R → 4]",       ContractGoalType.CraftAlloys,        5,       9000,    4),
            new("Lansează 1 Franciză [R]",        ContractGoalType.CompletePrestige,   1,       25000,   6)
        };

        private int _contractIndex;
        private long _nodesHarvested;
        private long _meteorsSmashed;
        private float _checkTimer;

        public int CompletedCount => _contractIndex;
        public long NodesHarvested => _nodesHarvested;
        public long MeteorsSmashed => _meteorsSmashed;

        public event Action<ContractInfo> OnContractCompleted;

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

        public void NotifyNodeHarvested(bool wasGoldenMeteor)
        {
            _nodesHarvested++;
            if (wasGoldenMeteor)
                _meteorsSmashed++;
            CheckCompletion();
        }

        private void Update()
        {
            _checkTimer -= Time.unscaledDeltaTime;
            if (_checkTimer <= 0f)
            {
                _checkTimer = 0.25f;
                CheckCompletion();
            }
        }

        public ContractInfo GetCurrentContract()
        {
            if (_contractIndex < CuratedContracts.Length)
                return CuratedContracts[_contractIndex];

            // Infinite tactical contracts after curated chain
            int extra = _contractIndex - CuratedContracts.Length;
            int pattern = extra % 3;
            int cycle = extra / 3 + 1;

            if (pattern == 0)
            {
                double target = 25 + cycle * 20;
                double cr = 2500.0 * Math.Pow(2.2, Math.Min(cycle, 25));
                return new ContractInfo($"Recoltează {target:F0} noduri", ContractGoalType.HarvestNodes, target, cr, 2 + Math.Min(cycle, 5));
            }

            if (pattern == 1)
            {
                double target = 1 + cycle;
                double cr = 4000.0 * Math.Pow(2.4, Math.Min(cycle, 25));
                return new ContractInfo($"Sparge {target:F0} Meteoriți Aur", ContractGoalType.SmashGoldenMeteors, target, cr, 3 + Math.Min(cycle, 6));
            }

            double alloysTarget = 10 + cycle * 10;
            double alloyCr = 6000.0 * Math.Pow(2.5, Math.Min(cycle, 25));
            return new ContractInfo($"Produce {alloysTarget:F0} Aliaje", ContractGoalType.CraftAlloys, alloysTarget, alloyCr, 3 + Math.Min(cycle, 6));
        }

        public double GetCurrentProgress(ContractInfo contract)
        {
            return contract.GoalType switch
            {
                ContractGoalType.HarvestNodes => _nodesHarvested,
                ContractGoalType.EarnCreditsRun => EconomyManager.Instance != null ? EconomyManager.Instance.TotalCreditsRun.ToDouble() : 0.0,
                ContractGoalType.UnlockPiercingTier => PlayerUpgrades.PiercingTier,
                ContractGoalType.DeployDrones => PlayerUpgrades.DroneCount,
                ContractGoalType.SmashGoldenMeteors => _meteorsSmashed,
                ContractGoalType.CraftAlloys => AlloyRefineryController.Instance != null ? AlloyRefineryController.Instance.TotalAlloysCrafted : 0.0,
                ContractGoalType.CompletePrestige => PrestigeManager.Instance != null ? PrestigeManager.Instance.PrestigeCount : 0.0,
                _ => 0.0
            };
        }

        public string GetCompactHudLine()
        {
            var c = GetCurrentContract();
            double prog = Math.Min(c.TargetValue, GetCurrentProgress(c));

            string progStr = c.TargetValue >= 1000.0
                ? $"{new BigDouble(prog).Format()}/{new BigDouble(c.TargetValue).Format()}"
                : $"{Math.Floor(prog):F0}/{c.TargetValue:F0}";

            BigDouble multiplier = EconomyManager.Instance ? EconomyManager.Instance.PrestigeGlobalMultiplierBig : BigDouble.One;
            string rewardStr = $"+{(new BigDouble(c.RewardCredits) * multiplier).Format()} Cr";
            if (c.RewardJc > 0) rewardStr += $", +{c.RewardJc} JC";

            return $"{c.TitleRO}   <color=#ABD9BD>{progStr}</color>\n" +
                   $"<size=93%><color=#D3CBBC>Contract opțional   ·   {rewardStr}</color></size>";
        }

        private void CheckCompletion()
        {
            if (EconomyManager.Instance == null) return;

            // Allow at most 1 completion per tick so multi-milestone loads feel clear and non-spammy
            var c = GetCurrentContract();
            if (GetCurrentProgress(c) < c.TargetValue - 0.001)
                return;

            _contractIndex++;

            BigDouble rewardCr = new BigDouble(c.RewardCredits) * EconomyManager.Instance.PrestigeGlobalMultiplierBig;
            if (rewardCr > BigDouble.Zero)
                EconomyManager.Instance.AddCredits(rewardCr, countAsIncome: false);
            if (c.RewardJc > 0)
                EconomyManager.Instance.AddResearchTokens(c.RewardJc);

            ProceduralAudioBank.PlayContractComplete();
            OnContractCompleted?.Invoke(c);
        }

        public void LoadState(int completedIndex, long nodesHarvested, long meteorsSmashed)
        {
            _contractIndex = Math.Max(0, completedIndex);
            _nodesHarvested = Math.Max(0L, nodesHarvested);
            _meteorsSmashed = Math.Max(0L, meteorsSmashed);
        }

        public void ResetState()
        {
            _contractIndex = 0;
            _nodesHarvested = 0;
            _meteorsSmashed = 0;
        }
    }
}
