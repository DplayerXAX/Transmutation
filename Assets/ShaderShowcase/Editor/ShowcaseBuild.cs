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
    private static readonly Vector3[] Pillars =
    {
        new Vector3(-9.5f, 1.1f, -9f), new Vector3(9.5f, 1.2f, -8f), new Vector3(13f, 1f, 5f), new Vector3(-13.8f, 0.9f, -1.5f), new Vector3(3f, 0.9f, 14f)
    };

    private static float Noise(Vector3 p) =>
        (Mathf.PerlinNoise(p.x + 31.7f, p.y + 11.3f) + Mathf.PerlinNoise(p.y + 57.1f, p.z + 73.9f) + Mathf.PerlinNoise(p.z + 91.3f, p.x + 17.7f)) / 1.5f - 1f;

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
        float out_ = Mathf.Max(0f, new Vector2(p.x, p.z).magnitude - 9f);
        float steps = Noise(new Vector3(p.x * 0.16f, 3f, p.z * 0.16f)) * 1.6f + out_ * 0.22f;
        // Terraces: flat treads with soft risers.
        float tread = Mathf.Floor(steps / 0.5f), rise = Mathf.Repeat(steps / 0.5f, 1f);
        float level = (tread + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, rise))) * 0.5f;
        d = SMax(d, level * 0.7f - p.y + Noise(p * 0.7f) * 0.15f, 0.8f);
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

        var director = new GameObject("Director").AddComponent<ShowcaseDirector>();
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
        var sc = camGo.AddComponent<ShowcaseCamera>();
        sc.director = director;
        sc.Place(0f);
        var volume = new GameObject("Post").AddComponent<Volume>();
        volume.transform.SetParent(root, false);
        volume.sharedProfile = profile;
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"Showcase built: {cave.vertexCount} cave vertices, floor {director.floorY:0.00}");
    }

    public static void BuildBatch() { Build(); Stills(); }
    public static void StillsBatch() { EditorSceneManager.OpenScene(ScenePath); Stills(); }
    public static void FilmBatch() { EditorSceneManager.OpenScene(ScenePath); Film(); }

    private static Texture2D Frame(float time, RenderTexture target, Texture2D into)
    {
        Camera cam = Camera.main;
        ShowcaseDirector.FixedTime = time;
        cam.targetTexture = target;
        cam.GetComponent<ShowcaseCamera>().Place(time);
        Object.FindFirstObjectByType<ShowcaseDirector>().At(time);
        Object.FindFirstObjectByType<Mirror>().Render(cam);
        cam.Render();
        cam.targetTexture = null;
        RenderTexture.active = target;
        into.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        into.Apply();
        RenderTexture.active = null;
        ShowcaseDirector.FixedTime = null;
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
                cam.GetComponent<ShowcaseCamera>().Place(t);
                Object.FindFirstObjectByType<ShowcaseDirector>().At(t);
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
            for (int i = 0; i < ShowcaseCamera.Length * 30; i++) encoder.AddFrame(Frame(i / 30f, rt, tex));
        Debug.Log("Showcase film written");
    }
}
