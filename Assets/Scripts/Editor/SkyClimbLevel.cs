using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The designed climb from the ground between the flower field and the mushroom basin up to the altar on the crystal
/// island (Scene_World). Everything is saved in the scene as ordinary objects (group "07b Sky climb level").
/// Request file, no menu: Temp/SkyClimb.request with Scene_World open, result in Temp/SkyClimb.status.
///   state, build, check, capture, save, restore. Building again replaces the group (hand edits inside it are lost).
/// Design: World/README.md, "Sky climb". Layout and checks are here, the building is in SkyClimbLevel.Build.cs.
/// </summary>
[InitializeOnLoad]
public static partial class SkyClimbLevel
{
    private const string Request = "Temp/SkyClimb.request", Status = "Temp/SkyClimb.status";
    private const string GroupName = "07b Sky climb level", Backup = "Backups/sky-climb-2026-12-02";
    private const string MeshFolder = "Assets/Generated/WorldMap/SkyClimb";

    private enum Kind { Step, Shelf, Tower, Dome }

    private sealed class Piece
    {
        public string name; public Kind kind; public Vector3 top; public float r, depth;
        public string from; public bool gate; public GameObject go;
    }

    private static readonly List<Piece> pieces = new List<Piece>();

    static SkyClimbLevel() => EditorApplication.update += Poll;

