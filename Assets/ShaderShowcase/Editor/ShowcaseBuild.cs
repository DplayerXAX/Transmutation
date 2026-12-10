using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds Scene_ShaderShowcase (cave mesh, materials, camera) and renders stills or the film from it.
/// Batch: -executeMethod ShowcaseBuild.BuildBatch / StillsBatch / FilmBatch. Overwrites only its own scene and assets.
/// </summary>
public static class ShowcaseBuild
{
    private const string Dir = "Assets/ShaderShowcase/Generated";
    public const string ScenePath = "Assets/Scenes/Scene_ShaderShowcase.unity";
    private const float LakeY = 11f;

    // x, radius, z
    private static Vector3[] Pillars => SandBed.Pillars;

    private static float Noise(Vector3 p) => SandBed.Noise(p);

    private static float SMax(float a, float b, float k)
    {
        float h = Mathf.Clamp01(0.5f + 0.5f * (a - b) / k);
        return Mathf.Lerp(b, a, h) + k * h * (1f - h);
    }

    // Positive in rock.
    private static float Rock(Vector3 p)
    {
        Vector3 q = p - new Vector3(0f, 5f, 0f);
        float shell = (new Vector3(q.x / 18f, q.y / 9.5f, q.z / 18f).magnitude - 1f) * 11f;
        float d = shell + Noise(p * 0.22f) * 1.7f + Noise(p * 0.6f) * 0.5f;
        // A sand bed (2026-12-10, Daniel: the ground should rise and fall like a dry garden, not be rugged): long
        // low swells, a little higher towards the walls, and a low mound round every pillar's foot. Before this
        // the floor was terraces with small bumps.
        float bed = SandBed.Bed(p.x, p.z);
        d = SMax(d, bed - p.y, 0.8f);
        foreach (Vector3 c in Pillars)
        {
            float r = c.y + Mathf.Pow(Mathf.Abs(p.y - 5.5f) / 5.5f, 2f) * 0.9f + Noise(p * 0.7f) * 0.35f;
            d = SMax(d, r - new Vector2(p.x - c.x, p.z - c.z).magnitude, 1f);
        }
        return d;
    }

    private static float FloorAt(float x, float z)
    {
        for (float y = 6f; y > -3f; y -= 0.05f) if (Rock(new Vector3(x, y, z)) > 0f) return y;
        return 0f;
    }

