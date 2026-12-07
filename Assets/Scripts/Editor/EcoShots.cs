using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Request-file check of WorldEcosystem in the open editor (no menu). Write anything to Temp/EcoShots.request while
/// Scene_World is open and not playing: it enters Play, walks the player to each vignette in turn, waits for it to be
/// built and settle, renders a shot to ArtCaptures/Ecosystem, notes what lives there and the frame time, then stops
/// Play and writes Logs/EcoShots.txt (status in Temp/EcoShots.status).
/// </summary>
[InitializeOnLoad]
public static class EcoShots
{
    private const string Request = "Temp/EcoShots.request", Status = "Temp/EcoShots.status", ReportPath = "Logs/EcoShots.txt", Key = "EcoShots";
    private const double Settle = 6.0;
    private static int index = -1;
    private static double since;
    private static readonly StringBuilder report = new StringBuilder();
    private static readonly List<float> frames = new List<float>();

    static EcoShots()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += c =>
        {
            if (c == PlayModeStateChange.EnteredEditMode && SessionState.GetInt(Key, 0) != 0)
            { SessionState.SetInt(Key, 0); index = -1; if (!File.ReadAllText(Status).StartsWith("done")) File.WriteAllText(Status, "stopped: Play ended early"); }
        };
    }

    private static void Tick()
    {
        if (SessionState.GetInt(Key, 0) == 0)
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(Request);
            SessionState.SetInt(Key, 1);
            index = -1; since = 0; report.Clear();
            File.WriteAllText(Status, "entering play");
            EditorApplication.EnterPlaymode();
            return;
        }
        if (!EditorApplication.isPlaying) return;
        try { Advance(); }
        catch (System.Exception e) { Finish("error: " + e); }
    }

    private static void Advance()
    {
        double now = EditorApplication.timeSinceStartup;
        if (index >= 0) frames.Add(Time.unscaledDeltaTime * 1000f);
        if (index < 0)
        {
            if (since <= 0) { since = now; return; }
            if (LoadingVeil.Showing || now - since < 4.0) return;
            index = 0; since = 0;
        }
        var list = WorldEcosystem.Vignettes;
        if (index >= list.Count) { Finish("done: " + list.Count + " vignettes"); return; }
        WorldEcosystem.Vignette v = list[index];
        Rigidbody body = Player();
        if (body == null) throw new System.InvalidOperationException("no player body");
        if (since <= 0)
        {
            // Stand 16 m south of the centre (it is built from 110 m, so it will be ready by now or soon).
            Vector3 at = new Vector3(v.centre.x, WorldMapTerrain.Height(v.centre.x, v.centre.y - 16f) + 3f, v.centre.y - 16f);
            if (Physics.Raycast(at + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point + Vector3.up * 1.2f;
            body.position = at; body.transform.position = at; body.linearVelocity = Vector3.zero;
            since = now; frames.Clear();
            File.WriteAllText(Status, "at " + v.name);
            return;
        }
        if (now - since < Settle) return;
        Shot(v);
        var near = Object.FindObjectsByType<Creature>(FindObjectsSortMode.None)
            .Where(c => !c.IsDead && v.root != null && (c.transform.position - v.ground).sqrMagnitude < 16f * 16f).ToList();
        var mine = v.root != null ? v.root.GetComponentsInChildren<Creature>() : new Creature[0];
        float avg = frames.Count > 0 ? frames.Skip(frames.Count / 3).DefaultIfEmpty(0f).Average() : 0f;
        report.AppendLine(v.name + ": placed " + v.placed + "/" + v.wanted + " at " + v.ground.ToString("0") + ", still in group " + mine.Length +
                          " (lost below: " + string.Join(" ", mine.Where(c => c.transform.position.y < v.ground.y - 4f).Select(c => c.GetType().Name + c.transform.position.ToString("0"))) + "), frame " + avg.ToString("0") + " ms");
        report.AppendLine("   within 16 m: " + string.Join(", ", near.GroupBy(c => c.GetType().Name).Select(g => g.Key + " " + g.Count())));
        index++; since = 0;
    }

    private static void Shot(WorldEcosystem.Vignette v)
    {
        var cam = new GameObject("eco shot").AddComponent<Camera>();
        Camera main = Camera.main;
        if (main != null) { cam.CopyFrom(main); }
        cam.fieldOfView = 55f; cam.farClipPlane = 600f;
        Vector3 look = v.ground + Vector3.up * 0.8f;
        // First of 16 viewpoints round the centre (two rings) with a clear line of sight and no wall right behind it.
        Vector3 eye = v.ground + new Vector3(-7f, 6.5f, -13f);
        for (int k = 0; k < 16; k++)
        {
            float a = k * Mathf.PI / 4f + (k >= 8 ? 0.4f : 0f), d = k >= 8 ? 9f : 14f, h = k >= 8 ? 4f : 6.5f;
            Vector3 p = v.ground + new Vector3(Mathf.Sin(a) * d, h, -Mathf.Cos(a) * d);
            Vector3 to = look - p;
            if (Physics.SphereCast(p, 0.6f, to.normalized, out _, to.magnitude - 2.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (Physics.CheckSphere(p, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
            eye = p; break;
        }
        cam.transform.position = eye;
        cam.transform.LookAt(look);
        var rt = new RenderTexture(1600, 900, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        Directory.CreateDirectory("ArtCaptures/Ecosystem");
        File.WriteAllBytes("ArtCaptures/Ecosystem/" + (index + 1).ToString("00") + "_" + v.name.Replace(' ', '_') + ".png", tex.EncodeToPNG());
        cam.targetTexture = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(cam.gameObject);
    }

    private static Rigidbody Player()
    {
        var walker = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        return walker != null ? walker.GetComponent<Rigidbody>() : null;
    }

    private static void Finish(string status)
    {
        File.WriteAllText(ReportPath, "Eco shots " + System.DateTime.Now + "\n" + report);
        File.WriteAllText(Status, status);
        SessionState.SetInt(Key, 0);
        index = -1; since = 0;
        EditorApplication.delayCall += EditorApplication.ExitPlaymode;
    }
}
