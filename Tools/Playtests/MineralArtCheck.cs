using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Run in a detailed, isolated ForestPlaytest session. All models come from production factories.
public static class MineralArtCheck
{
    public static string Run()
    {
        RequirePlaytest();
        var savedRandom = UnityEngine.Random.state;
        var stage = new GameObject("QA · mineral specimens");
        stage.transform.position = new Vector3(0, 300, 0);
        try
        {
            var prefab = BaseMineable.DefaultLootPrefab;
            if (!prefab) prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Loot/Loot-Tree.prefab").GetComponent<Loot>();
            var unique = new HashSet<Mesh>();
            var tiers = ResourceCatalog.CompressionTierScales;
            int layer = ProceduralNodeFactory.ResolveResourceLayer();
            int total = 0;
            var reusable = Object.Instantiate(prefab, stage.transform);
            for (int i = 0; i < 6; i++)
            {
                var type = (ResourceType)i;
                float x = 2.8f * (i - 2.5f);
                var loot = Object.Instantiate(prefab, stage.transform);
                loot.rigidbody.isKinematic = true;
                loot.ToggleColliders(false);
                var meshFilter = loot.GetComponentInChildren<MeshFilter>();
                var renderer = meshFilter.GetComponent<MeshRenderer>();
                var reusedFilter = reusable.GetComponentInChildren<MeshFilter>();
                var reusedRenderer = reusedFilter.GetComponent<MeshRenderer>();
                Mesh first = null;
                for (int t = 0; t < tiers.Length; t++)
                {
                    loot.ConfigureStack(type, 12.5 + t, t);
                    reusable.ConfigureStack(type, 12.5 + t, t);
                    if (loot.resourceType != type || loot.compressionTier != t || loot.stackAmount != 12.5 + t ||
                        (loot.transform.localScale - prefab.transform.localScale * tiers[t]).sqrMagnitude > .00001f)
                        throw new Exception($"Invalid tier data for {type}/{t}");
                    if (!meshFilter.sharedMesh || meshFilter.sharedMesh.bounds.size.sqrMagnitude < .01f ||
                        meshFilter.sharedMesh != reusedFilter.sharedMesh ||
                        !renderer.sharedMaterial || renderer.sharedMaterial != reusedRenderer.sharedMaterial)
                        throw new Exception($"Missing or uncached geometry for {type}/{t}");
                    if (t == 0) first = meshFilter.sharedMesh;
                    if (meshFilter.sharedMesh != first) throw new Exception("Tier swapped the model: " + type);
                    total++;
                }
                if (!unique.Add(first)) throw new Exception("Duplicate silhouette: " + type);
                loot.ConfigureStack(type, 1, 0);
                loot.transform.localPosition = new Vector3(x, .92f, -2.35f);
                loot.transform.localScale *= 2.15f;
                loot.transform.localRotation = Quaternion.Euler(12, -38, -7);
                if (type == ResourceType.Wood)
                {
                    var shell = new GameObject("QA event specimen");
                    shell.transform.SetParent(stage.transform, false);
                    shell.transform.localPosition = new Vector3(x, 0, 2.0f);
                    var art = typeof(Loot).Assembly.GetType("ProgressiveSample.OreDepositArt", true);
                    var attach = art.GetMethod("AttachSupplyMeteor", BindingFlags.Static | BindingFlags.NonPublic);
                    var halo = (Transform)attach.Invoke(null, new object[] { shell.transform, layer });
                    halo.localPosition = Vector3.up * 1.13f;
                    halo.localRotation = Quaternion.Euler(24, 0, 0);
                    if (shell.GetComponentsInChildren<MeshRenderer>().Length != 2) throw new Exception("Meteor shell or orbit missing.");
                    continue;
                }
                var ring = BiomeRingCatalog.GetByResource(type);
                var normal = ProceduralNodeFactory.SpawnRingNode(ring, stage.transform.TransformPoint(x, 0, 2), Quaternion.identity, 1, prefab, layer);
                normal.transform.SetParent(stage.transform, true);
                var rich = ProceduralNodeFactory.SpawnRingNode(ring, normal.transform.position, Quaternion.identity, 1, prefab, layer, isMegaNode: true);
                rich.transform.SetParent(stage.transform, true);
                if (normal.GetComponent<BaseMineable>().resourceType != type || !normal.GetComponent<Collider>() ||
                    normal.GetComponent<BaseMineable>().maxHealth != ring.NodeMaxHealth ||
                    normal.GetComponentInChildren<MeshFilter>().sharedMesh == rich.GetComponentInChildren<MeshFilter>().sharedMesh)
                    throw new Exception("Missing resource binding or rich model for " + type);
                rich.SetActive(false);
            }
            reusable.gameObject.SetActive(false);
            string path = Render(stage.transform);
            return $"{unique.Count} distinct pickup silhouettes, {total} tier/quantity/scale/shared-material checks, 5 normal and 5 rich nodes, meteor shell and orbit. {path}";
        }
        finally
        {
            UnityEngine.Random.state = savedRandom;
            Object.DestroyImmediate(stage);
        }
    }

