using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// "alien": the stranger, calmer basin (2026-12-02). Ink-dark bodies with the world's own line pattern, warm light only
/// inside and underneath, pale nets and cages, one colour for "jump here". A handful of heroes spaced out, smaller growths
/// stepping down round each, empty floor between them, and mycelium on the ground tying them together.
/// The amber forest group is switched off, not deleted. "alien-restore" puts it back.
/// </summary>
public static partial class WorldBasinRestyle
{
    private const string AlienFolder = "Assets/Generated/WorldMap/AlienGrove";
    private const string AlienName = "06d Alien fungal grove (2026-12-02)";
    private const string AlienBackup = "Backups/basin-alien-2026-12-02";

    private static Material aCap, aCapPale, aStem, aNet, aCore, aVein, aBounce, aGlowRelic, aStalk;

    private static Material Bloom(string name, int mode, Color top, Color shade, Color line, Color under, Color rim, float lineAmount, float glow, float rings, float rays, float gills = 48f, bool twoSided = false)
    {
        Directory.CreateDirectory(AlienFolder);
        var shader = Shader.Find("Capstone/World/BasinBloom");
        string path = AlienFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader) { name = name }; AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        m.SetFloat("_Mode", mode); m.SetColor("_Top", top); m.SetColor("_Shade", shade); m.SetColor("_Line", line);
        m.SetColor("_Under", under); m.SetColor("_Rim", rim); m.SetFloat("_LineAmount", lineAmount); m.SetFloat("_Glow", glow);
        m.SetFloat("_Rings", rings); m.SetFloat("_Rays", rays); m.SetFloat("_GillCount", gills); m.SetFloat("_Sway", 0f);
        m.SetFloat("_Cull", twoSided ? 0f : 2f); m.SetFloat("_Pulse", 0f); m.SetFloat("_SpotAmount", 0f); m.SetFloat("_PatternRadius", 1f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void AlienMaterials()
    {
        Color ink = new Color(0.17f, 0.15f, 0.25f), inkDark = new Color(0.035f, 0.03f, 0.07f);
        Color bone = new Color(0.8f, 0.78f, 0.88f), boneShade = new Color(0.2f, 0.18f, 0.3f);
        Color warm = new Color(1f, 0.6f, 0.26f), lilac = new Color(0.55f, 0.45f, 0.85f);
        aCap = Bloom("Alien_Cap", 0, ink, inkDark, bone, warm, lilac, 0.6f, 0.7f, 6f, 13f, 60f);
        aCapPale = Bloom("Alien_CapPale", 0, bone, boneShade, new Color(0.12f, 0.1f, 0.2f), warm, lilac, 0.8f, 0.7f, 5f, 11f, 40f);
        aStem = Bloom("Alien_Stem", 1, new Color(0.5f, 0.47f, 0.6f), new Color(0.07f, 0.06f, 0.13f), new Color(0.05f, 0.04f, 0.1f), warm, lilac, 0.7f, 0.35f, 1.6f, 6f);
        aNet = Bloom("Alien_Net", 2, new Color(0.88f, 0.86f, 0.95f), new Color(0.4f, 0.37f, 0.55f), bone, new Color(0.3f, 0.24f, 0.4f), lilac, 0f, 0.4f, 0f, 0f);
        aCore = Bloom("Alien_Core", 2, new Color(1f, 0.66f, 0.3f), new Color(0.85f, 0.36f, 0.12f), bone, warm, new Color(1f, 0.8f, 0.5f), 0f, 0.8f, 0f, 0f);
        aVein = Bloom("Alien_Vein", 1, new Color(0.36f, 0.33f, 0.47f), new Color(0.06f, 0.05f, 0.11f), new Color(0.7f, 0.68f, 0.8f), warm, lilac, 0.15f, 0.3f, 0f, 2f);
        aVein.SetFloat("_Pulse", 0.75f);
        // The one saturated colour in the basin: things you bounce on.
        aBounce = Bloom("Alien_Bounce", 0, new Color(0.95f, 0.26f, 0.22f), new Color(0.4f, 0.05f, 0.11f), new Color(1f, 0.78f, 0.68f), new Color(1f, 0.46f, 0.22f), new Color(1f, 0.55f, 0.5f), 0.4f, 0.9f, 4f, 9f, 30f);
        aGlowRelic = Bloom("Alien_Relic", 2, new Color(1f, 0.86f, 0.6f), new Color(0.8f, 0.5f, 0.25f), bone, warm, Color.white, 0f, 0.9f, 0f, 0f);
        aCore.SetFloat("_SpotAmount", 0.7f); aGlowRelic.SetFloat("_SpotAmount", 0.4f);
        var stalk = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Amber_StalkDecor_0dd4c9.mat");
        if (stalk != null)
        {
            string path = AlienFolder + "/Alien_Stalk.mat";
            aStalk = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (aStalk == null) { aStalk = new Material(stalk) { name = "Alien_Stalk" }; AssetDatabase.CreateAsset(aStalk, path); }
            if (aStalk.HasProperty("_Color")) aStalk.SetColor("_Color", new Color(0.36f, 0.33f, 0.46f));
            if (aStalk.HasProperty("_ShadowColor")) aStalk.SetColor("_ShadowColor", new Color(0.07f, 0.06f, 0.13f));
            EditorUtility.SetDirty(aStalk);
        }
        AssetDatabase.SaveAssets();
    }

    private static Material AlienSwap(Material m)
    {
        if (m == null) return null;
        string n = m.name;
        if (n == "Amber_CapDeep" || n == "MAT_Realm_MushroomBlue" || n == "Alien_Cap") return aCap;
        if (n == "Amber_BounceCap" || n == "BounceShroom") return aBounce;
        if (n == "Amber_GlowMushroom") return aGlowRelic;
        if (n.StartsWith("Amber_StalkDecor")) return aStalk;
        return null;
    }

    private static void Alien(Scene scene, List<string> log)
    {
        EnsureTerrain(log);
        world = Object.FindFirstObjectByType<ProceduralWorld>();
        rng = new System.Random(20261203);
        var group = Find(scene, BasinGroup);
        if (group == null) { log.Add("basin group not found"); return; }
        Directory.CreateDirectory(AlienBackup);
        AlienMaterials();
        var lines = new List<string>();
        var amber = Find(scene, GroveName);
        if (amber != null) amber.gameObject.SetActive(false);
        var old = Find(scene, AlienName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var roots = new List<Transform> { group };
        var slope = Find(scene, SlopeGroup); if (slope != null) roots.Add(slope);
        int swapped = 0;
        foreach (var root in roots)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (amber != null && r.transform.IsChildOf(amber)) continue;
                var mats = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var to = AlienSwap(mats[i]);
                    if (to == aCap && r.GetComponentInParent<BounceShroom>(true) != null) to = aBounce; // everything bouncy speaks one colour
                    if (to == null || to == mats[i]) continue;
                    if (!mats[i].name.StartsWith("Alien_")) lines.Add("ren|" + Path(r.transform) + "|" + r.transform.GetSiblingIndex() + "|" + i + "|" + AssetDatabase.GetAssetPath(mats[i]));
                    mats[i] = to; changed = true;
                }
                if (changed) { r.sharedMaterials = mats; EditorUtility.SetDirty(r); PrefabUtility.RecordPrefabInstancePropertyModifications(r); swapped++; }
            }
            // MushroomTree paints its cap from these fields, so a renderer swap alone would not last.
            foreach (var tree in root.GetComponentsInChildren<MushroomTree>(true))
            {
                var so = new SerializedObject(tree);
                foreach (string field in new[] { "bounceCapMaterial", "solidCapMaterial" })
                {
                    var p = so.FindProperty(field);
                    var to = p == null ? null : AlienSwap(p.objectReferenceValue as Material);
                    if (to == null) continue;
                    if (!p.objectReferenceValue.name.StartsWith("Alien_")) lines.Add("tree|" + Path(tree.transform) + "|" + field + "|" + AssetDatabase.GetAssetPath(p.objectReferenceValue));
                    p.objectReferenceValue = to;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        if (lines.Count > 0) File.AppendAllLines(AlienBackup + "/restore.txt", lines);
        log.Add("alien: " + swapped + " gameplay renderers");

        var grove = new GameObject(AlienName).transform;
        grove.SetParent(group, false); grove.position = Vector3.zero;

        // Everything of the gameplay layout, without the amber group that is switched off.
        var blockers = new List<Bounds>();
        strict.Clear();
        foreach (var root in roots)
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.IsChildOf(grove) || (amber != null && t.IsChildOf(amber))) continue;
                var bounds = new List<Bounds>();
                var c = t.GetComponent<Collider>(); if (c != null && c.bounds.size.sqrMagnitude > 0.01f) bounds.Add(c.bounds);
                var r = t.GetComponent<Renderer>(); if (r != null && !(r is ParticleSystemRenderer)) bounds.Add(r.bounds);
                foreach (var b in bounds)
                {
                    if (b.size.x > 30f || b.size.z > 30f) continue;
                    if (StrictWords.Any(w => Path(t).Contains(w))) strict.Add(blockers.Count);
                    blockers.Add(b);
                }
            }

        var shrooms = GrowAlien(grove, blockers, log);
        AlienVeins(grove, shrooms, log);
        AlienTiny(grove, shrooms, blockers, log);
        AlienRim(scene, grove, log);
        EditorSceneManagerMarkDirty(scene);
    }

