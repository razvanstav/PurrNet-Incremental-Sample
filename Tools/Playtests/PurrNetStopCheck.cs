using System;
using System.Collections;
using System.IO;
using System.Reflection;
using ProgressiveSample;
using PurrNet;
using PurrNet.Modules;
using PurrNet.Packing;
using PurrNet.Utils;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Run Arm in a local ForestPlaytest host. It requests a normal editor Stop on the frame
// a replicated wood drop has reached the client but has not yet been consumed by its tick.
public static class PurrNetStopCheck
{
    public static string Arm()
    {
        var host = NetworkManager.main;
        var player = PlayerSuck.LocalInstance;
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !player || !host || !host.isHost || !SaveManager.Instance ||
            string.IsNullOrEmpty(slot) || Path.GetDirectoryName(Path.GetFullPath(slot)) != folder ||
            Path.GetFullPath(slot) != Path.GetFullPath(SaveManager.Instance.SaveFilePath))
            throw new InvalidOperationException("Start a local ForestPlaytest checkpoint first.");

        var prefab = BaseMineable.DefaultLootPrefab;
        if (!prefab || !host.TryGetModule<BroadcastModule>(false, out var client))
            throw new InvalidOperationException("The wood prefab and client must be ready.");
        const BindingFlags members = BindingFlags.Instance | BindingFlags.NonPublic;
        // Read the received packets in place. Sending, receiving, dispatch and shutdown
        // all run through production code. No network queues or timers are modified.
        var pending = (IList)typeof(BroadcastModule).GetField("_deferredMessages", members).GetValue(client);
        var packet = pending.GetType().GetGenericArguments()[0].GetField("data");
        uint spawnBatch = Hasher.GetStableHashU32(typeof(SpawnPacketBatch));
        string report = Path.ChangeExtension(slot, ".purrnet-stop.txt");
        double started = EditorApplication.timeSinceStartup;
        int spawned = 0, errors = 0;
        bool requested = false;
        File.WriteAllText(report, "Started connected local host.\n");
        UnityLatestUpdate.onLatestUpdate += Observe;
        EditorApplication.playModeStateChanged += State;
        Application.logMessageReceived += Log;
        return "Armed. " + report;

        void Observe()
        {
            int batches = 0;
            foreach (var item in pending)
            {
                var bytes = ((BitPacker)packet.GetValue(item)).ToByteData();
                if (bytes.length >= sizeof(uint) && BitConverter.ToUInt32(bytes.data, bytes.offset) == spawnBatch) batches++;
            }
            if (batches > 0 && spawned > 0)
            {
                requested = true;
                File.AppendAllText(report, $"Stop requested: {spawned} spawned wood, {batches} queued client spawn batches, {pending.Count} queued packets.\n");
                UnityLatestUpdate.onLatestUpdate -= Observe;
                EditorApplication.ExitPlaymode();
                return;
            }
            if (EditorApplication.timeSinceStartup - started > 8)
            {
                File.AppendAllText(report, $"No queued spawn batch observed after {spawned} wood drops.\n");
                UnityLatestUpdate.onLatestUpdate -= Observe;
                EditorApplication.ExitPlaymode();
                return;
            }
            if (spawned < 240)
            {
                var at = player.transform.position + new Vector3(3f + spawned % 4, .75f, 4f + spawned % 7);
                var drop = Object.Instantiate(prefab, at, Quaternion.identity);
                drop.ConfigureStack(ResourceType.Wood, 1, 0);
                if (!drop.isSpawned) drop.Spawn(prefab.gameObject, host);
                spawned++;
            }
        }

        void Log(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            errors++;
            File.AppendAllText(report, type + " " + message + "\n" + stack + "\n");
        }

        void State(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            Application.logMessageReceived -= Log;
            EditorApplication.playModeStateChanged -= State;
            UnityLatestUpdate.onLatestUpdate -= Observe;
            File.AppendAllText(report, $"Entered Edit Mode, {errors} errors.\n" + (requested && errors == 0 ? "PASS\n" : "FAIL\n"));
        }
    }
}
