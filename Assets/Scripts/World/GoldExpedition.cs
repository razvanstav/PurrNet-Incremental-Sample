using System;
using PurrNet;
using UnityEngine;

namespace ProgressiveSample
{
    [Serializable]
    public sealed class GoldExpeditionState
    {
        public int installedConductors;
        public float damage;
        public bool crystalUnlocked;
    }

    public sealed class GoldExpedition : MonoBehaviour
    {
        public static GoldExpedition Instance { get; private set; }
        public const int ConductorCount = 2;
        public const int ObeliskHealth = 120000;
        private const int FirstIngotCost = 270;
        private const int SecondIngotCost = 1600;
        private const int DischargeDamage = 3200;
        private const float HitRange = 6f;
        private const float FirstStationRadius = 500f;
        private const float SecondStationRadius = 615f;

        private enum Task { Mine, Deposit, Commission, Install, Smelt, Break, Finished }
        private GoldExpeditionState _state = new();
        private Vector3 _center;
        private GoldObelisk _landmark;
        private readonly Collider[] _nearby = new Collider[96];
        private int _resourceMask;
        private BaseMineable _markedOre;
        private float _nextScan;
        private float _nextHint;
        private float _clearedAt = float.NegativeInfinity;

        public bool CrystalUnlocked => _state.crystalUnlocked;
        public int InstalledConductors => _state.installedConductors;
        public int NextIngotCost => InstalledConductors switch { 0 => FirstIngotCost, 1 => SecondIngotCost, _ => 0 };
        public int NextCoilCost => InstalledConductors switch { 0 => 75, 1 => 195, _ => 0 };
        public float RemainingHealth => Mathf.Max(0, ObeliskHealth - _state.damage);
        public Vector3 GoldEntryPosition => _center + Vector3.forward * (GoldRing.InnerRadius + 8f);
        public Vector3 ObeliskPosition => _center + Vector3.forward * (GoldRing.OuterRadius - 2f);
        public Vector3 CurrentSitePosition => InstalledConductors < ConductorCount ? RelaySitePosition(InstalledConductors) : ObeliskPosition;
        public Vector3 RelaySitePosition(int siteIndex) => _center + Vector3.forward * (siteIndex == 0 ? FirstStationRadius : SecondStationRadius);
        private static BiomeRingInfo GoldRing => BiomeRingCatalog.GetByResource(ResourceType.Gold);
        private static bool InGold => CopperExpedition.Instance != null && CopperExpedition.Instance.GoldUnlocked;
        private Vector3 DepotPosition => FieldRelayManager.Instance != null ? FieldRelayManager.Instance.GoldRelayPosition : GoldEntryPosition;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;

        private void Awake()
        {
            Instance = this;
            var home = FindAnyObjectByType<Base>();
            if (home != null) _center = new Vector3(home.transform.position.x, 0f, home.transform.position.z);
            _resourceMask = 1 << ProceduralNodeFactory.ResolveResourceLayer();
        }

        private void Start()
        {
            _landmark = new GoldObelisk(transform, this);
            RefreshLandmark();
        }

