using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The ruins city in Scene_World's tower ruins (north of the crack): tall, eroded, leaning towers of an old
/// civilisation, with climbing routes between them. First build: the north-west trial district (2026-12-05).
/// Everything is saved in the scene as ordinary objects under its own group.
/// Request file, no menu: Temp/RuinsCity.request with Scene_World open, result in Temp/RuinsCity.status.
///   state, survey, build, check, capture, remove, save. Building again replaces the group (hand edits inside are lost).
/// Design: World/README.md, "Ruins city". Layout and checks are here, the building is in RuinsCity.Build.cs.
/// </summary>
[InitializeOnLoad]
public static partial class RuinsCity
{
    private const string Request = "Temp/RuinsCity.request", Status = "Temp/RuinsCity.status";
    private const string GroupName = "15 Ruins city — NW trial district (2026-12-05)";
    private const string MeshFolder = "Assets/Generated/WorldMap/RuinsCity";
    private const string Backup = "Backups/ruins-city-2026-12-05";
    private const string DecorOff = " [off: ruins city]";
    private static readonly Vector2 DistrictMin = new Vector2(-155f, 228f), DistrictMax = new Vector2(-42f, 285f);

    static RuinsCity() => EditorApplication.update += Poll;

    private static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
        string command = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        File.WriteAllText(Status, Run(SceneManager.GetActiveScene(), command));
    }

    private static string Run(Scene scene, string command)
    {
        var log = new List<string>();
        try
        {
            if (!scene.path.EndsWith("Scene_World.unity")) return "open Scene_World first";
            foreach (string c in command.Split(' '))
            {
                if (c == "state") log.Add("dirty " + scene.isDirty + ", group " + (Group(scene) != null));
                else if (c == "survey") Survey(scene, log);
                else if (c == "build") Build(scene, log);
                else if (c == "check") Check(scene, log);
                else if (c == "capture") Capture(log);
                else if (c == "remove") Remove(scene, log);
                else if (c == "save") { AssetDatabase.SaveAssets(); log.Add("saved " + EditorSceneManager.SaveScene(scene)); }
                else log.Add("unknown " + c);
            }
            return "OK " + command + "\n" + string.Join("\n", log);
        }
        catch (System.Exception e) { return "error " + command + "\n" + string.Join("\n", log) + "\n" + e; }
    }

    // ---------------- The layout (world metres) ----------------

    /// <summary>One tower: foot in x/z, height above its foot, radius at the foot, lean = where the crown sits
    /// sideways from the foot. Outer walls below glazeTop are smooth (bare hands slide). Hollow towers have a shaft
    /// from a door at the foot up to a window, with a hearth inside.</summary>
    private sealed class Tower
    {
        public string name; public Vector2 at; public float height, r; public Vector2 lean; public float glazeTop;
        public bool hollow; public float doorAngle, windowAngle, windowY; public int seed;
        /// <summary>Corbelled collars (height above the foot): a wide ring with a flat underside. Hands cannot hold a
        /// ceiling, so nobody climbs past one from below; its top is a ledge to land on.</summary>
        public float[] collars = new float[0];
        public float foot, drum; public float[] seams;   // set by Place
        public GameObject go;
    }

    private sealed class Slab
    {
        public string name, tower; public float y, angle, r, depth; public GameObject go; public Vector3 top;
    }

    private sealed class Wall
    {
        public string name; public Vector2 a, b; public float height; public float archAt = -1f;
    }

    private static readonly List<Tower> towers = new List<Tower>();
    private static readonly List<Slab> slabs = new List<Slab>();
    private static readonly List<Wall> walls = new List<Wall>();

    private static float Deg(float d) => d * Mathf.Deg2Rad;

    private static void Layout()
    {
        towers.Clear(); slabs.Clear(); walls.Clear();
        // Climbing costs goo (PlayerGooCoating: 20 s a blob, 30 s at most), so height is paid for in goo, and gaps
        // are crossed with something else. Collars (flat-bottomed rings) stop climbs from below.
        // Gate tower: no collar, seam ledges all the way up. The way in: goo waits at its foot and on its balcony.
        towers.Add(new Tower { name = "Gate tower", at = new Vector2(-62f, 264f), height = 38f, r = 5.2f, lean = new Vector2(1.5f, -1.5f), seed = 11 });
        // Hearth tower: hollow, with a collar low down (its height is set from the gate balcony in Build). Ways up:
        // fire on the hearth inside the door -> the draft carries you to the window; or a bubble from the gate
        // balcony onto the collar, then goo up the wall.
        towers.Add(new Tower { name = "Hearth tower", at = new Vector2(-90f, 256f), height = 56f, r = 6.4f, lean = new Vector2(-1.2f, -1.5f), glazeTop = 22f,
            hollow = true, doorAngle = Deg(-90f), windowAngle = Deg(16f), windowY = 28f, seed = 24 });
        // The leaning pair: two towers falling towards each other; their crowns almost meet (the summit). Collars
        // keep goo climbers off from the ground; the way in is the perch, across the gap from the hearth crown
        // (tentacle from the lintel, or a bubble from the crown flower).
        towers.Add(new Tower { name = "Leaning west", at = new Vector2(-128f, 250f), height = 63f, r = 5.8f, lean = new Vector2(10f, 3f), glazeTop = 34f, seed = 37,
            collars = new[] { 13f, 30f, 47f } });
        towers.Add(new Tower { name = "Leaning east", at = new Vector2(-108f, 266f), height = 48f, r = 5.6f, lean = new Vector2(-4f, -5f), glazeTop = 26f, seed = 41,
            collars = new[] { 14f, 31f } });
        // Skyline towers round the edge of the district: shorter, they shape the alleys.
        towers.Add(new Tower { name = "West stump", at = new Vector2(-140f, 242f), height = 33f, r = 5f, lean = new Vector2(-1f, 1f), seed = 53 });
        towers.Add(new Tower { name = "North finger", at = new Vector2(-50f, 266f), height = 46f, r = 4.6f, lean = new Vector2(2f, -2.5f), glazeTop = 17f, seed = 67,
            collars = new[] { 12f } });

        // Balconies and ledges (height above the tower's foot, direction in degrees from +x).
        slabs.Add(new Slab { name = "Gate balcony", tower = "Gate tower", y = 19f + 1.3f, angle = 196f, r = 3.4f, depth = 3.2f });
        slabs.Add(new Slab { name = "Hearth window sill", tower = "Hearth tower", y = 28f, angle = 16f, r = 3f, depth = 2.6f });
        slabs.Add(new Slab { name = "Hearth upper ledge", tower = "Hearth tower", y = 41f, angle = 90f, r = 2.4f, depth = 2.4f });
        slabs.Add(new Slab { name = "Pair perch", tower = "Leaning west", y = 59f, angle = 4f, r = 2.8f, depth = 3f });
        slabs.Add(new Slab { name = "Pair catch", tower = "Leaning west", y = 38f, angle = 20f, r = 3.4f, depth = 3.4f });
        slabs.Add(new Slab { name = "Stump top shelf", tower = "West stump", y = 24f, angle = 10f, r = 2.6f, depth = 2.4f });
        slabs.Add(new Slab { name = "Finger lookout", tower = "North finger", y = 33f, angle = -150f, r = 2.6f, depth = 2.6f });

        // Street walls between the tower feet, at the mountain's foot: an alley behind the towers and a walled
        // pocket (the fire) between the hearth tower, the north finger and the slope. Kept off the old placeholder
        // ruins (stubs at -73,249 and -73,264, a column at -112,249).
        walls.Add(new Wall { name = "Wall hearth-pair", a = new Vector2(-98f, 259f), b = new Vector2(-114f, 257f), height = 10f, archAt = 0.5f });
        walls.Add(new Wall { name = "Wall pocket front", a = new Vector2(-84f, 266f), b = new Vector2(-72f, 271f), height = 8.5f, archAt = 0.3f });
        walls.Add(new Wall { name = "Wall pocket side", a = new Vector2(-72f, 271f), b = new Vector2(-71f, 281f), height = 9f });
        walls.Add(new Wall { name = "Wall pair-stump", a = new Vector2(-134f, 247f), b = new Vector2(-138f, 245f), height = 9f });
        walls.Add(new Wall { name = "Wall gate spur", a = new Vector2(-57f, 269f), b = new Vector2(-54f, 271f), height = 8f });
    }

    private static Tower T(string name) => towers.First(t => t.name == name);
    private static Slab S(string name) => slabs.First(s => s.name == name);

    private static Transform Group(Scene scene) =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == GroupName);

    private static bool InDistrict(Vector3 p, float pad = 0f) =>
        p.x > DistrictMin.x - pad && p.x < DistrictMax.x + pad && p.z > DistrictMin.y - pad && p.z < DistrictMax.y + pad;

    // ---------------- Survey ----------------

    private static void Survey(Scene scene, List<string> log)
    {
        log.Add("ground (WorldMapTerrain.Height) x -160..20 step 6, z 300 down to 200 step 4");
        string head = "     ";
        for (float x = -160f; x <= 20f; x += 6f) head += x.ToString("0").PadLeft(4);
        log.Add(head);
        for (float z = 300f; z >= 200f; z -= 4f)
        {
            string row = z.ToString("0").PadLeft(4) + ":";
            for (float x = -160f; x <= 20f; x += 6f) row += WorldMapTerrain.Height(x, z).ToString("0").PadLeft(4);
            log.Add(row);
        }
        Transform group = Group(scene);
        var near = new Dictionary<string, int>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (group != null && r.transform.IsChildOf(group)) continue;
            if (!InDistrict(r.bounds.center, 4f) || r.GetComponentInParent<ProceduralWorld>() != null) continue;
            string key = Path(r.transform, 3) + (r.bounds.size.magnitude > 40f ? " [big " + r.bounds.size.ToString("0") + "]" : "");
            near[key] = near.TryGetValue(key, out int n) ? n + 1 : 1;
        }
        foreach (var kv in near.OrderByDescending(k => k.Value).Take(60)) log.Add("renderers " + kv.Value + " x " + kv.Key);
        // Each thing standing in the district (grouped at depth 4), with its bounds.
        var things = new Dictionary<string, Bounds>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if ((group != null && r.transform.IsChildOf(group)) || r.GetComponentInParent<ProceduralWorld>() != null || r is ParticleSystemRenderer) continue;
            if (!InDistrict(r.bounds.center, 4f) || r.bounds.size.magnitude > 60f) continue;
            string key = Path(r.transform, 4);
            if (things.TryGetValue(key, out Bounds b0)) { b0.Encapsulate(r.bounds); things[key] = b0; } else things[key] = r.bounds;
        }
        foreach (var kv in things.OrderBy(k => k.Value.center.x)) log.Add("thing " + kv.Value.center.ToString("0") + " size " + kv.Value.size.ToString("0") + "  " + kv.Key);
        foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c => c.name == "Ruin collider" && InDistrict(c.bounds.center)))
            log.Add("placeholder ruin collider at " + c.bounds.center.ToString("0") + " size " + c.bounds.size.ToString("0"));
        foreach (GravityWell w in Object.FindObjectsByType<GravityWell>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            log.Add("gravity water " + w.name + " " + w.transform.position.ToString("0"));
    }

    private static string Path(Transform t, int depth)
    {
        var names = new List<string>();
        for (Transform x = t; x != null; x = x.parent) names.Insert(0, x.name);
        return string.Join(" / ", names.Take(depth));
    }

    // ---------------- Check ----------------

    private static void Check(Scene scene, List<string> log)
    {
        Transform group = Group(scene);
        if (group == null) { log.Add("not built"); return; }
        if (towers.Count == 0 || towers.Any(t => t.go == null)) Relink(group);
        foreach (Tower t in towers)
        {
            Vector3 crown = Crown(t);
            log.Add(t.name + ": foot " + t.foot.ToString("0.0") + ", crown " + crown.ToString("0.0") + ", glaze to " + (t.foot + t.glazeTop).ToString("0"));
        }
        // The gates: the open distance between the two standing surfaces, and the rise.
        void Gap(string label, Vector3 from, float fromR, Vector3 to, float toR)
        {
            float flat = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(to.x, to.z)) - fromR - toR;
            log.Add(label + ": open " + flat.ToString("0.0") + " m, rise " + (to.y - from.y).ToString("0.0") + " m" + (flat < 4.7f && to.y - from.y < 3.4f ? "  !! jumpable" : ""));
        }
        Tower hearth = T("Hearth tower"), west = T("Leaning west"), east = T("Leaning east"), gate = T("Gate tower"), finger = T("North finger");
        Gap("Gate B: hearth crown > pair perch", Crown(hearth), RadiusAt(hearth, hearth.height) * 0.9f, S("Pair perch").top, S("Pair perch").r * 0.85f);
        Gap("Summit: west crown > east crown", Crown(west), RadiusAt(west, west.height) * 0.9f, Crown(east), RadiusAt(east, east.height) * 0.9f);
        Gap("No shortcut: gate crown > hearth sill", Crown(gate), RadiusAt(gate, gate.height) * 0.9f, S("Hearth window sill").top, S("Hearth window sill").r * 0.85f);
        Gap("No shortcut: gate balcony > hearth sill", S("Gate balcony").top, S("Gate balcony").r * 0.85f, S("Hearth window sill").top, S("Hearth window sill").r * 0.85f);
        Gap("No shortcut: finger lookout > east tower", S("Finger lookout").top, S("Finger lookout").r * 0.85f,
            Spine(east, finger.foot + 33f - east.foot), RadiusAt(east, finger.foot + 33f - east.foot));
        Gap("No shortcut: hearth crown > east tower", Crown(hearth), RadiusAt(hearth, hearth.height) * 0.9f,
            Spine(east, Crown(hearth).y - east.foot), RadiusAt(east, Crown(hearth).y - east.foot));

        // Other things standing inside the district's solid pieces.
        int hits = 0;
        foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c.transform.IsChildOf(group) || c.isTrigger || c.GetComponentInParent<ProceduralWorld>() != null || !InDistrict(c.bounds.center, 10f)) continue;
            string what = Hits(group, c.bounds, 0.5f);
            if (what != null && hits++ < 40) log.Add("touches: " + what + " / " + Path(c.transform, 4) + " " + c.bounds.center.ToString("0"));
        }
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r.transform.IsChildOf(group) || r.GetComponentInParent<ProceduralWorld>() != null || r.GetComponent<Collider>() != null || !InDistrict(r.bounds.center, 10f) || r.bounds.size.magnitude > 60f) continue;
            string what = Hits(group, r.bounds, 0.5f);
            if (what != null && hits++ < 40) log.Add("touches (no collider): " + what + " / " + Path(r.transform, 4) + " " + r.bounds.center.ToString("0"));
        }
        foreach (GravityWell w in Object.FindObjectsByType<GravityWell>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (Tower t in towers)
            {
                float d = Vector2.Distance(new Vector2(w.transform.position.x, w.transform.position.z), t.at);
                if (d < t.r + 18f) log.Add("water near " + t.name + ": " + w.name + " " + d.ToString("0") + " m");
            }
        log.Add("touching others: " + hits);
    }

    /// <summary>Name of the district piece a bounds box runs into (towers by their real radius), or null.</summary>
    private static string Hits(Transform group, Bounds b, float pad)
    {
        foreach (Tower t in towers)
        {
            float y = Mathf.Clamp(b.center.y - t.foot, 0f, t.height);
            if (b.max.y < t.foot - 1f || b.min.y > t.foot + t.height + 4f) continue;
            Vector3 axis = Spine(t, y);
            Vector3 near = b.ClosestPoint(new Vector3(axis.x, b.center.y, axis.z));
            float reach = RadiusAt(t, y) * 1.15f + (t.collars.Length > 0 || t.hollow ? CollarWidth : 0f) + pad;
            if (Vector2.Distance(new Vector2(near.x, near.z), new Vector2(axis.x, axis.z)) < reach) return t.name;
        }
        foreach (MeshCollider m in group.GetComponentsInChildren<MeshCollider>())
        {
            if (m.transform.parent != null && m.transform.parent.name.StartsWith("Ruin tower")) continue;
            Bounds grown = m.bounds; grown.Expand(pad * 2f);
            if (grown.Intersects(b)) return m.name;
        }
        return null;
    }

    // ---------------- Capture ----------------

    private static void Capture(List<string> log)
    {
        var shots = new (string name, Vector3 from, Vector3 look)[]
        {
            ("01_from_water_landing", new Vector3(-40f, 28f, 222f), new Vector3(-95f, 45f, 255f)),
            ("02_over_crack_from_south", new Vector3(-70f, 50f, 150f), new Vector3(-95f, 50f, 255f)),
            ("03_overview_high", new Vector3(-30f, 130f, 190f), new Vector3(-95f, 30f, 255f)),
            ("04_from_east", new Vector3(10f, 60f, 250f), new Vector3(-100f, 50f, 252f)),
            ("05_alley", new Vector3(-100f, 21f, 246f), new Vector3(-80f, 30f, 268f)),
            ("06_hearth_crown_to_pair", new Vector3(-84f, 78f, 252f), new Vector3(-120f, 72f, 251f)),
            ("07_summit_view", new Vector3(-110f, 92f, 259f), new Vector3(0f, 40f, 230f)),
        };
        Directory.CreateDirectory("ArtCaptures/RuinsCity");
        var go = new GameObject("Ruins city camera") { hideFlags = HideFlags.HideAndDontSave };
        var camera = go.AddComponent<Camera>();
        if (Camera.main != null) camera.CopyFrom(Camera.main);
        camera.nearClipPlane = 0.1f; camera.farClipPlane = 1500f; camera.fieldOfView = 64f;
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
                File.WriteAllBytes("ArtCaptures/RuinsCity/" + s.name + ".png", image.EncodeToPNG());
            }
            log.Add("captured " + shots.Length + " to ArtCaptures/RuinsCity");
        }
        finally
        {
            RenderTexture.active = null; camera.targetTexture = null;
            Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(image);
        }
    }

    // ---------------- Remove ----------------

    private static void Remove(Scene scene, List<string> log)
    {
        Transform group = Group(scene);
        if (group != null) Object.DestroyImmediate(group.gameObject);
        int back = 0;
        foreach (Transform t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t.name.EndsWith(DecorOff)).ToList())
        {
            t.name = t.name.Substring(0, t.name.Length - DecorOff.Length);
            t.gameObject.SetActive(true);
            back++;
        }
        log.Add("decor switched back on: " + back);
        if (AssetDatabase.IsValidFolder(MeshFolder))
            foreach (string f in Directory.GetFiles(MeshFolder, "*.asset")) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));
        EditorSceneManager.MarkSceneDirty(scene);
        log.Add("removed group " + (group != null) + " (materials kept)");
    }
}
