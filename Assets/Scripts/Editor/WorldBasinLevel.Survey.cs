using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// `greens` (read-only, also works in Play mode): lists every renderer group in the loaded scenes drawn with a bright
/// lime/green colour (any colour property of its materials), with count, material, shader and mean position.
/// Daniel 2026-12-05: bright lime greens look out of place.
/// </summary>
public static partial class WorldBasinLevel
{
    private static void Greens(List<string> log)
    {
        var groups = new Dictionary<string, (int n, Vector3 sum, string shader)>();
        var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Renderer r in renderers)
        {
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null || !IsLime(m, out string prop)) continue;
                string key = Path(r.transform.parent != null ? r.transform.parent : r.transform) + " | " + m.name + "." + prop;
                groups.TryGetValue(key, out var g);
                groups[key] = (g.n + 1, g.sum + r.bounds.center, m.shader.name);
            }
        }
        foreach (var p in groups.OrderBy(p => p.Key))
        {
            Vector3 c = p.Value.sum / p.Value.n;
            log.Add($"{p.Value.n,4} at ({c.x:0},{c.y:0},{c.z:0}) {p.Key} [{p.Value.shader}]");
        }
    }

    /// <summary>`find:<text>`: renderer groups whose object, material or shader name contains the text (read-only).</summary>
    private static void Find(string text, List<string> log)
    {
        var groups = new Dictionary<string, (int n, Vector3 sum, float top)>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Material m = r.sharedMaterial;
            string hay = r.name + " " + (m != null ? m.name + " " + m.shader.name : "");
            if (text.StartsWith("@"))
            {
                float[] q = text.Substring(1).Split(',').Select(float.Parse).ToArray();
                Vector3 b = r.bounds.center;
                if (new Vector2(b.x - q[0], b.z - q[1]).magnitude > q[2] || r.bounds.size.magnitude > 200f) continue;
            }
            else if (hay.IndexOf(text, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            string key = Path(r.transform.parent != null ? r.transform.parent : r.transform) + " | " + (m != null ? m.name : "-");
            groups.TryGetValue(key, out var g);
            groups[key] = (g.n + 1, g.sum + r.bounds.center, Mathf.Max(g.top, r.bounds.size.y));
        }
        foreach (var p in groups.OrderByDescending(p => p.Value.n).Take(60))
        {
            Vector3 c = p.Value.sum / p.Value.n;
            log.Add($"{p.Value.n,4} at ({c.x:0},{c.y:0},{c.z:0}) max h {p.Value.top:0.0} {p.Key}");
        }
    }

    private static bool IsLime(Material m, out string prop)
    {
        prop = null;
        Shader s = m.shader;
        for (int i = 0; i < s.GetPropertyCount(); i++)
        {
            if (s.GetPropertyType(i) != ShaderPropertyType.Color) continue;
            string n = s.GetPropertyName(i);
            if (n.Contains("Light") || n.Contains("Dir") || n.Contains("Specular") || n.Contains("Shadow")) continue;
            Color c = m.GetColor(n);
            Color.RGBToHSV(new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b)), out float h, out float sat, out float v);
            if (h > 0.14f && h < 0.42f && sat > 0.45f && v > 0.5f) { prop = n; return true; }
        }
        return false;
    }
}
