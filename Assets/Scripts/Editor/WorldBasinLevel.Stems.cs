using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// `stemcheck` (read-only) / `stemfix`: Daniel 2026-12-06: "many mushrooms still have no stems". Every separate cap
/// object in and round the basin (Alien cap, pale cap or bounce materials, any group) is checked against the stem and
/// stalk geometry actually drawn (vertices of every renderer with a stem or stalk material, merged meshes included).
/// A cap with no stem vertex under its centre is stemless; `stemfix` gives each one a stem down to the ground under it
/// (one merged mesh "Added stems" in group 06e, capsule colliders on stems over 3.5 m) and leaves caps with no ground
/// within 80 m alone. List in Logs/BasinStemless.txt.
/// </summary>
public static partial class WorldBasinLevel
{
    private static void Stems(Scene scene, List<string> log, bool fix)
    {
        EnsureTerrain(log);
        var stemPoints = new Dictionary<Vector2Int, List<Vector3>>();
        int stemRenderers = 0;
        var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false)).ToList();
        foreach (MeshRenderer r in all)
        {
            Material m = r.sharedMaterial;
            if (m == null || !(m.name.Contains("Stem") || m.name.Contains("Stalk"))) continue;
            Bounds b = r.bounds;
            if ((new Vector2(b.center.x, b.center.z) - Centre).magnitude > 200f) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            stemRenderers++;
            Matrix4x4 w = r.transform.localToWorldMatrix;
            foreach (Vector3 v in mf.sharedMesh.vertices)
            {
                Vector3 p = w.MultiplyPoint3x4(v);
                var key = new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z));
                if (!stemPoints.TryGetValue(key, out var list)) stemPoints[key] = list = new List<Vector3>();
                list.Add(p);
            }
        }
        bool HasStem(Vector3 c, float reach, float below)
        {
            int k = Mathf.CeilToInt(reach);
            for (int x = -k; x <= k; x++)
                for (int z = -k; z <= k; z++)
                    if (stemPoints.TryGetValue(new Vector2Int(Mathf.FloorToInt(c.x) + x, Mathf.FloorToInt(c.z) + z), out var list))
                        foreach (Vector3 p in list)
                            if (p.y < c.y + 0.3f && p.y > c.y - below && new Vector2(p.x - c.x, p.z - c.z).magnitude < reach) return true;
            return false;
        }

        var report = new List<string>();
        var perGroup = new Dictionary<string, int>();
        var added = new Pile();
        Transform group = FindGroup(scene);
        Transform colliders = null;
        Material stemMaterial = AssetDatabase.LoadAssetAtPath<Material>(AlienFolder + "Alien_Stem.mat");
        int caps = 0, stemless = 0, fixedCount = 0, noGround = 0;
        foreach (MeshRenderer r in all)
        {
            Material m = r.sharedMaterial;
            if (m == null || !(m.name == "Alien_Cap" || m.name == "Alien_CapPale" || m.name == "Alien_Bounce")) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount > 3000) continue; // merged small caps
            Bounds b = r.bounds;
            if ((new Vector2(b.center.x, b.center.z) - Centre).magnitude > 200f || b.size.magnitude > 60f) continue;
            caps++;
            float capR = Mathf.Max(b.extents.x, b.extents.z);
            Vector3 under = new Vector3(b.center.x, b.min.y + b.size.y * 0.35f, b.center.z);
            if (HasStem(under, Mathf.Max(0.5f, capR * 0.45f), b.size.y + 2.5f)) continue;
            // Resting on something solid right under it (a shelf, a ridge, the ground) is not floating either.
            if (Physics.Raycast(new Vector3(b.center.x, b.min.y + 0.05f, b.center.z), Vector3.down, out RaycastHit near, 0.8f, ~0, QueryTriggerInteraction.Ignore)
                && !near.collider.transform.IsChildOf(r.transform)) continue;
            stemless++;
            string path = Path(r.transform.parent != null ? r.transform.parent : r.transform);
            perGroup[path] = perGroup.TryGetValue(path, out int n) ? n + 1 : 1;
            Vector3 foot = Vector3.zero;
            bool ground = false;
            foreach (RaycastHit h in Physics.RaycastAll(new Vector3(b.center.x, b.min.y, b.center.z), Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (h.collider.transform.IsChildOf(r.transform)) continue;
                var hr = h.collider.GetComponent<MeshRenderer>();
                if (hr == null && h.collider is CapsuleCollider) continue; // another stem's collider
                if (hr != null && hr.sharedMaterial != null && hr.sharedMaterial.name.StartsWith("Alien_Cap")) continue;
                foot = h.point; ground = true; break;
            }
            report.Add($"{(ground ? (b.min.y - foot.y).ToString("0.0") + " m" : "no ground")}  {Path(r.transform)} at ({b.center.x:0},{b.center.y:0},{b.center.z:0}) r {capR:0.0}");
            if (!ground) { noGround++; continue; }
            if (!fix || group == null) continue;
            Vector3 top = new Vector3(b.center.x, b.min.y + b.size.y * 0.45f, b.center.z);
            float stemR = Mathf.Max(0.08f, capR * 0.2f);
            added.parts.Add(new CombineInstance { mesh = Stem(foot - Vector3.up * 0.3f, top, stemR), transform = Matrix4x4.identity });
            if (top.y - foot.y > 3.5f)
            {
                if (colliders == null)
                {
                    colliders = new GameObject("Added stem colliders").transform;
                    colliders.SetParent(group, false);
                }
                var trunk = new GameObject("Stalk collider", typeof(CapsuleCollider));
                trunk.transform.SetParent(colliders, false);
                trunk.transform.SetPositionAndRotation((foot + top) * 0.5f, Quaternion.identity);
                var cc = trunk.GetComponent<CapsuleCollider>(); cc.radius = stemR; cc.height = top.y - foot.y;
            }
            fixedCount++;
        }
        if (fix && group != null)
        {
            Transform old = group.Find("Added stems");
            if (old != null && added.parts.Count > 0) Object.DestroyImmediate(old.gameObject);
            if (added.parts.Count > 0) Merge(group, "Added stems", added, stemMaterial);
            if (fixedCount > 0) EditorSceneManagerMarkDirty(scene);
        }
        System.IO.File.WriteAllLines("Logs/BasinStemless.txt", report);
        log.Add($"stem renderers {stemRenderers}, caps {caps}, stemless {stemless} (no ground {noGround}){(fix ? ", stems added " + fixedCount : "")}");
        foreach (var p in perGroup.OrderByDescending(p => p.Value).Take(25)) log.Add($"  {p.Value,4} {p.Key}");
    }
}
