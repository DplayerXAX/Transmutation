using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Batch bench: what each shader (and the instanced flora) costs to draw in Scene_World. No menu.
/// Unity.exe -batchmode -projectPath P -executeMethod ShaderCostBench.Batch -shaderBench
/// Plays Scene_World on the High preset, then at a few views (spawn, flower meadow, crack rim facing the water,
/// inside the High Lake) renders the player camera at 1920x1080 with everything, then with all renderers of one
/// shader hidden (the shaders with the most visible renderers or triangles), the lilies / meadow off, and at half
/// render scale (how pixel-bound the view is). Median time per render, CPU + GPU (waits for the GPU each time).
/// Report: Logs/ShaderCostBench.txt.
/// </summary>
[InitializeOnLoad]
public static class ShaderCostBench
{
    private const string Key = "ShaderCostBench", ReportPath = "Logs/ShaderCostBench.txt";
    private static readonly StringBuilder log = new StringBuilder();
    private static double started = -1, waitUntil;
    private static int step, view;

    private struct View { public string name; public Vector3 at, look; }
    private static readonly List<View> views = new List<View>();

    static ShaderCostBench()
    {
        EditorApplication.update += Tick;
        if (InBatch) EditorApplication.update += () => { if (EditorApplication.timeSinceStartup > 1500.0) EditorApplication.Exit(3); };
    }

