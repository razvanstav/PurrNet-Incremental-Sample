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
using UnityEngine.UI;

// Captures the real Game view, including its Screen Space Overlay canvases, in a disposable playtest.
public static class QuestHudLayoutCheck
{
    const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;
    static bool running;

    public static string Start()
    {
        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ForestPlaytest"));
        var save = SaveManager.Instance;
        if (running || !Application.isPlaying || !save || !PlayerSuck.LocalInstance ||
            Path.GetDirectoryName(save.SaveFilePath) != directory || string.IsNullOrEmpty(SessionState.GetString("ForestPlaytest.SavePath", "")))
            return "Open a spawned player in an isolated playtest.";
        running = true;
        _ = Check(directory);
        return "Started. Report in " + Path.Combine(directory, "quest-hud-layout.txt");
    }

    static async Task Check(string directory)
    {
        var report = Path.Combine(directory,"quest-hud-layout.txt");
        var originalWindow = EditorWindow.focusedWindow;
        var gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        var gameView = EditorWindow.GetWindow(gameViewType);
        var sizeIndex = gameViewType.GetProperty("selectedSizeIndex", Members);
        int originalIndex = (int)sizeIndex.GetValue(gameView);
        var sizes = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizes");
        var group = sizes.GetProperty("currentGroup", Members).GetValue(sizes.GetProperty("instance",Members).GetValue(null));
        var groupType = group.GetType();
        var added = new List<int>();
        try
        {
            File.WriteAllText(report,"START Game view HUD\n");
            gameView.Focus();
            var hud = GameObject.Find("Gameplay HUD").transform;
            RectTransform Panel(string name) => (RectTransform)hud.Find(name);
            var card = Panel("Expediție");
            var help = Panel("Comenzi și cotații");
            if (!card.gameObject.activeInHierarchy || help.gameObject.activeSelf || MissionMapUI.IsOpen)
                throw new Exception("Close menus before checking the HUD.");
            foreach (var size in new[]{new Vector2Int(1920,1080),new Vector2Int(3840,2160),new Vector2Int(1280,720),new Vector2Int(1024,768)})
            {
                string sizeName = size.x+"x"+size.y;
                var names = (string[])groupType.GetMethod("GetDisplayTexts",Members).Invoke(group,null);
                int index = Array.FindIndex(names,s=>s.Contains(sizeName));
                if (index<0)
                {
                    var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSize");
                    var kind = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizeType");
                    var custom=Activator.CreateInstance(type,Members,null,new object[]{Enum.Parse(kind,"FixedResolution"),size.x,size.y,"Quest HUD "+sizeName},null);
                    groupType.GetMethod("AddCustomSize",Members).Invoke(group,new[]{custom});
                    index = (int)groupType.GetMethod("GetTotalCount",Members).Invoke(group,null)-1;
                    added.Add(index);
                }
                sizeIndex.SetValue(gameView,index);
                gameView.Repaint();
                await Until(()=>Screen.width==size.x && Screen.height==size.y, "Game view " + sizeName);
                await Task.Delay(350);
                Canvas.ForceUpdateCanvases();
                string[] panels = {"Expediție","Finanțe","Zonă","Tocător","Contract","Rucsac","Comenzi rapide"};
                var active = panels.Select(Panel).Where(p=>p && p.gameObject.activeInHierarchy).ToArray();
                foreach (var pane in active)
                {
                    var bounds = ScreenBounds(pane);
                    if(bounds.xMin < -.5f || bounds.yMin < -.5f || bounds.xMax > Screen.width+.5f || bounds.yMax > Screen.height+.5f)
                        throw new Exception($"{sizeName} off-screen {pane.name}: {bounds}");
                    foreach(var other in active)
                        if(other!=pane && bounds.Overlaps(ScreenBounds(other)))
                            throw new Exception($"{sizeName} overlapping panels {pane.name} and {other.name}");
                    foreach(var text in pane.GetComponentsInChildren<TMP_Text>())
                    {
                        text.ForceMeshUpdate();
                        if(text.isTextOverflowing) throw new Exception($"{sizeName} overflowing {pane.name}/{text.name}: {text.text}");
                    }
                }
                CheckBiomeNames(Panel("Zonă").Find("BiomeHeader").GetComponent<TMP_Text>(), sizeName);
                var action = card.Find("NextStep").GetComponent<TMP_Text>();
                var heading = card.Find("Title").GetComponent<TMP_Text>();
                if (!heading.font || heading.font.name != "Spectral-SemiBold SDF" ||
                    !"ĂăÂâÎîȘșȚț".All(letter => heading.font.HasCharacter(letter)))
                    throw new Exception("The quest heading is missing its Romanian typeface.");
                if(!ExpeditionJournal.TryGetCurrent(out var mission) || action.text!=mission.Action || !card.GetComponent<CanvasRenderer>() ||
                    !card.GetComponent<Button>().IsInteractable() || !card.Find("Hartă").GetComponent<TMP_Text>().text.Contains("K"))
                    throw new Exception("Missing current objective or journal link.");
                var hits = new List<RaycastResult>();
                var pointer = new PointerEventData(EventSystem.current) { position = ScreenBounds(card).center };
                EventSystem.current.RaycastAll(pointer, hits);
                if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(card))
                    throw new Exception("The quest's journal button is blocked at " + sizeName);
                var commands = Panel("Comenzi rapide").GetComponent<Button>();
                commands.onClick.Invoke();
                try
                {
                    if (!help.gameObject.activeInHierarchy)
                        throw new Exception("The command panel did not open.");
                    foreach (var label in help.GetComponentsInChildren<TMP_Text>())
                    {
                        label.ForceMeshUpdate();
                        if (label.isTextOverflowing)
                            throw new Exception($"{sizeName} clipped help text: {label.name}");
                    }
                }
                finally { commands.onClick.Invoke(); }
                string outFile=Path.Combine(directory,"hud-"+sizeName+".png");
                string temp=Path.Combine(directory,"capture-"+Guid.NewGuid().ToString("N")+".png");
                ScreenCapture.CaptureScreenshot(temp);
                await Until(()=>File.Exists(temp) && new FileInfo(temp).Length>2048,"Screenshot "+sizeName);
                var image = File.ReadAllBytes(temp);
                int Read32(int pos)=>image[pos]<<24|image[pos+1]<<16|image[pos+2]<<8|image[pos+3];
                if (Read32(16)!=size.x || Read32(20)!=size.y) throw new Exception("Unexpected screenshot dimensions at "+sizeName);
                File.Copy(temp,outFile,true);
                File.Delete(temp);
                File.AppendAllText(report,$"OK {sizeName} · {active.Length} bounds · {action.textInfo.lineCount} action lines · {image.Length} PNG bytes\n");
            }
            File.AppendAllText(report,"PASS\n");
        }
        catch(Exception ex){File.AppendAllText(report,"FAIL "+ex+"\n");}
        finally
        {
            sizeIndex.SetValue(gameView,originalIndex);
            for(int i=added.Count-1;i>=0;i--)
                groupType.GetMethod("RemoveCustomSize",Members).Invoke(group,new object[]{added[i]});
            if(originalWindow)originalWindow.Focus();
            running=false;
        }
    }

    static void CheckBiomeNames(TMP_Text label, string sizeName)
    {
        string current = label.text;
        try
        {
            for (int ring = 0; ring < BiomeRingCatalog.RingCount; ring++)
            {
                label.text = BiomeRingCatalog.GetByIndex(ring).BiomeNameRO;
                label.ForceMeshUpdate();
                if (label.isTextOverflowing)
                    throw new Exception($"{sizeName} clipped biome heading: {label.text}");
            }
        }
        finally
        {
            label.text = current;
            label.ForceMeshUpdate();
        }
    }

    static Rect ScreenBounds(RectTransform panel)
    {
        var corners=new Vector3[4];
        panel.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x,corners[0].y,corners[2].x,corners[2].y);
    }

    static async Task Until(Func<bool> ready,string description)
    {
        double end=EditorApplication.timeSinceStartup+30;
        while(!ready() && EditorApplication.timeSinceStartup<end) await Task.Delay(80);
        if(!ready())throw new TimeoutException(description);
    }
}
