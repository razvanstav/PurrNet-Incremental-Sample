using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProgressiveSample;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run in a detailed ForestPlaytest checkpoint. Exercise the same buttons as the player.
public static class WorkshopDesignCheck
{
    // Run after CoreFinaleCheck in the same disposable slot.
    public static async Task<string> Victory()
    {
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        if (!Application.isPlaying || string.IsNullOrEmpty(slot) || !SaveManager.Instance ||
            SaveManager.Instance.SaveFilePath != slot || !CoreExpedition.Instance || !CoreExpedition.Instance.Won)
            throw new InvalidOperationException("Complete the isolated finale checkpoint first.");
        CoreVictoryUI.Show();
        var panel = GameObject.Find("CoreVictoryOverlay");
        if (!panel || !panel.GetComponentsInChildren<RawImage>().Any(i => i.texture && i.texture.name == "VictoryGrove"))
            throw new InvalidOperationException("Victory mural is missing.");
        await Photograph(panel.transform, "finalul-campaniei");
        foreach (var t in panel.GetComponentsInChildren<TMP_Text>())
        {
            t.ForceMeshUpdate();
            if (t.isTextOverflowing) throw new InvalidOperationException("Victory text clips: " + t.text);
        }
        panel.GetComponentsInChildren<Button>().Single().onClick.Invoke();
        await Task.Delay(200);
        if (CoreVictoryUI.IsOpen || !InputManager.Instance.GameControls.Suck.enabled)
            throw new InvalidOperationException("Continuing exploration did not restore gameplay.");
        return "PASS completed campaign mural, text layout and return to exploration";
    }

    public static async Task<string> Run()
    {
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        if (!Application.isPlaying || string.IsNullOrEmpty(slot) || !SaveManager.Instance ||
            Path.GetFullPath(slot) != Path.GetFullPath(SaveManager.Instance.SaveFilePath))
            throw new InvalidOperationException("Open an isolated Forest Playtest.");
        var shop = Object.FindAnyObjectByType<UpgradeShopView>();
        var lab = ResearchAndPrestigeUI.Instance;
        var settings = SettingsModalUI.Instance;
        bool priorMotion = PlayerPrefs.GetInt("Setting_ReducedMotion", 0) != 0;
        bool hadMotionKey = PlayerPrefs.HasKey("Setting_ReducedMotion");
        void SetMotion(bool reduced)
        {
            settings.Show();
            GameObject.Find(reduced ? "Opt_Reduse" : "Opt_Complete").GetComponent<Button>().onClick.Invoke();
            settings.Hide();
        }
        var seen = new HashSet<Rect>();
        void CheckArt(Transform card)
        {
            var image = card.GetComponentsInChildren<RawImage>().Single(i => i.texture && i.texture.name == "WorkshopParts");
            if (!seen.Add(image.uvRect)) throw new InvalidOperationException("Repeated illustration in " + card.name);
            foreach (var t in card.GetComponentsInChildren<TMP_Text>())
            {
                t.ForceMeshUpdate();
                if (t.isTextOverflowing) throw new InvalidOperationException(card.name + "/" + t.name + " clips: " + t.text);
            }
        }
        try
        {
            EconomyManager.Instance.AddCredits(90);
            shop.Show();
            var win = GameObject.Find("CS_TacticalBuyMenu").transform.Find("Window");
            var cabinets = new HashSet<Rect>();
            for (int c = 1; c <= 4; c++)
            {
                win.Find("Categories/Category_" + c).GetComponent<Button>().onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                var art = win.Find("Categories/Planșa atelierului").GetComponent<RawImage>();
                if (!art.texture || !cabinets.Add(art.uvRect)) throw new InvalidOperationException("Missing category illustration " + c);
                foreach (Transform card in win.Find("Upgrades_" + c))
                    if (card.name.StartsWith("Card_")) CheckArt(card);
                if (c == 1) await Photograph(win, "atelier", 3840, 2160);
            }
            if (seen.Count != 17) throw new InvalidOperationException("Expected 17 unique upgrades.");
            win.Find("Categories/Category_1").GetComponent<Button>().onClick.Invoke();
            var levels = Object.FindAnyObjectByType<PlayerUpgrades>();
            int before = levels.GetLevel(UpgradeType.InventorySpace);
            EconomyManager.Instance.AddCredits(levels.GetDefinition(UpgradeType.InventorySpace).GetCostBig(before));
            win.Find("Upgrades_1/Card_InventorySpace").GetComponent<Button>().onClick.Invoke();
            if (levels.GetLevel(UpgradeType.InventorySpace) != before + 1)
                throw new InvalidOperationException("Backpack purchase did not reach gameplay.");
            lab.Show();
            if (shop.IsOpen || !lab.IsOpen) throw new InvalidOperationException("Lab tab did not switch pages.");
            var research = GameObject.Find("CS_TacticalLabModal").transform.Find("Window/ResearchColumn");
            Canvas.ForceUpdateCanvases();
            foreach (Transform card in research)
                if (card.name.StartsWith("ResearchRow_")) CheckArt(card);
            if (seen.Count != 25) throw new InvalidOperationException("Expected eight unique research illustrations.");
            EconomyManager.Instance.AddResearchTokens(3);
            await Photograph(research, "laborator");
            lab.Hide();
            SetMotion(true);
            lab.Show();
            var labWindow = research.parent.GetComponent<CanvasGroup>();
            if (labWindow.alpha != 1f) throw new InvalidOperationException("Reduced motion still fades the lab.");
            int priorLevel = ResearchManager.Instance.GetLevel(ResearchId.CoolingTurbines);
            var row = research.Find("ResearchRow_CoolingTurbines");
            row.GetComponent<Button>().onClick.Invoke();
            var illustration = row.GetComponentsInChildren<MonoBehaviour>().Single(c => c.GetType().Name == "WorkshopPartIcon");
            if (ResearchManager.Instance.GetLevel(ResearchId.CoolingTurbines) != priorLevel + 1 || illustration.enabled)
                throw new InvalidOperationException("Reduced motion purchase or research level feedback failed.");
            lab.Hide();
            MissionMapUI.Instance.Show();
            var journal = GameObject.Find("Harta misiunilor").transform.Find("Window/Jurnal");
            if (!journal.GetComponentsInChildren<RawImage>().Any(i => i.texture && i.texture.name == "ExpeditionMaterials"))
                throw new InvalidOperationException("Missing chapter specimen in journal.");
            await Photograph(journal, "harta");
            MissionMapUI.Instance.Hide();
            if (!InputManager.Instance.GameControls.Suck.enabled) throw new InvalidOperationException("Gameplay input did not resume.");
            return "PASS four workshop galleries, 17 upgrades, backpack purchase, eight lab illustrations, research purchase with reduced motion, chapter specimen and return to gameplay";
        }
        finally
        {
            if (MissionMapUI.IsOpen) MissionMapUI.Instance.Hide();
            if (lab.IsOpen) lab.Hide();
            if (shop.IsOpen) shop.Hide();
            SetMotion(priorMotion);
            if (!hadMotionKey) { PlayerPrefs.DeleteKey("Setting_ReducedMotion"); PlayerPrefs.Save(); }
        }
    }

