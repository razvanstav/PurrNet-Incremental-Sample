using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Run in a detailed, isolated playtest. Samples the live models and restores campaign state before the next game frame.
public static class WorldDesignCheck
{
    const BindingFlags Methods = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    const int Width = 960, Height = 540, Columns = 3, Rows = 4;

    public static string Run()
    {
        var save = SaveManager.Instance;
        var slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        var library = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !save || !ForestArtStyle.Detailed || string.IsNullOrEmpty(slot) ||
            Path.GetFullPath(slot) != Path.GetFullPath(save.SaveFilePath) ||
            !Path.GetFullPath(slot).StartsWith(library + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Run from an isolated detailed playtest.");
        var forest = ForestExpedition.Instance;
        var copper = CopperExpedition.Instance;
        var gold = GoldExpedition.Instance;
        var crystal = CrystalExpedition.Instance;
        var core = CoreExpedition.Instance;
        var savedForest = forest.CaptureState();
        var savedCopper = copper.CaptureState();
        var savedGold = gold.CaptureState();
        var savedCrystal = crystal.CaptureState();
        var savedCore = core.CaptureState();
        string folder = Path.Combine(library, "WorldDesign");
        Directory.CreateDirectory(folder);
        var sheet = new Texture2D(Width * Columns, Height * Rows, TextureFormat.RGB24, false);
        int frames = 0;
        try
        {
            forest.RestoreState(new ForestExpeditionState { stage = ForestStage.Wreck });
            var wreck = Live("Trunchi peste epavă");
            var hull = Live("Șasiul dronei");
            Check(hull.Find("Dronă avariată/Nacelă dislocată") && wreck.GetComponent<SphereCollider>(), "Wreck uses the damaged drone and original target");
            Frame("01-epava", wreck.position + new Vector3(.2f,.60f,-.2f), 1.94f, wreck, hull);

            forest.RestoreState(new ForestExpeditionState { stage = ForestStage.Repaired });
            var west = Live("Rădăcina dinspre apus");
            var amber = west.Find("Tăietură în scoarță/Miez de chihlimbar");
            Pose(forest, "_landmarks", ForestStage.Repaired, 0, 0f, false, west.position);
            float before = amber.localScale.x;
            Pose(forest, "_landmarks", ForestStage.Repaired, 0, .68f, false, west.position);
            Check(amber.localScale.x > before + .8f && west.GetComponent<SphereCollider>(), "Permanent cut reveals amber at the dash target");
            Frame("02-arcada-apusului", west.position + Vector3.up * 1.70f, 2.93f, west);
            var westMesh = west.GetChild(0).GetComponent<MeshFilter>().sharedMesh;
            forest.RestoreState(new ForestExpeditionState { stage = ForestStage.Repaired, severedRoots = 1 });
            var east = Live("Rădăcina dinspre răsărit");
            Check(!west.gameObject.activeSelf && east.GetChild(0).GetComponent<MeshFilter>().sharedMesh != westMesh &&
                east.Find("Bloc crăpat de rădăcină"), "East and west roots have distinct geometry");
            Frame("03-furca-rasaritului", east.position + Vector3.up * 1.65f, 2.94f, east);
            forest.RestoreState(new ForestExpeditionState { stage = ForestStage.Repaired, severedRoots = 2 });
            var colossus = Live("Arborele-Colos");
            Pose(forest, "_landmarks", ForestStage.Repaired, 2, .78f, false, colossus.position);
            Frame("04-colosul", colossus.position + Vector3.up * 5.7f, 7.8f, colossus);
            forest.RestoreState(new ForestExpeditionState { stage = ForestStage.Copper });

            copper.RestoreState(new CopperExpeditionState());
            var monolith = Live("Monolitul de Cupru");
            var brush = Named(monolith, "Baleiaj de inducție");
            Check(!brush.gameObject.activeInHierarchy, "Unpowered windings have no energized contact");
            copper.RestoreState(new CopperExpeditionState { powered = true });
            Pose(copper, "_monolith", monolith.position);
            Check(brush.gameObject.activeInHierarchy, "Energized contact is visible when powered");
            Frame("05-monolitul", monolith.position + Vector3.up * 3.85f, 4.65f, monolith);
            copper.RestoreState(new CopperExpeditionState { powered = true, goldUnlocked = true });

            gold.RestoreState(new GoldExpeditionState());
            var station = Live("Soclu conductor 1");
            var packet = Named(station, "Curent spre obelisc");
            Check(!packet.gameObject.activeSelf, "Open circuit has no travelling current");
            gold.RestoreState(new GoldExpeditionState { installedConductors = 2 });
            Pose(gold, "_landmark", station.position, 2, false);
            Check(packet.gameObject.activeSelf && station.Find("Bobină montată/Poanson de turnare"), "Completed circuit and second press");
            Frame("06-conductorul", station.position + Vector3.up * 1.12f, 2.6f, station);
            var obelisk = Live("Obeliscul Aurifer");
            Pose(gold, "_landmark", obelisk.position, 2, false);
            Frame("07-obeliscul", obelisk.position + Vector3.up * 4.3f, 5.65f, obelisk);
            gold.RestoreState(new GoldExpeditionState { crystalUnlocked = true });

            CheckExtraction(folder, crystal);
            crystal.RestoreState(new CrystalExpeditionState { installedTowers = 3, fracturedSegments = 1 });
            var hydra = Live("Hidra Prismatică");
            Pose(crystal, "_landmark", hydra.position + Vector3.back * 8, 3, crystal.ActiveHead);
            Check(crystal.ActiveHead == 2 && hydra.Find("Hidră/Capul 3/Reflexie pe sol").gameObject.activeSelf &&
                !hydra.Find("Hidră/Capul 1/Reflexie pe sol").gameObject.activeSelf, "Real fracture selects only the east head");
            Frame("08-hidra", hydra.position + Vector3.up * 2.9f, 6.35f, hydra);
            crystal.RestoreState(new CrystalExpeditionState { meteoriteUnlocked = true });

            core.RestoreState(new CoreExpeditionState { meteoriteDelivered = CoreExpedition.MeteoriteDeliveryGoal * .75 });
            var crater = Live("Cicatrice de impact");
            var dial = Named(crater, "Acul comenzii");
            Pose(core, "_art", crater.position, 0, 0, 0f);
            var emptyReading = dial.localRotation;
            Pose(core, "_art", crater.position, 0, 0, .75f);
            Check(Quaternion.Angle(emptyReading, dial.localRotation) > 85f &&
                Named(crater,"Lot 3").GetComponent<Renderer>().sharedMaterial != Named(crater,"Lot 4").GetComponent<Renderer>().sharedMaterial,
                "Shipment dial and three lamps display 75 percent");
            Frame("09-cicatricea-de-impact", crater.position + Vector3.up * .74f, 2.77f, crater);
            var late = new CoreExpeditionState { regulatorInstalled = true, resonators = 3, seals = 1 };
            core.RestoreState(late);
            var reactor = Live("Ancoră Planetară");
            Pose(core, "_art", reactor.position, 3, 1, 1f);
            Check(!reactor.Find("Cuplajul sigiliului 1/Capac de siguranță").gameObject.activeSelf &&
                reactor.Find("Cuplajul sigiliului 2/Capac de siguranță").localPosition.z > .1f, "Only the next seal opens for a strike");
            Frame("10-reactorul", reactor.position + Vector3.up * 1.95f, 6.8f, reactor);
            late.seals = 3;
            late.shipmentSeconds = 24;
            core.RestoreState(late);
            var seed = Live("Pepiniera Colosului");
            Pose(core, "_art", seed.position, 3, 3, 1f);
            Check(seed.Find("Sămânță încărcată").gameObject.activeSelf && !seed.Find("Colosul tânăr").gameObject.activeSelf, "Charged seed before the final strike");
            Frame("11-samanta", seed.position + Vector3.up * .78f, 1.8f, seed);
            late.won = true;
            core.RestoreState(late);
            Check(seed.Find("Colosul tânăr").gameObject.activeSelf && !seed.Find("Sămânță încărcată").gameObject.activeSelf, "Young Colossus after the final strike");
            Frame("12-colosul-tanar", seed.position + Vector3.up * 1.9f, 2.76f, seed);
            sheet.Apply();
            string path = Path.Combine(folder, "obiective-campanie.png");
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            return $"{frames} campaign renders and three extraction states across six acts. {path}";
        }
        finally
        {
            Object.DestroyImmediate(sheet);
            forest.RestoreState(savedForest);
            copper.RestoreState(savedCopper);
            gold.RestoreState(savedGold);
            crystal.RestoreState(savedCrystal);
            core.RestoreState(savedCore);
        }

        void Frame(string name, Vector3 focus, float size, params Transform[] subjects)
        {
            Render(folder, name, subjects, focus, size, frames++, sheet);
        }
    }

    static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
    }

