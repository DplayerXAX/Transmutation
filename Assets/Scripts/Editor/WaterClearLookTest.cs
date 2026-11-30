using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// Play test for the clear water look (run from the open editor by WaterTerrainCheck, "clearlook <label>"):
/// fixed views of the water (lake from the crack rim, close over rock, inside lakes, the reverse waterfall, the cave
/// pool) saved as ArtCaptures/WaterTerrain/ClearLook/<label>_before_<view>.png and <label>_after_<view>.png: the
/// "before" pass swaps the water materials to copies of the old shaders (Editor/WaterBefore, Hidden/Capstone/Before/...)
/// in the same Play session, so both passes show the very same moment and layout;
/// render timings with and without the gravity water; game-loop frame time with the game view maximised; and the
/// F10 continuous jump (key presses queued into the Input System).
/// </summary>
public static class WaterClearLookTest
{
    private const string Folder = "ArtCaptures/WaterTerrain/ClearLook";
    private static double frameSum;
    private static int frames;
    private static float heightBefore;
    private static GraphicsQuality.Level previous;

    private struct View { public string name; public Vector3 from, at; }

    public static void Step(ref int step, string label, System.Action<string> log, System.Action<double> wait, System.Action<string> finish)
    {
        var water = WaterTerrain.Instance;
        var controller = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        if (water == null || !water.Built || controller == null)
        {
            if (Time.realtimeSinceStartup > 900f) finish("water terrain never built");
            return;
        }
        Rigidbody body = controller.GetComponent<Rigidbody>();
        Camera cam = controller.PlayerCamera != null ? controller.PlayerCamera : Camera.main;
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        int mask = 1 << world.TerrainLayer;
        Vector3 rim = Ground(new Vector3(-110f, 0f, 150f), mask) + Vector3.up * 1.7f;
        Vector3 air = Ground(new Vector3(-140f, 0f, 140f), mask) + Vector3.up * 30f;
        switch (step)
        {
            case 0:
                // Shots and timings on the High preset (Daniel's own choice is put back at the end).
                previous = GraphicsQuality.Current;
                GraphicsQuality.Set(GraphicsQuality.Level.High, false);
                log($"label {label}; quality was {previous}, test on {GraphicsQuality.Current}; game view maximised for frame times");
                Place(body, controller, rim, new Vector3(-95f, 30f, 195f));
                wait(5);
                step++;
                break;
            case 1:
            {
                View[] views = Views(water, mask);
                for (int pass = 0; pass < 2; pass++)
                {
                    bool before = pass == 0;
                    int swapped = Swap(before);
                    GravityWell.ProjectCaustics = !before;
                    string tag = before ? "before" : "after";
                    log($"--- {tag} ({swapped} materials on the {(before ? "old" : "new")} shaders)");
                    foreach (View v in views) Shot(cam, v, label + "_" + tag, log);
                    // Timings: the same views rendered with and without the gravity water.
                    foreach (View v in views)
                        if (v.name.StartsWith("01") || v.name.StartsWith("02") || v.name.StartsWith("03")) Time3(cam, v, log);
                }
                GravityWell.ProjectCaustics = GraphicsQuality.Active.waterCheapBeyond > 0f;
                Place(body, controller, rim, new Vector3(-95f, 30f, 195f));
                frameSum = 0; frames = 0;
                wait(1);
                step++;
                break;
            }
            case 2:
            case 3:
                frameSum += Time.unscaledDeltaTime; frames++;
                if (frames < 150) return;
                log($"game loop frame time {(step == 2 ? "on the crack rim facing the region" : "swimming in the High Lake")} (editor, Play maximised): {frameSum / frames * 1000.0:0.0} ms over {frames} frames");
                frameSum = 0; frames = 0;
                if (step == 2) { Place(body, controller, water.Lakes[1].Centre, water.Lakes[0].Centre); wait(1); }
                else
                {
                    // F10 test: first a jump in mid-air with continuous jump off (should do nothing).
                    SmoothFirstPersonController.DevContinuousJump = false;
                    Place(body, controller, air, air + Vector3.forward * 10f);
                    wait(0.6);
                }
                step++;
                break;
            case 4: Press(Key.Space, true); step++; break;
            case 5: Press(Key.Space, false); wait(0.15); step++; break;
            case 6:
                log($"F10 off: mid-air jump press -> vertical speed {body.linearVelocity.y:0.0} m/s (should be falling, below 0)");
                Press(Key.F10, true);
                step++;
                break;
            case 7: Press(Key.F10, false); wait(0.1); step++; break;
            case 8:
                log($"F10 pressed -> continuous jump {(SmoothFirstPersonController.DevContinuousJump ? "on" : "still off")}");
                if (!SmoothFirstPersonController.DevContinuousJump) { DevContinuousJump.Toggle(); log("  (key not seen by the game, turned on through DevContinuousJump.Toggle)"); }
                Place(body, controller, air, air + Vector3.forward * 10f);
                wait(0.6);
                step++;
                break;
            case 9: heightBefore = body.position.y; Press(Key.Space, true); step++; break;
            case 10: Press(Key.Space, false); wait(0.15); step++; break;
            case 11:
                log($"F10 on: first mid-air jump -> vertical speed {body.linearVelocity.y:0.0} m/s, height {body.position.y - heightBefore:+0.0;-0.0} m");
                Directory.CreateDirectory(Folder);
                ScreenCapture.CaptureScreenshot($"{Folder}/{label}_f10_indicator.png");
                log($"game view capture {Folder}/{label}_f10_indicator.png (dot in the top-left corner)");
                wait(0.5);
                step++;
                break;
            case 12: Press(Key.Space, true); step++; break;
            case 13: Press(Key.Space, false); wait(0.15); step++; break;
            case 14:
                log($"F10 on: second mid-air jump -> vertical speed {body.linearVelocity.y:0.0} m/s, height {body.position.y - heightBefore:+0.0;-0.0} m");
                wait(0.4);
                step++;
                break;
            case 15: Press(Key.Space, true); step++; break;
            case 16: Press(Key.Space, false); wait(0.15); step++; break;
            case 17:
                log($"F10 on: third mid-air jump -> vertical speed {body.linearVelocity.y:0.0} m/s, height {body.position.y - heightBefore:+0.0;-0.0} m");
                SmoothFirstPersonController.DevContinuousJump = false;
                // Low preset view of the after look, then the player's own preset again.
                GraphicsQuality.Set(GraphicsQuality.Level.Low, false);
                Shot(cam, Views(water, mask)[1], label + "_after_low", log);
                Shot(cam, Views(water, mask)[2], label + "_after_low", log);
                GraphicsQuality.Set(previous, false);
                finish("clear look test done");
                break;
        }
    }

