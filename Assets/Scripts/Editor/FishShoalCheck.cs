using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Short batch check of the fish shoal in the reverse waterfall: fish made, the shoal climbs, the current is calm
/// round it, the player is carried up inside it. Log Logs/FishShoalTest.txt, picture ArtCaptures/FishShoal.
/// Unity.exe -batchmode -projectPath P -executeMethod FishShoalCheck.Batch -fishTest
/// </summary>
[InitializeOnLoad]
public static class FishShoalCheck
{
    private const string LogPath = "Logs/FishShoalTest.txt";
    private static readonly List<string> log = new List<string>();
    private static int step;
    private static double wait;
    private static float startAlong, startHeight;

    private static bool InBatch => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fishTest") >= 0;

    static FishShoalCheck()
    {
        if (!InBatch) return;
        EditorApplication.update += Tick;
        EditorApplication.update += () => { if (EditorApplication.timeSinceStartup > 900.0) EditorApplication.Exit(3); };
    }

    public static void Batch()
    {
        EditorSettings.asyncShaderCompilation = false;
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        step = 0;
        EditorApplication.EnterPlaymode();
    }

    private static void Write(string line) { log.Add(line); Directory.CreateDirectory("Logs"); File.WriteAllLines(LogPath, log); }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < wait) return;
        FishShoal shoal = FishShoal.Instance;
        ReverseWaterfall fall = ReverseWaterfall.Instance;
        var controller = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        Rigidbody body = controller != null ? controller.GetComponent<Rigidbody>() : null;
        switch (step)
        {
            case 0:
                if (Time.time > 150f) { Write("no reverse waterfall or fish after 150 s"); Done(); return; }
                if (fall == null || shoal == null || shoal.FishCount == 0 || body == null) return;
                Write($"reverse waterfall {fall.Length:0.0} m long, fish {shoal.FishCount}, shoal at {shoal.Along:0.0} m, climbing {shoal.Climbing}");
                step = 1;
                break;
            case 1:
                if (!shoal.Climbing) return;
                Write($"climbing from {shoal.Along:0.0} m; current left at the shoal {FishShoal.FlowScale(shoal.Along):0.00}, 8 m away {FishShoal.FlowScale(shoal.Along + 8f):0.00}");
                WaterSample s = WaterSystem.Sample(fall.PointAt(shoal.Along));
                WaterSample far = WaterSystem.Sample(fall.PointAt(Mathf.Min(fall.Length - 0.5f, shoal.Along + 8f)));
                Write($"sampled flow there {s.flow.magnitude:0.0} m/s, 8 m on {far.flow.magnitude:0.0} m/s");
                Vector3 at = fall.PointAt(shoal.Along) - Vector3.up * 0.4f;
                body.position = at;
                body.transform.position = at;
                body.linearVelocity = Vector3.zero;
                startAlong = shoal.Along;
                startHeight = at.y;
                wait = EditorApplication.timeSinceStartup + 4.0;
                step = 2;
                break;
            case 2:
                Write($"after 4 s: riding {shoal.Riding}, shoal moved {shoal.Along - startAlong:0.0} m, player rose {body.position.y - startHeight:0.0} m, last knocked out at {ReverseWaterfall.LastShove:0.0} (now {Time.time:0.0})");
                Shot(shoal, fall);
                Done();
                break;
        }
    }

    private static void Shot(FishShoal shoal, ReverseWaterfall fall)
    {
        var go = new GameObject("Fish test camera");
        var cam = go.AddComponent<Camera>();
        Vector3 t = fall.TangentAt(shoal.Along);
        Vector3 side = Vector3.Cross(t, Vector3.up).normalized;
        go.transform.position = shoal.Centre + side * 3.2f + Vector3.up * 0.6f;
        go.transform.LookAt(shoal.Centre);
        cam.nearClipPlane = 0.05f;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        RenderTexture.active = null;
        Directory.CreateDirectory("ArtCaptures/FishShoal");
        File.WriteAllBytes("ArtCaptures/FishShoal/shoal.png", tex.EncodeToPNG());
        Object.DestroyImmediate(go);
    }

    private static void Done()
    {
        Write("done");
        step = 99;
        EditorApplication.ExitPlaymode();
        EditorApplication.delayCall += () => EditorApplication.Exit(0);
    }
}
