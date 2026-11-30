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
        public const int RepairFuel = 470;
        public const int LoggingCampCost = 600;
        public const int LoggingLoadsRequired = 12;
        public const float ResinRadius = 28f;
        private const int SignalCredits = 200;
        private const float BaseRadius = 7f;
        private const float ColossusRegrowth = 15f;
        private static readonly int[] LaserFuel = { 1150, 2400, 10000 };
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
        public int BiomassProcessed => EconomyManager.Instance != null ? EconomyManager.Instance.TotalItemsShredded.ToIntSafe() : 0;
        public int ResinCollected => _state.resinCollected;
        public int ResinCapacity => Stage == ForestStage.Repaired ? ResinReserves[_state.severedRoots] : 0;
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

        public bool TryGetObjectivePosition(out Vector3 position)
        {
            position = ObjectivePosition;
            if (CampAvailable && !CopperUnlocked && !LoggingCampBuilt)
            {
                position = LoggingCampPosition;
                return true;
            }
            return Stage != ForestStage.Gather && !CopperUnlocked && (Stage != ForestStage.AtBase || !NeedsBiomass);
        }

        public string ObjectiveText
        {
            get
            {
                if (CopperUnlocked) return string.Empty;
                int progress = Stage == ForestStage.Repaired ? LaserCharge : BiomassProcessed;
                string fuel = $"{progress}/{BiomassNeeded}";
                switch (Stage)
                {
                    case ForestStage.Gather:
                        int cr = EconomyManager.Instance != null ? EconomyManager.Instance.TotalCreditsAllTime.ToIntSafe() : 0;
                        return $"Semnal slab · {Mathf.Min(cr, SignalCredits)}/{SignalCredits} Cr câștigate\nMergi cu WASD spre un copac. [Spațiu] lovește în față. Ține clic dreapta și du lemnul la tocător.";
                    case ForestStage.Wreck:
                        return $"Semnalul epavei · {Bearing()}\nSparge trunchiul prin dash · {Mathf.CeilToInt(TargetHealth)}/{MaxHealth} PV";
                    case ForestStage.Carrying:
                        return $"Șasiu recuperat · Baza {Bearing()}\nDu-l la tocător pentru reparație.";
                    case ForestStage.AtBase:
                        if (NeedsBiomass) return $"Motorul dronei · Biomasă procesată {fuel}\nAlimentează tocătorul. [B] Atelier: turație.";
                        if (!CanRepairDrone) return $"Motor încărcat · Baza {Bearing()}\nÎntoarce-te la atelier cu 120 Cr.";
                        return "Șasiu pregătit · Reparație 120 Cr\n[B] Magazin → [4] Automatizare → [1] Repară.";
                    default:
                        if (CampAvailable && !LoggingCampBuilt)
                        {
                            int drones = PlayerUpgrades.DroneCount;
                            string equipment = drones < 2 ? "[B] → [4] → [1] Cumpără a doua dronă." :
                                $"La marcaj, [T] construiește utilajul ({LoggingCampCost} Cr).";
                            return $"Exploatare forestieră · {Bearing(LoggingCampPosition)}\n{equipment}\nFierăstrăul taie, două drone transportă lemnul.";
                        }
                        if (AtTrunk && LoggingCampBuilt && !CampCommissioned && !NeedsBiomass)
                            return $"Exploatare în probe · {LoggingLoads}/{LoggingLoadsRequired} transporturi\nDronele livrează la tocător. Între timp, slăbește scoarța Colosului.";
                        string target = AtTrunk ? "Colosul" : $"Rădăcina {_state.severedRoots + 1}/2";
                        if (NeedsBiomass)
                        {
                            string task = TargetHealth <= 1f ? "Scoarță deschisă" : $"Dash în scoarță · {Mathf.CeilToInt(TargetHealth)} PV";
                            string reserve = $"Rășină {ResinCollected}/{ResinCapacity}";
                            string goal = $"{target} · {Bearing()} · Laser {fuel}";
                            if (CanCollectResin)
                                return $"{goal}\n{reserve} · Taie copaci la cel mult {ResinRadius:0} m de țintă.\n{task}";
                            return $"{goal}\n{reserve} · Rezerva epuizată\n{task}. [H] La tocător · [F] Overclock.";
                        }
                        string detail = AtTrunk ? "Dash · Regen. 15 PV/s" : "Dash în fisură";
                        return $"{target} · {Bearing()}\n{detail} · {Mathf.CeilToInt(TargetHealth)}/{MaxHealth} PV";
                }
            }
        }

        private string Bearing() => Bearing(ObjectivePosition);
        private string Bearing(Vector3 destination)
        {
            if (PlayerSuck.LocalInstance == null) return string.Empty;
            Vector3 player = PlayerSuck.LocalInstance.transform.position;
            float distance = FlatDistance(player, destination);
            return distance < 2f ? "Aici" : $"{BiomeRingCatalog.GetCardinalDirectionRO(player, destination)} {Mathf.RoundToInt(distance)} m";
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
                !(SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen) &&
                !(ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen) &&
                !(InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen))
                TryBuildLoggingCamp(player.transform.position);
            if (CopperUnlocked) return;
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

            Vector3 pos = ObjectivePosition + Vector3.up;
            float previousDamage = _state.targetDamage;
            if (!atWreck && (NeedsBiomass || (AtTrunk && !CampCommissioned)))
            {
                _state.targetDamage = Mathf.Min(MaxHealth - 1f, previousDamage + dash.damage);
                _state.preparedDamage = _state.targetDamage;
                if (previousDamage == _state.targetDamage) return;
            }
            else
                _state.targetDamage += dash.damage;

            WorldVfxManager.SpawnHitBurst(pos, ResourceType.Wood);
            ProceduralAudioBank.PlayMaterialHit(ResourceType.Wood);
            if (TargetHealth > 0)
            {
                string text = TargetHealth <= 1f && NeedsBiomass
                    ? (AtTrunk && !CampCommissioned ? "Pune exploatarea forestieră în funcțiune" : "Scoarță deschisă · Încarcă laserul")
                    : $"-{Mathf.CeilToInt(_state.targetDamage - previousDamage)}";
                FloatingTextManager.Spawn(pos, text, Color.white, 0.9f);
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
                FloatingTextManager.Spawn(pos, "Rădăcină tăiată · Atelier extins", Color.green);
                SaveManager.Instance?.SaveGame();
                return;
            }
            _state.copperSeconds = ActiveSeconds;
            _state.stage = ForestStage.Copper;
            _state.targetDamage = 0;
            _state.preparedDamage = 0;
            if (InstanceHandler.TryGetInstance(out PlayerUpgrades upgrades)) upgrades.UnlockCopper();
            RefreshLandmarks();
            string message = "Drum deschis spre cupru!\nFierăstrăul și cele două drone rămân la lemn.";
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
            _state.targetDamage = Mathf.Clamp(_state.targetDamage, 0, MaxHealth - 1);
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
