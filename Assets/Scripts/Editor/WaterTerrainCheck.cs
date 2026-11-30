using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Batch checks for the water terrain over the crack (World/WaterTerrain). No menu.
/// Batch: Unity.exe -batchmode -projectPath P -executeMethod WaterTerrainCheck.Batch -waterProbe | -waterTest | -waterRegion
///   -waterProbe  Play, wait for the terrain, write the air runs round the west crack to Logs/WaterProbe.txt, stop.
///   -waterTest   Play, wait for the water terrain, test it, screenshots to ArtCaptures/WaterTerrain, log Logs/WaterTerrainTest.txt.
///   -waterRegion Play, log the regional layout, screenshots to ArtCaptures/WaterTerrain/Regional, timings, log Logs/WaterRegionTest.txt.
/// In the open editor: write "clearlook <label>" to Temp/WaterCheck.request (Scene_World open, not playing). The editor
/// refreshes assets first (so edited scripts and shaders compile even with Unity in the background). The game
/// view is maximised, Play runs WaterClearLookTest (screenshots to ArtCaptures/WaterTerrain/ClearLook named with the
/// label, timings, the F10 jump toggle), log Logs/WaterClearLook_<label>.txt, then Play stops and the view is restored.
/// </summary>
[InitializeOnLoad]
public static class WaterTerrainCheck
{
    private const string Key = "WaterTerrainCheck";
    private static double started = -1, stepTime;
    private static int step;
    private static readonly StringBuilder log = new StringBuilder();

    static WaterTerrainCheck()
    {
        EditorApplication.update += Tick;
        // The editor request runner (PollRequest) is switched off (Daniel, 2026-11-29: tests took too long).
        // Add "EditorApplication.update += PollRequest;" here to use "clearlook <label>" requests again.
        // A request cut short (Play stopped by hand) must not run again on the next Play.
        EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.EnteredEditMode && Command == "clearlook") { Command = ""; SetGameViewMaximised(false); }
        };
        if (InBatch) EditorApplication.update += () => { if (EditorApplication.timeSinceStartup > 1500.0) EditorApplication.Exit(3); };
    }

    private static bool InBatch => Has("-waterProbe") || Has("-waterTest") || Has("-waterRegion");
    private static bool Has(string arg) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), arg) >= 0;
    private static string Command { get => SessionState.GetString(Key, ""); set => SessionState.SetString(Key, value); }

    private const string RequestFile = "Temp/WaterCheck.request";
    private static System.DateTime lastRefreshFor;
    /// <summary>Label of the current editor request (part of the screenshot and log names).</summary>
    public static string Label { get => SessionState.GetString(Key + ".label", "now"); private set => SessionState.SetString(Key + ".label", value); }

    // Editor requests: only when idle (not playing, not compiling, not importing).
    private static void PollRequest()
    {
        if (InBatch || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (!File.Exists(RequestFile)) return;
        // Pick up changed scripts and shaders first (the editor does not refresh by itself while in the background).
        // If that starts a compile, the request waits for the reload.
        if (lastRefreshFor != File.GetLastWriteTimeUtc(RequestFile))
        {
            lastRefreshFor = File.GetLastWriteTimeUtc(RequestFile);
            AssetDatabase.Refresh();
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        }
        string[] words = File.ReadAllText(RequestFile).Trim().Split(' ');
        File.Delete(RequestFile);
        if (words.Length == 0 || words[0] != "clearlook") return;
        Label = words.Length > 1 ? words[1] : "now";
        Command = "clearlook";
        started = -1;
        step = 0;
        log.Clear();
        if (EditorSceneManager.GetActiveScene().name != "Scene_World") { Write("Scene_World is not the open scene; nothing run."); Command = ""; return; }
        SetGameViewMaximised(true);
        EditorApplication.EnterPlaymode();
    }

    // Play Maximized for the measurements (put back afterwards).
    private static void SetGameViewMaximised(bool on)
    {
        var type = System.Type.GetType("UnityEditor.GameView,UnityEditor");
        if (type == null) return;
        Object[] views = Resources.FindObjectsOfTypeAll(type);
        if (views.Length == 0) return;
        var view = (EditorWindow)views[0];
        view.maximized = on;
    }

    public static void Batch()
    {
        EditorSettings.asyncShaderCompilation = false;
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        Command = Has("-waterProbe") ? "probe" : Has("-waterRegion") ? "region" : "test";
        started = -1;
        step = 0;
        log.Clear();
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (Command == "" || !EditorApplication.isPlaying) return;
        try
        {
            if (started < 0) started = EditorApplication.timeSinceStartup;
            var world = Object.FindFirstObjectByType<ProceduralWorld>();
            double t = EditorApplication.timeSinceStartup - started;
            if (world == null || !world.GenerationComplete)
            {
                if (t > 240) Finish("terrain timeout");
                return;
            }
            if (Command == "probe") { Probe(world); Finish("probe done"); }
            else TestStep();
        }
        catch (System.Exception e) { Write("error: " + e); Finish("error"); }
    }

    private static void Finish(string status)
    {
        Write("finished: " + status);
        bool editorRequest = Command == "clearlook";
        Command = "";
        if (editorRequest) EditorApplication.delayCall += () => SetGameViewMaximised(false);
        EditorApplication.ExitPlaymode();
        if (InBatch) EditorApplication.delayCall += () => EditorApplication.Exit(0);
    }

    private static void Write(string line)
    {
        log.AppendLine(line);
        Directory.CreateDirectory("Logs");
        File.WriteAllText(Command == "probe" ? "Logs/WaterProbe.txt" : Command == "region" ? "Logs/WaterRegionTest.txt" :
            Command == "clearlook" ? "Logs/WaterClearLook_" + Label + ".txt" : "Logs/WaterTerrainTest.txt", log.ToString());
    }

    // ---------------- Probe ----------------

    // One line per column: x z, then the air runs bottom..top.
    private static void Probe(ProceduralWorld world)
    {
        log.Clear();
        for (float x = -135f; x <= -35f; x += 4f)
        for (float z = 140f; z <= 215f; z += 4f)
        {
            var sb = new StringBuilder();
            sb.Append(x).Append(' ').Append(z).Append(':');
            bool air = false;
            float start = 0f;
            for (float y = -80f; y <= 60f; y += 1.5f)
            {
                bool a = world.SampleDensity(new Vector3(x, y, z)) <= 0f;
                if (a && !air) { start = y; air = true; }
                if (!a && air) { sb.Append(' ').Append(start).Append("..").Append(y - 1.5f); air = false; }
            }
            if (air) sb.Append(' ').Append(start).Append("..sky");
            log.AppendLine(sb.ToString());
        }
        File.WriteAllText("Logs/WaterProbe.txt", log.ToString());
    }

    // ---------------- Test ----------------

    private static void TestStep()
    {
        if (EditorApplication.timeSinceStartup < stepTime) return;
        if (Command == "region") WaterRegionTest.Step(ref step, Write, Wait, Finish);
        else if (Command == "clearlook") WaterClearLookTest.Step(ref step, Label, Write, Wait, Finish);
        else WaterTerrainTest.Step(ref step, Write, Wait, Finish);
    }

    private static void Wait(double seconds) => stepTime = EditorApplication.timeSinceStartup + seconds;
}
