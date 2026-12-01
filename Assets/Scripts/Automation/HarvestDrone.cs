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
        private BaseMineable _targetNode;
        private ResourceType _targetResource = ResourceType.Wood;
        private double _cargoAmount;
        private ForestExpeditionState _loggingTrip;
        private Base _depot;
        private float _stateTimer;
        private float _laserTickTimer;
        private float _orbitAngle;
        private float _hoverPhase;

        // Visual parts & owned dynamic materials
        private Transform _bodyRoot;
        private Transform _rotorLeft;
        private Transform _rotorRight;
        private Transform _cargoPod;
        private Transform _timberBundle;
        private Transform _laserBeam;
        private Material _eyeMat;
        private Material _cargoMat;
        private Material _laserMat;
        private ForestTimberRig _timberRig;
        public bool IsShowingTimberDrop => _timberRig != null && _timberRig.DropProgress >= 0 && _timberRig.DropProgress < 1;
        public float TimberDropProgress => _timberRig?.DropProgress ?? -1f;

        private const float CruiseHeight = 3.1f;
        private static readonly Collider[] SnapOverlapBuffer = new Collider[24];
        private static readonly Vector3 LeftRotorCenter = new(-0.72f, 0.03f, -0.09f);
        private static readonly Vector3 RightRotorCenter = new(0.72f, 0.03f, -0.09f);
        private static Mesh _frameMesh;
        private static Mesh _rotorMesh;

        private static float SpeedMult => Mathf.Max(1f, PlayerUpgrades.DroneSpeedMultiplier) * ResearchManager.DroneResearchMultiplier;
        private static float BaseFlightSpeed => 11.5f * SpeedMult;
        private float ActiveFlightSpeed => GetFlightSpeedForRing(BiomeRingCatalog.GetByResource(_targetResource));
        private static float MineDuration => Mathf.Clamp(2.5f / Mathf.Sqrt(SpeedMult), 0.65f, 2.5f);

        private static float GetFlightSpeedForRing(BiomeRingInfo ring)
        {
            // Drones engage hyper-cruise proportional to outer-ring distance so 5 km trips stay lively
            float hyperCruiseMult = 1f + ring.InnerRadius / 180f;
            return BaseFlightSpeed * hyperCruiseMult;
        }

        internal static double EstimateTripSeconds(BiomeRingInfo ring)
        {
            double distance = Math.Max(22.0, ring.InnerRadius + 30.0);
            return 2.0 * distance / Math.Max(1.0, GetFlightSpeedForRing(ring)) + MineDuration;
        }

        internal static double LoggingTripSeconds(Vector3 pickup)
        {
            Vector3 home = GetBaseCenter();
            float distance = new Vector2(pickup.x - home.x, pickup.z - home.z).magnitude;
            return Math.Max(1d, distance / BaseFlightSpeed + distance / (BaseFlightSpeed * 1.08f));
        }

        internal double LoggingCargo(ForestExpeditionState state) => ReferenceEquals(_loggingTrip, state) ? _cargoAmount : 0;
        internal ResourceType? WorkResource => _beforeFinalDelivery.HasValue ? null : _targetResource;
        internal double CarriedUnits => _cargoAmount;
        internal bool WaitingForSilo => !_beforeFinalDelivery.HasValue && _state == DroneState.OrbitingFullSilo;
        internal bool WaitingForTimber => !_beforeFinalDelivery.HasValue && AtLoggingPickup;
        internal bool AtLoggingPickup => _loggingTrip != null && _state == DroneState.MovingToTarget &&
            (new Vector2(transform.position.x - _targetWorldPos.x, transform.position.z - _targetWorldPos.z)).sqrMagnitude <= 1f;

        internal static double CargoPerTrip(BiomeRingInfo ring)
        {
            double units = PlayerUpgrades.WoodPerTree * ring.YieldMultiplier * (0.65 + 0.35 * SpeedMult);
            return Math.Max(1.0, Math.Round(units));
        }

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

            _eyeMat = MaterialPalette.CreateDynamic(new Color(0.20f, 0.90f, 1f), 0.8f, 0.2f, new Color(0.20f, 0.95f, 1.2f));
            if (ForestArtStyle.Detailed)
            {
                ForestMachineArt.BuildDrone(_bodyRoot, GetRotorMesh(), _eyeMat, out _rotorLeft, out _rotorRight,
                    out var leftJaw, out var rightJaw);
                _timberBundle = ForestMachineArt.Timber("Lemn de la gater", _bodyRoot, 1.30f, .46f);
                _timberBundle.localPosition = new Vector3(0,-.46f,.04f);
                _timberBundle.localRotation = Quaternion.Euler(-5f,7f,0f);
                _timberRig = new ForestTimberRig(_bodyRoot, _timberBundle, leftJaw, rightJaw);
            }
            else BuildOriginalAirframe();
            _timberBundle.gameObject.SetActive(false);

            _cargoMat = MaterialPalette.CreateDynamic(ResourceCatalog.Get(ResourceType.Wood).PrimaryColor, 0.45f, 0.35f);
            _cargoPod = CreatePart("CargoPod", _bodyRoot, ProceduralMeshKit.GetOreNuggetMesh(), _cargoMat);
            _cargoPod.localPosition = new Vector3(0f, -0.30f, -0.25f);
            _cargoPod.localScale = Vector3.one * 0.85f;
            _cargoPod.gameObject.SetActive(false);
            BuildMiningLaser();
        }

        private void BuildOriginalAirframe()
        {
            var steelMat = MaterialPalette.Get(new Color(0.16f, 0.22f, 0.26f), 0.42f, 0.40f);
            var trimMat = MaterialPalette.Get(new Color(0.96f, 0.63f, 0.12f), 0.35f, 0.15f);
            var bladeMat = MaterialPalette.Get(new Color(0.82f, 0.87f, 0.86f), 0.48f, 0.30f);

            CreatePart("Airframe", _bodyRoot, GetFrameMesh(), steelMat, castShadow: true);

            var cap = CreatePart("HazardCap", _bodyRoot, ProceduralMeshKit.GetChassisMesh(), trimMat);
            cap.localPosition = new Vector3(0f, 0.12f, -0.06f);
            cap.localScale = new Vector3(0.32f, 0.17f, 0.44f);

            _rotorLeft = CreatePart("LeftImpeller", _bodyRoot, GetRotorMesh(), bladeMat);
            _rotorLeft.localPosition = LeftRotorCenter + Vector3.up * 0.07f;
            _rotorRight = CreatePart("RightImpeller", _bodyRoot, GetRotorMesh(), bladeMat);
            _rotorRight.localPosition = RightRotorCenter + Vector3.up * 0.07f;
            _rotorRight.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var eye = CreatePart("SensorVisor", _bodyRoot, ProceduralMeshKit.GetCoinMesh(), _eyeMat);
            eye.localPosition = new Vector3(0f, 0.11f, 0.51f);
            eye.localRotation = Quaternion.Euler(28f, 0f, 0f);
            eye.localScale = new Vector3(1.08f, 0.62f, 0.51f);

            var wood = MaterialPalette.Get(new Color(.72f, .43f, .19f), .22f);
            _timberBundle = CreatePart("Lemn de la gater", _bodyRoot, ProceduralMeshKit.GetChassisMesh(), wood);
            _timberBundle.localPosition = new Vector3(0, -.30f, .28f);
            _timberBundle.localRotation = Quaternion.Euler(90f, 0, 0);
            _timberBundle.localScale = new Vector3(.20f, 1.35f, .20f);
        }

        private void BuildMiningLaser()
        {
            _laserMat = MaterialPalette.CreateDynamic(new Color(0.25f, 1f, 0.85f), 0.9f, 0f, new Color(0.35f, 1.4f, 1.1f));
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "MiningLaser";
            Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(transform, false);
            var beamRenderer = beam.GetComponent<MeshRenderer>();
            beamRenderer.sharedMaterial = _laserMat;
            beamRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beamRenderer.receiveShadows = false;
            _laserBeam = beam.transform;
            _laserBeam.gameObject.SetActive(false);
        }

        private static Mesh GetFrameMesh()
        {
            if (_frameMesh != null) return _frameMesh;

            var chassis = ProceduralMeshKit.GetChassisMesh();
            var guard = ProceduralMeshKit.GetPylonHaloMesh();
            var guardScale = new Vector3(0.51f, 1f, 0.51f);
            var hubScale = new Vector3(0.086f, 0.22f, 0.086f);
            var louverScale = new Vector3(0.16f, 0.042f, 0.027f);
            var parts = new[]
            {
                MeshPart(chassis, new Vector3(0f, -0.14f, 0f), new Vector3(0.43f, 0.35f, 0.59f)),
                MeshPart(chassis, new Vector3(0f, -0.055f, -0.09f), new Vector3(0.70f, 0.16f, 0.10f)),
                MeshPart(guard, LeftRotorCenter, guardScale),
                MeshPart(guard, RightRotorCenter, guardScale),
                MeshPart(chassis, LeftRotorCenter, hubScale),
                MeshPart(chassis, RightRotorCenter, hubScale),
                MeshPart(chassis, new Vector3(0f, 0.25f, -0.20f), louverScale),
                MeshPart(chassis, new Vector3(0f, 0.25f, -0.08f), louverScale),
                MeshPart(chassis, new Vector3(0f, 0.25f, 0.04f), louverScale)
            };
            _frameMesh = new Mesh { name = "HarvestDroneAirframe" };
            _frameMesh.CombineMeshes(parts);
            return _frameMesh;
        }

        internal static Mesh GetRotorMesh()
        {
            if (_rotorMesh != null) return _rotorMesh;

            var blade = ProceduralMeshKit.GetCoinMesh();
            var blades = new CombineInstance[3];
            for (int i = 0; i < blades.Length; i++)
            {
                float angle = i * 120f;
                Vector3 center = Quaternion.Euler(0f, angle, 0f) * new Vector3(0.17f, 0f, 0f);
                blades[i] = MeshPart(blade, center, new Vector3(0.67f, 0.39f, 0.26f), new Vector3(18f, angle + 22f, 0f));
            }
            _rotorMesh = new Mesh { name = "HarvestDroneImpeller" };
            _rotorMesh.CombineMeshes(blades);
            return _rotorMesh;
        }

        private static CombineInstance MeshPart(Mesh mesh, Vector3 position, Vector3 scale, Vector3 angles = default)
        {
            return new CombineInstance
            {
                mesh = mesh,
                transform = Matrix4x4.TRS(position, Quaternion.Euler(angles), scale)
            };
        }

        private static Transform CreatePart(string name, Transform parent, Mesh mesh, Material mat, bool castShadow = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        private void Update()
        {
            AnimateRotorsAndHover();
            if (_droneIndex == 0 && ShowFinalDelivery()) return;
            if (_loggingTrip != null && (ForestExpedition.Instance == null ||
                !ReferenceEquals(_loggingTrip, ForestExpedition.Instance.CaptureState())))
                PickNextTarget();
            else if (_loggingTrip == null && DroneFleetManager.UsesLoggingCamp(_droneIndex) &&
                     (_state == DroneState.MovingToTarget || _state == DroneState.Mining))
                PickNextTarget();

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
            _timberRig?.Animate(Time.deltaTime);
        }

        private Vector3? _beforeFinalDelivery;
        private Quaternion _beforeFinalHeading;

        private bool ShowFinalDelivery()
        {
            var finale = CoreExpedition.Instance;
            if (finale && finale.FinalApproach)
            {
                if (!_beforeFinalDelivery.HasValue)
                {
                    _beforeFinalDelivery = transform.position;
                    _beforeFinalHeading = transform.rotation;
                    _laserBeam.gameObject.SetActive(false);
                    _timberRig?.Show(false);
                    _timberBundle.gameObject.SetActive(false);
                    _cargoPod.gameObject.SetActive(false);
                }
                transform.SetPositionAndRotation(finale.CourierPosition, Quaternion.Euler(0, 143f, 0));
                return true;
            }
            if (_beforeFinalDelivery.HasValue)
            {
                transform.SetPositionAndRotation(_beforeFinalDelivery.Value, _beforeFinalHeading);
                _beforeFinalDelivery = null;
                if (_cargoAmount > 0)
                {
                    bool carriedTimber = _loggingTrip != null || (_timberRig != null && _targetResource == ResourceType.Wood);
                    _timberBundle.gameObject.SetActive(carriedTimber);
                    _cargoPod.gameObject.SetActive(!carriedTimber);
                }
                _timberRig?.Show(true);
            }
            return false;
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
            if (_cargoPod != null) _cargoPod.gameObject.SetActive(false);
            if (_timberBundle != null) _timberBundle.gameObject.SetActive(false);
            _cargoAmount = 0.0;
            _loggingTrip = null;
            if (DroneFleetManager.UsesLoggingCamp(_droneIndex))
            {
                _loggingTrip = ForestExpedition.Instance.CaptureState();
                _targetResource = ResourceType.Wood;
                _targetNode = null;
                _targetWorldPos = ForestLoggingCamp.PickupPosition + Vector3.right * (_droneIndex == 0 ? -.45f : .45f);
                SetEyeColor(_timberRig != null ? new Color(.22f,.89f,1f) : new Color(1f, .72f, .23f));
                _state = DroneState.MovingToTarget;
                return;
            }

            var ring = DroneFleetManager.GetWorkRing(_droneIndex);
            _targetResource = ring.ResourceType;

            Vector3 center = GetBaseCenter();
            // Spread drones visibly across the inner-to-mid zone of the target ring
            float minR = Mathf.Max(14f, ring.InnerRadius + 6f);
            float maxR = Mathf.Min(ring.OuterRadius - 6f, minR + 55f);
            float dist = Random.Range(minR, Mathf.Max(minR + 4f, maxR));
            float angle = Random.Range(0f, Mathf.PI * 2f);

            _targetWorldPos = center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
            _targetNode = null;

            // Snap onto a real nearby node of matching ResourceType if one is spawned in the world
            TrySnapToNearbyNode(ring.ResourceType, ref _targetWorldPos, out _targetNode);

            SetEyeColor(new Color(0.20f, 0.90f, 1.00f));
            _state = DroneState.MovingToTarget;
        }

        private static void TrySnapToNearbyNode(ResourceType type, ref Vector3 candidatePos, out BaseMineable foundNode)
        {
            foundNode = null;
            int resourceLayer = ProceduralNodeFactory.ResolveResourceLayer();
            int mask = 1 << resourceLayer;
            int count = Physics.OverlapSphereNonAlloc(candidatePos, 24f, SnapOverlapBuffer, mask);
            for (int i = 0; i < count; i++)
            {
                var hit = SnapOverlapBuffer[i];
                if (hit != null &&
                    hit.TryGetComponent<BaseMineable>(out var mineable) &&
                    mineable.resourceType == type &&
                    mineable.CanHarvestAutomatically)
                {
                    candidatePos = mineable.transform.position;
                    foundNode = mineable;
                    return;
                }
            }
        }

        private void UpdateMovingToTarget()
        {
            if (_targetNode != null)
                _targetWorldPos = _targetNode.transform.position;

            Vector3 desired = new(_targetWorldPos.x, CruiseHeight, _targetWorldPos.z);
            if (FlyToward(desired, ActiveFlightSpeed, arriveDist: 0.75f))
            {
                if (_loggingTrip != null)
                {
                    _cargoAmount = ForestLoggingCamp.LoadTimber(_droneIndex);
                    if (_cargoAmount > 0)
                    {
                        _timberBundle.gameObject.SetActive(true);
                        _state = DroneState.ReturningToBase;
                    }
                    return;
                }
                // Re-try snapping right on arrival in case player streamed nodes nearby while we flew
                if (ReferenceEquals(_targetNode, null))
                    TrySnapToNearbyNode(_targetResource, ref _targetWorldPos, out _targetNode);

                _state = DroneState.Mining;
                _stateTimer = MineDuration;
                _laserTickTimer = 0.08f;

                var info = ResourceCatalog.Get(_targetResource);
                SetEyeColor(new Color(0.35f, 1.00f, 0.45f));
                MaterialPalette.SetAlbedo(_laserMat, info.PrimaryColor);
                MaterialPalette.SetEmission(_laserMat, info.PrimaryColor * 1.4f);
            }
        }

        private void UpdateMining()
        {
            _stateTimer -= Time.deltaTime;
            _laserTickTimer -= Time.deltaTime;

            if (_targetNode != null)
                _targetWorldPos = _targetNode.transform.position;

            // Aim and pulse the laser beam from drone belly down to the resource node
            Vector3 impactPos = _targetWorldPos + new Vector3(0f, 0.75f, 0f);
            if (_laserBeam != null)
            {
                Vector3 start = _bodyRoot.TransformPoint(new Vector3(0f, -0.14f, 0.43f));
                Vector3 delta = impactPos - start;
                float len = Mathf.Max(0.2f, delta.magnitude);
                _laserBeam.position = (start + impactPos) * 0.5f;
                _laserBeam.up = delta / len;
                float pulse = 0.055f + 0.022f * Mathf.Sin(Time.time * 28f + _hoverPhase);
                _laserBeam.localScale = new Vector3(pulse, len * 0.5f, pulse);
                if (!_laserBeam.gameObject.activeSelf) _laserBeam.gameObject.SetActive(true);
            }

            if (_laserTickTimer <= 0f)
            {
                _laserTickTimer = 0.28f;
                var info = ResourceCatalog.Get(_targetResource);
                WorldVfxManager.SpawnLaserSparks(impactPos, info.PrimaryColor);
                if (_targetNode != null)
                    _targetNode.PlayDroneLaserHitFeedback();
            }

            if (_stateTimer > 0f) return;

            if (_laserBeam != null) _laserBeam.gameObject.SetActive(false);

            // A remote trip without streamed nodes is virtual. A trip that selected a real node
            // must claim that node before granting cargo, even if Unity has since destroyed it.
            if (!ReferenceEquals(_targetNode, null))
            {
                if (!_targetNode || !_targetNode.HarvestByDrone())
                {
                    _state = DroneState.Seeking;
                    return;
                }
                _targetNode = null;
            }

            var ring = BiomeRingCatalog.GetByResource(_targetResource);
            _cargoAmount = CargoPerTrip(ring);

            var res = ResourceCatalog.Get(_targetResource);
            if (ForestArtStyle.Detailed)
            {
                _cargoPod.GetComponent<MeshFilter>().sharedMesh = OreDepositArt.CargoMesh(_targetResource);
                _cargoPod.GetComponent<MeshRenderer>().sharedMaterial = OreDepositArt.CargoMaterial(_targetResource);
            }
            else
            {
                MaterialPalette.SetAlbedo(_cargoMat, res.PrimaryColor);
                MaterialPalette.SetEmission(_cargoMat, res.EmissionColor + res.PrimaryColor * 0.25f);
            }
            if (_timberRig != null && _targetResource == ResourceType.Wood)
                _timberBundle.gameObject.SetActive(true);
            else if (_cargoPod != null) _cargoPod.gameObject.SetActive(true);

            SetEyeColor(_timberRig != null && _targetResource == ResourceType.Wood ? new Color(.22f,.89f,1f) : res.PrimaryColor);
            _state = DroneState.ReturningToBase;
        }

        private void UpdateReturningToBase()
        {
            Vector3 dropSpot = GetShredderDropHoverPos();
            if (FlyToward(dropSpot, ActiveFlightSpeed * 1.08f, arriveDist: 0.9f))
            {
                TryDepositOrOrbit();
            }
        }

        private void UpdateOrbitingFullSilo()
        {
            if (TryUnloadCargo()) return;

            _orbitAngle += 55f * Time.deltaTime;
            float rad = _orbitAngle * Mathf.Deg2Rad;
            Vector3 center = GetBaseCenter();
            float orbitRadius = 3.2f + (_droneIndex % 3) * 0.65f;
            Vector3 orbitTarget = center + new Vector3(Mathf.Cos(rad) * orbitRadius, CruiseHeight + 0.6f, Mathf.Sin(rad) * orbitRadius);
            FlyToward(orbitTarget, BaseFlightSpeed * 0.65f, arriveDist: 0.1f);
        }

        private void TryDepositOrOrbit()
        {
            if (TryUnloadCargo()) return;
            SetEyeColor(new Color(1.00f, 0.55f, 0.12f));
            _state = DroneState.OrbitingFullSilo;
        }

        private bool TryUnloadCargo()
        {
            var econ = EconomyManager.Instance;
            if (econ == null) return false;
            if (!EconomyManager.BypassesSilo(_targetResource))
            {
                if (econ.IsSiloFull) return false;
                if (_depot == null && MegaShredderController.Instance != null)
                    MegaShredderController.Instance.TryGetComponent(out _depot);
                if (_depot != null && !_depot.HasSpaceAfterPlayerDelivery(econ.MaxSiloCapacity - econ.TotalSiloStored, _cargoAmount))
                    return false;
            }

            double accepted = econ.DepositToSilo(_targetResource, _cargoAmount, allowSingleStackOverflow: true);
            if (accepted <= 0) return false;
            DroneFleetManager.Instance?.RecordDelivery(_targetResource, accepted);
            if (_timberRig != null && _targetResource == ResourceType.Wood && MegaShredderController.Instance != null)
                _timberRig.Release(MegaShredderController.Instance.HopperDropTarget);
            if (_loggingTrip != null)
            {
                _loggingTrip.loggingTimber = Math.Max(0, _loggingTrip.loggingTimber - accepted);
                ForestExpedition.Instance.NotifyLoggingDelivery();
            }

            if (DroneFleetManager.Instance != null && DroneFleetManager.Instance.TryConsumeDeliveryPopupSlot())
            {
                var res = ResourceCatalog.Get(_targetResource);
                bool woodDelivery = _timberRig != null && _targetResource == ResourceType.Wood;
                FloatingTextManager.Spawn(
                    woodDelivery ? GetBaseCenter() + new Vector3(-4.75f, 1.18f, 1.72f) :
                        GetShredderDropHoverPos() + Vector3.up * .35f,
                    woodDelivery ? $"Dronă +{new BigDouble(accepted).Format()} lemn" :
                        $"+{new BigDouble(_cargoAmount).Format()} {res.ShortNameRO} (Dronă)",
                    woodDelivery ? new Color(1f, .86f, .63f) : res.PrimaryColor,
                    woodDelivery ? .75f : .82f,
                    0.90f);
            }

            _cargoAmount = 0.0;
            if (_cargoPod != null) _cargoPod.gameObject.SetActive(false);
            if (_timberBundle != null) _timberBundle.gameObject.SetActive(false);
            _state = DroneState.Seeking;
            return true;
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
