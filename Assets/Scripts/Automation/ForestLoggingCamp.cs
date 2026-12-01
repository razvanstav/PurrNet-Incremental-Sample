using System;
using UnityEngine;

namespace ProgressiveSample
{
    public sealed class ForestLoggingCamp : MonoBehaviour
    {
        public static ForestLoggingCamp Instance { get; private set; }
        public const float ClearanceRadius = 4f;
        public const float CutInterval = 4.5f;
        private const int StorageLoads = 6;

        private Transform _site;
        private Transform _machine;
        private Transform _saw;
        private Transform _feedLog;
        private Transform _driveWheel, _feedShoe;
        private readonly GameObject[] _timberPile = new GameObject[StorageLoads];
        private readonly Collider[] _trees = new Collider[96];
        private int _resourceMask;
        private int _lastLoadedDrone = -1;

        private static ForestExpedition Forest => ForestExpedition.Instance;
        private static bool Built => Forest != null && Forest.LoggingCampBuilt;
        public static double TimberPerLoad => Math.Max(1, Math.Round(PlayerUpgrades.WoodPerTree));
        public static double AvailableTimber => Built ? Math.Max(0, Forest.CaptureState().loggingTimber -
            (DroneFleetManager.Instance?.ReservedLoggingTimber(Forest.CaptureState()) ?? 0)) : 0;
        public static Vector3 PickupPosition => Forest.LoggingCampPosition + new Vector3(1.7f, 0, -.75f);
        public static double WorkforceWoodRate
        {
            get
            {
                if (!Built) return 0;
                int haulers = DroneFleetManager.ForestryDroneCount;
                if (haulers == 0) return 0;
                return TimberPerLoad * Math.Min(1d / CutInterval, haulers / HarvestDrone.LoggingTripSeconds(PickupPosition));
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;

        private void Awake()
        {
            Instance = this;
            _resourceMask = 1 << ProceduralNodeFactory.ResolveResourceLayer();
        }
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (Forest == null) return;
            if (_site == null) BuildAt(Forest.LoggingCampPosition);
            bool built = Built;
            _site.gameObject.SetActive(built || Forest.Stage >= ForestStage.Repaired);
            _machine.gameObject.SetActive(built);
            if (!built) return;

            var state = Forest.CaptureState();
            double load = TimberPerLoad;
            if (state.loggingTimber < load * StorageLoads)
            {
                state.loggingSawProgress += Time.deltaTime;
                _saw.Rotate(0, Time.deltaTime * 700f, 0, Space.Self);
                _feedLog.localPosition = new Vector3(-1.45f + 2.8f * (state.loggingSawProgress / CutInterval), 1.15f, .05f);
                if (_driveWheel)
                {
                    float phase = Mathf.Repeat(state.loggingSawProgress / CutInterval, 1f);
                    _driveWheel.localRotation = Quaternion.Euler(0, 0, -phase * (WorkshopUI.ReducedMotion ? 360f : 1080f));
                    _feedShoe.localPosition = new Vector3(.68f, 1.57f - .14f * Mathf.Sin(Mathf.PI * phase), .05f);
                }
                if (state.loggingSawProgress >= CutInterval)
                {
                    state.loggingSawProgress %= CutInterval;
                    CutNearbyTree();
                    state.loggingTimber += Math.Min(load, load * StorageLoads - state.loggingTimber);
                }
            }

            int visible = Mathf.CeilToInt((float)(AvailableTimber / load));
            for (int i = 0; i < _timberPile.Length; i++)
                if (_timberPile[i].activeSelf != (i < visible)) _timberPile[i].SetActive(i < visible);
        }

        private void CutNearbyTree()
        {
            Vector3 center = Forest.LoggingCampPosition;
            int count = Physics.OverlapSphereNonAlloc(center, 20f, _trees, _resourceMask);
            BaseMineable nearest = null;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var tree = _trees[i].GetComponentInParent<BaseMineable>();
                if (tree == null || tree.resourceType != ResourceType.Wood || !tree.CanHarvestAutomatically) continue;
                float dist = (tree.transform.position - center).sqrMagnitude;
                if (dist >= best) continue;
                best = dist;
                nearest = tree;
            }
            // The camp's timber supply also runs when the forest is beyond the player's streaming radius.
            if (nearest != null) nearest.HarvestByDrone();
        }

        internal static double LoadTimber(int droneIndex)
        {
            double available = AvailableTimber;
            if (available < 1d || Instance == null) return 0;
            var fleet = DroneFleetManager.Instance;
            if (fleet != null && DroneFleetManager.ForestryDroneCount == 2 && Instance._lastLoadedDrone == droneIndex &&
                fleet.IsWaitingAtLoggingCamp(1 - droneIndex)) return 0;
            Instance._lastLoadedDrone = droneIndex;
            return Math.Min(TimberPerLoad, available);
        }

