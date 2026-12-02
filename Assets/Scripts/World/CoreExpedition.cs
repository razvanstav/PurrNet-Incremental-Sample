using System;
using PurrNet;
using UnityEngine;

namespace ProgressiveSample
{
    [Serializable]
    public sealed class CoreExpeditionState
    {
        public double meteoriteDelivered;
        public double matter;
        public bool regulatorInstalled;
        public int resonators;
        public int seals;
        public float shipmentSeconds;
        public bool won;
        public bool victoryPromptPending;
        public ImpactSalvageState salvage;
    }

    public sealed class CoreExpedition : MonoBehaviour
    {
        public static CoreExpedition Instance { get; private set; }
        public const int ResonatorCount = 3;
        public const int MeteoriteDeliveryGoal = 15000;
        private const int LegacyMeteoriteDeliveryGoal = 12000;
        internal const float ShipmentDuration = 24f;
        private static readonly Vector3[] ResonatorOffsets = { new(7, 0, 1840), new(-8, 0, 2080), new(6, 0, 2300) };
        private static readonly Vector3[] SealOffsets = { new(-4.4f, 0, -4.1f), new(4.4f, 0, -4.1f), new(0, 0, -6.5f) };
        private static readonly (int Matter, int Coils, int Ingots, int Capacitors)[] Bills =
        {
            (10000, 190, 55, 65),
            (30000, 380, 100, 120),
            (66000, 660, 190, 230)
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
        private ResourceType _oreScanType;
        private Vector3 _oreScanOrigin;
        private readonly Collider[] _nearby = new Collider[96];
        private int _resourceMask;
        internal ImpactSalvage Salvage { get; private set; }

        public bool Open => CrystalExpedition.Instance != null && CrystalExpedition.Instance.MeteoriteUnlocked;
        public bool DrillMaterialsReady => _state.meteoriteDelivered >= MeteoriteDeliveryGoal;
        public string MeteoriteProgress => $"{Math.Floor(_state.meteoriteDelivered):0}/{MeteoriteDeliveryGoal} meteorit livrat";
        public bool Won => _state.won;
        public bool FragmentHome => _state.seals == ResonatorCount && _state.shipmentSeconds >= ShipmentDuration;
        internal bool Shipping => _state.seals == ResonatorCount && !FragmentHome;
        public bool AcceptsMatter => Open && _state.seals < ResonatorCount;
        public double StoredMatter => _state.matter;
        public Vector3 EntryPosition => _center + Vector3.forward * 1608f;
        internal Vector3 ImpactSurveyPosition => _center + new Vector3(7.5f, 0,
            BiomeRingCatalog.GetByResource(ResourceType.Meteorite).InnerRadius + 14f);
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
            Salvage = new ImpactSalvage(this);
            Salvage.Restore(_state.salvage = new ImpactSalvageState());
            _resourceMask = 1 << ProceduralNodeFactory.ResolveResourceLayer();
        }

