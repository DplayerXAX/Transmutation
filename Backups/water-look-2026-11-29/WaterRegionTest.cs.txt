using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Play test of the regional water layout (World/WaterTerrain.UseRegionalLayout), run by WaterTerrainCheck with
/// -waterRegion: logs the layout, takes screenshots (crack rim, inside a big lake, from above, ...) to
/// ArtCaptures/WaterTerrain/Regional, and times the gravity water: the same view rendered with and without it.
/// </summary>
public static class WaterRegionTest
{
    private const string Folder = "ArtCaptures/WaterTerrain/Regional";
    private static double frameSum;
    private static int frames;
    private static string frameLabel;

    public static void Step(ref int step, System.Action<string> log, System.Action<double> wait, System.Action<string> finish)
    {
        var water = WaterTerrain.Instance;
        var controller = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        if (water == null || !water.Built || controller == null)
        {
            if (Time.realtimeSinceStartup > 600f) finish("water terrain never built");
            return;
        }
        Rigidbody body = controller.GetComponent<Rigidbody>();
        Camera cam = controller.PlayerCamera != null ? controller.PlayerCamera : Camera.main;
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        int mask = 1 << world.TerrainLayer;
        GravityWell west = water.Lakes[0], high = water.Lakes[1], north = water.Lakes[2], crack = water.Lakes[3];
        switch (step)
        {
            case 0:
            {
                int lobes = 0;
                foreach (GravityWell w in water.Region) lobes += w.LobeCount;
                log($"regional layout: {water.Region.Length} gravity blobs (+ the fall pool), {lobes} lobes, buffer {GravityWell.UsedLobes}, streams {water.StreamCount}");
                foreach (GravityWell w in water.Region)
                {
                    string next = w.Next != null ? w.Next.name : (w.Landing.HasValue ? "landing " + w.Landing.Value : "-");
                    bool rock = Physics.CheckSphere(w.Centre, 0.5f, mask);
                    log($"  {w.name}: centre {w.Centre} reach {w.BoundRadius:0.0} lobes {w.LobeCount} down {w.Down} -> {next}{(rock ? "  (centre in rock)" : "")}");
                }
                log("route: " + Names(water.Blobs) + " -> landing " + water.Landing);
                log("west path: " + Names(water.PathWest) + " -> landing " + water.LandingWest);
                log("crack path: " + Names(water.PathCrack) + " -> landing " + water.LandingEast);
                Vector3 rim = Ground(new Vector3(-110f, 0f, 150f), mask) + Vector3.up * 1.7f;
                Place(body, controller, rim, new Vector3(-95f, 30f, 195f));
                wait(4);
                step++;
                break;
            }
            case 1:
            {
                Vector3 rim = Ground(new Vector3(-110f, 0f, 150f), mask) + Vector3.up * 1.7f;
                Vector3 westRim = Ground(new Vector3(-142f, 0f, 160f), mask) + Vector3.up * 1.7f;
                Vector3 northRim = Ground(new Vector3(-86f, 0f, 202f), mask) + Vector3.up * 1.7f;
                Vector3 inHigh = high.Centre + new Vector3(2f, -1.5f, -3f);
                Vector3 inWest = west.Centre + new Vector3(1.5f, 0.5f, 2f);
                Vector3 above = new Vector3(-92f, 125f, 186f);
                Vector3 aboveOblique = new Vector3(-150f, 70f, 150f);
                Shot(cam, rim, new Vector3(-95f, 30f, 195f), "01_region_from_crack_rim", log);
                Shot(cam, westRim, new Vector3(-108f, 34f, 196f), "02_region_from_west_rim", log);
                Shot(cam, inHigh, west.Centre, "03_inside_high_lake", log);
                Shot(cam, inWest, high.Centre, "04_inside_west_lake", log);
                Shot(cam, above, new Vector3(-90f, 15f, 200f), "05_region_from_above", log);
                Shot(cam, aboveOblique, new Vector3(-90f, 22f, 200f), "06_region_above_oblique", log);
                Shot(cam, northRim, crack.Centre, "07_crack_lake_from_north_rim", log);
                Shot(cam, crack.Centre + new Vector3(-4f, 1f, -1f), water.PathCrack[3].Centre, "08_inside_crack_lake", log);
                Shot(cam, water.Blobs[1].Centre + new Vector3(-12f, 4f, -10f), high.Centre, "09_head_of_fall_and_streams", log);

                // Cost of the gravity water: the same views rendered with and without it.
                Time3(cam, rim, new Vector3(-95f, 30f, 195f), "crack rim", log);
                Time3(cam, inHigh, west.Centre, "inside the High Lake", log);
                Time3(cam, above, new Vector3(-90f, 15f, 200f), "from above", log);
                Time3(cam, aboveOblique, new Vector3(-90f, 22f, 200f), "above, oblique", log);

                // Player frame time standing on the rim looking at the region.
                Place(body, controller, rim, new Vector3(-95f, 30f, 195f));
                frameSum = 0; frames = 0; frameLabel = "on the crack rim facing the region";
                wait(1);
                step++;
                break;
            }
            case 2:
            case 4:
                frameSum += Time.unscaledDeltaTime; frames++;
                if (frames < 120) return;
                log($"game loop frame time {frameLabel} (batch mode): {frameSum / frames * 1000.0:0.0} ms over {frames} frames; blobs drawn {GravityWell.DrawnCount}, cheap {GravityWell.CheapCount}; drops {Object.FindFirstObjectByType<WaterDrops>()?.Count}");
                if (step == 4) { finish("region test done"); return; }
                // Then swimming in the High Lake.
                Place(body, controller, high.Centre, west.Centre);
                frameSum = 0; frames = 0; frameLabel = "swimming in the High Lake";
                wait(1);
                step++;
                break;
            case 3:
                log($"in the High Lake: player well {(GravityWell.PlayerWell != null ? GravityWell.PlayerWell.name : "none")}");
                frameSum = 0; frames = 0;
                step++;
                break;
        }
    }

