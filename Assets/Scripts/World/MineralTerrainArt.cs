using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProgressiveSample
{
    // Five strata share one small scenery palette and a bounded set of reusable chunk meshes.
    internal sealed class MineralTerrainArt
    {
        private const int ChunkSize = 32;
        private const int Across = 7;
        private readonly Transform _root;
        private readonly Texture2D _palette;
        private readonly Material _material;
        private readonly Transform[,] _chunks = new Transform[Across, Across];
        private readonly Mesh[,] _meshes = new Mesh[Across, Across];
        private readonly Vector2Int[,] _at = new Vector2Int[Across, Across];
        private readonly MineralOutcrops _outcrops = new();
        private Vector2Int _last = new(int.MinValue, int.MinValue);
        private int _workshopLayout = -1;

        internal MineralTerrainArt(Transform parent, List<Material> materials)
        {
            _root = new GameObject("Peisaj mineral").transform;
            _root.SetParent(parent, false);
            _palette = MineralOutcrops.MakePalette();
            _material = MaterialPalette.CreateDynamic(Color.white, .18f, .05f);
            _material.name = "Straturi minerale și vegetație";
            MaterialPalette.SetTexture(_material, _palette);
            materials.Add(_material);
        }

        internal static Texture2D GroundTexture(ResourceType resource)
        {
            string key = resource switch
            {
                ResourceType.Copper => "QuarryLimestone",
                ResourceType.Gold => "AlluvialShale",
                ResourceType.Crystal => "GlacialSlate",
                ResourceType.Meteorite => "ImpactBasalt",
                ResourceType.CoreMatter => "MantleSchist",
                _ => null
            };
            return key != null ? Resources.Load<Texture2D>(key) : null;
        }

        private static float PassageX(float z) => 1.8f * Mathf.Sin(z * .047f);

        internal static bool IsPassage(Vector3 local, float clearance = 0f)
        {
            return local.z >= BiomeRingCatalog.GetByIndex(0).OuterRadius && local.z < BiomeRingCatalog.WorldOuterRadius &&
                Mathf.Abs(local.x - PassageX(local.z)) < 2.45f + clearance;
        }

        internal void AddPassage(BiomeRingInfo ring, List<Mesh> ownedMeshes, List<Material> ownedMaterials)
        {
            Color tint = ring.ResourceType switch
            {
                ResourceType.Copper => new Color32(184, 145, 111, 255),
                ResourceType.Gold => new Color32(207, 183, 135, 255),
                ResourceType.Crystal => new Color32(112, 144, 151, 255),
                ResourceType.Meteorite => new Color32(127, 108, 111, 255),
                _ => new Color32(139, 125, 157, 255)
            };
            var mat = MaterialPalette.CreateDynamic(tint, .14f);
            MaterialPalette.SetTexture(mat, Resources.Load<Texture2D>("CrushedMineralPath"));
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
            mat.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            ownedMaterials.Add(mat);

            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            int sections = Mathf.CeilToInt((ring.OuterRadius - ring.InnerRadius) / 1.6f);
            for (int i = 0; i <= sections; i++)
            {
                float z = Mathf.Lerp(ring.InnerRadius, ring.OuterRadius, i / (float)sections);
                float nearestGate = Mathf.Min(z - ring.InnerRadius, ring.OuterRadius - z);
                float taper = Mathf.SmoothStep(.13f, 1f, nearestGate / 8f);
                float x = PassageX(z);
                float left = 2.85f + 1.18f * Mathf.PerlinNoise(39f, z * .091f);
                float right = 2.85f + 1.18f * Mathf.PerlinNoise(54f, z * .077f);
                points.Add(new Vector3(x - left * taper, .055f, z));
                points.Add(new Vector3(x + right * taper, .055f, z));
                uv.Add(new Vector2(0f, z / 22f));
                uv.Add(new Vector2(1f, z / 22f));
                if (i == 0) continue;
                int leftPrev = i * 2 - 2;
                triangles.Add(leftPrev); triangles.Add(leftPrev + 2); triangles.Add(leftPrev + 1);
                triangles.Add(leftPrev + 1); triangles.Add(leftPrev + 2); triangles.Add(leftPrev + 3);
            }
            var mesh = new Mesh { name = $"Poteca de {ring.ResourceType}" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            ownedMeshes.Add(mesh);
            var strip = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            strip.transform.SetParent(_root, false);
            strip.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = strip.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Adjacent rings meet along this same contour. Preserve the existing forest/copper verge.
        internal static void ShapeEdges(Mesh mesh, BiomeRingInfo ring, float uvScale)
        {
            var points = mesh.vertices;
            var uv = mesh.uv;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i];
                float r = p.magnitude;
                bool inner = Mathf.Abs(r - ring.InnerRadius) < .1f;
                if ((inner && ring.ResourceType == ResourceType.Copper) || r >= BiomeRingCatalog.WorldOuterRadius - 1f)
                    continue;
                float offset = (Mathf.PerlinNoise(32.4f + p.x * .036f, 19.8f + p.z * .036f) - .5f) * 13f
                    + (Mathf.PerlinNoise(7.7f + p.x * .14f, 51.3f + p.z * .14f) - .5f) * 4f;
                p *= (r + offset) / r;
                points[i] = p;
                uv[i] = new Vector2(p.x, p.z) * uvScale;
            }
            mesh.vertices = points;
            mesh.uv = uv;
            if (ring.ResourceType == ResourceType.Copper) ForestFloorArt.ShapeCopperVerge(mesh, ring.InnerRadius, uvScale);
            else mesh.RecalculateBounds();
        }

        internal void Follow(Vector3 player)
        {
            Vector3 local = player - _root.position;
            int x = Mathf.FloorToInt(local.x / ChunkSize), z = Mathf.FloorToInt(local.z / ChunkSize);
            var workshops = FieldRelayManager.Instance;
            int layout = workshops ? workshops.WorkshopLayoutVersion : 0;
            bool workshopMoved = layout != _workshopLayout;
            if (_last.x == x && _last.y == z && !workshopMoved) return;
            _workshopLayout = layout;
            _last = new(x, z);
            int half = Across / 2;
            for (int cz = z - half; cz <= z + half; cz++)
                for (int cx = x - half; cx <= x + half; cx++) UpdateChunk(cx, cz, workshops, workshopMoved);
        }

        private void UpdateChunk(int cx, int cz, FieldRelayManager workshops, bool workshopMoved)
        {
            int ix = (cx % Across + Across) % Across, iz = (cz % Across + Across) % Across;
            Transform chunk = _chunks[ix, iz];
            var key = new Vector2Int(cx, cz);
            if (!workshopMoved && chunk != null && _at[ix, iz] == key) return;
            _at[ix, iz] = key;
            Vector3 origin = new(cx * ChunkSize, 0, cz * ChunkSize);
            _outcrops.Clear();
            for (int z = 0; z < 3; z++)
            {
                for (int x = 0; x < 3; x++)
                {
                    var random = new MineralOutcrops.Scatter(cx * 3 + x, cz * 3 + z);
                    Vector3 spot = new((x + random.Range(.12f, .88f)) * (ChunkSize / 3f), 0,
                        (z + random.Range(.12f, .88f)) * (ChunkSize / 3f));
                    Vector3 local = origin + spot;
                    float distance = new Vector2(local.x, local.z).magnitude;
                    if (distance < BiomeRingCatalog.GetByIndex(0).OuterRadius + 1f ||
                        distance > BiomeRingCatalog.WorldOuterRadius - 3f || random.Unit < .23f) continue;
                    // The northward passage, all fixed expedition devices and the gates remain readable.
                    if (IsPassage(local, 1.2f)) continue;
                    Vector3 world = _root.position + local;
                    if (workshops && workshops.CoversOre(world, 4f)) continue;
                    if (CoreExpedition.Instance != null && CoreExpedition.Instance.IsLandmarkArea(world, 2f)) continue;
                    if ((CopperExpedition.Instance != null && CopperExpedition.Instance.IsLandmarkArea(world, 2f)) ||
                        (GoldExpedition.Instance != null && GoldExpedition.Instance.IsLandmarkArea(world, 2f)) ||
                        (CrystalExpedition.Instance != null && CrystalExpedition.Instance.IsLandmarkArea(world))) continue;
                    _outcrops.Cluster(spot, BiomeRingCatalog.GetAtDistance(distance).RingNumber, ref random);
                }
            }

            if (_outcrops.Empty)
            {
                if (chunk != null) chunk.gameObject.SetActive(false);
                return;
            }
            if (chunk == null)
            {
                var obj = new GameObject("Aflorimente", typeof(MeshFilter), typeof(MeshRenderer));
                chunk = _chunks[ix, iz] = obj.transform;
                chunk.SetParent(_root, false);
                var mesh = _meshes[ix, iz] = new Mesh { name = "Peisaj mineral local" };
                mesh.MarkDynamic();
                obj.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = obj.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = _material;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            chunk.localPosition = origin;
            _outcrops.Apply(_meshes[ix, iz]);
            chunk.gameObject.SetActive(true);
        }

        internal void Dispose()
        {
            foreach (Mesh mesh in _meshes) if (mesh != null) Object.Destroy(mesh);
            if (_palette != null) Object.Destroy(_palette);
        }
    }
}
