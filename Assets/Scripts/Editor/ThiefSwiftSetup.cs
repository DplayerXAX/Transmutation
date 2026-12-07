using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes the Thief Swift prefab (if missing) and bakes its Model: body, pale throat, head with glowing eyes, two
/// scythe wings on pivots and a forked tail, as mesh / material assets, so it shows in Edit mode. At Play the
/// creature only moves these parts (wing strokes, head turns). Safe to run again: replaces the Model.
/// </summary>
public static class ThiefSwiftSetup
{
    public const string PrefabPath = "Assets/Prefabs/Creatures/ThiefSwift.prefab";
    private const string ModelFolder = "Assets/Models/ThiefSwift";
    private const string ModelPath = ModelFolder + "/ThiefSwift_Model.asset";
    private const string MaterialFolder = "Assets/Materials/Creatures/ThiefSwift";
    private const float ModelScale = 1.3f;

    private static readonly Color Plumage = new Color(0.16f, 0.17f, 0.22f);
    private static readonly Color Throat = new Color(0.95f, 0.78f, 0.45f);
    private static readonly Color EyeGlow = new Color(1f, 0.62f, 0.18f);

    [MenuItem("Tools/Creatures/Thief Swift/Make Prefab And Bake Model")]
    public static void MakePrefab()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        Folder(ModelFolder);
        Folder(MaterialFolder);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            var fresh = new GameObject("ThiefSwift");
            var body = fresh.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            var shape = fresh.AddComponent<SphereCollider>();
            shape.center = new Vector3(0f, 0.12f, 0f);
            shape.radius = 0.15f;
            fresh.AddComponent<ThiefSwift>();
            var so = new SerializedObject(fresh.GetComponent<ThiefSwift>());
            so.FindProperty("initialPolarity").enumValueIndex = (int)CreaturePolarity.None;
            so.FindProperty("maxHealth").floatValue = 20f;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(fresh, PrefabPath);
            UnityEngine.Object.DestroyImmediate(fresh);
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(ModelPath) != null) AssetDatabase.DeleteAsset(ModelPath);
            Mesh wing = WingMesh();
            wing.name = "ThiefSwift_Wing";
            AssetDatabase.CreateAsset(wing, ModelPath);
            Mesh tail = TailMesh();
            tail.name = "ThiefSwift_Tail";
            AssetDatabase.AddObjectToAsset(tail, wing);

            Material plumage = SaveMaterial("MAT_ThiefSwift_Plumage", "Universal Render Pipeline/Lit", Plumage,
                m => { m.SetFloat("_Smoothness", 0.35f); m.SetFloat("_Cull", 0f); });
            Material throat = SaveMaterial("MAT_ThiefSwift_Throat", "Universal Render Pipeline/Lit", Throat, m =>
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Throat * 0.35f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            });
            Material eye = SaveMaterial("MAT_ThiefSwift_Eye", "Capstone/Cave/Glow", EyeGlow * 1.8f,
                m => { if (m.HasProperty("_Core")) m.SetFloat("_Core", 0.9f); if (m.HasProperty("_Rim")) m.SetFloat("_Rim", 1.4f); });

            Transform old = root.transform.Find(ThiefSwift.ModelName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var model = new GameObject(ThiefSwift.ModelName).transform;
            model.SetParent(root.transform, false);
            // 1.3x the first bake (playtest 2: too small to read at landing distance). The collider follows.
            model.localScale = Vector3.one * ModelScale;
            var collider = root.GetComponent<SphereCollider>();
            if (collider != null) { collider.center = new Vector3(0f, 0.12f * ModelScale, 0f); collider.radius = 0.15f * ModelScale; }
            Mesh sphere = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");

            Part("Body", model, sphere, plumage, new Vector3(0f, 0.12f, -0.01f), new Vector3(0.15f, 0.13f, 0.30f), Vector3.right * -6f);
            Part("Throat", model, sphere, throat, new Vector3(0f, 0.095f, 0.085f), new Vector3(0.10f, 0.08f, 0.12f), Vector3.zero);
            Transform head = Part("Head", model, sphere, plumage, new Vector3(0f, 0.16f, 0.13f), new Vector3(0.13f, 0.12f, 0.13f), Vector3.zero);
            for (int side = -1; side <= 1; side += 2)
            {
                // Eyes in head space (the head is scaled, so divide by its scale).
                Transform e = Part(side < 0 ? "Eye L" : "Eye R", head, sphere, eye, new Vector3(side * 0.34f, 0.12f, 0.3f),
                    new Vector3(0.36f, 0.4f, 0.36f), Vector3.zero);
                e.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Part("Beak", head, sphere, plumage, new Vector3(0f, -0.08f, 0.5f), new Vector3(0.25f, 0.18f, 0.35f), Vector3.zero);
            for (int side = -1; side <= 1; side += 2)
            {
                var pivot = new GameObject(side < 0 ? "Wing L" : "Wing R").transform;
                pivot.SetParent(model, false);
                pivot.localPosition = new Vector3(side * 0.055f, 0.16f, 0.03f);
                pivot.localRotation = Quaternion.identity;
                Transform w = Part("Blade", pivot, wing, plumage, Vector3.zero, new Vector3(side, 1f, 1f), Vector3.zero);
                w.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            }
            Part("Tail", model, tail, plumage, new Vector3(0f, 0.125f, -0.15f), Vector3.one, Vector3.right * 8f);

            var glow = new GameObject("Glow").transform;
            glow.SetParent(model, false);
            glow.localPosition = new Vector3(0f, 0.3f, 0.1f);
            var light = glow.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = EyeGlow;
            light.intensity = 0.8f;
            light.range = 4f;
            light.shadows = LightShadows.None;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Thief Swift prefab and model baked: " + PrefabPath);
    }

    private static Transform Part(string name, Transform parent, Mesh mesh, Material material, Vector3 at, Vector3 scale, Vector3 euler)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localScale = scale;
        go.transform.localEulerAngles = euler;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go.transform;
    }

    /// <summary>A scythe wing reaching out along +x from its root, swept back. Flat, both faces.</summary>
    private static Mesh WingMesh()
    {
        const int n = 10;
        const float span = 0.36f;
        var lead = new List<Vector3>();
        var trail = new List<Vector3>();
        for (int i = 0; i <= n; i++)
        {
            float s = i / (float)n;
            float sweep = -0.16f * s * s;
            float chord = Mathf.Lerp(0.10f, 0.012f, Mathf.Pow(s, 0.8f));
            lead.Add(new Vector3(s * span, 0.012f * Mathf.Sin(s * Mathf.PI), 0.02f + sweep));
            trail.Add(new Vector3(s * span * 0.97f, 0f, 0.02f + sweep - chord));
        }
        return DoubleSided(lead, trail);
    }

    /// <summary>A forked tail pointing back (-z).</summary>
    private static Mesh TailMesh()
    {
        var lead = new List<Vector3> { new Vector3(-0.035f, 0f, 0f), new Vector3(-0.06f, 0f, -0.15f), new Vector3(0f, 0f, -0.07f), new Vector3(0.06f, 0f, -0.15f) };
        var trail = new List<Vector3> { new Vector3(0.035f, 0f, 0f), new Vector3(-0.04f, 0f, -0.13f), new Vector3(0f, 0f, -0.05f), new Vector3(0.04f, 0f, -0.13f) };
        var mesh = new Mesh();
        var v = new List<Vector3> { lead[0], trail[0], lead[1], lead[2], lead[3] };
        // A fan from the root to the two tips, around the notch.
        var t = new List<int> { 0, 2, 3, 0, 3, 1, 1, 3, 4 };
        return Finish(v, t);
    }

    private static Mesh DoubleSided(List<Vector3> lead, List<Vector3> trail)
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        for (int i = 0; i < lead.Count; i++) { v.Add(lead[i]); v.Add(trail[i]); }
        for (int i = 0; i < lead.Count - 1; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            t.AddRange(new[] { a, c, b, b, c, d });
        }
        return Finish(v, t);
    }

    /// <summary>Adds the back faces (own vertices, so lighting is right on both sides).</summary>
    private static Mesh Finish(List<Vector3> v, List<int> t)
    {
        int count = v.Count, tris = t.Count;
        for (int i = 0; i < count; i++) v.Add(v[i]);
        for (int i = 0; i < tris; i += 3) t.AddRange(new[] { t[i] + count, t[i + 2] + count, t[i + 1] + count });
        var mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Material SaveMaterial(string name, string shaderName, Color color, Action<Material> extra)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetColor("_Color", color);
        material.SetColor("_BaseColor", color);
        extra?.Invoke(material);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        Folder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
