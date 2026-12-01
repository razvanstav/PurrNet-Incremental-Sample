using UnityEngine;

namespace ProgressiveSample
{
    internal sealed class VacuumEmitter : MonoBehaviour
    {
        private static Mesh _tube, _bell, _rim;
        private Transform _visual, _skin, _classicTool;
        private MeshRenderer _lamp;
        private Material _idleLight, _pullLight;
        private bool _pulling, _detailed;

        internal Vector3 MouthPosition
        {
            get
            {
                ResolveSkin();
                return transform.position;
            }
        }

        internal static VacuumEmitter Build(Transform visual)
        {
            var root = new GameObject("Vacuum emitter");
            root.layer = visual.gameObject.layer;
            root.transform.SetParent(visual, false);
            var emitter = root.AddComponent<VacuumEmitter>();
            emitter._visual = visual;
            emitter._idleLight = MaterialPalette.Get(new Color32(80, 148, 135, 255), .36f, .18f);
            emitter._pullLight = MaterialPalette.Get(new Color32(177, 253, 220, 255), .4f, .12f,
                new Color(.30f, .90f, .64f));
            if (!_rim) _rim = ProceduralMeshKit.BuildHollowHopper(24, 1f, 1f, 1f, .20f);
            emitter._lamp = Segment("Intake light", root.transform, _rim, emitter._idleLight,
                Vector3.back * .012f, Vector3.zero, .075f);
            emitter._lamp.enabled = false;
            root.transform.localPosition = new Vector3(-.354f, .694f, .48f);
            emitter.ResolveSkin();
            return emitter;
        }

        internal void SetActivePull(bool active)
        {
            ResolveSkin();
            if (_pulling == active) return;
            _pulling = active;
            RefreshLight();
        }

        private void RefreshLight()
        {
            _lamp.sharedMaterial = _pulling ? _pullLight : _idleLight;
            _lamp.enabled = _skin && (!_detailed || _pulling);
        }

        private void ResolveSkin()
        {
            if (_skin && _skin.gameObject.activeSelf) return;
            Transform skin = _visual.Find("Forest mechanic");
            _detailed = skin && skin.gameObject.activeSelf;
            if (!_detailed)
            {
                skin = null;
                for (int i = 0; i < _visual.childCount; i++)
                {
                    var child = _visual.GetChild(i);
                    if (!child.gameObject.activeSelf || !child.name.StartsWith("character-", System.StringComparison.Ordinal)) continue;
                    skin = child;
                    break;
                }
            }

            _skin = skin;
            if (_classicTool) _classicTool.gameObject.SetActive(skin && !_detailed);
            float rimRadius = _detailed ? .075f : .103f;
            _lamp.transform.localScale = new Vector3(rimRadius, .012f, rimRadius);
            RefreshLight();
            if (!skin) return;
            if (_detailed)
            {
                var filter = skin.GetComponentInChildren<MeshFilter>();
                if (!filter || !filter.sharedMesh) return;
                var bounds = filter.sharedMesh.bounds;
                // The source OBJ's last collar is at (.354, .694, .4795). Its asymmetric
                // silhouette identifies the importer's axis flips without CPU-readable vertices.
                float unit = bounds.size.y / 1.623f;
                float facing = Mathf.Sign(bounds.center.z);
                var mouth = new Vector3(Mathf.Sign(bounds.center.x) * .354f * unit,
                    bounds.min.y + .694f * unit, (facing > 0f ? bounds.max.z : bounds.min.z) + facing * .003f * unit);
                var meshToVisual = _visual.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                transform.localPosition = meshToVisual.MultiplyPoint3x4(mouth);
                transform.localRotation = Quaternion.LookRotation(meshToVisual.MultiplyVector(Vector3.forward * facing),
                    meshToVisual.MultiplyVector(Vector3.up));
                transform.localScale = Vector3.one * (unit * meshToVisual.MultiplyVector(Vector3.up).magnitude);
                return;
            }

            Bounds body = MeasureBody(skin);
            float scale = Mathf.Clamp(body.size.y / 1.62f, .65f, 1.5f);
            transform.localPosition = new Vector3(body.center.x - .66f * body.extents.x,
                body.min.y + .44f * body.size.y, body.center.z + .80f * body.extents.z + .22f * scale);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * scale;
            if (!_classicTool) BuildClassicTool();
        }

        private Bounds MeasureBody(Transform skin)
        {
            var body = new Bounds();
            bool found = false;
            foreach (var renderer in skin.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
                Bounds box = renderer.localBounds;
                var matrix = _visual.worldToLocalMatrix * renderer.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? box.min.x : box.max.x,
                        (i & 2) == 0 ? box.min.y : box.max.y, (i & 4) == 0 ? box.min.z : box.max.z);
                    Vector3 point = matrix.MultiplyPoint3x4(corner);
                    if (found) body.Encapsulate(point);
                    else { body = new Bounds(point, Vector3.zero); found = true; }
                }
            }
            return found && body.size.y > .05f ? body : new Bounds(Vector3.up * .8f, new Vector3(.9f, 1.6f, .6f));
        }

        private void BuildClassicTool()
        {
            _classicTool = new GameObject("Handheld vacuum").transform;
            _classicTool.gameObject.layer = gameObject.layer;
            _classicTool.SetParent(transform, false);
            if (!_tube) _tube = ProceduralMeshKit.BuildTaperedPrism(16, 1f, 1f, 1f);
            if (!_bell) _bell = ProceduralMeshKit.BuildHollowHopper(20, .66f, 1f, 1f, .20f);
            var alloy = MaterialPalette.Get(new Color32(61, 81, 77, 255), .41f, .32f);
            var brass = MaterialPalette.Get(new Color32(209, 157, 83, 255), .55f, .38f);
            Vector3 elbow = new(0f, -.012f, -.26f);
            Segment("Wrist joint", _classicTool, _tube, brass, new Vector3(.14f, .055f, -.33f), elbow, .067f);
            Segment("Pump housing", _classicTool, _tube, alloy, elbow, Vector3.back * .078f, .082f);
            Segment("Grip ferrule", _classicTool, _tube, brass, Vector3.back * .18f, Vector3.back * .156f, .087f);
            Segment("Flared intake", _classicTool, _bell, alloy, Vector3.back * .13f, Vector3.back * .007f, .113f);
        }

        private static MeshRenderer Segment(string label, Transform parent, Mesh mesh, Material material,
            Vector3 from, Vector3 to, float radius)
        {
            var part = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            part.layer = parent.gameObject.layer;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = from;
            part.transform.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
            part.transform.localScale = new Vector3(radius, (to - from).magnitude, radius);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }
    }
}
