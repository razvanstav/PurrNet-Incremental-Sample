using PurrNet;
using PurrNet.StateMachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProgressiveSample
{
    public class PlayerMovement : StateNode
    {
        [SerializeField] private float _acceleration = 50f;
        [SerializeField] private float _deceleration = 40f;
        [SerializeField] private float _rotationSpeed = 720f;
        [SerializeField] private PlayerDash _dashState;
        [SerializeField] private PlayerSuck _suckState;
        [SerializeField] private NetworkAnimator _netAnim;

        private Rigidbody _rb;
        private Vector3 _currentVelocity;
        private Transform _audioSourceTransform;
        private float _lastRecallTime = -10f;

        private void Awake()
        {
            if (!TryGetComponent(out _rb))
                Debug.LogError("PlayerMovement failed to get Rigidbody component!", this);
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            if (isOwner)
            {
                _audioSourceTransform = new GameObject("LocalAudio").transform;
                _audioSourceTransform.gameObject.AddComponent<AudioListener>();
            }
            else
            {
                _rb.isKinematic = true;
            }
        }

        public override void Enter()
        {
            base.Enter();
            if (!isOwner) return;
            InputManager.Instance.GameControls.Attack.performed += OnAttack;
            InputManager.Instance.GameControls.Suck.performed += OnSuck;
        }

        public override void Exit()
        {
            if (!isOwner) return;
            InputManager.Instance.GameControls.Attack.performed -= OnAttack;
            InputManager.Instance.GameControls.Suck.performed -= OnSuck;
            if(_netAnim)
                _netAnim.SetBool("Moving", false);
        }

        public override void StateUpdate()
        {
            if (!isOwner) return;

            HandlePlayerMovement();
        }

        private void Update()
        {
            if (_audioSourceTransform)
                _audioSourceTransform.position = transform.position;

            if (!isOwner) return;

            ClampToWorldBoundary();
            HandleTravelHotkeys();
        }

        private void ClampToWorldBoundary()
        {
            if (_rb == null) return;
            Vector3 center = ProceduralWorldRings.Instance != null
                ? ProceduralWorldRings.Instance.WorldCenter
                : Vector3.zero;
            Vector2 offset = new(_rb.position.x - center.x, _rb.position.z - center.z);
            float maxR = BiomeRingCatalog.AccessibleRadius;
            if (offset.sqrMagnitude > maxR * maxR)
            {
                offset = offset.normalized * maxR;
                _rb.position = new Vector3(center.x + offset.x, _rb.position.y, center.z + offset.y);
            }
        }

        private void HandleTravelHotkeys()
        {
            if (CoreVictoryUI.BlocksGameInput) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            bool toQuarry = kb.digit2Key.wasPressedThisFrame;
            bool toGold = kb.digit3Key.wasPressedThisFrame;
            bool toCrystal = kb.digit4Key.wasPressedThisFrame;
            bool toMeteorite = kb.digit5Key.wasPressedThisFrame;
            bool toCore = kb.digit6Key.wasPressedThisFrame;
            if (!toQuarry && !toGold && !toCrystal && !toMeteorite && !toCore && !kb.hKey.wasPressedThisFrame) return;
            if (Time.unscaledTime - _lastRecallTime < 1.5f) return;

            bool menuOpen = (ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen) ||
                            (SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen) ||
                            (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen);
            if (menuOpen) return;

            Vector3 center = ProceduralWorldRings.Instance != null
                ? ProceduralWorldRings.Instance.WorldCenter
                : Vector3.zero;
            Vector3 targetPos = center + Vector3.back * 4.5f;
            if (toQuarry || toGold || toCrystal || toMeteorite || toCore)
            {
                var quarry = CopperExpedition.Instance;
                var forest = ForestExpedition.Instance;
                Vector2 fromBase = new(transform.position.x - center.x, transform.position.z - center.z);
                if (forest == null || !forest.CopperUnlocked || quarry == null || fromBase.sqrMagnitude > 9f * 9f)
                    return;
                var relays = FieldRelayManager.Instance;
                if (toCore)
                {
                    if (CoreExpedition.Instance?.Open != true || PlayerUpgrades.PiercingTier < 6) return;
                    targetPos = CoreExpedition.Instance.EntryPosition;
                }
                else if (toMeteorite)
                {
                    if (CrystalExpedition.Instance == null || !CrystalExpedition.Instance.MeteoriteUnlocked) return;
                    targetPos = CrystalExpedition.Instance.MeteoriteEntryPosition;
                }
                else if (toCrystal)
                {
                    if (GoldExpedition.Instance == null || !GoldExpedition.Instance.CrystalUnlocked || relays == null) return;
                    targetPos = relays.CrystalRelayPosition;
                }
                else if (toGold)
                {
                    if (!quarry.GoldUnlocked || GoldExpedition.Instance == null || relays == null) return;
                    targetPos = relays.GoldRelayPosition;
                }
                else targetPos = relays != null && relays.QuarryRelayBuilt ? relays.QuarryRelayPosition : quarry.QuarryEntryPosition;
            }
            targetPos.y = _rb != null ? _rb.position.y : transform.position.y;

            if ((transform.position - targetPos).sqrMagnitude < 16f)
                return;

            _lastRecallTime = Time.unscaledTime;
            if (_suckState != null)
                _suckState.ForceCancelSuck();
            if (machine != null && !isCurrentState)
                machine.SetState(this);

            _currentVelocity = Vector3.zero;
            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.position = targetPos;
            }
            else
            {
                transform.position = targetPos;
            }

            WorldVfxManager.SpawnTeleportBurst(targetPos, new Color(0.24f, 0.90f, 1.00f));
            ProceduralAudioBank.PlayWarp();

            FloatingTextManager.Spawn(
                targetPos + Vector3.up * 2.2f,
                toCore ? "TELEPORT ÎN MIEZUL CUANTIC" : toMeteorite ? "TELEPORT ÎN CENTURA DE IMPACT" : toCrystal ? "TELEPORT ÎN CAVERNELE DE CRISTAL" :
                    toGold ? "TELEPORT ÎN ZONA DE AUR" : toQuarry ? "⚡ TELEPORT ÎN CARIERĂ" : "⚡ TELEPORT LA BAZĂ",
                new Color(0.32f, 0.88f, 1.00f),
                1.10f,
                1.25f);
        }

        private float MoveSpeed => PlayerUpgrades.MoveSpeed;

        public void HandlePlayerMovement(bool movement = true, bool rotation = true, float speedMultiplier = 1f)
        {
            Vector2 input = InputManager.Instance.GameControls.Move.ReadValue<Vector2>();
            Vector3 targetDirection = new Vector3(input.x, 0f, input.y).normalized;
            Vector3 targetVelocity = targetDirection * (MoveSpeed * speedMultiplier);

            float accel = targetDirection.sqrMagnitude > 0.01f ? _acceleration : _deceleration;
            _currentVelocity = Vector3.MoveTowards(_currentVelocity, targetVelocity, accel * Time.deltaTime);
            
            if(movement)
                _rb.linearVelocity = new Vector3(_currentVelocity.x, _rb.linearVelocity.y, _currentVelocity.z);

            if (rotation && targetDirection.sqrMagnitude > 0.01f)
            {
                if(_netAnim && isCurrentState)
                    _netAnim.SetBool("Moving", true);
                Quaternion targetRotation = Quaternion.LookRotation(targetDirection);
                _rb.rotation = Quaternion.RotateTowards(_rb.rotation, targetRotation, _rotationSpeed * Time.deltaTime);
            }
            else
            {
                if(_netAnim)
                    _netAnim.SetBool("Moving", false);
            }
        }

        private void OnAttack(InputAction.CallbackContext obj)
        {
            machine.SetState(_dashState);
        }

        private void OnSuck(InputAction.CallbackContext obj)
        {
            machine.SetState(_suckState);
        }
    }
}
