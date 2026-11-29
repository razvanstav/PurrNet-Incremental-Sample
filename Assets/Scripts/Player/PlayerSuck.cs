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

        public struct CapturedStack
        {
            public ResourceType ResourceType;
            public double StackAmount;
            public int CompressionTier;
            public int PrefabId;
        }

        private readonly Queue<CapturedStack> _capturedQueue = new();
        private readonly List<ISuckable> _beingSuckedKeys = new();
        private readonly List<SuckingState> _beingSuckedValues = new();
        private readonly List<int> _toRemoveIndices = new();
        private Collider[] _overlapResults;
        private Transform _suckPoint;
        private Vector3 _originalScale;
        private int _fallbackLootPrefabId = -1;

        private struct SuckingState
        {
            public Rigidbody Rigidbody;
            public bool WasGravityEnabled;
            public float WasDrag;
            public float SuckProgress;
            public float SpiralAngle;
        }

        public event Action<int> onCapturedItemsChanged;

        public int maxCapacity => Mathf.Max(1, Mathf.RoundToInt(PlayerUpgrades.InventorySpace));
        public int currentCapacity => _capturedQueue.Count;

        public double TotalCarriedUnits
        {
            get
            {
                double sum = 0.0;
                foreach (var item in _capturedQueue)
                    sum += item.StackAmount;
                return sum;
            }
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
            _overlapResults = new Collider[128];
            _originalScale = _visual.localScale;
            onCapturedItemsChanged += OnItemsChanged;
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            if (isOwner)
                LocalInstance = this;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (LocalInstance == this)
                LocalInstance = null;
            onCapturedItemsChanged -= OnItemsChanged;
        }

        private void OnItemsChanged(int newCount)
        {
            if (InstanceHandler.TryGetInstance(out HUDView hudView))
                hudView.UpdateProgressBar(maxCapacityStep);
        }

        public override bool CanEnter() => maxCapacityStep < 1f;

        public override void Enter()
        {
            base.Enter();
            if (!isOwner) return;
            InputManager.Instance.GameControls.Suck.canceled += OnStopSuck;
            _visual.TweenComplete();
            _visual.TweenScale(_squishScale, _squishTime);
        }

        public override void Exit()
        {
            base.Exit();
            if (!isOwner) return;
            InputManager.Instance.GameControls.Suck.canceled -= OnStopSuck;
            ReleaseAllBeingSucked();
            _visual.TweenComplete();
            _visual.TweenScale(_originalScale, _squishTime);
        }

        public override void StateUpdate()
        {
            base.StateUpdate();
            _playerMovement.HandlePlayerMovement(false, true);
        }

        private void FixedUpdate()
        {
            if (!isCurrentState) return;
            if (!isOwner) return;

            DetectSuckables();
            ProcessSucking();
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
                if (!suckable.rigidbody) continue;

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

                var wobble = Mathf.Sin(Time.time * _wobbleFrequency + rb.GetInstanceID()) * _wobbleAmplitude;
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

            if (reachedFullCapacity || maxCapacityStep >= 1f)
                OnStopSuck(default);
        }

        private void CaptureItem(ISuckable suckable)
        {
            if (currentCapacity >= maxCapacity) return;

            int prefabId = suckable.prefabId;
            if (prefabId >= 0)
                _fallbackLootPrefabId = prefabId;

            _capturedQueue.Enqueue(new CapturedStack
            {
                ResourceType = suckable.resourceType,
                StackAmount = suckable.stackAmount,
                CompressionTier = suckable.compressionTier,
                PrefabId = prefabId >= 0 ? prefabId : _fallbackLootPrefabId
            });

            if (InstanceHandler.TryGetInstance(out NetworkAudioHelper helper))
                helper.PlayRandom(_pickupSounds, transform.position, Random.Range(_pitchRange.x, _pitchRange.y));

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

        public bool TryTakeOneLoot(out Loot loot, out CapturedStack item)
        {
            loot = null;
            if (_capturedQueue.Count == 0)
            {
                item = default;
                return false;
            }

            item = _capturedQueue.Dequeue();

            if (item.PrefabId >= 0 &&
                NetworkManager.main != null &&
                NetworkManager.main.prefabProvider != null &&
                NetworkManager.main.prefabProvider.TryGetPrefabData(item.PrefabId, out var prefabData) &&
                prefabData.prefab != null)
            {
                var spawned = Instantiate(prefabData.prefab, transform.position, Quaternion.identity);
                loot = spawned.GetComponent<Loot>();
            }
            else if (BaseMineable.DefaultLootPrefab != null)
            {
                loot = Instantiate(BaseMineable.DefaultLootPrefab, transform.position, Quaternion.identity);
            }

            if (loot != null)
                loot.ConfigureStack(item.ResourceType, item.StackAmount, item.CompressionTier);

            onCapturedItemsChanged?.Invoke(currentCapacity);
            return true;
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
            onCapturedItemsChanged?.Invoke(0);
        }

        public void ReleaseCapturedItems()
        {
            while (_capturedQueue.Count > 0)
            {
                var item = _capturedQueue.Dequeue();
                Loot loot = null;
                var offset = Random.insideUnitSphere * 0.5f;

                if (item.PrefabId >= 0 &&
                    NetworkManager.main != null &&
                    NetworkManager.main.prefabProvider != null &&
                    NetworkManager.main.prefabProvider.TryGetPrefabData(item.PrefabId, out var prefabData) &&
                    prefabData.prefab != null)
                {
                    var spawned = Instantiate(prefabData.prefab, transform.position + offset, Quaternion.identity);
                    loot = spawned.GetComponent<Loot>();
                }
                else if (BaseMineable.DefaultLootPrefab != null)
                {
                    loot = Instantiate(BaseMineable.DefaultLootPrefab, transform.position + offset, Quaternion.identity);
                }

                if (loot != null)
                    loot.ConfigureStack(item.ResourceType, item.StackAmount, item.CompressionTier);
            }

            onCapturedItemsChanged?.Invoke(0);
        }

        private void OnStopSuck(InputAction.CallbackContext obj)
        {
            machine.SetState(_playerMovement);
        }
    }
}
