using UnityEngine;

namespace ProgressiveSample
{
    /// <summary>
    /// Runtime procedural factory that constructs distinct low-poly 3D mineable nodes for Rings 2-6
    /// (Copper boulders, Gold vaults, Neon Crystal spires, Obsidian Meteorites, Quantum Core monoliths),
    /// wired directly to BaseMineable and the Resource physics layer.
    /// </summary>
    public static class ProceduralNodeFactory
    {
        private static int _cachedResourceLayer = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            _cachedResourceLayer = -1;
        }

        public static int ResolveResourceLayer(GameObject sampleTreePrefab = null)
        {
            if (_cachedResourceLayer >= 0)
                return _cachedResourceLayer;

            if (sampleTreePrefab != null)
            {
                _cachedResourceLayer = sampleTreePrefab.layer;
                return _cachedResourceLayer;
            }

            int named = LayerMask.NameToLayer("Resource");
            if (named >= 0)
            {
                _cachedResourceLayer = named;
                return _cachedResourceLayer;
            }

            _cachedResourceLayer = 6; // Default Resource layer in GameScene/Tree.prefab
            return _cachedResourceLayer;
        }

        public static GameObject SpawnRingNode(
            BiomeRingInfo ring,
            Vector3 position,
            Quaternion rotation,
            float scale,
            Loot defaultLootPrefab,
            int resourceLayer,
            int overrideMaxHealth = -1,
            double overrideYieldMultiplier = -1.0,
            bool isMegaNode = false)
        {
            var root = new GameObject(isMegaNode
                ? $"MegaNode_Ring{ring.RingNumber}_{ring.ResourceType}"
                : $"Node_Ring{ring.RingNumber}_{ring.ResourceType}");
            root.layer = resourceLayer;
            root.transform.SetPositionAndRotation(position, rotation);
            root.transform.localScale = Vector3.one * scale;

            // Physical collider so PlayerDash OverlapSphere detects and hits the node cleanly
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = ring.RingNumber >= 5 ? 0.92f : 0.78f;
            col.height = ring.RingNumber >= 4 ? 2.4f : 1.75f;
            col.center = new Vector3(0f, col.height * 0.46f, 0f);

            if (ForestArtStyle.Detailed && ring.ResourceType >= ResourceType.Copper && ring.ResourceType <= ResourceType.CoreMatter)
                OreDepositArt.Attach(root.transform, ring.ResourceType, resourceLayer, isMegaNode);
            else
            {
                BuildClassicNode(root.transform, ring.ResourceType, resourceLayer);
                if (isMegaNode) AttachMegaHalo(root.transform, ring.FrontierGlowColor, resourceLayer);
            }

            // Add BaseMineable AFTER building visual children so CacheMaterials picks up all renderers
            int finalHp = overrideMaxHealth > 0 ? overrideMaxHealth : ring.NodeMaxHealth;
            double finalYield = overrideYieldMultiplier > 0.0 ? overrideYieldMultiplier : ring.YieldMultiplier;
            var mineable = root.AddComponent<BaseMineable>();
            mineable.ConfigureNode(
                ring.ResourceType,
                finalHp,
                ring.RequiredPiercingTier,
                finalYield,
                defaultLootPrefab);

            return root;
        }

        private static void BuildClassicNode(Transform node, ResourceType type, int layer)
        {
            switch (type)
            {
                case ResourceType.Gold: BuildGoldVault(node, layer); break;
                case ResourceType.Crystal: BuildCrystalCluster(node, layer); break;
                case ResourceType.Meteorite: BuildMeteoriteCraterNode(node, layer); break;
                case ResourceType.CoreMatter: BuildCoreMatterMonolith(node, layer); break;
                default: BuildCopperVein(node, layer); break;
            }
        }

