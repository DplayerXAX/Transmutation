using System;
using UnityEngine;

/// <summary>
/// Colours of the shared stylised look (shader Capstone/World/StylizedRim), one theme per world element.
/// The asset lives at Resources/StylizedPalette; StylizedLook builds one material per theme from it.
/// </summary>
[CreateAssetMenu(menuName = "Capstone/Stylized Palette", fileName = "StylizedPalette")]
public sealed class StylizedPalette : ScriptableObject
{
    [Serializable]
    public sealed class Theme
    {
        public string name = "Stone";
        [Tooltip("Lit tone.")] public Color lit = new Color(0.84f, 0.83f, 0.8f);
        [Tooltip("Shadow tone.")] public Color shadow = new Color(0.11f, 0.11f, 0.13f);
        [Tooltip("N.L where lit turns to shadow.")] [Range(-1f, 1f)] public float cut = 0.05f;
        public Color rim = new Color(0.92f, 0.94f, 0.96f);
        [Range(0f, 0.8f)] public float rimWidth = 0.18f;
        [Tooltip("How strong the rim is on the dark side.")] [Range(0f, 1f)] public float rimShadow = 0.6f;
        [Tooltip("Rainbow rim.")] [Range(0f, 1f)] public float iridescence;
        [Tooltip("Rainbow facets on the body.")] [Range(0f, 1f)] public float bodyIridescence;
        public Color highlight = Color.white;
        [Range(0f, 0.1f)] public float highlightSize = 0.012f;
        [Tooltip("Silhouette line colour.")] public Color outline = new Color(0.6f, 1f, 1f);
        [Tooltip("Silhouette line width in pixels (0 = none).")] [Range(0f, 8f)] public float outlineWidth = 3f;
    }

    public Shader shader;
    public Theme[] themes = Array.Empty<Theme>();

    public Theme Find(string themeName)
    {
        foreach (Theme t in themes)
            if (t != null && t.name == themeName) return t;
        return null;
    }

    /// <summary>Fills a material of the StylizedRim shader with a theme.</summary>
    public static void Apply(Theme t, Material m)
    {
        m.SetColor("_LitColor", t.lit);
        m.SetColor("_ShadowColor", t.shadow);
        m.SetFloat("_Cut", t.cut);
        m.SetColor("_RimColor", t.rim);
        m.SetFloat("_RimWidth", t.rimWidth);
        m.SetFloat("_RimShadow", t.rimShadow);
        m.SetFloat("_Iridescence", t.iridescence);
        m.SetFloat("_BodyIridescence", t.bodyIridescence);
        m.SetColor("_HighlightColor", t.highlight);
        m.SetFloat("_SpecSize", t.highlightSize);
        m.SetColor("_OutlineColor", t.outline);
        m.SetFloat("_OutlineWidth", t.outlineWidth);
    }
}
