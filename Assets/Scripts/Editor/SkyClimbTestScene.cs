using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// A light scene for trying the sky climb (2026-12-07, Daniel: this computer is slow, tests must be as simple as
/// possible): Assets/Scenes/Scene_SkyClimbTest.unity. It holds copies of the climb (group "07b Sky climb level"), the
/// altar island with its bubble flowers, the climb's coils and hanging tentacles, the sun and the player, on a baked
/// copy of the ground and the crystal island (two small height meshes read from Scene_World's terrain by rays), and
/// the test rig (Dev/SkyClimbTestRig: jump keys, fall rescue). No generated world, no region systems; the Sky Fall and
/// the ground waterway build themselves from the baked ground (RegionWater.SkyFallOnlyScene, SpringWaterway).
/// Request file, no menu: Temp/SkyClimbTest.request, result in Temp/SkyClimbTest.status.
///   build - with Scene_World open and saved: makes the test scene again from it and leaves the test scene open.
///           Scene_World itself is not saved by this. Run it again after every SkyClimbLevel "build" (the copies share
///           the stone meshes, which a build replaces).
///   open  - opens the test scene.   world - opens Scene_World.   (Neither with unsaved edits in the open scene.)
///   play  - with the test scene open: enters Play, lets the rig ride the water stretch by itself, writes its report
///           and leaves Play.
/// </summary>
[InitializeOnLoad]
public static class SkyClimbTestScene
{
    private const string Request = "Temp/SkyClimbTest.request", Status = "Temp/SkyClimbTest.status", PlayKey = "SkyClimbTestPlay", BeganKey = "SkyClimbTestBegan";
    public const string ScenePath = "Assets/Scenes/Scene_SkyClimbTest.unity", WorldPath = "Assets/Scenes/Scene_World.unity";
    private const string MeshFolder = "Assets/Generated/WorldMap/SkyClimbTest", GroupName = "07b Sky climb level";

    static SkyClimbTestScene() => EditorApplication.update += Tick;

    private static void Tick()
    {
        if (SessionState.GetBool(PlayKey, false)) { PlayTick(); return; }
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
        string command = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        var log = new List<string>();
        string result;
        try { result = Run(command, log); }
        catch (System.Exception e) { result = "error " + e; }
        File.WriteAllText(Status, result + " " + command + "\n" + string.Join("\n", log));
    }

    // Several commands in one request run one after the other ("world build"), stopping at the first that is not OK.
    private static string Run(string commands, List<string> log)
    {
        string result = "unknown";
        foreach (string command in commands.Split(' '))
        {
            result = One(command, log);
            if (result != "OK") break;
        }
        return result;
    }

    private static string One(string command, List<string> log)
    {
        Scene scene = SceneManager.GetActiveScene();
        switch (command)
        {
            case "build": return Build(scene, log);
            case "open":
            case "world":
                if (scene.path == (command == "open" ? ScenePath : WorldPath)) return "OK";
                if (scene.path == (command == "open" ? ScenePath : WorldPath)) return "OK";
                if (scene.isDirty) return "unsaved edits in the open scene: not switching";
                string path = command == "open" ? ScenePath : WorldPath;
                if (!File.Exists(path)) return "no " + path;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                return "OK";
            case "play":
                if (scene.path != ScenePath) return "open the test scene first (open)";
                SessionState.SetBool(PlayKey, true);
                SessionState.SetFloat(BeganKey, (float)EditorApplication.timeSinceStartup);
                EditorApplication.EnterPlaymode();
                return "started";
            default: return "unknown";
        }
    }

    // ---------------- Play check ----------------

    private static void PlayTick()
    {
        double began = SessionState.GetFloat(BeganKey, 0f), now = EditorApplication.timeSinceStartup;
        SkyClimbTestRig rig = EditorApplication.isPlaying ? SkyClimbTestRig.Instance : null;
        if (now - began > 330.0) { Finish("TIMEOUT" + (rig == null ? " (no rig)" : rig.Checking ? " (still checking)" : "")); return; }
        if (rig == null) return;
        if (rig.Report != null) { Finish("OK play\n" + rig.Report); return; }
        if (!rig.Checking) rig.BeginSelfCheck();
    }

