using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Amber fungal forest for Scene_World's mushroom basin (marcus's Fungal Hollow): honey caps glowing under a misty
/// opening, pale slender stems, dark green moss underfoot, pale strands hanging from the caps, orange frills on top.
/// Gameplay pieces keep their places and colliders; only their materials change (to "Amber_*" copies in
/// Assets/Generated/WorldMap/AmberGrove, so the originals are untouched). New dressing lives in one group.
/// "basin-restore" swaps the original materials and light colours back and removes the group.
/// </summary>
public static partial class WorldBasinRestyle
{
    private const string Folder = "Assets/Generated/WorldMap/AmberGrove";
    private const string GroveName = "06c Amber fungal forest — basin restyle (2026-12-01)";
    private const string Backup = "Backups/basin-amber-2026-12-01";
    private const string SlopeGroup = "Mushrooms beside the flower-field descent";
    private static readonly Vector2 Centre = WorldMapTerrain.MushroomCentre;
    private static readonly float BasinR = WorldMapTerrain.MushroomRadius;

    private static ProceduralWorld world;
    private static System.Random rng;
    private static float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

    // ---------------- Ground ----------------

    private static float Ground(float x, float z)
    {
        float analytic = WorldMapTerrain.Height(x, z);
        // The visible terrain mesh first: the smooth density surface can sit off the cubes' triangles.
        if (world != null)
        {
            float best = float.MinValue;
            foreach (var h in Physics.RaycastAll(new Vector3(x, analytic + 12f, z), Vector3.down, 24f, 1 << world.TerrainLayer, QueryTriggerInteraction.Ignore))
                if (h.point.y > best && world.OwnsCollider(h.collider)) best = h.point.y;
            if (best > float.MinValue) return best;
        }
        if (world != null && world.LayoutReady && world.TryFindSurfaceBelow(new Vector3(x, Mathf.Max(analytic + 25f, 30f), z), out float y)
            && Mathf.Abs(y - analytic) < 14f) return y;
        return analytic;
    }

    private static Vector3 GroundNormal(float x, float z)
    {
        const float e = 1.2f;
        float hx = Ground(x + e, z) - Ground(x - e, z), hz = Ground(x, z + e) - Ground(x, z - e);
        return new Vector3(-hx, 2f * e, -hz).normalized;
    }

    // ---------------- Materials ----------------

    private static readonly List<string> restoreLines = new List<string>();

