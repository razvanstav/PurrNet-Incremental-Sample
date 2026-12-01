using System;
using PurrNet;
using UnityEngine;

namespace ProgressiveSample
{
    [Serializable]
    public sealed class CrystalExpeditionState
    {
        public int installedTowers;
        public int fracturedSegments;
        public bool meteoriteUnlocked;
    }

    public sealed class CrystalExpedition : MonoBehaviour
    {
        public static CrystalExpedition Instance { get; private set; }
        public const int TowerCount = 3;
        public const int TotalSegments = 12;
        private static readonly int[] CapacitorCosts = { 135, 410, 1350 };
        private static readonly int[] IngotCosts = { 42, 115, 225 };
        private static readonly Vector3[] TowerOffsets = { new(-8, 0, 785), new(10, 0, 910), new(-6, 0, 1035) };
        private static readonly Vector3[] HeadOffsets = { new(-7, 0, -3), new(0, 0, 2), new(7, 0, -3) };
        private static readonly int[] HeadOrder = { 0, 2, 1, 2, 0, 1, 0, 1, 2, 1, 2, 0 };
        private static readonly string[] HeadNames = { "vest", "centru", "est" };

        private enum Task { Mine, Deposit, BuildDrill, Wait, Install, Refract, Finished }
        private CrystalExpeditionState _state = new();
        private Vector3 _center;
        private CrystalCavern _landmark;
        private readonly Collider[] _nearby = new Collider[96];
        private int _resourceMask;
        private BaseMineable _markedOre;
        private float _nextScan;
        private float _nextHint;
        private float _nextFracture;
        private float _clearedAt = float.NegativeInfinity;
        private static BiomeRingInfo Ring => BiomeRingCatalog.GetByResource(ResourceType.Crystal);
        private static bool Open => GoldExpedition.Instance != null && GoldExpedition.Instance.CrystalUnlocked;

        public bool MeteoriteUnlocked => _state.meteoriteUnlocked;
        public int InstalledTowers => _state.installedTowers;
        public int RemainingSegments => TotalSegments - _state.fracturedSegments;
        public int ActiveHead => InstalledTowers == TowerCount && !MeteoriteUnlocked ? HeadOrder[_state.fracturedSegments] : -1;
        public int NextCapacitorCost => InstalledTowers < TowerCount ? CapacitorCosts[InstalledTowers] : 0;
        public int NextIngotCost => InstalledTowers < TowerCount ? IngotCosts[InstalledTowers] : 0;
        public Vector3 CrystalEntryPosition => _center + Vector3.forward * (Ring.InnerRadius + 8);
        public Vector3 MeteoriteEntryPosition => _center + Vector3.forward * (Ring.OuterRadius + 8);
        public Vector3 HydraPosition => _center + Vector3.forward * (Ring.OuterRadius - 5);
        public Vector3 HeadPosition(int index) => HydraPosition + HeadOffsets[index];
        public Vector3 TowerPosition(int index) => _center + TowerOffsets[index];
        public Vector3 CurrentSitePosition => InstalledTowers < TowerCount ? TowerPosition(InstalledTowers) : HydraPosition;
        private Vector3 DepotPosition => FieldRelayManager.Instance != null ? FieldRelayManager.Instance.CrystalRelayPosition : CrystalEntryPosition;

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
            _landmark = new CrystalCavern(transform, this);
            RefreshLandmark();
        }
        private void Update()
        {
            var player = PlayerSuck.LocalInstance;
            if (Open && player != null) _landmark?.Animate(player.transform.position, InstalledTowers, ActiveHead);
        }
        private void OnDestroy() { if (Instance == this) Instance = null; }
        private static float Distance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private bool InRing(Vector3 position)
        {
            float radius = Distance(position, _center);
            return radius >= Ring.InnerRadius && radius < Ring.OuterRadius;
        }
        public bool IsLandmarkArea(Vector3 position)
        {
            if (Distance(position, CrystalEntryPosition) < 3 || Distance(position, HydraPosition) < 12 ||
                Distance(position, MeteoriteEntryPosition) < 3) return true;
            for (int i = 0; i < TowerCount; i++) if (Distance(position, TowerPosition(i)) < 5f) return true;
            return false;
        }

