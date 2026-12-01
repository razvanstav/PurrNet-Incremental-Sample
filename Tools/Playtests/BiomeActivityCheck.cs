using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using ProgressiveSample;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

public static class BiomeActivityCheck
{
    public static async Task<string> Run()
    {
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !PlayerSuck.LocalInstance || string.IsNullOrEmpty(slot) || MissionMapUI.IsOpen ||
            SaveManager.Instance.SaveFilePath != slot || BiomeRingCatalog.AccessibleRadius < BiomeRingCatalog.WorldOuterRadius ||
            !folder.Equals(Path.GetDirectoryName(Path.GetFullPath(slot)), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Open the isolated Core Finale (Fresh Checkpoint) with the menus closed.");

        var hud = GameObject.Find("Gameplay HUD").transform;
        var station = hud.Find("Tocător");
        var tracker = hud.Find("Expediție");
        var title = tracker.Find("Title").GetComponent<TMP_Text>();
        var step = tracker.Find("NextStep").GetComponent<TMP_Text>();
        var header = station.Find("SiloHeader").GetComponent<TMP_Text>();
        var heat = station.Find("HeatBar_BG").gameObject;
        var radar = TacticalRadarUI.Instance;
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var radarShown = typeof(TacticalRadarUI).GetField("_visible", hidden);
        var radarHasTarget = typeof(TacticalRadarUI).GetField("_hasObjective", hidden);
        var radarTarget = typeof(TacticalRadarUI).GetField("_destination", hidden);
        var body = PlayerSuck.LocalInstance.GetComponent<Rigidbody>();
        var origin = ProceduralWorldRings.Instance.WorldCenter;
        var originalPosition = body.position;
        var originalRotation = body.rotation;
        var oldKeyboard = Keyboard.current;
        var oldPad = Gamepad.current;
        var oldFocus = EditorWindow.focusedWindow;
        var settings = InputSystem.settings;
        var foreground = settings.editorInputBehaviorInPlayMode;
        var background = settings.backgroundBehavior;
        bool radarWasVisible = radar.IsRadarVisible, autoMagnet = PlayerSuck.AutoMagnetEnabled;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var pad = InputSystem.AddDevice<Gamepad>();
        var log = new List<string>();
        string[] stationNames = { "Siloz", "Forjă|Excavator", "Topitorie|Sondă", "Presă", "Transport de meteorit", "Reactor" };
        int Ring() => BiomeRingCatalog.GetAtPosition(body.position).RingNumber;
        void StageAt(Vector3 position)
        {
            position.y = originalPosition.y;
            body.transform.position = body.position = position;
            body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }
        void Stick(Vector2 value) => InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = value });
        async Task Cross(Vector2 direction, int ring)
        {
            Stick(direction);
            await Until(() => Ring() == ring, $"Walk across frontier into ring {ring} from {body.position}, input " +
                InputManager.Instance.GameControls.Move.ReadValue<Vector2>());
            Stick(Vector2.zero);
        }
        async Task Observe(int ring)
        {
            await Until(() =>
            {
                if (Ring() != ring || !ExpeditionJournal.TryGetFieldObjective(out var field) || field.Ring != ring ||
                    !tracker.gameObject.activeInHierarchy || title.text != field.Title || step.text != field.Action ||
                    !Array.Exists(stationNames[ring - 1].Split('|'), name => header.text.Contains(name)) ||
                    heat.activeInHierarchy != (ring == 1) || (bool)radarHasTarget.GetValue(radar) != field.HasTarget)
                    return false;
                return !field.HasTarget || Vector3.Distance((Vector3)radarTarget.GetValue(radar), field.Position) < .1f;
            }, () => $"Ring {ring} at {body.position} (actual {Ring()}) | {header.text} | {title.text} | {step.text} | " +
                $"heat={heat.activeInHierarchy}, field={(ExpeditionJournal.TryGetFieldObjective(out var f) ? f.Ring + " " + f.Title : "none")}");
            var delta = body.position - origin;
            log.Add($"{ring} at {new Vector2(delta.x, delta.z).magnitude:0.0} m · {header.text} · {title.text} · {step.text}");
        }
        async Task KeyPress(Key key)
        {
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            await Until(() => keyboard[key].isPressed, $"Read press of {key}.");
            await Awaitable.NextFrameAsync();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            await Until(() => !keyboard[key].isPressed, $"Read release of {key}.");
            await Awaitable.NextFrameAsync();
        }
        string MapTitle() => GameObject.Find("Harta misiunilor").transform.Find("Window/Jurnal/Titlul misiunii").GetComponent<TMP_Text>().text;

