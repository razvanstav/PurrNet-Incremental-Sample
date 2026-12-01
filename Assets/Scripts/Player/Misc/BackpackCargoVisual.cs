using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProgressiveSample
{
    [Serializable]
    public struct BackpackCargoLoad
    {
        public int slots, capacity;
        public ResourceType left, middle, right;
        internal ResourceType Sample(int index) => index == 0 ? left : index == 1 ? middle : right;

        internal bool Matches(BackpackCargoLoad other) => slots == other.slots && capacity == other.capacity &&
            left == other.left && middle == other.middle && right == other.right;
    }

    public sealed class BackpackCargoVisual : MonoBehaviour
    {
        private const int Ink = 0, CanvasGreen = 1, CanvasLight = 2, Leather = 3, Brass = 4;
        private static readonly Vector3 Mouth = new(0f, .61f, -.19f);
        private static readonly float[] SampleX = { -.15f, .015f, .155f };
        private static readonly float[] SampleZ = { -.15f, -.245f, -.13f };
        private static Mesh _caseMesh, _lidMesh, _gaugeMesh;
        private static Material[] _finishes;

        private Transform _rig, _lid, _gauge;
        private MeshRenderer _gaugeRenderer;
        private Material _greenLight, _fullLight;
        private readonly CargoPiece[] _samples = new CargoPiece[3];
        private readonly CargoPiece[] _arrivals = new CargoPiece[3];
        private readonly float[] _exposure = new float[3];
        private bool _initialized, _settled;
        private BackpackCargoLoad _previous;
        private float _fill, _lidAngle, _lidVelocity, _compression, _springVelocity;

        internal Vector3 MouthPosition => _rig.TransformPoint(Mouth);

        internal static BackpackCargoVisual Build(Transform bodies)
        {
            // The mechanic's baked vacuum pump is 0.40 m tall and ends 0.30 m behind its torso.
            Vector3 mount = new(0f, .51f, -.195f);
            float scale = 1f;
            if (!bodies.Find("Forest mechanic"))
            {
                var renderers = bodies.GetComponentsInChildren<MeshRenderer>();
                bool measured = false;
                var bounds = new Bounds();
                foreach (var renderer in renderers)
                {
                    if (!renderer.enabled) continue;
                    var box = renderer.localBounds;
                    var matrix = bodies.worldToLocalMatrix * renderer.localToWorldMatrix;
                    for (int i = 0; i < 8; i++)
                    {
                        var sign = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                        var point = matrix.MultiplyPoint3x4(box.center + Vector3.Scale(box.extents, sign));
                        if (!measured) { bounds = new Bounds(point, Vector3.zero); measured = true; }
                        else bounds.Encapsulate(point);
                    }
                }
                if (measured && bounds.size.y > .05f)
                {
                    scale = Mathf.Clamp(bounds.size.y / 1.62f, .65f, 1.5f);
                    mount = new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * .32f,
                        bounds.center.z - bounds.size.z * .37f);
                }
            }

            var go = new GameObject("Rucsac de teren");
            go.layer = bodies.gameObject.layer;
            go.transform.SetParent(bodies, false);
            go.transform.localPosition = mount;
            go.transform.localScale = Vector3.one * scale;
            var visual = go.AddComponent<BackpackCargoVisual>();
            visual.BuildParts();
            return visual;
        }

        private void BuildParts()
        {
            if (_finishes == null || !_finishes[0])
                _finishes = new[]
                {
                    MaterialPalette.Get(new Color32(47, 49, 41, 255), .29f, .14f),
                    MaterialPalette.Get(new Color32(73, 113, 88, 255), .22f),
                    MaterialPalette.Get(new Color32(131, 157, 111, 255), .23f),
                    MaterialPalette.Get(new Color32(163, 99, 52, 255), .32f),
                    MaterialPalette.Get(new Color32(248, 191, 86, 255), .48f, .32f)
                };
            if (!_caseMesh) _caseMesh = BuildCase();
            if (!_lidMesh) _lidMesh = BuildLid();
            if (!_gaugeMesh)
            {
                var geometry = new StitchMesh(1);
                geometry.Block(new Vector3(0, .13f, 0), new Vector3(.052f, .26f, .019f), 0);
                _gaugeMesh = geometry.Finish("Coloană nivel");
            }

            _rig = Part("Sac de pânză", transform, _caseMesh, _finishes).transform;
            _lid = Part("Capac articulat", _rig, _lidMesh, _finishes).transform;
            _lid.localPosition = new Vector3(0, .585f, -.027f);
            _greenLight = MaterialPalette.Get(new Color32(148, 237, 177, 255), .38f, .08f, new Color(.15f,.34f,.19f));
            _fullLight = MaterialPalette.Get(new Color32(255, 202, 105, 255), .40f, .12f, new Color(.38f,.20f,.045f));
            _gaugeRenderer = Part("Nivel de încărcare", _rig, _gaugeMesh, new[] { _greenLight });
            _gauge = _gaugeRenderer.transform;
            _gauge.localPosition = new Vector3(.234f, .185f, -.365f);
            for (int i = 0; i < _samples.Length; i++)
            {
                _samples[i] = new CargoPiece("Marfă " + (i + 1), _rig);
                _arrivals[i] = new CargoPiece("Colectare " + (i + 1), transform);
                _arrivals[i].Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static MeshRenderer Part(string name, Transform parent, Mesh mesh, Material[] materials)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.layer = parent.gameObject.layer;
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            return renderer;
        }

        internal void Collect(ResourceType material, Vector3 source)
        {
            if (WorkshopUI.ReducedMotion) return;
            foreach (var piece in _arrivals)
            {
                if (piece.Transform.gameObject.activeSelf) continue;
                piece.Dress(material);
                piece.Start = transform.InverseTransformPoint(source);
                piece.Duration = Mathf.Clamp(.14f + Vector3.Distance(source, MouthPosition) * .075f, .15f, .28f);
                piece.Age = 0f;
                piece.Transform.localPosition = piece.Start;
                piece.Transform.localRotation = piece.Rotation;
                piece.Transform.localScale = piece.Size;
                piece.Transform.gameObject.SetActive(true);
                _settled = false;
                break;
            }
        }

        internal void Present(BackpackCargoLoad load, bool own, float dt)
        {
            if (_settled && load.Matches(_previous)) return;
            bool reduced = WorkshopUI.ReducedMotion;
            float fraction = Mathf.Clamp01(load.slots / (float)Mathf.Max(1, load.capacity));
            bool snap = reduced || !_initialized;
            if (_initialized && !reduced && load.slots != _previous.slots)
            {
                if (load.slots < _previous.slots) _springVelocity = .85f;
                else if (!own) _springVelocity = -.95f;
            }
            _previous = load;
            _initialized = true;
            float blend = snap ? 1f : 1f - Mathf.Exp(-15f * dt);
            _fill = Mathf.Lerp(_fill, fraction, blend);
            if (Mathf.Abs(_fill - fraction) < .001f) _fill = fraction;
            bool incoming = false;
            foreach (var piece in _arrivals)
            {
                if (!piece.Transform.gameObject.activeSelf) continue;
                piece.Age += dt;
                float t = Mathf.Clamp01(piece.Age / piece.Duration);
                if (reduced || t >= 1f)
                {
                    piece.Transform.gameObject.SetActive(false);
                    if (!reduced) _springVelocity = -.95f;
                    continue;
                }
                incoming = true;
                float eased = t * t * (3f - 2f * t);
                var mouth = transform.InverseTransformPoint(MouthPosition);
                piece.Transform.localPosition = Vector3.Lerp(piece.Start, mouth, eased) + Vector3.up * (.40f * 4f * t * (1f - t));
                piece.Transform.localScale = piece.Size * Mathf.Lerp(1f, .58f, t * t);
                piece.Transform.localRotation = Quaternion.Euler(0, 68f * t, 14f * Mathf.Sin(Mathf.PI * t)) * piece.Rotation;
            }

            if (snap) { _compression = 0f; _springVelocity = 0f; _lidVelocity = 0f; }
            else
            {
                // Exact damped spring step: repeated pickups can interrupt a load or unload in either direction.
                const float damping = 14f;
                float impulse = _springVelocity + damping * _compression;
                float decay = Mathf.Exp(-damping * dt);
                _compression = (_compression + impulse * dt) * decay;
                _springVelocity = (_springVelocity - damping * impulse * dt) * decay;
                if (Mathf.Abs(_compression) < .0002f && Mathf.Abs(_springVelocity) < .003f)
                    _springVelocity = _compression = 0f;
            }
            _rig.localPosition = Vector3.up * _compression;
            _rig.localScale = new Vector3(1f + .035f * _fill, 1f + _compression * .5f, 1f + .10f * _fill);
            _rig.localRotation = Quaternion.Euler(_compression * 60f, 0, 0);
            float lid = load.slots > 0 ? 44f + 32f * _fill : 0f;
            if (incoming) lid = Mathf.Max(lid, 67f);
            _lidAngle = snap ? lid : Mathf.SmoothDamp(_lidAngle, lid, ref _lidVelocity, .11f, Mathf.Infinity, dt);
            if (Mathf.Abs(_lidAngle - lid) < .06f) { _lidAngle = lid; _lidVelocity = 0f; }
            _lid.localRotation = Quaternion.Euler(_lidAngle, 0, 0);
            _gaugeRenderer.enabled = _fill > .002f;
            _gauge.localScale = new Vector3(1f, Mathf.Max(.065f, _fill), 1f);
            var gaugeMaterial = fraction >= .999f ? _fullLight : _greenLight;
            if (_gaugeRenderer.sharedMaterial != gaugeMaterial) _gaugeRenderer.sharedMaterial = gaugeMaterial;

            _settled = !incoming && _fill == fraction && _compression == 0f && _springVelocity == 0f && _lidAngle == lid;
            for (int i = 0; i < _samples.Length; i++)
            {
                var sample = _samples[i];
                bool present = i < load.slots;
                float target = present ? 1f : 0f;
                _exposure[i] = Mathf.Lerp(_exposure[i], target, blend);
                if (Mathf.Abs(_exposure[i] - target) < .002f) _exposure[i] = target;
                else _settled = false;
                bool visible = _exposure[i] > .025f;
                if (sample.Transform.gameObject.activeSelf != visible) sample.Transform.gameObject.SetActive(visible);
                if (!visible) continue;
                if (present) sample.Dress(load.Sample(i));
                sample.Transform.localPosition = new Vector3(SampleX[i], .495f + .10f * _fill + .074f * _exposure[i], SampleZ[i]);
                sample.Transform.localRotation = Quaternion.Euler(0, 24f * i, (i - 1f) * 11f) * sample.Rotation;
                sample.Transform.localScale = sample.Size * Mathf.Lerp(.24f, 1f, _exposure[i]);
            }
        }

        private sealed class CargoPiece
        {
            internal readonly Transform Transform;
            internal readonly MeshRenderer Renderer;
            internal Vector3 Start, Size;
            internal Quaternion Rotation;
            internal float Duration, Age;
            private readonly MeshFilter _filter;
            private readonly Mesh _timber;
            private readonly Material _bark;
            private ResourceType? _type;

            internal CargoPiece(string name, Transform parent)
            {
                Transform = ForestMachineArt.Timber(name, parent, .38f, .14f);
                Transform.gameObject.layer = parent.gameObject.layer;
                _filter = Transform.GetComponent<MeshFilter>();
                Renderer = Transform.GetComponent<MeshRenderer>();
                _timber = _filter.sharedMesh;
                _bark = Renderer.sharedMaterial;
                Transform.gameObject.SetActive(false);
            }

            internal void Dress(ResourceType type)
            {
                if (_type == type) return;
                _type = type;
                if (ForestArtStyle.Detailed)
                {
                    _filter.sharedMesh = OreDepositArt.CargoMesh(type);
                    Renderer.sharedMaterial = OreDepositArt.CargoMaterial(type);
                    Size = type == ResourceType.Wood ? new Vector3(.15f,.15f,.42f) : Vector3.one * .37f;
                    Rotation = type == ResourceType.Wood ? Quaternion.Euler(-71f, 8f, -7f) :
                        Quaternion.Euler(-14f, 22f, -9f);
                    return;
                }
                var info = ResourceCatalog.Get(type);
                Renderer.sharedMaterial = type == ResourceType.Wood ? _bark :
                    MaterialPalette.Get(info.PrimaryColor, .48f, .22f, info.EmissionColor * .34f);
                if (type == ResourceType.Wood)
                {
                    _filter.sharedMesh = _timber;
                    Size = new Vector3(.15f, .15f, .42f);
                    Rotation = Quaternion.Euler(-71f, 8f, -7f);
                }
                else if (type == ResourceType.Gold)
                {
                    _filter.sharedMesh = ProceduralMeshKit.GetCoinMesh();
                    Size = new Vector3(.54f, .72f, .54f);
                    Rotation = Quaternion.Euler(66f, 23f, 0f);
                }
                else if (type == ResourceType.Crystal || type == ResourceType.CoreMatter)
                {
                    _filter.sharedMesh = ProceduralMeshKit.GetCrystalMesh();
                    Size = new Vector3(.34f, .33f, .34f);
                    Rotation = Quaternion.Euler(-13f, 10f, -12f);
                }
                else
                {
                    _filter.sharedMesh = ProceduralMeshKit.GetOreNuggetMesh();
                    Size = new Vector3(.32f, .49f, .34f);
                    Rotation = Quaternion.Euler(12f, 18f, -11f);
                }
            }
        }

        private static Mesh BuildCase()
        {
            var g = new StitchMesh(5);
            // An open, lined mouth and a broader bottom convey a soft-sided bag even when empty.
            var boot = StitchMesh.Ring(0, .02f, -.16f, .40f, .24f, .05f);
            var seam = StitchMesh.Ring(0, .105f, -.165f, .57f, .345f, .062f);
            var shoulder = StitchMesh.Ring(0, .405f, -.18f, .615f, .385f, .077f);
            var rim = StitchMesh.Ring(0, .575f, -.178f, .585f, .365f, .070f);
            var lip = StitchMesh.Ring(0, .602f, -.178f, .595f, .37f, .070f);
            var lining = StitchMesh.Ring(0, .602f, -.178f, .508f, .29f, .055f);
            var floor = StitchMesh.Ring(0, .40f, -.178f, .39f, .19f, .045f);
            g.Cap(boot, Ink, false);
            g.Band(boot, seam, Ink);
            g.Band(seam, shoulder, CanvasGreen);
            g.Band(shoulder, rim, CanvasLight);
            g.Band(rim, lip, Leather);
            g.Band(lip, lining, Brass);
            g.Band(lining, floor, Ink);
            g.Cap(floor, Ink, true);

            // Waxed front pocket, rolled binding, and a keeper through a brass clasp.
            g.Block(new(-.055f,.235f,-.354f), new(.392f,.23f,.096f), CanvasLight);
            g.Block(new(-.055f,.325f,-.397f), new(.413f,.087f,.055f), Leather);
            g.Block(new(-.055f,.271f,-.423f), new(.068f,.145f,.030f), Ink);
            g.Block(new(-.055f,.278f,-.444f), new(.098f,.064f,.021f), Brass);
            g.Block(new(-.055f,.279f,-.457f), new(.051f,.029f,.014f), Ink);
            g.Block(new(.234f,.315f,-.352f), new(.09f,.318f,.036f), Ink);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .297f;
                g.Block(new(x,.256f,-.164f), new(.111f,.257f,.196f), CanvasGreen);
                g.Block(new(x,.367f,-.161f), new(.128f,.067f,.207f), Leather);
                g.Block(new(x,.244f,-.172f), new(.122f,.048f,.209f), Brass);
                g.Block(new(side*.154f,.44f,-.017f), new(.069f,.32f,.11f), Leather);
            }
            return g.Finish("Rucsac · sac și buzunare");
        }

        private static Mesh BuildLid()
        {
            var g = new StitchMesh(5);
            g.Block(new(0,.014f,-.148f), new(.596f,.059f,.35f), Ink);
            g.Block(new(0,.046f,-.148f), new(.571f,.068f,.338f), CanvasLight);
            for (int side = -1; side <= 1; side += 2)
            {
                g.Block(new(side*.185f,.081f,-.151f), new(.059f,.023f,.321f), Leather);
                g.Block(new(side*.185f,.096f,-.242f), new(.079f,.023f,.06f), Brass);
                g.Block(new(side*.082f,.107f,-.124f), new(.036f,.059f,.046f), Ink);
            }
            g.Block(new(0,.142f,-.124f), new(.196f,.035f,.052f), Brass);
            return g.Finish("Rucsac · capac și mâner");
        }

        // Bake flat panels into a shared mesh. The lid, cargo and gauge can move independently.
        private sealed class StitchMesh
        {
            private readonly List<Vector3> _vertices = new();
            private readonly List<int>[] _faces;
            internal StitchMesh(int finishes)
            {
                _faces = new List<int>[finishes];
                for (int i = 0; i < finishes; i++) _faces[i] = new List<int>();
            }

            internal static Vector3[] Ring(float x, float y, float z, float w, float d, float bevel)
            {
                float l=x-w*.5f, r=x+w*.5f, b=z-d*.5f, f=z+d*.5f;
                return new Vector3[] { new(l+bevel,y,b), new(r-bevel,y,b), new(r,y,b+bevel), new(r,y,f-bevel),
                    new(r-bevel,y,f), new(l+bevel,y,f), new(l,y,f-bevel), new(l,y,b+bevel) };
            }

            internal void Block(Vector3 c, Vector3 size, int material)
            {
                float edge = Mathf.Min(.035f, Mathf.Min(size.x,size.z)*.2f);
                float chamfer = Mathf.Min(edge*.5f, size.y*.18f);
                float bottom=c.y-size.y*.5f, top=c.y+size.y*.5f;
                var low = Ring(c.x,bottom,c.z,size.x-chamfer*2f,size.z-chamfer*2f,edge*.65f);
                var body = Ring(c.x,bottom+chamfer,c.z,size.x,size.z,edge);
                var shoulder = Ring(c.x,top-chamfer,c.z,size.x,size.z,edge);
                var high = Ring(c.x,top,c.z,size.x-chamfer*2f,size.z-chamfer*2f,edge*.65f);
                Cap(low,material,false); Band(low,body,material); Band(body,shoulder,material);
                Band(shoulder,high,material); Cap(high,material,true);
            }

            internal void Band(Vector3[] a, Vector3[] b, int material)
            {
                for (int i = 0; i < a.Length; i++)
                {
                    int next=(i+1)%a.Length, start=_vertices.Count;
                    _vertices.Add(a[i]); _vertices.Add(b[i]); _vertices.Add(b[next]); _vertices.Add(a[next]);
                    Triangle(material,start,start+1,start+2); Triangle(material,start,start+2,start+3);
                }
            }

            internal void Cap(Vector3[] ring, int material, bool upwards)
            {
                int start=_vertices.Count;
                _vertices.AddRange(ring);
                for (int i = 1; i < ring.Length - 1; i++)
                    Triangle(material,start,start+(upwards?i+1:i),start+(upwards?i:i+1));
            }

            private void Triangle(int material, int a, int b, int c)
            {
                _faces[material].Add(a); _faces[material].Add(b); _faces[material].Add(c);
            }

            internal Mesh Finish(string name)
            {
                var mesh=new Mesh { name=name, subMeshCount=_faces.Length };
                mesh.SetVertices(_vertices);
                for (int i = 0; i < _faces.Length; i++) mesh.SetTriangles(_faces[i],i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