    private static void Finish(string text)
    {
        File.WriteAllText(Status, text);
        SessionState.SetBool(PlayKey, false);
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }

    // ---------------- Build ----------------

    private static string Build(Scene world, List<string> log)
    {
        if (world.path != WorldPath) return "open Scene_World first (world)";
        if (world.isDirty) return "unsaved edits in Scene_World: save or discard them first";
        GameObject[] roots = world.GetRootGameObjects();
        Transform group = roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == GroupName);
        SkyIslands islands = Object.FindObjectsByType<SkyIslands>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        ProceduralWorld terrain = Object.FindFirstObjectByType<ProceduralWorld>();
        var controller = Object.FindFirstObjectByType<SmoothFirstPersonController>(FindObjectsInactive.Include);
        if (group == null || islands == null || terrain == null || controller == null)
            return "missing: " + (group == null ? "climb group " : "") + (islands == null ? "SkyIslands " : "") + (terrain == null ? "ProceduralWorld " : "") + (controller == null ? "player" : "");

        // 1. The ground and the island, read from the terrain as it stands in the editor.
        if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/Generated/WorldMap", "SkyClimbTest");
        foreach (string f in Directory.GetFiles(MeshFolder, "*.asset")) AssetDatabase.DeleteAsset(f.Replace((char)92, '/'));
        // Stones built in the test scene alone (SkyClimbLevel there): the copy made now uses Scene_World's again.
        if (AssetDatabase.IsValidFolder(MeshFolder + "/Stones")) AssetDatabase.DeleteAsset(MeshFolder + "/Stones");
        // A scene that was only just opened has no terrain preview yet (the sculpt window builds it when it is open).
        // LayoutReady is no test for that: the saved layout makes it true while there is not one chunk.
        if (!terrain.LayoutReady || !terrain.GenerationComplete || terrain.GetComponentsInChildren<ProceduralWorldChunk>(true).Length == 0)
        {
            terrain.Generate(true);
            log.Add("built the terrain preview");
        }
        Physics.SyncTransforms();
        bool Own(Collider c) => c.transform.IsChildOf(group) || c.GetComponentInParent<SkyIslands>() != null;
        Material inner = null;
        Mesh ground = Ground(Own, log), island = Island(Own, ref inner, log);
        if (ground == null || island == null) return "the terrain gave no surface (is Scene_World's ground shown in the editor?)";
        AssetDatabase.CreateAsset(ground, MeshFolder + "/Baked ground.asset");
        AssetDatabase.CreateAsset(island, MeshFolder + "/Baked island.asset");
        var terrainFields = new SerializedObject(terrain);
        var surface = terrainFields.FindProperty("surfaceMaterial").objectReferenceValue as Material;
        if (inner == null) inner = terrainFields.FindProperty("innerMaterial").objectReferenceValue as Material;

        // 2. Copies of what the climb needs (prefab links and the references among them are kept).
        var sources = new List<GameObject> { group.gameObject, islands.gameObject, controller.transform.root.gameObject };
        sources.AddRange(roots.Where(g => g.name.StartsWith("Rewind Coil (Sky Stone")));
        sources.AddRange(Object.FindObjectsByType<WorldMapHangingTentacle>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(t => t.name.StartsWith("Hanging tentacle")).Select(t => t.gameObject));
        Light sunSource = RenderSettings.sun != null ? RenderSettings.sun : Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
        if (sunSource != null) sources.Add(sunSource.gameObject);
        foreach (string name in new[] { "WwiseGlobal", "InteractionPromptHUD" })
        {
            GameObject found = roots.FirstOrDefault(g => g.name == name);
            if (found != null) sources.Add(found);
        }
        sources = sources.Distinct().ToList();
        // The duplicates do not come back in the order asked for: each source carries a number in its name meanwhile.
        var names = sources.Select(s => s.name).ToList();
        for (int i = 0; i < sources.Count; i++) sources[i].name = "#copy" + i + "#";
        GameObject[] made = GameObjectUtility.DuplicateGameObjects(sources.ToArray());
        for (int i = 0; i < sources.Count; i++) sources[i].name = names[i];
        var copies = new GameObject[sources.Count];
        foreach (GameObject m in made)
        {
            var match = System.Text.RegularExpressions.Regex.Match(m.name, "^#copy([0-9]+)#");
            if (match.Success) copies[int.Parse(match.Groups[1].Value)] = m;
        }
        if (made.Length != sources.Count || copies.Any(c => c == null)) return "duplicating gave " + made.Length + " of " + sources.Count;

