using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProgressiveSample;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Unity Pipeline: run in a fresh ForestPlaytest.StartCrystal checkpoint.
public static class CrystalFacetCheck
{
    public static async Task<string> Run()
    {
        const string slotKey = "ForestPlaytest.SavePath";
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var player = PlayerSuck.LocalInstance;
        var save = SaveManager.Instance;
        var cave = CrystalExpedition.Instance;
        var econ = EconomyManager.Instance;
        var relays = FieldRelayManager.Instance;
        string slot = SessionState.GetString(slotKey, "");
        var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !player || !save || save.SaveFilePath != slot || string.IsNullOrEmpty(slot) ||
            !folder.Equals(Path.GetDirectoryName(Path.GetFullPath(slot)), StringComparison.OrdinalIgnoreCase) ||
            !cave || cave.InstalledTowers != 0 || !GoldExpedition.Instance.CrystalUnlocked || econ.GoldDrillBuilt ||
            econ.PhotonicCapacitors != 0 || MissionMapUI.IsOpen)
            throw new InvalidOperationException("Needs a fresh isolated Crystal Caverns checkpoint.");
        var home = ProceduralWorldRings.Instance.WorldCenter;
        var body = player.GetComponent<Rigidbody>();
        var origin = body.position;
        bool gravity = body.useGravity;
        var originalWindow = EditorWindow.focusedWindow;
        var oldKeyboard = Keyboard.current;
        var oldMouse = Mouse.current;
        var settings = InputSystem.settings;
        var routing = settings.editorInputBehaviorInPlayMode;
        var background = settings.backgroundBehavior;
        string scratch = Path.Combine(folder, "facets-" + Guid.NewGuid().ToString("N") + ".json");
        string snapshot = null;
        var checks = new List<string>();
        Keyboard keys = null;
        Mouse mouse = null;
        GameObject specimen = null, neighbour = null;
        void Check(string name, bool pass)
        {
            if (!pass) throw new InvalidOperationException(name);
            checks.Add(name);
        }
        void Stand(Vector3 point)
        {
            body.linearVelocity = Vector3.zero;
            body.position = body.transform.position = point;
            Physics.SyncTransforms();
        }
        async Task Frames() { await Awaitable.NextFrameAsync(); await Awaitable.NextFrameAsync(); }
        async Task Until(Func<bool> done, string reason)
        {
            float deadline = Time.realtimeSinceStartup + 10;
            while (!done())
            {
                if (Time.realtimeSinceStartup >= deadline) throw new TimeoutException(reason);
                await Awaitable.NextFrameAsync();
            }
        }
        async Task Hold(params Key[] held)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(held));
            await Frames();
        }
        async Task Click(Transform target)
        {
            if (!target || !target.gameObject.activeInHierarchy) throw new Exception("Unavailable button " + target);
            await Frames(); // Let the window fit the Game view before computing screen coordinates.
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)target;
            var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
            var point = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
                rect.TransformPoint(rect.rect.center));
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
            if (hits.Count == 0 || ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) != target.gameObject)
                throw new Exception($"Pointer cannot reach {target.name} at {point} in {Screen.width}x{Screen.height}. Hit " +
                    string.Join(", ", hits.Take(3).Select(h => h.gameObject.name)));
            foreach (bool down in new[] { false, true, false })
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left, down));
                await Frames();
            }
        }
        try
        {
            SessionState.SetString(slotKey, scratch);
            save.SaveGame();
            snapshot = File.ReadAllText(scratch);
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keys = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            body.useGravity = false;
            Transform Light() => cave.transform.Find("Refracție pe cristal");
            Stand(home);
            await Hold(Key.V); await Hold();
            Check("V outside the cavern cannot light a crystal", !Light() || !Light().gameObject.activeSelf);
            var field = cave.CrystalEntryPosition + Vector3.forward * 54;
            Stand(field);
            BaseMineable Nearest(Vector3 p) => Object.FindObjectsByType<BaseMineable>()
                .Where(n => n.resourceType == ResourceType.Crystal && n.currentHealth > 0 &&
                    BiomeRingCatalog.GetAtPosition(n.transform.position).ResourceType == ResourceType.Crystal)
                .OrderBy(n => (n.transform.position - p).sqrMagnitude).FirstOrDefault();
            await Until(() => Nearest(field) is {} n && (n.transform.position - field).sqrMagnitude < 1600f, "No live crystal in the cavern");
            Stand(Nearest(field).transform.position + Vector3.back * 1.65f);
            await Frames();
            await Hold(Key.V); await Hold();
            var light = Light();
            Check("a natural deposit lights one triangle of its own mesh", light && light.gameObject.activeSelf &&
                (light.position - Nearest(body.position).transform.position).sqrMagnitude < .04f &&
                light.Find("Fațetă luminată").GetComponent<MeshFilter>().sharedMesh.vertexCount == 3);
            var naturalMark = light.Find("Romb de aliniere");
            Vector3 firstRay = naturalMark.position;
            var outward = Vector3.ProjectOnPlane(firstRay - light.position, Vector3.up).normalized;
            Stand(firstRay + outward * 2.45f + Vector3.up * .55f);
            await Frames();
            var toward = -outward;
            var move = new List<Key>();
            if (Mathf.Abs(toward.x) > .38f) move.Add(toward.x > 0 ? Key.D : Key.A);
            if (Mathf.Abs(toward.z) > .38f) move.Add(toward.z > 0 ? Key.W : Key.S);
            await Hold(move.ToArray());
            try { await Until(() => naturalMark.position != firstRay, "Walking into the natural light did not reflect the beam"); }
            finally { await Hold(); }
            Check("walking into a natural light with WASD moves the reflection", light.gameObject.activeInHierarchy);

            var rock = home + new Vector3(15, 20, 761);
            Stand(rock);
            await Frames();
            var ring = BiomeRingCatalog.GetByResource(ResourceType.Crystal);
            int hit = player.GetComponent<PlayerDash>().damage;
            GameObject Spawn(Vector3 point) => ProceduralNodeFactory.SpawnRingNode(ring, point, Quaternion.Euler(0,32,0),
                1, BaseMineable.DefaultLootPrefab, ProceduralNodeFactory.ResolveResourceLayer(), hit * 6, .1);
            specimen = Spawn(rock);
            neighbour = Spawn(rock + Vector3.right * 5.5f);
            var ore = specimen.GetComponent<BaseMineable>();
            var other = neighbour.GetComponent<BaseMineable>();
            Stand(rock + Vector3.back * 2.8f);
            await Hold(Key.V); await Hold();
            var mark = light.Find("Romb de aliniere");
            Vector3 first = mark.position;
            Check("V selects without mining", light.gameObject.activeSelf && (light.position - rock).sqrMagnitude < .01f && ore.currentHealth == hit * 6);
            await Hold(Key.V); await Hold();
            Check("standing still and pressing again cannot extract", mark.position == first && ore.currentHealth == hit * 6);
            MissionMapUI.Instance.ShowPhotonicCapacitor();
            var window = GameObject.Find("Harta misiunilor").transform.Find("Window");
            var sheet = window.Find("Fișa condensatorului fotonic");
            var plot = window.Find("Harta expediției/Plan topografic").GetComponent<Image>();
            string Label(string path) => sheet.Find(path).GetComponent<TMP_Text>().text;
            bool At(Vector3 dest, string property = "_Destination")
            {
                var view = plot.material.GetVector("_View");
                var pin = plot.material.GetVector(property);
                var p = home + new Vector3(view.x + view.z * pin.x, 0, view.y + view.z * pin.y);
                var bounds = plot.rectTransform.rect.size * .5f;
                return pin.z > .5f && Mathf.Abs(pin.x) < bounds.x && Mathf.Abs(pin.y) < bounds.y &&
                    new Vector2(p.x - dest.x, p.z - dest.z).sqrMagnitude < .04f;
            }
            await Click(sheet.Find("Fațete"));
            Stand(first);
            await Frames();
            Check("the facet pin matches the light and a menu cannot advance it", At(first) && mark.position == first && Label("Materiale").Contains("0/3"));
            MissionMapUI.Instance.Hide();
            await Until(() => mark.position != first, "first alignment not accepted");
            Vector3 second = mark.position;
            await Frames();
            Check("one side cannot count twice", mark.position == second && ore.currentHealth == hit * 6);
            Stand(second); await Frames();
            Vector3 third = mark.position;
            Check("three different sides are needed", (third - first).sqrMagnitude > 3 && (third - second).sqrMagnitude > 3 && ore.currentHealth == hit * 6);
            Stand(third); await Frames();
            Check("one closed path deals three impacts to one vein", ore.currentHealth == hit * 3 && other.currentHealth == hit * 6);
            for (int i = 0; i < 3; i++) { Stand(mark.position); await Frames(); }
            var drops = Object.FindObjectsByType<Loot>().Where(d => d.resourceType == ResourceType.Crystal && (d.transform.position - rock).sqrMagnitude < 80f);
            Check("two circuits produce exactly one ordinary five-crystal drop", !specimen && !light.gameObject.activeSelf &&
                Math.Abs(drops.Sum(d => d.stackAmount) + player.GetCarriedUnits(ResourceType.Crystal) - 5) < .001 && other.currentHealth == hit * 6);

            Stand(cave.CrystalEntryPosition + Vector3.forward * 9f);
            var link = GameObject.Find("Gameplay HUD").transform.Find("Tocător/Fișa condensatorului");
            await Until(() => link.gameObject.activeInHierarchy, "No capacitor link at zero stock");
            await Hold(Key.LeftAlt);
            await Until(() => Cursor.lockState == CursorLockMode.None && !InputManager.Instance.GameControls.Move.enabled, "Alt did not release cursor");
            await Click(link);
            await Until(() => MissionMapUI.IsOpen, "Alt-click did not open the sheet");
            await Hold();
            Transform Cell() => Object.FindObjectsByType<MeshFilter>().First(m => m.name == "Condensator la încărcare").transform;
            var cell = Cell();
            Transform Output(Transform cellAt) => cellAt.parent.parent.Find("Suport de ieșire/Condensator încărcat");
            Check("HUD opens with both the actual entry socket and the first tower on screen at zero stock", sheet.gameObject.activeInHierarchy &&
                At(cell.position) && At(cave.TowerPosition(0), "_Secondary") &&
                !Output(cell).gameObject.activeSelf && Label("Piesă și stoc/Producție").Contains("5") &&
                sheet.GetComponentInChildren<PhotonicCapacitorIcon>().canvasRenderer.GetMesh().vertexCount > 0);
            econ.DepositToSilo(ResourceType.Crystal, EconomyManager.CrystalPerCapacitor);
            await Until(() => cell.Find("Dielectric luminos").localScale.y > .05f, "Charge never became visible");
            await Until(() => econ.PhotonicCapacitors == 1 && Output(cell).gameObject.activeSelf && Label("Piesă și stoc/Stoc").Contains("1 condensator"), "First charge missing");
            var mobile = cave.CrystalEntryPosition + new Vector3(10, 0, 76);
            Check("first capacitor spends once and the original press stays active during assembly", relays.TryDeployCrystalRelay(mobile) &&
                econ.PhotonicCapacitors == 0 && At(cell.position));
            void Build(float seconds) => typeof(FieldRelayManager).GetMethod("AdvanceConstruction", hidden).Invoke(relays, new object[] { seconds });
            Build(FieldRelayManager.BuildSeconds);
            await Until(() => !cell && At(Cell().position), "Pin did not move to commissioned press");
            cell = Cell();
            var relocated = mobile + Vector3.right * 17;
            Check("a relocation keeps the working socket", relays.TryDeployCrystalRelay(relocated) && At(cell.position));
            Build(FieldRelayManager.RelocationSeconds);
            await Until(() => !cell && At(Cell().position), "Pin did not follow relocation");
            cell = Cell();
            await Click(sheet.Find("Turn"));
            for (int towers = 0; towers < CrystalExpedition.TowerCount; towers++)
            {
                cave.RestoreState(new CrystalExpeditionState { installedTowers = towers });
                await Until(() => At(cave.TowerPosition(towers)) && At(cell.position, "_Secondary") && Label("Materiale").Contains("/" + cave.NextCapacitorCost + " condensatoare") &&
                    Label("Materiale").Contains("/" + cave.NextIngotCost + " lingouri"), "Wrong pin or bill for tower " + (towers + 1));
                foreach (var t in sheet.GetComponentsInChildren<TMP_Text>())
                {
                    t.ForceMeshUpdate();
                    if (t.isTextOverflowing) throw new Exception("Text overflow: " + t.name + " " + t.text);
                }
            }
            Check("all three sockets show their live two-material bills", true);
            cave.RestoreState(new CrystalExpeditionState { installedTowers = 3 });
            await Until(() => At(cave.HeadPosition(cave.ActiveHead)) && Label("Materiale").Contains("12/12"), "Hydra pin missing");
            cave.RestoreState(new CrystalExpeditionState { installedTowers = 3, fracturedSegments = 1 });
            await Until(() => At(cave.HeadPosition(cave.ActiveHead)) && Label("Materiale").Contains("11/12"), "Hydra pin did not follow head");
            cave.RestoreState(new CrystalExpeditionState { meteoriteUnlocked = true });
            await Until(() => At(cave.TowerPosition(2)) && Label("Materiale").Contains("3/3"), "Stale bill after Hydra");
            await Click(sheet.Find("Încărcare"));
            typeof(EconomyManager).GetMethod("AdvanceCrystalIndustry", hidden).Invoke(econ, new object[] { (double)EconomyManager.TowerPulseSeconds });
            await Until(() => At(cell.position) && Label("Acțiune").Contains("Turnurile") && cell.Find("Dielectric luminos").localScale.y > .05f,
                "Automatic crystal no longer lights the press after Hydra");
            Check("post-Hydra tower feed charges the actual mobile press", true);
            await Hold(Key.Escape); await Hold();
            Check("Escape from the HUD restores movement", !MissionMapUI.IsOpen && InputManager.Instance.GameControls.Move.enabled);
            await Hold(Key.K); await Hold();
            await Click(window.Find("Harta expediției/Cristal"));
            await Click(window.Find("Jurnal/Fișa condensatorului"));
            Check("the crystal chapter opens the same live press", sheet.gameObject.activeInHierarchy && At(cell.position));
            await Hold(Key.Escape); await Hold();
            Check("Escape returns to the selected chapter", !sheet.gameObject.activeInHierarchy &&
                window.Find("Jurnal/Titlul misiunii").GetComponent<TMP_Text>().text == ExpeditionJournal.ChapterTitle(4));
            Debug.Log("Crystal refraction and capacitor map passed.");
            return (ForestArtStyle.Detailed ? "Detailed" : "Classic") + " PASS · " + string.Join(" | ", checks);
        }
        finally
        {
            if (MissionMapUI.IsOpen) MissionMapUI.Instance.Hide();
            if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            oldKeyboard?.MakeCurrent();
            oldMouse?.MakeCurrent();
            settings.editorInputBehaviorInPlayMode = routing;
            settings.backgroundBehavior = background;
            if (specimen) Object.Destroy(specimen);
            if (neighbour) Object.Destroy(neighbour);
            if (snapshot != null)
            {
                File.WriteAllText(scratch, snapshot);
                typeof(SaveManager).GetField("_loaded", hidden).SetValue(save, false);
                save.LoadIfAvailable(Object.FindAnyObjectByType<PlayerUpgrades>());
            }
            SessionState.SetString(slotKey, slot);
            if (File.Exists(scratch)) File.Delete(scratch);
            body.useGravity = gravity;
            Stand(origin);
            if (originalWindow) originalWindow.Focus();
        }
    }
}