        private Task CurrentTask(PlayerSuck player, EconomyManager economy)
        {
            if (MeteoriteUnlocked) return Task.Finished;
            if (InstalledTowers == TowerCount) return Task.Refract;
            if (!economy.GoldDrillBuilt && economy.PhotonicCapacitors > 0) return Task.BuildDrill;
            if (economy.GoldDrillBuilt && economy.PhotonicCapacitors >= NextCapacitorCost && economy.GoldIngots >= NextIngotCost)
                return Task.Install;

            int needed = economy.GoldDrillBuilt ? 0 : 1;
            if (economy.GoldDrillBuilt)
                for (int i = InstalledTowers; i < TowerCount; i++) needed += CapacitorCosts[i];
            double rawNeeded = (needed - economy.PhotonicCapacitors) * (double)EconomyManager.CrystalPerCapacitor - economy.CrystalOre;
            if (rawNeeded <= 0) return Task.Wait;
            if (player.currentCapacity >= player.maxCapacity || player.GetCarriedUnits(ResourceType.Crystal) >= rawNeeded) return Task.Deposit;
            return Task.Mine;
        }

        private Vector3 FindOre(Vector3 pos, bool drillBuilt)
        {
            if (!InRing(pos)) return CrystalEntryPosition;
            var site = drillBuilt ? CurrentSitePosition : CrystalEntryPosition;
            if (Distance(pos, site) > 40f) return site;
            if (Time.time >= _nextScan)
            {
                _markedOre = null;
                _nextScan = Time.time + .6f;
                float nearest = float.MaxValue;
                int count = Physics.OverlapSphereNonAlloc(pos, 32, _nearby, _resourceMask);
                for (int i = 0; i < count; i++)
                {
                    if (!_nearby[i].TryGetComponent(out BaseMineable node) || node.resourceType != ResourceType.Crystal ||
                        node.currentHealth <= 0 || !InRing(node.transform.position)) continue;
                    float sqr = (pos - node.transform.position).sqrMagnitude;
                    if (sqr >= nearest) continue;
                    nearest = sqr;
                    _markedOre = node;
                }
            }
            if (_markedOre != null && _markedOre.isActiveAndEnabled && _markedOre.currentHealth > 0) return _markedOre.transform.position;
            return _center + Quaternion.AngleAxis(1.7f, Vector3.up) * (pos - _center);
        }

        private Vector3 Target(Task task, Vector3 position, bool drillBuilt)
        {
            switch (task)
            {
                case Task.Mine: return FindOre(position, drillBuilt);
                case Task.Deposit: return DepotPosition;
                case Task.BuildDrill: return InRing(position) ? position : CrystalEntryPosition;
                case Task.Wait: return drillBuilt ? CurrentSitePosition : CrystalEntryPosition;
                case Task.Install: return CurrentSitePosition;
                case Task.Refract: return HeadPosition(ActiveHead);
                default: return MeteoriteEntryPosition;
            }
        }

        public bool TryGetObjectivePosition(out Vector3 position)
        {
            position = default;
            var player = PlayerSuck.LocalInstance;
            var economy = EconomyManager.Instance;
            if (!Open || MeteoriteUnlocked || player == null || economy == null) return false;
            var task = CurrentTask(player, economy);
            position = Target(task, player.transform.position, economy.GoldDrillBuilt);
            return task != Task.BuildDrill || Distance(player.transform.position, position) > 3f;
        }

        public string ObjectiveText => Open && PlayerSuck.LocalInstance && EconomyManager.Instance
            ? (MeteoriteUnlocked ? (Time.unscaledTime < _clearedAt + 45f ? "Drumul către meteorit e liber." : "") :
                ReadMission(PlayerSuck.LocalInstance, EconomyManager.Instance).Summary) : "";