        private void Update()
        {
            if (InstalledConductors > 0 && PlayerSuck.LocalInstance)
                _landmark?.Animate(PlayerSuck.LocalInstance.transform.position, InstalledConductors, CrystalUnlocked);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool IsLandmarkArea(Vector3 position, float padding = 0f) =>
            FlatDistance(position, GoldEntryPosition) < 3f + padding ||
            FlatDistance(position, RelaySitePosition(0)) < 4f + padding ||
            FlatDistance(position, RelaySitePosition(1)) < 4f + padding ||
            FlatDistance(position, ObeliskPosition) < 6f + padding;

        private static float FlatDistance(Vector3 a, Vector3 b) =>
            new Vector2(a.x - b.x, a.z - b.z).magnitude;

        private bool InGoldRing(Vector3 position)
        {
            float radius = FlatDistance(position, _center);
            return radius >= GoldRing.InnerRadius && radius < GoldRing.OuterRadius;
        }

        private Task CurrentTask(PlayerSuck player, EconomyManager economy)
        {
            if (CrystalUnlocked) return Task.Finished;
            if (InstalledConductors == ConductorCount) return Task.Break;
            bool built = economy.CopperExtractorBuilt;
            if (!built && economy.GoldIngots >= 1) return Task.Commission;
            if (built && economy.GoldIngots >= NextIngotCost && economy.CopperCoils >= NextCoilCost) return Task.Install;

            // A second shipment can still be mined while the first conductor's stock is being cast.
            int ingotsToMine = !built ? 1 : InstalledConductors == 0 ? FirstIngotCost + SecondIngotCost : NextIngotCost;
            double rawNeeded = (ingotsToMine - economy.GoldIngots) * (double)EconomyManager.GoldPerIngot - economy.GoldOre;
            if (rawNeeded <= 0) return Task.Smelt;
            double carried = player.GetCarriedUnits(ResourceType.Gold);
            if (player.currentCapacity >= player.maxCapacity || carried >= rawNeeded) return Task.Deposit;
            return Task.Mine;
        }

        private Vector3 MiningDestination(Vector3 position)
        {
            if (!InGoldRing(position)) return GoldEntryPosition;
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + .6f;
                _markedOre = null;
                float nearest = float.MaxValue;
                int count = Physics.OverlapSphereNonAlloc(position, 30f, _nearby, _resourceMask);
                for (int i = 0; i < count; i++)
                {
                    var ore = _nearby[i].GetComponentInParent<BaseMineable>();
                    if (ore == null || ore.resourceType != ResourceType.Gold || ore.currentHealth <= 0 ||
                        !InGoldRing(ore.transform.position)) continue;
                    float distance = (ore.transform.position - position).sqrMagnitude;
                    if (distance >= nearest) continue;
                    nearest = distance;
                    _markedOre = ore;
                }
            }
            if (_markedOre != null && _markedOre.isActiveAndEnabled && _markedOre.currentHealth > 0) return _markedOre.transform.position;
            if (FlatDistance(position, CurrentSitePosition) > 40f) return CurrentSitePosition;
            Vector3 radial = position - _center;
            radial.y = 0;
            return _center + Quaternion.AngleAxis(4f, Vector3.up) * radial;
        }

        private Vector3 Destination(Task task, Vector3 position, bool extractorBuilt)
        {
            switch (task)
            {
                case Task.Mine: return MiningDestination(position);
                case Task.Deposit: return DepotPosition;
                case Task.Commission: return InGoldRing(position) ? position : GoldEntryPosition;
                case Task.Smelt: return extractorBuilt ? CurrentSitePosition : GoldEntryPosition;
                case Task.Install: return CurrentSitePosition;
                default: return ObeliskPosition;
            }
        }

        public bool TryGetObjectivePosition(out Vector3 position)
        {
            position = default;
            var player = PlayerSuck.LocalInstance;
            var economy = EconomyManager.Instance;
            if (!InGold || CrystalUnlocked || player == null || economy == null) return false;
            var task = CurrentTask(player, economy);
            position = Destination(task, player.transform.position, economy.CopperExtractorBuilt);
            return task != Task.Commission || FlatDistance(player.transform.position, position) > 3f;
        }

        public string ObjectiveText => InGold && PlayerSuck.LocalInstance && EconomyManager.Instance
            ? (CrystalUnlocked ? (Time.unscaledTime < _clearedAt + 45f ? "Drumul către cristal e liber." : "") :
                ReadMission(PlayerSuck.LocalInstance, EconomyManager.Instance).Summary) : "";

