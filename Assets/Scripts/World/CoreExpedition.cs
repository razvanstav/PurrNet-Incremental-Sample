using System;
using PurrNet;
using UnityEngine;

namespace ProgressiveSample
{
    [Serializable]
    public sealed class CoreExpeditionState
    {
        public double matter;
        public bool regulatorInstalled;
        public int resonators;
        public int seals;
        public float shipmentSeconds;
        public bool won;
    }

    public sealed class CoreExpedition : MonoBehaviour
    {
        public static CoreExpedition Instance { get; private set; }
        public const int ResonatorCount = 3;
        internal const float ShipmentDuration = 24f;
        private static readonly Vector3[] ResonatorOffsets = { new(7, 0, 1840), new(-8, 0, 2080), new(6, 0, 2300) };
        private static readonly Vector3[] SealOffsets = { new(-4.4f, 0, -4.1f), new(4.4f, 0, -4.1f), new(0, 0, -6.5f) };
        private static readonly (int Matter, int Coils, int Ingots, int Capacitors)[] Bills =
        {
            (6000, 120, 35, 40),
            (18000, 240, 65, 75),
            (42000, 420, 120, 145)
        };
        private static readonly Color Signal = new(.35f, 1f, .86f);

        private CoreExpeditionState _state = new();
        private CoreFinaleLandmark _art;
        private Transform _fragment;
        private Transform _fallbackCourier;
        private Transform _leftRotor;
        private Transform _rightRotor;
        private Transform _sealMarker;
        private Vector3 _center;
        private Vector3[] _relayRoute;
        private float _nextStrike;
        private float _nextUnload;
        private float _victoryAt = float.PositiveInfinity;
        private float _nextOreScan;
        private BaseMineable _nearestOre;
        private Vector3 _oreScanOrigin;
        private readonly Collider[] _nearby = new Collider[96];
        private int _resourceMask;

        public bool Open => CrystalExpedition.Instance != null && CrystalExpedition.Instance.MeteoriteUnlocked;
        public bool Won => _state.won;
        public bool FragmentHome => _state.seals == ResonatorCount && _state.shipmentSeconds >= ShipmentDuration;
        internal bool Shipping => _state.seals == ResonatorCount && !FragmentHome;
        public bool AcceptsMatter => Open && _state.seals < ResonatorCount;
        public double StoredMatter => _state.matter;
        public Vector3 EntryPosition => _center + Vector3.forward * 1608f;
        public Vector3 RegulatorPosition => EntryPosition + Vector3.left * 5f;
        public Vector3 ReactorPosition => _center + Vector3.forward * 2450f;
        public Vector3 SeedPosition => _center + new Vector3(4.3f, 0, -3.2f);
        public Vector3 ResonatorPosition(int index) => _center + ResonatorOffsets[index];
        public Vector3 SealPosition(int index) => ReactorPosition + SealOffsets[index];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;

        private void Awake()
        {
            Instance = this;
            var home = FindAnyObjectByType<Base>();
            if (home) _center = new Vector3(home.transform.position.x, 0, home.transform.position.z);
            _resourceMask = 1 << ProceduralNodeFactory.ResolveResourceLayer();
        }

        private void Start()
        {
            var anchors = new Vector3[ResonatorCount];
            for (int i = 0; i < anchors.Length; i++) anchors[i] = ResonatorPosition(i);
            _art = new CoreFinaleLandmark(transform, RegulatorPosition, anchors, ReactorPosition);
            _art.BuildSeed(SeedPosition);
            _art.BuildSeals(new[] { SealPosition(0), SealPosition(1), SealPosition(2) });
            AddTarget("Regulator", RegulatorPosition, 2.4f, -1);
            for (int i = 0; i < ResonatorCount; i++)
            {
                AddTarget($"Rezonator {i + 1}", anchors[i], 2.4f, i);
                AddTarget($"Sigiliu {i + 1}", SealPosition(i), 1.65f, ResonatorCount + i);
            }
            AddTarget("Sămânța Colosului", SeedPosition, 1.45f, ResonatorCount * 2);
            _sealMarker = ForestMachineArt.Part("Sigiliul activ", transform, ProceduralMeshKit.GetPylonHaloMesh(),
                MaterialPalette.Get(Signal, .4f, .2f, Signal * .65f), Vector3.zero, new Vector3(2f, .45f, 2f), Quaternion.identity);
            var marker = ForestMachineArt.Part("Miez eliberat", transform, ProceduralMeshKit.GetCrystalMesh(),
                MaterialPalette.Get(Signal, .65f, .22f, Signal), Vector3.zero, Vector3.one * 1.65f, Quaternion.identity);
            _fragment = marker;
            RefreshLandmark();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            var player = PlayerSuck.LocalInstance;
            if (!Open || !player) return;
            if (AcceptsMatter && Time.time >= _nextUnload && IsReceiverNear(player.transform.position))
            {
                _nextUnload = Time.time + .2f;
                UnloadMatter(player);
            }
            if (Shipping)
            {
                _relayRoute ??= BuildRoute();
                _state.shipmentSeconds = Mathf.Min(ShipmentDuration, _state.shipmentSeconds + Time.deltaTime);
                _fragment.position = FlightPosition;
                _fragment.Rotate(0, 86f * Time.deltaTime, 0);
                if (FinalApproach && PlayerUpgrades.DroneCount == 0) AnimateFallbackCourier();
                if (FragmentHome)
                {
                    RefreshLandmark();
                    SaveManager.Instance?.SaveGame();
                }
            }
            if (Time.unscaledTime >= _victoryAt)
            {
                _victoryAt = float.PositiveInfinity;
                CoreVictoryUI.Show();
            }
        }

