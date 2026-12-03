using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Batch probe for how the bone mother sits in Scene_World's crack (isolated copy only, never saves):
/// -executeMethod MotherCrackProbe.Run -motherOut name. Plays the scene, then writes the slot's cross sections, her spine
/// points with the gap to each wall, and pictures to ArtCaptures/MotherCrack/name*.
/// </summary>
[InitializeOnLoad]
public static class MotherCrackProbe
{
    private const string Key = "MotherCrackProbe.Active", Folder = "ArtCaptures/MotherCrack";
    private static double builtAt = -1;

    static MotherCrackProbe()
    {
        if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
    }

    private static string Name
    {
        get { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-motherOut"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : "probe"; }
    }

    public static void Run()
    {
        if (!Application.isBatchMode) return;
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        SessionState.SetBool(Key, true);
        // Play Mode may start without a domain reload, so the static constructor is not run again.
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup > 420) { Write("TIMEOUT"); EditorApplication.Exit(2); return; }
        if (!EditorApplication.isPlaying) return;
        var kiln = Object.FindFirstObjectByType<BoneKiln>();
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        if (kiln == null || kiln.Root == null || world == null || !world.GenerationComplete) return;
        if (builtAt < 0) builtAt = EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup - builtAt < 8) return;
        try { Report(kiln, world); } catch (System.Exception e) { Write("FAIL " + e); }
        SessionState.SetBool(Key, false);
        EditorApplication.Exit(0);
    }

    private static bool Rock(ProceduralWorld w, Vector3 p) => w.SampleDensity(p, false) > 0f;

    private static string Gap(ProceduralWorld w, Vector3 p, Vector3 dir)
    {
        if (Rock(w, p)) return "IN";
        for (float d = 0.5f; d <= 30f; d += 0.5f) if (Rock(w, p + dir * d)) return d.ToString("0.0");
        return ">30";
    }

    private static void Report(BoneKiln kiln, ProceduralWorld world)
    {
        var lines = new List<string>();
        Transform root = kiln.Root;
        lines.Add("cache " + world.UsedChunkCache + " sinkhole " + kiln.SinkholeIndex + " root " + root.position + " heading " + root.forward + " rib " + kiln.Ribs.Count);
        lines.Add("object " + kiln.transform.position + " awake " + kiln.Awake);
        Vector3 c = root.position;
        lines.Add("-- height map round the hole: lowest air-over-rock surface below y 25 (rows z +30..-30 step 5, columns x -45..45 step 5)");
        for (int z = 30; z >= -30; z -= 5)
        {
            string row = z.ToString().PadLeft(4) + ":";
            for (int x = -45; x <= 45; x += 5)
            {
                float y = 25f; bool found = false;
                for (; y > -72f; y -= 1f) if (Rock(world, new Vector3(c.x + x, y, c.z + z))) { found = true; break; }
                row += (found ? y.ToString("0") : "deep").PadLeft(5);
            }
            lines.Add(row);
        }
        lines.Add("-- spine path (local z step): world point, gap left / right / down");
        var path = (IReadOnlyList<Vector3>)typeof(BoneKiln).GetField("path", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(kiln);
        for (int i = 0; i < path.Count; i += Mathf.Max(1, path.Count / 26))
        {
            Vector3 p = root.TransformPoint(path[i]);
            lines.Add(path[i].ToString("0.0") + " " + p.ToString("0.0") + " L " + Gap(world, p, -root.right) + " R " + Gap(world, p, root.right) + " D " + Gap(world, p, Vector3.down));
        }
        lines.Add("-- slot cross sections along the crack line: gap left / right per height");
        Vector2[] slot = { new Vector2(-63f, 188.5f), new Vector2(-55.5f, 185.9f), new Vector2(-45.5f, 180.9f), new Vector2(-38f, 175.9f), new Vector2(-30.5f, 170.9f), new Vector2(-23f, 165.9f), new Vector2(-18f, 160.9f) };
        for (int i = 0; i < slot.Length; i++)
        {
            Vector2 d = (slot[Mathf.Min(i + 1, slot.Length - 1)] - slot[Mathf.Max(i - 1, 0)]).normalized;
            Vector3 side = new Vector3(d.y, 0f, -d.x);
            string row = slot[i] + ":";
            for (float y = -34f; y <= 14f; y += 4f) { var p = new Vector3(slot[i].x, y, slot[i].y); row += "  " + y + " " + Gap(world, p, -side) + "/" + Gap(world, p, side); }
            lines.Add(row);
        }
        var rends = root.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("Vertebra") || r.GetComponentInParent<BoneRib>() != null).ToArray();
        int buried = rends.Count(r => Rock(world, r.bounds.center));
        foreach (var g in rends.Where(r => Rock(world, r.bounds.center)).GroupBy(r => r.name.StartsWith("Vertebra") ? "vertebra" : r.name)) lines.Add("in rock: " + g.Key + " " + g.Count() + " e.g. " + g.First().bounds.center);
        var skullPart = root.GetComponentsInChildren<Transform>().First(t => t.name == "Skull"); lines.Add("skull " + skullPart.position + " in rock " + Rock(world, skullPart.position));
        foreach (var child in Object.FindObjectsByType<BoneChild>(FindObjectsSortMode.None)) lines.Add("child " + child.transform.position);
        lines.Add("bones " + rends.Length + ", centre inside rock " + buried);
        var spine = root.GetComponentsInChildren<MeshFilter>().Where(m => m.name.StartsWith("Vertebra ")).OrderBy(m => int.Parse(m.name.Substring(9))).ToArray();
        lines.Add("-- vertebrae " + spine.Length + ": gap along the spine to the next (positive = open), distance, size");
        for (int i = 0; i + 1 < spine.Length; i++)
        {
            Bounds a = spine[i].sharedMesh.bounds, b = spine[i + 1].sharedMesh.bounds;
            float dist = Vector3.Distance(spine[i].transform.position, spine[i + 1].transform.position), gap = dist - a.max.z + b.min.z;
            if (gap > 0.05f) lines.Add("GAP " + i + "-" + (i + 1) + " " + gap.ToString("0.00") + " dist " + dist.ToString("0.00") + " len " + a.size.z.ToString("0.00") + "/" + b.size.z.ToString("0.00") + " at " + spine[i].transform.position);
        }
        lines.Add("first vertebra " + spine[0].transform.position + " skull bounds " + root.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Skull").bounds);
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>().Where(m => !m.name.StartsWith("Vertebra ") && !m.name.StartsWith("Segment")).GroupBy(m => m.name + " < " + m.transform.parent.name)) lines.Add("part " + filter.Key + " x" + filter.Count() + " e.g. " + filter.First().transform.position.ToString("0"));
        int loose = 0; float worst = 0f;
        foreach (var rib in kiln.Ribs)
            for (int k = 0; k < 3; k++)
            {
                Vector3 joint = rib.segments[k].position; var m = rib.segments[k].GetComponent<MeshFilter>().sharedMesh;
                float near = m.vertices.Min(v => Vector3.Distance(rib.segments[k].TransformPoint(v), joint));
                if (k > 0) { var pm = rib.segments[k - 1].GetComponent<MeshFilter>().sharedMesh; float join = pm.vertices.Min(v => Vector3.Distance(rib.segments[k - 1].TransformPoint(v), joint)); near = Mathf.Max(near, join); }
                worst = Mathf.Max(worst, near); if (near > 0.5f) loose++;
            }
        lines.Add("rib joints loose " + loose + " worst " + worst.ToString("0.00"));
        Directory.CreateDirectory(Folder);
        Write(string.Join("\n", lines));

        Vector3 mid = c + root.forward * 14f + Vector3.up * 2f;
        Shot(mid + Vector3.up * 70f, mid, "top", root.forward);
        Shot(c + root.forward * 45f + Vector3.up * 14f, mid, "fromTail", Vector3.up);
        Shot(c - root.forward * 28f + Vector3.up * 16f, mid, "fromHead", Vector3.up);
        Shot(mid + root.right * 32f + Vector3.up * 38f, mid, "rim", Vector3.up);
        Vector3 sideView = root.right * 5.5f;
        for (int i = 0; i < 4; i++) { Vector3 t = kiln.Root.TransformPoint(path[path.Count * (i * 2 + 1) / 9]); Shot(t + Vector3.up * 5f + root.forward * (i < 2 ? -9f : 9f) , t, "close" + i, Vector3.up); }
    }

    private static void Write(string text) { Directory.CreateDirectory(Folder); File.WriteAllText(Folder + "/" + Name + ".txt", text); }

    private static void Shot(Vector3 at, Vector3 look, string view, Vector3 up)
    {
        var cam = new GameObject("probe cam").AddComponent<Camera>();
        cam.transform.position = at; cam.transform.rotation = Quaternion.LookRotation(look - at, up);
        cam.fieldOfView = 60f; cam.farClipPlane = 500f;
        bool fog = RenderSettings.fog; RenderSettings.fog = false;
        Color ambient = RenderSettings.ambientLight; 
        var lamp = new GameObject("probe lamp").AddComponent<Light>();
        lamp.type = LightType.Directional; lamp.intensity = 1.2f; lamp.transform.rotation = cam.transform.rotation;
        var rt = new RenderTexture(1200, 900, 24); cam.targetTexture = rt; cam.Render(); cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1200, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1200, 900), 0, 0); tex.Apply();
        File.WriteAllBytes(Folder + "/" + Name + "_" + view + ".png", tex.EncodeToPNG());
        RenderTexture.active = null; RenderSettings.fog = fog; RenderSettings.ambientLight = ambient;
        Object.DestroyImmediate(cam.gameObject); Object.DestroyImmediate(lamp.gameObject); rt.Release();
    }
}
