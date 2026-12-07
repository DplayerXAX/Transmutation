using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Batch review shots for the sense of scale in Scene_World (isolated copy only):
/// -executeMethod WorldScaleCapture.Run. Enters Play, waits for the world, then at a few viewpoints (eye 1.75 m above
/// the ground, the player moved there so streaming wakes the area) renders: the old look at the game's field of view,
/// with the distance haze, and with the haze at a narrower field of view. Shots go to ArtCaptures/WorldScale,
/// notes to Logs/WorldScaleCapture.txt.
/// </summary>
[InitializeOnLoad]
public static class WorldScaleCapture
{
    private const string Key = "WorldScaleCapture.Active";
    private const string Dir = "ArtCaptures/WorldScale";
    private const string LogPath = "Logs/WorldScaleCapture.txt";
    private const float Eye = 1.75f;
    private const int W = 1600, H = 900;

    private struct View { public string name; public Vector2 at; public Vector3 look; public float pitch; public float top; public float lift; }

    // Round 4 (landforms): one view looking into each landform zone, plus spawn and the west view. Earlier rounds also
    // had the flower field, the basin (ray start 70), the sky climb's Rest 2 stone (ray start 47), the ruins, south
    // and views among the busiest clumps (AddClumpViews).
    // Round 6 (ridge walls with high and low paths): from spawn and the Goo plain, on each saddle, in the west gap,
    // and one overview of the south valleys. Earlier rounds' views: see the README.
    private static readonly List<View> Views = new List<View>
    {
        new View { name = "1_spawn", at = new Vector2(-174f, -105f), look = new Vector3(0f, 0f, 120f), pitch = -2f },
        new View { name = "r1_spawn_east", at = new Vector2(-134f, -112f), look = new Vector3(20f, 0f, -150f), pitch = 2f },
        new View { name = "r2_goo_to_east", at = new Vector2(10f, -160f), look = new Vector3(160f, 0f, -190f), pitch = 3f },
        new View { name = "r3_goo_to_west", at = new Vector2(-20f, -150f), look = new Vector3(-160f, 0f, -170f), pitch = 3f, top = 60f },
        new View { name = "r4_west_saddle", at = new Vector2(-72f, -165f), look = new Vector3(40f, 0f, -160f), pitch = -4f, top = 90f },
        new View { name = "r5_west_saddle_climb", at = new Vector2(-112f, -168f), look = new Vector3(-72f, 0f, -165f), pitch = 6f },
        new View { name = "r6_west_gap", at = new Vector2(-82f, -212f), look = new Vector3(40f, 0f, -212f), pitch = 1f },
        new View { name = "r7_east_saddle", at = new Vector2(83f, -146f), look = new Vector3(200f, 0f, -150f), pitch = -4f, top = 90f },
        new View { name = "r8_nw_saddle", at = new Vector2(-203f, -23f), look = new Vector3(-185f, 0f, 70f), pitch = -4f, top = 90f },
        new View { name = "r9_overview", at = new Vector2(0f, -20f), look = new Vector3(0f, 0f, -220f), pitch = -32f, lift = 130f },
    };

    /// <summary>Adds a view of each hero landform (arch, butte): the nearest-to-preferred standpoint on the open floor
    /// with a clear line of sight to the form's middle (nothing else in between).</summary>
    private static void AddHeroViews()
    {
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        foreach (var h in WorldScaleDecor.Heroes)
        {
            Vector2 c = new Vector2(h.centre.x, h.centre.z);
            Vector3 target = h.centre + Vector3.up * h.height * 0.5f;
            float preferred = Mathf.Atan2(h.viewSide.y, h.viewSide.x);
            bool found = false;
            Vector2 at = c + h.viewSide.normalized * (h.size * 1.5f + 14f);
            for (int ring = 0; ring < 3 && !found; ring++)
            {
                float dist = h.size * (1.3f + ring * 0.5f) + 12f + ring * 8f;
                for (int k = 0; k < 24 && !found; k++)
                {
                    // 0, +15, -15, +30, -30 ... degrees from the preferred side.
                    float a = preferred + ((k + 1) / 2) * (k % 2 == 0 ? 1f : -1f) * 15f * Mathf.Deg2Rad;
                    Vector2 q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * dist;
                    world.ColumnHeights(new Vector3(q.x, 0f, q.y), out float ground, out _, out _);
                    if (ground > 20f || ground < -5f) continue;
                    Vector3 eye = new Vector3(q.x, ground + Eye, q.y);
                    // Clear lines to the middle, both sides and the top: nothing near the camera hiding half the frame.
                    Vector3 side = Vector3.Cross(Vector3.up, (target - eye).normalized) * h.size * 0.45f;
                    bool blocked = false;
                    foreach (Vector3 aim in new[] { target, target + side, target - side, target + Vector3.up * h.height * 0.45f })
                    {
                        Vector3 to = aim - eye;
                        if (Physics.Raycast(eye, to.normalized, out RaycastHit hit, to.magnitude, ~0, QueryTriggerInteraction.Ignore) &&
                            (hit.point - aim).magnitude > h.size * 0.6f) { blocked = true; break; }
                    }
                    if (blocked) continue;
                    at = q; found = true;
                }
            }
            float d2 = Vector2.Distance(at, c);
            float pitch = Mathf.Clamp(Mathf.Atan2(h.height * 0.45f, d2) * Mathf.Rad2Deg, 2f, 16f);
            Views.Add(new View { name = "h_" + h.name, at = at, look = h.centre, pitch = pitch });
            log.Add("hero view " + h.name + " at " + at.ToString("0") + " looking at " + h.centre.ToString("0") + (found ? "" : " (no clear line found)"));
        }
    }