        internal MissionObjective ReadMission(PlayerSuck player, EconomyManager economy)
        {
            var task = CurrentTask(player, economy);
            Vector3 from = player.transform.position;
            bool built = economy.GoldDrillBuilt;
            Vector3 point = Target(task, from, built);
            int capacitorsNeeded = built ? NextCapacitorCost : 1;
            string capacitors = $"{Mathf.Min(economy.PhotonicCapacitors, capacitorsNeeded)}/{capacitorsNeeded} " +
                (capacitorsNeeded == 1 ? "condensator" : "condensatoare");
            string ingots = $"{Mathf.Min(economy.GoldIngots, NextIngotCost)}/{NextIngotCost} lingouri";
            string stock = built ? $"{capacitors} · {ingots}" : capacitors;
            string cargo = $"În rucsac · {MachineStatus.Quantity(player.GetCarriedUnits(ResourceType.Crystal))} cristal";
            switch (task)
            {
                case Task.Mine:
                    return new MissionObjective(4, "Lumina din cristal", "Sub Obelisc ai găsit o cavernă cu trei turnuri stinse. Cristalele vor încărca primul condensator.",
                        Distance(from, _center) <= 9f ? "Pleacă de la bază cu [4] și extrage cristal." : "Sparge cristalul și aspiră fragmentele.",
                        _markedOre && _markedOre.transform.position == point ? "Filon de cristal" : "Caverna de cristal", point, stock, cargo,
                        availableAtWorkshop: Distance(from, _center) <= 9f);
                case Task.Deposit:
                    return new MissionObjective(4, "Fragmente pentru presă", "Presa adună lumina cristalelor în condensatoare. Releul o aprovizionează direct de pe teren.",
                        built ? "Descarcă fragmentele la releu." : "Du fragmentele la terminal.", built ? "Releul de cristal" : "Terminalul de cristal", point, stock, cargo);
                case Task.BuildDrill:
                    return new MissionObjective(4, "Sonda din câmpul de aur", "Cu primul condensator poți porni sonda care va aduce aurul pentru turnuri.",
                        "În cavernă, montează sonda și releul cu [G].", "Loc de releu", point, stock);
                case Task.Wait:
                    return new MissionObjective(4, "Piese pentru turnuri", "Presa adună lumina cristalelor, iar sonda aprovizionează turnătoria cu aur. Poți pleca spre soclu cât se pregătesc piesele.",
                        built && Distance(from, point) > 6f ? "Găsește soclul următorului turn." :
                        economy.PhotonicCapacitors < capacitorsNeeded ? "Presa încarcă următoarele condensatoare." : "Turnătoria pregătește lingourile.",
                        built ? "Soclul turnului" : "Terminalul de cristal", point, stock, economy.PhotonicCapacitors < capacitorsNeeded ? capacitors : ingots);
                case Task.Install:
                    return new MissionObjective(4, InstalledTowers switch { 0 => "Prima rază", 1 => "Al doilea turn", _ => "Lumina spre Hidră" },
                        "Turnurile conduc lumina prin cavernă. Când termini al treilea turn, caută capul Hidrei pe care cade raza.",
                        "Montează turnul la soclul marcat [Spațiu].", "Soclul turnului", point, stock);
                default:
                    return new MissionObjective(4, "Hidra prismatică", "Lumina sare de pe un cap pe altul. Numai fațeta luminată conduce lovitura prin cristal.",
                        "Lovește capul luminat cu [Spațiu].", $"Capul {HeadNames[ActiveHead]}", point, $"{RemainingSegments}/{TotalSegments} fațete rămase");
            }
        }

