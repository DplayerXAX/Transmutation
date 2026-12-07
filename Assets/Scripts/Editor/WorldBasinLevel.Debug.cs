using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class WorldBasinLevel
{
    private static void DebugStem(string arg, Scene scene, List<string> log)
    {
        float[] q = arg.Split(',').Select(float.Parse).ToArray();
        var c = new Vector3(q[0], q[1], q[2]);
        foreach (MeshRenderer r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false)))
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || r.sharedMaterial == null) continue;
            Bounds b = r.bounds;
            if (b.SqrDistance(c) > 25f) continue;
            if (!mf.sharedMesh.isReadable) { log.Add($"{Path(r.transform)} {r.sharedMaterial.name} not readable"); continue; }
            Vector3 best = Vector3.zero; float bd = 1e9f;
            Matrix4x4 w = r.transform.localToWorldMatrix;
            foreach (Vector3 v in mf.sharedMesh.vertices) { Vector3 p = w.MultiplyPoint3x4(v); float d = (p - c).sqrMagnitude; if (d < bd) { bd = d; best = p; } }
            if (bd < 36f) log.Add($"{Path(r.transform)} {r.sharedMaterial.name} nearest vertex {best} d {Mathf.Sqrt(bd):0.0}");
        }
    }

    private static void DebugMissing(Scene scene, List<string> log)
    {
        Transform g = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == MazeName);
        int missing = 0, ok = 0;
        foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) { missing++; if (missing < 15) log.Add("missing " + Path(mf.transform)); }
            else if (mf.name.StartsWith("Stems") || mf.name.StartsWith("Giant")) { ok++; if (ok < 8) log.Add($"ok {Path(mf.transform)} {mf.sharedMesh.name} {AssetDatabase.GetAssetPath(mf.sharedMesh)}"); }
        }
        log.Add($"missing {missing}, stem meshes ok {ok}");
    }

    private static void DebugGiants(Scene scene, List<string> log)
    {
        Transform g = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Giant canopy");
        if (g == null) { log.Add("no giant canopy"); return; }
        var caps = g.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Giant cap").Take(4).ToList();
        var trunks = g.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Giant stalk").Take(4).ToList();
        foreach (var t in caps) log.Add($"cap {t.position}");
        for (Transform p = g.Find("Giant stalks"); p != null; p = p.parent) log.Add($"chain {p.name} localPos {p.localPosition} rot {p.localEulerAngles} scale {p.localScale}");
        var gs = g.Find("Giant stalks").GetComponent<MeshFilter>().sharedMesh;
        Vector3 c0 = caps[0].position; float bd = 1e9f; Vector3 best = Vector3.zero;
        foreach (var v in gs.vertices) { float d = (new Vector2(v.x - c0.x, v.z - c0.z)).sqrMagnitude; if (d < bd) { bd = d; best = v; } }
        log.Add($"nearest raw vertex to first cap xz: {best} d {Mathf.Sqrt(bd):0.0}");
        foreach (var t in trunks) log.Add($"trunk {t.position} top {(t.position + t.up * t.GetComponent<CapsuleCollider>().height * 0.5f)}");
        foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true).Where(m => !m.name.StartsWith("Giant cap")))
            log.Add($"{mf.name}: mesh {(mf.sharedMesh ? mf.sharedMesh.name + " v" + mf.sharedMesh.vertexCount + " readable " + mf.sharedMesh.isReadable + " bounds " + mf.sharedMesh.bounds : "NULL")} active {mf.gameObject.activeInHierarchy} rend {mf.GetComponent<MeshRenderer>().enabled}");
    }
}
