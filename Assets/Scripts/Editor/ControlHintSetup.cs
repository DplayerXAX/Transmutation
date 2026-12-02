using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The pattern for every tutorial hint: one ControlHintZone prefab (zone box + its in-world droplet signs).
/// Place it with the menu, size the box with its face handles, move and turn each sign with its handles, and set
/// the glyph and dismiss rule in the inspector. See Assets/Scripts/ControlHints/README.md.
/// </summary>
public static class ControlHintSetup
{
    public const string PrefabPath = "Assets/Prefabs/Gameplay/ControlHintZone.prefab";

    [MenuItem("Tools/Capstone/Control Hints/Add Hint Zone At Scene View")]
    public static void AddAtSceneView()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        SceneView view = SceneView.lastActiveSceneView;
        Vector3 pivot = view != null ? view.pivot : Vector3.zero;
        float yaw = view != null ? view.rotation.eulerAngles.y : 0f;
        // Stand the zone on the ground under the view's centre, facing the way the view looks.
        if (Physics.Raycast(pivot + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 200f, 1 << 7, QueryTriggerInteraction.Ignore))
            pivot = hit.point + Vector3.up * 3f;
        ControlHintZone zone = Create(null, "Control Hint Zone", pivot, Quaternion.Euler(0f, yaw, 0f), new Vector3(16f, 8f, 16f),
            new ControlHintZone.Hint { glyph = "wasd", localPosition = new Vector3(0f, -1f, 4f), readerYaw = 0f, letterHeight = 0.4f });
        Undo.RegisterCreatedObjectUndo(zone.gameObject, "Add Hint Zone");
        Selection.activeGameObject = zone.gameObject;
        EditorSceneManager.MarkSceneDirty(zone.gameObject.scene);
    }

    /// <summary>A hint zone from the prefab, with its box and signs (positions in the zone's space).</summary>
    public static ControlHintZone Create(Transform parent, string name, Vector3 position, Quaternion rotation, Vector3 size,
        params ControlHintZone.Hint[] hints)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(EnsurePrefab());
        if (parent != null) go.transform.SetParent(parent, false);
        go.name = name;
        go.transform.SetPositionAndRotation(position, rotation);
        var zone = go.GetComponent<ControlHintZone>();
        zone.Configure(size, hints);
        EditorUtility.SetDirty(zone);
        return zone;
    }

    /// <summary>The prefab: a ControlHintZone and its ControlGlyphSource, no hints (each placed zone has its own).</summary>
    public static GameObject EnsurePrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab != null) return prefab;
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Gameplay")) AssetDatabase.CreateFolder("Assets/Prefabs", "Gameplay");
        var go = new GameObject("ControlHintZone");
        go.AddComponent<ControlGlyphSource>();
        go.AddComponent<ControlHintZone>().Configure(new Vector3(16f, 8f, 16f), new ControlHintZone.Hint[0]);
        prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }
}
