using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

// Run with the Copper Quarry checkpoint. The fixture never writes the normal player save.
public static class CopperMiningCheck
{
    const string SaveKey = "ForestPlaytest.SavePath";

    public static async Task<string> Run()
    {
        var player = PlayerSuck.LocalInstance;
        var save = SaveManager.Instance;
        var upgrades = Object.FindAnyObjectByType<PlayerUpgrades>();
        string slot = SessionState.GetString(SaveKey, "");
        var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !player || !save || !upgrades || !ForestExpedition.Instance.CopperUnlocked ||
            CopperExpedition.Instance.GoldUnlocked || string.IsNullOrEmpty(slot) || save.SaveFilePath != slot ||
            !folder.Equals(Path.GetDirectoryName(Path.GetFullPath(slot)), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Needs an isolated Copper Quarry checkpoint.");

        var economy = EconomyManager.Instance;
        var relays = FieldRelayManager.Instance;
        var refinery = AlloyRefineryController.Instance;
        var body = player.GetComponent<Rigidbody>();
        var dash = player.GetComponent<PlayerDash>();
        var home = ProceduralWorldRings.Instance.WorldCenter;
        var relay = home + Vector3.right * 240f;
        var furnace = MegaShredderController.Instance.transform.position + new Vector3(2.45f, 0, -1.65f);
        var oldPosition = body.position;
        var oldRotation = body.rotation;
        bool gravity = body.useGravity;
        var settings = InputSystem.settings;
        var oldRouting = settings.editorInputBehaviorInPlayMode;
        var oldBackground = settings.backgroundBehavior;
        var oldKeyboard = Keyboard.current;
        var oldMouse = Mouse.current;
        var oldWindow = EditorWindow.focusedWindow;
        Keyboard keys = null;
        Mouse mouse = null;
        var rocks = new List<BaseMineable>();
        var testDrops = new HashSet<Loot>();
        var report = new List<string>();
        string scratch = Path.Combine(folder, "mining-check-" + Guid.NewGuid().ToString("N") + ".json");
        string snapshot = null;

        void Check(string name, bool pass)
        {
            if (!pass) throw new InvalidOperationException($"{name} · {economy.CopperCoils} coils, wedge={economy.HasCopperWedge}, impact={dash.damage}.");
            report.Add(name);
        }
        void Move(Vector3 position, Vector3 forward)
        {
            var rotation = Quaternion.LookRotation(forward);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            Physics.SyncTransforms();
        }
        BaseMineable Deposit(ResourceType type, int hp)
        {
            var center = home + new Vector3(215, 25, 16 * rocks.Count);
            var root = ProceduralNodeFactory.SpawnRingNode(BiomeRingCatalog.GetByResource(type), center,
                Quaternion.Euler(0, 29 + rocks.Count * 17, 0), 1f, BaseMineable.DefaultLootPrefab,
                LayerMask.NameToLayer("Resource"), overrideMaxHealth: hp);
            var node = root.GetComponent<BaseMineable>();
            rocks.Add(node);
            return node;
        }
        void Reload()
        {
            typeof(SaveManager).GetField("_loaded", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(save, false);
            save.LoadIfAvailable(upgrades);
        }
        async Task Press(Key key)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
        }
        async Task Strike(BaseMineable node, Vector3 outward)
        {
            var center = node.transform.position;
            Move(center + outward * 1.45f, -outward);
            float timeout = Time.realtimeSinceStartup + 6f;
            while (!dash.CanEnter() || dash.isCurrentState)
            {
                if (Time.realtimeSinceStartup > timeout) throw new TimeoutException("The dash did not become available.");
                await Awaitable.NextFrameAsync();
            }
            await Press(Key.Space);
            while (dash.isCurrentState)
            {
                if (Time.realtimeSinceStartup > timeout) throw new TimeoutException("The dash did not finish.");
                await Awaitable.NextFrameAsync();
            }
        }
        async Task Beam(bool held)
        {
            var state = new MouseState();
            if (held) state = state.WithButton(MouseButton.Right, true);
            InputSystem.QueueStateEvent(mouse, state);
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            if (player.isCurrentState != held) throw new InvalidOperationException(held ? "RMB did not start attraction." : "RMB release did not stop attraction.");
        }
        async Task Simulate(float seconds)
        {
            float end = Time.fixedTime + seconds;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Time.fixedTime < end)
            {
                if (Time.realtimeSinceStartup > deadline) throw new TimeoutException("Play Mode stopped advancing.");
                await Awaitable.NextFrameAsync();
            }
        }
        double CountNewOre(Vector3 at)
        {
            double units = 0;
            foreach (var loot in Object.FindObjectsByType<Loot>())
            {
                if (loot.resourceType != ResourceType.Copper || (loot.transform.position - at).sqrMagnitude > 100f) continue;
                testDrops.Add(loot);
                units += loot.stackAmount;
            }
            return units;
        }
        try
        {
            SessionState.SetString(SaveKey, scratch);
            save.SaveGame();
            snapshot = File.ReadAllText(scratch);
            var scene = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            EditorWindow.GetWindow(scene).Focus();
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keys = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            body.useGravity = false;
            var levels = new List<SavedNodeLevel>();
            upgrades.CollectSavedLevels(levels);
            levels.RemoveAll(l => l.id == (int)UpgradeType.Damage || l.id == (int)UpgradeType.ShockwaveRadius ||
                l.id == (int)UpgradeType.WoodPerTree);
            levels.Add(new SavedNodeLevel { id = (int)UpgradeType.Damage, level = 5 });
            upgrades.ApplySavedLevels(levels);
            economy.RestoreCopper(0, 0);
            var vein = Deposit(ResourceType.Copper, 200);
            Check("physical copper has an exposed seam", vein.HasExposedCopperSeam && dash.damage == 20);
            var flank = vein.CopperSeamDirection;
            await Strike(vein, -flank);
            Check($"unmarked side deals 20 and keeps the seam ({vein.currentHealth} HP)", vein.currentHealth == 180 && vein.HasExposedCopperSeam);
            vein.ApplyDamage(1, dash);
            Check("secondary damage preserves the seam", vein.currentHealth == 179 && vein.HasExposedCopperSeam);
            await Strike(vein, flank);
            Check("aligned dash deals 30 and opens seam", vein.currentHealth == 149 && !vein.HasExposedCopperSeam);
            await Strike(vein, flank);
            Check("spent seam yields ordinary damage", vein.currentHealth == 129);

            Move(furnace, Vector3.forward);
            await Press(Key.V);
            Check("zero coils cannot equip a wedge", !economy.HasCopperWedge && economy.CopperCoils == 0);
            economy.RestoreCopper(0, 2);
            relays.RestoreQuarryRelay(false, relay);
            Move(relay, Vector3.forward);
            await Press(Key.V);
            Check("an empty quarry site cannot forge", !economy.HasCopperWedge && economy.CopperCoils == 2);
            Move(furnace, Vector3.forward);
            MissionMapUI.Instance.Show();
            await Press(Key.V);
            Check("reading the journal spends nothing", MissionMapUI.IsOpen && !economy.HasCopperWedge && economy.CopperCoils == 2);
            MissionMapUI.Instance.Hide();
            await Press(Key.V);
            await Press(Key.V);
            Check("V at the forge spends one stored coil only once", economy.HasCopperWedge && economy.CopperCoils == 1 && economy.CopperOre == 0);
            save.SaveGame();
            Reload();
            Check("reload restores exactly one purchased wedge", economy.HasCopperWedge && economy.CopperCoils == 1);
            var tough = Deposit(ResourceType.Copper, 200);
            var direction = tough.CopperSeamDirection;
            await Strike(tough, -direction);
            Check("off-axis dash keeps the tool", economy.HasCopperWedge && tough.currentHealth == 180);
            var soft = Deposit(ResourceType.Copper, 25);
            var softSite = soft.transform.position;
            await Strike(soft, soft.CopperSeamDirection);
            Check("a finishing seam hit saves the wedge", (!soft || soft.currentHealth <= 0) && economy.HasCopperWedge);
            CountNewOre(softSite);
            var gold = Deposit(ResourceType.Gold, 100);
            await Strike(gold, direction);
            Check("the wedge does not unlock gold", gold.currentHealth == 100 && !gold.HasExposedCopperSeam && economy.HasCopperWedge);
            await Strike(tough, direction);
            Check("wedged seam removes 60 HP exactly once", tough.currentHealth == 120 && !tough.HasExposedCopperSeam && !economy.HasCopperWedge);
            save.SaveGame();
            Reload();
            Check("reload after use cannot restore the spent tool", !economy.HasCopperWedge && economy.CopperCoils == 1);
            var beamVein = Deposit(ResourceType.Copper, 130);
            var site = beamVein.transform.position;
            var seam = beamVein.CopperSeamDirection;
            var treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Resources/Tree.prefab");
            var tree = Object.Instantiate(treePrefab, site + Vector3.Cross(seam, Vector3.up) * 1.8f,
                Quaternion.identity).GetComponent<BaseMineable>();
            tree.ConfigureNode(ResourceType.Wood, 130, 1, 1);
            rocks.Add(tree);
            Move(site + seam * 4f, -seam);
            await Beam(true);
            await Simulate(1.5f);
            await Beam(false);
            Check("tractor leaves intact copper and wood untouched", beamVein.currentHealth == 130 && tree.currentHealth == 130);
            await Strike(beamVein, seam);
            Check("the vein is open for extraction", beamVein.currentHealth == 100 && beamVein.HasOpenedCopperSeam);
            Move(site - seam * 4f, seam);
            await Beam(true);
            await Simulate(1.05f);
            await Beam(false);
            Check("pulling through the back of the rock cannot extract the seam", beamVein.currentHealth == 100);
            Move(site + seam * 4f, -seam);
            var clearTreePosition = tree.transform.position;
            tree.transform.position = site + seam * 2f;
            Physics.SyncTransforms();
            await Beam(true);
            await Simulate(1.05f);
            await Beam(false);
            Check("an intervening trunk shields the open deposit", beamVein.currentHealth == 100);
            tree.transform.position = clearTreePosition;
            Physics.SyncTransforms();
            await Beam(true);
            await Simulate(1.2f);
            await Beam(false);
            int afterPull = beamVein.currentHealth;
            Check("holding RMB extracts opened copper without damaging adjacent wood",
                afterPull > 0 && afterPull < 100 && tree.currentHealth == 130);
            await Simulate(1.1f);
            Check("release keeps the damage already done", beamVein.currentHealth == afterPull);
            double bagBefore = player.GetCarriedUnits(ResourceType.Copper);
            await Beam(true);
            float finishBy = Time.realtimeSinceStartup + 10f;
            while (beamVein && beamVein.currentHealth > 0 && Time.realtimeSinceStartup < finishBy) await Awaitable.NextFrameAsync();
            double extracted = CountNewOre(site) + player.GetCarriedUnits(ResourceType.Copper) - bagBefore;
            await Beam(false);
            Check("continuous pull finishes the vein and creates its standard four copper once",
                (!beamVein || beamVein.currentHealth <= 0) && extracted == 4 && tree.currentHealth == 130);
            relays.RestoreQuarryRelay(true, relay);
            Move(relay, Vector3.forward);
            await Press(Key.V);
            Check("the working quarry relay equips the next wedge", economy.HasCopperWedge && economy.CopperCoils == 0);
            Check("an equipped tool cannot be forged again", !refinery.TryForgeCopperWedge(relay) && economy.HasCopperWedge);
            return "PASS · " + string.Join(" | ", report);
        }
        finally
        {
            if (MissionMapUI.IsOpen) MissionMapUI.Instance.Hide();
            player.ForceCancelSuck();
            foreach (var loot in testDrops) if (loot) loot.DespawnLoot();
            foreach (var node in rocks) if (node) Object.DestroyImmediate(node.gameObject);
            if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            oldKeyboard?.MakeCurrent();
            oldMouse?.MakeCurrent();
            settings.editorInputBehaviorInPlayMode = oldRouting;
            settings.backgroundBehavior = oldBackground;
            if (snapshot != null)
            {
                File.WriteAllText(scratch, snapshot);
                Reload();
            }
            SessionState.SetString(SaveKey, slot);
            if (File.Exists(scratch)) File.Delete(scratch);
            body.useGravity = gravity;
            Move(oldPosition, oldRotation * Vector3.forward);
            if (oldWindow) oldWindow.Focus();
        }
    }
}
