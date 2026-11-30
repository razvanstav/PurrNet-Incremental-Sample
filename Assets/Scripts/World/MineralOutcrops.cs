using System.Collections.Generic;
using UnityEngine;

namespace ProgressiveSample
{
    internal sealed class MineralOutcrops
    {
        // Foundation, shadow, weathered face, ledge, accent, dark foliage, leaf, edge.
        private static readonly string[][] Strata =
        {
            new[] { "6b5444", "735440", "af8b67", "d2b88e", "739c83", "536a4c", "87965a", "bdad6b" },
            new[] { "765a43", "8d6f4a", "b99761", "dec18b", "a6ae89", "757748", "9f995c", "d2b66f" },
            new[] { "344853", "405063", "718297", "94a4b9", "89c9c8", "454963", "5a7899", "96d6d3" },
            new[] { "423d47", "514955", "685d65", "8a7976", "ac7965", "554149", "84605c", "b38473" },
            new[] { "443d55", "514860", "736783", "978aa5", "a290c3", "58596f", "7c829b", "a4b4c7" }
        };

        internal static Texture2D MakePalette()
        {
            var palette = new Texture2D(8, Strata.Length, TextureFormat.RGBA32, false)
            { name = "Paletă de geologie", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var colors = new Color[8 * Strata.Length];
            for (int ring = 0; ring < Strata.Length; ring++)
                for (int i = 0; i < 8; i++) ColorUtility.TryParseHtmlString("#" + Strata[ring][i], out colors[ring * 8 + i]);
            palette.SetPixels(colors);
            palette.Apply(false, true);
            return palette;
        }

        // Stable per cluster and independent of gameplay RNG, including harvest and drone selection.
        internal struct Scatter
        {
            private uint _state;
            internal Scatter(int x, int z)
            {
                _state = unchecked((uint)x * 0x9E3779B1u ^ (uint)z * 0x85EBCA77u ^ 0xA341316Cu);
                _state ^= _state >> 16;
                _state = unchecked(_state * 0x7FEB352Du);
                _state ^= _state >> 15;
                if (_state == 0) _state = 1;
            }
            internal float Unit
            {
                get
                {
                    _state ^= _state << 13;
                    _state ^= _state >> 17;
                    _state ^= _state << 5;
                    return (_state >> 8) * (1f / 16777216);
                }
            }
            internal float Range(float min, float max) => Mathf.Lerp(min, max, Unit);
        }

        private readonly List<Vector3> _points = new(4200);
        private readonly List<Vector3> _normals = new(4200);
        private readonly List<Vector2> _uv = new(4200);
        private readonly List<int> _indices = new(4200);
        private readonly Vector3[] _outline = new Vector3[10];
        private Vector3 _center, _across, _forward;
        private int _row;
        internal bool Empty => _points.Count == 0;

        internal void Clear()
        {
            _points.Clear();
            _normals.Clear();
            _uv.Clear();
            _indices.Clear();
        }

        internal void Apply(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(_points);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_indices, 0);
        }

        internal void Cluster(Vector3 spot, int ring, ref Scatter scatter)
        {
            _center = spot + Vector3.up * .05f;
            float angle = scatter.Range(-Mathf.PI, Mathf.PI);
            _across = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            _forward = new Vector3(-_across.z, 0, _across.x);
            _row = ring - 2;
            float size = scatter.Range(.66f, 1.24f);
            if (scatter.Unit < .23f) size *= 1.35f;
            _across *= size;
            _forward *= size;
            float exposure = scatter.Unit;
            if (exposure < .25f && ring <= 3)
            {
                Leaves(Vector3.zero, .78f, ring == 3, ref scatter);
                Leaves(new Vector3(.80f, 0, -.26f), .46f, ring == 3, ref scatter);
            }
            else if (exposure > .16f) Formation(ring, size, ref scatter);

            int chips = 3 + (int)(scatter.Unit * 4);
            for (int j = 0; j < chips; j++)
            {
                float a = scatter.Range(-Mathf.PI, Mathf.PI);
                float r = scatter.Range(1.3f, 2.45f);
                float s = scatter.Range(.12f, .38f);
                Bed(new Vector3(Mathf.Cos(a) * r, -.015f, Mathf.Sin(a) * r),
                    s * 1.28f, s, s * .42f, 5, 1, 2, ref scatter);
            }
        }

