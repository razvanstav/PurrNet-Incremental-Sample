using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;

// Run synchronously inside an isolated Crystal Caverns checkpoint.
public static class CrystalIndustryCheck
{
    public static string Run()
    {
        const string slotKey = "ForestPlaytest.SavePath";
        string original = SessionState.GetString(slotKey, "");
        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        var save = SaveManager.Instance;
        var econ = EconomyManager.Instance;
        var chapter = CrystalExpedition.Instance;
        var relays = FieldRelayManager.Instance;
        var upgrades = UnityEngine.Object.FindAnyObjectByType<PlayerUpgrades>();
        if (!Application.isPlaying || !save || !econ || !chapter || !upgrades || !relays || string.IsNullOrEmpty(original) ||
            Path.GetFullPath(original) != Path.GetFullPath(save.SaveFilePath) ||
            !directory.Equals(Path.GetDirectoryName(Path.GetFullPath(original)), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Open an isolated crystal playtest first.");

        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var loaded = typeof(SaveManager).GetField("_loaded", hidden);
        var simulate = typeof(EconomyManager).GetMethod("AdvanceCrystalIndustry", hidden);
        string slot = Path.Combine(directory, "crystal-check-" + Guid.NewGuid().ToString("N") + ".json");
        string backup = null;
        var passed = new List<string>();
        void Check(string name, bool pass)
        {
            if (!pass) throw new InvalidOperationException($"{name}: ore={econ.CrystalOre}, caps={econ.PhotonicCapacitors}, ingots={econ.GoldIngots}, towers={chapter.InstalledTowers}");
            passed.Add(name);
        }
        void Advance(double seconds) => simulate.Invoke(econ, new object[] { seconds });
        void Load(string json)
        {
            File.WriteAllText(slot, json);
            loaded.SetValue(save, false);
            save.LoadIfAvailable(upgrades);
        }
        GameSaveData Snapshot()
        {
            save.SaveGame();
            var data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(slot));
            data.lastSaveUnixSeconds = 0;
            return data;
        }
        try
        {
            SessionState.SetString(slotKey, slot);
            var checkpoint = Snapshot();
            backup = JsonUtility.ToJson(checkpoint);
            if (!GoldExpedition.Instance.CrystalUnlocked || chapter.MeteoriteUnlocked || econ.GoldDrillBuilt)
                throw new InvalidOperationException("Start with the fresh post-Obelisk checkpoint.");
            Vector3 entry = chapter.CrystalEntryPosition;
            Check("meteorite frontier and shop locked", PlayerUpgrades.PiercingTier == 4 &&
                upgrades.GetExpeditionLock(UpgradeType.PiercingTier) != null && BiomeRingCatalog.AccessibleRadius == 1080f);
            Check("cannot commission an unpaid drill", !relays.TryDeployCrystalRelay(entry));
            econ.DepositToSilo(ResourceType.Wood, econ.MaxSiloCapacity);
            Check("crystal bypasses full wood silo", econ.IsSiloFull && econ.DepositToSilo(ResourceType.Crystal, 5) == 5 &&
                econ.CrystalOre == 5 && econ.GetSiloAmount(ResourceType.Crystal) == 0);
            Advance(2.5);
            Load(JsonUtility.ToJson(Snapshot()));
            Check("unfinished charge survives reload", econ.PhotonicCapacitors == 0 && !relays.TryDeployCrystalRelay(entry));
            Advance(.5);
            Check("one full charge costs five crystal", econ.PhotonicCapacitors == 1 && econ.CrystalOre == 0);
            Check("cannot deploy at home", !relays.TryDeployCrystalRelay(Vector3.zero) && econ.PhotonicCapacitors == 1);
            var build = typeof(FieldRelayManager).GetMethod("AdvanceConstruction", hidden);
            Check("first charge is committed while the drill is still off", relays.TryDeployCrystalRelay(entry) &&
                !econ.GoldDrillBuilt && econ.PhotonicCapacitors == 0 && !relays.TryDeployCrystalRelay(entry));
            build.Invoke(relays, new object[] { FieldRelayManager.BuildSeconds });
            Check("completed relay commissions the drill", econ.GoldDrillBuilt && !relays.IsBuilding);
            Vector3 moved = entry + Vector3.forward * 24;
            Check("redeployment keeps the old station active", relays.TryDeployCrystalRelay(moved) && relays.CrystalRelayPosition == entry);
            build.Invoke(relays, new object[] { 1f });
            Load(JsonUtility.ToJson(Snapshot()));
            build.Invoke(relays, new object[] { FieldRelayManager.RelocationSeconds - 1f });
            Check("saved relocation finishes in the remaining time without another bill", !relays.IsBuilding &&
                Vector3.Distance(moved, relays.CrystalRelayPosition) < 1 && econ.PhotonicCapacitors == 0);
            int startingGold = econ.GoldIngots;
            Advance(7.5);
            Load(JsonUtility.ToJson(Snapshot()));
            Advance(.5);
            Check("drill and relay resume in place, cycle counted once", econ.GoldIngots == startingGold + 1 &&
                econ.GoldDrillLifetimeIngots == 1 && Vector3.Distance(moved, relays.CrystalRelayPosition) < 1);
            Check("two-resource bill cannot partially charge", !econ.TrySpendCrystalMaterials(1, 1) && econ.GoldIngots == startingGold + 1);
            var state = chapter.CaptureState();
            Check("first tower quotes the current capacitor and ingot bill",
                chapter.NextCapacitorCost == 135 && chapter.NextIngotCost == 42 &&
                ExpeditionJournal.TryGetCurrent(out var firstBill) && firstBill.Progress.Contains("/135 condensatoare") &&
                firstBill.Progress.Contains("/42 lingouri"));
            state.installedTowers = 1;
            chapter.RestoreState(state);
            Advance(24);
            Check("three pulses mine six crystals, last pulse cannot be refined early", econ.CrystalOre == 6 && econ.PhotonicCapacitors == 0);
            Advance(3);
            Check("laser ore produces spendable capacitor", econ.CrystalOre == 1 && econ.PhotonicCapacitors == 1 &&
                econ.TrySpendCrystalMaterials(1, 1) && econ.PhotonicCapacitors == 0);
            var partial = Snapshot();
            int goldBefore = econ.GoldIngots;
            int coilsBefore = econ.CopperCoils;
            partial.lastSaveUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 120;
            Load(JsonUtility.ToJson(partial));
            Check("offline drill, excavator, laser and press work simultaneously", econ.GoldIngots == goldBefore + 15 &&
                econ.CopperCoils == coilsBefore + 15 && econ.PhotonicCapacitors == 6 && econ.CrystalOre == 1);
            Check("restored tower retains its construction and exposes the second bill",
                chapter.InstalledTowers == 1 && chapter.NextCapacitorCost == 410 && chapter.NextIngotCost == 115);
            save.LoadIfAvailable(upgrades);
            Check("offline payout granted once", econ.GoldIngots == goldBefore + 15 && econ.PhotonicCapacitors == 6);
            econ.ResetRunForPrestige();
            upgrades.ResetAllLevels();
            Check("prestige retains industrial progression", econ.GoldDrillBuilt && chapter.InstalledTowers == 1 &&
                econ.PhotonicCapacitors == 6 && PlayerUpgrades.PiercingTier == 4);
            econ.DepositToSilo(ResourceType.Crystal, 10);
            int beforeLens = econ.PhotonicCapacitors;
            Advance(1.5);
            chapter.RestoreState(new CrystalExpeditionState { installedTowers = 2 });
            Check("focused press exposes the final tower's two-part bill",
                chapter.NextCapacitorCost == 1350 && chapter.NextIngotCost == 225 &&
                ExpeditionJournal.TryGetCurrent(out var lastBill) && lastBill.Progress.Contains("/1350 condensatoare") &&
                lastBill.Progress.Contains("/225 lingouri"));
            Advance(.85);
            Check("second tower preserves fractional progress while focusing press", econ.PhotonicCapacitors == beforeLens);
            Advance(.06);
            Check("remaining half of focused cycle finishes in 0.9 seconds", econ.PhotonicCapacitors == beforeLens + 1);
            chapter.RestoreState(new CrystalExpeditionState { installedTowers = 3, fracturedSegments = 7 });
            int headBeforeLoad = chapter.ActiveHead;
            Load(JsonUtility.ToJson(Snapshot()));
            Check("resume at the same lit head mid-fight", chapter.RemainingSegments == 5 && chapter.ActiveHead == headBeforeLoad &&
                !chapter.MeteoriteUnlocked);
            var legacy = JsonUtility.FromJson<GameSaveData>(backup);
            legacy.version = 6;
            legacy.siloAmounts[(int)ResourceType.Crystal] = 5;
            Load(JsonUtility.ToJson(legacy));
            Check("v6 crystal player keeps unlocked cavern and existing crystal", !chapter.MeteoriteUnlocked &&
                !econ.GoldDrillBuilt && econ.CrystalOre == 5 && econ.GetSiloAmount(ResourceType.Crystal) == 0);
            legacy.upgradeLevels.RemoveAll(n => n.id == (int)UpgradeType.PiercingTier);
            legacy.upgradeLevels.Add(new SavedNodeLevel { id = (int)UpgradeType.PiercingTier, level = 4 });
            legacy.lastSaveUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 120;
            Load(JsonUtility.ToJson(legacy));
            Check("v6 meteorite player keeps access without retroactive drill earnings", chapter.MeteoriteUnlocked &&
                PlayerUpgrades.PiercingTier >= 5 && econ.GoldDrillBuilt && econ.GoldDrillLifetimeIngots == 0);
            save.ResetSaveData(upgrades);
            Check("full reset removes machines and closes frontier", !chapter.MeteoriteUnlocked && chapter.InstalledTowers == 0 &&
                !econ.GoldDrillBuilt && econ.PhotonicCapacitors == 0 && econ.CrystalOre == 0);
            return $"PASS ({passed.Count}) " + string.Join(" | ", passed);
        }
        finally
        {
            try { if (backup != null) Load(backup); }
            finally
            {
                SessionState.SetString(slotKey, original);
                if (File.Exists(slot)) File.Delete(slot);
            }
        }
    }
}
