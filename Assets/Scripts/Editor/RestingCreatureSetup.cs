using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// Builds the RestingCreature prefab (RestSpot with its stone seat model) and wires it into GameplayPrefabLibrary,
/// and replaces legacy rest site markers (WorldMapRestSite) in the open scene with instances of it.
/// </summary>
public static class RestingCreatureSetup
{
    private const string StonePath = "Assets/Materials/World/MAT_RestSeat_Stone.mat";
    private const string GlowPath = "Assets/Materials/World/MAT_RestSeat_Glow.mat";
    private const string LibraryPath = "Assets/Resources/GameplayPrefabLibrary.asset";

    [MenuItem("Tools/Creatures/Resting Creature/Build Prefab")]
    public static RestSpot BuildPrefab()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before building prefabs.");
        Material stone = UnlitMaterial(StonePath, "MAT_RestSeat_Stone", new Color(0.88f, 0.87f, 0.84f));
        Material glow = UnlitMaterial(GlowPath, "MAT_RestSeat_Glow", new Color(0.55f, 0.95f, 1f));

        var root = new GameObject("RestingCreature");
        try
        {
            Rigidbody body = root.AddComponent<Rigidbody>();
            body.mass = 8f;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            // The seat: a flat slab on a short block, slightly askew. Solid (layer 8) so it can be stood on and carried.
            Block(model, "Rest Stone Base", new Vector3(0f, 0.2f, 0f), new Vector3(0.9f, 0.4f, 0.7f), 3f, stone, true);
            Block(model, "Rest Stone Slab", new Vector3(0f, 0.43f, 0f), new Vector3(1.2f, 0.08f, 0.9f), 2f, stone, true);
            // The new glyph: a small turning diamond, hidden until RestSpot.SetNew(true).
            GameObject marker = Block(root.transform, "New Rest Marker", new Vector3(0f, 1.6f, 0f), Vector3.one * 0.18f, 0f, glow, false);
            marker.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            marker.SetActive(false);
            AddGlyphDroplets(root.transform);

            RestSpot spot = root.AddComponent<RestSpot>();
            var fields = new SerializedObject(spot);
            fields.FindProperty("marker").objectReferenceValue = marker.transform;
            fields.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, RestSpot.PrefabPath);
            RestSpot prefab = saved.GetComponent<RestSpot>();
            var library = AssetDatabase.LoadAssetAtPath<GameplayPrefabLibrary>(LibraryPath);
            if (library == null) throw new InvalidOperationException("Missing " + LibraryPath);
            library.restingCreature = prefab;
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("Resting Creature prefab saved to " + RestSpot.PrefabPath + " and linked from GameplayPrefabLibrary.");
            return prefab;
        }
        finally { Object.DestroyImmediate(root); }
    }

    /// <summary>Places a RestingCreature instance standing on the Ground below <paramref name="at"/>.</summary>
    public static RestSpot Place(Transform parent, string name, Vector3 at, float yaw)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<RestSpot>(RestSpot.PrefabPath);
        if (prefab == null) prefab = BuildPrefab();
        var spot = (RestSpot)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
        spot.transform.SetParent(parent, true);
        spot.name = name;
        Physics.SyncTransforms();
        if (Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, 1 << 7, QueryTriggerInteraction.Ignore)) at = hit.point;
        spot.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        Undo.RegisterCreatedObjectUndo(spot.gameObject, "Place Resting Creature");
        return spot;
    }

    [MenuItem("Tools/Creatures/Resting Creature/Replace Rest Site Markers In Open Scene")]
    public static void ReplaceMarkersInOpenScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        var groups = new HashSet<WorldMapRestSites>();
        int count = 0;
        foreach (WorldMapRestSite site in Object.FindObjectsByType<WorldMapRestSite>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Transform model = site.transform.Find(WorldMapRestSite.ModelName);
            Vector3 at = model != null ? model.position : site.transform.position;
            Transform parent = site.transform.parent;
            RestSpot spot = Place(parent, site.name, at, site.transform.eulerAngles.y);
            spot.transform.SetSiblingIndex(site.transform.GetSiblingIndex());
            if (parent != null && parent.TryGetComponent(out WorldMapRestSites group)) groups.Add(group);
            Undo.DestroyObjectImmediate(site.gameObject);
            count++;
        }
        foreach (WorldMapRestSites group in groups)
            if (group.GetComponentInChildren<WorldMapRestSite>(true) == null) Undo.DestroyObjectImmediate(group);
        if (count > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"Replaced {count} rest site marker(s) with Resting Creature prefab instances. Save the scene to keep them.");
    }

    /// <summary>
    /// A sparse, drift-only DropletChoir of gold glyph droplets on the seat: about half crawl over the slab's and
    /// base's faces, the rest drift around it, slipping into the stone and out again. It never writes a glyph.
    /// </summary>
    public static DropletChoir AddGlyphDroplets(Transform restingRoot)
    {
        Transform existing = restingRoot.Find("Glyph Droplets");
        GameObject go = existing != null ? existing.gameObject : new GameObject("Glyph Droplets");
        go.transform.SetParent(restingRoot, false);
        go.transform.localPosition = Vector3.zero;
        DropletChoir choir = go.GetComponent<DropletChoir>();
        if (choir == null) choir = go.AddComponent<DropletChoir>();
        var fields = new SerializedObject(choir);
        fields.FindProperty("dropletCount").intValue = 18;
        fields.FindProperty("dropletDiameter").floatValue = 0.08f;
        fields.FindProperty("maxSpeed").floatValue = 1.2f;
        fields.FindProperty("dropletMaterial").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/GlyphCreatures/MAT_GlyphGold.mat");
        fields.FindProperty("glyphs").arraySize = 0;
        fields.FindProperty("hoverHeight").floatValue = 0.45f;
        fields.FindProperty("cloudExtents").vector3Value = new Vector3(1.1f, 0.6f, 1f);
        fields.FindProperty("wanderRate").floatValue = 0.06f;
        fields.FindProperty("surfaceShare").floatValue = 0.5f;
        SerializedProperty boxes = fields.FindProperty("surfaceBoxes");
        boxes.arraySize = 2;
        boxes.GetArrayElementAtIndex(0).boundsValue = new Bounds(new Vector3(0f, 0.43f, 0f), new Vector3(1.2f, 0.08f, 0.9f)); // slab
        boxes.GetArrayElementAtIndex(1).boundsValue = new Bounds(new Vector3(0f, 0.2f, 0f), new Vector3(0.9f, 0.4f, 0.7f));   // base
        fields.FindProperty("mergeSurface").boolValue = false;
        fields.FindProperty("stickiness").floatValue = 0.2f;
        // Never gathers: drift only.
        fields.FindProperty("driftTimeRange").vector2Value = new Vector2(1e6f, 1e6f);
        fields.FindProperty("noticeRadius").floatValue = 0f;
        fields.ApplyModifiedPropertiesWithoutUndo();
        return choir;
    }

    private static GameObject Block(Transform parent, string name, Vector3 local, Vector3 size, float tilt, Material material, bool solid)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (solid) go.layer = 8;
        else Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(tilt, 0f, tilt * 0.5f);
        go.transform.localScale = size;
        var renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = solid ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return go;
    }

    private static Material UnlitMaterial(string path, string name, Color colour)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        material.SetColor("_BaseColor", colour);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