    private static Material Variant(Material src, string name, System.Action<Material> edit)
    {
        Directory.CreateDirectory(Folder);
        string path = Folder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(src) { name = name }; AssetDatabase.CreateAsset(m, path); }
        else { m.shader = src.shader; m.CopyPropertiesFromMaterial(src); }
        edit(m);
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssetIfDirty(m);
        return m;
    }

    private static Material Realm(string name, Color top, Color shade, Color under, Color rim, float glow, float spots, float gills, bool twoSided = false)
    {
        var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/MAT_Realm_MushroomBlue.mat");
        return Variant(src, name, m =>
        {
            m.SetColor("_Top", top); m.SetColor("_Shade", shade); m.SetColor("_Under", under); m.SetColor("_Rim", rim);
            m.SetFloat("_Glow", glow); m.SetFloat("_SpotAmount", spots); m.SetFloat("_GillCount", gills);
            m.SetFloat("_Sway", 0f); m.SetFloat("_Cull", twoSided ? 0f : 2f);
            m.enableInstancing = true;
        });
    }

    private static Material capMat, capDeepMat, capCreamMat, stemMat, mossMat, mossDarkMat, strandMat, frillMat, shaftMat;

    private static void MakeMaterials()
    {
        capMat = Realm("Amber_Cap", new Color(0.86f, 0.66f, 0.4f), new Color(0.26f, 0.17f, 0.08f), new Color(0.96f, 0.82f, 0.56f), new Color(1f, 0.84f, 0.55f), 0.6f, 0.12f, 72f);
        capDeepMat = Realm("Amber_CapDeep", new Color(0.74f, 0.52f, 0.28f), new Color(0.2f, 0.12f, 0.05f), new Color(0.92f, 0.72f, 0.42f), new Color(1f, 0.76f, 0.45f), 0.55f, 0.22f, 60f);
        capCreamMat = Realm("Amber_CapCream", new Color(0.9f, 0.82f, 0.64f), new Color(0.32f, 0.26f, 0.16f), new Color(0.96f, 0.9f, 0.72f), new Color(1f, 0.9f, 0.68f), 0.55f, 0.08f, 40f);
        stemMat = Realm("Amber_Stem", new Color(0.93f, 0.89f, 0.78f), new Color(0.38f, 0.34f, 0.28f), new Color(0.95f, 0.85f, 0.65f), new Color(1f, 0.9f, 0.7f), 0.35f, 0.04f, 0f);
        mossMat = Realm("Amber_Moss", new Color(0.14f, 0.3f, 0.12f), new Color(0.015f, 0.045f, 0.02f), new Color(0.04f, 0.1f, 0.04f), new Color(0.45f, 0.62f, 0.3f), 0.3f, 0.75f, 0f);
        mossDarkMat = Realm("Amber_MossDark", new Color(0.08f, 0.19f, 0.08f), new Color(0.01f, 0.03f, 0.015f), new Color(0.03f, 0.07f, 0.03f), new Color(0.32f, 0.5f, 0.24f), 0.22f, 0.6f, 0f);
        strandMat = Realm("Amber_Strand", new Color(1f, 0.94f, 0.8f), new Color(0.62f, 0.52f, 0.38f), new Color(1f, 0.92f, 0.75f), new Color(1f, 0.95f, 0.8f), 1f, 0f, 0f, true);
        frillMat = Realm("Amber_Frill", new Color(0.95f, 0.42f, 0.14f), new Color(0.55f, 0.08f, 0.03f), new Color(1f, 0.6f, 0.3f), new Color(1f, 0.5f, 0.2f), 0.9f, 0.3f, 0f, true);
        var shader = Shader.Find("Capstone/World/LightShaft");
        if (shader != null)
        {
            string path = Folder + "/Amber_LightShaft.mat";
            shaftMat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (shaftMat == null) { shaftMat = new Material(shader) { name = "Amber_LightShaft" }; AssetDatabase.CreateAsset(shaftMat, path); }
            shaftMat.SetColor("_Color", new Color(1f, 0.88f, 0.66f));
            shaftMat.SetFloat("_Intensity", 0.18f); shaftMat.SetFloat("_EdgePower", 3f);
            EditorUtility.SetDirty(shaftMat); AssetDatabase.SaveAssetIfDirty(shaftMat);
        }
    }

    /// <summary>Amber copy of a gameplay material in the basin (original asset stays as it is).</summary>
    private static Material Swap(Material original)
    {
        if (original == null) return null;
        string n = original.name;
        if (n.StartsWith("Amber_")) return original;
        Material made = null;
        if (n == "MAT_Realm_MushroomBlue") made = capDeepMat;
        else if (n == "MAT_Realm_Mushroom") made = Variant(original, "Amber_GlowMushroom", m =>
        {
            m.SetColor("_Top", new Color(1f, 0.86f, 0.58f)); m.SetColor("_Shade", new Color(0.55f, 0.32f, 0.12f));
            m.SetColor("_Under", new Color(1f, 0.82f, 0.5f)); m.SetColor("_Rim", new Color(1f, 0.85f, 0.55f)); m.SetFloat("_Glow", 1.2f);
        });
        else if (n == "BounceShroom") made = Variant(original, "Amber_BounceCap", m =>
        {
            // Bounce caps stay the most saturated thing in the basin so they still read as "jump here".
            var c = new Color(1f, 0.48f, 0.14f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.6f, 0.2f, 0.04f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        });
        else if (n == "Stalk") made = Variant(original, "Amber_StalkDecor_" + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(original)).Substring(0, 6), m =>
        {
            if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(0.95f, 0.9f, 0.78f));
            if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", new Color(0.5f, 0.44f, 0.36f));
        });
        else if (n == "Spore") made = Variant(original, "Amber_Spore", m =>
        {
            var c = new Color(1f, 0.82f, 0.5f, m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").a : 1f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        });
        if (made != null) restoreLines.Add("mat|" + made.name + "|" + AssetDatabase.GetAssetPath(original));
        return made;
    }

    // ---------------- Basin ----------------

    private static void Basin(Scene scene, List<string> log)
    {
        world = Object.FindFirstObjectByType<ProceduralWorld>();
        rng = new System.Random(20261201);
        var group = Find(scene, BasinGroup);
        if (group == null) { log.Add("basin group not found"); return; }
        Directory.CreateDirectory(Backup);
        restoreLines.Clear();
        MakeMaterials();

        // 1. Recolour the gameplay pieces (materials only).
        int swapped = 0;
        var roots = new List<Transform> { group };
        var slope = Find(scene, SlopeGroup); if (slope != null) roots.Add(slope);
        foreach (var root in roots)
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.transform.IsChildOf(group) && r.GetComponentInParent<Transform>().name == GroveName) continue;
                var mats = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < mats.Length; i++) { var m = Swap(mats[i]); if (m != null && m != mats[i]) { mats[i] = m; changed = true; } }
                if (changed) { Undo.RecordObject(r, "Amber basin"); r.sharedMaterials = mats; swapped++; }
            }
        int lights = 0;
        foreach (var light in group.GetComponentsInChildren<Light>(true))
        {
            if (light.color.r > 0.99f && Mathf.Abs(light.color.g - 0.72f) < 0.01f) continue;
            restoreLines.Add("light|" + Path(light.transform) + "|" + light.color.r + "," + light.color.g + "," + light.color.b);
            Undo.RecordObject(light, "Amber basin");
            light.color = new Color(1f, 0.72f, 0.38f); lights++;
        }
        foreach (var ps in group.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main; main.startColor = new Color(1f, 0.84f, 0.55f, 0.8f);
            EditorUtility.SetDirty(ps);
        }
        File.AppendAllLines(Backup + "/restore.txt", restoreLines);
        log.Add("basin: " + swapped + " renderers recoloured, " + lights + " lights warmed");

        // 2. The forest itself.
        var old = Find(scene, GroveName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var grove = new GameObject(GroveName).transform;
        grove.SetParent(group, false); grove.position = Vector3.zero;
        Undo.RegisterCreatedObjectUndo(grove.gameObject, "Amber basin");

        var blockers = Blockers(roots, grove);
        log.Add("basin: " + blockers.Count + " gameplay pieces kept clear");
        var shrooms = new List<Shroom>();
        PlaceMushrooms(grove, blockers, shrooms, log);
        var strands = new MeshBuilder(1); var frills = new MeshBuilder(1); var moss = new MeshBuilder(2); var tiny = new MeshBuilder(3);
        foreach (var s in shrooms) { Strands(s, shrooms, strands); if (s.giant || rng.NextDouble() < 0.45) Frills(s, frills); }
        Moss(blockers, shrooms, moss);
        Tiny(blockers, shrooms, tiny);
        Save(grove, "Hanging strands", strands, new[] { strandMat }, log);
        Save(grove, "Orange frills on cap tops", frills, new[] { frillMat }, log);
        Save(grove, "Moss mounds", moss, new[] { mossMat, mossDarkMat }, log);
        Save(grove, "Small mushroom clusters", tiny, new[] { stemMat, capCreamMat, capMat }, log);
        RimDressing(scene, grove, blockers, log);
        EditorSceneManagerMarkDirty(scene);
    }

    private static void EditorSceneManagerMarkDirty(Scene scene) => UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);

    private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

    private static readonly string[] StrictWords = { "Bounce", "Pad", "Crown", "Spiral", "Ledge", "Shelf", "Nursery", "Chimney", "Nest", "Sentinel", "Alcove", "Relic", "Slope" };
    private static readonly HashSet<int> strict = new HashSet<int>();
    private static readonly Dictionary<string, int> rejects = new Dictionary<string, int>();
    private static bool Reject(string why) { rejects.TryGetValue(why, out int n); rejects[why] = n + 1; return false; }

    private static List<Bounds> Blockers(List<Transform> roots, Transform grove)
    {
        var list = new List<Bounds>();
        strict.Clear();
        foreach (var root in roots)
        {
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
                if (!c.transform.IsChildOf(grove) && c.bounds.size.sqrMagnitude > 0.01f && c.bounds.size.x < 30f)
                {
                    if (StrictWords.Any(w => Path(c.transform).Contains(w))) strict.Add(list.Count);
                    list.Add(c.bounds);
                }
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (!r.transform.IsChildOf(grove) && !(r is ParticleSystemRenderer) && r.bounds.size.x < 30f && r.bounds.size.z < 30f)
                {
                    if (StrictWords.Any(w => Path(r.transform).Contains(w))) strict.Add(list.Count);
                    list.Add(r.bounds);
                }
        }
        return list;
    }

    private static float XZDistance(Bounds b, Vector2 p)
    {
        float dx = Mathf.Max(b.min.x - p.x, 0f, p.x - b.max.x), dz = Mathf.Max(b.min.z - p.y, 0f, p.y - b.max.z);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // ---------------- Mushrooms ----------------

    private enum Kind { Flat, Wavy, Funnel, Bell, Dome }

    /// <summary>One cap shape: a turned profile with lobes round the rim and an optional rim wave up and down.</summary>
    private sealed class CapShape
    {
        public Mesh mesh; public Vector2[] profile; public int lobes, waves; public float lobeAmount, rimWave, phase; public bool convex = true;

        public Vector3 Point(float t, float a, bool top)
        {
            float wobble = 1f + lobeAmount * Mathf.Sin(a * lobes + phase) + 0.025f * Mathf.Sin(a * 11f + phase * 2f);
            float y = (top ? TopAt(profile, t) : BottomAt(profile, t)) + Lift(t, a);
            return new Vector3(Mathf.Cos(a) * t * wobble, y, Mathf.Sin(a) * t * wobble);
        }

        public float Lift(float t, float a) => -t * t * 0.05f * Mathf.Sin(a * 2f + phase) + rimWave * t * t * t * Mathf.Sin(a * waves + phase * 1.7f);
    }

    private class Shroom
    {
        public Vector2 p, cp; public float baseY, capY, R, stemR, yScale; public bool giant, buddy; public Kind kind;
        public Matrix4x4 cap; public CapShape shape;
        public readonly List<(Matrix4x4 m, CapShape shape, float R, float y)> tiers = new List<(Matrix4x4, CapShape, float, float)>();
    }

    // Unit cap profiles (radius, height); the top runs from the middle to the rim, then the underside back in.
    private static readonly Vector2[] FlatProfile = {
        new Vector2(0f, 0.17f), new Vector2(0.3f, 0.16f), new Vector2(0.55f, 0.13f), new Vector2(0.75f, 0.09f), new Vector2(0.9f, 0.045f),
        new Vector2(0.98f, 0.0f), new Vector2(1.0f, -0.045f), new Vector2(0.94f, -0.06f), new Vector2(0.7f, -0.03f), new Vector2(0.4f, -0.01f),
        new Vector2(0.12f, 0.0f), new Vector2(0f, 0.0f) };
    private static readonly Vector2[] DomeProfile = {
        new Vector2(0f, 0.5f), new Vector2(0.3f, 0.47f), new Vector2(0.55f, 0.38f), new Vector2(0.78f, 0.24f), new Vector2(0.93f, 0.1f),
        new Vector2(1.0f, -0.02f), new Vector2(0.96f, -0.08f), new Vector2(0.7f, -0.05f), new Vector2(0.35f, -0.02f), new Vector2(0f, 0f) };
    // A shallow trumpet: the middle dips, the rim flares up (gentle enough to walk out of).
    private static readonly Vector2[] FunnelProfile = {
        new Vector2(0f, 0.04f), new Vector2(0.3f, 0.06f), new Vector2(0.55f, 0.11f), new Vector2(0.78f, 0.19f), new Vector2(0.95f, 0.27f),
        new Vector2(1.03f, 0.3f), new Vector2(1.0f, 0.25f), new Vector2(0.85f, 0.15f), new Vector2(0.6f, 0.05f), new Vector2(0.3f, -0.03f),
        new Vector2(0.12f, -0.06f), new Vector2(0f, -0.06f) };
    // A tall bell / witch's hat; the rim wave bends it over.
    private static readonly Vector2[] BellProfile = {
        new Vector2(0f, 1.1f), new Vector2(0.12f, 1.02f), new Vector2(0.28f, 0.82f), new Vector2(0.45f, 0.58f), new Vector2(0.65f, 0.34f),
        new Vector2(0.85f, 0.13f), new Vector2(1.0f, -0.04f), new Vector2(0.93f, -0.1f), new Vector2(0.6f, -0.04f), new Vector2(0.3f, 0f), new Vector2(0f, 0f) };

    private static float TopAt(Vector2[] profile, float t)
    {
        for (int i = 1; i < profile.Length; i++)
            if (profile[i].x >= t && profile[i - 1].x <= t && profile[i].x > profile[i - 1].x)
                return Mathf.Lerp(profile[i - 1].y, profile[i].y, (t - profile[i - 1].x) / (profile[i].x - profile[i - 1].x));
        return profile[0].y;
    }

    private static float BottomAt(Vector2[] profile, float t)
    {
        for (int i = profile.Length - 1; i > 0; i--)
            if (profile[i - 1].x >= t && profile[i].x <= t && profile[i - 1].x > profile[i].x)
                return Mathf.Lerp(profile[i].y, profile[i - 1].y, (t - profile[i].x) / (profile[i - 1].x - profile[i].x));
        return profile[profile.Length - 1].y;
    }

    private static CapShape flatA, flatB, wavyA, wavyB, funnel, bell, bellB, dome, domeB;
    private static Mesh capSmall, capDome;

    private static CapShape Shape(string name, Vector2[] profile, int lobes, float lobeAmount, int seed, float rimWave = 0f, int waves = 0, int sides = 48)
    {
        var shape = new CapShape { profile = profile, lobes = lobes, lobeAmount = lobeAmount, rimWave = rimWave, waves = waves,
            phase = (float)new System.Random(seed).NextDouble() * 6.28f };
        var v = new List<Vector3>(); var uv1 = new List<Vector2>(); var tris = new List<int>();
        for (int i = 0; i < profile.Length; i++)
            for (int j = 0; j <= sides; j++)
            {
                float a = j * Mathf.PI * 2f / sides;
                float wobble = 1f + lobeAmount * Mathf.Sin(a * lobes + shape.phase) + 0.025f * Mathf.Sin(a * 11f + shape.phase * 2f);
                v.Add(new Vector3(Mathf.Cos(a) * profile[i].x * wobble, profile[i].y + shape.Lift(profile[i].x, a), Mathf.Sin(a) * profile[i].x * wobble));
                uv1.Add(new Vector2(j / (float)sides, profile[i].x));
            }
        for (int i = 0; i < profile.Length - 1; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * (sides + 1) + j, b = a + 1, c = a + sides + 1, d = c + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetUVs(0, Enumerable.Repeat(Vector2.zero, v.Count).ToList()); mesh.SetUVs(1, uv1); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        shape.mesh = SaveMesh(mesh, name);
        return shape;
    }

    private static Mesh SaveMesh(Mesh mesh, string name)
    {
        Directory.CreateDirectory(Folder);
        string path = Folder + "/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        existing.Clear();
        existing.indexFormat = mesh.indexFormat;
        existing.SetVertices(mesh.vertices); existing.SetNormals(mesh.normals);
        var u0 = new List<Vector2>(); mesh.GetUVs(0, u0); existing.SetUVs(0, u0);
        var u1 = new List<Vector2>(); mesh.GetUVs(1, u1); if (u1.Count > 0) existing.SetUVs(1, u1);
        existing.subMeshCount = mesh.subMeshCount;
        for (int s = 0; s < mesh.subMeshCount; s++) existing.SetTriangles(mesh.GetTriangles(s), s);
        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static MeshBuilder stems;

    private static void PlaceMushrooms(Transform grove, List<Bounds> blockers, List<Shroom> shrooms, List<string> log)
    {
        flatA = Shape("AmberCap_Flat", FlatProfile, 5, 0.05f, 11);
        flatB = Shape("AmberCap_FlatLobed", FlatProfile, 3, 0.1f, 23);
        wavyA = Shape("AmberCap_Wavy", FlatProfile, 2, 0.06f, 29, 0.16f, 7);
        wavyB = Shape("AmberCap_Ruffled", FlatProfile, 4, 0.04f, 31, 0.1f, 12);
        funnel = Shape("AmberCap_Funnel", FunnelProfile, 3, 0.07f, 43, 0.06f, 5);
        funnel.convex = false;
        bell = Shape("AmberCap_Bell", BellProfile, 2, 0.04f, 47, 0.12f, 1);
        bellB = Shape("AmberCap_BellWavy", BellProfile, 5, 0.06f, 53, 0.08f, 9);
        dome = Shape("AmberCap_Dome", DomeProfile, 4, 0.04f, 37);
        domeB = Shape("AmberCap_DomeLumpy", DomeProfile, 6, 0.08f, 59, 0.05f, 3);
        capDome = dome.mesh;
        capSmall = Shape("AmberCap_Small", new[] { DomeProfile[0], DomeProfile[2], DomeProfile[4], DomeProfile[5], DomeProfile[7], DomeProfile[9] }, 3, 0.05f, 41, 0f, 0, 10).mesh;
        stems = new MeshBuilder(1);
        var parent = new GameObject("Tree mushrooms (giant and mid)").transform;
        parent.SetParent(grove, false);
        int giants = 0, mids = 0, tries = 0;
        rejects.Clear();
        while ((giants < 16 || mids < 75) && tries++ < 16000)
        {
            // Giants first, so the mid layer fills in round and under them.
            bool giant = giants < 16 && (tries < 7000 || mids >= 75);
            float rr = giant ? Mathf.Sqrt(R(0.12f, 1f)) * (BasinR - 6f) : Mathf.Sqrt(R(0.02f, 1f)) * (BasinR - 3f);
            float a = R(0f, Mathf.PI * 2f);
            Vector2 p = Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
            var s = Make(p, giant, null);
            if (s == null || !Fits(s, blockers, shrooms)) continue;
            Build(s, parent); shrooms.Add(s);
            if (giant) giants++; else mids++;
            // Mid mushrooms often grow in fans of two or three from one spot, leaning apart.
            if (!giant && rng.NextDouble() < 0.45)
                for (int k = rng.Next(1, 3); k > 0; k--)
                {
                    float b = R(0f, 6.28f);
                    var buddy = Make(p + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * R(0.5f, 1.1f), false, s);
                    if (buddy == null || !Fits(buddy, blockers, shrooms)) continue;
                    Build(buddy, parent); shrooms.Add(buddy); mids++;
                }
        }
        Save(parent, "Curved stems", stems, new[] { stemMat }, log);
        log.Add("basin: " + giants + " giant and " + mids + " mid tree mushrooms (" + tries + " tries; rejected " +
            string.Join(", ", rejects.Select(k => k.Key + " " + k.Value)) + "; kinds " +
            string.Join(", ", shrooms.GroupBy(x => x.kind).Select(g => g.Key + " " + g.Count())) + ")");
    }

    private static Shroom Make(Vector2 p, bool giant, Shroom fanOf)
    {
        var s = new Shroom { p = p, giant = giant, buddy = fanOf != null };
        double k = rng.NextDouble();
        s.kind = giant ? (k < 0.35 ? Kind.Flat : k < 0.7 ? Kind.Wavy : k < 0.85 ? Kind.Funnel : Kind.Flat)
                       : (k < 0.22 ? Kind.Dome : k < 0.47 ? Kind.Bell : k < 0.67 ? Kind.Wavy : k < 0.77 ? Kind.Funnel : Kind.Flat);
        s.shape = s.kind == Kind.Flat ? (rng.NextDouble() < 0.5 ? flatA : flatB) : s.kind == Kind.Wavy ? (rng.NextDouble() < 0.5 ? wavyA : wavyB)
            : s.kind == Kind.Funnel ? funnel : s.kind == Kind.Bell ? (rng.NextDouble() < 0.5 ? bell : bellB) : (rng.NextDouble() < 0.5 ? dome : domeB);
        s.R = giant ? R(6f, 12.5f) : s.kind == Kind.Bell ? R(1.2f, 2.8f) : R(1.8f, 4.6f);
        if (fanOf != null) s.R *= R(0.5f, 0.8f);
        float height = giant ? R(17f, 34f) : R(4.5f, 14f);
        if (fanOf != null) height = (fanOf.capY - fanOf.baseY) * R(0.45f, 0.8f);
        s.stemR = giant ? R(0.55f, 0.95f) : R(0.16f, 0.36f) * (fanOf != null ? 0.75f : 1f);
        s.yScale = giant ? R(1.1f, 1.7f) : s.kind == Kind.Bell ? R(1.1f, 1.8f) : R(0.9f, 1.35f);
        s.baseY = Ground(p.x, p.y);
        if (s.baseY > -12f) { Reject("rim"); return null; } // inside the basin, below the rim
        s.capY = s.baseY + height;
        // The stem bends: giants a little, mid ones up to a third of their height, fans away from their parent.
        Vector2 dir = fanOf != null && (p - fanOf.p).sqrMagnitude > 0.01f ? (p - fanOf.p).normalized : Random2();
        float lean = giant ? R(0.03f, 0.14f) * height : R(0.08f, 0.35f) * height;
        if (fanOf != null) lean = R(0.3f, 0.55f) * height;
        s.cp = p + dir * lean;
        return s;
    }

    private static Vector2 Random2() { float a = R(0f, 6.28f); return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }

    private static bool Fits(Shroom s, List<Bounds> blockers, List<Shroom> shrooms)
    {
        // The cap stays clear of the basin walls all round its rim.
        for (int k = 0; k < 12; k++)
        {
            float a = k * Mathf.PI / 6f;
            Vector2 rim = s.cp + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (s.R + 1f);
            if (Ground(rim.x, rim.y) > s.capY - 2.5f) return Reject("wall");
            Vector2 half = s.cp + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (s.R * 0.5f);
            if (Ground(half.x, half.y) > s.capY - 3f) return Reject("wall");
        }
        Vector2 mid = Vector2.Lerp(s.p, s.cp, 0.5f);
        for (int i = 0; i < blockers.Count; i++)
        {
            var b = blockers[i];
            if (Mathf.Min(XZDistance(b, s.p), XZDistance(b, mid)) < s.stemR * 1.6f + 2f) return Reject("stem near piece");
            if (XZDistance(b, s.cp) >= s.R + 2f) continue;
            // Never over a bounce route or ledge; low floor pieces may sit well under a high cap.
            if (strict.Contains(i)) return Reject("over route");
            if (b.max.y > s.capY - 9f) return Reject("over floor piece");
        }
        foreach (var o in shrooms)
        {
            float stem = Vector2.Distance(o.p, s.p);
            bool fan = s.buddy || o.buddy;
            if (stem < (s.stemR + o.stemR) * (fan ? 1.2f : 1.6f) + (fan ? 0.15f : 1.5f)) return Reject("stems");
            float d = Vector2.Distance(o.cp, s.cp);
            if (d < s.R + o.R + 0.8f)
            {
                // Layering is allowed when one cap sits well under the other (room to stand and jump) and the upper
                // stem misses the lower cap.
                Shroom low = s.capY < o.capY ? s : o, high = low == s ? o : s;
                float lowTop = low.capY + TopAt(low.shape.profile, 0f) * low.R * low.yScale;
                if (high.capY - lowTop < 7f) return Reject("cap layers");
                Vector2 highStemAtLow = Vector2.Lerp(high.p, high.cp, Mathf.InverseLerp(high.baseY, high.capY, low.capY));
                if (Vector2.Distance(highStemAtLow, low.cp) < low.R + high.stemR * 1.6f + 0.8f) return Reject("stem through cap");
                if (s.giant && o.giant) return Reject("giants");
            }
        }
        return true;
    }

    private static void Build(Shroom s, Transform parent)
    {
        var go = new GameObject(s.giant ? "Giant amber mushroom (" + s.kind + ")" : "Amber mushroom (" + s.kind + ")").transform;
        go.SetParent(parent, false);
        go.position = new Vector3(s.p.x, s.baseY, s.p.y);
        // Curved stem: a cubic from the foot to the cap with a sideways S.
        Vector3 b0 = new Vector3(s.p.x, s.baseY - 0.4f, s.p.y), b3 = new Vector3(s.cp.x, s.capY + s.R * 0.04f, s.cp.y);
        float h = b3.y - b0.y;
        Vector2 side = Random2() * h * (s.giant ? 0.05f : 0.12f);
        Vector3 b1 = b0 + Vector3.up * h * 0.4f + new Vector3(side.x, 0f, side.y);
        Vector3 b2 = b3 - Vector3.up * h * 0.35f - new Vector3(side.x, 0f, side.y) * 0.5f;
        var path = new List<Vector3>();
        int seg = s.giant ? 14 : 9;
        for (int i = 0; i <= seg; i++)
        {
            float t = i / (float)seg, u = 1f - t;
            path.Add(u * u * u * b0 + 3f * u * u * t * b1 + 3f * u * t * t * b2 + t * t * t * b3);
        }
        float stemR = s.stemR;
        stems.TubeProfile(path, f => stemR * (1f + 0.7f * Mathf.Pow(1f - f, 4f) - 0.18f * f + 0.25f * Mathf.Exp(-Mathf.Pow((f - 0.92f) * 12f, 2f))), s.giant ? 12 : 8, 0);
        // Stem colliders: a capsule along every few segments.
        for (int i = 0; i < seg; i += 3)
        {
            Vector3 a = path[i], c = path[Mathf.Min(i + 3, seg)];
            var piece = new GameObject("Stem collider");
            piece.transform.SetParent(go, false);
            piece.transform.SetPositionAndRotation((a + c) * 0.5f, Quaternion.FromToRotation(Vector3.up, c - a));
            var col = piece.AddComponent<CapsuleCollider>();
            col.radius = s.stemR * (i == 0 ? 1.2f : 0.9f); col.height = (c - a).magnitude + col.radius * 2f;
        }
        Vector3 tangent = (path[seg] - path[seg - 2]).normalized;
        Quaternion tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, tangent, 0.55f)) * Quaternion.Euler(0f, R(0f, 360f), 0f);
        Material capMaterial = s.giant ? (rng.NextDouble() < 0.7 ? capMat : capDeepMat) : (rng.NextDouble() < 0.5 ? capCreamMat : capMat);
        s.cap = Cap(go, "Cap", b3, tilt, s.R, s.yScale, s.shape, capMaterial);
        // About a third of the giants carry smaller shelves lower down the stem.
        if (s.giant && rng.NextDouble() < 0.35)
            foreach (float f in new[] { R(0.55f, 0.65f), R(0.32f, 0.42f) })
            {
                int i = Mathf.RoundToInt(f * seg);
                float tr = s.R * Mathf.Lerp(0.35f, 0.6f, f);
                if (s.capY - path[i].y < 7f + tr * 0.2f) continue;
                Vector3 tt = (path[Mathf.Min(i + 1, seg)] - path[Mathf.Max(i - 1, 0)]).normalized;
                var shape = rng.NextDouble() < 0.5 ? wavyB : flatB;
                var m = Cap(go, "Shelf cap", path[i], Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, tt, 0.4f)) * Quaternion.Euler(0f, R(0f, 360f), 0f),
                    tr, R(0.9f, 1.3f), shape, capDeepMat);
                s.tiers.Add((m, shape, tr, path[i].y));
            }
    }

    private static Matrix4x4 Cap(Transform parent, string name, Vector3 at, Quaternion rotation, float r, float yScale, CapShape shape, Material material)
    {
        var cap = new GameObject(name);
        cap.transform.SetParent(parent, false);
        cap.transform.SetPositionAndRotation(at, rotation);
        cap.transform.localScale = new Vector3(r, r * yScale, r);
        cap.AddComponent<MeshFilter>().sharedMesh = shape.mesh;
        cap.AddComponent<MeshRenderer>().sharedMaterial = material;
        // Convex caps: a smooth lid with no lip or gill edges for the player to wedge against.
        var col = cap.AddComponent<MeshCollider>(); col.sharedMesh = shape.mesh; col.convex = shape.convex;
        return cap.transform.localToWorldMatrix;
    }

    // ---------------- Strands, frills, moss, tiny mushrooms ----------------

    private sealed class MeshBuilder
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Vector2> uv1 = new List<Vector2>();
        public readonly List<int>[] t;
        public MeshBuilder(int subs) { t = new List<int>[subs]; for (int i = 0; i < subs; i++) t[i] = new List<int>(); }

        /// <summary>A tapered tube through the points (radius from start to end).</summary>
        public void Tube(List<Vector3> path, float r0, float r1, int sides, int sub) => TubeProfile(path, f => Mathf.Lerp(r0, r1, f), sides, sub);

        public void TubeProfile(List<Vector3> path, System.Func<float, float> radiusAt, int sides, int sub)
        {
            int start = v.Count;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 fwd = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 side = Vector3.Cross(fwd, Mathf.Abs(fwd.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 up = Vector3.Cross(side, fwd);
                float r = radiusAt(i / (float)(path.Count - 1));
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    Vector3 dir = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    v.Add(path[i] + dir * r); n.Add(dir); uv1.Add(new Vector2(j / (float)sides, 0f));
                }
            }
            for (int i = 0; i < path.Count - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = start + i * sides + j, b = start + i * sides + (j + 1) % sides, c = a + sides, d = b + sides;
                    t[sub].AddRange(new[] { a, c, b, b, c, d });
                }
        }

        public void Add(Mesh mesh, Matrix4x4 m, int sub)
        {
            int start = v.Count;
            var verts = mesh.vertices; var norms = mesh.normals; var u = new List<Vector2>(); mesh.GetUVs(1, u);
            for (int i = 0; i < verts.Length; i++)
            {
                v.Add(m.MultiplyPoint3x4(verts[i])); n.Add(m.MultiplyVector(norms[i]).normalized);
                uv1.Add(i < u.Count ? u[i] : Vector2.zero);
            }
            foreach (int i in mesh.triangles) t[sub].Add(start + i);
        }
    }

    private static Vector3 CapPoint(Shroom s, float t, float angle, bool top) => s.cap.MultiplyPoint3x4(s.shape.Point(t, angle, top));

    private static void Strands(Shroom s, List<Shroom> shrooms, MeshBuilder b)
    {
        int count = s.giant ? rng.Next(40, 80) : rng.Next(4, 14);
        for (int i = 0; i < count; i++)
        {
            float t = rng.NextDouble() < 0.7 ? R(0.72f, 0.97f) : R(0.3f, 0.72f), a = R(0f, Mathf.PI * 2f);
            Vector3 from = CapPoint(s, t, a, false) + Vector3.up * 0.05f;
            float floor = Ground(from.x, from.z);
            foreach (var o in shrooms)
            {
                if (o != s && o.capY < from.y && Vector2.Distance(o.cp, new Vector2(from.x, from.z)) < o.R * 1.05f)
                    floor = Mathf.Max(floor, o.capY + TopAt(o.shape.profile, 0f) * o.R * o.yScale + 0.3f);
                foreach (var tier in o.tiers)
                    if (tier.y < from.y - 0.5f && Vector2.Distance(new Vector2(tier.m.m03, tier.m.m23), new Vector2(from.x, from.z)) < tier.R * 1.05f)
                        floor = Mathf.Max(floor, tier.y + tier.R * 0.4f);
            }
            float room = from.y - floor - 1.2f;
            if (room < 0.6f) continue;
            float length = Mathf.Min(room, (s.giant ? R(1.5f, 9f) : R(0.4f, 2.5f)) * (rng.NextDouble() < 0.15 ? 1.8f : 1f));
            var path = new List<Vector3>();
            float phase = R(0f, 6.28f), swing = R(0.05f, 0.25f);
            int seg = Mathf.Clamp(Mathf.CeilToInt(length / 0.8f), 3, 12);
            for (int k = 0; k <= seg; k++)
            {
                float f = k / (float)seg;
                path.Add(from + new Vector3(Mathf.Sin(phase + f * 3f) * swing * f, -length * f, Mathf.Cos(phase + f * 2.3f) * swing * f));
            }
            b.Tube(path, s.giant ? R(0.035f, 0.07f) : 0.025f, 0.006f, 4, 0);
        }
    }

    private static Mesh frillMesh;

    private static Mesh FrillMesh()
    {
        if (frillMesh != null) return frillMesh;
        // A ruffled cup: a short ring whose rim waves up and down, several petals tall.
        const int sides = 28, rings = 5;
        var v = new List<Vector3>(); var tris = new List<int>();
        for (int i = 0; i <= rings; i++)
        {
            float f = i / (float)rings;
            for (int j = 0; j <= sides; j++)
            {
                float a = j * Mathf.PI * 2f / sides;
                float r = Mathf.Lerp(0.15f, 1f, f), y = f * 0.45f + Mathf.Sin(a * 7f) * 0.22f * f * f;
                v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
            }
        }
        for (int i = 0; i < rings; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * (sides + 1) + j, b = a + 1, c = a + sides + 1, d = c + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
        var mesh = new Mesh { name = "AmberFrill" };
        mesh.SetVertices(v); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
        return frillMesh = mesh;
    }

    private static void Frills(Shroom s, MeshBuilder b)
    {
        int clusters = s.giant ? rng.Next(2, 6) : 1;
        Vector3 up = s.cap.MultiplyVector(Vector3.up).normalized;
        for (int c = 0; c < clusters; c++)
        {
            float t = R(0.1f, 0.75f), a = R(0f, Mathf.PI * 2f);
            int pieces = rng.Next(2, 6);
            for (int k = 0; k < pieces; k++)
            {
                float tt = Mathf.Clamp(t + R(-0.06f, 0.06f), 0.05f, 0.85f), aa = a + R(-0.25f, 0.25f) / Mathf.Max(tt, 0.2f);
                Vector3 at = CapPoint(s, tt, aa, true) - up * 0.06f;
                float size = s.giant ? R(0.25f, 0.8f) : R(0.12f, 0.3f);
                var m = Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, R(0f, 360f), 0f), new Vector3(size, size * R(0.7f, 1.3f), size));
                b.Add(FrillMesh(), m, 0);
            }
        }
    }

    private static Mesh moundMesh;

    private static Mesh Mound(int seed)
    {
        const int lat = 6, lon = 14;
        var random = new System.Random(seed);
        float p1 = (float)random.NextDouble() * 6.28f, p2 = (float)random.NextDouble() * 6.28f;
        var v = new List<Vector3>(); var tris = new List<int>();
        for (int i = 0; i <= lat; i++)
        {
            float f = i / (float)lat; // 0 = top, 1 = skirt below ground
            float polar = f * Mathf.PI * 0.56f;
            for (int j = 0; j <= lon; j++)
            {
                float a = j * Mathf.PI * 2f / lon;
                float lump = 1f + 0.12f * Mathf.Sin(a * 2f + p1) * Mathf.Sin(polar * 2.5f + p2) + 0.07f * Mathf.Sin(a * 5f + p2 + polar * 4f) + 0.05f * Mathf.Sin(a * 9f + p1 * 2f) * Mathf.Sin(polar * 6f);
                v.Add(new Vector3(Mathf.Cos(a) * Mathf.Sin(polar) * lump, Mathf.Cos(polar) * lump - 0.22f, Mathf.Sin(a) * Mathf.Sin(polar) * lump));
            }
        }
        for (int i = 0; i < lat; i++)
            for (int j = 0; j < lon; j++)
            {
                int a = i * (lon + 1) + j, b = a + 1, c = a + lon + 1, d = c + 1;
                tris.AddRange(new[] { a, b, c, b, d, c });
            }
        var mesh = new Mesh { name = "AmberMound" };
        mesh.SetVertices(v); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
        return mesh;
    }

    private static void Moss(List<Bounds> blockers, List<Shroom> shrooms, MeshBuilder b)
    {
        var mounds = new[] { Mound(1), Mound(2), Mound(3), Mound(4) };
        var placed = new List<Vector3>(); // xz + radius
        int target = rimMode ? 520 : 1500, tries = 0;
        while (placed.Count < target && tries++ < 40000)
        {
            Vector2 p;
            // A third gathers round the tree feet, the rest drifts over the floor in patches.
            if (shrooms.Count > 0 && rng.NextDouble() < 0.33)
            {
                var s = shrooms[rng.Next(shrooms.Count)];
                float a = R(0f, 6.28f); p = s.p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (s.stemR * 1.7f + R(0.3f, 3.5f));
            }
            else
            {
                float a = R(0f, 6.28f), rr = rimMode ? R(BasinR + 1f, BasinR + 30f) : Mathf.Sqrt(R(0f, 1f)) * (BasinR + 2f);
                p = Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                if (Mathf.PerlinNoise(p.x * 0.045f + 3f, p.y * 0.045f + 7f) < 0.36f && rng.NextDouble() < 0.8) continue;
            }
            float y = Ground(p.x, p.y);
            if (rimMode ? y < -22f || !RimFree(p, 3f) : y > -24f) continue;
            Vector3 normal = GroundNormal(p.x, p.y);
            if (normal.y < 0.82f) continue; // floor only: moss on the black walls read as floating blobs
            float radius = rng.NextDouble() < 0.12 ? R(2.4f, 4f) : R(0.5f, 2.1f);
            bool clear = true;
            foreach (var bb in blockers) if (bb.min.y < y + 3f && XZDistance(bb, p) < radius * 0.6f + 0.4f) { clear = false; break; }
            if (!clear) continue;
            foreach (var s in shrooms) if (Vector2.Distance(s.p, p) < s.stemR * 1.6f + radius * 0.3f) { clear = false; break; }
            if (!clear) continue;
            foreach (var q in placed) if (Vector2.Distance(new Vector2(q.x, q.y), p) < (q.z + radius) * 0.45f) { clear = false; break; }
            if (!clear) continue;
            placed.Add(new Vector3(p.x, p.y, radius));
            float height = radius * (radius > 2.3f ? R(0.35f, 0.55f) : R(0.45f, 0.85f));
            var m = Matrix4x4.TRS(new Vector3(p.x, y, p.y), Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, R(0f, 360f), 0f),
                new Vector3(radius * R(0.85f, 1.15f), height, radius * R(0.85f, 1.15f)));
            float tone = Mathf.PerlinNoise(p.x * 0.11f, p.y * 0.11f);
            b.Add(mounds[rng.Next(mounds.Length)], m, tone < 0.48f ? 1 : 0);
        }
    }

    private static bool rimMode;
    private static readonly List<Vector3> rimAvoid = new List<Vector3>();

    /// <summary>Rim points that are outside the flower field and not under a low floating stone.</summary>
    private static bool RimFree(Vector2 p, float margin)
    {
        Vector2 f = WorldMapTerrain.FlowerCentre;
        if (new Vector2((p.x - f.x) / 95f, (p.y - f.y) / 85f).magnitude < 1.08f) return false;
        foreach (var a in rimAvoid) if (Vector2.Distance(new Vector2(a.x, a.y), p) < a.z + margin) return false;
        return true;
    }

    /// <summary>
    /// The basin rim spoke a different language (pale bone-like WorldDecor polyps, bladders and sacs). Those are switched
    /// off and the rim gets the basin's own moss and small amber mushrooms, thinning out away from the edge.
    /// </summary>
    private static void RimDressing(Scene scene, Transform grove, List<Bounds> blockers, List<string> log)
    {
        var rim = Find(scene, "Mushroom basin rim");
        if (rim != null && rim.parent != null && rim.parent.name.StartsWith("09 Region decor"))
        {
            if (rim.gameObject.activeSelf) File.AppendAllLines(Backup + "/restore.txt", new[] { "active|" + Path(rim) + "|1" });
            Undo.RecordObject(rim.gameObject, "Amber basin"); rim.gameObject.SetActive(false);
        }
        rimAvoid.Clear();
        var islands = Object.FindFirstObjectByType<SkyIslands>();
        if (islands != null)
            for (int i = 0; i < islands.stones.Length; i++)
                if (islands.stones[i].y - Ground(islands.stones[i].x, islands.stones[i].z) < 6f)
                    rimAvoid.Add(new Vector3(islands.stones[i].x, islands.stones[i].z, islands.radii[i]));
        var moss = new MeshBuilder(2); var tiny = new MeshBuilder(3);
        rimMode = true;
        try { Moss(blockers, new List<Shroom>(), moss); Tiny(blockers, new List<Shroom>(), tiny); }
        finally { rimMode = false; }
        Save(grove, "Rim moss", moss, new[] { mossMat, mossDarkMat }, log);
        Save(grove, "Rim mushroom clusters", tiny, new[] { stemMat, capCreamMat, capMat }, log);
        log.Add("basin: rim WorldDecor (pale polyps/bladders/sacs) switched off" + (rim == null ? " (not found)" : ""));
    }

    private static void Tiny(List<Bounds> blockers, List<Shroom> shrooms, MeshBuilder b)
    {
        int clusters = 0, tries = 0;
        while (clusters < (rimMode ? 110 : 300) && tries++ < 9000)
        {
            Vector2 c;
            if (shrooms.Count > 0 && rng.NextDouble() < 0.45)
            {
                var s = shrooms[rng.Next(shrooms.Count)];
                float a = R(0f, 6.28f); c = s.p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (s.stemR * 1.7f + R(0.2f, 1.5f));
            }
            else
            {
                float a = R(0f, 6.28f); c = Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rimMode ? R(BasinR + 1f, BasinR + 30f) : Mathf.Sqrt(R(0f, 1f)) * (BasinR + 3f));
            }
            float gy = Ground(c.x, c.y);
            if ((rimMode ? gy < -22f || !RimFree(c, 2f) : gy > -22f) || GroundNormal(c.x, c.y).y < 0.8f) continue;
            if (blockers.Any(bb => bb.min.y < gy + 3f && XZDistance(bb, c) < 1.2f)) continue;
            if (shrooms.Any(s => Vector2.Distance(s.p, c) < s.stemR * 1.6f + 0.25f)) continue;
            int count = rng.Next(3, 10);
            float scale = rng.NextDouble() < 0.3 ? R(1.5f, 3f) : 1f;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = c + new Vector2(R(-0.7f, 0.7f), R(-0.7f, 0.7f)) * scale;
                if (shrooms.Any(s => Vector2.Distance(s.p, p) < s.stemR * 1.6f + 0.1f)) continue;
                float y = Ground(p.x, p.y) - 0.05f;
                float h = R(0.15f, 0.9f) * scale, capR = h * R(0.3f, 0.55f);
                Vector3 lean = new Vector3(R(-0.18f, 0.18f), 0f, R(-0.18f, 0.18f)) * h;
                var path = new List<Vector3>();
                for (int k = 0; k <= 4; k++) { float f = k / 4f; path.Add(new Vector3(p.x, y, p.y) + Vector3.up * h * f + lean * f * f); }
                b.Tube(path, capR * 0.28f, capR * 0.2f, 4, 0);
                Vector3 top = path[4];
                var m = Matrix4x4.TRS(top, Quaternion.FromToRotation(Vector3.up, (Vector3.up * h + lean * 2f).normalized) * Quaternion.Euler(0f, R(0f, 360f), 0f),
                    new Vector3(capR, capR * R(0.8f, 1.4f), capR));
                b.Add(capSmall, m, rng.NextDouble() < 0.55 ? 1 : 2);
            }
            clusters++;
        }
    }

    private static void Save(Transform grove, string name, MeshBuilder b, Material[] mats, List<string> log)
    {
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(b.v); mesh.SetNormals(b.n); mesh.SetUVs(0, Enumerable.Repeat(Vector2.zero, b.v.Count).ToList()); mesh.SetUVs(1, b.uv1);
        mesh.subMeshCount = b.t.Length;
        for (int i = 0; i < b.t.Length; i++) mesh.SetTriangles(b.t[i], i);
        mesh.RecalculateBounds();
        string file = "AmberGrove_" + new string(name.Where(char.IsLetter).ToArray());
        var saved = SaveMesh(mesh, file);
        var go = new GameObject(name);
        go.transform.SetParent(grove, false);
        go.AddComponent<MeshFilter>().sharedMesh = saved;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
        r.shadowCastingMode = name.StartsWith("Hanging") ? ShadowCastingMode.Off : ShadowCastingMode.On;
        log.Add("basin: " + name + " " + b.v.Count + " verts");
    }

    private static void Shafts(Transform grove, List<string> log)
    {
        if (shaftMat == null) { log.Add("basin: light shaft shader missing"); return; }
        var parent = new GameObject("Light shafts from the opening").transform;
        parent.SetParent(grove, false);
        var cone = ShaftMesh();
        Vector2[] spots = { new Vector2(-8f, 6f), new Vector2(14f, -10f), new Vector2(-22f, -14f), new Vector2(20f, 18f), new Vector2(2f, 26f) };
        for (int i = 0; i < spots.Length; i++)
        {
            Vector2 p = Centre + spots[i];
            float floor = Ground(p.x, p.y), top = 26f;
            var go = new GameObject("Light shaft " + (i + 1));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(p.x - 6f, top, p.y + 3f), Quaternion.FromToRotation(Vector3.down, new Vector3(0.18f, -1f, -0.09f).normalized));
            float w = R(3.5f, 7f);
            go.transform.localScale = new Vector3(w, top - floor, w);
            go.AddComponent<MeshFilter>().sharedMesh = cone;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = shaftMat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }
        log.Add("basin: " + spots.Length + " light shafts");
    }

    private static Mesh ShaftMesh()
    {
        // Open cone: radius 0.6 at the top (y 0) widening to 1.6 at the floor (y -1), uv.y 0..1 downwards.
        const int sides = 24, rings = 6;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
        for (int i = 0; i <= rings; i++)
            for (int j = 0; j <= sides; j++)
            {
                float f = i / (float)rings, a = j * Mathf.PI * 2f / sides, r = Mathf.Lerp(0.6f, 1.6f, f);
                v.Add(new Vector3(Mathf.Cos(a) * r, -f, Mathf.Sin(a) * r)); uv.Add(new Vector2(j / (float)sides, f));
            }
        for (int i = 0; i < rings; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * (sides + 1) + j, b = a + 1, c = a + sides + 1, d = c + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
        var mesh = new Mesh { name = "AmberShaft" };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
        return SaveMesh(mesh, "AmberShaft");
    }

    // ---------------- Restore ----------------

    private static void BasinRestore(Scene scene, List<string> log)
    {
        var group = Find(scene, BasinGroup);
        if (group == null || !File.Exists(Backup + "/restore.txt")) { log.Add("nothing to restore"); return; }
        var mats = new Dictionary<string, Material>(); var lights = new Dictionary<string, Color>();
        foreach (string line in File.ReadAllLines(Backup + "/restore.txt"))
        {
            var parts = line.Split('|');
            if (parts[0] == "mat") mats[parts[1]] = AssetDatabase.LoadAssetAtPath<Material>(parts[2]);
            else if (parts[0] == "active") { var t = Find(scene, parts[1].Substring(parts[1].LastIndexOf('/') + 1)); if (t != null) t.gameObject.SetActive(true); }
            else if (parts[0] == "light" && !lights.ContainsKey(parts[1]))
            {
                var c = parts[2].Split(',').Select(float.Parse).ToArray();
                lights[parts[1]] = new Color(c[0], c[1], c[2]);
            }
        }
        var grove = Find(scene, GroveName); if (grove != null) Object.DestroyImmediate(grove.gameObject);
        var roots = new List<Transform> { group }; var slope = Find(scene, SlopeGroup); if (slope != null) roots.Add(slope);
        foreach (var root in roots)
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) if (ms[i] != null && mats.TryGetValue(ms[i].name, out var o) && o != null) ms[i] = o;
                r.sharedMaterials = ms;
            }
        foreach (var light in group.GetComponentsInChildren<Light>(true)) if (lights.TryGetValue(Path(light.transform), out var c)) light.color = c;
        EditorSceneManagerMarkDirty(scene);
        log.Add("basin restored");
    }
}