    private static View[] Views(WaterTerrain water, int mask)
    {
        GravityWell west = water.Lakes[0], high = water.Lakes[1], crack = water.Lakes[3];
        ReverseWaterfall fall = water.Fall;
        GravityWell low = water.Blobs[0];
        Vector3 rim = Ground(new Vector3(-110f, 0f, 150f), mask) + Vector3.up * 1.7f;
        return new[]
        {
            new View { name = "01_lake_from_crack_rim", from = rim, at = new Vector3(-95f, 30f, 195f) },
            new View { name = "02_close_over_rock_crack_lake", from = crack.Centre + new Vector3(-7f, 9f, -5f), at = crack.Centre + new Vector3(2f, -4f, 2f) },
            new View { name = "03_inside_high_lake", from = high.Centre + new Vector3(2f, -1.5f, -3f), at = west.Centre },
            new View { name = "04_inside_crack_lake", from = crack.Centre + new Vector3(-4f, 1f, -1f), at = water.PathCrack[3].Centre },
            new View { name = "05_close_low_blob_over_rim", from = low.Centre + new Vector3(-6f, 1.5f, -6f), at = low.Centre + Vector3.down * 2f },
            new View { name = "06_reverse_waterfall", from = new Vector3(-92f, 4f, 160f), at = fall.PointAt(fall.Length * 0.55f) },
            new View { name = "07_waterfall_from_crack_floor", from = new Vector3(-109.5f, -31.2f, 163.5f), at = fall.PointAt(fall.Length * 0.75f) },
            new View { name = "08_cave_pool", from = new Vector3(-94f, -60.5f, 158f), at = water.Pool.Centre + Vector3.up * 2f },
            new View { name = "09_region_above_oblique", from = new Vector3(-150f, 70f, 150f), at = new Vector3(-90f, 22f, 200f) },
        };
    }