    public static string Survey()
    {
        RequirePlaytest();
        var world = ProceduralWorldRings.Instance.transform.Find("ConcentricBiomeRings_Visuals");
        var stage = new GameObject("QA · field instruments");
        stage.transform.position = new Vector3(0, 300, 0);
        var savedRandom = UnityEngine.Random.state;
        try
        {
            var instruments = new HashSet<Mesh>();
            int sites = 0;
            foreach (Transform post in world)
            {
                if (!post.name.StartsWith("FrontierPylon_") && !post.name.StartsWith("ForestMarker_")) continue;
                var body = post.Find("Bornă · " + (post.name.StartsWith("ForestMarker_") ? "Lemn" :
                    ResourceCatalog.Get((ResourceType)(int.Parse(post.name.Split('_')[1].Substring(1))-1)).ShortNameRO));
                if (!body) throw new Exception("Missing physical survey post at " + post.name);
                Transform signal = null;
                foreach (Transform child in post)
                    if (child.name.StartsWith("Geamuri semnal · ")) signal = child;
                if (!signal || !signal.GetComponent<MeshRenderer>().sharedMaterial)
                    throw new Exception("Missing signal at " + post.name);
                sites++;
                if (!instruments.Add(body.GetComponent<MeshFilter>().sharedMesh)) continue;
                int column = instruments.Count - 1;
                var position = new Vector3((column-3)*2.25f,0,1.9f);
                foreach (var piece in new[] { body, signal })
                {
                    var copy = Object.Instantiate(piece, stage.transform);
                    copy.localPosition = position;
                    copy.localRotation = Quaternion.Euler(0,23,0);
                }
            }
            if (sites != 108 || instruments.Count != 7)
                throw new Exception($"Expected 108 markers in 7 styles, got {sites}/{instruments.Count}");
            var fragments = new HashSet<Mesh>();
            for (int i = 0; i < ResourceCatalog.ResourceCount; i++)
            {
                Vector3 origin = stage.transform.TransformPoint((i-2.5f)*2.76f, .4f, -2.35f);
                WorldVfxManager.SpawnHitBurst(origin, (ResourceType)i, 2);
                int matches = 0;
                Mesh first = null;
                foreach (Transform particle in WorldVfxManager.Instance.transform)
                {
                    if (!particle.gameObject.activeSelf || (particle.position - origin - Vector3.up*.7f).sqrMagnitude > .001f) continue;
                    var mesh = particle.GetComponent<MeshFilter>().sharedMesh;
                    if (matches == 0)
                    {
                        first = mesh;
                        var copy = Object.Instantiate(particle, stage.transform);
                        copy.localPosition = new Vector3((i-2.5f)*2.76f,.88f,-2.35f);
                        copy.localRotation = Quaternion.Euler(-14,28,12);
                        copy.localScale = Vector3.one * 1.65f;
                    }
                    else if (first != mesh) throw new Exception("Fragment mesh not shared");
                    matches++;
                }
                if (matches != 2 || !first || !fragments.Add(first)) throw new Exception("Missing unique fracture for " + (ResourceType)i);
            }
            return $"{sites} live markers in {instruments.Count} designs and {fragments.Count} distinct pooled impact meshes. " +
                Render(stage.transform, "survey-posts.png");
        }
        finally
        {
            UnityEngine.Random.state = savedRandom;
            Object.DestroyImmediate(stage);
        }
    }

    static void RequirePlaytest()
    {
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        if (!Application.isPlaying || !ForestArtStyle.Detailed || !SaveManager.Instance ||
            string.IsNullOrEmpty(slot) || Path.GetFullPath(slot) != Path.GetFullPath(SaveManager.Instance.SaveFilePath))
            throw new InvalidOperationException("Open an isolated detailed playtest first.");
    }

    static string Render(Transform stage, string filename = "mineral-specimens.png")
    {
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.SetParent(stage, false);
        ground.transform.localPosition = Vector3.down * .3f;
        ground.transform.localScale = new Vector3(50, .5f, 35);
        ground.GetComponent<MeshRenderer>().sharedMaterial = MaterialPalette.Get(new Color(.095f,.13f,.15f));
        var camera = new GameObject("QA specimen camera", typeof(Camera)).GetComponent<Camera>();
        camera.transform.SetParent(stage, false);
        camera.transform.localPosition = new Vector3(0, 12.2f, -16f);
        camera.transform.LookAt(stage.position + Vector3.up * .75f);
        camera.enabled = false;
        camera.orthographic = true;
        camera.orthographicSize = 5.1f;
        camera.farClipPlane = 35f;
        camera.aspect = 16f / 9;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.08f,.1f,.12f);
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest", filename));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var target = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        Texture2D texture = null;
        try
        {
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            RenderTexture.active = target;
            texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            return path;
        }
        finally
        {
            RenderTexture.active = previous;
            if (texture) Object.DestroyImmediate(texture);
            RenderTexture.ReleaseTemporary(target);
        }
    }
}