        internal MissionObjective ReadMission(PlayerSuck player, EconomyManager economy)
        {
            var task = CurrentTask(player, economy);
            Vector3 from = player.transform.position;
            bool built = economy.CopperExtractorBuilt;
            Vector3 point = Destination(task, from, built);
            int ingotsNeeded = built ? NextIngotCost : 1;
            string ingots = $"{Mathf.Min(economy.GoldIngots, ingotsNeeded)}/{ingotsNeeded} " + (ingotsNeeded == 1 ? "lingou" : "lingouri");
            string coils = $"{Mathf.Min(economy.CopperCoils, NextCoilCost)}/{NextCoilCost} bobine";
            string stock = built ? $"{ingots} · {coils}" : ingots;
            string cargo = $"În rucsac · {MachineStatus.Quantity(player.GetCarriedUnits(ResourceType.Gold))} aur";
            switch (task)
            {
                case Task.Mine:
                    return new MissionObjective(3, "Aur pentru conductori", "Dincolo de Monolit se văd două socluri goale. Pentru a le lega de Obelisc ai nevoie de aur și bobine de cupru.",
                        FlatDistance(from, _center) <= 9f ? "Pleacă de la bază cu [3] și extrage aur." : "Sparge un filon de aur și aspiră minereul.",
                        _markedOre && _markedOre.transform.position == point ? "Filon de aur" : "Câmpul aurifer", point, stock, cargo,
                        availableAtWorkshop: FlatDistance(from, _center) <= 9f, usesCopperCoils: built);
                case Task.Deposit:
                    return new MissionObjective(3, "Aur la turnătorie", "Terminalul trimite minereul la turnătorie. Din lingouri se vor face contactele celor doi conductori.",
                        built ? "Descarcă aurul la releul mobil." : "Descarcă aurul la terminal.", built ? "Releul de aur" : "Terminalul de aur", point, stock, cargo, usesCopperCoils: built);
                case Task.Commission:
                    return new MissionObjective(3, "Excavatorul din carieră", "Primul lingou pune în funcțiune excavatorul. El va asigura bobinele pentru această frontieră.",
                        "În câmpul aurifer, montează excavatorul și releul cu [G].", "Loc de releu", point, stock);
                case Task.Smelt:
                    return new MissionObjective(3, "Piese pentru Obelisc", "Aurul a ajuns la turnătorie. Poți cerceta următorul soclu cât se toarnă lingourile și sosesc bobinele din carieră.",
                        built && FlatDistance(from, point) > 6f ? "Mergi la soclul marcat cât lucrează atelierul." :
                        economy.GoldIngots < ingotsNeeded ? "Turnătoria pregătește lingourile." : "Excavatorul aduce ultimele bobine.",
                        built ? "Soclul conductorului" : "Terminalul de aur", point, stock, economy.GoldIngots < ingotsNeeded ? ingots : coils, usesCopperCoils: built);
                case Task.Install:
                    return new MissionObjective(3, InstalledConductors == 0 ? "Primul contact" : "Cablul spre Obelisc",
                        InstalledConductors == 0 ? "Din releu pornește un cablu stins. Primul conductor îl va aprinde până la următorul soclu." :
                        "A mai rămas o întrerupere în cablu. După montaj, urmărește-i lumina până la Obelisc.",
                        "Montează conductorul la soclul marcat [Spațiu].", "Soclul conductorului", point, stock, usesCopperCoils: true);
                default:
                    return new MissionObjective(3, "Obeliscul aurifer", "Ambele socluri au prins viață. La capătul circuitului, în miezul Obeliscului se deschide o fisură.",
                        "Lovește miezul cu [Spațiu].", "Obeliscul aurifer", point, $"Obelisc · {Mathf.CeilToInt(RemainingHealth)}/{ObeliskHealth} PV");
            }
        }

