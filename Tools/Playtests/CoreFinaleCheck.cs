using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Runs against Core Finale (Fresh Checkpoint). Teleports between objectives for repeatability.
public static class CoreFinaleCheck
{
    public static async Task<string> Run()
    {
        var finale = CoreExpedition.Instance;
        var player = PlayerSuck.LocalInstance;
        var save = SaveManager.Instance;
        var economy = EconomyManager.Instance;
        var slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        if (!Application.isPlaying || !finale || !player || !save || !economy || slot == "" || save.SaveFilePath != slot ||
            !Path.GetFullPath(slot).StartsWith(Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest/")),
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Run only in an isolated Core Finale checkpoint.");

        Check(finale.Open && !finale.Won && !finale.CaptureState().regulatorInstalled && PlayerUpgrades.PiercingTier >= 6,
            "Fresh, unlocked core checkpoint");
        var body = player.GetComponent<Rigidbody>();
        var upgrades = Object.FindAnyObjectByType<PlayerUpgrades>();
        Check(upgrades, "Player upgrade component present");
        var settings = InputSystem.settings;
        var previousFocus = settings.editorInputBehaviorInPlayMode;
        var previousBackground = settings.backgroundBehavior;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        var pad = InputSystem.AddDevice<Gamepad>();
        var keys = InputSystem.AddDevice<Keyboard>();
        try
        {
            Place(ProceduralWorldRings.Instance.WorldCenter + Vector3.back * 4.5f);
            await Wait(.25f);
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Digit6));
            await Wait(.14f);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            Check(Vector3.Distance(body.position, finale.EntryPosition) < 3f, "Travel shortcut [6]");
            await Wait(2f);

            save.SaveGame();
            string current = File.ReadAllText(slot);
            var meteorRun = JsonUtility.FromJson<GameSaveData>(current);
            meteorRun.lastSaveUnixSeconds = 0;
            meteorRun.coreExpedition = null;
            meteorRun.upgradeLevels.RemoveAll(n => n.id == (int)UpgradeType.PiercingTier);
            meteorRun.upgradeLevels.Add(new SavedNodeLevel { id = (int)UpgradeType.PiercingTier, level = 4 });
            meteorRun.siloAmounts[(int)ResourceType.Meteorite] = 60;
            meteorRun.credits = upgrades.GetDefinition(UpgradeType.PiercingTier).GetCostBig(4);
            Check(CoreExpedition.MeteoriteDeliveryGoal == 15000, "T6 requires 15000 delivered meteorite");
            var oldOrder = JsonUtility.FromJson<GameSaveData>(JsonUtility.ToJson(meteorRun));
            oldOrder.version = 9;
            oldOrder.coreExpedition = new CoreExpeditionState { meteoriteDelivered = 11999 };
            File.WriteAllText(slot, JsonUtility.ToJson(oldOrder));
            Reload();
            Check(!finale.DrillMaterialsReady && finale.CaptureState().meteoriteDelivered == 11999,
                "Unfinished v9 order keeps the exact delivered quantity");
            oldOrder.coreExpedition.meteoriteDelivered = 12000;
            File.WriteAllText(slot, JsonUtility.ToJson(oldOrder));
            Reload();
            save.SaveGame();
            Reload();
            Check(finale.DrillMaterialsReady && PlayerUpgrades.PiercingTier == 5 && economy.Credits == meteorRun.credits,
                "A completed v9 order remains ready to purchase after resaving");
            oldOrder.version = meteorRun.version;
            File.WriteAllText(slot, JsonUtility.ToJson(oldOrder));
            Reload();
            Check(!finale.DrillMaterialsReady && finale.CaptureState().meteoriteDelivered == 12000,
                "A new order at the previous threshold still needs 3000 more");
            File.WriteAllText(slot, JsonUtility.ToJson(meteorRun));
            Reload();
            Check(!finale.DrillMaterialsReady && finale.CaptureState().meteoriteDelivered == 60, "Existing meteorite stock counts once");
            economy.DepositToSilo(ResourceType.Meteorite, CoreExpedition.MeteoriteDeliveryGoal - 61, true);
            Check(economy.DepositToSilo(ResourceType.Meteorite, 1) == 0, "A full silo cannot count a rejected delivery");
            upgrades.TryPurchaseUpgrade(UpgradeType.PiercingTier);
            Check(PlayerUpgrades.PiercingTier == 5 && economy.Credits == meteorRun.credits, "Credits alone cannot skip the shipment");
            save.SaveGame();
            Reload();
            Check(finale.CaptureState().meteoriteDelivered == CoreExpedition.MeteoriteDeliveryGoal - 1, "Partial shipment survives reload without duplication");
            economy.DepositToSilo(ResourceType.Meteorite, 1, true);
            upgrades.TryPurchaseUpgrade(UpgradeType.PiercingTier);
            Check(finale.DrillMaterialsReady && PlayerUpgrades.PiercingTier == 6 && economy.Credits == BigDouble.Zero,
                "The last delivered fragment unlocks the existing priced drill");
            economy.AddCredits(PrestigeManager.MinimumRunCreditsForPrestige, true);
            Check(PrestigeManager.Instance.TryExecuteFranchisePrestige() && PlayerUpgrades.PiercingTier == 5 &&
                finale.DrillMaterialsReady && upgrades.GetExpeditionLock(UpgradeType.PiercingTier) == null,
                "Franchise resets the drill purchase and preserves the completed meteorite order");
            var oldSave = JsonUtility.FromJson<GameSaveData>(current);
            oldSave.version = 7;
            oldSave.lastSaveUnixSeconds = 0;
            oldSave.coreExpedition = null;
            oldSave.siloAmounts[(int)ResourceType.CoreMatter] = 9;
            File.WriteAllText(slot, JsonUtility.ToJson(oldSave));
            Reload();
            Check(finale.DrillMaterialsReady && finale.StoredMatter == 9 && economy.GetSiloAmount(ResourceType.CoreMatter) == 0,
                "Existing T6 ownership and legacy core stock survived migration");
            File.WriteAllText(slot, current);
            Reload();
            Place(finale.EntryPosition);
            await Wait(2f);
            var foreignCargo = new SavedBackpack {
                stacks = new[] { new PlayerSuck.CapturedStack { ResourceType = ResourceType.Meteorite, StackAmount = 10, PrefabId = -1 } },
                order = new int[player.maxCapacity]
            };
            typeof(PlayerSuck).GetMethod("RestoreBackpack", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(player, new object[] { foreignCargo });
            Check(ExpeditionJournal.TryGetCurrent(out var unload) && unload.Action.Contains("[H]") &&
                Vector3.Distance(unload.Position, ProceduralWorldRings.Instance.WorldCenter) < .1f,
                "A full foreign backpack has a real unloading destination");
            player.ClearCapturedItems();

            var deposit = Object.FindObjectsByType<BaseMineable>()
                .Where(n => n.resourceType == ResourceType.CoreMatter && (n.transform.position - finale.EntryPosition).sqrMagnitude < 42 * 42)
                .OrderBy(n => (n.transform.position - finale.EntryPosition).sqrMagnitude).First();
            var orePosition = deposit.transform.position;
            deposit.ApplyDamage(500000);
            var chunks = Object.FindObjectsByType<Loot>().Where(loot => loot.resourceType == ResourceType.CoreMatter &&
                (loot.transform.position - orePosition).sqrMagnitude < 16).ToArray();
            double firstLoad = chunks.Sum(loot => loot.stackAmount);
            Check(firstLoad >= 1, "First real deposit dropped quantum matter");

            // Put a real drop through the backpack path, and the rest through depot delivery.
            var cargo = chunks[0];
            typeof(PlayerSuck).GetMethod("CaptureItem", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(player, new object[] { cargo });
            Check(player.GetCarriedUnits(ResourceType.CoreMatter) > 0, "Real drop entered the backpack");
            Place(finale.RegulatorPosition - Vector3.forward * 3f);
            await Wait(.35f);
            Check(player.GetCarriedUnits(ResourceType.CoreMatter) == 0 && finale.StoredMatter > 0, "Regulator unloaded the backpack");
            foreach (var loot in chunks.Skip(1))
            {
                economy.DepositToSilo(loot.resourceType, loot.stackAmount);
                Object.Destroy(loot.gameObject);
            }
            Check(finale.StoredMatter == firstLoad, "First load reached regulator stock");
            await DashAt(finale.RegulatorPosition);
            Check(finale.CaptureState().regulatorInstalled && finale.StoredMatter == firstLoad - 1, "First unit powered regulator");

            int coilStart = economy.CopperCoils, ingotStart = economy.GoldIngots, capacitorStart = economy.PhotonicCapacitors;
            await DashAt(finale.ResonatorPosition(1));
            Check(finale.CaptureState().resonators == 0 && economy.CopperCoils >= coilStart, "Out-of-order socket cannot spend");
            double balance = finale.StoredMatter;
            finale.CaptureState().matter = 0;
            await DashAt(finale.ResonatorPosition(0));
            Check(finale.CaptureState().resonators == 0 && economy.GoldIngots >= ingotStart &&
                economy.PhotonicCapacitors >= capacitorStart, "Insufficient matter cannot spend factory stock");
            finale.CaptureState().matter = balance;

            var bills = new (int Matter, int Coils, int Ingots, int Capacitors)[]
            {
                (10000, 190, 55, 65), (30000, 380, 100, 120), (66000, 660, 190, 230)
            };
            double shipmentStock = Math.Max(0, bills.Sum(b => b.Matter) - finale.StoredMatter) + 10;
            economy.DepositToSilo(ResourceType.CoreMatter, shipmentStock);
            for (int i = 0; i < CoreExpedition.ResonatorCount; i++)
            {
                var bill = bills[i];
                Check(ExpeditionJournal.TryGetCurrent(out var mission) &&
                    mission.Progress.Contains($"Materie {bill.Matter}/{bill.Matter}") &&
                    mission.Progress.Contains($"Bobine {bill.Coils}/{bill.Coils}") &&
                    mission.Progress.Contains($"Lingouri {bill.Ingots}/{bill.Ingots}") &&
                    mission.Progress.Contains($"Condensatoare {bill.Capacitors}/{bill.Capacitors}"),
                    $"Resonator {i + 1} quotes all four funded materials");
                double matterBefore = finale.StoredMatter;
                await DashAt(finale.ResonatorPosition(i));
                Check(finale.CaptureState().resonators == i + 1 && finale.StoredMatter == matterBefore - bill.Matter,
                    $"Resonator {i + 1} installed and charged its matter exactly once");
            }
            save.SaveGame();
            Reload();
            Check(finale.CaptureState().resonators == 3 && !finale.Won, "Installed resonators persisted");
            Place(finale.ReactorPosition + new Vector3(-2.4f, 0, -7f));
            await Wait(1.25f);
            Capture("ancora-planetara");

            await DashAt(finale.SealPosition(1));
            Check(finale.CaptureState().seals == 0, "Dormant seal does not open");
            for (int i = 0; i < CoreExpedition.ResonatorCount; i++)
            {
                await DashAt(finale.SealPosition(i));
                Check(finale.CaptureState().seals == i + 1, "Only the illuminated seal opens");
            }
            Check(!finale.FragmentHome && !finale.Won, "Unlocking reactor starts shipment");
            float flightTime = finale.CaptureState().shipmentSeconds;
            save.SaveGame();
            Reload();
            Check(Mathf.Abs(finale.CaptureState().shipmentSeconds - flightTime) < .1f && !finale.Won,
                $"Shipment resumes at {flightTime:0.00}s, restored {finale.CaptureState().shipmentSeconds:0.00}s");
            Place(finale.SeedPosition + new Vector3(-2.5f, 0, -2f));
            double deadline = EditorApplication.timeSinceStartup + 32;
            while (finale.CaptureState().shipmentSeconds < 23.3f && EditorApplication.timeSinceStartup < deadline) await Task.Yield();
            Capture("poiana-fragment");
            while (!finale.FragmentHome && EditorApplication.timeSinceStartup < deadline) await Task.Yield();
            Check(finale.FragmentHome && !finale.Won, "Drone delivery unlocked seed without ending campaign early");

            await DashAt(finale.SeedPosition);
            Check(finale.Won && finale.CaptureState().victoryPromptPending, "Dash awakened the seed and saved the pending victory");
            Reload(); // Closing the game during the seed animation must preserve the reveal.
            await Wait(1.4f);
            Place(finale.SeedPosition + new Vector3(-2.5f, 0, -2f));
            await Wait(.9f);
            Capture("colos-renascut");
            double panelDeadline = EditorApplication.timeSinceStartup + 5;
            while (!CoreVictoryUI.IsOpen && EditorApplication.timeSinceStartup < panelDeadline) await Task.Yield();
            Check(CoreVictoryUI.IsOpen, "Victory panel appeared after growth");
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Enter));
            await Wait(.2f);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            Check(!CoreVictoryUI.IsOpen && !finale.CaptureState().victoryPromptPending, "Continuing acknowledges victory");
            Reload();
            Check(finale.Won && finale.FragmentHome && upgrades.gameWon && !finale.CaptureState().victoryPromptPending, "Victory reloaded without repeating the reveal");
            Check(economy.DepositToSilo(ResourceType.CoreMatter, 1, true) == 1, "Post-victory extraction continues");
            economy.AddCorporateShares(PrestigeManager.MinimumSharesForCoreAscension);
            Check(PrestigeManager.Instance.TryExecuteCoreAscension() && finale.Won && PlayerUpgrades.PiercingTier == 5 &&
                finale.DrillMaterialsReady && ExpeditionJournal.TryGetCurrent(out var postgame) &&
                postgame.Action.Contains("Cumpără Perforare T6"), "Ascension keeps victory and guides the return to the core");
            return "PASS: cumulative meteorite shipment, T6 purchase and legacy access, [6] travel, v7 stock, real ore drop, full foreign backpack, real receivers, payment guards, three sockets, seals, resumable shipment, seed, interrupted victory, dismissal, reload, postgame.";
        }
        finally
        {
            InputSystem.RemoveDevice(pad);
            InputSystem.RemoveDevice(keys);
            settings.editorInputBehaviorInPlayMode = previousFocus;
            settings.backgroundBehavior = previousBackground;
        }

        async Task DashAt(Vector3 destination)
        {
            Place(destination - Vector3.forward * 2.4f);
            await Wait(.25f);
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
            await Wait(.16f);
            InputSystem.QueueStateEvent(pad, new GamepadState());
            await Wait(1.22f);
        }

        void Place(Vector3 position)
        {
            body.position = new Vector3(position.x, body.position.y, position.z);
            body.rotation = Quaternion.identity;
            body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        void Reload()
        {
            typeof(SaveManager).GetField("_loaded", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(save, false);
            save.LoadIfAvailable(upgrades);
        }
    }

    private static void Check(bool success, string description)
    {
        if (!success) throw new InvalidOperationException("Failed: " + description);
    }

    private static async Task Wait(float seconds)
    {
        float finish = Time.unscaledTime + seconds;
        while (Application.isPlaying && Time.unscaledTime < finish) await Task.Yield();
        if (!Application.isPlaying) throw new InvalidOperationException("Play Mode stopped during finale.");
    }

    private static void Capture(string name)
    {
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../ConceptArt/Final/v01/Unity"));
        Directory.CreateDirectory(folder);
        var camera = Camera.main;
        var render = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        float originalAspect = camera.aspect;
        Texture2D texture = null;
        try
        {
            camera.aspect = 16f / 9;
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = render });
            RenderTexture.active = render;
            texture = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), texture.EncodeToPNG());
        }
        finally
        {
            camera.aspect = originalAspect;
            RenderTexture.active = previous;
            if (texture) Object.DestroyImmediate(texture);
            RenderTexture.ReleaseTemporary(render);
        }
    }
}
