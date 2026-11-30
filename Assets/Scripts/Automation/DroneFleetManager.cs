using System;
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
        /// Estimates conservative passive units/sec delivered by the drone fleet for offline progress.
        /// </summary>
        public static double EstimatePassiveUnitsPerSecond(out ResourceType primaryResource)
        {
            int count = Mathf.Clamp(PlayerUpgrades.DroneCount, 0, 12);
            int maxRing = GetEffectiveMaxRing();
            var ring = BiomeRingCatalog.GetByIndex(maxRing - 1);
            primaryResource = ring.ResourceType;

            if (count <= 0) return 0.0;

            float speedMult = Mathf.Max(1f, PlayerUpgrades.DroneSpeedMultiplier) * ResearchManager.DroneResearchMultiplier;
            double hyperCruiseMult = 1.0 + ring.InnerRadius / 180.0;
            double flightSpeed = 11.5 * speedMult * hyperCruiseMult;
            double avgOneWayDist = Math.Max(22.0, ring.InnerRadius + 30.0);
            double mineSec = Math.Clamp(2.5 / Math.Sqrt(speedMult), 0.65, 2.5);
            double tripSec = (2.0 * avgOneWayDist / flightSpeed) + mineSec;
            double yieldPerTrip = Math.Max(1.0, PlayerUpgrades.WoodPerTree * ring.YieldMultiplier * (0.65 + 0.35 * speedMult));

            // 65% offline efficiency keeps active play rewarding while making drones great offline
            return count * (yieldPerTrip / Math.Max(1.0, tripSec)) * 0.65;
        }
    }
}
