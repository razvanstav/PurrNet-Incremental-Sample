using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ProgressiveSample
{
    /// <summary>
    /// Procedurally builds the visual ground biomes, glowing frontier rings, and cardinal
    /// beacon pylons for all 6 planetary rings radiating from the central Base.
    /// </summary>
    public class ProceduralWorldRings : MonoBehaviour
    {
        public static ProceduralWorldRings Instance { get; private set; }

        private readonly List<Mesh> _ownedMeshes = new();
        private readonly List<Material> _ownedMaterials = new();
        private readonly List<BeaconGroup> _beaconGroups = new();
        private Vector3 _centerPos = Vector3.zero;
        private Camera _mainCam;
        private int _lastPiercingTier = -1;

        private struct BeaconGroup
        {
            public int RequiredPiercingTier;
            public Color UnlockedColor;
            public Material CrystalMat;
            public Material FrontierBandMat;
            public List<Transform> Signs;
        }

        public Vector3 WorldCenter => _centerPos;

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

        private void Start()
        {
            var baseObj = FindFirstObjectByType<Base>();
            _centerPos = baseObj != null
                ? new Vector3(baseObj.transform.position.x, 0f, baseObj.transform.position.z)
                : Vector3.zero;

            BuildConcentricWorld();
            RefreshUnlockStates(force: true);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            for (int i = 0; i < _ownedMeshes.Count; i++)
                if (_ownedMeshes[i] != null) Destroy(_ownedMeshes[i]);
            _ownedMeshes.Clear();

            for (int i = 0; i < _ownedMaterials.Count; i++)
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            _ownedMaterials.Clear();
        }

        private void Update()
        {
            if (PlayerUpgrades.PiercingTier != _lastPiercingTier)
                RefreshUnlockStates(force: false);

            if (_mainCam == null)
                _mainCam = Camera.main;

            if (_mainCam == null) return;
            Quaternion camRot = _mainCam.transform.rotation;

            for (int g = 0; g < _beaconGroups.Count; g++)
            {
                var signs = _beaconGroups[g].Signs;
                for (int s = 0; s < signs.Count; s++)
                {
                    if (signs[s] != null)
                        signs[s].rotation = camRot;
                }
            }
        }

        private void BuildConcentricWorld()
        {
            var root = new GameObject("ConcentricBiomeRings_Visuals").transform;
            root.SetParent(transform, false);
            root.position = _centerPos;

            TMP_FontAsset font = null;
            var anyTmp = FindFirstObjectByType<TMP_Text>();
            if (anyTmp != null && anyTmp.font != null)
                font = anyTmp.font;

            var pylonBodyMat = MaterialPalette.Get(new Color(0.18f, 0.21f, 0.27f), 0.50f, 0.60f);

            // Build colored biome ground discs for Rings 2..6 (Ring 1 keeps the native grass ground!)
            for (int i = 1; i < BiomeRingCatalog.RingCount; i++)
            {
                var ring = BiomeRingCatalog.GetByIndex(i);
                var res = ResourceCatalog.Get(ring.ResourceType);

                // 1. Subtle matte biome ground annulus slightly above Ground plane (zero Z-fighting)
                var groundMesh = ProceduralMeshKit.BuildFlatAnnulus(72, ring.InnerRadius, ring.OuterRadius);
                _ownedMeshes.Add(groundMesh);
                var groundMat = MaterialPalette.CreateDynamic(ring.GroundTint, 0.14f, 0.05f);
                _ownedMaterials.Add(groundMat);

                var disc = CreateMeshChild($"BiomeGround_Ring{ring.RingNumber}", root, groundMesh, groundMat);
                disc.localPosition = new Vector3(0f, 0.015f + i * 0.002f, 0f);

                // 2. Glowing frontier perimeter strip right at the entrance of this Ring
                var bandMesh = ProceduralMeshKit.BuildFlatAnnulus(96, ring.InnerRadius - 0.45f, ring.InnerRadius + 0.45f);
                _ownedMeshes.Add(bandMesh);
                var bandMat = MaterialPalette.CreateDynamic(
                    ring.FrontierGlowColor,
                    0.5f,
                    0.2f,
                    ring.FrontierGlowColor * 0.85f);
                _ownedMaterials.Add(bandMat);

                var band = CreateMeshChild($"FrontierBand_Ring{ring.RingNumber}", root, bandMesh, bandMat);
                band.localPosition = new Vector3(0f, 0.035f, 0f);

                // 3. Cardinal Frontier Beacon Pylons (4 on Ring 2, 8 on outer rings)
                var crystalMat = MaterialPalette.CreateDynamic(
                    ring.FrontierGlowColor,
                    0.85f,
                    0.30f,
                    ring.FrontierGlowColor * 1.15f);
                _ownedMaterials.Add(crystalMat);

                var group = new BeaconGroup
                {
                    RequiredPiercingTier = ring.RequiredPiercingTier,
                    UnlockedColor = ring.FrontierGlowColor,
                    CrystalMat = crystalMat,
                    FrontierBandMat = bandMat,
                    Signs = new List<Transform>()
                };

                int pylonCount = i <= 1 ? 4 : 8;
                for (int p = 0; p < pylonCount; p++)
                {
                    float angleRad = (p / (float)pylonCount) * Mathf.PI * 2f;
                    Vector3 pylonPos = new(
                        Mathf.Cos(angleRad) * ring.InnerRadius,
                        0f,
                        Mathf.Sin(angleRad) * ring.InnerRadius);

                    var pylonRoot = new GameObject($"FrontierPylon_R{ring.RingNumber}_{p}").transform;
                    pylonRoot.SetParent(root, false);
                    pylonRoot.localPosition = pylonPos;

                    CreateMeshChild("Pillar", pylonRoot, ProceduralMeshKit.GetPylonMesh(), pylonBodyMat);
                    var beaconCrystal = CreateMeshChild("BeaconCrystal", pylonRoot, ProceduralMeshKit.GetCrystalMesh(), crystalMat);
                    beaconCrystal.localPosition = new Vector3(0f, 2.35f, 0f);
                    beaconCrystal.localScale = new Vector3(1.1f, 1.35f, 1.1f);

                    // Place floating biome signage on the 4 main cardinal directions (N, E, S, W)
                    if (pylonCount == 4 || p % 2 == 0)
                    {
                        var signGo = new GameObject("FrontierSign");
                        signGo.transform.SetParent(pylonRoot, false);
                        signGo.transform.localPosition = new Vector3(0f, 3.85f, 0f);
                        var tmp = signGo.AddComponent<TextMeshPro>();
                        if (font != null) tmp.font = font;
                        tmp.alignment = TextAlignmentOptions.Center;
                        tmp.fontSize = 3.2f;
                        tmp.fontStyle = FontStyles.Bold;
                        tmp.textWrappingMode = TextWrappingModes.NoWrap;
                        string hex = ColorUtility.ToHtmlStringRGB(ring.FrontierGlowColor);
                        tmp.text = $"<color=#{hex}>INELUL {ring.RingNumber}: {ring.BiomeNameRO.ToUpperInvariant()}</color>\n" +
                                   $"<size=78%>{res.ShortNameRO} ({new BigDouble(res.BaseValueCr).Format()} Cr)  •  Cere Penetrare {ring.RequiredPiercingTier}</size>";
                        group.Signs.Add(signGo.transform);
                    }
                }

                _beaconGroups.Add(group);
            }
        }

        private void RefreshUnlockStates(bool force)
        {
            int tier = PlayerUpgrades.PiercingTier;
            if (!force && tier == _lastPiercingTier) return;
            _lastPiercingTier = tier;

            for (int i = 0; i < _beaconGroups.Count; i++)
            {
                var g = _beaconGroups[i];
                bool unlocked = tier >= g.RequiredPiercingTier;

                Color color = unlocked ? g.UnlockedColor : new Color(0.95f, 0.28f, 0.22f);
                Color emission = unlocked ? g.UnlockedColor * 1.15f : new Color(0.85f, 0.16f, 0.12f);

                MaterialPalette.SetAlbedo(g.CrystalMat, color);
                MaterialPalette.SetEmission(g.CrystalMat, emission);
                MaterialPalette.SetAlbedo(g.FrontierBandMat, unlocked ? g.UnlockedColor : new Color(0.75f, 0.22f, 0.18f));
                MaterialPalette.SetEmission(g.FrontierBandMat, unlocked ? g.UnlockedColor * 0.75f : new Color(0.55f, 0.12f, 0.10f));
            }
        }

        private static Transform CreateMeshChild(string name, Transform parent, Mesh mesh, Material mat)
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
    }
}
