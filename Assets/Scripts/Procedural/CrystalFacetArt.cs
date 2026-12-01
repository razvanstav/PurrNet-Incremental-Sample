using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProgressiveSample
{
    // One optical guide for the local player. The lit skin is cut from the selected specimen's own mesh.
    internal sealed class CrystalFacetArt
    {
        private readonly Transform _root, _mark, _spark;
        private readonly Mesh _skin;
        private readonly LineRenderer _ray;
        private readonly Vector3[] _faces = new Vector3[9], _directions = new Vector3[3], _lit = new Vector3[3];
        private readonly List<Vector3> _vertices = new();
        private readonly List<int> _indices = new();
        private float _litAt;
        internal Vector3 MarkPosition => _mark.position;
        internal Vector3 FacePosition => _root.TransformPoint((_lit[0] + _lit[1] + _lit[2]) / 3f);
        internal bool Visible => _root.gameObject.activeSelf;
        internal Vector3 Direction(int face) => _directions[face];

        internal CrystalFacetArt(Transform owner)
        {
            _root = new GameObject("Refracție pe cristal").transform;
            _root.SetParent(owner, false);
            var light = MaterialPalette.Get(new Color32(255, 230, 160, 255), .5f, .18f, new Color(.86f, .61f, .24f));
            var lilac = MaterialPalette.Get(new Color32(209, 195, 255, 255), .4f, .12f, new Color(.56f, .41f, .82f));
            var ink = MaterialPalette.Get(new Color32(50, 37, 73, 255), .24f);
            var face = new GameObject("Fațetă luminată", typeof(MeshFilter), typeof(MeshRenderer));
            face.transform.SetParent(_root, false);
            _skin = new Mesh { name = "Suprafața de refracție" };
            _skin.MarkDynamic();
            face.GetComponent<MeshFilter>().sharedMesh = _skin;
            var renderer = face.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = light;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            _ray = Line(_root, "Rază refractată", lilac, .065f);
            _ray.endWidth = .032f;
            _ray.positionCount = 2;
            var spark = new GameObject("Lumină în fascicul", typeof(MeshFilter), typeof(MeshRenderer));
            _spark = spark.transform;
            _spark.SetParent(_root, false);
            _spark.localScale = new Vector3(.36f, .34f, .36f);
            spark.GetComponent<MeshFilter>().sharedMesh = ProceduralMeshKit.GetCrystalMesh();
            var glow = spark.GetComponent<MeshRenderer>();
            glow.sharedMaterial = light;
            glow.shadowCastingMode = ShadowCastingMode.Off;
            _mark = new GameObject("Romb de aliniere").transform;
            _mark.SetParent(_root, false);
            Vector3[] diamond = { new(0, 0, -.8f), new(-.46f, 0, -.06f), new(0, 0, .8f), new(.46f, 0, -.06f) };
            foreach (bool border in new[] { true, false })
            {
                var line = Line(_mark, border ? "Contur" : "Romb", border ? ink : light, border ? .17f : .087f);
                line.loop = true;
                line.positionCount = diamond.Length;
                line.SetPositions(diamond);
                if (!border) line.transform.localPosition = Vector3.up * .027f;
            }
            Hide();
        }

        private static LineRenderer Line(Transform parent, string name, Material material, float width)
        {
            var go = new GameObject(name, typeof(LineRenderer));
            go.transform.SetParent(parent, false);
            var line = go.GetComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = false;
            line.generateLightingData = true;
            line.startWidth = line.endWidth = width;
            line.numCornerVertices = 3;
            line.numCapVertices = 3;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        internal bool Bind(Transform deposit)
        {
            var classic = deposit.Find("CrystalCenter");
            var filter = classic ? classic.GetComponent<MeshFilter>() : deposit.GetComponentInChildren<MeshFilter>();
            if (!filter || !filter.sharedMesh || !filter.sharedMesh.isReadable) return false;
            var mesh = filter.sharedMesh;
            mesh.GetVertices(_vertices);
            mesh.GetTriangles(_indices, 0);
            if (_indices.Count < 3) return false;
            _root.SetPositionAndRotation(deposit.position, Quaternion.identity);
            var bounds = filter.GetComponent<Renderer>().bounds;
            for (int i = 0; i < _vertices.Count; i++)
                _vertices[i] = filter.transform.TransformPoint(_vertices[i]) - deposit.position;
            for (int side = 0; side < 3; side++)
            {
                var radial = Quaternion.Euler(0, deposit.eulerAngles.y + 120f * side, 0) * Vector3.forward;
                _directions[side] = radial;
                float best = float.NegativeInfinity;
                for (int i = 0; i < _indices.Count; i += 3)
                {
                    var a = _vertices[_indices[i]];
                    var b = _vertices[_indices[i + 1]];
                    var c = _vertices[_indices[i + 2]];
                    var cross = Vector3.Cross(b - a, c - a);
                    var normal = cross.normalized;
                    var center = (a + b + c) / 3f;
                    float height = (center.y + deposit.position.y - bounds.min.y) / Mathf.Max(.01f, bounds.size.y);
                    float facing = Vector3.Dot(Vector3.ProjectOnPlane(normal, Vector3.up).normalized, radial);
                    if (cross.sqrMagnitude < .000001f || normal.y < -.12f || facing < .45f) continue;
                    float score = facing * 2f + height + Mathf.Min(.3f, cross.magnitude / bounds.size.sqrMagnitude) + .25f * normal.y;
                    if (score <= best) continue;
                    best = score;
                    var lift = normal * .018f;
                    _faces[3 * side] = Vector3.Lerp(a, center, .04f) + lift;
                    _faces[3 * side + 1] = Vector3.Lerp(b, center, .04f) + lift;
                    _faces[3 * side + 2] = Vector3.Lerp(c, center, .04f) + lift;
                }
                if (float.IsNegativeInfinity(best)) return false;
            }
            return true;
        }

        internal void Illuminate(int face, float radius)
        {
            System.Array.Copy(_faces, 3 * face, _lit, 0, 3);
            _skin.vertices = _lit;
            if (_skin.subMeshCount == 0 || _skin.GetIndexCount(0) == 0) _skin.triangles = new[] { 0, 1, 2 };
            _skin.RecalculateNormals();
            _skin.RecalculateBounds();
            var direction = _directions[face];
            _mark.localPosition = direction * radius + Vector3.up * .17f;
            _mark.localRotation = Quaternion.LookRotation(direction);
            _ray.SetPosition(0, (_lit[0] + _lit[1] + _lit[2]) / 3f);
            _ray.SetPosition(1, _mark.localPosition);
            _spark.localRotation = Quaternion.FromToRotation(Vector3.up, _mark.position - FacePosition);
            _litAt = Time.time;
            Tick();
            _root.gameObject.SetActive(true);
        }

        internal void Tick()
        {
            float t = WorkshopUI.ReducedMotion ? .5f : Mathf.Clamp01((Time.time - _litAt) % 1.4f);
            _spark.position = Vector3.Lerp(FacePosition, MarkPosition, t);
        }

        internal void Hide() => _root.gameObject.SetActive(false);
        internal void Dispose() => Object.Destroy(_skin);
    }
}
