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
///   state, reload, build, check, capture, closeup, save, restore. Building again replaces the group (hand edits inside it are
///   lost). Layout 2 (2026-12-07): the sink with its stream and the ground waterway, the spire, the water stretch, the rim arc.
/// Design: World/README.md, "Sky climb". Layout and checks are here, the building is in SkyClimbLevel.Build.cs.
/// </summary>
[InitializeOnLoad]
public static partial class SkyClimbLevel
{
    private const string Request = "Temp/SkyClimb.request", Status = "Temp/SkyClimb.status";
    private const string GroupName = "07b Sky climb level", Backup = "Backups/sky-climb-2026-12-02";
    // The stones' meshes. The light test scene keeps its own set, so that building there leaves Scene_World's alone.
    private const string WorldMeshFolder = "Assets/Generated/WorldMap/SkyClimb", TestMeshFolder = "Assets/Generated/WorldMap/SkyClimbTest/Stones";
    private const string TestScene = "Scene_SkyClimbTest.unity";
    private static string MeshFolder = WorldMeshFolder;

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

    /// <summary>Batch: -executeMethod SkyClimbLevel.Batch -skyClimb "build check save" (opens Scene_World first).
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
            // Scene_World, or the light test scene (a design is tried there first; the same build then brings it to
            // Scene_World, since the layout lives in this code).
            bool test = scene.path.EndsWith(TestScene);
            if (!test && !scene.path.EndsWith("Scene_World.unity")) return "open Scene_World or Scene_SkyClimbTest first";
            MeshFolder = test ? TestMeshFolder : WorldMeshFolder;
            foreach (string c in command.Split(' '))
            {
                if (c == "state") log.Add("dirty " + scene.isDirty);
                else if (c == "reload")
                {
                    // Opens the scene again from the file (after a pull or merge changed it on disk), so that a later
                    // save cannot write an older copy still held in memory over it. Never with unsaved edits.
                    if (scene.isDirty) { log.Add("unsaved edits in the scene: not reloaded, stopping"); break; }
                    scene = EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
                    log.Add("reloaded " + scene.path);
                }
                else if (c == "build") Build(scene, log);
                else if (c == "check") Check(scene, log);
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
        // A little wider (r 2.2 before) and half a metre nearer Rest 1: it was the one small landing on the way up
        // (owner, 2026-12-07: "the footing on top a little bigger").
        P("Dome launch", Kind.Step, 21.3f, 28.4f, -29f, 2.8f, 5f, "Rest 1");
        P("Dome", Kind.Dome, 0f, 41f, -25f, 7.5f, 23f, "Dome launch", true);
        P("Dome perch", Kind.Step, 10f, 31f, -6f, 1.8f, 5f);
        P("Dome catch", Kind.Shelf, 6.5f, 17.8f, -34.5f, 4.6f, 7f, "Outer a");
        P("Dome step", Kind.Step, -7.2f, 40.2f, -19.6f, 2.6f, 5f, "Dome");
        P("Rest 2", Kind.Shelf, -17f, 42.4f, -12.8f, 6f, 9f, "Dome step");
        // 3. The sink (layout 2, 2026-12-07): the route drops for once. A stream off Rest 2 carries you down into the
        // bowl (the first water of the climb); arriving opens the waterway between the bowl and the ground
        // (World/Water/SpringWaterway). A miss lands on the catch shelf, whose flower lifts you back to the bowl.
        P("Sink bowl", Kind.Shelf, -40f, 34f, 8f, 6.5f, 10f, "Rest 2", true);
        P("Sink catch", Kind.Shelf, -29f, 27f, -3f, 6f, 9f);
        // 4. The spire: steps off the bowl, then ledges winding round the tower to Rest 3, the high point of the middle.
        // Re-laid 2026-12-07 (owner: Rest 2 to Rest 3 was a bit hard and did not grow harder as it went; every hop
        // was about 3 m up and 3 m across onto a top of r 1.7-2.4). Now each hop is a little more than the last:
        //   rise 1.8 > 2.9 m, gap 1.4 > 2.8 m, top r 3.0 > 2.0 m; the last hop onto the rest is easy again (2.1 up).
        // Three steps zigzag off the bowl, then six ledges wind anticlockwise round the tower from its bowl side
        // (60 degrees from +x) to its south-east side (308).
        // 2026-12-07, later the same day (owner: one or two bubble-flower hops in the later part): ledges 1 to 3 keep the
        // rising ladder; then two bubble crossings with one plain hop between them. Ledge 3 > 4 and ledge 5 > 6 are
        // too high to jump (4.8 and 4.4 m up, 4 to 5 m across): a flower on the near ledge sends its bubbles out
        // beside the tower. Ledge 6 stands 1.5 m above Rest 3, so the last move is a jump down onto the rest.
        P("Spire step a", Kind.Step, -39.24f, 35.8f, -1.44f, 3f, 5f, "Sink bowl");
        P("Spire step b", Kind.Step, -46.27f, 37.8f, -1.51f, 2.8f, 5f, "Spire step a");
        P("Spire step c", Kind.Step, -42.39f, 40f, -7.31f, 2.7f, 5f, "Spire step b");
        P("Spire ledge 1", Kind.Step, -49.7f, 42.4f, -8.55f, 2.5f, 2.8f, "Spire step c");
        P("Spire ledge 2", Kind.Step, -56.43f, 44.9f, -7.85f, 2.4f, 2.8f, "Spire ledge 1");
        P("Spire ledge 3", Kind.Step, -61.77f, 47.5f, -12.82f, 2.3f, 2.6f, "Spire ledge 2");
        P("Spire ledge 4", Kind.Step, -61.28f, 52.3f, -21.29f, 2.4f, 2.6f, "Spire ledge 3", true);
        P("Spire ledge 5", Kind.Step, -56.08f, 55.1f, -24.34f, 2.2f, 2.4f, "Spire ledge 4");
        P("Spire ledge 6", Kind.Step, -48.46f, 59.5f, -23.09f, 2.3f, 2.4f, "Spire ledge 5", true);
        P("Rest 3", Kind.Tower, -54f, 58f, -16f, 5.6f, 26f);
        // 5. The water stretch: a slide from Rest 3 to the Spring (RegionWater.FallSpring), then the Sky Fall up to
        // Rest 4. A tentacle hook over the slide and a catch shelf under it.
        P("Slide hook", Kind.Step, -50.5f, 66f, 6f, 1.8f, 4.5f);
        P("Slide catch", Kind.Shelf, -59f, 46.5f, 9f, 5.5f, 9f);
        P("Spring", Kind.Shelf, -61.5f, 57.2f, 30f, 6f, 10f, "Rest 3", true);
        P("Rest 4", Kind.Shelf, -67.5f, 76.5f, 46.5f, 5.5f, 9f);
        // 6. The rim arc: round the island's west side to the altar, one spider gate in the middle.
        // 2026-12-07 (owner: some mushroom design in the later part, to make it less plain): two bounce caps (static
        // Mushroom Trees with a coral cap, Build.Mushrooms). Rim a's throws up to Rim b (5 m up), Rim e's up to Rim f
        // (4.4 m up; Rim e now lies 1.3 m below Rim d, a jump down). A cap throws about 8 m high (22 m/s, gravity 30).
        P("Rim a", Kind.Step, -74.5f, 78.8f, 52.5f, 3f, 6f, "Rest 4");
        P("Rim b", Kind.Step, -80f, 83.8f, 59f, 2.6f, 5f, "Rim a", true);
        P("Rim c", Kind.Step, -84f, 84.6f, 67f, 3f, 6f, "Rim b");
        P("Rim hook", Kind.Step, -89f, 95f, 78f, 1.8f, 4.5f);
        P("Rim catch", Kind.Shelf, -80.5f, 75.5f, 80f, 5.5f, 9f);
        P("Rim d", Kind.Step, -80f, 87.5f, 89f, 3.2f, 6f, "Rim c", true);
        P("Rim e", Kind.Step, -76.5f, 86.2f, 98.5f, 3.8f, 6f, "Rim d");
        P("Rim f", Kind.Step, -70.5f, 90.6f, 107f, 3.8f, 7f, "Rim e", true);
        P("Rim g", Kind.Step, -64f, 91.4f, 115.5f, 3.8f, 7f, "Rim f");
    }

