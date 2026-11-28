using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ProgressiveSample
{
    /// <summary>
    /// Autonomous procedural 3D industrial harvester drone:
    /// flies out to unlocked biome rings (prioritizing active Market Booms),
    /// fires a mining laser at nodes, hauls glowing cargo back to the Mega-Shredder,
    /// and deposits directly into the Silo.
    /// </summary>
    public class HarvestDrone : MonoBehaviour
    {
        private enum DroneState
        {
            Seeking,
            MovingToTarget,
            Mining,
            ReturningToBase,
            OrbitingFullSilo
        }

        private int _droneIndex;
        private DroneState _state = DroneState.Seeking;
        private Vector3 _targetWorldPos;
        private ResourceType _targetResource = ResourceType.Wood;
        private double _cargoAmount;
        private float _stateTimer;
        private float _orbitAngle;
        private float _hoverPhase;

        // Visual parts & owned dynamic materials
        private Transform _bodyRoot;
        private Transform _rotorLeft;
        private Transform _rotorRight;
        private Transform _cargoPod;
        private Transform _laserBeam;
        private Material _eyeMat;
        private Material _cargoMat;
        private Material _laserMat;

        private const float CruiseHeight = 3.1f;
        private static readonly Collider[] SnapOverlapBuffer = new Collider[24];

        private float SpeedMult => Mathf.Max(1f, PlayerUpgrades.DroneSpeedMultiplier) * ResearchManager.DroneResearchMultiplier;
        private float FlightSpeed => 9.5f * SpeedMult;
        private float MineDuration => Mathf.Clamp(2.5f / Mathf.Sqrt(SpeedMult), 0.65f, 2.5f);

        public void Initialize(int index, Vector3 spawnPos)
        {
            _droneIndex = index;
            _orbitAngle = index * 47f;
            _hoverPhase = index * 1.15f;
            transform.position = spawnPos;
            BuildProceduralVisuals();
            PickNextTarget();
        }

        private void OnDestroy()
        {
            if (_eyeMat != null) Destroy(_eyeMat);
            if (_cargoMat != null) Destroy(_cargoMat);
            if (_laserMat != null) Destroy(_laserMat);
        }

        private void BuildProceduralVisuals()
        {
            _bodyRoot = new GameObject("DroneBody").transform;
            _bodyRoot.SetParent(transform, false);

            var steelMat = MaterialPalette.Get(new Color(0.20f, 0.23f, 0.29f), 0.55f, 0.65f);
            var trimMat = MaterialPalette.Get(new Color(0.95f, 0.72f, 0.14f), 0.40f, 0.25f);
            var bladeMat = MaterialPalette.Get(new Color(0.76f, 0.80f, 0.86f), 0.70f, 0.80f);

            // 1. Flat octagonal chassis disc
            var hull = CreatePart("Hull", _bodyRoot, ProceduralMeshKit.GetChassisMesh(), steelMat);
            hull.localPosition = new Vector3(0f, -0.14f, 0f);
            hull.localScale = new Vector3(0.46f, 0.34f, 0.46f);

            // 2. Industrial yellow bumper cap
            var cap = CreatePart("HazardCap", _bodyRoot, ProceduralMeshKit.GetCoinMesh(), trimMat);
            cap.localPosition = new Vector3(0f, 0.12f, 0f);
            cap.localScale = new Vector3(1.45f, 1.1f, 1.45f);

            // 3. Dual counter-rotating lift rotors
            _rotorLeft = CreatePart("RotorL", _bodyRoot, ProceduralMeshKit.GetSawbladeMesh(), bladeMat);
            _rotorLeft.localPosition = new Vector3(-0.46f, 0.20f, 0f);
            _rotorLeft.localScale = new Vector3(0.55f, 0.40f, 0.55f);

            _rotorRight = CreatePart("RotorR", _bodyRoot, ProceduralMeshKit.GetSawbladeMesh(), bladeMat);
            _rotorRight.localPosition = new Vector3(0.46f, 0.20f, 0f);
            _rotorRight.localScale = new Vector3(0.55f, 0.40f, 0.55f);

            // 4. Status sensor eye (forward)
            _eyeMat = MaterialPalette.CreateDynamic(new Color(0.20f, 0.90f, 1f), 0.8f, 0.2f, new Color(0.20f, 0.95f, 1.2f));
            var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            eye.name = "SensorEye";
            Destroy(eye.GetComponent<Collider>());
            eye.transform.SetParent(_bodyRoot, false);
            eye.transform.localPosition = new Vector3(0f, 0.02f, 0.48f);
            eye.transform.localScale = Vector3.one * 0.22f;
            eye.GetComponent<MeshRenderer>().sharedMaterial = _eyeMat;

            // 5. Underbelly cargo pod (scales up when loaded with harvested resource)
            _cargoMat = MaterialPalette.CreateDynamic(ResourceCatalog.Get(ResourceType.Wood).PrimaryColor, 0.45f, 0.35f);
            _cargoPod = CreatePart("CargoPod", _bodyRoot, ProceduralMeshKit.GetOreNuggetMesh(), _cargoMat);
            _cargoPod.localPosition = new Vector3(0f, -0.34f, 0f);
            _cargoPod.localScale = Vector3.zero;

            // 6. Mining laser beam (toggled on during Mining state)
            _laserMat = MaterialPalette.CreateDynamic(new Color(0.25f, 1f, 0.85f), 0.9f, 0f, new Color(0.35f, 1.4f, 1.1f));
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "MiningLaser";
            Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(transform, false);
            beam.GetComponent<MeshRenderer>().sharedMaterial = _laserMat;
            _laserBeam = beam.transform;
            _laserBeam.gameObject.SetActive(false);
        }

        private static Transform CreatePart(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        private void Update()
        {
            AnimateRotorsAndHover();

            switch (_state)
            {
                case DroneState.Seeking:
                    PickNextTarget();
                    break;
                case DroneState.MovingToTarget:
                    UpdateMovingToTarget();
                    break;
                case DroneState.Mining:
                    UpdateMining();
                    break;
                case DroneState.ReturningToBase:
                    UpdateReturningToBase();
                    break;
                case DroneState.OrbitingFullSilo:
                    UpdateOrbitingFullSilo();
                    break;
            }
        }

        private void AnimateRotorsAndHover()
        {
            float dt = Time.deltaTime;
            float spin = 920f * dt;
            if (_rotorLeft != null) _rotorLeft.Rotate(0f, spin, 0f, Space.Self);
            if (_rotorRight != null) _rotorRight.Rotate(0f, -spin, 0f, Space.Self);

            if (_bodyRoot != null)
            {
                float bob = Mathf.Sin(Time.time * 4.2f + _hoverPhase) * 0.14f;
                _bodyRoot.localPosition = new Vector3(0f, bob, 0f);
            }
        }

        private void PickNextTarget()
        {
            if (_laserBeam != null) _laserBeam.gameObject.SetActive(false);
            if (_cargoPod != null) _cargoPod.localScale = Vector3.zero;
            _cargoAmount = 0.0;

            int maxAllowedRing = DroneFleetManager.GetEffectiveMaxRing();
            int chosenRingIdx = PickMostProfitableRingIndex(maxAllowedRing);

            var ring = BiomeRingCatalog.GetByIndex(chosenRingIdx);
            _targetResource = ring.ResourceType;

            Vector3 center = GetBaseCenter();
            // Keep drone harvest sites near the inner zone of the target ring so round-trips stay lively & visible
            float minR = Mathf.Max(13f, ring.InnerRadius + 3.5f);
            float maxR = Mathf.Min(ring.OuterRadius - 3.0f, minR + 24f);
            float dist = Random.Range(minR, Mathf.Max(minR + 2f, maxR));
            float angle = Random.Range(0f, Mathf.PI * 2f);

            _targetWorldPos = center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);

            // Snap onto a real nearby node of matching ResourceType if one is spawned in the world
            TrySnapToNearbyNode(ring.ResourceType, ref _targetWorldPos);

            SetEyeColor(new Color(0.20f, 0.90f, 1.00f));
            _state = DroneState.MovingToTarget;
        }

        private int PickMostProfitableRingIndex(int maxAllowedRing)
        {
            int bestIdx = maxAllowedRing - 1;
            double bestScore = -1.0;
            var econ = EconomyManager.Instance;
            double speed = Math.Max(1.0, FlightSpeed);

            for (int i = 0; i < maxAllowedRing; i++)
            {
                var r = BiomeRingCatalog.GetByIndex(i);
                var res = ResourceCatalog.Get(r.ResourceType);
                double marketMult = econ != null ? econ.GetMarketMultiplier(r.ResourceType) : 1.0;
                double avgDist = Math.Max(15.0, r.InnerRadius + 14.0);
                double tripSec = (2.0 * avgDist / speed) + MineDuration;
                double expectedCrPerSec = (res.BaseValueCr * r.YieldMultiplier * marketMult) / Math.Max(1.0, tripSec);

                if (expectedCrPerSec > bestScore)
                {
                    bestScore = expectedCrPerSec;
                    bestIdx = i;
                }
            }

            return bestIdx;
        }

        private static void TrySnapToNearbyNode(ResourceType type, ref Vector3 candidatePos)
        {
            int resourceLayer = ProceduralNodeFactory.ResolveResourceLayer();
            int mask = 1 << resourceLayer;
            int count = Physics.OverlapSphereNonAlloc(candidatePos, 18f, SnapOverlapBuffer, mask);
            for (int i = 0; i < count; i++)
            {
                var hit = SnapOverlapBuffer[i];
                if (hit != null &&
                    hit.TryGetComponent<BaseMineable>(out var mineable) &&
                    mineable.resourceType == type)
                {
                    candidatePos = mineable.transform.position;
                    return;
                }
            }
        }

        private void UpdateMovingToTarget()
        {
            Vector3 desired = new(_targetWorldPos.x, CruiseHeight, _targetWorldPos.z);
            if (FlyToward(desired, FlightSpeed, arriveDist: 0.75f))
            {
                _state = DroneState.Mining;
                _stateTimer = MineDuration;

                var info = ResourceCatalog.Get(_targetResource);
                SetEyeColor(new Color(0.35f, 1.00f, 0.45f));
                MaterialPalette.SetAlbedo(_laserMat, info.PrimaryColor);
                MaterialPalette.SetEmission(_laserMat, info.PrimaryColor * 1.4f);
                if (_laserBeam != null) _laserBeam.gameObject.SetActive(true);
            }
        }

        private void UpdateMining()
        {
            _stateTimer -= Time.deltaTime;

            // Aim and pulse the laser beam from drone belly down to the resource node
            if (_laserBeam != null)
            {
                Vector3 start = transform.position + new Vector3(0f, -0.22f, 0f);
                Vector3 end = _targetWorldPos + new Vector3(0f, 0.7f, 0f);
                Vector3 delta = end - start;
                float len = Mathf.Max(0.2f, delta.magnitude);
                _laserBeam.position = (start + end) * 0.5f;
                _laserBeam.up = delta / len;
                float pulse = 0.055f + 0.022f * Mathf.Sin(Time.time * 28f + _hoverPhase);
                _laserBeam.localScale = new Vector3(pulse, len * 0.5f, pulse);
            }

            if (_stateTimer > 0f) return;

            if (_laserBeam != null) _laserBeam.gameObject.SetActive(false);

            var ring = BiomeRingCatalog.GetByResource(_targetResource);
            double yieldPerTrip = PlayerUpgrades.WoodPerTree * ring.YieldMultiplier * (0.65 + 0.35 * SpeedMult);
            _cargoAmount = Math.Max(1.0, Math.Round(yieldPerTrip));

            var res = ResourceCatalog.Get(_targetResource);
            MaterialPalette.SetAlbedo(_cargoMat, res.PrimaryColor);
            MaterialPalette.SetEmission(_cargoMat, res.EmissionColor + res.PrimaryColor * 0.25f);
            if (_cargoPod != null) _cargoPod.localScale = Vector3.one * 0.85f;

            SetEyeColor(res.PrimaryColor);
            _state = DroneState.ReturningToBase;
        }

        private void UpdateReturningToBase()
        {
            Vector3 dropSpot = GetShredderDropHoverPos();
            if (FlyToward(dropSpot, FlightSpeed * 1.08f, arriveDist: 0.9f))
            {
                TryDepositOrOrbit();
            }
        }

        private void UpdateOrbitingFullSilo()
        {
            var econ = EconomyManager.Instance;
            if (econ == null || !econ.IsSiloFull)
            {
                TryDepositOrOrbit();
                return;
            }

            _orbitAngle += 55f * Time.deltaTime;
            float rad = _orbitAngle * Mathf.Deg2Rad;
            Vector3 center = GetBaseCenter();
            float orbitRadius = 3.2f + (_droneIndex % 3) * 0.65f;
            Vector3 orbitTarget = center + new Vector3(Mathf.Cos(rad) * orbitRadius, CruiseHeight + 0.6f, Mathf.Sin(rad) * orbitRadius);
            FlyToward(orbitTarget, FlightSpeed * 0.65f, arriveDist: 0.1f);
        }

        private void TryDepositOrOrbit()
        {
            var econ = EconomyManager.Instance;
            if (econ == null)
            {
                _state = DroneState.Seeking;
                return;
            }

            if (econ.IsSiloFull)
            {
                SetEyeColor(new Color(1.00f, 0.55f, 0.12f));
                _state = DroneState.OrbitingFullSilo;
                return;
            }

            econ.DepositToSilo(_targetResource, _cargoAmount, allowSingleStackOverflow: true);

            if (DroneFleetManager.Instance != null && DroneFleetManager.Instance.TryConsumeDeliveryPopupSlot())
            {
                var res = ResourceCatalog.Get(_targetResource);
                FloatingTextManager.Spawn(
                    GetShredderDropHoverPos() + Vector3.up * 0.35f,
                    $"+{new BigDouble(_cargoAmount).Format()} {res.ShortNameRO} (Dronă)",
                    res.PrimaryColor,
                    0.82f,
                    0.90f);
            }

            _cargoAmount = 0.0;
            if (_cargoPod != null) _cargoPod.localScale = Vector3.zero;
            _state = DroneState.Seeking;
        }

        private bool FlyToward(Vector3 targetPos, float speed, float arriveDist)
        {
            Vector3 toTarget = targetPos - transform.position;
            float dist = toTarget.magnitude;
            if (dist <= arriveDist)
                return true;

            Vector3 dir = toTarget / dist;
            float step = Mathf.Min(dist, speed * Time.deltaTime);
            transform.position += dir * step;

            Vector3 flatDir = new(dir.x, 0f, dir.z);
            if (flatDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 8f);
            }

            return false;
        }

        private void SetEyeColor(Color c)
        {
            if (_eyeMat == null) return;
            MaterialPalette.SetAlbedo(_eyeMat, c);
            MaterialPalette.SetEmission(_eyeMat, c * 1.25f);
        }

        private static Vector3 GetBaseCenter()
        {
            if (MegaShredderController.Instance != null)
            {
                var p = MegaShredderController.Instance.transform.position;
                return new Vector3(p.x, 0f, p.z);
            }
            if (ProceduralWorldRings.Instance != null)
                return ProceduralWorldRings.Instance.WorldCenter;
            return Vector3.zero;
        }

        private static Vector3 GetShredderDropHoverPos()
        {
            if (MegaShredderController.Instance != null)
                return MegaShredderController.Instance.HopperDropTarget + Vector3.up * 1.35f;
            return GetBaseCenter() + Vector3.up * 2.6f;
        }
    }
}