    // ---------------- Meshes ----------------

    // Terraced disc: shallow steps like cut agate, a thin lip that lifts, a hollow underside.
    private static readonly Vector2[] TerraceProfile = {
        new Vector2(0f, 0.16f), new Vector2(0.2f, 0.158f), new Vector2(0.24f, 0.12f), new Vector2(0.44f, 0.115f), new Vector2(0.48f, 0.075f),
        new Vector2(0.7f, 0.07f), new Vector2(0.74f, 0.035f), new Vector2(0.92f, 0.04f), new Vector2(1f, 0.065f), new Vector2(0.985f, 0.03f),
        new Vector2(0.8f, -0.03f), new Vector2(0.5f, -0.08f), new Vector2(0.22f, -0.17f), new Vector2(0.08f, -0.3f), new Vector2(0f, -0.3f) };
    // Hood: a tall rounded head over an open, hollow underside.
    private static readonly Vector2[] HoodProfile = {
        new Vector2(0f, 0.95f), new Vector2(0.14f, 0.94f), new Vector2(0.34f, 0.86f), new Vector2(0.52f, 0.7f), new Vector2(0.66f, 0.5f),
        new Vector2(0.78f, 0.28f), new Vector2(0.9f, 0.08f), new Vector2(1f, -0.04f), new Vector2(0.95f, -0.05f), new Vector2(0.72f, 0.1f),
        new Vector2(0.45f, 0.22f), new Vector2(0.15f, 0.26f), new Vector2(0f, 0.26f) };

