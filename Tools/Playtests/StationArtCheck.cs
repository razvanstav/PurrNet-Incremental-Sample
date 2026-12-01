using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Pipeline: StationArtCheck.Run, from any isolated detailed ForestPlaytest checkpoint.
public static class StationArtCheck
{
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    const int Width = 850, Height = 560;
    static object Read(object source, string member) => source.GetType().GetField(member, Flags).GetValue(source);
    static object Call(object source, string method, params object[] arguments) =>
        (source as Type ?? source.GetType()).GetMethod(method, Flags).Invoke(source is Type ? null : source, arguments);
    static void Check(bool success, string reason) { if (!success) throw new InvalidOperationException(reason); }

    public static async Task<string> FieldPhotos()
    {
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        var manager = FieldRelayManager.Instance;
        var player = PlayerSuck.LocalInstance;
        Check(Application.isPlaying && ForestArtStyle.Detailed && manager && player && SaveManager.Instance &&
              !string.IsNullOrEmpty(slot) && Path.GetFullPath(slot) == Path.GetFullPath(SaveManager.Instance.SaveFilePath),
              "Use an isolated detailed ForestPlaytest checkpoint.");
        Check(!manager.IsBuilding, "Finish the current job before photographing the field relay.");
        var body = player.GetComponent<Rigidbody>();
        var originalPosition = body.position;
        var originalRotation = body.rotation;
        Vector3 velocity = body.linearVelocity;
        var location = ProceduralWorldRings.Instance.WorldCenter + new Vector3(22f, 0, 9f);
        var camera = new GameObject("QA fixed clearing camera", typeof(Camera)).GetComponent<Camera>();
        camera.enabled = false;
        camera.orthographic = true;
        camera.aspect = 16f / 9;
        camera.orthographicSize = 3.65f;
        camera.farClipPlane = 85f;
        camera.clearFlags = CameraClearFlags.Skybox;
        var relays = (IList)Read(manager, "_relays");
        var depot = MegaShredderController.Instance.GetComponent<Base>();
        var flights = (IList)Read(depot, "_flyingLoot");
        var logs = new Loot[3];
        int spawnedRelay = -1;
        bool staged = false;
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        Directory.CreateDirectory(folder);
        try
        {
            body.position = new Vector3(location.x, originalPosition.y, location.z);
            player.transform.position = body.position;
            body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            double until = EditorApplication.timeSinceStartup + 1.6;
            while (Application.isPlaying && EditorApplication.timeSinceStartup < until) await Task.Yield();
            Check(Application.isPlaying, "Playtest ended while streaming the forest.");
            location = ChooseClearing(location);
            body.position = location + new Vector3(-2.70f, originalPosition.y, .70f);
            body.rotation = Quaternion.Euler(0, 125f, 0);
            player.transform.SetPositionAndRotation(body.position, body.rotation);
            Physics.SyncTransforms();
            Vector3 focus = location + new Vector3(-.2f, .74f, -.47f);
            camera.transform.position = focus + new Vector3(3.20f, 6.55f, -10.3f);
            camera.transform.LookAt(focus);

            // Sample the production assembly at second four, without writing a build to this checkpoint.
            var job = new RelayConstructionState { kind = RelayBuildKind.Field, position = location };
            manager.GetType().GetField("_construction", Flags).SetValue(manager, job);
            staged = true;
            Call(manager, "CreateSite");
            Call(manager, "AdvanceConstruction", 4f);
            Check(job.elapsed == 4f && manager.IsBuilding, "Field assembly skipped its fourth second");
            SaveFieldFrame(camera, Path.Combine(folder, "releu-santier.png"));
            Call(manager, "ClearConstruction");
            staged = false;
            spawnedRelay = relays.Count;
            object relay = Call(manager, "SpawnRelayAt", location, false, false, false);
            var intake = Read(relay, "Intake");
            var prefab = BaseMineable.DefaultLootPrefab;
            if (!prefab) prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Loot/Loot-Tree.prefab").GetComponent<Loot>();
            Vector3[] source = { new(-4.3f,.30f,-1.7f), new(-1.3f,.30f,-4.2f), new(3.6f,.30f,-2.5f) };
            for (int i = 0; i < logs.Length; i++)
            {
                var start = location + source[i];
                var log = logs[i] = Object.Instantiate(prefab, start, Quaternion.Euler(6f, -42f + i * 31f, 12f));
                log.ConfigureStack(ResourceType.Wood, i + 3, 2);
                Call(depot, "Launch", log, ResourceType.Wood, (double)(i + 3), start, location, false);
                // Three successively claimed parcels. Pose the real flight before deposit so the trunks are legible.
                object flight = flights[flights.Count - 1];
                flight.GetType().GetField("Progress", Flags).SetValue(flight, .28f + i * .12f);
                Call(typeof(Base), "AnimateRelayFlight", flight);
                Check(log.transform.position.y > start.y + .48f, "Ground cargo failed to lift");
            }
            Call(intake, "Tick", .22f);
            SaveFieldFrame(camera, Path.Combine(folder, "releu-busteni.png"));
            return Path.Combine(folder, "releu-santier.png") + " | " + Path.Combine(folder, "releu-busteni.png");
        }
        finally
        {
            if (manager && staged) Call(manager, "ClearConstruction");
            if (manager && spawnedRelay >= 0 && spawnedRelay < relays.Count) Call(manager, "DestroyRelayAt", spawnedRelay);
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                var item = (Loot)Read(flights[i], "Loot");
                if (item && Array.IndexOf(logs, item) >= 0) flights.RemoveAt(i);
            }
            foreach (var log in logs) if (log) Object.DestroyImmediate(log.gameObject);
            if (body)
            {
                body.position = originalPosition;
                body.rotation = originalRotation;
                body.linearVelocity = velocity;
                player.transform.SetPositionAndRotation(originalPosition, originalRotation);
                Physics.SyncTransforms();
            }
            if (camera) Object.DestroyImmediate(camera.gameObject);
        }
    }

    static Vector3 ChooseClearing(Vector3 center)
    {
        var trees = Object.FindObjectsByType<BaseMineable>();
        float best = -1f;
        Vector3 wanted = center;
        for (int x = -2; x <= 2; x++)
        for (int z = -2; z <= 2; z++)
        {
            Vector3 point = center + new Vector3(x * 1.8f, 0, z * 1.8f);
            float space = 6.2f;
            foreach (var tree in trees)
            {
                Vector3 p = tree.transform.position - point;
                p.y = 0;
                space = Mathf.Min(space, p.magnitude, (p - new Vector3(1,0,-4)).magnitude + .5f);
            }
            float score = space - .055f * (point - center).magnitude;
            if (score > best) { wanted = point; best = score; }
        }
        return wanted;
    }

    static void SaveFieldFrame(Camera camera, string path)
    {
        var target = RenderTexture.GetTemporary(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var original = RenderTexture.active;
        var texture = new Texture2D(1920,1080,TextureFormat.RGB24,false);
        try
        {
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = original;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(texture);
        }
    }

    public static string Run()
    {
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        var manager = FieldRelayManager.Instance;
        var mill = MegaShredderController.Instance;
        Check(Application.isPlaying && ForestArtStyle.Detailed && manager && mill && SaveManager.Instance &&
              !string.IsNullOrEmpty(slot) && Path.GetFullPath(slot) == Path.GetFullPath(SaveManager.Instance.SaveFilePath),
              "Start an isolated detailed ForestPlaytest.");
        Check(!manager.IsBuilding, "Finish the current job before the station inspection.");
        var relays = (IList)Read(manager, "_relays");
        int initialCount = relays.Count;
        var props = new GameObject("QA photo table");
        var sheet = new Texture2D(Width * 4, Height * 2, TextureFormat.RGB24, false);
        var camera = new GameObject("QA station camera", typeof(Camera)).GetComponent<Camera>();
        camera.enabled = false;
        camera.orthographic = true;
        camera.aspect = (float)Width / Height;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.095f,.135f,.14f);
        camera.farClipPlane = 32f;
        var target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        Material kilnGlow = null;
        bool scratchConstruction = false;
        try
        {
            for (int i = 0; i < 4; i++)
            {
                var location = new Vector3(1850 + i * 28, 0, 1890);
                object node = Call(manager, "SpawnRelayAt", location, i == 1, i == 2, i == 3);
                var root = ((GameObject)Read(node, "Root")).transform;
                root.position = location + Vector3.up * 400f;
                object intake = Read(node, "Intake");
                Check(intake != null && root.Find("Admisie de extracție"), "Receiver missing on relay " + i);
                if (i == 0) ProbeFlight(mill.GetComponent<Base>(), node, intake);
                if (i == 1) Call(typeof(FieldRelayManager), "BuildExcavator", root);
                if (i == 2) Call(typeof(FieldRelayManager).Assembly.GetType("ProgressiveSample.GoldDrillVisual", true), "Build", root);
                if (i > 0) Check(Read(node, "Process") != null && root.Find("Atelier de extracție"),
                    "Industrial deck or working tools missing on relay " + i);
                Check(i != 1 || root.Find("Excavator de cupru/Roată cu cupe/Cupe de extracție"), "Excavator buckets missing");
                Check(i != 2 || root.Find("Sondă auriferă/Tambur de cablu"), "Drill winch missing");
                Check(i != 3 || root.Find("Piston fotonic"), "Hydraulic press missing");
                AddFloor(props.transform, root.position);
                Frame(camera, sheet, target, i, root.position + new Vector3(i == 0 ? 0f : .45f, i == 2 ? 1.65f : 1f, 0f),
                      i == 0 ? 2.45f : 3.95f);
            }

            var job = new RelayConstructionState { kind = RelayBuildKind.Quarry, position = new Vector3(1975,0,1890) };
            scratchConstruction = true;
            Call(manager, "RestoreConstruction", job);
            var site = (Transform)Read(manager, "_site");
            site.position += Vector3.up * 400f;
            var rootAssembly = site.Find("Admisie de extracție");
            var bed = rootAssembly.Find("Tren de recepție");
            var roller = rootAssembly.Find("Tambur de admisie");
            var hood = rootAssembly.Find("Colector și baliză");
            Check(bed.localScale.y < .03f && roller.localScale.y < .01f && hood.localScale.y < .01f, "Start already fully assembled");
            job.elapsed = FieldRelayManager.BuildSeconds * .53f;
            Call(manager, "AnimateSite");
            Check(bed.localScale.y > .99f && roller.localScale.y > .5f && hood.localScale.y < .01f, "Stages did not appear in assembly order");
            AddFloor(props.transform, site.position);
            Frame(camera, sheet, target, 4, site.position + Vector3.up * .86f, 3.26f);
            job.elapsed = FieldRelayManager.BuildSeconds;
            Call(manager, "AnimateSite");
            Check(hood.localScale.y > .99f && roller.localScale.y > .99f, "Final roof or drive missing");

            var workshop = mill.transform.Find("Atelierul poienii");
            Check(workshop && workshop.Find("Atelier de service") && workshop.Find("Mandrină de atelier") &&
                  workshop.Find("Transportor cu lanț") && workshop.Find("Nivelul silozului"), "Home workshop pieces missing");
            Frame(camera, sheet, target, 5, mill.transform.position + new Vector3(0, .92f, .20f), 4.25f);

            // Build isolated production fixtures on an inactive host to leave scene singletons untouched.
            var fixture = new GameObject("QA factory host");
            fixture.transform.SetParent(props.transform);
            fixture.SetActive(false);
            var sawmill = fixture.AddComponent<ForestLoggingCamp>();
            Vector3 lumberyard = new(2004, 400f, 1890);
            Call(sawmill, "BuildAt", lumberyard);
            ((Transform)Read(sawmill, "_site")).SetParent(props.transform, true);
            Check((Transform)Read(sawmill, "_driveWheel") && (Transform)Read(sawmill, "_feedShoe"), "Sawmill feed or drive missing");
            AddFloor(props.transform, lumberyard);
            Frame(camera, sheet, target, 6, lumberyard + Vector3.up * .94f, 2.62f);
            var kiln = fixture.AddComponent<AlloyRefineryController>();
            Call(kiln, "EnsureFurnaceVisualBuilt");
            var furnace = ((GameObject)Read(kiln, "_furnaceRoot")).transform;
            furnace.SetParent(props.transform);
            kilnGlow = (Material)Read(kiln, "_furnaceGlowMat");
            furnace.position = lumberyard + Vector3.right * 30f;
            Check((Transform)Read(kiln, "_draftFan"), "Furnace draft turbine missing");
            AddFloor(props.transform, furnace.position);
            Frame(camera, sheet, target, 7, furnace.position + Vector3.up * .84f, 1.65f);

            sheet.Apply();
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest/station-machinery.png"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            return "4 production receivers, 3 industrial benches, articulated wood intake and flight endpoint, 3 construction stages, central workshop/conveyor/silo, sawmill feed and furnace draft. " + path;
        }
        finally
        {
            if (scratchConstruction) Call(manager, "ClearConstruction");
            while (relays.Count > initialCount) Call(manager, "DestroyRelayAt", relays.Count - 1);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(sheet);
            Object.DestroyImmediate(props);
            if (kilnGlow) Object.DestroyImmediate(kilnGlow);
        }
    }

    static void ProbeFlight(Base depot, object node, object intake)
    {
        var prefab = BaseMineable.DefaultLootPrefab;
        if (!prefab) prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Loot/Loot-Tree.prefab").GetComponent<Loot>();
        Vector3 mouth = (Vector3)intake.GetType().GetProperty("Mouth", Flags).GetValue(intake);
        var loot = Object.Instantiate(prefab, mouth + new Vector3(1f, .30f, -3f), Quaternion.identity);
        var list = (IList)Read(depot, "_flyingLoot");
        int count = list.Count;
        try
        {
            Call(depot, "Launch", loot, ResourceType.Wood, 3d, loot.transform.position, Read(node, "Position"), false);
            Check(list.Count == count + 1, "Cargo never entered the inbound queue");
            object shipment = list[count];
            Check(Vector3.Distance((Vector3)Read(shipment, "IntakePosition"), mouth) < .001f, "Cargo targeted the old pylon");
            shipment.GetType().GetField("Progress", Flags).SetValue(shipment, 1f);
            Call(typeof(Base), "AnimateRelayFlight", shipment);
            Check(Vector3.Distance(loot.transform.position, mouth) < .005f, "Timber missed the roller");
            Call(intake, "Tick", .14f);
            Check(Quaternion.Angle(((Transform)Read(intake, "_leftJaw")).localRotation, Quaternion.identity) > 5f &&
                  Quaternion.Angle(((Transform)Read(intake, "_roller")).localRotation, Quaternion.identity) > 5f,
                  "Receiver did not respond to shipment");
            node.GetType().GetField("PopupCooldown", Flags).SetValue(node, 1f);
            Call(FieldRelayManager.Instance, "ShowArrival", Read(node, "Position"), ResourceType.Wood, 3d);
            Check((float)Read(intake, "_bite") == 1f, "Confirmed delivery did not actuate feeder");
        }
        finally
        {
            if (list.Count > count) list.RemoveAt(count);
            Object.DestroyImmediate(loot.gameObject);
        }
    }

    static void AddFloor(Transform props, Vector3 position)
    {
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.SetParent(props);
        floor.transform.position = position - Vector3.up * .18f;
        floor.transform.localScale = new Vector3(25, .30f, 26);
        floor.GetComponent<MeshRenderer>().sharedMaterial = MaterialPalette.Get(new Color(.19f,.24f,.235f), .22f);
    }

    static void Frame(Camera camera, Texture2D sheet, RenderTexture target, int index, Vector3 center, float size)
    {
        camera.transform.position = center + new Vector3(3.75f, 6.65f, -10.7f);
        camera.transform.LookAt(center);
        camera.orthographicSize = size;
        RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
        RenderTexture.active = target;
        sheet.ReadPixels(new Rect(0, 0, Width, Height), index % 4 * Width, (1 - index / 4) * Height);
    }
}
