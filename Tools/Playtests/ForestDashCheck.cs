using System;
using System.Collections.Generic;
using System.IO;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// The core checkpoint makes all six materials accessible to the dash.
public static class ForestDashCheck
{
    public static string Run()
    {
        var player = PlayerSuck.LocalInstance;
        var save = SaveManager.Instance;
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !player || !save || slot == "" || save.SaveFilePath != slot ||
            Path.GetDirectoryName(Path.GetFullPath(slot)) != folder || CoreExpedition.Instance?.Open != true)
            throw new InvalidOperationException("Run in an isolated Core Finale checkpoint.");

        var dash = player.GetComponent<PlayerDash>();
        var body = player.GetComponent<Rigidbody>();
        var upgrades = Object.FindAnyObjectByType<PlayerUpgrades>();
        var saved = new List<SavedNodeLevel>();
        upgrades.CollectSavedLevels(saved);
        Vector3 home = body.position;
        Quaternion facing = body.rotation;
        var nodes = new List<BaseMineable>();
        var origin = new Vector3(30f, 35f, 20f);
        const int health = 100000;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        void Rank(int shock)
        {
            upgrades.ApplySavedLevels(new List<SavedNodeLevel>
            {
                new() { id = (int)UpgradeType.Damage, level = 60 },
                new() { id = (int)UpgradeType.DashDistance, level = 50 },
                new() { id = (int)UpgradeType.ShockwaveRadius, level = shock },
                new() { id = (int)UpgradeType.PiercingTier, level = 5 }
            });
        }
        BaseMineable Node(float x, float z, ResourceType material = ResourceType.Wood)
        {
            var go = new GameObject("Dash check " + material);
            go.layer = LayerMask.NameToLayer("Resource");
            go.transform.position = origin + new Vector3(x, .65f, z);
            go.AddComponent<SphereCollider>().radius = .18f;
            var node = go.AddComponent<BaseMineable>();
            node.ConfigureNode(material, health, 1, 1);
            nodes.Add(node);
            return node;
        }
        void Strike(float end)
        {
            body.position = origin;
            Physics.SyncTransforms();
            dash.Enter();
            body.position = origin + Vector3.forward * end;
            Physics.SyncTransforms();
            dash.Exit();
        }

        try
        {
            Rank(0);
            var trunk = Node(0, 0);
            trunk.gameObject.AddComponent<SphereCollider>().radius = .16f;
            var next = Node(0, 3);
            var third = Node(0, 6);
            var copper = Node(0, 8, ResourceType.Copper);
            Strike(8);
            Check(trunk.currentHealth == health - dash.damage && next.currentHealth == health && third.currentHealth == health,
                "Unupgraded sweep must hit only the first trunk once, including compound colliders");
            Check(copper.currentHealth == health, "An ore vein must share the same direct-hit budget as trees");
            origin += Vector3.forward * 3;
            Strike(3);
            Check(next.currentHealth == health - dash.damage && third.currentHealth == health, "The next physical dash must get a fresh budget");

            origin += Vector3.right * 35;
            Rank(1);
            trunk = Node(0, 0);
            var lateral = Node(1.2f, 0);
            next = Node(0, 3);
            Strike(3);
            Check(trunk.currentHealth == health - dash.damage && next.currentHealth == health - dash.damage &&
                lateral.currentHealth == health, "Two direct contacts must take priority over a shockwave neighbor");

            origin += Vector3.right * 35;
            Rank(12);
            trunk = Node(0, 0);
            var near = Node(1.4f, 0);
            var middle = Node(2.4f, 0);
            var last = Node(3.4f, 0);
            Strike(0);
            int shockDamage = Mathf.Max(1, Mathf.RoundToInt(dash.damage * ResearchManager.ShockwaveDamageMultiplier));
            Check(trunk.currentHealth == health - dash.damage && near.currentHealth == health - shockDamage &&
                middle.currentHealth == health - shockDamage && last.currentHealth == health,
                "A maximum-rank dash must damage the direct trunk and only the nearest two neighbors");

            origin += Vector3.right * 35;
            copper = Node(0, 0, ResourceType.Copper);
            var outOfWoodRange = Node(6f, 0);
            var distantCopper = Node(8f, 0, ResourceType.Copper);
            Strike(0);
            Check(copper.currentHealth == health - dash.damage && distantCopper.currentHealth == health - shockDamage &&
                outOfWoodRange.currentHealth == health, "A mineral shockwave must keep its reach for ore and stop at 4 m for trees");

            origin += Vector3.right * 35;
            var core = Node(0, 0, ResourceType.CoreMatter);
            var crystal = Node(1.3f, 0, ResourceType.Crystal);
            var meteor = Node(2.4f, 0, ResourceType.Meteorite);
            var gold = Node(3.5f, 0, ResourceType.Gold);
            Strike(0);
            Check(core.currentHealth == health - dash.damage && crystal.currentHealth == health - shockDamage &&
                meteor.currentHealth == health - shockDamage && gold.currentHealth == health,
                "The three-node limit must apply even when every vein yields a different late-game resource");
            return "PASS: direct sweep, multi-collider, next dash, shared wood/ore budget, direct priority, nearest cleave, wood-only radius, four late minerals.";
        }
        finally
        {
            foreach (var node in nodes) if (node) Object.DestroyImmediate(node.gameObject);
            body.position = home;
            body.rotation = facing;
            upgrades.ApplySavedLevels(saved);
            Physics.SyncTransforms();
        }
    }
}
