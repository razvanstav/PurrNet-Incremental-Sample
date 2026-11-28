using System;
using PurrNet;
using UnityEngine;

namespace ProgressiveSample
{
    /// <summary>
    /// Franchise Prestige (Rebirth) system: converts run progress into permanent Corporate Shares (AC)
    /// that grant a global multiplicative Credits boost while keeping all Research (JC) permanent.
    /// </summary>
    public class PrestigeManager : MonoBehaviour
    {
        public static PrestigeManager Instance { get; private set; }

        public static readonly BigDouble MinimumRunCreditsForPrestige = new(100000.0); // 100K Cr
        private static readonly BigDouble ShareScaleBase = new(25000.0);

        private int _prestigeCount;

        public int PrestigeCount => _prestigeCount;
        public event Action<BigDouble, int> OnPrestigeCompleted; // (sharesGained, totalPrestiges)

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

        public BigDouble CalculateClaimableShares()
        {
            var econ = EconomyManager.Instance;
            if (econ == null || econ.TotalCreditsRun < MinimumRunCreditsForPrestige)
                return BigDouble.Zero;

            BigDouble ratio = econ.TotalCreditsRun / ShareScaleBase;
            BigDouble raw = BigDouble.Pow(ratio, 0.45).Floor();
            return BigDouble.Max(BigDouble.One, raw);
        }

        public bool CanPrestige => CalculateClaimableShares() >= BigDouble.One;

        public float ProgressNormalized
        {
            get
            {
                var econ = EconomyManager.Instance;
                if (econ == null || econ.TotalCreditsRun <= BigDouble.Zero) return 0f;
                if (econ.TotalCreditsRun >= MinimumRunCreditsForPrestige) return 1f;
                return Mathf.Clamp01((float)(econ.TotalCreditsRun.ToDouble() / MinimumRunCreditsForPrestige.ToDouble()));
            }
        }

        public bool TryExecuteFranchisePrestige()
        {
            var econ = EconomyManager.Instance;
            if (econ == null) return false;

            BigDouble gainedShares = CalculateClaimableShares();
            if (gainedShares < BigDouble.One) return false;

            _prestigeCount++;
            econ.AddCorporateShares(gainedShares);
            econ.ResetRunForPrestige();

            if (!InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades))
                upgrades = FindFirstObjectByType<PlayerUpgrades>();
            if (upgrades != null)
                upgrades.ResetAllLevels();

            if (MegaShredderController.Instance != null)
                MegaShredderController.Instance.ResetRuntimeState();

            if (DroneFleetManager.Instance != null)
                DroneFleetManager.Instance.ResetFleet();

            if (SaveManager.Instance != null)
                SaveManager.Instance.SaveGame();

            if (MegaShredderController.Instance != null)
            {
                FloatingTextManager.Spawn(
                    MegaShredderController.Instance.transform.position + Vector3.up * 2.5f,
                    $"FRANCIZĂ NOUĂ! +{gainedShares.Format()} AC (x{econ.PrestigeGlobalMultiplier:F2})",
                    new Color(1.00f, 0.85f, 0.20f),
                    1.35f,
                    2.0f);
            }

            OnPrestigeCompleted?.Invoke(gainedShares, _prestigeCount);
            return true;
        }

        public void LoadState(int prestigeCount)
        {
            _prestigeCount = Math.Max(0, prestigeCount);
        }

        public void ResetState()
        {
            _prestigeCount = 0;
        }
    }
}
