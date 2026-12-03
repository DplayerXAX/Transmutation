using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Builds Scene_Tutorial: one huge ground block with the sketched cave (TutorialCaveBlock) and the player at X.</summary>
public static class TutorialCaveSetup
{
    private const string ScenePath = "Assets/Scenes/Scene_Tutorial.unity";
    private const string GeneratedFolder = "Assets/Generated/TutorialCave";
    private const string MeshAssetPath = GeneratedFolder + "/TutorialCaveMeshes.asset";

    [MenuItem("Tools/Capstone/Tutorial Cave/Create Scene_Tutorial")]
    public static void CreateScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        if (File.Exists(ScenePath))
            throw new InvalidOperationException(ScenePath + " already exists. Open it and use Tools > Capstone > Tutorial Cave > Regenerate Cave Mesh (Open Scene).");
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (GameObject existing in scene.GetRootGameObjects())
            if (existing.name == "Main Camera")
            {
                // The player rig has its own camera; keep this one for editing without two listeners.
                existing.name = "Original Scene Camera (inactive)";
                existing.SetActive(false);
            }

        var block = new GameObject("Tutorial Cave Block").AddComponent<TutorialCaveBlock>();
        block.caveMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/MAT_World_Inner.mat");
        block.topMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/MAT_World_Surface.mat");
        if (block.caveMaterial == null) throw new InvalidOperationException("Missing Assets/Materials/World/MAT_World_Inner.mat.");
        Generate(block);

        Transform marks = new GameObject("Sketch Marks").transform;
        Vector3 W(Vector3 local) => block.transform.TransformPoint(local);
        Mark(marks, "X Spawn", W(block.SpawnPoint) + Vector3.up * 4f, new Color(1f, 0.78f, 0.55f), 22f, 2.2f);
        Mark(marks, "A Niche (south wall)", W(block.NichePoint) + Vector3.up * 2f, new Color(1f, 0.85f, 0.3f), 9f, 2.5f);
        Mark(marks, "Chamber 1 Basin", W(new Vector3(20f, block.FloorHeight(20f, 1f), 1f)) + Vector3.up * 8f, new Color(0.6f, 0.75f, 1f), 24f, 1.6f);
        Mark(marks, "B Cleft (climb)", W(block.CliffFoot) + Vector3.up * 5f, new Color(0.55f, 1f, 0.85f), 14f, 2.2f);
        Mark(marks, "Chamber 2", W(block.ChamberTwoPoint) + Vector3.up * 4f, new Color(0.75f, 0.6f, 1f), 24f, 2f);
        Mark(marks, "Continuation To Surface", W(block.exitPath[2]), new Color(1f, 0.95f, 0.85f), 16f, 1.8f);

        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/PlayerObjects.prefab");
        if (playerPrefab == null) throw new InvalidOperationException("Missing Assets/Prefabs/Player/PlayerObjects.prefab.");
        var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
        // PlayerObjects must stay a scene root: carry collision filtering uses transform.root.
        player.name = "PlayerObjects";
        player.transform.position = W(block.SpawnPoint) + Vector3.up * 1.2f;
        player.transform.rotation = Quaternion.LookRotation(Vector3.right); // facing east, toward A and B
        // The four-slot hotbar (mouse wheel), as in Scene_World: needed to wear a Cave Parachute.
        Transform body = player.transform.Find("Player");
        if (body != null && body.GetComponent<BodyMounts>() == null) body.gameObject.AddComponent<BodyMounts>();

