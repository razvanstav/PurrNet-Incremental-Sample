using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProgressiveSample
{
    // Both states share the buttress roots so the felled landmark still belongs to this clearing.
    internal sealed class ForestColossusArt
    {
        private enum Surface { Bark, Ridge, Shadow, Sapwood, Moss, Leaves, Amber, Gold }

        private static Mesh _roots, _standing, _stump, _westArch, _eastFork;
        private readonly List<Vector3> _vertices = new();
        private readonly List<int>[] _triangles = new List<int>[8];

        private ForestColossusArt()
        {
            for (int i = 0; i < _triangles.Length; i++)
                _triangles[i] = new List<int>();
        }

        internal static void Build(Transform standing, Transform stump)
        {
            if (!_roots) _roots = CreateRoots();
            if (!_standing) _standing = CreateCrown();
            if (!_stump) _stump = CreateStump();
            var palette = BarkPalette();
            Attach(standing, _roots, palette);
            Attach(stump, _roots, palette);
            Attach(standing, _standing, palette);
            Attach(stump, _stump, palette);
        }

        private static Material[] BarkPalette() =>
            new[]
            {
                MaterialPalette.Get(new Color(.35f, .205f, .12f)),
                MaterialPalette.Get(new Color(.49f, .31f, .17f)),
                MaterialPalette.Get(new Color(.19f, .12f, .086f)),
                MaterialPalette.Get(new Color(.72f, .48f, .25f)),
                MaterialPalette.Get(new Color(.26f, .37f, .16f)),
                MaterialPalette.Get(new Color(.56f, .63f, .24f)),
                MaterialPalette.Get(new Color(.96f, .40f, .055f), .38f, .04f, new Color(.56f, .12f, .015f)),
                MaterialPalette.Get(new Color(1f, .78f, .22f), .40f, .06f, new Color(.85f, .37f, .025f))
            };

        internal static void BuildRoot(Transform parent, bool west)
        {
            if (west && !_westArch)
            {
                var art = new ForestColossusArt();
                art.Branch(11, new(-3.9f,-.2f,.25f,.54f), new(-3.03f,1.26f,.34f,.65f),
                    new(-2.16f,2.50f,.60f,.79f), new(-.91f,3.15f,.67f,.66f),
                    new(.42f,3.01f,.55f,.49f), new(1.38f,2.06f,.34f,.61f),
                    new(2.36f,.84f,-.11f,.86f), new(3.92f,-.16f,-.57f,.37f));
                art.Branch(8, new(-2.65f,.92f,.27f,.35f), new(-2.44f,.42f,-.88f,.28f), new(-2.83f,-.04f,-1.84f,.07f));
                art.Branch(8, new(2.22f,1.18f,.18f,.54f), new(1.05f,.64f,-.58f,.52f), new(-.23f,.27f,-.91f,.38f), new(-1.22f,.13f,-.75f,.15f));
                art.LeafyBough(new(-1.95f,3.12f,.62f), .89f, 19);
                art.LeafyBough(new(-.70f,3.64f,.58f), .71f, 36);
                _westArch = art.Finish("Arcul din apus");
            }
            if (!west && !_eastFork)
            {
                var art = new ForestColossusArt();
                art.Branch(11, new(-3.18f,-.15f,-.22f,.51f), new(-2.65f,.49f,-.43f,.65f),
                    new(-1.94f,1.88f,.19f,.56f), new(-1.1f,2.79f,.65f,.48f), new(-.18f,3.17f,.91f,.24f));
                art.Branch(10, new(3.34f,-.18f,.84f,.51f), new(2.66f,.66f,.91f,.48f), new(1.85f,1.48f,.64f,.42f), new(.87f,2.02f,.37f,.18f));
                art.Branch(10, new(-2.23f,-.04f,-1.31f,.42f), new(-1.33f,.54f,-1.05f,.55f),
                    new(-.50f,.89f,-.70f,.43f), new(.26f,2.42f,-.58f,.36f), new(.8f,3.88f,-.44f,.072f));
                art.Branch(7, new(-.41f,.84f,-.71f,.29f), new(-.56f,2.15f,-.40f,.25f), new(-.33f,3.29f,-.21f,.041f));
                art.LeafyBough(new(-1.25f,3.01f,.7f), .74f, -8);
                art.LeafyBough(new(2.0f,1.8f,.59f), .51f, 33);
                _eastFork = art.Finish("Furca din răsărit");
            }
            Attach(parent, west ? _westArch : _eastFork, BarkPalette());
        }

        private static void Attach(Transform parent, Mesh mesh, Material[] materials)
        {
            var part = new GameObject(mesh.name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }

        private static Mesh CreateRoots()
        {
            var art = new ForestColossusArt();
            for (int i = 0; i < 7; i++)
            {
                var heading = Quaternion.Euler(0, 27 + 51.4f * i, 0);
                Vector3 p = heading * new Vector3(.74f, 1.04f, 0);
                Vector3 elbow = heading * new Vector3(2.4f, .30f, .24f);
                Vector3 tip = heading * new Vector3(4.5f + .46f * (i % 3), -.03f, .7f - .35f * (i % 2));
                art.Branch(8, Joint(p, .90f), Joint(elbow, .56f), Joint(tip, .09f));
                Vector3 fork = heading * new Vector3(3.55f, .015f, -1.02f);
                art.Branch(6, Joint(Vector3.Lerp(elbow, tip, .16f), .34f), Joint(fork, .045f));
            }
            return art.Finish("Rădăcini noduroase");
        }

        private static Mesh CreateCrown()
        {
            var art = new ForestColossusArt();
            art.Branch(18, new(0, -.2f, 0, 2.37f), new(.14f, 2.1f, .08f, 1.7f),
                new(-.26f, 4.65f, .10f, 1.45f), new(.20f, 6.32f, 0, 1.20f));
            // A cleft exposes the sky between the leaf-bearing arm and the splintered, bare arm.
            art.Branch(12, new(-.40f, 4.1f, .22f, 1.12f), new(-1.35f, 6.45f, .40f, .91f),
                new(-3.13f, 7.72f, .35f, .65f), new(-3.78f, 9.18f, .89f, .40f));
            art.Branch(8, new(-3.01f, 7.62f, .39f, .42f), new(-4.54f, 8.03f, -.04f, .24f),
                new(-5.08f, 8.85f, .12f, .035f));
            art.Branch(8, new(-1.63f, 6.9f, .51f, .49f), new(-1.90f, 8.0f, 1f, .33f),
                new(-1.65f, 9.19f, 1.38f, .075f));
            art.Branch(12, new(.34f, 5.29f, .16f, 1.06f), new(1.50f, 6.74f, .79f, .85f),
                new(2.20f, 8.84f, 1.54f, .55f), new(3.92f, 9.74f, 1.79f, .28f));
            art.Branch(9, new(1.95f, 8.37f, 1.42f, .49f), new(1.55f, 9.69f, 2.66f, .34f),
                new(2.03f, 10.77f, 3.13f, .14f));
            art.Branch(8, new(1.44f, 6.76f, .79f, .49f), new(2.87f, 7.15f, -.10f, .28f),
                new(3.38f, 7.91f, -.34f, .10f));

            art.LeafyBough(new(3.89f, 9.69f, 1.80f), 1.85f, 31);
            art.LeafyBough(new(2.03f, 10.74f, 3.10f), 1.64f, -17);
            art.LeafyBough(new(3.41f, 7.93f, -.35f), 1.16f, -44);
            art.LeafyBough(new(-3.75f, 9.15f, .93f), .86f, 16);

            // The broad scar crosses the top lip, where it stays visible looking down from the game's camera.
            Vector4[] scar =
            {
                new(-.40f, .38f, -2.37f, .025f), new(-.17f, 1.6f, -1.93f, .22f),
                new(.41f, 3.02f, -1.70f, .35f), new(-.18f, 4.0f, -1.64f, .22f),
                new(.32f, 5.05f, -1.49f, .36f), new(.17f, 6.14f, -1.29f, .29f),
                new(.30f, 6.58f, -.86f, .44f), new(.16f, 6.59f, .26f, .18f),
                new(.49f, 6.59f, .81f, .02f)
            };
            art.Fracture(scar);
            art.Fracture(new Vector4(.33f, 3.15f, -1.69f, .14f), new(.83f, 3.62f, -1.46f, .12f),
                new(.91f, 4.21f, -1.33f, .025f));
            return art.Finish("Colos despicat de rășină");
        }

        private static Mesh CreateStump()
        {
            var art = new ForestColossusArt();
            art.Branch(18, new(0, -.22f, 0, 2.37f), new(.08f, .79f, .05f, 1.96f), new(.12f, 1.05f, .10f, 1.75f));
            // These torn fibres sit around the perimeter of the cut.
            art.Branch(6, new(-.86f, .77f, .97f, .38f), new(-.96f, 1.74f, 1.09f, .065f));
            art.Branch(6, new(.61f, .92f, 1.18f, .32f), new(.74f, 1.53f, 1.36f, .05f));
            return art.Finish("Ciot cu inele de creștere");
        }

        private static Vector4 Joint(Vector3 p, float radius) => new(p.x, p.y, p.z, radius);

        private void Branch(int sides, params Vector4[] joints)
        {
            Vector3[] previous = null;
            for (int j = 0; j < joints.Length; j++)
            {
                Vector3 center = joints[j];
                Vector3 tangent = (Vector3)joints[Math.Min(j + 1, joints.Length - 1)] - (Vector3)joints[Math.Max(j - 1, 0)];
                Vector3 right = Vector3.Cross(tangent.normalized, Vector3.forward);
                if (right.sqrMagnitude < .01f) right = Vector3.Cross(tangent.normalized, Vector3.up);
                right.Normalize();
                Vector3 back = Vector3.Cross(right, tangent.normalized);
                var ring = new Vector3[sides];
                for (int i = 0; i < sides; i++)
                {
                    float angle = 2f * Mathf.PI * i / sides;
                    float flute = 1f + .07f * Mathf.Cos(i * 2.8f) + .038f * Mathf.Sin(i * 1.32f + j);
                    Vector3 radial = right * Mathf.Cos(angle) + back * Mathf.Sin(angle);
                    ring[i] = center + radial * (joints[j].w * flute);
                    if (j == joints.Length - 1)
                        ring[i] += tangent.normalized * (.09f * joints[j].w * Mathf.Sin(i * 2.3f));
                }
                if (previous != null)
                {
                    for (int i = 0; i < sides; i++)
                    {
                        int next = (i + 1) % sides;
                        var bark = i % 5 == 3 ? Surface.Shadow : i % 3 == 0 ? Surface.Ridge : Surface.Bark;
                        Quad(previous[i], ring[i], ring[next], previous[next], bark);
                    }
                }
                if (j == joints.Length - 1)
                {
                    // Irregular growth rings on the broken ends keep the bolt and the stump legible from above.
                    for (int i = 0; i < sides; i++)
                    {
                        int next = (i + 1) % sides;
                        Vector3 inner = Vector3.Lerp(center, ring[i], .74f);
                        Vector3 innerNext = Vector3.Lerp(center, ring[next], .74f);
                        Vector3 core = Vector3.Lerp(center, ring[i], .58f);
                        Vector3 coreNext = Vector3.Lerp(center, ring[next], .58f);
                        Quad(ring[i], inner, innerNext, ring[next], Surface.Sapwood);
                        Quad(inner, core, coreNext, innerNext, Surface.Ridge);
                        Triangle(core, center, coreNext, Surface.Sapwood);
                    }
                }
                previous = ring;
            }
        }

        private void LeafyBough(Vector3 center, float size, float yaw)
        {
            // A handful of folded sprays leave the silhouette of the old fork and its scar exposed.
            for (int i = 0; i < 7; i++)
            {
                var heading = Quaternion.Euler(0, yaw + i * 51, 0);
                float length = size * (.84f + .18f * Mathf.Cos(i * 3f));
                Vector3 radial = heading * Vector3.forward * length;
                Vector3 side = heading * Vector3.right * (length * .40f);
                Vector3 stem = center - radial * .23f;
                Vector3 mid = center + radial * .40f + Vector3.up * (.30f * length);
                Vector3 tip = center + radial;
                Vector3 left = mid - side - Vector3.up * (.17f * length);
                Vector3 right = mid + side - Vector3.up * (.17f * length);
                Triangle(stem, left, mid, Surface.Moss);
                Triangle(mid, left, tip, Surface.Moss);
                Triangle(stem, mid, right, Surface.Leaves);
                Triangle(mid, tip, right, Surface.Leaves);
            }
        }

        private void Fracture(params Vector4[] points)
        {
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 a = points[i - 1], b = points[i];
                Vector3 edgeA = Vector3.right * points[i - 1].w, edgeB = Vector3.right * points[i].w;
                Vector3 bevel = new(0, .027f, -.048f);
                Quad(a - edgeA, b - edgeB, b + bevel, a + bevel, Surface.Amber);
                Quad(a + bevel, b + bevel, b + edgeB, a + edgeA, Surface.Gold);
            }
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Surface surface)
        {
            Triangle(a, b, c, surface);
            Triangle(a, c, d, surface);
        }

        private void Triangle(Vector3 a, Vector3 b, Vector3 c, Surface surface)
        {
            var triangles = _triangles[(int)surface];
            int first = _vertices.Count;
            _vertices.Add(a);
            _vertices.Add(b);
            _vertices.Add(c);
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
        }

        private Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_vertices);
            mesh.subMeshCount = _triangles.Length;
            for (int i = 0; i < _triangles.Length; i++)
                mesh.SetTriangles(_triangles[i], i);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
