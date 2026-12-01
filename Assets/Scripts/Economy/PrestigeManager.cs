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

        public static readonly BigDouble MinimumSharesForCoreAscension = new(50.0); // 50 AC
        private static readonly BigDouble CoreShardScaleBase = new(25.0);

        private int _prestigeCount;
        private int _coreAscensionCount;

        public int PrestigeCount => _prestigeCount;
        public int CoreAscensionCount => _coreAscensionCount;
        public event Action<BigDouble, int> OnPrestigeCompleted; // (sharesGained, totalPrestiges)
        public event Action<BigDouble, int> OnCoreAscensionCompleted; // (coreShardsGained, totalAscensions)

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

        public BigDouble CalculateClaimableCoreShards()
        {
            var econ = EconomyManager.Instance;
            if (econ == null || econ.CorporateShares < MinimumSharesForCoreAscension)
                return BigDouble.Zero;

            BigDouble ratio = econ.CorporateShares / CoreShardScaleBase;
            BigDouble raw = (BigDouble.Pow(ratio, 0.55) * ResearchManager.CoreShardGainMultiplier).Floor();
            return BigDouble.Max(BigDouble.One, raw);
        }

        public bool CanCoreAscend => CalculateClaimableCoreShards() >= BigDouble.One;

        public float CoreAscensionProgressNormalized
        {
            get
            {
                var econ = EconomyManager.Instance;
                if (econ == null || econ.CorporateShares <= BigDouble.Zero) return 0f;
                if (econ.CorporateShares >= MinimumSharesForCoreAscension) return 1f;
                return Mathf.Clamp01((float)(econ.CorporateShares.ToDouble() / MinimumSharesForCoreAscension.ToDouble()));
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
            ResetSharedWorldState();

            ProceduralAudioBank.PlayAscension();
            PlayerCamera.TriggerShake(0.32f, 0.35f);
            if (MegaShredderController.Instance != null)
            {
                WorldVfxManager.SpawnTeleportBurst(MegaShredderController.Instance.transform.position, new Color(1.00f, 0.82f, 0.22f));
                FloatingTextManager.Spawn(
                    MegaShredderController.Instance.transform.position + Vector3.up * 2.5f,
                    $"FRANCIZĂ NOUĂ! +{gainedShares.Format()} AC (x{econ.PrestigeGlobalMultiplierBig.Format(2, false)})",
                    new Color(1.00f, 0.85f, 0.20f),
                    1.35f,
                    2.0f);
            }

            OnPrestigeCompleted?.Invoke(gainedShares, _prestigeCount);
            return true;
        }

        public bool TryExecuteCoreAscension()
        {
            var econ = EconomyManager.Instance;
            if (econ == null) return false;

            BigDouble gainedShards = CalculateClaimableCoreShards();
            if (gainedShards < BigDouble.One) return false;

            _coreAscensionCount++;
            econ.AddCoreShards(gainedShards);
            econ.ResetForCoreAscension();
            ResetSharedWorldState();

            ProceduralAudioBank.PlayAscension();
            PlayerCamera.TriggerShake(0.42f, 0.45f);
            if (MegaShredderController.Instance != null)
            {
                WorldVfxManager.SpawnTeleportBurst(MegaShredderController.Instance.transform.position, new Color(0.84f, 0.34f, 1.00f));
                FloatingTextManager.Spawn(
                    MegaShredderController.Instance.transform.position + Vector3.up * 2.8f,
                    $"★ ASCENSIUNE MIEZ! +{gainedShards.Format()} FM (x{econ.CoreAscensionMultiplierBig.Format(2, false)})",
                    new Color(0.86f, 0.36f, 1.00f),
                    1.45f,
                    2.4f);
            }

            OnCoreAscensionCompleted?.Invoke(gainedShards, _coreAscensionCount);
            return true;
        }

        private static void ResetSharedWorldState()
        {
            SaveManager.Instance?.ClearDeferredCargo();
            if (!InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades))
                upgrades = FindFirstObjectByType<PlayerUpgrades>();
            if (upgrades != null)
                upgrades.ResetAllLevels();

            if (PlayerSuck.LocalInstance != null)
            {
                PlayerSuck.LocalInstance.ClearCapturedItems();

                // Return player safely near Base so prestiging from outer rings never strands them
                Vector3 basePos = MegaShredderController.Instance != null
                    ? MegaShredderController.Instance.transform.position
                    : Vector3.zero;
                Vector3 safePos = new(basePos.x, PlayerSuck.LocalInstance.transform.position.y, basePos.z - 4.2f);
                if (PlayerSuck.LocalInstance.TryGetComponent<Rigidbody>(out var rb))
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.position = safePos;
                }
                else
                {
                    PlayerSuck.LocalInstance.transform.position = safePos;
                }
            }

            var baseObj = FindFirstObjectByType<Base>();
            if (baseObj != null)
                baseObj.ClearFlyingLootForReset();

            if (InstanceHandler.TryGetInstance(out UpgradeShopView shop))
                shop.HideWinPanel();

            if (MegaShredderController.Instance != null)
                MegaShredderController.Instance.ResetRuntimeState();

            if (DroneFleetManager.Instance != null)
                DroneFleetManager.Instance.ResetFleet();

            if (FieldRelayManager.Instance != null)
                FieldRelayManager.Instance.ResetAllRelays();

            if (WorldEventManager.Instance != null)
                WorldEventManager.Instance.ResetForPrestige();

            if (SaveManager.Instance != null)
                SaveManager.Instance.SaveGame();
        }

        public void LoadState(int prestigeCount, int coreAscensionCount = 0)
        {
            _prestigeCount = Math.Max(0, prestigeCount);
            _coreAscensionCount = Math.Max(0, coreAscensionCount);
        }

        public void ResetState()
        {
            _prestigeCount = 0;
            _coreAscensionCount = 0;
        }
    }
}