        internal void Hit(int index, bool head, PlayerDash dash)
        {
            var player = PlayerSuck.LocalInstance;
            if (!Open || MeteoriteUnlocked || player == null || dash == null || dash.gameObject != player.gameObject) return;
            Vector3 position = head ? HeadPosition(index) : TowerPosition(index);
            if (Distance(player.transform.position, position) > 5.2f) return;
            var impact = position + Vector3.up * 2f;
            if (head)
            {
                if (index != ActiveHead)
                {
                    Hint(impact, InstalledTowers < TowerCount ? $"Hidra este ecranată · Turnuri {InstalledTowers}/3" : "Urmărește capul luminat");
                    return;
                }
                if (Time.time < _nextFracture) return;
                _nextFracture = Time.time + .22f;
                _state.fracturedSegments++;
                if (RemainingSegments == 0)
                {
                    _state.meteoriteUnlocked = true;
                    CoreExpedition.Instance?.RefreshAccess();
                    _clearedAt = Time.unscaledTime;
                    if (InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades)) upgrades.UnlockMeteorite();
                    WorldVfxManager.SpawnShatterBurst(impact, ResourceType.Crystal, true);
                    ProceduralAudioBank.PlayNodeShatter(true);
                    FloatingTextManager.Spawn(impact, "Hidra s-a spart!\nCentura de Meteoriți este deschisă.", Color.cyan, 1.5f, 2.4f);
                }
                else
                {
                    ProceduralAudioBank.PlayMaterialHit(ResourceType.Crystal);
                    WorldVfxManager.SpawnLaserSparks(impact, Color.cyan);
                    FloatingTextManager.Spawn(impact, $"Fațetă spartă · Urmează {HeadNames[ActiveHead]}", Color.cyan);
                }
            }
            else
            {
                if (index < InstalledTowers) return;
                var economy = EconomyManager.Instance;
                if (index != InstalledTowers || economy == null || !economy.GoldDrillBuilt ||
                    !economy.TrySpendCrystalMaterials(NextCapacitorCost, NextIngotCost))
                {
                    Hint(impact, index != InstalledTowers ? $"Montează întâi turnul {InstalledTowers + 1}" :
                        economy == null || !economy.GoldDrillBuilt ? "Montează sonda de aur [G]" :
                        $"Turnul cere {NextCapacitorCost} condensatori și {NextIngotCost} lingouri");
                    return;
                }
                _state.installedTowers++;
                ProceduralAudioBank.PlayAlloyCrafted();
                WorldVfxManager.SpawnLaserSparks(impact, Color.cyan);
                string result = InstalledTowers switch
                {
                    1 => "Turn pornit! Cristalul ajunge direct la presă.",
                    2 => $"Presa primește al doilea fascicul!\nUn condensator la {economy.CapacitorCycleSeconds.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("ro-RO"))} s.",
                    _ => "Al treilea fascicul! Urmărește capul luminat al Hidrei."
                };
                FloatingTextManager.Spawn(impact, result, Color.cyan);
            }
            RefreshLandmark();
            SaveManager.Instance?.SaveGame();
        }
        private void Hint(Vector3 position, string message)
        {
            if (Time.time < _nextHint) return;
            _nextHint = Time.time + 1.5f;
            FloatingTextManager.Spawn(position, message, Color.cyan);
        }
        private void RefreshLandmark() => _landmark?.Refresh(InstalledTowers, ActiveHead, MeteoriteUnlocked);
        public CrystalExpeditionState CaptureState() => _state;
        public void RestoreState(CrystalExpeditionState state)
        {
            _state = state ?? new CrystalExpeditionState();
            _state.installedTowers = MeteoriteUnlocked ? TowerCount : Mathf.Clamp(_state.installedTowers, 0, TowerCount);
            _state.fracturedSegments = MeteoriteUnlocked ? TotalSegments : InstalledTowers < TowerCount ? 0 :
                Mathf.Clamp(_state.fracturedSegments, 0, TotalSegments - 1);
            _nextFracture = 0;
            _clearedAt = float.NegativeInfinity;
            RefreshLandmark();
        }
        public void ResetProgress() => RestoreState(null);
    }

    internal sealed class CrystalCavernTarget : MonoBehaviour, IMineable
    {
        internal CrystalExpedition Expedition;
        internal int Index;
        internal bool IsHead;
        public void OnDashHit(PlayerDash dash) => Expedition.Hit(Index, IsHead, dash);
    }
}
