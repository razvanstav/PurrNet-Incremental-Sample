using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace ProgressiveSample
{
    // Every face samples one swatch. Branches, needles, bark and moss share one lit material.
    internal sealed class ForestPlantMeshes
    {
        private const int Bark = 0, Needle = 5, Broadleaf = 12, Rock = 18, Fern = 23, EndGrain = 29;
        internal static readonly Color32[] Swatches =
        {
            new(71,43,32,255), new(91,53,35,255), new(114,72,48,255), new(138,87,53,255), new(156,104,61,255),
            new(30,62,54,255), new(37,76,57,255), new(45,90,58,255), new(53,104,61,255),
            new(65,118,62,255), new(83,128,63,255), new(111,141,66,255),
            new(46,72,45,255), new(57,91,48,255), new(74,108,49,255), new(94,128,52,255),
            new(117,143,61,255), new(144,154,70,255),
            new(69,78,83,255), new(81,87,88,255), new(105,107,99,255), new(89,101,64,255), new(113,125,69,255),
            new(55,83,47,255), new(72,103,50,255), new(93,122,57,255), new(114,137,64,255), new(137,150,71,255), new(158,141,78,255),
            new(159,108,68,255), new(202,150,90,255), new(227,177,106,255)
        };

        private readonly List<Vector3> _points = new();
        private readonly List<Vector2> _uv = new();
        private readonly List<int> _indices = new();
        private readonly Random _random;
        private ForestPlantMeshes(int seed) { _random = new Random(seed); }
        private float Rand(float low, float high) => Mathf.Lerp(low, high, (float)_random.NextDouble());
        private static Vector3 Radial(float angle) => new(Mathf.Sin(angle), 0, Mathf.Cos(angle));

        private void Face(Vector3 a, Vector3 b, Vector3 c, int swatch)
        {
            int first = _points.Count;
            _points.Add(a); _points.Add(b); _points.Add(c);
            Vector2 uv = new((swatch + .5f) / Swatches.Length, .5f);
            _uv.Add(uv); _uv.Add(uv); _uv.Add(uv);
            _indices.Add(first); _indices.Add(first + 1); _indices.Add(first + 2);
        }

        private Mesh Bake(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_points);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private Vector3[] Ring(Vector3 center, int sides, float radius, float phase, float verticalJitter = 0)
        {
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
                ring[i] = center + Radial(phase + 2 * Mathf.PI * i / sides) * radius * Rand(.89f, 1.08f) +
                    Vector3.up * Rand(-verticalJitter, verticalJitter);
            return ring;
        }

        private void Band(Vector3[] lower, Vector3[] upper, int swatch, int colorCount = 1)
        {
            for (int i = 0; i < lower.Length; i++)
            {
                int j = (i + 1) % lower.Length;
                int tint = swatch + _random.Next(colorCount);
                Face(lower[i], lower[j], upper[j], tint);
                Face(lower[i], upper[j], upper[i], tint);
            }
        }

        private void Cap(Vector3[] rim, Vector3 tip, int swatch, int colorCount)
        {
            for (int i = 0; i < rim.Length; i++)
                Face(rim[i], rim[(i + 1) % rim.Length], tip, swatch + _random.Next(colorCount));
        }

        private void Wood(Vector3 from, Vector3 to, float baseRadius, float topRadius, int sides = 7)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 right = Vector3.Cross(axis, Mathf.Abs(axis.y) > .85f ? Vector3.forward : Vector3.up).normalized;
            Vector3 ahead = Vector3.Cross(right, axis);
            var bottom = new Vector3[sides];
            var top = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2 * Mathf.PI / sides;
                Vector3 edge = right * Mathf.Sin(a) + ahead * Mathf.Cos(a);
                bottom[i] = from + edge * baseRadius;
                top[i] = to + edge * topRadius;
            }
            Band(bottom, top, Bark, 4);
        }

        private void Roots(float width)
        {
            for (int i = 0; i < 5; i++)
            {
                Vector3 d = Radial(i * 1.2566f + Rand(-.2f,.2f));
                Vector3 side = new Vector3(d.z, 0, -d.x) * width * .50f;
                Vector3 tip = d * width * Rand(1.7f, 2.45f);
                Vector3 basePoint = d * width * .56f;
                Vector3 ridge = basePoint + Vector3.up * width * 1.74f;
                Face(basePoint - side, tip, ridge, Bark + 2);
                Face(tip, basePoint + side, ridge, Bark + 1);
            }
        }

        private void PineSkirt(Vector3 center, float radius, float height, float phase, int tone)
        {
            const int tips = 8;
            var edge = new Vector3[tips * 2];
            var shoulder = new Vector3[edge.Length];
            for (int i = 0; i < edge.Length; i++)
            {
                float a = phase + 2 * Mathf.PI * i / edge.Length;
                bool bough = i % 2 == 0;
                Vector3 ray = Radial(a);
                edge[i] = center + ray * radius * (bough ? Rand(.96f,1.08f) : Rand(.64f,.84f)) +
                    Vector3.up * height * (bough ? Rand(-.14f,.02f) : Rand(.08f,.18f));
                shoulder[i] = center + ray * radius * Rand(.45f,.57f) + Vector3.up * height * Rand(.43f,.57f);
            }
            Band(edge, shoulder, Needle + tone, 3);
            Cap(shoulder, center + Vector3.up * height, Needle + tone + 1, 3);
            Vector3 underside = center - Vector3.up * .26f;
            for (int i = 0; i < edge.Length; i++)
                Face(edge[(i + 1) % edge.Length], edge[i], underside, Needle);
        }

        private void Crown(Vector3 center, float radius, float height, int tint)
        {
            const int sides = 7;
            float phase = Rand(0, 5);
            var bottom = Ring(center - Vector3.up * height * .47f, sides, radius * .44f, phase);
            var belly = Ring(center - Vector3.up * .04f, sides, radius, phase + .10f, .09f);
            var upper = Ring(center + Vector3.up * height * .32f, sides, radius * .70f, phase + .22f, .05f);
            Band(bottom, belly, Broadleaf + tint, 2);
            Band(belly, upper, Broadleaf + tint + 1, 3);
            Cap(upper, center + Vector3.up * height * .56f, Broadleaf + tint + 2, 3);
        }

        internal static Mesh Tree(int variant)
        {
            var b = new ForestPlantMeshes(570 + variant * 67);
            bool pine = variant < 5;
            float width = pine ? .23f : .28f;
            b.Roots(width);
            if (pine)
            {
                float h = b.Rand(2.95f, 3.78f);
                float breadth = b.Rand(1.10f, 1.38f);
                b.Wood(Vector3.zero, new Vector3(.06f,h*.77f,0), width, .095f);
                for (int tier = 0; tier < 4; tier++)
                {
                    float fraction = tier / 3f;
                    Vector3 center = new(.04f * tier, h * (.28f + .163f * tier), 0);
                    b.PineSkirt(center, breadth * Mathf.Lerp(1,.36f,fraction), h * Mathf.Lerp(.37f,.24f,fraction),
                        tier * .41f + .3f * variant, Mathf.Min(3, tier / 2 + variant % 3));
                }
            }
            else
            {
                var fork = new Vector3(.10f, 1.24f, -.06f);
                b.Wood(Vector3.zero, fork, width, .18f);
                for (int branch = 0; branch < 3; branch++)
                {
                    Vector3 outer = fork + Radial(branch * 2.09f + variant) * b.Rand(.60f,.83f) +
                        Vector3.up * b.Rand(.55f,.80f);
                    b.Wood(fork, outer + Vector3.up * .22f, .145f, .068f, 6);
                    b.Crown(outer + Vector3.up * .43f, b.Rand(.79f, 1.03f), 1.18f, (branch + variant) % 2);
                }
                b.Crown(fork + Vector3.up * 1.58f, 1.0f, 1.35f, 1);
            }
            return b.Bake(pine ? "Molid de lizieră" : "Foios ramificat");
        }

        internal static Mesh Stump()
        {
            var b = new ForestPlantMeshes(42);
            b.Roots(.29f);
            var foot = b.Ring(Vector3.zero, 10, .33f, 0);
            var outer = b.Ring(Vector3.up * .42f, 10, .25f, 0, .026f);
            var cut = outer;
            b.Band(foot, outer, Bark, 4);
            // Concentric cut surface, sharing exactly the sloping outer edge with the bark.
            Vector3 center = new(0,.425f,0);
            foreach (var (radius, color) in new[] { (.88f, EndGrain + 2), (.70f, EndGrain), (.61f, EndGrain + 2),
                                                    (.38f, EndGrain + 1), (.29f, EndGrain) })
            {
                var inner = new Vector3[cut.Length];
                for (int i = 0; i < cut.Length; i++)
                    inner[i] = Vector3.Lerp(center, outer[i], radius);
                b.Band(cut, inner, color);
                cut = inner;
            }
            b.Cap(cut, center, EndGrain + 1, 1);
            return b.Bake("Ciot cu inele");
        }

        private void Frond(Vector3 origin, Vector3 direction, float length, int tint)
        {
            Vector3 side = new(direction.z,0,-direction.x);
            Vector3 Spine(float t) => origin + direction * length * t +
                Vector3.up * length * (.70f * Mathf.Sin(t * 2.37f) + .05f);
            Vector3 end = Spine(1);
            Face(origin - side * .025f, end, origin + side * .025f, Fern + 2);
            for (int i = 0; i < 5; i++)
            {
                float t = .14f + i * .145f;
                float width = length * (.21f - t * .17f);
                var start = Spine(t);
                var middle = Spine(t + .12f);
                foreach (int sign in LeafSides)
                {
                    var tip = middle + side * (sign * width) + direction * width * .64f + Vector3.up * width * .22f;
                    var inside = Spine(t + .20f);
                    if (sign > 0) Face(start, inside, tip, tint);
                    else Face(start, tip, inside, tint + 1);
                }
            }
        }
        private static readonly int[] LeafSides = { -1, 1 };

        internal static Mesh Understory(int variant)
        {
            var b = new ForestPlantMeshes(278 + variant * 53);
            if (variant < 3)
            {
                for (int frond = 0; frond < 8; frond++)
                    b.Frond(Vector3.zero, Radial(frond * .7854f + b.Rand(-.15f, .15f)),
                        b.Rand(.43f,.84f), Fern + (variant + frond) % 3);
            }
            else if (variant < 5)
            {
                for (int blade = 0; blade < 15; blade++)
                {
                    var d = Radial(b.Rand(0,6.28f));
                    var mid = d * b.Rand(.16f,.31f) + Vector3.up * b.Rand(.14f,.30f);
                    var side = new Vector3(d.z,0,-d.x) * b.Rand(.05f,.09f);
                    var tip = mid * 1.57f + Vector3.up * b.Rand(-.05f,.22f);
                    b.Face(Vector3.zero, mid - side, tip, Fern + 1);
                    b.Face(Vector3.zero, tip, mid + side, Fern + 3 + variant % 2);
                }
            }
            else
            {
                for (int stone = 0; stone < 3; stone++)
                {
                    Vector3 center = stone == 0 ? Vector3.zero : Radial(b.Rand(0, 6.28f)) * b.Rand(.3f,.6f);
                    float width = stone == 0 ? b.Rand(.45f,.73f) : b.Rand(.14f,.30f);
                    var bottom = b.Ring(center - Vector3.up*.015f, 7, width, .10f);
                    var belly = b.Ring(center + Vector3.up * (.25f*width), 7, width, .20f);
                    var upper = b.Ring(center + Vector3.up * (.52f*width), 7, width * .60f, .38f, .025f);
                    b.Band(bottom, belly, Rock, 2);
                    b.Band(belly, upper, Rock+1, 3);
                    b.Cap(upper, center + Vector3.up * (.61f*width), Rock+3, 2);
                }
            }
            return b.Bake(variant < 3 ? "Ferigă" : variant < 5 ? "Smoc de iarbă" : "Bolovani cu mușchi");
        }
    }
}
