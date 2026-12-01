using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProgressiveSample;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

// Run in Tools > Playtests > Forest to Copper (Fresh Save).
public static class MissionMapCheck
{
    static bool running;
    static readonly BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    public static string Start()
    {
        var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        var player = PlayerSuck.LocalInstance;
        if (!Application.isPlaying || !player || !MissionMapUI.Instance || !TacticalRadarUI.Instance ||
            !ForestExpedition.Instance || ForestExpedition.Instance.Stage != ForestStage.Gather ||
            !SaveManager.Instance || string.IsNullOrEmpty(slot) || MissionMapUI.IsOpen ||
            !InputManager.Instance.GameControls.Suck.enabled || player.currentCapacity != 0 ||
            !string.Equals(Path.GetDirectoryName(Path.GetFullPath(slot)), dir, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(Path.GetFullPath(SaveManager.Instance.SaveFilePath), Path.GetFullPath(slot), StringComparison.OrdinalIgnoreCase))
            return "Open the isolated Forest to Copper (Fresh Save), with an idle player and the menus closed.";
        if (running) return "Mission map check already running.";
        running = true;
        string report = Path.Combine(dir, "mission-map.txt");
        _ = Check(player, slot, report);
        return "Started. Report in " + report;
    }

    static async Task Check(PlayerSuck player, string slot, string report)
    {
        var forest = ForestExpedition.Instance;
        var oldState = JsonUtility.FromJson<ForestExpeditionState>(JsonUtility.ToJson(forest.CaptureState()));
        byte[] oldSlot = File.Exists(slot) ? File.ReadAllBytes(slot) : null;
        var oldWindow = EditorWindow.focusedWindow;
        var oldKeyboard = Keyboard.current;
        var settings = InputSystem.settings;
        var routing = settings.editorInputBehaviorInPlayMode;
        var background = settings.backgroundBehavior;
        var radar = TacticalRadarUI.Instance;
        var radarVisible = typeof(TacticalRadarUI).GetField("_visible", PrivateInstance);
        bool oldRadar = radar.IsRadarVisible, oldMagnet = PlayerSuck.AutoMagnetEnabled;
        var body = player.GetComponent<Rigidbody>();
        Vector3 position = body.position, velocity = body.linearVelocity, spin = body.angularVelocity;
        Quaternion rotation = body.rotation;
        Keyboard keys = null;
        try
        {
            File.WriteAllText(report, "START mission journal and world coordinates\n");
            void Passed(string message) => File.AppendAllText(report, "OK " + message + "\n");
            var view = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            EditorWindow.GetWindow(view).Focus();
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keys = InputSystem.AddDevice<Keyboard>();
            radarVisible.SetValue(radar, true);
            PlayerSuck.AutoMagnetEnabled = false;
            await Press(keys, Key.K);
            await Until(() => MissionMapUI.IsOpen && !InputManager.Instance.GameControls.Suck.enabled, "K opens map");
            var map = GameObject.Find("Harta misiunilor").transform;
            var journal = map.Find("Window/Jurnal");
            var chart = map.Find("Window/Harta expediției");
            var plot = chart.Find("Plan topografic").GetComponent<Image>();
            TMP_Text Title() => journal.Find("Titlul misiunii").GetComponent<TMP_Text>();
            void VerifyMap(MissionObjective mission)
            {
                Canvas.ForceUpdateCanvases();
                Require(Title().text == mission.Title, "Wrong mission title in journal.");
                Require(journal.Find("Poveste").GetComponent<TMP_Text>().text == mission.Story, "Wrong story in journal.");
                foreach (var t in journal.GetComponentsInChildren<TMP_Text>())
                {
                    if (string.IsNullOrEmpty(t.text)) continue;
                    t.ForceMeshUpdate();
                    Require(!t.isTextOverflowing, $"Overflow in {t.name}: {t.text}");
                }
                if (!mission.HasTarget) return;
                var material = plot.material;
                var viewData = material.GetVector("_View");
                var pin = material.GetVector("_Destination");
                var world = ProceduralWorldRings.Instance.WorldCenter;
                Vector2 actual = new Vector2(pin.x, pin.y) * viewData.z + new Vector2(viewData.x + world.x, viewData.y + world.z);
                Require(pin.z > .5f && Vector2.Distance(actual, new Vector2(mission.Position.x, mission.Position.z)) < .1f,
                    $"Map pin {actual} does not resolve to {mission.Landmark} at {mission.Position}.");
            }
            Require(ExpeditionJournal.TryGetCurrent(out var first), "Missing first mission.");
            void VerifyGatherRoute()
            {
                // The forest streams in while the guide is open. The closest marked tree can change.
                Require(ExpeditionJournal.TryGetCurrent(out var current) && current.Title == first.Title &&
                    ExpeditionJournal.TryGetFieldObjective(out var field) && field.Title == current.Title,
                    "The opening expedition should also be the active forest activity.");
                VerifyMap(current);
            }
            VerifyGatherRoute();
            var terrain = chart.GetComponentInChildren<MissionMapTerrain>();
            Canvas.ForceUpdateCanvases();
            var terrainRenderer = terrain ? terrain.GetComponent<CanvasRenderer>() : null;
            Require(terrainRenderer && terrainRenderer.GetMesh() && terrainRenderer.GetMesh().vertexCount > 0,
                "The local map did not render any harvested-world landmarks.");
            Passed("K and first mission, actual map coordinates, input capture and text fit");

            chart.Find("Legendă").GetComponent<Button>().onClick.Invoke();
            var guide = map.Find("Window/Legenda jocului");
            var sectors = guide.Find("Cuprins/Capitole").GetComponent<ScrollRect>();
            var reader = guide.Find("Textul paginii").GetComponent<ScrollRect>();
            var chapters = sectors.content.GetComponentsInChildren<Button>();
            var article = reader.content.GetComponentInChildren<TMP_Text>();
            Require(guide.gameObject.activeInHierarchy && !chart.gameObject.activeInHierarchy &&
                chapters.Length >= 12 && chapters.Any(b => b.name == "VI · Miezul și finalul"), "Guide or chapters unavailable.");
            bool scrollable = false;
            foreach (var entry in chapters)
            {
                entry.onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                if (entry.name == "Fișa fiecărui nivel")
                {
                    var lookup = guide.Find("Fișele pieselor/GuideLevelLookup");
                    Require(lookup && lookup.gameObject.activeInHierarchy && !reader.gameObject.activeInHierarchy, "Missing level selector.");
                    Button Control(string name) => lookup.Find(name).GetComponent<Button>();
                    string Result(string name) => lookup.Find("LevelCard/" + name).GetComponent<TMP_Text>().text;
                    int pieceCount = 0;
                    for (int group = 0; group < 4; group++)
                    {
                        Control("Group" + group).onClick.Invoke();
                        for (int pi = 0; pi < 6; pi++)
                        {
                            var piece = Control("Piece" + pi);
                            if (!piece.gameObject.activeSelf) continue;
                            piece.onClick.Invoke();
                            Require(Result("Price") != "—" && Result("Effect") != "—", "Unresolved piece in level selector.");
                            pieceCount++;
                        }
                    }
                    Require(pieceCount == 17, "Expected 17 workshop pieces.");
                    Control("Group0").onClick.Invoke();
                    Control("Piece3").onClick.Invoke();
                    Require(Result("Effect").Contains("26") && Result("Price").Contains("75"), "Wrong backpack L1.");
                    Control("LevelUp").onClick.Invoke();
                    Require(Result("Effect").Contains("32"), "Wrong backpack L2.");
                    Control("Piece5").onClick.Invoke();
                    Require(Result("Price").Contains("misiune"), "T2 must be earned in the story.");
                    for (int n = 0; n < 4; n++) Control("LevelUp").onClick.Invoke();
                    Require(Result("Price").Contains("9.604.000") && !Control("LevelUp").interactable, "Wrong final drill price or limit.");
                    Passed("17 live upgrade cards, two backpack ranks, story drill and T6 price");
                    continue;
                }
                article.ForceMeshUpdate();
                Require(article.text.Length > 40 && !article.isTextOverflowing, "Unreadable guide article: " + entry.name);
                var buttonLabel = entry.GetComponentInChildren<TMP_Text>();
                buttonLabel.ForceMeshUpdate();
                Require(!buttonLabel.isTextOverflowing, "Guide index label too long: " + entry.name);
                scrollable |= reader.content.rect.height > reader.viewport.rect.height;
            }
            Require(scrollable && !guide.Find("Următor").GetComponent<Button>().interactable, "Missing overflow scroll or end of book.");
            guide.Find("Anterior").GetComponent<Button>().onClick.Invoke();
            Require(guide.Find("Următor").GetComponent<Button>().interactable, "Cannot page back from the last chapter.");
            await Press(keys, Key.Escape);
            Require(chart.gameObject.activeInHierarchy && !guide.gameObject.activeSelf && !InputManager.Instance.GameControls.Suck.enabled,
                "Escape from guide must return to the active map.");
            VerifyGatherRoute();
            Passed("guide index, all pages, long text scrolling, previous/next and Escape back to the same map");

            chart.Find("Miez").GetComponent<Button>().onClick.Invoke();
            Require(Title().text == ExpeditionJournal.ChapterTitle(6) && plot.material.GetVector("_View").w == 6,
                "Atlas chapter did not select its real ring.");
            TMP_Text ChapterText(string path) => journal.Find(path).GetComponent<TMP_Text>();
            Require(ChapterText("Capitol").text.Contains("Inel închis") &&
                ChapterText("Următorul pas/Acțiune").text == ExpeditionJournal.EntryRequirement(6),
                "Locked chapter omitted its access condition.");
            var returnToMain = journal.Find("Vezi gaterul").GetComponent<Button>();
            Require(returnToMain.gameObject.activeInHierarchy && returnToMain.GetComponentInChildren<TMP_Text>().text.Contains(first.Title),
                "Chapter preview did not identify the active mission.");
            returnToMain.onClick.Invoke();
            VerifyGatherRoute();
            Require(plot.material.GetVector("_View").w == 0, "Return to mission left the map in planet view.");
            chart.Find("Codru").GetComponent<Button>().onClick.Invoke();
            Require(Title().text == ExpeditionJournal.ChapterTitle(1) && ChapterText("Capitol").text.Contains("În desfășurare") &&
                ChapterText("Următorul pas/Acțiune").text == ExpeditionJournal.EntryRequirement(2),
                "The open chapter did not show how to reach its next frontier.");
            chart.Find("Traseu").GetComponent<Button>().onClick.Invoke();
            VerifyGatherRoute();
            await Press(keys, Key.Tab);
            var shop = UnityEngine.Object.FindAnyObjectByType<UpgradeShopView>();
            await Until(() => !MissionMapUI.IsOpen && shop && shop.IsOpen, "Tab opens shop");
            var tab = shop.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Hartă" && b.gameObject.activeInHierarchy);
            // The workshop windows may live beside the scene's host component on the HUD canvas.
            if (!tab) tab = UnityEngine.Object.FindObjectsByType<Button>().First(b => b.name == "Hartă");
            tab.onClick.Invoke();
            await Until(() => MissionMapUI.IsOpen && !shop.IsOpen, "map tab returns to journal");
            await Press(keys, Key.Escape);
            await Until(() => !MissionMapUI.IsOpen && InputManager.Instance.GameControls.Suck.enabled, "Escape restores gameplay");
            Passed("planet six, route view, workshop tab and Escape");

            // Test the last real dash hit on an almost severed root, via its live landmark collider.
            forest.RestoreState(new ForestExpeditionState {
                stage = ForestStage.Repaired, targetDamage = 100000, preparedDamage = 100000
            });
            Require(ExpeditionJournal.TryGetCurrent(out var west), "Missing western root.");
            Vector3 near = west.Position + Vector3.back * 3f;
            near.y = position.y;
            body.transform.position = body.position = near;
            body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            var hud = GameObject.Find("Gameplay HUD").transform;
            var card = hud.Find("Expediție");
            var tag = hud.Find("Reper pe teren");
            bool RadarMatches(Vector3 worldTarget)
            {
                var cached = (Vector3)typeof(TacticalRadarUI).GetField("_destination", PrivateInstance).GetValue(radar);
                var blip = (RectTransform)typeof(TacticalRadarUI).GetField("_forestObjectiveBlip", PrivateInstance).GetValue(radar);
                return blip && blip.gameObject.activeInHierarchy && Vector3.Distance(cached, worldTarget) < .1f;
            }
            await Until(() => card.Find("Title").GetComponent<TMP_Text>().text == west.Title &&
                tag.gameObject.activeInHierarchy && tag.Find("Reper").GetComponent<TMP_Text>().text == west.Landmark &&
                RadarMatches(west.Position), "western root HUD, physical pin and minimap");
            string TextAt(Transform parent, string path) => parent.Find(path).GetComponent<TMP_Text>().text;
            Require(TextAt(hud, "Zonă/Nivel robot").Contains("T1") && TextAt(hud, "Zonă/Nivel robot").Contains("1/6"),
                "Forest HUD must show both tool tier and actual ring access.");
            Require(TextAt(card, "NextStep") == west.Action && TextAt(card, "Progres") == west.StepProgress.Split('\n')[0] &&
                TextAt(card, "Hartă").Contains("K") && card.GetComponentsInChildren<TMP_Text>().All(t => t.text != west.Story),
                "The compact tracker must show the current action and quantity, with the full story in the journal.");
            Require(TextAt(hud, "Contract/ContractText").Contains("opțional"), "Side contract must identify itself as optional.");
            Passed("HUD distinguishes tier, world access, story mission and optional contract");
            card.GetComponent<Button>().onClick.Invoke();
            VerifyMap(west);
            await Press(keys, Key.Escape);
            var root = Physics.OverlapSphere(west.Position + Vector3.up * .65f, .5f, ~0, QueryTriggerInteraction.Collide)
                .Select(c => c.GetComponentInParent<IMineable>()).FirstOrDefault(m => m != null && m.GetType().Name == "ForestDashTarget");
            Require(root != null, "Mission does not point to a damageable root.");
            root.OnDashHit(player.GetComponent<PlayerDash>());
            await Until(() => forest.SeveredRoots == 1, "western root defeated");
            Passed("world pin, HUD card, radar and physical damageable western root");

            // Save and round-trip the expedition payload through the same deserializer and restore entry as SaveManager.
            SaveManager.Instance.SaveGame();
            var saved = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(slot));
            Require(saved.forestExpedition != null && saved.forestExpedition.severedRoots == 1, "Save omitted the completed root.");
            forest.RestoreState(null);
            forest.RestoreState(saved.forestExpedition);
            Require(ExpeditionJournal.TryGetCurrent(out var east) && east.Position.x > west.Position.x &&
                east.Title != west.Title && ExpeditionJournal.TryGetSideMission(out _), "Invalid restored main/side routes.");
            await Until(() => card.Find("Title").GetComponent<TMP_Text>().text == east.Title && RadarMatches(east.Position),
                "restored eastern root HUD and radar");
            await Press(keys, Key.K);
            VerifyMap(east);
            chart.Find("Planetă").GetComponent<Button>().onClick.Invoke();
            VerifyMap(east);
            Require(ExpeditionJournal.TryGetSideMission(out var side), "Missing optional sawmill.");
            journal.Find("Vezi gaterul").GetComponent<Button>().onClick.Invoke();
            VerifyMap(side);
            Require(Vector3.Distance(side.Position, forest.LoggingCampPosition) < .1f && plot.material.GetVector("_Secondary").z > .5f,
                "Optional route or other mission pin is missing.");
            journal.Find("Vezi gaterul").GetComponent<Button>().onClick.Invoke();
            VerifyMap(east);
            await Press(keys, Key.Escape);
            Passed("restored eastern root, swapped optional sawmill route, distinct active and secondary pins");
            File.AppendAllText(report, "PASS\n");
        }
        catch (Exception ex) { File.AppendAllText(report, "FAIL " + ex + "\n"); }
        finally
        {
            if (MissionMapUI.IsOpen) MissionMapUI.Instance.Hide();
            var shop = UnityEngine.Object.FindAnyObjectByType<UpgradeShopView>();
            if (shop && shop.IsOpen) shop.Hide();
            if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
            if (oldKeyboard != null && oldKeyboard.added) oldKeyboard.MakeCurrent();
            settings.editorInputBehaviorInPlayMode = routing;
            settings.backgroundBehavior = background;
            if (radar) radarVisible.SetValue(radar, oldRadar);
            PlayerSuck.AutoMagnetEnabled = oldMagnet;
            if (forest) forest.RestoreState(oldState);
            if (body)
            {
                body.transform.SetPositionAndRotation(position, rotation);
                body.position = position;
                body.rotation = rotation;
                body.linearVelocity = velocity;
                body.angularVelocity = spin;
                Physics.SyncTransforms();
            }
            if (oldSlot != null) File.WriteAllBytes(slot, oldSlot);
            else if (File.Exists(slot)) File.Delete(slot);
            if (oldWindow) oldWindow.Focus();
            running = false;
        }
    }

    static void Require(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    static async Task Until(Func<bool> ready, string condition)
    {
        double deadline = EditorApplication.timeSinceStartup + 10;
        while (!ready())
        {
            if (!Application.isPlaying || EditorApplication.timeSinceStartup >= deadline)
                throw new TimeoutException(condition);
            await Awaitable.NextFrameAsync();
        }
    }

    static async Task Press(Keyboard keyboard, Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
    }
}