        public static double AdvanceOffline(double elapsed, double transportSeconds)
        {
            if (!Built || !double.IsFinite(elapsed) || elapsed <= 0) return 0;
            var state = Forest.CaptureState();
            double load = TimberPerLoad;
            double work = state.loggingSawProgress + elapsed;
            double cut = Math.Floor(work / CutInterval) * load;
            double budget = WorkforceWoodRate * Math.Clamp(transportSeconds, 0, elapsed);
            double shipped = Math.Floor(Math.Min(state.loggingTimber + cut, budget) / load) * load;
            // Unshipped timber already on the rack survives a prestige that reduces the current load size.
            double storageLimit = Math.Max(StorageLoads * load, state.loggingTimber - shipped);
            state.loggingTimber = Math.Min(storageLimit, state.loggingTimber + cut - shipped);
            state.loggingSawProgress = state.loggingTimber >= StorageLoads * load ? 0f : (float)(work % CutInterval);
            return shipped;
        }

        public static void NotifyOfflineDelivery(double timber)
        {
            if (!Built || !double.IsFinite(timber) || timber <= 0) return;
            int loads = (int)Math.Min(int.MaxValue, Math.Floor(timber / TimberPerLoad));
            if (loads > 0) Forest.NotifyLoggingDelivery(loads);
        }

        private static MachineStatus ReadSawmill()
        {
            var state = Forest.CaptureState();
            double capacity = TimberPerLoad * StorageLoads;
            bool full = state.loggingTimber >= capacity;
            string stock = $"Lemn {state.loggingTimber:0}/{capacity:0} · Drone {DroneFleetManager.ForestryDroneCount}";
            return full
                ? new MachineStatus("Gater", "", "Depozit plin", stock, MachineStatus.Warning, 1f)
                : new MachineStatus("Gater", "", "Taie lemn", stock, WorkshopUI.Mint, state.loggingSawProgress / CutInterval);
        }

        private void BuildAt(Vector3 position)
        {
            _site = new GameObject("Exploatare forestieră").transform;
            _site.SetParent(transform, false);
            _site.position = position;
            var wood = MaterialPalette.Get(new Color(.45f, .23f, .09f), .22f);
            var cutWood = MaterialPalette.Get(new Color(.74f, .49f, .25f), .25f);
            var iron = MaterialPalette.Get(new Color(.18f, .24f, .25f), .48f, .58f);
            var steel = MaterialPalette.Get(new Color(.70f, .77f, .77f), .64f, .72f);
            var paint = MaterialPalette.Get(new Color(.94f, .51f, .09f), .42f, .36f);
            var chassis = ProceduralMeshKit.GetChassisMesh();
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    Part(_site, "Bornă", chassis, paint, new Vector3(x * 2.55f, .01f, z * 1.65f), new Vector3(.20f, .48f, .20f));
            _machine = new GameObject("Gater").transform;
            _machine.SetParent(_site, false);
            MachineStatusSign.Register(_machine, new Vector3(1.7f, 1.8f, .4f), ReadSawmill);
            if (ForestArtStyle.Detailed)
            {
                _machine.gameObject.AddComponent<ForestSawmillArt>().Build();
                (_driveWheel, _feedShoe) = RelayWorkshopArt.SawmillFixtures(_machine);
                _saw = Part(_machine, "Pânză circulară", ProceduralMeshKit.GetSawbladeMesh(), steel,
                    new Vector3(-.34f, 1.36f, .13f), new Vector3(2.24f, 1.34f, 2.24f));
                _feedLog = ForestMachineArt.Timber("Buștean în avans", _machine, 2.25f, .49f);
                _feedLog.localRotation = Quaternion.Euler(0, 90, 0);
                _feedLog.localPosition = new Vector3(-1.45f, 1.15f, .05f);
            }
            else
            {
                Part(_machine, "Batiu", chassis, iron, Vector3.zero, new Vector3(2.2f, .98f, .82f));
                Part(_machine, "Motor", chassis, paint, new Vector3(0, .45f, .60f), new Vector3(.68f, .9f, .45f));
                _saw = Part(_machine, "Pânză circulară", ProceduralMeshKit.GetSawbladeMesh(), steel,
                    new Vector3(0, 1.15f, .22f), new Vector3(1.65f, .9f, 1.65f));
                _feedLog = Part(_machine, "Buștean în avans", chassis, wood, Vector3.zero, new Vector3(.30f, 2.55f, .30f));
                _feedLog.localRotation = Quaternion.Euler(0, 0, 90);
            }
            _saw.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < StorageLoads; i++)
            {
                Vector3 pos = new(1.8f, .18f + (i / 3) * .38f, -1.36f + (i % 3) * .36f);
                Transform timber;
                if (ForestArtStyle.Detailed)
                {
                    timber = ForestMachineArt.Timber("Lemn debitat", _machine, 1.4f, .37f);
                    timber.localPosition = pos + new Vector3(-.61f, .29f, 0);
                    timber.localRotation = Quaternion.Euler(0, 90, 0);
                }
                else
                {
                    timber = Part(_machine, "Lemn debitat", chassis, cutWood, pos, new Vector3(.21f, 1.85f, .21f));
                    timber.localRotation = Quaternion.Euler(0, 0, 90);
                }
                _timberPile[i] = timber.gameObject;
            }
        }

        private static Transform Part(Transform parent, string name, Mesh mesh, Material material, Vector3 offset, Vector3 scale)
        {
            var part = new GameObject(name).transform;
            part.SetParent(parent, false);
            part.localPosition = offset;
            part.localScale = scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }
    }
}