        private void Start()
        {
            var anchors = new Vector3[ResonatorCount];
            for (int i = 0; i < anchors.Length; i++) anchors[i] = ResonatorPosition(i);
            _art = new CoreFinaleLandmark(this, RegulatorPosition, anchors, ReactorPosition);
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
            if (!Open) return;
            Salvage.Tick(player);
            if (!player) return;
            _art?.Animate(player.transform.position, _state.resonators, _state.seals,
                (float)(_state.meteoriteDelivered / MeteoriteDeliveryGoal));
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
                if (!WorkshopUI.ReducedMotion) _fragment.Rotate(0, 86f * Time.deltaTime, 0);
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

        internal void MoveLegacyMatter(EconomyManager economy, bool usesPreviousMeteoriteGoal)
        {
            if (!Open || economy == null) return;
            // A purchased drill or an installed regulator survives the introduction of the shipment.
            if (PlayerUpgrades.PiercingTier >= 6 || _state.regulatorInstalled || _state.matter >= 1)
                _state.meteoriteDelivered = MeteoriteDeliveryGoal;
            else
                _state.meteoriteDelivered = Math.Min(MeteoriteDeliveryGoal,
                    Math.Max(_state.meteoriteDelivered, economy.GetSiloAmount(ResourceType.Meteorite)));
            if (usesPreviousMeteoriteGoal && _state.meteoriteDelivered >= LegacyMeteoriteDeliveryGoal)
                _state.meteoriteDelivered = MeteoriteDeliveryGoal;
            if (!AcceptsMatter) return;
            ReceiveMatter(economy.TryConsumeResourceFromSilo(ResourceType.CoreMatter,
                economy.GetSiloAmount(ResourceType.CoreMatter)));
        }

        internal void RecordMeteoriteDelivery(double accepted)
        {
            if (Open && !DrillMaterialsReady)
                _state.meteoriteDelivered = Math.Min(MeteoriteDeliveryGoal, _state.meteoriteDelivered + accepted);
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
                _state.victoryPromptPending = true;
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

        internal void AcknowledgeVictory()
        {
            if (!_state.victoryPromptPending) return;
            _state.victoryPromptPending = false;
            _victoryAt = float.PositiveInfinity;
            SaveManager.Instance?.SaveGame();
        }

        private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        internal MachineStatus ReadRegulator()
        {
            string stock = $"Materie stocată {MachineStatus.Quantity(StoredMatter)}";
            if (_state.regulatorInstalled)
                return new MachineStatus("Regulator cuantic", "", "Regulator activ", stock, WorkshopUI.Mint);
            return StoredMatter >= 1
                ? new MachineStatus("Regulator cuantic", "Dash", "Gata de pornire", stock, WorkshopUI.Honey)
                : new MachineStatus("Regulator cuantic", "", "Așteaptă materie", $"Materie {Math.Floor(StoredMatter):0}/1", WorkshopUI.Muted);
        }

        internal MachineStatus ReadResonator(int index)
        {
            string title = $"Rezonator {index + 1}";
            if (index < _state.resonators)
                return new MachineStatus(title, "", "Alimentează reactorul", $"Rezonatoare active {_state.resonators}/{ResonatorCount}", WorkshopUI.Mint);
            if (!_state.regulatorInstalled || index > _state.resonators)
                return new MachineStatus(title, "", "Montaj blocat",
                    !_state.regulatorInstalled ? "Pornește regulatorul cuantic" : $"Montează rezonatorul {_state.resonators + 1}", WorkshopUI.Muted);
            var cost = Bills[index];
            var econ = EconomyManager.Instance;
            if (!econ) return new MachineStatus(title, "", "În așteptare", "", WorkshopUI.Muted);
            if (StoredMatter < cost.Matter) return Missing("Materie", StoredMatter, cost.Matter);
            if (econ.CopperCoils < cost.Coils) return Missing("Bobine", econ.CopperCoils, cost.Coils);
            if (econ.GoldIngots < cost.Ingots) return Missing("Lingouri", econ.GoldIngots, cost.Ingots);
            if (econ.PhotonicCapacitors < cost.Capacitors) return Missing("Condensatoare", econ.PhotonicCapacitors, cost.Capacitors);
            return new MachineStatus(title, "Dash", "Gata de montaj", "Toate piesele sunt disponibile", WorkshopUI.Honey);

            MachineStatus Missing(string part, double available, int required) =>
                new MachineStatus(title, "", "Așteaptă materiale", $"{part} {Math.Floor(available):0}/{required}",
                    WorkshopUI.Muted, (float)(available / required));
        }

        internal MachineStatus ReadReactor()
        {
            const string title = "Reactor cuantic";
            if (Shipping)
                return new MachineStatus(title, "H · Bază", "Expediază fragmentul",
                    $"Sosește în {Mathf.CeilToInt(ShipmentDuration - _state.shipmentSeconds)} s", WorkshopUI.Mint, _state.shipmentSeconds / ShipmentDuration);
            if (FragmentHome)
                return new MachineStatus(title, "H · Bază", "Fragment livrat", "Destinație · Poiana de start", WorkshopUI.Mint, 1f);
            if (_state.resonators < ResonatorCount)
                return new MachineStatus(title, "", "Așteaptă alimentare", $"Rezonatoare active {_state.resonators}/{ResonatorCount}",
                    WorkshopUI.Muted, _state.resonators / (float)ResonatorCount);
            return new MachineStatus(title, "Dash", $"Sigilii deschise {_state.seals}/{ResonatorCount}", "Lovește sigiliul luminat",
                WorkshopUI.Honey, _state.seals / (float)ResonatorCount);
        }

        public bool IsLandmarkArea(Vector3 position, float padding = 0)
        {
            if (Salvage != null && Salvage.IsWorksite(position, padding)) return true;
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

        private Vector3 FindOre(Vector3 from, Vector3 receiver, ResourceType resource = ResourceType.CoreMatter)
        {
            if (FlatDistance(from, receiver) > 55f) return receiver;
            if (Time.time >= _nextOreScan || _oreScanType != resource || FlatDistance(_oreScanOrigin, from) > 8f)
            {
                _nextOreScan = Time.time + .5f;
                _oreScanType = resource;
                _oreScanOrigin = from;
                _nearestOre = null;
                float nearest = float.MaxValue;
                int count = Physics.OverlapSphereNonAlloc(from, 34f, _nearby, _resourceMask);
                for (int i = 0; i < count; i++)
                {
                    if (!_nearby[i].TryGetComponent(out BaseMineable mineable) || mineable.resourceType != resource)
                        continue;
                    float distance = (mineable.transform.position - from).sqrMagnitude;
                    if (distance >= nearest || mineable.currentHealth <= 0) continue;
                    nearest = distance;
                    _nearestOre = mineable;
                }
            }
            return _nearestOre && _nearestOre.isActiveAndEnabled ? _nearestOre.transform.position : receiver;
        }

        internal MissionObjective ReadMission(PlayerSuck player, EconomyManager economy)
        {
            Vector3 from = player.transform.position;
            if (Won)
                return new MissionObjective(6, "Un lăstar în poiană",
                    "Unde ai adus primul braț de lemne a crescut un lăstar. Drona încă face drumul dintre ateliere, dar acum are un copac la care să se întoarcă.",
                    PlayerUpgrades.PiercingTier >= 6 ? "Poți continua să explorezi cele șase inele." :
                        ExpeditionJournal.EntryRequirement(6), "Poiana de start", null, availableAtWorkshop: PlayerUpgrades.PiercingTier < 6);
            if (FragmentHome || Shipping)
                return new MissionObjective(6, "Înapoi la sămânță",
                    "Releele pe care le-ai ridicat trec fragmentul din inel în inel. În poiana de start, sămânța Colosului îl așteaptă.",
                    Shipping ? "Revino la bază cu [H] și așteaptă fragmentul." : "Atinge sămânța cu [Spațiu] pentru a o trezi.",
                    "Sămânța de lângă tocător", SeedPosition, Shipping ? $"{Mathf.CeilToInt(ShipmentDuration - _state.shipmentSeconds)} s" : "");
            if (PlayerUpgrades.PiercingTier < 6)
            {
                bool ready = false;
                string funds = "";
                string budgetStep = "";
                if (InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades))
                {
                    var def = upgrades.GetDefinition(UpgradeType.PiercingTier);
                    var price = def.GetCostBig(upgrades.GetLevel(UpgradeType.PiercingTier));
                    ready = economy.Credits >= price;
                    funds = $"{ExpeditionJournal.CreditAmount(economy.Credits.Floor())} / {ExpeditionJournal.CreditAmount(price)} Cr";
                    budgetStep = ready ? $"{ExpeditionJournal.CreditAmount(price)} Cr disponibile" :
                        $"Mai ai de strâns {ExpeditionJournal.CreditAmount((price - economy.Credits).Ceiling())} Cr";
                }
                Vector3 entry = CrystalExpedition.Instance.MeteoriteEntryPosition;
                string budgetAndShipment = $"{MeteoriteProgress}\n{funds}";
                if (ready && DrillMaterialsReady)
                    return new MissionObjective(5, "Trecerea către Miez", "Ai strâns destul pentru ultima treaptă de perforare. Din atelier, drumul duce până în inelul al șaselea.",
                        "Cumpără Perforare T6 în [B] → Explorator.", "Explorator", null, funds, budgetStep, availableAtWorkshop: true);
                bool deliver = player.currentCapacity >= player.maxCapacity || (!DrillMaterialsReady &&
                    player.GetCarriedUnits(ResourceType.Meteorite) >= MeteoriteDeliveryGoal - _state.meteoriteDelivered);
                bool inField = BiomeRingCatalog.GetAtDistance(FlatDistance(from, _center)).ResourceType == ResourceType.Meteorite;
                if (inField && Salvage.InYard(from) && (Salvage.Hook >= 0 || !deliver))
                {
                    var work = TitaniumPlateRoute.Current(from);
                    return new MissionObjective(5, work.Title, work.Story, work.Action, work.Landmark, work.Position,
                        budgetAndShipment, work.Progress);
                }
                Vector3 target = deliver ? _center : inField ? FindOre(from, _center + Quaternion.AngleAxis(1.7f, Vector3.up) * (from - _center), ResourceType.Meteorite) : entry;
                return new MissionObjective(5, "Pietre căzute din cer", "Atelierul pregătește burghiul pentru Miez. Fiecare fragment de meteorit livrat prin tocător sau releu contează pentru comandă și poate fi vândut.",
                    deliver ? "Livrează la un releu sau revino cu [H] la tocător." : FlatDistance(from, _center) <= 9f ?
                    "Pleacă cu [5] spre troliul din crater." : "Extrage meteorit sau caută troliul pe fișa plăcii.",
                    deliver ? "Tocătorul din poiană" : "Câmpul de meteoriți", target, budgetAndShipment,
                    DrillMaterialsReady ? budgetStep : MeteoriteProgress, availableAtWorkshop: !deliver && FlatDistance(from, _center) <= 9f);
            }
            double carried = player.GetCarriedUnits(ResourceType.CoreMatter);
            bool needsMatter = !_state.regulatorInstalled ? StoredMatter < 1 :
                _state.resonators < ResonatorCount && StoredMatter < Bills[_state.resonators].Matter;
            if (needsMatter && carried == 0 && player.currentCapacity >= player.maxCapacity)
                return new MissionObjective(6, "Loc pentru materie", "Regulatorul și soclurile descarcă numai materie cuantică. Tocătorul primește celelalte materiale din rucsac.",
                    "Descarcă rucsacul la tocător. [H] te aduce acasă.", "Tocătorul din poiană", _center);
            if (FlatDistance(from, _center) <= 9f)
                return new MissionObjective(6, "Ultima stație", "Dincolo de meteoriți se află regulatorul Miezului. De acolo poate porni ultima legătură cu poiana.",
                    "Pleacă de la bază cu [6].", "Intrarea în Miez", EntryPosition, availableAtWorkshop: true);
            if (!_state.regulatorInstalled)
            {
                bool mine = carried + StoredMatter < 1;
                return new MissionObjective(6, "Bătăile Miezului", "Un singur fragment ajunge pentru a porni regulatorul. Apoi lumina lui îți va arăta primul rezonator.",
                    mine ? "Sparge un zăcământ și aspiră materia cuantică." : "Apropie-te de regulator și lovește-l cu [Spațiu].",
                    mine ? "Zona regulatorului" : "Regulatorul", mine ? FindOre(from, RegulatorPosition) : RegulatorPosition);
            }
            if (_state.resonators == ResonatorCount)
                return new MissionObjective(6, "Sigiliile reactorului", "Cei trei rezonatori țin reactorul stabil. Un singur sigiliu se luminează pe rând.",
                    "Lovește inelul luminat cu [Spațiu].", "Sigiliul activ", SealPosition(_state.seals), $"{_state.seals}/{ResonatorCount} deschise");

            var cost = Bills[_state.resonators];
            Vector3 site = ResonatorPosition(_state.resonators);
            bool mineMore = StoredMatter < cost.Matter;
            bool mining = mineMore && carried < cost.Matter - StoredMatter && player.currentCapacity < player.maxCapacity;
            bool needsCoils = economy.CopperCoils < cost.Coils;
            bool needsIngots = economy.GoldIngots < cost.Ingots;
            bool needsCapacitors = economy.PhotonicCapacitors < cost.Capacitors;
            string action = mining ? "Extrage materie lângă soclu." : mineMore ? "Apropie-te de soclu pentru a descărca." :
                needsCoils ? "Așteaptă bobinele de cupru de la excavator." : needsIngots ? "Așteaptă lingourile de la sonda de aur." :
                needsCapacitors ? "Așteaptă condensatoarele de la presa de cristal." : "Montează rezonatorul cu [Spațiu].";
            string matter = $"Materie {Math.Min(Math.Floor(StoredMatter), cost.Matter):0}/{cost.Matter}";
            string coils = $"Bobine {Math.Min(economy.CopperCoils, cost.Coils)}/{cost.Coils}";
            string ingots = $"Lingouri {Math.Min(economy.GoldIngots, cost.Ingots)}/{cost.Ingots}";
            string capacitors = $"Condensatoare {Math.Min(economy.PhotonicCapacitors, cost.Capacitors)}/{cost.Capacitors}";
            string stock = $"{matter} · {coils}\n{ingots} · {capacitors}";
            string step = mineMore ? matter : needsCoils ? coils : needsIngots ? ingots : needsCapacitors ? capacitors : "Toate piesele sunt gata";
            return new MissionObjective(6, _state.resonators switch { 0 => "Pulsul de la intrare", 1 => "Ecoul din adânc", _ => "Ultimul rezonator" },
                "Fiecare rezonator duce pulsul regulatorului mai aproape de reactor. Montează-l cu materie din Miez și piese din cele trei ateliere.",
                action, mining ? "Zona de extracție" : "Soclul rezonatorului", mining ? FindOre(from, site) : site, stock, step, usesCopperCoils: true);
        }

        public string ObjectiveText => Open && PlayerSuck.LocalInstance && EconomyManager.Instance
            ? ReadMission(PlayerSuck.LocalInstance, EconomyManager.Instance).Summary : "";

        public bool TryGetObjectivePosition(out Vector3 target)
        {
            target = default;
            if (!Open || Won || !PlayerSuck.LocalInstance || !EconomyManager.Instance) return false;
            var mission = ReadMission(PlayerSuck.LocalInstance, EconomyManager.Instance);
            target = mission.Position;
            return mission.HasTarget;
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
            Salvage?.SetOpen(Open);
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
            Salvage?.Restore(_state.salvage ??= new ImpactSalvageState());
            _state.meteoriteDelivered = double.IsFinite(_state.meteoriteDelivered)
                ? Math.Clamp(_state.meteoriteDelivered, 0, MeteoriteDeliveryGoal) : 0;
            _state.matter = double.IsFinite(_state.matter) ? Math.Max(0, _state.matter) : 0;
            _state.resonators = _state.regulatorInstalled ? Mathf.Clamp(_state.resonators, 0, ResonatorCount) : 0;
            _state.seals = _state.resonators == ResonatorCount ? Mathf.Clamp(_state.seals, 0, ResonatorCount) : 0;
            _state.shipmentSeconds = _state.seals == ResonatorCount && float.IsFinite(_state.shipmentSeconds)
                ? Mathf.Clamp(_state.shipmentSeconds, 0, ShipmentDuration) : 0;
            _state.won &= FragmentHome;
            _state.victoryPromptPending &= _state.won;
            _relayRoute = null;
            _nextStrike = 0f;
            _nextUnload = 0f;
            _victoryAt = _state.victoryPromptPending ? Time.unscaledTime + 2.4f : float.PositiveInfinity;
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
