using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using ProgressiveSample;
using Object = UnityEngine.Object;

// In the Unity Editor, choose Tools > Playtests > Forest to Copper (Fresh Save).
// unity command script run --file Tools/Playtests/ForestBench.cs --entry ForestBench.Start
// StartWorkshop buys at the base at most once per 11 seconds and scouts roots while the laser charges.
// StartOverclock uses F when the silo has work and the shredder has cooled.
// StartResin operates from the workshop, clears wood around the roots and verifies a copper drop after crossing.
// The clock starts on the first input frame. Unity physics continues at the project's fixed timestep.
public static class ForestBench
{
    const string MarkerName = "ForestBench_running";
    public static string Start() { return Begin(1f / 15f, false, false); }
    public static string StartFine() { return Begin(1f / 30f, false, false); }
    public static string StartWorkshop() { return Begin(1f / 15f, true, false); }
    public static string StartOverclock() { return Begin(1f / 15f, false, true); }
    public static string StartResin() { return Begin(1f / 15f, true, false, true); }
    static string Begin(float step, bool shopAtBase, bool overclock, bool resinRoute = false)
    {
        if (!Application.isPlaying) return "Enter Play Mode first.";
        if (GameObject.Find(MarkerName)) return "Already running.";
        if (string.IsNullOrEmpty(UnityEditor.SessionState.GetString("ForestPlaytest.SavePath", "")))
            return "Start an isolated session via Tools > Playtests > Forest to Copper (Fresh Save).";
        var player = PlayerSuck.LocalInstance;
        if (!player || !ForestExpedition.Instance) return "Waiting for the local player and expedition.";
        var marker = new GameObject(MarkerName);
        var run = new Run(player, marker, step, shopAtBase, overclock, resinRoute);
        player.StartCoroutine(run.Play());
        return "Started. Progress: Library/ForestPlaytest/last-run.txt";
    }
    public static string Stop()
    {
        var marker = GameObject.Find(MarkerName);
        if (marker) Object.Destroy(marker);
        return "Stopped.";
    }

    sealed class Run
    {
        readonly PlayerSuck player;
        readonly GameObject marker;
        readonly ForestExpedition quest;
        readonly PlayerUpgrades upgrades;
        readonly UpgradeShopView shop;
        readonly EconomyManager economy;
        readonly Vector3 home;
        readonly float tick;
        readonly bool shopAtBase;
        readonly bool useOverclock;
        readonly bool resinRoute;
        readonly string logFile;
        readonly string lastFile;
        float start, nextDash, nextBuy, nextScan, nextLog, nextNavigation, nextHealthNote, lastCollection;
        float nextOverclock, overclockSeconds;
        float campKeyAt;
        int campShopStep;
        bool campNoted, loadsNoted;
        float fullSeconds, unloadSeconds, blockedSeconds, objectiveSeconds, farmSeconds;
        float totalFull, totalBlocked, totalUnload, totalObjective, totalFarm;
        float firstFlight = -1, copper = -1, entry = -1, prevStageTime, arenaHealth;
        Vector3 previousLocation, avoidance;
        bool returning, wasOutside, sawCopper;
        int trips, buys, dashInputs, turn, previousBag, roots;
        string prevStage = "", activity = "", prevActivity = "";
        Vector3 dest;
        BaseMineable tree;
        BaseMineable fieldNode;
        Vector3? lastCopperNode;
        float nextFieldScan;
        float nextResinTrip;
        ResourceType fieldResource;
        Loot item;
        int preparingRoot = -1;
        int returnedForCharge = -1;
        readonly Dictionary<Loot, (Vector3 position, float until)> blockedLoot = new();
        Gamepad pad;
        Keyboard keys;
        Mouse mouse;
        static readonly UpgradeType[] Plan = {
            UpgradeType.Damage, UpgradeType.InventorySpace, UpgradeType.WoodPerTree,
            UpgradeType.ShredderRpm, UpgradeType.WoodPerTree, UpgradeType.MoveSpeed,
            UpgradeType.ShredderRpm, UpgradeType.SiloCapacity, UpgradeType.Damage,
            UpgradeType.WoodPerTree, UpgradeType.ShredderRpm, UpgradeType.ShredValue,
            UpgradeType.SiloCapacity, UpgradeType.ShredderRpm, UpgradeType.DroneCount,
            UpgradeType.ShredderBlades, UpgradeType.WoodPerTree, UpgradeType.InventorySpace,
            UpgradeType.Damage, UpgradeType.ShredderRpm, UpgradeType.DroneSpeed
        };
        static readonly UpgradeType[] Grow = {
            UpgradeType.WoodPerTree, UpgradeType.ShredderRpm, UpgradeType.ShredValue,
            UpgradeType.DroneCount, UpgradeType.Damage, UpgradeType.SiloCapacity,
            UpgradeType.MoveSpeed, UpgradeType.DroneSpeed, UpgradeType.InventorySpace,
            UpgradeType.ShredderBlades
        };

