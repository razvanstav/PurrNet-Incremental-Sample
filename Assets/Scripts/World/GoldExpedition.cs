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
        private const int FirstIngotCost = 180;
        private const int SecondIngotCost = 1040;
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
        public int NextCoilCost => InstalledConductors switch { 0 => 60, 1 => 160, _ => 0 };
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

        public string ObjectiveText
        {
            get
            {
                var player = PlayerSuck.LocalInstance;
                var economy = EconomyManager.Instance;
                if (!InGold || player == null || economy == null) return "";
                var task = CurrentTask(player, economy);
                if (task == Task.Finished) return Time.unscaledTime < _clearedAt + 45f
                    ? "Obeliscul a căzut. Dincolo de 680 m poți extrage cristal." : "";
                var pos = player.transform.position;
                bool built = economy.CopperExtractorBuilt;
                string stock = built ? $"Conductor {Mathf.Min(InstalledConductors + 1, ConductorCount)}/2" +
                    $" · Lingouri {economy.GoldIngots}/{NextIngotCost} · Bobine {economy.CopperCoils}/{NextCoilCost}" :
                    $"Excavator de cupru · {economy.GoldIngots}/1 lingou";
                if (FlatDistance(pos, _center) <= 9f)
                    return task == Task.Break ? "Ambele conductoare sunt montate.\n[3] Spre Obeliscul Aurifer." : $"{stock}\n[3] Spre zona de aur.";
                Vector3 target = Destination(task, pos, built);
                float distance = FlatDistance(pos, target);
                string bearing = distance < 3f ? "aici" : $"{BiomeRingCatalog.GetCardinalDirectionRO(pos, target)} {distance:0} m";
                switch (task)
                {
                    case Task.Mine:
                        if (!built) return $"{stock}\nSparge și aspiră aur · {bearing}. " +
                            $"Rucsac {player.GetCarriedUnits(ResourceType.Gold):0.#}/{EconomyManager.GoldPerIngot} Au.";
                        return $"{stock}\nExtrage aur · {bearing}. [G] Mută releul lângă filon.\n" +
                            (InstalledConductors == 0 ? "Excavatorul trimite automat bobinele de cupru." :
                                "Două prese toarnă lingourile. Cariera trimite bobine.");
                    case Task.Deposit:
                        return $"{stock}\n" + (built ? $"Descarcă la releu · {bearing}, sau mută-l aici cu [G]." :
                            $"Du aurul la terminal · {bearing}. {EconomyManager.GoldPerIngot} Au formează un lingou.");
                    case Task.Commission:
                        return $"{stock}\n" + (InGoldRing(pos) ? "[G] Montează excavatorul și releul de aur. Costă 1 lingou." :
                            $"Intră în zona de aur · {bearing}, apoi apasă [G].");
                    case Task.Smelt:
                        if (!built) return $"{stock}\nTerminalul topește primul lingou. Apoi [G] în zona de aur.";
                        return $"{stock}\nAmplasamentul conductorului · {bearing}." +
                            (economy.GoldIngots < NextIngotCost ? $" Topitoria lucrează ({economy.GoldOre:0} Au)." :
                                " Excavatorul aduce bobinele rămase.");
                    case Task.Install: return $"{stock}\nDash în soclul marcat · {bearing}. " +
                        (InstalledConductors == 0 ? "Primul conductor pornește a doua presă de lingouri." : "Închide circuitul Obeliscului.");
                    default: return $"Obeliscul Aurifer · {Mathf.CeilToInt(RemainingHealth)}/{ObeliskHealth} PV\nDash în miez · {bearing}. Conductoarele descarcă arcul la fiecare lovitură.";
                }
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
