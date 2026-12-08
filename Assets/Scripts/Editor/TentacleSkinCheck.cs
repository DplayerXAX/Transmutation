using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Request-file check of the tentacle GPU skin (no menu). Write anything to Temp/TentacleSkin.request while
/// Scene_World is open and not playing: it enters Play, waits for the loading veil, takes the three tentacles nearest
/// the player's start that are on the surface, and for each renders the same view with the GPU skin and with the old
/// CPU skin (ArtCaptures/TentacleSkin/NN_gpu.png, NN_cpu.png), then stops Play. Status in Temp/TentacleSkin.status,
/// notes in Logs/TentacleSkin.txt.
/// </summary>
[InitializeOnLoad]
public static class TentacleSkinCheck
{
    private const string Request = "Temp/TentacleSkin.request", Status = "Temp/TentacleSkin.status", Key = "TentacleSkinCheck";
    private static double since;

    static TentacleSkinCheck()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += c =>
        {
            if (c == PlayModeStateChange.EnteredEditMode && SessionState.GetInt(Key, 0) != 0)
            { SessionState.SetInt(Key, 0); if (!File.ReadAllText(Status).StartsWith("done")) File.WriteAllText(Status, "stopped: Play ended early"); }
        };
    }

    private static void Tick()
    {
        if (SessionState.GetInt(Key, 0) == 0)
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(Request);
            SessionState.SetInt(Key, 1);
            since = 0;
            File.WriteAllText(Status, "entering play");
            EditorApplication.EnterPlaymode();
            return;
        }
        if (!EditorApplication.isPlaying) return;
        double now = EditorApplication.timeSinceStartup;
        if (since <= 0) { since = now; return; }
        if (LoadingVeil.Showing || now - since < 6.0) return;
        try { Run(); }
        catch (System.Exception e) { File.WriteAllText(Status, "error: " + e); }
        SessionState.SetInt(Key, 0);
        EditorApplication.delayCall += EditorApplication.ExitPlaymode;
    }

    private static void Run()
    {
        var report = new StringBuilder("Tentacle skin check " + System.DateTime.Now + "\n");
        var all = Object.FindObjectsByType<TentacleCreature>(FindObjectsSortMode.None).Where(t => !t.IsDead && t.transform.position.y > -60f).ToList();
        report.AppendLine("tentacles " + all.Count + ", GPU skin on " + TentacleCreature.UseGpuSkin);
        Vector3 from = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        int n = 0;
        foreach (TentacleCreature t in all.OrderBy(t => (t.transform.position - from).sqrMagnitude).Take(3))
        {
            n++;
            Vector3 c = t.transform.position;
            Vector3 eye = c + new Vector3(2.6f, 1.6f, -2.6f);
            for (int pass = 0; pass < 2; pass++)
            {
                bool gpu = pass == 0;
                bool ok = t.SetGpuSkinForCheck(gpu);
                Shot(eye, c, "ArtCaptures/TentacleSkin/" + n.ToString("00") + (gpu ? "_gpu" : "_cpu") + ".png");
                report.AppendLine($"{n}: {t.name} at {c:0.0} switch {(ok ? "ok" : "no skin")} {(gpu ? "gpu" : "cpu")}");
            }
            t.SetGpuSkinForCheck(TentacleCreature.UseGpuSkin);
        }
        // Attached pose (as in flight after a throw, a corpse, or a frozen exhibit): the skin is stored relative to
        // the body and must move with it. Freeze the first one, carry it 1 m up and turn it 40 degrees, compare.
        TentacleCreature first = all.OrderBy(t => (t.transform.position - from).sqrMagnitude).FirstOrDefault();
        if (first != null)
        {
            first.SetGpuSkinForCheck(true);
            typeof(TentacleCreature).GetMethod("AttachPose", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(first, null);
            var body = first.GetComponent<Rigidbody>();
            if (body != null) body.isKinematic = true;
            first.enabled = false;
            first.transform.position += Vector3.up;
            first.transform.rotation = Quaternion.Euler(0f, 40f, 0f) * first.transform.rotation;
            Vector3 c = first.transform.position;
            Shot(c + new Vector3(2.6f, 1.6f, -2.6f), c, "ArtCaptures/TentacleSkin/04_attached_gpu.png");
            first.SetGpuSkinForCheck(false);
            Shot(c + new Vector3(2.6f, 1.6f, -2.6f), c, "ArtCaptures/TentacleSkin/04_attached_cpu.png");
            report.AppendLine("4: attached pose moved 1 m up, turned 40 degrees");
        }
        File.WriteAllText("Logs/TentacleSkin.txt", report.ToString());
        File.WriteAllText(Status, "done: " + n + " tentacles");
    }

    private static void Shot(Vector3 eye, Vector3 look, string path)
    {
        var cam = new GameObject("skin shot").AddComponent<Camera>();
        if (Camera.main != null) cam.CopyFrom(Camera.main);
        cam.fieldOfView = 50f; cam.nearClipPlane = 0.05f;
        cam.transform.position = eye;
        cam.transform.LookAt(look);
        var rt = new RenderTexture(1200, 900, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1200, 900, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1200, 900), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(cam.gameObject);
    }
}
