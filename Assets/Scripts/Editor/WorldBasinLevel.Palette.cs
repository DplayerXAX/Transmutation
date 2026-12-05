using System.Collections.Generic;
using UnityEditor;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// `colours`: lists every material drawn in the mushroom basin (its groups and anything else standing inside the
/// basin) with a count and its main colour, flagging white and green ones (Daniel 2026-12-05: white or green
/// mushrooms clash with the basin).
/// </summary>
public static partial class WorldBasinLevel
{
    private static void Colours(Scene scene, List<string> log)
    {
        var counts = new Dictionary<Material, (int n, string example)>();
        foreach (Renderer r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(false)))
        {
            Bounds b = r.bounds;
            Vector2 p = new Vector2(b.center.x, b.center.z);
            if ((p - Centre).magnitude > 115f || b.center.y > 25f || b.center.y < -50f || b.size.magnitude > 150f) continue;
            if (world != null && r.transform.IsChildOf(world.transform)) continue;
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null) continue;
                counts.TryGetValue(m, out var c);
                counts[m] = (c.n + 1, c.example ?? Path(r.transform));
            }
        }
        foreach (var pair in counts.OrderByDescending(p => p.Value.n))
        {
            Material m = pair.Key;
            Color col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.gray;
            Color.RGBToHSV(col, out float h, out float s, out float v);
            string flag = s < 0.18f && v > 0.65f ? " WHITE" : h > 0.22f && h < 0.47f && s > 0.25f ? " GREEN" : "";
            log.Add($"{pair.Value.n,5} {m.name} ({m.shader.name}) col {ColorUtility.ToHtmlStringRGB(col)}{flag}  e.g. {pair.Value.example}");
        }
    }

    private static string Path(Transform t)
    {
        var names = new List<string>();
        for (int i = 0; t != null && i < 4; i++, t = t.parent) names.Add(t.name);
        names.Reverse();
        return string.Join("/", names);
    }

    /// <summary>
    /// `recolour`: in and round the basin, the white decor mushrooms (MAT_Decor_Organic) take the basin's plum stalk
    /// material, and the lake-shore Recycle's green moss takes plum copies (this instance only).
    /// </summary>
    private static void Recolour(Scene scene, List<string> log)
    {
        var stalkMat = AssetDatabase.LoadAssetAtPath<Material>(AlienFolder + "Alien_Stalk.mat");
        int decor = 0, moss = 0;
        var copies = new Dictionary<Material, Material>();
        Material Plum(Material source, Color tint)
        {
            if (copies.TryGetValue(source, out Material m)) return m;
            string path = MeshFolder + "/Basin_" + source.name + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(source) { name = "Basin_" + source.name }; AssetDatabase.CreateAsset(m, path); }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            EditorUtility.SetDirty(m);
            return copies[source] = m;
        }
        foreach (Renderer r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)))
        {
            Bounds b = r.bounds;
            if ((new Vector2(b.center.x, b.center.z) - Centre).magnitude > 125f || b.center.y > 30f || b.center.y < -50f) continue;
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string n = mats[i].name;
                if (n == "MAT_Decor_Organic" && stalkMat != null) { mats[i] = stalkMat; changed = true; decor++; }
                else if (n.StartsWith("MAT_Compost_") && r.GetComponentInParent<CompostCreature>() != null && r.transform.IsChildOf(FindGroup(scene)))
                {
                    if (n.Contains("Eyes")) continue;
                    Color tint = n.Contains("Deep") ? new Color(0.12f, 0.06f, 0.15f) : n.Contains("Light") ? new Color(0.36f, 0.2f, 0.4f)
                        : n.Contains("Moss") ? new Color(0.22f, 0.11f, 0.26f) : new Color(0.07f, 0.05f, 0.08f);
                    mats[i] = Plum(mats[i], tint); changed = true; moss++;
                }
            }
            if (changed) { r.sharedMaterials = mats; EditorUtility.SetDirty(r); PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
        }
        AssetDatabase.SaveAssets();
        log.Add($"recoloured: white decor mushrooms {decor}, recycle moss {moss}");
        EditorSceneManagerMarkDirty(scene);
    }

    private static Transform FindGroup(Scene scene) =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == GroupName);
}
