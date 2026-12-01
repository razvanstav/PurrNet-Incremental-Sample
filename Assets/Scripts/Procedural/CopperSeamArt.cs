using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProgressiveSample
{
    internal static class CopperSeamArt
    {
        private readonly struct Face
        {
            internal readonly Vector3 A, B, C, Normal;
            internal Face(Vector3 a, Vector3 b, Vector3 c, Vector3 normal) { A = a; B = b; C = c; Normal = normal; }
        }

        private static readonly Dictionary<Mesh, (Mesh ribbon, Vector3 tip)> Shapes = new();
        private static readonly Vector3 Front = new(0f, .7071068f, .7071068f);
        private static readonly Vector3 Along = new(0f, -.7071068f, .7071068f);
        // Distance down the face, sideways fault and half-width, in local metres.
        private static readonly Vector3[] Trace =
        {
            new(-.38f, -.045f, .004f), new(-.26f, -.076f, .026f), new(-.17f, -.028f, .042f),
            new(-.045f, -.040f, .048f), new(.055f, .036f, .051f), new(.18f, .010f, .038f),
            new(.27f, .066f, .025f), new(.37f, .048f, .003f)
        };
        private static Material[] _intact, _opened;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMeshes()
        {
            foreach (var shape in Shapes.Values) if (shape.ribbon) Object.Destroy(shape.ribbon);
            Shapes.Clear();
            _intact = _opened = null;
        }

        internal static MeshFilter Attach(Transform deposit, out Vector3 tip)
        {
            tip = default;
            var first = deposit.GetComponentInChildren<MeshFilter>();
            if (!first || !first.sharedMesh || !first.sharedMesh.isReadable) return null;
            if (!Shapes.TryGetValue(first.sharedMesh, out var shape))
            {
                shape = Inlay(deposit);
                Shapes.Add(first.sharedMesh, shape);
            }
            if (!shape.ribbon) return null;
            var go = new GameObject("Nervură de cupru", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(deposit, false);
            go.layer = deposit.gameObject.layer;
            var filter = go.GetComponent<MeshFilter>();
            filter.sharedMesh = shape.ribbon;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            tip = shape.tip;
            return filter;
        }

        internal static void SetOpened(MeshFilter ribbon, bool opened)
        {
            if (_intact == null)
            {
                var copper = MaterialPalette.Get(new Color32(225, 133, 71, 255), .51f, .44f, new Color(.13f, .044f, .013f));
                var glint = MaterialPalette.Get(new Color32(249, 186, 121, 255), .62f, .45f, new Color(.18f, .075f, .027f));
                var lip = MaterialPalette.Get(new Color32(139, 84, 64, 255), .37f, .27f);
                var patina = MaterialPalette.Get(new Color32(106, 175, 150, 255), .39f, .17f, new Color(.025f, .10f, .065f));
                var recess = MaterialPalette.Get(new Color32(76, 97, 88, 255), .23f, .10f);
                _intact = new[] { lip, copper, glint };
                _opened = new[] { lip, patina, recess };
            }
            ribbon.GetComponent<MeshRenderer>().sharedMaterials = opened ? _opened : _intact;
        }

        // Clip the ribbon to the actual facets. The thin overlay borrows the specimen's shape
        // and normals; neighbouring shelves never get joined by a span of floating metal.
        private static (Mesh ribbon, Vector3 tip) Inlay(Transform deposit)
        {
            var faces = new List<Face>();
            Vector3 anchor = Vector3.zero;
            float best = float.NegativeInfinity;
            foreach (var part in deposit.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = part.sharedMesh;
                if (!mesh || !mesh.isReadable || part.name == "MegaNodeHalo") continue;
                Matrix4x4 toNode = deposit.worldToLocalMatrix * part.transform.localToWorldMatrix;
                var vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++) vertices[i] = toNode.MultiplyPoint3x4(vertices[i]);
                var indices = mesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector3 a = vertices[indices[i]], b = vertices[indices[i + 1]], c = vertices[indices[i + 2]];
                    Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                    Vector3 center = (a + b + c) / 3f;
                    if (Vector3.Dot(normal, Front) < .20f || center.y < .14f) continue;
                    faces.Add(new Face(a, b, c, normal));
                    float score = Vector3.Dot(center, Front) - .32f * Mathf.Abs(center.x);
                    if (score <= best) continue;
                    best = score;
                    anchor = center;
                }
            }
            if (faces.Count == 0) return default;

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var bands = new[] { new List<int>(), new List<int>(), new List<int>() };
            var poly = new List<Vector3>(10);
            var buffer = new List<Vector3>(10);
            float vOrigin = Vector3.Dot(anchor, Along), depth = Vector3.Dot(anchor, Front);
            Vector3 tip = anchor;
            float nearestTip = float.PositiveInfinity;
            for (int j = 0; j < Trace.Length - 1; j++)
            {
                Vector3 p = Trace[j], q = Trace[j + 1];
                // Each border is a plane through one tapered, crooked segment.
                Vector4 Border(float across)
                {
                    float start = p.y + across * p.z, end = q.y + across * q.z;
                    float slope = (end - start) / (q.x - p.x);
                    Vector3 n = Vector3.right - slope * Along;
                    return new Vector4(n.x, n.y, n.z, -anchor.x - start + slope * (vOrigin + p.x));
                }
                void Stripe(float left, float right, int material)
                {
                    Vector4 l = Border(left), r = -Border(right);
                    foreach (var face in faces)
                    {
                        poly.Clear();
                        poly.Add(face.A); poly.Add(face.B); poly.Add(face.C);
                        Clip(poly, buffer, Along, -vOrigin - p.x);
                        Clip(buffer, poly, -Along, vOrigin + q.x);
                        Clip(poly, buffer, (Vector3)l, l.w);
                        Clip(buffer, poly, (Vector3)r, r.w);
                        Clip(poly, buffer, Front, .32f - depth);
                        if (buffer.Count < 3) continue;
                        int first = verts.Count;
                        foreach (var point in buffer)
                        {
                            Vector3 surface = point + face.Normal * .0045f;
                            verts.Add(surface);
                            normals.Add(face.Normal);
                            float distance = (point - anchor).sqrMagnitude;
                            if (distance < nearestTip) { nearestTip = distance; tip = surface; }
                        }
                        for (int k = 1; k < buffer.Count - 1; k++)
                        {
                            bands[material].Add(first); bands[material].Add(first + k); bands[material].Add(first + k + 1);
                        }
                    }
                }
                Stripe(-1f, -.67f, 0);
                Stripe(-.67f, .39f, 1);
                Stripe(.39f, 1f, j == 1 || j == 4 ? 1 : 2);
            }
            if (verts.Count == 0) return default;
            var inlay = new Mesh { name = "Fisură pe suprafața filonului", subMeshCount = bands.Length };
            inlay.SetVertices(verts);
            inlay.SetNormals(normals);
            for (int i = 0; i < bands.Length; i++) inlay.SetTriangles(bands[i], i);
            inlay.UploadMeshData(true);
            return (inlay, tip);
        }

        private static void Clip(List<Vector3> input, List<Vector3> output, Vector3 normal, float offset)
        {
            output.Clear();
            if (input.Count == 0) return;
            Vector3 previous = input[input.Count - 1];
            float before = Vector3.Dot(previous, normal) + offset;
            foreach (Vector3 next in input)
            {
                float after = Vector3.Dot(next, normal) + offset;
                if ((before >= 0f) != (after >= 0f)) output.Add(Vector3.LerpUnclamped(previous, next, before / (before - after)));
                if (after >= 0f) output.Add(next);
                before = after;
                previous = next;
            }
        }
    }
}
