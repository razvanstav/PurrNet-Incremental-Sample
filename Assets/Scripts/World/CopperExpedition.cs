using System;
using PurrNet;
using UnityEngine;

namespace ProgressiveSample
{
    [Serializable]
    public sealed class CopperExpeditionState
    {
        public bool powered;
        public bool goldUnlocked;
        public float damage;
        public int surveyStage;
        public double surveyDelivered;
    }

    public sealed class CopperExpedition : MonoBehaviour
    {
        public static CopperExpedition Instance { get; private set; }
        public const int FirstSurveyQuota = 3300;
        public const int SecondSurveyQuota = 9000;
        public const int MonolithCoilCost = 1700;
        public const int MonolithHealth = 8500;
        private const float FirstSiteRadius = 235f;
        private const float SecondSiteRadius = 315f;

        private enum Task { Mine, Deliver, Smelt, Build, Survey, Forge, FinishCoils, Power, Break, Finished }
        private CopperExpeditionState _state = new();
        private Vector3 _center;
        private CopperMonolith _monolith;
        private float _completedAt = float.NegativeInfinity;
        private float _nextHint;
        private float _nextOreScan;
        private readonly Collider[] _nearby = new Collider[96];
        private BaseMineable _markedOre;
        private int _resourceMask;

        public bool GoldUnlocked => _state.goldUnlocked;
        public bool Powered => _state.powered;
        public int SurveyStage => _state.surveyStage;
        public int SurveyQuota => SurveyStage == 0 ? FirstSurveyQuota : SurveyStage == 1 ? SecondSurveyQuota : 0;
        public double SurveyDelivered => _state.surveyDelivered;
        public Vector3 SurveyDestination
        {
            get
            {
                var player = PlayerSuck.LocalInstance;
                Vector3 bearing = player != null ? player.transform.position - _center : Vector3.forward;
                bearing.y = 0;
                if (bearing.sqrMagnitude < 1f) bearing = Vector3.forward;
                float radius = SurveyStage == 0 ? FirstSiteRadius : SecondSiteRadius;
                return _center + bearing.normalized * (radius + 8f);
            }
        }
        public float RemainingHealth => Mathf.Max(0, MonolithHealth - _state.damage);
        public Vector3 QuarryEntryPosition => _center + Vector3.forward * (BiomeRingCatalog.GetByResource(ResourceType.Copper).InnerRadius + 8f);
        public Vector3 MonolithPosition => _center + Vector3.forward * (BiomeRingCatalog.GetByResource(ResourceType.Copper).OuterRadius - 2f);
        private bool InCopperAct => ForestExpedition.Instance != null && ForestExpedition.Instance.CopperUnlocked;
        private bool HasRelay => FieldRelayManager.Instance != null && FieldRelayManager.Instance.QuarryRelayBuilt;
        private int CoilGoal => HasRelay ? MonolithCoilCost : FieldRelayManager.QuarryRelayCost;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;

        private void Awake()
        {
            Instance = this;
            var home = FindAnyObjectByType<Base>();
            if (home != null) _center = new Vector3(home.transform.position.x, 0, home.transform.position.z);
            _resourceMask = 1 << ProceduralNodeFactory.ResolveResourceLayer();
        }

        private void Start()
        {
            _monolith = new CopperMonolith(transform, MonolithPosition, this);
            RefreshMonolith();
        }

