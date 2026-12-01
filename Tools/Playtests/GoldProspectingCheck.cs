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

// Run in a fresh ForestPlaytest.StartGold checkpoint via Unity Pipeline.
public static class GoldProspectingCheck
{
    public static async Task<string> Run()
    {
        const string saveKey = "ForestPlaytest.SavePath";
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var player = PlayerSuck.LocalInstance;
        var save = SaveManager.Instance;
        string slot = SessionState.GetString(saveKey, "");
        var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !player || !save || save.SaveFilePath != slot ||
            !folder.Equals(Path.GetDirectoryName(Path.GetFullPath(slot)), StringComparison.OrdinalIgnoreCase) ||
            !CopperExpedition.Instance.GoldUnlocked || GoldExpedition.Instance.CrystalUnlocked || MissionMapUI.IsOpen)
            throw new InvalidOperationException("Needs a fresh isolated Gold Frontier playtest.");
        var gold = GoldExpedition.Instance;
        var relays = FieldRelayManager.Instance;
        var econ = EconomyManager.Instance;
        var home = ProceduralWorldRings.Instance.WorldCenter;
        var body = player.GetComponent<Rigidbody>();
        var previousPosition = body.position;
        bool gravity = body.useGravity;
        var oldKeyboard = Keyboard.current;
        var oldMouse = Mouse.current;
        var settings = InputSystem.settings;
        var oldRouting = settings.editorInputBehaviorInPlayMode;
        var oldBackground = settings.backgroundBehavior;
        var oldWindow = EditorWindow.focusedWindow;
        string scratch = Path.Combine(folder, "gold-pan-" + Guid.NewGuid().ToString("N") + ".json");
        string snapshot = null;
        Keyboard keys = null;
        Mouse mouse = null;
        GameObject specimen = null;
        var checks = new List<string>();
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
        async Task Frames()
        {
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
        }
        async Task Until(Func<bool> done, string detail)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!done())
            {
                if (Time.realtimeSinceStartup > deadline) throw new TimeoutException(detail);
                await Awaitable.NextFrameAsync();
            }
        }
        async Task Hold(params Key[] held)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(held));
            await Frames();
        }
        async Task Rinse(float seconds)
        {
            await Hold(Key.V);
            var pan = gold.transform.Find("Sită de prospecțiune");
            Check("the pan is visible while V is held", pan && pan.gameObject.activeInHierarchy);
            float until = Time.time + seconds;
            await Until(() => Time.time >= until, "clock stopped during wash");
            await Hold();
        }
        async Task Click(Transform target)
        {
            if (!target || !target.gameObject.activeInHierarchy) throw new Exception("Inactive button " + target);
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)target;
            var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
            var point = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
                rect.TransformPoint(rect.rect.center));
            var events = EventSystem.current;
            var hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = point }, hits);
            if (hits.Count == 0 || ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) != target.gameObject)
                throw new Exception("Pointer cannot reach " + target.name);
            foreach (bool down in new[] { false, true, false })
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left, down));
                await Frames();
            }
        }
        try
        {
            SessionState.SetString(saveKey, scratch);
            save.SaveGame();
            snapshot = File.ReadAllText(scratch);
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keys = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            body.useGravity = false;
            int hit = player.GetComponent<PlayerDash>().damage;
            var rock = home + new Vector3(15, 20, 455);
            await Hold(Key.V); await Hold();
            Check("the detector stays dormant in the forest", !gold.transform.Find("Semnal aurifer") ||
                !gold.transform.Find("Semnal aurifer").gameObject.activeSelf);
            var field = gold.GoldEntryPosition + Vector3.forward * 72f;
            Stand(field);
            BaseMineable Closest(Vector3 point) => Object.FindObjectsByType<BaseMineable>()
                .Where(n => n.resourceType == ResourceType.Gold && n.currentHealth > 0 &&
                    BiomeRingCatalog.GetAtPosition(n.transform.position).ResourceType == ResourceType.Gold)
                .OrderBy(n => (n.transform.position - point).sqrMagnitude).FirstOrDefault();
            await Until(() => Closest(field) is {} n && (n.transform.position - field).sqrMagnitude < 1600f, "No live gold in the field");
            Stand(Closest(field).transform.position + new Vector3(1.7f, 0, -2.1f));
            await Frames();
            await Hold(Key.V); await Hold();
            var marked = gold.transform.Find("Semnal aurifer");
            var nearest = Closest(body.position);
            Check("crowded gold field selects its nearest real deposit", marked && nearest &&
                (marked.position - nearest.transform.position).sqrMagnitude < .04f);
            specimen = ProceduralNodeFactory.SpawnRingNode(BiomeRingCatalog.GetByResource(ResourceType.Gold), rock,
                Quaternion.identity, 1, BaseMineable.DefaultLootPrefab, ProceduralNodeFactory.ResolveResourceLayer(), hit * 4, .1);
            var deposit = specimen.GetComponent<BaseMineable>();
            Stand(rock + Vector3.back * 2.8f);
            await Frames();
            await Hold(Key.V); await Hold();
            var signal = gold.transform.Find("Semnal aurifer");
            Check("V detects a real gold node without mining it", signal && signal.gameObject.activeInHierarchy &&
                (signal.position - rock).sqrMagnitude < 1f && deposit.currentHealth == hit * 4);
            await Rinse(0);
            Check("tapping cannot mine", deposit.currentHealth == hit * 4);
            await Hold(Key.V);
            Stand(rock + Vector3.forward * 9f);
            await Frames(); await Hold();
            Check("walking away cancels the wash", deposit.currentHealth == hit * 4);
            Stand(rock + Vector3.back * 2.8f);
            await Rinse(.61f);
            Check("a short wash works one impact", deposit.currentHealth == hit * 3);
            await Rinse(1.16f);
            Check("a clean wash works two impacts on that node", deposit.currentHealth == hit);
            await Hold(Key.V);
            MissionMapUI.Instance.ShowGoldIngot();
            await Frames(); await Hold();
            Check("opening the map cancels the pan", deposit.currentHealth == hit &&
                !gold.transform.Find("Sită de prospecțiune").gameObject.activeInHierarchy);
            MissionMapUI.Instance.Hide();
            await Frames();
            await Rinse(1.98f);
            var drops = Object.FindObjectsByType<Loot>().Where(loot => loot.resourceType == ResourceType.Gold &&
                (loot.transform.position - rock).sqrMagnitude < 70f).ToArray();
            Check("a late wash finishes only once and pays the ordinary two-gold sample", !specimen &&
                Math.Abs(drops.Sum(d => d.stackAmount) + player.GetCarriedUnits(ResourceType.Gold) - 2) < .001);

            Stand(gold.GoldEntryPosition + Vector3.forward * 10);
            var link = GameObject.Find("Gameplay HUD").transform.Find("Tocător/Fișa lingoului");
            await Until(() => link && link.gameObject.activeInHierarchy, "No ingot link at zero stock");
            await Hold(Key.LeftAlt);
            await Until(() => Cursor.lockState == CursorLockMode.None && !InputManager.Instance.GameControls.Move.enabled,
                "Alt did not free the pointer");
            await Click(link);
            await Until(() => MissionMapUI.IsOpen, $"Alt + click failed (pointer {mouse.position.ReadValue()}, current mouse {Mouse.current?.deviceId}, " +
                $"test mouse {mouse.deviceId}, window {EditorWindow.focusedWindow?.titleContent.text}, selected {EventSystem.current.currentSelectedGameObject})");
            await Hold();
            var window = GameObject.Find("Harta misiunilor").transform.Find("Window");
            var sheet = window.Find("Fișa lingoului de aur");
            var plot = window.Find("Harta expediției/Plan topografic").GetComponent<Image>();
            string Label(string path) => sheet.Find(path).GetComponent<TMP_Text>().text;
            bool At(Vector3 dest)
            {
                var view = plot.material.GetVector("_View");
                var pin = plot.material.GetVector("_Destination");
                var p = home + new Vector3(view.x + view.z * pin.x, 0, view.y + view.z * pin.y);
                return pin.z > .5f && new Vector2(p.x - dest.x, p.z - dest.z).sqrMagnitude < .04f;
            }
            var mould = GameObject.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include)
                .First(m => m.name == "Lingou în matriță").transform;
            var ingot = mould.parent.Find("Lingou ștanțat");
            Check("sheet and icon identify the real first mould", sheet.gameObject.activeInHierarchy &&
                Label("Piesă și stoc/Producție").Contains("6") && At(mould.position) && !ingot.gameObject.activeSelf &&
                sheet.GetComponentInChildren<GoldIngotIcon>().canvasRenderer.GetMesh().vertexCount > 0);
            econ.DepositToSilo(ResourceType.Gold, EconomyManager.GoldPerIngot);
            await Until(() => mould.gameObject.activeSelf, "The mould never filled");
            await Until(() => econ.GoldIngots == 1 && ingot.gameObject.activeSelf && Label("Piesă și stoc/Stoc").Contains("1 lingou"), "The ingot was not cast");
            await Click(sheet.Find("Conductor"));
            Check("first socket and both actual bills", At(gold.RelaySitePosition(0)) && Label("Materiale").Contains("/270 lingouri") &&
                Label("Materiale").Contains("/75 bobine"));
            var mobile = gold.GoldEntryPosition + new Vector3(12, 0, 120);
            Check("first ingot commissions the mobile workshop", relays.TryDeployGoldRelay(mobile) && econ.GoldIngots == 0);
            typeof(FieldRelayManager).GetMethod("AdvanceConstruction", hidden).Invoke(relays, new object[] { FieldRelayManager.BuildSeconds });
            await Frames();
            await Click(sheet.Find("Turnătorie"));
            var newMould = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include).First(m => m.name == "Lingou în matriță").transform;
            Check("map follows the relocated physical mould", At(newMould.position) && (newMould.position - mobile).sqrMagnitude < 12f &&
                !newMould.parent.Find("Lingou ștanțat").gameObject.activeSelf);
            gold.RestoreState(new GoldExpeditionState { installedConductors = 1 });
            await Click(sheet.Find("Conductor"));
            Check("second socket replaces the first", At(gold.RelaySitePosition(1)) && Label("Materiale").Contains("/1600 lingouri") &&
                Label("Materiale").Contains("/195 bobine"));
            foreach (var t in sheet.GetComponentsInChildren<TMP_Text>())
            {
                t.ForceMeshUpdate();
                if (t.isTextOverflowing) throw new Exception("Text overflow: " + t.name + " " + t.text);
            }
            gold.RestoreState(new GoldExpeditionState { installedConductors = 2 });
            await Until(() => At(gold.ObeliskPosition) && Label("Loc") == "Circuit închis", "Completed circuit points to an old bill");
            await Hold(Key.Escape); await Hold();
            Check("Esc from HUD restores game input", !MissionMapUI.IsOpen && InputManager.Instance.GameControls.Move.enabled);
            await Hold(Key.K); await Hold();
            await Click(window.Find("Harta expediției/Aur"));
            await Click(window.Find("Jurnal/Fișa lingoului"));
            Check("K and the gold chapter open the same sheet", sheet.gameObject.activeInHierarchy);
            await Hold(Key.Escape); await Hold();
            Check("Esc returns to the selected gold chapter", !sheet.gameObject.activeInHierarchy &&
                window.Find("Jurnal/Titlul misiunii").GetComponent<TMP_Text>().text == ExpeditionJournal.ChapterTitle(3));
            await Click(window.Find("Jurnal/Fișa lingoului"));
            gold.RestoreState(new GoldExpeditionState { crystalUnlocked = true });
            await Until(() => Label("Loc") == "Pornirea sondei" && At(CrystalExpedition.Instance.CrystalEntryPosition), "Wrong route before the gold drill");
            typeof(EconomyManager).GetMethod("RestoreCrystalIndustry", hidden).Invoke(econ,
                new object[] { new CrystalIndustryState { goldDrillBuilt = true } });
            await Until(() => Label("Loc") == "Sonda auriferă" && At(GameObject.Find("Sondă auriferă").transform.position),
                "The map must point to the working drill after the crystal unlock");
            Check("post-Obelisk source switches to the actual automatic drill", Label("Piesă și stoc/Producție").Contains("8 s"));
            Debug.Log("Gold prospecting and ingot map passed.");
            return "PASS · " + string.Join(" | ", checks);
        }
        finally
        {
            if (MissionMapUI.IsOpen) MissionMapUI.Instance.Hide();
            if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            oldKeyboard?.MakeCurrent();
            oldMouse?.MakeCurrent();
            settings.editorInputBehaviorInPlayMode = oldRouting;
            settings.backgroundBehavior = oldBackground;
            if (specimen) Object.Destroy(specimen);
            if (snapshot != null)
            {
                File.WriteAllText(scratch, snapshot);
                typeof(SaveManager).GetField("_loaded", hidden).SetValue(save, false);
                save.LoadIfAvailable(Object.FindAnyObjectByType<PlayerUpgrades>());
            }
            SessionState.SetString(saveKey, slot);
            if (File.Exists(scratch)) File.Delete(scratch);
            body.useGravity = gravity;
            Stand(previousPosition);
            if (oldWindow) oldWindow.Focus();
        }
    }
}
