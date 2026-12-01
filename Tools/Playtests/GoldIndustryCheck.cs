using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;

// Run in a fresh isolated Gold playtest with the Pipeline, using GoldIndustryCheck.Run.
public static class GoldIndustryCheck
{
    public static string Run()
    {
        var save = SaveManager.Instance;
        var econ = EconomyManager.Instance;
        var upgrades = UnityEngine.Object.FindAnyObjectByType<PlayerUpgrades>();
        const string slotKey = "ForestPlaytest.SavePath";
        string previous = SessionState.GetString(slotKey, "");
        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !save || !econ || !upgrades || !GoldExpedition.Instance ||
            string.IsNullOrEmpty(previous) || Path.GetFullPath(save.SaveFilePath) != Path.GetFullPath(previous) ||
            !directory.Equals(Path.GetDirectoryName(Path.GetFullPath(previous)), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Run in an isolated playtest slot.");

        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var loaded = typeof(SaveManager).GetField("_loaded", hidden);
        var simulate = typeof(EconomyManager).GetMethod("AdvanceGoldIndustry", hidden);
        string temporary = Path.Combine(directory, "gold-industry-" + Guid.NewGuid().ToString("N") + ".json");
        string snapshot = null;
        var checks = new List<string>();
        void Check(string name, bool pass)
        {
            if (!pass) throw new InvalidOperationException(name + $" (Au={econ.GoldOre}, ingots={econ.GoldIngots}, coils={econ.CopperCoils})");
            checks.Add(name);
        }
        void Load()
        {
            loaded.SetValue(save, false);
            save.LoadIfAvailable(upgrades);
        }
        void Write(GameSaveData data)
        {
            File.WriteAllText(temporary, JsonUtility.ToJson(data));
            Load();
        }
        void Advance(double seconds) => simulate.Invoke(econ, new object[] { seconds });
        GameSaveData Read() => JsonUtility.FromJson<GameSaveData>(File.ReadAllText(temporary));
        GameSaveData LegacySave(int piercing)
        {
            var data = new GameSaveData
            {
                version = 5,
                forestExpedition = new ForestExpeditionState { stage = ForestStage.Copper },
                copperExpedition = new CopperExpeditionState { goldUnlocked = true },
                quarryRelayBuilt = true,
                quarryRelayPosition = new SavedVector3 { z = 320 },
                upgradeLevels = new List<SavedNodeLevel>
                {
                    new SavedNodeLevel { id = (int)UpgradeType.PiercingTier, level = piercing },
                    new SavedNodeLevel { id = (int)UpgradeType.DroneCount, level = 1 }
                }
            };
            data.siloAmounts[(int)ResourceType.Gold] = 6;
            return data;
        }

        try
        {
            SessionState.SetString(slotKey, temporary);
            save.SaveGame();
            snapshot = File.ReadAllText(temporary);
            var midway = LegacySave(0);
            midway.forestExpedition = new ForestExpeditionState
            {
                stage = ForestStage.Repaired, severedRoots = 1, resinCollected = 20, targetDamage = 10
            };
            midway.copperExpedition = null;
            midway.quarryRelayBuilt = false;
            Write(midway);
            var forest = ForestExpedition.Instance;
            Check("v5 partial forest keeps root, resin, and owned pilot before building its saw",
                forest.Stage == ForestStage.Repaired && forest.SeveredRoots == 1 && forest.ResinCollected == 20 &&
                !forest.LoggingCampBuilt && PlayerUpgrades.DroneCount == 1 && !CopperExpedition.Instance.GoldUnlocked);
            Write(LegacySave(2));
            Check("v5 inventory routes existing gold to the mint exactly once", econ.GoldOre == 6 &&
                econ.GetSiloAmount(ResourceType.Gold) == 0 && !econ.CopperExtractorBuilt && !GoldExpedition.Instance.CrystalUnlocked);
            Check("cleared v5 forest commissions the saw with its existing workforce", forest.LoggingCampBuilt &&
                forest.LoggingLoads == ForestExpedition.LoggingLoadsRequired && PlayerUpgrades.DroneCount == 1 &&
                DroneFleetManager.ForestryDroneCount == 1);
            Advance(2.5);
            var relays = FieldRelayManager.Instance;
            var goldSite = GoldExpedition.Instance.GoldEntryPosition + Vector3.forward * 16;
            Check("construction waits for the first actual ingot", !relays.TryDeployGoldRelay(goldSite) && econ.GoldOre == 6);
            save.SaveGame();
            var data = Read();
            data.lastSaveUnixSeconds = 0;
            Write(data);
            Advance(.5);
            Check("mint resumes its fractional cycle", econ.GoldIngots == 1 && econ.GoldOre == 0);
            Check("gold relay reserves the first ingot once", relays.TryDeployGoldRelay(goldSite) && !relays.TryDeployGoldRelay(goldSite) &&
                !econ.CopperExtractorBuilt && econ.GoldIngots == 0);
            var build = typeof(FieldRelayManager).GetMethod("AdvanceConstruction", hidden);
            build.Invoke(relays, new object[] { FieldRelayManager.BuildSeconds });
            Check("finishing gold relay also commissions the extractor", econ.CopperExtractorBuilt && relays.GoldRelayPosition == goldSite);
            var chapter = GoldExpedition.Instance;
            Check("first conductor quotes its current material bill to the player",
                chapter.NextIngotCost == 270 && chapter.NextCoilCost == 75 &&
                ExpeditionJournal.TryGetCurrent(out var firstBill) && firstBill.Progress.Contains("/270 lingouri") &&
                firstBill.Progress.Contains("/75 bobine"));

            Advance(7.5);
            save.SaveGame();
            data = Read();
            data.lastSaveUnixSeconds = 0;
            Write(data);
            Advance(.5);
            Check("extractor preserves partial ore between sessions", econ.CopperCoils == 1 && econ.CopperExtractorLifetimeCoils == 1);
            Check("industrial input bypasses a full wood silo", econ.DepositToSilo(ResourceType.Wood, econ.MaxSiloCapacity) > 0 &&
                econ.IsSiloFull && econ.DepositToSilo(ResourceType.Gold, 60) == 60 &&
                econ.GoldOre == 60 && econ.GetSiloAmount(ResourceType.Gold) == 0);

            save.SaveGame();
            data = Read();
            data.lastSaveUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 120;
            Write(data);
            Check("two minutes offline mint 10 ingots and add 15 coils", econ.GoldIngots == 10 && econ.GoldOre == 0 &&
                econ.CopperCoils == 16 && econ.CopperExtractorLifetimeCoils == 16);
            Check("the owned forestry drone stays at wood", DroneFleetManager.HasForestryDrone &&
                DroneFleetManager.GetWorkRing(0).ResourceType == ResourceType.Wood && econ.TotalItemsShredded > BigDouble.Zero);
            save.LoadIfAvailable(upgrades);
            Check("a second loading callback cannot duplicate offline production", econ.CopperCoils == 16 && econ.GoldIngots == 10);
            Check("two-material bills are atomic", !econ.TrySpendGoldMaterials(11, 3) && !econ.TrySpendGoldMaterials(1, 17) &&
                econ.CopperCoils == 16 && econ.GoldIngots == 10 && econ.TrySpendGoldMaterials(7, 9) &&
                econ.CopperCoils == 7 && econ.GoldIngots == 3);
            econ.ResetRunForPrestige();
            upgrades.ResetAllLevels();
            Check("prestige preserves owned forestry workforce, gold access and extractor stocks", forest.LoggingCampBuilt &&
                PlayerUpgrades.DroneCount == 1 && PlayerUpgrades.PiercingTier == 3 &&
                econ.CopperExtractorBuilt && econ.CopperCoils == 7 && econ.GoldIngots == 3);

            econ.DepositToSilo(ResourceType.Gold, 600);
            Advance(1.5);
            Check("single press is halfway through a three-second cast", econ.GoldMintPresses == 1 && econ.GoldIngots == 3);
            GoldExpedition.Instance.RestoreState(new GoldExpeditionState { installedConductors = 1 });
            Advance(.74);
            Check("powering a second press preserves the unfinished ingot", econ.GoldMintPresses == 2 && econ.GoldIngots == 3);
            Advance(.02);
            Check("remaining half of the cast finishes in three quarters of a second", econ.GoldIngots == 4 && econ.GoldOre == 594);
            save.SaveGame();
            data = Read();
            data.lastSaveUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 30;
            Write(data);
            Check("first conductor powers two presses after reload and while offline",
                econ.GoldMintPresses == 2 && econ.GoldIngots == 24 && econ.GoldOre == 474);
            Check("restored first conductor stays installed and only the second bill remains",
                chapter.InstalledConductors == 1 && chapter.NextIngotCost == 1600 && chapter.NextCoilCost == 195 &&
                ExpeditionJournal.TryGetCurrent(out var secondBill) && secondBill.Progress.Contains("/1600 lingouri") &&
                secondBill.Progress.Contains("/195 bobine"));

            data = LegacySave(3);
            data.quarryRelayBuilt = false;
            data.lastSaveUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 120;
            Write(data);
            Check("advanced v5 profile retains crystal access", GoldExpedition.Instance.CrystalUnlocked && PlayerUpgrades.PiercingTier >= 4);
            Check("advanced v5 quarry restores its extractor without retroactive coils", FieldRelayManager.Instance.QuarryRelayBuilt &&
                econ.CopperExtractorBuilt && econ.CopperExtractorLifetimeCoils == 0);
            Check("newly grandfathered saw has no retroactive production", forest.LoggingCampBuilt && forest.CaptureState().loggingTimber == 0);
            Check("crystal restores gold sale routing", !EconomyManager.BypassesSilo(ResourceType.Gold) && econ.GoldOre == 0);
            save.ResetSaveData(upgrades);
            Check("full reset removes the rig and all gold stock", !econ.CopperExtractorBuilt && econ.CopperExtractorLifetimeCoils == 0 &&
                econ.GoldOre == 0 && econ.GoldIngots == 0 && !GoldExpedition.Instance.CrystalUnlocked);
            return $"PASS ({checks.Count}): " + string.Join(" | ", checks);
        }
        finally
        {
            if (snapshot != null)
            {
                File.WriteAllText(temporary, snapshot);
                Load();
            }
            SessionState.SetString(slotKey, previous);
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
