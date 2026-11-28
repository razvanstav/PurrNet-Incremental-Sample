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
        private Renderer[] _renderers;
        private readonly System.Collections.Generic.List<Material> _instancedMaterials = new();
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
            _renderers = GetComponentsInChildren<Renderer>(true);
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
        }

        private void CacheInstancedMaterials()
        {
            _instancedMaterials.Clear();
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null) continue;
                var mats = r.materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] != null)
                        _instancedMaterials.Add(mats[m]);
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
            if (_instancedMaterials.Count == 0)
                return;

            Color rim = ResourceCatalog.CompressionTierRimColors[
                Mathf.Clamp(_compressionTier, 0, ResourceCatalog.CompressionTierRimColors.Length - 1)];

            for (int i = 0; i < _instancedMaterials.Count; i++)
            {
                var mat = _instancedMaterials[i];
                if (mat == null) continue;
                MaterialPalette.SetEmission(mat, rim);
            }
        }

        public void DespawnLoot()
        {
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
