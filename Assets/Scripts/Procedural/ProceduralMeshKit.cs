using System.Collections.Generic;
using UnityEngine;

namespace ProgressiveSample
{
    /// <summary>
    /// Runtime procedural low-poly mesh generator with flat-shaded normals matching Kenney's art style.
    /// Generates sawblades, octagonal shredder hoppers, prisms, crystals, coins, and faceted rocks.
    /// </summary>
    public static class ProceduralMeshKit
    {
        private static Mesh _sawbladeMesh;
        private static Mesh _hopperMesh;
        private static Mesh _chassisMesh;
        private static Mesh _moundMesh;
        private static Mesh _oreNuggetMesh;
        private static Mesh _coinMesh;
        private static Mesh _crystalMesh;
        private static Mesh _pylonMesh;
        private static Mesh _pylonHaloMesh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticMeshes()
        {
            _sawbladeMesh = null;
            _hopperMesh = null;
            _chassisMesh = null;
            _moundMesh = null;
            _oreNuggetMesh = null;
            _coinMesh = null;
            _crystalMesh = null;
            _pylonMesh = null;
            _pylonHaloMesh = null;
        }

        public static Mesh GetSawbladeMesh()
        {
            if (_sawbladeMesh == null)
                _sawbladeMesh = BuildSawblade(12, 0.28f, 0.48f, 0.07f);
            return _sawbladeMesh;
        }

        public static Mesh GetHopperMesh()
        {
            if (_hopperMesh == null)
                _hopperMesh = BuildHollowHopper(8, 0.58f, 1.08f, 0.62f, 0.09f);
            return _hopperMesh;
        }

        public static Mesh GetChassisMesh()
        {
            if (_chassisMesh == null)
                _chassisMesh = BuildTaperedPrism(8, 1.15f, 0.96f, 0.78f);
            return _chassisMesh;
        }

        public static Mesh GetSiloMoundMesh()
        {
            if (_moundMesh == null)
                _moundMesh = BuildFacetedRock(0.65f, 1, 0.22f, 42);
            return _moundMesh;
        }

        public static Mesh GetOreNuggetMesh()
        {
            if (_oreNuggetMesh == null)
                _oreNuggetMesh = BuildFacetedRock(0.36f, 1, 0.26f, 137);
            return _oreNuggetMesh;
        }

        public static Mesh GetCoinMesh()
        {
            if (_coinMesh == null)
                _coinMesh = BuildTaperedPrism(8, 0.24f, 0.24f, 0.08f);
            return _coinMesh;
        }

        public static Mesh GetCrystalMesh()
        {
            if (_crystalMesh == null)
                _crystalMesh = BuildDoublePyramid(6, 0.28f, 0.85f);
            return _crystalMesh;
        }

        public static Mesh GetPylonMesh()
        {
            if (_pylonMesh == null)
                _pylonMesh = BuildTaperedPrism(6, 0.48f, 0.24f, 2.35f);
            return _pylonMesh;
        }

        public static Mesh GetPylonHaloMesh()
        {
            if (_pylonHaloMesh == null)
                _pylonHaloMesh = BuildHollowHopper(8, 0.85f, 0.85f, 0.14f, 0.14f);
            return _pylonHaloMesh;
        }

        public static Mesh BuildFlatAnnulus(int segments, float innerRadius, float outerRadius, float uvWorldScale = 0.08f)
        {
            var verts = new List<Vector3>(segments * 6);
            var norms = new List<Vector3>(segments * 6);
            var uvs = new List<Vector2>(segments * 6);
            var tris = new List<int>(segments * 6);

            float rIn = Mathf.Max(0.1f, innerRadius);
            float rOut = Mathf.Max(rIn + 0.1f, outerRadius);

            for (int i = 0; i < segments; i++)
            {
                float a0 = (i / (float)segments) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segments) * Mathf.PI * 2f;

                Vector3 i0 = new(Mathf.Cos(a0) * rIn, 0f, Mathf.Sin(a0) * rIn);
                Vector3 i1 = new(Mathf.Cos(a1) * rIn, 0f, Mathf.Sin(a1) * rIn);
                Vector3 o0 = new(Mathf.Cos(a0) * rOut, 0f, Mathf.Sin(a0) * rOut);
                Vector3 o1 = new(Mathf.Cos(a1) * rOut, 0f, Mathf.Sin(a1) * rOut);

                // CW when viewed from +Y => normal points strictly +Y
                AddFlatQuad(verts, norms, tris, i0, i1, o1, o0);
                uvs.Add(new Vector2(i0.x * uvWorldScale, i0.z * uvWorldScale));
                uvs.Add(new Vector2(i1.x * uvWorldScale, i1.z * uvWorldScale));
                uvs.Add(new Vector2(o1.x * uvWorldScale, o1.z * uvWorldScale));
                uvs.Add(new Vector2(i0.x * uvWorldScale, i0.z * uvWorldScale));
                uvs.Add(new Vector2(o1.x * uvWorldScale, o1.z * uvWorldScale));
                uvs.Add(new Vector2(o0.x * uvWorldScale, o0.z * uvWorldScale));
            }

