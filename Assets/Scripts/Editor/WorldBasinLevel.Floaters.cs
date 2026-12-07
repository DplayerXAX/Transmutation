using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// `floaters` (read-only) / `ground` (fix): finds placed decor in Scene_World that hangs in the air (Daniel
/// 2026-12-05: many decorations float where they should not). An item is a WorldDecor piece ("Decor_*") or any prefab
/// instance root without a Rigidbody; it floats when the ground under all five sample points of its bounds is more
/// than 0.7 m below its lowest point. Things meant to hang or fly (sky stones, islands, hanging decor, bubbles...)
/// are skipped by name. `ground` moves each floating item down by its smallest gap (sunk 0.15 m). Report in
/// Logs/BasinFloaters.txt.
/// </summary>
public static partial class WorldBasinLevel
{
    private static readonly string[] AirborneParts =
    {
        "Sky", "sky", "Island", "island", "Floating", "floating", "Fishing", "Hang", "hang", "Veil", "Creeper", "Bubble",
        "bubble", "Lantern", "Cloud", "Bird", "Moth", "Angel", "Ceiling", "ceiling", "Chandelier", "Vine", "Drip", "Glyph",
        "Spore", "Mote", "Firefl", "Bee", "Kite", "Balloon", "Tentacle", "Web", "Silk", "Coil", "Wisp", "Orb", "Star",
        "Underside", "Quartz", "Arch", "Bridge", "Water", "Lily", "Pad",
    };

    private static void Floaters(Scene scene, List<string> log, bool fix)
    {
        EnsureTerrain(log);
        var items = new List<Transform>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(false))
            {
                bool decor = t.name.StartsWith("Decor_") && (t.parent == null || !t.parent.name.StartsWith("Decor_"));
                bool prefabRoot = PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject);
                if (!decor && !prefabRoot) continue;
                if (t.GetComponentInChildren<Rigidbody>(true) != null || t.GetComponentInChildren<Camera>(true) != null) continue;
                if (Airborne(t)) continue;
                items.Add(t);
            }
        var report = new List<string>();
        var perGroup = new Dictionary<string, int>();
        int floating = 0, moved = 0;
        foreach (Transform t in items)
        {
            var renderers = t.GetComponentsInChildren<Renderer>(false);
            if (renderers.Length == 0) continue;
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            if (b.size.magnitude > 60f || b.size.magnitude < 0.05f) continue;
            float minGap = float.MaxValue;
            bool grounded = false;
            foreach (Vector2 o in new[] { Vector2.zero, new Vector2(0.3f, 0.3f), new Vector2(-0.3f, 0.3f), new Vector2(0.3f, -0.3f), new Vector2(-0.3f, -0.3f) })
            {
                // From above the item down: the highest foreign surface below its top is its ground (items are often
                // sunk, so a ray from their lowest point would start under the ground and miss it).
                var from = new Vector3(b.center.x + o.x * b.size.x, b.max.y + 0.5f, b.center.z + o.y * b.size.z);
                float gap = float.MaxValue;
                foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, b.size.y + 80f, ~0, QueryTriggerInteraction.Ignore))
                    if (!h.collider.transform.IsChildOf(t)) gap = Mathf.Min(gap, b.min.y - h.point.y);
                if (gap < 0.7f) { grounded = true; break; }
                minGap = Mathf.Min(minGap, gap);
            }
            if (grounded || minGap > 79f + 0f) continue;
            floating++;
            string group = Path(t.parent != null ? t.parent : t);
            perGroup[group] = perGroup.TryGetValue(group, out int n) ? n + 1 : 1;
            report.Add($"{minGap,6:0.0} m  {Path(t)}  at ({t.position.x:0},{t.position.y:0},{t.position.z:0})");
            // Over 15 m the "ground" found is a lower layer seen through a gap or a buried item, not a resting place.
            if (fix && minGap <= 15f)
            {
                Undo.RecordObject(t, "Ground decor");
                t.position -= Vector3.up * (minGap + 0.15f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                moved++;
            }
        }
        System.IO.File.WriteAllLines("Logs/BasinFloaters.txt", report.OrderByDescending(s => s));
        log.Add($"items checked {items.Count}, floating {floating}{(fix ? ", moved down " + moved : "")} (list in Logs/BasinFloaters.txt)");
        foreach (var p in perGroup.OrderByDescending(p => p.Value).Take(25)) log.Add($"  {p.Value,4} {p.Key}");
        if (fix && moved > 0) EditorSceneManagerMarkDirty(scene);
    }

    /// <summary>`ray:x,z;x,z...`: every collider straight down from y 150 at each point (read-only).</summary>
    private static void Rays(string arg, List<string> log)
    {
        EnsureTerrain(log);
        foreach (string pt in arg.Split(';'))
        {
            float[] q = pt.Split(',').Select(float.Parse).ToArray();
            var hits = Physics.RaycastAll(new Vector3(q[0], 150f, q[1]), Vector3.down, 400f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance);
            log.Add($"({q[0]},{q[1]}): " + string.Join(", ", hits.Select(h => $"{h.point.y:0.0} {h.collider.name} L{h.collider.gameObject.layer}")));
        }
    }

    private static bool Airborne(Transform t)
    {
        for (Transform p = t; p != null; p = p.parent)
            foreach (string part in AirborneParts)
                if (p.name.Contains(part)) return true;
        return false;
    }
}
