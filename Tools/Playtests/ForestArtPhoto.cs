using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProgressiveSample;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Pipeline script run: use one of the isolated Forest Art playtests.
public static class ForestArtPhoto
{
    enum Subject { Clearing, Delivery, CloseDelivery, Sawmill, Colossus }

    public static Task<string> Clearing() => Capture(Subject.Clearing);
    public static Task<string> Delivery() => Capture(Subject.Delivery);
    public static Task<string> CloseDelivery() => Capture(Subject.CloseDelivery);
    public static Task<string> Sawmill() => Capture(Subject.Sawmill);
    public static Task<string> Colossus() => Capture(Subject.Colossus);

    // Sample existing playable terrain or the working expedition target, with the same camera as the forest.
    public static async Task<string> Planet(int number, bool landmark)
    {
        if (number < 2 || number > BiomeRingCatalog.RingCount || (landmark && number > 4))
            throw new ArgumentOutOfRangeException(nameof(number));
        var camera = RequirePlaytest();
        var ring = BiomeRingCatalog.GetByIndex(number - 1);
        var world = ProceduralWorldRings.Instance;
        var player = PlayerSuck.LocalInstance;
        var body = player.GetComponent<Rigidbody>();
        float radius = (ring.InnerRadius + ring.OuterRadius) * .5f;
        if (BiomeRingCatalog.AccessibleRadius < radius)
            throw new InvalidOperationException("Open the matching Planet Art playtest.");
        if (PlayerCamera.TryGetLocal(out var controls)) controls.SetZoomScale(1f);
        Vector3 focus = world.WorldCenter + new Vector3(5.5f, 0, radius);
        if (landmark)
            focus = number switch
            {
                2 => CopperExpedition.Instance.MonolithPosition,
                3 => GoldExpedition.Instance.ObeliskPosition,
                _ => CrystalExpedition.Instance.HydraPosition
            };
        void StandNear(Vector3 target)
        {
            body.position = new Vector3(target.x - 2.4f, body.position.y, target.z - 1.1f);
            body.rotation = Quaternion.Euler(0, 60f, 0);
            body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }
        StandNear(focus);
        await AwaitSeconds(2f);
        if (!landmark)
        {
            BaseMineable node = null;
            double until = EditorApplication.timeSinceStartup + 24;
            do
            {
                node = Object.FindObjectsByType<BaseMineable>()
                    .Where(n => n.resourceType == ring.ResourceType && n.currentHealth > 0 &&
                        (n.transform.position - focus).sqrMagnitude < 32f * 32f)
                    .OrderBy(n => (n.transform.position - focus).sqrMagnitude).FirstOrDefault();
                if (!node) await AwaitSeconds(.3f);
            } while (!node && EditorApplication.timeSinceStartup < until);
            if (!node) throw new InvalidOperationException("No live ore near the player in " + ring.BiomeNameRO);
            StandNear(node.transform.position);
            await AwaitSeconds(1.7f);
        }
        if (BiomeRingCatalog.GetAtDistance(Vector3.Distance(body.position, world.WorldCenter)).RingNumber != number)
            throw new InvalidOperationException("Player did not reach the requested ring.");
        string[] fields = { "", "", "cupru", "aur", "cristal", "meteorit", "miez" };
        string[] gates = { "", "", "monolit", "obelisc", "hidra" };
        string subject = landmark ? gates[number] : fields[number];
        string mode = ForestArtStyle.Detailed ? "detaliat" : "clasic";
        string folder = Path.Combine(Application.dataPath, "../ConceptArt/Inele/v01/Unity");
        return Render(camera, folder, subject + "-" + mode);
    }

    static Camera RequirePlaytest()
    {
        string slot = SessionState.GetString("ForestPlaytest.SavePath", "");
        var camera = Camera.main;
        if (!Application.isPlaying || !PlayerSuck.LocalInstance || !SaveManager.Instance || !camera ||
            string.IsNullOrEmpty(slot) || Path.GetFullPath(slot) != Path.GetFullPath(SaveManager.Instance.SaveFilePath))
            throw new InvalidOperationException("Open an isolated preview from Tools/Playtests.");
        return camera;
    }

    static async Task<string> Capture(Subject subject)
    {
        var camera = RequirePlaytest();
        var player = PlayerSuck.LocalInstance;
        var camp = ForestExpedition.Instance;
        Vector3 position = subject switch
        {
            Subject.Sawmill => camp.LoggingCampPosition + new Vector3(1.7f, 0, -2f),
            Subject.Colossus => camp.ColossusPosition + new Vector3(-2.2f, 0, -1.6f),
            _ => ProceduralWorldRings.Instance.WorldCenter + new Vector3(-2.2f, 0, -2.6f)
        };
        if (PlayerCamera.TryGetLocal(out var controls))
            controls.SetZoomScale(subject == Subject.CloseDelivery ? .6f : 1f);
        var body = player.GetComponent<Rigidbody>();
        position.y = body.position.y;
        body.position = position;
        body.rotation = Quaternion.Euler(0, subject == Subject.Sawmill ? -35f : 40f, 0);
        body.linearVelocity = Vector3.zero;
        Physics.SyncTransforms();
        await AwaitSeconds(1.25f);
        if (subject == Subject.Delivery || subject == Subject.CloseDelivery)
        {
            var drones = Object.FindObjectsByType<HarvestDrone>();
            bool releasing = false;
            double deadline = EditorApplication.timeSinceStartup + 45;
            while (Application.isPlaying && EditorApplication.timeSinceStartup < deadline)
            {
                foreach (var drone in drones)
                    if (drone && drone.IsShowingTimberDrop && drone.TimberDropProgress >= .48f && drone.TimberDropProgress < .74f)
                        releasing = true;
                if (releasing) break;
                await Task.Yield();
            }
            if (!releasing) throw new InvalidOperationException("No timber delivery observed.");
        }
        string mode = ForestArtStyle.Detailed ? "detaliat" : "clasic";
        string frame = subject switch
        {
            Subject.Sawmill => "gater",
            Subject.Colossus => "colos",
            Subject.Delivery => "livrare",
            Subject.CloseDelivery => "livrare-aproape",
            _ => "poiana"
        };
        return Render(camera, Path.Combine(Application.dataPath, "../ConceptArt/Poiana/v01/Unity"), frame + "-" + mode);
    }

    static string Render(Camera camera, string folder, string frame)
    {
        string dir = Path.GetFullPath(folder);
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, frame + ".png");
        var target = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        Texture2D texture = null;
        float originalAspect = camera.aspect;
        try
        {
            camera.aspect = 16f / 9;
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            RenderTexture.active = target;
            texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            camera.aspect = originalAspect;
            RenderTexture.active = previous;
            if (texture) Object.DestroyImmediate(texture);
            RenderTexture.ReleaseTemporary(target);
        }
        return $"{path} | main camera at {camera.transform.position}, pitch {camera.transform.eulerAngles.x:F1}, FOV {camera.fieldOfView:F1}";
    }

    static async Task AwaitSeconds(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (Application.isPlaying && EditorApplication.timeSinceStartup < end) await Task.Yield();
        if (!Application.isPlaying) throw new InvalidOperationException("Preview stopped.");
    }
}