        private void Update()
        {
            if (Powered && !GoldUnlocked && PlayerSuck.LocalInstance)
                _monolith?.Animate(PlayerSuck.LocalInstance.transform.position);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool IsLandmarkArea(Vector3 position, float padding = 0f) =>
            FlatDistance(position, MonolithPosition) < 5f + padding ||
            FlatDistance(position, QuarryEntryPosition) < 3f + padding;

        private static float FlatDistance(Vector3 a, Vector3 b) =>
            new Vector2(a.x - b.x, a.z - b.z).magnitude;

        private bool AtBase(PlayerSuck player) => FlatDistance(player.transform.position, _center) <= 7f;

        public bool IsSurveyZone(Vector3 position) => SurveyStage < 2 && IsConnectedGallery(position);

        public bool IsConnectedGallery(Vector3 position)
        {
            float radius = FlatDistance(position, _center);
            return SurveyStage == 0
                ? radius >= FirstSiteRadius && radius < SecondSiteRadius
                : radius >= SecondSiteRadius && radius < BiomeRingCatalog.GetByResource(ResourceType.Copper).OuterRadius;
        }

        public void NotifyQuarryDelivery(Vector3 relayPosition, double copper)
        {
            if (HasRelay && FlatDistance(relayPosition, FieldRelayManager.Instance.QuarryRelayPosition) <= .1f)
                ReceiveQuarryShipment(relayPosition, copper);
        }

        // A parcel already captured by this gallery keeps its destination if the relay is moved.
        internal void ReceiveQuarryShipment(Vector3 relayPosition, double copper)
        {
            if (!InCopperAct || Powered || GoldUnlocked || !IsConnectedGallery(relayPosition) ||
                !(copper > 0) || !double.IsFinite(copper)) return;
            AlloyRefineryController.Instance?.NotifyConnectedCopperDelivery(copper);
            if (SurveyStage >= 2) return;
            _state.surveyDelivered = Math.Min(SurveyQuota, SurveyDelivered + copper);
            if (SurveyDelivered < SurveyQuota) return;

            _state.surveyStage++;
            _state.surveyDelivered = 0;
            string message = SurveyStage == 1 ? "Galeria validată · Mută releul mai adânc" : "Legătură stabilită cu Monolitul";
            FloatingTextManager.Spawn(relayPosition + Vector3.up * 3.2f, message, Color.cyan, 1.1f, 1.7f);
            ProceduralAudioBank.PlayContractComplete();
            SaveManager.Instance?.SaveGame();
        }

        private Task CurrentTask(PlayerSuck player, EconomyManager economy)
        {
            if (GoldUnlocked) return Task.Finished;
            if (Powered) return Task.Break;
            if (HasRelay)
            {
                if (SurveyStage < 2) return Task.Survey;
                if (economy.CopperCoils >= MonolithCoilCost) return Task.Power;
                return OreStillNeeded(economy) <= 0 ? Task.FinishCoils : Task.Forge;
            }
            if (economy.CopperCoils >= CoilGoal) return Task.Build;
            double oreNeeded = OreStillNeeded(economy);
            if (oreNeeded <= 0) return Task.Smelt;
            double carried = player.GetCarriedUnits(ResourceType.Copper);
            if (carried >= oreNeeded || player.currentCapacity >= player.maxCapacity) return Task.Deliver;
            return Task.Mine;
        }

        private double OreStillNeeded(EconomyManager economy) =>
            (CoilGoal - economy.CopperCoils) * AlloyRefineryController.CopperPerCoil - economy.CopperOre;

        private Vector3 MiningDestination(PlayerSuck player, bool inGallery = false)
        {
            Vector3 position = player.transform.position;
            var worked = player.WorkedCopperVein;
            if (worked && (!inGallery || IsConnectedGallery(worked.transform.position)))
            {
                _markedOre = worked;
                _nextOreScan = 0f;
                return worked.transform.position;
            }
            if (Time.time >= _nextOreScan)
            {
                _nextOreScan = Time.time + 0.6f;
                _markedOre = null;
                float nearest = float.MaxValue;
                int count = Physics.OverlapSphereNonAlloc(position, 24f, _nearby, _resourceMask);
                for (int i = 0; i < count; i++)
                {
                    var ore = _nearby[i].GetComponentInParent<BaseMineable>();
                    if (ore == null || ore.resourceType != ResourceType.Copper || ore.currentHealth <= 0 ||
                        (inGallery && !IsConnectedGallery(ore.transform.position))) continue;
                    float distance = (ore.transform.position - position).sqrMagnitude;
                    if (distance >= nearest) continue;
                    nearest = distance;
                    _markedOre = ore;
                }
            }
            if (_markedOre != null && _markedOre.isActiveAndEnabled && _markedOre.currentHealth > 0 &&
                (!inGallery || IsConnectedGallery(_markedOre.transform.position))) return _markedOre.transform.position;
            if (!inGallery) return QuarryEntryPosition;
            // Continue along the same depth until new deposits stream into view.
            Vector3 radial = position - _center;
            radial.y = 0f;
            return _center + Quaternion.AngleAxis(4f, Vector3.up) * radial;
        }

        private bool ShouldDeliver(PlayerSuck player) => player.currentCapacity >= player.maxCapacity ||
            player.GetCarriedUnits(ResourceType.Copper) >= (SurveyStage < 2
                ? SurveyQuota - SurveyDelivered : OreStillNeeded(EconomyManager.Instance));

        private Vector3 Destination(Task task, PlayerSuck player)
        {
            switch (task)
            {
                case Task.Mine: return MiningDestination(player);
                case Task.Deliver: return _center;
                case Task.Survey:
                case Task.Forge:
                    Vector3 relay = FieldRelayManager.Instance.QuarryRelayPosition;
                    if (!IsConnectedGallery(relay))
                        return IsConnectedGallery(player.transform.position) ? player.transform.position : SurveyDestination;
                    if (!IsConnectedGallery(player.transform.position) || ShouldDeliver(player)) return relay;
                    return MiningDestination(player, true);
                case Task.Build:
                case Task.Smelt:
                    return BiomeRingCatalog.GetAtDistance(FlatDistance(player.transform.position, _center)).ResourceType == ResourceType.Copper
                        ? player.transform.position : QuarryEntryPosition;
                default: return MonolithPosition;
            }
        }

        public bool TryGetObjectivePosition(out Vector3 position)
        {
            position = default;
            var player = PlayerSuck.LocalInstance;
            var economy = EconomyManager.Instance;
            if (!InCopperAct || GoldUnlocked || player == null || economy == null) return false;
            var task = CurrentTask(player, economy);
            position = Destination(task, player);
            return (task != Task.Build && task != Task.Smelt && task != Task.Survey && task != Task.Forge) ||
                   FlatDistance(player.transform.position, position) > 3f;
        }

        public string ObjectiveText => InCopperAct && PlayerSuck.LocalInstance && EconomyManager.Instance
            ? (GoldUnlocked ? (Time.unscaledTime < _completedAt + 45f ? "Drumul către aur e liber." : "") :
                ReadMission(PlayerSuck.LocalInstance, EconomyManager.Instance).Summary) : "";

        internal static string MiningAction(BaseMineable vein)
        {
            if (!vein) return "Caută în calcar un filon cu o fisură luminoasă.";
            return vein.HasExposedCopperSeam ? "Așază-te în dreptul fisurii și lovește spre filon cu [Spațiu]." :
                "Țintește fisura verde și ține clic dreapta ca să extragi cuprul.";
        }

        internal static string MiningProgress(BaseMineable vein, string fallback)
        {
            if (!vein) return fallback;
            string health = $"Filon · {vein.currentHealth}/{vein.maxHealth} PV";
            return EconomyManager.Instance && EconomyManager.Instance.HasCopperWedge ? $"{health} · Pană echipată" : health;
        }

        internal MissionObjective ReadMission(PlayerSuck player, EconomyManager economy)
        {
            var task = CurrentTask(player, economy);
            Vector3 target = Destination(task, player);
            string stock = $"{economy.CopperCoils}/{CoilGoal} bobine";
            var vein = _markedOre && _markedOre.transform.position == target ? _markedOre : null;
            switch (task)
            {
                case Task.Mine:
                    return new MissionObjective(2, "Sârmă pentru primul releu",
                        "Cuprul lucește într-o fisură a calcarului. Despică roca din partea aceea, apoi ține fasciculul pe deschizătură. Adu minereul la tocător pentru primele bobine.",
                        AtBase(player) ? "Pleacă de la bază cu [2] și extrage cupru." : MiningAction(vein),
                        vein ? "Filon de cupru" : "Intrarea în carieră", target, stock, MiningProgress(vein, stock),
                        availableAtWorkshop: AtBase(player));
                case Task.Deliver:
                    return new MissionObjective(2, "Cupru pentru forjă", "Forja trage câte o bobină din 8 Cu. Păstrează trei pentru primul releu. Dacă vrei să despici un filon dur, poți folosi o bobină pentru o pană de minerit cu [V] lângă forjă.",
                        "Revino cu [H] și descarcă lângă tocător.", "Tocătorul din poiană", target, stock);
                case Task.Smelt:
                case Task.Build:
                    return new MissionObjective(2, "Primul releu de carieră", "Forja trage cuprul în bobine. Cu ele poți lega un filon de atelier fără drumul înapoi cu rucsacul plin.",
                        task == Task.Smelt ? "Forja lucrează. Alege un loc în carieră." : "În carieră, apasă [G] lângă un filon pentru a monta releul.",
                        "Loc de releu", target, stock);
                case Task.Survey:
                case Task.Forge:
                    var relays = FieldRelayManager.Instance;
                    bool stationed = IsConnectedGallery(relays.QuarryRelayPosition);
                    bool inGallery = IsConnectedGallery(player.transform.position);
                    bool returnToRelay = stationed && (!inGallery || ShouldDeliver(player));
                    string gallery = SurveyStage == 0 ? "Galeria de mijloc" : "Galeria exterioară";
                    string action = AtBase(player) ? "[2] te duce la releul din carieră." :
                        !stationed ? "Mergi la marcaj și apasă [G] ca să muți releul acolo." :
                        returnToRelay && player.GetCarriedUnits(ResourceType.Copper) > 0 ? "Descarcă cuprul lângă releul marcat." :
                        returnToRelay ? "Mergi la releul din galerie și caută un filon în jurul lui." :
                        MiningAction(vein);
                    return new MissionObjective(2, task == Task.Survey ? gallery : "Bobinajul Monolitului",
                        task == Task.Survey ? "Forja trimite un impuls prin cuprul adus la releu. Următoarea galerie duce semnalul mai adânc." :
                        "Galeria ajunge acum până la Monolit. Ultimele bobine îi pot pune miezul sub tensiune.",
                        action, !stationed ? gallery : returnToRelay ? "Releul de cupru" : "Zona de extracție", target,
                        task == Task.Survey ? $"{SurveyDelivered:0.#}/{SurveyQuota} Cu" : stock, availableAtWorkshop: AtBase(player));
                case Task.Power:
                    return new MissionObjective(2, "Curent prin piatră", "Releul a ajuns la Monolit. Bobinele sunt gata să închidă circuitul.",
                        "Lovește Monolitul cu [Spațiu] pentru a monta bobinele.", "Monolitul de cupru", target, stock);
                case Task.FinishCoils:
                    return new MissionObjective(2, "Bobinajul Monolitului",
                        "Ai livrat tot cuprul necesar. Forja trage ultimele bobine pentru circuitul din piatră.",
                        "Mergi la Monolit cât timp forja termină bobinele.", "Monolitul de cupru", target, stock);
                default:
                    return new MissionObjective(2, "Monolitul aprins", "Miezul luminează piatra din interior. La fiecare lovitură se vede mai bine frontiera de aur.",
                        "Lovește miezul aprins cu [Spațiu].", "Monolitul de cupru", target, $"Monolit · {Mathf.CeilToInt(RemainingHealth)}/{MonolithHealth} PV");
            }
        }

        internal void Hit(PlayerDash dash)
        {
            var player = PlayerSuck.LocalInstance;
            if (!InCopperAct || GoldUnlocked || player == null || dash == null || dash.gameObject != player.gameObject ||
                FlatDistance(player.transform.position, MonolithPosition) > 6f) return;
            Vector3 impact = MonolithPosition + Vector3.up * 2f;
            if (!Powered)
            {
                var economy = EconomyManager.Instance;
                if (!HasRelay || SurveyStage < 2 || economy == null || !economy.TrySpendCopperCoils(MonolithCoilCost))
                {
                    if (Time.time >= _nextHint)
                    {
                        _nextHint = Time.time + 2f;
                        string hint = !HasRelay ? "Construiește releul în carieră [G]" : SurveyStage < 2 ?
                            "Testează legătura releului în ambele galerii" : $"Monolitul cere {MonolithCoilCost} bobine";
                        FloatingTextManager.Spawn(impact, hint, new Color(1f, .73f, .32f));
                    }
                    return;
                }
                _state.powered = true;
                RefreshMonolith();
                ProceduralAudioBank.PlayAlloyCrafted();
                WorldVfxManager.SpawnLaserSparks(impact, Color.cyan);
                FloatingTextManager.Spawn(impact, "Bobine montate · Lovește miezul!", Color.cyan);
                SaveManager.Instance?.SaveGame();
                return;
            }

            _state.damage = Mathf.Min(MonolithHealth, _state.damage + dash.damage);
            WorldVfxManager.SpawnHitBurst(impact, ResourceType.Copper);
            if (RemainingHealth > 0)
            {
                ProceduralAudioBank.PlayMaterialHit(ResourceType.Copper);
                FloatingTextManager.Spawn(impact, $"-{dash.damage}", Color.white, .9f);
            }
            else
            {
                _state.goldUnlocked = true;
                _completedAt = Time.unscaledTime;
                if (InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades)) upgrades.UnlockGold();
                WorldVfxManager.SpawnShatterBurst(impact, ResourceType.Copper, true);
                ProceduralAudioBank.PlayNodeShatter(true);
                FloatingTextManager.Spawn(impact, "Drumul spre aur e deschis!", new Color(1f, .82f, .23f), 1.5f, 2.4f);
            }
            RefreshMonolith();
            if (GoldUnlocked) SaveManager.Instance?.SaveGame();
        }

        private void RefreshMonolith() => _monolith?.Refresh(Powered, GoldUnlocked, RemainingHealth / MonolithHealth);
        public CopperExpeditionState CaptureState() => _state;

        public void RestoreState(CopperExpeditionState state)
        {
            _state = state ?? new CopperExpeditionState();
            _state.surveyStage = Powered || GoldUnlocked ? 2 : Mathf.Clamp(_state.surveyStage, 0, 2);
            _state.surveyDelivered = double.IsNaN(_state.surveyDelivered) ? 0 : Math.Clamp(_state.surveyDelivered, 0, SurveyQuota);
            _state.damage = Mathf.Clamp(_state.damage, 0, _state.goldUnlocked ? MonolithHealth : MonolithHealth - 1);
            _completedAt = float.NegativeInfinity;
            RefreshMonolith();
        }

        public void ResetProgress() => RestoreState(null);
    }

    internal sealed class CopperMonolithTarget : MonoBehaviour, IMineable
    {
        internal CopperExpedition Expedition;
        public void OnDashHit(PlayerDash dash) => Expedition.Hit(dash);
    }
}