        // The look of the world scene, read before the new scene becomes the active one.
        Material skybox = RenderSettings.skybox;
        var ambientMode = RenderSettings.ambientMode;
        Color sky = RenderSettings.ambientSkyColor, equator = RenderSettings.ambientEquatorColor, low = RenderSettings.ambientGroundColor, fogColor = RenderSettings.fogColor;
        float ambient = RenderSettings.ambientIntensity, fogStart = RenderSettings.fogStartDistance, fogEnd = RenderSettings.fogEndDistance, fogDensity = RenderSettings.fogDensity;
        bool fog = RenderSettings.fog;
        FogMode fogMode = RenderSettings.fogMode;

        Scene test = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        for (int i = 0; i < copies.Length; i++)
        {
            copies[i].name = names[i];
            copies[i].transform.SetParent(null, true);
            SceneManager.MoveGameObjectToScene(copies[i], test);
        }
        SceneManager.SetActiveScene(test);
        RenderSettings.skybox = skybox; RenderSettings.ambientMode = ambientMode; RenderSettings.ambientIntensity = ambient;
        RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = equator; RenderSettings.ambientGroundColor = low;
        RenderSettings.fog = fog; RenderSettings.fogMode = fogMode; RenderSettings.fogColor = fogColor;
        RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd; RenderSettings.fogDensity = fogDensity;
        if (sunSource != null) RenderSettings.sun = copies[sources.IndexOf(sunSource.gameObject)].GetComponent<Light>();