            return FinalizeMesh($"ProceduralAnnulus_{Mathf.RoundToInt(rIn)}_{Mathf.RoundToInt(rOut)}", verts, norms, tris, uvs);
        }

        public static Mesh BuildSawblade(int teeth, float innerRadius, float outerRadius, float thickness)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            float halfY = thickness * 0.5f;
            int totalPoints = teeth * 2;
            var ring = new Vector2[totalPoints];

            for (int i = 0; i < totalPoints; i++)
            {
                bool isTip = (i % 2) == 0;
                // Slight forward rake angle on saw tips for aggressive industrial silhouette
                float angleOffset = isTip ? 0.12f : 0f;
                float angle = ((i + angleOffset) / totalPoints) * Mathf.PI * 2f;
                float r = isTip ? outerRadius : innerRadius;
                ring[i] = new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);
            }

            Vector3 topCenter = new(0f, halfY, 0f);
            Vector3 botCenter = new(0f, -halfY, 0f);

            for (int i = 0; i < totalPoints; i++)
            {
                int next = (i + 1) % totalPoints;
                Vector3 t0 = new(ring[i].x, halfY, ring[i].y);
                Vector3 t1 = new(ring[next].x, halfY, ring[next].y);
                Vector3 b0 = new(ring[i].x, -halfY, ring[i].y);
                Vector3 b1 = new(ring[next].x, -halfY, ring[next].y);

                // Top cap (CCW looking from +Y: topCenter -> t1 -> t0)
                AddFlatTriangle(verts, norms, tris, topCenter, t1, t0);
                // Bottom cap
                AddFlatTriangle(verts, norms, tris, botCenter, b0, b1);
                // Outer edge quad
                AddFlatQuad(verts, norms, tris, b0, t0, t1, b1);
            }

            return FinalizeMesh("ProceduralSawblade", verts, norms, tris);
        }

        public static Mesh BuildHollowHopper(int sides, float bottomOuterR, float topOuterR, float height, float wallThickness)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            float bottomInnerR = Mathf.Max(0.15f, bottomOuterR - wallThickness);
            float topInnerR = Mathf.Max(0.25f, topOuterR - wallThickness);

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;

                Vector2 dir0 = new(Mathf.Cos(a0), Mathf.Sin(a0));
                Vector2 dir1 = new(Mathf.Cos(a1), Mathf.Sin(a1));

                Vector3 bo0 = new(dir0.x * bottomOuterR, 0f, dir0.y * bottomOuterR);
                Vector3 bo1 = new(dir1.x * bottomOuterR, 0f, dir1.y * bottomOuterR);
                Vector3 to0 = new(dir0.x * topOuterR, height, dir0.y * topOuterR);
                Vector3 to1 = new(dir1.x * topOuterR, height, dir1.y * topOuterR);

                Vector3 bi0 = new(dir0.x * bottomInnerR, 0f, dir0.y * bottomInnerR);
                Vector3 bi1 = new(dir1.x * bottomInnerR, 0f, dir1.y * bottomInnerR);
                Vector3 ti0 = new(dir0.x * topInnerR, height, dir0.y * topInnerR);
                Vector3 ti1 = new(dir1.x * topInnerR, height, dir1.y * topInnerR);

                // Outer wall
                AddFlatQuad(verts, norms, tris, bo0, to0, to1, bo1);
                // Inner funnel wall (facing inward)
                AddFlatQuad(verts, norms, tris, bi1, ti1, ti0, bi0);
                // Top lip rim
                AddFlatQuad(verts, norms, tris, ti0, ti1, to1, to0);
                // Bottom rim
                AddFlatQuad(verts, norms, tris, bo0, bo1, bi1, bi0);
            }

            return FinalizeMesh("ProceduralHopper", verts, norms, tris);
        }

        public static Mesh BuildTaperedPrism(int sides, float bottomRadius, float topRadius, float height)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            Vector3 botCenter = Vector3.zero;
            Vector3 topCenter = new(0f, height, 0f);

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;

                Vector3 b0 = new(Mathf.Cos(a0) * bottomRadius, 0f, Mathf.Sin(a0) * bottomRadius);
                Vector3 b1 = new(Mathf.Cos(a1) * bottomRadius, 0f, Mathf.Sin(a1) * bottomRadius);
                Vector3 t0 = new(Mathf.Cos(a0) * topRadius, height, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = new(Mathf.Cos(a1) * topRadius, height, Mathf.Sin(a1) * topRadius);

                AddFlatQuad(verts, norms, tris, b0, t0, t1, b1);
                AddFlatTriangle(verts, norms, tris, topCenter, t1, t0);
                AddFlatTriangle(verts, norms, tris, botCenter, b0, b1);
            }

            return FinalizeMesh("ProceduralPrism", verts, norms, tris);
        }

        public static Mesh BuildDoublePyramid(int sides, float midRadius, float totalHeight)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            Vector3 bottomTip = Vector3.zero;
            float midY = totalHeight * 0.35f;
            Vector3 topTip = new(0f, totalHeight, 0f);

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;

                Vector3 m0 = new(Mathf.Cos(a0) * midRadius, midY, Mathf.Sin(a0) * midRadius);
                Vector3 m1 = new(Mathf.Cos(a1) * midRadius, midY, Mathf.Sin(a1) * midRadius);

                AddFlatTriangle(verts, norms, tris, m0, topTip, m1);
                AddFlatTriangle(verts, norms, tris, bottomTip, m0, m1);
            }

            return FinalizeMesh("ProceduralCrystal", verts, norms, tris);
        }

        public static Mesh BuildFacetedRock(float radius, int subdivisions, float noiseStrength, int seed)
        {
            // Start from an icosahedron and perturb vertices deterministically for crisp low-poly boulders
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var baseVerts = new List<Vector3>
            {
                new Vector3(-1,  t,  0).normalized, new Vector3( 1,  t,  0).normalized,
                new Vector3(-1, -t,  0).normalized, new Vector3( 1, -t,  0).normalized,
                new Vector3( 0, -1,  t).normalized, new Vector3( 0,  1,  t).normalized,
                new Vector3( 0, -1, -t).normalized, new Vector3( 0,  1, -t).normalized,
                new Vector3( t,  0, -1).normalized, new Vector3( t,  0,  1).normalized,
                new Vector3(-t,  0, -1).normalized, new Vector3(-t,  0,  1).normalized
            };

            var faces = new List<(int a, int b, int c)>
            {
                (0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11),
                (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
                (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9),
                (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)
            };

            var midpointCache = new Dictionary<long, int>();
            for (int s = 0; s < subdivisions; s++)
            {
                var nextFaces = new List<(int a, int b, int c)>(faces.Count * 4);
                foreach (var (a, b, c) in faces)
                {
                    int ab = GetMidpoint(a, b, baseVerts, midpointCache);
                    int bc = GetMidpoint(b, c, baseVerts, midpointCache);
                    int ca = GetMidpoint(c, a, baseVerts, midpointCache);

                    nextFaces.Add((a, ab, ca));
                    nextFaces.Add((b, bc, ab));
                    nextFaces.Add((c, ca, bc));
                    nextFaces.Add((ab, bc, ca));
                }
                faces = nextFaces;
            }

            var rng = new System.Random(seed);
            for (int i = 0; i < baseVerts.Count; i++)
            {
                float jitter = 1f + ((float)rng.NextDouble() * 2f - 1f) * noiseStrength;
                Vector3 v = baseVerts[i] * (radius * jitter);
                // Slightly flatten underside so rocks/mounds sit solidly
                if (v.y < 0f) v.y *= 0.55f;
                baseVerts[i] = v;
            }

            var verts = new List<Vector3>(faces.Count * 3);
            var norms = new List<Vector3>(faces.Count * 3);
            var tris = new List<int>(faces.Count * 3);

            foreach (var (a, b, c) in faces)
                AddFlatTriangle(verts, norms, tris, baseVerts[a], baseVerts[b], baseVerts[c]);

            return FinalizeMesh($"ProceduralRock_{seed}", verts, norms, tris);
        }

        private static int GetMidpoint(int i0, int i1, List<Vector3> verts, Dictionary<long, int> cache)
        {
            long min = Mathf.Min(i0, i1);
            long max = Mathf.Max(i0, i1);
            long key = (min << 32) + max;

            if (cache.TryGetValue(key, out int existing))
                return existing;

            Vector3 mid = ((verts[i0] + verts[i1]) * 0.5f).normalized;
            int idx = verts.Count;
            verts.Add(mid);
            cache[key] = idx;
            return idx;
        }

        private static void AddFlatTriangle(List<Vector3> verts, List<Vector3> norms, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            int baseIdx = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            norms.Add(normal);
            norms.Add(normal);
            norms.Add(normal);
            tris.Add(baseIdx);
            tris.Add(baseIdx + 1);
            tris.Add(baseIdx + 2);
        }

        private static void AddFlatQuad(List<Vector3> verts, List<Vector3> norms, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            AddFlatTriangle(verts, norms, tris, a, b, c);
            AddFlatTriangle(verts, norms, tris, a, c, d);
        }

        private static Mesh FinalizeMesh(string name, List<Vector3> verts, List<Vector3> norms, List<int> tris, List<Vector2> uvs = null)
        {
            var mesh = new Mesh
            {
                name = name
            };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            if (uvs != null && uvs.Count == verts.Count)
                mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
