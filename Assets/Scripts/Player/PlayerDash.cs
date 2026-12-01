using System.Collections.Generic;
using PurrNet;
using PurrNet.StateMachine;
using UnityEngine;

namespace ProgressiveSample
{
    public class PlayerDash : StateNode
    {
        [SerializeField] private float _dashDuration = 0.15f;
        [SerializeField] private float _cooldown = 1f;
        [SerializeField] private AnimationCurve _dashCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
        [SerializeField] private PlayerMovement _movementState;
        [SerializeField] private LayerMask _resourceLayer;
        [SerializeField] private int _dashingLayer;
        [SerializeField] private float _detectionRadius = 0.5f;
        [SerializeField] private Collider _collider;
        
        [Header("Visual Squish")]
        [SerializeField] private Transform _visuals;
        [SerializeField] private Vector3 _squishScale = new Vector3(0.7f, 0.7f, 1.3f);
        [SerializeField] private AnimationCurve _squishCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Audio")] 
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private List<AudioClip> _dashSounds = new();

        private Rigidbody _rb;
        private float _dashTimer;
        private int _originalLayer;
        private readonly HashSet<IMineable> _hitResources = new();
        private readonly List<(BaseMineable node, float distanceSquared)> _cleaveCandidates = new();
        internal const float MaxWoodShockRadius = 4f;
        private int _nodesHit;
        private BaseMineable _lastCopperHit;
        private float _lastCopperHitTime;
        internal BaseMineable RecentCopperHit => _lastCopperHit && _lastCopperHit.isActiveAndEnabled && _lastCopperHit.currentHealth > 0 &&
            Time.unscaledTime - _lastCopperHitTime < 3f && (_lastCopperHit.transform.position - transform.position).sqrMagnitude <= 64f ? _lastCopperHit : null;
        private Vector3 _previousDashPosition;
        private float _lastDashTime;
        private float _lastShockwaveFxTime = -10f;
        private GhostTrailEffect _ghostTrailEffect;
        private Vector3 _originalScale;
        public int damage => Mathf.Max(1, Mathf.RoundToInt(PlayerUpgrades.Damage));
        private float DashSpeed => PlayerUpgrades.DashDistance;
        private float EffectiveCooldown => Mathf.Min(_cooldown, 0.45f);
        private float EffectiveHitRadius => Mathf.Max(_detectionRadius, 0.85f);

        private void Awake()
        {
            _ghostTrailEffect = GetComponentInChildren<GhostTrailEffect>();
            if (!TryGetComponent(out _rb))
                Debug.LogError("PlayerDash failed to get Rigidbody component!", this);
        }

        public override bool CanEnter()
        {
            return _lastDashTime + EffectiveCooldown < Time.time;
        }

        public override void Enter()
        {
            if (_ghostTrailEffect)
                _ghostTrailEffect.StartSpawning();
    
            if (_visuals)
                _originalScale = _visuals.localScale;

            if (_audioSource)
                _audioSource.PlayRandom(_dashSounds);
    
            if (!isOwner) return;

            _dashTimer = 0f;
            _lastDashTime = Time.time;
            _hitResources.Clear();
            _cleaveCandidates.Clear();
            _nodesHit = 0;
            _previousDashPosition = _rb != null ? _rb.position : transform.position;
    
            if (_collider)
                _collider.isTrigger = true;

            DetectResources();
        }

        public override void Exit()
        {
            if (_ghostTrailEffect)
                _ghostTrailEffect.StopSpawning();
    
            if (_visuals)
                _visuals.localScale = _originalScale;
    
            if (!isOwner) return;

            DetectResources();
            FinishResourceCleave();
            if (_rb)
                _rb.linearVelocity = Vector3.zero;
    
            TryEscapeOverlap();
            if (_collider)
                _collider.isTrigger = false;
        }
        
