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

// Run Start from Gold Frontier (Fresh Checkpoint), or StartCrystal from Crystal Caverns (Fresh Checkpoint).
public static class GoldBench
{
    const string Marker = "GoldBench_running";

    public static string Start() => StartChapter(false);
    public static string StartCrystal() => StartChapter(true);

    static string TestDirectory => Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));

    static bool UsesIsolatedSlot()
    {
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        return SaveManager.Instance && !string.IsNullOrEmpty(slot) &&
            string.Equals(Path.GetFullPath(slot), Path.GetFullPath(SaveManager.Instance.SaveFilePath), StringComparison.OrdinalIgnoreCase) &&
            string.Equals(TestDirectory, Path.GetDirectoryName(Path.GetFullPath(slot)), StringComparison.OrdinalIgnoreCase);
    }

    public static string CheckMeteoriteTravel()
    {
        var player = PlayerSuck.LocalInstance;
        var cavern = CrystalExpedition.Instance;
        if (!Application.isPlaying || !player || !cavern || !cavern.MeteoriteUnlocked || !UsesIsolatedSlot() ||
            Vector3.Distance(player.transform.position, ProceduralWorldRings.Instance.WorldCenter) < BiomeRingCatalog.GetByResource(ResourceType.Meteorite).InnerRadius)
            return "Finish the isolated crystal playtest in the meteorite belt first.";
        if (!InputSystem.settings) return "Restart the Editor to restore its input settings.";
        if (GameObject.Find(Marker)) return "Wait for the current benchmark to finish.";
        var run = new Run(player, TestDirectory, true, true);
        player.StartCoroutine(run.Play());
        return "Started travel check. Progress: Library/ForestPlaytest/crystal-travel.txt";
    }

    static string StartChapter(bool crystalChapter)
    {
        var player = PlayerSuck.LocalInstance;
        var economy = EconomyManager.Instance;
        if (!Application.isPlaying || !player || !economy || !UsesIsolatedSlot() ||
            !GoldExpedition.Instance || !CopperExpedition.Instance || !CopperExpedition.Instance.GoldUnlocked ||
            !ForestExpedition.Instance || PlayerUpgrades.DroneCount != 2 || !ForestExpedition.Instance.LoggingCampBuilt ||
            (crystalChapter
                ? !GoldExpedition.Instance.CrystalUnlocked || !economy.CopperExtractorBuilt || !CrystalExpedition.Instance ||
                    CrystalExpedition.Instance.InstalledTowers != 0 || CrystalExpedition.Instance.MeteoriteUnlocked ||
                    economy.GoldDrillBuilt || economy.CrystalOre != 0 || economy.PhotonicCapacitors != 0
                : GoldExpedition.Instance.CrystalUnlocked || economy.CopperExtractorBuilt || economy.GoldIngots != 0 || economy.GoldOre != 0))
            return crystalChapter ? "Open Tools > Playtests > Crystal Caverns (Fresh Checkpoint)." :
                "Open Tools > Playtests > Gold Frontier (Fresh Checkpoint).";
        if (!InputSystem.settings) return "Restart the Editor to restore its input settings.";
        if (GameObject.Find(Marker)) return "Already running.";
        var run = new Run(player, TestDirectory, crystalChapter);
        player.StartCoroutine(run.Play());
        return "Started. Progress: Library/ForestPlaytest/" + Path.GetFileName(run.ReportPath);
    }

    sealed class Run
    {
        readonly PlayerSuck player;
        readonly GoldExpedition act = GoldExpedition.Instance;
        readonly CrystalExpedition cavern = CrystalExpedition.Instance;
        readonly EconomyManager economy = EconomyManager.Instance;
        readonly FieldRelayManager relays = FieldRelayManager.Instance;
        readonly Vector3 home = ProceduralWorldRings.Instance.WorldCenter;
        readonly GameObject marker = new GameObject(Marker);
        readonly HashSet<Loot> blocked = new();
        readonly string file;
        readonly bool crystalChapter;
        readonly bool travelCheck;
        public string ReportPath => file;
        float start, nextReport, nextScan, nextDash, nextKey, nextAvoid, chaseStart, nextScout, waiting;
        float furthest;
        int conductors, baseReturns, relayMoves;
        bool enteredGold, foundGold, firstIngot, built, crystalOpen, wasAtHome, mining, vacuum;
        bool idle, woodConfirmed, automationConfirmed, watchingRemote, cleanupDone;
        long startCoils, remoteCoils;
        double startWood, remoteWood;
        string action;
        Vector3 goal, previousPosition, detour, scout, lastRelay;
        BaseMineable node;
        Loot drop, chased;
        Vector3? lastFrontierStrike;
        ResourceType lookingFor;
        Gamepad pad;
        Keyboard keys;
        Mouse mouse;
        Key key;

        public Run(PlayerSuck player, string directory, bool crystalChapter, bool travelCheck = false)
        {
            this.player = player;
            this.crystalChapter = crystalChapter;
            this.travelCheck = travelCheck;
            file = Path.Combine(directory, travelCheck ? "crystal-travel.txt" : crystalChapter ? "crystal-run.txt" : "gold-run.txt");
        }

        public IEnumerator Play()
        {
            var settings = InputSystem.settings;
            var focus = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
            float previousStep = Time.captureDeltaTime;
            void Cleanup()
            {
                if (cleanupDone) return;
                cleanupDone = true;
                EditorApplication.playModeStateChanged -= OnPlayModeChanged;
                EditorApplication.quitting -= Cleanup;
                AssemblyReloadEvents.beforeAssemblyReload -= Cleanup;
                Time.captureDeltaTime = previousStep;
                if (settings)
                {
                    settings.editorInputBehaviorInPlayMode = focus;
                    settings.backgroundBehavior = background;
                }
                if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
                if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
                if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
                if (marker) { marker.SetActive(false); Object.Destroy(marker); }
            }
            void OnPlayModeChanged(PlayModeStateChange state)
            {
                if (state == PlayModeStateChange.ExitingPlayMode) Cleanup();
            }
            try
            {
                EditorApplication.playModeStateChanged += OnPlayModeChanged;
                EditorApplication.quitting += Cleanup;
                AssemblyReloadEvents.beforeAssemblyReload += Cleanup;
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                pad = InputSystem.AddDevice<Gamepad>();
                keys = InputSystem.AddDevice<Keyboard>();
                mouse = InputSystem.AddDevice<Mouse>();
                Time.captureDeltaTime = 1f / 15f;
                start = Time.time;
                startWood = economy.TotalItemsShredded.ToDouble();
                wasAtHome = Distance(home) < 9;
                File.WriteAllText(file, "");
                if (travelCheck)
                {
                    travelStartedAt = Time.unscaledTime;
                    Log("START meteorite travel check after the timing run");
                    while (!cleanupDone && player && marker && !CheckTravel()) yield return null;
                    yield break;
                }
                Log(crystalChapter
                    ? "START after Gold Obelisk; two forestry drones, copper excavator, both presses and zero crystal stock; normal input"
                    : "START after Copper Monolith, two forestry drones at active logging camp, zero gold and copper stock; normal input");
                while (!cleanupDone && player && marker)
                {
                    if (Time.time - start > 5400) { Log("TIMEOUT " + Snapshot()); break; }
                    key = Key.None;
                    mining = vacuum = idle = false;
                    goal = player.transform.position;
                    if (crystalChapter ? ObserveCrystal() : Observe()) break;
                    if (crystalChapter) ChooseCrystalAction();
                    else ChooseAction();
                    Drive();
                    if (idle) waiting += Time.deltaTime;
                    if (Time.time >= nextReport) { nextReport = Time.time + 30; Log(Snapshot()); }
                    yield return null;
                }
            }
            finally { Cleanup(); }
        }

        float Distance(Vector3 to) => Vector3.ProjectOnPlane(to - player.transform.position, Vector3.up).magnitude;
        float Radius(Vector3 point) => Vector3.ProjectOnPlane(point - home, Vector3.up).magnitude;
        float RingStart(ResourceType kind) => BiomeRingCatalog.GetByResource(kind).InnerRadius;

        float travelStartedAt;
        bool CheckTravel()
        {
            if (Time.unscaledTime - travelStartedAt > 20) { Log($"FAIL timeout at {player.transform.position}"); return true; }
            if (!wasAtHome && Distance(home) < 9)
            {
                wasAtHome = true;
                Log("RECALLED to base with H");
            }
            if (wasAtHome && Distance(cavern.MeteoriteEntryPosition) < 1)
            {
                Log($"PASS [5] teleported to the meteorite entrance at {Distance(home):F1}m");
                return true;
            }
            key = Key.None;
            goal = player.transform.position;
            Press(wasAtHome ? Key.Digit5 : Key.H);
            Drive();
            return false;
        }

        bool Observe()
        {
            float radius = Distance(home);
            furthest = Mathf.Max(furthest, radius);
            if (radius >= RingStart(ResourceType.Gold) && !enteredGold) { enteredGold = true; Log("ENTERED gold"); }
            bool nearBase = radius <= 9f;
            if (enteredGold && !wasAtHome && nearBase) { baseReturns++; Log("FAIL returned to base"); return true; }
            wasAtHome = nearBase;
            if (!foundGold && (economy.GoldOre > 0 || economy.GoldIngots > 0 || player.GetCarriedUnits(ResourceType.Gold) > 0))
            {
                foundGold = true;
                Log("FIRST GOLD mined and collected");
            }
            if (!firstIngot && economy.GoldIngots > 0) { firstIngot = true; Log("CAST first ingot"); }
            if (!built && economy.CopperExtractorBuilt)
            {
                built = true;
                lastRelay = relays.GoldRelayPosition;
                startCoils = economy.CopperExtractorLifetimeCoils;
                startWood = economy.TotalItemsShredded.ToDouble();
                Log("BUILT copper extractor and gold delivery relay with G");
            }
            if (built && (lastRelay - relays.GoldRelayPosition).sqrMagnitude > 1)
            {
                lastRelay = relays.GoldRelayPosition;
                relayMoves++;
            }
            if (built && radius > 400)
            {
                if (!watchingRemote)
                {
                    watchingRemote = true;
                    remoteWood = economy.TotalItemsShredded.ToDouble();
                    remoteCoils = economy.CopperExtractorLifetimeCoils;
                }
                if (!woodConfirmed && DroneFleetManager.HasForestryDrone && economy.TotalItemsShredded.ToDouble() > remoteWood)
                {
                    woodConfirmed = true;
                    Log($"FORESTRY drone supplied shredder while mining gold at {radius:F0}m");
                }
                if (!automationConfirmed && economy.CopperExtractorLifetimeCoils > remoteCoils)
                {
                    automationConfirmed = true;
                    Log($"QUARRY produced copper coil while mining gold at {radius:F0}m");
                }
            }
            else watchingRemote = false;
            if (act.InstalledConductors != conductors)
            {
                conductors = act.InstalledConductors;
                Log($"INSTALLED conductor {conductors} by dashing, ingots={economy.GoldIngots} coils={economy.CopperCoils}");
            }
            if (act.CrystalUnlocked && !crystalOpen) { crystalOpen = true; Log("OBELISK broken, crystal unlocked"); }
            if (!crystalOpen || !FoundFrontierDrop(ResourceType.Crystal)) return false;
            bool pass = foundGold && firstIngot && built && woodConfirmed && automationConfirmed && conductors == 2 && baseReturns == 0;
            Log($"{(pass ? "COMPLETE" : "FAIL")} actual crystal drop; woodDuringGold={economy.TotalItemsShredded.ToDouble() - startWood:F0} " +
                $"autoCoils={economy.CopperExtractorLifetimeCoils - startCoils} relayMoves={relayMoves} homeReturns={baseReturns} waiting={waiting:F0}s furthest={furthest:F0}m");
            return true;
        }

        bool FoundFrontierDrop(ResourceType resource)
        {
            if (Distance(home) <= RingStart(resource) + 1f || !lastFrontierStrike.HasValue) return false;
            if (player.GetCarriedUnits(resource) > 0) return true;
            foreach (var loot in Object.FindObjectsByType<Loot>())
                if (loot.resourceType == resource && Vector3.Distance(loot.transform.position, lastFrontierStrike.Value) < 10)
                    return true;
            return false;
        }

        bool enteredCavern, foundCrystal, firstCapacitor, goldDrill, reachedMeteorite, goldConfirmed, towerConfirmed;
        int towers, segments = -1;
        long startGold, remoteGold;
        double previousCrystalInBag, previousCrystalStock;

        bool ObserveCrystal()
        {
            float radius = Distance(home);
            furthest = Mathf.Max(furthest, radius);
            if (!enteredCavern && radius >= RingStart(ResourceType.Crystal))
            {
                enteredCavern = true;
                Log("ENTERED crystal cavern");
            }
            if (enteredCavern && radius < RingStart(ResourceType.Crystal) - 3)
            {
                Log($"FAIL left crystal to revisit an earlier zone at {radius:F0}m");
                return true;
            }
            double inBag = player.GetCarriedUnits(ResourceType.Crystal);
            double stock = economy.CrystalOre + (double)EconomyManager.CrystalPerCapacitor * economy.PhotonicCapacitors;
            if (!towerConfirmed && towers > 0 && inBag == 0 && previousCrystalInBag == 0 && stock > previousCrystalStock &&
                Distance(relays.CrystalRelayPosition) > 8f)
            {
                towerConfirmed = true;
                Log($"LASER tower supplied crystal while player was away from the relay at {radius:F0}m");
            }
            previousCrystalInBag = inBag;
            previousCrystalStock = stock;
            if (!foundCrystal && (inBag > 0 || economy.CrystalOre > 0))
            {
                foundCrystal = true;
                Log("FIRST CRYSTAL mined and collected");
            }
            if (!firstCapacitor && economy.PhotonicCapacitors > 0)
            {
                firstCapacitor = true;
                Log("PRESSED first photonic capacitor");
            }
            if (!goldDrill && economy.GoldDrillBuilt)
            {
                goldDrill = true;
                lastRelay = relays.CrystalRelayPosition;
                startGold = economy.GoldDrillLifetimeIngots;
                startWood = economy.TotalItemsShredded.ToDouble();
                startCoils = economy.CopperExtractorLifetimeCoils;
                Log("BUILT gold drill and portable crystal relay with G");
            }
            if (goldDrill && Vector3.Distance(lastRelay, relays.CrystalRelayPosition) > 1)
            {
                lastRelay = relays.CrystalRelayPosition;
                relayMoves++;
            }
            if (goldDrill && radius > RingStart(ResourceType.Crystal) + 40)
            {
                if (!watchingRemote)
                {
                    watchingRemote = true;
                    remoteGold = economy.GoldDrillLifetimeIngots;
                    remoteWood = economy.TotalItemsShredded.ToDouble();
                    remoteCoils = economy.CopperExtractorLifetimeCoils;
                }
                goldConfirmed |= economy.GoldDrillLifetimeIngots > remoteGold;
                woodConfirmed |= DroneFleetManager.HasForestryDrone && economy.TotalItemsShredded.ToDouble() > remoteWood;
                automationConfirmed |= economy.CopperExtractorLifetimeCoils > remoteCoils;
            }
            else watchingRemote = false;
            if (cavern.InstalledTowers != towers)
            {
                towers = cavern.InstalledTowers;
                Log($"INSTALLED laser tower {towers} by dashing; reserve {economy.PhotonicCapacitors} capacitors and {economy.GoldIngots} ingots");
            }
            if (towers == CrystalExpedition.TowerCount && segments != cavern.RemainingSegments)
            {
                segments = cavern.RemainingSegments;
                Log($"HYDRA segments={segments} nextHead={cavern.ActiveHead}");
            }
            if (!reachedMeteorite && cavern.MeteoriteUnlocked)
            {
                reachedMeteorite = true;
                Log("DEFEATED hydra, meteorite unlocked");
            }
            if (!reachedMeteorite || !FoundFrontierDrop(ResourceType.Meteorite)) return false;
            bool pass = enteredCavern && foundCrystal && firstCapacitor && goldDrill && woodConfirmed && automationConfirmed &&
                goldConfirmed && towerConfirmed && towers == CrystalExpedition.TowerCount && segments == 0;
            Log($"{(pass ? "COMPLETE" : "FAIL")} actual meteorite drop; " +
                $"autoIngots={economy.GoldDrillLifetimeIngots - startGold} autoCoils={economy.CopperExtractorLifetimeCoils - startCoils} " +
                $"woodProcessed={economy.TotalItemsShredded.ToDouble() - startWood:F0} relayMoves={relayMoves} " +
                $"homeReturns=0 waiting={waiting:F0}s furthest={furthest:F0}m");
            return true;
        }

        void ChooseCrystalAction()
        {
            if (!enteredCavern && Distance(home) < 9)
            {
                action = "take crystal portal"; Press(Key.Digit4); return;
            }
            if (reachedMeteorite)
            {
                var beyond = cavern.HydraPosition + Vector3.forward * 23;
                if (Distance(home) < RingStart(ResourceType.Meteorite) + 2)
                { action = "cross into meteorite"; goal = beyond; }
                else Mine(ResourceType.Meteorite, beyond);
                return;
            }
            if (towers == CrystalExpedition.TowerCount)
            {
                action = "dash active hydra head"; goal = cavern.HeadPosition(cavern.ActiveHead); mining = Distance(goal) < 5f;
                return;
            }
            if (!goldDrill && economy.PhotonicCapacitors >= 1)
            {
                action = "commission gold drill"; goal = cavern.CrystalEntryPosition;
                if (Distance(goal) < 4f) Press(Key.G);
                return;
            }
            var relay = goldDrill ? relays.CrystalRelayPosition : cavern.CrystalEntryPosition;
            var site = goldDrill ? cavern.TowerPosition(towers) : cavern.CrystalEntryPosition;
            if (goldDrill && economy.PhotonicCapacitors >= cavern.NextCapacitorCost && economy.GoldIngots >= cavern.NextIngotCost)
            {
                action = "dash tower site"; goal = site; mining = Distance(site) < 5f; return;
            }
            if (goldDrill && Distance(home) < Radius(site) - 30f)
            {
                action = "advance toward laser site"; goal = site; return;
            }
            if (goldDrill && Distance(relay) > 22f)
            {
                action = "move crystal relay"; Press(Key.G); return;
            }
            double carried = player.GetCarriedUnits(ResourceType.Crystal);
            int cost = goldDrill ? cavern.NextCapacitorCost : 1;
            double stillNeeded = (cost - economy.PhotonicCapacitors) * (double)EconomyManager.CrystalPerCapacitor - economy.CrystalOre;
            if (player.currentCapacity >= player.maxCapacity || carried > 0 && carried >= stillNeeded)
            {
                action = "deliver crystal"; goal = relay; return;
            }
            if (stillNeeded <= 0 && (!goldDrill || towers == CrystalExpedition.TowerCount - 1))
            {
                action = "await construction materials"; goal = site; idle = Distance(site) < 4f; return;
            }
            Mine(ResourceType.Crystal, site);
        }

        void ChooseAction()
        {
            if (!enteredGold && Distance(home) < 9)
            {
                action = "take gold portal";
                Press(Key.Digit3);
                return;
            }
            if (crystalOpen)
            {
                Vector3 beyond = act.ObeliskPosition + Vector3.forward * 20;
                if (Distance(home) < RingStart(ResourceType.Crystal) + 2)
                { action = "cross into crystal"; goal = beyond; }
                else Mine(ResourceType.Crystal, beyond);
                return;
            }
            if (conductors >= 2)
            {
                action = "dash obelisk"; goal = act.ObeliskPosition; mining = Distance(goal) < 5f;
                return;
            }
            if (!built && economy.GoldIngots >= 1)
            {
                action = "commission copper extractor"; goal = act.GoldEntryPosition;
                if (Distance(goal) < 4f) Press(Key.G);
                return;
            }
            if (built && economy.GoldIngots >= act.NextIngotCost && economy.CopperCoils >= act.NextCoilCost)
            {
                action = "dash conductor site"; goal = act.CurrentSitePosition; mining = Distance(goal) < 5f;
                return;
            }

            var remote = built ? relays.GoldRelayPosition : act.GoldEntryPosition;
            double inBag = player.GetCarriedUnits(ResourceType.Gold);
            if (!built && (inBag + economy.GoldOre >= EconomyManager.GoldPerIngot || player.currentCapacity >= player.maxCapacity))
            {
                action = "deliver first gold to entry"; goal = remote;
                idle = Distance(goal) < 2 && inBag <= 0;
                return;
            }
            Vector3 site = built ? act.CurrentSitePosition : act.GoldEntryPosition;
            if (built && Distance(home) < Radius(site) - 35f)
            {
                action = "advance toward conductor"; goal = site;
                return;
            }
            if (built && Radius(player.transform.position) >= RingStart(ResourceType.Gold) + 4f &&
                Distance(remote) > 22f)
            {
                action = "move gold delivery relay"; Press(Key.G); return;
            }
            if (built && (player.currentCapacity >= player.maxCapacity ||
                inBag > 0 && economy.GoldIngots < act.NextIngotCost &&
                economy.GoldOre + inBag >= (act.NextIngotCost - economy.GoldIngots) * (double)EconomyManager.GoldPerIngot))
            {
                action = "unload at gold relay"; goal = remote; return;
            }
            if (built && conductors == 1 &&
                economy.GoldOre + economy.GoldIngots * (double)EconomyManager.GoldPerIngot >=
                act.NextIngotCost * (double)EconomyManager.GoldPerIngot)
            {
                action = "await final construction materials at site"; goal = site; idle = Distance(site) < 4f; return;
            }
            Mine(ResourceType.Gold, site);
        }

        void Mine(ResourceType kind, Vector3 anchor)
        {
            float lowerRadius = RingStart(kind) + 1f;
            if (Time.time >= nextScan || lookingFor != kind)
            {
                lookingFor = kind; nextScan = Time.time + .4f;
                node = null; drop = null;
                float bestOre = float.PositiveInfinity, bestDrop = 12f;
                foreach (var loot in Object.FindObjectsByType<Loot>())
                {
                    if (loot.resourceType != kind || !loot.rigidbody || loot.rigidbody.isKinematic ||
                        blocked.Contains(loot) || Radius(loot.transform.position) < lowerRadius) continue;
                    float distance = Distance(loot.transform.position);
                    if (distance < bestDrop) { bestDrop = distance; drop = loot; }
                }
                foreach (var ore in Object.FindObjectsByType<BaseMineable>())
                {
                    if (ore.resourceType != kind || ore.currentHealth <= 0 || Radius(ore.transform.position) < lowerRadius) continue;
                    float score = Distance(ore.transform.position) + .35f * Vector3.Distance(anchor, ore.transform.position);
                    if (score < bestOre) { bestOre = score; node = ore; }
                }
            }
            if (drop != chased) { chased = drop; chaseStart = Time.time; }
            if (drop && Distance(drop.transform.position) < 7 && Time.time - chaseStart > 4f)
            { blocked.Add(drop); drop = null; nextScan = 0; }
            if (drop && drop.rigidbody && !drop.rigidbody.isKinematic)
            { action = "aspirate " + kind; goal = drop.transform.position; vacuum = Distance(goal) < 5f; return; }
            if (node)
            { action = "mine " + kind; goal = node.transform.position; mining = Distance(goal) < 4f; return; }
            action = "scout " + kind;
            if (Time.time >= nextScout || Distance(scout) < 3)
            {
                nextScout = Time.time + 5;
                Vector3 radial = Vector3.ProjectOnPlane(player.transform.position - home, Vector3.up).normalized;
                scout = home + Quaternion.AngleAxis(7f, Vector3.up) * radial * Radius(anchor);
            }
            goal = scout;
        }

        void Press(Key value)
        {
            if (Time.time < nextKey) return;
            nextKey = Time.time + 1.1f; key = value;
        }

        void Drive()
        {
            Vector3 pos = player.transform.position;
            Vector3 direction = Vector3.ProjectOnPlane(goal - pos, Vector3.up);
            if (direction.sqrMagnitude > 2f && Physics.SphereCast(pos + Vector3.up * .78f, .3f,
                direction.normalized, out _, 2.1f, 1 << ProceduralNodeFactory.ResolveResourceLayer(), QueryTriggerInteraction.Ignore))
            { mining = true; vacuum = false; }
            if (Time.time >= nextAvoid)
            {
                bool stuck = direction.sqrMagnitude > 16 && Vector3.Distance(pos, previousPosition) < 1;
                detour = stuck ? Vector3.Cross(Vector3.up, direction.normalized) * .8f : Vector3.zero;
                previousPosition = pos; nextAvoid = Time.time + 1.25f;
            }
            bool dash = !vacuum && Time.time >= nextDash && (mining || detour != Vector3.zero && direction.sqrMagnitude > 16) &&
                (direction.sqrMagnitude < 1.44f || Vector3.Dot(player.transform.forward, direction.normalized) > .5f || detour != Vector3.zero);
            Vector3 step = direction.sqrMagnitude < .04f ? Vector3.zero : (direction.normalized + detour).normalized;
            var movement = new GamepadState { leftStick = new Vector2(step.x, step.z) };
            if (dash)
            {
                nextDash = Time.time + .55f; movement = movement.WithButton(GamepadButton.West);
                if ((crystalChapter ? reachedMeteorite : crystalOpen) && node &&
                    node.resourceType == (crystalChapter ? ResourceType.Meteorite : ResourceType.Crystal) && Distance(node.transform.position) < 5f)
                    lastFrontierStrike = node.transform.position;
            }
            InputSystem.QueueStateEvent(pad, movement);
            var keyboard = new KeyboardState();
            if (key != Key.None) keyboard.Set(key, true);
            InputSystem.QueueStateEvent(keys, keyboard);
            var pointer = new MouseState();
            if (vacuum) pointer = pointer.WithButton(MouseButton.Right);
            InputSystem.QueueStateEvent(mouse, pointer);
        }

        string Snapshot() => $"{action} pos={player.transform.position} goal={goal} bag={player.currentCapacity}/{player.maxCapacity} " +
            (crystalChapter
                ? $"crystalInBag={player.GetCarriedUnits(ResourceType.Crystal):F0} raw={economy.CrystalOre:F0} capacitors={economy.PhotonicCapacitors} " +
                    $"ingots={economy.GoldIngots} towers={towers} segments={cavern.RemainingSegments}"
                : $"goldInBag={player.GetCarriedUnits(ResourceType.Gold):F0} goldOre={economy.GoldOre:F0} ingots={economy.GoldIngots} " +
                    $"coils={economy.CopperCoils} site={conductors} hp={act.RemainingHealth:F0}");
        void Log(string message) => File.AppendAllText(file, $"{Time.time-start,7:F1}s {message}\n");
    }
}