    // Surface nets: one vertex per cell the surface crosses.
    private static Mesh CaveMesh()
    {
        const float cell = 0.4f;
        var size = new Vector3Int(104, 46, 104);
        var origin = new Vector3(-20.8f, -2.2f, -20.8f);
        int nx = size.x + 1, ny = size.y + 1, nz = size.z + 1;
        var f = new float[nx * ny * nz];
        int S(int x, int y, int z) => x + nx * (y + ny * z);
        for (int z = 0; z < nz; z++)
        for (int y = 0; y < ny; y++)
        for (int x = 0; x < nx; x++) f[S(x, y, z)] = Rock(origin + new Vector3(x, y, z) * cell);
        var id = new int[f.Length];
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        for (int z = 0; z < size.z; z++)
        for (int y = 0; y < size.y; y++)
        for (int x = 0; x < size.x; x++)
        {
            Vector3 sum = Vector3.zero;
            int hits = 0;
            for (int e = 0; e < 12; e++)
            {
                int axis = e / 4, m = e % 4;
                var a = new Vector3Int();
                a[(axis + 1) % 3] = m & 1;
                a[(axis + 2) % 3] = m >> 1;
                Vector3Int b = a;
                b[axis] = 1;
                float fa = f[S(x + a.x, y + a.y, z + a.z)], fb = f[S(x + b.x, y + b.y, z + b.z)];
                if (fa > 0f == fb > 0f) continue;
                sum += Vector3.Lerp(a, b, fa / (fa - fb));
                hits++;
            }
            id[S(x, y, z)] = -1;
            if (hits == 0) continue;
            id[S(x, y, z)] = verts.Count;
            Vector3 p = origin + (new Vector3(x, y, z) + sum / hits) * cell;
            verts.Add(p);
            const float h = 0.15f;
            normals.Add(-new Vector3(Rock(p + Vector3.right * h) - Rock(p - Vector3.right * h), Rock(p + Vector3.up * h) - Rock(p - Vector3.up * h),
                Rock(p + Vector3.forward * h) - Rock(p - Vector3.forward * h)).normalized);
        }
        var tris = new List<int>();
        for (int z = 1; z < size.z; z++)
        for (int y = 1; y < size.y; y++)
        for (int x = 1; x < size.x; x++)
        for (int axis = 0; axis < 3; axis++)
        {
            var c = new Vector3Int(x, y, z);
            Vector3Int n = c, u = Vector3Int.zero, v = Vector3Int.zero;
            n[axis]++;
            u[(axis + 1) % 3] = 1;
            v[(axis + 2) % 3] = 1;
            if (f[S(c.x, c.y, c.z)] > 0f == f[S(n.x, n.y, n.z)] > 0f) continue;
            int a = id[S(c.x, c.y, c.z)], b = id[S(c.x - u.x, c.y - u.y, c.z - u.z)],
                d = id[S(c.x - v.x, c.y - v.y, c.z - v.z)], e = id[S(c.x - u.x - v.x, c.y - u.y - v.y, c.z - u.z - v.z)];
            if (a < 0 || b < 0 || d < 0 || e < 0) continue;
            // Wound to agree with the normals.
            Vector3 face = Vector3.Cross(verts[b] - verts[a], verts[d] - verts[a]);
            if (Vector3.Dot(face, normals[a] + normals[e]) > 0f) tris.AddRange(new[] { a, b, d, b, e, d });
            else tris.AddRange(new[] { a, d, b, b, d, e });
        }
        var mesh = new Mesh { name = "ShowcaseCave", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static T Save<T>(T asset, string name) where T : Object
    {
        string path = Dir + "/" + name;
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static GameObject Piece(string name, Mesh mesh, Material mat, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    public static void Build()
    {
        Directory.CreateDirectory(Dir);
        AssetDatabase.Refresh();
        Material Mat(string n) => Save(new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/ShaderShowcase/Shaders/" + n + ".shader")), "MAT_" + n + ".mat");
        Material rock = Mat("Rock"), lake = Mat("Lake"), water = Mat("Water"), beadMat = Mat("Bead"), lensMat = Mat("Lens");
        Mesh cave = Save(CaveMesh(), "ShowcaseCave.asset");
        VolumeProfile profile = Save(ScriptableObject.CreateInstance<VolumeProfile>(), "ShowcaseVolume.asset");
        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.value = 0.95f; bloom.intensity.value = 0.45f; bloom.scatter.value = 0.65f;


        profile.Add<Tonemapping>(true).mode.value = TonemappingMode.None;
        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.value = 0.22f;
        foreach (VolumeComponent c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
        EditorUtility.SetDirty(profile);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.fog = false;
        Transform root = new GameObject("Shader showcase").transform;
        Piece("Cave", cave, rock, root);
        GameObject quad = Piece("Ceiling lake (black mirror)", Resources.GetBuiltinResource<Mesh>("Quad.fbx"), lake, root);
        quad.transform.position = new Vector3(0f, LakeY, 0f);
        quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        quad.transform.localScale = Vector3.one * 40f;
        quad.layer = 4;
        quad.AddComponent<Mirror>();
        GameObject box = Piece("Water (one ray-marched field)", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), water, root);
        box.transform.position = new Vector3(0.5f, LakeY * 0.5f, 0.5f);
        box.transform.localScale = new Vector3(24f, LakeY, 24f);

        var director = new GameObject("Director").AddComponent<WaterDirector>();
        director.transform.SetParent(root, false);
        director.lakeY = LakeY;
        director.lensMaterial = lensMat;
        director.floorY = FloorAt(-5.5f, -2.5f);
        director.beadColors = new[] { new Color(1f, 0.3f, 0.22f), new Color(0.15f, 0.85f, 1f), new Color(1f, 0.72f, 0.12f), new Color(0.6f, 0.3f, 1f), new Color(0.3f, 1f, 0.5f) };
        director.beadBodies = new Transform[5];
        for (int i = 0; i < 5; i++)
        {
            GameObject b = Piece("Bead of light " + (i + 1), Resources.GetBuiltinResource<Mesh>("Sphere.fbx"), beadMat, root);
            b.transform.localScale = Vector3.one * 0.3f;
            director.beadBodies[i] = b.transform;
        }
        var camGo = new GameObject("Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.fieldOfView = 68f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 80f;
        var data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.requiresDepthTexture = true;
        data.requiresColorTexture = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var sc = camGo.AddComponent<FilmCamera>();
        sc.director = director;
        sc.Place(0f);
        var volume = new GameObject("Post").AddComponent<Volume>();
        volume.transform.SetParent(root, false);
        volume.sharedProfile = profile;
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"Showcase built: {cave.vertexCount} cave vertices, floor {director.floorY:0.00}");
    }

    /// <summary>
    /// Rebuilds the cave's mesh from Rock() into the mesh asset that is already there, so the scene keeps pointing
    /// at it and is not touched. For a change to the cave's shape only.
    /// </summary>
    public static void CaveBatch()
    {
        Mesh kept = AssetDatabase.LoadAssetAtPath<Mesh>(Dir + "/ShowcaseCave.asset");
        if (kept == null) { Debug.LogError("Showcase cave: no mesh asset to rebuild; run Build."); return; }
        Mesh fresh = CaveMesh();
        kept.Clear();
        kept.indexFormat = fresh.indexFormat;
        kept.SetVertices(fresh.vertices);
        kept.SetNormals(fresh.normals);
        kept.SetTriangles(fresh.triangles, 0);
        kept.RecalculateBounds();
        EditorUtility.SetDirty(kept);
        AssetDatabase.SaveAssets();
        Debug.Log($"Showcase cave rebuilt in place: {kept.vertexCount} vertices, floor at the lights' ground point {FloorAt(-5.5f, -2.5f):0.00}, " +
                  $"at the middle {FloorAt(0f, 0f):0.00}, by the wall {FloorAt(12f, 0f):0.00}");
    }

    public static void CaveAndLookStillsBatch() { CaveBatch(); LookStillsBatch(); }

    private const string PlayerPath = "Assets/Prefabs/Player/PlayerObjects.prefab";

    /// <summary>
    /// Puts the game's player into the showcase scene (asked for on 2026-12-10): a collider for the cave on the
    /// ground layer, the player prefab (switched off, so the film is unchanged) and WalkMode, which switches
    /// between the two with Enter. Running it again replaces what it added before.
    /// </summary>
    [MenuItem("Tools/Capstone/Shader Showcase/Add Player (walk mode)")]
    public static void AddPlayer()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("Showcase player: leave Play mode first."); return; }
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath);
        }
        var film = Object.FindFirstObjectByType<FilmCamera>(FindObjectsInactive.Include);
        GameObject rootObject = GameObject.Find("Shader showcase");
        Transform cave = rootObject != null ? rootObject.transform.Find("Cave") : null;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
        if (film == null || cave == null || prefab == null)
        {
            Debug.LogError($"Showcase player: nothing added (film camera {film != null}, cave {cave != null}, player prefab {prefab != null}).");
            return;
        }

        // What an earlier run added.
        foreach (WalkMode old in Object.FindObjectsByType<WalkMode>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (old.player != null) Object.DestroyImmediate(old.player);
            if (old.creatures != null) Object.DestroyImmediate(old.creatures);
            Object.DestroyImmediate(old.gameObject);
        }
        Transform oldCollider = cave.Find("Cave collider");
        if (oldCollider != null) Object.DestroyImmediate(oldCollider.gameObject);

        // The sand's ridges stand 0.05 to 0.25 m above the cave mesh, so the ground is taken a little higher.
        var ground = new GameObject("Cave collider") { layer = 7 };
        ground.transform.SetParent(cave, false);
        ground.transform.localPosition = new Vector3(0f, 0.15f, 0f);
        ground.AddComponent<MeshCollider>().sharedMesh = cave.GetComponent<MeshFilter>().sharedMesh;

        var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        Vector3 at = new Vector3(2f, FloorAt(2f, 7f) + 1.75f, 7f);
        player.transform.position = at;
        player.SetActive(false);

        var walk = new GameObject("Walk mode").AddComponent<WalkMode>();
        walk.transform.SetParent(rootObject.transform, false);
        walk.player = player;
        walk.filmCamera = film.gameObject;

        // Riding the water: the player is carried along the beads' path (WaterRider).
        walk.gameObject.AddComponent<WaterRider>().director = film.director;

        // Creatures, there only while walking (WalkMode switches them with the player). CreatureGlow sends
        // their glow to the rock shader. What the Light Ecology scene gives its player is added here too.
        var controller = player.GetComponentInChildren<SmoothFirstPersonController>(true);
        if (controller != null && controller.GetComponent<PlayerCreatureStats>() == null) controller.gameObject.AddComponent<PlayerCreatureStats>();
        if (controller != null && controller.GetComponent<PlayerLuminosityVisuals>() == null) controller.gameObject.AddComponent<PlayerLuminosityVisuals>();
        var creatures = new GameObject("Light creatures (walk mode)");
        creatures.transform.SetParent(rootObject.transform, false);
        new GameObject("Interaction Prompts").AddComponent<InteractionPromptHUD>().transform.SetParent(creatures.transform, false);
        int placed = 0;
        void Place(string name, float x, float up, float z)
        {
            var creaturePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Creatures/" + name + ".prefab");
            if (creaturePrefab == null) { Debug.LogError("Showcase player: no prefab " + name); return; }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(creaturePrefab, scene);
            instance.transform.SetParent(creatures.transform, false);
            instance.transform.position = new Vector3(x, FloorAt(x, z) + 0.15f + up, z);
            placed++;
        }
        Place("LightEcology/LightMoth", -1f, 1f, 3.5f);
        // A Tentacle Creature in place of the second moth (asked for on 2026-12-10); it walks on the cave collider.
        Place("TentacleCreature", 1.5f, 1f, 3f);
        Place("LightEcology/AfterglowPod", 0f, 0.4f, 4.5f);
        Place("LightEcology/FlashBloom", 3.5f, 0.45f, 5.5f);
        creatures.AddComponent<CreatureGlow>();
        creatures.SetActive(false);
        walk.creatures = creatures;

        Physics.SyncTransforms();
        bool onGround = Physics.Raycast(at, Vector3.down, out RaycastHit hit, 6f, 1 << 7, QueryTriggerInteraction.Ignore);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"Showcase player added at {at}; ground under it: {(onGround ? hit.point.y.ToString("0.00") : "none found")}; light creatures placed: {placed}.");
    }

