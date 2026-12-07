using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

/// <summary>
/// Scene view tools for a ControlHintZone: drag the box faces to size the zone (enter = signs written, leave =
/// signs scatter), drag each sign with its move handle, turn it with the cyan ring (the arrow shows the way a
/// reader looks at it). The gold lines are the glyph exactly as the droplets will write it.
/// </summary>
[CustomEditor(typeof(ControlHintZone))]
public sealed class ControlHintZoneEditor : Editor
{
    private readonly BoxBoundsHandle box = new BoxBoundsHandle();

    private void OnSceneGUI()
    {
        var zone = (ControlHintZone)target;
        Transform t = zone.transform;
        Quaternion zoneRotation = t.rotation;

        // The zone box. Moving a face keeps the opposite face still, so the zone object and its signs shift together.
        using (new Handles.DrawingScope(new Color(1f, 0.82f, 0.3f), Matrix4x4.TRS(t.position, zoneRotation, Vector3.one)))
        {
            box.center = Vector3.zero;
            box.size = zone.Size;
            EditorGUI.BeginChangeCheck();
            box.DrawHandle();
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObjects(new Object[] { zone, t }, "Resize Hint Zone");
                Vector3 shift = box.center;
                t.position += zoneRotation * shift;
                foreach (ControlHintZone.Hint hint in zone.Hints) if (hint != null) hint.localPosition -= shift;
                zone.Size = box.size;
                EditorUtility.SetDirty(zone);
            }
        }
        Vector3 top = t.position + zoneRotation * new Vector3(0f, zone.Size.y * 0.5f + 0.4f, 0f);
        Handles.Label(top, $"{zone.name}\nENTER the box: signs are written after {zone.SettleTime:0.#} s\nLEAVE the box: signs scatter",
            Styles.Zone);

        ControlHintZone.Hint[] hints = zone.Hints;
        for (int i = 0; hints != null && i < hints.Length; i++)
        {
            ControlHintZone.Hint hint = hints[i];
            if (hint == null) continue;
            zone.SignPose(hint, out Vector3 centre, out Quaternion rotation);

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(centre, rotation);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(zone, "Move Hint Sign");
                hint.localPosition = t.InverseTransformPoint(moved);
                EditorUtility.SetDirty(zone);
            }

            ControlHintZone.SignStrokes(hint, out Vector2 half);
            float ringRadius = Mathf.Max(0.6f, half.x + 0.3f);
            using (new Handles.DrawingScope(new Color(0.4f, 0.9f, 1f)))
            {
                EditorGUI.BeginChangeCheck();
                Quaternion turned = Handles.Disc(rotation, centre, Vector3.up, ringRadius, false, 5f);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(zone, "Turn Hint Sign");
                    hint.readerYaw = Mathf.Repeat(turned.eulerAngles.y - zoneRotation.eulerAngles.y, 360f);
                    EditorUtility.SetDirty(zone);
                }
            }

            string once = hint.triggerOnce ? "once only" : "every time the player enters";
            string rule = hint.dismissOn == ControlHintZone.Dismiss.None ? "goes when the player leaves"
                : hint.dismissOn == ControlHintZone.Dismiss.PickUpOrThrow ? "goes when leaving, and for good after a pick-up"
                : "goes when leaving, and for good after an interaction";
            if (hint.keepWritten) { once = "stays once written"; rule = "kept while the player is near"; }
            Handles.Label(centre + rotation * new Vector3(-half.x, half.y + 0.35f, 0f),
                $"Sign {i}: {hint.glyph}  ({once})\n{rule}\nreader looks {hint.readerYaw:0}°  (ring turns, arrow = reader)", Styles.Sign);
        }
    }

    private static class Styles
    {
        public static readonly GUIStyle Zone = Make(new Color(1f, 0.85f, 0.35f));
        public static readonly GUIStyle Sign = Make(new Color(0.55f, 0.92f, 1f));

        private static GUIStyle Make(Color color)
        {
            var style = new GUIStyle(EditorStyles.boldLabel) { richText = false };
            style.normal.textColor = color;
            return style;
        }
    }
}
