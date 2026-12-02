using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Request-file helper for Scene_World (no menu, 2026-12-01): write a command to Temp/StreamFlora.request and the open
/// editor runs it on the open scene, reporting to Temp/StreamFlora.status.
///   dump      - lists what stands in the flower field (by group, name, material) to Temp/StreamFlora.dump.txt
///   flora     - replaces the glitch/time decor in the flower field with lily-family plants (StreamFloraPass.Flora)
///   capture   - review shots of the flower field and a test water ribbon to ArtCaptures/StreamFlora
///   save      - saves the open scene
/// </summary>
[InitializeOnLoad]
public static partial class StreamFloraPass
{
    private const string Request = "Temp/StreamFlora.request", Status = "Temp/StreamFlora.status";
    public static readonly Vector2 FieldCentre = new Vector2(-55f, 45f);
    public const float FieldRadius = 105f;

    static StreamFloraPass() => EditorApplication.update += Poll;

    private static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
        string command = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        var log = new List<string>();
        try
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.path.EndsWith("Scene_World.unity")) { File.WriteAllText(Status, "open Scene_World first"); return; }
            if (command.StartsWith("pick "))
            {
                // pick k in|out px py - renderers whose bounds the survey camera's ray at that pixel (960x540) crosses
                var a = command.Split(' ');
                Pick(scene, log, int.Parse(a[1]), a[2] == "out", float.Parse(a[3]), float.Parse(a[4]));
                File.WriteAllText(Status, "OK " + command + "\n" + string.Join("\n", log));
                return;
            }
            if (command.StartsWith("near "))
            {
                // near x z r - what renders there (instanced draws excluded)
                var a = command.Split(' ');
                Near(scene, log, float.Parse(a[1]), float.Parse(a[2]), float.Parse(a[3]));
                File.WriteAllText(Status, "OK " + command + "\n" + string.Join("\n", log));
                return;
            }
            foreach (string c in command.Split(' '))
            {
                if (c == "dump") Dump(scene, log);
                else if (c == "flora") Flora(scene, log);
                else if (c == "flora-restore") FloraRestore(scene, log);
                else if (c == "capture") Capture(scene, log, false);
                else if (c == "capture-water") Capture(scene, log, true);
                else if (c == "survey") Capture(scene, log, false, true);
                else if (c == "teeth") FieldTeeth(scene, log, false);
                else if (c == "teeth-off") FieldTeeth(scene, log, true);
                else if (c == "teeth-restore") FieldTeethRestore(scene, log);
                else if (c == "trees") FieldTrees(scene, log, false);
                else if (c == "trees-off") FieldTrees(scene, log, true);
                else if (c == "trees-restore") FieldTreesRestore(scene, log);
                else if (c == "save") { AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); log.Add("saved"); }
                else log.Add("unknown " + c);
            }
            File.WriteAllText(Status, "OK " + command + "\n" + string.Join("\n", log));
        }
        catch (System.Exception e) { File.WriteAllText(Status, "error " + command + "\n" + string.Join("\n", log) + "\n" + e); }
    }

    internal static bool InBasin(Vector3 p) => new Vector2(p.x - WorldMapTerrain.MushroomCentre.x, p.z - WorldMapTerrain.MushroomCentre.y).magnitude < 70f;
    internal static bool InField(Vector3 p) => new Vector2(p.x - FieldCentre.x, p.z - FieldCentre.y).magnitude < FieldRadius;

    private static string PathOf(Transform t, int depth)
    {
        var parts = new List<string>();
        for (Transform x = t; x != null; x = x.parent) parts.Insert(0, x.name);
        return string.Join(" / ", parts.Take(depth));
    }

    // Silk trees of the placeholder forest that stand inside the flower meadow: their porous white crowns read as bone
    // there (Daniel 2026-12-02). trees = list, trees-off = switch them off (marked with a suffix), trees-restore = back on.
    private const string TreeOffMark = " [off: in flower field]";
    private static float MeadowRim(Vector3 p) => new Vector2((p.x - MeadowCentre.x) / MeadowRadii.x, (p.z - MeadowCentre.y) / MeadowRadii.y).magnitude;

    private static void FieldTrees(Scene scene, List<string> log, bool off)
    {
        Transform forest = Find(scene, "02 Placeholder forest");
        if (forest == null) { log.Add("no forest group"); return; }
        int n = 0;
        foreach (Transform t in forest)
        {
            if (!t.name.StartsWith("Silk tree") || !t.gameObject.activeSelf) continue;
            float rim = MeadowRim(t.position);
            if (rim > 0.95f) continue;
            n++;
            log.Add(t.name + " @ " + t.position.ToString("F0") + " rim " + rim.ToString("F2"));
            if (off) { Undo.RecordObject(t.gameObject, "Field trees"); t.gameObject.SetActive(false); t.name += TreeOffMark; }
        }
        log.Add((off ? "switched off " : "found ") + n + " silk trees inside the meadow");
    }

    // Pale WorldDecor stone pieces (shards, obelisks, totems, cairns: MAT_Decor_Stone) standing on the ground inside the
    // meadow, e.g. Flame Canyon's "Rim — stone teeth": they read as bones among the lilies (Daniel 2026-12-02).
    // teeth = list, teeth-off = switch off (name marked), teeth-restore = back on.
    private const string TeethOffMark = " [off: bone-like in flower field]";
    private static readonly System.Text.RegularExpressions.Regex TeethName = new System.Text.RegularExpressions.Regex("Decor_(Shards|Obelisks|Totems|Cairns)");

    private static void FieldTeeth(Scene scene, List<string> log, bool off)
    {
        if (!LoadLilies(log)) return;
        // Meadow tiles (32 m squares of wildflowers; named by their centre).
        var tiles = Object.FindObjectsByType<FloraPatch>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Select(f => f.transform.position).ToList();
        var byGroup = new Dictionary<string, int>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(false))
            {
                Vector3 c = r.bounds.center;
                if (c.y > 45f || !TeethName.IsMatch(r.name)) continue;
                // In the meadow, or anywhere flowers grow round it (lilies within 12 m).
                if (MeadowRim(c) > 1.0f && LiliesNear(c.x, c.z, 12f).Count() < 3
                    && !tiles.Any(t => Mathf.Abs(c.x - t.x) < 17f && Mathf.Abs(c.z - t.z) < 17f)) continue;
                if (r.transform.parent != null && r.transform.parent.name.StartsWith("Sky Stone")) continue;
                if (r.GetComponentInParent<Transform>().name.Contains("Altar")) continue;
                string g = PathOf(r.transform.parent, 4);
                byGroup[g] = byGroup.TryGetValue(g, out int n) ? n + 1 : 1;
                if (off) { Undo.RecordObject(r.gameObject, "Field teeth"); r.gameObject.SetActive(false); r.name += TeethOffMark; }
            }
        foreach (var kv in byGroup) log.Add(kv.Value + "\t" + kv.Key);
        log.Add((off ? "switched off " : "found ") + byGroup.Values.Sum() + " stone pieces in the meadow");
    }

    private static void FieldTeethRestore(Scene scene, List<string> log)
    {
        int n = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith(TeethOffMark)) { t.name = t.name.Substring(0, t.name.Length - TeethOffMark.Length); t.gameObject.SetActive(true); n++; }
        log.Add("restored " + n);
    }

    private static void FieldTreesRestore(Scene scene, List<string> log)
    {
        Transform forest = Find(scene, "02 Placeholder forest");
        int n = 0;
        if (forest != null)
            foreach (Transform t in forest)
                if (t.name.EndsWith(TreeOffMark)) { t.name = t.name.Substring(0, t.name.Length - TreeOffMark.Length); t.gameObject.SetActive(true); n++; }
        log.Add("restored " + n);
    }

    private static void Pick(Scene scene, List<string> log, int k, bool outward, float px, float py)
    {
        LoadLilies(log);
        float ang = k / 8f * Mathf.PI * 2f;
        Vector2 at = MeadowCentre + new Vector2(Mathf.Cos(ang) * MeadowRadii.x, Mathf.Sin(ang) * MeadowRadii.y) * 0.55f;
        if (!LilyGround(at.x, at.y, out float gy, out _)) gy = WorldMapTerrain.Height(at.x, at.y);
        Vector3 eye = new Vector3(at.x, gy + 2.5f, at.y);
        Vector3 o = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (outward ? 1f : -1f);
        var rot = Quaternion.LookRotation((o * 20f + Vector3.down * 1.5f).normalized);
        float tan = Mathf.Tan(37.5f * Mathf.Deg2Rad);
        Vector3 local = new Vector3((px / 960f * 2f - 1f) * tan * 960f / 540f, (1f - py / 540f * 2f) * tan, 1f);
        var ray = new Ray(eye, rot * local.normalized);
        var hits = new List<(float d, string s)>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(false))
                if (r.bounds.IntersectRay(ray, out float d) && d < 400f)
                    hits.Add((d, d.ToString("F0") + " m  " + PathOf(r.transform, 5) + " | " + string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name)) + " @ " + r.bounds.center.ToString("F0")));
        foreach (var h in hits.OrderBy(h => h.d).Take(15)) log.Add(h.s);
    }

    private static void Near(Scene scene, List<string> log, float x, float z, float r)
    {
        var kinds = new Dictionary<string, int>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Renderer rd in root.GetComponentsInChildren<Renderer>(false))
            {
                Vector3 c = rd.bounds.center;
                if (new Vector2(c.x - x, c.z - z).magnitude > r) continue;
                var mf = rd.GetComponent<MeshFilter>();
                string mesh = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : rd.GetType().Name;
                string k = PathOf(rd.transform, 4) + " | " + mesh + " | " + string.Join(",", rd.sharedMaterials.Where(m => m != null).Select(m => m.name)) + " | y " + c.y.ToString("F0");
                kinds[k] = kinds.TryGetValue(k, out int n) ? n + 1 : 1;
            }
        foreach (var kv in kinds.OrderByDescending(k => k.Value).Take(40)) log.Add(kv.Value + "\t" + kv.Key);
        foreach (var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (b == null || b.GetComponent<Renderer>() != null) continue;
            Vector3 c = b.transform.position;
            if (new Vector2(c.x - x, c.z - z).magnitude > r) continue;
            string t = b.GetType().Name;
            if (t.Contains("Flora") || t.Contains("Lily") || t.Contains("Field") || t.Contains("Decor") || t.Contains("Grove") || t.Contains("Instanc"))
                log.Add("script " + t + " on " + PathOf(b.transform, 5));
        }
    }

    private static void Dump(Scene scene, List<string> log)
    {
        var groups = new Dictionary<string, int>();
        var kinds = new Dictionary<string, int>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!InField(r.bounds.center)) continue;
                string g = PathOf(r.transform, 3);
                groups[g] = groups.TryGetValue(g, out int n) ? n + 1 : 1;
                string name = System.Text.RegularExpressions.Regex.Replace(r.name, @"[\s_]*\(?\d+\)?$", "");
                string mats = string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name));
                string k = PathOf(r.transform, 2) + " | " + name + " | " + mats + (r.gameObject.activeInHierarchy ? "" : " (off)");
                kinds[k] = kinds.TryGetValue(k, out int m2) ? m2 + 1 : 1;
            }
        var sb = new StringBuilder("BONE-LIKE (name, mesh, material or path)\n");
        var boneRx = new System.Text.RegularExpressions.Regex("bone|rib|skull|skelet|verteb|spine|fossil|tusk|horn|ossu|marrow", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var boneKinds = new Dictionary<string, int>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                bool field = InField(r.bounds.center);
                if (!field && !InBasin(r.bounds.center)) continue;
                string mats = string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name));
                var mf = r.GetComponent<MeshFilter>();
                string mesh = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "";
                if (!boneRx.IsMatch(r.name + " " + mats + " " + mesh + " " + PathOf(r.transform, 4))) continue;
                string k = (field ? "FIELD " : "BASIN ") + PathOf(r.transform, 4) + " | " + mesh + " | " + mats + (r.gameObject.activeInHierarchy ? "" : " (off)");
                boneKinds[k] = boneKinds.TryGetValue(k, out int bn) ? bn + 1 : 1;
            }
        foreach (var kv in boneKinds.OrderBy(k => k.Key)) sb.AppendLine(kv.Value + "\t" + kv.Key);
        sb.AppendLine("BONE-NAMED OBJECTS (anywhere; world position, active)");
        var boneName = new System.Text.RegularExpressions.Regex(@"bone|skull|skelet|\bribs?\b|verteb|fossil|tusk|relic|carcass", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!boneName.IsMatch(t.name) || (t.parent != null && boneName.IsMatch(t.parent.name))) continue;
                Vector3 p = t.position;
                sb.AppendLine((InField(p) ? "FIELD " : InBasin(p) ? "BASIN " : "      ") + PathOf(t, 6) + "  @ " + p.ToString("F0") + " children " + t.childCount + (t.gameObject.activeInHierarchy ? "" : " (off)"));
            }
        sb.AppendLine("GROUPS");
        foreach (var kv in groups.OrderByDescending(k => k.Value)) sb.AppendLine(kv.Value + "\t" + kv.Key);
        sb.AppendLine("\nKINDS");
        foreach (var kv in kinds.OrderBy(k => k.Key)) sb.AppendLine(kv.Value + "\t" + kv.Key);
        File.WriteAllText("Temp/StreamFlora.dump.txt", sb.ToString());
        log.Add("dumped " + groups.Count + " groups, " + kinds.Count + " kinds");
    }
}
