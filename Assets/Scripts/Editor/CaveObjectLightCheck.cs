using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Short batch check of CaveObjectLight: pictures of a test sphere, box and the bone mother's skull with the light off and on,
/// and the frame time of each. Unity.exe -batchmode -projectPath P -executeMethod CaveObjectLightCheck.Batch -objectLightTest
/// </summary>
[InitializeOnLoad]
public static class CaveObjectLightCheck
{
    private const string LogPath = "Logs/CaveObjectLight.txt", Shots = "ArtCaptures/CaveObjectLight";
    private static int step;
    private static float wait;
    private static Vector3 hub, skullSpot;
    private static bool InBatch => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-objectLightTest") >= 0;

    static CaveObjectLightCheck()
    {
        if (!InBatch) return;
        EditorApplication.update += Tick;
        EditorApplication.update += () => { if (EditorApplication.timeSinceStartup > 900.0) EditorApplication.Exit(3); };
    }

    public static void Batch()
    {
        File.Delete(LogPath);
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        EditorApplication.EnterPlaymode();
    }

    private static void Write(string s) { Directory.CreateDirectory("Logs"); File.AppendAllText(LogPath, s + "\n"); }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || Time.time < wait) return;
        var controller = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        Camera cam = Camera.main;
        var kiln = Object.FindFirstObjectByType<BoneKiln>();
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        if (controller == null || cam == null) return;
        var body = controller.GetComponent<Rigidbody>();
        switch (step)
        {
            case 0:
                if (DarkTunnels.Instance == null || world == null || !world.LayoutReady || Time.time < 25f) return;
                hub = DarkTunnels.Instance.HallWorld + Vector3.up;
                Write($"hub {hub}, skull {(kiln != null && kiln.Skull != null ? kiln.Skull.position.ToString() : "none")}, material {(kiln != null && kiln.Skull != null ? kiln.Skull.GetComponent<Renderer>().sharedMaterial.shader.name : "-")}");
                Stand(controller, body, hub, hub + Vector3.back * 4f);
                Prop(PrimitiveType.Sphere, hub + new Vector3(-0.8f, 0.4f, -2.6f), new Color(0.7f, 0.2f, 0.15f));
                Prop(PrimitiveType.Cube, hub + new Vector3(0.8f, 0.4f, -2.8f), new Color(0.03f, 0.03f, 0.03f));
                wait = Time.time + 4f; step = 1; break;
            case 1:
                Write($"darkness {DarkTunnels.Darkness:0.00}");
                Pair(cam, "objects");
                if (kiln == null || kiln.Skull == null) { Done(); return; }
                Vector3 s = kiln.Skull.GetComponent<Renderer>().bounds.center;
                skullSpot = s + Vector3.right * 7f + Vector3.down * 1f;
                body.isKinematic = true;
                Stand(controller, body, skullSpot, s);
                wait = Time.time + 4f; step = 2; break;
            case 2:
                Write($"at the skull: darkness {DarkTunnels.Darkness:0.00}, {Vector3.Distance(cam.transform.position, kiln.Skull.GetComponent<Renderer>().bounds.center):0.0} m away");
                Pair(cam, "skull");
                Done(); break;
        }
    }

    private static void Prop(PrimitiveType t, Vector3 at, Color c)
    {
        var go = GameObject.CreatePrimitive(t);
        go.transform.position = at;
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        go.GetComponent<Renderer>().sharedMaterial = m;
    }

    private static void Stand(SmoothFirstPersonController c, Rigidbody body, Vector3 at, Vector3 look)
    {
        body.position = at; body.transform.position = at;
        if (!body.isKinematic) body.linearVelocity = Vector3.zero;
        Vector3 d = look - (at + Vector3.up * 0.6f);
        c.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg);
    }

    private static void Pair(Camera cam, string name)
    {
        CaveObjectLight.On = false; float a = Shot(cam, name + "_off");
        CaveObjectLight.On = true; float b = Shot(cam, name + "_on");
        Write($"{name}: {a:0.0} ms off, {b:0.0} ms on (render and read back, average of 20)");
    }

    private static float Shot(Camera cam, string name)
    {
        var rt = new RenderTexture(1280, 720, 24);
        var old = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render(); cam.Render();
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        var w = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 20; i++)
        {
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        }
        float ms = (float)w.Elapsed.TotalMilliseconds / 20f;
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = old;
        Directory.CreateDirectory(Shots);
        File.WriteAllBytes(Shots + "/" + name + ".png", tex.EncodeToPNG());
        return ms;
    }

    private static void Done() { Write("done"); step = 99; EditorApplication.ExitPlaymode(); EditorApplication.delayCall += () => EditorApplication.Exit(0); }
}