        private void TryEscapeOverlap()
        {
            if (_rb == null) return;

            Vector3 yOffset = Vector3.up * 0.65f;
            int mask = _resourceLayer.value != 0 ? _resourceLayer.value : (1 << ProceduralNodeFactory.ResolveResourceLayer());
            var hits = Physics.OverlapSphere(_rb.position + yOffset, _detectionRadius, mask);
            if (hits.Length == 0) return;
    
            Vector3 escapeDir = transform.forward;
            for (float dist = 0.1f; dist <= 2f; dist += 0.1f)
            {
                Vector3 testPos = _rb.position + escapeDir * dist;
                if (Physics.OverlapSphere(testPos + yOffset, _detectionRadius, mask).Length == 0)
                {
                    _rb.position = new Vector3(testPos.x, _rb.position.y, testPos.z);
                    return;
                }
            }
        }

        public override void StateUpdate()
        {
            if (!isOwner) return;

            _dashTimer += Time.deltaTime;
            float t = Mathf.Clamp01(_dashTimer / _dashDuration);
            
            UpdateVisualSquish(t);
            
            float speedMultiplier = _dashCurve.Evaluate(t);
            
            Vector3 dashVelocity = transform.forward * (DashSpeed * speedMultiplier);
            _rb.linearVelocity = new Vector3(dashVelocity.x, _rb.linearVelocity.y, dashVelocity.z);

            PlayerMovement.ClampToWorldBoundary(_rb);

            DetectResources();

            if (_dashTimer >= _dashDuration)
            {
                machine.SetState(_movementState);
            }
        }

        private void UpdateVisualSquish(float t)
        {
            if (!_visuals) return;
            
            float squishAmount = _squishCurve.Evaluate(t);
            Vector3 targetScale = Vector3.LerpUnclamped(_originalScale, Vector3.Scale(_originalScale, _squishScale), squishAmount);
            _visuals.localScale = targetScale;
        }

        private void DetectResources()
        {
            if (_rb == null) return;

            Vector3 currentPos = _rb.position;
            Vector3 yOffset = Vector3.up * 0.65f;
            int mask = _resourceLayer.value != 0 ? _resourceLayer.value : (1 << ProceduralNodeFactory.ResolveResourceLayer());

            // Swept capsule from previous frame to current position so fast dashes never tunnel past nodes
            var hits = Physics.OverlapCapsule(_previousDashPosition + yOffset, currentPos + yOffset, EffectiveHitRadius, mask);
            if (hits.Length > 1)
                System.Array.Sort(hits, CompareDirectContacts);

            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit == null) continue;

                var mineable = hit.GetComponentInParent<IMineable>();
                if (mineable == null || !_hitResources.Add(mineable)) continue;

                Vector3 contact = hit.transform.position;
                var node = mineable as BaseMineable;
                bool wood = node && node.resourceType == ResourceType.Wood;
                if (node)
                {
                    if (_nodesHit >= PlayerUpgrades.ResourceNodesPerDash ||
                        !node.DamageNode(damage, this, directHit: true, strikeFrom: _previousDashPosition))
                        continue;
                    _nodesHit++;
                    if (node.resourceType == ResourceType.Copper)
                    {
                        _lastCopperHit = node;
                        _lastCopperHitTime = Time.unscaledTime;
                    }
                }
                else mineable.OnDashHit(this);

