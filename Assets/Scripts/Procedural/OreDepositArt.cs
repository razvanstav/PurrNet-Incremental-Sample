using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProgressiveSample
{
    // The mineable owns its collider, drops and damage feedback. These children only supply its surface.
    internal sealed partial class OreDepositArt
    {
        private const int Limestone = 0, Copper = 4, Patina = 8, Granite = 12, Quartz = 16, Gold = 20;
        private const int Slate = 24, Ice = 28, Violet = 32, Obsidian = 36, Ember = 40, Alloy = 44, Plasma = 48;
        private static readonly int[] Colors =
        {
            0x514342, 0x62554E, 0x756B61, 0x8E8171, // weathered limestone
            0x843920, 0xB94C27, 0xE97535, 0xF9AA60, // native copper
            0x294E48, 0x396F64, 0x518C78, 0x76A894, // verdigris
            0x373E54, 0x464B60, 0x60627A, 0x797581, // host granite
            0x968991, 0xBAACAE, 0xDDD6CE, 0xFFF4DC, // milk quartz
            0xA56418, 0xD29126, 0xF5C13D, 0xFFE880, // electrum
            0x243751, 0x344765, 0x485A78, 0x64738F, // blue slate
            0x6962AC, 0x927FDB, 0xC6AFF6, 0xE6EBFF, // cleaved crystal highlights
            0x362657, 0x613786, 0x9750AD, 0xBC82CF, // amethyst
            0x292639, 0x3D3745, 0x55464B, 0x755752, // iron crust
            0xA63830, 0xDA462A, 0xFF7935, 0xFFD379, // cooling fracture
            0x252A3D, 0x44435F, 0x65627A, 0x9892A2, // planetary anchor
            0x066682, 0x159FB2, 0x3DDFDB, 0xA7FFF3, // confined core plasma
            0x9C663E, 0xB88654, 0xD4A56E, 0xF5CD92, // fresh heartwood
            0x3B302A, 0x564436, 0x71573E, 0x83684D  // dry bark
        };
        private static readonly Mesh[,] Shapes = new Mesh[5, 8];
        private static Mesh _orbit;
        private static Material _surface;
        private static Texture2D _albedo, _metallic, _emission;

        private readonly System.Random _random;
        private readonly List<Vector3> _vertices = new();
        private readonly List<Vector2> _uv = new();
        private readonly List<int> _indices = new();

        private OreDepositArt(int seed) => _random = new System.Random(seed);
        private float Range(float low, float high) => Mathf.Lerp(low, high, (float)_random.NextDouble());
        private int Tone(int color, int levels = 3) => color + _random.Next(levels);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAssets()
        {
            foreach (Mesh mesh in Shapes) if (mesh) Object.Destroy(mesh);
            Array.Clear(Shapes, 0, Shapes.Length);
            if (_orbit) Object.Destroy(_orbit);
            if (_surface) Object.Destroy(_surface);
            if (_albedo) Object.Destroy(_albedo);
            if (_metallic) Object.Destroy(_metallic);
            if (_emission) Object.Destroy(_emission);
            ResetCargo();
            ResetSurveyPosts();
        }

        internal static void Attach(Transform node, ResourceType type, int layer, bool rich)
        {
            if (!_surface) MakeSurface();
            int kind = (int)type - (int)ResourceType.Copper;
            Vector3 p = node.position;
            uint hash = unchecked((uint)(Mathf.FloorToInt(p.x) * 73856093 ^ Mathf.FloorToInt(p.z) * 19349663));
            int variant = (int)((hash ^ (hash >> 11)) & 3);
            int meshIndex = rich ? variant + 4 : variant;
            if (!Shapes[kind, meshIndex])
            {
                var art = new OreDepositArt(1489 + 571 * kind + 199 * variant);
                switch (type)
                {
                    case ResourceType.Copper: art.CopperDeposit(variant); break;
                    case ResourceType.Gold: art.GoldDeposit(variant); break;
                    case ResourceType.Crystal: art.CrystalDeposit(variant); break;
                    case ResourceType.Meteorite: art.MeteoriteDeposit(variant); break;
                    case ResourceType.CoreMatter: art.CoreDeposit(variant); break;
                }
                art.AddExposedMineral(type, variant);
                if (rich) art.AddSurveyMarks(type);
                Shapes[kind, meshIndex] = art.Bake($"Zăcământ {type} {variant + 1}",
                    keepReadable: type == ResourceType.Copper || type == ResourceType.Crystal);
            }
            Render(node, Shapes[kind, meshIndex], layer);
            if (type != ResourceType.CoreMatter) return;
            if (!_orbit)
            {
                var art = new OreDepositArt(303);
                art.Orbit();
                _orbit = art.Bake("Arc de confinare");
            }
            var orbit = Render(node, _orbit, layer);
            orbit.localPosition = Vector3.up * 1.35f;
            orbit.localRotation = Quaternion.Euler(32f, 0f, 14f);
            orbit.gameObject.AddComponent<QuantumNodeSpinner>().Initialize(orbit);
        }

        private static Transform Render(Transform parent, Mesh mesh, int layer)
        {
            var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.layer = layer;
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterial = _surface;
            return part.transform;
        }

        private static void MakeSurface()
        {
            var baseColor = new Color32[64];
            var metal = new Color32[64];
            var glow = new Color32[64];
            for (int i = 0; i < Colors.Length; i++)
            {
                int rgb = Colors[i];
                baseColor[i] = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                int family = i - i % 4;
                bool nativeMetal = family == Copper || family == Gold || family == Alloy;
                bool luminous = family == Ice || family == Ember || family == Plasma;
                byte metallic = (byte)(nativeMetal ? 104 : 7);
                byte smooth = (byte)(nativeMetal ? 159 : luminous ? 136 : 52);
                metal[i] = new Color32(metallic, 0, 0, smooth);
                // A faint neutral floor lets BaseMineable's normal emission flash reach the dark matrix as well.
                glow[i] = luminous ? baseColor[i] : new Color32(68, 68, 68, 255);
            }
            _albedo = EngravedSurface(baseColor);
            _metallic = Swatches("Minerale · luciu", metal, true);
            _emission = Swatches("Minerale · lumină", glow, false);
            _surface = MaterialPalette.CreateDynamic(Color.white, 1f, 0f, new Color(.22f, .22f, .22f));
            _surface.name = "Minerale · suprafață fațetată";
            MaterialPalette.SetTexture(_surface, _albedo);
            if (_surface.HasProperty("_MetallicGlossMap"))
            {
                _surface.SetTexture("_MetallicGlossMap", _metallic);
                _surface.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (_surface.HasProperty("_EmissionMap")) _surface.SetTexture("_EmissionMap", _emission);
        }

        private static Texture2D Swatches(string name, Color32[] pixels, bool linear)
        {
            var strip = new Texture2D(8, 8, TextureFormat.RGBA32, false, linear)
                { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            strip.SetPixels32(pixels);
            strip.Apply(false, true);
            return strip;
        }

        private static Texture2D EngravedSurface(Color32[] baseColor)
        {
            const int tileSize = 64, width = 8 * tileSize;
            var pixels = new Color32[width * width];
            for (int swatch = 0; swatch < Colors.Length; swatch++)
            {
                int family = swatch - swatch%4;
                int left = (swatch%8)*tileSize, bottom = (swatch/8)*tileSize;
                float phase = swatch * 1.71f;
                Color pigment = baseColor[swatch];
                for (int y = 0; y < tileSize; y++)
                for (int x = 0; x < tileSize; x++)
                {
                    float u = x/(float)tileSize, v = y/(float)tileSize;
                    float inclusion = Mathf.PerlinNoise(u*4f+phase, v*3f+33f);
                    float grain = Mathf.PerlinNoise(u*23f+23f, v*21f+phase);
                    float cleavage = Mathf.Repeat(u*1.93f-v*.87f + phase + inclusion*.37f, 1);
                    float shade = .85f + inclusion*.25f + grain*.14f;
                    Color color = pigment;
                    if (family == Copper && inclusion < .36f)
                        color = Color.Lerp(color, baseColor[Patina+2], Mathf.Clamp01((.36f-inclusion)*6f));
                    if (family == Obsidian && inclusion < .42f)
                        shade *= .74f + .26f*Mathf.Clamp01((inclusion-.22f)*5f);
                    // Interrupt each narrow bright fracture with patches of unbroken stone.
                    if (inclusion > .36f && cleavage < .021f) shade *= 1.26f;
                    else if (cleavage < .045f && inclusion > .38f) shade *= .78f;
                    color *= shade;
                    color.a = 1;
                    pixels[(bottom+y)*width + left+x] = color;
                }
            }
            var atlas = new Texture2D(width, width, TextureFormat.RGBA32, true, false)
                { name = "Minerale · clivaj și incluziuni", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            atlas.SetPixels32(pixels);
            atlas.Apply(true, true);
            return atlas;
        }

        private void Face(Vector3 a, Vector3 b, Vector3 c, int swatch)
        {
            int index = _vertices.Count;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
            Vector2 tile = new(swatch%8, swatch/8);
            // Inset each face into its own pigment cell; adjacent triangles vary the fracture direction.
            Vector2 p = (tile + new Vector2(.12f,.14f)) / 8;
            Vector2 q = (tile + new Vector2(.87f,.21f)) / 8;
            Vector2 r = (tile + new Vector2(.44f,.87f)) / 8;
            if ((index / 3) % 2 == 0) { _uv.Add(p); _uv.Add(q); _uv.Add(r); }
            else { _uv.Add(q); _uv.Add(r); _uv.Add(p); }
            _indices.Add(index); _indices.Add(index + 1); _indices.Add(index + 2);
        }

        private Mesh Bake(string name, bool keepReadable = false)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_indices, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(!keepReadable);
            return mesh;
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int color)
        {
            Face(a, b, c, color);
            Face(a, c, d, color);
        }

        // Three interrupted survey marks identify a rich deposit without hiding the stone silhouette.
        private void AddSurveyMarks(ResourceType type)
        {
            int pigment = type switch
            {
                ResourceType.Copper => Copper + 3,
                ResourceType.Gold => Gold + 3,
                ResourceType.Crystal => Ice + 2,
                ResourceType.Meteorite => Ember + 2,
                _ => Plasma + 2
            };
            const float radius = 1.12f;
            for (int sector = 0; sector < 3; sector++)
            {
                Vector3 RootAt(float degrees) => new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad), 0,
                    Mathf.Sin(degrees * Mathf.Deg2Rad));
                for (int step = 0; step < 4; step++)
                {
                    float angle = sector * 120 + step * 12;
                    Vector3 a = RootAt(angle), b = RootAt(angle + 12);
                    Vector3 height = Vector3.up * .065f;
                    Quad(height + a * (radius - .055f), height + b * (radius - .055f),
                        height + b * radius, height + a * radius, pigment);
                }
            }
        }

        // Build a cut boulder with a mineral seam running continuously across its exposed roof.
        // Profile points are ordered clockwise seen from above (+Z, then +X).
        private void Rock(Vector3 basePoint, Vector3 size, float yaw, int host, int seam = -1,
            float width = .18f, int sides = 8, float lean = 0f)
        {
            var bottom = new Vector3[sides];
            var middle = new Vector3[sides];
            var shoulder = new Vector3[sides];
            var roof = new Vector3[sides];
            var rotation = Quaternion.Euler(0, yaw, 0);
            float tilt = Range(-.22f, .24f);
            float phase = Range(-.20f, .20f);
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides + phase + Range(-.07f, .07f);
                float x = Mathf.Sin(a) * Range(.90f, 1.06f), z = Mathf.Cos(a) * Range(.90f, 1.06f);
                float crest = .73f + x * tilt + Range(-.08f, .10f);
                Vector3 Point(float radius, float height) => basePoint + rotation *
                    new Vector3(x * size.x * radius + lean * height, height * size.y, z * size.z * radius);
                bottom[i] = Point(.76f, -.04f);
                middle[i] = Point(1f, .25f + Range(-.05f, .05f));
                shoulder[i] = Point(.90f, crest - .20f);
                roof[i] = Point(Range(.68f, .77f), crest);
            }
            Vector3 top = basePoint + rotation * new Vector3(size.x * .09f + lean, size.y, -.06f * size.z);
            Vector3 grain = rotation * new Vector3(1f / size.x, .38f / size.y, -.32f / size.z);
            float Distance(Vector3 v) => Vector3.Dot(v - top, grain) + phase;
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                // Large lithological planes hold their hue. Geometric normals provide the shadows.
                int shade = i % 4 == 2 ? 1 : 0;
                Quad(bottom[i], bottom[j], middle[j], middle[i], host + shade);
                Quad(middle[i], middle[j], shoulder[j], shoulder[i], host + 1 + shade);
                int light = host + 2 + shade;
                if (seam < 0)
                {
                    Quad(shoulder[i], shoulder[j], roof[j], roof[i], light);
                    Face(roof[i], roof[j], top, light);
                }
                else
                {
                    VeinFace(shoulder[i], shoulder[j], roof[j]);
                    VeinFace(shoulder[i], roof[j], roof[i]);
                    VeinFace(roof[i], roof[j], top);
                    void VeinFace(Vector3 a, Vector3 b, Vector3 c)
                    {
                        var face = new List<Vector3> { a, b, c };
                        Fill(Clip(face, Distance, -width, false), light);
                        Fill(Clip(Clip(face, Distance, -width, true), Distance, width, false), seam + 2 + shade);
                        Fill(Clip(face, Distance, width, true), light);
                    }
                }
            }
        }

        private static List<Vector3> Clip(List<Vector3> polygon, Func<Vector3, float> distance, float edge, bool above)
        {
            var result = new List<Vector3>(5);
            if (polygon.Count == 0) return result;
            Vector3 last = polygon[^1];
            float from = distance(last);
            foreach (Vector3 point in polygon)
            {
                float to = distance(point);
                if ((from > edge) != (to > edge))
                    result.Add(Vector3.LerpUnclamped(last, point, (edge - from) / (to - from)));
                if ((to > edge) == above) result.Add(point);
                last = point;
                from = to;
            }
            return result;
        }

        private void Fill(List<Vector3> polygon, int color)
        {
            for (int i = 1; i < polygon.Count - 1; i++) Face(polygon[0], polygon[i], polygon[i + 1], color);
        }

        // An asymmetric terminated crystal. The crown and shoulder have wider planes than the base.
        private void Prism(Vector3 foot, Vector3 direction, float radius, int root, int body, int crown, int sides = 6)
        {
            var rot = Quaternion.FromToRotation(Vector3.up, direction.normalized) * Quaternion.Euler(0, Range(0, 72f), 0);
            var bottom = new Vector3[sides];
            var shoulder = new Vector3[sides];
            var head = new Vector3[sides];
            float length = direction.magnitude;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vector3 edge = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * radius;
                bottom[i] = foot + rot * (edge * .66f);
                shoulder[i] = foot + rot * (edge + Vector3.up * length * (.26f + .06f * Mathf.Cos(a)));
                head[i] = foot + rot * (edge * .81f + Vector3.up * length * (.74f + .07f * Mathf.Sin(a)));
            }
            Vector3 tip = foot + direction + rot * new Vector3(radius * .24f, 0, -radius * .19f);
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Face(bottom[j], bottom[i], foot, root);
                Quad(bottom[i], bottom[j], shoulder[j], shoulder[i], Tone(root));
                Quad(shoulder[i], shoulder[j], head[j], head[i], body + i % 4);
                Face(head[i], head[j], tip, Tone(crown + 1));
            }
        }

        private void CopperDeposit(int variant)
        {
            switch (variant)
            {
                case 0: // A long diagonal exposure fading into the ground.
                    Rock(new(-.14f,0,-.08f), new(.48f,.80f,.91f), -36, Limestone, Copper, .32f, 6, .20f);
                    Rock(new(.29f,0,-.10f), new(.34f,.32f,.52f), -36, Patina, Copper, .15f, 5);
                    break;
                case 1: // Parallel, broken faces of the same lode with air between the ridges.
                    Rock(new(-.32f,0,.03f), new(.34f,1.30f,.70f), 6, Limestone, Copper, .49f, 5, -.11f);
                    Rock(new(.36f,0,-.03f), new(.32f,.96f,.63f), -5, Limestone, Copper, .35f, 6, .09f);
                    Rock(new(.05f,0,.45f), new(.21f,.33f,.21f), 15, Patina, Copper, .18f, 5);
                    break;
                case 2: // Tall folded specimen: three ends of one thick copper ribbon.
                    Rock(new(-.13f,0,.1f), new(.59f,1.54f,.56f), 27, Limestone, Copper, .55f, 6, .18f);
                    Rock(new(.33f,0,-.21f), new(.31f,.90f,.37f), -16, Copper, Limestone, .16f, 5);
                    Rock(new(-.38f,0,-.31f), new(.31f,.45f,.34f), 18, Limestone, Patina, .22f, 6);
                    break;
                default: // Weathered plates and green oxide seams rather than a single high crown.
                    Rock(new(-.33f,0,-.16f), new(.51f,.54f,.49f), 28, Limestone, Copper, .34f, 6);
                    Rock(new(.26f,0,.22f), new(.53f,.76f,.42f), -38, Patina, Copper, .28f, 7);
                    Rock(new(.42f,0,-.36f), new(.34f,.34f,.35f), -13, Limestone, Copper, .32f, 6);
                    break;
            }
        }

        private void GoldDeposit(int variant)
        {
            if (variant == 1) // A split, shelved quartz ledge.
            {
                Rock(new(-.28f,0,.03f), new(.49f,.85f,.67f), -12, Granite, Gold, .40f, 6);
                Rock(new(.26f,0,.18f), new(.51f,.67f,.54f), -16, Quartz, Gold, .29f, 6);
                Rock(new(.33f,0,-.38f), new(.33f,.46f,.28f), 15, Gold, -1, 0, 5);
                return;
            }
            if (variant == 2) // One opaque, tall quartz blade over a gold pocket.
            {
                Rock(Vector3.zero, new(.75f,.51f,.73f), 22, Granite, Gold, .40f);
                Prism(new(-.16f,.16f,.05f), new(.29f,1.37f,.13f), .35f, Gold, Quartz, Quartz, 4);
                Rock(new(.29f,.22f,-.21f), new(.40f,.48f,.46f), -28, Gold, -1, 0, 5);
                return;
            }
            if (variant == 3) // Low alluvial pocket of heavy angular nuggets, no quartz spire.
            {
                Rock(new(-.26f,0,.12f), new(.58f,.57f,.58f), 39, Granite, Gold, .24f, 7);
                Rock(new(.24f,0,-.18f), new(.55f,.49f,.53f), -17, Quartz, Gold, .24f, 6);
                Rock(new(-.18f,.18f,-.14f), new(.32f,.48f,.30f), 48, Gold, -1, 0, 5);
                Rock(new(.34f,.12f,.29f), new(.32f,.35f,.31f), -19, Gold, -1, 0, 5);
                return;
            }
            Rock(Vector3.zero, new Vector3(.89f, .63f, .75f), 15, Granite, Gold, .26f);
            Rock(new Vector3(.38f, .17f, -.22f), new Vector3(.53f, .58f, .41f), -19, Quartz, Gold, .32f);
            Prism(new Vector3(-.24f, .19f, .03f), new Vector3(-.26f, Range(1.06f, 1.30f), .12f), .36f, Granite, Quartz, Quartz, 5);
            Prism(new Vector3(.12f, .24f, .16f), new Vector3(.17f, Range(.76f, .95f), .27f), .21f, Granite, Quartz, Quartz);
            Rock(new Vector3(-.10f, .40f, -.19f), new Vector3(.39f, .47f, .31f), -23, Gold, -1, 0, 5);
            Rock(new Vector3(-.51f, .12f, -.24f), new Vector3(.32f, .39f, .28f), 15, Gold, -1, 0, 5);
            Rock(new Vector3(.02f, .27f, -.51f), new Vector3(.20f, .21f, .21f), 60, Gold, -1, 0, 5);
        }

        private void CrystalDeposit(int variant)
        {
            Rock(Vector3.zero, new Vector3(.79f, .47f, .69f), 47, Slate, Violet, .21f);
            if (variant == 1) // A pair of tall peeling lances.
            {
                Prism(new(-.20f,.10f,.05f), new(-.31f,1.78f,-.12f), .28f, Violet, Ice, Ice, 5);
                Prism(new(.19f,.13f,.01f), new(.40f,1.40f,.19f), .30f, Violet, Ice, Ice, 5);
                return;
            }
            if (variant == 2) // Heavy solitary prism and a single broken side growth.
            {
                Prism(new(-.08f,.12f,.01f), new(.16f,1.81f,-.05f), .49f, Violet, Ice, Ice);
                Prism(new(-.27f,.10f,-.18f), new(-.35f,.54f,.02f), .21f, Slate, Violet, Ice);
                return;
            }
            if (variant == 3) // Broad radial rosette built out of short, outward blades.
            {
                for (int i = 0; i < 7; i++)
                {
                    Vector3 ray = Quaternion.Euler(0, i*360f/7f, 0) * Vector3.forward;
                    Prism(ray*.18f+Vector3.up*.11f, ray*.46f+Vector3.up*(i%2 == 0 ? .98f : .65f),
                        i%2 == 0 ? .23f : .16f, Violet, i%3 == 0 ? Violet : Ice, Ice, 5);
                }
                return;
            }
            Prism(new Vector3(-.03f, .12f, .02f), new Vector3(-.18f, Range(1.68f, 2.0f), .15f), .34f, Violet, Ice, Ice);
            Prism(new Vector3(.20f, .13f, -.08f), new Vector3(.51f, Range(.84f, 1.17f), -.29f), .24f, Slate, Ice, Ice);
            Prism(new Vector3(-.28f, .11f, -.11f), new Vector3(-.41f, .73f, -.32f), .22f, Violet, Ice, Ice);
            Prism(new Vector3(.14f, .16f, .28f), new Vector3(.25f, .75f, .29f), .20f, Slate, Violet, Ice);
            Prism(new Vector3(-.41f, .11f, .17f), new Vector3(-.31f, .50f, .22f), .15f, Slate, Ice, Ice);
        }

        private void MeteoriteDeposit(int variant)
        {
            if (variant == 1) // One impaled iron mass leans back against its impact direction.
            {
                Rock(new(0,0,.08f),new(.74f,.60f,.76f), 33, Obsidian, Ember, .26f);
                Rock(new(-.13f,.05f,-.03f), new(.51f,1.65f,.50f), -15, Obsidian, Ember, .20f, 6, .27f);
                return;
            }
            if (variant == 2) // Broken rim with an exposed, low orange interior.
            {
                Rock(Vector3.zero, new(.71f,.49f,.70f), 47, Ember);
                for (int i = 0; i < 5; i++)
                {
                    Vector3 ray = Quaternion.Euler(0, i*72f, 0)*Vector3.forward;
                    Rock(ray*.54f, new(.42f,.80f+.19f*(i%2),.27f), i*72f, Obsidian, -1, 0, 5);
                }
                return;
            }
            if (variant == 3) // An oblong stone trailed by two sheared hot flakes.
            {
                Rock(new(.04f,0,.12f), new(.50f,1.21f,.75f), -35, Obsidian, Ember, .23f, 7,.24f);
                Rock(new(-.43f,0,-.29f), new(.29f,.60f,.41f), -42, Obsidian, Ember, .29f, 5);
                Rock(new(.16f,0,-.57f), new(.30f,.39f,.30f), -35, Ember, Obsidian, .45f, 6);
                return;
            }
            Rock(new Vector3(.08f, 0, -.05f), new Vector3(.90f, .54f, .82f), 18, Obsidian, Ember, .33f);
            Rock(new Vector3(-.09f, .17f, -.08f), new Vector3(.62f, .93f, .64f), -37, Ember);
            Rock(new Vector3(-.37f, .22f, -.17f), new Vector3(.49f, Range(1.19f, 1.42f), .56f), 19, Obsidian, Ember, .12f, 7);
            Rock(new Vector3(.20f, .12f, .25f), new Vector3(.49f, 1.03f, .55f), -24, Obsidian, Ember, .11f, 7);
            Rock(new Vector3(.45f, .04f, -.38f), new Vector3(.45f, .78f, .42f), 42, Obsidian, Ember, .17f, 6);
            Rock(new Vector3(-.39f, .01f, .55f), new Vector3(.38f, .41f, .32f), 37, Obsidian, -1, 0, 6);
        }

        private void CoreDeposit(int variant)
        {
            Rock(Vector3.zero, new Vector3(.81f, .46f, .76f), 45, Alloy, Plasma, .19f, variant == 1 ? 4 : 6);
            int poles = variant == 1 ? 2 : variant == 2 ? 4 : 3;
            for (int i = 0; i < poles; i++)
            {
                float a = i * 2f * Mathf.PI / poles + .25f;
                Vector3 ray = new(Mathf.Sin(a), 0, Mathf.Cos(a));
                float height = variant == 1 ? 1.22f : variant == 3 ? .49f + .23f*i : .76f;
                Prism(ray * .52f + Vector3.up * .13f, ray * .16f + Vector3.up * height, .20f, Alloy, Alloy, Gold, 4);
            }
            if (variant == 2)
            {
                Diamond(new(-.24f,1.49f,.03f), .28f, .56f);
                Diamond(new(.28f,1.33f,-.07f), .24f, .45f);
            }
            else if (variant == 3)
            {
                Diamond(new(.09f,1.17f,-.08f), .45f, .44f);
                Diamond(new(-.25f,1.89f,.17f), .15f, .22f);
            }
            else Diamond(Vector3.up * 1.42f, variant == 1 ? .28f : .46f, variant == 1 ? .94f : .76f);
        }

        private void Diamond(Vector3 middle, float radius, float height)
        {
            // A narrow bright horizon separates the two smoky faces of the suspended core.
            float phase = Range(-.3f, .3f);
            Vector3 Edge(int index)
            {
                float a = index * Mathf.PI * .5f + phase;
                return middle + new Vector3(Mathf.Sin(a) * radius, .05f * Mathf.Cos(a), Mathf.Cos(a) * radius);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = Edge(i), b = Edge(i + 1), belt = Vector3.up * .10f;
                Face(b, a, middle + new Vector3(-.05f, -height, .02f), Violet + i % 3);
                Quad(a, b, b + belt, a + belt, Plasma + 3);
                Face(a + belt, b + belt, middle + new Vector3(.06f, height, -.03f), Plasma + i % 3);
            }
        }

        private void Orbit()
        {
            // Two opposing cut arcs leave the undulating core and the luminous contacts exposed.
            for (int arc = 0; arc < 2; arc++)
            {
                for (int segment = 0; segment < 8; segment++)
                {
                    int color = segment == 0 || segment == 7 ? Gold + 3 : Alloy + 2;
                    Vector3 OnArc(int index, float radius, float y)
                    {
                        float a = arc * Mathf.PI + (.17f + index * .34f);
                        return new Vector3(Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius);
                    }
                    int a = segment, b = segment + 1;
                    Quad(OnArc(a,.81f,.05f), OnArc(b,.81f,.05f), OnArc(b,.73f,.05f), OnArc(a,.73f,.05f), color);
                    Quad(OnArc(a,.81f,-.05f), OnArc(b,.81f,-.05f), OnArc(b,.81f,.05f), OnArc(a,.81f,.05f), color);
                    Quad(OnArc(a,.73f,.05f), OnArc(b,.73f,.05f), OnArc(b,.73f,-.05f), OnArc(a,.73f,-.05f), color);
                    Quad(OnArc(a,.73f,-.05f), OnArc(b,.73f,-.05f), OnArc(b,.81f,-.05f), OnArc(a,.81f,-.05f), color);
                    if (segment == 0)
                        Quad(OnArc(a,.73f,-.05f), OnArc(a,.81f,-.05f), OnArc(a,.81f,.05f), OnArc(a,.73f,.05f), Plasma + 3);
                    if (segment == 7)
                        Quad(OnArc(b,.81f,-.05f), OnArc(b,.73f,-.05f), OnArc(b,.73f,.05f), OnArc(b,.81f,.05f), Plasma + 3);
                }
            }
        }
    }
}
