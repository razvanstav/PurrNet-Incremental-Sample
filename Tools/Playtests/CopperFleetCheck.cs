using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;

public static class CopperFleetCheck
{
    public static string CheckNodeClaims()
    {
        if (!Application.isPlaying || string.IsNullOrEmpty(SessionState.GetString("ForestPlaytest.SavePath", "")))
            throw new InvalidOperationException("Run in an isolated playtest.");
        var fixture = new GameObject("Drone target test");
        fixture.transform.position = new Vector3(4000, 0, 0);
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        try
        {
            BaseMineable Node(int meteorReward)
            {
                var ore = new GameObject("Ore target", typeof(SphereCollider));
                ore.transform.SetParent(fixture.transform, false);
                ore.layer = ProceduralNodeFactory.ResolveResourceLayer();
                var mineable = ore.AddComponent<BaseMineable>();
                mineable.ConfigureNode(ResourceType.Wood, 10, 1, 1, bonusMeteorJcReward: meteorReward);
                Physics.SyncTransforms();
                return mineable;
            }
            BaseMineable Selected()
            {
                object[] args = { ResourceType.Wood, fixture.transform.position, null };
                typeof(HarvestDrone).GetMethod("TrySnapToNearbyNode", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args);
                return (BaseMineable)args[2];
            }
            var meteor = Node(2);
            if (Selected() || meteor.HarvestByDrone())
                throw new InvalidOperationException("A drone or sawmill can take the player's event meteor.");
            var timber = Node(0);
            if (Selected() != timber || !timber.HarvestByDrone() || timber.HarvestByDrone())
                throw new InvalidOperationException("A regular node must be harvested exactly once.");
            var worker = new GameObject("Second worker", typeof(HarvestDrone));
            worker.transform.SetParent(fixture.transform, false);
            var drone = worker.GetComponent<HarvestDrone>();
            drone.Initialize(11, fixture.transform.position);
            typeof(HarvestDrone).GetField("_targetNode", hidden).SetValue(drone, timber);
            typeof(HarvestDrone).GetField("_stateTimer", hidden).SetValue(drone, 0f);
            typeof(HarvestDrone).GetMethod("UpdateMining", hidden).Invoke(drone, null);
            double cargo = (double)typeof(HarvestDrone).GetField("_cargoAmount", hidden).GetValue(drone);
            if (cargo != 0) throw new InvalidOperationException("A second drone received cargo for an already harvested node.");
            return "PASS: event meteor reserved, regular node selected and paid once, competing drone leaves empty.";
        }
        finally { UnityEngine.Object.Destroy(fixture); }
    }

