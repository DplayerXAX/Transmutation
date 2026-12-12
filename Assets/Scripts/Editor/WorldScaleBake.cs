using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Saves the scale decor into Scene_World (2026-12-06; Daniel: "these should all be placed in advance, not loaded when
/// the time comes"). Batch only, in the isolated copy:
///   Unity -batchmode -projectPath D:/unity/CapstoneTeams_ClimbTest -executeMethod WorldScaleBake.Run
/// 1. Plays Scene_World until WorldScaleDecor has built (giants, ridge walls, landforms, seams, large, medium).
/// 2. Saves every mesh as a sub-asset of one asset per group and every material as a .mat, in
///    Assets/Generated/WorldMap/ScaleDecor, marks the component baked and saves it all as "World Scale Decor.prefab".
/// 3. Back in edit mode, puts the prefab into Scene_World (replacing an earlier baked copy) and saves the scene.
/// A baked WorldScaleDecor builds nothing in Play (only the medium clumps' distance hiding runs), and with it in the
/// scene no runtime copy is made. To change the decor: change the builder code, delete the baked object from the scene
/// (or set it inactive) and run this again.
/// Log: Logs/WorldScaleBake.txt.
/// </summary>
public static class WorldScaleBake
{
    private const string Scene = "Assets/Scenes/Scene_World.unity";
    private const string Dir = "Assets/Generated/WorldMap/ScaleDecor";
    private const string PrefabPath = Dir + "/World Scale Decor.prefab";
    private const string ObjectName = "World Scale Decor (baked)";
    private const string Phase = "WorldScaleBake.Phase";
    private const string LogPath = "Logs/WorldScaleBake.txt";
    private const string MovesPath = "Temp/WorldScaleBake_moves.txt";
    private static bool subscribed;
    private static double started = -1;

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (SessionState.GetInt(Phase, 0) != 0) Subscribe();
    }

    public static void Run()
    {
        File.WriteAllText(LogPath, "bake started " + System.DateTime.Now + "\n");
        EditorSettings.asyncShaderCompilation = false;
        EchoBat.AutoPlace = false;
        var scene = EditorSceneManager.OpenScene(Scene);
        // An earlier baked copy would stop the runtime builder from making a fresh one: take it out of the loaded scene.
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.GetComponent<WorldScaleDecor>() != null) { Log("removed earlier " + go.name); Object.DestroyImmediate(go); }
        // Not saved here: saving re-imports the scene, and an import while entering Play reloaded scripts mid-Play
        // (the world never finished). Play runs the scene as loaded; Place() reopens and saves it afterwards.
        SessionState.SetInt(Phase, 1);
        Subscribe();
        EditorApplication.EnterPlaymode();
    }

    private static void Subscribe()
    {
        if (subscribed) return;
        subscribed = true;
        EditorApplication.update += Tick;
    }

    private static void Log(string line) => File.AppendAllText(LogPath, line + "\n");

    private static void Tick()
    {
        int phase = SessionState.GetInt(Phase, 0);
        if (phase == 1)
        {
            if (!EditorApplication.isPlaying) return;
            if (started < 0) started = EditorApplication.timeSinceStartup;
            if (EditorApplication.timeSinceStartup - started > 900) { Log("TIMEOUT waiting for the build"); Quit(2); return; }
            if (!WorldScaleDecor.Built || WorldScaleDecor.Root == null) return;
            Log("built: " + WorldScaleDecor.Report);
            try { Save(WorldScaleDecor.Root.gameObject); }
            catch (System.Exception e) { Log("save failed: " + e); Quit(3); return; }
            SessionState.SetInt(Phase, 2);
            EditorApplication.ExitPlaymode();
            return;
        }
        if (phase == 2)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            try { Place(); }
            catch (System.Exception e) { Log("place failed: " + e); Quit(4); return; }
            Quit(0);
        }
    }

    private static void Save(GameObject root)
    {
        if (AssetDatabase.IsValidFolder(Dir)) AssetDatabase.DeleteAsset(Dir);
        Directory.CreateDirectory(Dir + "/Materials");
        AssetDatabase.Refresh();

        // Everything shows while saving (the clumps' distance hiding may have switched some off).
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true)) r.enabled = true;

        var savedMats = new HashSet<Material>();
        var usedNames = new HashSet<string>();
        int mats = 0;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null || savedMats.Contains(m) || AssetDatabase.Contains(m)) continue;
                savedMats.Add(m);
                string name = Safe(m.name);
                string unique = name;
                for (int k = 2; usedNames.Contains(unique); k++) unique = name + " " + k;
                usedNames.Add(unique);
                AssetDatabase.CreateAsset(m, Dir + "/Materials/" + unique + ".mat");
                mats++;
            }

        // One mesh asset per top-level group (Giants and Large stand straight under the root: "Pieces").
        var groupOf = new Dictionary<Mesh, string>();
        var seen = new HashSet<Mesh>();
        var perGroup = new Dictionary<string, List<Mesh>>();
        void Take(Mesh mesh, Transform t)
        {
            if (mesh == null || seen.Contains(mesh) || AssetDatabase.Contains(mesh)) return;
            seen.Add(mesh);
            Transform top = t;
            while (top.parent != null && top.parent != root.transform) top = top.parent;
            // Numbered pieces share a file ("Giant stalk 3" -> "Giant stalk").
            string group = top == t && t.parent == root.transform ? "Pieces" : Safe(top.name).TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ');
            if (!perGroup.TryGetValue(group, out var list)) perGroup[group] = list = new List<Mesh>();
            list.Add(mesh);
        }
        foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true)) Take(f.sharedMesh, f.transform);
        foreach (MeshCollider c in root.GetComponentsInChildren<MeshCollider>(true)) Take(c.sharedMesh, c.transform);
        // Meshes that are only drawn are stored quantised (about a third of the file size); collision meshes stay exact.
        var solid = new HashSet<Mesh>();
        foreach (MeshCollider c in root.GetComponentsInChildren<MeshCollider>(true)) if (c.sharedMesh != null) solid.Add(c.sharedMesh);
        long vertices = 0;
        foreach (var kv in perGroup)
        {
            string path = Dir + "/" + kv.Key + " meshes.asset";
            for (int i = 0; i < kv.Value.Count; i++)
            {
                Mesh mesh = kv.Value[i];
                vertices += mesh.vertexCount;
                if (!solid.Contains(mesh)) MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Medium);
                if (i == 0) AssetDatabase.CreateAsset(mesh, path);
                else AssetDatabase.AddObjectToAsset(mesh, path);
            }
            Log("meshes: " + kv.Key + " " + kv.Value.Count);
        }
        AssetDatabase.SaveAssets();

        // Objects the ridge walls lifted onto their flanks: the scene gets the same moves.
        var moves = new List<string>();
        foreach (var (target, delta) in WorldScaleDecor.Reseated)
            if (target != null && target.gameObject.scene == root.scene) moves.Add(PathOf(target) + "	" + F(delta.x) + "," + F(delta.y) + "," + F(delta.z));
        File.WriteAllLines(MovesPath, moves);
        Log("objects lifted onto the walls: " + moves.Count + " (of " + WorldScaleDecor.Reseated.Count + ")");

        var decor = root.GetComponent<WorldScaleDecor>();
        decor.MarkBaked();
        string keepName = root.name;
        root.name = ObjectName;
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool ok);
        root.name = keepName;
        AssetDatabase.SaveAssets();
        Log("saved " + mats + " materials, " + seen.Count + " meshes (" + (vertices / 1000) + "k vertices), prefab ok " + ok);
        if (!ok) throw new System.Exception("prefab not saved");
    }

    private static void Place()
    {
        var scene = EditorSceneManager.OpenScene(Scene);
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.GetComponent<WorldScaleDecor>() != null) Object.DestroyImmediate(go);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) throw new System.Exception("no prefab at " + PrefabPath);
        var placed = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        placed.name = ObjectName;
        int renderers = placed.GetComponentsInChildren<Renderer>(true).Length;
        int missing = 0;
        foreach (MeshFilter f in placed.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh == null) missing++;
        foreach (Renderer r in placed.GetComponentsInChildren<Renderer>(true)) if (r.sharedMaterial == null) missing++;
        int moved = 0, lost = 0;
        if (File.Exists(MovesPath))
            foreach (string line in File.ReadAllLines(MovesPath))
            {
                string[] parts = line.Split('	');
                string[] d = parts[1].Split(',');
                Transform t = Find(scene, parts[0]);
                if (t == null) { lost++; continue; }
                Undo.RecordObject(t, "Lift onto ridge");
                t.position += new Vector3(P(d[0]), P(d[1]), P(d[2]));
                moved++;
            }
        Log("scene objects lifted onto the walls: " + moved + ", not found in the saved scene (made at runtime): " + lost);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Log("placed in " + Scene + ": " + renderers + " renderers, " + missing + " missing meshes or materials, baked " +
            placed.GetComponent<WorldScaleDecor>().IsBaked);
    }

    // A path of (name, sibling index) steps from a scene root; roots are counted among roots of the same name.
    private static string PathOf(Transform t)
    {
        var steps = new List<string>();
        for (Transform x = t; x.parent != null; x = x.parent) steps.Insert(0, x.name + "#" + x.GetSiblingIndex());
        Transform rootT = t.root;
        int nth = 0;
        foreach (GameObject g in rootT.gameObject.scene.GetRootGameObjects())
        {
            if (g.transform == rootT) break;
            if (g.name == rootT.name) nth++;
        }
        steps.Insert(0, rootT.name + "#" + nth);
        return string.Join("/", steps);
    }

    private static Transform Find(UnityEngine.SceneManagement.Scene scene, string path)
    {
        string[] steps = path.Split('/');
        Transform cur = null;
        for (int i = 0; i < steps.Length; i++)
        {
            int hash = steps[i].LastIndexOf('#');
            string name = steps[i].Substring(0, hash);
            int index = int.Parse(steps[i].Substring(hash + 1));
            if (i == 0)
            {
                int nth = 0;
                foreach (GameObject g in scene.GetRootGameObjects())
                    if (g.name == name) { if (nth == index) { cur = g.transform; break; } nth++; }
                if (cur == null) return null;
                continue;
            }
            Transform next = index < cur.childCount && cur.GetChild(index).name == name ? cur.GetChild(index) : null;
            if (next == null)
                for (int k = 0; k < cur.childCount; k++) if (cur.GetChild(k).name == name) { next = cur.GetChild(k); break; }
            if (next == null) return null;
            cur = next;
        }
        return cur;
    }

    private static string F(float v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
    private static float P(string v) => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture);

    private static string Safe(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name.Replace("(Instance)", "").Trim();
    }

    private static void Quit(int code)
    {
        SessionState.SetInt(Phase, 0);
        Log("exit " + code);
        EditorApplication.Exit(code);
    }
}