        internal void Hit(int site, PlayerDash dash)
        {
            var player = PlayerSuck.LocalInstance;
            if (!InGold || CrystalUnlocked || player == null || dash == null || dash.gameObject != player.gameObject) return;
            bool core = site == ConductorCount;
            Vector3 target = core ? ObeliskPosition : RelaySitePosition(site);
            if (FlatDistance(player.transform.position, target) > HitRange) return;
            Vector3 impact = target + Vector3.up * 2f;
            var economy = EconomyManager.Instance;
            if (!core)
            {
                if (site < InstalledConductors) return;
                if (site != InstalledConductors || economy == null || !economy.CopperExtractorBuilt ||
                    !economy.TrySpendGoldMaterials(NextIngotCost, NextCoilCost))
                {
                    Hint(impact, economy == null || !economy.CopperExtractorBuilt ? "Instalează excavatorul de cupru [G]" :
                        site != InstalledConductors ? "Montează întâi conductorul de la 500 m" :
                        $"Conductorul cere {NextIngotCost} lingouri și {NextCoilCost} bobine");
                    return;
                }
                _state.installedConductors++;
                RefreshLandmark();
                ProceduralAudioBank.PlayAlloyCrafted();
                WorldVfxManager.SpawnLaserSparks(impact, Color.yellow);
                FloatingTextManager.Spawn(impact, InstalledConductors == 1 ? "A doua presă e pornită!\nProducția de lingouri s-a dublat." :
                    "Circuit închis · Miezul Obeliscului este expus!", Color.yellow);
                SaveManager.Instance?.SaveGame();
                return;
            }

            if (InstalledConductors != ConductorCount)
            {
                Hint(impact, $"Circuit deschis · {InstalledConductors}/{ConductorCount} conductoare montate");
                return;
            }
            int hit = DischargeDamage + dash.damage;
            _state.damage = Mathf.Min(ObeliskHealth, _state.damage + hit);
            WorldVfxManager.SpawnLaserSparks(impact, Color.yellow);
            if (RemainingHealth > 0f)
            {
                ProceduralAudioBank.PlayMaterialHit(ResourceType.Gold);
                FloatingTextManager.Spawn(impact, $"Arc −{hit}", Color.yellow);
            }
            else
            {
                _state.crystalUnlocked = true;
                _clearedAt = Time.unscaledTime;
                if (InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades)) upgrades.UnlockCrystal();
                WorldVfxManager.SpawnShatterBurst(impact, ResourceType.Gold, true);
                ProceduralAudioBank.PlayNodeShatter(true);
                FloatingTextManager.Spawn(impact, "Drumul spre cristal e deschis!", Color.cyan, 1.5f, 2.4f);
                SaveManager.Instance?.SaveGame();
            }
            RefreshLandmark();
        }

        private void Hint(Vector3 position, string message)
        {
            if (Time.time < _nextHint) return;
            _nextHint = Time.time + 2f;
            FloatingTextManager.Spawn(position, message, new Color(1f, .82f, .32f));
        }

        private void RefreshLandmark() => _landmark?.Refresh(InstalledConductors, CrystalUnlocked, RemainingHealth / ObeliskHealth);
        public GoldExpeditionState CaptureState() => _state;
        public void RestoreState(GoldExpeditionState state)
        {
            _state = state ?? new GoldExpeditionState();
            _state.installedConductors = CrystalUnlocked ? ConductorCount : Mathf.Clamp(_state.installedConductors, 0, ConductorCount);
            _state.damage = CrystalUnlocked ? ObeliskHealth : InstalledConductors < ConductorCount || !float.IsFinite(_state.damage)
                ? 0f : Mathf.Clamp(_state.damage, 0f, ObeliskHealth - 1);
            _clearedAt = float.NegativeInfinity;
            RefreshLandmark();
        }
        public void ResetProgress() => RestoreState(null);
    }

    internal sealed class GoldObeliskTarget : MonoBehaviour, IMineable
    {
        internal GoldExpedition Expedition;
        internal int Site;
        public void OnDashHit(PlayerDash dash) => Expedition.Hit(Site, dash);
    }
}