    static async Task Photograph(Transform panel, string name, int width = 1920, int height = 1080)
    {
        var canvas = panel.GetComponentInParent<Canvas>().rootCanvas;
        var camera = Camera.main;
        var mode = canvas.renderMode;
        var priorCamera = canvas.worldCamera;
        var priorDistance = canvas.planeDistance;
        var priorTarget = camera.targetTexture;
        var priorActive = RenderTexture.active;
        var scaler = canvas.GetComponent<CanvasScaler>();
        float priorFactor = canvas.scaleFactor;
        bool scaled = scaler && scaler.enabled && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize;
        var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Texture2D texture = null;
        try
        {
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = Mathf.Max(camera.nearClipPlane + .2f, 1f);
            // Screen.width in a headless Game view describes its small preview, even while the
            // camera draws into a larger target. Reproduce the scene scaler for the target size.
            if (scaled)
            {
                scaler.enabled = false;
                var reference = scaler.referenceResolution;
                float logScale = Mathf.Lerp(Mathf.Log(width / reference.x, 2f), Mathf.Log(height / reference.y, 2f), scaler.matchWidthOrHeight);
                canvas.scaleFactor = Mathf.Pow(2f, logScale);
            }
            await Task.Delay(250);
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            RenderTexture.active = target;
            texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            texture.Apply();
            string dir = Path.Combine(Application.dataPath, "../Library/ForestPlaytest");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), texture.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = priorTarget;
            canvas.renderMode = mode;
            canvas.worldCamera = priorCamera;
            canvas.planeDistance = priorDistance;
            if (scaled) { canvas.scaleFactor = priorFactor; scaler.enabled = true; }
            RenderTexture.active = priorActive;
            RenderTexture.ReleaseTemporary(target);
            if (texture) Object.DestroyImmediate(texture);
        }
    }
}
