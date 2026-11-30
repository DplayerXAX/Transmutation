using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Batch bench for the graphics presets (World/GraphicsQuality). No menu.
/// Unity.exe -batchmode -projectPath P -executeMethod GraphicsQualityBench.Batch -graphicsBench
/// Plays Scene_World, then at a few views (spawn, flower meadow, crack rim facing the water, inside the High Lake):
///   - renders the player camera at 1920x1080 with High, with each single setting turned down to its Low value,
///     and with the Medium and Low presets; median time per render (CPU + GPU, waits for the GPU each time),
///   - game loop frame time for High / Medium / Low,
///   - a screenshot per preset in ArtCaptures/GraphicsQuality.
/// Report: Logs/GraphicsQualityBench.txt.
/// </summary>
[InitializeOnLoad]
public static class GraphicsQualityBench
{
    private const string Key = "GraphicsQualityBench", ReportPath = "Logs/GraphicsQualityBench.txt", Shots = "ArtCaptures/GraphicsQuality";
    private static readonly StringBuilder log = new StringBuilder();
    private static double started = -1, waitUntil;
    private static int step, view;
    private static Vector3 spawn, spawnLook;

    private struct View { public string name; public Vector3 at, look; }
    private static readonly List<View> views = new List<View>();

    private struct Config { public string name; public GraphicsQuality.Preset preset; }

    static GraphicsQualityBench()
    {
        EditorApplication.update += Tick;
        if (InBatch) EditorApplication.update += () => { if (EditorApplication.timeSinceStartup > 1800.0) EditorApplication.Exit(3); };
    }

    private static bool InBatch => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-graphicsBench") >= 0;
    private static bool Running { get => SessionState.GetBool(Key, false); set => SessionState.SetBool(Key, value); }

    public static void Batch()
    {
        EditorSettings.asyncShaderCompilation = false;
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        Running = true;
        step = 0; view = 0; started = -1;
        log.Clear();
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (!Running || !EditorApplication.isPlaying) return;
        try
        {
            if (started < 0) started = EditorApplication.timeSinceStartup;
            if (EditorApplication.timeSinceStartup < waitUntil) return;
            var world = Object.FindFirstObjectByType<ProceduralWorld>();
            var water = WaterTerrain.Instance;
            if (world == null || !world.GenerationComplete || water == null || !water.Built || GraphicsQuality.Instance == null)
            {
                if (EditorApplication.timeSinceStartup - started > 400) Finish("world never finished loading");
                return;
            }
            Step(world, water);
        }
        catch (System.Exception e) { Write("error: " + e); Finish("error"); }
    }

    private static void Step(ProceduralWorld world, WaterTerrain water)
    {
        var controller = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        Rigidbody body = controller.GetComponent<Rigidbody>();
        Camera cam = controller.PlayerCamera != null ? controller.PlayerCamera : Camera.main;
        int mask = 1 << world.TerrainLayer;
        switch (step)
        {
            case 0:
            {
                spawn = body.position;
                spawnLook = spawn + cam.transform.forward * 20f;
                views.Clear();
                views.Add(new View { name = "spawn", at = spawn, look = spawnLook });
                // Meadow: a tile about 45 m from the middle, looking across the field.
                Vector3 middle = new Vector3(-55f, 0f, 45f);
                FloraPatch best = null; float bestScore = 1e9f;
                foreach (FloraPatch tile in Object.FindObjectsByType<FloraPatch>(FindObjectsSortMode.None))
                {
                    float d = Mathf.Abs(Vector2.Distance(new Vector2(tile.transform.position.x, tile.transform.position.z), new Vector2(middle.x, middle.z)) - 45f);
                    if (d < bestScore) { bestScore = d; best = tile; }
                }
                if (best != null)
                {
                    Vector3 at = best.transform.position + Vector3.up * 1.8f;
                    views.Add(new View { name = "flower meadow", at = at, look = new Vector3(middle.x, at.y - 2f, middle.z) });
                }
                Vector3 rim = Ground(new Vector3(-110f, 0f, 150f), mask) + Vector3.up * 1.7f;
                views.Add(new View { name = "crack rim facing the water", at = rim, look = new Vector3(-95f, 30f, 195f) });
                GravityWell high = water.Lakes[1];
                views.Add(new View { name = "inside the High Lake", at = high.Centre + new Vector3(2f, -1.5f, -3f), look = water.Lakes[0].Centre });
                Write($"Graphics quality bench {System.DateTime.Now:yyyy-MM-dd HH:mm}, Scene_World, batch mode, render 1920x1080 (player camera), best of 4 rounds, each the median of 15 renders");
                Write("render ms = one camera render, CPU + GPU, waiting for the GPU each time. 'saves' = High minus this.");
                Write("");
                step = 1;
                break;
            }
            case 1:
            {
                if (view >= views.Count) { Finish("done"); return; }
                View v = views[view];
                Place(body, controller, v.at, v.look);
                GraphicsQuality.Set(GraphicsQuality.Level.High, false);
                waitUntil = EditorApplication.timeSinceStartup + 4.0; // decor wakes up, water follows the camera
                step = 2;
                break;
            }
            case 2:
            {
                View v = views[view];
                Place(body, controller, v.at, v.look);
                MeasureView(v, cam);
                // Game loop frame time per preset.
                frameLevel = 0; frameSum = 0; frameCount = -10;
                GraphicsQuality.Set(GraphicsQuality.Level.High, false);
                step = 3;
                break;
            }
            case 3:
            {
                Place(body, controller, views[view].at, views[view].look);
                GraphicsQuality.Instance.CullAllDecorNow();
                frameCount++;
                if (frameCount > 0) frameSum += Time.unscaledDeltaTime;
                if (frameCount < 150) return;
                frameMs[frameLevel] = frameSum / frameCount * 1000.0;
                frameLevel++;
                if (frameLevel < 3)
                {
                    GraphicsQuality.Set(frameLevel == 1 ? GraphicsQuality.Level.Medium : GraphicsQuality.Level.Low, false);
                    frameSum = 0; frameCount = -10;
                    return;
                }
                Write($"  game loop frame time (150 frames): High {frameMs[0]:0.0} ms, Medium {frameMs[1]:0.0} ms, Low {frameMs[2]:0.0} ms");
                Write("");
                GraphicsQuality.Set(GraphicsQuality.Level.High, false);
                view++;
                step = 1;
                break;
            }
        }
    }

