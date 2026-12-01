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

public static class CopperCoilMapCheck
{
    public static async Task<string> Run()
    {
        const string saveKey = "ForestPlaytest.SavePath";
        string slot = SessionState.GetString(saveKey, "");
        var save = SaveManager.Instance;
        var player = PlayerSuck.LocalInstance;
        var directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !player || !save || string.IsNullOrEmpty(slot) || slot != save.SaveFilePath ||
            !directory.Equals(Path.GetDirectoryName(Path.GetFullPath(slot)), StringComparison.OrdinalIgnoreCase) ||
            !ForestExpedition.Instance.CopperUnlocked || CopperExpedition.Instance.GoldUnlocked || MissionMapUI.IsOpen)
            throw new InvalidOperationException("Needs an isolated Copper Quarry checkpoint with the journal closed.");
        var econ = EconomyManager.Instance;
        var relays = FieldRelayManager.Instance;
        var forge = AlloyRefineryController.Instance;
        var body = player.GetComponent<Rigidbody>();
        var home = ProceduralWorldRings.Instance.WorldCenter;
        var initialPosition = body.position;
        var oldKeyboard = Keyboard.current;
        var oldMouse = Mouse.current;
        var oldFocus = EditorWindow.focusedWindow;
        var settings = InputSystem.settings;
        var routing = settings.editorInputBehaviorInPlayMode;
        var background = settings.backgroundBehavior;
        Keyboard keys = null;
        Mouse mouse = null;
        string scratch = Path.Combine(directory, "coil-map-" + Guid.NewGuid().ToString("N") + ".json");
        string snapshot = null;
        void Check(bool success, string detail)
        {
            if (!success) throw new InvalidOperationException(detail);
        }
        void Stand(Vector3 position)
        {
            position.y = initialPosition.y;
            body.linearVelocity = Vector3.zero;
            body.position = body.transform.position = position;
            Physics.SyncTransforms();
        }
        async Task Wait(Func<bool> condition, string detail)
        {
            float deadline = Time.realtimeSinceStartup + 12;
            do
            {
                await Awaitable.NextFrameAsync();
                if (condition()) return;
            } while (Time.realtimeSinceStartup < deadline);
            throw new TimeoutException(detail);
        }
        async Task Frames()
        {
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
        }
        async Task KeyboardState(params Key[] held)
        {
            InputSystem.QueueStateEvent(keys, new UnityEngine.InputSystem.LowLevel.KeyboardState(held));
            await Frames();
        }
        async Task Click(Transform button)
        {
            Check(button && button.GetComponent<Button>().IsInteractable() && button.gameObject.activeInHierarchy,
                "Missing active button " + button);
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button;
            var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
            var screen = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
                rect.TransformPoint(rect.rect.center));
            var events = EventSystem.current;
            var hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = screen }, hits);
            Check(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == button.gameObject,
                $"Pointer at {screen} cannot reach {button.name} (screen {Screen.width} x {Screen.height}; " +
                $"top {string.Join(", ", hits.Take(3).Select(h => h.gameObject.name))}; depth {button.GetComponent<Image>().depth}; locked {Cursor.lockState}).");
            var state = new MouseState { position = screen };
            InputSystem.QueueStateEvent(mouse, state);
            await Frames();
            InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, true));
            await Frames();
            InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, false));
            await Frames();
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
            econ.RestoreCopper(0, 0);
            var quarry = CopperExpedition.Instance.QuarryEntryPosition + Vector3.forward * 22;
            Stand(quarry);
            var link = GameObject.Find("Gameplay HUD").transform.Find("Tocător/Fișa bobinei");
            await Wait(() => link && link.gameObject.activeInHierarchy, "The material must be discoverable with zero coils.");
            await KeyboardState(Key.LeftAlt);
            await Click(link);
            await KeyboardState();
            await Wait(() => MissionMapUI.IsOpen, "Alt and clicking the material did not open its sheet.");
            var window = GameObject.Find("Harta misiunilor").transform.Find("Window");
            var sheet = window.Find("Fișa bobinei de cupru");
            var chart = window.Find("Harta expediției/Plan topografic").GetComponent<Image>();
            string Label(string path) => sheet.Find(path).GetComponent<TMP_Text>().text;
            Vector3 Target()
            {
                var view = chart.material.GetVector("_View");
                var pin = chart.material.GetVector("_Destination");
                Check(pin.z > .5f, "No physical destination on the map.");
                return home + new Vector3(pin.x * view.z + view.x, 0, pin.y * view.z + view.y);
            }
            bool PointsAt(Vector3 destination)
            {
                var point = Target();
                return new Vector2(point.x - destination.x, point.z - destination.z).sqrMagnitude < .04f;
            }
            Check(sheet.gameObject.activeInHierarchy && Label("Piesă și stoc/Producție").Contains("8") &&
                Label("Piesă și stoc/Stoc").Contains("0") && PointsAt(forge.BaseForgePosition),
                "First visit must explain the cost and point at the actual base forge.");
            var icon = sheet.GetComponentInChildren<CopperCoilIcon>();
            var graphic = icon.GetComponent<CanvasRenderer>();
            Canvas.ForceUpdateCanvases();
            Check(graphic.GetMesh() && graphic.GetMesh().vertexCount > 30 && !icon.raycastTarget, "Illustrated spool must draw and allow clicks.");
            var rack = GameObject.Find("AlloyRefinery_Furnace").transform.Find("Rastel de răcire/Bobină de cupru");
            Check(rack && !rack.gameObject.activeSelf, "The cooling rack should start empty.");
            econ.RestoreCopper(8, 0);
            await Wait(() => econ.CopperOre == 0 && econ.CopperCoils == 1 && rack.gameObject.activeSelf &&
                Label("Piesă și stoc/Stoc").Contains("1 bobină"), "One live batch did not produce both a visible spool and an updated inventory.");
            var mesh = rack.GetComponent<MeshFilter>().sharedMesh;
            Check(mesh && mesh.subMeshCount >= 3, "The spool on the cooling rack needs wire and flange geometry.");
            await Click(sheet.Find("Filon"));
            await Wait(() =>
            {
                var target = Target();
                return Object.FindObjectsByType<BaseMineable>().Any(n => n.resourceType == ResourceType.Copper && n.currentHealth > 0 &&
                    new Vector2(n.transform.position.x - target.x, n.transform.position.z - target.z).sqrMagnitude < .04f);
            }, "The Filon route does not mark a live deposit in the quarry.");
            await Click(sheet.Find("Circuit"));
            Check(Label("Acțiune").Length > 0 && Label("Loc").Length > 0 && BiomeRingCatalog.GetAtPosition(Target()).RingNumber == 2,
                "Circuit must explain the current use and point to a real quarry construction site.");
            relays.RestoreQuarryRelay(true, quarry);
            await Click(sheet.Find("Pană"));
            Check(PointsAt(relays.QuarryRelayPosition) && Label("Acțiune").Contains("V"), "The nearby quarry must be a working wedge station.");
            await Click(sheet.Find("Producție"));
            Check(PointsAt(forge.BaseForgePosition), "The production button should return to the physical furnace.");
            foreach (var t in sheet.GetComponentsInChildren<TMP_Text>())
            {
                t.ForceMeshUpdate();
                Check(!t.isTextOverflowing, "Material page text overflow: " + t.name + " " + t.text);
            }
            await KeyboardState(Key.Escape);
            await KeyboardState();
            await Wait(() => !MissionMapUI.IsOpen && InputManager.Instance.GameControls.Attack.enabled, "Escape did not restore game controls.");
            await KeyboardState(Key.V);
            await KeyboardState();
            await Wait(() => econ.HasCopperWedge && econ.CopperCoils == 0 && !rack.gameObject.activeSelf,
                "Spending the coil did not clear the world rack.");
            await KeyboardState(Key.K);
            await KeyboardState();
            await Click(window.Find("Harta expediției/Cupru"));
            string chapter = window.Find("Jurnal/Titlul misiunii").GetComponent<TMP_Text>().text;
            var journalLink = window.Find("Jurnal/Fișa bobinei");
            await Click(journalLink);
            Check(sheet.gameObject.activeInHierarchy, "The journal link should open the same sheet.");
            await KeyboardState(Key.Escape);
            await KeyboardState();
            Check(MissionMapUI.IsOpen && window.Find("Jurnal").gameObject.activeInHierarchy &&
                window.Find("Jurnal/Titlul misiunii").GetComponent<TMP_Text>().text == chapter,
                "Escape from the material sheet should restore the selected copper chapter.");
            await Click(journalLink);
            await Click(sheet.Find("Înapoi la jurnal"));
            Check(window.Find("Jurnal").gameObject.activeInHierarchy && !sheet.gameObject.activeInHierarchy &&
                window.Find("Jurnal/Titlul misiunii").GetComponent<TMP_Text>().text == chapter, "Return to journal lost the selected chapter.");
            return "PASS · HUD Alt+click and K journal, illustrated coil, proximity targets, live 8 Cu → 1 bobină, visible stock and spending.";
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
                typeof(SaveManager).GetField("_loaded", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(save, false);
                save.LoadIfAvailable(Object.FindAnyObjectByType<PlayerUpgrades>());
            }
            SessionState.SetString(saveKey, slot);
            if (File.Exists(scratch)) File.Delete(scratch);
            Stand(initialPosition);
            if (oldFocus) oldFocus.Focus();
        }
    }
}