    private static Mesh AlienMesh(Mesh mesh, string name)
    {
        Directory.CreateDirectory(AlienFolder);
        string path = AlienFolder + "/" + name + ".asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static CapShape AlienShape(string name, Vector2[] profile, int lobes, float lobeAmount, int seed, float rimWave, int waves, int sides = 56)
    {
        var shape = new CapShape { profile = profile, lobes = lobes, lobeAmount = lobeAmount, rimWave = rimWave, waves = waves, phase = (float)new System.Random(seed).NextDouble() * 6.28f };
        var v = new List<Vector3>(); var tris = new List<int>();
        foreach (var p in profile)
            for (int j = 0; j < sides; j++)
            {
                float a = j * Mathf.PI * 2f / sides;
                float wobble = 1f + lobeAmount * Mathf.Sin(a * lobes + shape.phase) + lobeAmount * 0.4f * Mathf.Sin(a * (lobes + 2) + shape.phase * 2f);
                v.Add(new Vector3(Mathf.Cos(a) * p.x * wobble, p.y + shape.Lift(p.x, a), Mathf.Sin(a) * p.x * wobble));
            }
        for (int i = 0; i < profile.Length - 1; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * sides + j, b = i * sides + (j + 1) % sides, c = a + sides, d = b + sides;
                tris.AddRange(new[] { a, b, c, b, d, c });
            }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetUVs(0, Enumerable.Repeat(Vector2.zero, v.Count).ToList()); mesh.SetUVs(1, Enumerable.Repeat(Vector2.zero, v.Count).ToList());
        mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        shape.mesh = AlienMesh(mesh, name);
        return shape;
    }

    /// <summary>Swept tube with uv1 = (around, metres along) and uv0.y = a random phase; parallel-transported so it never twists.</summary>
    private sealed class TubeSet
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>(), uv1 = new List<Vector2>();
        public readonly List<int> t = new List<int>();

        public void Tube(List<Vector3> path, System.Func<float, float> radius, int sides, float startAlong = 0f, float phase = 0f)
        {
            if (path.Count < 2) return;
            int start = v.Count; float along = startAlong;
            Vector3 fwd = (path[1] - path[0]).normalized;
            Vector3 side = Vector3.Cross(fwd, Mathf.Abs(fwd.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 f = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                side = (side - f * Vector3.Dot(side, f)).normalized;
                Vector3 up = Vector3.Cross(side, f);
                if (i > 0) along += (path[i] - path[i - 1]).magnitude;
                float r = radius(i / (float)(path.Count - 1));
                for (int j = 0; j <= sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    Vector3 dir = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    v.Add(path[i] + dir * r); n.Add(dir); uv.Add(new Vector2(0f, phase)); uv1.Add(new Vector2(j / (float)sides, along));
                }
            }
            for (int i = 0; i < path.Count - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = start + i * (sides + 1) + j, b = a + 1, c = a + sides + 1, d = c + 1;
                    t.AddRange(new[] { a, c, b, b, c, d });
                }
        }

        public void Blob(Vector3 centre, Vector3 size, int lon = 10, int lat = 7, float lump = 0f, float phase = 0f)
        {
            int start = v.Count;
            for (int i = 0; i <= lat; i++)
                for (int j = 0; j <= lon; j++)
                {
                    float th = i * Mathf.PI / lat, a = j * Mathf.PI * 2f / lon;
                    Vector3 d = new Vector3(Mathf.Cos(a) * Mathf.Sin(th), Mathf.Cos(th), Mathf.Sin(a) * Mathf.Sin(th));
                    float k = 1f + lump * Mathf.Sin(a * 3f + phase) * Mathf.Sin(th * 2f + phase);
                    v.Add(centre + Vector3.Scale(d, size) * k); n.Add(d); uv.Add(new Vector2(0f, phase)); uv1.Add(Vector2.zero);
                }
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    int a = start + i * (lon + 1) + j, b = a + 1, c = a + lon + 1, d = c + 1;
                    t.AddRange(new[] { a, b, c, b, d, c });
                }
        }
    }

    private static void SaveTubes(Transform parent, string name, TubeSet set, Material material, bool shadows, List<string> log)
    {
        if (set.v.Count == 0) return;
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(set.v); mesh.SetNormals(set.n); mesh.SetUVs(0, set.uv); mesh.SetUVs(1, set.uv1); mesh.SetTriangles(set.t, 0); mesh.RecalculateBounds();
        AlienMesh(mesh, "Alien_" + new string(name.Where(char.IsLetter).ToArray()));
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        log.Add("alien: " + name + " " + set.v.Count + " verts");
    }

    // ---------------- Growths ----------------

    private enum Form { Terrace, Veil, Cage, Crown, Lamp }
    private static TubeSet aStems, aNets, aCores;
    private static CapShape terraceA, terraceB, hoodA, hoodB;