        // 3. Fix-ups in the copies.
        Transform groupCopy = copies[0].transform;
        SkyIslands islandsCopy = copies[1].GetComponent<SkyIslands>();
        // The altar island is built by SkyIslands itself (never saved): the copied one goes, a fresh one is made.
        foreach (Transform t in islandsCopy.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name == "Sky Islands (built)").ToArray())
            if (t != null) Object.DestroyImmediate(t.gameObject);
        islandsCopy.Rebuild();
        Transform stones = groupCopy.Find("Stones");
        int hung = 0;
        foreach (GameObject copy in copies)
        {
            if (!copy.TryGetComponent(out WorldMapHangingTentacle tentacle)) continue;
            string host = tentacle.name.Substring(tentacle.name.IndexOf('—') + 2);
            Transform stone = stones != null ? stones.Find("Sky Climb — " + host) : null;
            tentacle.Stone = stone;
            tentacle.Islands = islandsCopy;
            if (stone != null) hung++; else log.Add("!! no stone for " + tentacle.name);
        }
        GameObject playerCopy = copies[2];
        var player = playerCopy.GetComponentInChildren<SmoothFirstPersonController>(true);
        Transform start = stones != null ? stones.Find("Sky Climb — Start") : null;
        if (player != null && start != null)
        {
            // The whole player rig (body, camera holder) moves together.
            playerCopy.transform.position += start.position + Vector3.up * 1.3f - player.transform.position;
        }

        // 4. The baked ground and island, and the rig.
        Transform baked = new GameObject("Baked terrain (from Scene_World, SkyClimbTestScene)").transform;
        SceneManager.MoveGameObjectToScene(baked.gameObject, test);
        Baked("Baked ground", ground, new[] { surface }, baked, terrain.gameObject.tag);
        Baked("Baked island", island, new[] { surface, inner != null ? inner : surface }, baked, terrain.gameObject.tag);
        var rig = new GameObject("Sky climb test rig");
        SceneManager.MoveGameObjectToScene(rig, test);
        rig.AddComponent<SkyClimbTestRig>();

        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(test, ScenePath)) return "could not save " + ScenePath;
        // Scene_World was only read (the copies were made in it, then moved out): it is closed without saving.
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        log.Add("copied " + copies.Length + " objects (" + hung + " hanging tentacles), ground " + ground.vertexCount + " vertices, island " + island.vertexCount + " vertices");
        return "OK";
    }

    private static void Baked(string name, Mesh mesh, Material[] materials, Transform parent, string tag)
    {
        var go = new GameObject(name) { layer = 7 };
        go.tag = tag;
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = materials;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
    }

    // ---------------- Reading the terrain ----------------

    private const int Layer = 1 << 7;
    private static readonly RaycastHit[] buffer = new RaycastHit[64];

    private static Vector2 IslandCentre => new Vector2(WorldMapTerrain.IslandOffset.x, WorldMapTerrain.IslandOffset.z);

    // The highest surface facing up in a column between two heights that is not one of the climb's own stones.
    private static bool Top(float x, float z, float from, float to, System.Func<Collider, bool> own, out RaycastHit best)
    {
        int n = Physics.RaycastNonAlloc(new Vector3(x, from, z), Vector3.down, buffer, from - to, Layer, QueryTriggerInteraction.Ignore);
        best = default;
        bool any = false;
        for (int i = 0; i < n; i++)
        {
            if (own(buffer[i].collider) || (any && buffer[i].point.y <= best.point.y)) continue;
            best = buffer[i]; any = true;
        }
        return any;
    }

    // The lowest surface facing down in a column between two heights (the island's underside).
    private static bool Under(float x, float z, float from, float to, System.Func<Collider, bool> own, out RaycastHit best)
    {
        int n = Physics.RaycastNonAlloc(new Vector3(x, from, z), Vector3.up, buffer, to - from, Layer, QueryTriggerInteraction.Ignore);
        best = default;
        bool any = false;
        for (int i = 0; i < n; i++)
        {
            if (own(buffer[i].collider) || (any && buffer[i].point.y >= best.point.y)) continue;
            best = buffer[i]; any = true;
        }
        return any;
    }

    // The ground under and round the climb: x -140..125, z -95..195, one sample every 2.5 m.
    private static Mesh Ground(System.Func<Collider, bool> own, List<string> log)
    {
        const float X0 = -140f, Z0 = -95f, Step = 2.5f;
        const int NX = 107, NZ = 117;
        var height = new float[NX, NZ];
        int found = 0;
        for (int i = 0; i < NX; i++)
            for (int j = 0; j < NZ; j++)
            {
                float x = X0 + i * Step, z = Z0 + j * Step;
                // Under the island the ray starts below it.
                bool underIsland = Vector2.Distance(new Vector2(x, z), IslandCentre) < WorldMapTerrain.IslandRadius + 14f;
                height[i, j] = Top(x, z, underIsland ? 40f : 70f, -30f, own, out RaycastHit hit) ? hit.point.y : float.NaN;
                if (!float.IsNaN(height[i, j])) found++;
            }
        log.Add("ground samples " + found + " of " + NX * NZ);
        if (found < NX * NZ / 4) return null;
        var mesh = new Mesh { name = "Baked ground", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        var v = new List<Vector3>();
        var index = new int[NX, NZ];
        for (int i = 0; i < NX; i++)
            for (int j = 0; j < NZ; j++)
            {
                index[i, j] = float.IsNaN(height[i, j]) ? -1 : v.Count;
                if (index[i, j] >= 0) v.Add(new Vector3(X0 + i * Step, height[i, j], Z0 + j * Step));
            }
        var t = new List<int>();
        for (int i = 0; i + 1 < NX; i++)
            for (int j = 0; j + 1 < NZ; j++)
            {
                int a = index[i, j], b = index[i + 1, j], c = index[i, j + 1], d = index[i + 1, j + 1];
                if (a < 0 || b < 0 || c < 0 || d < 0) continue;
                t.AddRange(new[] { a, c, b, b, c, d });
            }
        mesh.SetVertices(v);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // The crystal island: its top, its underside and a wall joining them at the edge. Submesh 0 = top, 1 = underside.
    private static Mesh Island(System.Func<Collider, bool> own, ref Material inner, List<string> log)
    {
        const float Step = 2f, Half = 104f;
        const int N = 105;
        Vector2 centre = IslandCentre;
        float x0 = centre.x - Half, z0 = centre.y - Half;
        var top = new float[N, N];
        var under = new float[N, N];
        int found = 0;
        for (int i = 0; i < N; i++)
            for (int j = 0; j < N; j++)
            {
                float x = x0 + i * Step, z = z0 + j * Step;
                top[i, j] = float.NaN; under[i, j] = float.NaN;
                // The island's top lies well above the ground (its foot is at about 45 m).
                if (!Top(x, z, 240f, 62f, own, out RaycastHit hit)) continue;
                top[i, j] = hit.point.y;
                found++;
                // The underside: the lowest face looking down above the ground (caves under the ground are not it).
                if (Under(x, z, WorldMapTerrain.Height(x, z) + 6f, hit.point.y - 1f, own, out RaycastHit below))
                {
                    under[i, j] = below.point.y;
                    if (inner == null)
                    {
                        var renderer = below.collider.GetComponent<MeshRenderer>();
                        if (renderer != null && renderer.sharedMaterials.Length > 1) inner = renderer.sharedMaterials[1];
                    }
                }
                else under[i, j] = hit.point.y - 12f;
            }
        log.Add("island samples " + found);
        if (found < 200) return null;
        var v = new List<Vector3>();
        var topIndex = new int[N, N];
        var underIndex = new int[N, N];
        for (int i = 0; i < N; i++)
            for (int j = 0; j < N; j++)
            {
                topIndex[i, j] = underIndex[i, j] = -1;
                if (float.IsNaN(top[i, j])) continue;
                topIndex[i, j] = v.Count;
                v.Add(new Vector3(x0 + i * Step, top[i, j], z0 + j * Step));
                underIndex[i, j] = v.Count;
                v.Add(new Vector3(x0 + i * Step, under[i, j], z0 + j * Step));
            }
        bool Cell(int i, int j) => i >= 0 && j >= 0 && i + 1 < N && j + 1 < N
            && topIndex[i, j] >= 0 && topIndex[i + 1, j] >= 0 && topIndex[i, j + 1] >= 0 && topIndex[i + 1, j + 1] >= 0;
        var up = new List<int>();
        var down = new List<int>();
        void Wall(int i0, int j0, int i1, int j1)   // from one corner to the next, seen from outside
        {
            int a = topIndex[i0, j0], b = topIndex[i1, j1], c = underIndex[i0, j0], d = underIndex[i1, j1];
            down.AddRange(new[] { a, b, c, b, d, c });
        }
        for (int i = 0; i + 1 < N; i++)
            for (int j = 0; j + 1 < N; j++)
            {
                if (!Cell(i, j)) continue;
                up.AddRange(new[] { topIndex[i, j], topIndex[i, j + 1], topIndex[i + 1, j], topIndex[i + 1, j], topIndex[i, j + 1], topIndex[i + 1, j + 1] });
                down.AddRange(new[] { underIndex[i, j], underIndex[i + 1, j], underIndex[i, j + 1], underIndex[i + 1, j], underIndex[i + 1, j + 1], underIndex[i, j + 1] });
                if (!Cell(i, j - 1)) Wall(i, j, i + 1, j);
                if (!Cell(i + 1, j)) Wall(i + 1, j, i + 1, j + 1);
                if (!Cell(i, j + 1)) Wall(i + 1, j + 1, i, j + 1);
                if (!Cell(i - 1, j)) Wall(i, j + 1, i, j);
            }
        var mesh = new Mesh { name = "Baked island", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, subMeshCount = 2 };
        mesh.SetVertices(v);
        mesh.SetTriangles(up, 0);
        mesh.SetTriangles(down, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
