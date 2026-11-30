using UnityEditor;
using UnityEngine;

/// <summary>
/// Inspector buttons for WaterRegion (World/Water): bake the scattered blobs and columns into child WaterBodies (saved
/// with the scene, editable one by one with the WaterBody handles), or clear them. Both can be undone.
/// </summary>
[CustomEditor(typeof(WaterRegion))]
public sealed class WaterRegionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var region = (WaterRegion)target;
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Rock is only avoided where colliders exist now (procedural terrain exists only in Play). " +
                                "Without baked children the region scatters itself when Play starts.", MessageType.None);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Bake to child WaterBodies"))
            {
                ClearChildren(region);
                foreach (GameObject go in region.Generate()) Undo.RegisterCreatedObjectUndo(go, "Bake water region");
            }
            if (GUILayout.Button("Clear children")) ClearChildren(region);
        }
    }

    private static void ClearChildren(WaterRegion region)
    {
        for (int i = region.transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = region.transform.GetChild(i).gameObject;
            if (child.GetComponent<WaterBody>() != null) Undo.DestroyObjectImmediate(child);
        }
    }
}
