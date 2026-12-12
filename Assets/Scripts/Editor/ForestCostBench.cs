using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Batch bench: what the oyster forest costs in Scene_World. No menu.
/// Unity.exe -batchmode -projectPath P -executeMethod ForestCostBench.Batch -forestBench
/// Plays Scene_World on the preset the game starts with, then at a few views (the tutorial's forest exit, inside the
/// trees added 2026-12-09, above the forest, the flower field as a control) it
///   - renders the player camera at 1920x1080 with everything, with the trees added 2026-12-09 hidden, with all vines
///     hidden, with every oyster tree and vine hidden, and at half render scale; median time per render (CPU + GPU),
///   - counts the renderers and triangles in view for each of those groups,
///   - times the game loop with the added trees switched on and off.
/// Report: Logs/ForestCostBench.txt.
/// </summary>
[InitializeOnLoad]
public static class ForestCostBench
{
    private const string Key = "ForestCostBench", ReportPath = "Logs/ForestCostBench.txt";
    private static readonly string[] AddedRoots = { "Oyster low groves - infill", "Oyster marked density - seven yellow regions" };
    private static readonly StringBuilder log = new StringBuilder();
    private static readonly List<Transform> added = new List<Transform>();
    private static readonly Dictionary<Mesh, string> meshPaths = new Dictionary<Mesh, string>();
    private static double started = -1, settled = -1, waitUntil;
    private static int step, view, frames;
    private static double frameSum, loopWith, playFrom = -1, fixedFrom;
    private static readonly List<(string name, ProfilerRecorder recorder)> recorders = new List<(string, ProfilerRecorder)>();
    private static double[] recorded;

    private struct View { public string name; public Vector3 at, look; }
    private static readonly List<View> views = new List<View>();

    static ForestCostBench() { EditorApplication.update += Tick; }

    private static bool InBatch => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-forestBench") >= 0;
    // -forestQuick: only the game loop and where its time goes, at the first and the last view (no render timing).
    private static bool Quick => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-forestQuick") >= 0;
    // -forestOutline: also time and compare the picture with the oyster trees' outline pass switched off (it has width 0).
    private static bool Outline => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-forestOutline") >= 0;
    // -forestFreeze: also time the game loop with every creature's rigidbody beyond 60 m made kinematic (an upper bound for freezing far bodies).
    private static bool Freeze => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-forestFreeze") >= 0;
    private static readonly List<Rigidbody> frozen = new List<Rigidbody>();
    private static bool Running { get => SessionState.GetBool(Key, false); set => SessionState.SetBool(Key, value); }

    public static void Batch()
    {
        EditorSettings.asyncShaderCompilation = false;
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        Running = true;
        SessionState.SetFloat(Key + ".from", (float)EditorApplication.timeSinceStartup);
        step = -3; view = 0; started = -1; settled = -1; playFrom = -1;
        log.Clear();
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (!Running) return;
        if (InBatch && EditorApplication.timeSinceStartup - SessionState.GetFloat(Key + ".from", 0f) > 1500.0) { Write("gave up after 1500 s"); EditorApplication.Exit(3); }
        if (!EditorApplication.isPlaying) return;
        try
        {
            if (started < 0) started = EditorApplication.timeSinceStartup;
            var world = Object.FindFirstObjectByType<ProceduralWorld>();
            if (world == null || !world.GenerationComplete || GraphicsQuality.Instance == null)
            {
                if (EditorApplication.timeSinceStartup - started > 400) Finish("world never finished loading");
                return;
            }
            if (settled < 0) settled = EditorApplication.timeSinceStartup + 8.0;
            if (EditorApplication.timeSinceStartup < settled) return;
            Step(world);
        }
        catch (System.Exception e) { Write("error: " + e); Finish("error"); }
    }

