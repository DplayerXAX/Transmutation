using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Batch review shots for the sense of scale in Scene_World (isolated copy only):
/// -executeMethod WorldScaleCapture.Run. Enters Play, waits for the world, then at a few viewpoints (eye 1.75 m above
/// the ground, the player moved there so streaming wakes the area) renders: the old look at the game's field of view,
/// with the distance haze, and with the haze at a narrower field of view. Shots go to ArtCaptures/WorldScale,
/// notes to Logs/WorldScaleCapture.txt.
/// </summary>
[InitializeOnLoad]
public static class WorldScaleCapture
{
    private const string Key = "WorldScaleCapture.Active";
    private const string Dir = "ArtCaptures/WorldScale";
    private const string LogPath = "Logs/WorldScaleCapture.txt";
    private const float Eye = 1.75f;
    private const int W = 1600, H = 900;

    private struct View { public string name; public Vector2 at; public Vector3 look; public float pitch; public float top; }

    private static readonly View[] Views =
    {
        new View { name = "1_spawn", at = new Vector2(-174f, -105f), look = new Vector3(0f, 0f, 120f), pitch = -2f },
        new View { name = "2_flowers", at = new Vector2(-55f, 5f), look = new Vector3(0f, 0f, 250f), pitch = -2f },
        // Under the island: the ground ray starts below it.
        new View { name = "3_basin", at = new Vector2(62f, 30f), look = new Vector3(160f, 0f, 45f), pitch = -9f, top = 70f },
        // On the sky climb's Rest 2 stone, 40 m up.
        new View { name = "4_climb", at = new Vector2(-17f, -12.8f), look = new Vector3(80f, 0f, 250f), pitch = -8f, top = 47f },
        new View { name = "5_ruins", at = new Vector2(0f, 222f), look = new Vector3(10f, 0f, -100f), pitch = -3f },
        new View { name = "6_east", at = new Vector2(205f, -60f), look = new Vector3(0f, 0f, -40f), pitch = -3f },
        new View { name = "7_west", at = new Vector2(-235f, 40f), look = new Vector3(0f, 0f, 20f), pitch = -3f },
        new View { name = "8_south", at = new Vector2(-60f, -250f), look = new Vector3(120f, 0f, -120f), pitch = -3f },
    };

    private static readonly List<string> log = new List<string>();
    private static bool subscribed;
    private static double started = -1, waitUntil;
    private static int view = -1;
    private static Camera capture;

    static WorldScaleCapture()
    {
        if (SessionState.GetBool(Key, false)) Subscribe();
    }

    public static void Run()
    {
        EditorSettings.asyncShaderCompilation = false;
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        SessionState.SetBool(Key, true);
        Subscribe();
        EditorApplication.EnterPlaymode();
    }

    // Domain reload may be off for Play, so the static constructor does not run again: subscribe here too.
    private static void Subscribe()
    {
        if (subscribed) return;
        subscribed = true;
        EditorApplication.update += Tick;
    }

    private static void Finish(int code)
    {
        Directory.CreateDirectory("Logs");
        File.WriteAllText(LogPath, string.Join("\n", log));
        SessionState.SetBool(Key, false);
        DistanceHaze.ViewOverride = null;
        EditorApplication.Exit(code);
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup > 1200) { log.Add("TIMEOUT"); Finish(2); return; }
        if (!EditorApplication.isPlaying) return;
        double now = EditorApplication.timeSinceStartup;
        if (started < 0) started = now;
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        if (view < 0)
        {
            bool decorReady = !WorldScaleDecor.Use || WorldScaleDecor.Built;
            if (world == null || !world.GenerationComplete || !decorReady || now - started < 15) { if (now - started < 300) return; }
            log.Add("world complete " + (world != null && world.GenerationComplete) + " after " + (now - started).ToString("0") + " s");
            log.Add("scale decor: " + (WorldScaleDecor.Built ? WorldScaleDecor.Report : "not built"));
            var go = new GameObject("World scale capture camera");
            capture = go.AddComponent<Camera>();
            if (Camera.main != null) { capture.CopyFrom(Camera.main); capture.targetTexture = null; }
            capture.enabled = false;
            if (Camera.main != null)
                capture.GetUniversalAdditionalCameraData().renderPostProcessing =
                    Camera.main.GetUniversalAdditionalCameraData().renderPostProcessing;
            capture.nearClipPlane = 0.1f;
            capture.farClipPlane = 2500f;
            DistanceHaze.ViewOverride = capture;
            log.Add("game camera: fov " + (Camera.main != null ? Camera.main.fieldOfView.ToString("0") : "?") +
                    ", far " + (Camera.main != null ? Camera.main.farClipPlane.ToString("0") : "?"));
            view = 0;
            Place(world);
            return;
        }
        if (now < waitUntil) return;

        View v = Views[view];
        // a: the look before today (wide view, no haze, no scale decor); b: view 62 + haze; c: b + scale decor.
        Decor(false);
        Shoot(v.name + "_a_before", false, 72f, false);
        Shoot(v.name + "_b_view_haze", true, 62f, false);
        Decor(true);
        Shoot(v.name + "_c_all", true, 62f, false);
        if (view == 0) Shoot(v.name + "_z_haze_amount", true, 62f, true);
        log.Add(v.name + ": eye " + capture.transform.position.ToString("0.0") + ", fog " +
                RenderSettings.fogStartDistance.ToString("0") + "-" + RenderSettings.fogEndDistance.ToString("0") +
                " m, fog colour " + RenderSettings.fogColor + ", haze passes so far " + DistanceHaze.Drawn +
                ", haze driver " + (Object.FindFirstObjectByType<WorldDistanceHaze>() != null));
        DistanceHaze.On = true;
        view++;
        if (view >= Views.Length) { Finish(0); return; }
        Place(world);
    }

    private static void Decor(bool on)
    {
        if (WorldScaleDecor.Root != null) WorldScaleDecor.Root.gameObject.SetActive(on);
    }

    private static void Place(ProceduralWorld world)
    {
        View v = Views[view];
        // Ground: first solid surface below the view's ray start (default: the terrain column's surface).
        world.ColumnHeights(new Vector3(v.at.x, 0f, v.at.y), out float ground, out _, out _);
        if (v.top > 0f && Physics.Raycast(new Vector3(v.at.x, v.top, v.at.y), Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore))
            ground = hit.point.y;
        Vector3 eye = new Vector3(v.at.x, ground + Eye, v.at.y);
        var player = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        if (player != null)
        {
            var body = player.GetComponent<Rigidbody>();
            if (body != null) { body.isKinematic = true; body.position = eye + Vector3.down * 0.75f; }
            player.transform.position = eye + Vector3.down * 0.75f;
        }
        Vector3 flat = v.look - eye; flat.y = 0f;
        capture.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(flat.normalized) * Quaternion.Euler(-v.pitch, 0f, 0f));
        // Let streaming wake the area and the fog settle at the new height.
        waitUntil = EditorApplication.timeSinceStartup + 8;
    }

    private static void Shoot(string name, bool haze, float fov, bool debug)
    {
        Directory.CreateDirectory(Dir);
        DistanceHaze.On = haze;
        DistanceHaze.Debug = debug;
        capture.fieldOfView = fov;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(W, H, TextureFormat.RGB24, false);
        try
        {
            capture.targetTexture = rt;
            capture.Render();
            capture.Render();
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            image.Apply();
            File.WriteAllBytes(Dir + "/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            DistanceHaze.Debug = false;
            RenderTexture.active = null;
            capture.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(image);
        }
    }
}
