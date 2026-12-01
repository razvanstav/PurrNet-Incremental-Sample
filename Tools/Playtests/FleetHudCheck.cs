using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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

public static class FleetHudCheck
{
    public static async Task<string> Run()
    {
        const string slotKey = "ForestPlaytest.SavePath";
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var save = SaveManager.Instance;
        string slot = SessionState.GetString(slotKey, "");
        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        if (!Application.isPlaying || !save || string.IsNullOrEmpty(slot) || save.SaveFilePath != slot ||
            !directory.Equals(Path.GetDirectoryName(Path.GetFullPath(slot)), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Run in an isolated ForestPlaytest slot.");

        var hud = Object.FindAnyObjectByType<RuntimeHUDBuilder>();
        var panel = GameObject.Find("Gameplay HUD/Contract").transform;
        var fleet = DroneFleetManager.Instance;
        var relays = FieldRelayManager.Instance;
        var economy = EconomyManager.Instance;
        var upgrades = Object.FindAnyObjectByType<PlayerUpgrades>();
        var body = PlayerSuck.LocalInstance.GetComponent<Rigidbody>();
        Vector3 startPosition = body.position;
        var loaded = typeof(SaveManager).GetField("_loaded", hidden);
        var delivered = (double[])typeof(DroneFleetManager).GetField("_delivered", hidden).GetValue(fleet);
        var hudRefresh = typeof(RuntimeHUDBuilder).GetMethod("RefreshTelemetry", hidden);
        var sync = typeof(DroneFleetManager).GetMethod("SyncDroneCount", hidden);
        var events = EventSystem.current;
        var previousSelection = events.currentSelectedGameObject;
        var oldKeyboard = Keyboard.current;
        var keys = InputSystem.AddDevice<Keyboard>();
        var hudCursor = typeof(RuntimeHUDBuilder).GetMethod("RefreshHudCursor", hidden);
        void HoldAlt(bool held)
        {
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, held ? new KeyboardState(Key.LeftAlt) : new KeyboardState());
            InputSystem.Update();
            hudCursor.Invoke(hud, new object[] { true });
        }
        string scratch = Path.Combine(directory, "fleet-hud-" + Guid.NewGuid().ToString("N") + ".json");
        var initialDelivered = (double[])delivered.Clone();
        string original = null;
        string Label(string name) => panel.Find(name).GetComponent<TMP_Text>().text;
        void Check(bool result, string name)
        {
            if (!result) throw new InvalidOperationException(name);
        }
        void Reload()
        {
            fleet.ResetFleet();
            loaded.SetValue(save, false);
            save.LoadIfAvailable(upgrades);
            sync.Invoke(fleet, null);
            hudRefresh.Invoke(hud, null);
            Canvas.ForceUpdateCanvases();
        }
        void StandNear(Vector3 machine)
        {
            body.transform.position = body.position = new Vector3(machine.x, body.position.y, machine.z - 2f);
            body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }
        async Task CheckWorldSign(string expectedTitle, bool compact, bool hasMoveKey = false)
        {
            var sign = Object.FindAnyObjectByType<MachineStatusSign>();
            var canvas = sign.GetComponent<Canvas>();
            var card = (RectTransform)sign.transform.Find("Plăcuță");
            float deadline = Time.realtimeSinceStartup + 6f;
            do
            {
                await Awaitable.NextFrameAsync();
                if (!canvas.enabled || card.Find("Utilaj").GetComponent<TMP_Text>().text != expectedTitle) continue;
                bool stateVisible = card.Find("Stare").gameObject.activeSelf;
                bool detailsVisible = card.Find("Detalii").gameObject.activeSelf;
                if (stateVisible == compact || detailsVisible == compact ||
                    !Mathf.Approximately(card.rect.height, compact ? 28f : 68f)) continue;
                Check(!compact || !card.Find("Indicator").gameObject.activeSelf, "Duplicate production meter visible.");
                if (hasMoveKey) Check(card.Find("Comandă").GetComponent<TMP_Text>().text.Contains("G"), "Move command disappeared.");
                return;
            } while (Time.realtimeSinceStartup < deadline);
            throw new InvalidOperationException($"Expected {(compact ? "compact" : "full")} nearby sign for {expectedTitle} (got " +
                $"{card.Find("Utilaj").GetComponent<TMP_Text>().text}, canvas={canvas.enabled}, height={card.rect.height}).");
        }
        async Task Click(string name)
        {
            // uGUI registers newly exposed graphics with its raycaster at the next canvas update.
            await Awaitable.NextFrameAsync();
            Canvas.ForceUpdateCanvases();
            var button = panel.Find(name).GetComponent<Button>();
            float deadline = Time.realtimeSinceStartup + 2.5f;
            while (button.isActiveAndEnabled && button.image.depth < 0 && Time.realtimeSinceStartup < deadline)
            {
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                await Task.Delay(20);
                Canvas.ForceUpdateCanvases();
            }
            var rt = (RectTransform)button.transform;
            var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var eventData = new PointerEventData(events) { position = RectTransformUtility.WorldToScreenPoint(camera, rt.TransformPoint(rt.rect.center)) };
            var hits = new List<RaycastResult>();
            events.RaycastAll(eventData, hits);
            Check(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == button.gameObject,
                $"The pointer cannot reach {name} at {eventData.position} ({Screen.width} × {Screen.height}), " +
                $"active={button.gameObject.activeInHierarchy}, hit={(hits.Count == 0 ? "none" : hits[0].gameObject.name)}; " +
                $"image depth={button.image.depth} cull={button.image.canvasRenderer.cull} raycast={button.image.raycastTarget}, " +
                $"panel={((RectTransform)panel).rect}, button={rt.rect}.");
            ExecuteEvents.Execute(button.gameObject, eventData, ExecuteEvents.pointerClickHandler);
            Canvas.ForceUpdateCanvases();
        }
        try
        {
            SessionState.SetString(slotKey, scratch);
            save.SaveGame();
            original = File.ReadAllText(scratch);
            var data = new GameSaveData();
            File.WriteAllText(scratch, JsonUtility.ToJson(data));
            Array.Clear(delivered, 0, delivered.Length);
            Reload();
            Check(!panel.Find("File").gameObject.activeSelf && Label("ContractText").Contains("opțional"),
                "New game should show the optional contract without empty fleet tabs.");
            data.upgradeLevels.Add(new SavedNodeLevel { id = (int)UpgradeType.DroneCount, level = 1 });
            data.upgradeLevels.Add(new SavedNodeLevel { id = (int)UpgradeType.FieldRelayCount, level = 2 });
            data.forestExpedition = new ForestExpeditionState { stage = ForestStage.Copper };
            File.WriteAllText(scratch, JsonUtility.ToJson(data));
            Reload();
            Check(panel.Find("File").gameObject.activeSelf && Label("Activitate").Contains("1 / 1"), "Active drone count.");
            var drones = (IList)typeof(DroneFleetManager).GetField("_drones", hidden).GetValue(fleet);
            var drone = (HarvestDrone)drones[0];
            var cargo = typeof(HarvestDrone).GetField("_cargoAmount", hidden);
            var state = typeof(HarvestDrone).GetField("_state", hidden);
            var unload = typeof(HarvestDrone).GetMethod("TryUnloadCargo", hidden);
            cargo.SetValue(drone, 13d);
            state.SetValue(drone, Enum.Parse(state.FieldType, "OrbitingFullSilo"));
            economy.DepositToSilo(ResourceType.Wood, economy.MaxSiloCapacity, true);
            Check(!(bool)unload.Invoke(drone, null), "Full silo refused the real drone delivery.");
            hudRefresh.Invoke(hud, null);
            Check(Label("Activitate").Contains("0 / 1") && Label("Detaliu").Contains("Siloz plin") &&
                Label("Detaliu").EndsWith("13") && Label("Context").EndsWith("0"), "Waiting cargo must remain in transit.");
            economy.TryConsumeResourceFromSilo(ResourceType.Wood, double.MaxValue);
            Check((bool)unload.Invoke(drone, null), "Freed silo accepted the drone's 13 units.");
            hudRefresh.Invoke(hud, null);
            Check(Label("Detaliu").EndsWith("0") && Label("Context").EndsWith("13"), "Only the accepted wood counts as delivered.");

            HoldAlt(true);
            Check(Cursor.lockState == CursorLockMode.None && Cursor.visible && !InputManager.Instance.GameControls.Attack.enabled,
                "Alt must release the pointer and suspend attacks while using the HUD.");
            await Click("File/Relee active");
            Check(Label("Activitate").Contains("Niciun"), "Empty relay tab.");
            Vector3 position = ProceduralWorldRings.Instance.WorldCenter + Vector3.right * 61f;
            Check(relays.TryDeployFieldRelay(position), "Start a construction site.");
            hudRefresh.Invoke(hud, null);
            Check(Label("Detaliu").Contains("montaj") && Label("File/Relee active/Nume").EndsWith("0"), "Construction is not a finished relay.");
            data.fieldRelays.Add(new SavedVector3 { x = position.x, z = position.z });
            data.fieldRelays.Add(new SavedVector3 { x = position.x, z = position.z + 32f });
            data.quarryRelayBuilt = true;
            var quarry = ProceduralWorldRings.Instance.WorldCenter + Vector3.right * 245f;
            data.quarryRelayPosition = new SavedVector3 { x = quarry.x, z = quarry.z };
            File.WriteAllText(scratch, JsonUtility.ToJson(data));
            Reload();
            StandNear(position);
            await Click("File/Relee active");
            Check(Label("Activitate").StartsWith("1/2") && Label("Context").Contains("Atrage"), "First of the two forest relays and its function.");
            await CheckWorldSign("Releu de câmp", true);
            await Click("Releul următor");
            Check(Label("Activitate").StartsWith("2/2"), "Second forest relay.");
            await CheckWorldSign("Releu de câmp", false); // Same name, different physical relay.
            await Click("File/Drone");
            Check(Label("File/Drone/Nume").EndsWith("1"), "The forestry drone is assigned to the forest.");
            StandNear(quarry);
            hudRefresh.Invoke(hud, null);
            Check(Label("Activitate").Contains("carieră") && Label("File/Drone/Nume").EndsWith("0") && Label("File/Relee active/Nume").EndsWith("1") &&
                !panel.Find("Releul următor").gameObject.activeInHierarchy, "Only the quarry relay is visible in copper.");
            await CheckWorldSign("Releu carieră", true, true);
            events.SetSelectedGameObject(panel.Find("File/Relee active").gameObject);
            var move = new AxisEventData(events) { moveDir = MoveDirection.Right };
            ExecuteEvents.Execute(events.currentSelectedGameObject, move, ExecuteEvents.moveHandler);
            ExecuteEvents.Execute(events.currentSelectedGameObject, new BaseEventData(events), ExecuteEvents.submitHandler);
            Check(panel.Find("ContractText").gameObject.activeInHierarchy, "Keyboard navigation and submit open the contract.");
            await CheckWorldSign("Releu carieră", false, true);
            StandNear(position);
            hudRefresh.Invoke(hud, null);
            Check(panel.Find("ContractText").gameObject.activeInHierarchy, "The contract remains selected when returning from the quarry.");
            await Click("File/Relee active");
            Check(Label("Activitate").Contains("/2") && Label("File/Relee active/Nume").EndsWith("2"),
                "Both forest relays reappear on the return trip.");
            HoldAlt(false);
            Check(InputManager.Instance.GameControls.Attack.enabled, "Letting go of Alt must restore game input.");
            foreach (var t in panel.GetComponentsInChildren<TMP_Text>())
            {
                t.ForceMeshUpdate();
                Check(!t.isTextOverflowing, "Clipped text: " + t.text);
            }
            return "PASS fleet HUD · drone cargo, construction, relay roles, mouse and keyboard tabs, compact world sign only for the selected machine, normal sign restored.";
        }
        finally
        {
            HoldAlt(false);
            InputSystem.RemoveDevice(keys);
            oldKeyboard?.MakeCurrent();
            body.position = startPosition;
            body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            if (original != null)
            {
                File.WriteAllText(scratch, original);
                Reload();
                Array.Copy(initialDelivered, delivered, delivered.Length);
            }
            SessionState.SetString(slotKey, slot);
            events.SetSelectedGameObject(previousSelection);
            if (File.Exists(scratch)) File.Delete(scratch);
        }
    }
}