    private static void Step(ProceduralWorld world)
    {
        var controller = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        Rigidbody body = controller.GetComponent<Rigidbody>();
        Camera cam = controller.PlayerCamera != null ? controller.PlayerCamera : Camera.main;
        int mask = 1 << world.TerrainLayer;
        if (playFrom < 0) playFrom = started;
        if (step > 0 && view < views.Count) Place(body, controller, views[view].at, views[view].look);
        if (EditorApplication.timeSinceStartup < waitUntil) return;
        switch (step)
        {
            case -3:
            {
                Write($"Forest cost bench {System.DateTime.Now:yyyy-MM-dd HH:mm}, Scene_World, batch mode, preset {GraphicsQuality.Current}; fixed step {Time.fixedDeltaTime * 1000f:0} ms, at most {Time.maximumDeltaTime * 1000f:0} ms of game time per frame");
                Write($"world map ready {EditorApplication.timeSinceStartup - playFrom:0} s after Play; World Scale Decor built: {WorldScaleDecor.Built} (progress {WorldScaleDecor.BuildProgress:0.00}); veil showing: {LoadingVeil.Showing}");
                frames = -15; frameSum = 0;
                step = -2;
                break;
            }
            case -2:
            {
                if (!Loop()) return;
                Write($"game loop while the world decor is still building (120 frames, player where the game starts): {frameSum / frames * 1000.0:0.0} ms; decor built: {WorldScaleDecor.Built} (progress {WorldScaleDecor.BuildProgress:0.00}); veil showing: {LoadingVeil.Showing}");
                step = -1;
                break;
            }
            case -1:
            {
                if (!WorldScaleDecor.Built && EditorApplication.timeSinceStartup - playFrom < 500) return;
                Write($"World Scale Decor built: {WorldScaleDecor.Built}, {EditorApplication.timeSinceStartup - playFrom:0} s after Play");
                waitUntil = EditorApplication.timeSinceStartup + 10.0;
                frames = -15; frameSum = 0;
                step = -4;
                break;
            }
            case -4:
            {
                if (!Loop()) return;
                Write($"game loop once the decor is built (120 frames, player where the game starts): {frameSum / frames * 1000.0:0.0} ms");
                Write("");
                step = 0;
                break;
            }
            case 0:
            {
                added.Clear();
                foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
                    if (t.gameObject.scene.IsValid() && System.Array.IndexOf(AddedRoots, t.name) >= 0) added.Add(t);
                Vector3 dense = Vector3.zero; int n = 0;
                foreach (Transform root in added)
                    foreach (Transform child in root) { dense += child.position; n++; }
                Vector3 exit = Ground(new Vector3(-134f, 0f, -97f), mask) + Vector3.up * 1.7f;
                dense = n > 0 ? dense / n : exit + new Vector3(40f, 0f, 0f);
                Vector3 inside = Ground(dense, mask) + Vector3.up * 1.7f;
                views.Clear();
                views.Add(new View { name = "forest exit, looking at the added trees", at = exit, look = new Vector3(dense.x, exit.y + 3f, dense.z) });
                views.Add(new View { name = "inside the added trees", at = inside, look = inside + (inside - exit).normalized * 20f + Vector3.up * 2f });
                views.Add(new View { name = "40 m above the forest exit, looking over the forest", at = exit + Vector3.up * 40f, look = new Vector3(dense.x, exit.y, dense.z) });
                if (Quick) views.RemoveRange(Outline ? 2 : 1, views.Count - (Outline ? 2 : 1));
                Vector3 field = Ground(new Vector3(-55f, 0f, 45f), mask) + Vector3.up * 1.7f;
                views.Add(new View { name = "flower field, looking at the tower (control)", at = field, look = new Vector3(0f, field.y + 20f, 250f) });

                var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                Write($"render scale {(urp != null ? urp.renderScale : 1f):0.00}, 1920x1080 player camera");
                Write($"{SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsMemorySize} MB video memory; {SystemInfo.processorType}, {SystemInfo.systemMemorySize} MB");
                Write("ms = one camera render, CPU + GPU, best of 3 rounds, each the median of 7. 'cost' = everything minus this.");
                Write($"added tree roots found: {added.Count} of {AddedRoots.Length} ({n} trees); their middle is {dense}");
                Totals();
                Bodies();
                Write("");
                step = 1;
                break;
            }
            case 1:
            {
                if (view >= views.Count) { Finish("done"); return; }
                waitUntil = EditorApplication.timeSinceStartup + 6.0;
                step = 2;
                break;
            }
            case 2:
            {
                if (Quick) Write($"View: {views[view].name}, at {views[view].at}"); else MeasureView(views[view], cam);
                if (Outline) OutlineTest(view, cam);
                frames = -15; frameSum = 0;
                step = 3;
                break;
            }
            case 3:
            {
                if (!Loop()) return;
                loopWith = frameSum / frames * 1000.0;
                foreach (Transform root in added) root.gameObject.SetActive(false);
                frames = -30; frameSum = 0;
                step = 4;
                break;
            }
            case 4:
            {
                if (!Loop()) return;
                double without = frameSum / frames * 1000.0;
                foreach (Transform root in added) root.gameObject.SetActive(true);
                Write($"  game loop (120 frames): {loopWith:0.0} ms with the added trees, {without:0.0} ms with them switched off");
                if (Freeze)
                {
                    frozen.Clear();
                    Vector3 from = cam.transform.position;
                    foreach (Rigidbody far in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
                        if (!far.isKinematic && (far.position - from).sqrMagnitude > 60f * 60f && far.GetComponentInParent<Creature>() != null)
                        { far.isKinematic = true; frozen.Add(far); }
                    frames = -30; frameSum = 0;
                    step = 6;
                    break;
                }
                waitUntil = EditorApplication.timeSinceStartup + 2.0;
                if (view == 0 || view == views.Count - 1) { UnityEngine.Profiling.Profiler.enabled = true; frames = -40; step = 5; }
                else { Write(""); view++; step = 1; }
                break;
            }
            case 6:
            {
                if (!Loop()) return;
                Write($"  game loop with {frozen.Count} creature rigidbodies beyond 60 m made kinematic: {frameSum / frames * 1000.0:0.0} ms");
                foreach (Rigidbody far in frozen) if (far != null) far.isKinematic = false;
                frozen.Clear();
                waitUntil = EditorApplication.timeSinceStartup + 2.0;
                if (view == 0 || view == views.Count - 1) { UnityEngine.Profiling.Profiler.enabled = true; frames = -40; step = 5; }
                else { Write(""); view++; step = 1; }
                break;
            }
            case 5:
            {
                // Where the game loop's time goes: every timed marker of the player loop and of the scripts, 120 frames.
                frames++;
                if (frames < 0) return;
                if (frames == 0) { StartRecorders(); fixedFrom = Time.fixedTime; frameSum = 0; return; }
                frameSum += Time.unscaledDeltaTime;
                for (int i = 0; i < recorders.Count; i++) recorded[i] += recorders[i].recorder.LastValue;
                if (frames < 120) return;
                Write($"  where the time goes (120 frames with the profiler on, {frameSum / frames * 1000.0:0.0} ms a frame, {(Time.fixedTime - fixedFrom) / Time.fixedDeltaTime / frames:0.0} fixed steps a frame, {recorders.Count} markers):");
                var order = Enumerable.Range(0, recorders.Count).OrderByDescending(i => recorded[i]).Take(45);
                foreach (int i in order) if (recorded[i] / frames / 1e6 >= 0.3) Write($"    {recorded[i] / frames / 1e6,7:0.00} ms  {recorders[i].name}");
                foreach (var r in recorders) r.recorder.Dispose();
                recorders.Clear();
                UnityEngine.Profiling.Profiler.enabled = false;
                Write("");
                view++;
                step = 1;
                break;
            }
        }
    }

    private static void StartRecorders()
    {
        var handles = new List<ProfilerRecorderHandle>();
        ProfilerRecorderHandle.GetAvailable(handles);
        string[] phases = { "Initialization.", "EarlyUpdate.", "FixedUpdate.", "PreUpdate.", "Update.", "PreLateUpdate.", "PostLateUpdate." };
        string[] named = { "PlayerLoop", "EditorLoop", "Physics.Simulate", "Physics.Processing", "Physics.SyncColliderTransform", "GC.Collect", "Inl_UniversalRenderTotal", "UpdateScene", "CullScriptable", "RenderLoop.ScheduleDraw", "Animators.Update", "Camera.Render", "BirdFlock.Simulation" };
        foreach (ProfilerRecorderHandle h in handles)
        {
            ProfilerRecorderDescription d = ProfilerRecorderHandle.GetDescription(h);
            if (d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue;
            string n = d.Name;
            if (!(n.EndsWith("[Invoke]") || n.Contains("[Coroutine") || n.StartsWith("Creature tick:") || n.StartsWith("BirdFlock.") || System.Array.IndexOf(named, n) >= 0 || phases.Any(p => n.StartsWith(p)))) continue;
            if (recorders.Count >= 1500) break;
            var r = new ProfilerRecorder(h, 1, ProfilerRecorderOptions.Default);
            r.Start();
            recorders.Add((n, r));
        }
        recorded = new double[recorders.Count];
    }

    private static bool Loop()
    {
        frames++;
        if (frames > 0) frameSum += Time.unscaledDeltaTime;
        return frames >= 120;
    }

    private sealed class Group
    {
        public string name;
        public List<Renderer> renderers = new List<Renderer>();
        public float renderScale = -1f;
        public int visible;
        public long tris;
    }

    private enum Kind { Other, Tree, Vine }

    private static Kind KindOf(Renderer r, out long tris)
    {
        tris = 0;
        Mesh mesh = null;
        if (r is MeshRenderer && r.TryGetComponent(out MeshFilter mf)) mesh = mf.sharedMesh;
        else if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
        string path = "";
        if (mesh != null)
        {
            for (int i = 0; i < mesh.subMeshCount; i++) tris += mesh.GetIndexCount(i) / 3;
            if (!meshPaths.TryGetValue(mesh, out path)) meshPaths[mesh] = path = AssetDatabase.GetAssetPath(mesh) ?? "";
        }
        if (path.Contains("/OysterForestVines/") || r.GetComponentInParent<OysterVineGrowth>(true) != null && path.Length == 0) return Kind.Vine;
        if (path.Contains("/WorldForestAlignedOysters/") || r.GetComponentInParent<OysterVineGrowth>(true) != null) return Kind.Tree;
        return Kind.Other;
    }

    private static bool IsAdded(Transform t)
    {
        foreach (Transform root in added) if (t.IsChildOf(root)) return true;
        return false;
    }

    // Every active renderer in the scene, by kind: how many, their triangles, and the memory of their meshes.
    private static void Totals()
    {
        var count = new int[4]; var tris = new long[4];
        var meshes = new HashSet<Mesh>[] { new HashSet<Mesh>(), new HashSet<Mesh>(), new HashSet<Mesh>(), new HashSet<Mesh>() };
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Kind k = KindOf(r, out long t);
            int slot = k == Kind.Other ? 0 : IsAdded(r.transform) ? 3 : k == Kind.Tree ? 1 : 2;
            count[slot]++; tris[slot] += t;
            if (r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null) meshes[slot].Add(mf.sharedMesh);
        }
        string[] names = { "everything else", "oyster trees (before 12-09)", "vines (before 12-09)", "trees and vines added 12-09" };
        Write("Whole scene, active or asleep:");
        for (int i = 0; i < 4; i++)
        {
            long bytes = 0;
            foreach (Mesh m in meshes[i]) bytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(m);
            Write($"  {names[i],-30} {count[i],6} renderers  {tris[i] / 1000.0,9:0.0}k triangles  {meshes[i].Count,5} meshes  {bytes / 1048576.0,7:0.0} MB");
        }
        int vines = 0, bridges = 0;
        foreach (OysterVineGrowth v in Object.FindObjectsByType<OysterVineGrowth>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { vines++; if (v.bakedBridge != null) bridges++; }
        Write($"  vine growers {vines} ({bridges} with a bridge); colliders {Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Length} active; rigidbodies {Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Length} active");
        Write($"  memory: {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB allocated, {UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576} MB for graphics");
    }

    private static void MeasureView(View v, Camera cam)
    {
        Write($"View: {v.name}, at {v.at} looking at {v.look}");
        Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
        var all = new Group { name = "everything" };
        var addedTrees = new Group { name = "trees and vines added 12-09 hidden" };
        var vineGroup = new Group { name = "all vines hidden" };
        var forest = new Group { name = "every oyster tree and vine hidden" };
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r.forceRenderingOff) continue;
            if ((cam.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
            if (!GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
            Kind k = KindOf(r, out long tris);
            bool isAdded = IsAdded(r.transform);
            all.visible++; all.tris += tris;
            if (isAdded) Add(addedTrees, r, tris);
            if (k == Kind.Vine) Add(vineGroup, r, tris);
            if (k != Kind.Other || isAdded) Add(forest, r, tris);
        }
        var groups = new List<Group> { all, addedTrees, vineGroup, forest,
            new Group { name = "half render scale (pixel-bound share)", renderScale = 0.5f }, new Group { name = "everything again (drift check)" } };

        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        float scale = urp != null ? urp.renderScale : 1f;
        var rt = new RenderTexture(1920, 1080, 24);
        var px = new Texture2D(1, 1, TextureFormat.RGB24, false);
        RenderTexture keep = cam.targetTexture;
        var best = new double[groups.Count];
        for (int i = 0; i < groups.Count; i++) best[i] = double.MaxValue;
        for (int round = -1; round < 3; round++)
            for (int i = 0; i < groups.Count; i++)
            {
                Group g = groups[i];
                foreach (Renderer r in g.renderers) r.forceRenderingOff = true;
                if (g.renderScale > 0f && urp != null) urp.renderScale = scale * g.renderScale;
                cam.targetTexture = rt;
                double ms = Median(cam, rt, px, round < 0 ? 2 : 7);
                cam.targetTexture = keep;
                foreach (Renderer r in g.renderers) r.forceRenderingOff = false;
                if (g.renderScale > 0f && urp != null) urp.renderScale = scale;
                if (round >= 0) best[i] = System.Math.Min(best[i], ms);
            }
        for (int i = 0; i < groups.Count; i++)
        {
            Group g = groups[i];
            string counts = i == 0 || g.renderers.Count > 0 ? $"   in view {g.visible,5} renderers  {g.tris / 1000.0,8:0.0}k triangles" : "";
            Write($"  {g.name,-40} {best[i],7:0.00} ms   cost {best[0] - best[i],6:0.00} ms{counts}");
        }
        cam.targetTexture = keep;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(px);
    }

    /// <summary>The oyster trees' outline material has width 0: time the view with its pass on and off and compare the two pictures.</summary>
    private static void OutlineTest(int index, Camera cam)
    {
        const string ShaderName = "Capstone/World/Oyster Solid Glow Outline", Pass = "UniversalForward";
        Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
        var materials = new HashSet<Material>();
        int inView = 0;
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r.forceRenderingOff) continue;
            bool has = false;
            foreach (Material m in r.sharedMaterials)
                if (m != null && m.shader != null && m.shader.name == ShaderName) { materials.Add(m); has = true; }
            if (has && GeometryUtility.TestPlanesAABB(planes, r.bounds)) inView++;
        }
        string names = string.Join(", ", materials.Select(m => $"{m.name} (width {m.GetFloat("_Width"):0.##}, glow {m.GetFloat("_Glow"):0.##})"));
        Write($"  outline pass: {inView} renderers in view carry it (every LOD counted); materials: {names}");
        if (materials.Count == 0) return;

        var rt = new RenderTexture(1920, 1080, 24);
        var px = new Texture2D(1, 1, TextureFormat.RGB24, false);
        RenderTexture keep = cam.targetTexture;
        cam.targetTexture = rt;
        double on = double.MaxValue, off = double.MaxValue;
        for (int round = -1; round < 3; round++)
        {
            foreach (Material m in materials) m.SetShaderPassEnabled(Pass, true);
            double a = Median(cam, rt, px, round < 0 ? 2 : 7);
            foreach (Material m in materials) m.SetShaderPassEnabled(Pass, false);
            double b = Median(cam, rt, px, round < 0 ? 2 : 7);
            if (round >= 0) { on = System.Math.Min(on, a); off = System.Math.Min(off, b); }
        }
        // Both pictures inside one editor tick: the game does not advance between them, so only the pass differs.
        var full = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        Color32[] Shot(bool enabled, string tag)
        {
            foreach (Material m in materials) m.SetShaderPassEnabled(Pass, enabled);
            RenderTexture.active = rt;
            cam.Render();
            full.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            full.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes($"Logs/OutlineTest_view{index}_{tag}.png", full.EncodeToPNG());
            return full.GetPixels32();
        }
        Color32[] with = Shot(true, "on"), again = Shot(true, "on_again"), without = Shot(false, "off");
        foreach (Material m in materials) m.SetShaderPassEnabled(Pass, true);
        (int count, int worst) Diff(Color32[] p, Color32[] q)
        {
            int count = 0, worst = 0;
            for (int i = 0; i < p.Length; i++)
            {
                int d = Mathf.Max(Mathf.Abs(p[i].r - q[i].r), Mathf.Max(Mathf.Abs(p[i].g - q[i].g), Mathf.Abs(p[i].b - q[i].b)));
                if (d > 2) count++;
                if (d > worst) worst = d;
            }
            return (count, worst);
        }
        (int count, int worst) noise = Diff(with, again), change = Diff(with, without);
        Write($"  outline pass on {on:0.00} ms, off {off:0.00} ms (saves {on - off:0.00} ms a render)");
        Write($"  picture, of {with.Length} pixels: on vs off {change.count} differ by more than 2/255 (largest {change.worst}); on vs on again {noise.count} (largest {noise.worst})");
        cam.targetTexture = keep;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(px);
        Object.DestroyImmediate(full);
    }

    /// <summary>What the active rigidbodies are: by creature kind, else by the script on them, else by scene root; awake ones cost physics time.</summary>
    private static void Bodies()
    {
        var groups = new Dictionary<string, int[]>();   // total, kinematic, awake and moved by physics, farther than 60 m and awake
        Camera eye = Camera.main;
        Vector3 from = eye != null ? eye.transform.position : Vector3.zero;
        int all = 0, kinematic = 0, awake = 0;
        foreach (Rigidbody body in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
        {
            Creature creature = body.GetComponentInParent<Creature>();
            string key;
            if (creature != null) key = "creature " + creature.GetType().Name;
            else
            {
                MonoBehaviour script = body.GetComponent<MonoBehaviour>();
                if (script == null) script = body.GetComponentInParent<MonoBehaviour>();
                key = script != null ? "script " + script.GetType().Name : "root " + body.transform.root.name;
            }
            if (!groups.TryGetValue(key, out int[] g)) groups[key] = g = new int[4];
            bool moving = !body.isKinematic && !body.IsSleeping();
            g[0]++; all++;
            if (body.isKinematic) { g[1]++; kinematic++; }
            if (moving) { g[2]++; awake++; if ((body.position - from).sqrMagnitude > 60f * 60f) g[3]++; }
        }
        Write($"  rigidbodies: {all} active, {kinematic} kinematic, {awake} awake and moved by physics. By kind (total / kinematic / awake / awake beyond 60 m):");
        foreach (KeyValuePair<string, int[]> g in groups.OrderByDescending(p => p.Value[2]).ThenByDescending(p => p.Value[0]).Take(22))
            Write($"    {g.Key,-44} {g.Value[0],5} {g.Value[1],5} {g.Value[2],5} {g.Value[3],5}");
        // Why are far bodies awake? Per kind: paused by distance, on a moving frame, speed, falling, resting on a collider.
        var why = new Dictionary<string, float[]>();   // count, dormant, on a frame, speed sum, slower than 0.05, |vy| > 1, nothing under it within 1.5 m, y sum
        foreach (Rigidbody body in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
        {
            if (body.isKinematic || body.IsSleeping() || (body.position - from).sqrMagnitude <= 60f * 60f) continue;
            Creature creature = body.GetComponentInParent<Creature>();
            if (creature == null) continue;
            string key = creature.GetType().Name;
            if (!why.TryGetValue(key, out float[] w)) why[key] = w = new float[8];
            float speed = body.linearVelocity.magnitude;
            w[0]++;
            if (CreatureSimulation.IsDistanceDormant(creature)) w[1]++;
            if (body.TryGetComponent<MovementFrameMember>(out MovementFrameMember member) && member.Frame != null) w[2]++;
            w[3] += speed;
            if (speed < 0.05f) w[4]++;
            if (Mathf.Abs(body.linearVelocity.y) > 1f) w[5]++;
            if (!Physics.Raycast(body.worldCenterOfMass, Vector3.down, 1.5f + body.worldCenterOfMass.y - body.position.y, ~0, QueryTriggerInteraction.Ignore)) w[6]++;
            w[7] += body.position.y;
        }
        Write("  awake beyond 60 m, by kind (count / paused by distance / on a moving frame / mean speed m/s / slower than 0.05 / falling faster than 1 / nothing under it / mean height):");
        foreach (KeyValuePair<string, float[]> w in why.OrderByDescending(p => p.Value[0]).Take(12))
            Write($"    {w.Key,-20} {w.Value[0],5:0} {w.Value[1],5:0} {w.Value[2],5:0} {w.Value[3] / w.Value[0],8:0.00} {w.Value[4],5:0} {w.Value[5],5:0} {w.Value[6],5:0} {w.Value[7] / w.Value[0],8:0.0}");
        Write("  the most kinematic ones:");
        foreach (KeyValuePair<string, int[]> g in groups.OrderByDescending(p => p.Value[1]).Take(8))
            Write($"    {g.Key,-44} {g.Value[0],5} {g.Value[1],5} {g.Value[2],5} {g.Value[3],5}");
    }

    private static void Add(Group g, Renderer r, long tris) { g.renderers.Add(r); g.visible++; g.tris += tris; }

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
        if (Outline)
        {
            Write("SRP Batcher, asked after rendering:");
            foreach (string name in new[] { "OysterStalk", "OysterForest", "OysterGlowOutline", "BasiltCrystal", "BasiltVine", "BlackFlowContours", "WorldDecor", "TerrainLinesLit", "LuminousLilacVine", "BasinBloom" })
                Write("  " + ShaderBatcherCheck.Describe("Assets/Shaders/World/" + name + ".shader"));
        }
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

/// <summary>
/// Which custom shaders the SRP Batcher takes, as Unity itself reports it (the line the shader's Inspector shows). No menu.
/// Unity.exe -batchmode -projectPath P -executeMethod ShaderBatcherCheck.Batch -quit    Report: Logs/ShaderBatcherCheck.txt.
/// Loads no scene, so it needs little memory.
/// </summary>
public static class ShaderBatcherCheck
{
    public static string Describe(string path)
    {
        const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        System.Reflection.MethodInfo code = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityCode", F);
        System.Reflection.MethodInfo reason = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityIssueReason", F);
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
        if (code == null || shader == null) return "?    " + path;
        try
        {
            int c = (int)code.Invoke(null, new object[] { shader, 0 });
            string why = c != 0 && reason != null ? (string)reason.Invoke(null, new object[] { shader, 0, c }) : "";
            return $"{(c == 0 ? "yes" : "NO "),-4} {path}  {(c == 0 ? "" : "code " + c + ": " + why)}";
        }
        catch (System.Exception e) { return $"?    {path}  {e.GetType().Name}: {(e.InnerException != null ? e.InnerException.Message : e.Message)}"; }
    }

    public static void Batch()
    {
        const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        System.Reflection.MethodInfo code = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityCode", F);
        System.Reflection.MethodInfo reason = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityIssueReason", F);
        var text = new StringBuilder($"SRP Batcher check {System.DateTime.Now:yyyy-MM-dd HH:mm} (code 0 = taken by the batcher)\n");
        if (code == null) text.AppendLine("ShaderUtil.GetSRPBatcherCompatibilityCode not found in this Unity version");
        else
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Shaders" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (shader == null) continue;
                string line;
                try
                {
                    int c = (int)code.Invoke(null, new object[] { shader, 0 });
                    string why = c != 0 && reason != null ? (string)reason.Invoke(null, new object[] { shader, 0, c }) : "";
                    line = $"{(c == 0 ? "yes" : "NO "),-4} {path}  {(c == 0 ? "" : "code " + c + ": " + why)}";
                }
                catch (System.Exception e) { line = $"?    {path}  {e.GetType().Name}: {(e.InnerException != null ? e.InnerException.Message : e.Message)}"; }
                text.AppendLine(line);
            }
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/ShaderBatcherCheck.txt", text.ToString());
    }
}