    public static void AddPlayerBatch() { EditorSceneManager.OpenScene(ScenePath); AddPlayer(); }
    public static void AddPlayerAndLookStillsBatch() { AddPlayerBatch(); LookStillsBatch(); }

    public static void BuildBatch() { Build(); Stills(); }
    public static void StillsBatch() { EditorSceneManager.OpenScene(ScenePath); Stills(); }
    public static void FilmBatch() { EditorSceneManager.OpenScene(ScenePath); Film(); }

    /// <summary>
    /// Stills of the look the scene has now (same moments as Stills, whose files in ArtCaptures/ShaderShowcase hold
    /// the first look and are left alone), then whatever the rock shader's compile reported. They go into a folder
    /// under ArtCaptures/ShaderShowcase named by "-stills name" on the command line ("look" without it), so one
    /// round of changes can be compared with the one before.
    /// </summary>
    public static void LookStillsBatch()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int at = System.Array.IndexOf(args, "-stills");
        string folder = "ArtCaptures/ShaderShowcase/" + (at >= 0 && at + 1 < args.Length ? args[at + 1] : "look");
        EditorSceneManager.OpenScene(ScenePath);
        Directory.CreateDirectory(folder);
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var tex = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
        for (int i = 0; i < 8; i++)
        {
            Frame(2.5f + i * 5f, rt, tex);
            File.WriteAllBytes($"{folder}/still_{i}.png", tex.EncodeToPNG());
        }
        // The anamorphic rings with their viewpoint pinned (the director's ringEyeTime, 7.5 s): from that place,
        // then the same moment from two other places, where they fall apart.
        WaterDirector painter = Object.FindFirstObjectByType<WaterDirector>();
        bool pinned = painter.ringEyePinned;
        painter.ringEyePinned = true;
        if (painter.anamorphicRings)
        {
        Frame(7.5f, rt, tex);
        File.WriteAllBytes($"{folder}/pinned_from_the_viewpoint.png", tex.EncodeToPNG());
        Frame(7.5f, rt, tex, new Vector3(-10f, 4.5f, 5f), new Vector3(1f, 1.2f, 0f));
        File.WriteAllBytes($"{folder}/pinned_from_the_side.png", tex.EncodeToPNG());
        Frame(7.5f, rt, tex, new Vector3(7f, 8.5f, -3f), new Vector3(0f, 0.5f, 3f));
        File.WriteAllBytes($"{folder}/pinned_from_above.png", tex.EncodeToPNG());
        }
        painter.ringEyePinned = pinned;
        // The same two places as the rings are set (lying on the sand, or with the viewpoint going with the camera).
        Frame(7.5f, rt, tex, new Vector3(-10f, 4.5f, 5f), new Vector3(1f, 1.2f, 0f));
        File.WriteAllBytes($"{folder}/rings_from_the_side.png", tex.EncodeToPNG());
        Frame(7.5f, rt, tex, new Vector3(7f, 8.5f, -3f), new Vector3(0f, 0.5f, 3f));
        File.WriteAllBytes($"{folder}/rings_from_above.png", tex.EncodeToPNG());
        // The sand's ridges from half a meter above the floor, looking across them.
        Frame(7.5f, rt, tex, new Vector3(-1.5f, 0.55f, 5.5f), new Vector3(-6f, 0.05f, 2.5f));
        File.WriteAllBytes($"{folder}/ridges_low.png", tex.EncodeToPNG());
        Frame(7.5f, rt, tex, new Vector3(2f, 0.9f, 6f), new Vector3(1.5f, 0f, 0f));
        File.WriteAllBytes($"{folder}/ridges_low_2.png", tex.EncodeToPNG());
        // The film hardly looks at the ceiling lake: three views of it from the floor, a wave on its way out.
        for (int i = 0; i < 3; i++)
        {
            Frame(1.5f + i * 1.2f, rt, tex, i < 2 ? new Vector3(9f, 9f, -8.5f) : new Vector3(-9f, 1.5f, 8f), new Vector3(-1.5f, 11f, 0f));
            File.WriteAllBytes($"{folder}/lake_{i}.png", tex.EncodeToPNG());
        }
        // What the real waves cost: the same frames with the waves only light, then as they are set.
        WaterDirector director = Object.FindFirstObjectByType<WaterDirector>();
        float relief = director.waveRelief;
        director.waveRelief = 0f;
        Debug.Log("Showcase speed, waves only light:");
        Speed();
        director.waveRelief = relief;
        Debug.Log($"Showcase speed, wave relief {relief}:");
        Speed();
        Shader rock = Shader.Find("shader lab/final/cave rock");
        var messages = ShaderUtil.GetShaderMessages(rock);
        foreach (var m in messages) Debug.Log($"Showcase rock shader {m.severity}: {m.message} (line {m.line})");
        Debug.Log($"Showcase stills written to {folder}, rock shader messages: {messages.Length}, has errors: {ShaderUtil.ShaderHasError(rock)}");
    }

    private static Texture2D Frame(float time, RenderTexture target, Texture2D into, Vector3? eye = null, Vector3 lookAt = default)
    {
        Camera cam = Camera.main;
        WaterDirector.FixedTime = time;
        cam.targetTexture = target;
        cam.GetComponent<FilmCamera>().Place(time);
        if (eye.HasValue) cam.transform.SetPositionAndRotation(eye.Value, Quaternion.LookRotation(lookAt - eye.Value));
        Object.FindFirstObjectByType<WaterDirector>().At(time);
        Object.FindFirstObjectByType<Mirror>().Render(cam);
        cam.Render();
        cam.targetTexture = null;
        RenderTexture.active = target;
        into.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        into.Apply();
        RenderTexture.active = null;
        WaterDirector.FixedTime = null;
        return into;
    }

    public static void Stills()
    {
        Directory.CreateDirectory("ArtCaptures/ShaderShowcase");
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var tex = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
        Speed();
        for (int i = 0; i < 8; i++)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Frame(2.5f + i * 5f, rt, tex);
            Debug.Log($"Showcase still {i}: {clock.ElapsedMilliseconds} ms with readback");
            File.WriteAllBytes($"ArtCaptures/ShaderShowcase/still_{i}.png", tex.EncodeToPNG());
        }
    }

    // Rough cost of a 1080p frame: several renders, then one wait for the GPU.
    private static void Speed()
    {
        Camera cam = Camera.main;
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        GameObject water = GameObject.Find("Water (one ray-marched field)"), cave = GameObject.Find("Cave"), lake = GameObject.Find("Ceiling lake (black mirror)");
        for (int test = 0; test < 5; test++)
        {
            int count = 16;
            water.SetActive(test != 2 && test != 4); lake.GetComponent<Renderer>().enabled = test < 3; cave.SetActive(test != 4);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < count; i++)
            {
                float t = i * 40f / count;
                cam.targetTexture = rt;
                cam.GetComponent<FilmCamera>().Place(t);
                Object.FindFirstObjectByType<WaterDirector>().At(t);
                if (test < 3) Object.FindFirstObjectByType<Mirror>().Render(cam);
                cam.Render();
            }
            RenderTexture.active = rt;
            pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            RenderTexture.active = null;
            cam.targetTexture = null;
            Debug.Log($"Showcase still speed {test} (0 warm, 1 all, 2 no water, 3 no mirror, 4 empty): {clock.Elapsed.TotalMilliseconds / count:0.0} ms a frame at 1080p ({SystemInfo.graphicsDeviceName})");
        }
        water.SetActive(true); cave.SetActive(true); lake.GetComponent<Renderer>().enabled = true;
    }

    // One full loop of the film, 1920 x 1080, 30 frames a second.
    [MenuItem("Tools/Capstone/Shader Showcase/Render Film (MP4)")]
    public static void Film()
    {
        Directory.CreateDirectory("ArtCaptures/ShaderShowcase");
        var attributes = new VideoTrackAttributes
        {
            frameRate = new MediaRational(30), width = 1920, height = 1080, includeAlpha = false, bitRateMode = VideoBitrateMode.High
        };
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var tex = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
        using (var encoder = new MediaEncoder("ArtCaptures/ShaderShowcase/ShaderShowcase.mp4", attributes))
            for (int i = 0; i < FilmCamera.Length * 30; i++) encoder.AddFrame(Frame(i / 30f, rt, tex));
        Debug.Log("Showcase film written");
    }

    /// <summary>
    /// Short clips of the look the scene has now, 1920 x 1080 at 30 frames a second, into
    /// ArtCaptures/ShaderShowcase/clips: clip_film.mp4 along the film path and clip_lake.mp4 looking at the ceiling
    /// lake. Batch mode: "-clipStart seconds" (7.5 without it) and "-clipSeconds seconds" (0.5) choose the stretch
    /// of the film. The film itself (ShaderShowcase.mp4) is left alone.
    /// </summary>
    public static void ClipBatch()
    {
        EditorSceneManager.OpenScene(ScenePath);
        float start = Argument("-clipStart", 7.5f), seconds = Argument("-clipSeconds", 0.5f);
        Directory.CreateDirectory("ArtCaptures/ShaderShowcase/clips");
        Clip("ArtCaptures/ShaderShowcase/clips/clip_film.mp4", start, seconds, null, default);
        // The same moment from just above the floor, looking across the sand's ridges.
        Clip("ArtCaptures/ShaderShowcase/clips/clip_low.mp4", start, seconds, new Vector3(2f, 0.9f, 6f), new Vector3(1.5f, 0f, 0f));
        Debug.Log($"Showcase clips written: {seconds} s from {start} s");
    }

    private static float Argument(string name, float fallback)
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int at = System.Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length && float.TryParse(args[at + 1], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float value) ? value : fallback;
    }

    private static void Clip(string path, float start, float seconds, Vector3? eye, Vector3 lookAt)
    {
        var attributes = new VideoTrackAttributes
        {
            frameRate = new MediaRational(30), width = 1920, height = 1080, includeAlpha = false, bitRateMode = VideoBitrateMode.High
        };
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var tex = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
        using (var encoder = new MediaEncoder(path, attributes))
            for (int i = 0; i < Mathf.Max(1, Mathf.RoundToInt(seconds * 30f)); i++) encoder.AddFrame(Frame(start + i / 30f, rt, tex, eye, lookAt));
    }
}
