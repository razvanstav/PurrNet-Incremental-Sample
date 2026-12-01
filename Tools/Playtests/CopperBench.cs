using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

// Open Tools > Playtests > Copper Quarry (Fresh Checkpoint), then run CopperBench.Start via the Pipeline.
public static class CopperBench
{
    const string Marker = "CopperBench_running";

    public static string Start()
    {
        var player = PlayerSuck.LocalInstance;
        var act = CopperExpedition.Instance;
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !player || !act || !SaveManager.Instance || slot.Length == 0 ||
            !Path.GetFullPath(slot).Equals(Path.GetFullPath(SaveManager.Instance.SaveFilePath), StringComparison.OrdinalIgnoreCase) ||
            !directory.Equals(Path.GetDirectoryName(Path.GetFullPath(slot)), StringComparison.OrdinalIgnoreCase) ||
            !ForestExpedition.Instance.CopperUnlocked || act.GoldUnlocked || FieldRelayManager.Instance.QuarryRelayBuilt)
            return "Open the isolated Copper Quarry (Fresh Checkpoint) first.";
        if (!InputSystem.settings) return "Restart the Editor to reinitialize its missing input settings.";
        if (GameObject.Find(Marker)) return "Already running.";
        var run = new Run(player, directory);
        player.StartCoroutine(run.Play());
        return "Started. Progress: Library/ForestPlaytest/copper-run.txt";
    }

    sealed class Run
    {
        enum Work { Objectives, Mining, Delivery, ForgeOnly, Shopping }

        readonly PlayerSuck player;
        readonly CopperExpedition act = CopperExpedition.Instance;
        readonly FieldRelayManager relays = FieldRelayManager.Instance;
        readonly EconomyManager economy = EconomyManager.Instance;
        readonly PlayerUpgrades upgrades = Object.FindAnyObjectByType<PlayerUpgrades>();
        readonly UpgradeShopView shop = Object.FindAnyObjectByType<UpgradeShopView>();
        readonly Vector3 home = ProceduralWorldRings.Instance.WorldCenter;
        readonly GameObject marker = new GameObject(Marker);
        readonly string file;
        Gamepad pad;
        Mouse mouse;
        Keyboard keys;
        float start, nextDash, nextKey, nextScan, nextLog, nextAvoid;
        Vector3 lastPos, side, goal, lastRelay, surveyAnchor;
        BaseMineable node;
        Loot drop;
        readonly HashSet<Loot> inaccessibleDrops = new();
        Loot chasedDrop;
        float chaseStart;
        ResourceType lookingFor;
        Vector3? lastGoldStrike;
        string task = "";
        bool firstCopper, built, powered, crossed, wasAway, fieldDelivered, fundedMonolith, attack, vacuum;
        int recalls, portals, attacks, moves, surveyStage, surveyQuota;
        Vector3? surveySite;
        double relayStart, initialWood;
        readonly double[] workSeconds = new double[5];
        Work work;
        float nextShop, nextShopKey, nextScout;
        int forgeTier, shopStep, startingLevel, normalBuys;
        UpgradeType shopChoice;
        Vector3 scoutTarget;
        double stockReadySeconds;
        Key key;

        public Run(PlayerSuck player, string directory)
        {
            this.player = player;
            file = Path.Combine(directory, "copper-run.txt");
        }

        public IEnumerator Play()
        {
            float oldStep = Time.captureDeltaTime;
            var settings = InputSystem.settings;
            var oldFocus = settings.editorInputBehaviorInPlayMode;
            var oldBackground = settings.backgroundBehavior;
            bool cleaned = false;
            void Cleanup()
            {
                if (cleaned) return;
                cleaned = true;
                EditorApplication.playModeStateChanged -= OnPlayModeChanged;
                AssemblyReloadEvents.beforeAssemblyReload -= Cleanup;
                EditorApplication.quitting -= Cleanup;
                Time.captureDeltaTime = oldStep;
                if (settings)
                {
                    settings.editorInputBehaviorInPlayMode = oldFocus;
                    settings.backgroundBehavior = oldBackground;
                }
                if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
                if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
                if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
                if (marker)
                {
                    marker.SetActive(false);
                    Object.Destroy(marker);
                }
            }
            void OnPlayModeChanged(PlayModeStateChange state)
            {
                if (state == PlayModeStateChange.ExitingPlayMode) Cleanup();
            }
            try
            {
                EditorApplication.playModeStateChanged += OnPlayModeChanged;
                AssemblyReloadEvents.beforeAssemblyReload += Cleanup;
                EditorApplication.quitting += Cleanup;
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                pad = InputSystem.AddDevice<Gamepad>();
                mouse = InputSystem.AddDevice<Mouse>();
                keys = InputSystem.AddDevice<Keyboard>();
                Time.captureDeltaTime = 1f / 15f;
                start = Time.time;
                initialWood = economy.TotalItemsShredded.ToDouble();
                File.WriteAllText(file, "");
                Log("START copper checkpoint; normal inputs; game frame 1/15 s");
                while (!cleaned && marker && player && act)
                {
                    if (Time.time - start > 4800) { Log("TIMEOUT " + Snapshot()); break; }
                    attack = vacuum = false;
                    work = Work.Objectives;
                    key = Key.None;
                    if (Tick()) break;
                    Drive();
                    workSeconds[(int)work] += Time.deltaTime;
                    if (surveyStage == 2 && !powered && Stock >= CopperExpedition.MonolithCoilCost * AlloyRefineryController.CopperPerCoil)
                        stockReadySeconds += Time.deltaTime;
                    if (Time.time > nextLog) { nextLog = Time.time + 20; Log(Snapshot()); }
                    yield return null;
                    if (!cleaned && key != Key.None && Time.time - start < 25)
                        Log($"input {key} current={Keyboard.current == keys} enabled={keys.enabled} pressed={keys[key].isPressed} edge={keys[key].wasPressedThisFrame} update={InputSystem.settings.updateMode}");
                }
            }
            finally
            {
                Cleanup();
                Log($"ACTIVITY miningAndVacuum={workSeconds[(int)Work.Mining]:F0}s delivery={workSeconds[(int)Work.Delivery]:F0}s forgeOnlyIdle={workSeconds[(int)Work.ForgeOnly]:F0}s travelAndObjectives={workSeconds[(int)Work.Objectives]:F0}s remoteShopping={workSeconds[(int)Work.Shopping]:F0}s rawStockCoveredWhileFinishingCoils={stockReadySeconds:F0}s");
            }
        }

        double Stock => economy.CopperOre + economy.CopperCoils * AlloyRefineryController.CopperPerCoil;
        float Distance(Vector3 to) => Vector3.ProjectOnPlane(to - player.transform.position, Vector3.up).magnitude;

        bool Tick()
        {
            goal = player.transform.position;
            double carried = player.GetCarriedUnits(ResourceType.Copper);
            bool nearBase = Distance(home) < 9;
            if (!nearBase && !wasAway) { wasAway = true; portals++; }
            if (nearBase && wasAway)
            {
                if (built) { Log("FAIL returned to base after building the quarry relay"); return true; }
                wasAway = false; recalls++; Log("RECALLED home with " + carried + " copper");
            }
            if (!firstCopper && carried > 0) { firstCopper = true; Log("MINED AND COLLECTED first copper"); }
            if (forgeTier != economy.CopperForgeTier)
            {
                forgeTier = economy.CopperForgeTier;
                Log($"PURCHASED forge tier {forgeTier} with J, {economy.CopperCoils} coils remaining");
            }
            if (relays.QuarryRelayBuilt && !built)
            {
                built = true;
                relayStart = Stock;
                lastRelay = relays.QuarryRelayPosition;
                Log("BUILT quarry relay at " + lastRelay);
                BeginSurvey();
            }
            if (built && (lastRelay - relays.QuarryRelayPosition).sqrMagnitude > 1)
            {
                lastRelay = relays.QuarryRelayPosition;
                moves++;
                Log($"RELOCATED quarry relay at {lastRelay}, radius={Vector3.Distance(lastRelay, home):F0}m, sitesComplete={surveyStage}, bagCopper={carried:F0}");
            }
            if (built && act.SurveyStage > surveyStage)
            {
                Log($"SURVEY DELIVERY site {surveyStage+1} complete, required {surveyQuota} actual copper");
                surveyStage = act.SurveyStage;
                surveySite = null;
                if (surveyStage < 2) BeginSurvey();
            }
            if (built && !fieldDelivered && Stock > relayStart + .01)
            {
                fieldDelivered = true;
                Log("REMOTE COPPER DELIVERY to forge");
            }
            if (act.Powered && !powered) { powered = true; Log("POWERED monolith, coils=" + economy.CopperCoils); }
            if (act.GoldUnlocked)
            {
                if (!crossed)
                {
                    task = "enter gold";
                    goal = act.MonolithPosition + Vector3.forward * 10;
                    crossed = Distance(home) > BiomeRingCatalog.GetByResource(ResourceType.Gold).InnerRadius + 1;
                    if (crossed) Log("GOLD FRONTIER crossed");
                    return false;
                }
                if (player.GetCarriedUnits(ResourceType.Gold) > 0 || GoldDropped())
                {
                    if (surveyStage != 2 || moves < 2 || !fieldDelivered || recalls != 1 || forgeTier != 2)
                    {
                        Log($"FAIL sites={surveyStage} relocations={moves} recalls={recalls} forgeTier={forgeTier}");
                        return true;
                    }
                    Log($"COMPLETE gold extracted at {lastGoldStrike}, elapsed={Time.time-start:F1}s carriedGold={player.GetCarriedUnits(ResourceType.Gold)} woodShredded={economy.TotalItemsShredded.ToDouble() - initialWood:F0} homeReturns={recalls} quarryPortals={portals} relocations={moves} sitesCompleted={surveyStage} forgeTier={forgeTier} shopBuys={normalBuys} dashes={attacks}");
                    return true;
                }
                Mine(ResourceType.Gold, act.MonolithPosition + Vector3.forward * 20);
                return false;
            }
            if (built && !powered && HandleShop()) return false;
            if (built && forgeTier < 2 && economy.CopperCoils >= economy.NextCopperForgeCost)
            {
                task = "buy forge upgrade at relay";
                work = Work.Shopping;
                goal = relays.QuarryRelayPosition;
                if (Distance(goal) < 5f) Press(Key.J);
                return false;
            }
            if (built && act.SurveyStage < 2)
            {
                WorkSurvey(carried);
                return false;
            }
            if (built && fieldDelivered && (powered || forgeTier == 2 && economy.CopperCoils >= CopperExpedition.MonolithCoilCost))
            {
                task = "dash monolith";
                goal = act.MonolithPosition;
                attack = Distance(goal) < 5f;
                return false;
            }

            int coilGoal = built ? CopperExpedition.MonolithCoilCost : FieldRelayManager.QuarryRelayCost;
            double rawGoal = coilGoal * AlloyRefineryController.CopperPerCoil;
            bool ready = Stock + .001 >= rawGoal && (!built || fieldDelivered);
            if (!built && economy.CopperCoils >= coilGoal && !nearBase)
            {
                task = "place quarry relay";
                goal = act.QuarryEntryPosition;
                if (Distance(goal) < 3) Press(Key.G);
                return false;
            }
            if (built && ready && forgeTier == 2)
            {
                if (!fundedMonolith)
                {
                    Log($"FUNDED monolith with {Stock:0} Cu equivalent, awaiting {coilGoal - economy.CopperCoils} coils");
                    fundedMonolith = true;
                }
                task = "wait for final coils at monolith";
                if (Distance(act.MonolithPosition) > 4f) goal = act.MonolithPosition;
                else work = Work.ForgeOnly;
                return false;
            }
            bool deliver = player.currentCapacity >= player.maxCapacity || carried > 0 &&
                (Stock < rawGoal && Stock + carried >= rawGoal || built && !fieldDelivered && carried >= AlloyRefineryController.CopperPerCoil);
            if (deliver)
            {
                task = "deliver copper";
                work = Work.Delivery;
                goal = built ? relays.QuarryRelayPosition : home;
                if (built) TryMoveRelayToDeposit();
                if (!built && !nearBase) Press(Key.H);
                return false;
            }
            if (!built && ready && nearBase && economy.CopperCoils < coilGoal)
            {
                task = "smelt first relay coils";
                work = Work.ForgeOnly;
                return false;
            }
            if (nearBase)
            {
                task = "take quarry portal";
                Press(Key.Digit2);
                return false;
            }
            Mine(ResourceType.Copper, built ? relays.QuarryRelayPosition : act.QuarryEntryPosition);
            return false;
        }

        bool HandleShop()
        {
            if (!shop || !upgrades) return false;
            if (shopStep == 0)
            {
                if (Time.time < nextShop) return false;
                nextShop = Time.time + 25f;
                double bestCost = double.PositiveInfinity;
                foreach (var choice in new[] { UpgradeType.Damage, UpgradeType.WoodPerTree })
                {
                    var definition = upgrades.GetDefinition(choice);
                    if (!definition || upgrades.IsMaxed(definition) || upgrades.GetExpeditionLock(choice) != null) continue;
                    double cost = definition.GetCostBig(upgrades.GetLevel(choice)).ToDouble();
                    if (cost < bestCost && cost <= economy.Credits.ToDouble()) { shopChoice = choice; bestCost = cost; }
                }
                if (double.IsInfinity(bestCost)) return false;
                startingLevel = upgrades.GetLevel(shopChoice);
                shopStep = 1;
            }
            task = "shop for " + shopChoice;
            work = Work.Shopping;
            if (Time.time < nextShopKey) return true;
            nextShopKey = Time.time + .4f;
            switch (shopStep)
            {
                case 1:
                    if (!shop.IsOpen) key = Key.B;
                    else { key = Key.Digit1; shopStep = 2; }
                    break;
                case 2:
                    key = shopChoice == UpgradeType.Damage ? Key.Digit1 : Key.Digit5;
                    shopStep = 3;
                    break;
                case 3:
                    int bought = upgrades.GetLevel(shopChoice) - startingLevel;
                    if (bought > 0)
                    {
                        normalBuys += bought;
                        Log($"PURCHASED {shopChoice} level {upgrades.GetLevel(shopChoice)} through remote shop, {economy.Credits.Format()} credits left");
                    }
                    if (shop.IsOpen) key = Key.B;
                    shopStep = 4;
                    break;
                case 4:
                    if (shop.IsOpen) key = Key.B;
                    else shopStep = 0;
                    break;
            }
            return true;
        }

        void BeginSurvey()
        {
            surveyAnchor = act.SurveyDestination;
            surveyQuota = act.SurveyQuota;
            Log($"SURVEY site {surveyStage+1} requested {surveyQuota} copper near radius {Vector3.Distance(surveyAnchor, home):F0}m");
        }

        void WorkSurvey(double carried)
        {
            if (!act.IsSurveyZone(relays.QuarryRelayPosition))
            {
                task = $"relocate to survey site {surveyStage+1}";
                if (!surveySite.HasValue && Distance(surveyAnchor) < 35f)
                {
                    // Pick a real deposit beside the requested depth when it streams in.
                    float nearest = 23f;
                    surveySite = surveyAnchor;
                    foreach (var ore in Object.FindObjectsByType<BaseMineable>())
                    {
                        if (ore.resourceType != ResourceType.Copper || ore.currentHealth <= 0) continue;
                        Vector3 point = Vector3.MoveTowards(ore.transform.position, surveyAnchor, 2f);
                        float distance = Vector3.Distance(point, surveyAnchor);
                        if (distance < nearest && act.IsSurveyZone(point))
                        {
                            nearest = distance;
                            surveySite = point;
                        }
                    }
                }
                goal = surveySite ?? surveyAnchor;
                if (act.IsSurveyZone(player.transform.position) && Distance(goal) < 3.5f) Press(Key.G);
                return;
            }
            Vector3 relay = relays.QuarryRelayPosition;
            if (player.currentCapacity >= player.maxCapacity || carried > 0 &&
                (carried + act.SurveyDelivered >= surveyQuota || Distance(relay) < 4f))
            {
                task = $"unload copper at survey site {surveyStage+1}";
                work = Work.Delivery;
                goal = relay;
                TryMoveRelayToDeposit();
                return;
            }
            Mine(ResourceType.Copper, relay);
        }

        void Mine(ResourceType kind, Vector3 anchor)
        {
            work = Work.Mining;
            bool localCopper = built && kind == ResourceType.Copper;
            if (Time.time >= nextScan || lookingFor != kind)
            {
                lookingFor = kind;
                nextScan = Time.time + .32f;
                node = null; drop = null;
                float bestNode = float.PositiveInfinity, bestDrop = 12f;
                foreach (var loot in Object.FindObjectsByType<Loot>())
                {
                    if (loot.resourceType != kind || !loot.rigidbody || loot.rigidbody.isKinematic || inaccessibleDrops.Contains(loot)) continue;
                    if (localCopper && !act.IsConnectedGallery(loot.transform.position)) continue;
                    float distance = Distance(loot.transform.position);
                    if (distance < bestDrop) { bestDrop = distance; drop = loot; }
                }
                foreach (var ore in Object.FindObjectsByType<BaseMineable>())
                {
                    if (ore.resourceType != kind || ore.currentHealth <= 0) continue;
                    if (localCopper && !act.IsConnectedGallery(ore.transform.position)) continue;
                    float score = Distance(ore.transform.position) + .25f * Vector3.Distance(anchor, ore.transform.position);
                    if (score < bestNode) { bestNode = score; node = ore; }
                }
            }
            if (drop != chasedDrop) { chasedDrop = drop; chaseStart = Time.time; }
            if (drop && Distance(drop.transform.position) < 7f && Time.time - chaseStart > 4f)
            {
                inaccessibleDrops.Add(drop);
                drop = null;
                nextScan = 0;
            }
            if (drop && drop.rigidbody && !drop.rigidbody.isKinematic)
            {
                task = "aspirate " + kind; goal = drop.transform.position;
                vacuum = Distance(goal) < 5f;
            }
            else
            {
                task = "extract " + kind; goal = node ? node.transform.position : anchor;
                attack = node && Distance(goal) < 4f;
                if (localCopper)
                {
                    if (node) TryMoveRelayToDeposit();
                    else
                    {
                        task = "scout unmined copper";
                        if (Time.time >= nextScout || Distance(scoutTarget) < 3f)
                        {
                            Vector3 radial = Vector3.ProjectOnPlane(player.transform.position - home, Vector3.up).normalized;
                            float radius = Vector3.Distance(home, act.SurveyDestination);
                            scoutTarget = home + Quaternion.AngleAxis(12f, Vector3.up) * radial * radius;
                            nextScout = Time.time + 10f;
                        }
                        goal = scoutTarget;
                    }
                }
            }
        }

        void TryMoveRelayToDeposit()
        {
            if (Distance(relays.QuarryRelayPosition) < 26f || !act.IsConnectedGallery(player.transform.position) ||
                !node || Distance(node.transform.position) > 10f) return;
            goal = player.transform.position;
            Press(Key.G);
        }

        void Press(Key requested)
        {
            if (Time.time < nextKey) return;
            nextKey = Time.time + 1.8f;
            key = requested;
        }

        bool GoldDropped()
        {
            if (!lastGoldStrike.HasValue) return false;
            foreach (var loot in Object.FindObjectsByType<Loot>())
                if (loot.resourceType == ResourceType.Gold && Vector3.Distance(loot.transform.position, lastGoldStrike.Value) < 8f)
                    return true;
            return false;
        }

        void Drive()
        {
            Vector3 position = player.transform.position;
            Vector3 dir = Vector3.ProjectOnPlane(goal - position, Vector3.up);
            if (dir.sqrMagnitude > 2f && Physics.SphereCast(position + Vector3.up * .78f, .3f,
                dir.normalized, out _, 2.1f, 1 << ProceduralNodeFactory.ResolveResourceLayer(), QueryTriggerInteraction.Ignore))
            {
                attack = true;
                vacuum = false;
            }
            if (Time.time >= nextAvoid)
            {
                bool stuck = dir.sqrMagnitude > 16 && Vector3.Distance(position, lastPos) < 1;
                side = stuck ? Vector3.Cross(Vector3.up, dir.normalized) * .8f : Vector3.zero;
                lastPos = position;
                nextAvoid = Time.time + 1.25f;
            }
            bool dash = !vacuum && Time.time >= nextDash && (attack || side != Vector3.zero && dir.sqrMagnitude > 16) &&
                (dir.sqrMagnitude < 1.44f || Vector3.Dot(player.transform.forward, dir.normalized) > .5f || side != Vector3.zero);
            if (dash)
            {
                nextDash = Time.time + .55f;
                attacks++;
                if (attack && crossed && node && node.resourceType == ResourceType.Gold) lastGoldStrike = node.transform.position;
            }
            Vector3 step = dir.sqrMagnitude < .04f ? Vector3.zero : (dir.normalized + side).normalized;
            var movement = new GamepadState { leftStick = new Vector2(step.x, step.z) };
            if (dash) movement = movement.WithButton(GamepadButton.West);
            InputSystem.QueueStateEvent(pad, movement);
            var buttons = new KeyboardState();
            if (key != Key.None) buttons.Set(key, true);
            InputSystem.QueueStateEvent(keys, buttons);
            var pointer = new MouseState();
            if (vacuum) pointer = pointer.WithButton(MouseButton.Right);
            InputSystem.QueueStateEvent(mouse, pointer);
        }

        string Snapshot() => $"{task} pos={player.transform.position} goal={goal} bag={player.currentCapacity}/{player.maxCapacity} carriedCu={player.GetCarriedUnits(ResourceType.Copper):F1} ore={economy.CopperOre:F1} coils={economy.CopperCoils} forgeTier={forgeTier} relay={built} survey={act.SurveyStage} delivered={act.SurveyDelivered:F1}/{act.SurveyQuota} hp={act.RemainingHealth:F0}";
        void Log(string message) => File.AppendAllText(file, $"{Time.time-start,7:F1}s {message}\n");
    }
}