        AddContents(block);
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("Scene_Tutorial created: cave block, sketch marks, contents and player at X.");
    }

    [MenuItem("Tools/Capstone/Tutorial Cave/Add Tutorial Contents (Open Scene)")]
    public static void AddContentsToOpenScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        var block = UnityEngine.Object.FindFirstObjectByType<TutorialCaveBlock>();
        if (block == null) throw new InvalidOperationException("No TutorialCaveBlock in the open scene.");
        AddContents(block);
        EditorSceneManager.MarkSceneDirty(block.gameObject.scene);
    }

    private const string ContentsName = "Tutorial Contents";

    /// <summary>
    /// The tutorial's contents by area (owner's plan, 2026-12-01). A: the west half of chamber 1 (spawn);
    /// B: its enlarged east half up to the cliff; C: chamber 2. Replaces an existing "Tutorial Contents".
    /// </summary>
    private static void AddContents(TutorialCaveBlock block)
    {
        foreach (GameObject root in block.gameObject.scene.GetRootGameObjects())
            if (root.name == ContentsName) UnityEngine.Object.DestroyImmediate(root);
        Physics.SyncTransforms();
        var contents = new GameObject(ContentsName).transform;
        SceneManager.MoveGameObjectToScene(contents.gameObject, block.gameObject.scene);

        // Control hints: signs written by droplet creatures, standing in the cave, readable facing east.
        Zone(block, contents, "Area A Hints (move, sprint, jump)", new Vector3(-2f, 4f, 1f), new Vector3(24f, 24f, 36f),
            new ControlHintZone.Hint { glyph = "wasd", localPosition = new Vector3(8f, -3.1f, 4f), readerYaw = 90f, letterHeight = 0.4f },
            new ControlHintZone.Hint { glyph = "plus key:SHIFT", localPosition = new Vector3(8f, -3.4f, 0.25f), readerYaw = 90f, letterHeight = 0.4f },
            new ControlHintZone.Hint { glyph = "bar:SPACE", localPosition = new Vector3(8f, -3.7f, -4.35f), readerYaw = 90f, letterHeight = 0.4f });
        Zone(block, contents, "Area B Hints (pick up, interact)", new Vector3(23.75f, 4f, 1f), new Vector3(27.5f, 24f, 46f),
            new ControlHintZone.Hint { glyph = "mouse:right|PICK UP / THROW", localPosition = new Vector3(-6.75f, -6.4f, 3f), readerYaw = 90f, letterHeight = 0.32f, dismissOn = ControlHintZone.Dismiss.PickUpOrThrow },
            new ControlHintZone.Hint { glyph = "mouse:left|INTERACT", localPosition = new Vector3(-6.75f, -6.4f, -3f), readerYaw = 90f, letterHeight = 0.32f, dismissOn = ControlHintZone.Dismiss.Interact },
            new ControlHintZone.Hint { glyph = "inventory mouse:wheel", localPosition = new Vector3(-6.75f, -8f, 0f), readerYaw = 90f, letterHeight = 0.32f });

        // A: two Fuzz near the spawn; they join the player's chain on their own.
        var areaA = Group(contents, "Area A Creatures");
        Place(block, areaA, "Assets/Prefabs/Creatures/FuzzCreature.prefab", 3f, 3.5f, 0.4f, 0f);
        Place(block, areaA, "Assets/Prefabs/Creatures/FuzzCreature.prefab", 2.5f, -3.5f, 0.4f, 0f);

        // B: a school of four Cave Parachutes, three Bounce Shrooms and one young Mushroom Tree.
        var areaB = Group(contents, "Area B Creatures");
        Vector2[] school = { new Vector2(24f, 9f), new Vector2(25.5f, 10f), new Vector2(23f, 10.5f), new Vector2(24.5f, 11.5f) };
        foreach (Vector2 p in school) Place(block, areaB, "Assets/Prefabs/Creatures/CaveParachute.prefab", p.x, p.y, 2.6f, 0f);
        Place(block, areaB, "Assets/Prefabs/Creatures/Traversal/BounceShroom.prefab", 15f, 7f, 0.3f, 30f);
        Place(block, areaB, "Assets/Prefabs/Creatures/Traversal/BounceShroom.prefab", 21f, -8f, 0.3f, 140f);
        Place(block, areaB, "Assets/Prefabs/Creatures/Traversal/BounceShroom.prefab", 29f, 4f, 0.3f, 250f);
        Place(block, areaB, "Assets/Prefabs/Creatures/MushroomTree.prefab", 26f, -8f, 0.05f, 0f);

        // C: a resting creature (sit, then enter the reflection space).
        var areaC = Group(contents, "Area C Rest Site");
        areaC.gameObject.AddComponent<WorldMapRestSites>();
        var site = new GameObject("Resting Creature").AddComponent<WorldMapRestSite>();
        site.Kind = "Hollow";
        site.transform.SetParent(areaC, false);
        Vector3 rest = block.ChamberTwoPoint;
        site.transform.SetPositionAndRotation(GroundAt(block, rest.x, rest.z) + Vector3.up * 0.5f, Quaternion.Euler(0f, 250f, 0f));
        RestSiteModelSetup.AddModel(site); // the seat, visible in Edit mode
        AddRestTabHint(site);
    }

    public static ControlHintZone AddRestTabHint(WorldMapRestSite site)
    {
        const string name = "Rest Site Hint (Tab)";
        Transform parent = site.transform.parent;
        Transform existing = parent.Find(name);
        if (existing != null) return existing.GetComponent<ControlHintZone>();
        var zone = ControlHintSetup.Create(parent, name, site.transform.position + Vector3.up,
            Quaternion.identity, new Vector3(10f, 5f, 10f),
            new ControlHintZone.Hint { glyph = "key:TAB", localPosition = Vector3.left * 1.5f, readerYaw = 90f, letterHeight = 0.4f });
        PrefabUtility.RecordPrefabInstancePropertyModifications(zone);
        return zone;
    }

    private static Transform Group(Transform parent, string name)
    {
        var group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    private static void Zone(TutorialCaveBlock block, Transform parent, string name, Vector3 centre, Vector3 size,
        params ControlHintZone.Hint[] hints)
    {
        // The shared hint pattern (Assets/Prefabs/Gameplay/ControlHintZone.prefab).
        ControlHintSetup.Create(parent, name, block.transform.TransformPoint(centre), block.transform.rotation, size, hints);
    }

    private static void Place(TutorialCaveBlock block, Transform parent, string prefabPath, float x, float z, float lift, float yaw)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) throw new InvalidOperationException("Missing " + prefabPath + ".");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.SetPositionAndRotation(GroundAt(block, x, z) + Vector3.up * lift,
            block.transform.rotation * Quaternion.Euler(0f, yaw, 0f));
    }

    /// <summary>The cave floor under block-local (x, z), from the generated colliders.</summary>
    private static Vector3 GroundAt(TutorialCaveBlock block, float x, float z)
    {
        Vector3 local = new Vector3(x, block.FloorHeight(x, z), z);
        Vector3 from = block.transform.TransformPoint(local + Vector3.up * 2f);
        if (Physics.Raycast(from, -block.transform.up, out RaycastHit hit, 8f, 1 << block.chunkLayer, QueryTriggerInteraction.Ignore))
            return hit.point;
        Debug.LogWarning($"Tutorial cave: no floor found under ({x}, {z}); using the profile height.");
        return block.transform.TransformPoint(local);
    }

    [MenuItem("Tools/Capstone/Tutorial Cave/Regenerate Cave Mesh (Open Scene)")]
    public static void RegenerateOpenScene()
    {
        var block = UnityEngine.Object.FindFirstObjectByType<TutorialCaveBlock>();
        if (block == null) throw new InvalidOperationException("No TutorialCaveBlock in the open scene.");
        if (TutorialLevelConversion.IsConverted(block.gameObject.scene))
        {
            // The cave now lives in a level layer; old meshes would sit on top of it.
            if (EditorUtility.DisplayDialog("Tutorial Cave", "This scene uses level layers now. Copy the block's current shape into the cave layer instead " +
                    "(layers above it, with any hand edits, are kept)?", "Recapture Into Layer", "Cancel"))
                TutorialLevelConversion.RecaptureMenu();
            return;
        }
        Generate(block);
        EditorSceneManager.MarkSceneDirty(block.gameObject.scene);
    }

    private static void Generate(TutorialCaveBlock block)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        List<Mesh> meshes = block.Generate();
        if (!AssetDatabase.IsValidFolder("Assets/Generated")) AssetDatabase.CreateFolder("Assets", "Generated");
        if (!AssetDatabase.IsValidFolder(GeneratedFolder)) AssetDatabase.CreateFolder("Assets/Generated", "TutorialCave");
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(MeshAssetPath) != null) AssetDatabase.DeleteAsset(MeshAssetPath);

        // One asset holds every chunk so the scene references meshes instead of embedding them.
        var holder = ScriptableObject.CreateInstance<TutorialCaveMeshes>();
        AssetDatabase.CreateAsset(holder, MeshAssetPath);
        int triangles = 0;
        foreach (Mesh mesh in meshes)
        {
            AssetDatabase.AddObjectToAsset(mesh, holder);
            for (int s = 0; s < mesh.subMeshCount; s++) triangles += (int)mesh.GetIndexCount(s) / 3;
        }
        holder.meshes = meshes.ToArray();
        EditorUtility.SetDirty(holder);
        AssetDatabase.SaveAssets();
        Debug.Log($"Tutorial cave: {meshes.Count} chunks, {triangles} triangles, {watch.ElapsedMilliseconds} ms.");
    }

    private static void Mark(Transform parent, string name, Vector3 position, Color color, float range, float intensity)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.Soft;
    }
}
