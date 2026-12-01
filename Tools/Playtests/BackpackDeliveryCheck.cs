using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Pipeline: script run --file Tools/Playtests/BackpackDeliveryCheck.cs --entry BackpackDeliveryCheck.Run
public static class BackpackDeliveryCheck
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static FieldInfo Field(object o, string name) => o.GetType().GetField(name, Private);
    static object Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Private).Invoke(o, args);

    public static string Run()
    {
        const string key = "ForestPlaytest.SavePath";
        string original = SessionState.GetString(key, "");
        var save = SaveManager.Instance;
        var player = PlayerSuck.LocalInstance;
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !save || !player || string.IsNullOrEmpty(original) || player.currentCapacity != 0 ||
            Path.GetFullPath(save.SaveFilePath) != Path.GetFullPath(original) || Path.GetDirectoryName(Path.GetFullPath(original)) != folder)
            throw new InvalidOperationException("Open an isolated ForestPlaytest with an empty backpack.");
        var upgrades = Object.FindAnyObjectByType<PlayerUpgrades>();
        var depot = Object.FindAnyObjectByType<Base>();
        var relays = FieldRelayManager.Instance;
        var econ = EconomyManager.Instance;
        var forest = ForestExpedition.Instance;
        var body = player.GetComponent<Rigidbody>();
        var originalPosition = body.position;
        var originalRange = Field(depot, "_playerInRange").GetValue(depot);
        var flightTime = Field(depot, "_lootFlyDuration");
        object originalTime = flightTime.GetValue(depot);
        var flights = (IList)Field(depot, "_flyingLoot").GetValue(depot);
        if (flights.Count > 0) throw new InvalidOperationException("Wait for pending depot flights.");
        var bag = (Queue<PlayerSuck.CapturedStack>)Field(player, "_capturedQueue").GetValue(player);
        var checks = new List<string>();
        void Check(string name, bool pass)
        {
            if (!pass) throw new InvalidOperationException(name + $" (slots {bag.Count}, wood {econ.GetSiloAmount(ResourceType.Wood)}, copper {econ.CopperOre})");
            checks.Add(name);
        }
        void Stack(ResourceType type, double units = 1, int tier = 0, int prefab = -1) =>
            bag.Enqueue(new PlayerSuck.CapturedStack { ResourceType = type, StackAmount = units, CompressionTier = tier, PrefabId = prefab });
        PlayerSuck.CapturedStack Take(double space)
        {
            object[] args = {space, null};
            if (!(bool)Call(player, "TryTakeDelivery", args)) throw new InvalidOperationException("Missing delivery.");
            return (PlayerSuck.CapturedStack)args[1];
        }
        void Place(Vector3 at)
        {
            body.position = at; body.transform.position = at;
            Physics.SyncTransforms();
        }
        string scratch = Path.Combine(folder, "bag-check-" + Guid.NewGuid().ToString("N") + ".json");
        string snapshot = null;
        GameObject courier = null;
        Loot waitingLog = null;
        var local = typeof(PlayerSuck).GetProperty(nameof(PlayerSuck.LocalInstance), BindingFlags.Public | BindingFlags.Static);
        void Reload()
        {
            Field(save, "_loaded").SetValue(save, false);
            save.LoadIfAvailable(upgrades);
        }
        try
        {
            SessionState.SetString(key, scratch);
            save.SaveGame();
            snapshot = File.ReadAllText(scratch);
            forest.RestoreState(new ForestExpeditionState { stage = ForestStage.Copper, loggingCampBuilt = true });
            CopperExpedition.Instance.ResetProgress();
            upgrades.ApplySavedLevels(new List<SavedNodeLevel> {
                new SavedNodeLevel { id = (int)UpgradeType.PiercingTier, level = 1 },
                new SavedNodeLevel { id = (int)UpgradeType.InventorySpace, level = 120 },
                new SavedNodeLevel { id = (int)UpgradeType.FieldRelayCount, level = 1 } });
            Check("large bag unlocked", player.maxCapacity >= 600);
            foreach (ResourceType type in Enum.GetValues(typeof(ResourceType)))
                econ.TryConsumeResourceFromSilo(type, double.MaxValue);
            econ.RestoreCopper(0, 0);

            Stack(ResourceType.Wood, 3, 1, 21); Stack(ResourceType.Wood, 5, 1, 22);
            Stack(ResourceType.Wood, 8, 2, 21); Stack(ResourceType.Gold, 4); Stack(ResourceType.Wood, 2, 1, 21);
            for (int i = 0; i < 31; i++) Stack(ResourceType.Wood, 2, 1, 21);
            var group = Take(5);
            Check("partial bundle respects space, prefab and compression", group.ResourceType == ResourceType.Wood &&
                group.StackAmount == 5 && group.CompressionTier == 1 && group.PrefabId == 21 && bag.Count == 34);
            var tail = bag.ToArray();
            Check("unmatched stacks retain FIFO", tail[0].PrefabId == 22 && tail[1].CompressionTier == 2 && tail[2].ResourceType == ResourceType.Gold);
            group = Take(1);
            Check("one indivisible stack may exceed free space", group.StackAmount == 5 && bag.Count == 33);
            PlayerSuck.CapturedStack single;
            Check("single-take filtered API preserves the others", player.TryTakeOneLoot(out var returned, out single, ResourceType.Gold) &&
                single.StackAmount == 4 && bag.Peek().CompressionTier == 2);
            if (returned) returned.DespawnLoot();

            player.ClearCapturedItems();
            Stack(ResourceType.Wood, 5); Stack(ResourceType.Wood, 7);
            for (int i = 0; i < 600; i++) Stack(ResourceType.Copper, 2);
            econ.DepositToSilo(ResourceType.Wood, econ.MaxSiloCapacity - econ.TotalSiloStored);
            Call(depot, "BeginUnloading", player);
            flightTime.SetValue(depot, .00001f);
            Field(depot, "_depositTimer").SetValue(depot, 100f);
            Call(depot, "ProcessDraining");
            int visuals = flights.Count;
            Check("depot bundles 600 forge stacks through a full silo", bag.Count == 2 && visuals > 0 && visuals < 100);
            save.SaveGame();
            var inTransit = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(scratch));
            Check("atomic mid-flight snapshot separates packed and incoming cargo", inTransit.backpack.order.Length == 2 &&
                inTransit.incomingDepotUnits[(int)ResourceType.Copper] == 1200 && inTransit.copperOre == 0);
            Reload();
            Check("reloading during a flight clears its visual and completes the shipment", flights.Count == 0 && econ.CopperOre == 1200 &&
                bag.Count == 2 && bag.ToArray()[0].StackAmount == 5 && bag.ToArray()[1].StackAmount == 7);
            save.SaveGame();
            Reload();
            Call(depot, "ProcessFlyingLoot");
            Check("resaving and reloading cannot double-credit the shipment", econ.CopperOre == 1200 && flights.Count == 0);

            var camp = forest.CaptureState();
            camp.loggingTimber = 8;
            courier = new GameObject("Forestry delivery check");
            var drone = courier.AddComponent<HarvestDrone>();
            Field(drone, "_depot").SetValue(drone, depot);
            Field(drone, "_loggingTrip").SetValue(drone, camp);
            Field(drone, "_cargoAmount").SetValue(drone, 8d);
            econ.TryConsumeResourceFromSilo(ResourceType.Wood, 15);
            Check("forestry waits for the player's reserved space", !(bool)Call(drone, "TryUnloadCargo") && camp.loggingTimber == 8);
            econ.TryConsumeResourceFromSilo(ResourceType.Wood, 5);
            Check("forestry delivers once when both loads fit", (bool)Call(drone, "TryUnloadCargo") && camp.loggingTimber == 0 && forest.LoggingLoads == 1);

            player.ClearCapturedItems();
            Vector3 relay = ProceduralWorldRings.Instance.WorldCenter + Vector3.right * 246;
            relays.RestoreQuarryRelay(true, relay);
            Place(relay);
            flightTime.SetValue(depot, .6f);
            Stack(ResourceType.Wood, 20);
            for (int i = 0; i < 600; i++) Stack(ResourceType.Copper, .5);
            for (int tick = 0; tick < 40 && bag.Count != 0; tick++)
            {
                Field(relays, "_playerDrainTimer").SetValue(relays, 0f);
                Call(relays, "UpdateRelays");
            }
            Check("relay parcels leave the pack before being credited", bag.Count == 0 && flights.Count > 1 &&
                econ.CopperOre == 1200 && CopperExpedition.Instance.SurveyDelivered == 0);
            var firstParcel = (Loot)flights[0].GetType().GetField("Loot").GetValue(flights[0]);
            Vector3 departure = firstParcel.transform.position;
            Call(depot, "ProcessFlyingLoot");
            Check("the first illustrated backpack parcel moves toward the intake", firstParcel &&
                (firstParcel.transform.position - departure).sqrMagnitude > .0000001f && econ.CopperOre == 1200);
            save.SaveGame();
            Reload();
            Check("restoring 601 claimed slots credits ore and its gallery once", bag.Count == 0 && flights.Count == 0 && econ.CopperOre == 1500 &&
                CopperExpedition.Instance.SurveyDelivered == 300 && econ.TotalSiloStored >= econ.MaxSiloCapacity);
            save.SaveGame();
            Reload();
            Check("a second reload cannot duplicate relay deposits or gallery progress", econ.CopperOre == 1500 &&
                CopperExpedition.Instance.SurveyDelivered == 300);

            var node = Field(relays, "_quarryRelay").GetValue(relays);
            Loot LogAt(float distance, double units)
            {
                var location = relay + Vector3.right * distance + Vector3.up * .5f;
                var piece = Object.Instantiate(BaseMineable.DefaultLootPrefab, location, Quaternion.identity);
                piece.ConfigureStack(ResourceType.Wood, units, 0);
                foreach (var col in piece.GetComponentsInChildren<Collider>()) col.gameObject.layer = LayerMask.NameToLayer("Loot");
                Physics.SyncTransforms();
                return piece;
            }
            void Sweep() => Call(relays, "SweepGroundLootAround", node, 11.5f, econ);
            econ.TryConsumeResourceFromSilo(ResourceType.Wood, econ.TotalSiloStored - econ.MaxSiloCapacity + 6);
            double woodBefore = econ.GetSiloAmount(ResourceType.Wood);
            var log = LogAt(8, 7);
            Vector3 ground = log.transform.position;
            Sweep();
            waitingLog = LogAt(9, 1);
            Sweep();
            Check("a ground log is claimed once and reserves space against a second log", log.rigidbody.isKinematic &&
                !waitingLog.rigidbody.isKinematic && flights.Count == 1 && econ.GetSiloAmount(ResourceType.Wood) == woodBefore);
            Call(depot, "ProcessFlyingLoot");
            Vector3 intake = (Vector3)flights[0].GetType().GetField("IntakePosition").GetValue(flights[0]);
            var receiver = node.GetType().GetField("Intake").GetValue(node);
            Vector3 expected = receiver != null
                ? (Vector3)receiver.GetType().GetProperty("Mouth", Private).GetValue(receiver)
                : relay + Vector3.up * 2.35f;
            Check("the parcel targets the current receiver", Vector3.Distance(intake, expected) < .001f);
            Check("the original ground log is visibly airborne before reaching the relay", log && log.transform.position.y > ground.y &&
                Vector3.Distance(log.transform.position, intake) < Vector3.Distance(ground, intake) &&
                econ.GetSiloAmount(ResourceType.Wood) == woodBefore);
            for (int i = 0; i < 1200 && flights.Count > 0; i++) Call(depot, "ProcessFlyingLoot");
            Check("a compressed log lands whole and the blocked one stays collectible", flights.Count == 0 &&
                econ.GetSiloAmount(ResourceType.Wood) == woodBefore + 7 && !waitingLog.rigidbody.isKinematic);

            Stack(ResourceType.Gold, 4.5, 2, 55);
            for (int i = 0; i < 600; i++) Stack(ResourceType.Wood, 3.25, 1, -1);
            Stack(ResourceType.Gold, 4.5, 2, 55);
            upgrades.ApplySavedLevels(new List<SavedNodeLevel>());
            Call(player, "ForgetLocalPlayer");
            player.ClearCapturedItems();
            save.SaveGame();
            var held = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(scratch)).backpack;
            Check("teardown preserves 602 FIFO slots with two distinct stacks", held.order.Length == 602 && held.stacks.Length == 2);
            Reload();
            save.SaveGame();
            local.SetValue(null, player);
            Call(save, "RestoreDeferredBackpack", player);
            Check("late owner recovers overfull cargo, order and compression", player.currentCapacity == 602 && player.maxCapacity < 602 &&
                bag.Peek().PrefabId == 55 && bag.Peek().CompressionTier == 2 && bag.ToArray()[601].ResourceType == ResourceType.Gold &&
                player.GetCarriedUnits(ResourceType.Wood) == 1950 && player.GetCarriedUnits(ResourceType.Gold) == 9);
            player.ClearCapturedItems();
            Call(save, "RestoreDeferredBackpack", player);
            Check("deferred cargo applies once", player.currentCapacity == 0);
            Stack(ResourceType.Wood, 3);
            Call(player, "ForgetLocalPlayer");
            Call(save, "ClearDeferredCargo");
            local.SetValue(null, player);
            Call(save, "RestoreDeferredBackpack", player);
            Check("prestige reset cannot resurrect cargo from a pooled owner", player.currentCapacity == 0);
            var malformed = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(scratch));
            malformed.backpack.order = new[] { -1, 0, int.MaxValue, 1 };
            malformed.backpack.stacks[1].StackAmount = -1;
            File.WriteAllText(scratch, JsonUtility.ToJson(malformed));
            Reload();
            Check("malformed slot indices and amounts are ignored", bag.Count == 1 && player.GetCarriedUnits(ResourceType.Gold) == 4.5);
            malformed.version = 8; malformed.backpack = null; malformed.incomingDepotUnits = null;
            File.WriteAllText(scratch, JsonUtility.ToJson(malformed));
            Reload();
            Check("legacy save has empty inventory and unchanged industry", bag.Count == 0 && econ.CopperOre == 1500);
            return $"PASS · {visuals} illustrated depot parcels from 600 stacks · " + string.Join(" | ", checks);
        }
        finally
        {
            if (waitingLog) waitingLog.DespawnLoot();
            if (courier) Object.DestroyImmediate(courier);
            local.SetValue(null, player);
            depot.ClearFlyingLootForReset();
            player.ClearCapturedItems();
            if (snapshot != null)
            {
                File.WriteAllText(scratch, snapshot);
                Field(save, "_loaded").SetValue(save, false);
                save.LoadIfAvailable(upgrades);
            }
            Place(originalPosition);
            flightTime.SetValue(depot, originalTime);
            Field(depot, "_playerInRange").SetValue(depot, originalRange);
            SessionState.SetString(key, original);
            if (File.Exists(scratch)) File.Delete(scratch);
        }
    }
}