        async Task DeliverCopper()
        {
            var player = PlayerSuck.LocalInstance;
            var economy = EconomyManager.Instance;
            var mill = MegaShredderController.Instance;
            var depot = FieldRelayManager.Instance.QuarryRelayPosition;
            var capture = typeof(PlayerSuck).GetMethod("CaptureBackpack", hidden);
            var restore = typeof(PlayerSuck).GetMethod("RestoreBackpack", hidden);
            var originalBag = (SavedBackpack)capture.Invoke(player, null);
            var silo = (double[])typeof(EconomyManager).GetField("_siloAmounts", hidden).GetValue(economy);
            var originalSilo = (double[])silo.Clone();
            bool runningMill = mill.enabled;
            try
            {
                mill.enabled = false;
                Array.Clear(silo, 0, silo.Length);
                StageAt(depot + Vector3.right * 26);
                int slots = player.maxCapacity;
                const double units = 13;
                var cargo = new PlayerSuck.CapturedStack { PrefabId = -1, ResourceType = ResourceType.Copper, StackAmount = units / slots };
                restore.Invoke(player, new object[] { new SavedBackpack { stacks = new[] { cargo }, order = new int[slots] } });
                await Until(() => player.currentCapacity == slots && ExpeditionJournal.TryGetFieldObjective(out var field) &&
                    field.Ring == 2 && field.HasTarget && Vector3.Distance(field.Position, depot) < .1f &&
                    field.Action.Contains("descarci") && step.text == field.Action &&
                    Vector3.Distance((Vector3)radarTarget.GetValue(radar), depot) < .1f,
                    "A full copper backpack points both HUD and radar to the working local quarry relay.");
                StageAt(depot + Vector3.right * 3);
                await Until(() => player.currentCapacity == 0 && economy.GetSiloAmount(ResourceType.Copper) >= units - .001 &&
                    ExpeditionJournal.TryGetFieldObjective(out var field) && field.Action.Contains("filon") && step.text == field.Action,
                    () => $"Relay transfer: slots {player.currentCapacity}/{slots}, copper in silo {economy.GetSiloAmount(ResourceType.Copper)}, {step.text}");
                log.Add($"Carieră · {slots}/{slots} locuri → releu → 0/{slots} · {units} cupru în siloz → {step.text}");
            }
            finally
            {
                restore.Invoke(player, new object[] { originalBag });
                Array.Copy(originalSilo, silo, silo.Length);
                mill.enabled = runningMill;
            }
        }