        /// <summary>
        /// Attaches a bright golden-accented base halo to Mega-Trees and Mega-Nodes so high-yield
        /// deep-zone targets stand out clearly across huge forests and zoomed-out views.
        /// </summary>
        public static void AttachMegaHalo(Transform parent, Color ringAccent, int layer)
        {
            Color haloColor = Color.Lerp(ringAccent, new Color(1.00f, 0.86f, 0.22f), 0.55f);
            var haloMat = MaterialPalette.Get(haloColor, 0.90f, 0.35f, haloColor * 1.15f);
            var halo = AddPart("MegaNodeHalo", parent, ProceduralMeshKit.GetPylonHaloMesh(), haloMat,
                new Vector3(0f, 0.22f, 0f), Quaternion.identity, new Vector3(1.15f, 0.55f, 1.15f), layer);
            var mr = halo.GetComponent<MeshRenderer>();
            if (mr != null)
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void BuildCopperVein(Transform parent, int layer)
        {
            var rockMat = MaterialPalette.Get(new Color(0.48f, 0.42f, 0.36f), 0.18f, 0.05f);
            var copperMat = MaterialPalette.Get(
                new Color(0.86f, 0.45f, 0.20f),
                0.55f,
                0.65f,
                new Color(0.24f, 0.09f, 0.02f));

            AddPart("BoulderMain", parent, ProceduralMeshKit.GetSiloMoundMesh(), rockMat,
                new Vector3(0f, 0.45f, 0f), Quaternion.identity, new Vector3(1.18f, 0.92f, 1.08f), layer);

            AddPart("BoulderSide", parent, ProceduralMeshKit.GetOreNuggetMesh(), rockMat,
                new Vector3(-0.46f, 0.28f, 0.30f), Quaternion.Euler(12f, 55f, -8f), new Vector3(0.85f, 0.72f, 0.85f), layer);

            // Studded copper ore chunks sticking out of the limestone
            AddPart("CopperChunkA", parent, ProceduralMeshKit.GetOreNuggetMesh(), copperMat,
                new Vector3(0.32f, 0.68f, 0.28f), Quaternion.Euler(25f, 20f, -18f), new Vector3(0.58f, 0.52f, 0.58f), layer);
            AddPart("CopperChunkB", parent, ProceduralMeshKit.GetOreNuggetMesh(), copperMat,
                new Vector3(-0.28f, 0.72f, -0.24f), Quaternion.Euler(-18f, 110f, 22f), new Vector3(0.52f, 0.48f, 0.52f), layer);
            AddPart("CopperChunkC", parent, ProceduralMeshKit.GetOreNuggetMesh(), copperMat,
                new Vector3(0.10f, 0.92f, -0.05f), Quaternion.Euler(10f, 215f, 12f), new Vector3(0.45f, 0.42f, 0.45f), layer);
        }

        private static void BuildGoldVault(Transform parent, int layer)
        {
            var sandstoneMat = MaterialPalette.Get(new Color(0.62f, 0.52f, 0.34f), 0.20f, 0.05f);
            var goldMat = MaterialPalette.Get(
                new Color(1.00f, 0.82f, 0.16f),
                0.78f,
                0.85f,
                new Color(0.45f, 0.32f, 0.04f));

            // Stepped sandstone pedestal
            AddPart("VaultPedestal", parent, ProceduralMeshKit.GetChassisMesh(), sandstoneMat,
                Vector3.zero, Quaternion.identity, new Vector3(0.76f, 0.42f, 0.76f), layer);

            // Glowing gold bullion spires + coin clusters
            AddPart("GoldCore", parent, ProceduralMeshKit.GetOreNuggetMesh(), goldMat,
                new Vector3(0f, 0.64f, 0f), Quaternion.Euler(8f, 35f, 0f), new Vector3(0.95f, 0.95f, 0.95f), layer);
            AddPart("GoldSpire", parent, ProceduralMeshKit.GetCrystalMesh(), goldMat,
                new Vector3(0.28f, 0.30f, 0.20f), Quaternion.Euler(14f, 20f, -16f), new Vector3(0.85f, 1.05f, 0.85f), layer);
            AddPart("GoldCoinsA", parent, ProceduralMeshKit.GetCoinMesh(), goldMat,
                new Vector3(-0.42f, 0.34f, 0.22f), Quaternion.Euler(0f, 15f, 6f), new Vector3(1.1f, 2.2f, 1.1f), layer);
            AddPart("GoldCoinsB", parent, ProceduralMeshKit.GetCoinMesh(), goldMat,
                new Vector3(0.38f, 0.34f, -0.30f), Quaternion.Euler(0f, 80f, -5f), new Vector3(1.0f, 1.7f, 1.0f), layer);
        }

        private static void BuildCrystalCluster(Transform parent, int layer)
        {
            var slateMat = MaterialPalette.Get(new Color(0.16f, 0.22f, 0.30f), 0.32f, 0.15f);
            var crystalMat = MaterialPalette.Get(
                new Color(0.18f, 0.92f, 1.00f),
                0.88f,
                0.25f,
                new Color(0.12f, 0.72f, 0.95f));
            var accentMat = MaterialPalette.Get(
                new Color(0.45f, 0.96f, 1.00f),
                0.92f,
                0.20f,
                new Color(0.22f, 0.85f, 1.05f));

            AddPart("SlateBase", parent, ProceduralMeshKit.GetSiloMoundMesh(), slateMat,
                new Vector3(0f, 0.24f, 0f), Quaternion.identity, new Vector3(1.05f, 0.55f, 1.05f), layer);

            // Central tall spire + 4 angled radial crystal shards
            AddPart("CrystalCenter", parent, ProceduralMeshKit.GetCrystalMesh(), accentMat,
                new Vector3(0f, 0.18f, 0f), Quaternion.Euler(4f, 12f, -3f), new Vector3(1.35f, 2.25f, 1.35f), layer);

            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f + 22f;
                Quaternion rot = Quaternion.Euler(0f, angle, 0f);
                Vector3 pos = rot * new Vector3(0f, 0.15f, 0.36f);
                Quaternion tilt = rot * Quaternion.Euler(24f, 0f, 0f);
                float h = 1.25f + (i % 2) * 0.32f;
                AddPart($"CrystalShard_{i}", parent, ProceduralMeshKit.GetCrystalMesh(), crystalMat,
                    pos, tilt, new Vector3(0.92f, h, 0.92f), layer);
            }
        }

