using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProgressiveSample
{
    internal sealed class ForestVegetationArt : IDisposable
    {
        private readonly Material _material;
        private readonly Texture2D _palette;
        private readonly Mesh[] _trees = new Mesh[8];
        private readonly Mesh[] _understory = new Mesh[8];
        private readonly Mesh _stump;
        private readonly List<Mesh> _patches = new();
        private readonly Transform _cover;
        private readonly float _forestRadius = BiomeRingCatalog.GetByResource(ResourceType.Wood).OuterRadius;

        // X,Z offset, bank direction in degrees, and the relative size of its main boulder.
        private static readonly Vector4[] ClearingBanks =
        {
            new(8.7f, 8.0f, 32, 2.6f), new(15.7f, 9.3f, -39, 3.2f),
            new(3.2f, 12.6f, -68, 1.7f), new(-4.3f, 9.9f, -18, 1.5f),
            new(-10.2f, -2.9f, 64, 1.9f), new(-11.8f, -9.0f, 28, 2.9f),
            new(-2.8f, -11.2f, -56, 1.9f), new(8.2f, -10.7f, -75, 2.8f),
            new(13.4f, 0.6f, 40, 2.1f), new(20.3f, 3.9f, -68, 2.5f),
            new(-5.3f, 18.5f, 56, 2.4f), new(-19.1f, -5.7f, -19, 2.1f)
        };
        private static readonly Vector2[] RimTrees =
        {
            new(10.5f, 10.5f), new(16.5f, 7.5f), new(4.5f, 16.5f), new(22.5f, 10.5f)
        };

        internal ForestVegetationArt(Transform owner)
        {
            var swatches = ForestPlantMeshes.Swatches;
            _palette = new Texture2D(swatches.Length, 1, TextureFormat.RGBA32, false)
            {
                name = "Paletă de frunziș și scoarță",
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            _palette.SetPixels32(swatches);
            _palette.Apply(false, true);
            _material = MaterialPalette.CreateDynamic(Color.white, .10f);
            _material.name = "Vegetație de pădure · v01";
            MaterialPalette.SetTexture(_material, _palette);
            for (int i = 0; i < _trees.Length; i++) _trees[i] = ForestPlantMeshes.Tree(i);
            for (int i = 0; i < _understory.Length; i++) _understory[i] = ForestPlantMeshes.Understory(i);
            _stump = ForestPlantMeshes.Stump();
            _cover = new GameObject("Vegetație joasă · inelul de lemn").transform;
            _cover.SetParent(owner, false);
        }

        internal static bool IsRimTreeCell(Vector2Int cell, Vector3 position, Vector3 center, float spacing)
        {
            Vector3 local = position - center;
            if (local.x < 0 || local.x > 25f || local.z < 5f || local.z > 20f) return false;
            foreach (Vector2 anchor in RimTrees)
                if (cell.x == Mathf.FloorToInt((center.x + anchor.x) / spacing) &&
                    cell.y == Mathf.FloorToInt((center.z + anchor.y) / spacing))
                    return !ForestFloorArt.IsTrail(new Vector2(local.x, local.z));
            return false;
        }

        internal void StyleTree(GameObject tree, Vector2Int cell)
        {
            var oldVisual = tree.transform.Find("Visual");
            if (oldVisual == null) return;
            oldVisual.gameObject.SetActive(false);
            uint hash = CellHash(cell.x, cell.y);
            int variant = (int)(hash % (uint)_trees.Length);
            Transform visual = Draw(_trees[variant].name, tree.transform, _trees[variant]).transform;
            float width = Mathf.Lerp(.78f, 1.11f, ((hash >> 8) & 255) / 255f);
            float height = Mathf.Lerp(.90f, 1.23f, ((hash >> 16) & 255) / 255f);
            visual.localScale = new Vector3(width, height, width);
        }

        internal void LeaveStump(Transform tree, float seconds)
        {
            var stump = Draw("Ciot proaspăt", _cover, _stump);
            stump.transform.SetPositionAndRotation(tree.position, tree.rotation);
            stump.transform.localScale = tree.lossyScale;
            Object.Destroy(stump, seconds);
        }

        private static uint CellHash(int x, int z)
        {
            unchecked
            {
                uint n = (uint)x * 0x9E3779B9u ^ (uint)z * 0x85EBCA6Bu ^ 0xA341316Cu;
                n ^= n >> 16;
                n *= 0x7FEB352Du;
                n ^= n >> 15;
                n *= 0x846CA68Bu;
                return n ^ (n >> 16);
            }
        }

        internal IEnumerator BuildUnderstory(Vector3 center)
        {
            const int tileSize = 24;
            int extent = Mathf.CeilToInt(_forestRadius / tileSize);
            _cover.position = center;
            var grid = new List<Vector2Int>();
            for (int z = -extent; z <= extent; z++)
                for (int x = -extent; x <= extent; x++)
                    grid.Add(new Vector2Int(x, z));
            grid.Sort((a,b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
            var instances = new List<CombineInstance>(48);
            for (int i = 0; i < grid.Count; i++)
            {
                var cell = grid[i];
                Vector2 tile = new(cell.x * tileSize, cell.y * tileSize);
                instances.Clear();
                for (int z = 0; z < 6; z++)
                    for (int x = 0; x < 6; x++)
                    {
                        int gx = cell.x * 6 + x, gz = cell.y * 6 + z;
                        uint seed = CellHash(gx,gz);
                        var scatter = new System.Random((int)seed);
                        Vector2 pos = tile + new Vector2((x - 3 + (float)scatter.NextDouble()) * 4f,
                                                        (z - 3 + (float)scatter.NextDouble()) * 4f);
                        float radius = pos.magnitude;
                        float density = .40f + .43f * Mathf.PerlinNoise(pos.x * .08f + 544f, pos.y * .08f + 13f);
                        if (radius < 9.2f || radius > _forestRadius - 2 || scatter.NextDouble() > density ||
                            ForestFloorArt.IsTrail(pos)) continue;
                        if (radius < 26f && NearClearingBank(pos)) continue;
                        Vector3 world = center + new Vector3(pos.x,0,pos.y);
                        var act = ForestExpedition.Instance;
                        if (act != null && act.IsLandmarkArea(world, 1f)) continue;
                        float scale = Mathf.Lerp(.68f, 1.36f, (float)scatter.NextDouble());
                        Quaternion facing = Quaternion.Euler(0, (float)scatter.NextDouble() * 360f, 0);
                        instances.Add(new CombineInstance
                        {
                            mesh = _understory[scatter.Next(_understory.Length)],
                            transform = Matrix4x4.TRS(new Vector3(pos.x - tile.x, .06f, pos.y - tile.y),
                                facing, Vector3.one * scale)
                        });
                    }
                if (tile.sqrMagnitude < 42f * 42f)
                    AppendClearingBanks(instances, tile, tileSize, center);
                if (instances.Count > 0)
                {
                    var mesh = new Mesh { name = $"Margine de poiană {cell.x},{cell.y}" };
                    mesh.CombineMeshes(instances.ToArray(), true, true);
                    mesh.UploadMeshData(true);
                    _patches.Add(mesh);
                    var piece = Draw(mesh.name, _cover, mesh);
                    piece.transform.localPosition = new Vector3(tile.x,0,tile.y);
                }
                // The opening clearing is ready immediately. Farther chunks build across several frames.
                if (i % 5 == 4) yield return null;
            }
        }

        private static bool NearClearingBank(Vector2 pos)
        {
            foreach (var bank in ClearingBanks)
                if ((pos - new Vector2(bank.x, bank.y)).sqrMagnitude < 6.25f) return true;
            return false;
        }

        private void AppendClearingBanks(List<CombineInstance> instances, Vector2 tile, float tileSize, Vector3 center)
        {
            // Ferns grow against the sheltered face of the stones; the far side opens into grass.
            for (int i = 0; i < ClearingBanks.Length; i++)
            {
                var bank = ClearingBanks[i];
                Vector2 anchor = new(bank.x, bank.y);
                var facing = Quaternion.Euler(0, bank.z, 0);
                float mirror = i % 2 == 0 ? 1f : -1f;
                Add(5 + i % 3, 0, 0, bank.w, 1.48f);
                Add(5 + (i + 1) % 3, -.60f * bank.w, .52f, bank.w * .58f, 1.27f);
                Add(i % 3, .50f * bank.w, .34f * bank.w, 2.28f, 1.07f);
                Add((i + 1) % 3, .06f, .72f * bank.w, 1.75f, .94f);
                Add((i + 2) % 3, -.62f * bank.w, .65f * bank.w, 1.31f, 1.10f);
                Add(3 + i % 2, -.96f * bank.w, -.28f, 1.62f, 1.16f);
                Add(3 + (i + 1) % 2, .92f * bank.w, .58f * bank.w, 1.33f, 1f);

                void Add(int variant, float along, float across, float size, float height)
                {
                    Vector3 delta = facing * new Vector3(along, 0, across * mirror);
                    Vector2 pos = anchor + new Vector2(delta.x, delta.z);
                    Vector2 relative = pos - tile;
                    if (relative.x < -tileSize * .5f || relative.x >= tileSize * .5f ||
                        relative.y < -tileSize * .5f || relative.y >= tileSize * .5f) return;
                    float clearance = size * .72f;
                    if (pos.magnitude < 8.65f + clearance || ForestFloorArt.IsTrail(pos) ||
                        ForestFloorArt.IsTrail(pos + Vector2.right * clearance) || ForestFloorArt.IsTrail(pos - Vector2.right * clearance) ||
                        ForestFloorArt.IsTrail(pos + Vector2.up * clearance) || ForestFloorArt.IsTrail(pos - Vector2.up * clearance)) return;
                    var expedition = ForestExpedition.Instance;
                    if (expedition != null && expedition.IsLandmarkArea(center + new Vector3(pos.x, 0, pos.y), clearance)) return;
                    instances.Add(new CombineInstance
                    {
                        mesh = _understory[variant],
                        transform = Matrix4x4.TRS(new Vector3(relative.x, .052f, relative.y),
                            Quaternion.Euler(0, bank.z + along * 53f + across * 31f, 0), new Vector3(size, size * height, size))
                    });
                }
            }
        }

        private GameObject Draw(string name, Transform parent, Mesh mesh)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = _material;
            return obj;
        }

        public void Dispose()
        {
            if (_cover != null) Object.Destroy(_cover.gameObject);
            foreach (Mesh mesh in _trees) Object.Destroy(mesh);
            foreach (Mesh mesh in _understory) Object.Destroy(mesh);
            foreach (Mesh mesh in _patches) Object.Destroy(mesh);
            Object.Destroy(_stump);
            Object.Destroy(_material);
            Object.Destroy(_palette);
        }
    }
}