                float baseShockRadius = PlayerUpgrades.ShockwaveRadius;
                if (baseShockRadius > 0.05f)
                    TriggerShockwaveCleave(contact, baseShockRadius, mask, wood);
            }
            _previousDashPosition = currentPos;
        }

        private int CompareDirectContacts(Collider a, Collider b)
        {
            Vector3 from = _previousDashPosition + Vector3.up * 0.65f;
            return a.bounds.SqrDistance(from).CompareTo(b.bounds.SqrDistance(from));
        }

        private void TriggerShockwaveCleave(Vector3 origin, float baseRadius, int resourceMask, bool hitWood)
        {
            float effectiveRadius = baseRadius * ResearchManager.ShockwaveRadiusMultiplier;
            if (hitWood) effectiveRadius = Mathf.Min(effectiveRadius, MaxWoodShockRadius);

            Vector3 center = origin + Vector3.up * 0.65f;
            var nearby = Physics.OverlapSphere(center, effectiveRadius, resourceMask);
            for (int i = 0; i < nearby.Length; i++)
            {
                var col = nearby[i];
                if (col == null) continue;
                var extra = col.GetComponentInParent<IMineable>();
                if (extra == null || _hitResources.Contains(extra)) continue;
                if (extra is BaseMineable node)
                {
                    if (_nodesHit < PlayerUpgrades.ResourceNodesPerDash)
                    {
                        float distanceSquared = col.bounds.SqrDistance(center);
                        if (node.resourceType != ResourceType.Wood || distanceSquared <= MaxWoodShockRadius * MaxWoodShockRadius)
                            _cleaveCandidates.Add((node, distanceSquared));
                    }
                    continue;
                }
                _hitResources.Add(extra);
                extra.OnDashHit(this);
            }

            if (Time.time - _lastShockwaveFxTime >= 0.08f)
            {
                _lastShockwaveFxTime = Time.time;
                ShockwaveRingFx.Spawn(new Vector3(origin.x, 0.25f, origin.z), effectiveRadius);
                ProceduralAudioBank.PlayShockwave();
                PlayerCamera.TriggerShake(0.20f, 0.18f);
            }
        }

        private void FinishResourceCleave()
        {
            // Direct contacts along the entire dash have priority over nearby shockwave targets.
            if (_cleaveCandidates.Count == 0 || _nodesHit >= PlayerUpgrades.ResourceNodesPerDash) return;
            _cleaveCandidates.Sort((a, b) => a.distanceSquared.CompareTo(b.distanceSquared));
            int cleaveDamage = Mathf.Max(1, Mathf.RoundToInt(damage * ResearchManager.ShockwaveDamageMultiplier));
            foreach (var (node, _) in _cleaveCandidates)
            {
                if (!node || !_hitResources.Add(node) || !node.DamageNode(cleaveDamage, this, directHit: false)) continue;
                if (++_nodesHit >= PlayerUpgrades.ResourceNodesPerDash) break;
            }
        }
    }

    /// <summary>
    /// Lightweight self-cleaning procedural 3D expanding shockwave ring for Dash AoE impacts.
    /// </summary>
    internal sealed class ShockwaveRingFx : MonoBehaviour
    {
        private Material _mat;
        private float _targetRadius;
        private float _elapsed;
        private const float Duration = 0.28f;

        public static void Spawn(Vector3 worldPos, float radius)
        {
            var go = new GameObject("DashShockwaveFX");
            go.transform.position = worldPos;
            var fx = go.AddComponent<ShockwaveRingFx>();
            fx.Init(radius);
        }

        private void Init(float radius)
        {
            _targetRadius = Mathf.Max(1.2f, radius);
            var mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = ProceduralMeshKit.GetPylonHaloMesh();
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _mat = MaterialPalette.CreateDynamic(
                new Color(1.00f, 0.72f, 0.18f),
                0.90f,
                0.20f,
                new Color(1.40f, 0.85f, 0.16f));
            mr.sharedMaterial = _mat;
            transform.localScale = new Vector3(0.4f, 0.35f, 0.4f);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / Duration);
            float eased = 1f - (1f - t) * (1f - t);
            float scaleXZ = Mathf.Lerp(0.45f, _targetRadius * 1.15f, eased);
            float scaleY = Mathf.Lerp(0.45f, 0.08f, t);
            transform.localScale = new Vector3(scaleXZ, scaleY, scaleXZ);

            if (_mat != null)
            {
                float fade = 1f - t;
                MaterialPalette.SetEmission(_mat, new Color(1.40f, 0.85f, 0.16f) * fade);
            }

            if (_elapsed >= Duration)
                Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_mat != null)
            {
                Destroy(_mat);
                _mat = null;
            }
        }
    }
}
