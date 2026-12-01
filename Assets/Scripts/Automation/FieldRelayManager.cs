using System;
using System.Collections.Generic;
using PurrNet;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProgressiveSample
{
    /// <summary>
    /// Deployable Field Extraction Relays ([G]):
    /// Lets the player drop up to 6 procedural 3D relay pylons anywhere across the 5 km planet.
    /// Completed relays receive carried stacks for the central silo or the active industry,
    /// and each Relay periodically vacuums nearby loose loot directly into the Silo.
    /// </summary>
    public partial class FieldRelayManager : MonoBehaviour
    {
        public static FieldRelayManager Instance { get; private set; }
        public const int QuarryRelayCost = 3;
        public const float ForgeUpgradeRange = 6f;

        private class RelayNode
        {
            public Vector3 Position;
            public GameObject Root;
            public Transform Crystal;
            public Transform Halo;
            public Transform FocusLens;
            public RelayIntakeArt Intake;
            public WorkshopProcessArt Process;
            public double PressCycleSeconds;
            public Material GlowMat;
            public Rect? WorkshopFootprint;
            public float VacuumTimer;
            public float PopupCooldown;
            public float BlockedUntil;
            public float DeliveryUntil;
            public string LastDelivery;
        }

        private readonly List<RelayNode> _relays = new();
        private readonly List<Vector3> _positionsView = new();
        private readonly Collider[] _sweepBuffer = new Collider[32];
        private float _playerDrainTimer;
        private float _fullSiloWarnCooldown;
        private int _lootLayerMask = -1;
        private Base _depot;
        private RelayNode _quarryRelay;
        private RelayNode _goldRelay;
        private RelayNode _crystalRelay;
        private Transform _excavatorWheel;
        private GoldDrillVisual _goldDrill;
        private bool _shuttingDown;

        public bool QuarryRelayBuilt => _quarryRelay != null;
        public Vector3 QuarryRelayPosition => _quarryRelay?.Position ?? Vector3.zero;
        public Vector3 GoldRelayPosition => _goldRelay?.Position ?? (GoldExpedition.Instance != null ? GoldExpedition.Instance.GoldEntryPosition : Vector3.zero);
        internal Vector3? GoldCastingPosition => _goldRelay?.Process?.CastingPosition;
        internal Vector3? CrystalChargingPosition => _crystalRelay?.Process?.ChargingPosition;
        internal Vector3? GoldDrillPosition => _goldDrill ? _goldDrill.transform.position : (Vector3?)null;
        public Vector3 CrystalRelayPosition => _crystalRelay?.Position ?? (CrystalExpedition.Instance != null ? CrystalExpedition.Instance.CrystalEntryPosition : Vector3.zero);
        public int ActiveRelayCount => _relays.Count - (QuarryRelayBuilt ? 1 : 0) - (_goldRelay != null ? 1 : 0) - (_crystalRelay != null ? 1 : 0);
        public int MaxRelayCount => PlayerUpgrades.FieldRelayCount;
        public IReadOnlyList<Vector3> RelayPositions => _positionsView;
        internal MachineStatus GetRelayStatus(int index, out Transform machine)
        {
            var relay = _relays[index];
            machine = relay.Root.transform;
            return ReadStatus(relay);
        }

        internal bool TryGetIndustryStatus(ResourceType resource, out MachineStatus status)
        {
            var station = resource switch
            {
                ResourceType.Copper when EconomyManager.Instance && EconomyManager.Instance.CopperExtractorBuilt => _quarryRelay,
                ResourceType.Gold => _goldRelay,
                ResourceType.Crystal => _crystalRelay,
                _ => null
            };
            status = station == null ? default : ReadStatus(station);
            return station != null;
        }

        public event Action<Vector3, bool> OnRelayDeployed; // (pos, wasRelocated)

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
            _shuttingDown = true;
            for (int i = _relays.Count - 1; i >= 0; i--)
                DestroyRelayAt(i);
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (_fullSiloWarnCooldown > 0f)
                _fullSiloWarnCooldown -= Time.deltaTime;

            TrimExcessRelaysIfNeeded();
            if (_goldRelay == null && EconomyManager.RoutesToGoldMint(ResourceType.Gold))
                RestoreGoldRelay(GoldExpedition.Instance.GoldEntryPosition);
            if (_crystalRelay == null && EconomyManager.RoutesToCapacitorPress(ResourceType.Crystal))
                RestoreCrystalRelay(CrystalExpedition.Instance.CrystalEntryPosition);
            RefreshCrystalPress(_crystalRelay);
            if (!_goldDrill && _goldRelay != null && EconomyManager.Instance != null && EconomyManager.Instance.GoldDrillBuilt)
            {
                _goldDrill = GoldDrillVisual.Build(_goldRelay.Root.transform);
            }
            if (EconomyManager.Instance != null && EconomyManager.Instance.CopperExtractorBuilt && _quarryRelay != null)
            {
                if (!_excavatorWheel) _excavatorWheel = BuildExcavator(_quarryRelay.Root.transform);
                var economy = EconomyManager.Instance;
                if (economy.CopperCoils < int.MaxValue)
                {
                    float phase = (float)(economy.CaptureGoldIndustry().extractorOre / AlloyRefineryController.CopperPerCoil);
                    _excavatorWheel.localRotation = Quaternion.Euler(0, 0, 90) *
                        Quaternion.AngleAxis(-phase * (WorkshopUI.ReducedMotion ? 360f : 720f), Vector3.up);
                }
            }
            AdvanceConstruction(Time.deltaTime);
            HandleRelayHotkeys();
            UpdateRelays();
        }

        private void TrimExcessRelaysIfNeeded()
        {
            int maxAllowed = MaxRelayCount;
            while (ActiveRelayCount > maxAllowed)
                DestroyRelayAt(_relays.FindLastIndex(IsOrdinaryRelay));
        }

        private void HandleRelayHotkeys()
        {
            if (WorkshopUI.MenuOpen) return;
            var kb = Keyboard.current;
            if (kb == null || (!kb.gKey.wasPressedThisFrame && !kb.jKey.wasPressedThisFrame)) return;

            var player = PlayerSuck.LocalInstance;
            if (player == null) return;

            Vector3 playerPos = new(player.transform.position.x, 0f, player.transform.position.z);
            if (kb.jKey.wasPressedThisFrame)
            {
                var economy = EconomyManager.Instance;
                if (!QuarryRelayBuilt || economy == null || !EconomyManager.RoutesToCopperForge(ResourceType.Copper)) return;
                if (!TryUpgradeQuarryForge(playerPos))
                {
                    string hint = !InUpgradeRange(playerPos) ? "Apropie-te de releul carierei (6 m)." :
                        economy.NextCopperForgeCost == 0 ? "Forja are deja ambele module." :
                        $"Modul de forjă · {economy.CopperCoils}/{economy.NextCopperForgeCost} bobine";
                    FloatingTextManager.Spawn(playerPos + Vector3.up * 2f, hint, new Color(1f, 0.72f, 0.24f));
                }
                return;
            }
            if (IsBuilding)
            {
                FloatingTextManager.Spawn(playerPos + Vector3.up * 2f, BuildStatusText, WorkshopUI.Honey);
                return;
            }
            if (ForestExpedition.Instance != null && ForestExpedition.Instance.CopperUnlocked && InQuarry(playerPos) &&
                !kb.leftShiftKey.isPressed && !kb.rightShiftKey.isPressed)
            {
                if (!TryDeployQuarryRelay(playerPos))
                {
                    string hint = $"Releul carierei cere {QuarryRelayCost} bobine.";
                    if (MaxRelayCount > 0) hint += " [Shift+G] Releu de câmp.";
                    FloatingTextManager.Spawn(playerPos + Vector3.up * 2f, hint, new Color(1f, 0.72f, 0.24f));
                }
                return;
            }
            if (CopperExpedition.Instance != null && CopperExpedition.Instance.GoldUnlocked &&
                InGold(playerPos) && !kb.leftShiftKey.isPressed && !kb.rightShiftKey.isPressed)
            {
                if (!TryDeployGoldRelay(playerPos))
                    FloatingTextManager.Spawn(playerPos + Vector3.up * 2f, "Trimite 6 aur la postul de la intrare pentru primul lingou.", Color.yellow);
                return;
            }
            if (GoldExpedition.Instance != null && GoldExpedition.Instance.CrystalUnlocked &&
                InRing(playerPos, ResourceType.Crystal) && !kb.leftShiftKey.isPressed && !kb.rightShiftKey.isPressed)
            {
                if (!TryDeployCrystalRelay(playerPos))
                    FloatingTextManager.Spawn(playerPos + Vector3.up * 2f, "Descarcă 5 cristale la presa de la intrare pentru primul condensator.", new Color(.86f, .62f, 1f));
                return;
            }

            if (MaxRelayCount <= 0)
            {
                FloatingTextManager.Spawn(
                    player.transform.position + Vector3.up * 2.1f,
                    "Relee de teren · [B] → Automatizare",
                    new Color(1.00f, 0.72f, 0.24f),
                    1.05f,
                    1.4f);
                return;
            }

            Vector3 center = ProceduralWorldRings.Instance != null
                ? ProceduralWorldRings.Instance.WorldCenter
                : Vector3.zero;

            if ((playerPos - center).sqrMagnitude < 16f * 16f)
            {
                FloatingTextManager.Spawn(
                    player.transform.position + Vector3.up * 2.1f,
                    "Depărtează-te de Bază (>16m) pentru Releu!",
                    new Color(1.00f, 0.60f, 0.28f),
                    1.00f,
                    1.3f);
                return;
            }

            TryDeployFieldRelay(playerPos);
        }

        private bool IsOrdinaryRelay(RelayNode relay) => relay != _quarryRelay && relay != _goldRelay && relay != _crystalRelay;

        internal int WorkshopLayoutVersion { get; private set; }

        internal bool CoversOre(Vector3 position, float radius)
        {
            foreach (var relay in _relays)
            {
                if (!relay.WorkshopFootprint.HasValue) continue;
                Rect bounds = relay.WorkshopFootprint.Value;
                float x = Mathf.Clamp(position.x, bounds.xMin, bounds.xMax) - position.x;
                float z = Mathf.Clamp(position.z, bounds.yMin, bounds.yMax) - position.z;
                if (x*x + z*z <= radius*radius) return true;
            }
            return false;
        }

        private void UpdateWorkshopClearance()
        {
            if (_shuttingDown) return;
            WorkshopLayoutVersion++;
            if (InstanceHandler.TryGetInstance(out ResourceSpawner spawner) && spawner)
                spawner.UpdateWorkshopClearance(this);
        }
        private static bool InGold(Vector3 position) => InRing(position, ResourceType.Gold);
        private static bool InQuarry(Vector3 position) => InRing(position, ResourceType.Copper);

        private static bool InRing(Vector3 position, ResourceType resource)
        {
            Vector3 center = ProceduralWorldRings.Instance != null ? ProceduralWorldRings.Instance.WorldCenter : Vector3.zero;
            float radius = new Vector2(position.x - center.x, position.z - center.z).magnitude;
            return BiomeRingCatalog.GetAtDistance(radius).ResourceType == resource;
        }

        private bool InUpgradeRange(Vector3 position) => AlloyRefineryController.WithinForgeRange(position, QuarryRelayPosition);

        public bool TryUpgradeQuarryForge(Vector3 position)
        {
            var economy = EconomyManager.Instance;
            if (!QuarryRelayBuilt || economy == null || !EconomyManager.RoutesToCopperForge(ResourceType.Copper) ||
                !InUpgradeRange(position) || !economy.TryUpgradeCopperForge()) return false;
            SaveManager.Instance?.SaveGame();
            ProceduralAudioBank.PlayBuySuccess();
            FloatingTextManager.Spawn(QuarryRelayPosition + Vector3.up * 3f,
                $"Modul de forjă {economy.CopperForgeTier}/2 montat", new Color(1f, .74f, .32f));
            return true;
        }

        public void RestoreQuarryRelay(bool built, Vector3 position)
        {
            if (_quarryRelay != null) DestroyRelayAt(_relays.IndexOf(_quarryRelay));
            if (built && InQuarry(position)) _quarryRelay = SpawnRelayAt(position, true);
        }

        public void RestoreGoldRelay(Vector3 position)
        {
            if (_goldRelay != null) DestroyRelayAt(_relays.IndexOf(_goldRelay));
            if (CopperExpedition.Instance == null || !CopperExpedition.Instance.GoldUnlocked || GoldExpedition.Instance == null) return;
            bool built = EconomyManager.Instance != null && EconomyManager.Instance.CopperExtractorBuilt;
            if (!built && GoldExpedition.Instance.CrystalUnlocked) return;
            if (!built || !InGold(position)) position = GoldExpedition.Instance.GoldEntryPosition;
            _goldRelay = SpawnRelayAt(position, gold: true);
        }

        public void RestoreCrystalRelay(Vector3 position)
        {
            if (_crystalRelay != null) DestroyRelayAt(_relays.IndexOf(_crystalRelay));
            if (CrystalExpedition.Instance == null || GoldExpedition.Instance == null || !GoldExpedition.Instance.CrystalUnlocked) return;
            bool built = EconomyManager.Instance != null && EconomyManager.Instance.GoldDrillBuilt;
            if (!built || !InRing(position, ResourceType.Crystal)) position = CrystalExpedition.Instance.CrystalEntryPosition;
            _crystalRelay = SpawnRelayAt(position, photonic: true);
        }

        private static Transform BuildExcavator(Transform relay)
        {
            var rig = new GameObject("Excavator de cupru").transform;
            rig.SetParent(relay, false);
            rig.localPosition = Vector3.right * 2.4f;
            var steel = MaterialPalette.Get(new Color(.2f, .22f, .24f), .55f, .65f);
            var yellow = MaterialPalette.Get(new Color(.94f, .59f, .1f), .45f, .55f);
            var metal = MaterialPalette.Get(new Color(.55f, .62f, .66f), .6f, .55f);
            var glass = MaterialPalette.Get(new Color(.12f, .37f, .46f), .72f, .24f);
            var frame = ProceduralMeshKit.GetChassisMesh();
            for (int side = -1; side <= 1; side += 2)
            {
                AddPart("Șenilă", rig, frame, steel, new Vector3(side * .67f, .04f, 0), new Vector3(.43f, .7f, 1.5f));
                for (int i = -1; i <= 1; i++)
                {
                    var roller = AddPart("Galet", rig, ProceduralMeshKit.GetCoinMesh(), metal,
                        new Vector3(side * 1.03f, .27f, i * .72f), new Vector3(.83f, .8f, .83f));
                    roller.localRotation = Quaternion.Euler(0, 0, -side * 90);
                }
            }
            AddPart("Turelă", rig, frame, yellow, new Vector3(0, .54f, -.06f), new Vector3(.94f, .66f, 1.05f));
            AddPart("Cabină vitrată", rig, frame, glass, new Vector3(.36f, 1.05f, -.40f), new Vector3(.47f, 1.05f, .55f));
            AddPart("Acoperiș", rig, frame, yellow, new Vector3(.36f, 1.87f, -.40f), new Vector3(.5f, .14f, .58f));
            Vector3 pivot = new(-.22f, .94f, .08f);
            Vector3 joint = new(-.22f, 2.62f, 1.34f);
            Vector3 axle = new(-.22f, .80f, 2.70f);
            void Arm(string name, Vector3 from, Vector3 to, float width, Material material)
            {
                Vector3 span = to - from;
                var part = AddPart(name, rig, ProceduralMeshKit.GetPylonMesh(), material, from,
                    new Vector3(width, span.magnitude / 2.35f, width));
                part.localRotation = Quaternion.FromToRotation(Vector3.up, span);
            }
            Arm("Braț principal", pivot, joint, .68f, yellow);
            Arm("Balansier", joint, axle, .54f, yellow);
            Arm("Piston hidraulic", pivot + Vector3.right * .24f + Vector3.forward * .50f,
                Vector3.Lerp(joint, axle, .24f) + Vector3.right * .24f, .15f, metal);
            var wheel = AddPart("Roată cu cupe", rig, ProceduralMeshKit.GetSawbladeMesh(), metal, axle, Vector3.one * 1.65f);
            wheel.localRotation = Quaternion.Euler(0, 0, 90);
            AddPart("Butuc", wheel, ProceduralMeshKit.GetCoinMesh(), yellow, Vector3.down * .09f, new Vector3(1f, 2.5f, 1f));
            if (ForestArtStyle.Detailed) RelayWorkshopArt.BucketWheel(wheel);
            return wheel;
        }

        private RelayNode SpawnRelayAt(Vector3 worldPos, bool quarry = false, bool gold = false, bool photonic = false)
        {
            worldPos.y = 0f;
            var root = new GameObject($"FieldRelay_{_relays.Count + 1}");
            root.transform.SetParent(transform, false);
            root.transform.position = worldPos;
            bool workshop = ForestArtStyle.Detailed && (quarry || gold || photonic);
            ResourceType workshopType = quarry ? ResourceType.Copper : gold ? ResourceType.Gold : photonic ? ResourceType.Crystal : ResourceType.Wood;
            if (workshop)
                RelayWorkshopArt.Build(root.transform, workshopType);
            else if (quarry)
                RelayWorkshopArt.CompactWindingBench(root.transform);
            else if (gold)
                RelayWorkshopArt.CompactAssayBench(root.transform);

            var steelMat = MaterialPalette.Get(new Color(0.16f, 0.20f, 0.27f), 0.55f, 0.70f);
            var glowColor = photonic ? new Color(.76f, .33f, 1f) : gold ? new Color(1f, .78f, .21f) : new Color(0.18f, 0.90f, 1.00f);
            var glowMat = MaterialPalette.CreateDynamic(glowColor, 0.90f, 0.30f, glowColor * 1.25f);

            // Base pedestal + tall antenna pylon + spinning energy crystal + orbital halo + sky beam
            RelayIntakeArt intake = null;
            Transform crystal = null, halo = null;
            if (ForestArtStyle.Detailed) intake = new RelayIntakeArt(root.transform, workshopType);
            else
            {
                AddPart("Pedestal", root.transform, ProceduralMeshKit.GetChassisMesh(), steelMat,
                Vector3.zero, new Vector3(0.95f, 0.45f, 0.95f));
                AddPart("Pylon", root.transform, ProceduralMeshKit.GetPylonMesh(), steelMat,
                Vector3.zero, new Vector3(0.95f, 1.25f, 0.95f));
                crystal = AddPart("CoreCrystal", root.transform, ProceduralMeshKit.GetCrystalMesh(), glowMat,
                new Vector3(0f, 3.0f, 0f), new Vector3(1.05f, 1.45f, 1.05f));
                halo = AddPart("EnergyHalo", root.transform, ProceduralMeshKit.GetPylonHaloMesh(), glowMat,
                new Vector3(0f, 2.35f, 0f), new Vector3(1.15f, 0.65f, 1.15f));
            }
            Transform focusLens = null, compactSocket = null;
            if (photonic && !workshop)
            {
                var platen = AddPart("Presa de condensatori", root.transform, ProceduralMeshKit.GetChassisMesh(), steelMat,
                    new Vector3(1.24f, 0, 0), new Vector3(.73f, .72f, .73f));
                AddPart("Cavitate optică", platen, ProceduralMeshKit.GetHopperMesh(), glowMat,
                    Vector3.up * .74f, Vector3.one * .72f);
                compactSocket = AddPart("Contactul presei", root.transform, ProceduralMeshKit.GetCoinMesh(), steelMat,
                    root.transform.InverseTransformPoint(platen.TransformPoint(Vector3.up * 1.2f)), Vector3.one);
                var lensMat = MaterialPalette.Get(new Color(.32f, .84f, 1f), .85f, .2f, new Color(.13f, .72f, .95f));
                focusLens = AddPart("Lentilă de focalizare", platen, ProceduralMeshKit.GetPylonHaloMesh(), lensMat,
                    Vector3.up * 1.85f, new Vector3(.84f, .85f, .84f));
            }
            else if (photonic)
            {
                focusLens = AddPart("Lentilă de focalizare", root.transform, ProceduralMeshKit.GetPylonHaloMesh(), glowMat,
                    new Vector3(-2.03f,1.04f,-.41f),new Vector3(.74f,.60f,.74f));
            }

            // Subtle tall cyan sky-beam so the player can spot their Field Relay across dense forests
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "RelaySkyBeam";
            Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = workshop ? new Vector3(0f, 7.1f, 0f) : new Vector3(0f, 11f, 0f);
            beam.transform.localScale = workshop ? new Vector3(.06f, 3.8f, .06f) : new Vector3(0.14f, 11f, 0.14f);
            if (intake != null)
            {
                beam.transform.position = intake.Beacon + Vector3.up * 3.6f;
                beam.transform.localScale = new Vector3(.038f,3.6f,.038f);
            }
            var beamMr = beam.GetComponent<MeshRenderer>();
            beamMr.sharedMaterial = glowMat;
            beamMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var node = new RelayNode
            {
                Position = worldPos,
                Root = root,
                Crystal = crystal,
                Halo = halo,
                Intake = intake,
                Process = quarry || gold || photonic ? new WorkshopProcessArt(root.transform, workshopType, compactSocket) : null,
                FocusLens = focusLens,
                GlowMat = glowMat,
                WorkshopFootprint = workshop ? RelayWorkshopArt.Footprint(worldPos, workshopType) : null,
                VacuumTimer = 0.3f,
                PopupCooldown = 0f
            };

            _relays.Add(node);
            MachineStatusSign.Register(root.transform, new Vector3(1.1f, 2.7f, .4f), () => ReadStatus(node));
            _positionsView.Add(worldPos);
            if (workshop) UpdateWorkshopClearance();
            if (photonic) RefreshCrystalPress(node);
            return node;
        }

        private static void RefreshCrystalPress(RelayNode node)
        {
            var economy = EconomyManager.Instance;
            if (node == null || economy == null || node.PressCycleSeconds == economy.CapacitorCycleSeconds) return;
            node.PressCycleSeconds = economy.CapacitorCycleSeconds;
            bool focused = node.PressCycleSeconds < EconomyManager.CapacitorSeconds;
            node.FocusLens.gameObject.SetActive(focused);
        }

        private MachineStatus ReadStatus(RelayNode node)
        {
            var econ = EconomyManager.Instance;
            if (!econ) return new MachineStatus("Releu", "", "În așteptare", "", WorkshopUI.Muted);
            if (node == _crystalRelay)
            {
                string action = econ.GoldDrillBuilt ? "G · Mută" : "";
                bool pressing = econ.IsChargingCapacitor;
                string detail = $"Cristal {MachineStatus.Quantity(econ.CrystalOre)} · Condensatoare {MachineStatus.Quantity(econ.PhotonicCapacitors)}";
                if (econ.PhotonicCapacitors == int.MaxValue)
                    return new MachineStatus("Presă fotonică", action, "Stoc de ieșire plin", detail, MachineStatus.Warning);
                var progress = econ.CapacitorCharge;
                return pressing
                    ? new MachineStatus("Presă fotonică", action, $"Presează · {econ.CapacitorCycleSeconds:0.#} s/ciclu", detail,
                        new Color32(218, 183, 255, 255), progress)
                    : new MachineStatus("Presă fotonică", action, "Așteaptă cristal",
                        $"Cristal {Math.Floor(econ.CrystalOre):0}/{EconomyManager.CrystalPerCapacitor} · Condensatoare {MachineStatus.Quantity(econ.PhotonicCapacitors)}", WorkshopUI.Muted);
            }
            if (node == _goldRelay)
            {
                string action = econ.CopperExtractorBuilt ? "G · Mută" : "";
                string stock = $"Aur brut {MachineStatus.Quantity(econ.GoldOre)} · Lingouri {MachineStatus.Quantity(econ.GoldIngots)}";
                if (econ.GoldIngots == int.MaxValue)
                    return new MachineStatus("Atelier aurifer", action, "Stoc de ieșire plin", stock, MachineStatus.Warning);
                if (econ.GoldDrillBuilt)
                    return new MachineStatus("Sondă auriferă", action, $"Extrage · 1 lingou/{EconomyManager.GoldDrillSecondsPerIngot:0} s",
                        $"Lingouri în stoc {MachineStatus.Quantity(econ.GoldIngots)}", WorkshopUI.Honey,
                        (float)(econ.CaptureCrystalIndustry().goldDrillSeconds / EconomyManager.GoldDrillSecondsPerIngot));
                if (EconomyManager.RoutesToGoldMint(ResourceType.Gold))
                    return econ.GoldOre >= EconomyManager.GoldPerIngot
                        ? new MachineStatus("Turnătorie de aur", action, "Toarnă un lingou", stock, WorkshopUI.Honey,
                            (float)(econ.CaptureGoldIndustry().mintSeconds / EconomyManager.IngotSeconds))
                        : new MachineStatus("Turnătorie de aur", action, "Așteaptă aur brut",
                            $"Aur {Math.Floor(econ.GoldOre):0}/{EconomyManager.GoldPerIngot} · Lingouri {MachineStatus.Quantity(econ.GoldIngots)}", WorkshopUI.Muted);
                return ReadTransfer(node, "Releu aurifer", action, econ);
            }
            if (node == _quarryRelay)
            {
                var player = PlayerSuck.LocalInstance;
                bool atForge = ForestExpedition.Instance && ForestExpedition.Instance.CopperUnlocked && player && InUpgradeRange(player.transform.position);
                bool canUpgrade = atForge && econ.NextCopperForgeCost > 0 && EconomyManager.RoutesToCopperForge(ResourceType.Copper);
                string action = canUpgrade ? "G Mută · J Modul" : "G Mută";
                if (atForge && !econ.HasCopperWedge) action += canUpgrade ? " · V Pană" : " · V Pană (1 bobină)";
                if (econ.CopperExtractorBuilt)
                {
                    if (econ.CopperCoils == int.MaxValue)
                        return new MachineStatus("Excavator", action, "Stoc de bobine plin", "Cheltuie bobine la atelier", MachineStatus.Warning);
                    string stock = $"{MachineStatus.Quantity(econ.CopperCoils)} bobine în stoc";
                    if (atForge && econ.HasCopperWedge) stock += " · Pană echipată";
                    return new MachineStatus("Excavator", action, "Extrage cupru", stock,
                        new Color32(255, 185, 133, 255), (float)(econ.CaptureGoldIndustry().extractorOre / AlloyRefineryController.CopperPerCoil));
                }
                if (atForge && node.BlockedUntil <= Time.time && node.DeliveryUntil <= Time.time)
                    return new MachineStatus("Releu carieră", action, "Așteaptă marfă",
                        econ.HasCopperWedge ? "Pană de minerit echipată" : "Pană de minerit · 1 bobină", WorkshopUI.Muted);
                return ReadTransfer(node, "Releu carieră", action, econ);
            }
            return ReadTransfer(node, "Releu de câmp", "", econ);
        }

        private static MachineStatus ReadTransfer(RelayNode node, string title, string action, EconomyManager econ)
        {
            if (node.BlockedUntil > Time.time && econ.IsSiloFull)
                return new MachineStatus(title, action, "Transfer blocat", "Siloz plin la bază", MachineStatus.Warning, 1f);
            if (node.DeliveryUntil > Time.time)
                return new MachineStatus(title, action, "Transferă resurse", node.LastDelivery, WorkshopUI.Mint);
            return new MachineStatus(title, action, "Așteaptă marfă", "Atrage resursele din apropiere", WorkshopUI.Muted);
        }

        private void UpdateRelays()
        {
            if (_relays.Count == 0) return;

            float dt = Time.deltaTime;
            float rangeMult = ResearchManager.RelayRangeMultiplier;
            float transferRadius = 5.6f * rangeMult;
            float transferRadiusSqr = transferRadius * transferRadius;
            float sweepRadius = 11.5f * rangeMult;

            var player = PlayerSuck.LocalInstance;
            var econ = EconomyManager.Instance;
            RelayNode nearestTransferRelay = null;
            float nearestRelaySqr = transferRadiusSqr;

            for (int i = 0; i < _relays.Count; i++)
            {
                var r = _relays[i];
                if (r.Root == null) continue;
                r.Intake?.Tick(dt);
                r.Process?.Tick(econ);

                if (r.Crystal != null)
                    r.Crystal.Rotate(0f, 85f * dt, 0f, Space.Self);
                if (r.Halo != null)
                    r.Halo.Rotate(0f, -65f * dt, 25f * dt, Space.Self);
                if (r.PopupCooldown > 0f)
                    r.PopupCooldown -= dt;

                if (player != null)
                {
                    Vector3 d = player.transform.position - r.Position;
                    d.y = 0f;
                    float distanceSqr = d.sqrMagnitude;
                    if (distanceSqr <= nearestRelaySqr &&
                        (nearestTransferRelay == null || distanceSqr < nearestRelaySqr || r == _quarryRelay))
                    {
                        nearestRelaySqr = distanceSqr;
                        nearestTransferRelay = r;
                    }
                }

                // Periodic ground loot sweep around each Relay
                r.VacuumTimer -= dt;
                if (r.VacuumTimer <= 0f)
                {
                    r.VacuumTimer = 0.55f;
                    SweepGroundLootAround(r, sweepRadius, econ);
                }
            }

            if (nearestTransferRelay != null && player != null && player.currentCapacity > 0 && econ != null && DepotReady())
            {
                if (_depot.AvailableSiloSpace(econ) <= .001 && !player.FirstForgeCargo().HasValue)
                {
                    nearestTransferRelay.BlockedUntil = Time.time + 1f;
                    if (_fullSiloWarnCooldown <= 0f)
                    {
                        _fullSiloWarnCooldown = 1.8f;
                        FloatingTextManager.Spawn(
                            nearestTransferRelay.Position + Vector3.up * 3.4f,
                            "Siloz plin · Mărește turația sau silozul",
                            new Color(1.00f, 0.42f, 0.32f),
                            1.00f,
                            1.3f);
                    }
                }
                else
                {
                    _playerDrainTimer -= dt;
                    if (_playerDrainTimer <= 0f)
                    {
                        _playerDrainTimer = 0.07f;
                        for (int burst = 0; burst < 3 && player.currentCapacity > 0; burst++)
                        {
                            if (!player.TryTakeDelivery(_depot.AvailableSiloSpace(econ), out var stack)) break;
                            var loot = player.SpawnDeliveryLoot(stack);
                            Vector3 departure = loot ? loot.transform.position : player.transform.position;
                            _depot.Launch(loot, stack.ResourceType, stack.StackAmount, departure,
                                nearestTransferRelay.Position, nearestTransferRelay == _quarryRelay);
                        }
                    }
                }
            }
        }

        private bool DepotReady()
        {
            if (!_depot) _depot = FindAnyObjectByType<Base>();
            return _depot;
        }

        private void SweepGroundLootAround(RelayNode relay, float radius, EconomyManager econ)
        {
            if (econ == null || !DepotReady()) return;

            if (_lootLayerMask < 0)
            {
                int lootLayer = LayerMask.NameToLayer("Loot");
                _lootLayerMask = lootLayer >= 0 ? (1 << lootLayer) : (1 << 8);
            }

            int count = Physics.OverlapSphereNonAlloc(relay.Position, radius, _sweepBuffer, _lootLayerMask);
            if (count <= 0) return;

            int swept = 0;

            for (int i = 0; i < count && swept < 6; i++)
            {
                var col = _sweepBuffer[i];
                if (col == null || !col.enabled) continue;
                var loot = col.GetComponentInParent<Loot>();
                if (loot == null || !loot.gameObject.activeInHierarchy) continue;
                if (loot.isSpawned && !loot.isController) continue;
                if (loot.rigidbody != null && loot.rigidbody.isKinematic) continue;
                bool forge = EconomyManager.BypassesSilo(loot.resourceType);
                if (_depot.AvailableSiloSpace(econ) <= .001 && !forge)
                {
                    relay.BlockedUntil = Time.time + 1f;
                    continue;
                }

                bool isCopper = loot.resourceType == ResourceType.Copper;
                // Where sweep ranges overlap, leave nearby copper for the quarry's shipment.
                if (isCopper && relay != _quarryRelay && _quarryRelay != null &&
                    (loot.transform.position - _quarryRelay.Position).sqrMagnitude <= radius * radius) continue;

                _depot.Launch(loot, loot.resourceType, loot.stackAmount, loot.transform.position,
                    relay.Position, relay == _quarryRelay);
                swept++;
            }
        }

        internal Vector3 StartCargoFlight(Vector3 position, bool quarry)
        {
            foreach (var receiver in _relays)
            {
                if (receiver.Position != position || (quarry && receiver != _quarryRelay) || receiver.Intake == null) continue;
                receiver.Intake.CaptureCargo();
                return receiver.Intake.Mouth;
            }
            return position + Vector3.up * 2.35f;
        }

        internal void ShowArrival(Vector3 position, ResourceType type, double amount)
        {
            if (!(amount > 0)) return;
            foreach (var relay in _relays)
            {
                if (relay.Position != position) continue;
                relay.Intake?.FeedCargo();
                relay.DeliveryUntil = Time.time + 1.5f;
                if (relay.PopupCooldown > 0f) return;
                relay.PopupCooldown = .8f;
                string destination = EconomyManager.RoutesToCapacitorPress(type) ? "Presă" :
                    EconomyManager.RoutesToGoldMint(type) ? "Topitorie" :
                    EconomyManager.RoutesToCopperForge(type) ? "Forjă" :
                    type == ResourceType.CoreMatter && CoreExpedition.Instance?.AcceptsMatter == true ? "Regulator" : "Siloz";
                relay.LastDelivery = $"+{new BigDouble(amount).Format()} {ResourceCatalog.Get(type).ShortNameRO} → {destination}";
                FloatingTextManager.Spawn(position + Vector3.up * 3f, relay.LastDelivery, WorkshopUI.Mint, .82f, .85f);
                return;
            }
        }

        private void DestroyRelayAt(int idx)
        {
            if (idx < 0 || idx >= _relays.Count) return;
            var r = _relays[idx];
            if (r == _quarryRelay) { _quarryRelay = null; _excavatorWheel = null; }
            if (r == _goldRelay) { _goldRelay = null; _goldDrill = null; }
            if (r == _crystalRelay) _crystalRelay = null;
            if (r.GlowMat != null) Destroy(r.GlowMat);
            if (r.Root != null) Destroy(r.Root);
            _relays.RemoveAt(idx);
            if (idx < _positionsView.Count)
                _positionsView.RemoveAt(idx);
            if (r.WorkshopFootprint.HasValue) UpdateWorkshopClearance();
        }

        public void ResetAllRelays()
        {
            // Industrial installations and their construction survive prestige.
            if (_construction?.kind == RelayBuildKind.Field) ClearConstruction();
            for (int i = _relays.Count - 1; i >= 0; i--)
                if (IsOrdinaryRelay(_relays[i])) DestroyRelayAt(i);
        }

        public void CollectSavedPositions(List<SavedVector3> target)
        {
            if (target == null) return;
            target.Clear();
            for (int i = 0; i < _relays.Count; i++)
            {
                if (!IsOrdinaryRelay(_relays[i])) continue;
                Vector3 p = _relays[i].Position;
                target.Add(new SavedVector3 { x = p.x, y = p.y, z = p.z });
            }
        }

        public void LoadSavedPositions(List<SavedVector3> saved)
        {
            ResetAllRelays();
            if (saved == null) return;
            int max = Mathf.Max(0, MaxRelayCount);
            for (int i = 0; i < saved.Count && i < max; i++)
            {
                SpawnRelayAt(new Vector3(saved[i].x, 0f, saved[i].z));
            }
        }

        private static Transform AddPart(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }
    }
}