        private bool IsReceiverNear(Vector3 position)
        {
            if (FlatDistance(position, RegulatorPosition) < 5f) return true;
            if (!_state.regulatorInstalled) return false;
            for (int i = 0; i <= _state.resonators && i < ResonatorCount; i++)
                if (FlatDistance(position, ResonatorPosition(i)) < 5f) return true;
            return false;
        }

        private void UnloadMatter(PlayerSuck player)
        {
            double carried = player.DrainCarriedUnits(ResourceType.CoreMatter);
            if (carried <= 0) return;
            ReceiveMatter(carried);
            FloatingTextManager.Spawn(player.transform.position + Vector3.up * 2f,
                $"+{carried:0} materie → Miez", Signal);
            SaveManager.Instance?.SaveGame();
        }

        internal void ReceiveMatter(double amount)
        {
            if (AcceptsMatter && amount > 0 && double.IsFinite(amount))
                _state.matter = Math.Min(double.MaxValue, _state.matter + amount);
        }

        internal void MoveLegacyMatter(EconomyManager economy)
        {
            if (!AcceptsMatter || economy == null) return;
            ReceiveMatter(economy.TryConsumeResourceFromSilo(ResourceType.CoreMatter,
                economy.GetSiloAmount(ResourceType.CoreMatter)));
        }

        internal void Hit(int target, PlayerDash source)
        {
            var player = PlayerSuck.LocalInstance;
            if (!Open || Won || player == null || !source || source.gameObject != player.gameObject || Time.time < _nextStrike)
                return;
            var economy = EconomyManager.Instance;
            if (!economy) return;
            Vector3 position;
            string message;
            if (target == -1)
            {
                position = RegulatorPosition;
                if (_state.regulatorInstalled || FlatDistance(position, player.transform.position) > 5f) return;
                UnloadMatter(player);
                if (_state.matter < 1)
                {
                    Hint(position, "Extrage și adu prima unitate de materie cuantică.");
                    return;
                }
                _state.matter -= 1;
                _state.regulatorInstalled = true;
                message = "Regulator pornit · Rezonatorul 1 apare pe radar";
            }
            else if (target < ResonatorCount)
            {
                position = ResonatorPosition(target);
                if (!_state.regulatorInstalled || target < _state.resonators ||
                    FlatDistance(position, player.transform.position) > 5f) return;
                if (target != _state.resonators)
                {
                    Hint(position, $"Montează întâi rezonatorul {_state.resonators + 1}.");
                    return;
                }
                UnloadMatter(player);
                var price = Bills[target];
                if (_state.matter < price.Matter || !economy.TrySpendResonatorParts(price.Coils, price.Ingots, price.Capacitors))
                {
                    Hint(position, "Rezonatorul așteaptă materialele afișate în obiectiv.");
                    return;
                }
                _state.matter -= price.Matter;
                _state.resonators++;
                message = _state.resonators == ResonatorCount ? "Miez alimentat · Lovește sigiliul luminat" : $"Rezonator {_state.resonators}/3 pornit";
            }
            else if (target < ResonatorCount * 2)
            {
                int seal = target - ResonatorCount;
                position = SealPosition(seal);
                if (_state.resonators != ResonatorCount || _state.seals != seal ||
                    FlatDistance(position, player.transform.position) > 3.8f) return;
                _state.seals++;
                WorldVfxManager.SpawnShatterBurst(position, ResourceType.CoreMatter);
                if (_state.seals == ResonatorCount)
                {
                    double surplus = _state.matter;
                    _state.matter = 0;
                    economy.DepositToSilo(ResourceType.CoreMatter, surplus, allowSingleStackOverflow: true);
                    _relayRoute = BuildRoute();
                    _art?.Celebrate();
                    message = "Fragment eliberat · [H] Întoarce-te în poiană";
                }
                else message = $"Sigilii deschise {_state.seals}/3 · Urmărește lumina";
            }
            else
            {
                position = SeedPosition;
                if (!FragmentHome || FlatDistance(position, player.transform.position) > 3.5f) return;
                _state.won = true;
                _victoryAt = Time.unscaledTime + 2.4f;
                message = "Sămânța Colosului a prins viață";
            }

            _nextStrike = Time.time + .55f;
            RefreshLandmark();
            if (Won)
            {
                _art?.CelebrateSeed();
                ProceduralAudioBank.PlayAscension();
            }
            else ProceduralAudioBank.PlayAlloyCrafted();
            WorldVfxManager.SpawnLaserSparks(position + Vector3.up, Signal);
            FloatingTextManager.Spawn(position + Vector3.up * 2f, message, Signal, 1f, 2.2f);
            SaveManager.Instance?.SaveGame();
        }

