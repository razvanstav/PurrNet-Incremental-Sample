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
            public Vector3 StartScale;
            public Vector3? RelayPosition;
            public Vector3 IntakePosition;
            public bool QuarryShipment;
            public float Duration;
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
            DetachIncomingCargo();
            base.OnDestroy();
            UnsubscribeShopInput();
            SetDepositing(false);
            if (_subscribedEconomy != null)
            {
                _subscribedEconomy.OnCreditsChanged -= OnEconomyCreditsChanged;
                _subscribedEconomy = null;
            }
        }

        protected override void OnDespawned()
        {
            DetachIncomingCargo();
            base.OnDespawned();
        }

        private void DetachIncomingCargo()
        {
            if (_flyingLoot.Count == 0) return;
            SaveManager.Instance?.RememberDepot(this);
            ClearFlyingLootForReset();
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
                if (EconomyManager.Instance == null || AvailableSiloSpace(EconomyManager.Instance) > .001 ||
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
                if (AvailableSiloSpace(econ) <= .001 && !_playerInRange.FirstForgeCargo().HasValue)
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
                double free = econ != null ? AvailableSiloSpace(econ) : double.PositiveInfinity;
                if (!_playerInRange.TryTakeDelivery(free, out var stack)) break;
                var loot = _playerInRange.SpawnDeliveryLoot(stack);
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
            if (quest == null || quest.CopperUnlocked) return "Siloz plin · [B] Mărește capacitatea";
            if (quest.SeveredRoots == 2 && InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades) &&
                upgrades.GetExpeditionLock(UpgradeType.ShredderBlades) == null)
            {
                int level = upgrades.GetLevel(UpgradeType.ShredderBlades);
                var blades = upgrades.GetDefinition(UpgradeType.ShredderBlades);
                if (blades && !upgrades.IsMaxed(blades) && EconomyManager.Instance.Credits >= blades.GetCostBig(level))
                    return $"Siloz plin · [B] Lame paralele, nivelul {level + 1}";
            }
            var shredder = MegaShredderController.Instance;
            if (shredder != null && !shredder.IsOverheated && !shredder.IsOverclockActive)
                return "Siloz plin · [F] Accelerează";
            if (quest.Stage == ForestStage.Repaired && (quest.TargetHealth > 1f || !quest.NeedsBiomass))
                return "Atacă fisura de pe radar";
            return "Siloz plin · Descărcare în așteptare";
        }

        internal bool HasSpaceAfterPlayerDelivery(double freeSpace, double droneCargo)
        {
            double reserved = GetInFlightTotalUnits();
            if (_playerInRange != null) reserved += _playerInRange.SiloBoundUnits();
            // An unoccupied depot retains its original single-stack overflow for compressed drone loads.
            return reserved <= 0 || freeSpace >= reserved + droneCargo;
        }

        internal double AvailableSiloSpace(EconomyManager economy) =>
            economy.MaxSiloCapacity - economy.TotalSiloStored - GetInFlightTotalUnits();

        internal void CollectIncomingUnits(double[] totals, List<SavedQuarryDelivery> gallery)
        {
            foreach (var flight in _flyingLoot)
            {
                totals[(int)flight.ResourceType] += flight.StackAmount;
                if (flight.QuarryShipment)
                    gallery.Add(new SavedQuarryDelivery { position = flight.RelayPosition.Value, units = flight.StackAmount });
            }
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

        private void StartLootFlight(Loot loot) =>
            Launch(loot, loot.resourceType, loot.stackAmount, loot.transform.position, null, false);

        internal void Launch(Loot loot, ResourceType type, double amount, Vector3 start, Vector3? relay, bool quarry)
        {
            if (loot)
            {
                if (loot.rigidbody) loot.rigidbody.isKinematic = true;
                loot.ToggleColliders(false);
            }

            _flyingLoot.Add(new FlyingLoot
            {
                Loot = loot,
                ResourceType = type,
                StackAmount = amount,
                StartPosition = start,
                StartScale = loot ? loot.transform.localScale : Vector3.one,
                RelayPosition = relay,
                IntakePosition = relay.HasValue
                    ? (FieldRelayManager.Instance?.StartCargoFlight(relay.Value, quarry) ?? relay.Value + Vector3.up * 2.35f)
                    : default,
                QuarryShipment = quarry && type == ResourceType.Copper,
                Duration = _lootFlyDuration * (relay.HasValue ? Mathf.Clamp(1f + Vector3.Distance(start, relay.Value) * .09f, 1f, 2.45f) : 1f),
                Progress = 0f,
                SpiralAngle = Random.Range(0f, 360f)
            });
        }

        private void ProcessFlyingLoot()
        {
            Vector3 targetDropPos = MegaShredderController.Instance != null
                ? MegaShredderController.Instance.HopperDropTarget
                : transform.position + Vector3.up * 1.2f;

            for (int i = 0; i < _flyingLoot.Count; i++)
            {
                var flying = _flyingLoot[i];
                if (flying.RelayPosition.HasValue && !EconomyManager.Instance) continue;

                flying.Progress += Time.deltaTime / Mathf.Max(.00001f, flying.Duration);
                flying.SpiralAngle += Time.deltaTime * 360f * _spiralStrength;

                if (flying.Progress >= 1f)
                {
                    _flyingLoot.RemoveAt(i--);
                    if (flying.Loot) flying.Loot.DespawnLoot();
                    if (flying.RelayPosition.HasValue)
                    {
                        double accepted = EconomyManager.Instance.DepositToSilo(flying.ResourceType, flying.StackAmount, allowSingleStackOverflow: true);
                        if (flying.QuarryShipment)
                            CopperExpedition.Instance?.ReceiveQuarryShipment(flying.RelayPosition.Value, accepted);
                        FieldRelayManager.Instance?.ShowArrival(flying.RelayPosition.Value, flying.ResourceType, accepted);
                    }
                    else OnLootDroppedIntoShredder(flying.ResourceType, flying.StackAmount);
                    continue;
                }

                if (!flying.Loot)
                {
                    _flyingLoot[i] = flying;
                    continue;
                }
                if (flying.RelayPosition.HasValue)
                {
                    AnimateRelayFlight(flying);
                    _flyingLoot[i] = flying;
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

        }

        private static void AnimateRelayFlight(FlyingLoot flight)
        {
            var cargo = flight.Loot.transform;
            Vector3 intake = flight.IntakePosition;
            Vector3 span = intake - flight.StartPosition;
            Vector3 side = Vector3.Cross(span, Vector3.up).normalized;
            float t = flight.Progress;
            float lift = Mathf.Sin(t * Mathf.PI);
            float curl = Mathf.Sin(flight.SpiralAngle * Mathf.Deg2Rad) * .55f;
            cargo.position = Vector3.Lerp(flight.StartPosition, intake, Mathf.SmoothStep(0f, 1f, t))
                + lift * (Vector3.up * Mathf.Min(.85f + span.magnitude * .055f, 1.65f) + side * curl);
            cargo.Rotate(Vector3.up, 155f * Time.deltaTime, Space.World);
            cargo.localScale = flight.StartScale * Mathf.Lerp(1f, .12f, Mathf.InverseLerp(.76f, 1f, t));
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