    private static int frameLevel, frameCount;
    private static double frameSum;
    private static readonly double[] frameMs = new double[3];

    private static List<Config> Configs()
    {
        GraphicsQuality.Preset h = GraphicsQuality.High, l = GraphicsQuality.Low;
        var list = new List<Config>();
        void Add(string name, System.Func<GraphicsQuality.Preset, GraphicsQuality.Preset> change) => list.Add(new Config { name = name, preset = change(h) });
        Add("High (baseline)", p => p);
        Add("render scale 0.85", p => { p.renderScale = 0.85f; return p; });
        Add("render scale 0.7", p => { p.renderScale = 0.7f; return p; });
        Add("shadows 22 m, 1024, 1 cascade", p => { p.shadowDistance = l.shadowDistance; p.shadowResolution = l.shadowResolution; p.cascades = l.cascades; return p; });
        Add("shadows 35 m, 2 cascades", p => { p.shadowDistance = 35f; p.cascades = 2; return p; });
        Add("hard shadows", p => { p.softShadows = false; return p; });
        Add("no point/spot light shadows", p => { p.localLightShadows = false; return p; });
        Add("SSAO off", p => { p.ssao = false; return p; });
        Add("water: cheap shading everywhere, hide > 150 m", p => { p.waterCheapBeyond = l.waterCheapBeyond; p.waterHideBeyond = l.waterHideBeyond; return p; });
        Add("lilies + meadow flowers nearer", p => { p.lilyScale = l.lilyScale; p.lilyHideBeyond = l.lilyHideBeyond; p.flowerScale = l.flowerScale; return p; });
        Add("decor culled (70 / 160 m)", p => { p.decorSmallBeyond = l.decorSmallBeyond; p.decorLargeBeyond = l.decorLargeBeyond; return p; });
        Add("LOD bias 1", p => { p.lodBias = l.lodBias; return p; });
        list.Add(new Config { name = "Medium preset", preset = GraphicsQuality.Medium });
        list.Add(new Config { name = "Low preset", preset = GraphicsQuality.Low });
        list.Add(new Config { name = "High again (drift check)", preset = h });
        return list;
    }

    private const int Rounds = 4, Samples = 15;

