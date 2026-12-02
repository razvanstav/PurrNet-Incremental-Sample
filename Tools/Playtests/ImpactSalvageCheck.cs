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

// Run in a fresh ForestPlaytest.PreviewMeteorite checkpoint, in either art style.
public static class ImpactSalvageCheck
{
    public static async Task<string> Run()
    {
        const string slotKey = "ForestPlaytest.SavePath";
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var player = PlayerSuck.LocalInstance;
        var save = SaveManager.Instance;
        var core = CoreExpedition.Instance;
        var econ = EconomyManager.Instance;
        string slot = SessionState.GetString(slotKey, "");
        var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !player || !save || string.IsNullOrEmpty(slot) || save.SaveFilePath != slot ||
            !folder.Equals(Path.GetDirectoryName(Path.GetFullPath(slot)), StringComparison.OrdinalIgnoreCase) ||
            !core || !core.Open || PlayerUpgrades.PiercingTier != 5 || core.CaptureState().salvage.winchLevel != 0 ||
            core.CaptureState().salvage.plates != 0 || MissionMapUI.IsOpen)
            throw new InvalidOperationException("Needs a fresh isolated meteorite checkpoint.");
        var body = player.GetComponent<Rigidbody>();
        var origin = body.position;
        bool gravity = body.useGravity;
        var home = ProceduralWorldRings.Instance.WorldCenter;
        var originalWindow = EditorWindow.focusedWindow;
        var oldKeyboard = Keyboard.current;
        var oldMouse = Mouse.current;
        var settings = InputSystem.settings;
        var routing = settings.editorInputBehaviorInPlayMode;
        var background = settings.backgroundBehavior;
        var checks = new List<string>();
        string scratch = Path.Combine(folder, "impact-" + Guid.NewGuid().ToString("N") + ".json");
        Keyboard keys = null;
        Mouse mouse = null;
        string snapshot = null;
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
        async Task Tap(Key key) { await Hold(key); await Hold(); }
        ImpactSalvageState State() => core.CaptureState().salvage;
        var yard = core.transform.Find("Șantierul craterului");
        var mill = yard.Find("Laminor de titan");
        var winch = yard.Find("Troliul craterului");
        var rope = yard.Find("Cablu de remorcare").GetComponent<LineRenderer>();
        var blocks = new[] { yard.Find("Bloc ușor"), yard.Find("Bloc compact"), yard.Find("Bloc masiv") };
        var layer = yard.Find("Laminor de titan/Placă între role");
        var savedUpgrades = Object.FindAnyObjectByType<PlayerUpgrades>();
        var controller = typeof(CoreExpedition).GetProperty("Salvage", hidden).GetValue(core);
        void Advance(double time) => controller.GetType().GetMethod("Advance", hidden).Invoke(controller, new object[] { time });
        void Reload()
        {
            typeof(SaveManager).GetField("_loaded", hidden).SetValue(save, false);
            save.LoadIfAvailable(savedUpgrades);
        }
        async Task Drive(Vector3 goal, Func<bool> arrived)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!arrived())
            {
                if (Time.realtimeSinceStartup > deadline)
                    throw new TimeoutException($"Cannot tow to {goal}. Robot {body.position}, cable {rope.enabled}, ore {State().oreInMill}.");
                var delta = goal - body.position;
                var held = new List<Key>(2);
                if (Mathf.Abs(delta.x) > .27f) held.Add(delta.x > 0 ? Key.D : Key.A);
                if (Mathf.Abs(delta.z) > .27f) held.Add(delta.z > 0 ? Key.W : Key.S);
                await Hold(held.ToArray());
            }
            await Hold();
        }
        async Task Hitch(int grade)
        {
            var block = blocks[grade];
            var towardsMill = Vector3.ProjectOnPlane(mill.position - block.position, Vector3.up).normalized;
            Stand(block.position + towardsMill * .8f + Vector3.up * .32f);
            await Frames(); await Tap(Key.V);
            Check($"V attaches the {grade + 1}-lot block", rope.enabled && block.gameObject.activeSelf);
        }
        async Task Feed(int grade)
        {
            var b = blocks[grade];
            var forward = Vector3.ProjectOnPlane(mill.position - b.position, Vector3.up).normalized;
            await Drive(mill.position + forward * 3.9f, () => !b.gameObject.activeSelf);
            Check("only the block entering the rollers releases the rope", !rope.enabled && State().blocks[grade].recovery > 0);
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
            double initialQuota = core.CaptureState().meteoriteDelivered;
            Check("old checkpoint starts with the bare winch and three real fragments", yard.gameObject.activeInHierarchy &&
                blocks.All(b => b && b.gameObject.activeSelf) && !winch.Find("Scripete dublu").gameObject.activeSelf);
            Stand(home);
            await Tap(Key.V);
            Check("work from the forest cannot attach or collect", !rope.enabled && State().oreInMill == 0);
            Stand(blocks[2].position + Vector3.right);
            await Tap(Key.V);
            Check("an unreinforced winch cannot pull a massive block", !rope.enabled && blocks[2].gameObject.activeSelf);
            await Hitch(0);
            var originalBlock = blocks[0].position;
            await Frames();
            Check("slack cable leaves the block at rest", (blocks[0].position - originalBlock).sqrMagnitude < .01f);
            Vector3 outward = (mill.position - originalBlock).normalized;
            await Drive(originalBlock + outward * 4.2f, () => (blocks[0].position - originalBlock).sqrMagnitude > 1f);
            var parked = blocks[0].position;
            await Tap(Key.V);
            parked = blocks[0].position;
            Check("dropping leaves the block on the ground", !rope.enabled && State().blocks[0].displacement.sqrMagnitude > .6f);
            save.SaveGame(); Reload(); await Frames();
            Check("a parked block resumes at the same place without duplicate ore", (blocks[0].position - parked).sqrMagnitude < .02f &&
                !rope.enabled && State().oreInMill == 0 && core.CaptureState().meteoriteDelivered == initialQuota);
            await Hitch(0);
            Stand(home); await Frames();
            Check("fast travel disconnects without teleporting the fragment", !rope.enabled && blocks[0].gameObject.activeSelf &&
                (blocks[0].position - parked).sqrMagnitude < .1f);
            await Hitch(0);
            var hud = GameObject.Find("Gameplay HUD").transform.Find("Tocător/Fișa plăcii de titan");
            await Until(() => hud.gameObject.activeInHierarchy, "No plate link at zero stock");
            await Hold(Key.LeftAlt);
            await Until(() => Cursor.lockState == CursorLockMode.None && !InputManager.Instance.GameControls.Move.enabled, "Alt did not free the pointer");
            await Click(hud);
            await Until(() => MissionMapUI.IsOpen, "Alt-click did not open the titanium page");
            await Hold();
            var window = GameObject.Find("Harta misiunilor").transform.Find("Window");
            var sheet = window.Find("Fișa plăcii de titan");
            var plot = window.Find("Harta expediției/Plan topografic").GetComponent<Image>();
            string Label(string path) => sheet.Find(path).GetComponent<TMP_Text>().text;
            bool At(Vector3 dest, string property = "_Destination")
            {
                var view = plot.material.GetVector("_View");
                var pin = plot.material.GetVector(property);
                var actual = home + new Vector3(view.x + view.z * pin.x, 0, view.y + view.z * pin.y);
                var bounds = plot.rectTransform.rect.size * .5f;
                return pin.z > .5f && Mathf.Abs(pin.x) < bounds.x && Mathf.Abs(pin.y) < bounds.y &&
                    new Vector2(actual.x - dest.x, actual.z - dest.z).sqrMagnitude < .02f;
            }
            Check("one click shows the real roller and winch together", sheet.gameObject.activeInHierarchy && At(mill.position) &&
                At(winch.position, "_Secondary") && Label("Piesă și stoc/Stoc").Contains("0 plăci") &&
                sheet.GetComponentInChildren<TitaniumPlateIcon>().canvasRenderer.GetMesh().vertexCount > 0);
            await Tap(Key.V);
            Check("menu input cannot detach or process the active load", rope.enabled && (parked - blocks[0].position).sqrMagnitude < .1f);
            await Click(sheet.Find("Troliu"));
            Check("first actual use and cost", At(winch.position) && Label("Loc") == "Scripete dublu" && Label("Materiale").Contains("0/1 placă"));
            await Tap(Key.Escape);
            await Feed(0);
            Check("one physical delivery counts four towards T6 and feeds four to the mill", core.CaptureState().meteoriteDelivered == initialQuota + 4 &&
                State().oreInMill == 4 && State().plates == 0 && layer.gameObject.activeSelf);
            await Until(() => State().rollingSeconds > .25, "Roller never turned");
            save.SaveGame(); Reload(); await Frames();
            Check("partial rolling and cooldown survive loading", State().rollingSeconds > 0 && State().oreInMill == 4 &&
                !blocks[0].gameObject.activeSelf && State().plates == 0);
            await Until(() => State().plates == 1, "First plate was not fabricated");
            Check("one stock plate is visible and the material was consumed exactly once", State().oreInMill == 0 &&
                mill.Find("Placă de titan").gameObject.activeInHierarchy && core.CaptureState().meteoriteDelivered == initialQuota + 4);
            Stand(winch.position + Vector3.back); await Tap(Key.V); await Tap(Key.V);
            Check("one plate fits a double pulley and repeated V cannot buy the next tier", State().plates == 0 && State().winchLevel == 1 &&
                winch.Find("Scripete dublu").gameObject.activeSelf && !winch.Find("Banda de titan").gameObject.activeSelf);
            for (int i = 0; i < 3; i++)
            {
                Advance(30); await Frames(); await Hitch(1); await Feed(1);
            }
            Advance(30); await Frames();
            Check("three compact loads produce six plates and contribute only their raw weight", State().plates == 6 &&
                core.CaptureState().meteoriteDelivered == initialQuota + 28);
            MissionMapUI.Instance.ShowTitaniumPlate(); await Frames();
            await Click(sheet.Find("Troliu"));
            Check("second bill and actual winch pin", Label("Loc") == "Tambur ranforsat" && Label("Materiale").Contains("6/6 plăci") && At(winch.position));
            foreach (var t in sheet.GetComponentsInChildren<TMP_Text>())
            {
                t.ForceMeshUpdate();
                if (t.isTextOverflowing) throw new Exception("Text overflow: " + t.name + " " + t.text);
            }
            await Tap(Key.Escape);
            Stand(winch.position + Vector3.back); await Tap(Key.V);
            Check("six plates reinforce the physical drum", State().winchLevel == 2 && State().plates == 0 && winch.Find("Banda de titan").gameObject.activeSelf);
            await Hitch(2); await Feed(2); Advance(20); await Frames();
            Check("the massive load becomes exactly three plates", State().plates == 3 && State().oreInMill == 0 &&
                core.CaptureState().meteoriteDelivered == initialQuota + 40);
            Stand(winch.position + Vector3.back);
            var before = econ.Credits;
            await Tap(Key.V);
            Check("dispatch spends finished stock for credits without counting the shipment twice", State().plates == 0 && econ.Credits > before &&
                core.CaptureState().meteoriteDelivered == initialQuota + 40);
            await Tap(Key.K);
            await Click(window.Find("Harta expediției/Impact"));
            await Click(window.Find("Jurnal/Fișa plăcii de titan"));
            await Click(sheet.Find("Troliu"));
            Check("journal shows dispatch after both upgrades", At(winch.position) && Label("Loc") == "Expedierea plăcilor");
            Stand(home);
            await Until(() => Mathf.Abs(plot.material.GetVector("_Robot").y) > plot.rectTransform.rect.height, "Map did not move to a distant player's view");
            var firstPin = (Vector2)plot.material.GetVector("_Destination");
            var secondPin = (Vector2)plot.material.GetVector("_Secondary");
            Check("both workstations stay readable when the map is opened from base", At(winch.position) && At(mill.position, "_Secondary") &&
                Vector2.Distance(firstPin, secondPin) > 30f);
            var research = ResearchManager.Instance;
            var levels = new List<SavedNodeLevel>();
            research.CollectSavedLevels(levels);
            var known = levels.Where(n => n.id != (int)ResearchId.AlloySmelterTech).ToList();
            research.ApplySavedLevels(known);
            var furnace = sheet.Find("Cuptor");
            await Until(() => !furnace.gameObject.activeSelf, "Unresearched furnace tab remained visible");
            known.Add(new SavedNodeLevel { id = (int)ResearchId.AlloySmelterTech, level = 1 });
            research.ApplySavedLevels(known);
            await Until(() => furnace.gameObject.activeInHierarchy, "Researched furnace tab did not appear");
            await Click(furnace);
            Check("researched alloy sales point to the furnace at base", At(AlloyRefineryController.Instance.BaseForgePosition) &&
                Label("Loc") == "Cuptorul din poiană");
            research.ApplySavedLevels(levels);
            await Tap(Key.Escape);
            Check("Escape restores the selected chapter", !sheet.gameObject.activeInHierarchy &&
                window.Find("Jurnal/Titlul misiunii").GetComponent<TMP_Text>().text == ExpeditionJournal.ChapterTitle(5));
            MissionMapUI.Instance.Hide();
            save.SaveGame();
            var away = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(scratch));
            away.lastSaveUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 60;
            away.coreExpedition.salvage.oreInMill = 8;
            away.coreExpedition.salvage.rollingSeconds = .5;
            away.coreExpedition.salvage.blocks[2].recovery = 26;
            File.WriteAllText(scratch, JsonUtility.ToJson(away));
            Reload();
            Check("offline rollers finish two plates and only previously delivered ore counts for T6", State().plates == 2 &&
                State().oreInMill == 0 && State().blocks[2].recovery == 0 && core.CaptureState().meteoriteDelivered == initialQuota + 40);
            save.SaveGame(); Reload();
            Check("reopening the finished batch does not mint extra plates", State().plates == 2 && State().oreInMill == 0);
            Debug.Log("Crater hauling, stock and titanium map passed.");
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
