using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Short Play check of the Filter Moss underground: write anything to Temp/MossPlay.request. Enters Play in the open
/// scene, stands the player beside the moss nearest the reverse fall's foot, saves ArtCaptures/StreamFlora/moss_play.png
/// and Temp/MossPlay.status, leaves Play.
/// </summary>
[InitializeOnLoad]
public static class MossPlayCheck
{
    private const string Request = "Temp/MossPlay.request", Status = "Temp/MossPlay.status", Key = "MossPlayCheck";
    private static double at = -1, began;
    private static int step;

    static MossPlayCheck() => EditorApplication.update += Tick;

    private static void Tick()
    {
        if (!SessionState.GetBool(Key, false))
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(Request);
            SessionState.SetBool(Key, true);
            step = 0; at = -1; began = EditorApplication.timeSinceStartup;
            EditorApplication.EnterPlaymode();
            return;
        }
        double now = EditorApplication.timeSinceStartup;
        if (began <= 0) began = now;
        if (now - began > 240) { Finish("TIMEOUT step " + step); return; }
        if (!EditorApplication.isPlaying) return;
        var growth = Object.FindFirstObjectByType<FilterMossGrowth>();
        if (growth == null || !growth.Done) return;
        if (at < 0) at = now;
        FilterMoss moss = FilterMoss.All.OrderBy(m => (m.transform.position - new Vector3(-102f, -63f, 166f)).sqrMagnitude).FirstOrDefault();
        if (moss == null) { Finish("no moss"); return; }
        if (step == 0)
        {
            var player = Object.FindFirstObjectByType<SmoothFirstPersonController>();
            Vector3 p = moss.transform.position + new Vector3(5f, 1.5f, -3f);
            player.GetComponent<Rigidbody>().position = p;
            player.transform.position = p;
            step = 1; at = now;
            return;
        }
        if (now - at < 9) return;
        var cam = Camera.main;
        var go = new GameObject("moss check camera");
        var c = go.AddComponent<Camera>();
        c.CopyFrom(cam);
        c.transform.position = cam.transform.position;
        c.transform.LookAt(moss.transform.position + Vector3.up * 0.5f);
        var rt = new RenderTexture(1600, 900, 24);
        c.targetTexture = rt; c.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); image.Apply();
        File.WriteAllBytes("ArtCaptures/StreamFlora/moss_play.png", image.EncodeToPNG());
        RenderTexture.active = null;
        int halos = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Count(r => r.name == "Filter Moss halo" && r.transform.position.y < -40f);
        Finish("moss " + moss.transform.position + " glow " + moss.Glow + " darkness " + DarkTunnels.Darkness + " player " + cam.transform.position + ", active moss halos below y -40: " + halos);
    }

    private static void Finish(string text)
    {
        File.WriteAllText(Status, text);
        SessionState.SetBool(Key, false);
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
