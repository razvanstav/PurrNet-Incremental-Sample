using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CopperCraftCheck
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    const string Key = "ForestPlaytest.SavePath";
    static object Call(object o, string name, params object[] args) =>
        o.GetType().GetMethod(name, Private).Invoke(o, args);
    static FieldInfo Field(object o, string name) => o.GetType().GetField(name, Private);

    public static string Run()
    {
        var save = SaveManager.Instance;
        var player = PlayerSuck.LocalInstance;
        var upgrades = Object.FindAnyObjectByType<PlayerUpgrades>();
        if (!Application.isPlaying || !player || !save || !upgrades) throw new InvalidOperationException("Needs a spawned player in GameScene.");
        string original = SessionState.GetString(Key, "");
        var directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (string.IsNullOrEmpty(original) || !string.Equals(Path.GetDirectoryName(Path.GetFullPath(save.SaveFilePath)), directory, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(Path.GetFullPath(original), Path.GetFullPath(save.SaveFilePath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Open an isolated ForestPlaytest slot first.");
        string scratch = Path.Combine(directory, "craft-check-" + Guid.NewGuid().ToString("N") + ".json");
        var econ = EconomyManager.Instance;
        var furnace = AlloyRefineryController.Instance;
        var relays = FieldRelayManager.Instance;
        var depot = Object.FindAnyObjectByType<Base>();
        var home = ProceduralWorldRings.Instance.WorldCenter;
        var bag = (Queue<PlayerSuck.CapturedStack>)Field(player, "_capturedQueue").GetValue(player);
        var initialBag = bag.ToArray();
        var body = player.GetComponent<Rigidbody>();
        var position = body.position;
        var initialFlyTime = Field(depot, "_lootFlyDuration").GetValue(depot);
        var initialRange = Field(depot, "_playerInRange").GetValue(depot);
        string snapshot = null;
        var passed = new List<string>();
        void Check(string name, bool pass)
        {
            if (!pass) throw new InvalidOperationException("Failed " + name + $" (ore={econ.CopperOre}, coils={econ.CopperCoils}, bag={player.currentCapacity}, silo={econ.TotalSiloStored}/{econ.MaxSiloCapacity})");
            passed.Add(name);
        }
        void Reload()
        {
            Field(save, "_loaded").SetValue(save, false);
            save.LoadIfAvailable(upgrades);
        }
        void Stack(ResourceType material, int amount)
        {
            bag.Enqueue(new PlayerSuck.CapturedStack { ResourceType = material, StackAmount = amount, PrefabId = -1 });
        }
        Loot Drop(Vector3 at, int amount)
        {
            var l = Object.Instantiate(BaseMineable.DefaultLootPrefab, at, Quaternion.identity);
            l.ConfigureStack(ResourceType.Copper, amount, 0);
            l.gameObject.layer = LayerMask.NameToLayer("Loot");
            foreach (var col in l.GetComponentsInChildren<Collider>()) col.gameObject.layer = l.gameObject.layer;
            if (l.rigidbody) { l.rigidbody.isKinematic = false; l.rigidbody.position = at; }
            Physics.SyncTransforms();
            return l;
        }
        void UnloadAt(Vector3 destination)
        {
            body.position = destination;
            player.transform.position = destination;
            Physics.SyncTransforms();
            Field(relays, "_playerDrainTimer").SetValue(relays, 0f);
            Call(relays, "UpdateRelays");
        }
        void CollectLooseAtQuarry(int amount)
        {
            Drop(relays.QuarryRelayPosition + Vector3.forward, amount);
            Call(relays, "SweepGroundLootAround", Field(relays, "_quarryRelay").GetValue(relays), 11.5f, econ);
        }
        try
        {
            SessionState.SetString(Key, scratch);
            save.SaveGame();
            snapshot = File.ReadAllText(scratch);
            var old = new GameSaveData { version = 4, forestExpedition = new ForestExpeditionState { stage = ForestStage.Copper } };
            old.siloAmounts = new double[ResourceCatalog.ResourceCount];
            old.siloAmounts[(int)ResourceType.Copper] = 7;
            old.upgradeLevels = new List<SavedNodeLevel> { new SavedNodeLevel { id = (int)UpgradeType.PiercingTier, level = 1 },
                new SavedNodeLevel { id = (int)UpgradeType.FieldRelayCount, level = 1 } };
            File.WriteAllText(scratch, JsonUtility.ToJson(old));
            Reload();
            Check("v4 silo ore recovered once", econ.CopperOre == 7 && econ.GetSiloAmount(ResourceType.Copper) == 0);
            econ.DepositToSilo(ResourceType.Wood, econ.MaxSiloCapacity);
            bag.Clear();
            Stack(ResourceType.Wood, 3); Stack(ResourceType.Copper, 9); Stack(ResourceType.Wood, 5);
            Call(depot, "BeginUnloading", player);
            Field(depot, "_lootFlyDuration").SetValue(depot, 0.00001f);
            Field(depot, "_depositTimer").SetValue(depot, 2f);
            Call(depot, "ProcessDraining");
            Call(depot, "ProcessFlyingLoot");
            Check("full depot sends copper ahead of wood, preserving wood queue order", econ.CopperOre == 16 &&
                bag.Count == 2 && bag.ToArray()[0].StackAmount == 3 && bag.ToArray()[1].StackAmount == 5 && econ.IsSiloFull);
            double cr = econ.Credits.ToDouble();
            Field(furnace, "_smeltTimer").SetValue(furnace, furnace.SmeltIntervalSeconds);
            Call(furnace, "Update");
            Check("unresearched forge: 8 ore, 1 stored coil, no credit payout", econ.CopperOre == 8 && econ.CopperCoils == 1 && econ.Credits.ToDouble() == cr);
            var q = home + Vector3.right * 200;
            Check("cannot construct with one coil", !relays.TryDeployQuarryRelay(q) && econ.CopperCoils == 1);
            var looseAtHome = Drop(home, 16);
            Call(depot, "OnTriggerEnter", looseAtHome.GetComponentInChildren<Collider>());
            Call(depot, "ProcessFlyingLoot");
            Check("full depot accepts loose copper", econ.CopperOre == 24);
            furnace.ProcessOfflineCopper(furnace.SmeltIntervalSeconds * 3d + .001);
            Check("offline forging also conserves input", econ.CopperOre == 0 && econ.CopperCoils == 4 && econ.Credits.ToDouble() == cr);
            relays.LoadSavedPositions(new List<SavedVector3> { new SavedVector3 { x = home.x + 23, z = home.z } });
            Check("build and move leaves paid relay intact", relays.TryDeployQuarryRelay(q) &&
                relays.TryDeployQuarryRelay(q + Vector3.forward * 10) && relays.ActiveRelayCount == 1 && econ.CopperCoils == 1);
            q = relays.QuarryRelayPosition;
            body.position = q; player.transform.position = q; Physics.SyncTransforms();
            Stack(ResourceType.Copper, 6);
            var loose = Drop(q + Vector3.right, 10);
            loose.gameObject.AddComponent<SphereCollider>().radius = .5f;
            var node = Field(relays, "_quarryRelay").GetValue(relays);
            Call(relays, "SweepGroundLootAround", node, 11.5f, econ);
            Call(relays, "SweepGroundLootAround", node, 11.5f, econ);
            Check("relay receives loose copper exactly once across two colliders and two sweeps", econ.CopperOre == 10);
            Field(relays, "_playerDrainTimer").SetValue(relays, 0f);
            Call(relays, "UpdateRelays");
            Check("full silo: mixed backpack unloads copper through relay", econ.CopperOre == 16 && bag.Count == 2 &&
                bag.ToArray()[0].StackAmount == 3 && bag.ToArray()[1].StackAmount == 5);
            save.SaveGame();
            econ.RestoreCopper(0, 0); relays.RestoreQuarryRelay(false, Vector3.zero);
            Reload();
            Check("save restores forge and dedicated/ordinary relay separately", econ.CopperOre == 16 && econ.CopperCoils == 1 &&
                relays.QuarryRelayBuilt && relays.QuarryRelayPosition == q && relays.ActiveRelayCount == 1);
            var quarry = CopperExpedition.Instance;
            string beforeSurvey = File.ReadAllText(scratch);
            var far = home + Vector3.right * 315f;
            var middle = home + Vector3.right * 235f;
            bag.Clear();
            relays.TryDeployQuarryRelay(far);
            CollectLooseAtQuarry(7);
            relays.LoadSavedPositions(new List<SavedVector3> { new SavedVector3 { x = middle.x, z = middle.z } });
            Stack(ResourceType.Copper, 5);
            UnloadAt(middle);
            Check("an early outer shipment and a paid field relay in the middle zone both forge without advancing the survey",
                econ.CopperOre == 28 && quarry.SurveyStage == 0 && quarry.SurveyDelivered == 0 &&
                (float)Field(furnace, "_deliveryBoostSeconds").GetValue(furnace) == 0f);
            relays.TryDeployQuarryRelay(home + Vector3.right * 234.8f);
            CollectLooseAtQuarry(3);
            Check("middle zone starts at 235m", econ.CopperOre == 31 && quarry.SurveyDelivered == 0);
            relays.TryDeployQuarryRelay(middle);
            econ.TryConsumeResourceFromSilo(ResourceType.Wood, 8);
            Stack(ResourceType.Wood, 8);
            UnloadAt(middle);
            Check("wood accepted by a correctly positioned quarry does not count", econ.IsSiloFull && quarry.SurveyDelivered == 0);
            Stack(ResourceType.Copper, 10);
            UnloadAt(middle);
            int firstQuota = CopperExpedition.FirstSurveyQuota;
            int secondQuota = CopperExpedition.SecondSurveyQuota;
            Check("mixed infrastructure: a backpack shipment at 235m counts even at full silo",
                econ.CopperOre == 41 && quarry.SurveyQuota == firstQuota && quarry.SurveyDelivered == 10 &&
                Mathf.Approximately((float)Field(furnace, "_deliveryBoostSeconds").GetValue(furnace), .375f));
            var hud = Object.FindAnyObjectByType<RuntimeHUDBuilder>();
            var radar = TacticalRadarUI.Instance;
            Call(hud, "RefreshForestObjective");
            var objectiveLabel = (TMPro.TMP_Text)Field(hud, "_forestObjectiveText").GetValue(hud);
            Check("HUD shows the partial shipment", objectiveLabel.text.Contains($"10/{firstQuota} Cu"));
            save.SaveGame();
            quarry.ResetProgress();
            Reload();
            Check("mid-survey save restores the current zone, partial delivery and quarry position",
                quarry.SurveyStage == 0 && quarry.SurveyDelivered == 10 && relays.QuarryRelayPosition == middle);
            relays.TryDeployQuarryRelay(home + Vector3.right * 314.8f);
            CollectLooseAtQuarry(firstQuota - 10 + 2);
            double afterFirst = 41 + firstQuota - 10 + 2;
            Check("middle quota closes without carrying its 2 excess across; every ore still reaches the furnace",
                econ.CopperOre == afterFirst && quarry.SurveyStage == 1 && quarry.SurveyQuota == secondQuota && quarry.SurveyDelivered == 0);
            Call(hud, "RefreshForestObjective");
            Call(radar, "RefreshRadarBlips");
            var marker = (RectTransform)Field(radar, "_forestObjectiveBlip").GetValue(radar);
            Check("HUD shows the second shipment and radar marks a destination in the outer zone",
                objectiveLabel.text.Contains($"0/{secondQuota} Cu") && quarry.TryGetObjectivePosition(out var target) &&
                quarry.IsSurveyZone(target) && marker.gameObject.activeSelf);
            CollectLooseAtQuarry(7);
            Check("314.8m cannot advance the second survey", econ.CopperOre == afterFirst + 7 && quarry.SurveyDelivered == 0);
            relays.TryDeployQuarryRelay(far);
            Stack(ResourceType.Copper, 40);
            UnloadAt(far);
            Check("315m starts the second survey", econ.CopperOre == afterFirst + 47 && quarry.SurveyStage == 1 && quarry.SurveyDelivered == 40);
            CollectLooseAtQuarry(secondQuota - 40);
            save.SaveGame();
            quarry.ResetProgress();
            Reload();
            Check("deep quota arriving by bag and sweep completes both surveys across reload",
                econ.CopperOre == afterFirst + 7 + secondQuota && quarry.SurveyStage == 2 && quarry.SurveyDelivered == 0);
            Check("forge upgrades require enough coils and the dedicated relay", !relays.TryUpgradeQuarryForge(far) && econ.CopperForgeTier == 0);
            econ.RestoreCopper(256, 200);
            Check("remote upgrade attempt leaves stock intact", !relays.TryUpgradeQuarryForge(far + Vector3.right * 6.1f) &&
                econ.CopperForgeTier == 0 && econ.CopperCoils == 200);
            Check("first module costs 40 coils and doubles base batch", econ.NextCopperForgeCost == 40 &&
                relays.TryUpgradeQuarryForge(far) && econ.CopperCoils == 160 && econ.CopperForgeTier == 1 && furnace.CopperCoilsPerCycle == 2);
            Check("second module costs 160 coils, triples the batch, and has no further charge", econ.NextCopperForgeCost == 160 &&
                relays.TryUpgradeQuarryForge(far) && econ.CopperCoils == 0 && econ.CopperForgeTier == 2 && econ.NextCopperForgeCost == 0 &&
                furnace.CopperCoilsPerCycle == 3 && !relays.TryUpgradeQuarryForge(far));
            CollectLooseAtQuarry(200);
            float boosted = (float)Field(furnace, "_deliveryBoostSeconds").GetValue(furnace);
            Check("connected active deliveries bank at most one bonus cycle", Mathf.Approximately(boosted, furnace.SmeltIntervalSeconds));
            Call(furnace, "Update");
            Check("active smelting gains up to 40 percent over elapsed time",
                Mathf.Abs((float)Field(furnace, "_smeltTimer").GetValue(furnace) - Time.deltaTime * 1.4f) < .001f);
            Field(furnace, "_smeltTimer").SetValue(furnace, furnace.SmeltIntervalSeconds);
            Call(furnace, "Update");
            furnace.ProcessOfflineCopper(furnace.SmeltIntervalSeconds + .001f);
            Check("fully upgraded live and offline smelts each use 24 ore for 3 coils",
                econ.CopperCoils == 6 && econ.CopperOre == 408);
            save.SaveGame();
            econ.RestoreCopper(0, 0);
            Reload();
            Check("both installed forge modules and stock survive reload", econ.CopperForgeTier == 2 &&
                econ.CopperCoils == 6 && econ.CopperOre == 408);

            var impact = upgrades.GetDefinition(UpgradeType.Damage);
            int ImpactPrice(int level, double surcharge) =>
                (new BigDouble(impact.costBase) * BigDouble.Pow(impact.costMult, level) * surcharge).Ceiling().ToIntSafe();
            void CheckImpactPrice(int level, double multiplier)
            {
                int expected = ImpactPrice(level, multiplier);
                int actual = impact.GetCost(level);
                Check($"impact level {level} in copper, {actual} Cr quoted, {expected} expected", actual == expected);
            }
            CheckImpactPrice(7, 1);
            CheckImpactPrice(8, 3);
            CheckImpactPrice(9, 3 * 1.18);
            CheckImpactPrice(21, 3 * Math.Pow(1.18, 10));
            var shock = upgrades.GetDefinition(UpgradeType.ShockwaveRadius);
            int bulkCost = 0;
            for (int i = 0; i < 5; i++) bulkCost += shock.GetCost(i);
            econ.AddCredits(new BigDouble(100000));
            var budget = econ.Credits;
            upgrades.TryPurchaseUpgrade(shock.upgradeType, 5);
            Check("five-level field purchase crossing the surcharge bills the quoted cumulative price",
                upgrades.GetLevel(shock.upgradeType) == 5 && (budget - econ.Credits).ToIntSafe() == bulkCost);
            File.WriteAllText(scratch, beforeSurvey);
            Reload();
            CopperExpedition.Instance.RestoreState(new CopperExpeditionState { goldUnlocked = true });
            Check("gold re-enables normal copper capacity", !EconomyManager.RoutesToCopperForge(ResourceType.Copper) &&
                econ.DepositToSilo(ResourceType.Copper, 4) == 0 && econ.CopperOre == 16);
            Check("gold preserves the new credit price curve and closes copper-only construction",
                impact.GetCost(9) == ImpactPrice(9, 3 * 1.18) && !relays.TryUpgradeQuarryForge(q));
            econ.TryConsumeResourceFromSilo(ResourceType.Wood, 10);
            Call(econ, "ReturnSurplusCopperToSilo");
            Check("old surplus releases within capacity only", econ.CopperOre == 6 && econ.GetSiloAmount(ResourceType.Copper) == 10 &&
                econ.IsSiloFull && econ.CopperCoils == 1);
            double beforeSale = econ.Credits.ToDouble();
            econ.ConsumeAndShredOffline(5, 1, 0, 1, out var sale);
            Check("surplus copper pays credits in gold", sale > BigDouble.Zero && econ.Credits.ToDouble() > beforeSale &&
                econ.GetSiloAmount(ResourceType.Copper) == 5 && relays.TryDeployQuarryRelay(q));
            // Return to the fresh quarry checkpoint before exercising the real prestige action.
            File.WriteAllText(scratch, JsonUtility.ToJson(new GameSaveData {
                version = 5, forestExpedition = new ForestExpeditionState { stage = ForestStage.Copper },
                copperOre = 16, copperCoils = 1, copperForgeTier = 2, quarryRelayBuilt = true,
                quarryRelayPosition = new SavedVector3 {x = q.x, z = q.z}
            }));
            Reload();
            econ.AddCredits(new BigDouble(10000000), true);
            Check("prestige preserves the quarry construction", PrestigeManager.Instance.TryExecuteFranchisePrestige() &&
                relays.QuarryRelayBuilt && relays.ActiveRelayCount == 0 && econ.CopperOre == 16 && econ.CopperCoils == 1 && econ.CopperForgeTier == 2);
            save.ResetSaveData(upgrades);
            Check("hard reset clears copper infrastructure", !relays.QuarryRelayBuilt && relays.ActiveRelayCount == 0 &&
                econ.CopperOre == 0 && econ.CopperCoils == 0 && econ.CopperForgeTier == 0 && !ForestExpedition.Instance.CopperUnlocked &&
                impact.GetCost(9) == ImpactPrice(9, 1));
            return "PASS (" + passed.Count + "): " + string.Join(" | ", passed);
        }
        finally
        {
            if (snapshot != null)
            {
                File.WriteAllText(scratch, snapshot);
                Reload();
            }
            bag.Clear();
            foreach (var item in initialBag) bag.Enqueue(item);
            body.position = position; player.transform.position = position;
            Field(depot, "_lootFlyDuration").SetValue(depot, initialFlyTime);
            Field(depot, "_playerInRange").SetValue(depot, initialRange);
            SessionState.SetString(Key, original);
            if (File.Exists(scratch)) File.Delete(scratch);
        }
    }
}