    /// <summary>Adds the flower field / mushroom basin seam views at the busiest stretch of that seam's clumps and lines:
    /// one standing on the field side looking toward the basin, one the other way, both a little above eye height.</summary>
    private static void AddSeamViews()
    {
        const string Pair = "flower field / mushroom basin";
        var spots = new List<Vector3>();
        foreach (var s in WorldScaleDecor.SeamSpots) if (s.pair == Pair) spots.Add(s.at);
        Vector2 flower = WorldMapTerrain.FlowerCentre, basin = WorldMapTerrain.MushroomCentre;
        Vector3 centre;
        if (spots.Count == 0) centre = new Vector3(10f, 0f, 60f);
        else
        {
            int best = 0, bestCount = -1;
            for (int i = 0; i < spots.Count; i++)
            {
                int count = 0;
                foreach (Vector3 q in spots) if ((q - spots[i]).sqrMagnitude < 25f * 25f) count++;
                if (count > bestCount) { bestCount = count; best = i; }
            }
            centre = spots[best];
            log.Add("seam view: " + bestCount + " of " + spots.Count + " flower/basin spots within 25 m of " + centre.ToString("0"));
        }
        Vector2 c = new Vector2(centre.x, centre.z);
        Vector2 toFlower = (flower - c).normalized, toBasin = (basin - c).normalized;
        // The seam runs under the sky island, where ColumnHeights gives the island's top: the ground ray starts just
        // above the generated terrain instead.
        Vector2 at1 = c + toFlower * 24f, at2 = c + toBasin * 24f;
        Views.Add(new View { name = "t1_flower_to_basin", at = at1, look = new Vector3(c.x, 0f, c.y) + new Vector3(toBasin.x, 0f, toBasin.y) * 30f,
                             pitch = -7f, lift = 2.5f, top = WorldMapTerrain.Height(at1.x, at1.y) + 14f });
        Views.Add(new View { name = "t2_basin_to_flower", at = at2, look = new Vector3(c.x, 0f, c.y) + new Vector3(toFlower.x, 0f, toFlower.y) * 30f,
                             pitch = -7f, lift = 2.5f, top = WorldMapTerrain.Height(at2.x, at2.y) + 14f });
    }

    /// <summary>Adds views standing 18 m from the three busiest clump areas, looking across them.</summary>
    private static void AddClumpViews()
    {
        var clumps = WorldScaleDecor.Clumps;
        var picked = new List<Vector3>();
        for (int k = 0; k < 3; k++)
        {
            int best = -1, bestCount = 0;
            for (int i = 0; i < clumps.Count; i++)
            {
                bool near = false;
                foreach (Vector3 q in picked) if ((q - clumps[i]).sqrMagnitude < 120f * 120f) near = true;
                if (near) continue;
                int count = 0;
                foreach (Vector3 c in clumps) if ((c - clumps[i]).sqrMagnitude < 35f * 35f) count++;
                if (count > bestCount) { bestCount = count; best = i; }
            }
            if (best < 0) break;
            Vector3 centre = clumps[best];
            picked.Add(centre);
            // Stand on the side toward the middle of the map, looking out across the clumps.
            Vector2 toMiddle = -new Vector2(centre.x, centre.z).normalized;
            Vector2 at = new Vector2(centre.x, centre.z) + toMiddle * 18f;
            Views.Add(new View { name = "9_clumps" + (k + 1), at = at, look = centre + new Vector3(-toMiddle.x, 0f, -toMiddle.y) * 30f, pitch = -6f });
            log.Add("clump view " + (k + 1) + ": " + bestCount + " clumps within 35 m of " + centre.ToString("0"));
        }
    }

