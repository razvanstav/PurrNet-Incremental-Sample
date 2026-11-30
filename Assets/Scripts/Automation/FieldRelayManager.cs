using System;
using System.Collections.Generic;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProgressiveSample
{
    /// <summary>
    /// Deployable Field Extraction Relays ([G]):
    /// Lets the player drop up to 6 procedural 3D relay pylons anywhere across the 5 km planet.
    /// Walking near any Relay instantly beams carried backpack stacks straight into the central Silo,
    /// and each Relay periodically vacuums nearby loose loot directly into the Silo.
    /// </summary>
    public class FieldRelayManager : MonoBehaviour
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
            public Transform Label;
            public Transform FocusLens;
            public double PressCycleSeconds;
            public Material GlowMat;
            public Rect? WorkshopFootprint;
            public float VacuumTimer;
            public float PopupCooldown;
        }

        private readonly List<RelayNode> _relays = new();
        private readonly List<Vector3> _positionsView = new();
        private readonly Collider[] _sweepBuffer = new Collider[32];
        private Camera _mainCam;
        private float _playerDrainTimer;
        private float _fullSiloWarnCooldown;
        private int _lootLayerMask = -1;
        private RelayNode _quarryRelay;
        private RelayNode _goldRelay;
        private RelayNode _crystalRelay;
        private Transform _excavatorWheel;
        private GoldDrillVisual _goldDrill;
        private bool _shuttingDown;

        public bool QuarryRelayBuilt => _quarryRelay != null;
        public Vector3 QuarryRelayPosition => _quarryRelay?.Position ?? Vector3.zero;
        public Vector3 GoldRelayPosition => _goldRelay?.Position ?? (GoldExpedition.Instance != null ? GoldExpedition.Instance.GoldEntryPosition : Vector3.zero);
        public Vector3 CrystalRelayPosition => _crystalRelay?.Position ?? (CrystalExpedition.Instance != null ? CrystalExpedition.Instance.CrystalEntryPosition : Vector3.zero);
        public int ActiveRelayCount => _relays.Count - (QuarryRelayBuilt ? 1 : 0) - (_goldRelay != null ? 1 : 0) - (_crystalRelay != null ? 1 : 0);
        public int MaxRelayCount => PlayerUpgrades.FieldRelayCount;
        public IReadOnlyList<Vector3> RelayPositions => _positionsView;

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
                _goldRelay.Label.GetComponent<TMP_Text>().text = "SONDĂ AURIFERĂ · 1 lingou / 8 s";
            }
            if (EconomyManager.Instance != null && EconomyManager.Instance.CopperExtractorBuilt && _quarryRelay != null)
            {
                if (!_excavatorWheel) _excavatorWheel = BuildExcavator(_quarryRelay.Root.transform);
                _excavatorWheel.Rotate(Vector3.up, -100f * Time.deltaTime, Space.Self);
            }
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
            if (CoreVictoryUI.BlocksGameInput) return;
            var kb = Keyboard.current;
            if (kb == null || (!kb.gKey.wasPressedThisFrame && !kb.jKey.wasPressedThisFrame)) return;

            bool menuOpen = (ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen) ||
                            (SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen) ||
                            (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen);
            if (menuOpen) return;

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
                    "Cumpără RELEE CÂMP [B → 4]!",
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

            bool relocated = false;
            if (ActiveRelayCount >= MaxRelayCount)
            {
                DestroyRelayAt(_relays.FindIndex(IsOrdinaryRelay));
                relocated = true;
            }

            SpawnRelayAt(playerPos);
            WorldVfxManager.SpawnTeleportBurst(playerPos, new Color(0.20f, 0.92f, 1.00f));
            ProceduralAudioBank.PlayWarp();

            FloatingTextManager.Spawn(
                playerPos + Vector3.up * 3.0f,
                relocated
                    ? $"⚡ RELEU RELOCAT ({ActiveRelayCount}/{MaxRelayCount})"
                    : $"⚡ RELEU PLASAT ({ActiveRelayCount}/{MaxRelayCount})",
                new Color(0.24f, 0.92f, 1.00f),
                1.18f,
                1.5f);

            OnRelayDeployed?.Invoke(playerPos, relocated);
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

        private bool InUpgradeRange(Vector3 position)
        {
            Vector3 offset = position - QuarryRelayPosition;
            offset.y = 0f;
            return offset.sqrMagnitude <= ForgeUpgradeRange * ForgeUpgradeRange;
        }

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

        public bool TryDeployQuarryRelay(Vector3 position)
        {
            if (ForestExpedition.Instance == null || !ForestExpedition.Instance.CopperUnlocked || !InQuarry(position)) return false;
            bool relocated = QuarryRelayBuilt;
            if (!relocated && (EconomyManager.Instance == null || !EconomyManager.Instance.TrySpendCopperCoils(QuarryRelayCost)))
                return false;
            RestoreQuarryRelay(true, position);
            SaveManager.Instance?.SaveGame();
            WorldVfxManager.SpawnTeleportBurst(position, new Color(0.20f, 0.92f, 1.00f));
            ProceduralAudioBank.PlayWarp();
            FloatingTextManager.Spawn(position + Vector3.up * 3f, relocated ? "Releu de carieră mutat" : "Carieră conectată la forjă",
                new Color(0.24f, 0.92f, 1f));
            OnRelayDeployed?.Invoke(position, relocated);
            return true;
        }

        public void RestoreQuarryRelay(bool built, Vector3 position)
        {
            if (_quarryRelay != null) DestroyRelayAt(_relays.IndexOf(_quarryRelay));
            if (built && InQuarry(position)) _quarryRelay = SpawnRelayAt(position, true);
        }

        public bool TryDeployGoldRelay(Vector3 position)
        {
            var econ = EconomyManager.Instance;
            if (econ == null || CopperExpedition.Instance == null || !CopperExpedition.Instance.GoldUnlocked || !InGold(position)) return false;
            bool built = econ.CopperExtractorBuilt;
            if (!built && !econ.TryBuildCopperExtractor()) return false;
            if (!QuarryRelayBuilt) RestoreQuarryRelay(true, CopperExpedition.Instance.MonolithPosition - Vector3.forward * 50f);
            RestoreGoldRelay(position);
            ProceduralAudioBank.PlayWarp();
            WorldVfxManager.SpawnTeleportBurst(position, Color.yellow);
            FloatingTextManager.Spawn(position + Vector3.up * 3f, built ? "Releu aurifer mutat" : "Excavatorul extrage cupru · Releu aurifer activ", Color.yellow);
            SaveManager.Instance?.SaveGame();
            OnRelayDeployed?.Invoke(position, built);
            return true;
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

        public bool TryDeployCrystalRelay(Vector3 position)
        {
            var econ = EconomyManager.Instance;
            if (econ == null || GoldExpedition.Instance == null || !GoldExpedition.Instance.CrystalUnlocked ||
                !InRing(position, ResourceType.Crystal)) return false;
            bool relocated = econ.GoldDrillBuilt;
            if (!relocated && !econ.TryBuildGoldDrill()) return false;
            if (_goldRelay == null) RestoreGoldRelay(GoldExpedition.Instance.GoldEntryPosition);
            RestoreCrystalRelay(position);
            SaveManager.Instance?.SaveGame();
            var glow = new Color(.84f, .52f, 1f);
            WorldVfxManager.SpawnTeleportBurst(position, glow);
            ProceduralAudioBank.PlayWarp();
            FloatingTextManager.Spawn(position + Vector3.up * 3f,
                relocated ? "Releu fotonic mutat" : "Sonda auriferă a pornit · Releu fotonic activ", glow);
            OnRelayDeployed?.Invoke(position, relocated);
            return true;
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
            return wheel;
        }

        private RelayNode SpawnRelayAt(Vector3 worldPos, bool quarry = false, bool gold = false, bool photonic = false)
        {
            worldPos.y = 0f;
            var root = new GameObject($"FieldRelay_{_relays.Count + 1}");
            root.transform.SetParent(transform, false);
            root.transform.position = worldPos;
            bool workshop = ForestArtStyle.Detailed && (quarry || gold || photonic);
            ResourceType workshopType = quarry ? ResourceType.Copper : gold ? ResourceType.Gold : ResourceType.Crystal;
            if (workshop)
                RelayWorkshopArt.Build(root.transform, workshopType);

            var steelMat = MaterialPalette.Get(new Color(0.16f, 0.20f, 0.27f), 0.55f, 0.70f);
            var glowColor = photonic ? new Color(.76f, .33f, 1f) : gold ? new Color(1f, .78f, .21f) : new Color(0.18f, 0.90f, 1.00f);
            var glowMat = MaterialPalette.CreateDynamic(glowColor, 0.90f, 0.30f, glowColor * 1.25f);

            // Base pedestal + tall antenna pylon + spinning energy crystal + orbital halo + sky beam
            AddPart("Pedestal", root.transform, ProceduralMeshKit.GetChassisMesh(), steelMat,
                Vector3.zero, new Vector3(0.95f, 0.45f, 0.95f));
            AddPart("Pylon", root.transform, ProceduralMeshKit.GetPylonMesh(), steelMat,
                Vector3.zero, new Vector3(0.95f, 1.25f, 0.95f));
            var crystal = AddPart("CoreCrystal", root.transform, ProceduralMeshKit.GetCrystalMesh(), glowMat,
                new Vector3(0f, 3.0f, 0f), new Vector3(1.05f, 1.45f, 1.05f));
            var halo = AddPart("EnergyHalo", root.transform, ProceduralMeshKit.GetPylonHaloMesh(), glowMat,
                new Vector3(0f, 2.35f, 0f), new Vector3(1.15f, 0.65f, 1.15f));
            Transform focusLens = null;
            if (photonic)
            {
                var platen = AddPart("Presa de condensatori", root.transform, ProceduralMeshKit.GetChassisMesh(), steelMat,
                    new Vector3(1.24f, 0, 0), new Vector3(.73f, .72f, .73f));
                AddPart("Cavitate optică", platen, ProceduralMeshKit.GetHopperMesh(), glowMat,
                    Vector3.up * .74f, Vector3.one * .72f);
                AddPart("Lentilă", platen, ProceduralMeshKit.GetCrystalMesh(), glowMat,
                    Vector3.up * 1.3f, Vector3.one * 1.28f);
                var lensMat = MaterialPalette.Get(new Color(.32f, .84f, 1f), .85f, .2f, new Color(.13f, .72f, .95f));
                focusLens = AddPart("Lentilă de focalizare", platen, ProceduralMeshKit.GetPylonHaloMesh(), lensMat,
                    Vector3.up * 1.85f, new Vector3(.84f, .85f, .84f));
            }

            // Subtle tall cyan sky-beam so the player can spot their Field Relay across dense forests
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "RelaySkyBeam";
            Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = workshop ? new Vector3(0f, 7.1f, 0f) : new Vector3(0f, 11f, 0f);
            beam.transform.localScale = workshop ? new Vector3(.06f, 3.8f, .06f) : new Vector3(0.14f, 11f, 0.14f);
            var beamMr = beam.GetComponent<MeshRenderer>();
            beamMr.sharedMaterial = glowMat;
            beamMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Floating billboard label
            var labelGo = new GameObject("RelayLabel");
            labelGo.transform.SetParent(root.transform, false);
            labelGo.transform.localPosition = workshop ? new Vector3(0f, 2.45f, 3.65f) : new Vector3(0f, 4.65f, 0f);
            var tmp = labelGo.AddComponent<TextMeshPro>();
            var anyTmp = FindFirstObjectByType<TMP_Text>();
            if (anyTmp != null && anyTmp.font != null) tmp.font = anyTmp.font;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 2.8f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.text = gold ? (EconomyManager.Instance.CopperExtractorBuilt ? "RELEU AURIFER · [G] Mută" : "POST AURIFER · Descarcă aur aici") : quarry
                ? "<color=#FFBF79>RELEU DE CARIERĂ</color>\n<size=78%>Transfer la bază · [G] Mută</size>"
                : "<color=#38BDF8>RELEU EXTRACȚIE</color>\n<size=78%>Transfer automat → Bază</size>";

            var node = new RelayNode
            {
                Position = worldPos,
                Root = root,
                Crystal = crystal,
                Halo = halo,
                Label = labelGo.transform,
                FocusLens = focusLens,
                GlowMat = glowMat,
                WorkshopFootprint = workshop ? RelayWorkshopArt.Footprint(worldPos, workshopType) : null,
                VacuumTimer = 0.3f,
                PopupCooldown = 0f
            };

            _relays.Add(node);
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
            string title = economy.GoldDrillBuilt ? "RELEU FOTONIC · [G] Mută" : "PRESĂ FOTONICĂ";
            string recipe = focused ? "Lentilă activă" : $"{EconomyManager.CrystalPerCapacitor} cristale";
            string duration = node.PressCycleSeconds.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("ro-RO"));
            node.Label.GetComponent<TMP_Text>().text = $"{title}\n<size=78%>{recipe} · 1 condensator / {duration} s</size>";
        }

        private void UpdateRelays()
        {
            if (_relays.Count == 0) return;

            if (_mainCam == null)
                _mainCam = Camera.main;
            Quaternion camRot = _mainCam != null ? _mainCam.transform.rotation : Quaternion.identity;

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

                if (r.Crystal != null)
                    r.Crystal.Rotate(0f, 85f * dt, 0f, Space.Self);
                if (r.Halo != null)
                    r.Halo.Rotate(0f, -65f * dt, 25f * dt, Space.Self);
                if (r.Label != null && _mainCam != null)
                    r.Label.rotation = camRot;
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

            // Instant rapid backpack transfer when player stands near any Field Relay
            if (nearestTransferRelay != null && player != null && player.currentCapacity > 0 && econ != null)
            {
                if (econ.IsSiloFull && !player.FirstForgeCargo().HasValue)
                {
                    if (_fullSiloWarnCooldown <= 0f)
                    {
                        _fullSiloWarnCooldown = 1.8f;
                        FloatingTextManager.Spawn(
                            nearestTransferRelay.Position + Vector3.up * 3.4f,
                            "SILOZ PLIN! Mărește RPM sau Silozul",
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
                        double transferredUnits = 0.0;
                        double copper = 0;
                        double gold = 0;
                        double crystal = 0;
                        int bursts = 0;
                        while (bursts < 3 && player.currentCapacity > 0)
                        {
                            ResourceType? onlyType = null;
                            if (econ.IsSiloFull)
                            {
                                onlyType = player.FirstForgeCargo();
                                if (!onlyType.HasValue) break;
                            }
                            if (!player.TryTakeOneLoot(out var spawnedLoot, out var stack, onlyType)) break;
                            if (spawnedLoot != null) spawnedLoot.DespawnLoot();

                            double accepted = econ.DepositToSilo(stack.ResourceType, stack.StackAmount, allowSingleStackOverflow: true);
                            transferredUnits += accepted;
                            if (stack.ResourceType == ResourceType.Copper) copper += accepted;
                            if (stack.ResourceType == ResourceType.Gold) gold += accepted;
                            if (stack.ResourceType == ResourceType.Crystal) crystal += accepted;
                            bursts++;
                        }

                        if (copper > 0 && nearestTransferRelay == _quarryRelay)
                            CopperExpedition.Instance?.NotifyQuarryDelivery(nearestTransferRelay.Position, copper);
                        if (transferredUnits > 0.0 && nearestTransferRelay.PopupCooldown <= 0f)
                        {
                            nearestTransferRelay.PopupCooldown = 0.65f;
                            FloatingTextManager.Spawn(
                                nearestTransferRelay.Position + Vector3.up * 3.2f,
                                RelayDeliveryText(transferredUnits, copper, gold, crystal),
                                new Color(0.24f, 0.92f, 1.00f),
                                0.92f,
                                1.0f);
                        }
                    }
                }
            }
        }

        private void SweepGroundLootAround(RelayNode relay, float radius, EconomyManager econ)
        {
            if (econ == null) return;

            if (_lootLayerMask < 0)
            {
                int lootLayer = LayerMask.NameToLayer("Loot");
                _lootLayerMask = lootLayer >= 0 ? (1 << lootLayer) : (1 << 8);
            }

            int count = Physics.OverlapSphereNonAlloc(relay.Position, radius, _sweepBuffer, _lootLayerMask);
            if (count <= 0) return;

            int swept = 0;
            double totalAmount = 0.0;
            double copper = 0;
            double gold = 0;
            double crystal = 0;

            for (int i = 0; i < count && swept < 6; i++)
            {
                var col = _sweepBuffer[i];
                if (col == null || !col.enabled) continue;
                var loot = col.GetComponentInParent<Loot>();
                if (loot == null || !loot.gameObject.activeInHierarchy) continue;
                if (loot.rigidbody != null && loot.rigidbody.isKinematic) continue;
                bool forge = EconomyManager.BypassesSilo(loot.resourceType);
                if (econ.IsSiloFull && !forge) continue;

                bool isCopper = loot.resourceType == ResourceType.Copper;
                // Where sweep ranges overlap, leave nearby copper for the quarry's shipment.
                if (isCopper && relay != _quarryRelay && _quarryRelay != null &&
                    (loot.transform.position - _quarryRelay.Position).sqrMagnitude <= radius * radius) continue;

                double accepted = econ.DepositToSilo(loot.resourceType, loot.stackAmount, allowSingleStackOverflow: true);
                totalAmount += accepted;
                if (isCopper) copper += accepted;
                if (loot.resourceType == ResourceType.Gold) gold += accepted;
                if (loot.resourceType == ResourceType.Crystal) crystal += accepted;
                loot.DespawnLoot();
                swept++;
            }

            if (copper > 0 && relay == _quarryRelay)
                CopperExpedition.Instance?.NotifyQuarryDelivery(relay.Position, copper);
            if (totalAmount > 0.0 && relay.PopupCooldown <= 0f)
            {
                relay.PopupCooldown = 0.95f;
                FloatingTextManager.Spawn(
                    relay.Position + Vector3.up * 3.0f,
                    RelayDeliveryText(totalAmount, copper, gold, crystal),
                    new Color(0.24f, 0.92f, 1.00f),
                    0.82f,
                    0.85f);
            }
        }

        private static string RelayDeliveryText(double units, double copper, double gold, double crystal)
        {
            string amount = new BigDouble(units).Format();
            if (crystal == units && EconomyManager.RoutesToCapacitorPress(ResourceType.Crystal)) return $"+{amount} cristal → Presă";
            if (gold == units && EconomyManager.RoutesToGoldMint(ResourceType.Gold)) return $"+{amount} aur → Topitorie";
            if (copper == units && EconomyManager.RoutesToCopperForge(ResourceType.Copper)) return $"+{amount} cupru → Forjă";
            return $"+{amount} unități → Bază";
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
            // The quarry installation is permanent; only purchased field slots reset at prestige.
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
