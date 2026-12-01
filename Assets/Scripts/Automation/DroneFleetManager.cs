using System.Collections.Generic;
using UnityEngine;

namespace ProgressiveSample
{
    /// <summary>
    /// Spawns, scales, and coordinates the player's autonomous HarvestDrone fleet based on
    /// DroneCount, DroneSpeed, and DroneRingReach upgrades, and provides passive offline rates.
    /// </summary>
    public class DroneFleetManager : MonoBehaviour
    {
        public static DroneFleetManager Instance { get; private set; }

        private readonly List<HarvestDrone> _drones = new();
        private float _popupCooldown;

        public int ActiveDroneCount => _drones.Count;
        private readonly double[] _delivered = new double[ResourceCatalog.ResourceCount];
        internal double DeliveredThisSession(ResourceType resource) => _delivered[(int)resource];
        internal void RecordDelivery(ResourceType resource, double accepted) => _delivered[(int)resource] += accepted;

        internal void ReadActivity(ResourceType resource, out int working, out int waitingForTimber, out int waitingForSilo, out double cargo)
        {
            working = waitingForTimber = waitingForSilo = 0;
            cargo = 0;
            foreach (var drone in _drones)
            {
                if (!drone || !drone.isActiveAndEnabled || drone.WorkResource != resource) continue;
                cargo += drone.CarriedUnits;
                if (drone.WaitingForSilo) waitingForSilo++;
                else if (drone.WaitingForTimber) waitingForTimber++;
                else working++;
            }
        }

        public static int ForestryDroneCount
        {
            get
            {
                var forest = ForestExpedition.Instance;
                if (forest == null) return 0;
                int assigned = forest.LoggingCampBuilt ? 2 : forest.CopperUnlocked ? 1 : 0;
                return Mathf.Min(Mathf.Max(0, PlayerUpgrades.DroneCount), assigned);
            }
        }
        public static bool HasForestryDrone => ForestryDroneCount > 0;
        internal static bool UsesLoggingCamp(int droneIndex) => droneIndex >= 0 && droneIndex < ForestryDroneCount &&
            ForestExpedition.Instance.LoggingCampBuilt;

        internal double ReservedLoggingTimber(ForestExpeditionState state)
        {
            double total = 0;
            for (int i = 0; i < _drones.Count; i++)
                if (_drones[i] != null) total += _drones[i].LoggingCargo(state);
            return total;
        }

        internal bool IsWaitingAtLoggingCamp(int index) =>
            index < _drones.Count && _drones[index] != null && _drones[index].AtLoggingPickup;

        public void FillActivePositions(List<Vector3> target)
        {
            if (target == null) return;
            target.Clear();
            for (int i = 0; i < _drones.Count; i++)
            {
                if (_drones[i] != null)
                    target.Add(_drones[i].transform.position);
            }
        }

        public static int GetEffectiveMaxRing()
        {
            int reach = Mathf.Max(1, PlayerUpgrades.DroneRingReach);
            int piercing = Mathf.Max(1, PlayerUpgrades.PiercingTier);
            return Mathf.Clamp(Mathf.Min(reach, piercing), 1, BiomeRingCatalog.RingCount);
        }

        public static BiomeRingInfo GetWorkRing(int droneIndex)
        {
            var bestRing = BiomeRingCatalog.GetByIndex(0);
            if (droneIndex >= 0 && droneIndex < ForestryDroneCount) return bestRing;

            var economy = EconomyManager.Instance;
            double bestScore = -1.0;
            int reach = GetEffectiveMaxRing();
            for (int i = 0; i < reach; i++)
            {
                var ring = BiomeRingCatalog.GetByIndex(i);
                var resource = ResourceCatalog.Get(ring.ResourceType);
                double market = economy != null ? economy.GetMarketMultiplier(ring.ResourceType) : 1.0;
                double score = resource.BaseValueCr * ring.YieldMultiplier * market / HarvestDrone.EstimateTripSeconds(ring);
                if (score <= bestScore) continue;
                bestRing = ring;
                bestScore = score;
            }
            return bestRing;
        }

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
            ResetFleet();
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (_popupCooldown > 0f)
                _popupCooldown -= Time.deltaTime;

            SyncDroneCount();
        }

        private void SyncDroneCount()
        {
            int targetCount = Mathf.Clamp(PlayerUpgrades.DroneCount, 0, 12);

            while (_drones.Count < targetCount)
            {
                int idx = _drones.Count;
                Vector3 center = MegaShredderController.Instance != null
                    ? MegaShredderController.Instance.transform.position
                    : Vector3.zero;
                float angle = idx * (360f / 12f) * Mathf.Deg2Rad;
                Vector3 spawnPos = center + new Vector3(Mathf.Cos(angle) * 2.5f, 3.2f, Mathf.Sin(angle) * 2.5f);

                var go = new GameObject($"HarvestDrone_{idx + 1}");
                go.transform.SetParent(transform, false);
                var drone = go.AddComponent<HarvestDrone>();
                drone.Initialize(idx, spawnPos);
                _drones.Add(drone);
            }

            while (_drones.Count > targetCount)
            {
                int last = _drones.Count - 1;
                if (_drones[last] != null)
                    Destroy(_drones[last].gameObject);
                _drones.RemoveAt(last);
            }
        }

        public bool TryConsumeDeliveryPopupSlot()
        {
            if (_popupCooldown > 0f) return false;
            _popupCooldown = 0.85f;
            return true;
        }

        public void ResetFleet()
        {
            for (int i = 0; i < _drones.Count; i++)
            {
                if (_drones[i] != null)
                    Destroy(_drones[i].gameObject);
            }
            _drones.Clear();
        }

        /// <summary>
        /// Estimates offline units per second by resource, using each drone's normal work assignment.
        /// </summary>
        public static double[] EstimatePassiveRates()
        {
            var rates = new double[ResourceCatalog.ResourceCount];
            int count = Mathf.Clamp(PlayerUpgrades.DroneCount, 0, 12);
            int campHaulers = UsesLoggingCamp(0) ? ForestryDroneCount : 0;
            rates[(int)ResourceType.Wood] = ForestLoggingCamp.WorkforceWoodRate;
            for (int i = campHaulers; i < count; i++)
            {
                var ring = GetWorkRing(i);
                rates[(int)ring.ResourceType] += 0.65 * HarvestDrone.CargoPerTrip(ring) / HarvestDrone.EstimateTripSeconds(ring);
            }
            return rates;
        }
    }
}