    private static string Names(GravityWell[] wells)
    {
        var parts = new string[wells.Length];
        for (int i = 0; i < wells.Length; i++) parts[i] = wells[i].name;
        return string.Join(" -> ", parts);
    }

    private static Vector3 Ground(Vector3 spot, int mask) =>
        Physics.Raycast(new Vector3(spot.x, 70f, spot.z), Vector3.down, out RaycastHit hit, 160f, mask) ? hit.point : new Vector3(spot.x, 10f, spot.z);

    private static void Place(Rigidbody body, SmoothFirstPersonController controller, Vector3 at, Vector3 lookAt)
    {
        body.position = at;
        body.transform.position = at;
        if (!body.isKinematic) body.linearVelocity = Vector3.zero;
        Vector3 d = lookAt - at;
        controller.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg);
    }

    // Blob culling and cheap shading follow the given view point (normally the main camera).
    private static void Aim(Vector3 from)
    {
        GravityWell.ViewPoint = from;
        GravityWell.DrawnCount = 0;
        GravityWell.CheapCount = 0;
        foreach (GravityWell w in GravityWell.All) w.UpdateLobes(Time.time);
        GravityWell.UploadAll();
    }

    private static Camera Make(Camera cam, Vector3 from, Vector3 at)
    {
        var look = new GameObject("Water region camera").AddComponent<Camera>();
        look.CopyFrom(cam);
        look.transform.position = from;
        look.transform.LookAt(at);
        return look;
    }

    private static void Shot(Camera cam, Vector3 from, Vector3 at, string name, System.Action<string> log)
    {
        Directory.CreateDirectory(Folder);
        Aim(from);
        Camera look = Make(cam, from, at);
        const int W = 1600, H = 900;
        var rt = new RenderTexture(W, H, 24);
        look.targetTexture = rt;
        look.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        RenderTexture.active = null;
        File.WriteAllBytes(Folder + "/" + name + ".png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        look.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(look.gameObject);
        log($"screenshot {Folder}/{name}.png (blobs drawn {GravityWell.DrawnCount}, cheap {GravityWell.CheapCount})");
    }

    // Renders one view 30 times at 1920x1080 with the gravity water on, then off, and logs the difference.
    private static void Time3(Camera cam, Vector3 from, Vector3 at, string label, System.Action<string> log)
    {
        Aim(from);
        Camera look = Make(cam, from, at);
        var rt = new RenderTexture(1920, 1080, 24);
        look.targetTexture = rt;
        var px = new Texture2D(1, 1, TextureFormat.RGB24, false);
        var renderers = new System.Collections.Generic.List<MeshRenderer>();
        foreach (GravityWell w in GravityWell.All)
            foreach (MeshRenderer r in w.GetComponentsInChildren<MeshRenderer>()) if (r.enabled) renderers.Add(r);
        double on = Measure(look, rt, px), off, route;
        foreach (MeshRenderer r in renderers) r.enabled = false;
        off = Measure(look, rt, px);
        // Only the six route blobs and the pool, as in the old layout.
        var water = WaterTerrain.Instance;
        foreach (MeshRenderer r in renderers)
        {
            GravityWell w = r.GetComponentInParent<GravityWell>();
            r.enabled = w.IsPool || System.Array.IndexOf(water.Blobs, w) >= 0;
        }
        route = Measure(look, rt, px);
        // Only the blob the camera is in (if any).
        double alone = -1;
        GravityWell around = null;
        foreach (GravityWell w in GravityWell.All) if (w.Distance(from) < 0f) around = w;
        if (around != null)
        {
            foreach (MeshRenderer r in renderers) r.enabled = r.GetComponentInParent<GravityWell>() == around;
            alone = Measure(look, rt, px) - off;
            log($"  only {around.name} (camera inside it): {alone:0.00} ms");
        }
        foreach (MeshRenderer r in renderers) r.enabled = true;
        log($"render time {label}: {on:0.00} ms with the regional water, {route:0.00} ms with the old six blobs only, {off:0.00} ms without -> regional water {on - off:0.00} ms, old six {route - off:0.00} ms (1920x1080, {renderers.Count} blobs drawn, {GravityWell.CheapCount} cheap)");
        look.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(px);
        Object.DestroyImmediate(look.gameObject);
    }

    private static double Measure(Camera look, RenderTexture rt, Texture2D px)
    {
        // One warm-up render, then 30 timed; reading a pixel waits for the GPU.
        look.Render();
        RenderTexture.active = rt;
        px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 30; i++) look.Render();
        px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
        px.Apply();
        watch.Stop();
        RenderTexture.active = null;
        return watch.Elapsed.TotalMilliseconds / 30.0;
    }
}
