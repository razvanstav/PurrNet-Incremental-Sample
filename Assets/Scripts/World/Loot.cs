using PurrNet;
using UnityEngine;

namespace ProgressiveSample
{
    [RequireComponent(typeof(Rigidbody))]
    public class Loot : NetworkIdentity, ISuckable
    {
        [SerializeField] private float _popForce = 5f;
        [SerializeField] private float _popUpwardBias = 0.5f;
        [SerializeField] private float _torqueForce = 10f;

        private Rigidbody _rigidbody;
        private Vector3 _baseLocalScale = Vector3.one;
        private MeshFilter _specimen;
        private MeshRenderer _specimenRenderer;
        private Renderer[] _renderers;
        private MeshFilter[] _meshFilters;
        private Mesh[] _originalMeshes;
        private Vector3[] _originalMeshScales;
        private Vector3[] _originalMeshLocalPositions;
        private readonly System.Collections.Generic.List<Material> _instancedMaterials = new();
        private readonly System.Collections.Generic.List<Color> _originalAlbedos = new();
        private readonly System.Collections.Generic.List<Texture> _originalBaseMaps = new();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private ResourceType _resourceType = ResourceType.Wood;
        private double _stackAmount = 1.0;
        private int _compressionTier;

        public NetworkIdentity networkIdentity => this;
        public new Rigidbody rigidbody => _rigidbody;
        public ResourceType resourceType => _resourceType;
        public double stackAmount => _stackAmount;
        public int compressionTier => _compressionTier;
        public float weight => ResourceCatalog.Get(_resourceType).Weight;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _baseLocalScale = transform.localScale;
            if (ForestArtStyle.Detailed)
            {
                _specimen = GetComponentInChildren<MeshFilter>(true);
                if (_specimen) _specimenRenderer = _specimen.GetComponent<MeshRenderer>();
                if (_specimenRenderer)
                {
                    ApplyCompressionVisuals();
                    return;
                }
            }
            _renderers = GetComponentsInChildren<Renderer>(true);
            _meshFilters = GetComponentsInChildren<MeshFilter>(true);
            _originalMeshes = new Mesh[_meshFilters.Length];
            _originalMeshScales = new Vector3[_meshFilters.Length];
            _originalMeshLocalPositions = new Vector3[_meshFilters.Length];
            for (int i = 0; i < _meshFilters.Length; i++)
            {
                var mf = _meshFilters[i];
                _originalMeshes[i] = mf != null ? mf.sharedMesh : null;
                _originalMeshScales[i] = mf != null ? mf.transform.localScale : Vector3.one;
                _originalMeshLocalPositions[i] = mf != null ? mf.transform.localPosition : Vector3.zero;
            }
            CacheInstancedMaterials();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            for (int i = 0; i < _instancedMaterials.Count; i++)
            {
                if (_instancedMaterials[i] != null)
                    Destroy(_instancedMaterials[i]);
            }
            _instancedMaterials.Clear();
            _originalAlbedos.Clear();
            _originalBaseMaps.Clear();
        }