        try
        {
            var gameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            EditorWindow.GetWindow(gameView).Focus();
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            radarShown.SetValue(radar, true);
            PlayerSuck.AutoMagnetEnabled = false;
            float border = BiomeRingCatalog.GetByIndex(0).OuterRadius;
            StageAt(origin + Vector3.forward * (border - 2f));
            await Observe(1);
            await Cross(Vector2.up, 2);
            await Observe(2);
            await Cross(Vector2.down, 1);
            await Observe(1);
            await DeliverCopper();
            // Staging points in later regions avoid a several-kilometre commute in an integration check.
            for (int ring = 3; ring <= BiomeRingCatalog.RingCount; ring++)
            {
                StageAt(origin + Vector3.right * (BiomeRingCatalog.GetByIndex(ring - 1).InnerRadius + 40));
                await Observe(ring);
                if (ring != 3) continue;
                if (!ExpeditionJournal.TryGetCurrent(out var main) || main.Title == title.text)
                    throw new InvalidOperationException("Gold revisit must have its own activity during the finale.");
                string localTitle = title.text;
                await KeyPress(Key.K);
                await Until(() => MissionMapUI.IsOpen && MapTitle() == main.Title, () =>
                    $"K opens campaign '{main.Title}', open={MissionMapUI.IsOpen}, title='{(MissionMapUI.IsOpen ? MapTitle() : "")}'.");
                await KeyPress(Key.Escape);
                await Until(() => !MissionMapUI.IsOpen, "Escape closes the campaign map.");
                tracker.GetComponent<Button>().onClick.Invoke();
                await Until(() => MissionMapUI.IsOpen && MapTitle() == localTitle, "Tracker opens the field route on a revisit.");
                await KeyPress(Key.Escape);
                await Until(() => !MissionMapUI.IsOpen, "Escape closes the field route.");
                log.Add($"K → {main.Title} · tracker → {localTitle}");
            }
            await KeyPress(Key.H);
            await Until(() => Ring() == 1, "H returns the robot from the Core to the workshop.");
            await Until(() => header.text.StartsWith("Siloz") && heat.activeInHierarchy &&
                ExpeditionJournal.TryGetFieldObjective(out var f) && title.text == f.Title, "Workshop activity after recall.");
            log.Add($"H → {header.text} · {title.text}");
            var upgrades = UnityEngine.Object.FindAnyObjectByType<PlayerUpgrades>();
            var levels = new List<SavedNodeLevel>();
            upgrades.CollectSavedLevels(levels);
            var core = CoreExpedition.Instance;
            var originalCore = core.CaptureState();
            try
            {
                var delivered = new CoreExpeditionState {
                    regulatorInstalled = true, resonators = CoreExpedition.ResonatorCount, seals = CoreExpedition.ResonatorCount,
                    shipmentSeconds = float.MaxValue, meteoriteDelivered = CoreExpedition.MeteoriteDeliveryGoal
                };
                core.RestoreState(delivered);
                await Until(() => ExpeditionJournal.TryGetFieldObjective(out var seed) && seed.HasTarget &&
                    seed.Landmark.Contains("Sămânța") && title.text == seed.Title, "Final seed action is visible back at the workshop.");
                var prestige = new List<SavedNodeLevel>(levels);
                prestige.RemoveAll(l => l.id == (int)UpgradeType.PiercingTier);
                prestige.Add(new SavedNodeLevel { id = (int)UpgradeType.PiercingTier, level = 4 });
                delivered.won = true;
                core.RestoreState(delivered);
                upgrades.ApplySavedLevels(prestige);
                await Until(() => core.Won && PlayerUpgrades.PiercingTier == 5 && ExpeditionJournal.TryGetFieldObjective(out var rebuy)
                    && rebuy.Action.Contains("T6") && step.text == rebuy.Action, "A completed expedition at T5 offers T6 again at the workshop.");
                log.Add("După livrare → sămânță · după victorie la T5 → " + step.text);
            }
            finally
            {
                core.RestoreState(originalCore);
                upgrades.ApplySavedLevels(levels);
            }
            return "PASS\n" + string.Join("\n", log);
        }
        finally
        {
            if (MissionMapUI.IsOpen) MissionMapUI.Instance.Hide();
            InputSystem.RemoveDevice(pad);
            InputSystem.RemoveDevice(keyboard);
            oldPad?.MakeCurrent();
            oldKeyboard?.MakeCurrent();
            settings.editorInputBehaviorInPlayMode = foreground;
            settings.backgroundBehavior = background;
            radarShown.SetValue(radar, radarWasVisible);
            PlayerSuck.AutoMagnetEnabled = autoMagnet;
            StageAt(originalPosition);
            body.transform.rotation = body.rotation = originalRotation;
            if (oldFocus) oldFocus.Focus();
        }
    }

    static Task Until(Func<bool> ready, string condition) => Until(ready, () => condition);

    static async Task Until(Func<bool> ready, Func<string> condition)
    {
        double deadline = EditorApplication.timeSinceStartup + 8;
        while (!ready())
        {
            if (!Application.isPlaying || EditorApplication.timeSinceStartup >= deadline)
                throw new TimeoutException(condition());
            await Awaitable.NextFrameAsync();
        }
    }
}
