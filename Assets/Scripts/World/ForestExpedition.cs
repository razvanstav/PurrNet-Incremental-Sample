using System;
using PurrNet;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProgressiveSample
{
    public enum ForestStage { Gather, Wreck, Carrying, AtBase, Repaired, Copper }

    [Serializable]
    public sealed class ForestExpeditionState
    {
        public ForestStage stage;
        public bool legacyWorkshop;
        public int severedRoots;
        public int resinCollected;
        public float targetDamage;
        public float preparedDamage;
        public float activeSeconds;
        public bool awaitingFirstFlight;
        public float firstFlightSeconds;
        public float copperSeconds;
        public bool loggingCampBuilt;
        public int loggingLoads;
        public double loggingTimber;
        public float loggingSawProgress;
    }

    public sealed class ForestExpedition : MonoBehaviour
    {
        public static ForestExpedition Instance { get; private set; }
        public const int RepairFuel = 760;
        public const int DroneRepairCredits = 1600;
        public const int LoggingCampCost = 600;
        public const int LoggingLoadsRequired = 12;
        public const float ResinRadius = 28f;
        internal const int SignalCredits = 200;
        private const float BaseRadius = 7f;
        private const float ColossusRegrowth = 15f;
        public const int ColossusCharge = 21000;
        private static readonly int[] LaserFuel = { 1150, 2400, ColossusCharge };
        private static readonly int[] ResinReserves = { 150, 420, 1120 };
        private static readonly int[] BarkHealth = { 230, 420, 1400 };
        private static readonly Vector3[] RootOffsets = { new(-81f, 0f, 76f), new(104f, 0f, 91f) };

        private ForestExpeditionState _state = new();
        private ForestLandmarks _landmarks;
        private Vector3 _center;
        private int _resinPopupAmount;
        private Vector3 _resinPopupPosition;
        private float _resinPopupAt;

        public ForestStage Stage => _state.stage;
        public bool CopperUnlocked => Stage == ForestStage.Copper;
        public bool LoggingCampBuilt => _state.loggingCampBuilt;
        public int LoggingLoads => _state.loggingLoads;
        public Vector3 LoggingCampPosition => _center + new Vector3(-28f, 0f, 35f);
        private bool CampAvailable => CopperUnlocked || (Stage == ForestStage.Repaired && SeveredRoots > 0);
        private bool CampCommissioned => LoggingCampBuilt && LoggingLoads >= LoggingLoadsRequired;
        public bool WorkshopLimited => !CopperUnlocked && !_state.legacyWorkshop;
        public int SeveredRoots => _state.severedRoots;
        public bool CanRepairDrone => Stage >= ForestStage.Repaired ||
            (Stage == ForestStage.AtBase && !NeedsBiomass && PlayerSuck.LocalInstance != null &&
             FlatDistance(PlayerSuck.LocalInstance.transform.position, _center) <= BaseRadius);
        public float ActiveSeconds => _state.activeSeconds;
        public float FirstFlightSeconds => _state.firstFlightSeconds;
        public float CopperSeconds => _state.copperSeconds;
        public Vector3 WreckPosition => _center + new Vector3(66f, 0f, 85f);
        public Vector3 ColossusPosition => _center + Vector3.forward * 159f;
        private bool AtTrunk => _state.severedRoots == RootOffsets.Length;
        public Vector3 ObjectivePosition => Stage switch
        {
            ForestStage.Wreck => WreckPosition,
            ForestStage.Repaired when !AtTrunk => _center + RootOffsets[_state.severedRoots],
            ForestStage.Repaired => ColossusPosition,
            _ => _center
        };
        public int BiomassProcessed => EconomyManager.Instance != null ? EconomyManager.Instance.TotalItemsShredded.Floor().ToIntSafe() : 0;
        public int ResinCollected => _state.resinCollected;
        public int ResinCapacity => Stage == ForestStage.Repaired ? ResinReserves[_state.severedRoots] : 0;
        private int ResinForStrongCuts => AtTrunk ? 160 : SeveredRoots == 1 ? 72 : 32;
        public bool CanCollectResin => Stage == ForestStage.Repaired && NeedsBiomass && ResinCollected < ResinCapacity;
        public int LaserCharge => (int)Math.Min(int.MaxValue, (long)BiomassProcessed + ResinCollected);
        public int BiomassNeeded => Stage switch
        {
            ForestStage.AtBase => RepairFuel,
            ForestStage.Repaired => LaserFuel[_state.severedRoots],
            _ => 0
        };
        public bool NeedsBiomass => (Stage == ForestStage.Repaired ? LaserCharge : BiomassProcessed) < BiomassNeeded;
        private int MaxHealth => Stage == ForestStage.Wreck ? 90 : BarkHealth[_state.severedRoots];
        public float TargetHealth => Mathf.Max(0, MaxHealth - _state.targetDamage);

        internal static string RootName(int index) => index == 0 ? "Rădăcina dinspre apus" : "Rădăcina dinspre răsărit";

        public bool TryGetObjectivePosition(out Vector3 position)
        {
            position = default;
            var player = PlayerSuck.LocalInstance;
            var economy = EconomyManager.Instance;
            if (CopperUnlocked || !player || !economy) return false;
            var mission = ReadMission(player, economy);
            position = mission.Position;
            return mission.HasTarget;
        }

        public string ObjectiveText => !CopperUnlocked && PlayerSuck.LocalInstance && EconomyManager.Instance
            ? ReadMission(PlayerSuck.LocalInstance, EconomyManager.Instance).Summary : "";

        internal MissionObjective ReadMission(PlayerSuck player, EconomyManager economy)
        {
            const string mill = "Tocătorul din poiană";
            if (Stage == ForestStage.Gather || (Stage == ForestStage.AtBase && NeedsBiomass))
            {
                bool repair = Stage == ForestStage.AtBase;
                string charge = repair ? $"{BiomassProcessed}/{RepairFuel} biomasă" :
                    $"{Mathf.Min(economy.TotalCreditsAllTime.Floor().ToIntSafe(), SignalCredits)}/{SignalCredits} Cr câștigate";
                string story = repair ? "Șasiul a ajuns acasă, dar bateria e rece. Tocătorul transformă lemnul în energia de care are nevoie." :
                    "Ai găsit un tocător rece și o antenă care încă mai pâlpâie. Prima încărcătură de lemn va ajuta atelierul să prindă semnalul.";
                if (repair && economy.GetSiloAmount(ResourceType.Wood) >= RepairFuel - BiomassProcessed)
                    return new MissionObjective(1, "O baterie pentru dronă", story,
                        "Lemnul e în siloz. Tocătorul încarcă bateria dronei.", mill, _center, charge);
                bool unload = ShouldDeliverWood(player, repair ? RepairFuel - BiomassProcessed : int.MaxValue);
                Vector3 tree = unload ? _center : FindTimber(player.transform.position);
                return new MissionObjective(1, repair ? "O baterie pentru dronă" : "Primul semnal", story,
                    unload ? "Apropie-te de tocător pentru a descărca. [H] te aduce acasă." :
                    "Taie un copac cu [Spațiu] și aspiră lemnul cu clic dreapta.",
                    unload ? mill : _markedTree ? "Copac de tăiat" : "Liziera poienii", tree, charge);
            }
            if (Stage == ForestStage.Wreck)
                return new MissionObjective(1, "O voce sub scoarță",
                    "Antena a prins semnalul unei drone căzute. Lumina ei se mai vede printre crengile unui trunchi din nord-est.",
                    "Lovește cu [Spațiu] trunchiul de peste dronă.", "Epava dronei", WreckPosition,
                    $"Trunchi · {Mathf.CeilToInt(TargetHealth)}/{MaxHealth} PV");
            if (Stage == ForestStage.Carrying)
                return new MissionObjective(1, "Cu drona acasă",
                    "Rotorul e rupt, dar lampa încă răspunde. Șasiul e prins acum de rucsacul tău.",
                    "Du șasiul lângă tocător. Poți reveni cu [H].", mill, _center);
            if (Stage == ForestStage.AtBase)
            {
                int price = InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades)
                    ? upgrades.GetDefinition(UpgradeType.DroneCount).GetCost(0) : DroneRepairCredits;
                bool needsCredits = economy.Credits < price;
                bool needsWood = needsCredits && player.currentCapacity == 0;
                string action = needsCredits
                    ? (needsWood ? "Taie lemn pentru rotor și adu-l la tocător." : "Descarcă lemnul la tocător ca să plătești rotorul.")
                    : "Lângă tocător, deschide [B] → Automatizare și repară drona.";
                return new MissionObjective(1, "Primul zbor",
                    "Bateria ține. Mai trebuie un rotor ca drona să se ridice și să vadă ce ține închisă cariera.",
                    action, needsWood ? "Lemn pentru rotor" : "Atelierul dronei", needsWood ? FindTimber(player.transform.position) : _center,
                    needsCredits ? $"{economy.Credits.Format()} / {price} Cr" : $"{price} Cr");
            }

            string landmark = AtTrunk ? "Arborele-Colos" : RootName(SeveredRoots);
            if (AtTrunk && TargetHealth <= 0f)
            {
                string charge = $"Laser · {Mathf.Min(LaserCharge, ColossusCharge)}/{ColossusCharge}";
                if (!NeedsBiomass)
                    return new MissionObjective(1, "Ultima tăietură", "Laserul e încărcat. În mijlocul trunchiului se vede sămânța care ține cariera închisă.",
                        "Lovește inima expusă cu [Spațiu].", landmark, ObjectivePosition, charge);
                int missing = ColossusCharge - LaserCharge;
                bool stocked = economy.GetSiloAmount(ResourceType.Wood) >= missing;
                bool unload = ShouldDeliverWood(player, missing);
                return new MissionObjective(1, "Energie pentru ultima tăietură",
                    CanCollectResin ? "Inima a rămas descoperită. Poți tăia copacii din jurul Colosului pentru rășină cât tocătorul macină lemnul din poiană. Ambele încarcă laserul." :
                    "Inima a rămas descoperită. Ai strâns rășina de aici. Du lemnul la tocător ca să încarci laserul pentru ultima lovitură.",
                    stocked ? "Ai destul lemn în siloz. Mergi la Colos cât se încarcă laserul." :
                        unload ? "Du lemnul la tocător cu [H]." : "Taie și aspiră lemn pentru tocător.",
                    stocked ? landmark : unload ? mill : "Lemn pentru laser",
                    stocked ? ObjectivePosition : unload ? _center : FindTimber(player.transform.position), charge);
            }
            string origin = AtTrunk ? "Rădăcinile au cedat. În scoarța Colosului a rămas o sămânță. O poți păstra în poiană când eliberezi drumul către cupru." :
                SeveredRoots == 0 ? "De sus, drona a văzut ce blochează cariera. Prima rădăcină a Colosului iese din pământ la nord-vest de atelier. O recunoști după fisura de chihlimbar." :
                "Prima rădăcină s-a desprins. Cealaltă ține încă trunchiul peste drum, la nord-est de atelier. Caută aceeași fisură aurie.";
            string instruction = AtTrunk ? "Lovește inima Colosului cu [Spațiu]." :
                SeveredRoots == 0 ? "Lovește fisura aurie la nord-vest de atelier [Spațiu]." :
                "Lovește fisura aurie la nord-est de atelier [Spațiu].";
            string boost = NeedsBiomass && ResinCollected < ResinForStrongCuts
                ? " Poți lovi deja. Fiecare copac tăiat în jurul fisurii îți întărește lovitura cu rășină."
                : "";
            string health = $"{(AtTrunk ? "Colos" : "Rădăcină")} · {Mathf.CeilToInt(TargetHealth)}/{MaxHealth} PV";
            string progress = health;
            if (AtTrunk) progress += $"\nLaser · {Mathf.Min(LaserCharge, ColossusCharge)}/{ColossusCharge}";
            else if (NeedsBiomass)
                progress += $"\nBonus de rășină · {Mathf.Min(ResinCollected, ResinForStrongCuts)}/{ResinForStrongCuts}";
            return new MissionObjective(1, AtTrunk ? "Sămânța Colosului" : landmark, origin + boost,
                instruction, landmark, ObjectivePosition, progress, health);
        }

        private BaseMineable _markedTree;
        private bool ShouldDeliverWood(PlayerSuck player, int needed)
        {
            double wood = player.GetCarriedUnits(ResourceType.Wood);
            return wood > 0 && (wood >= needed || player.currentCapacity >= player.maxCapacity * .85f ||
                FlatDistance(player.transform.position, _center) <= BaseRadius);
        }

        private Vector3 FindTimber(Vector3 from)
        {
            _markedTree = FieldWork.FindDeposit(BiomeRingCatalog.GetByIndex(0), from);
            return _markedTree ? _markedTree.transform.position : _center + Vector3.forward * 23f;
        }

        internal bool TryGetLoggingMission(out MissionObjective mission)
        {
            mission = default;
            if (!CampAvailable || CampCommissioned) return false;
            bool needsDrone = !LoggingCampBuilt && PlayerUpgrades.DroneCount < 2;
            string action = "Dronele duc lemnul la tocător. Poți continua expediția.";
            string progress = $"{LoggingLoads}/{LoggingLoadsRequired} transporturi";
            if (!LoggingCampBuilt)
            {
                var price = new BigDouble(LoggingCampCost);
                if (needsDrone)
                {
                    if (!InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades)) return false;
                    price = upgrades.GetDefinition(UpgradeType.DroneCount).GetCostBig(PlayerUpgrades.DroneCount);
                }
                var credits = EconomyManager.Instance ? EconomyManager.Instance.Credits : BigDouble.Zero;
                bool affordable = credits >= price;
                action = needsDrone ? affordable ? "Cumpără a doua dronă în [B] → Automatizare." : "Strânge credite pentru a doua dronă." :
                    affordable ? "Lângă gater, apasă [T] pentru a-l construi." : "Strânge credite pentru construcția gaterului.";
                var available = affordable ? price : credits.Floor();
                progress = $"{(needsDrone ? "Dronă" : "Gater")} · {ExpeditionJournal.CreditAmount(available)}/{ExpeditionJournal.CreditAmount(price)} Cr";
            }
            mission = new MissionObjective(1, "Gaterul din poiană",
                "Pe locul vechiului gater mai sunt două șine. Cu o pereche de drone, aici se poate tăia și căra lemn cât timp explorezi.",
                action, "Gaterul", LoggingCampPosition, progress);
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;

        private void Awake()
        {
            Instance = this;
            var home = FindAnyObjectByType<Base>();
            if (home != null) _center = new Vector3(home.transform.position.x, 0f, home.transform.position.z);
        }

        private void Start()
        {
            _landmarks = new ForestLandmarks(transform, _center, WreckPosition, ColossusPosition, RootOffsets, this);
            RefreshLandmarks();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_resinPopupAmount > 0 && Time.time >= _resinPopupAt)
            {
                FloatingTextManager.Spawn(_resinPopupPosition + Vector3.up * 2.4f, $"+{_resinPopupAmount} rășină · Laser", new Color(1f, .76f, .28f));
                _resinPopupAmount = 0;
            }
            var player = PlayerSuck.LocalInstance;
            if (player == null || EconomyManager.Instance == null) return;
            if (!LoggingCampBuilt && CampAvailable && Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame &&
                !WorkshopUI.MenuOpen)
                TryBuildLoggingCamp(player.transform.position);
            if (CopperUnlocked) return;
            _landmarks?.Animate(Stage, SeveredRoots, Mathf.Clamp01(_state.targetDamage / MaxHealth),
                !NeedsBiomass, player.transform.position);
            _state.activeSeconds += Time.deltaTime;

            if (Stage == ForestStage.Gather && EconomyManager.Instance.TotalCreditsAllTime >= SignalCredits)
            {
                SetStage(ForestStage.Wreck);
                FloatingTextManager.Spawn(player.transform.position + Vector3.up * 2, "Semnal de dronă detectat", Color.cyan);
            }
            if (Stage == ForestStage.Carrying)
            {
                _landmarks?.CarryFrame(player.transform);
                if (FlatDistance(player.transform.position, _center) <= BaseRadius)
                    SetStage(ForestStage.AtBase);
            }
            if (Stage != ForestStage.Repaired) return;
            if (_state.awaitingFirstFlight && DroneFleetManager.Instance != null && DroneFleetManager.Instance.ActiveDroneCount > 0)
            {
                _state.awaitingFirstFlight = false;
                _state.firstFlightSeconds = ActiveSeconds;
                FloatingTextManager.Spawn(player.transform.position + Vector3.up * 2, "Dronă în zbor · Atelier extins", Color.cyan);
                Debug.Log($"[ForestExpedition] Primul zbor: {FirstFlightSeconds:F1} s.");
                SaveManager.Instance?.SaveGame();
            }
            if (AtTrunk && _state.targetDamage > _state.preparedDamage && !NeedsBiomass)
                _state.targetDamage = Mathf.Max(_state.preparedDamage, _state.targetDamage - ColossusRegrowth * Time.deltaTime);
        }

        public bool IsLandmarkArea(Vector3 position, float padding = 0f)
        {
            if (FlatDistance(position, LoggingCampPosition) < ForestLoggingCamp.ClearanceRadius + padding) return true;
            if (FlatDistance(position, WreckPosition) < 4.5f + padding || FlatDistance(position, ColossusPosition) < 6.5f + padding)
                return true;
            foreach (Vector3 offset in RootOffsets)
                if (FlatDistance(position, _center + offset) < 4.5f + padding) return true;
            return false;
        }

        private static float FlatDistance(Vector3 a, Vector3 b) =>
            new Vector2(a.x - b.x, a.z - b.z).magnitude;

        public bool TryBuildLoggingCamp(Vector3 position)
        {
            if (LoggingCampBuilt || !CampAvailable || FlatDistance(position, LoggingCampPosition) > 6f) return false;
            if (PlayerUpgrades.DroneCount < 2 || EconomyManager.Instance == null || !EconomyManager.Instance.TrySpendCredits(new BigDouble(LoggingCampCost)))
            {
                FloatingTextManager.Spawn(position + Vector3.up * 2f, $"Utilaj forestier · 2 drone și {LoggingCampCost} Cr", Color.yellow);
                return false;
            }
            _state.loggingCampBuilt = true;
            ProceduralAudioBank.PlayBuySuccess();
            FloatingTextManager.Spawn(LoggingCampPosition + Vector3.up * 3f, "Fierăstrău pornit · 2 drone la transport", Color.green);
            SaveManager.Instance?.SaveGame();
            return true;
        }

        internal void NotifyLoggingDelivery(int loads = 1)
        {
            if (!LoggingCampBuilt || LoggingLoads >= LoggingLoadsRequired || loads <= 0) return;
            _state.loggingLoads += Mathf.Min(loads, LoggingLoadsRequired - LoggingLoads);
        }

        internal void CollectResin(PlayerDash source, Vector3 treePosition, bool largeTree)
        {
            if (!CanCollectResin || source == null ||
                PlayerSuck.LocalInstance == null || source.gameObject != PlayerSuck.LocalInstance.gameObject)
                return;
            Vector3 target = ObjectivePosition;
            if (FlatDistance(treePosition, target) > ResinRadius || FlatDistance(source.transform.position, target) > ResinRadius * 2f)
                return;

            int amount = Mathf.Min(largeTree ? 16 : 8, Mathf.Min(BiomassNeeded - LaserCharge, ResinCapacity - ResinCollected));
            _state.resinCollected += amount;
            if (_resinPopupAmount == 0) _resinPopupAt = Time.time + 0.6f;
            _resinPopupAmount += amount;
            _resinPopupPosition = treePosition;
            if (!CanCollectResin) SaveManager.Instance?.SaveGame();
        }

        internal void Hit(int landmark, PlayerDash dash)
        {
            if (dash == null || PlayerSuck.LocalInstance == null || dash.gameObject != PlayerSuck.LocalInstance.gameObject) return;
            bool atWreck = Stage == ForestStage.Wreck && landmark == -1;
            if (!atWreck && (Stage != ForestStage.Repaired || landmark != _state.severedRoots)) return;
            if (!atWreck && AtTrunk && TargetHealth <= 0f && NeedsBiomass) return;

            Vector3 pos = ObjectivePosition + Vector3.up;
            float previousDamage = _state.targetDamage;
            // Even the regenerating trunk keeps the mechanical part of each cut.
            float resinStrength = Mathf.Clamp01((float)ResinCollected / ResinForStrongCuts);
            float mechanicalCut = dash.damage * Mathf.Lerp(.32f, .72f, resinStrength);
            _state.targetDamage += !atWreck && NeedsBiomass ? mechanicalCut : dash.damage;
            if (!atWreck) _state.preparedDamage += mechanicalCut;

            WorldVfxManager.SpawnHitBurst(pos, ResourceType.Wood);
            ProceduralAudioBank.PlayMaterialHit(ResourceType.Wood);
            if (TargetHealth > 0)
            {
                string text = $"-{Mathf.CeilToInt(_state.targetDamage - previousDamage)}";
                FloatingTextManager.Spawn(pos, text, Color.white, 0.9f);
                return;
            }
            if (!atWreck && AtTrunk && NeedsBiomass)
            {
                _state.targetDamage = _state.preparedDamage = MaxHealth;
                FloatingTextManager.Spawn(pos, "Inima e expusă · Încarcă laserul la tocător", Color.cyan);
                SaveManager.Instance?.SaveGame();
                return;
            }
            WorldVfxManager.SpawnShatterBurst(pos, ResourceType.Wood, true);
            ProceduralAudioBank.PlayNodeShatter(true);
            if (atWreck)
            {
                SetStage(ForestStage.Carrying);
                return;
            }
            if (!AtTrunk)
            {
                _state.severedRoots++;
                _state.targetDamage = 0;
                _state.preparedDamage = 0;
                RefreshLandmarks();
                FloatingTextManager.Spawn(pos, SeveredRoots == 1 ? "Fisura s-a deschis · Drona vede rădăcina dinspre răsărit" :
                    "Ambele rădăcini au cedat · Drumul duce la Colos", Color.green);
                SaveManager.Instance?.SaveGame();
                return;
            }
            _state.copperSeconds = ActiveSeconds;
            _state.stage = ForestStage.Copper;
            _state.targetDamage = 0;
            _state.preparedDamage = 0;
            if (InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades)) upgrades.UnlockCopper();
            RefreshLandmarks();
            string message = "Drumul spre cupru e liber.\nSămânța Colosului a ajuns în poiană.";
            FloatingTextManager.Spawn(pos, message, new Color(1f, .65f, .22f), 1.5f, 3.5f);
            ProceduralAudioBank.PlayContractComplete();
            Debug.Log($"[ForestExpedition] Colos doborât: {CopperSeconds:F1} s.");
            SaveManager.Instance?.SaveGame();
        }

        public void OnDronePurchased()
        {
            if (Stage != ForestStage.AtBase) return;
            _state.awaitingFirstFlight = true;
            SetStage(ForestStage.Repaired);
        }

        private void SetStage(ForestStage stage)
        {
            _state.stage = stage;
            _state.targetDamage = 0;
            _state.preparedDamage = 0;
            RefreshLandmarks();
            SaveManager.Instance?.SaveGame();
        }

        private void RefreshLandmarks() => _landmarks?.Refresh(Stage, _state.severedRoots);
        internal void RefreshSeedVisibility() => _landmarks?.RefreshSeed(Stage);

        public ForestExpeditionState CaptureState() => _state;

        public void RestoreState(ForestExpeditionState saved)
        {
            _state = saved ?? new ForestExpeditionState();
            _state.stage = (ForestStage)Mathf.Clamp((int)_state.stage, (int)ForestStage.Gather, (int)ForestStage.Copper);
            _state.severedRoots = Mathf.Clamp(_state.severedRoots, 0, RootOffsets.Length);
            _state.resinCollected = Mathf.Max(0, _state.resinCollected);
            _state.loggingLoads = _state.loggingCampBuilt ? Mathf.Clamp(_state.loggingLoads, 0, LoggingLoadsRequired) : 0;
            _state.loggingTimber = LoggingCampBuilt && double.IsFinite(_state.loggingTimber) ? Math.Max(0, _state.loggingTimber) : 0;
            _state.loggingSawProgress = LoggingCampBuilt && float.IsFinite(_state.loggingSawProgress) ? Mathf.Max(0, _state.loggingSawProgress) : 0;
            _state.targetDamage = Mathf.Clamp(_state.targetDamage, 0,
                Stage == ForestStage.Repaired && AtTrunk ? MaxHealth : MaxHealth - 1);
            _state.preparedDamage = Mathf.Clamp(_state.preparedDamage, 0, _state.targetDamage);
            _resinPopupAmount = 0;
            RefreshLandmarks();
        }

        public void ResetProgress() => RestoreState(null);
    }

    internal sealed class ForestDashTarget : MonoBehaviour, IMineable
    {
        internal ForestExpedition Expedition;
        internal int Landmark;
        public void OnDashHit(PlayerDash dash) => Expedition.Hit(Landmark, dash);
    }
}
