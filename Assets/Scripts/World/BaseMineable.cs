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
        private int _bonusMeteorJcReward;

        public static Loot DefaultLootPrefab => _cachedDefaultLootPrefab;
        public Loot dropPrefab => _dropPrefab;
        public List<AudioClip> hitSounds => _hitSounds;
        public ResourceType resourceType => _resourceType;
        public int maxHealth => _maxHealth;
        public int currentHealth => _localHealth;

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
            if (!_isDead && InstanceHandler.TryGetInstance(out ResourceSpawner spawner))
                spawner.OnResourceHarvested(gameObject);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            DestroyCachedMaterials();
        }

        public void ConfigureNode(
            ResourceType type,
            int maxHp,
            int piercingTier,
            double yieldMult,
            Loot dropTemplate = null,
            int bonusMeteorJcReward = 0)
        {
            _isDead = false;
            _bonusMeteorJcReward = Mathf.Max(0, bonusMeteorJcReward);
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
            _materialsCached = false;
        }

        private void CacheMaterials()
        {
            if (_materialsCached) return;
            _materialsCached = true;

            if (_renderers == null) return;
            for (var i = 0; i < _renderers.Length; i++)
            {
                var renderer = _renderers[i];
                if (renderer == null) continue;
                foreach (var mat in renderer.materials)
                {
                    if (mat == null || _materials.Contains(mat)) continue;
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
            if (WorldEventManager.Instance != null)
                WorldEventManager.Instance.RegisterDashHit();
            ApplyDamage(dash.damage, dash);
        }

        public void ApplyDamage(int rawDamage) => ApplyDamage(rawDamage, null);

        public void ApplyDamage(int rawDamage, PlayerDash source)
        {
            if (_isDead) return;
            if (_resourceType == ResourceType.CoreMatter && CoreExpedition.Instance != null &&
                (!CoreExpedition.Instance.Open || PlayerUpgrades.PiercingTier < 6))
            {
                FloatingTextManager.Spawn(transform.position + Vector3.up,
                    "Miezul cere Penetrare VI", new Color(.8f, .6f, 1f));
                return;
            }
            if (_resourceType == ResourceType.Meteorite &&
                CrystalExpedition.Instance != null && !CrystalExpedition.Instance.MeteoriteUnlocked)
            {
                FloatingTextManager.Spawn(transform.position + Vector3.up, "Doboară Hidra Prismatică pentru meteorit", Color.cyan);
                return;
            }
            if (_resourceType == ResourceType.Gold && CopperExpedition.Instance != null && !CopperExpedition.Instance.GoldUnlocked)
            {
                FloatingTextManager.Spawn(transform.position + Vector3.up * 1.4f,
                    "Deschide Monolitul de Cupru ca să extragi aur", new Color(1f, 0.79f, 0.30f));
                return;
            }
            if (_resourceType == ResourceType.Crystal && GoldExpedition.Instance != null && !GoldExpedition.Instance.CrystalUnlocked)
            {
                FloatingTextManager.Spawn(transform.position + Vector3.up, "Deschide Obeliscul Aurifer pentru cristal", Color.cyan);
                return;
            }
            // Copper deposits can appear on the forest side of the blended biome boundary.
            if (_resourceType == ResourceType.Copper && ForestExpedition.Instance != null &&
                !ForestExpedition.Instance.CopperUnlocked)
            {
                FloatingTextManager.Spawn(transform.position + Vector3.up * 1.4f,
                    "Doboară Colosul ca să extragi cupru", new Color(0.95f, 0.72f, 0.38f));
                return;
            }

            if (_resourceType == ResourceType.Wood && InstanceHandler.TryGetInstance(out NetworkAudioHelper helper))
                helper.PlayRandom(_hitSounds, transform.position);
            else
                ProceduralAudioBank.PlayMaterialHit(_resourceType);

            WorldVfxManager.SpawnHitBurst(transform.position, _resourceType, count: 6);
            PlayerCamera.TriggerShake(0.08f, 0.11f);

            if (isSpawned)
                GiveOwnership(localPlayer);

            int effectiveDamage = Mathf.Max(1, rawDamage);
            bool resisted = PlayerUpgrades.PiercingTier < _requiredPiercingTier;
            if (resisted)
                effectiveDamage = Mathf.Max(1, Mathf.RoundToInt(rawDamage * 0.10f));

            // Always decrement local HP so solo/host damage is never blocked by PurrNet SyncVar ownership timing
            if (_localHealth <= 0)
                _localHealth = _maxHealth;
            _localHealth -= effectiveDamage;
            int remainingHp = Mathf.Max(0, _localHealth);

            if (resisted)
            {
                FloatingTextManager.Spawn(
                    transform.position + Vector3.up * 1.4f,
                    $"DURITATE! -{effectiveDamage} ({remainingHp}/{_maxHealth}) • Cere Penetrare {_requiredPiercingTier}",
                    new Color(0.85f, 0.85f, 0.90f),
                    0.85f,
                    0.95f);
            }
            else
            {
                string label = remainingHp > 0
                    ? $"-{effectiveDamage} ({remainingHp}/{_maxHealth})"
                    : $"-{effectiveDamage}!";
                Color dmgColor = remainingHp > 0
                    ? new Color(1f, 0.92f, 0.7f)
                    : new Color(0.55f, 1f, 0.65f);
                FloatingTextManager.Spawn(
                    transform.position + Vector3.up * 1.35f,
                    label,
                    dmgColor,
                    remainingHp > 0 ? 0.85f : 1.0f,
                    0.70f);
            }

            if (isSpawned)
            {
                int prevSynced = _health.value;
                _health.value = remainingHp;
                // If SyncVar rejected/deferred the write on this frame, still play local hit punch & flash
                if (_health.value == prevSynced)
                    PlayHitFeedback();
            }
            else
            {
                PlayHitFeedback();
            }

            if (_localHealth <= 0)
            {
                if (_resourceType == ResourceType.Wood && _bonusMeteorJcReward == 0 && source != null)
                    ForestExpedition.Instance?.CollectResin(source, transform.position, transform.localScale.x >= 1.75f);
                Die();
            }
        }

        [ContextMenu("Instant die"), PurrButton]
        private void Die()
        {
            if (_isDead) return;
            _isDead = true;

            bool isMegaOrMeteor = _bonusMeteorJcReward > 0 || transform.localScale.x >= 1.75f;
            WorldVfxManager.SpawnShatterBurst(transform.position, _resourceType, isMegaOrMeteor);
            ProceduralAudioBank.PlayNodeShatter(isMegaOrMeteor);
            PlayerCamera.TriggerShake(isMegaOrMeteor ? 0.30f : 0.14f, isMegaOrMeteor ? 0.26f : 0.14f);

            if (_bonusMeteorJcReward > 0 && WorldEventManager.Instance != null)
                WorldEventManager.Instance.NotifyBonusMeteorDestroyed(transform.position, _bonusMeteorJcReward);

            if (ContractManager.Instance != null)
                ContractManager.Instance.NotifyNodeHarvested(_bonusMeteorJcReward > 0);

            if (InstanceHandler.TryGetInstance(out ResourceSpawner spawner))
                spawner.OnResourceHarvested(gameObject);

            SpawnCompressedDrops();
            Destroy(gameObject);
        }

        /// <summary>
        /// Allows autonomous Harvest Drones to visibly pulse and cleanly harvest real world nodes
        /// without spawning duplicate ground drops (the drone beams cargo straight into its pod).
        /// </summary>
        public void PlayDroneLaserHitFeedback()
        {
            if (_isDead) return;
            PlayHitFeedback();
        }

        public void HarvestByDrone()
        {
            if (_isDead) return;
            _isDead = true;

            bool isMega = transform.localScale.x >= 1.75f;
            WorldVfxManager.SpawnShatterBurst(transform.position, _resourceType, isMega);

            if (InstanceHandler.TryGetInstance(out ResourceSpawner spawner))
                spawner.OnResourceHarvested(gameObject);

            Destroy(gameObject);
        }

        private void SpawnCompressedDrops()
        {
            Loot template = _dropPrefab != null ? _dropPrefab : _cachedDefaultLootPrefab;
            if (template == null) return;

            double comboMult = WorldEventManager.Instance != null ? WorldEventManager.Instance.ComboYieldMultiplier : 1.0;
            double harvest = PlayerUpgrades.WoodPerTree * _yieldMultiplier * comboMult;
            double totalYield = Math.Max(1.0, Math.Round(harvest));
            if (EconomyManager.RoutesToCapacitorPress(_resourceType))
            {
                totalYield = Math.Max(EconomyManager.CrystalPerCapacitor, Math.Round(harvest / 52));
                if (totalYield <= EconomyManager.CrystalPerCapacitor)
                {
                    SpawnSingleLoot(template, totalYield, 0);
                    return;
                }
            }
            if (_resourceType == ResourceType.Gold && EconomyManager.RoutesToGoldMint(_resourceType))
            {
                totalYield = Math.Max(2, Math.Round(harvest / 30));
                if (totalYield <= EconomyManager.GoldPerIngot)
                {
                    SpawnSingleLoot(template, totalYield, 0);
                    return;
                }
            }
            if (_resourceType == ResourceType.Copper)
            {
                // A vein yields a few ore chunks. Even a six-slot starter bag can carry the relay's first shipment.
                totalYield = Math.Max(4.0, Math.Round(harvest / 18.0));
                if (totalYield <= AlloyRefineryController.CopperPerCoil)
                {
                    SpawnSingleLoot(template, totalYield, 0);
                    return;
                }
            }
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
            CacheMaterials();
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