        private void Hint(Vector3 point, string message)
        {
            _nextStrike = Time.time + 1.2f;
            FloatingTextManager.Spawn(point + Vector3.up * 2.4f, message, Signal, 1f, 1.5f);
        }

        private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        public bool IsLandmarkArea(Vector3 position, float padding = 0)
        {
            if (FlatDistance(position, RegulatorPosition) < 5.2f + padding ||
                FlatDistance(position, ReactorPosition) < 11.5f + padding) return true;
            for (int i = 0; i < ResonatorCount; i++)
                if (FlatDistance(position, ResonatorPosition(i)) < 5f + padding) return true;
            return false;
        }

        private void AddTarget(string label, Vector3 point, float radius, int index)
        {
            var target = new GameObject(label, typeof(SphereCollider), typeof(CoreDashTarget));
            target.transform.SetParent(transform, false);
            target.transform.position = point;
            target.layer = ProceduralNodeFactory.ResolveResourceLayer();
            var trigger = target.GetComponent<SphereCollider>();
            trigger.center = Vector3.up * .55f;
            trigger.radius = radius;
            trigger.isTrigger = true;
            var hit = target.GetComponent<CoreDashTarget>();
            hit.Expedition = this;
            hit.Index = index;
            _targets.Add(trigger);
        }

        private readonly System.Collections.Generic.List<Collider> _targets = new();

        private Vector3 FindOre(Vector3 from, Vector3 receiver)
        {
            if (FlatDistance(from, receiver) > 55f) return receiver;
            if (Time.time >= _nextOreScan || FlatDistance(_oreScanOrigin, from) > 8f)
            {
                _nextOreScan = Time.time + .5f;
                _oreScanOrigin = from;
                _nearestOre = null;
                float nearest = float.MaxValue;
                int count = Physics.OverlapSphereNonAlloc(from, 34f, _nearby, _resourceMask);
                for (int i = 0; i < count; i++)
                {
                    if (!_nearby[i].TryGetComponent(out BaseMineable mineable) || mineable.resourceType != ResourceType.CoreMatter)
                        continue;
                    float distance = (mineable.transform.position - from).sqrMagnitude;
                    if (distance >= nearest || mineable.currentHealth <= 0) continue;
                    nearest = distance;
                    _nearestOre = mineable;
                }
            }
            return _nearestOre && _nearestOre.isActiveAndEnabled ? _nearestOre.transform.position : receiver;
        }

