using System;
using System.Collections.Generic;
using PurrNet;
using PurrNet.StateMachine;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace ProgressiveSample
{
    public class PlayerSuck : StateNode
    {
        public static PlayerSuck LocalInstance { get; private set; }
        public static bool AutoMagnetEnabled { get; set; } = true;

        [SerializeField] private PlayerMovement _playerMovement;

        [Header("Cone Detection")]
        [SerializeField] private float _coneRange = 8f;
        [SerializeField] private float _coneAngle = 45f;
        [SerializeField] private LayerMask _suckableLayers;

        [Header("Suck Physics")]
        [SerializeField] private float _suckForce = 50f;
        [SerializeField] private float _maxSuckSpeed = 20f;
        [SerializeField] private float _captureDistance = 1f;
        [SerializeField] private AnimationCurve _forceCurve = AnimationCurve.EaseInOut(0f, 0.2f, 1f, 1f);

        [Header("Juice")]
        [SerializeField] private float _spiralStrength = 2f;
        [SerializeField] private float _wobbleFrequency = 8f;
        [SerializeField] private float _wobbleAmplitude = 0.3f;

        [Header("Player visual")]
        [SerializeField] private Transform _visual;
        [SerializeField] private Vector3 _squishScale = new(1.3f, 0.5f, 0.7f);
        [SerializeField] private float _squishTime = 0.2f;

        [Header("Audio")]
        [SerializeField] private List<AudioClip> _pickupSounds = new();
        [SerializeField] private Vector2 _pitchRange = new(0.7f, 1.3f);

        [Header("Debug")]
        [SerializeField] private bool _debugMode = false;

        [Serializable]
        public struct CapturedStack
        {
            public ResourceType ResourceType;
            public double StackAmount;
            public int CompressionTier;
            public int PrefabId;
        }

        private readonly Queue<CapturedStack> _capturedQueue = new();
        // Only the owner holds inventory. Observers receive a small visual summary, including on late join.
        private readonly SyncVar<BackpackCargoLoad> _packLoad = new(default, .08f, ownerAuth: true);
        private readonly int[] _sampleCounts = new int[ResourceCatalog.ResourceCount];
        private readonly int[] _stacksByType = new int[ResourceCatalog.ResourceCount];
        private readonly double[] _unitsByType = new double[ResourceCatalog.ResourceCount];
        private readonly int[] _firstSlotByType = new int[ResourceCatalog.ResourceCount];
        private int _summarizedCount = -1;
        private BackpackCargoVisual _backpack;
        private bool _cargoChanged = true;
        private int _lastPackCapacity;
        private readonly List<ISuckable> _beingSuckedKeys = new();
        private readonly List<SuckingState> _beingSuckedValues = new();
        private readonly List<int> _toRemoveIndices = new();
        private Collider[] _overlapResults;
        private Transform _suckPoint;
        private Vector3 _originalScale;
        private int _fallbackLootPrefabId = -1;
        private VacuumEmitter _emitter;
        private VacuumBeamVisual _beam;
        private Rigidbody _beamFocus;
        private PlayerDash _dash;
        private BaseMineable _openVein;
        internal BaseMineable WorkedCopperVein => _openVein && _openVein.HasOpenedCopperSeam
            ? _openVein : _dash ? _dash.RecentCopperHit : null;
        private float _extractionTime;
        private int _resourceLayerMask;
        private const float ExtractionTickSeconds = .8f;
        private const float ExtractionRange = 6f;
        private InputAction _suckAction;
        private readonly SyncVar<NetworkIdentity> _beamTarget = new(null, .06f, ownerAuth: true);
        // Procedural rocks can be local objects. Replicate the stationary contact point for observers.
        private readonly SyncVar<Vector4> _beamSeamPoint = new(Vector4.zero, .06f, ownerAuth: true);

        private struct SuckingState
        {
            public Rigidbody Rigidbody;
            public bool WasGravityEnabled;
            public float WasDrag;
            public float SuckProgress;
            public float SpiralAngle;
        }

        public event Action<int> onCapturedItemsChanged;

        public int maxCapacity => PlayerUpgrades.BackpackSlotCount;
        public int currentCapacity => _capturedQueue.Count;

        public double TotalCarriedUnits
        {
            get
            {
                RefreshCargoSummary();
                double sum = 0;
                for (int i = 0; i < _unitsByType.Length; i++) sum += _unitsByType[i];
                return sum;
            }
        }

        public double GetCarriedUnits(ResourceType type)
        {
            RefreshCargoSummary();
            return _unitsByType[(int)type];
        }

        public ResourceType? FirstForgeCargo()
        {
            RefreshCargoSummary();
            int first = int.MaxValue;
            ResourceType? type = null;
            for (int i = 0; i < _stacksByType.Length; i++)
            {
                if (_stacksByType[i] == 0 || _firstSlotByType[i] >= first || !EconomyManager.BypassesSilo((ResourceType)i)) continue;
                first = _firstSlotByType[i];
                type = (ResourceType)i;
            }
            return type;
        }

        internal double SiloBoundUnits()
        {
            RefreshCargoSummary();
            double units = 0;
            for (int i = 0; i < _unitsByType.Length; i++)
                if (!EconomyManager.BypassesSilo((ResourceType)i)) units += _unitsByType[i];
            return units;
        }

        private void RefreshCargoSummary()
        {
            if (_summarizedCount == currentCapacity) return;
            _summarizedCount = 0;
            Array.Clear(_stacksByType, 0, _stacksByType.Length);
            Array.Clear(_unitsByType, 0, _unitsByType.Length);
            foreach (var stack in _capturedQueue)
                AddToSummary(stack);
        }

        private void AddToSummary(CapturedStack stack)
        {
            int id = (int)stack.ResourceType;
            if (_stacksByType[id]++ == 0) _firstSlotByType[id] = _summarizedCount;
            _unitsByType[id] += stack.StackAmount;
            _summarizedCount++;
        }

        internal double DrainCarriedUnits(ResourceType type)
        {
            double drained = 0;
            int count = _capturedQueue.Count;
            for (int i = 0; i < count; i++)
            {
                var stack = _capturedQueue.Dequeue();
                if (stack.ResourceType == type) drained += stack.StackAmount;
                else _capturedQueue.Enqueue(stack);
            }
            if (drained > 0)
            {
                _summarizedCount = -1;
                onCapturedItemsChanged?.Invoke(currentCapacity);
            }
            return drained;
        }

        public float EffectiveConeRange => Mathf.Max(_coneRange, PlayerUpgrades.VacuumRange);
        public float EffectivePullForce => _suckForce * Mathf.Max(1f, PlayerUpgrades.VacuumForceMultiplier);

        public float maxCapacityStep => (float)currentCapacity / maxCapacity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            LocalInstance = null;
        }

        private void Awake()
        {
            _suckPoint = transform;
            _dash = GetComponent<PlayerDash>();
            _overlapResults = new Collider[128];
            _originalScale = _visual.localScale;
            onCapturedItemsChanged += OnItemsChanged;
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            if (isOwner)
            {
                LocalInstance = this;
                SaveManager.Instance?.RestoreDeferredBackpack(this);
            }
        }

        protected override void OnDestroy()
        {
            ForgetLocalPlayer();
            base.OnDestroy();
            onCapturedItemsChanged -= OnItemsChanged;
            UnsubscribeFromRelease();
            ReleaseAllBeingSucked();
        }

        protected override void OnDespawned()
        {
            _openVein = null;
            _extractionTime = 0f;
            UnsubscribeFromRelease();
            ReleaseAllBeingSucked();
            ForgetLocalPlayer();
            base.OnDespawned();
        }

        private void ForgetLocalPlayer()
        {
            if (LocalInstance != this) return;
            SaveManager.Instance?.RememberBackpack(this);
            // A pooled identity can next belong to another player, or respawn after a reset.
            _capturedQueue.Clear();
            _summarizedCount = -1;
            _fallbackLootPrefabId = -1;
            _cargoChanged = true;
            LocalInstance = null;
        }

        private void OnItemsChanged(int newCount)
        {
            _cargoChanged = true;
            if (isOwner && InstanceHandler.TryGetInstance(out HUDView hudView))
                hudView.UpdateProgressBar(maxCapacityStep);
        }

        private void LateUpdate()
        {
            if (!isSpawned || !_visual) return;
            if (!_backpack) _backpack = BackpackCargoVisual.Build(_visual);
            if (isOwner && (_cargoChanged || _lastPackCapacity != maxCapacity))
            {
                _cargoChanged = false;
                _lastPackCapacity = maxCapacity;
                RefreshCargoSummary();
                Array.Copy(_stacksByType, _sampleCounts, _sampleCounts.Length);
                var load = new BackpackCargoLoad { slots = currentCapacity, capacity = maxCapacity };
                // Show different materials first, then use additional stacks of the same material.
                int next = 0;
                for (int slot = 0; slot < Mathf.Min(3, currentCapacity); slot++)
                {
                    while (_sampleCounts[next] == 0) next = (next + 1) % _sampleCounts.Length;
                    if (slot == 0) load.left = (ResourceType)next;
                    else if (slot == 1) load.middle = (ResourceType)next;
                    else load.right = (ResourceType)next;
                    _sampleCounts[next]--;
                    next = (next + 1) % _sampleCounts.Length;
                }
                _packLoad.value = load;
            }
            _backpack.Present(_packLoad.value, isOwner, Time.deltaTime);
            PresentVacuum();
        }

        private void PresentVacuum()
        {
            if (!_emitter) _emitter = VacuumEmitter.Build(_visual);
            bool active = isCurrentState;
            _emitter.SetActivePull(active);
            if (!_beam && active) _beam = VacuumBeamVisual.Build(transform);
            if (!_beam) return;

            ISuckable focus = null;
            Vector3? seamPoint = null;
            if (active && isOwner)
            {
                if (_openVein && _openVein.HasOpenedCopperSeam) seamPoint = _openVein.CopperSeamPoint;
                else focus = SelectBeamFocus();
                var identity = focus?.networkIdentity;
                _beamTarget.value = identity && identity.isSpawned ? identity : null;
                _beamSeamPoint.value = seamPoint is Vector3 point ? new Vector4(point.x, point.y, point.z, 1f) : Vector4.zero;
            }
            else if (active && _beamSeamPoint.value.w > 0f)
            {
                seamPoint = (Vector3)_beamSeamPoint.value;
            }
            else if (active && _beamTarget.value)
            {
                focus = _beamTarget.value as ISuckable;
            }

            _beam.Present(active, _emitter.MouthPosition, _suckPoint.forward, EffectiveConeRange, _coneAngle,
                focus?.rigidbody, seamPoint.HasValue ? ResourceType.Copper : focus?.resourceType ?? ResourceType.Wood,
                PlayerUpgrades.VacuumForceMultiplier, WorkshopUI.ReducedMotion, Time.deltaTime, seamPoint);
        }

        private ISuckable SelectBeamFocus()
        {
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            Vector3 origin = _suckPoint.position;
            Vector3 forward = _suckPoint.forward;
            for (int i = 0; i < _beingSuckedValues.Count; i++)
            {
                var body = _beingSuckedValues[i].Rigidbody;
                if (!body || body.isKinematic || !body.gameObject.activeInHierarchy) continue;
                var offset = body.worldCenterOfMass - origin;
                if (Vector3.Dot(offset, forward) <= 0f) continue;
                // Keep one contact until it's collected or the player turns past it.
                if (body == _beamFocus) return _beingSuckedKeys[i];
                float distance = offset.sqrMagnitude;
                if (distance >= bestDistance) continue;
                best = i;
                bestDistance = distance;
            }
            _beamFocus = best >= 0 ? _beingSuckedValues[best].Rigidbody : null;
            return best >= 0 ? _beingSuckedKeys[best] : null;
        }

        public override bool CanEnter() => currentCapacity < maxCapacity;

        public override void Enter()
        {
            base.Enter();
            if (!isOwner) return;
            _suckAction = InputManager.Instance.GameControls.Suck;
            _suckAction.canceled += OnStopSuck;
            if (!WorkshopUI.ReducedMotion)
                _visual.TweenScale(Vector3.Lerp(_originalScale, _squishScale, .22f), _squishTime);
        }

        public override void Exit()
        {
            base.Exit();
            if (!isOwner) return;
            UnsubscribeFromRelease();
            ReleaseAllBeingSucked();
            _beamFocus = null;
            _beamTarget.value = null;
            _beamSeamPoint.value = Vector4.zero;
            _openVein = null;
            _extractionTime = 0f;
            if (WorkshopUI.ReducedMotion)
            {
                _visual.TweenKill();
                _visual.localScale = _originalScale;
            }
            else _visual.TweenScale(_originalScale, _squishTime);
        }

        private void UnsubscribeFromRelease()
        {
            if (_suckAction == null) return;
            _suckAction.canceled -= OnStopSuck;
            _suckAction = null;
        }

        public override void StateUpdate()
        {
            if (isOwner) _playerMovement.HandlePlayerMovement(true, true, .62f);
        }

        private void FixedUpdate()
        {
            if (!isOwner) return;

            if (isCurrentState)
            {
                ExtractOpenedVein();
                DetectSuckables();
                ProcessSucking();
            }
            else if (AutoMagnetEnabled && currentCapacity < maxCapacity)
            {
                ProcessPassiveMagnet();
            }
        }

        private void ExtractOpenedVein()
        {
            BaseMineable vein = null;
            if (_dash && _suckAction != null && _suckAction.enabled && !WorkshopUI.MenuOpen &&
                currentCapacity < maxCapacity && PlayerUpgrades.PiercingTier >= 2 && ForestExpedition.Instance &&
                ForestExpedition.Instance.CopperUnlocked)
                vein = AimedCopperVein();
            if (vein != _openVein || !vein) _extractionTime = 0f;
            _openVein = vein;
            if (!vein) return;

            _extractionTime += Time.fixedDeltaTime;
            if (_extractionTime < ExtractionTickSeconds) return;
            _extractionTime -= ExtractionTickSeconds;
            vein.TryExtractCopper(_dash.damage);
        }

        private BaseMineable AimedCopperVein()
        {
            // A narrow beam works one exposed face. The nearest intact rock also blocks the beam.
            if (_resourceLayerMask == 0) _resourceLayerMask = 1 << ProceduralNodeFactory.ResolveResourceLayer();
            Vector3 origin = _suckPoint.position + Vector3.up * .65f;
            Vector3 direction = _suckPoint.forward;
            int count = Physics.OverlapCapsuleNonAlloc(origin, origin + direction * ExtractionRange, .32f,
                _overlapResults, _resourceLayerMask, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Collider first = null;
            for (int i = 0; i < count; i++)
            {
                var hit = _overlapResults[i];
                if (Vector3.Dot(hit.bounds.center - origin, direction) <= 0f) continue;
                float distance = (hit.ClosestPoint(origin) - origin).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                first = hit;
            }
            var vein = first ? first.GetComponentInParent<BaseMineable>() : null;
            if (!vein || !vein.HasOpenedCopperSeam) return null;
            Vector3 outward = origin - vein.transform.position;
            outward.y = 0f;
            if (Vector3.Dot(outward.normalized, vein.CopperSeamDirection) < .20f) return null;
            Vector3 tip = vein.CopperSeamPoint - origin;
            tip.y = 0f;
            float along = Vector3.Dot(tip, direction);
            if (along < -.35f || tip.sqrMagnitude > ExtractionRange * ExtractionRange) return null;
            float tolerance = .60f + .12f * Mathf.Max(0f, along);
            return (tip - direction * along).sqrMagnitude <= tolerance * tolerance ? vein : null;
        }

        private void ProcessPassiveMagnet()
        {
            float magnetRadius = Mathf.Clamp(2.5f + (EffectiveConeRange - 8f) * 0.08f, 2.5f, 5.2f);
            int count = Physics.OverlapSphereNonAlloc(_suckPoint.position, magnetRadius, _overlapResults, _suckableLayers);
            Vector3 targetPos = _suckPoint.position;

            for (int i = 0; i < count && currentCapacity < maxCapacity; i++)
            {
                var col = _overlapResults[i];
                if (col == null) continue;
                var suckable = col.GetComponentInParent<ISuckable>();
                if (suckable == null) continue;
                var rb = suckable.rigidbody;
                if (rb == null || rb.isKinematic || !rb.gameObject.activeInHierarchy) continue;

                Vector3 toPlayer = targetPos - rb.position;
                float dist = toPlayer.magnitude;
                if (dist <= 1.35f)
                {
                    CaptureItem(suckable);
                    continue;
                }

                float pull = 34f * Mathf.Max(1f, PlayerUpgrades.VacuumForceMultiplier * 0.65f);
                rb.AddForce((toPlayer / Mathf.Max(0.01f, dist)) * pull, ForceMode.Acceleration);
            }
        }

        private void DetectSuckables()
        {
            if (currentCapacity >= maxCapacity) return;

            float range = EffectiveConeRange;
            int count = Physics.OverlapSphereNonAlloc(_suckPoint.position, range, _overlapResults, _suckableLayers);

            for (int i = 0; i < count; i++)
            {
                var col = _overlapResults[i];
                var suckable = col.GetComponentInParent<ISuckable>();
                if (suckable == null) continue;
                if (IsBeingSucked(suckable)) continue;
                if (!suckable.rigidbody || suckable.rigidbody.isKinematic) continue;

                var dirToTarget = (suckable.rigidbody.position - _suckPoint.position).normalized;
                var angle = Vector3.Angle(_suckPoint.forward, dirToTarget);
                if (angle > _coneAngle) continue;

                StartSucking(suckable);
            }
        }

        private bool IsBeingSucked(ISuckable suckable)
        {
            for (int i = 0; i < _beingSuckedKeys.Count; i++)
            {
                if (ReferenceEquals(_beingSuckedKeys[i], suckable)) return true;
            }
            return false;
        }

        private void StartSucking(ISuckable suckable)
        {
            var rb = suckable.rigidbody;
            if (suckable.networkIdentity != null && suckable.networkIdentity.isSpawned)
                suckable.networkIdentity.GiveOwnership(localPlayer);

            _beingSuckedKeys.Add(suckable);
            _beingSuckedValues.Add(new SuckingState
            {
                Rigidbody = rb,
                WasGravityEnabled = rb.useGravity,
                WasDrag = rb.linearDamping,
                SuckProgress = 0f,
                SpiralAngle = Random.Range(0f, 360f)
            });

            rb.useGravity = false;
            rb.linearDamping = 2f;
        }

        private void ProcessSucking()
        {
            _toRemoveIndices.Clear();
            float range = EffectiveConeRange;
            float basePull = EffectivePullForce;
            bool reachedFullCapacity = false;

            for (int i = 0; i < _beingSuckedKeys.Count; i++)
            {
                var suckable = _beingSuckedKeys[i];
                var state = _beingSuckedValues[i];
                var rb = state.Rigidbody;

                if (rb == null || rb.isKinematic || !rb.gameObject.activeInHierarchy)
                {
                    _toRemoveIndices.Add(i);
                    continue;
                }

                var targetPos = _suckPoint.position;
                var currentPos = rb.position;
                var toTarget = targetPos - currentPos;
                var distance = toTarget.magnitude;

                if (distance < _captureDistance)
                {
                    if (currentCapacity < maxCapacity)
                    {
                        RestoreRigidbody(state);
                        CaptureItem(suckable);
                        _toRemoveIndices.Add(i);
                        if (currentCapacity >= maxCapacity)
                            reachedFullCapacity = true;
                        continue;
                    }

                    reachedFullCapacity = true;
                    continue;
                }

                state.SuckProgress = Mathf.Clamp01(state.SuckProgress + Time.fixedDeltaTime * 2.2f);
                state.SpiralAngle += Time.fixedDeltaTime * 360f * _spiralStrength;

                var normalizedDist = Mathf.Clamp01(distance / range);
                float weightResist = Mathf.Sqrt(Mathf.Max(0.5f, suckable.weight));
                var forceMult = (_forceCurve.Evaluate(1f - normalizedDist) * state.SuckProgress) / weightResist;

                var baseDir = toTarget.normalized;
                var perpendicular = Vector3.Cross(baseDir, Vector3.up).normalized;
                if (perpendicular.sqrMagnitude < 0.01f)
                    perpendicular = Vector3.Cross(baseDir, Vector3.right).normalized;

                var spiral = Quaternion.AngleAxis(state.SpiralAngle, baseDir) * perpendicular;
                var spiralOffset = spiral * (1f - state.SuckProgress) * 0.5f;

                var wobble = Mathf.Sin(Time.time * _wobbleFrequency + (rb.GetHashCode() & 0xFF)) * _wobbleAmplitude;
                var wobbleOffset = perpendicular * wobble * (1f - state.SuckProgress);

                var finalDir = (baseDir + spiralOffset + wobbleOffset).normalized;
                var force = finalDir * (basePull * forceMult);

                rb.AddForce(force, ForceMode.Acceleration);

                float maxSpeed = _maxSuckSpeed * Mathf.Max(1f, PlayerUpgrades.VacuumForceMultiplier * 0.7f);
                if (rb.linearVelocity.magnitude > maxSpeed)
                    rb.linearVelocity = rb.linearVelocity.normalized * maxSpeed;

                var spinTorque = baseDir * 10f * forceMult;
                rb.AddTorque(spinTorque, ForceMode.Acceleration);

                _beingSuckedValues[i] = state;
            }

            for (int i = _toRemoveIndices.Count - 1; i >= 0; i--)
            {
                int idx = _toRemoveIndices[i];
                if (idx >= 0 && idx < _beingSuckedKeys.Count)
                {
                    _beingSuckedKeys.RemoveAt(idx);
                    _beingSuckedValues.RemoveAt(idx);
                }
            }

            if (reachedFullCapacity || currentCapacity >= maxCapacity)
                OnStopSuck(default);
        }

        private void CaptureItem(ISuckable suckable)
        {
            if (currentCapacity >= maxCapacity) return;

            int prefabId = suckable.prefabId;
            if (prefabId >= 0)
                _fallbackLootPrefabId = prefabId;

            var cargo = new CapturedStack
            {
                ResourceType = suckable.resourceType,
                StackAmount = suckable.stackAmount,
                CompressionTier = suckable.compressionTier,
                PrefabId = prefabId >= 0 ? prefabId : _fallbackLootPrefabId
            };
            if (_summarizedCount == currentCapacity) AddToSummary(cargo);
            _capturedQueue.Enqueue(cargo);

            if (InstanceHandler.TryGetInstance(out NetworkAudioHelper helper))
                helper.PlayRandom(_pickupSounds, transform.position, Random.Range(_pitchRange.x, _pitchRange.y));

            if (_backpack && suckable.rigidbody)
                _backpack.Collect(suckable.resourceType, suckable.rigidbody.position);
            suckable.DespawnLoot();

            onCapturedItemsChanged?.Invoke(currentCapacity);
        }

        private void ReleaseAllBeingSucked()
        {
            for (int i = 0; i < _beingSuckedValues.Count; i++)
                RestoreRigidbody(_beingSuckedValues[i]);

            _beingSuckedKeys.Clear();
            _beingSuckedValues.Clear();
        }

        private void RestoreRigidbody(SuckingState state)
        {
            if (state.Rigidbody == null) return;
            state.Rigidbody.useGravity = state.WasGravityEnabled;
            state.Rigidbody.linearDamping = state.WasDrag;
        }

        public Loot TakeOneLoot()
        {
            return TryTakeOneLoot(out var loot, out _) ? loot : null;
        }

        public bool TryTakeOneLoot(out Loot loot, out CapturedStack item, ResourceType? onlyType = null)
        {
            loot = null;
            if (!TryTakeBatch(1, double.PositiveInfinity, onlyType, out item)) return false;
            loot = SpawnDeliveryLoot(item);
            return true;
        }

        internal bool TryTakeDelivery(double freeSiloSpace, out CapturedStack cargo)
        {
            // Roughly twelve initial parcels for large loads. Keep small handoffs individually visible.
            int slots = Mathf.Max(1, currentCapacity / 12);
            return TryTakeBatch(slots, freeSiloSpace, null, out cargo);
        }

        private bool TryTakeBatch(int slotLimit, double freeSiloSpace, ResourceType? onlyType, out CapturedStack cargo)
        {
            cargo = default;
            if (currentCapacity == 0) return false;
            var first = _capturedQueue.Peek();
            bool forge = EconomyManager.BypassesSilo(first.ResourceType);
            bool hasSpace = freeSiloSpace > .001;
            int taken = 0;
            if ((!onlyType.HasValue || onlyType.Value == first.ResourceType) && (hasSpace || forge))
            {
                cargo = _capturedQueue.Dequeue();
                taken++;
                // Homogeneous packs never need to rotate their tail.
                while (taken < slotLimit && _capturedQueue.Count > 0)
                {
                    var next = _capturedQueue.Peek();
                    if (!CanCombine(cargo, next, forge, freeSiloSpace)) break;
                    cargo.StackAmount += _capturedQueue.Dequeue().StackAmount;
                    taken++;
                }
            }
            if (taken < slotLimit && (taken == 0 || forge || freeSiloSpace > cargo.StackAmount))
            {
                int remaining = _capturedQueue.Count;
                for (int i = 0; i < remaining; i++)
                {
                    var next = _capturedQueue.Dequeue();
                    if (taken == 0 && (!onlyType.HasValue || onlyType.Value == next.ResourceType)
                        && (hasSpace || EconomyManager.BypassesSilo(next.ResourceType)))
                    {
                        cargo = next;
                        forge = EconomyManager.BypassesSilo(next.ResourceType);
                        taken++;
                    }
                    else if (taken > 0 && taken < slotLimit && CanCombine(cargo, next, forge, freeSiloSpace))
                    {
                        cargo.StackAmount += next.StackAmount;
                        taken++;
                    }
                    else _capturedQueue.Enqueue(next);
                }
            }
            if (taken == 0) return false;
            _summarizedCount = -1;
            onCapturedItemsChanged?.Invoke(currentCapacity);
            return true;
        }

        private static bool CanCombine(CapturedStack batch, CapturedStack next, bool forge, double space) =>
            batch.ResourceType == next.ResourceType && batch.PrefabId == next.PrefabId &&
            batch.CompressionTier == next.CompressionTier && batch.StackAmount + next.StackAmount <= (forge ? double.MaxValue : space);

        internal Loot SpawnDeliveryLoot(CapturedStack item) =>
            SpawnCargoAt(item, _backpack ? _backpack.MouthPosition : transform.position);

        private static Loot SpawnCargoAt(CapturedStack item, Vector3 departure)
        {
            var prefab = BaseMineable.DefaultLootPrefab;
            if (item.PrefabId >= 0 &&
                NetworkManager.main != null &&
                NetworkManager.main.prefabProvider != null &&
                NetworkManager.main.prefabProvider.TryGetPrefabData(item.PrefabId, out var prefabData) &&
                prefabData.prefab && prefabData.prefab.TryGetComponent<Loot>(out var savedPrefab))
                prefab = savedPrefab;
            if (!prefab) return null;
            var loot = Instantiate(prefab, departure, Quaternion.identity);
            loot.ConfigureStack(item.ResourceType, item.StackAmount, item.CompressionTier);
            return loot;
        }

        internal SavedBackpack CaptureBackpack()
        {
            var saved = new SavedBackpack();
            if (_capturedQueue.Count == 0) return saved;
            var catalogue = new List<CapturedStack>();
            var indices = new Dictionary<(ResourceType, double, int, int), int>();
            saved.order = new int[_capturedQueue.Count];
            int index = 0;
            foreach (var item in _capturedQueue)
            {
                var key = (item.ResourceType, item.StackAmount, item.CompressionTier, item.PrefabId);
                if (!indices.TryGetValue(key, out int id))
                {
                    id = catalogue.Count;
                    indices.Add(key, id);
                    catalogue.Add(item);
                }
                saved.order[index++] = id;
            }
            saved.stacks = catalogue.ToArray();
            return saved;
        }

        internal void RestoreBackpack(SavedBackpack saved)
        {
            ForceCancelSuck();
            _capturedQueue.Clear();
            _summarizedCount = -1;
            _fallbackLootPrefabId = -1;
            if (saved?.stacks != null && saved.order != null)
            {
                // One array index restores one slot. Changes to purchased capacity never discard old cargo.
                foreach (int id in saved.order)
                {
                    if ((uint)id >= (uint)saved.stacks.Length) continue;
                    var stack = saved.stacks[id];
                    if ((uint)stack.ResourceType >= ResourceCatalog.ResourceCount ||
                        !double.IsFinite(stack.StackAmount) || stack.StackAmount <= 0) continue;
                    stack.CompressionTier = Mathf.Clamp(stack.CompressionTier, 0, ResourceCatalog.CompressionTierScales.Length - 1);
                    _capturedQueue.Enqueue(stack);
                    if (stack.PrefabId >= 0) _fallbackLootPrefabId = stack.PrefabId;
                }
            }
            onCapturedItemsChanged?.Invoke(currentCapacity);
        }

        public void ForceCancelSuck()
        {
            if (isCurrentState && isOwner)
                OnStopSuck(default);
        }

        public void ClearCapturedItems()
        {
            ForceCancelSuck();
            _capturedQueue.Clear();
            _summarizedCount = -1;
            onCapturedItemsChanged?.Invoke(0);
        }

        public void ReleaseCapturedItems()
        {
            _summarizedCount = -1;
            while (_capturedQueue.Count > 0)
            {
                var item = _capturedQueue.Dequeue();
                SpawnCargoAt(item, transform.position + Random.insideUnitSphere * .5f);
            }

            onCapturedItemsChanged?.Invoke(0);
        }

        private void OnStopSuck(InputAction.CallbackContext obj)
        {
            machine.SetState(_playerMovement);
        }
    }
}