    public static async Task<string> Run()
    {
        const string slotKey = "ForestPlaytest.SavePath";
        var save = SaveManager.Instance;
        var econ = EconomyManager.Instance;
        var upgrades = UnityEngine.Object.FindAnyObjectByType<PlayerUpgrades>();
        var player = PlayerSuck.LocalInstance;
        string previous = SessionState.GetString(slotKey, "");
        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !player || !upgrades || !save || !econ || previous == "" ||
            Path.GetFullPath(save.SaveFilePath) != Path.GetFullPath(previous) ||
            !directory.Equals(Path.GetDirectoryName(Path.GetFullPath(previous)), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Run only in an isolated ForestPlaytest slot.");

        var loaded = typeof(SaveManager).GetField("_loaded", BindingFlags.Instance | BindingFlags.NonPublic);
        var offline = typeof(SaveManager).GetMethod("ProcessOfflineProgress", BindingFlags.Instance | BindingFlags.NonPublic);
        string scratch = Path.Combine(directory, "fleet-check-" + Guid.NewGuid().ToString("N") + ".json");
        string before = null;
        float frame = Time.captureDeltaTime;
        var body = player.GetComponent<Rigidbody>();
        Vector3 position = body.position;
        void Check(string name, bool pass)
        {
            if (!pass) throw new InvalidOperationException(name);
        }
        void Reload()
        {
            loaded.SetValue(save, false);
            save.LoadIfAvailable(upgrades);
        }
        void SetFleet(int count, bool sawmill = false)
        {
            var data = new GameSaveData();
            data.forestExpedition = new ForestExpeditionState { stage = ForestStage.Copper, loggingCampBuilt = sawmill };
            data.upgradeLevels = new List<SavedNodeLevel> {
                new SavedNodeLevel { id = (int)UpgradeType.PiercingTier, level = 1 },
                new SavedNodeLevel { id = (int)UpgradeType.DroneCount, level = count },
                new SavedNodeLevel { id = (int)UpgradeType.DroneRingReach, level = 1 }
            };
            File.WriteAllText(scratch, JsonUtility.ToJson(data));
            DroneFleetManager.Instance.ResetFleet();
            Reload();
        }

        try
        {
            SessionState.SetString(slotKey, scratch);
            save.SaveGame();
            before = File.ReadAllText(scratch);
            CheckNodeClaims();
            SetFleet(0);
            Check("empty fleet must not generate resources", !DroneFleetManager.HasForestryDrone &&
                Array.TrueForAll(DroneFleetManager.EstimatePassiveRates(), r => r == 0));
            SetFleet(1);
            Check("first drone must gather only wood", DroneFleetManager.HasForestryDrone &&
                DroneFleetManager.GetWorkRing(0).ResourceType == ResourceType.Wood &&
                DroneFleetManager.EstimatePassiveRates()[(int)ResourceType.Copper] == 0);
            SetFleet(2);
            var rates = DroneFleetManager.EstimatePassiveRates();
            Check("mixed assignment", DroneFleetManager.GetWorkRing(1).ResourceType == ResourceType.Copper &&
                rates[(int)ResourceType.Wood] > 0 && rates[(int)ResourceType.Copper] > 0);
            // Even while completely oversized raw stock blocks new wood, an incoming copper load must reach the forge.
            econ.DepositToSilo(ResourceType.Wood, econ.MaxSiloCapacity + 1000, true);
            double woodBefore = econ.GetSiloAmount(ResourceType.Wood);
            offline.Invoke(save, new object[] { DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 120 });
            Check("shared offline silo budget", Math.Abs(woodBefore - econ.GetSiloAmount(ResourceType.Wood) -
                econ.TotalItemsShredded.ToDouble()) < .01);
            Check("offline copper bypasses full wood storage", econ.CopperOre > .001 || econ.CopperCoils > 0);

            SetFleet(2);
            body.position = ProceduralWorldRings.Instance.WorldCenter + new Vector3(325, .05f, 0);
            Time.captureDeltaTime = .10f;
            float start = Time.time;
            float deadline = Time.realtimeSinceStartup + 48f;
            while (Time.time - start < 80f && Time.realtimeSinceStartup < deadline)
            {
                if (econ.TotalItemsShredded > BigDouble.Zero && (econ.CopperOre > 0 || econ.CopperCoils > 0)) break;
                await Task.Yield();
            }
            Check("wood production while player stays at quarry", econ.TotalItemsShredded > BigDouble.Zero &&
                (body.position - ProceduralWorldRings.Instance.WorldCenter).sqrMagnitude > 300f * 300f);
            Check("second live drone supplies forge", econ.CopperOre > 0 || econ.CopperCoils > 0);
            var forest = ForestExpedition.Instance;
            SetFleet(0, true);
            offline.Invoke(save, new object[] { DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 120 });
            Check("unattended saw cuts only into its six-load rack", forest.LoggingLoads == 0 &&
                forest.CaptureState().loggingTimber == 6 * ForestLoggingCamp.TimberPerLoad &&
                econ.GetSiloAmount(ResourceType.Wood) == 0 && econ.TotalItemsShredded == BigDouble.Zero);

            SetFleet(3, true);
            rates = DroneFleetManager.EstimatePassiveRates();
            Check("two haulers feed wood and the third worker can mine copper", DroneFleetManager.ForestryDroneCount == 2 &&
                DroneFleetManager.GetWorkRing(1).ResourceType == ResourceType.Wood &&
                DroneFleetManager.GetWorkRing(2).ResourceType == ResourceType.Copper && rates[(int)ResourceType.Copper] > 0);
            Check("forest throughput limited by saw cycle", rates[(int)ResourceType.Wood] > 0 &&
                rates[(int)ResourceType.Wood] <= ForestLoggingCamp.TimberPerLoad / ForestLoggingCamp.CutInterval + .00001);

            SetFleet(2, true);
            start = Time.time;
            while (Time.time - start < 90f && Time.realtimeSinceStartup < deadline && forest.LoggingLoads < 2)
                await Task.Yield();
            Check("sawmill cargo delivered with player 325m away", forest.LoggingLoads >= 2 &&
                econ.GetSiloAmount(ResourceType.Wood) + econ.TotalItemsShredded.ToDouble() >= 2 * ForestLoggingCamp.TimberPerLoad &&
                (body.position - ProceduralWorldRings.Instance.WorldCenter).sqrMagnitude > 300f * 300f);
            int liveLoads = forest.LoggingLoads;
            double timber = forest.CaptureState().loggingTimber;
            save.SaveGame();
            DroneFleetManager.Instance.ResetFleet();
            Reload();
            Check("cut and in-flight timber conserved on reload", forest.LoggingLoads == liveLoads &&
                Math.Abs(forest.CaptureState().loggingTimber - timber) < .001);
            offline.Invoke(save, new object[] { DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 120 });
            Check("offline deliveries commission the camp", forest.LoggingLoads == ForestExpedition.LoggingLoadsRequired);
            return $"PASS: legacy live fleet; full silo; camp rack; two distinct haulers; offline assignments, commissioning and persistence. Timed live deliveries: {liveLoads} in {Time.time - start:F1}s at 325m.";
        }
        finally
        {
            Time.captureDeltaTime = frame;
            body.position = position;
            if (before != null)
            {
                File.WriteAllText(scratch, before);
                DroneFleetManager.Instance.ResetFleet();
                Reload();
            }
            SessionState.SetString(slotKey, previous);
            if (File.Exists(scratch)) File.Delete(scratch);
        }
    }
}