    private static bool InBatch => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-shaderBench") >= 0;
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
                Vector3 spawn = body.position;
                views.Clear();
                views.Add(new View { name = "spawn", at = spawn, look = spawn + cam.transform.forward * 20f });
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
                Write($"Shader cost bench {System.DateTime.Now:yyyy-MM-dd HH:mm}, Scene_World, High preset, batch mode, 1920x1080 player camera, best of {Rounds} rounds, each the median of {Samples} renders");
                Write("ms = one camera render, CPU + GPU. 'cost' = all minus this (what that group costs). vis = renderers in view, tris = their triangles.");
                Write("");
                GraphicsQuality.Set(GraphicsQuality.Level.High, false);
                step = 1;
                break;
            }
            case 1:
            {
                if (view >= views.Count) { Finish("done"); return; }
                Place(body, controller, views[view].at, views[view].look);
                waitUntil = EditorApplication.timeSinceStartup + 4.0;
                step = 2;
                break;
            }
            case 2:
            {
                Place(body, controller, views[view].at, views[view].look);
                MeasureView(views[view], cam);
                view++;
                step = 1;
                break;
            }
        }
    }

    private const int Rounds = 4, Samples = 9;

    private sealed class Group
    {
        public string name;
        public List<Renderer> renderers = new List<Renderer>();
        public List<Behaviour> behaviours = new List<Behaviour>();
        public float renderScale = -1f;
        public bool noSsao;
        public Shader swapTo;   // A/B: draw the group with this shader instead of hiding it
        public SsaoSetup ssao;
        public System.Action<bool> toggle;
        public int visible;
        public long tris;
    }

    private static void MeasureView(View v, Camera cam)
    {
        Write($"View: {v.name} at {v.at} looking at {v.look}");
        GravityWell.ViewPoint = cam.transform.position;
        foreach (GravityWell w in GravityWell.All) w.UpdateLobes(Time.time);
        GravityWell.UploadAll();

        // Visible renderers grouped by shader (a renderer with several shaders counts in each).
        Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
        var byShader = new Dictionary<string, Group>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || r.forceRenderingOff) continue;
            if ((cam.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
            if (!GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
            long tris = 0;
            if (r is MeshRenderer && r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null) tris = TriCount(mf.sharedMesh);
            else if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null) tris = TriCount(smr.sharedMesh);
            foreach (string s in r.sharedMaterials.Where(m => m != null && m.shader != null).Select(m => m.shader.name).Distinct())
            {
                if (!byShader.TryGetValue(s, out Group g)) byShader[s] = g = new Group { name = "shader " + s };
                g.renderers.Add(r); g.visible++; g.tris += tris;
            }
        }
        var groups = new List<Group> { new Group { name = "everything (baseline)" } };
        Group Named(string label, System.Func<string, bool> match)
        {
            var g = new Group { name = label };
            foreach (Group s in byShader.Values)
                if (match(s.name.Substring(7))) { g.renderers.AddRange(s.renderers); g.visible += s.visible; g.tris += s.tris; }
            g.renderers = g.renderers.Distinct().ToList();
            return g;
        }
        groups.Add(Named("GravityWater blobs (hidden)", n => n == "Capstone/World/GravityWater"));
        groups.Add(new Group { name = "water blobs at FULL size (WaterHalfRes off)", toggle = on => WaterHalfRes.On = !on });
        groups.Add(new Group { name = "SSAO off", noSsao = true });
        groups.Add(new Group { name = "half render scale (pixel-bound share)", renderScale = 0.5f });
        groups.Add(new Group { name = "everything again (drift check)" });

        var rt = new RenderTexture(1920, 1080, 24);
        var px = new Texture2D(1, 1, TextureFormat.RGB24, false);
        RenderTexture keep = cam.targetTexture;
        var best = new double[groups.Count];
        for (int i = 0; i < groups.Count; i++) best[i] = double.MaxValue;
        float scale = GraphicsQuality.High.renderScale;
        for (int round = -1; round < Rounds; round++)
            for (int i = 0; i < groups.Count; i++)
            {
                Group g = groups[i];
                if (g.swapTo != null) Swap(g, true); else Hide(g, true);
                if (g.renderScale > 0f) SetScale(g.renderScale);
                if (g.noSsao) SetSsao(false);
                if (g.ssao != null) SsaoVariant(g.ssao);
                g.toggle?.Invoke(true);
                cam.targetTexture = rt;
                double ms = Median(cam, rt, px, round < 0 ? 2 : Samples);
                cam.targetTexture = keep;
                if (g.swapTo != null) Swap(g, false); else Hide(g, false);
                if (g.renderScale > 0f) SetScale(scale);
                if (g.noSsao) SetSsao(true);
                if (g.ssao != null) SsaoVariant(null);
                g.toggle?.Invoke(false);
                if (round >= 0) best[i] = System.Math.Min(best[i], ms);
            }
        for (int i = 0; i < groups.Count; i++)
        {
            Group g = groups[i];
            string counts = g.renderers.Count > 0 ? $"   vis {g.visible,5}  tris {g.tris / 1000.0,8:0.0}k" : "";
            Write($"  {Trim(g.name, 70),-70} {best[i],7:0.00} ms   cost {best[0] - best[i],6:0.00} ms{counts}");
        }
        Shot(cam, v.name, "water_half");
        WaterHalfRes.On = false;
        Shot(cam, v.name, "water_full");
        WaterHalfRes.On = true;
        Write($"  water blobs drawn {GravityWell.DrawnCount}, cheap {GravityWell.CheapCount}");
        Write("");
        cam.targetTexture = keep;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(px);
    }

    private static string Trim(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "~";

    private static long TriCount(Mesh m)
    {
        long t = 0;
        for (int i = 0; i < m.subMeshCount; i++) t += m.GetIndexCount(i) / 3;
        return t;
    }

    private static void Hide(Group g, bool hide)
    {
        foreach (Renderer r in g.renderers) if (r != null) r.forceRenderingOff = hide;
        foreach (Behaviour b in g.behaviours) if (b != null) b.enabled = !hide;
    }

    private static readonly Dictionary<Material, Shader> swapped = new Dictionary<Material, Shader>();
    private static void Swap(Group g, bool on)
    {
        foreach (Renderer r in g.renderers)
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null) continue;
                if (on && m.shader.name == "Capstone/World/GravityWater" && !swapped.ContainsKey(m)) { swapped[m] = m.shader; int q = m.renderQueue; m.shader = g.swapTo; m.renderQueue = q; }
                if (!on && swapped.TryGetValue(m, out Shader back)) { int q = m.renderQueue; m.shader = back; m.renderQueue = q; swapped.Remove(m); }
            }
    }

    private sealed class SsaoSetup { public bool downsample, depthOnly; public int blur; }
    private static readonly Dictionary<object, object[]> ssaoBefore = new Dictionary<object, object[]>();

    // Changes the PC renderer's SSAO settings in memory (null = back to what they were).
    private static void SsaoVariant(SsaoSetup v)
    {
        var asset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        if (asset == null) return;
        const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        foreach (UnityEngine.Rendering.Universal.ScriptableRendererData data in asset.rendererDataList)
        {
            if (data == null) continue;
            foreach (UnityEngine.Rendering.Universal.ScriptableRendererFeature f in data.rendererFeatures)
            {
                if (f == null || f.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                object st = f.GetType().GetField("m_Settings", F).GetValue(f);
                System.Type t = st.GetType();
                var fDown = t.GetField("Downsample", F); var fSrc = t.GetField("Source", F); var fBlur = t.GetField("BlurQuality", F);
                if (!ssaoBefore.ContainsKey(f)) ssaoBefore[f] = new[] { fDown.GetValue(st), fSrc.GetValue(st), fBlur.GetValue(st) };
                object[] b = ssaoBefore[f];
                fDown.SetValue(st, v == null ? b[0] : v.downsample);
                fSrc.SetValue(st, v == null ? b[1] : System.Enum.ToObject(fSrc.FieldType, v.depthOnly ? 0 : 1));
                fBlur.SetValue(st, v == null ? b[2] : System.Enum.ToObject(fBlur.FieldType, v.blur));
                f.Create();
            }
        }
    }

    private static void Shot(Camera cam, string viewName, string label)
    {
        Directory.CreateDirectory("ArtCaptures/ShaderBench");
        const int W = 1600, H = 900;
        var rt = new RenderTexture(W, H, 24);
        RenderTexture keep = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render(); cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        RenderTexture.active = null;
        cam.targetTexture = keep;
        File.WriteAllBytes($"ArtCaptures/ShaderBench/{viewName.Replace(' ', '_')}_{label}.png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }

    private static void SetSsao(bool on)
    {
        var p = GraphicsQuality.High;
        p.ssao = on;
        GraphicsQuality.Instance.Apply(p);
    }

    private static void SetScale(float s)
    {
        var p = GraphicsQuality.High;
        p.renderScale = s;
        GraphicsQuality.Instance.Apply(p);
    }

    private static double Median(Camera cam, RenderTexture rt, Texture2D px, int samples)
    {
        RenderTexture.active = rt;
        for (int i = 0; i < 2; i++) { cam.Render(); px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); px.Apply(); }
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
        EditorSettings.asyncShaderCompilation = true;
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
