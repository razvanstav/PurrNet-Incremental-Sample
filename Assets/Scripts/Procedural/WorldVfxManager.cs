using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ProgressiveSample
{
    /// <summary>
    /// High-performance pooled 3D physical particle engine (zero runtime GC):
    /// drives wood chips, ore splinters, crystal shards, shredder sparks, furnace embers,
    /// drone laser sparks, and teleport energy motes with ground bounce and smooth scale-out.
    /// </summary>
    public class WorldVfxManager : MonoBehaviour
    {
        public static WorldVfxManager Instance { get; private set; }

        private struct ParticleSlot
        {
            public Transform Transform;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Vector3 Velocity;
            public Vector3 SpinDeg;
            public float Gravity;
            public float BaseScale;
            public float Elapsed;
            public float Lifetime;
            public bool Bounce;
        }

        private const int MaxActiveParticles = 180;
        private readonly Queue<ParticleSlot> _pool = new();
        private readonly List<ParticleSlot> _active = new(MaxActiveParticles);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            PrewarmPool(96);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void PrewarmPool(int count)
        {
            Mesh defaultMesh = ProceduralMeshKit.GetOreNuggetMesh();
            for (int i = 0; i < count; i++)
                _pool.Enqueue(CreateSlot(defaultMesh));
        }

        private ParticleSlot CreateSlot(Mesh mesh)
        {
            var go = new GameObject("VfxParticle3D");
            go.transform.SetParent(transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);

            return new ParticleSlot
            {
                Transform = go.transform,
                Filter = mf,
                Renderer = mr
            };
        }

        public static void SpawnHitBurst(Vector3 pos, ResourceType type, int count = 7)
        {
            if (Instance == null) return;
            var (mesh, mat) = BreakSurface(type, .55f,
                type == ResourceType.Gold || type == ResourceType.Copper ? .65f : .15f, 1f);

            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.85f + 0.35f;
                float speed = Random.Range(3.2f, 7.2f);
                Instance.Emit(pos + Vector3.up * 0.7f, dir.normalized * speed, mesh, mat,
                    scale: Random.Range(0.26f, 0.52f),
                    lifetime: Random.Range(0.38f, 0.68f),
                    gravity: 16f,
                    bounce: true);
            }
        }

        public static void SpawnShatterBurst(Vector3 pos, ResourceType type, bool isMega = false)
        {
            if (Instance == null) return;
            var (mesh, mat) = BreakSurface(type, .60f, .30f, 1.15f);

            int count = isMega ? 20 : 12;
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.42f;
                float speed = Random.Range(4.5f, isMega ? 11.5f : 8.5f);
                Instance.Emit(pos + Vector3.up * 0.85f, dir.normalized * speed, mesh, mat,
                    scale: Random.Range(0.36f, isMega ? 0.85f : 0.64f),
                    lifetime: Random.Range(0.55f, 0.95f),
                    gravity: 17f,
                    bounce: true);
            }

            if (isMega)
            {
                Material goldSpark = MaterialPalette.Get(
                    new Color(1.00f, 0.86f, 0.24f), 0.92f, 0.60f, new Color(1.50f, 1.15f, 0.20f));
                for (int i = 0; i < 8; i++)
                {
                    Vector3 dir = Random.onUnitSphere;
                    dir.y = Mathf.Abs(dir.y) + 0.65f;
                    Instance.Emit(pos + Vector3.up * 1.0f, dir.normalized * Random.Range(5f, 10f),
                        ProceduralMeshKit.GetCrystalMesh(), goldSpark,
                        scale: Random.Range(0.32f, 0.55f),
                        lifetime: Random.Range(0.45f, 0.78f),
                        gravity: 9f,
                        bounce: false);
                }
            }
        }

        public static void SpawnShredderSparks(Vector3 pos, ResourceType type, bool isCrit, bool isOverclock)
        {
            if (Instance == null) return;
            var (mesh, chipMat) = BreakSurface(type, .35f, .20f, 1f, shredder: true);
            int chipCount = isCrit ? 7 : 3;

            for (int i = 0; i < chipCount; i++)
            {
                Vector3 vel = new(Random.Range(-2.6f, 2.6f), Random.Range(3.2f, 6.2f), Random.Range(-2.6f, 2.6f));
                Instance.Emit(pos, vel, mesh, chipMat,
                    scale: Random.Range(0.18f, 0.34f),
                    lifetime: Random.Range(0.32f, 0.55f),
                    gravity: 15f,
                    bounce: false);
            }

            if (isCrit || isOverclock)
            {
                Color sparkCol = isCrit ? new Color(1.00f, 0.88f, 0.25f) : new Color(1.00f, 0.52f, 0.14f);
                Material sparkMat = MaterialPalette.Get(sparkCol, 0.95f, 0.20f, sparkCol * 1.6f);
                int sparks = isCrit ? 6 : 3;
                for (int i = 0; i < sparks; i++)
                {
                    Vector3 vel = new(Random.Range(-3.4f, 3.4f), Random.Range(4.0f, 7.6f), Random.Range(-3.4f, 3.4f));
                    Instance.Emit(pos, vel, ProceduralMeshKit.GetCrystalMesh(), sparkMat,
                        scale: Random.Range(0.16f, 0.28f),
                        lifetime: Random.Range(0.28f, 0.48f),
                        gravity: 11f,
                        bounce: false);
                }
            }
        }

        public static void SpawnLaserSparks(Vector3 pos, Color color)
        {
            if (Instance == null) return;
            Material mat = MaterialPalette.Get(color, 0.92f, 0.20f, color * 1.45f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 vel = new(Random.Range(-2.4f, 2.4f), Random.Range(2.2f, 4.8f), Random.Range(-2.4f, 2.4f));
                Instance.Emit(pos, vel, ProceduralMeshKit.GetCrystalMesh(), mat,
                    scale: Random.Range(0.15f, 0.26f),
                    lifetime: Random.Range(0.22f, 0.38f),
                    gravity: 12f,
                    bounce: false);
            }
        }

        public static void SpawnFurnaceEmbers(Vector3 pos)
        {
            if (Instance == null) return;
            Material mat = MaterialPalette.Get(new Color(1.00f, 0.58f, 0.14f), 0.90f, 0.20f, new Color(1.60f, 0.72f, 0.12f));
            for (int i = 0; i < 9; i++)
            {
                Vector3 vel = new(Random.Range(-1.8f, 1.8f), Random.Range(3.2f, 6.2f), Random.Range(-1.8f, 1.8f));
                Instance.Emit(pos, vel, ProceduralMeshKit.GetCrystalMesh(), mat,
                    scale: Random.Range(0.18f, 0.36f),
                    lifetime: Random.Range(0.55f, 0.95f),
                    gravity: 3.5f,
                    bounce: false);
            }
        }

        public static void SpawnTeleportBurst(Vector3 pos, Color color)
        {
            if (Instance == null) return;
            Material mat = MaterialPalette.Get(color, 0.95f, 0.25f, color * 1.45f);
            for (int i = 0; i < 14; i++)
            {
                float angle = (i / 14f) * Mathf.PI * 2f;
                Vector3 vel = new(Mathf.Cos(angle) * 4.5f, Random.Range(2.4f, 5.8f), Mathf.Sin(angle) * 4.5f);
                Instance.Emit(pos + Vector3.up * 0.5f, vel, ProceduralMeshKit.GetCrystalMesh(), mat,
                    scale: Random.Range(0.22f, 0.42f),
                    lifetime: Random.Range(0.45f, 0.75f),
                    gravity: 6f,
                    bounce: false);
            }
        }

        private static (Mesh mesh, Material mat) BreakSurface(ResourceType type, float gloss, float metal,
            float glow, bool shredder = false)
        {
            if (ForestArtStyle.Detailed) return OreDepositArt.Fracture(type);
            var resource = ResourceCatalog.Get(type);
            bool crystal = !shredder && (type == ResourceType.Crystal || type == ResourceType.CoreMatter);
            var mesh = crystal ? ProceduralMeshKit.GetCrystalMesh() : ProceduralMeshKit.GetOreNuggetMesh();
            return (mesh, MaterialPalette.Get(resource.PrimaryColor, gloss, metal, resource.EmissionColor * glow));
        }

        private void Emit(Vector3 pos, Vector3 velocity, Mesh mesh, Material mat, float scale, float lifetime, float gravity, bool bounce)
        {
            if (_active.Count >= MaxActiveParticles)
                return;

            var slot = _pool.Count > 0 ? _pool.Dequeue() : CreateSlot(mesh);
            slot.Filter.sharedMesh = mesh;
            slot.Renderer.sharedMaterial = mat;
            slot.Transform.position = pos;
            slot.Transform.rotation = Random.rotation;
            slot.Transform.localScale = Vector3.one * scale;
            slot.Velocity = velocity;
            slot.SpinDeg = new Vector3(Random.Range(-420f, 420f), Random.Range(-420f, 420f), Random.Range(-420f, 420f));
            slot.Gravity = gravity;
            slot.BaseScale = scale;
            slot.Elapsed = 0f;
            slot.Lifetime = Mathf.Max(0.12f, lifetime);
            slot.Bounce = bounce;
            if (WorkshopUI.ReducedMotion)
            {
                slot.Velocity *= .45f;
                slot.SpinDeg *= .18f;
                slot.Lifetime *= .68f;
                slot.Bounce = false;
            }
            slot.Transform.gameObject.SetActive(true);
            _active.Add(slot);
        }

        private void LateUpdate()
        {
            if (_active.Count == 0) return;

            float dt = Time.deltaTime;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var p = _active[i];
                p.Elapsed += dt;
                if (p.Elapsed >= p.Lifetime || p.Transform == null)
                {
                    if (p.Transform != null)
                        p.Transform.gameObject.SetActive(false);
                    _pool.Enqueue(p);
                    _active.RemoveAt(i);
                    continue;
                }

                p.Velocity.y -= p.Gravity * dt;
                Vector3 pos = p.Transform.position + p.Velocity * dt;
                if (p.Bounce && pos.y < 0.08f)
                {
                    pos.y = 0.08f;
                    p.Velocity.y = Mathf.Abs(p.Velocity.y) * 0.38f;
                    p.Velocity.x *= 0.72f;
                    p.Velocity.z *= 0.72f;
                }

                p.Transform.position = pos;
                p.Transform.Rotate(p.SpinDeg * dt, Space.Self);

                float t = p.Elapsed / p.Lifetime;
                float scaleFactor = t > 0.62f ? Mathf.Lerp(1f, 0f, (t - 0.62f) / 0.38f) : 1f;
                p.Transform.localScale = Vector3.one * (p.BaseScale * scaleFactor);

                _active[i] = p;
            }
        }
    }
}
