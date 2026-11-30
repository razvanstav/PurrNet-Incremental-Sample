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
        private readonly List<Transform> _staticSigns = new();
        private Vector3 _centerPos = Vector3.zero;
        private Camera _mainCam;
        private Light _sunLight;
        private Color _baseSunColor = new(1f, 0.96f, 0.88f);
        private Color _currentFogColor = new(0.68f, 0.82f, 0.76f);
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

            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional)
                {
                    _sunLight = lights[i];
                    _baseSunColor = _sunLight.color;
                    break;
                }
            }

            // Enable gentle atmospheric distance fog so distant horizons look grounded and cinematic
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 95f;
            RenderSettings.fogEndDistance = 320f;
            RenderSettings.fogColor = _currentFogColor;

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

            for (int s = 0; s < _staticSigns.Count; s++)
            {
                if (_staticSigns[s] != null)
                    _staticSigns[s].rotation = camRot;
            }

            UpdateBiomeAtmosphere();
        }

        private void UpdateBiomeAtmosphere()
        {
            if (PlayerSuck.LocalInstance == null) return;
            Vector3 p = PlayerSuck.LocalInstance.transform.position;
            float dist = new Vector2(p.x - _centerPos.x, p.z - _centerPos.z).magnitude;
            var ring = BiomeRingCatalog.GetAtDistance(dist);

            Color targetFog = ring.RingNumber switch
            {
                1 => new Color(0.66f, 0.80f, 0.72f),
                2 => new Color(0.76f, 0.62f, 0.50f),
                3 => new Color(0.84f, 0.74f, 0.48f),
                4 => new Color(0.24f, 0.44f, 0.58f),
                5 => new Color(0.32f, 0.20f, 0.24f),
                _ => new Color(0.26f, 0.16f, 0.42f)
            };

            Color targetSun = ring.RingNumber switch
            {
                1 => _baseSunColor,
                2 => Color.Lerp(_baseSunColor, new Color(1.00f, 0.86f, 0.72f), 0.35f),
                3 => Color.Lerp(_baseSunColor, new Color(1.00f, 0.92f, 0.68f), 0.42f),
                4 => Color.Lerp(_baseSunColor, new Color(0.74f, 0.94f, 1.00f), 0.38f),
                5 => Color.Lerp(_baseSunColor, new Color(1.00f, 0.72f, 0.58f), 0.40f),
                _ => Color.Lerp(_baseSunColor, new Color(0.88f, 0.74f, 1.00f), 0.42f)
            };

            float lerpT = 1f - Mathf.Exp(-2.2f * Time.deltaTime);
            _currentFogColor = Color.Lerp(_currentFogColor, targetFog, lerpT);
            RenderSettings.fogColor = _currentFogColor;
            if (_sunLight != null)
                _sunLight.color = Color.Lerp(_sunLight.color, targetSun, lerpT);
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

            // Industrial concrete Base Hub platform with yellow hazard perimeter around Mega-Shredder & Furnace
            BuildIndustrialBasePad(root);

            // Subtle depth milestones inside the massive Ring 1 Wood Forest (55m & 110m)
            BuildForestDepthMilestone(root, font, pylonBodyMat, 55f, "CODRUL ADÂNC (55m)", "Randament x1.4+  •  Mega-Copaci", new Color(0.28f, 0.78f, 0.36f));
            BuildForestDepthMilestone(root, font, pylonBodyMat, 110f, "PĂDUREA SECULARĂ (110m)", "Randament x2.0+  •  Copaci Uriași", new Color(0.48f, 0.92f, 0.32f));

            // Build textured biome ground discs for Rings 2..6 (Ring 1 keeps the native grass ground!)
            for (int i = 1; i < BiomeRingCatalog.RingCount; i++)
            {
                var ring = BiomeRingCatalog.GetByIndex(i);
                var res = ResourceCatalog.Get(ring.ResourceType);

                // 1. Textured biome terrain annulus slightly above Ground plane (world-space UVs, crisp at 4K)
                var groundMesh = ProceduralMeshKit.BuildFlatAnnulus(160, ring.InnerRadius, ring.OuterRadius, uvWorldScale: 0.045f);
                _ownedMeshes.Add(groundMesh);
                var groundMat = MaterialPalette.CreateDynamic(Color.white, 0.16f, 0.06f);
                var biomeTex = MaterialPalette.GetOrCreateBiomeGroundTexture(ring.RingNumber, ring.GroundTint, ring.FrontierGlowColor);
                MaterialPalette.SetTexture(groundMat, biomeTex);
                _ownedMaterials.Add(groundMat);

                var disc = CreateMeshChild($"BiomeGround_Ring{ring.RingNumber}", root, groundMesh, groundMat);
                disc.localPosition = new Vector3(0f, 0.015f + i * 0.002f, 0f);

                // 2. Glowing frontier perimeter strip right at the entrance of this Ring
                var bandMesh = ProceduralMeshKit.BuildFlatAnnulus(192, ring.InnerRadius - 0.85f, ring.InnerRadius + 0.85f);
                _ownedMeshes.Add(bandMesh);
                var bandMat = MaterialPalette.CreateDynamic(
                    ring.FrontierGlowColor,
                    0.5f,
                    0.2f,
                    ring.FrontierGlowColor * 0.85f);
                _ownedMaterials.Add(bandMat);

                var band = CreateMeshChild($"FrontierBand_Ring{ring.RingNumber}", root, bandMesh, bandMat);
                band.localPosition = new Vector3(0f, 0.035f, 0f);

                // 3. Frontier Beacon Pylons scaled to ring circumference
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

                int pylonCount = 8 + i * 4; // 12, 16, 20, 24, 28 pylons around the massive perimeters
                int signStride = i <= 2 ? 2 : 3;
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

                    var pillar = CreateMeshChild("Pillar", pylonRoot, ProceduralMeshKit.GetPylonMesh(), pylonBodyMat);
                    pillar.localScale = new Vector3(1.35f, 1.55f, 1.35f);
                    var beaconCrystal = CreateMeshChild("BeaconCrystal", pylonRoot, ProceduralMeshKit.GetCrystalMesh(), crystalMat);
                    beaconCrystal.localPosition = new Vector3(0f, 3.6f, 0f);
                    beaconCrystal.localScale = new Vector3(1.55f, 2.0f, 1.55f);

                    if (p % signStride == 0)
                    {
                        var signGo = new GameObject("FrontierSign");
                        signGo.transform.SetParent(pylonRoot, false);
                        signGo.transform.localPosition = new Vector3(0f, 6.2f, 0f);
                        var tmp = signGo.AddComponent<TextMeshPro>();
                        if (font != null) tmp.font = font;
                        tmp.alignment = TextAlignmentOptions.Center;
                        tmp.fontSize = 4.2f;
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

            // Outer Planetary Rim Boundary at 2,500 m
            var rimMesh = ProceduralMeshKit.BuildFlatAnnulus(192, BiomeRingCatalog.WorldOuterRadius - 2.2f, BiomeRingCatalog.WorldOuterRadius + 2.2f);
            _ownedMeshes.Add(rimMesh);
            var rimColor = new Color(0.88f, 0.34f, 1.00f);
            var rimMat = MaterialPalette.CreateDynamic(rimColor, 0.7f, 0.25f, rimColor * 1.1f);
            _ownedMaterials.Add(rimMat);
            var rim = CreateMeshChild("WorldOuterRim_2500m", root, rimMesh, rimMat);
            rim.localPosition = new Vector3(0f, 0.045f, 0f);
        }

        private void BuildIndustrialBasePad(Transform root)
        {
            var padMesh = ProceduralMeshKit.BuildFlatAnnulus(48, 0.1f, 8.2f, uvWorldScale: 0.22f);
            _ownedMeshes.Add(padMesh);
            var padMat = MaterialPalette.CreateDynamic(Color.white, 0.24f, 0.15f);
            MaterialPalette.SetTexture(padMat, MaterialPalette.GetOrCreateBiomeGroundTexture(0, new Color(0.26f, 0.29f, 0.34f), new Color(0.95f, 0.70f, 0.14f)));
            _ownedMaterials.Add(padMat);
            var pad = CreateMeshChild("IndustrialBasePad", root, padMesh, padMat);
            pad.localPosition = new Vector3(0f, 0.018f, 0f);

            var hazardMesh = ProceduralMeshKit.BuildFlatAnnulus(48, 8.2f, 8.85f);
            _ownedMeshes.Add(hazardMesh);
            var hazardMat = MaterialPalette.CreateDynamic(new Color(0.95f, 0.70f, 0.14f), 0.35f, 0.15f, new Color(0.32f, 0.20f, 0.02f));
            _ownedMaterials.Add(hazardMat);
            var hazard = CreateMeshChild("BaseHazardBorder", root, hazardMesh, hazardMat);
            hazard.localPosition = new Vector3(0f, 0.026f, 0f);
        }

        private void BuildForestDepthMilestone(Transform root, TMP_FontAsset font, Material pylonBodyMat, float radius, string title, string subtitle, Color accent)
        {
            var bandMesh = ProceduralMeshKit.BuildFlatAnnulus(128, radius - 0.32f, radius + 0.32f);
            _ownedMeshes.Add(bandMesh);
            var bandMat = MaterialPalette.CreateDynamic(accent * 0.75f, 0.3f, 0.1f, accent * 0.28f);
            _ownedMaterials.Add(bandMat);
            var band = CreateMeshChild($"ForestMilestoneBand_{radius:F0}m", root, bandMesh, bandMat);
            band.localPosition = new Vector3(0f, 0.025f, 0f);

            var capMat = MaterialPalette.CreateDynamic(accent, 0.7f, 0.2f, accent * 0.65f);
            _ownedMaterials.Add(capMat);

            for (int p = 0; p < 4; p++)
            {
                float angleRad = (p / 4f) * Mathf.PI * 2f;
                var marker = new GameObject($"ForestMarker_{radius:F0}m_{p}").transform;
                marker.SetParent(root, false);
                marker.localPosition = new Vector3(Mathf.Cos(angleRad) * radius, 0f, Mathf.Sin(angleRad) * radius);

                var post = CreateMeshChild("Post", marker, ProceduralMeshKit.GetPylonMesh(), pylonBodyMat);
                post.localScale = new Vector3(0.75f, 0.85f, 0.75f);
                var gem = CreateMeshChild("Gem", marker, ProceduralMeshKit.GetCrystalMesh(), capMat);
                gem.localPosition = new Vector3(0f, 1.95f, 0f);
                gem.localScale = new Vector3(0.75f, 0.95f, 0.75f);

                var signGo = new GameObject("MilestoneSign");
                signGo.transform.SetParent(marker, false);
                signGo.transform.localPosition = new Vector3(0f, 3.55f, 0f);
                var tmp = signGo.AddComponent<TextMeshPro>();
                if (font != null) tmp.font = font;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = 3.0f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                string hex = ColorUtility.ToHtmlStringRGB(accent);
                tmp.text = $"<color=#{hex}>{title}</color>\n<size=78%>{subtitle}</size>";
                _staticSigns.Add(signGo.transform);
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