    private static readonly string[] Shaders = { "Capstone/World/GravityWater", "Capstone/World/RisingWater", "Capstone/World/WaterDrops", "Capstone/Cave/HangingWater" };

    // Puts every water material on the old shader copies (before = true) or back on the new ones. Colours are reset
    // to the defaults of the shader they move to, as those changed with the new look. Returns how many moved.
    private static int Swap(bool before)
    {
        int count = 0;
        foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
        {
            if (m == null || m.shader == null) continue;
            for (int i = 0; i < Shaders.Length; i++)
            {
                string now = Shaders[i], old = "Hidden/Capstone/Before/" + now.Substring(now.LastIndexOf('/') + 1);
                if (m.shader.name != (before ? now : old)) continue;
                Shader to = Shader.Find(before ? old : now);
                if (to == null) continue;
                m.shader = to;
                for (int p = 0; p < to.GetPropertyCount(); p++)
                    if (to.GetPropertyType(p) == UnityEngine.Rendering.ShaderPropertyType.Color)
                        m.SetColor(to.GetPropertyNameId(p), to.GetPropertyDefaultVectorValue(p));
                count++;
            }
        }
        return count;
    }

    // Queues a key down or up into the Input System (the game reads it next frame).
    private static void Press(Key key, bool down)
    {
        Keyboard k = Keyboard.current;
        if (k == null) return;
        InputSystem.QueueStateEvent(k, down ? new KeyboardState(key) : new KeyboardState());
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

    // Culling, cheap shading and caustic boxes follow the given view point (normally the main camera).
    private static void Aim(Vector3 from)
    {
        GravityWell.ViewPoint = from;
        GravityWell.DrawnCount = 0;
        GravityWell.CheapCount = 0;
        foreach (GravityWell w in GravityWell.All) w.UpdateLobes(Time.time);
        GravityWell.UploadAll();
    }

    private static Camera Make(Camera cam, View v)
    {
        var look = new GameObject("Water clear look camera").AddComponent<Camera>();
        look.CopyFrom(cam);
        look.transform.position = v.from;
        look.transform.LookAt(v.at);
        return look;
    }

    private static void Shot(Camera cam, View v, string label, System.Action<string> log)
    {
        Directory.CreateDirectory(Folder);
        Aim(v.from);
        Camera look = Make(cam, v);
        const int W = 1600, H = 900;
        var rt = new RenderTexture(W, H, 24);
        look.targetTexture = rt;
        look.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        RenderTexture.active = null;
        string path = $"{Folder}/{label}_{v.name}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        look.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(look.gameObject);
        log($"screenshot {path}");
    }

    // One view rendered 30 times at 1920x1080 with the gravity water and without it.
    private static void Time3(Camera cam, View v, System.Action<string> log)
    {
        Aim(v.from);
        Camera look = Make(cam, v);
        var rt = new RenderTexture(1920, 1080, 24);
        look.targetTexture = rt;
        var px = new Texture2D(1, 1, TextureFormat.RGB24, false);
        var renderers = new List<MeshRenderer>();
        foreach (GravityWell w in GravityWell.All)
            foreach (MeshRenderer r in w.GetComponentsInChildren<MeshRenderer>()) if (r.enabled) renderers.Add(r);
        double on = Measure(look, rt, px);
        foreach (MeshRenderer r in renderers) r.enabled = false;
        double off = Measure(look, rt, px);
        foreach (MeshRenderer r in renderers) r.enabled = true;
        log($"render time {v.name}: {on:0.00} ms with the water, {off:0.00} ms without -> water {on - off:0.00} ms (1920x1080, {renderers.Count} blobs drawn, {GravityWell.CheapCount} cheap)");
        look.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(px);
        Object.DestroyImmediate(look.gameObject);
    }

    private static double Measure(Camera look, RenderTexture rt, Texture2D px)
    {
        // Warm-up, then 30 renders; reading a pixel waits for the GPU. Best of three runs, as the editor is noisy.
        look.Render();
        RenderTexture.active = rt;
        px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
        double best = double.MaxValue;
        for (int run = 0; run < 3; run++)
        {
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 30; i++) look.Render();
            px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            px.Apply();
            watch.Stop();
            best = System.Math.Min(best, watch.Elapsed.TotalMilliseconds / 30.0);
        }
        RenderTexture.active = null;
        return best;
    }
}