        public Run(PlayerSuck player, GameObject marker, float dt, bool localShop, bool overclock, bool resinRoute)
        {
            this.player = player; this.marker = marker; tick = dt; shopAtBase = localShop; useOverclock = overclock;
            this.resinRoute = resinRoute;
            quest = ForestExpedition.Instance;
            economy = EconomyManager.Instance;
            upgrades = Object.FindAnyObjectByType<PlayerUpgrades>();
            shop = Object.FindAnyObjectByType<UpgradeShopView>();
            home = Object.FindAnyObjectByType<Base>().transform.position;
            var dir = Path.Combine(Application.dataPath, "../Library/ForestPlaytest");
            Directory.CreateDirectory(dir);
            lastFile = Path.Combine(dir, "last-run.txt");
            logFile = Path.Combine(dir, "run-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".txt");
        }

        public IEnumerator Play()
        {
            float previousTick = Time.captureDeltaTime;
            float previousScale = Time.timeScale;
            var input = InputSystem.settings;
            var previousFocus = input.editorInputBehaviorInPlayMode;
            var previousBackground = input.backgroundBehavior;
            bool restored = false;
            void RestoreInput()
            {
                if (restored) return;
                restored = true;
                EditorApplication.playModeStateChanged -= EndPlay;
                AssemblyReloadEvents.beforeAssemblyReload -= RestoreInput;
                EditorApplication.quitting -= RestoreInput;
                Time.captureDeltaTime = previousTick;
                Time.timeScale = previousScale;
                if (input)
                {
                    input.editorInputBehaviorInPlayMode = previousFocus;
                    input.backgroundBehavior = previousBackground;
                }
                if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
                if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
                if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
                if (marker) { marker.SetActive(false); Object.Destroy(marker); }
            }
            void EndPlay(PlayModeStateChange state)
            {
                if (state == PlayModeStateChange.ExitingPlayMode) RestoreInput();
            }
            EditorApplication.playModeStateChanged += EndPlay;
            AssemblyReloadEvents.beforeAssemblyReload += RestoreInput;
            EditorApplication.quitting += RestoreInput;
            try
            {
                input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                Time.timeScale = 1;
                Time.captureDeltaTime = tick;
                start = Time.time;
                previousLocation = player.transform.position;
                File.WriteAllText(lastFile, "");
                pad = InputSystem.AddDevice<Gamepad>();
                keys = InputSystem.AddDevice<Keyboard>();
                mouse = InputSystem.AddDevice<Mouse>();
                Log("START step=" + tick + " baseShopping=" + shopAtBase + " overclock=" + useOverclock + " resinRoute=" + resinRoute + " physics=" + Time.fixedDeltaTime + " initialActive=" + quest.ActiveSeconds.ToString("F1"));
                while (!restored && marker && quest && player)
                {
                    float t = Time.time - start;
                    string stage = quest.Stage.ToString();
                    if (stage != prevStage)
                    {
                        if (prevStage.Length > 0) LogStage(prevStage);
                        Log($"stage={stage} previous={prevStage} previousDuration={t - prevStageTime:F1} goal={quest.ObjectiveText}");
                        prevStage = stage; prevStageTime = t;
                        nextScan = nextBuy = 0;
                        tree = null; item = null; returning = false;
                    }
                    int severed = quest.CaptureState().severedRoots;
                    if (!campNoted && quest.LoggingCampBuilt)
                    {
                        campNoted = true;
                        Log($"LOGGING CAMP built with T, owned drones={PlayerUpgrades.DroneCount} loads={quest.LoggingLoads}");
                    }
                    if (!loadsNoted && quest.LoggingCampBuilt && quest.LoggingLoads >= ForestExpedition.LoggingLoadsRequired)
                    {
                        loadsNoted = true;
                        Log($"LOGGING deliveries completed, {quest.LoggingLoads} loads");
                    }
                    if (severed > roots)
                    {
                        roots = severed;
                        Log($"ROOT {roots} felled biomass={quest.BiomassProcessed} resin={quest.ResinCollected} impact={PlayerUpgrades.Damage:F0}");
                    }
                    if (firstFlight < 0 && DroneFleetManager.Instance && DroneFleetManager.Instance.ActiveDroneCount > 0)
                    {
                        firstFlight = t; Log("FIRST FLIGHT " + t.ToString("F1") + "s");
                    }
                    if (copper < 0 && quest.CopperUnlocked)
                    {
                        copper = t; Log($"COLOSSUS {t:F1}s tier={PlayerUpgrades.PiercingTier}");
                    }
                    if (copper >= 0 && sawCopper && entry < 0)
                    {
                        entry = t;
                        LogStage(stage);
                        Log($"COMPLETE firstFlight={firstFlight:F1} copper={copper:F1} entry={t:F1} trips={trips} buys={buys} dashInputs={dashInputs} overclock={overclockSeconds:F1}s loggingCamp={quest.LoggingCampBuilt} loggingLoads={quest.LoggingLoads}");
                        Log($"TOTAL silo90={totalFull:F1}s unloadTravelAndDeposit={totalUnload:F1}s blockedAtFullDepot={totalBlocked:F1}s objectiveTravelAndHits={totalObjective:F1}s harvestAndVacuum={totalFarm:F1}s");
                        if (!resinRoute) break;
                    }
                    if (entry >= 0 && (CopperDropped() || t > entry + 60))
                    {
                        Log(CopperDropped() ? $"EXTRACTED a copper drop at {lastCopperNode}, elapsed after crossing={t - entry:F1}s" : "No copper drop observed within 60s.");
                        break;
                    }
                    if (t > 2100) { Log("TIMEOUT"); break; }
                    if (t >= nextLog)
                    {
                        nextLog = t + 15;
                        Log($"stage={stage} activity={activity} pos={player.transform.position} goal={dest} bag={player.currentCapacity}/{player.maxCapacity} totalCr={economy.TotalCreditsAllTime.Format()} Cr={economy.Credits.Format()} biomass={quest.BiomassProcessed} resin={quest.ResinCollected} charge={quest.LaserCharge}/{quest.BiomassNeeded} health={quest.TargetHealth:F0} trips={trips}");
                    }
                    if (t >= nextBuy && (!shopAtBase || Flat(player.transform.position - home).magnitude < 5f))
                    {
                        Shop(stage);
                        nextBuy = t + (shopAtBase ? 11f : 1.2f);
                    }
                    Tick(stage, t);
                    CountActivity();
                    yield return null;
                }
            }
            finally { RestoreInput(); }
        }
        void CountActivity()
        {
            bool full = economy.TotalSiloStored >= .9 * economy.MaxSiloCapacity;
            if (full) fullSeconds += Time.deltaTime;
            if (activity == "unload")
            {
                unloadSeconds += Time.deltaTime;
                if (full && player.currentCapacity > 0 && Flat(player.transform.position - home).magnitude < 3.3f)
                    blockedSeconds += Time.deltaTime;
            }
            else if (activity == "carry chassis home" || activity == "open objective" || activity == "enter copper")
                objectiveSeconds += Time.deltaTime;
            else
                farmSeconds += Time.deltaTime;
        }
        void LogStage(string stage)
        {
            Log($"ACTIVITY {stage} silo90={fullSeconds:F1}s unloadTravelAndDeposit={unloadSeconds:F1}s blockedAtFullDepot={blockedSeconds:F1}s objectiveTravelAndHits={objectiveSeconds:F1}s harvestAndVacuum={farmSeconds:F1}s");
            totalFull += fullSeconds;
            totalBlocked += blockedSeconds;
            totalUnload += unloadSeconds;
            totalObjective += objectiveSeconds;
            totalFarm += farmSeconds;
            fullSeconds = blockedSeconds = unloadSeconds = objectiveSeconds = farmSeconds = 0;
        }
        void Shop(string stage)
        {
            if (CampPending || campShopStep != 0) return;
            // Use exactly the purchase method triggered by the shop, with earned money.
            bool waitingForDrone = stage != "Repaired" && stage != "Copper";
            if (stage == "AtBase" && !quest.NeedsBiomass && upgrades.GetLevel(UpgradeType.DroneCount) == 0)
                if (Buy(UpgradeType.DroneCount, 0)) return;
            int repairCost = upgrades.GetDefinition(UpgradeType.DroneCount).GetCost(0);
            int reserve = stage == "AtBase" && economy.TotalCreditsAllTime.ToDouble() >= repairCost ? repairCost : 0;
            while (turn < Plan.Length)
            {
                UpgradeType choice = Plan[turn];
                if (waitingForDrone && (choice == UpgradeType.DroneCount || choice == UpgradeType.DroneSpeed)) { turn++; continue; }
                if (upgrades.GetExpeditionLock(choice) != null) { turn++; continue; }
                if (Buy(choice, reserve)) turn++;
                return;
            }
            UpgradeType pick = UpgradeType.WoodPerTree;
            float best = float.MaxValue;
            foreach (UpgradeType choice in Grow)
            {
                if (waitingForDrone && (choice == UpgradeType.DroneCount || choice == UpgradeType.DroneSpeed)) continue;
                if (upgrades.GetExpeditionLock(choice) != null) continue;
                if (choice == UpgradeType.MoveSpeed && upgrades.GetLevel(choice) >= 4) continue;
                if (choice == UpgradeType.InventorySpace && upgrades.GetLevel(choice) >= 5) continue;
                var def = upgrades.GetDefinition(choice);
                if (!def || upgrades.IsMaxed(def)) continue;
                int price = def.GetCost(upgrades.GetLevel(choice));
                // Favor yield, impact, and shredder capacity over the size of the fleet.
                float score = price * (choice == UpgradeType.ShredderBlades || choice == UpgradeType.DroneCount ? .58f : 1f);
                if (score < best) { best = score; pick = choice; }
            }
            if (best < float.MaxValue) Buy(pick, reserve);
        }
        bool CampPending => roots > 0 && !quest.CopperUnlocked && !quest.LoggingCampBuilt;
        bool CanBuySecondDrone => economy.Credits >= upgrades.GetDefinition(UpgradeType.DroneCount).GetCostBig(1);

        Key BuyCampDrone(float t)
        {
            if (t < campKeyAt) return Key.None;
            campKeyAt = t + .45f;
            if (!shop) return Key.None;
            if (PlayerUpgrades.DroneCount >= 2)
            {
                if (shop.IsOpen) return Key.B;
                campShopStep = 0;
                return Key.None;
            }
            if (!shop.IsOpen) { campShopStep = 1; return Key.B; }
            if (campShopStep < 2) { campShopStep = 2; return Key.Digit4; }
            campShopStep = 1;
            return Key.Digit1;
        }
        bool Buy(UpgradeType type, int reserve)
        {
            int level = upgrades.GetLevel(type);
            var def = upgrades.GetDefinition(type);
            if (!def || upgrades.IsMaxed(def) || economy.Credits.ToDouble() < def.GetCostBig(level).ToDouble() + reserve) return false;
            upgrades.TryPurchaseUpgrade(type);
            if (upgrades.GetLevel(type) == level) return false;
            buys++; Log($"upgrade={type} level={level + 1}"); return true;
        }
        void Tick(string stage, float t)
        {
            var pos = player.transform.position;
            float homeDistance = Flat(pos - home).magnitude;
            if (previousBag != player.currentCapacity)
            {
                previousBag = player.currentCapacity;
                lastCollection = t;
            }
            if (homeDistance >= 8) wasOutside = true;
            if (wasOutside && homeDistance < 3.2f && player.currentCapacity > 0) { trips++; wasOutside = false; }
            bool attack = false, vacuum = false;
            Key campKey = Key.None;
            float stop = .6f;
            if (quest.CopperUnlocked)
            {
                activity = "enter copper";
                dest = home + Flat(quest.ColossusPosition - home).normalized * 170f;
                if (homeDistance > 162 && PlayerUpgrades.PiercingTier >= 2) sawCopper = true;
                if (entry >= 0)
                {
                    var target = FindFieldNode(t, ResourceType.Copper);
                    dest = target ? target.transform.position : home + Flat(quest.ColossusPosition - home).normalized * 200f;
                    if (target) lastCopperNode = dest;
                    activity = "extract copper";
                    attack = target && Flat(dest - pos).magnitude < 4f;
                    stop = .2f;
                }
            }
            else if (stage == "Carrying")
            {
                activity = "carry chassis home"; dest = home + Flat(pos - home).normalized * 2.2f;
            }
            else if (campShopStep != 0 || (CampPending && PlayerUpgrades.DroneCount < 2 && CanBuySecondDrone))
            {
                activity = "buy a logging drone";
                dest = pos;
                campKey = BuyCampDrone(t);
            }
            else if (CampPending && PlayerUpgrades.DroneCount >= 2 && economy.Credits.ToDouble() >= ForestExpedition.LoggingCampCost)
            {
                activity = "build logging camp";
                dest = quest.LoggingCampPosition;
                if (Flat(dest - pos).magnitude < 5f && t >= campKeyAt)
                { campKey = Key.T; campKeyAt = t + 1.2f; }
            }
            else if (stage == "Wreck" || (stage == "Repaired" && !CampPending && (!quest.NeedsBiomass || PrepareWhileCharging())))
            {
                activity = "open objective"; dest = quest.ObjectivePosition;
                attack = Flat(dest - pos).magnitude < 4.2f;
                stop = .2f;
                if (quest.TargetHealth != arenaHealth && t >= nextHealthNote)
                {
                    arenaHealth = quest.TargetHealth; nextHealthNote = t + 8f;
                    Log($"objective hitpoints={arenaHealth:F0} position={dest}");
                }
            }
            else if (stage == "Repaired" && !CampPending && SeekResin(t, pos))
            {
                var target = FindFieldNode(t, ResourceType.Wood);
                dest = target ? target.transform.position : quest.ObjectivePosition;
                activity = "cut resin trees";
                attack = target && Flat(dest - pos).magnitude < 4f;
                stop = .2f;
            }
            else
            {
                if (resinRoute && stage == "Repaired" && quest.NeedsBiomass && !quest.CanCollectResin &&
                    returnedForCharge != quest.SeveredRoots)
                {
                    Log($"RESERVE full at {quest.ResinCollected}. Returning to the mill with laser {quest.LaserCharge}/{quest.BiomassNeeded}.");
                    returnedForCharge = quest.SeveredRoots;
                    returning = true;
                }
                if (player.currentCapacity >= player.maxCapacity || (stage == "AtBase" && !quest.NeedsBiomass && economy.Credits.ToDouble() >= ForestExpedition.DroneRepairCredits))
                    returning = true;
                if (returning && player.currentCapacity == 0 && homeDistance < 4f) returning = false;
                if (returning)
                {
                    activity = "unload"; dest = home + Flat(pos - home).normalized * 2.0f; stop = .4f;
                }
                else
                {
                    if (t >= nextScan || (!tree && !item))
                    {
                        Scan(pos); nextScan = t + .35f;
                    }
                    if (item && item.isActiveAndEnabled && item.rigidbody && !item.rigidbody.isKinematic)
                    {
                        activity = "vacuum";
                        dest = item.transform.position;
                        var toLoot = Flat(dest - pos);
                        vacuum = toLoot.sqrMagnitude < 32 && Vector3.Dot(player.transform.forward, toLoot.normalized) > .3f;
                        stop = .8f;
                        if (t - lastCollection > 3f)
                        {
                            blockedLoot[item] = (item.transform.position, t + 20);
                            item = null; nextScan = 0; lastCollection = t;
                            vacuum = false;
                            if (player.currentCapacity > 0) returning = true;
                        }
                    }
                    else if (tree && tree.isActiveAndEnabled)
                    {
                        activity = "cut tree"; dest = tree.transform.position;
                        attack = Flat(dest - pos).magnitude < 3.2f;
                        stop = .18f;
                    }
                    else
                    {
                        activity = "find trees"; dest = home + new Vector3(0, 0, 14);
                        if (player.currentCapacity > 0) returning = true;
                    }
                }
            }
            Vector3 dir = Flat(dest - pos);
            Vector3 radial = Flat(pos - home);
            if (radial.sqrMagnitude < 64f && Flat(dest - home).sqrMagnitude > 25f && dir.sqrMagnitude > 1f)
            {
                // Walk around the shredder's solid body on the way out of the depot.
                Vector3 heading = dir.normalized;
                float nearest = Mathf.Clamp(-Vector3.Dot(radial, heading), 0, dir.magnitude);
                if (nearest > .15f && (radial + nearest * heading).sqrMagnitude < 12.25f)
                {
                    Vector3 tangent = Vector3.Cross(Vector3.up, radial.normalized);
                    if (Vector3.Dot(tangent, heading) < 0) tangent = -tangent;
                    dir = radial.normalized * 2.3f + tangent * 4.4f;
                    vacuum = false;
                }
            }
            if (dir.sqrMagnitude > 2 && Physics.SphereCast(pos + Vector3.up * .78f, .30f, dir.normalized,
                out var obstruction, 2.1f, 1 << ProceduralNodeFactory.ResolveResourceLayer(), QueryTriggerInteraction.Ignore))
            {
                // Clear trees between the character and the workshop, loot or trail.
                attack = true; vacuum = false;
            }
            // If the route is blocked by a tree, dash it or sidestep the base.
            if (t >= nextNavigation)
            {
                bool stuck = Flat(pos - previousLocation).sqrMagnitude < .8f && dir.magnitude > 1.4f && activity == prevActivity;
                avoidance = stuck ? Vector3.Cross(Vector3.up, dir.normalized) * .9f : Vector3.zero;
                previousLocation = pos; prevActivity = activity; nextNavigation = t + 1.6f;
            }
            if (avoidance != Vector3.zero && dir.magnitude > 4f && !vacuum) attack = true;
            Vector3 movement = dir.magnitude > stop ? (dir.normalized + avoidance).normalized : Vector3.zero;
            Vector3 facing = Flat(player.transform.forward).normalized;
            bool dash = attack && !vacuum && t >= nextDash &&
                (dir.magnitude < 1.2f || Vector3.Dot(facing, dir.normalized) > .55f || avoidance != Vector3.zero);
            if (dash) { nextDash = t + .55f; dashInputs++; }
            var state = new GamepadState { leftStick = new Vector2(movement.x, movement.z) };
            if (dash) state = state.WithButton(GamepadButton.West);
            InputSystem.QueueStateEvent(pad, state);
            bool toggle = false;
            var shredder = MegaShredderController.Instance;
            if (shredder && shredder.IsOverclockActive) overclockSeconds += Time.deltaTime;
            if (useOverclock && shredder && !shredder.IsOverheated && t >= nextOverclock &&
                economy.TotalCreditsAllTime.ToDouble() >= 80)
            {
                toggle = shredder.IsOverclockActive
                    ? shredder.HeatNormalized > .85f || economy.TotalSiloStored < 1
                    : shredder.HeatNormalized < .20f && economy.TotalSiloStored >= 8;
                if (toggle) nextOverclock = t + 1.5f;
            }
            var mouseState = new MouseState();
            if (vacuum) mouseState = mouseState.WithButton(MouseButton.Right);
            InputSystem.QueueStateEvent(mouse, mouseState);
            var keyboard = new KeyboardState();
            if (toggle) keyboard.Set(Key.F, true);
            if (campKey != Key.None) keyboard.Set(campKey, true);
            InputSystem.QueueStateEvent(keys, keyboard);
        }
        bool PrepareWhileCharging()
        {
            if (!shopAtBase) return false;
            int root = quest.SeveredRoots;
            if (quest.TargetHealth <= 1f)
            {
                if (preparingRoot == root)
                {
                    Log($"BARK {root + 1} exposed while charging at {quest.LaserCharge}/{quest.BiomassNeeded}");
                    preparingRoot = -1;
                }
                return false;
            }
            if (preparingRoot == root) return true;
            // Enough stock for an excursion before another load is needed.
            double stock = economy.TotalSiloStored;
            var shredder = MegaShredderController.Instance;
            if (!shredder || stock < Math.Min(economy.MaxSiloCapacity * .8, shredder.UnitsPerSecond * 25)) return false;
            preparingRoot = root;
            Log($"EXCURSION {root + 1} stock={stock:F0} laser={quest.LaserCharge}/{quest.BiomassNeeded}");
            return true;
        }
        BaseMineable FindFieldNode(float time, ResourceType resource)
        {
            if (time < nextFieldScan && fieldResource == resource && (!fieldNode || fieldNode.isActiveAndEnabled))
                return fieldNode;
            fieldNode = null;
            fieldResource = resource;
            nextFieldScan = time + .35f;
            float closest = float.MaxValue;
            foreach (var node in Object.FindObjectsByType<BaseMineable>())
            {
                if (node.currentHealth <= 0 || node.resourceType != resource) continue;
                if (Flat(node.transform.position - home).magnitude > BiomeRingCatalog.AccessibleRadius) continue;
                if (resource == ResourceType.Wood && Flat(node.transform.position - quest.ObjectivePosition).magnitude > ForestExpedition.ResinRadius)
                    continue;
                float distance = Flat(node.transform.position - player.transform.position).sqrMagnitude;
                if (distance < closest) { closest = distance; fieldNode = node; }
            }
            return fieldNode;
        }
        bool SeekResin(float t, Vector3 pos)
        {
            if (!resinRoute || !quest.CanCollectResin || t < nextResinTrip) return false;
            if (quest.TargetHealth > 1f && economy.TotalSiloStored < .8 * economy.MaxSiloCapacity) return false;
            if (FindFieldNode(t, ResourceType.Wood) || Flat(pos - quest.ObjectivePosition).magnitude > ForestExpedition.ResinRadius)
                return true;
            nextResinTrip = t + 15;
            returning = player.currentCapacity > 0;
            return false;
        }
        bool CopperDropped()
        {
            if (!lastCopperNode.HasValue) return false;
            foreach (var loot in Object.FindObjectsByType<Loot>())
                if (loot.resourceType == ResourceType.Copper && Flat(loot.transform.position - lastCopperNode.Value).sqrMagnitude < 64)
                    return true;
            return false;
        }
        static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0, v.z); }
        void Scan(Vector3 pos)
        {
            Loot previous = item;
            item = null; float lootDist = 9f * 9f;
            foreach (var loot in Object.FindObjectsByType<Loot>())
            {
                if (!loot.rigidbody || loot.rigidbody.isKinematic) continue;
                if (blockedLoot.TryGetValue(loot, out var blocked) && Time.time - start < blocked.until &&
                    Flat(loot.transform.position - blocked.position).sqrMagnitude < 2.25f) continue;
                float ds = Flat(loot.transform.position - pos).sqrMagnitude;
                if (ds < lootDist) { item = loot; lootDist = ds; }
            }
            if (item)
            {
                if (previous != item) lastCollection = Time.time - start;
                return;
            }
            tree = null;
            float closest = float.MaxValue;
            foreach (var n in Object.FindObjectsByType<BaseMineable>())
            {
                if (n.resourceType != ResourceType.Wood || n.currentHealth <= 0) continue;
                Vector3 p = n.transform.position;
                float score = Flat(pos - p).magnitude + .35f * Flat(p - home).magnitude;
                if (score < closest) { closest = score; tree = n; }
            }
        }
        void Log(string text)
        {
            string line = $"{Time.time - start,7:F1}s {text}\n";
            File.AppendAllText(lastFile, line); File.AppendAllText(logFile, line);
        }
    }
}
