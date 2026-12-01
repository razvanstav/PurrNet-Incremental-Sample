using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

// Tools/Playtests/Forest to Copper (Fresh Save). The disposable slot ends in Copper.
public static class ForestManualRouteCheck
{
    const string Marker = "Forest manual route check";

    public static string Start() => Begin(false);
    public static string StartResin() => Begin(true);

    static string Begin(bool compareResin)
    {
        var player = PlayerSuck.LocalInstance;
        var forest = ForestExpedition.Instance;
        var mill = MegaShredderController.Instance;
        var upgrades = Object.FindAnyObjectByType<PlayerUpgrades>();
        var save = SaveManager.Instance;
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !player || !forest || !mill || !upgrades || !save ||
            forest.Stage != ForestStage.Gather || forest.BiomassProcessed != 0 || player.currentCapacity != 0 ||
            !InputManager.Instance.GameControls.Attack.enabled || string.IsNullOrEmpty(slot) ||
            Path.GetFullPath(slot) != Path.GetFullPath(save.SaveFilePath) ||
            Path.GetDirectoryName(Path.GetFullPath(slot)) != directory || GameObject.Find(Marker))
            return "Open a fresh, untouched isolated Forest to Copper playtest.";
        string report = Path.Combine(directory, compareResin ? "forest-resin-cut.txt" : "forest-manual-route.txt");
        _ = Play(player, forest, mill, upgrades, report, compareResin, Application.exitCancellationToken);
        return "Started. Report in " + report;
    }

    static async Task Play(PlayerSuck player, ForestExpedition forest, MegaShredderController mill,
        PlayerUpgrades upgrades, string report, bool compareResin, CancellationToken token)
    {
        var marker = new GameObject(Marker);
        var body = player.GetComponent<Rigidbody>();
        var settings = InputSystem.settings;
        var routing = settings.editorInputBehaviorInPlayMode;
        var background = settings.backgroundBehavior;
        var oldPad = Gamepad.current;
        var oldWindow = EditorWindow.focusedWindow;
        var oldFrameTime = Time.captureDeltaTime;
        bool oldMill = mill.enabled;
        Gamepad pad = null;
        bool cleaned = false;
        void Cleanup()
        {
            if (cleaned) return;
            cleaned = true;
            EditorApplication.playModeStateChanged -= EndPlay;
            AssemblyReloadEvents.beforeAssemblyReload -= Cleanup;
            Time.captureDeltaTime = oldFrameTime;
            if (mill) mill.enabled = oldMill;
            if (settings) { settings.editorInputBehaviorInPlayMode = routing; settings.backgroundBehavior = background; }
            if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
            if (oldPad != null && oldPad.added) oldPad.MakeCurrent();
            if (oldWindow) oldWindow.Focus();
            if (marker) Object.Destroy(marker);
        }
        void EndPlay(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode) Cleanup();
        }
        EditorApplication.playModeStateChanged += EndPlay;
        AssemblyReloadEvents.beforeAssemblyReload += Cleanup;
        try
        {
            File.WriteAllText(report, "START Manual forest route. Full health, one repaired drone, impact rank 8. Travel between landmarks staged.\n");
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            pad = InputSystem.AddDevice<Gamepad>();
            Time.captureDeltaTime = 1f / 15f;
            // A stopped mill leaves the real laser uncharged, independently of what the one repaired drone harvests.
            mill.enabled = false;
            forest.RestoreState(new ForestExpeditionState { stage = ForestStage.Repaired });
            upgrades.ApplySavedLevels(new List<SavedNodeLevel> {
                new() { id = (int)UpgradeType.DroneCount, level = 1 },
                new() { id = (int)UpgradeType.Damage, level = 8 }
            });
            await Awaitable.NextFrameAsync(token);
            int strikes = 0;
            bool checkedFuel = false;
            float nextPress = 0;
            void ApproachAndStrike(Vector3 destination)
            {
                var delta = destination - body.position;
                delta.y = 0;
                var direction = delta.normalized;
                bool attack = Time.time >= nextPress && delta.magnitude < 4.3f &&
                    (delta.magnitude < 1.25f || Vector3.Dot(body.transform.forward, direction) > .55f);
                var input = new GamepadState { leftStick = delta.magnitude > .55f
                    ? new Vector2(direction.x, direction.z) : Vector2.zero };
                if (attack) { input = input.WithButton(GamepadButton.West); nextPress = Time.time + .6f; strikes++; }
                InputSystem.QueueStateEvent(pad, input);
            }
            void StandFacing(Vector3 at, Vector3 forward)
            {
                at.y = body.position.y;
                Quaternion rotation = Quaternion.LookRotation(forward);
                body.transform.SetPositionAndRotation(at, rotation);
                body.position = at;
                body.rotation = rotation;
                body.linearVelocity = Vector3.zero;
                Physics.SyncTransforms();
            }
            for (int landmark = 0; landmark < 3; landmark++)
            {
                int bladeCap = landmark;
                for (int level = 0; level <= bladeCap; level++)
                {
                    bool canBuyNext = upgrades.GetExpeditionLock(UpgradeType.ShredderBlades, level) == null;
                    if (canBuyNext != (level < bladeCap))
                        throw new InvalidOperationException($"Unexpected blade offer at {landmark} roots, level {level}.");
                }
                Vector3 target = forest.ObjectivePosition;
                var radial = target - ProceduralWorldRings.Instance.WorldCenter;
                radial.y = 0;
                Vector3 forward = radial.normalized;
                var launch = target - forward * 5.2f;
                StandFacing(launch, forward);
                float lastHealth = forest.TargetHealth;
                float startHealth = lastHealth;
                int hits = 0;
                float lastProgressAt = Time.time;
                while (forest.SeveredRoots == landmark && !forest.CopperUnlocked)
                {
                    if (Time.time - lastProgressAt >= 60f || (!checkedFuel && (forest.BiomassProcessed != 0 || !forest.NeedsBiomass)) ||
                        forest.LoggingCampBuilt || forest.LoggingLoads != 0 || PlayerUpgrades.DroneCount != 1)
                        throw new InvalidOperationException($"Landmark {landmark} at {forest.TargetHealth:F1} HP, player at {body.position}, " +
                            $"processed={forest.BiomassProcessed}, charge={forest.LaserCharge}, mill={mill.enabled}");
                    if (landmark == 2 && !checkedFuel && forest.TargetHealth == 0f)
                    {
                        var save = SaveManager.Instance;
                        save.SaveGame();
                        var snapshot = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(save.SaveFilePath));
                        forest.RestoreState(snapshot.forestExpedition);
                        if (forest.TargetHealth != 0f || forest.CopperUnlocked)
                            throw new InvalidOperationException("Saving must preserve the exposed core and the closed quarry.");
                        var economy = EconomyManager.Instance;
                        void ProcessWood(int units)
                        {
                            economy.DepositToSilo(ResourceType.Wood, units, true);
                            economy.ConsumeAndShredOffline(units, 1, 0, 1, out _);
                        }
                        ProcessWood(ForestExpedition.ColossusCharge - forest.LaserCharge - 1);
                        float oneShortUntil = Time.time + 2.2f;
                        while (Time.time < oneShortUntil)
                        {
                            ApproachAndStrike(target);
                            await Awaitable.NextFrameAsync(token);
                        }
                        if (forest.CopperUnlocked || forest.LaserCharge != ForestExpedition.ColossusCharge - 1)
                            throw new InvalidOperationException("One missing wood must keep the exposed core closed.");
                        ProcessWood(1);
                        checkedFuel = true;
                        File.AppendAllText(report, "OK permanent exposed core across reload; one missing wood prevents entry.\n");
                    }
                    ApproachAndStrike(target);
                    await Awaitable.NextFrameAsync(token);
                    if (forest.SeveredRoots != landmark || forest.CopperUnlocked) { hits++; break; }
                    if (forest.TargetHealth >= lastHealth) continue;
                    hits++;
                    lastProgressAt = Time.time;
                    lastHealth = forest.TargetHealth;
                    if (hits != 1) continue;

                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    float until = Time.time + 2.2f;
                    while (Time.time < until) await Awaitable.NextFrameAsync(token);
                    if (!Mathf.Approximately(forest.TargetHealth, lastHealth))
                        throw new InvalidOperationException($"Landmark {landmark} regenerated its mechanical cut while idle.");
                    File.AppendAllText(report, $"OK landmark {landmark + 1} first cut {startHealth:F0} to {lastHealth:F1} HP persisted across 2.2s.\n");
                    if (!compareResin) continue;

                    // Harvest a real tree in the reserve, then strike the same root with the same equipment.
                    int oldResin = forest.ResinCollected;
                    float plain = startHealth - lastHealth;
                    BaseMineable tree = null;
                    float searchUntil = Time.time + 15;
                    while (!tree && Time.time < searchUntil)
                    {
                        float nearest = ForestExpedition.ResinRadius - 1f;
                        foreach (var node in Object.FindObjectsByType<BaseMineable>())
                        {
                            float distance = Vector3.Distance(node.transform.position, target);
                            if (node.resourceType != ResourceType.Wood || node.currentHealth <= 0 ||
                                distance < 12f || distance >= nearest) continue;
                            nearest = distance;
                            tree = node;
                        }
                        if (!tree) await Awaitable.NextFrameAsync(token);
                    }
                    if (!tree) throw new InvalidOperationException("No live tree within the root's resin reserve.");
                    Vector3 treePos = tree.transform.position;
                    Vector3 away = treePos - target;
                    away.y = 0;
                    away.Normalize();
                    Vector3 tangent = Vector3.Cross(Vector3.up, away);
                    StandFacing(treePos - tangent * 4.5f, tangent);
                    // Settle Rigidbody interpolation before the next swept dash starts.
                    for (int i = 0; i < 3; i++) await Awaitable.NextFrameAsync(token);
                    float harvestUntil = Time.time + 15;
                    while (forest.ResinCollected == oldResin && Time.time < harvestUntil)
                    {
                        ApproachAndStrike(treePos);
                        await Awaitable.NextFrameAsync(token);
                    }
                    if (forest.ResinCollected <= oldResin || forest.SeveredRoots != landmark)
                        throw new InvalidOperationException($"Tree at {treePos}: resin {oldResin} → {forest.ResinCollected}, " +
                            $"health {(tree ? tree.currentHealth : 0)}, root {forest.SeveredRoots} at {forest.TargetHealth:F1} HP.");
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    for (int i = 0; i < 10; i++) await Awaitable.NextFrameAsync(token);
                    StandFacing(launch, forward);
                    for (int i = 0; i < 3; i++) await Awaitable.NextFrameAsync(token);
                    lastHealth = forest.TargetHealth;
                    float hitUntil = Time.time + 15;
                    while (forest.TargetHealth >= lastHealth && Time.time < hitUntil)
                    {
                        ApproachAndStrike(target);
                        await Awaitable.NextFrameAsync(token);
                    }
                    float reinforced = lastHealth - forest.TargetHealth;
                    if (reinforced <= plain || forest.BiomassProcessed != 0 || !forest.NeedsBiomass)
                        throw new InvalidOperationException($"Resin failed to strengthen the cut: {plain} -> {reinforced}.");
                    File.AppendAllText(report, $"PASS: natural tree gave {forest.ResinCollected - oldResin} resin; the next physical hit rose from {plain:F1} to {reinforced:F1} damage with zero biomass.\n");
                    return;
                }
                if (hits < 2) throw new InvalidOperationException("Landmark advanced without repeated physical hits.");
                File.AppendAllText(report, $"OK landmark {landmark + 1} cleared after {hits} damaging dash contacts.\n");
                InputSystem.QueueStateEvent(pad, new GamepadState());
                for (int frame = 0; frame < 8; frame++) await Awaitable.NextFrameAsync(token);
            }
            if (!forest.CopperUnlocked || PlayerUpgrades.PiercingTier != 2 || BiomeRingCatalog.AccessibleRadius <= 160 ||
                !checkedFuel || forest.LoggingCampBuilt || PlayerUpgrades.DroneCount != 1)
                throw new InvalidOperationException("The manual route did not open the copper ring independently.");
            File.AppendAllText(report, $"PASS: {strikes} real dash inputs, 2 roots + Colossus, {forest.BiomassProcessed} processed, 0 logging loads, 1 drone. Copper radius {BiomeRingCatalog.AccessibleRadius} m.\n");
        }
        catch (Exception ex) { File.AppendAllText(report, "FAIL " + ex + "\n"); }
        finally { Cleanup(); }
    }
}
