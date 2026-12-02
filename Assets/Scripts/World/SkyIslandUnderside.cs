using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Scene_World's crystal sky island underside (Daniel 2026-11-30): rock in the world's own ground material with
/// clusters of clear quartz prisms growing out of it, instead of the big faceted gem plates.
/// When Play starts: the "Giant ore gem" (group "08b Giant ore gem", built by Editor/WorldMapIslandCrystals) keeps
/// its shape but is drawn entirely in the ProceduralWorld's inner (underground) material; its loose shards and coloured glow
/// lights are hidden; quartz clusters (hexagonal prisms with pointed tips, a few tall ones and many small ones at
/// different angles) are grown on the faces that look sideways or down, in Resources/SkyIslandQuartz (refracting
/// clear crystal, shader Capstone/ArtDirection/Crystal). The scene is not changed; UseRockAndQuartz = false shows
/// the old gem.
/// </summary>
public static class SkyIslandUnderside
{
    public static bool UseRockAndQuartz = true;
    private const string GemName = "Giant ore gem";
    private const string GroupName = "08b Giant ore gem";
    private const int Clusters = 160;
    /// <summary>Crystal size (1 = the 2026-11-30 version, which Daniel found too big).</summary>
    public static float SizeScale = 0.55f;
    private const int Seed = 3011;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Apply()
    {
        if (!UseRockAndQuartz) return;
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        if (world == null) return;
        var field = typeof(ProceduralWorld).GetField("innerMaterial",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var rock = field != null ? field.GetValue(world) as Material : null;
        var quartz = Resources.Load<Material>("SkyIslandQuartz");
        if (rock == null) return;
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.name != GemName || r.transform.parent == null || !r.transform.parent.name.StartsWith(GroupName)) continue;
            Transform group = r.transform.parent;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = rock;
            r.sharedMaterials = mats;
            foreach (Transform child in group)
            {
                if (child.name.StartsWith("Loose gem shards")) child.gameObject.SetActive(false);
                if (child.GetComponent<Light>() != null) child.gameObject.SetActive(false);
            }
            Mesh gem = r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
            if (quartz != null && gem != null && gem.isReadable) GrowQuartz(group, r.transform, gem, quartz);
        }
    }

    // Quartz clusters on the gem's faces that look sideways or down.
    private static void GrowQuartz(Transform group, Transform gemTransform, Mesh gem, Material quartz)
    {
        Vector3[] v = gem.vertices;
        int[] t = gem.triangles;
        // Candidate faces with their area (bigger faces get more clusters).
        var faces = new List<(Vector3 a, Vector3 b, Vector3 c, Vector3 n, float area)>();
        float total = 0f;
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = gemTransform.TransformPoint(v[t[i]]), b = gemTransform.TransformPoint(v[t[i + 1]]), c = gemTransform.TransformPoint(v[t[i + 2]]);
            Vector3 cross = Vector3.Cross(b - a, c - a);
            float area = cross.magnitude * 0.5f;
            if (area < 1f) continue;
            Vector3 n = cross.normalized;
            if (n.y > 0.35f) continue;
            faces.Add((a, b, c, n, area));
            total += area;
        }
        if (faces.Count == 0) return;

        var random = new System.Random(Seed);
        float R() => (float)random.NextDouble();
        var verts = new List<Vector3>();
        var tris = new List<int>();
        Vector3 origin = gemTransform.position;
        for (int k = 0; k < Clusters; k++)
        {
            // Area-weighted face, random point on it.
            float pick = R() * total;
            var f = faces[0];
            foreach (var face in faces) { pick -= face.area; if (pick <= 0f) { f = face; break; } }
            float u = R(), w = R();
            if (u + w > 1f) { u = 1f - u; w = 1f - w; }
            Vector3 at = f.a + (f.b - f.a) * u + (f.c - f.a) * w;
            // Clusters hang a little more downward than the face, so they read as growing under the island.
            Vector3 up = (f.n + Vector3.down * 0.6f).normalized;
            float size = Mathf.Lerp(1.1f, 2.4f, R() * R()) * (k < 12 ? 1.8f : 1f) * SizeScale;
            Cluster(verts, tris, at - origin, up, size, random);
        }
        var mesh = new Mesh { name = "Sky island quartz", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var go = new GameObject("Quartz clusters (runtime)", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(group, false);
        go.transform.position = origin;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = quartz;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // One cluster: a few tall prisms near the axis and many small ones round them, at different angles.
    private static void Cluster(List<Vector3> verts, List<int> tris, Vector3 at, Vector3 up, float size, System.Random random)
    {
        float R() => (float)random.NextDouble();
        Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 side2 = Vector3.Cross(up, side);
        int tall = 2 + random.Next(3), small = 12 + random.Next(12);
        for (int i = 0; i < tall + small; i++)
        {
            bool big = i < tall;
            float spread = big ? 0.25f : 0.75f;
            float angle = R() * Mathf.PI * 2f;
            Vector3 tilt = (side * Mathf.Cos(angle) + side2 * Mathf.Sin(angle)) * R() * spread;
            Vector3 dir = (up + tilt).normalized;
            Vector3 offset = (side * (R() - 0.5f) + side2 * (R() - 0.5f)) * size * (big ? 1.2f : 3.2f);
            float length = size * (big ? Mathf.Lerp(7f, 13f, R()) : Mathf.Lerp(1.5f, 4.5f, R()));
            float radius = size * (big ? Mathf.Lerp(0.9f, 1.4f, R()) : Mathf.Lerp(0.3f, 0.7f, R()));
            // Base sunk into the rock.
            Prism(verts, tris, at + offset - dir * radius * 1.5f, dir, length, radius, R() * 60f);
        }
    }

    // Hexagonal prism with a pointed tip, flat shaded (each face has its own vertices).
    private static void Prism(List<Vector3> verts, List<int> tris, Vector3 basePoint, Vector3 dir, float length, float radius, float twist)
    {
        Quaternion q = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, twist);
        float tipLength = radius * 1.6f;
        Vector3 Ring(int i, float along, float r)
        {
            float a = i * Mathf.PI / 3f;
            return basePoint + q * new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, along);
        }
        Vector3 tip = basePoint + q * new Vector3(0f, 0f, length);
        for (int i = 0; i < 6; i++)
        {
            int j = (i + 1) % 6;
            Vector3 b0 = Ring(i, 0f, radius), b1 = Ring(j, 0f, radius);
            Vector3 t0 = Ring(i, length - tipLength, radius), t1 = Ring(j, length - tipLength, radius);
            Quad(verts, tris, b0, b1, t1, t0);
            Tri(verts, tris, t0, t1, tip);
        }
    }

    private static void Quad(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Tri(verts, tris, a, b, c);
        Tri(verts, tris, a, c, d);
    }

    private static void Tri(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
    {
        int s = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c);
        tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
    }
}