    private static List<Shroom> GrowAlien(Transform grove, List<Bounds> blockers, List<string> log)
    {
        terraceA = AlienShape("AlienTerraceA", TerraceProfile, 3, 0.09f, 5, 0.035f, 3);
        terraceB = AlienShape("AlienTerraceB", TerraceProfile, 2, 0.12f, 17, 0.05f, 4);
        hoodA = AlienShape("AlienHoodA", HoodProfile, 3, 0.04f, 7, 0.05f, 5);
        hoodB = AlienShape("AlienHoodB", HoodProfile, 2, 0.06f, 19, 0.09f, 2);
        aStems = new TubeSet(); aNets = new TubeSet(); aCores = new TubeSet();
        var list = new List<Shroom>(); var forms = new Dictionary<Form, int>();
        var parent = new GameObject("Growths").transform; parent.SetParent(grove, false);
        rejects.Clear();

        // Heroes: few, well apart, each form chosen in turn so neighbours differ.
        var order = new[] { Form.Terrace, Form.Veil, Form.Cage, Form.Terrace, Form.Veil, Form.Crown, Form.Terrace, Form.Cage, Form.Veil };
        var heroes = new List<Shroom>(); int tries = 0;
        while (heroes.Count < order.Length && tries++ < 9000)
        {
            float a = R(0f, 6.28f), rr = Mathf.Sqrt(R(0.06f, 1f)) * (BasinR - 6f);
            Vector2 p = Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
            float gap = tries < 4000 ? 24f : 17f;
            if (heroes.Any(h => Vector2.Distance(h.p, p) < gap)) continue;
            var form = order[heroes.Count];
            var s = AlienMake(p, form, 1f, null);
            if (s == null || !Fits(s, blockers, list)) continue;
            AlienBuild(s, form, parent); list.Add(s); heroes.Add(s);
            forms.TryGetValue(form, out int n); forms[form] = n + 1;
        }
        // Satellites step down in size away from their hero, so each grove reads as one growth.
        foreach (var hero in heroes)
        {
            int want = rng.Next(4, 7), got = 0;
            for (int k = 0; k < 160 && got < want; k++)
            {
                float a = R(0f, 6.28f), d = R(3.5f, 14f);
                Vector2 p = hero.p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                double q = rng.NextDouble();
                var form = q < 0.42 ? Form.Lamp : q < 0.62 ? Form.Veil : q < 0.8 ? Form.Crown : q < 0.9 ? Form.Cage : Form.Terrace;
                var s = AlienMake(p, form, Mathf.Lerp(0.5f, 0.24f, d / 14f) * R(0.85f, 1.15f), hero);
                if (s == null || !Fits(s, blockers, list)) continue;
                AlienBuild(s, form, parent); list.Add(s); got++;
                forms.TryGetValue(form, out int n); forms[form] = n + 1;
            }
        }
        SaveTubes(parent, "Stems and arms", aStems, aStem, true, log);
        SaveTubes(parent, "Nets and cages", aNets, aNet, false, log);
        SaveTubes(parent, "Glowing cores", aCores, aCore, false, log);
        log.Add("alien: heroes " + heroes.Count + " total " + list.Count + " (" + string.Join(", ", forms.Select(f => f.Key + " " + f.Value)) + ") rejects " + string.Join(", ", rejects.Select(k => k.Key + " " + k.Value)));
        return list;
    }

    private static Shroom AlienMake(Vector2 p, Form form, float size, Shroom hero)
    {
        var s = new Shroom { p = p, giant = hero == null, buddy = hero != null };
        s.baseY = Ground(p.x, p.y);
        if (s.baseY > -14f) { Reject("rim"); return null; }
        float height = form == Form.Terrace ? R(22f, 30f) : form == Form.Veil ? R(19f, 25f) : form == Form.Cage ? R(13f, 18f) : form == Form.Crown ? R(12f, 16f) : R(13f, 18f);
        float cap = form == Form.Terrace ? R(8f, 10.5f) : form == Form.Veil ? R(4.4f, 5.6f) : form == Form.Cage ? R(4f, 5.2f) : form == Form.Crown ? R(5.5f, 7f) : R(2.4f, 3.2f);
        s.R = cap * size * (form == Form.Veil ? 1.45f : 1f);
        height *= size;
        s.stemR = (form == Form.Terrace ? 1.05f : form == Form.Lamp ? 0.42f : 0.8f) * Mathf.Lerp(0.35f, 1f, size);
        s.yScale = 1f;
        s.shape = form == Form.Veil || form == Form.Lamp ? (rng.NextDouble() < 0.5 ? hoodA : hoodB) : (rng.NextDouble() < 0.5 ? terraceA : terraceB);
        s.capY = s.baseY + height;
        Vector2 away = hero != null ? (p - hero.p).normalized : Random2();
        s.cp = p + away * height * (form == Form.Lamp ? R(0.28f, 0.4f) : hero != null ? R(0.12f, 0.22f) : R(0.04f, 0.1f));
        return s;
    }