        private Vector3 Objective(PlayerSuck player, EconomyManager economy, out string instruction)
        {
            Vector3 from = player.transform.position;
            if (Won || FragmentHome || Shipping)
            {
                instruction = Won ? "Campanie încheiată · Poți continua să exploatezi planeta." :
                    Shipping ? $"Ultimul fragment e pe drum · {Mathf.CeilToInt(ShipmentDuration - _state.shipmentSeconds)} s. [H] La bază." :
                    "Fragmentul a ajuns · Dash în sămânța de lângă tocător.";
                return SeedPosition;
            }
            if (PlayerUpgrades.PiercingTier < 6)
            {
                instruction = "Din meteorit finanțezi Penetrare VI [B]. Apoi [6] de la bază, spre Miez.";
                return CrystalExpedition.Instance.MeteoriteEntryPosition;
            }
            if (FlatDistance(from, _center) < 9f)
            {
                instruction = "[6] Spre Miezul Cuantic.";
                return EntryPosition;
            }
            double carried = player.GetCarriedUnits(ResourceType.CoreMatter);
            if (!_state.regulatorInstalled)
            {
                bool mine = carried <= 0 && _state.matter < 1;
                instruction = mine ? "Sparge un zăcământ și aspiră materia cuantică." :
                    "Adu materia la regulator. Descarcă prin apropiere, apoi lovește-l cu dash.";
                return mine ? FindOre(from, RegulatorPosition) : RegulatorPosition;
            }
            if (_state.resonators == ResonatorCount)
            {
                instruction = $"Sigilii {_state.seals}/3 · Dash în inelul luminat.";
                return SealPosition(_state.seals);
            }
            var cost = Bills[_state.resonators];
            Vector3 site = ResonatorPosition(_state.resonators);
            string stock = $"Materie {_state.matter:0}/{cost.Matter} · Bobine {economy.CopperCoils}/{cost.Coils} · " +
                $"Lingouri {economy.GoldIngots}/{cost.Ingots} · Cond. {economy.PhotonicCapacitors}/{cost.Capacitors}";
            bool mineMore = _state.matter < cost.Matter;
            bool mineHere = mineMore && carried < cost.Matter - _state.matter && player.currentCapacity < player.maxCapacity;
            string action = mineHere ? "Extrage materie lângă soclu." : mineMore ? "Descarcă lângă soclu sau la un releu." :
                economy.CopperCoils < cost.Coils || economy.GoldIngots < cost.Ingots || economy.PhotonicCapacitors < cost.Capacitors
                    ? "Instalațiile din inelele anterioare produc piesele." : "Dash în soclu pentru montaj.";
            instruction = $"Rezonator {_state.resonators + 1}/3 · {action}\n{stock}";
            return mineHere ? FindOre(from, site) : site;
        }

        public string ObjectiveText
        {
            get
            {
                var player = PlayerSuck.LocalInstance;
                var economy = EconomyManager.Instance;
                if (!Open || !player || !economy) return "";
                Vector3 target = Objective(player, economy, out string text);
                float distance = FlatDistance(player.transform.position, target);
                return Won || distance < 5f ? text : $"{BiomeRingCatalog.GetCardinalDirectionRO(player.transform.position, target)} {distance:0} m · {text}";
            }
        }

        public bool TryGetObjectivePosition(out Vector3 target)
        {
            target = default;
            var player = PlayerSuck.LocalInstance;
            var economy = EconomyManager.Instance;
            if (!Open || Won || !player || !economy) return false;
            target = Objective(player, economy, out _);
            return true;
        }

        private Vector3[] BuildRoute()
        {
            var relays = FieldRelayManager.Instance;
            return new[]
            {
                ReactorPosition, ResonatorPosition(2), ResonatorPosition(1), ResonatorPosition(0), RegulatorPosition,
                relays ? relays.CrystalRelayPosition : CrystalExpedition.Instance.CrystalEntryPosition,
                relays ? relays.GoldRelayPosition : GoldExpedition.Instance.GoldEntryPosition,
                relays && relays.QuarryRelayBuilt ? relays.QuarryRelayPosition : CopperExpedition.Instance.QuarryEntryPosition,
                _center + new Vector3(-12f, 0, 16f), _center + new Vector3(0, 0, .35f)
            };
        }

        internal bool FinalApproach => Shipping && _state.shipmentSeconds >= ShipmentDuration - 6f;
        internal Vector3 CourierPosition => FlightPosition + Vector3.up *
            Mathf.Lerp(.55f, 1.6f, Mathf.InverseLerp(ShipmentDuration - 1f, ShipmentDuration, _state.shipmentSeconds));

