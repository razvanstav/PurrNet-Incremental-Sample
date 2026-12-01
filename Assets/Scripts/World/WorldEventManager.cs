using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ProgressiveSample
{
    /// <summary>
    /// Phase 5 active gameplay director:
    /// 1) Dash Combo Tracker: chaining hits within 4.5s builds up to x2.0 harvest yield!
    /// 2) Golden Supply Meteor: periodically drops a glowing sky-beacon meteor in an unlocked ring
    ///    that bursts into high-tier loot + guaranteed Research Tokens (JC) when smashed.
    /// </summary>
    public class WorldEventManager : MonoBehaviour
    {
        public static WorldEventManager Instance { get; private set; }

        // Dash Combo state
        private const float ComboDurationSeconds = 4.5f;
        private const int MaxComboStacks = 10;
        private int _comboCount;
        private float _comboTimer;

        // Golden Meteor event state
        private const float FirstMeteorDelay = 35f;
        private const float MeteorIntervalSeconds = 75f;
        private const float MeteorLifetimeSeconds = 55f;
        private float _nextMeteorTimer = FirstMeteorDelay;
        private float _activeMeteorTimer;
        private GameObject _activeMeteor;
        private Transform _meteorHalo;
        private Material _beamMat;
        private Vector3 _activeMeteorPos;

        public int ComboCount => _comboTimer > 0f ? _comboCount : 0;
        public float ComboTimeNormalized => _comboTimer > 0f ? Mathf.Clamp01(_comboTimer / ComboDurationSeconds) : 0f;
        public double ComboYieldMultiplier => 1.0 + ComboCount * 0.10; // x1.0 .. x2.0

        public bool HasActiveMeteor => _activeMeteor != null;
        public Vector3 ActiveMeteorPosition => _activeMeteorPos;
        public float ActiveMeteorSecondsLeft => Mathf.Max(0f, _activeMeteorTimer);

        public event Action<Vector3> OnGoldenMeteorSpawned;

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
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            DespawnActiveMeteor();
            if (_beamMat != null)
            {
                Destroy(_beamMat);
                _beamMat = null;
            }
        }

        public void ResetForPrestige()
        {
            _comboCount = 0;
            _comboTimer = 0f;
            DespawnActiveMeteor();
            _nextMeteorTimer = FirstMeteorDelay;
        }

        public void RegisterDashHit()
        {
            _comboCount = Mathf.Clamp(_comboCount + 1, 1, MaxComboStacks);
            _comboTimer = ComboDurationSeconds;
        }

        public void NotifyBonusMeteorDestroyed(Vector3 worldPos, int jcReward)
        {
            if (EconomyManager.Instance != null && jcReward > 0)
                EconomyManager.Instance.AddResearchTokens(jcReward);

            FloatingTextManager.Spawn(
                worldPos + Vector3.up * 2.1f,
                $"★ METEORIT DISTRUS! +{jcReward} JC",
                new Color(1.00f, 0.86f, 0.22f),
                1.30f,
                1.75f);

            _activeMeteor = null;
            _meteorHalo = null;
            _activeMeteorTimer = 0f;
            _nextMeteorTimer = MeteorIntervalSeconds;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_comboTimer > 0f)
            {
                _comboTimer -= dt;
                if (_comboTimer <= 0f)
                {
                    _comboTimer = 0f;
                    _comboCount = 0;
                }
            }

            if (_activeMeteor != null)
            {
                _activeMeteorTimer -= dt;
                if (_meteorHalo != null && !WorkshopUI.ReducedMotion)
                {
                    if (ForestArtStyle.Detailed)
                    {
                        float t = MeteorLifetimeSeconds - _activeMeteorTimer;
                        _meteorHalo.localRotation = Quaternion.Euler(0, t * 38f, 12f * Mathf.Sin(t * 1.4f));
                        _meteorHalo.localPosition = Vector3.up * (1.13f + .12f * Mathf.Sin(t * 2.2f));
                    }
                    else _meteorHalo.Rotate(0f, 95f * dt, 30f * dt, Space.Self);
                }

                if (_activeMeteorTimer <= 0f)
                {
                    DespawnActiveMeteor();
                    _nextMeteorTimer = MeteorIntervalSeconds;
                }
            }
            else
            {
                _nextMeteorTimer -= dt;
                if (_nextMeteorTimer <= 0f)
                {
                    SpawnGoldenMeteor();
                }
            }
        }

        private void SpawnGoldenMeteor()
        {
            int tier = Mathf.Clamp(PlayerUpgrades.PiercingTier, 1, BiomeRingCatalog.RingCount);
            var ring = BiomeRingCatalog.GetByIndex(tier - 1);

            Vector3 center = MegaShredderController.Instance != null
                ? MegaShredderController.Instance.transform.position
                : Vector3.zero;
            center.y = 0f;

            // Spawn conveniently 18-32m from the player (always outside Base's 14m exclusion zone)
            // so the Golden Meteor is always an exciting, reachable dash away in any ring!
            Vector3 anchor = PlayerSuck.LocalInstance != null
                ? new Vector3(PlayerSuck.LocalInstance.transform.position.x, 0f, PlayerSuck.LocalInstance.transform.position.z)
                : center;

            _activeMeteorPos = center + new Vector3(22f, 0f, 0f);
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float dist = Random.Range(18f, 32f);
                float angle = Random.Range(0f, Mathf.PI * 2f);
                Vector3 candidate = anchor + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                float maxMeteorR = Mathf.Min(BiomeRingCatalog.WorldOuterRadius, BiomeRingCatalog.AccessibleRadius) - 12f;
                float sqrFromCenter = (candidate - center).sqrMagnitude;
                if (sqrFromCenter >= 14f * 14f && sqrFromCenter <= maxMeteorR * maxMeteorR)
                {
                    _activeMeteorPos = candidate;
                    break;
                }
            }

            int resourceLayer = ProceduralNodeFactory.ResolveResourceLayer();
            var root = new GameObject("GoldenSupplyMeteor");
            root.layer = resourceLayer;
            root.transform.position = _activeMeteorPos;

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 1.05f;
            col.height = 2.6f;
            col.center = new Vector3(0f, 1.1f, 0f);

            if (ForestArtStyle.Detailed)
            {
                _meteorHalo = OreDepositArt.AttachSupplyMeteor(root.transform, resourceLayer);
                _meteorHalo.localPosition = Vector3.up * 1.13f;
            }
            else
            {
                BuildClassicMeteor(root.transform, resourceLayer);
            }

            var skyColor = new Color(1.40f, 1.05f, 0.20f);
            if (_beamMat == null)
                _beamMat = MaterialPalette.CreateDynamic(new Color(1f, .86f, .24f), .95f, .10f, skyColor);
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "SkyBeaconBeam";
            Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = new Vector3(0f, 14f, 0f);
            beam.transform.localScale = new Vector3(0.24f, 14f, 0.24f);
            var beamMr = beam.GetComponent<MeshRenderer>();
            beamMr.sharedMaterial = _beamMat;
            beamMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Scale HP so 2-3 dashes at current player power cleanly shatter it
            int hp = Mathf.Max(10, Mathf.RoundToInt(PlayerUpgrades.Damage * 2.5f));
            int jcReward = Mathf.Clamp(1 + tier / 2, 2, 4);

            var mineable = root.AddComponent<BaseMineable>();
            mineable.ConfigureNode(
                ring.ResourceType,
                hp,
                piercingTier: 1,
                yieldMult: ring.YieldMultiplier * 3.5,
                dropTemplate: BaseMineable.DefaultLootPrefab,
                bonusMeteorJcReward: jcReward);

            _activeMeteor = root;
            _activeMeteorTimer = MeteorLifetimeSeconds;

            FloatingTextManager.Spawn(
                _activeMeteorPos + Vector3.up * 2.8f,
                "★ METEORIT DE AUR!",
                new Color(1.00f, 0.88f, 0.24f),
                1.25f,
                1.8f);

            OnGoldenMeteorSpawned?.Invoke(_activeMeteorPos);
        }

        private void BuildClassicMeteor(Transform root, int resourceLayer)
        {
            var goldMat = MaterialPalette.Get(
                new Color(1.00f, 0.84f, 0.18f),
                0.85f,
                0.88f,
                new Color(0.95f, 0.65f, 0.08f));
            var coreMat = MaterialPalette.Get(
                new Color(1.00f, 0.96f, 0.65f),
                0.95f,
                0.40f,
                new Color(1.45f, 1.15f, 0.25f));

            AddPart("MeteorCore", root, ProceduralMeshKit.GetOreNuggetMesh(), goldMat,
                new Vector3(0f, 0.72f, 0f), Vector3.one * 1.45f, resourceLayer);
            AddPart("MeteorSpire", root, ProceduralMeshKit.GetCrystalMesh(), coreMat,
                new Vector3(0f, 0.45f, 0f), new Vector3(1.15f, 1.85f, 1.15f), resourceLayer);

            _meteorHalo = AddPart("MeteorHalo", root, ProceduralMeshKit.GetPylonHaloMesh(), coreMat,
                new Vector3(0f, 1.45f, 0f), Vector3.one * 1.25f, resourceLayer);
        }

        private void DespawnActiveMeteor()
        {
            if (_activeMeteor != null)
                Destroy(_activeMeteor);
            _activeMeteor = null;
            _meteorHalo = null;
            _activeMeteorTimer = 0f;
        }

        private static Transform AddPart(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale, int layer)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }
    }
}
