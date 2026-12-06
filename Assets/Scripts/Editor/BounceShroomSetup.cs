using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class BounceShroomSetup
{
    public const string PrefabPath = "Assets/Prefabs/Creatures/Traversal/BounceShroom.prefab";
    private const string ModelFolder = "Assets/Models/BounceShroom";
    private const string ModelPath = ModelFolder + "/BounceShroom_Model.asset";
    /// <summary>The basin's one saturated colour: everything you bounce on (World README, "Colour rule").</summary>
    public const string BounceMaterialPath = "Assets/Generated/WorldMap/AlienGrove/Alien_Bounce.mat";
    private const string PendingSetup = "Library/BounceShroomSetup.pending";

    [InitializeOnLoadMethod]
    private static void CompletePendingSetup()
    {
        if (!System.IO.File.Exists(PendingSetup)) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlaying || !System.IO.File.Exists(PendingSetup)) return;
            Main();
            System.IO.File.Delete(PendingSetup);
            Debug.Log("BounceShroom prefab created and added to Scene_Yoyo.");
        };
    }

    [MenuItem("Tools/Creatures/Add BounceShroom to Scene Yoyo")]
    public static void AddToScene() => Main();

    public static object Main()
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Exit Play Mode before creating assets.");
        const string prefabPath = PrefabPath;
        const string materialPath = "Assets/Materials/Creatures/BounceShroom.mat";
        const string physicsPath = "Assets/Materials/Creatures/BouncySurface.physicMaterial";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(BounceMaterialPath);
        if (material == null) material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = "BounceShroom";
            material.SetColor("_BaseColor", new Color(0.2f, 0.8f, 0.45f));
            material.SetFloat("_Smoothness", 0.25f);
            AssetDatabase.CreateAsset(material, materialPath);
        }
        PhysicsMaterial physics = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(physicsPath);
        if (physics == null)
        {
            physics = new PhysicsMaterial("BouncySurface") { dynamicFriction = 0f, staticFriction = 0f,
                bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Minimum };
            AssetDatabase.CreateAsset(physics, physicsPath);
        }
        PhysicsMaterial grip = CompactGrip();
        GameObject root = new GameObject("BounceShroom");
        GameObject prefab;
        try
        {
            root.layer = LayerMask.NameToLayer("Ground");
            Rigidbody body = root.AddComponent<Rigidbody>();
            body.isKinematic = false;
            body.useGravity = true;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "Platform";
            block.layer = root.layer;
            block.transform.SetParent(root.transform, false);
            block.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            block.transform.localScale = new Vector3(1f, 0.5f, 1f);
            block.GetComponent<MeshFilter>().sharedMesh = ModelMesh();
            block.GetComponent<Renderer>().sharedMaterial = material;
            block.GetComponent<Collider>().sharedMaterial = physics;
            BouncySurface surface = root.AddComponent<BouncySurface>();
            SerializedObject fields = new SerializedObject(surface);
            fields.FindProperty("platformCollider").objectReferenceValue = block.GetComponent<BoxCollider>();
            fields.FindProperty("bouncy").boolValue = false;
            fields.ApplyModifiedPropertiesWithoutUndo();
            BounceShroom shroom = root.AddComponent<BounceShroom>();
            fields = new SerializedObject(shroom);
            fields.FindProperty("platform").objectReferenceValue = block.transform;
            fields.FindProperty("creatureName").stringValue = "BounceShroom";
            fields.FindProperty("compactMaterial").objectReferenceValue = grip;
            SetLifespan(fields);
            fields.ApplyModifiedPropertiesWithoutUndo();
            prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally { Object.DestroyImmediate(root); }
        Scene scene = SceneManager.GetSceneByPath("Assets/Scenes/Scene_Yoyo.unity");
        if (!scene.isLoaded) scene = EditorSceneManager.OpenScene("Assets/Scenes/Scene_Yoyo.unity", OpenSceneMode.Additive);
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        Undo.RegisterCreatedObjectUndo(instance, "Add BounceShroom");
        Vector3 position = new Vector3(0f, 0.4f, 4f);
        foreach (var player in Object.FindObjectsByType<SmoothFirstPersonController>(FindObjectsSortMode.None))
            if (player.gameObject.scene == scene) { position = player.transform.position + Vector3.forward * 4f; break; }
        if (Physics.Raycast(position + Vector3.up * 5f, Vector3.down, out RaycastHit hit,
            100f, LayerMask.GetMask("Ground", "Form"), QueryTriggerInteraction.Ignore)) position.y = hit.point.y;
        instance.transform.position = position;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = instance;
        return new { prefab = prefabPath, scene = scene.path, position = position.ToString() };
    }

    /// <summary>
    /// Friction for a compact (carryable) shroom, so it rests on slopes. The platform keeps the frictionless
    /// BouncySurface material; BounceShroom swaps between the two as it expands and shrinks.
    /// </summary>
    public static PhysicsMaterial CompactGrip()
    {
        const string path = "Assets/Materials/Creatures/BounceShroomGrip.physicMaterial";
        PhysicsMaterial grip = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
        if (grip != null) return grip;
        grip = new PhysicsMaterial("BounceShroomGrip") { dynamicFriction = 0.6f, staticFriction = 0.8f,
            frictionCombine = PhysicsMaterialCombine.Maximum };
        AssetDatabase.CreateAsset(grip, path);
        return grip;
    }

    /// <summary>
    /// An eight-minute life (varied per shroom at runtime); dying of old age it sprouts a young Mushroom Tree.
    /// Builds the tree prefab first if it does not exist yet.
    /// </summary>
    private static void SetLifespan(SerializedObject fields)
    {
        var tree = AssetDatabase.LoadAssetAtPath<MushroomTree>(MushroomTreeSetup.TreePath);
        if (tree == null) tree = MushroomTreeSetup.BuildPrefabs();
        fields.FindProperty("age").floatValue = 480f;
        fields.FindProperty("ageRate").floatValue = 1f;
        fields.FindProperty("growsInto").objectReferenceValue = tree;
    }

    /// <summary>Brings the existing prefab up to date (compact grip, lifespan) without rebuilding it, so scene references stay intact.</summary>
    [MenuItem("Tools/Creatures/BounceShroom/Update Prefab (Grip, Lifespan)")]
    public static void UpdatePrefab()
    {
        const string prefabPath = PrefabPath;
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            var fields = new SerializedObject(contents.GetComponent<BounceShroom>());
            fields.FindProperty("compactMaterial").objectReferenceValue = CompactGrip();
            SetLifespan(fields);
            fields.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
    }

    // ---------------- Model ----------------

    /// <summary>
    /// Puts the mushroom model (and the coral bounce material) on the prefab's Platform in place of the old cube.
    /// The Platform keeps its BoxCollider and is still what BounceShroom scales, squashes and expands, so the model
    /// follows every state. Safe to run again: the mesh asset is replaced in place.
    /// </summary>
    [MenuItem("Tools/Creatures/BounceShroom/Bake Model Into Prefab")]
    public static void BakeModel()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Exit Play Mode first.");
        Material material = AssetDatabase.LoadAssetAtPath<Material>(BounceMaterialPath);
        if (material == null) throw new System.Exception("Missing " + BounceMaterialPath + " (made by the basin Alien restyle).");
        Mesh mesh = ModelMesh();
        GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform platform = contents.transform.Find("Platform");
            if (platform == null) throw new System.Exception("BounceShroom prefab has no Platform child.");
            platform.GetComponent<MeshFilter>().sharedMesh = mesh;
            platform.GetComponent<MeshRenderer>().sharedMaterial = material;
            PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        AssetDatabase.SaveAssets();
        Debug.Log("BounceShroom model baked into " + PrefabPath + " (" + ModelPath + ").");
    }

    /// <summary>
    /// A squat mushroom that fills the unit cube the Platform used to draw (centred, -0.5..0.5 on every axis), so the
    /// BoxCollider still matches: a short stem on a flared foot under a thick, almost flat-topped cap. The cap is a
    /// rounded square (it reaches into the collider's corners) with a slightly lobed, curled rim.
    /// </summary>
    public static Mesh ModelMesh()
    {
        Vector2[] profile =
        {
            new Vector2(0f, -0.5f), new Vector2(0.26f, -0.5f), new Vector2(0.22f, -0.44f), new Vector2(0.18f, -0.3f),
            new Vector2(0.17f, -0.16f), new Vector2(0.2f, -0.08f), new Vector2(0.32f, -0.05f), new Vector2(0.44f, -0.01f),
            new Vector2(0.5f, 0.06f), new Vector2(0.505f, 0.2f), new Vector2(0.49f, 0.33f), new Vector2(0.44f, 0.43f),
            new Vector2(0.32f, 0.485f), new Vector2(0.16f, 0.5f), new Vector2(0f, 0.5f),
        };
        const int sides = 40;
        int rings = profile.Length, columns = sides + 1; // a seam column so the UVs wrap cleanly
        var vertices = new Vector3[rings * columns];
        var uvs = new Vector2[vertices.Length];
        for (int i = 0; i < rings; i++)
        {
            float r = profile[i].x, y = profile[i].y;
            // Round stem, rounded-square cap.
            float square = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.45f, r));
            float lobes = square * 0.025f;
            for (int j = 0; j < columns; j++)
            {
                float angle = j * Mathf.PI * 2f / sides;
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                float superellipse = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(c), 4f) + Mathf.Pow(Mathf.Abs(s), 4f), 0.25f);
                float scale = Mathf.Lerp(1f, superellipse * 0.94f, square) * (1f + lobes * Mathf.Sin(angle * 6f));
                vertices[i * columns + j] = new Vector3(c * r * scale, y, s * r * scale);
                uvs[i * columns + j] = new Vector2(j / (float)sides, i / (float)(rings - 1));
            }
        }
        var triangles = new System.Collections.Generic.List<int>();
        for (int i = 0; i < rings - 1; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * columns + j, b = a + 1, d = a + columns, e = d + 1;
                // The profile climbs outward then over the top, so this winding faces out.
                triangles.AddRange(new[] { a, d, b, b, d, e });
            }
        var mesh = new Mesh { name = "BounceShroom_Model", vertices = vertices, uv = uvs };
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return SaveModel(mesh);
    }

    /// <summary>Saves the model, replacing an older bake's data in place so the prefab's reference survives.</summary>
    private static Mesh SaveModel(Mesh mesh)
    {
        if (!AssetDatabase.IsValidFolder(ModelFolder)) AssetDatabase.CreateFolder("Assets/Models", "BounceShroom");
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(ModelPath);
        if (existing == null) { AssetDatabase.CreateAsset(mesh, ModelPath); return mesh; }
        existing.Clear();
        existing.vertices = mesh.vertices;
        existing.uv = mesh.uv;
        existing.triangles = mesh.triangles;
        existing.RecalculateNormals();
        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }
}