    static Transform Live(string name) => GameObject.Find(name)?.transform ?? throw new InvalidOperationException("Missing visible model: " + name);
    static Transform Named(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);
    static void Pose(Component host, string field, params object[] args)
    {
        var art = host.GetType().GetField(field, Methods).GetValue(host);
        art.GetType().GetMethod("Animate", Methods).Invoke(art, args);
    }

    static void CheckExtraction(string folder, CrystalExpedition crystal)
    {
        var economy = EconomyManager.Instance;
        var industry = (CrystalIndustryState)typeof(EconomyManager).GetMethod("CaptureCrystalIndustry", Methods).Invoke(economy, null);
        bool rig = industry.goldDrillBuilt;
        double timer = industry.towerSeconds;
        var series = new Texture2D(Width*3, Height, TextureFormat.RGB24, false);
        try
        {
            var first = Live("Soclu prismatic 1");
            var second = Live("Soclu prismatic 2");
            Vector3 view = first.position + Vector3.up * 1.15f;
            crystal.RestoreState(new CrystalExpeditionState());
            Check(first.GetComponent<SphereCollider>() && first.Find("Turn laser") && !first.Find("Turn laser").gameObject.activeSelf,
                "Socket remains the real dash target before installation");
            Mesh Face(int i) => Named(first, "Filon cu clemă optică " + i).GetComponent<MeshFilter>().sharedMesh;
            Check(Face(1)!=Face(2) && Face(1)!=Face(3) && Face(2)!=Face(3), "Three optical faces need distinct geometry");
            Render(folder, "13-soclu-neechipat", new[]{ first }, view, 3.64f, 0, series);
            crystal.RestoreState(new CrystalExpeditionState { installedTowers = 3 });
            Check(Named(first,"Cadru optic cu răcire prismatică").GetComponent<MeshFilter>().sharedMesh ==
                Named(second,"Cadru optic cu răcire prismatică").GetComponent<MeshFilter>().sharedMesh,
                "Installed tripods share a single staged geometry");
            var beam = Named(first, "Fascicul de extracție").GetComponent<MeshRenderer>();
            var lens = Named(first, "Lentilă").GetComponent<MeshRenderer>();
            industry.goldDrillBuilt = true;
            // End one real delivery phase so the next face is on the camera side of the tripod.
            industry.towerSeconds = EconomyManager.TowerPulseSeconds * .99;
            Pose(crystal, "_landmark", first.position, 3, -1);
            industry.towerSeconds = 0;
            Pose(crystal, "_landmark", first.position, 3, -1);
            Check(!beam.enabled, "Optics realign after delivery");
            Material cold = lens.sharedMaterial;
            Render(folder, "14-turn-intre-impulsuri", new[]{ first }, view, 3.64f, 1, series);
            industry.towerSeconds = EconomyManager.TowerPulseSeconds * .90;
            Pose(crystal, "_landmark", first.position, 3, -1);
            Check(beam.enabled && lens.sharedMaterial != cold && Named(first,"Carcasă optică cu aripioare de cristal"),
                "Charged tower projects from its detailed telescope into the ore face");
            Render(folder, "15-turn-extragere", new[]{ first }, view, 3.64f, 2, series);
            series.Apply();
            File.WriteAllBytes(Path.Combine(folder, "turnuri-prismatice.png"),series.EncodeToPNG());
        }
        finally
        {
            industry.goldDrillBuilt = rig;
            industry.towerSeconds = timer;
            Object.DestroyImmediate(series);
        }
    }

