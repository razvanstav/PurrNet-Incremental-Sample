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

        private class RelayNode
        {
            public Vector3 Position;
            public GameObject Root;
            public Transform Crystal;
            public Transform Halo;
            public Transform Label;
            public Material GlowMat;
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

        public int ActiveRelayCount => _relays.Count;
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
            ResetAllRelays();
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (_fullSiloWarnCooldown > 0f)
                _fullSiloWarnCooldown -= Time.deltaTime;

            TrimExcessRelaysIfNeeded();
            HandleDeployHotkey();
            UpdateRelays();
        }

        private void TrimExcessRelaysIfNeeded()
        {
            int maxAllowed = MaxRelayCount;
            while (_relays.Count > maxAllowed && _relays.Count > 0)
            {
                DestroyRelayAt(_relays.Count - 1);
            }
        }

        private void HandleDeployHotkey()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.gKey.wasPressedThisFrame) return;

            bool menuOpen = (ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen) ||
                            (SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen) ||
                            (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen);
            if (menuOpen) return;

            var player = PlayerSuck.LocalInstance;
            if (player == null) return;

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
            Vector3 playerPos = new(player.transform.position.x, 0f, player.transform.position.z);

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
            if (_relays.Count >= MaxRelayCount)
            {
                DestroyRelayAt(0);
                relocated = true;
            }

            SpawnRelayAt(playerPos);
            WorldVfxManager.SpawnTeleportBurst(playerPos, new Color(0.20f, 0.92f, 1.00f));
            ProceduralAudioBank.PlayWarp();

            FloatingTextManager.Spawn(
                playerPos + Vector3.up * 3.0f,
                relocated
                    ? $"⚡ RELEU RELOCAT ({_relays.Count}/{MaxRelayCount})"
                    : $"⚡ RELEU PLASAT ({_relays.Count}/{MaxRelayCount})",
                new Color(0.24f, 0.92f, 1.00f),
                1.18f,
                1.5f);

            OnRelayDeployed?.Invoke(playerPos, relocated);
        }

        private void SpawnRelayAt(Vector3 worldPos)
        {
            worldPos.y = 0f;
            var root = new GameObject($"FieldRelay_{_relays.Count + 1}");
            root.transform.SetParent(transform, false);
            root.transform.position = worldPos;

            var steelMat = MaterialPalette.Get(new Color(0.16f, 0.20f, 0.27f), 0.55f, 0.70f);
            var glowColor = new Color(0.18f, 0.90f, 1.00f);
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

            // Subtle tall cyan sky-beam so the player can spot their Field Relay across dense forests
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "RelaySkyBeam";
            Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = new Vector3(0f, 11f, 0f);
            beam.transform.localScale = new Vector3(0.14f, 11f, 0.14f);
            var beamMr = beam.GetComponent<MeshRenderer>();
            beamMr.sharedMaterial = glowMat;
            beamMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Floating billboard label
            var labelGo = new GameObject("RelayLabel");
            labelGo.transform.SetParent(root.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 4.65f, 0f);
            var tmp = labelGo.AddComponent<TextMeshPro>();
            var anyTmp = FindFirstObjectByType<TMP_Text>();
            if (anyTmp != null && anyTmp.font != null) tmp.font = anyTmp.font;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 2.8f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.text = "<color=#38BDF8>RELEU EXTRACȚIE</color>\n<size=78%>Transfer automat → Siloz</size>";

            var node = new RelayNode
            {
                Position = worldPos,
                Root = root,
                Crystal = crystal,
                Halo = halo,
                Label = labelGo.transform,
                GlowMat = glowMat,
                VacuumTimer = 0.3f,
                PopupCooldown = 0f
            };

            _relays.Add(node);
            _positionsView.Add(worldPos);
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
            bool playerNearAnyRelay = false;
            RelayNode nearestTransferRelay = null;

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
                    if (d.sqrMagnitude <= transferRadiusSqr)
                    {
                        playerNearAnyRelay = true;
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
            if (playerNearAnyRelay && nearestTransferRelay != null && player != null && player.currentCapacity > 0 && econ != null)
            {
                if (econ.IsSiloFull)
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
                        ResourceType lastType = ResourceType.Wood;
                        int bursts = 0;
                        while (bursts < 3 && player.currentCapacity > 0 && !econ.IsSiloFull)
                        {
                            if (!player.TryTakeOneLoot(out var spawnedLoot, out var stack))
                                break;
                            if (spawnedLoot != null)
                                spawnedLoot.DespawnLoot();

                            econ.DepositToSilo(stack.ResourceType, stack.StackAmount, allowSingleStackOverflow: true);
                            transferredUnits += stack.StackAmount;
                            lastType = stack.ResourceType;
                            bursts++;
                        }

                        if (transferredUnits > 0.0 && nearestTransferRelay.PopupCooldown <= 0f)
                        {
                            nearestTransferRelay.PopupCooldown = 0.65f;
                            var res = ResourceCatalog.Get(lastType);
                            FloatingTextManager.Spawn(
                                nearestTransferRelay.Position + Vector3.up * 3.2f,
                                $"⚡ RELEU → SILOZ (+{new BigDouble(transferredUnits).Format()} {res.ShortNameRO})",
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
            if (econ == null || econ.IsSiloFull) return;

            if (_lootLayerMask < 0)
            {
                int lootLayer = LayerMask.NameToLayer("Loot");
                _lootLayerMask = lootLayer >= 0 ? (1 << lootLayer) : (1 << 8);
            }

            int count = Physics.OverlapSphereNonAlloc(relay.Position, radius, _sweepBuffer, _lootLayerMask);
            if (count <= 0) return;

            int swept = 0;
            double totalAmount = 0.0;
            ResourceType lastType = ResourceType.Wood;

            for (int i = 0; i < count && swept < 6 && !econ.IsSiloFull; i++)
            {
                var col = _sweepBuffer[i];
                if (col == null) continue;
                var loot = col.GetComponentInParent<Loot>();
                if (loot == null || !loot.gameObject.activeInHierarchy) continue;
                if (loot.rigidbody != null && loot.rigidbody.isKinematic) continue;

                econ.DepositToSilo(loot.resourceType, loot.stackAmount, allowSingleStackOverflow: true);
                totalAmount += loot.stackAmount;
                lastType = loot.resourceType;
                loot.DespawnLoot();
                swept++;
            }

            if (totalAmount > 0.0 && relay.PopupCooldown <= 0f)
            {
                relay.PopupCooldown = 0.95f;
                var res = ResourceCatalog.Get(lastType);
                FloatingTextManager.Spawn(
                    relay.Position + Vector3.up * 3.0f,
                    $"+{new BigDouble(totalAmount).Format()} {res.ShortNameRO} (Releu)",
                    res.PrimaryColor,
                    0.82f,
                    0.85f);
            }
        }

        private void DestroyRelayAt(int idx)
        {
            if (idx < 0 || idx >= _relays.Count) return;
            var r = _relays[idx];
            if (r.GlowMat != null) Destroy(r.GlowMat);
            if (r.Root != null) Destroy(r.Root);
            _relays.RemoveAt(idx);
            if (idx < _positionsView.Count)
                _positionsView.RemoveAt(idx);
        }

        public void ResetAllRelays()
        {
            for (int i = _relays.Count - 1; i >= 0; i--)
                DestroyRelayAt(i);
            _relays.Clear();
            _positionsView.Clear();
        }

        public void CollectSavedPositions(List<SavedVector3> target)
        {
            if (target == null) return;
            target.Clear();
            for (int i = 0; i < _relays.Count; i++)
            {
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
