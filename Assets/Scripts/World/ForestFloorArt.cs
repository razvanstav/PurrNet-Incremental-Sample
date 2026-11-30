using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProgressiveSample
{
    internal static class ForestFloorArt
    {
        private const float ApronRadius = 8.6f;
        private const int MaskSize = 512;
        private static byte[] _trailMask;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => _trailMask = null;

        // The small clearance mask is baked from the same curves that paint the woodland paths.
        internal static bool IsTrail(Vector2 local)
        {
            if (_trailMask == null)
                _trailMask = Resources.Load<TextAsset>("ForestTrailClearance").bytes;
            float radius = BiomeRingCatalog.GetByIndex(0).OuterRadius;
            int x = Mathf.FloorToInt((local.x + radius) * (MaskSize / (2f * radius)));
            int z = Mathf.FloorToInt((local.y + radius) * (MaskSize / (2f * radius)));
            if ((uint)x >= MaskSize || (uint)z >= MaskSize) return false;
            int bit = z * MaskSize + x;
            return (_trailMask[bit >> 3] & (1 << (bit & 7))) != 0;
        }

        // Carry the copper ground slightly into the forest at its edge, following an irregular contour.
        internal static void ShapeCopperVerge(Mesh ground, float radius, float uvScale)
        {
            var vertices = ground.vertices;
            var uv = ground.uv;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 p = vertices[i];
                if (p.sqrMagnitude > (radius + .02f) * (radius + .02f)) continue;
                float depth = .35f + 3.8f * Mathf.PerlinNoise(81f + p.x * .16f, 43f + p.z * .16f)
                    + .85f * Mathf.PerlinNoise(p.x * .63f, p.z * .63f);
                p *= (radius - depth) / radius;
                vertices[i] = p;
                uv[i] = new Vector2(p.x, p.z) * uvScale;
            }
            ground.vertices = vertices;
            ground.uv = uv;
            ground.RecalculateBounds();
        }

        internal static void Build(Transform parent, List<Mesh> ownedMeshes, List<Material> ownedMaterials)
        {
            AddDisc("Solul pădurii", "ForestFloorPaint", BiomeRingCatalog.GetByIndex(0).OuterRadius, .012f, 160, .10f, 0f);
            AddDisc("Platforma de încărcare", "ForestLoadingApron", ApronRadius, .043f, 112, .27f, .22f);

            void AddDisc(string name, string textureName, float radius, float height, int sides,
                float smoothness, float metal)
            {
                var vertices = new Vector3[sides + 1];
                var uv = new Vector2[vertices.Length];
                var normals = new Vector3[vertices.Length];
                var triangles = new int[sides * 3];
                uv[0] = new Vector2(.5f, .5f);
                normals[0] = Vector3.up;
                for (int i = 0; i < sides; i++)
                {
                    float angle = 2f * Mathf.PI * i / sides;
                    Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
                    vertices[i + 1] = new Vector3(direction.x * radius, 0, direction.y * radius);
                    uv[i + 1] = uv[0] + direction * .5f;
                    normals[i + 1] = Vector3.up;
                    triangles[i * 3] = 0;
                    triangles[i * 3 + 1] = (i + 1) % sides + 1;
                    triangles[i * 3 + 2] = i + 1;
                }
                var mesh = new Mesh { name = name, vertices = vertices, normals = normals, uv = uv, triangles = triangles };
                ownedMeshes.Add(mesh);
                var material = MaterialPalette.CreateDynamic(Color.white, smoothness, metal);
                MaterialPalette.SetTexture(material, Resources.Load<Texture2D>(textureName));
                ownedMaterials.Add(material);
                var surface = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                surface.transform.SetParent(parent, false);
                surface.transform.localPosition = Vector3.up * height;
                surface.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = surface.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }
        }
    }
}
