using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Request-file helper for Scene_World (no menu): write a command to Temp/Basin.request and the open editor runs it on
/// the open scene, reporting to Temp/Basin.status.
///   dump    - lists the mushroom basin group and the floating stones to Temp/Basin.dump.txt
///   basin   - amber fungal-forest restyle of the mushroom basin (see WorldBasinRestyle.Basin)
///   stones  - moves the floating-stone climb so it starts between the flower field and the basin
///   capture - renders review shots to ArtCaptures/WorldBasin
///   save    - saves the open scene
///   basin-restore / stones-restore - put the previous look / route back
/// </summary>
[InitializeOnLoad]
public static partial class WorldBasinRestyle
{
    private const string Request = "Temp/Basin.request", Status = "Temp/Basin.status";
    public const string BasinGroup = "06 Mushroom basin — Scene_FungalHollow (marcus)";

    static WorldBasinRestyle() => EditorApplication.update += Poll;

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
            foreach (string c in command.Split(' '))
            {
                if (c == "dump") Dump(scene, log);
                else if (c == "basin") Basin(scene, log);
                else if (c == "stones") Stones(scene, log);
                else if (c == "capture") Capture(scene, log);
                else if (c == "probe") Probe(scene, log);
                else if (c == "overlap") Overlap(scene, log);
                else if (c == "column") Column(scene, log);
                else if (c == "alien") Alien(scene, log);
                else if (c == "alien-restore") AlienRestore(scene, log);
                else if (c == "ground") GroundCheck(scene, log);
                else if (c == "bones") Bones(scene, log);
                else if (c == "basin-restore") BasinRestore(scene, log);
                else if (c == "stones-restore") StonesRestore(scene, log);
                else if (c == "save-copy") { AssetDatabase.SaveAssets(); log.Add("copy " + EditorSceneManager.SaveScene(scene, "Assets/Scenes/Scene_World_AlienCopy.unity", true)); }
                else if (c == "save") { AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); log.Add("saved"); }
                else log.Add("unknown " + c);
            }
            File.WriteAllText(Status, "OK " + command + "\n" + string.Join("\n", log));
        }
        catch (System.Exception e) { File.WriteAllText(Status, "error " + command + "\n" + string.Join("\n", log) + "\n" + e); }
    }

    internal static Transform Find(Scene scene, string name) =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == name);

    private static void Dump(Scene scene, List<string> log)
    {
        var sb = new StringBuilder();
        var group = Find(scene, BasinGroup);
        if (group == null) sb.AppendLine("no basin group");
        else Walk(group, 0, sb);
        var islands = Object.FindObjectsByType<SkyIslands>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (islands != null)
        {
            sb.AppendLine("SkyIslands " + islands.name + " stones " + islands.stones.Length);
            for (int i = 0; i < islands.stones.Length; i++)
                sb.AppendLine(i + " " + islands.stones[i].ToString("0.0") + " r" + islands.radii[i].ToString("0.0") + (islands.scenery[i] ? " deco" : ""));
        }
        File.WriteAllText("Temp/Basin.dump.txt", sb.ToString());
        log.Add("dumped");
    }

    private static void Walk(Transform t, int depth, StringBuilder sb)
    {
        var r = t.GetComponent<Renderer>();
        string mats = r != null ? " [" + string.Join(",", r.sharedMaterials.Select(m => m ? m.name + "/" + m.shader.name : "null")) + "]" : "";
        var comps = string.Join(",", t.GetComponents<Component>().Where(c => c != null && !(c is Transform) && !(c is MeshFilter) && !(c is Renderer)).Select(c => c.GetType().Name));
        sb.AppendLine(new string(' ', depth * 2) + t.name + (t.gameObject.activeSelf ? "" : " (off)") + " @" + t.position.ToString("0") +
            " s" + t.lossyScale.ToString("0.0") + " {" + comps + "}" + mats + " kids " + t.childCount);
        // Collapse long lists of siblings with the same name prefix.
        var seen = new Dictionary<string, int>();
        foreach (Transform c in t)
        {
            string key = new string(c.name.TakeWhile(ch => !char.IsDigit(ch) && ch != '(').ToArray());
            seen.TryGetValue(key, out int n); seen[key] = n + 1;
            if (n < 3 && depth < 4) Walk(c, depth + 1, sb);
            else if (n == 3) sb.AppendLine(new string(' ', (depth + 1) * 2) + "... more " + key);
        }
    }
}