        private void CacheInstancedMaterials()
        {
            _instancedMaterials.Clear();
            _originalAlbedos.Clear();
            _originalBaseMaps.Clear();
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null) continue;
                var mats = r.materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null) continue;
                    _instancedMaterials.Add(mat);
                    Color orig = Color.white;
                    if (mat.HasProperty(BaseColorId)) orig = mat.GetColor(BaseColorId);
                    else if (mat.HasProperty(ColorId)) orig = mat.GetColor(ColorId);
                    _originalAlbedos.Add(orig);

                    Texture tex = null;
                    if (mat.HasProperty(BaseMapId)) tex = mat.GetTexture(BaseMapId);
                    else if (mat.HasProperty(MainTexId)) tex = mat.GetTexture(MainTexId);
                    _originalBaseMaps.Add(tex);
                }
            }
        }

        protected override void OnPoolReset()
        {
            gameObject.SetActive(true);
            _rigidbody.isKinematic = false;
            _rigidbody.useGravity = true;
            _rigidbody.linearVelocity = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;
            _resourceType = ResourceType.Wood;
            _stackAmount = 1.0;
            _compressionTier = 0;
            transform.localScale = _baseLocalScale;
            ApplyCompressionVisuals();
            ToggleColliders(true);
        }

        public void ConfigureStack(ResourceType type, double amount, int tier)
        {
            _resourceType = type;
            _stackAmount = System.Math.Max(0.1, amount);
            _compressionTier = Mathf.Clamp(tier, 0, ResourceCatalog.CompressionTierScales.Length - 1);

            float scaleMult = ResourceCatalog.CompressionTierScales[_compressionTier];
            transform.localScale = _baseLocalScale * scaleMult;

            if (_rigidbody != null)
                _rigidbody.mass = Mathf.Max(0.5f, ResourceCatalog.Get(_resourceType).Weight);

            ApplyCompressionVisuals();
        }

        private void ApplyCompressionVisuals()
        {
            if (_specimenRenderer)
            {
                _specimen.sharedMesh = OreDepositArt.CargoMesh(_resourceType);
                _specimenRenderer.sharedMaterial = OreDepositArt.CargoMaterial(_resourceType, _compressionTier);
                // Fit the uncompressed model to the original physical bundle. The root owns tier scale.
                if (_specimen.transform != transform)
                {
                    _specimen.transform.localPosition = Vector3.zero;
                    _specimen.transform.localRotation = Quaternion.identity;
                    _specimen.transform.localScale = _resourceType == ResourceType.Wood ?
                        new Vector3(.43f, .43f, .72f) : Vector3.one * .72f;
                }
                return;
            }
            // Swap mesh for non-wood rings (Copper/Meteorite nugget, Gold coin, Crystal/Core shard)
            if (_meshFilters != null && _originalMeshes != null)
            {
                Mesh overrideMesh = _resourceType switch
                {
                    ResourceType.Copper => ProceduralMeshKit.GetOreNuggetMesh(),
                    ResourceType.Gold => ProceduralMeshKit.GetCoinMesh(),
                    ResourceType.Crystal => ProceduralMeshKit.GetCrystalMesh(),
                    ResourceType.Meteorite => ProceduralMeshKit.GetOreNuggetMesh(),
                    ResourceType.CoreMatter => ProceduralMeshKit.GetCrystalMesh(),
                    _ => null
                };

                for (int i = 0; i < _meshFilters.Length; i++)
                {
                    var mf = _meshFilters[i];
                    if (mf == null) continue;
                    if (overrideMesh != null)
                    {
                        mf.sharedMesh = overrideMesh;
                        // Undo Loot-Tree's squashed Z=0.5 log scale & Y=-0.201 offset so nuggets/coins/crystals look symmetrical
                        mf.transform.localPosition = Vector3.zero;
                        mf.transform.localScale = _resourceType == ResourceType.Gold
                            ? Vector3.one * 1.15f
                            : Vector3.one * 0.88f;
                    }
                    else
                    {
                        mf.sharedMesh = _originalMeshes[i];
                        mf.transform.localPosition = _originalMeshLocalPositions[i];
                        mf.transform.localScale = _originalMeshScales[i];
                    }
                }
            }

            if (_instancedMaterials.Count == 0)
                return;

            Color rim = ResourceCatalog.CompressionTierRimColors[
                Mathf.Clamp(_compressionTier, 0, ResourceCatalog.CompressionTierRimColors.Length - 1)];
            var resInfo = ResourceCatalog.Get(_resourceType);
            bool isNonWood = _resourceType != ResourceType.Wood;

            for (int i = 0; i < _instancedMaterials.Count; i++)
            {
                var mat = _instancedMaterials[i];
                if (mat == null) continue;

                if (isNonWood)
                {
                    if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, null);
                    if (mat.HasProperty(MainTexId)) mat.SetTexture(MainTexId, null);
                    MaterialPalette.SetAlbedo(mat, resInfo.PrimaryColor);
                    Color combinedEmission = resInfo.EmissionColor + rim * 0.65f;
                    MaterialPalette.SetEmission(mat, combinedEmission);
                }
                else
                {
                    if (i < _originalBaseMaps.Count)
                    {
                        if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, _originalBaseMaps[i]);
                        if (mat.HasProperty(MainTexId)) mat.SetTexture(MainTexId, _originalBaseMaps[i]);
                    }
                    if (i < _originalAlbedos.Count)
                        MaterialPalette.SetAlbedo(mat, _originalAlbedos[i]);
                    MaterialPalette.SetEmission(mat, rim);
                }
            }
        }

        public void DespawnLoot()
        {
            // Destroy is deferred, so other collectors can still see this body during the current frame.
            if (_rigidbody != null) _rigidbody.isKinematic = true;
            ToggleColliders(false);
            if (isSpawned)
                Despawn();
            else
                Destroy(gameObject);
        }

        public void Pop(Vector3 origin)
        {
            Vector3 direction = (transform.position - origin).normalized;
            direction.y = Mathf.Abs(direction.y) + _popUpwardBias;
            direction.Normalize();

            _rigidbody.AddForce(direction * _popForce, ForceMode.VelocityChange);
            _rigidbody.AddTorque(Random.insideUnitSphere * _torqueForce, ForceMode.VelocityChange);
        }

        public void PopRandom()
        {
            Vector3 direction = Random.insideUnitSphere;
            direction.y = Mathf.Abs(direction.y) + _popUpwardBias;
            direction.Normalize();

            _rigidbody.AddForce(direction * _popForce, ForceMode.VelocityChange);
            _rigidbody.AddTorque(Random.insideUnitSphere * _torqueForce, ForceMode.VelocityChange);
        }

        public void ToggleColliders(bool toggle)
        {
            var colliders = GetComponentsInChildren<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = toggle;
            }
        }
    }
}
