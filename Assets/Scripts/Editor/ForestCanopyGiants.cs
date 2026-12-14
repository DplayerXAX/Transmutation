using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Lays out tall oyster trees between and around the main forest's trees so the grove reads taller and denser, and
/// bakes the layout as Resources/ForestCanopyGiants.prefab (scaled instances of the standalone oyster tree prefabs),
/// which ForestCanopyBoot adds at Play. The existing trees, their vines and the scene are read, never changed.
/// Run from the menu or by writing Temp/ForestGiants.request with Scene_World open. Stills: ArtCaptures/ForestGiants.
/// </summary>
[InitializeOnLoad]
public static class ForestCanopyGiants
{
    private const string Request = "Temp/ForestGiants.request", Status = "Temp/ForestGiants.status";
    private const string PrefabPath = "Assets/Resources/" + ForestCanopyBoot.PrefabName + ".prefab";
    private const string Trees = "Assets/Prefabs/WorldDecor/OysterTrees/", Captures = "ArtCaptures/ForestGiants";
    private const int Seed = 1213, Wanted = 110;
    private const float NearestMin = 4f, NearestMax = 11f, Apart = 9f, Reach = 120f;

    static ForestCanopyGiants() { EditorApplication.update += Poll; }

    private static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        File.Delete(Request);
        try { File.WriteAllText(Status, Run()); }
        catch (System.Exception error) { File.WriteAllText(Status, "error: " + error); }
    }

    [MenuItem("Tools/Capstone/World Map/Bake Tall Canopy Trees (Scene_World open, scene not saved)")]
    private static void Menu() { Debug.Log("Forest canopy giants: " + Run()); }

    /// <summary>Batch: opens Scene_World once, bakes the cave decor and the tall trees, writes Logs/SceneBakes.txt.</summary>
    public static void BatchBoth()
    {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        string result = "cave decor: " + Safe(TutorialCaveDecor.Run) + "\nforest: " + Safe(Run);
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/SceneBakes.txt", result);
        Debug.Log(result);
    }

    private static string Safe(System.Func<string> run)
    {
        try { return run(); } catch (System.Exception error) { return "error: " + error; }
    }

    public static string Run()
    {
        Scene scene = SceneManager.GetActiveScene();
        Transform forest = null;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (t.name.StartsWith(ForestCanopyBoot.ForestRoot, System.StringComparison.Ordinal)) forest = t;
        if (forest == null) return "refused: no '" + ForestCanopyBoot.ForestRoot + "' in " + scene.name;

        // Every existing tree foot: the main forest's trees and any standalone oyster tree in the scene.
        var feet = new List<Vector3>();
        var mainFeet = new List<Vector3>();
        int inForest = 0;
        foreach (LODGroup group in Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            bool main = group.transform.IsChildOf(forest);
            if (!main && group.GetComponent<OysterTreePlatforms>() == null) continue;
            feet.Add(group.transform.position);
            if (main) { inForest++; mainFeet.Add(group.transform.position); }
        }
        if (inForest < 50) return "refused: only " + inForest + " trees found under the forest root";
        Bounds grove = new Bounds(mainFeet[0], Vector3.zero);
        Vector3 centre = Vector3.zero;
        foreach (Vector3 foot in mainFeet) { grove.Encapsulate(foot); centre += foot; }
        centre /= mainFeet.Count;
        // The grove's heart: the tree with the most neighbours within 45 m. The tall trees go round it and round the
        // tutorial exit, where the forest is first seen, not thinly over every forest on the map.
        int most = -1;
        for (int i = 0; i < mainFeet.Count; i += 3)
        {
            int near = 0;
            foreach (Vector3 foot in mainFeet) if (new Vector2(foot.x - mainFeet[i].x, foot.z - mainFeet[i].z).sqrMagnitude < 45f * 45f) near++;
            if (near > most) { most = near; centre = mainFeet[i]; }
        }

        Vector3 exit = new Vector3(-134f, 0f, -97f);
        var random = new System.Random(Seed);
        var placed = new List<(Vector3 at, float scale, bool giant, float yaw)>();
        int tries = 0, tooClose = 0, lonely = 0, blocked = 0;
        Physics.SyncTransforms();
        while (placed.Count < Wanted && tries < 40000)
        {
            tries++;
            var p = new Vector3(Mathf.Lerp(grove.min.x - 8f, grove.max.x + 8f, (float)random.NextDouble()), 0f,
                                Mathf.Lerp(grove.min.z - 8f, grove.max.z + 8f, (float)random.NextDouble()));
            if (new Vector2(p.x - centre.x, p.z - centre.z).magnitude > Reach && new Vector2(p.x - exit.x, p.z - exit.z).magnitude > Reach) continue;
            float nearest = float.MaxValue; int around = 0;
            float weight = 0f, height = 0f, low = float.MaxValue, high = float.MinValue;
            foreach (Vector3 foot in feet)
            {
                float d = new Vector2(foot.x - p.x, foot.z - p.z).magnitude;
                if (d < nearest) nearest = d;
                if (d < 26f) { float w = 1f / (d * d + 1f); weight += w; height += foot.y * w; low = Mathf.Min(low, foot.y); high = Mathf.Max(high, foot.y); }
            }
            foreach (Vector3 foot in mainFeet) if (new Vector2(foot.x - p.x, foot.z - p.z).sqrMagnitude < 26f * 26f) around++;
            if (nearest < NearestMin) { tooClose++; continue; }
            if (nearest > NearestMax || around < 6) { lonely++; continue; }
            if (high - low > 7f) { blocked++; continue; } // Neighbours on different levels (a ledge, an island): no safe ground height.
            if (new Vector2(p.x - exit.x, p.z - exit.z).magnitude < 16f) { blocked++; continue; }
            bool crowded = false;
            foreach (var other in placed) if (new Vector2(other.at.x - p.x, other.at.z - p.z).magnitude < Apart) { crowded = true; break; }
            if (crowded) continue;
            p.y = height / weight;
            // Anything solid where the trunk would stand (creatures, rocks, props; trees are already kept away).
            if (Physics.CheckCapsule(p + Vector3.up * 2.5f, p + Vector3.up * 14f, 1.4f, ~0, QueryTriggerInteraction.Ignore)) { blocked++; continue; }
            bool giant = random.NextDouble() < 0.3;
            float scale = giant ? Mathf.Lerp(1.3f, 1.8f, (float)random.NextDouble()) : Mathf.Lerp(1.7f, 2.8f, (float)random.NextDouble());
            placed.Add((p, scale, giant, (float)random.NextDouble() * 360f));
        }
        if (placed.Count == 0) return "refused: no room found (" + tries + " tries, " + tooClose + " too close, " + lonely + " outside the grove, " + blocked + " blocked)";

        GameObject tall = AssetDatabase.LoadAssetAtPath<GameObject>(Trees + "OysterTree_04_TallLayered.prefab");
        GameObject big = AssetDatabase.LoadAssetAtPath<GameObject>(Trees + "OysterTree_05_Giant.prefab");
        if (tall == null || big == null) return "refused: the standalone oyster tree prefabs are missing";
        var built = new GameObject(ForestCanopyBoot.ObjectName);
        float lowest = float.MaxValue, highest = 0f;
        foreach (var tree in placed)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(tree.giant ? big : tall, built.transform);
            // Sunk a little: the ground height is taken from the neighbouring trees' feet.
            instance.transform.SetPositionAndRotation(tree.at - Vector3.up * 1.2f * tree.scale, Quaternion.Euler(0f, tree.yaw, 0f));
            instance.transform.localScale = Vector3.one * tree.scale;
            // Canopy only: no solid cap layers (20 m and more overhead), so nothing is cooked at Play start and no bodies are added.
            foreach (OysterTreePlatforms platforms in instance.GetComponentsInChildren<OysterTreePlatforms>(true)) Object.DestroyImmediate(platforms);
            float top = 0f;
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, renderer.bounds.max.y - tree.at.y);
            lowest = Mathf.Min(lowest, top); highest = Mathf.Max(highest, top);
        }
        Directory.CreateDirectory("Assets/Resources");
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(built, PrefabPath);
        Object.DestroyImmediate(built);
        AssetDatabase.SaveAssets();

        var report = new StringBuilder();
        report.AppendLine("done: " + placed.Count + " tall trees among " + feet.Count + " existing (" + inForest + " in the main forest), tops " +
            lowest.ToString("F1") + " to " + highest.ToString("F1") + " m above their ground; " + tries + " tries, " + tooClose + " too close, " +
            lonely + " outside the grove, " + blocked + " blocked");
        report.AppendLine("grove centre " + centre.ToString("F0") + ", size " + grove.size.ToString("F0"));
        report.Append(Capture(prefab, centre, grove));
        return report.ToString();
    }

    private static string Capture(GameObject prefab, Vector3 centre, Bounds grove)
    {
        Directory.CreateDirectory(Captures);
        var shown = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        shown.hideFlags = HideFlags.HideAndDontSave;
        var cameraObject = new GameObject("forest capture camera") { hideFlags = HideFlags.HideAndDontSave };
        var camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 70f; camera.nearClipPlane = 0.2f; camera.farClipPlane = 900f; camera.enabled = false;
        var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        var picture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        float reach = Mathf.Max(grove.extents.x, grove.extents.z);
        var views = new (string name, Vector3 at, Vector3 look)[]
        {
            ("1_from_exit", new Vector3(-134f, centre.y + 3f, -97f), centre + Vector3.up * 8f),
            ("2_inside", centre + Vector3.up * 2f, centre + new Vector3(30f, 10f, 20f)),
            ("3_outside_south", centre + new Vector3(0f, 6f, -(reach + 45f)), centre + Vector3.up * 10f),
            ("4_above", centre + new Vector3(-(reach + 30f), 70f, -(reach + 30f)), centre),
        };
        try
        {
            for (int pass = 0; pass < 2; pass++)
            {
                shown.SetActive(pass == 1);
                foreach (var view in views)
                {
                    camera.transform.position = view.at;
                    camera.transform.rotation = Quaternion.LookRotation(view.look - view.at, Vector3.up);
                    camera.targetTexture = target;
                    camera.Render();
                    RenderTexture.active = target;
                    picture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); picture.Apply();
                    RenderTexture.active = null; camera.targetTexture = null;
                    File.WriteAllBytes(Captures + "/" + view.name + (pass == 0 ? "_before" : "_after") + ".png", picture.EncodeToPNG());
                }
            }
        }
        finally
        {
            Object.DestroyImmediate(cameraObject); Object.DestroyImmediate(shown);
            target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(picture);
        }
        return "stills: " + Captures + "\n";
    }
}
