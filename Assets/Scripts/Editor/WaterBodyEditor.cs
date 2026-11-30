using UnityEditor;
using UnityEngine;

/// <summary>
/// Scene-view handles for WaterBody (World/Water): drag each lobe of a blob (and its radius ring), each point of a
/// column or fall, and the lake's radius. Changes are saved with the scene (undo works). Buttons add or remove
/// lobes and points.
/// </summary>
[CustomEditor(typeof(WaterBody))]
public sealed class WaterBodyEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var body = (WaterBody)target;
        if (body.Wrapped)
        {
            EditorGUILayout.HelpBox("Made in code (crack region): forces and look can be tuned in Play; the shape is not rebuilt.", MessageType.Info);
            return;
        }
        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            if (body.shape == WaterBody.Shape.Blob)
            {
                if (GUILayout.Button("Add lobe"))
                {
                    Undo.RecordObject(body, "Add lobe");
                    Vector4 last = body.lobes.Count > 0 ? body.lobes[body.lobes.Count - 1] : new Vector4(0f, 0f, 0f, 2f);
                    body.lobes.Add(new Vector4(last.x + last.w * 0.8f, last.y, last.z, Mathf.Max(0.5f, last.w * 0.8f)));
                }
                if (body.lobes.Count > 1 && GUILayout.Button("Remove last lobe"))
                {
                    Undo.RecordObject(body, "Remove lobe");
                    body.lobes.RemoveAt(body.lobes.Count - 1);
                }
            }
            else if (body.shape != WaterBody.Shape.Lake)
            {
                if (GUILayout.Button("Add point"))
                {
                    Undo.RecordObject(body, "Add point");
                    Vector3 last = body.points.Count > 0 ? body.points[body.points.Count - 1] : Vector3.zero;
                    body.points.Add(last + new Vector3(0f, -2f, 2f));
                }
                if (body.points.Count > 2 && GUILayout.Button("Remove last point"))
                {
                    Undo.RecordObject(body, "Remove point");
                    body.points.RemoveAt(body.points.Count - 1);
                }
            }
        }
    }

    private void OnSceneGUI()
    {
        var body = (WaterBody)target;
        if (body.Wrapped) return;
        Transform tr = body.transform;
        Handles.color = new Color(0.4f, 0.95f, 0.85f, 1f);
        switch (body.shape)
        {
            case WaterBody.Shape.Blob:
                for (int i = 0; i < body.lobes.Count; i++)
                {
                    Vector4 l = body.lobes[i];
                    Vector3 world = tr.TransformPoint(l);
                    EditorGUI.BeginChangeCheck();
                    Vector3 moved = Handles.PositionHandle(world, Tools.pivotRotation == PivotRotation.Local ? tr.rotation : Quaternion.identity);
                    float r = Handles.RadiusHandle(Quaternion.identity, world, l.w * tr.lossyScale.x) / Mathf.Max(tr.lossyScale.x, 1e-4f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(body, "Edit lobe");
                        Vector3 local = tr.InverseTransformPoint(moved);
                        body.lobes[i] = new Vector4(local.x, local.y, local.z, Mathf.Max(0.1f, r));
                    }
                }
                break;
            case WaterBody.Shape.Lake:
            {
                EditorGUI.BeginChangeCheck();
                float r = Handles.RadiusHandle(Quaternion.identity, tr.position, body.lakeRadius);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(body, "Lake radius");
                    body.lakeRadius = Mathf.Max(0.5f, r);
                }
                break;
            }
            default:
                for (int i = 0; i < body.points.Count; i++)
                {
                    Vector3 world = tr.TransformPoint(body.points[i]);
                    EditorGUI.BeginChangeCheck();
                    Vector3 moved = Handles.PositionHandle(world, Quaternion.identity);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(body, "Move point");
                        body.points[i] = tr.InverseTransformPoint(moved);
                    }
                }
                break;
        }
    }
}