        private void AnimateFallbackCourier()
        {
            if (!_fallbackCourier)
            {
                _fallbackCourier = new GameObject("Drona de livrare").transform;
                _fallbackCourier.SetParent(transform, false);
                ForestMachineArt.BuildDrone(_fallbackCourier, HarvestDrone.GetRotorMesh(),
                    MaterialPalette.Get(Signal, .5f, .2f, Signal), out _leftRotor, out _rightRotor, out _, out _);
            }
            _fallbackCourier.gameObject.SetActive(true);
            _fallbackCourier.SetPositionAndRotation(CourierPosition, Quaternion.Euler(0, 143f, 0));
            _leftRotor.Rotate(Vector3.up, 920f * Time.deltaTime);
            _rightRotor.Rotate(Vector3.up, -920f * Time.deltaTime);
        }
        internal Vector3 FlightPosition
        {
            get
            {
                _relayRoute ??= BuildRoute();
                float elapsed = _state.shipmentSeconds;
                if (elapsed < 2)
                    return ReactorPosition + Vector3.up * Mathf.Lerp(1.7f, 7f, elapsed / 2);
                if (FinalApproach)
                {
                    float t = Mathf.SmoothStep(0f, 1f, (elapsed - (ShipmentDuration - 6f)) / 6f);
                    Vector3 start = _relayRoute[^2] + Vector3.up * 3.5f;
                    Vector3 end = MegaShredderController.Instance ? MegaShredderController.Instance.HopperDropTarget : _relayRoute[^1] + Vector3.up * 1.6f;
                    return Vector3.Lerp(start, end, t);
                }
                float phase = Mathf.Clamp01((elapsed - 2f) / (ShipmentDuration - 8f)) * (_relayRoute.Length - 2);
                int index = Mathf.Min(Mathf.FloorToInt(phase), _relayRoute.Length - 3);
                float step = phase - index;
                return Vector3.Lerp(_relayRoute[index], _relayRoute[index + 1], step) +
                    Vector3.up * (Mathf.Lerp(7f, 3.5f, phase / (_relayRoute.Length - 2)) + 2.5f * Mathf.Sin(step * Mathf.PI));
            }
        }

        private void RefreshLandmark()
        {
            _art?.Refresh(Open, _state.regulatorInstalled, _state.resonators, _state.seals == ResonatorCount);
            _art?.RefreshSeed(FragmentHome, Won);
            _art?.RefreshSeals(_state.seals, Open && _state.resonators == ResonatorCount);
            if (_fragment) _fragment.gameObject.SetActive(Open && Shipping);
            if (_fallbackCourier) _fallbackCourier.gameObject.SetActive(false);
            if (_targets.Count > 0)
            {
                _targets[0].enabled = Open && !_state.regulatorInstalled;
                for (int i = 0; i < ResonatorCount; i++)
                {
                    _targets[1 + i * 2].enabled = Open && _state.regulatorInstalled && i == _state.resonators;
                    _targets[2 + i * 2].enabled = Open && _state.resonators == ResonatorCount && i == _state.seals;
                }
                _targets[^1].enabled = Open && FragmentHome && !Won;
            }
            if (_sealMarker)
            {
                bool striking = Open && _state.resonators == ResonatorCount && _state.seals < ResonatorCount;
                _sealMarker.gameObject.SetActive(striking);
                if (striking) _sealMarker.position = SealPosition(_state.seals) + Vector3.up * .96f;
            }
            ForestExpedition.Instance?.RefreshSeedVisibility();
        }

        internal void RefreshAccess() => RefreshLandmark();
        public CoreExpeditionState CaptureState() => _state;
        public void RestoreState(CoreExpeditionState state)
        {
            _state = state ?? new CoreExpeditionState();
            _state.matter = double.IsFinite(_state.matter) ? Math.Max(0, _state.matter) : 0;
            _state.resonators = _state.regulatorInstalled ? Mathf.Clamp(_state.resonators, 0, ResonatorCount) : 0;
            _state.seals = _state.resonators == ResonatorCount ? Mathf.Clamp(_state.seals, 0, ResonatorCount) : 0;
            _state.shipmentSeconds = _state.seals == ResonatorCount && float.IsFinite(_state.shipmentSeconds)
                ? Mathf.Clamp(_state.shipmentSeconds, 0, ShipmentDuration) : 0;
            _state.won &= FragmentHome;
            _relayRoute = null;
            _nextStrike = 0f;
            _nextUnload = 0f;
            _victoryAt = float.PositiveInfinity;
            RefreshLandmark();
        }
    }

    internal sealed class CoreDashTarget : MonoBehaviour, IMineable
    {
        internal CoreExpedition Expedition;
        internal int Index;
        public void OnDashHit(PlayerDash dash) => Expedition.Hit(Index, dash);
    }
}