    // Every setting is first rendered once (shader variants and render targets get made), then all of them are
    // measured in turn, Rounds times over; the best round's median counts, so one-off hitches do not.
    private static void MeasureView(View v, Camera cam)
    {
        Write($"View: {v.name} at {v.at} looking at {v.look}");
        var rt = new RenderTexture(1920, 1080, 24);
        var px = new Texture2D(1, 1, TextureFormat.RGB24, false);
        RenderTexture keep = cam.targetTexture;
        List<Config> configs = Configs();
        var best = new double[configs.Count];
        var spread = new List<double>[configs.Count];
        for (int i = 0; i < configs.Count; i++) { best[i] = double.MaxValue; spread[i] = new List<double>(); }
        for (int round = -1; round < Rounds; round++)
            for (int i = 0; i < configs.Count; i++)
            {
                ApplyNow(configs[i].preset, cam);
                cam.targetTexture = rt;
                double ms = Median(cam, rt, px, round < 0 ? 3 : Samples);
                cam.targetTexture = keep;
                if (round < 0) continue;
                best[i] = System.Math.Min(best[i], ms);
                spread[i].Add(ms);
            }
        double baseline = best[0];
        for (int i = 0; i < configs.Count; i++)
        {
            Config c = configs[i];
            ApplyNow(c.preset, cam);
            GraphicsQuality.Instance.DecorCount(out int culled, out int total);
            string extra = c.name.StartsWith("decor") || c.name.EndsWith("preset") ? $"  (decor off {culled}/{total})" : "";
            string water = c.name.StartsWith("water") || c.name.EndsWith("preset") || c.name.StartsWith("High (") ? $"  (water drawn {GravityWell.DrawnCount}, cheap {GravityWell.CheapCount})" : "";
            spread[i].Sort();
            Write($"  {c.name,-48} {best[i],7:0.00} ms   saves {baseline - best[i],6:0.00} ms   rounds {spread[i][0]:0.0}..{spread[i][spread[i].Count - 1]:0.0}{extra}{water}");
            if (c.name == "High (baseline)") Shot(cam, v.name, "High");
            if (c.name == "Medium preset") Shot(cam, v.name, "Medium");
            if (c.name == "Low preset") Shot(cam, v.name, "Low");
        }
        cam.targetTexture = keep;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(px);
        ApplyNow(GraphicsQuality.High, cam);
    }

    // Applies a preset and brings the water and decor up to date at once (they normally follow over a few frames).
    private static void ApplyNow(GraphicsQuality.Preset p, Camera cam)
    {
        GraphicsQuality.Instance.Apply(p);
        GraphicsQuality.Instance.CullAllDecorNow();
        GravityWell.ViewPoint = cam.transform.position;
        GravityWell.DrawnCount = 0;
        GravityWell.CheapCount = 0;
        foreach (GravityWell w in GravityWell.All) w.UpdateLobes(Time.time);
        GravityWell.UploadAll();
    }

    private static double Median(Camera cam, RenderTexture rt, Texture2D px, int samples)
    {
        RenderTexture.active = rt;
        for (int i = 0; i < 3; i++) { cam.Render(); px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); px.Apply(); }
        var times = new List<double>();
        var watch = new Stopwatch();
        for (int i = 0; i < samples; i++)
        {
            watch.Restart();
            cam.Render();
            px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            px.Apply();
            watch.Stop();
            times.Add(watch.Elapsed.TotalMilliseconds);
        }
        RenderTexture.active = null;
        times.Sort();
        return times[times.Count / 2];
    }

    private static void Shot(Camera cam, string viewName, string level)
    {
        Directory.CreateDirectory(Shots);
        const int W = 1600, H = 900;
        var rt = new RenderTexture(W, H, 24);
        RenderTexture keep = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        RenderTexture.active = null;
        cam.targetTexture = keep;
        File.WriteAllBytes($"{Shots}/{viewName.Replace(' ', '_')}_{level}.png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }

    private static Vector3 Ground(Vector3 spot, int mask) =>
        Physics.Raycast(new Vector3(spot.x, 70f, spot.z), Vector3.down, out RaycastHit hit, 160f, mask) ? hit.point : new Vector3(spot.x, 10f, spot.z);

    private static void Place(Rigidbody body, SmoothFirstPersonController controller, Vector3 at, Vector3 lookAt)
    {
        body.position = at;
        body.transform.position = at;
        if (!body.isKinematic) body.linearVelocity = Vector3.zero;
        Vector3 d = lookAt - at;
        controller.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg);
    }

    private static void Finish(string status)
    {
        Write("finished: " + status);
        Running = false;
        EditorApplication.ExitPlaymode();
        if (InBatch) EditorApplication.delayCall += () => EditorApplication.Exit(0);
    }

    private static void Write(string line)
    {
        log.AppendLine(line);
        Directory.CreateDirectory("Logs");
        File.WriteAllText(ReportPath, log.ToString());
    }
}