    private static readonly List<string> log = new List<string>();
    private static bool subscribed;
    private static double started = -1, waitUntil;
    private static int view = -1;
    private static Camera capture;

    static WorldScaleCapture()
    {
        if (SessionState.GetBool(Key, false)) Subscribe();
    }

    public static void Run()
    {
        EditorSettings.asyncShaderCompilation = false;
        // Review shots of the land only: keep creatures other work is still building out of the frame.
        EchoBat.AutoPlace = false;
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        SessionState.SetBool(Key, true);
        Subscribe();
        EditorApplication.EnterPlaymode();
    }

    // Domain reload may be off for Play, so the static constructor does not run again: subscribe here too.
    private static void Subscribe()
    {
        if (subscribed) return;
        subscribed = true;
        EditorApplication.update += Tick;
    }

    private static void Finish(int code)
    {
        Directory.CreateDirectory("Logs");
        File.WriteAllText(LogPath, string.Join("\n", log));
        SessionState.SetBool(Key, false);
        DistanceHaze.ViewOverride = null;
        EditorApplication.Exit(code);
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup > 1200) { log.Add("TIMEOUT"); Finish(2); return; }
        if (!EditorApplication.isPlaying) return;
        double now = EditorApplication.timeSinceStartup;
        if (started < 0) started = now;
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        if (view < 0)
        {
            bool decorReady = !WorldScaleDecor.Use || WorldScaleDecor.Built;
            if (world == null || !world.GenerationComplete || !decorReady || now - started < 15) { if (now - started < 300) return; }
            log.Add("world complete " + (world != null && world.GenerationComplete) + " after " + (now - started).ToString("0") + " s");
            log.Add("scale decor: " + (WorldScaleDecor.Built ? WorldScaleDecor.Report : "not built"));
            WorldSightStudy.Run(log);
            log.Add("seam probe flower/basin band (x -20..20, z -10..90): " + WorldScaleDecor.ProbeSeams(-20f, 20f, -10f, 90f, 4f));
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-probeOnly") >= 0) { Finish(0); return; }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-sightOnly") >= 0) { WorldSightStudy.Run(log); Finish(0); return; }
            var go = new GameObject("World scale capture camera");
            capture = go.AddComponent<Camera>();
            if (Camera.main != null) { capture.CopyFrom(Camera.main); capture.targetTexture = null; }
            capture.enabled = false;
            if (Camera.main != null)
                capture.GetUniversalAdditionalCameraData().renderPostProcessing =
                    Camera.main.GetUniversalAdditionalCameraData().renderPostProcessing;
            capture.nearClipPlane = 0.1f;
            capture.farClipPlane = 2500f;
            DistanceHaze.ViewOverride = capture;
            log.Add("game camera: fov " + (Camera.main != null ? Camera.main.fieldOfView.ToString("0") : "?") +
                    ", far " + (Camera.main != null ? Camera.main.farClipPlane.ToString("0") : "?"));
            view = 0;
            Place(world);
            return;
        }
        if (now < waitUntil) return;

        View v = Views[view];
        // a: the original look (wide view, no scale decor); b: round 5 (everything but the round 6 ridge walls);
        // c: everything. No haze (off by default).
        Decor(false);
        Shoot(v.name + "_a_before", false, 72f, false);
        Decor(true);
        Group("Ridges", false);
        Shoot(v.name + "_b_round5", false, 62f, false);
        Group("Ridges", true);
        Shoot(v.name + "_c_all", false, 62f, false);
        log.Add(v.name + ": eye " + capture.transform.position.ToString("0.0") + ", fog " +
                RenderSettings.fogStartDistance.ToString("0") + "-" + RenderSettings.fogEndDistance.ToString("0") +
                " m, fog colour " + RenderSettings.fogColor + ", haze passes so far " + DistanceHaze.Drawn +
                ", haze driver " + (Object.FindFirstObjectByType<WorldDistanceHaze>() != null));
        DistanceHaze.On = false;
        view++;
        if (view >= Views.Count) { MiddleMap(); Finish(0); return; }
        Place(world);
    }

    /// <summary>Top-down orthographic map of the south half (x -280..280, z -300..10) from 120 m up, where the round 6
    /// walls stand; ridge walls off and on. No fog, decor on, north up.</summary>
    private static void MiddleMap()
    {
        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;
        DistanceHaze.On = false;
        Decor(true);
        Landforms(true);
        const int MW = 1800, MH = 1000;
        capture.orthographic = true;
        capture.orthographicSize = 155.6f;
        capture.nearClipPlane = 0.1f;
        capture.farClipPlane = 200f;
        capture.transform.SetPositionAndRotation(new Vector3(0f, 120f, -145f), Quaternion.Euler(90f, 0f, 0f));
        foreach (bool seams in new[] { false, true })
        {
            Group("Ridges", seams);
            var rt = new RenderTexture(MW, MH, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(MW, MH, TextureFormat.RGB24, false);
            capture.aspect = MW / (float)MH;
            capture.targetTexture = rt;
            capture.Render();
            capture.Render();
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, MW, MH), 0, 0);
            image.Apply();
            File.WriteAllBytes(Dir + "/south_map" + (seams ? "_after" : "_before") + ".png", image.EncodeToPNG());
            RenderTexture.active = null;
            capture.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(image);
        }
        capture.orthographic = false;
        RenderSettings.fog = fog;
    }

    /// <summary>Top-down orthographic shots of the whole world without fog, before and after (north up).</summary>
    private static void Overhead()
    {
        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;
        DistanceHaze.On = false;
        capture.orthographic = true;
        capture.orthographicSize = 322f;
        capture.transform.SetPositionAndRotation(new Vector3(0f, 420f, 0f), Quaternion.Euler(90f, 0f, 0f));
        capture.farClipPlane = 1200f;
        foreach (bool on in new[] { false, true })
        {
            Decor(on);
            const int MW = 1120, MH = 1288;
            var rt = new RenderTexture(MW, MH, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(MW, MH, TextureFormat.RGB24, false);
            capture.aspect = MW / (float)MH;
            capture.targetTexture = rt;
            capture.Render();
            capture.Render();
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, MW, MH), 0, 0);
            image.Apply();
            File.WriteAllBytes(Dir + "/map_" + (on ? "after" : "before") + ".png", image.EncodeToPNG());
            RenderTexture.active = null;
            capture.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(image);
        }
        RenderSettings.fog = fog;
    }

    private static void Decor(bool on)
    {
        if (WorldScaleDecor.Root != null) WorldScaleDecor.Root.gameObject.SetActive(on);
    }

    private static void Group(string name, bool on)
    {
        Transform t = WorldScaleDecor.Root != null ? WorldScaleDecor.Root.transform.Find(name) : null;
        if (t != null) t.gameObject.SetActive(on);
    }

    private static void Seams(bool on)
    {
        Transform seams = WorldScaleDecor.Root != null ? WorldScaleDecor.Root.transform.Find("Seams") : null;
        if (seams != null) seams.gameObject.SetActive(on);
    }

    private static void Landforms(bool on)
    {
        Transform land = WorldScaleDecor.Root != null ? WorldScaleDecor.Root.transform.Find("Landforms") : null;
        if (land != null) land.gameObject.SetActive(on);
    }

    private static void Place(ProceduralWorld world)
    {
        View v = Views[view];
        // Ground: first solid surface below the view's ray start (default: the terrain column's surface).
        world.ColumnHeights(new Vector3(v.at.x, 0f, v.at.y), out float ground, out _, out _);
        if (v.top > 0f && Physics.Raycast(new Vector3(v.at.x, v.top, v.at.y), Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore))
            ground = hit.point.y;
        Vector3 eye = new Vector3(v.at.x, ground + Eye + v.lift, v.at.y);
        var player = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        if (player != null)
        {
            var body = player.GetComponent<Rigidbody>();
            if (body != null) { body.isKinematic = true; body.position = eye + Vector3.down * 0.75f; }
            player.transform.position = eye + Vector3.down * 0.75f;
        }
        Vector3 flat = v.look - eye; flat.y = 0f;
        capture.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(flat.normalized) * Quaternion.Euler(-v.pitch, 0f, 0f));
        // Let streaming wake the area and the fog settle at the new height.
        waitUntil = EditorApplication.timeSinceStartup + 8;
    }

    private static void Shoot(string name, bool haze, float fov, bool debug)
    {
        Directory.CreateDirectory(Dir);
        DistanceHaze.On = haze;
        DistanceHaze.Debug = debug;
        capture.fieldOfView = fov;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(W, H, TextureFormat.RGB24, false);
        try
        {
            capture.targetTexture = rt;
            capture.Render();
            capture.Render();
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            image.Apply();
            File.WriteAllBytes(Dir + "/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            DistanceHaze.Debug = false;
            RenderTexture.active = null;
            capture.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(image);
        }
    }
}
