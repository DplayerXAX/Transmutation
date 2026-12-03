using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Batch (isolated copy only, never saves): plays Scene_World and writes how many of each creature are really there
/// (many only appear at run time) and where: -executeMethod WorldCensus.Run -> Logs/WorldCensus.txt.
/// </summary>
public static class WorldCensus
{
    private static double since = -1;
    private static int errors;
    private static bool moved;
    private static string firstError = "";

    public static void Run()
    {
        if (!Application.isBatchMode) return;
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception) { if (errors++ < 6) firstError += "\n  " + m + " @ " + s.Split('\n')[0]; } };
        // Play Mode may start without a domain reload, so this subscription survives.
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup > 420) { File.WriteAllText("Logs/WorldCensus.txt", "TIMEOUT"); EditorApplication.Exit(2); return; }
        if (!EditorApplication.isPlaying) return;
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        if (world == null || !world.GenerationComplete) return;
        if (since < 0) since = EditorApplication.timeSinceStartup;
        var walker = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        if (!moved && walker != null && Object.FindFirstObjectByType<AsuraTerritory>() != null) { moved = true; walker.GetComponent<Rigidbody>().position = new Vector3(62f, 24f, 214f); }
        if (EditorApplication.timeSinceStartup - since < 40) return;
        var all = Object.FindObjectsByType<Creature>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var lines = all.GroupBy(c => c.GetType().Name).OrderBy(g => g.Key).Select(g => g.Key.PadRight(22) + g.Count(c => c.isActiveAndEnabled && !c.IsDead).ToString().PadLeft(4) +
            "  fallen " + g.Count(c => c.transform.position.y < -90f) + "  e.g. " + g.First().transform.position.ToString("0")).ToList();
        foreach (var lost in all.Where(x => x.transform.position.y < -90f)) lines.Add("lost " + lost.name + " " + lost.transform.position.ToString("0") + " parent " + (lost.transform.parent != null ? lost.transform.parent.name : "-"));
        foreach (var b in all.Where(x => x is BirdBones)) lines.Add("bones " + b.transform.position.ToString("0") + " active " + b.isActiveAndEnabled + " dead " + b.IsDead + " age " + b.Age);
        var territory = Object.FindFirstObjectByType<AsuraTerritory>();
        if (territory != null)
        {
            lines.Add("territory ready " + territory.Ready + " failed spawns " + territory.FailedSpawns + " formed " + territory.Formed + " captured " + territory.Captured);
            foreach (var home in territory.Homes) lines.Add("territory " + home.name + " living " + home.Living + " spawned " + home.Spawned + " nodes connected " + territory.Nodes.Count(n => n.home == home && n.Connected) + " at " + home.transform.position.ToString("0"));
            foreach (var fighter in all.Where(x => AsuraTerritory.IsFighter(x) && x.GetComponentInParent<AsuraTerritory>() != null || AsuraTerritory.IsFighter(x) && x.transform.position.y < 80f)) lines.Add("fighter " + fighter.name + " " + fighter.transform.position.ToString("0"));
            var cam = new GameObject("c").AddComponent<Camera>(); cam.farClipPlane = 700f; cam.fieldOfView = 60f;
            bool fog = RenderSettings.fog; RenderSettings.fog = false;
            void Shot(Vector3 from, Vector3 to, string name) { cam.transform.position = from; cam.transform.LookAt(to); var rt = new RenderTexture(1400, 900, 24); cam.targetTexture = rt; cam.Render(); cam.Render(); RenderTexture.active = rt; var tex = new Texture2D(1400, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1400, 900), 0, 0); tex.Apply(); Directory.CreateDirectory("ArtCaptures/AsuraRuins"); File.WriteAllBytes("ArtCaptures/AsuraRuins/" + name + ".png", tex.EncodeToPNG()); }
            Shot(new Vector3(-100f, 48f, 165f), new Vector3(-98f, 18f, 218f), "west");
            Shot(new Vector3(95f, 44f, 168f), new Vector3(112f, 18f, 228f), "east");
            Shot(new Vector3(0f, 85f, 150f), new Vector3(0f, 18f, 235f), "over");
            RenderSettings.fog = fog;
        }
        lines.Add("errors " + errors + firstError);
        lines.Add("frame " + (Time.frameCount / Time.realtimeSinceStartup).ToString("0.0") + " fps average since start (batch)");
        File.WriteAllLines("Logs/WorldCensus.txt", lines);
        EditorApplication.Exit(0);
    }
}