        private static void BuildMeteoriteCraterNode(Transform parent, int layer)
        {
            var obsidianMat = MaterialPalette.Get(new Color(0.15f, 0.12f, 0.20f), 0.62f, 0.45f);
            var magmaMat = MaterialPalette.Get(
                new Color(1.00f, 0.38f, 0.08f),
                0.50f,
                0.15f,
                new Color(1.35f, 0.36f, 0.06f));

            // Jagged tilted obsidian meteorite embedded in the ground
            AddPart("MeteorBody", parent, ProceduralMeshKit.GetSiloMoundMesh(), obsidianMat,
                new Vector3(0f, 0.62f, 0f), Quaternion.Euler(18f, 35f, -22f), new Vector3(1.32f, 1.52f, 1.15f), layer);
            AddPart("MeteorCrown", parent, ProceduralMeshKit.GetOreNuggetMesh(), obsidianMat,
                new Vector3(-0.34f, 0.42f, 0.38f), Quaternion.Euler(-20f, 80f, 14f), new Vector3(0.85f, 0.72f, 0.85f), layer);

            // Molten lava core veins poking through fissures
            AddPart("MagmaCoreA", parent, ProceduralMeshKit.GetCrystalMesh(), magmaMat,
                new Vector3(0.24f, 0.58f, 0.18f), Quaternion.Euler(35f, 40f, -25f), new Vector3(0.78f, 1.15f, 0.78f), layer);
            AddPart("MagmaCoreB", parent, ProceduralMeshKit.GetOreNuggetMesh(), magmaMat,
                new Vector3(-0.18f, 0.95f, -0.14f), Quaternion.Euler(-15f, 160f, 20f), new Vector3(0.55f, 0.55f, 0.55f), layer);
        }

        private static void BuildCoreMatterMonolith(Transform parent, int layer)
        {
            var darkQuantumMat = MaterialPalette.Get(new Color(0.14f, 0.08f, 0.24f), 0.78f, 0.75f);
            var plasmaMat = MaterialPalette.Get(
                new Color(0.84f, 0.28f, 1.00f),
                0.92f,
                0.35f,
                new Color(1.15f, 0.32f, 1.45f));
            var solarAccentMat = MaterialPalette.Get(
                new Color(1.00f, 0.92f, 0.45f),
                0.90f,
                0.50f,
                new Color(1.20f, 0.95f, 0.35f));

            // Base anchor + hovering quantum crystal monolith
            AddPart("QuantumBase", parent, ProceduralMeshKit.GetChassisMesh(), darkQuantumMat,
                Vector3.zero, Quaternion.identity, new Vector3(0.84f, 0.34f, 0.84f), layer);

            AddPart("QuantumMonolith", parent, ProceduralMeshKit.GetCrystalMesh(), plasmaMat,
                new Vector3(0f, 0.45f, 0f), Quaternion.identity, new Vector3(1.55f, 2.35f, 1.55f), layer);

            var halo = AddPart("QuantumHalo", parent, ProceduralMeshKit.GetPylonHaloMesh(), solarAccentMat,
                new Vector3(0f, 1.35f, 0f), Quaternion.Euler(22f, 0f, 14f), Vector3.one, layer);

            // Lightweight subtle spin & hover animator
            var anim = halo.gameObject.AddComponent<QuantumNodeSpinner>();
            anim.Initialize(halo);
        }

        private static Transform AddPart(
            string name,
            Transform parent,
            Mesh mesh,
            Material mat,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            int layer)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go.transform;
        }
    }

    public class QuantumNodeSpinner : MonoBehaviour
    {
        private Transform _target;
        private float _phase;

        public void Initialize(Transform target)
        {
            _target = target;
            _phase = Random.Range(0f, Mathf.PI * 2f);
        }

        private void Update()
        {
            if (_target == null || WorkshopUI.ReducedMotion) return;
            _target.Rotate(0f, 55f * Time.deltaTime, 22f * Time.deltaTime, Space.Self);
            var pos = _target.localPosition;
            pos.y = 1.35f + Mathf.Sin(Time.time * 2.2f + _phase) * 0.14f;
            _target.localPosition = pos;
        }
    }
}
