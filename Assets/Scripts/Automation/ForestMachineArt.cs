using System.Collections.Generic;
using UnityEngine;

namespace ProgressiveSample
{
    // Visuals are sized in metres around the existing gameplay anchors.
    internal static class ForestMachineArt
    {
        private static Mesh _prism, _rim, _funnel, _timber, _statusPlate;
        private static Material _bark;
        private static Mesh Prism => _prism ? _prism : _prism = ProceduralMeshKit.BuildTaperedPrism(8, 1, 1, 1);
        private static Mesh Rim => _rim ? _rim : _rim = ProceduralMeshKit.BuildHollowHopper(8, 1, 1, 1, .14f);
        private static Mesh Funnel => _funnel ? _funnel : _funnel = ProceduralMeshKit.BuildHollowHopper(8, .99f, 1.53f, .66f, .10f);
        private static Material Graphite => MaterialPalette.Get(new Color(.115f, .145f, .17f), .38f, .24f);
        private static Material Slate => MaterialPalette.Get(new Color(.29f, .34f, .37f), .43f, .24f);
        private static Material Edge => MaterialPalette.Get(new Color(.51f, .57f, .59f), .53f, .38f);

        internal static Transform Part(string name, Transform parent, Mesh mesh, Material material,
            Vector3 position, Vector3 scale, Quaternion rotation)
        {
            var part = new GameObject(name).transform;
            part.SetParent(parent, false);
            part.localPosition = position;
            part.localRotation = rotation;
            part.localScale = scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        private static Transform Shell(string name, Transform parent, Material material, Vector3 pos, Vector3 scale)
            => Part(name, parent, Prism, material, pos, scale, Quaternion.identity);

        internal static void BuildStatusPlate(Transform label)
        {
            if (!_statusPlate)
            {
                const float halfWidth = 1.71f, halfHeight = 1.02f, corner = .18f;
                Vector2[] outline =
                {
                    new(-halfWidth, -halfHeight + corner), new(-halfWidth, halfHeight - corner),
                    new(-halfWidth + corner, halfHeight), new(halfWidth - corner, halfHeight),
                    new(halfWidth, halfHeight - corner), new(halfWidth, -halfHeight + corner),
                    new(halfWidth - corner, -halfHeight), new(-halfWidth + corner, -halfHeight)
                };
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                for (int i = 0; i < outline.Length; i++)
                {
                    Vector3 a = outline[i], b = outline[(i + 1) % outline.Length];
                    Vector3 outerA = a * 1.04f + Vector3.forward * .095f;
                    Vector3 outerB = b * 1.04f + Vector3.forward * .095f;
                    int start = vertices.Count;
                    vertices.AddRange(new[] { Vector3.zero, a, b, a, outerA, outerB, b });
                    triangles.AddRange(new[] { start, start + 1, start + 2, start + 3, start + 4, start + 5, start + 3, start + 5, start + 6 });
                }
                _statusPlate = new Mesh { name = "Plăcuță teșită" };
                _statusPlate.SetVertices(vertices);
                _statusPlate.SetTriangles(triangles, 0);
                _statusPlate.RecalculateNormals();
            }
            Part("Panou de comandă", label, _statusPlate, Graphite, Vector3.forward * .09f, Vector3.one, Quaternion.identity);
        }

        internal static Transform BuildShredder(Transform root, List<Transform> leftBlades, List<Transform> rightBlades,
            Material fillMaterial, Material ventMaterial, out Transform fill)
        {
            var yellow = MaterialPalette.Get(new Color(.99f, .66f, .10f), .34f, .12f);
            var teeth = MaterialPalette.Get(new Color(.75f, .79f, .78f), .50f, .42f);
            var axis = Quaternion.Euler(-90, 0, 0);
            // Stacked chamfered castings keep the dark silhouette distinct from the paved apron.
            var pedestal = ProceduralMeshKit.GetChassisMesh();
            Part("Soclu octogonal", root, pedestal, Graphite, Vector3.zero, new(1.48f,1.10f,1.38f), Quaternion.identity);
            Part("Umăr de oțel", root, pedestal, Slate, Vector3.up*.83f, new(1.20f,.30f,1.10f), Quaternion.identity);
            var hopper = Part("Gură de alimentare", root, Funnel, Slate, Vector3.up*.94f, Vector3.one, Quaternion.identity);
            Part("Buză galbenă", hopper, Rim, yellow, Vector3.up*.60f, new(1.56f,.12f,1.56f), Quaternion.identity);
            Part("Fundul camerei", hopper, Prism, Graphite, Vector3.up*.015f, new(.99f,.09f,.99f), Quaternion.identity);
            for (int side = -1; side <= 1; side += 2)
            {
                Part("Ax canelat", hopper, Prism, Graphite, new(side*.37f,.37f,.91f), new(.15f,1.82f,.15f), axis);
                for (int i = 0; i < 4; i++)
                {
                    float station = -.58f + .37f*i + side*.06f;
                    var cutter = Part("Disc dințat", hopper, ProceduralMeshKit.GetSawbladeMesh(), teeth,
                        new(side*.37f,.37f,station), new(.95f,1.28f,.95f),
                        axis * Quaternion.Euler(0, i*13+side*7, 0));
                    if (side < 0) leftBlades.Add(cutter); else rightBlades.Add(cutter);
                }
                // Two cyan windows on separate sloped front facets, visible from the follow camera.
                var face = Quaternion.Euler(-13, side*24, 0);
                var mount = new Vector3(side*.63f,.44f,-1.23f);
                Part("Capac de serviciu", root, Prism, Graphite, mount, new(.35f,.08f,.15f), face*axis);
                for (int lamp = -1; lamp <= 1; lamp+=2)
                    Part("Martor", root, Prism, ventMaterial, mount + face*new Vector3(lamp*.115f,.01f,-.095f),
                        new(.088f,.024f,.062f), face*axis);
            }
            // The original mound obscures the teeth at full stock. Display fill in a separate rear hopper.
            Part("Buncăr tampon", root, Rim, Graphite, new(0,.27f,1.26f), new(.77f,.46f,.49f), Quaternion.identity);
            fill = Part("Stoc de material", root, ProceduralMeshKit.GetSiloMoundMesh(), fillMaterial,
                new(0,.28f,1.26f), Vector3.zero, Quaternion.identity);
            return hopper;
        }

        internal static void BuildDrone(Transform body, Mesh impeller, Material visor, out Transform leftRotor,
            out Transform rightRotor, out Transform leftJaw, out Transform rightJaw)
        {
            var orange = MaterialPalette.Get(new Color(.99f,.49f,.055f), .32f, .14f);
            var blades = MaterialPalette.Get(new Color(.85f,.86f,.77f), .43f, .22f);
            var chassis = ProceduralMeshKit.GetChassisMesh();
            Part("Carcasă", body, chassis, Graphite, new(0,-.17f,0), new(.51f,.48f,.65f), Quaternion.identity);
            Shell("Punte", body, Graphite, new(0,-.015f,-.07f), new(.95f,.115f,.18f));
            Part("Capotă portocalie", body, chassis, orange, new(0,.16f,-.09f), new(.45f,.29f,.50f), Quaternion.identity);
            for (int i = -1; i<=1; i++)
                Shell("Fantă de răcire", body, Graphite, new(0,.388f,-.13f + i*.12f), new(.235f,.012f,.026f));
            Part("Vizor", body, chassis, visor, new(0,.06f,.43f), new(.36f,.20f,.215f),
                Quaternion.Euler(12,0,0));
            leftRotor = Rotor(-1);
            rightRotor = Rotor(1);
            leftJaw = Jaw(-1);
            rightJaw = Jaw(1);

            Transform Rotor(int side)
            {
                var pos = new Vector3(side*.88f,.035f,-.075f);
                Part("Carenaj rotor", body, Rim, Graphite, pos, new(.53f,.22f,.53f), Quaternion.identity);
                Part("Muchie carenaj", body, Rim, Slate, pos + Vector3.up*.218f, new(.529f,.022f,.529f), Quaternion.identity);
                var rotor = Part("Elice", body, impeller, blades, pos+Vector3.up*.13f,
                    new(1.32f,1.1f,1.32f), Quaternion.Euler(0,side*27f,0));
                Shell("Butuc", body, Slate, pos+Vector3.up*.136f, new(.09f,.067f,.09f));
                return rotor;
            }
            Transform Jaw(int side)
            {
                var pivot = new GameObject("Gheară articulată").transform;
                pivot.SetParent(body,false);
                pivot.localPosition = new Vector3(side*.255f,-.11f,.04f);
                Strut("Braț", pivot, Vector3.zero, new(side*.13f,-.30f,0), .078f, Slate);
                Strut("Deget", pivot, new(side*.13f,-.30f,0), new(side*.045f,-.46f,0), .071f, Edge);
                return pivot;
            }
        }

        private static void Strut(string name, Transform parent, Vector3 from, Vector3 to, float radius, Material mat)
        {
            Vector3 delta = to-from;
            Part(name,parent,Prism,mat,from,new(radius,delta.magnitude,radius),
                Quaternion.FromToRotation(Vector3.up,delta));
        }

        internal static Transform Timber(string name, Transform parent, float length, float diameter)
        {
            if (!_timber) _timber = BuildTimberMesh();
            if (!_bark)
            {
                _bark = MaterialPalette.CreateDynamic(Color.white,.22f);
                var atlas = CreateTimberTexture();
                MaterialPalette.SetTexture(_bark, atlas);
            }
            return Part(name, parent, _timber, _bark, Vector3.zero, new(diameter,diameter,length), Quaternion.identity);
        }

        // The left half of this small atlas wraps around the bark. The right half maps to the two cut ends.
        private static Texture2D CreateTimberTexture()
        {
            const int size = 96;
            var tex = new Texture2D(size*2,size,TextureFormat.RGBA32,true) {name="Scoarță și inele de creștere",filterMode=FilterMode.Bilinear};
            var pixels = new Color32[size*size*2];
            for (int y=0;y<size;y++)
            for (int x=0;x<size;x++)
            {
                float a=(x+.5f)/size, b=(y+.5f)/size;
                float noise=Mathf.PerlinNoise(a*12f,b*3f);
                float ridge=Mathf.Sin(a*56.55f+noise*2.7f+.36f*Mathf.Sin(b*11f));
                float split=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,.94f,ridge)) * (.56f+.44f*noise);
                pixels[y*size*2+x]=Color.Lerp(new Color(.55f,.29f,.135f),new Color(.23f,.105f,.052f), split);
                float dx=(a-.495f)*2f, dy=(b-.515f)*2f;
                float radius=Mathf.Sqrt(dx*dx+dy*dy);
                float ring=.5f+.5f*Mathf.Cos(radius*30f + .40f*Mathf.Sin(dx*4f+dy*6f));
                pixels[y*size*2+x+size]=Color.Lerp(new Color(.96f,.73f,.43f),new Color(.61f,.35f,.15f),
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,.98f,ring))*.82f);
            }
            tex.SetPixels32(pixels); tex.Apply(true,true);
            return tex;
        }

        private static Mesh BuildTimberMesh()
        {
            const int sides=10;
            var verts = new List<Vector3>(sides*10);
            var uv = new List<Vector2>(sides*10);
            var triangles = new List<int>(sides*12);
            for(int i=0;i<sides;i++)
            {
                Vector3 p=Round(i), q=Round(i+1);
                Vector3 a=p-Vector3.forward*.5f, b=q-Vector3.forward*.5f;
                Vector3 c=q+Vector3.forward*.5f, d=p+Vector3.forward*.5f;
                int first=verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                float u0=.005f+i*.49f/sides,u1=.005f+(i+1)*.49f/sides;
                uv.Add(new(u0,.01f));uv.Add(new(u1,.01f));uv.Add(new(u1,.99f));uv.Add(new(u0,.99f));
                triangles.AddRange(new[]{first,first+1,first+2,first,first+2,first+3});
                Cap(Vector3.forward*.5f,d,c);
                Cap(Vector3.back*.5f,b,a);
            }
            var mesh=new Mesh{name="Buștean cu secțiune de capăt"};
            mesh.SetVertices(verts); mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();
            return mesh;

            Vector3 Round(int i)
            {
                float angle=i*2f*Mathf.PI/sides;
                float r=.49f+.014f*Mathf.Sin(3f*angle);
                return new Vector3(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r,0);
            }
            void Cap(Vector3 center, Vector3 left, Vector3 right)
            {
                int first=verts.Count;
                verts.Add(center);verts.Add(left);verts.Add(right);
                uv.Add(new(.75f,.5f));uv.Add(new(.75f+left.x*.47f,.5f+left.y*.94f));
                uv.Add(new(.75f+right.x*.47f,.5f+right.y*.94f));
                triangles.Add(first);triangles.Add(first+1);triangles.Add(first+2);
            }
        }
    }
}