    private static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
        string command = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        File.WriteAllText(Status, Run(SceneManager.GetActiveScene(), command));
    }

    /// <summary>Batch: -executeMethod SkyClimbLevel.Batch -skyClimb "spring check save" (opens Scene_World first).
    /// Result in Logs/SkyClimb.status.</summary>
    public static void Batch()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-skyClimb");
        string command = i >= 0 && i + 1 < args.Length ? args[i + 1] : "check";
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity", OpenSceneMode.Single);
        // Temp is removed when a batch Unity quits, so the result goes to Logs.
        File.WriteAllText("Logs/SkyClimb.status", Run(scene, command));
    }

    private static string Run(Scene scene, string command)
    {
        var log = new List<string>();
        try
        {
            if (!scene.path.EndsWith("Scene_World.unity")) return "open Scene_World first";
            foreach (string c in command.Split(' '))
            {
                if (c == "state") log.Add("dirty " + scene.isDirty);
                else if (c == "build") Build(scene, log);
                else if (c == "check") Check(scene, log);
                else if (c == "spring") Spring(scene, log);
                else if (c == "capture") Capture(log);
                else if (c == "closeup") Closeups(log);
                else if (c == "save") { AssetDatabase.SaveAssets(); log.Add("saved " + EditorSceneManager.SaveScene(scene)); }
                else if (c == "restore") Restore(scene, log);
                else log.Add("unknown " + c);
            }
            return "OK " + command + "\n" + string.Join("\n", log);
        }
        catch (System.Exception e) { return "error " + command + "\n" + string.Join("\n", log) + "\n" + e; }
    }

    // ---------------- The layout (world metres, top surface) ----------------

    private static void P(string name, Kind kind, float x, float y, float z, float r, float depth, string from = null, bool gate = false) =>
        pieces.Add(new Piece { name = name, kind = kind, top = new Vector3(x, y, z), r = r, depth = depth, from = from, gate = gate });

    private static void Layout()
    {
        pieces.Clear();
        // 1. Threshold: no creature needed. A wide gentle outer line, or the tower ledge by ledge.
        P("Start", Kind.Shelf, 47f, 5.2f, -3f, 4.2f, 5f);
        P("Threshold a", Kind.Step, 39.5f, 7.2f, 1.5f, 3.3f, 5f, "Start");
        P("Threshold b", Kind.Step, 31f, 9.8f, -2f, 3.8f, 6f, "Threshold a");
        P("Threshold c", Kind.Step, 25f, 12.6f, -9f, 2.4f, 6f, "Threshold b");
        P("Fork", Kind.Shelf, 20f, 15f, -18f, 5.4f, 9f, "Threshold c");
        P("Rest 1", Kind.Tower, 31f, 27.5f, -33f, 6.2f, 22f);
        P("Tower ledge 1", Kind.Step, 25.4f, 17.8f, -26f, 2f, 2.6f, "Fork");
        P("Tower ledge 2", Kind.Step, 31.5f, 21f, -25.6f, 1.7f, 2.4f, "Tower ledge 1");
        P("Tower ledge 3", Kind.Step, 37.4f, 24.3f, -28.8f, 1.8f, 2.4f, "Tower ledge 2");
        P("Tower top step", Kind.Step, 37.6f, 26.4f, -34.5f, 1.6f, 2.2f, "Tower ledge 3");
        P("Outer a", Kind.Step, 14f, 17.2f, -28f, 3.4f, 6f, "Fork");
        P("Outer b", Kind.Step, 17f, 19.6f, -38f, 4f, 7f, "Outer a");
        P("Outer c", Kind.Step, 23.5f, 22.2f, -44.5f, 3.4f, 6f, "Outer b");
        P("Outer d", Kind.Step, 32f, 25f, -44.5f, 3f, 6f, "Outer c");
        // 2. The dome wall.
        P("Dome launch", Kind.Step, 20.8f, 28.4f, -28.8f, 2.2f, 5f, "Rest 1");
        P("Dome", Kind.Dome, 0f, 41f, -25f, 7.5f, 23f, "Dome launch", true);
        P("Dome perch", Kind.Step, 10f, 31f, -6f, 1.8f, 5f);
        P("Dome catch", Kind.Shelf, 6.5f, 17.8f, -34.5f, 4.6f, 7f, "Outer a");
        P("Dome step", Kind.Step, -7.2f, 40.2f, -19.6f, 2.6f, 5f, "Dome");
        P("Rest 2", Kind.Shelf, -17f, 42.4f, -12.8f, 6f, 9f, "Dome step");
        // 3. Broken water: the drops only reach the islet; the second half is open.
        P("Water islet", Kind.Shelf, -42f, 50f, -23f, 3.4f, 8f, "Rest 2", true);
        P("Water perch", Kind.Step, -30f, 46.5f, 4f, 1.8f, 5f);
        P("Water catch", Kind.Shelf, -35f, 36f, -13f, 6.5f, 10f);
        P("Water return a", Kind.Step, -26.5f, 38.6f, -20.5f, 2.6f, 6f, "Water catch");
        P("Water return b", Kind.Step, -20f, 40.9f, -22.5f, 1.9f, 4f, "Water return a");
        P("Rest 3 brow", Kind.Dome, -65f, 59.5f, -14f, 5.6f, 16f, "Water islet", true);
        P("Rest 3", Kind.Shelf, -72.8f, 58.8f, -8.2f, 5.6f, 9f, "Rest 3 brow");
        // 3b. The spring (2026-12-05): a branch off Rest 3 to the stone the Sky Fall now rises from
        // (RegionWater.FallSpring). A bare dome brow guards it: tentacle from the hook overhead + goo, or a bubble.
        P("Spring a", Kind.Step, -67f, 60.4f, -1f, 2.4f, 6f, "Rest 3");
        P("Spring b", Kind.Step, -64f, 61.8f, 6f, 2.2f, 5f, "Spring a");
        P("Spring hook", Kind.Step, -60.5f, 69f, 13.5f, 1.8f, 4.5f);
        P("Spring brow", Kind.Dome, -63f, 60.8f, 21.5f, 4.2f, 13f, "Spring b", true);
        P("Spring", Kind.Shelf, -61.5f, 57.2f, 30f, 5f, 9f, "Spring brow");
        P("Spring catch", Kind.Shelf, -67f, 46f, 12f, 5.5f, 9f);
        P("Spring return a", Kind.Step, -71.5f, 49.2f, 5.5f, 2.4f, 6f, "Spring catch");
        P("Spring return b", Kind.Step, -66.5f, 51.8f, 3.5f, 2f, 5f, "Spring return a");
        P("Spring return c", Kind.Step, -62f, 54.4f, -1.5f, 2f, 5f, "Spring return b");
        P("Spring return d", Kind.Step, -60.5f, 57.2f, -5.5f, 2f, 5f, "Spring return c");
        // 4. The spider's twin points.
        P("Spider den", Kind.Step, -75.5f, 61f, 2.2f, 2.6f, 6f, "Rest 3");
        P("Twin step a", Kind.Step, -83.5f, 61f, -7f, 2.2f, 5f, "Rest 3");
        P("Twin step b", Kind.Step, -91f, 63f, -3f, 2.6f, 6f, "Twin step a");
        P("West top", Kind.Tower, -100f, 71f, 11f, 3.2f, 18f);
        P("West ledge 1", Kind.Step, -96f, 65.4f, 3.2f, 1.6f, 2.2f, "Twin step b");
        P("West ledge 2", Kind.Step, -95.5f, 68.4f, 9f, 1.5f, 2f, "West ledge 1");
        P("North point", Kind.Tower, -111f, 81f, 31f, 3.4f, 24f, "West top", true);
        P("Twin hook", Kind.Step, -118f, 77f, 18f, 1.5f, 5f);
        P("Twin catch", Kind.Shelf, -104f, 58f, 30f, 6f, 10f);
        P("Twin return a", Kind.Step, -94.5f, 60f, 24f, 2.5f, 6f, "Twin catch");
        P("Twin return b", Kind.Step, -89f, 61f, 18f, 2.2f, 6f, "Twin return a");
        P("Twin return c", Kind.Step, -83f, 61.2f, 12f, 2.4f, 6f, "Twin return b");
        P("Twin return d", Kind.Step, -78.5f, 61.2f, 7.3f, 1.8f, 5f, "Twin return c");
        P("Rest step", Kind.Step, -108.5f, 81.8f, 40f, 2.2f, 5f, "North point");
        P("Rest 4", Kind.Shelf, -102f, 83f, 49.6f, 6f, 9f, "Rest step");
        // 5. Open shards.
        P("Shard a", Kind.Step, -98.5f, 84f, 60f, 1.9f, 5f, "Rest 4");
        P("Shard b", Kind.Step, -94.8f, 85.2f, 65.8f, 1.6f, 4f, "Shard a");
        P("Shard c", Kind.Step, -97f, 86.4f, 72.5f, 2.2f, 6f, "Shard b");
        P("Shard hook", Kind.Step, -92f, 95f, 83f, 1.8f, 4.5f);
        P("Shard catch", Kind.Shelf, -91f, 75f, 83f, 5.5f, 9f);
        P("Shard return a", Kind.Step, -98.5f, 77.2f, 75.5f, 2.2f, 5f, "Shard catch");
        P("Shard return b", Kind.Step, -103.5f, 79.6f, 71f, 2f, 5f, "Shard return a");
        P("Shard return c", Kind.Step, -104.5f, 82f, 64f, 2f, 5f, "Shard return b");
        P("Shard d", Kind.Step, -86.5f, 89f, 92f, 2.2f, 6f, "Shard c", true);
        P("Shard e", Kind.Step, -81.5f, 90f, 97.5f, 1.7f, 4f, "Shard d");
        P("Shard f", Kind.Step, -76.5f, 91f, 103f, 2f, 5f, "Shard e");
        P("Shard g", Kind.Step, -71f, 91.2f, 109f, 2.2f, 5f, "Shard f");
        P("Shard h", Kind.Step, -66f, 91.5f, 114.5f, 2.2f, 5f, "Shard g");
        P("Shard i", Kind.Step, -62.5f, 91.9f, 120f, 1.6f, 4f, "Shard h");
    }

    private static Piece Get(string name) => pieces.First(p => p.name == name);

    private static SkyIslands Islands() =>
        Object.FindObjectsByType<SkyIslands>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();

    private static Transform Group(Scene scene) =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == GroupName);

    // ---------------- Check ----------------

    private static void Check(Scene scene, List<string> log)
    {
        if (pieces.Count == 0) Layout();
        // Jump 2.4 m up (v 12, g 30), about 5 m across; a lip can be pulled up from about 1.5 m above the body centre.
        void Hop(Piece f, Vector3 top, float r, string name, bool gate)
        {
            float rise = top.y - f.top.y;
            float real = RealGap(scene, f.name, name, f.top, top);
            float gap = real >= 0f ? real : Vector2.Distance(new Vector2(top.x, top.z), new Vector2(f.top.x, f.top.z)) - r - f.r * (f.kind == Kind.Dome ? 0.29f : 0.85f);
            bool easy = rise <= 3.4f && gap <= (rise < 0f ? 5.2f : 4.7f);
            string text = f.name + " > " + name + " rise " + rise.ToString("0.0") + " gap " + gap.ToString("0.0");
            if (gate == easy) log.Add("!! " + (gate ? "gate too easy " : "too hard ") + text);
            else if (gate) log.Add("gate " + text);
        }
        foreach (Piece p in pieces.Where(q => q.from != null)) Hop(Get(p.from), p.top, p.r * (p.kind == Kind.Dome ? 1f : 0.85f), p.name, p.gate);
        Hop(Get("Tower top step"), Get("Rest 1").top, 5.2f, "Rest 1", false);
        Hop(Get("Outer d"), Get("Rest 1").top, 5.2f, "Rest 1", false);
        Hop(Get("West ledge 2"), Get("West top").top, 2.7f, "West top", false);
        Hop(Get("Water return b"), Get("Rest 2").top, 5.1f, "Rest 2", false);
        Hop(Get("Twin return d"), Get("Spider den").top, 2.2f, "Spider den", false);
        Hop(Get("Shard return c"), Get("Shard a").top, 1.6f, "Shard a", false);
        Hop(Get("Spring return d"), Get("Spring a").top, 2f, "Spring a", false);
        SkyIslands islands = Islands();
        if (islands != null && islands.stones.Length > 0) Hop(Get("Shard i"), islands.AltarPoint, islands.radii[islands.radii.Length - 1] * 0.85f, "altar", false);

        // Stones overlapping one another (ledges are meant to touch their tower).
        for (int i = 0; i < pieces.Count; i++)
            for (int j = i + 1; j < pieces.Count; j++)
            {
                Piece a = pieces[i], b = pieces[j];
                if (a.name.Contains("ledge") || b.name.Contains("ledge") || a.name.Contains("top step") || b.name.Contains("top step")) continue;
                float dxz = Vector2.Distance(new Vector2(a.top.x, a.top.z), new Vector2(b.top.x, b.top.z));
                if (dxz < (a.r + b.r) * 0.95f && Mathf.Abs(a.top.y - b.top.y) < (a.top.y > b.top.y ? a.depth : b.depth) + 2f)
                    log.Add("overlap " + a.name + " / " + b.name + " " + dxz.ToString("0.0"));
            }
        foreach (Piece p in pieces)
        {
            float g = WorldMapTerrain.Height(p.top.x, p.top.z);
            if (p.name != "Start" && p.top.y - p.depth < g) log.Add("tip in ground: " + p.name + " tip " + (p.top.y - p.depth).ToString("0") + " ground " + g.ToString("0"));
        }
        // Other solid things reaching into the stones.
        Transform group = Group(scene);
        if (group == null) return;
        Renderer[] others = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => !r.transform.IsChildOf(group) && !(r is ParticleSystemRenderer)
            && r.bounds.size.magnitude < 60f && r.GetComponentInParent<Creature>() == null && r.GetComponentInParent<ProceduralWorld>() == null
            && r.GetComponentInParent<SkyIslands>() == null).ToArray();
        int hits = 0;
        foreach (MeshCollider c in group.GetComponentsInChildren<MeshCollider>())
            foreach (Renderer r in others)
                if (r.bounds.Intersects(c.bounds) && hits++ < 30) log.Add("near: " + c.name + " / " + r.name + " " + r.bounds.center.ToString("0") + " size " + r.bounds.size.ToString("0"));
    }

    // The open distance between two built stones: samples from one top to the other with neither underneath. -1 if not built.
    private static float RealGap(Scene scene, string from, string to, Vector3 a, Vector3 b)
    {
        Transform group = Group(scene), stones = group != null ? group.Find("Stones") : null;
        Transform x = stones != null ? stones.Find("Sky Climb — " + from) : null, y = stones != null ? stones.Find("Sky Climb — " + to) : null;
        if (x == null || y == null) return -1f;
        var cx = x.GetComponent<MeshCollider>(); var cy = y.GetComponent<MeshCollider>();
        float length = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)), open = 0f;
        for (float d = 0f; d <= length; d += 0.1f)
        {
            Vector3 p = Vector3.Lerp(a, b, d / length);
            p.y = Mathf.Max(a.y, b.y) + 3f;
            var ray = new Ray(p, Vector3.down);
            bool on = cx.Raycast(ray, out RaycastHit hit, 60f) && hit.point.y > a.y - 0.5f;
            if (!on) on = cy.Raycast(ray, out hit, 60f) && hit.point.y > b.y - 0.5f;
            if (!on) open += 0.1f;
        }
        return open;
    }

    // ---------------- Capture ----------------

    private static void Capture(List<string> log)
    {
        Directory.CreateDirectory("ArtCaptures/SkyClimb");
        var shots = new (string name, Vector3 from, Vector3 look)[]
        {
            ("01_start", new Vector3(58f, 9f, 18f), new Vector3(30f, 20f, -25f)),
            ("02_dome_from_rest1", new Vector3(34f, 30f, -33f), new Vector3(0f, 37f, -24f)),
            ("03_water_from_rest2", new Vector3(-13f, 46f, -9f), new Vector3(-44f, 48f, -18f)),
            ("04_twin_points", new Vector3(-72f, 64f, -5f), new Vector3(-108f, 73f, 24f)),
            ("05_shards", new Vector3(-103f, 87f, 50f), new Vector3(-80f, 89f, 105f)),
            ("06_overview_south", new Vector3(-30f, 70f, -150f), new Vector3(-35f, 45f, 20f)),
            ("07_overview_west", new Vector3(-220f, 75f, 60f), new Vector3(-70f, 60f, 40f)),
            ("08_spring_from_rest3", new Vector3(-74f, 63f, -14f), new Vector3(-62f, 60f, 22f)),
            ("09_spring_side", new Vector3(-100f, 66f, 14f), new Vector3(-62f, 56f, 16f)),
        };
        Shoot(shots, log);
    }

    // Close views of a few stones at standing height, to judge their growths.
    private static void Closeups(List<string> log)
    {
        if (pieces.Count == 0) Layout();
        var shots = new List<(string name, Vector3 from, Vector3 look)>();
        foreach (string n in new[] { "Fork", "Outer b", "Rest 2", "Water catch", "Spring", "Rest 4", "Shard c" })
        {
            Piece p = Get(n);
            Vector3 dir = new Vector3(0.8f, 0f, -0.6f);
            shots.Add(("close_" + n.Replace(' ', '_'), p.top + dir * (p.r + 4f) + Vector3.up * 2.2f, p.top + Vector3.up * 0.4f));
        }
        Shoot(shots.ToArray(), log);
    }

    private static void Shoot((string name, Vector3 from, Vector3 look)[] shots, List<string> log)
    {
        Directory.CreateDirectory("ArtCaptures/SkyClimb");
        var go = new GameObject("Sky climb camera") { hideFlags = HideFlags.HideAndDontSave };
        var camera = go.AddComponent<Camera>();
        if (Camera.main != null) camera.CopyFrom(Camera.main);
        camera.nearClipPlane = 0.1f; camera.farClipPlane = 1200f; camera.fieldOfView = 64f;
        const int W = 1280, H = 720;
        var rt = new RenderTexture(W, H, 24);
        var image = new Texture2D(W, H, TextureFormat.RGB24, false);
        try
        {
            foreach (var s in shots)
            {
                camera.transform.position = s.from; camera.transform.LookAt(s.look);
                camera.targetTexture = rt; camera.Render();
                RenderTexture.active = rt; image.ReadPixels(new Rect(0, 0, W, H), 0, 0); image.Apply();
                File.WriteAllBytes("ArtCaptures/SkyClimb/" + s.name + ".png", image.EncodeToPNG());
            }
            log.Add("captured " + shots.Length);
        }
        finally
        {
            RenderTexture.active = null; camera.targetTexture = null;
            Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(image);
        }
    }

    // Stones only; creatures go back with the scene backup.
    private static void Restore(Scene scene, List<string> log)
    {
        SkyIslands islands = Islands();
        string before = Backup + "/stones_before.txt";
        if (islands == null || !File.Exists(before)) { log.Add("nothing to restore"); return; }
        Transform group = Group(scene);
        if (group != null) Object.DestroyImmediate(group.gameObject);
        var rows = File.ReadAllLines(before).Select(l => l.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray()).ToArray();
        islands.stones = rows.Select(x => new Vector3(x[0], x[1], x[2])).ToArray();
        islands.radii = rows.Select(x => x[3]).ToArray();
        islands.scenery = rows.Select(x => x[4] > 0.5f).ToArray();
        islands.Rebuild();
        EditorUtility.SetDirty(islands);
        EditorSceneManager.MarkSceneDirty(scene);
        log.Add("old stones back; flowers, coils and tentacles keep their new places (the scene backup has the old ones)");
    }
}
