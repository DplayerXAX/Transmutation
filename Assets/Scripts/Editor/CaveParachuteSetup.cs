using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Editor-only authoring for the Cave Parachute: bakes its Model into the prefab, adds a small school to the open scene.</summary>
public static class CaveParachuteSetup
{
    public const string PrefabPath = "Assets/Prefabs/Creatures/CaveParachute.prefab";

    [MenuItem("Tools/Creatures/Cave Parachute/Add Cave Parachute School To Open Scene")]
    public static void AddSchool() => AddSchoolAt(PlacementPoint() + Vector3.up * 2.5f, 5);

    public static GameObject AddSchoolAt(Vector3 centre, int count)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before editing the scene.");
        var root = new GameObject("Cave Parachute School");
        Undo.RegisterCreatedObjectUndo(root, "Add Cave Parachute School");
        root.transform.position = centre;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) throw new InvalidOperationException($"Missing prefab {PrefabPath}.");
        for (int i = 0; i < count; i++)
        {
            float angle = i / (float)count * Mathf.PI * 2f;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            go.name = $"Cave Parachute {i + 1}";
            go.transform.localPosition = new Vector3(Mathf.Cos(angle) * 1.4f, (i % 2) * 0.6f, Mathf.Sin(angle) * 1.4f);
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("Cave Parachute school added above the Scene view's centre. Save the scene to keep it.", root);
        return root;
    }

    private const string ModelPath = "Assets/Models/CaveParachute/CaveParachute_Model.asset";
    private const string MaterialFolder = "Assets/Materials/Creatures/CaveParachute";

    /// <summary>
    /// Saves the body as assets (mantle and still arms meshes, jelly / eye / pupil materials) and puts it in the
    /// prefab as a "Model" child, so the creature is visible and editable in the editor. At Play the creature
    /// animates this model and replaces only the still arms with live ones. Safe to run again (replaces the Model).
    /// </summary>
    [MenuItem("Tools/Creatures/Cave Parachute/Bake Model Into Prefab")]
    public static void BakeModel()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        Folder("Assets/Models/CaveParachute");
        Folder(MaterialFolder);
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var parachute = root.GetComponent<CaveParachute>();
            float size = parachute.BodySize;

            // Meshes: one asset holding the mantle and the still arms.
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(ModelPath) != null) AssetDatabase.DeleteAsset(ModelPath);
            Mesh mantleMesh = CaveParachute.MantleMesh(size);
            mantleMesh.name = "CaveParachute_Mantle";
            AssetDatabase.CreateAsset(mantleMesh, ModelPath);
            Mesh armsMesh = StillArmsMesh(size, parachute.ArmCount, parachute.FilamentCount);
            armsMesh.name = "CaveParachute_ArmsStill";
            AssetDatabase.AddObjectToAsset(armsMesh, mantleMesh);

            Material jelly = SaveMaterial("MAT_CaveParachute_Jelly", "Capstone/Cave/Parachute", CaveParachute.BodyTint, null);
            Material eye = SaveMaterial("MAT_CaveParachute_Eye", "Capstone/Cave/Glow", CaveParachute.EyeTint * 1.6f,
                m => { m.SetFloat("_Core", 0.9f); m.SetFloat("_Rim", 1.4f); });
            Material pupil = SaveMaterial("MAT_CaveParachute_Pupil", "Universal Render Pipeline/Unlit", new Color(0.02f, 0.01f, 0.02f), null);

            Transform old = root.transform.Find(CaveParachute.ModelName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var model = new GameObject(CaveParachute.ModelName).transform;
            model.SetParent(root.transform, false);
            Transform mantle = Renderer("Mantle", model, mantleMesh, jelly).transform;
            mantle.localPosition = new Vector3(0f, 0.18f * size, 0f);
            Mesh sphere = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            for (int side = -1; side <= 1; side += 2)
            {
                string label = side < 0 ? "Left" : "Right";
                Vector3 at = new Vector3(side * 0.048f, -0.035f, 0.045f) * size;
                Transform eyeBall = Renderer("Eye " + label, mantle, sphere, eye).transform;
                eyeBall.localPosition = at;
                eyeBall.localScale = Vector3.one * 0.05f * size;
                Transform pupilBall = Renderer("Pupil " + label, mantle, sphere, pupil).transform;
                pupilBall.localPosition = at + new Vector3(side * 0.006f, 0.002f, 0.017f) * size;
                pupilBall.localScale = Vector3.one * 0.026f * size;
            }
            Renderer(CaveParachute.StillArmsName, model, armsMesh, jelly);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Cave Parachute model baked into " + PrefabPath + " (" + ModelPath + ").");
    }

    private static GameObject Renderer(string name, Transform parent, Mesh mesh, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    private static Material SaveMaterial(string name, string shaderName, Color color, Action<Material> extra)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetColor("_Color", color);
        material.SetColor("_BaseColor", color);
        extra?.Invoke(material);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        Folder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    /// <summary>Arms and filaments hanging still from the skirt, each two crossed ribbons so it reads from any side.</summary>
    private static Mesh StillArmsMesh(float size, int arms, int filaments)
    {
        var verts = new System.Collections.Generic.List<Vector3>();
        var colors = new System.Collections.Generic.List<Color>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var tris = new System.Collections.Generic.List<int>();
        var rng = new System.Random(7);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        const int points = 10;
        int total = Mathf.Max(0, arms) + Mathf.Max(0, filaments);
        for (int i = 0; i < total; i++)
        {
            bool ribbon = i < arms;
            float angle = ribbon ? (i + R(-0.2f, 0.2f)) / Mathf.Max(1, arms) * Mathf.PI * 2f : R(0f, Mathf.PI * 2f);
            float radius = ribbon ? R(0.04f, 0.09f) : R(0.1f, 0.16f);
            Vector3 anchor = new Vector3(Mathf.Cos(angle) * radius, -0.2f, Mathf.Sin(angle) * radius) * size;
            float length = (ribbon ? R(0.8f, 1.5f) : R(1.1f, 2.2f)) * size;
            float width = (ribbon ? R(0.035f, 0.065f) : R(0.006f, 0.012f)) * size;
            float phase = R(0f, 10f), brightness = ribbon ? R(0.8f, 1.05f) : R(1.1f, 1.5f);
            for (int cross = 0; cross < 2; cross++)
            {
                Vector3 side = cross == 0 ? Vector3.right : Vector3.forward;
                int start = verts.Count;
                for (int p = 0; p < points; p++)
                {
                    float k = p / (points - 1f);
                    Vector3 sway = new Vector3(Mathf.Sin(phase + k * 3f), 0f, Mathf.Cos(phase * 1.3f + k * 2.5f)) * (0.06f * size * k);
                    Vector3 c = anchor + Vector3.down * (length * k) + sway;
                    float w = width * Mathf.Lerp(1f, 0.25f, k);
                    verts.Add(c - side * w);
                    verts.Add(c + side * w);
                    var tint = new Color(brightness, brightness, brightness, Mathf.Lerp(0.85f, 0.05f, k));
                    colors.Add(tint);
                    colors.Add(tint);
                    uvs.Add(new Vector2(0f, k));
                    uvs.Add(new Vector2(1f, k));
                    if (p == points - 1) continue;
                    int v = start + p * 2;
                    tris.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
                }
            }
        }
        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Runs CaveParachuteTestDriver in the open scene (needs a player); the report goes to the Console.</summary>
    [MenuItem("Tools/Creatures/Cave Parachute/Validate (Play Mode)")]
    public static void Validate()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode first.");
        CaveParachuteTestDriver.Run();
    }

    [MenuItem("Tools/Creatures/Cave Parachute/Validate (Play Mode)", true)]
    private static bool CanValidate() => Application.isPlaying;

    /// <summary>Under the Scene view's centre, on Ground if there is any.</summary>
    private static Vector3 PlacementPoint()
    {
        Vector3 pivot = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        return Physics.Raycast(pivot + Vector3.up * 200f, Vector3.down, out RaycastHit hit, 600f, 1 << 7, QueryTriggerInteraction.Ignore) ? hit.point : pivot;
    }
}