    private static void AlienBuild(Shroom s, Form form, Transform parent)
    {
        float h = s.capY - s.baseY;
        var go = new GameObject((s.giant ? "Hero " : "Growth ") + form).transform;
        go.SetParent(parent, false); go.position = new Vector3(s.p.x, s.baseY, s.p.y);
        Vector3 b0 = new Vector3(s.p.x, s.baseY - 0.5f - s.stemR * 1.1f, s.p.y), b3 = new Vector3(s.cp.x, s.capY, s.cp.y);
        Vector2 side = Random2() * h * (s.giant ? 0.07f : 0.12f);
        Vector3 sway = new Vector3(side.x, 0f, side.y), b1, b2;
        Vector3 outward = new Vector3(s.cp.x - s.p.x, 0f, s.cp.y - s.p.y).normalized;
        b1 = b0 + Vector3.up * h * 0.45f + sway;
        b2 = form == Form.Lamp ? b3 + Vector3.up * h * 0.42f - outward * h * 0.05f : b3 - Vector3.up * h * 0.35f - sway * 0.5f;
        var path = new List<Vector3>(); int seg = s.giant ? 20 : 14;
        for (int i = 0; i <= seg; i++)
        {
            float t = i / (float)seg, u = 1f - t;
            path.Add(u * u * u * b0 + 3f * u * u * t * b1 + 3f * u * t * t * b2 + t * t * t * b3);
        }
        float sr = s.stemR;
        // Flared gripping foot, a waist, a swelling under the head.
        System.Func<float, float> radius = f => sr * (1f + 2f * Mathf.Pow(1f - f, 9f) - 0.3f * f + (form == Form.Lamp ? -0.35f * f : 0.5f * Mathf.Exp(-Mathf.Pow((f - 0.95f) * 9f, 2f)))
            + 0.05f * Mathf.Sin(f * 26f));
        aStems.Tube(path, radius, s.giant ? 18 : 12);
        for (int i = 0; i < seg; i += 3)
        {
            Vector3 a = path[i], c = path[Mathf.Min(i + 3, seg)];
            var piece = new GameObject("Stem collider"); piece.transform.SetParent(go, false);
            piece.transform.SetPositionAndRotation((a + c) * 0.5f, Quaternion.FromToRotation(Vector3.up, c - a));
            var col = piece.AddComponent<CapsuleCollider>(); col.radius = sr * (i == 0 ? 1.3f : 0.85f); col.height = (c - a).magnitude + col.radius * 2f;
        }
        Vector3 tip = (path[seg] - path[seg - 1]).normalized;
        Quaternion spin = Quaternion.Euler(0f, R(0f, 360f), 0f);
        Quaternion tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, tip, 0.35f));
        s.cap = Matrix4x4.TRS(b3, tilt * spin, Vector3.one * s.R);

        if (form == Form.Terrace)
        {
            s.cap = Cap(go, "Cap", b3 + Vector3.up * s.R * 0.12f, tilt * spin, s.R, 1.1f, s.shape, aCap);
            // Two smaller discs lower down, pushed off to alternate sides, with room to stand between them.
            float turn = R(0f, 6.28f);
            foreach (var (f, k) in new[] { (0.66f, 0.56f), (0.36f, 0.38f) })
            {
                int i = Mathf.RoundToInt(f * seg); float r = s.R * k;
                if (s.capY - path[i].y < 6.5f && s.giant) continue;
                if (!s.giant) break;
                Vector3 at = path[i] + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * r * 0.16f; turn += R(2.4f, 3.6f);
                var shape = rng.NextDouble() < 0.5 ? terraceA : terraceB;
                var m = Cap(go, "Lower disc", at, Quaternion.Euler(R(-5f, 5f), R(0f, 360f), R(-5f, 5f)), r, 1f, shape, aCap);
                s.tiers.Add((m, shape, r, at.y));
            }
            HangThreads(s, s.cap, s.shape, s.giant ? 22 : 6);
        }
        else if (form == Form.Veil)
        {
            float r = s.R / 1.45f;
            s.cap = Cap(go, "Hood", b3, tilt * spin, r, 1.15f, s.shape, aCap);
            aCores.Blob(b3 + Vector3.up * r * 0.12f, new Vector3(r * 0.34f, r * 0.22f, r * 0.34f), 14, 9, 0.12f, R(0f, 6f));
            float drop = Mathf.Min(h * 0.46f, 8f * Mathf.Min(1f, r / 4f + 0.2f));
            VeilNet(b3, tilt, r, drop);
        }
        else if (form == Form.Cage)
        {
            Vector3 c = b3 + tilt * Vector3.up * s.R * 0.86f;
            CageNet(c, s.R, tilt * spin);
            aCores.Blob(c, Vector3.one * s.R * 0.4f, 20, 14, 0.16f, R(0f, 6f));
            var col = new GameObject("Cage collider"); col.transform.SetParent(go, false); col.transform.position = c;
            col.AddComponent<SphereCollider>().radius = s.R * 0.98f;
        }
        else if (form == Form.Crown)
        {
            int arms = rng.Next(5, 8); float off = R(0f, 6.28f);
            for (int k = 0; k < arms; k++)
            {
                float a = off + (k + R(-0.18f, 0.18f)) * Mathf.PI * 2f / arms, len = s.R * R(0.85f, 1.1f);
                Vector3 d = tilt * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), up = tilt * Vector3.up;
                var arm = new List<Vector3>(); const int n = 18;
                for (int i = 0; i <= n; i++)
                {
                    // Rises, opens outwards, then the tip curls back in.
                    float f = i / (float)n, o = Mathf.Sin(f * 1.75f) * len, y = len * (0.75f * Mathf.Sin(f * 2.3f) + 0.35f * f * f * f * f);
                    Vector3 twist = Vector3.Cross(up, d) * Mathf.Sin(f * 4f + k) * len * 0.07f;
                    arm.Add(b3 - up * sr * 0.4f + d * o + up * y + twist);
                }
                aStems.Tube(arm, f => sr * Mathf.Lerp(0.62f, 0.1f, Mathf.Pow(f, 0.8f)), 10);
                for (int i = 3; i <= n; i += 2)
                {
                    float f = i / (float)n, br = sr * Mathf.Lerp(0.3f, 0.09f, f);
                    Vector3 dir = (arm[Mathf.Min(i + 1, n)] - arm[i - 1]).normalized;
                    Vector3 inner = Vector3.Cross(dir, Vector3.Cross(up, d)).normalized;
                    if (Vector3.Dot(inner, up) < 0f) inner = -inner;
                    aCores.Blob(arm[i] + inner * sr * Mathf.Lerp(0.55f, 0.1f, f), Vector3.one * br, 8, 6);
                }
            }
            aCores.Blob(b3 + Vector3.up * sr * 0.35f, new Vector3(sr, sr * 0.7f, sr), 14, 9, 0.1f, 1f);
        }
        else
        {
            // Lamp: the stem arcs over and the hood hangs open-side down.
            Quaternion hang = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.down, new Vector3(tip.x, Mathf.Min(tip.y, -0.4f), tip.z).normalized), 0.7f);
            Vector3 at = b3 - hang * Vector3.up * s.R * 0.95f;
            s.cap = Cap(go, "Hanging hood", at, hang * spin, s.R, 1.1f, s.shape, aCapPale);
            aCores.Blob(at + hang * Vector3.up * s.R * 0.16f, Vector3.one * s.R * 0.3f, 12, 8, 0.1f, 2f);
            int threads = rng.Next(3, 7);
            for (int k = 0; k < threads; k++) Thread(at + hang * (Quaternion.Euler(0f, k * 360f / threads + R(-20f, 20f), 0f) * Vector3.right * s.R * R(0.2f, 0.7f)) + Vector3.up * s.R * 0.08f, s.R * R(0.5f, 1.3f), 0.02f + s.R * 0.008f);
        }
    }

    private static void Thread(Vector3 from, float length, float r)
    {
        float floor = Ground(from.x, from.z) + 0.8f;
        length = Mathf.Min(length, from.y - floor);
        if (length < 0.3f) return;
        var path = new List<Vector3>(); float ph = R(0f, 6.28f);
        for (int k = 0; k <= 6; k++) { float f = k / 6f; path.Add(from + new Vector3(Mathf.Sin(ph + f * 2.5f) * 0.1f * f, -length * f, Mathf.Cos(ph + f * 2f) * 0.1f * f)); }
        aNets.Tube(path, f => r * (1f - 0.6f * f), 4);
        aCores.Blob(path[6], Vector3.one * r * 2.6f, 6, 5);
    }

    private static void HangThreads(Shroom s, Matrix4x4 cap, CapShape shape, int count)
    {
        for (int i = 0; i < count; i++)
        {
            // Bunched, not evenly spread: three or four tufts along the rim.
            float a = Mathf.Floor(R(0f, 4f)) * 1.7f + R(-0.4f, 0.4f) + shape.phase, t = R(0.55f, 0.9f);
            Vector3 from = cap.MultiplyPoint3x4(shape.Point(t, a, false)) + Vector3.up * 0.1f;
            if (s.tiers.Any(o => Vector2.Distance(new Vector2(o.m.m03, o.m.m23), new Vector2(from.x, from.z)) < o.R * 1.15f)) continue;
            Thread(from, s.giant ? R(1.5f, 7f) : R(0.5f, 1.8f), s.giant ? R(0.035f, 0.06f) : 0.025f);
        }
    }

    /// <summary>Skirt of diamond net (two families of slanted threads) that flares and gathers again at the hem.</summary>
    private static void VeilNet(Vector3 top, Quaternion tilt, float r, float drop)
    {
        int threads = r > 3f ? 26 : 14, n = r > 3f ? 22 : 12; float off = R(0f, 6.28f), p1 = R(0f, 6.28f);
        float width = 0.012f + r * 0.0095f;
        Vector3 At(float a, float f)
        {
            float flare = Mathf.Lerp(0.84f, 1.4f, Mathf.Sin(f * 1.9f) / Mathf.Sin(1.9f) * 0.55f + f * 0.45f);
            float fold = 1f + 0.09f * f * Mathf.Sin(a * 5f + p1) + 0.05f * f * Mathf.Sin(a * 9f + p1 * 2f);
            float len = drop * (0.86f + 0.14f * Mathf.Sin(a * 3f + p1));
            return top + tilt * new Vector3(Mathf.Cos(a) * r * flare * fold, 0.02f * r - len * f, Mathf.Sin(a) * r * flare * fold);
        }
        for (int dir = -1; dir <= 1; dir += 2)
            for (int k = 0; k < threads; k++)
            {
                float a0 = off + k * Mathf.PI * 2f / threads; var path = new List<Vector3>();
                for (int i = 0; i <= n; i++) { float f = i / (float)n; path.Add(At(a0 + dir * f * (r > 3f ? 1f : 0.75f) + 0.05f * Mathf.Sin(f * 9f + k), f)); }
                aNets.Tube(path, f => width * (1.25f - 0.55f * f), 4);
            }
        var hem = new List<Vector3>();
        for (int i = 0; i <= 72; i++) hem.Add(At(off + i * Mathf.PI * 2f / 72f, 1f));
        aNets.Tube(hem, f => width * 1.1f, 5);
    }

    /// <summary>Hollow cage: thick wavering ribs spiralling both ways from pole to pole.</summary>
    private static void CageNet(Vector3 c, float r, Quaternion q)
    {
        int ribs = r > 3f ? 8 : 6; float p = R(0f, 6.28f);
        for (int dir = -1; dir <= 1; dir += 2)
            for (int k = 0; k < ribs; k++)
            {
                var path = new List<Vector3>(); float a0 = k * Mathf.PI * 2f / ribs + p; const int n = 28;
                for (int i = 0; i <= n; i++)
                {
                    float f = i / (float)n, th = Mathf.Lerp(0.06f, Mathf.PI - 0.06f, f), a = a0 + dir * (f - 0.5f) * 1.9f + 0.19f * Mathf.Sin(f * 5f + k * 2.3f + dir) + 0.1f * Mathf.Sin(f * 13f + k * 1.1f);
                    float k2 = r * (1f + 0.1f * Mathf.Sin(a * 2f + th * 2f + p) + 0.05f * Mathf.Sin(a * 5f - th * 3f));
                    path.Add(c + q * new Vector3(Mathf.Cos(a) * Mathf.Sin(th) * k2, Mathf.Cos(th) * k2 * 0.94f, Mathf.Sin(a) * Mathf.Sin(th) * k2));
                }
                aNets.Tube(path, f => r * 0.046f * (1.25f - 0.65f * Mathf.Sin(f * Mathf.PI) + 0.2f * Mathf.Sin(f * 17f + k * 1.7f)), 8);
            }
    }

    // ---------------- Ground ----------------

    private static void AlienVeins(Transform grove, List<Shroom> shrooms, List<string> log)
    {
        var set = new TubeSet(); int count = 0;
        void Vein(Vector2 p, float heading, float length, float r, int depth, Vector2? goal)
        {
            var path = new List<Vector3>(); const float step = 0.7f; float phase = R(0f, 1f), bendSeed = R(0f, 100f), walked = 0f, lastY = float.NaN;
            while (walked < length)
            {
                float y = Ground(p.x, p.y);
                if (!float.IsNaN(lastY) && Mathf.Abs(y - lastY) > step * 0.85f) break; // no climbing up steep rock
                lastY = y;
                float f = walked / length;
                path.Add(new Vector3(p.x, y + (depth == 0 && !goal.HasValue ? 1.5f * r * Mathf.Exp(-walked * 0.8f) : 0f) - 0.25f * r, p.y));
                heading += (Mathf.PerlinNoise(walked * 0.16f, bendSeed) - 0.47f) * 0.42f;
                if (goal.HasValue)
                {
                    Vector2 g = goal.Value - p; if (g.magnitude < 1.4f) break;
                    heading = Mathf.Deg2Rad * Mathf.LerpAngle(heading * Mathf.Rad2Deg, Mathf.Atan2(g.y, g.x) * Mathf.Rad2Deg, 0.1f);
                }
                p += new Vector2(Mathf.Cos(heading), Mathf.Sin(heading)) * step; walked += step;
                if (depth < 2 && walked > 2f && rng.NextDouble() < (goal.HasValue ? 0.05 : 0.11))
                    Vein(p, heading + (rng.NextDouble() < 0.5 ? -1f : 1f) * R(0.5f, 0.95f), (length - walked) * R(0.35f, 0.6f) + 1.5f, r * (1f - f) * 0.6f + 0.02f, depth + 1, null);
            }
            if (path.Count < 4) return;
            set.Tube(path, f => goal.HasValue ? r * (0.6f + 0.4f * Mathf.Abs(f * 2f - 1f)) * Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, (1f - f) * 12f)) : Mathf.Max(0.015f, r * (1f - f) * (1f + 0.5f * Mathf.Exp(-f * 14f))), depth == 0 ? 7 : 5, 0f, phase); count++;
        }
        foreach (var s in shrooms)
        {
            int roots = s.giant ? rng.Next(6, 9) : 4; float off = R(0f, 6.28f);
            for (int k = 0; k < roots; k++)
            {
                float a = off + (k + R(-0.25f, 0.25f)) * Mathf.PI * 2f / roots;
                Vein(s.p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s.stemR * 0.9f, a, s.giant ? R(9f, 20f) : R(2f, 5f), s.stemR * (s.giant ? 0.5f : 0.4f), s.giant ? 0 : 1, null);
            }
        }
        // Trunk lines between neighbouring heroes (nearest first, a tree: no closed loops).
        var heroes = shrooms.Where(s => s.giant).ToList(); var linked = new List<Shroom>();
        if (heroes.Count > 0) linked.Add(heroes[0]);
        while (linked.Count < heroes.Count)
        {
            var best = (from a in linked from b in heroes where !linked.Contains(b) orderby Vector2.Distance(a.p, b.p) select (a, b)).First();
            Vector2 d = best.b.p - best.a.p;
            Vein(best.a.p, Mathf.Atan2(d.y, d.x) + R(-0.5f, 0.5f), d.magnitude * 1.8f, 0.3f, 0, best.b.p);
            linked.Add(best.b);
        }
        SaveTubes(grove, "Mycelium veins", set, aVein, false, log);
        log.Add("alien: " + count + " veins");
    }

    private static void Sprout(Vector2 p, float h, TubeSet stems, TubeSet beads)
    {
        float y = Ground(p.x, p.y) - 0.06f; Vector2 lean = Random2() * h * R(0.05f, 0.3f);
        var path = new List<Vector3>();
        for (int k = 0; k <= 6; k++) { float f = k / 6f; path.Add(new Vector3(p.x + lean.x * f * f, y + h * Mathf.Sin(f * 1.45f), p.y + lean.y * f * f)); }
        stems.Tube(path, f => h * Mathf.Lerp(0.05f, 0.022f, f), 5);
        float r = h * R(0.06f, 0.11f);
        beads.Blob(path[6], new Vector3(r, r * 1.25f, r), 8, 6);
    }

    private static void AlienTiny(Transform grove, List<Shroom> shrooms, List<Bounds> blockers, List<string> log)
    {
        var stems = new TubeSet(); var beads = new TubeSet(); int clusters = 0, tries = 0;
        while (clusters < 70 && tries++ < 4000)
        {
            var s = shrooms[rng.Next(shrooms.Count)]; float a = R(0f, 6.28f);
            Vector2 c = s.p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (s.stemR * 2f + R(0.4f, s.giant ? 7f : 2.5f));
            float gy = Ground(c.x, c.y);
            if (gy > -22f || blockers.Any(b => b.min.y < gy + 3f && XZDistance(b, c) < 1.4f)) continue;
            int n = rng.Next(4, 11); float spread = R(0.4f, 1.3f);
            for (int i = 0; i < n; i++)
            {
                Vector2 p = c + Random2() * spread * Mathf.Sqrt(R(0f, 1f));
                if (shrooms.Any(o => Vector2.Distance(o.p, p) < o.stemR * 1.8f)) continue;
                Sprout(p, R(0.25f, 1.1f), stems, beads);
            }
            clusters++;
        }
        SaveTubes(grove, "Sprout stalks", stems, aStem, false, log);
        SaveTubes(grove, "Sprout beads", beads, aCore, false, log);
    }

    private static void AlienRim(Scene scene, Transform grove, List<string> log)
    {
        rimAvoid.Clear();
        var climb = Find(scene, "07b Sky climb level");
        if (climb != null)
            foreach (var r in climb.GetComponentsInChildren<Renderer>(true))
                if (r.bounds.size.x < 40f && r.bounds.min.y - Ground(r.bounds.center.x, r.bounds.center.z) < 6f)
                    rimAvoid.Add(new Vector3(r.bounds.center.x, r.bounds.center.z, Mathf.Max(r.bounds.extents.x, r.bounds.extents.z)));
        var stems = new TubeSet(); var beads = new TubeSet(); int n = 0, tries = 0;
        while (n < 16 && tries++ < 3000)
        {
            float a = R(0f, 6.28f), rr = BasinR + R(3f, 20f);
            Vector2 c = Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
            if (Ground(c.x, c.y) < -22f || !RimFree(c, 4f) || GroundNormal(c.x, c.y).y < 0.8f) continue;
            int count = rng.Next(5, 12);
            for (int i = 0; i < count; i++) Sprout(c + Random2() * R(0.2f, 2.2f), R(0.5f, 2.6f), stems, beads);
            n++;
        }
        SaveTubes(grove, "Rim sprout stalks", stems, aStem, false, log);
        SaveTubes(grove, "Rim sprout beads", beads, aCore, false, log);
        log.Add("alien: rim clusters " + n + " avoid " + rimAvoid.Count);
    }

    // ---------------- Restore ----------------

    private static void AlienRestore(Scene scene, List<string> log)
    {
        var group = Find(scene, BasinGroup);
        var old = Find(scene, AlienName); if (old != null) Object.DestroyImmediate(old.gameObject);
        var amber = Find(scene, GroveName); if (amber != null) amber.gameObject.SetActive(true);
        var roots = new List<Transform> { group }; var slope = Find(scene, SlopeGroup); if (slope != null) roots.Add(slope);
        var renderers = roots.SelectMany(r => r.GetComponentsInChildren<Renderer>(true)).GroupBy(r => Path(r.transform) + "|" + r.transform.GetSiblingIndex()).ToDictionary(g => g.Key, g => g.ToList());
        var trees = roots.SelectMany(r => r.GetComponentsInChildren<MushroomTree>(true)).GroupBy(t => Path(t.transform)).ToDictionary(g => g.Key, g => g.ToList());
        int n = 0;
        foreach (string line in File.ReadAllLines(AlienBackup + "/restore.txt").Distinct())
        {
            var p = line.Split('|');
            if (p[0] == "ren" && renderers.TryGetValue(p[1] + "|" + p[2], out var rs))
                foreach (var r in rs) { var ms = r.sharedMaterials; ms[int.Parse(p[3])] = AssetDatabase.LoadAssetAtPath<Material>(p[4]); r.sharedMaterials = ms; EditorUtility.SetDirty(r); n++; }
            else if (p[0] == "tree" && trees.TryGetValue(p[1], out var ts))
                foreach (var t in ts) { var so = new SerializedObject(t); so.FindProperty(p[2]).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(p[3]); so.ApplyModifiedPropertiesWithoutUndo(); n++; }
        }
        EditorSceneManagerMarkDirty(scene);
        log.Add("alien restored " + n);
    }
}
