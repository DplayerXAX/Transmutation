using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Batch before/after captures of the StylizedRim look (World/StylizedLook) near the water in Scene_World. No menu.
/// Batch: Unity.exe -batchmode -projectPath P -executeMethod StylizedRimPreview.Batch -stylizedPreview
/// Plays Scene_World, waits for terrain and water, renders a few views with the old decor materials (left) and the
/// stylised ones (right) to ArtCaptures/StylizedRim, log Logs/StylizedRimPreview.txt. Nothing is saved.
/// </summary>
[InitializeOnLoad]
public static class StylizedRimPreview
{
    private const string Folder = "ArtCaptures/StylizedRim";
    private const string DecorFolder = "Assets/Prefabs/WorldDecor/";
    private static bool running { get => SessionState.GetBool("StylizedRimPreview.run", false); set => SessionState.SetBool("StylizedRimPreview.run", value); }
    private static double stepTime;
    private static int step;
    private static readonly StringBuilder log = new StringBuilder();
    private static readonly List<(string name, Vector3 from, Vector3 at)> views = new List<(string, Vector3, Vector3)>();

    static StylizedRimPreview()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-stylizedPreview") < 0) return;
        EditorApplication.update += Tick;
        EditorApplication.update += () => { if (EditorApplication.timeSinceStartup > 1200.0) EditorApplication.Exit(3); };
    }

    public static void Batch()
    {
        EditorSettings.asyncShaderCompilation = false;
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        running = true;
        step = 0;
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (!running || !EditorApplication.isPlaying || EditorApplication.timeSinceStartup < stepTime) return;
        try { Step(); }
        catch (System.Exception e) { Write("error: " + e); Finish(); }
    }

    private static void Step()
    {
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        var water = WaterTerrain.Instance;
        var controller = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        if (world == null || !world.GenerationComplete || water == null || !water.Built || controller == null)
        {
            if (Time.realtimeSinceStartup > 600f) { Write("world or water never ready"); Finish(); }
            return;
        }
        int mask = 1 << world.TerrainLayer;
        if (step == 0 && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-stylizedDiag") >= 0)
        {
            // Stand under the island first so streaming wakes it, then wait.
            Rigidbody body = controller.GetComponent<Rigidbody>();
            body.isKinematic = true;
            Vector3 under = WorldMapTerrain.IslandOffset + new Vector3(-120f, -70f, -80f);
            body.position = under; body.transform.position = under;
            Wait(8);
            step = -1;
            return;
        }
        if (step == -1)
        {
            Diagnose(mask);
            Write("diag done");
            Finish();
            return;
        }
        if (step == 0)
        {
            Dump();
            PlanViews(water, mask);
            step = 1;
        }
        int index = (step - 1) / 2;
        if (index >= views.Count) { Write("done"); Finish(); return; }
        var view = views[index];
        if (step % 2 == 1)
        {
            // Move the player there so streaming wakes the decor, then wait.
            Rigidbody body = controller.GetComponent<Rigidbody>();
            body.isKinematic = true;
            // 30 m behind the view, so things that hang on the player stay out of the picture.
            Vector3 behind = view.from - (view.at - view.from).normalized * 30f;
            body.position = behind;
            body.transform.position = behind;
            Wait(4);
        }
        else Shot(controller.PlayerCamera != null ? controller.PlayerCamera : Camera.main, view);
        step++;
    }

    // Renderers under the sky island (by material and shader) and lilies / flowers floating above the ground.
    private static void Diagnose(int mask)
    {
        var sb = new StringBuilder();
        Vector3 c = WorldMapTerrain.IslandOffset;
        var byMat = new SortedDictionary<string, int>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Bounds b = r.bounds;
            if (new Vector2(b.center.x - c.x, b.center.z - c.z).magnitude > WorldMapTerrain.IslandRadius + 20f) continue;
            if (b.max.y < c.y - 70f || b.min.y > c.y + 5f) continue;
            Material m = r.sharedMaterial;
            string key = $"{(m != null ? m.name : "none")} [{(m != null && m.shader != null ? m.shader.name : "-")}] {(StylizedLook.Swapped is ICollection<Renderer> s && s.Contains(r) ? "SWAPPED" : "")} e.g. {r.transform.root.name} > {(r.transform.parent != null ? r.transform.parent.name : "-")} > {r.name}";
            string mk = $"{(m != null ? m.name : "none")} [{(m != null && m.shader != null ? m.shader.name : "-")}]";
            byMat[mk + " | " + key] = byMat.TryGetValue(mk + " | " + key, out int n) ? n + 1 : 1;
        }
        sb.AppendLine("== Renderers round the sky island underside (count, material [shader], example) ==");
        var seen = new HashSet<string>();
        foreach (var pair in byMat)
        {
            string mk = pair.Key.Substring(0, pair.Key.IndexOf(" | "));
            if (!seen.Add(mk)) continue;
            int total = 0; foreach (var q in byMat) if (q.Key.StartsWith(mk + " | ")) total += q.Value;
            sb.AppendLine($"{total,6}  {pair.Key.Substring(pair.Key.IndexOf(" | ") + 3)}");
        }

        sb.AppendLine("== Lilies more than 0.6 m above the ground (raycast down from +20 m) ==");
        foreach (LilyField field in Object.FindObjectsByType<LilyField>(FindObjectsSortMode.None))
        {
            var data = new SerializedObject(field).FindProperty("data").objectReferenceValue as TextAsset;
            if (data == null) continue;
            var pts = new float[data.bytes.Length / 4];
            System.Buffer.BlockCopy(data.bytes, 0, pts, 0, pts.Length * 4);
            int total = pts.Length / 6, floating = 0;
            var cells = new SortedDictionary<string, int>();
            for (int i = 0; i < total; i++)
            {
                var p = new Vector3(pts[i * 6], pts[i * 6 + 1], pts[i * 6 + 2]);
                if (!Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 60f, mask)) continue;
                float gap = p.y - hit.point.y;
                if (gap < 0.6f) continue;
                floating++;
                string cell = $"{Mathf.Floor(p.x / 10f) * 10f},{Mathf.Floor(p.z / 10f) * 10f}";
                cells[cell] = cells.TryGetValue(cell, out int n) ? n + 1 : 1;
            }
            sb.AppendLine($"{field.name}: {floating} of {total} lilies floating; cells (x,z of 10 m cell: count):");
            foreach (var pair in cells) sb.AppendLine($"  {pair.Key}: {pair.Value}");
        }
        sb.AppendLine("== Flower creatures more than 0.6 m above the ground ==");
        foreach (BubbleFlower f in Object.FindObjectsByType<BubbleFlower>(FindObjectsSortMode.None))
        {
            Vector3 p = f.transform.position;
            if (Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 60f, mask) && p.y - hit.point.y > 0.6f)
                sb.AppendLine($"  {f.name} at {p} gap {p.y - hit.point.y:0.0} parent {(f.transform.parent != null ? f.transform.parent.name : "-")}");
        }
        sb.AppendLine("== Bubble flowers standing on something that is not the terrain, or high over it ==");
        var worldT = Object.FindFirstObjectByType<ProceduralWorld>().transform;
        foreach (BubbleFlower f in Object.FindObjectsByType<BubbleFlower>(FindObjectsSortMode.None))
        {
            Vector3 p = f.transform.position;
            RaycastHit under = default, ground = default; bool hasUnder = false, hasGround = false;
            foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 0.5f, Vector3.down, 120f, mask))
            {
                if (h.collider.transform.IsChildOf(f.transform)) continue;
                if (!hasUnder || h.point.y > under.point.y) { under = h; hasUnder = true; }
                if (h.collider.transform.IsChildOf(worldT) && (!hasGround || h.point.y > ground.point.y)) { ground = h; hasGround = true; }
            }
            bool onOther = hasUnder && !under.collider.transform.IsChildOf(worldT);
            float gap = hasGround ? p.y - ground.point.y : -1f;
            if (onOther || gap > 0.6f)
                sb.AppendLine($"  {f.name} at {p}: on {(hasUnder ? under.collider.name : "nothing")} ({(hasUnder ? p.y - under.point.y : -1f):0.00} m above it, renderer {(hasUnder && under.collider.GetComponent<Renderer>() != null ? under.collider.GetComponent<Renderer>().enabled + "/" + under.collider.gameObject.activeInHierarchy : "none")}), {gap:0.0} m over the terrain");
        }
        sb.AppendLine("== Any renderer over the flower field whose bottom is more than 0.8 m above the ground (by group > name) ==");
        var floaters = new SortedDictionary<string, int>();
        var example = new Dictionary<string, Vector3>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            Bounds b = r.bounds;
            Vector2 p = new Vector2(b.center.x, b.center.z);
            if (Vector2.Distance(p, WorldMapTerrain.FlowerCentre) > 100f || b.size.y > 6f) continue;
            if (b.min.y > 40f) continue;
            // First ground surface under the piece, cast from just above its top (ignores its own colliders).
            RaycastHit hit = default; bool found = false;
            foreach (RaycastHit h in Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 2f, b.center.z), Vector3.down, 120f, mask))
                if (!h.collider.transform.IsChildOf(r.GetComponentInParent<Creature>() != null ? r.GetComponentInParent<Creature>().transform : r.transform) && (!found || h.point.y > hit.point.y)) { hit = h; found = true; }
            if (!found) continue;
            float gap = b.min.y - hit.point.y;
            if (gap < 0.8f) continue;
            string key = $"{(r.transform.parent != null ? r.transform.parent.name : "-")} > {System.Text.RegularExpressions.Regex.Replace(r.name, @"[ _(]*\d+\)?$", "")}";
            floaters[key] = floaters.TryGetValue(key, out int n) ? n + 1 : 1;
            if (!example.ContainsKey(key)) example[key] = new Vector3(b.center.x, gap, b.center.z);
        }
        foreach (var pair in floaters) sb.AppendLine($"{pair.Value,5}  {pair.Key}  e.g. x {example[pair.Key].x:0} z {example[pair.Key].z:0} gap {example[pair.Key].y:0.0} m");
        File.WriteAllText("Logs/StylizedDiag.txt", sb.ToString());

        // Underside of the sky island, from below.
        Vector3 c2 = WorldMapTerrain.IslandOffset;
        var look = new GameObject("Diag camera").AddComponent<Camera>();
        Camera main = Camera.main;
        if (main != null) look.CopyFrom(main);
        look.farClipPlane = 1000f;
        look.transform.position = c2 + new Vector3(-95f, -70f, -60f);
        look.transform.LookAt(c2 + Vector3.down * 30f);
        var both = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        Render(look, both, 0);
        both.Apply();
        Directory.CreateDirectory(Folder);
        File.WriteAllBytes(Folder + "/island_underside.png", both.EncodeToPNG());
        Vector3 fieldView = Ground(new Vector3(-95f, 0f, 20f), mask) + Vector3.up * 2f;
        look.transform.position = fieldView;
        look.transform.LookAt(new Vector3(-115f, 40f, 45f));
        Render(look, both, 0);
        both.Apply();
        File.WriteAllBytes(Folder + "/flower_field_sky_stones.png", both.EncodeToPNG());
        Object.DestroyImmediate(look.gameObject);
    }

    // Which pieces get the stylised look: counts by top group, parent and theme, to Logs/StylizedRimSwapped.txt.
    private static void Dump()
    {
        StylizedLook.ApplyAll();
        var counts = new SortedDictionary<string, int>();
        foreach (Renderer r in StylizedLook.Swapped)
        {
            if (r == null) continue;
            Transform t = r.transform;
            string top = t.root.name, parent = t.parent != null ? t.parent.name : "-";
            string key = $"{StylizedLook.ThemeFor(t),-6} | {top} > {parent} > {System.Text.RegularExpressions.Regex.Replace(t.name, @"[ _(]*\d+\)?$", "")}";
            counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
        }
        var sb = new StringBuilder();
        foreach (var pair in counts) sb.AppendLine($"{pair.Value,5}  {pair.Key}");
        File.WriteAllText("Logs/StylizedRimSwapped.txt", sb.ToString());
    }

    private static void PlanViews(WaterTerrain water, int mask)
    {
        views.Clear();
        stages.Clear();
        // 1: the water region from the crack rim.
        Vector3 rim = Ground(new Vector3(-110f, 0f, 150f), mask) + Vector3.up * 1.7f;
        views.Add(("01_water_region_from_rim", rim, new Vector3(-95f, 30f, 195f)));

        // 2-3: one piece per family on a small floating stage by the rim (scaled up):
        // facing the water (back light, shows the rims), then with the sun from behind-left (shows both tones).
        Vector3 toWater = new Vector3(-95f, 0f, 195f) - rim; toWater.y = 0f; toWater.Normalize();
        Vector3 sun = Vector3.down;
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional && l.isActiveAndEnabled) { sun = l.transform.forward; break; }
        Vector3 sunFlat = new Vector3(sun.x, 0f, sun.z).normalized;
        Material ground = null;
        var worldRenderer = Object.FindFirstObjectByType<ProceduralWorld>().GetComponentInChildren<MeshRenderer>();
        if (worldRenderer != null) ground = worldRenderer.sharedMaterial;
        Vector3 stage = rim + toWater * 6f + Vector3.up * 2.5f;
        Stage(stage, toWater, ground, "02_lineup_facing_water", 0);
        Stage(stage + Vector3.up * 40f, Quaternion.Euler(0f, 40f, 0f) * sunFlat, ground, "03_lineup_sun_behind", 1);
        foreach (var v in views) Write($"view {v.name}: from {v.from} at {v.at}");
    }


    private static readonly Dictionary<string, GameObject> stages = new Dictionary<string, GameObject>();

    private static void Stage(Vector3 centre, Vector3 forward, Material ground, string name, int index)
    {
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        string[] family = { "Crystals_0", "Shards_2", "NeedleBeards_1", "Arches_0", "Obelisks_1", "Mushrooms_0", "Polyps_2" };
        var holder = new GameObject("Stylized preview stage " + index);
        holder.transform.position = centre;
        var disc = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(disc.GetComponent<Collider>());
        disc.transform.SetParent(holder.transform, false);
        disc.transform.rotation = Quaternion.LookRotation(forward);
        disc.transform.localScale = new Vector3(22f, 0.3f, 6f);
        disc.transform.position = centre - Vector3.up * 0.15f;
        if (ground != null) disc.GetComponent<MeshRenderer>().sharedMaterial = ground;
        for (int i = 0; i < family.Length; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DecorFolder + "Decor_" + family[i] + ".prefab");
            if (prefab == null) { Write("missing prefab " + family[i]); continue; }
            Vector3 p = centre + side * ((i - (family.Length - 1) * 0.5f) * 3f);
            var go = Object.Instantiate(prefab, p, Quaternion.Euler(0f, i * 47f, 0f), holder.transform);
            go.transform.localScale *= 1.6f;
            go.name = prefab.name;
        }
        stages[name] = holder;
        views.Add((name, centre - forward * 9.5f + Vector3.up * 2f, centre + Vector3.up * 1.4f));
    }

    private static void Shot(Camera cam, (string name, Vector3 from, Vector3 at) view)
    {
        Directory.CreateDirectory(Folder);
        // Only this view's stage, and no player body or hands in the picture.
        foreach (var pair in stages) pair.Value.SetActive(pair.Key == view.name);
        foreach (Renderer r in cam.transform.root.GetComponentsInChildren<Renderer>()) r.enabled = false;
        var controller = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        if (controller != null) foreach (Renderer r in controller.GetComponentsInChildren<Renderer>()) r.enabled = false;
        GravityWell.ViewPoint = view.from;
        foreach (GravityWell w in GravityWell.All) w.UpdateLobes(Time.time);
        GravityWell.UploadAll();
        var look = new GameObject("Stylized preview camera").AddComponent<Camera>();
        look.CopyFrom(cam);
        look.transform.position = view.from;
        look.transform.LookAt(view.at);
        const int W = 1280, H = 720;
        var both = new Texture2D(W * 2 + 8, H, TextureFormat.RGB24, false);
        var fill = new Color[both.width * H];
        for (int i = 0; i < fill.Length; i++) fill[i] = Color.white;
        both.SetPixels(fill);

        StylizedLook.Restore();
        Render(look, both, 0);
        int swapped = StylizedLook.Apply(view.from, 200f);
        Render(look, both, W + 8);
        StylizedLook.Restore();

        both.Apply();
        File.WriteAllBytes(Folder + "/" + view.name + ".png", both.EncodeToPNG());
        Object.DestroyImmediate(both);
        Object.DestroyImmediate(look.gameObject);
        Write($"screenshot {Folder}/{view.name}.png ({swapped} decor renderers swapped)");
    }

    private static void Render(Camera look, Texture2D into, int x)
    {
        const int W = 1280, H = 720;
        var rt = new RenderTexture(W, H, 24);
        look.targetTexture = rt;
        look.Render();
        look.Render();
        RenderTexture.active = rt;
        into.ReadPixels(new Rect(0, 0, W, H), x, 0);
        RenderTexture.active = null;
        look.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
    }

    private static Vector3 Ground(Vector3 spot, int mask) =>
        Physics.Raycast(new Vector3(spot.x, 90f, spot.z), Vector3.down, out RaycastHit hit, 200f, mask) ? hit.point : new Vector3(spot.x, 10f, spot.z);

    private static void Wait(double seconds) => stepTime = EditorApplication.timeSinceStartup + seconds;

    private static void Finish()
    {
        running = false;
        EditorApplication.ExitPlaymode();
        EditorApplication.delayCall += () => EditorApplication.Exit(0);
    }

    private static void Write(string line)
    {
        log.AppendLine(line);
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/StylizedRimPreview.txt", log.ToString());
    }
}
