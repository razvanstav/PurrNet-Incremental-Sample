using System;
using System.Collections.Generic;
using PurrNet;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ProgressiveSample
{
    public class BaseMineable : NetworkIdentity, IMineable
    {
        [Header("Health")]
        [SerializeField] private int _maxHealth = 10;

        [Header("Resource Settings")]
        [SerializeField] private ResourceType _resourceType = ResourceType.Wood;
        [SerializeField] private int _requiredPiercingTier = 1;
        [SerializeField] private double _yieldMultiplier = 1.0;

        [Header("Drops")]
        [SerializeField] private Loot _dropPrefab;
        [SerializeField] private float _dropSpawnRadius = 0.5f;

        [Header("Hit Feedback")]
        [SerializeField] private float _flashIntensity = 0.5f;
        [SerializeField] private float _flashDuration = 0.1f;
        [SerializeField] private Renderer[] _renderers;

        [Header("Audio")]
        [SerializeField] private List<AudioClip> _hitSounds;

        private SyncVar<int> _health = new(ownerAuth: true);
        private int _localHealth;
        private readonly List<Material> _materials = new();
        private readonly List<Color> _originalColors = new();
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static Loot _cachedDefaultLootPrefab;
        private static List<AudioClip> _cachedDefaultHitSounds;
        private bool _isDead;
        private bool _materialsCached;

        public static Loot DefaultLootPrefab => _cachedDefaultLootPrefab;
        public Loot dropPrefab => _dropPrefab;
        public List<AudioClip> hitSounds => _hitSounds;
        public ResourceType resourceType => _resourceType;
        public int maxHealth => _maxHealth;
        public int currentHealth => isSpawned ? _health.value : _localHealth;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            _cachedDefaultLootPrefab = null;
            _cachedDefaultHitSounds = null;
        }

        public static void RegisterDefaultTemplates(Loot lootPrefab, List<AudioClip> hitSounds)
        {
            if (lootPrefab != null && _cachedDefaultLootPrefab == null)
                _cachedDefaultLootPrefab = lootPrefab;
            if (hitSounds != null && hitSounds.Count > 0 && (_cachedDefaultHitSounds == null || _cachedDefaultHitSounds.Count == 0))
                _cachedDefaultHitSounds = new List<AudioClip>(hitSounds);
        }

        private void Awake()
        {
            RegisterDefaultTemplates(_dropPrefab, _hitSounds);
            _localHealth = _maxHealth;

            if (_renderers == null || _renderers.Length == 0)
                _renderers = GetComponentsInChildren<Renderer>();

            CacheMaterials();
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            _isDead = false;
            _localHealth = _maxHealth;
            if (isServer)
                _health.value = _maxHealth;
        }

        protected override void OnPoolReset()
        {
            base.OnPoolReset();
            _isDead = false;
            _localHealth = _maxHealth;
            transform.TweenKill();
            RestoreMaterialColors();
            if (isServer)
                _health.value = _maxHealth;
        }

        protected override void OnDespawned()
        {
            base.OnDespawned();
            transform.TweenKill();
            if (InstanceHandler.TryGetInstance(out ResourceSpawner spawner))
                spawner.OnResourceHarvested(gameObject);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            DestroyCachedMaterials();
        }

        public void ConfigureNode(ResourceType type, int maxHp, int piercingTier, double yieldMult, Loot dropTemplate = null)
        {
            _isDead = false;
            _resourceType = type;
            _maxHealth = Mathf.Max(1, maxHp);
            _localHealth = _maxHealth;
            _requiredPiercingTier = Mathf.Max(1, piercingTier);
            _yieldMultiplier = Math.Max(0.1, yieldMult);
            if (dropTemplate != null)
                _dropPrefab = dropTemplate;
            else if (_dropPrefab == null)
                _dropPrefab = _cachedDefaultLootPrefab;

            if ((_hitSounds == null || _hitSounds.Count == 0) && _cachedDefaultHitSounds != null)
                _hitSounds = new List<AudioClip>(_cachedDefaultHitSounds);

            if (isSpawned && isServer)
                _health.value = _maxHealth;

            _renderers = GetComponentsInChildren<Renderer>();
            CacheMaterials(forceRebuild: true);
        }

        private void CacheMaterials(bool forceRebuild = false)
        {
            if (_materialsCached && !forceRebuild) return;
            if (forceRebuild)
                DestroyCachedMaterials();

            _materials.Clear();
            _originalColors.Clear();
            _materialsCached = true;

            if (_renderers == null) return;
            for (var i = 0; i < _renderers.Length; i++)
            {
                var renderer = _renderers[i];
                if (renderer == null) continue;
                foreach (var mat in renderer.materials)
                {
                    _materials.Add(mat);
                    _originalColors.Add(mat.HasProperty(EmissionColor) ? mat.GetColor(EmissionColor) : Color.black);
                }
            }
        }

        private void RestoreMaterialColors()
        {
            for (int i = 0; i < _materials.Count && i < _originalColors.Count; i++)
            {
                var mat = _materials[i];
                if (mat == null || !mat.HasProperty(EmissionColor)) continue;
                mat.TweenKill();
                mat.SetColor(EmissionColor, _originalColors[i]);
            }
        }

        private void DestroyCachedMaterials()
        {
            for (int i = 0; i < _materials.Count; i++)
            {
                var mat = _materials[i];
                if (mat == null) continue;
                mat.TweenKill();
                Destroy(mat);
            }
            _materials.Clear();
            _originalColors.Clear();
            _materialsCached = false;
        }

        private void OnEnable()
        {
            _health.onChangedWithOld += OnHealthChanged;
        }

        private void OnDisable()
        {
            _health.onChangedWithOld -= OnHealthChanged;
        }

        public void OnDashHit(PlayerDash dash)
        {
            ApplyDamage(dash.damage);
        }

        public void ApplyDamage(int rawDamage)
        {
            if (_isDead) return;

            if (InstanceHandler.TryGetInstance(out NetworkAudioHelper helper))
                helper.PlayRandom(_hitSounds, transform.position);

            if (isSpawned)
                GiveOwnership(localPlayer);

            int effectiveDamage = rawDamage;
            bool resisted = PlayerUpgrades.PiercingTier < _requiredPiercingTier;
            if (resisted)
            {
                effectiveDamage = Mathf.Max(1, Mathf.RoundToInt(rawDamage * 0.10f));
                FloatingTextManager.Spawn(
                    transform.position + Vector3.up * 1.4f,
                    $"DURITATE! -{effectiveDamage} (Cere Penetrare {_requiredPiercingTier})",
                    new Color(0.8f, 0.8f, 0.85f),
                    0.85f,
                    0.95f);
            }
            else
            {
                FloatingTextManager.Spawn(
                    transform.position + Vector3.up * 1.35f,
                    $"-{effectiveDamage}",
                    new Color(1f, 0.92f, 0.7f),
                    0.85f,
                    0.65f);
            }

            if (isSpawned)
            {
                _health.value -= effectiveDamage;
                if (_health.value <= 0)
                    Die();
            }
            else
            {
                // Procedural Ring 2-6 nodes are local/non-networked; track HP locally so PurrNet SyncVar never blocks writes
                _localHealth -= effectiveDamage;
                PlayHitFeedback();
                if (_localHealth <= 0)
                    Die();
            }
        }

        [ContextMenu("Instant die"), PurrButton]
        private void Die()
        {
            if (_isDead) return;
            _isDead = true;

            if (InstanceHandler.TryGetInstance(out ResourceSpawner spawner))
                spawner.OnResourceHarvested(gameObject);

            SpawnCompressedDrops();
            Destroy(gameObject);
        }

        private void SpawnCompressedDrops()
        {
            Loot template = _dropPrefab != null ? _dropPrefab : _cachedDefaultLootPrefab;
            if (template == null) return;

            double totalYield = Math.Max(1.0, Math.Round(PlayerUpgrades.WoodPerTree * _yieldMultiplier));
            var tiers = ResourceCatalog.CompressionTierMultipliers;

            // Find the lowest base tier that keeps physical spawned objects <= 12 per node
            int minTier = 0;
            while (minTier < tiers.Length - 1 && (totalYield / tiers[minTier]) > 12.0)
                minTier++;

            double remaining = totalYield;
            int spawnedObjects = 0;
            const int maxPhysicalDrops = 14;

            // Peel off one tier above minTier first so mixed bronze/gold explosions look dynamic and varied!
            int startTier = Mathf.Min(minTier + 1, tiers.Length - 1);
            for (int t = startTier; t >= minTier && remaining >= 0.5 && spawnedObjects < maxPhysicalDrops; t--)
            {
                double unitVal = tiers[t];
                if (t > minTier)
                {
                    int highCount = Mathf.Min(4, (int)Math.Floor(remaining / unitVal));
                    for (int k = 0; k < highCount && spawnedObjects < maxPhysicalDrops; k++)
                    {
                        SpawnSingleLoot(template, unitVal, t);
                        remaining -= unitVal;
                        spawnedObjects++;
                    }
                }
                else
                {
                    int baseCount = Mathf.Clamp((int)Math.Floor(remaining / unitVal), 0, maxPhysicalDrops - spawnedObjects);
                    for (int k = 0; k < baseCount; k++)
                    {
                        bool isLast = (k == baseCount - 1);
                        double stack = isLast ? Math.Max(unitVal, remaining) : unitVal;
                        SpawnSingleLoot(template, stack, t);
                        remaining -= stack;
                        spawnedObjects++;
                    }
                }
            }

            if (remaining >= 0.5)
            {
                int remTier = 0;
                for (int t = tiers.Length - 1; t >= 0; t--)
                {
                    if (remaining >= tiers[t])
                    {
                        remTier = t;
                        break;
                    }
                }
                SpawnSingleLoot(template, remaining, remTier);
            }
            else if (spawnedObjects == 0 && totalYield > 0.0)
            {
                SpawnSingleLoot(template, totalYield, minTier);
            }
        }

        private void SpawnSingleLoot(Loot template, double stackAmount, int tier)
        {
            Vector3 offset = Random.insideUnitSphere * _dropSpawnRadius;
            offset.y = Mathf.Abs(offset.y) + 0.15f;

            Vector3 spawnPos = transform.position + offset;
            Loot loot = Instantiate(template, spawnPos, Random.rotation);
            loot.ConfigureStack(_resourceType, stackAmount, tier);
            loot.PopRandom();
        }

        private void OnHealthChanged(int oldValue, int newValue)
        {
            if (oldValue <= newValue)
                return;

            PlayHitFeedback();
        }

        private void PlayHitFeedback()
        {
            transform.TweenComplete();
            transform.TweenPunchScale(Vector3.one * 0.2f, 0.2f);
            FlashMaterials();
        }

        private void FlashMaterials()
        {
            for (int i = 0; i < _materials.Count; i++)
            {
                var mat = _materials[i];
                if (mat == null || !mat.HasProperty(EmissionColor)) continue;

                var original = _originalColors[i];
                mat.EnableKeyword("_EMISSION");
                Color flashColor = Color.white * _flashIntensity;

                mat.TweenKill();
                mat.SetColor(EmissionColor, flashColor);
                mat.TweenColor(original, EmissionColor, _flashDuration);
            }
        }
    }
}