    // Copy only visible renderers. No behaviours, physics, UI, camera movement or temporary edits to the live models.
    static void Render(string folder, string name, Transform[] subjects, Vector3 focus, float size, int index, Texture2D sheet)
    {
        const int layer = 30;
        var stage = new GameObject("QA campaign models").transform;
        stage.position = Vector3.up * 350;
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Texture2D frame = null;
        try
        {
            var block = new MaterialPropertyBlock();
            int visible = 0;
            foreach (Transform subject in subjects)
                foreach (var original in subject.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!original.enabled || !original.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                    // This contact sheet frames one machine; the trunk cable continues to the Hydra hundreds of metres away.
                    if (index < 3 && sheet.height == Height && original.name == "Fibră optică") continue;
                    var copy = new GameObject(original.name, typeof(MeshFilter), typeof(MeshRenderer));
                    copy.layer = layer;
                    copy.transform.SetParent(stage, false);
                    copy.transform.SetLocalPositionAndRotation(original.transform.position - focus, original.transform.rotation);
                    copy.transform.localScale = original.transform.lossyScale;
                    copy.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    var renderer = copy.GetComponent<MeshRenderer>();
                    renderer.sharedMaterials = original.sharedMaterials;
                    original.GetPropertyBlock(block);
                    renderer.SetPropertyBlock(block);
                    visible++;
                }
            Check(visible >= 3, "Missing visible surfaces in " + name);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.layer = layer;
            floor.transform.SetParent(stage, false);
            floor.transform.localPosition = Vector3.down * (focus.y + .2f);
            floor.transform.localScale = new(96,.35f,96);
            floor.GetComponent<MeshRenderer>().sharedMaterial = MaterialPalette.Get(new(.16f,.19f,.19f));
            var camera = new GameObject("QA campaign camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetParent(stage, false);
            camera.transform.localPosition = new Vector3(.40f,.60f,-1f).normalized * (size * 3.9f);
            camera.transform.LookAt(stage.position);
            camera.enabled = false;
            camera.cullingMask = 1 << layer;
            camera.orthographic = true;
            camera.orthographicSize = size;
            camera.aspect = (float)Width / Height;
            camera.farClipPlane = size * 9f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new(.13f,.16f,.17f);
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            RenderTexture.active = target;
            frame = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var rect = new Rect(0,0,Width,Height);
            frame.ReadPixels(rect, 0, 0);
            frame.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), frame.EncodeToPNG());
            int columns = sheet.width / Width;
            sheet.ReadPixels(rect, index % columns * Width, (sheet.height / Height - 1 - index / columns) * Height, false);
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            if (frame) Object.DestroyImmediate(frame);
            Object.DestroyImmediate(stage.gameObject);
        }
    }
}