    // ---------------- The water stretch (world metres) ----------------

    // On the Spring stone (top 57.2, middle -61.5, 30), going round from +x: the pool with the Sky Fall at 39 degrees,
    // a bubble flower at 60, the coil at 100, the horns from 146 to 194, the slide's end at 255. Kept apart so that
    // nothing takes the player before they choose it.
    /// <summary>The slide leaves Rest 3 here (on its top, towards the Spring) and ends over the Spring stone's south rim.</summary>
    private static readonly Vector3 SlideHead = new Vector3(-54.9f, 58.9f, -11.7f), SlideEnd = new Vector3(-62.6f, 58.5f, 25.75f);

    // On the Sink bowl (top 34, middle -40, 8), going round from +x: the waterway's mouth at 24 degrees and its
    // set-down at 75 (both on the side of the ground end), the goo at 170 and 215, the step to the spire at 275, the
    // sink stream arriving at 318.
    /// <summary>The sink stream (the first water of the climb): leaves Rest 2's top towards the bowl, ends over the bowl.</summary>
    private static readonly Vector3 SinkHead = new Vector3(-20.4f, 43.3f, -9.7f), SinkEnd = new Vector3(-37.4f, 35f, 5.65f);
    /// <summary>The ground waterway (World/Water/SpringWaterway, on the Sink bowl): where its rising strand sets the player
    /// down on the bowl, where its falling strand leaves the bowl, and its ground end outside the petal labyrinth (x, z).</summary>
    private static readonly Vector3 WaterwaySetDown = new Vector3(-38.96f, 35.1f, 11.86f), WaterwayMouth = new Vector3(-35.43f, 34.9f, 10.03f);
    private static readonly Vector2 WaterwayFoot = new Vector2(-18f, 18f);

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
            // The spire is meant to grow harder hop by hop: its ladder is listed.
            else if (name.StartsWith("Spire") || f.name.StartsWith("Spire")) log.Add("hop " + text);
        }
        foreach (Piece p in pieces.Where(q => q.from != null)) Hop(Get(p.from), p.top, p.r * (p.kind == Kind.Dome ? 1f : 0.85f), p.name, p.gate);
        Hop(Get("Tower top step"), Get("Rest 1").top, 5.2f, "Rest 1", false);
        Hop(Get("Outer d"), Get("Rest 1").top, 5.2f, "Rest 1", false);
        Hop(Get("Spire ledge 6"), Get("Rest 3").top, 4.7f, "Rest 3", false);
        SkyIslands islands = Islands();
        if (islands != null && islands.stones.Length > 0) Hop(Get("Rim g"), islands.AltarPoint, islands.radii[islands.radii.Length - 1] * 0.85f, "altar", false);

        // The water: each stream's ends over their stones, the waterway's places on the Sink bowl.
        Piece rest2 = Get("Rest 2"), bowl = Get("Sink bowl"), rest3 = Get("Rest 3"), spring = Get("Spring");
        void Over(string what, Vector3 p, Piece stone, float within)
        {
            float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(stone.top.x, stone.top.z));
            if (d > within || p.y < stone.top.y + 0.3f) log.Add("!! " + what + " is not over " + stone.name + " (" + d.ToString("0.0") + " m from its middle, " + (p.y - stone.top.y).ToString("0.0") + " m above)");
        }
        Over("slide head", SlideHead, rest3, rest3.r * 0.85f);
        Over("slide end", SlideEnd, spring, spring.r * 0.85f);
        Over("sink stream head", SinkHead, rest2, rest2.r * 0.85f);
        Over("sink stream end", SinkEnd, bowl, bowl.r * 0.85f);
        Over("waterway set-down", WaterwaySetDown, bowl, bowl.r * 0.75f);
        Over("waterway mouth", WaterwayMouth, bowl, bowl.r * 0.9f);
        // The stream's end, the set-down and the mouth each take or leave the player: apart, so none is entered by chance.
        var places = new[] { ("sink stream end", SinkEnd), ("waterway set-down", WaterwaySetDown), ("waterway mouth", WaterwayMouth) };
        for (int i = 0; i < places.Length; i++)
            for (int j = i + 1; j < places.Length; j++)
            {
                float apart = Vector3.Distance(places[i].Item2, places[j].Item2);
                if (apart < 3.5f) log.Add("!! " + places[i].Item1 + " and " + places[j].Item1 + " are only " + apart.ToString("0.0") + " m apart");
            }
        Vector3 pool = RegionWater.FallSpring;
        Over("spring pool", pool + Vector3.up * 0.4f, spring, spring.r * 0.6f);
        if (Vector2.Distance(new Vector2(SlideEnd.x, SlideEnd.z), new Vector2(pool.x, pool.z)) < 2.8f) log.Add("!! slide end is in the spring pool (the Sky Fall would take the player at once)");
        float ground = WorldMapTerrain.Height(WaterwayFoot.x, WaterwayFoot.y);
        log.Add("waterway foot " + WaterwayFoot + ", ground about " + ground.ToString("0.0") + ", " + Vector2.Distance(WaterwayFoot, new Vector2(pool.x, pool.z)).ToString("0") + " m from the clearing's middle (labyrinth rings reach about 38 m)");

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
        float Eye(float x, float z) => WorldMapTerrain.Height(x, z) + 1.7f;
        var shots = new (string name, Vector3 from, Vector3 look)[]
        {
            ("01_start", new Vector3(58f, 9f, 18f), new Vector3(30f, 20f, -25f)),
            ("02_dome_from_rest1", new Vector3(34f, 30f, -33f), new Vector3(0f, 37f, -24f)),
            ("03_sink_from_rest2", new Vector3(-13f, 46f, -11f), new Vector3(-40f, 36f, 6f)),
            ("04_spire_from_bowl", new Vector3(-37f, 37f, 13f), new Vector3(-53f, 50f, -16f)),
            ("05_slide_from_rest3", new Vector3(-52f, 61.5f, -20f), new Vector3(-61f, 57f, 28f)),
            ("06_rim_from_rest4", new Vector3(-65f, 79.5f, 42f), new Vector3(-80f, 86f, 86f)),
            ("07_overview_south", new Vector3(-30f, 70f, -150f), new Vector3(-35f, 45f, 20f)),
            ("08_overview_west", new Vector3(-220f, 75f, 60f), new Vector3(-70f, 60f, 40f)),
            ("09_overview_top", new Vector3(-30f, 260f, 30f), new Vector3(-30f, 40f, 31f)),
            ("10_ground_from_start", new Vector3(62f, Eye(62f, 12f), 12f), new Vector3(-25f, 48f, 5f)),
            ("11_ground_from_field", new Vector3(-20f, Eye(-20f, 70f), 70f), new Vector3(-50f, 55f, 10f)),
            ("12_ground_from_south", new Vector3(-15f, Eye(-15f, -75f), -75f), new Vector3(-40f, 55f, 20f)),
        };
        Shoot(shots, log);
    }

    // Close views of a few stones at standing height, to judge their growths.
    private static void Closeups(List<string> log)
    {
        if (pieces.Count == 0) Layout();
        var shots = new List<(string name, Vector3 from, Vector3 look)>();
        foreach (string n in new[] { "Fork", "Outer b", "Rest 2", "Sink bowl", "Rest 3", "Spring", "Rest 4", "Rim a", "Rim c", "Rim e" })
        {
            Piece p = Get(n);
            Vector3 dir = new Vector3(0.8f, 0f, -0.6f);
            shots.Add(("close_" + n.Replace(' ', '_'), p.top + dir * (p.r + 4f) + Vector3.up * 2.2f, p.top + Vector3.up * 0.4f));
        }
        // The upper spire from outside: the two bubble crossings (ledges 3 to 6) below Rest 3.
        shots.Add(("close_Spire_upper", new Vector3(-66f, 61f, -42f), new Vector3(-55f, 53.5f, -19f)));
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