        private void Formation(int ring, float size, ref Scatter scatter)
        {
            switch (ring)
            {
                case 2:
                    // Low eroded limestone bench, exposed cap, copper patina and remnant woodland sedges.
                    Bed(Vector3.zero, 1.38f, .72f, .24f * size, 7, 1, 2, ref scatter);
                    Bed(new Vector3(-.25f, .18f * size, .05f), .98f, .64f, .29f * size, 7, 2, 3, ref scatter);
                    Bed(new Vector3(.94f, .03f, .68f), .60f, .38f, .18f * size, 6, 1, 4, ref scatter);
                    Leaves(new Vector3(-1.09f, 0, .54f), .84f, false, ref scatter);
                    Leaves(new Vector3(-1.62f, 0, .15f), .57f, false, ref scatter);
                    break;
                case 3:
                    // Sandstone ledges have a tapering, stepped profile; dry seed heads grow below the lip.
                    Bed(Vector3.zero, 1.52f, .84f, .35f * size, 7, 1, 2, ref scatter);
                    Bed(new Vector3(.17f, .28f * size, .02f), 1.19f, .68f, .29f * size, 7, 2, 3, ref scatter);
                    Bed(new Vector3(.27f, .50f * size, .06f), .64f, .48f, .13f * size, 6, 2, 3, ref scatter);
                    Leaves(new Vector3(-1.21f, 0, .66f), .94f, true, ref scatter);
                    Leaves(new Vector3(-1.75f, 0, .85f), .62f, true, ref scatter);
                    break;
                case 4:
                    // Cool slate supports squat, pale-edged cave mushrooms distinct from harvestable prisms.
                    Bed(Vector3.zero, 1.28f, .81f, .32f * size, 7, 1, 2, ref scatter);
                    Bed(new Vector3(.49f, .20f * size, .24f), .86f, .55f, .24f * size, 6, 2, 3, ref scatter);
                    for (int cap = 0; cap < 4; cap++)
                    {
                        Vector3 basePoint = new(scatter.Range(-1.25f, -.32f), .05f, scatter.Range(.36f, 1.12f));
                        float h = scatter.Range(.25f, .64f) * size;
                        Bed(basePoint, .07f, .09f, h, 5, 5, 5, ref scatter);
                        Bed(basePoint + Vector3.up * h, h * .71f, h * .59f, h * .29f, 7, 7, 6, ref scatter);
                    }
                    break;
                case 5:
                    // A broken impact lip, partially buried in its own ejecta.
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * .58f + scatter.Range(-.07f, .07f);
                        Vector3 p = new(Mathf.Cos(a) * 1.48f, 0, Mathf.Sin(a) * .96f);
                        float s = scatter.Range(.42f, .86f);
                        Bed(p, s, s * .77f, s * .55f * size, 6, 1, i == 2 ? 4 : 2, ref scatter);
                    }
                    Bed(new Vector3(-1.40f, 0, -.81f), .50f, .36f, .23f, 5, 0, 3, ref scatter);
                    break;
                default:
                    // Cleaved, angular foliation of the deep mantle, scored with pale mineral lamellae.
                    Bed(Vector3.zero, 1.48f, .70f, .26f * size, 5, 1, 2, ref scatter);
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 p = new(-.35f + .47f * i, .16f * size, .13f * i);
                        float h = (1f - .22f * i) * size;
                        Blade(p, h, .40f - .065f * i, i == 1 ? 4 : 3);
                    }
                    Bed(new Vector3(1.40f, 0, -.63f), .57f, .32f, .14f * size, 5, 1, 3, ref scatter);
                    break;
            }
        }

        private void Bed(Vector3 local, float width, float depth, float height, int sides,
            int sideColor, int topColor, ref Scatter scatter)
        {
            Vector3 center = Point(local);
            float spin = scatter.Range(-.32f, .32f);
            for (int i = 0; i < sides; i++)
            {
                float a = spin + (i + scatter.Range(-.13f, .13f)) * (2f * Mathf.PI / sides);
                float scale = scatter.Range(.83f, 1.13f);
                _outline[i] = (_across * (Mathf.Cos(a) * width) + _forward * (Mathf.Sin(a) * depth)) * scale;
            }
            Vector3 rim = center + Vector3.up * height * .60f;
            Vector3 cap = center + Vector3.up * height + _across * (.04f * width);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = _outline[i], b = _outline[(i + 1) % sides];
                Vector3 loA = center + a * .90f, loB = center + b * .90f;
                Vector3 hiA = rim + a, hiB = rim + b;
                Vector3 topA = cap + a * .74f, topB = cap + b * .74f;
                Quad(loA, hiA, hiB, loB, sideColor);
                Quad(hiA, topA, topB, hiB, i % 4 == 2 ? topColor : sideColor);
                Tri(cap, topB, topA, topColor);
            }
        }

        private void Leaves(Vector3 local, float h, bool dry, ref Scatter scatter)
        {
            int count = dry ? 8 : 10;
            Vector3 root = Point(local);
            for (int i = 0; i < count; i++)
            {
                float a = (i + scatter.Unit * .45f) * 2f * Mathf.PI / count;
                Vector3 along = (_across * Mathf.Cos(a) + _forward * Mathf.Sin(a));
                Vector3 width = (-_across * Mathf.Sin(a) + _forward * Mathf.Cos(a)) * (dry ? .055f : .092f) * h;
                Vector3 middle = root + along * (h * .28f) + Vector3.up * (h * .39f);
                Vector3 tip = root + along * (h * scatter.Range(.53f, .91f)) + Vector3.up * (h * scatter.Range(.41f, .90f));
                Tri(root, tip, middle - width, 5);
                Tri(root, middle + width, tip, i % 3 == 0 ? 7 : 6);
                if (dry && i % 3 == 0)
                    Tri(tip - width, tip + Vector3.up * (.16f * h), tip + width, 7);
            }
        }

        private void Blade(Vector3 p, float h, float w, int cap)
        {
            Vector3 a = Point(p + new Vector3(-w, 0, -.30f)), b = Point(p + new Vector3(w, 0, .24f));
            Vector3 c = b + _across * .23f + Vector3.up * h;
            Vector3 d = a + _across * .12f + Vector3.up * (h * .67f);
            Vector3 thickness = _forward * .17f;
            Quad(a, d, c, b, 2);
            Quad(a + thickness, b + thickness, c + thickness, d + thickness, 1);
            Quad(d, d + thickness, c + thickness, c, cap);
            Quad(b, c, c + thickness, b + thickness, 3);
        }

        private Vector3 Point(Vector3 p) => _center + _across * p.x + Vector3.up * p.y + _forward * p.z;

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int color)
        {
            Tri(a, b, c, color);
            Tri(a, c, d, color);
        }

        private void Tri(Vector3 a, Vector3 b, Vector3 c, int color)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            Vector2 uv = new((color + .5f) / 8, (_row + .5f) / Strata.Length);
            int i = _points.Count;
            _points.Add(a); _points.Add(b); _points.Add(c);
            _normals.Add(normal); _normals.Add(normal); _normals.Add(normal);
            _uv.Add(uv); _uv.Add(uv); _uv.Add(uv);
            _indices.Add(i); _indices.Add(i + 1); _indices.Add(i + 2);
        }
    }
}
