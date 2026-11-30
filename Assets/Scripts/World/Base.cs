using System;
using System.Collections.Generic;
using PurrNet;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace ProgressiveSample
{
    public class Base : NetworkIdentity
    {
        [Header("Deposit Animation")]
        [SerializeField] private float _baseDepositInterval = 0.3f;
        [SerializeField] private float _intervalReductionPerLoot = 0.01f;
        [SerializeField] private float _minDepositInterval = 0.05f;
        [SerializeField] private float _lootFlyDuration = 0.6f;
        [SerializeField] private float _archHeight = 2f;

        [Header("Juice")]
        [SerializeField] private float _spiralStrength = 3f;
        [SerializeField] private float _wobbleFrequency = 8f;
        [SerializeField] private float _wobbleAmplitude = 0.15f;
        [SerializeField] private AnimationCurve _flyCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Audio")]
        [SerializeField] private List<AudioClip> _pickupSounds = new();
        [SerializeField] private Vector2 _pitchRange = new(0.7f, 1.3f);

        [Header("Misc")]
        [SerializeField] private GameObject _openShopCanvas;

        private PlayerSuck _playerInRange;
        private readonly List<FlyingLoot> _flyingLoot = new();
        private readonly List<int> _toRemoveIndices = new();
        private float _depositTimer;
        private bool _isDepositing;
        private int _startingLootCount;
        private float _fullSiloWarnCooldown;
        private EconomyManager _subscribedEconomy;
        private bool _subscribedShopInput;

        private readonly SyncVar<int> _woodCount = new(-1);

        private struct FlyingLoot
        {
            public Loot Loot;
            public ResourceType ResourceType;
            public double StackAmount;
            public Vector3 StartPosition;
            public float Progress;
            public float SpiralAngle;
        }

        private void Awake()
        {
            if (_openShopCanvas)
                _openShopCanvas.SetActive(false);

            if (!TryGetComponent<MegaShredderController>(out _))
                gameObject.AddComponent<MegaShredderController>();
        }

        private void OnEnable()
        {
            _woodCount.onChangedWithOld += OnWoodChanged;
        }

        private void OnDisable()
        {
            _woodCount.onChangedWithOld -= OnWoodChanged;
            UnsubscribeShopInput();
            SetDepositing(false);
        }

        private void Start()
        {
            EnsureEconomySubscription();
        }

        public int woodCount => EconomyManager.Instance != null
            ? EconomyManager.Instance.Credits.ToIntSafe()
            : Mathf.Max(0, _woodCount.value);

        public bool TrySpendWood(int amount)
        {
            if (EconomyManager.Instance != null)
                return EconomyManager.Instance.TrySpendCredits(amount);

            if (!isServer || _woodCount.value < amount) return false;
            _woodCount.value -= amount;
            return true;
        }

        public event Action<int> onWoodChanged;

        private void OnWoodChanged(int oldWood, int newWood)
        {
            onWoodChanged?.Invoke(newWood);
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            if (isServer)
                _woodCount.value = 0;

            EnsureEconomySubscription();
        }

        public void EnsureEconomySubscription()
        {
            var econ = EconomyManager.Instance;
            if (econ == null || _subscribedEconomy == econ)
                return;

            if (_subscribedEconomy != null)
                _subscribedEconomy.OnCreditsChanged -= OnEconomyCreditsChanged;

            _subscribedEconomy = econ;
            _subscribedEconomy.OnCreditsChanged += OnEconomyCreditsChanged;
            OnEconomyCreditsChanged(_subscribedEconomy.Credits);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            UnsubscribeShopInput();
            SetDepositing(false);
            if (_subscribedEconomy != null)
            {
                _subscribedEconomy.OnCreditsChanged -= OnEconomyCreditsChanged;
                _subscribedEconomy = null;
            }
        }

        private void SubscribeShopInput()
        {
            if (_subscribedShopInput || InputManager.Instance == null)
                return;
            InputManager.Instance.GameControls.EnterShop.performed += OnClickedShop;
            _subscribedShopInput = true;
        }

        private void UnsubscribeShopInput()
        {
            if (!_subscribedShopInput)
                return;
            if (InputManager.Instance != null)
                InputManager.Instance.GameControls.EnterShop.performed -= OnClickedShop;
            _subscribedShopInput = false;
        }

        private void OnEconomyCreditsChanged(BigDouble credits)
        {
            int safeInt = credits.ToIntSafe();
            if (InstanceHandler.TryGetInstance(out HUDView hudView))
                hudView.UpdateBaseCredits(credits);
            onWoodChanged?.Invoke(safeInt);
        }

        private void OnTriggerEnter(Collider other)
        {
            var playerSuck = other.GetComponentInParent<PlayerSuck>();
            if (playerSuck && playerSuck.isOwner)
            {
                BeginUnloading(playerSuck);
                return;
            }

            var loot = other.GetComponentInParent<Loot>();
            if (loot && (!loot.isSpawned || loot.isOwner) &&
                (loot.rigidbody == null || !loot.rigidbody.isKinematic) && !IsAlreadyFlying(loot))
            {
                if (EconomyManager.Instance == null || !EconomyManager.Instance.IsSiloFull ||
                    EconomyManager.BypassesSilo(loot.resourceType))
                    StartLootFlight(loot);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            // Ownership can become available after the player first overlaps the depot.
            var local = PlayerSuck.LocalInstance;
            if (_playerInRange == null && local != null && other.attachedRigidbody != null &&
                other.attachedRigidbody.gameObject == local.gameObject)
                BeginUnloading(local);
        }

        private void BeginUnloading(PlayerSuck player)
        {
            if (_playerInRange == player) return;
            _playerInRange = player;
            _startingLootCount = Mathf.Max(1, player.currentCapacity);
            _depositTimer = 0f;
            if (InstanceHandler.TryGetInstance(out UpgradeShopView _))
            {
                SubscribeShopInput();
                if (_openShopCanvas)
                    _openShopCanvas.SetActive(true);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            var playerSuck = other.GetComponentInParent<PlayerSuck>();
            if (!playerSuck || !playerSuck.isOwner)
                return;

            _playerInRange = null;

            UnsubscribeShopInput();
            if (_openShopCanvas)
                _openShopCanvas.SetActive(false);
        }

        private void OnClickedShop(InputAction.CallbackContext obj)
        {
            if (InstanceHandler.TryGetInstance(out UpgradeShopView shop))
            {
                shop.Setup();
                shop.Show();
            }
        }

        private void Update()
        {
            if (_fullSiloWarnCooldown > 0f)
                _fullSiloWarnCooldown -= Time.deltaTime;

            ProcessDraining();
            ProcessFlyingLoot();
        }

        private void ProcessDraining()
        {
            if (!_playerInRange || _playerInRange.currentCapacity == 0)
            {
                SetDepositing(false);
                return;
            }

            var econ = EconomyManager.Instance;
            if (econ != null)
            {
                // Reserve space for items already mid-air so Silo never overflows
                double inFlightUnits = GetInFlightTotalUnits();
                if (econ.TotalSiloStored + inFlightUnits >= econ.MaxSiloCapacity - 0.01 &&
                    !_playerInRange.FirstForgeCargo().HasValue)
                {
                    SetDepositing(false);
                    if (_fullSiloWarnCooldown <= 0f)
                    {
                        _fullSiloWarnCooldown = 10f;
                        FloatingTextManager.Spawn(
                            transform.position + (ForestArtStyle.Detailed
                                ? new Vector3(0f, .8f, -4.9f) : Vector3.up * 2.3f),
                            FullSiloHint(),
                            new Color(1f, 0.42f, 0.32f),
                            1.05f,
                            1.3f);
                    }
                    return;
                }
            }

            SetDepositing(true);
            _startingLootCount = Mathf.Max(_startingLootCount, _playerInRange.currentCapacity);

            float interval = Mathf.Max(
                _minDepositInterval,
                _baseDepositInterval - (_startingLootCount * _intervalReductionPerLoot)
            );

            _depositTimer += Time.deltaTime;

            while (_depositTimer >= interval && _playerInRange.currentCapacity > 0)
            {
                ResourceType? onlyType = null;
                if (econ != null && econ.TotalSiloStored + GetInFlightTotalUnits() >= econ.MaxSiloCapacity - 0.01)
                {
                    onlyType = _playerInRange.FirstForgeCargo();
                    if (!onlyType.HasValue) break;
                }
                if (!_playerInRange.TryTakeOneLoot(out var loot, out var stack, onlyType)) break;
                _depositTimer -= interval;
                if (loot != null)
                    StartLootFlight(loot);
                else
                    OnLootDroppedIntoShredder(stack.ResourceType, stack.StackAmount);
            }
        }

        private static string FullSiloHint()
        {
            var quest = ForestExpedition.Instance;
            if (quest == null || quest.CopperUnlocked) return "Siloz plin · Mărește turația sau capacitatea.";
            if (quest.LoggingCampBuilt && quest.SeveredRoots == 2 &&
                InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades) && upgrades.GetLevel(UpgradeType.ShredderBlades) < 2)
                return "Siloz plin · [B] → Tocător → Lame. Poți instala al doilea nivel.";
            var shredder = MegaShredderController.Instance;
            bool menuOpen = (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen) ||
                            (ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen) ||
                            (SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen);
            if (shredder != null && !shredder.IsOverheated && !shredder.IsOverclockActive && !menuOpen)
                return "Siloz plin · [F] accelerează tocătorul.";
            if (quest.Stage == ForestStage.Repaired && (quest.TargetHealth > 1f || !quest.NeedsBiomass))
                return "Tocătorul lucrează · Atacă fisura marcată pe radar.";
            return "Siloz plin · Rucsacul are prioritate la descărcare.";
        }

        internal bool HasSpaceAfterPlayerDelivery(double freeSpace, double droneCargo)
        {
            double reserved = GetInFlightTotalUnits();
            if (_playerInRange != null)
            {
                reserved += _playerInRange.TotalCarriedUnits;
                var forgeCargo = _playerInRange.FirstForgeCargo();
                if (forgeCargo.HasValue) reserved -= _playerInRange.GetCarriedUnits(forgeCargo.Value);
            }
            // An unoccupied depot retains its original single-stack overflow for compressed drone loads.
            return reserved <= 0 || freeSpace >= reserved + droneCargo;
        }

        private double GetInFlightTotalUnits()
        {
            double sum = 0.0;
            for (int i = 0; i < _flyingLoot.Count; i++)
                if (!EconomyManager.BypassesSilo(_flyingLoot[i].ResourceType))
                    sum += _flyingLoot[i].StackAmount;
            return sum;
        }

        private void SetDepositing(bool depositing)
        {
            if (_isDepositing == depositing)
                return;

            _isDepositing = depositing;

            if (!PlayerCamera.TryGetLocal(out var cam))
                return;

            if (depositing)
                cam.StartZoom();
            else
                cam.StopZoom();
        }

        private bool IsAlreadyFlying(Loot loot)
        {
            for (int i = 0; i < _flyingLoot.Count; i++)
            {
                if (_flyingLoot[i].Loot == loot)
                    return true;
            }
            return false;
        }

        private void StartLootFlight(Loot loot)
        {
            var rb = loot.rigidbody;
            if (rb)
                rb.isKinematic = true;

            loot.ToggleColliders(false);

            _flyingLoot.Add(new FlyingLoot
            {
                Loot = loot,
                ResourceType = loot.resourceType,
                StackAmount = loot.stackAmount,
                StartPosition = loot.transform.position,
                Progress = 0f,
                SpiralAngle = Random.Range(0f, 360f)
            });
        }

        private void ProcessFlyingLoot()
        {
            _toRemoveIndices.Clear();
            Vector3 targetDropPos = MegaShredderController.Instance != null
                ? MegaShredderController.Instance.HopperDropTarget
                : transform.position + Vector3.up * 1.2f;

            for (int i = 0; i < _flyingLoot.Count; i++)
            {
                var flying = _flyingLoot[i];

                if (flying.Loot == null)
                {
                    _toRemoveIndices.Add(i);
                    continue;
                }

                flying.Progress += Time.deltaTime / _lootFlyDuration;
                flying.SpiralAngle += Time.deltaTime * 360f * _spiralStrength;

                if (flying.Progress >= 1f)
                {
                    flying.Loot.DespawnLoot();
                    _toRemoveIndices.Add(i);
                    OnLootDroppedIntoShredder(flying.ResourceType, flying.StackAmount);
                    continue;
                }

                float t = _flyCurve.Evaluate(flying.Progress);
                var basePosition = Vector3.Lerp(flying.StartPosition, targetDropPos, t);

                float archOffset = Mathf.Sin(flying.Progress * Mathf.PI) * _archHeight;
                basePosition.y += archOffset;

                var toBase = (targetDropPos - flying.StartPosition).normalized;
                var perpendicular = Vector3.Cross(toBase, Vector3.up).normalized;
                if (perpendicular.sqrMagnitude < 0.01f)
                    perpendicular = Vector3.Cross(toBase, Vector3.right).normalized;

                float spiralFalloff = 1f - flying.Progress;
                var spiral = Quaternion.AngleAxis(flying.SpiralAngle, toBase) * perpendicular;
                var spiralOffset = spiral * (spiralFalloff * 0.45f);

                var wobble = Mathf.Sin(Time.time * _wobbleFrequency + (flying.Loot.GetHashCode() & 0xFF)) * _wobbleAmplitude;
                var wobbleOffset = perpendicular * (wobble * spiralFalloff);

                flying.Loot.transform.position = basePosition + spiralOffset + wobbleOffset;
                flying.Loot.transform.Rotate(Vector3.up, 420f * Time.deltaTime, Space.World);

                _flyingLoot[i] = flying;
            }

            for (int i = _toRemoveIndices.Count - 1; i >= 0; i--)
            {
                _flyingLoot.RemoveAt(_toRemoveIndices[i]);
            }
        }

        public void ClearFlyingLootForReset()
        {
            for (int i = 0; i < _flyingLoot.Count; i++)
            {
                if (_flyingLoot[i].Loot != null)
                    _flyingLoot[i].Loot.DespawnLoot();
            }
            _flyingLoot.Clear();
            SetDepositing(false);
        }

        private void OnLootDroppedIntoShredder(ResourceType type, double amount)
        {
            transform.TweenComplete();
            transform.TweenPunchScale(Vector3.one * 0.06f, 0.12f);
            if (InstanceHandler.TryGetInstance(out NetworkAudioHelper helper))
                helper.PlayRandom(_pickupSounds, transform.position, Random.Range(_pitchRange.x, _pitchRange.y));

            if (EconomyManager.Instance != null)
            {
                // Always accept the full already-launched compressed stack so overflow units are never lost
                EconomyManager.Instance.DepositToSilo(type, amount, allowSingleStackOverflow: true);
            }
            else if (isServer)
            {
                _woodCount.value += Mathf.Max(1, Mathf.RoundToInt((float)amount));
            }
        }

#if UNITY_EDITOR
        [PurrButton, ContextMenu("Adaugă 500 Credite (Test)")]
        private void Give500Credits()
        {
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.AddCredits(500);
        }
#endif
    }
}
