using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProgressiveSample
{
    internal sealed class VacuumBeamVisual : MonoBehaviour
    {
        private static readonly int FieldId = Shader.PropertyToID("_Field");
        private static readonly int FootId = Shader.PropertyToID("_Foot");
        private static readonly int TipId = Shader.PropertyToID("_Tip");
        private static readonly int MotionId = Shader.PropertyToID("_Motion");
        private static readonly int TintId = Shader.PropertyToID("_ContactTint");

        private MeshRenderer _renderer;
        private Material _material;
        private Mesh _mesh;
        private Vector3 _tip;
        private Vector3 _transitionOffset;
        private Color _contactTint = Color.white;
        private Rigidbody _lastTarget;
        private Vector3? _lastSeamPoint;
        private float _visibility;
        private float _contact;
        private float _phase;

        internal static VacuumBeamVisual Build(Transform player)
        {
            var shader = Resources.Load<Shader>("VacuumBeam");
            if (shader == null) return null;

            var obj = new GameObject("Vacuum beam and return waves");
            obj.transform.SetParent(player, false);
            var beam = obj.AddComponent<VacuumBeamVisual>();
            beam._mesh = BuildMesh();
            obj.AddComponent<MeshFilter>().sharedMesh = beam._mesh;
            beam._material = new Material(shader) { name = "Vacuum beam" };
            beam._renderer = obj.AddComponent<MeshRenderer>();
            beam._renderer.sharedMaterial = beam._material;
            beam._renderer.shadowCastingMode = ShadowCastingMode.Off;
            beam._renderer.receiveShadows = false;
            beam._renderer.lightProbeUsage = LightProbeUsage.Off;
            beam._renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            beam._renderer.enabled = false;
            return beam;
        }

        internal void Present(bool active, Vector3 muzzleWorld, Vector3 forward, float range,
            float halfAngleDegrees, Rigidbody target, ResourceType resource, float pullMultiplier,
            bool reducedMotion, float dt, Vector3? seamPoint = null)
        {
            if (!active && _visibility <= 0f) return;
            bool starting = _visibility <= 0f;
            _visibility = Mathf.MoveTowards(_visibility, active ? 1f : 0f, dt / (active ? .09f : .14f));
            _renderer.enabled = _visibility > 0f;
            if (!_renderer.enabled) return;

            forward.y = 0f;
            if (forward.sqrMagnitude < .0001f) forward = transform.forward;
            transform.SetPositionAndRotation(muzzleWorld, Quaternion.LookRotation(forward, Vector3.up));
            Vector3 foot = transform.InverseTransformPoint(transform.parent.position + Vector3.up * .19f);
            range = Mathf.Max(.1f, range);
            if (active)
            {
                bool contact = seamPoint.HasValue || target;
                Vector3 goal = seamPoint.HasValue ? transform.InverseTransformPoint(seamPoint.Value) :
                    target ? transform.InverseTransformPoint(target.worldCenterOfMass)
                    : foot + Vector3.forward * range;
                if (starting || !ReferenceEquals(target, _lastTarget) || seamPoint != _lastSeamPoint)
                {
                    // Track the moving body directly once the handoff from the previous tip has settled.
                    _transitionOffset = starting ? Vector3.zero : _tip - goal;
                    _lastTarget = target;
                    _lastSeamPoint = seamPoint;
                }
                float response = Mathf.Exp(-21f * dt);
                _transitionOffset *= response;
                _tip = goal + _transitionOffset;
                _contact = Mathf.MoveTowards(starting ? 0f : _contact, contact ? 1f : 0f, dt * 10f);
                if (contact)
                {
                    Color tint = ResourceCatalog.Get(resource).PrimaryColor;
                    _contactTint = starting ? tint : Color.Lerp(tint, _contactTint, response);
                }
            }

            if (!reducedMotion)
            {
                float speed = Mathf.Lerp(.85f, 1.35f, Mathf.InverseLerp(1f, 4f, pullMultiplier));
                _phase = Mathf.Repeat(_phase + dt * speed, 1f);
            }
            _material.SetVector(FieldId, new Vector4(range, Mathf.Clamp(halfAngleDegrees, .5f, 89f) * Mathf.Deg2Rad,
                Mathf.Clamp(range / 2.8f, 2.5f, 5f), Mathf.SmoothStep(0f, 1f, _visibility)));
            _material.SetVector(FootId, foot);
            _material.SetVector(TipId, _tip);
            _material.SetVector(MotionId, new Vector4(reducedMotion ? .24f : _phase, _contact, reducedMotion ? 0f : 1f, 0f));
            _material.SetColor(TintId, _contactTint);

            // The shader expands its parameter mesh into world geometry, including the billboard glows.
            float reach = Mathf.Max(foot.magnitude + range, _tip.magnitude) + .75f;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (reach * 2f));
        }

        private static Mesh BuildMesh()
        {
            var vertices = new List<Vector3>(260);
            var triangles = new List<int>(1200);
            // Each vertex stores a distance fraction, signed width/angle and the kind of surface.
            void AddSurface(int kind, int lengthSteps, int widthSteps)
            {
                for (int i = 0; i <= lengthSteps; i++)
                {
                    for (int j = 0; j <= widthSteps; j++)
                    {
                        vertices.Add(new Vector3((float)i / lengthSteps, 2f * j / widthSteps - 1f, kind));
                        if (i == 0 || j == 0) continue;
                        int corner = vertices.Count - 1;
                        int previous = corner - widthSteps - 1;
                        triangles.Add(previous - 1);
                        triangles.Add(previous);
                        triangles.Add(corner);
                        triangles.Add(previous - 1);
                        triangles.Add(corner);
                        triangles.Add(corner - 1);
                    }
                }
            }
            AddSurface(0, 7, 28); // Field
            AddSurface(1, 1, 1);  // Central ribbon
            AddSurface(2, 1, 1);  // Muzzle bloom
            AddSurface(3, 1, 1);  // Contact bloom
            var mesh = new Mesh { name = "Vacuum field, beam and contact" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0, false);
            return mesh;
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
