using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Authored midnight-blue bubble look for the main forest and standalone tree materials.</summary>
public static class OysterTreeMaterialSetup
{
    const string BodyShader = "Assets/Shaders/World/OysterForest.shader";
    const string OutlineShader = "Assets/Shaders/World/OysterGlowOutline.shader";

    public static void ConfigureBody(Material material)
    {
        bool stalk = material.name.Contains("Stalk") || material.name.Contains("Vines");
        material.shader = AssetDatabase.LoadAssetAtPath<Shader>(stalk ? "Assets/Shaders/World/OysterStalk.shader" : BodyShader);
        if (stalk) { material.renderQueue = 2000; material.SetColor("_StalkColor", new Color(.471f, .655f, .690f)); Depth(material); EditorUtility.SetDirty(material); return; }
        material.SetColor("_CapCenterColor", new Color(.025f, .12f, .19f));
        material.SetColor("_CapEdgeColor", new Color(.22f, .59f, .70f));
        material.SetColor("_CapRimColor", new Color(.40f, .82f, .95f));
        material.SetColor("_HighlightColor", new Color(.8f, .95f, 1));
        material.SetColor("_UndersideColor", new Color(.025f, .05f, .13f));
        material.SetColor("_GillColor", new Color(.84f, .92f, 1));
        material.SetColor("_StalkColor", new Color(.471f, .655f, .690f));
        material.SetFloat("_CapEdgeWidth", .35f); material.SetFloat("_CapRimWidth", .025f);
        material.SetFloat("_CapRimGlow", .35f); material.SetFloat("_HighlightStrength", .60f);
        material.SetFloat("_GillGlow", .22f); material.SetFloat("_GillCount", 42);
        material.SetFloat("_GillLineWidth", .018f);
        material.SetFloat("_CapOpacity", .16f); material.SetFloat("_CapEdgeOpacity", .40f);
        material.SetFloat("_UndersideOpacity", .40f); material.SetFloat("_GlassReflection", .55f);
        material.SetFloat("_ZWrite", 0);
        material.renderQueue = stalk ? 2000 : 3000;
        Depth(material);
        EditorUtility.SetDirty(material);
    }

    public static void ConfigureOutline(Material material)
    {
        material.shader = AssetDatabase.LoadAssetAtPath<Shader>(OutlineShader);
        material.renderQueue = 3001;
        material.SetColor("_CapOutlineColor", new Color(.40f, .82f, .95f));
        material.SetFloat("_Width", 1.1f); material.SetFloat("_Glow", .30f);
        Depth(material);
        EditorUtility.SetDirty(material);
    }

    static void Depth(Material material)
    {
        material.SetFloat("_DepthNear", 8); material.SetFloat("_DepthFar", 70);
        material.SetColor("_FarTint", new Color(.3f, .42f, .65f));
        material.SetFloat("_DepthFadeStrength", .75f);
    }

    [MenuItem("Tools/Capstone/World Map/Apply Midnight Bubble Look To Oyster Materials")]
    public static void Apply()
    {
        foreach (string path in new[] { BodyShader, OutlineShader })
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Shader must compile first: " + path);
        }
        string forest = "Assets/Generated/WorldForestFinish/";
        string prefabs = OysterTreePrefabSetup.MaterialFolder + "/";
        var bodies = new[] { forest + "ForestCrown_OrganicInk.mat", forest + "ForestVines_OrganicInk.mat", prefabs + "OysterTree_Caps.mat", prefabs + "OysterTree_Stalk.mat" }.Select(AssetDatabase.LoadAssetAtPath<Material>).ToArray();
        var outlines = new[] { forest + "TreeDarkBrownOutline.mat", prefabs + "OysterTree_Outline.mat" }.Select(AssetDatabase.LoadAssetAtPath<Material>).ToArray();
        if (bodies.Concat(outlines).Any(m => m == null)) throw new InvalidOperationException("Create the standalone oyster tree materials first.");
        foreach (var material in bodies) ConfigureBody(material);
        foreach (var material in outlines) ConfigureOutline(material);
        foreach (var material in bodies.Concat(outlines)) AssetDatabase.SaveAssetIfDirty(material);
        Debug.Log("Updated four oyster body materials and two outline materials. All region colors are exposed in the material Inspector.");
    }
}
