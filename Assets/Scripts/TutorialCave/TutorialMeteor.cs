using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// The meteor at the end of the underground tutorial (Daniel, 2026-12-10): as the white clears outside the cave a
/// meteor comes down the sky and breaks up, and one piece falls on each region of the world map, where a thin column
/// of light stands for a while. It tells the player there is something to look for in each of those places.
///   - Started by TutorialExitSequence in Scene_World; built at run time, nothing of it is in a scene.
///   - The pieces go to the regions of RegionTitles.WorldMapRegions (the same list the region titles and the region
///     music use), set down on the ground found under each centre.
///   - With shots (the default) it is shown as a short film with black bars: the meteor close up, the break-up, the
///     whole map from high above while the pieces come down, and the nearest piece landing close up. The film has
///     its own camera, as BoneAwakeningCutscene does: a copy of the player's camera, which is off meanwhile.
///     TutorialExitSequence hides the cut back under a short white and calls EndShots.
///   - Drawn in the world's own manner (2026-12-10, after "the glowing balls do not fit the scene"): the meteor
///     and its pieces are faceted crystals in the stylised decor look (StylizedLook's themes, one per region), and
///     everything else is thin glowing lines of an even width on screen (Capstone/Cave/GlowLine, not fogged):
///     braided streaks behind each crystal, rings and rays at the break-up and where a piece lands, and a thin
///     column with rings rising up it. Each piece stays planted in the ground while its column stands. No sound yet.
/// </summary>
public sealed class TutorialMeteor : MonoBehaviour
{
    [Tooltip("Seconds the meteor takes to come down to where it breaks up.")]
    [Min(0.5f)] public float fallSeconds = 2.8f;
    [Tooltip("Seconds the column of light stands where a piece landed.")]
    [Min(0f)] public float beaconSeconds = 40f;
    [Tooltip("How high above the player the meteor breaks up (never less than 30 m over the highest landing place).")]
    public float burstHeight = 120f;
    [Tooltip("Height of a column of light.")]
    public float beaconHeight = 180f;
    [Tooltip("Height of each black bar during the shots, as a share of the screen.")]
    [Range(0f, 0.2f)] public float barHeight = 0.11f;

    /// <summary>Where the player should be looking: the meteor, then the landing places.</summary>
    public Vector3 Focus { get; private set; }
    public bool Split { get; private set; }
    /// <summary>Time.unscaledTime of the break-up.</summary>
    public float SplitAt { get; private set; }
    public int Landed { get; private set; }
    public bool AllPiecesLanded => pieces.Count > 0 && Landed == pieces.Count;
    /// <summary>Shown as a film with its own camera.</summary>
    public bool Shots { get; private set; }
    /// <summary>The film's camera is on now.</summary>
    public bool InShots => shot != null;
    /// <summary>The last shot is over: time to cut back (EndShots).</summary>
    public bool ShotsDone { get; private set; }
    /// <summary>Which shot is on (1 to 4), and for how long (game seconds).</summary>
    public int ShotNumber { get; private set; }
    public float ShotAge => Time.time - shotAt;
    /// <summary>For stills taken at another size than the screen's: the height the lines' pixels are counted in.</summary>
    public static int ScreenHeightOverride;

    private sealed class Piece
    {
        public string name;
        public Vector3 land;
        public Color tint;
        public string theme;
        public Transform body;
        public Vector3 heading = Vector3.down;
        public float seconds, arc, spin;
        public bool down;
    }

    private readonly List<Piece> pieces = new List<Piece>();
    private readonly List<Material> made = new List<Material>();
    private Vector3 eye, from, burst, middle, ahead, overview, viewer;
    private LayerMask groundLayers;
    private Piece nearest;
    private Material lineMaterial;

    // A line kept at an even width on screen, measured at a place or at something that moves.
    private struct Thin
    {
        public Component line;
        public Transform at;
        public Vector3 place;
        public float pixels;
    }
    private readonly List<Thin> thins = new List<Thin>();
    private static readonly Dictionary<int, Mesh> shardMeshes = new Dictionary<int, Mesh>();

    private Camera gameplayCamera, shot;
    private bool gameplayCameraWasOn;
    private Canvas crosshair;
    private GameObject bars;
    private RectTransform topBar, bottomBar;
    private float barsShown;
    private Transform follow;
    private Vector3 lookAt, drift, rideOffset;
    private Transform ride;
    private float shake, shotAt;

    /// <summary>Starts the meteor as seen from <paramref name="eye"/>. Null when there is nowhere for it to fall.</summary>
    public static TutorialMeteor Begin(Vector3 eye, LayerMask ground, bool shots)
    {
        RegionTitles.Region[] regions = RegionTitles.WorldMapRegions();
        if (regions == null || regions.Length == 0) return null;
        var meteor = new GameObject("Tutorial meteor (runtime)").AddComponent<TutorialMeteor>();
        meteor.Plan(eye, ground, regions);
        if (shots) meteor.StartShots();
        meteor.StartCoroutine(meteor.Run());
        return meteor;
    }

    private void Plan(Vector3 seenFrom, LayerMask ground, RegionTitles.Region[] regions)
    {
        eye = seenFrom;
        groundLayers = ground;
        Shader lineShader = Shader.Find("Capstone/Cave/GlowLine");
        if (lineShader == null) lineShader = Shader.Find("Sprites/Default");
        lineMaterial = new Material(lineShader) { name = "Meteor lines", hideFlags = HideFlags.DontSave };
        if (lineMaterial.HasProperty("_Glow")) lineMaterial.SetFloat("_Glow", 2.2f);
        made.Add(lineMaterial);
        middle = Vector3.zero;
        float top = eye.y;
        for (int i = 0; i < regions.Length; i++)
        {
            Vector3 c = regions[i].centre;
            Vector3 land = new Vector3(c.x, Mathf.Max(c.y, 0f), c.z);
            if (Physics.Raycast(new Vector3(c.x, 700f, c.z), Vector3.down, out RaycastHit hit, 1000f, ground, QueryTriggerInteraction.Ignore))
                land = hit.point;
            var piece = new Piece { name = regions[i].name, land = land, tint = Tint(regions[i].name), theme = Theme(regions[i].name), arc = Mathf.Lerp(20f, 55f, Mathf.Repeat(i * 0.61f, 1f)) };
            pieces.Add(piece);
            middle += land;
            top = Mathf.Max(top, land.y);
            if (nearest == null || (land - eye).sqrMagnitude < (nearest.land - eye).sqrMagnitude) nearest = piece;
        }
        middle /= pieces.Count;

        // The far pieces land one after another; the nearest lands last, for the closing shot.
        int k = 0;
        foreach (Piece p in pieces) p.seconds = p == nearest ? 4.7f : 2.4f + 0.27f * k++;

        // Breaks up under half of the way to the middle of the landing places: further on it would be inside the
        // mining island, which floats over the middle of the map. It comes in from the side above.
        burst = Vector3.Lerp(eye, middle, 0.45f);
        burst.y = Mathf.Max(eye.y + burstHeight, top + 30f);
        ahead = burst - eye;
        ahead.y = 0f;
        ahead = ahead.sqrMagnitude > 1f ? ahead.normalized : Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, ahead);
        from = burst + Vector3.up * 180f + side * 220f - ahead * 60f;
        Focus = from;

        // The high shot: far enough back and up to hold every landing place.
        float spread = 60f;
        foreach (Piece p in pieces) spread = Mathf.Max(spread, Vector3.Scale(p.land - middle, new Vector3(1f, 0f, 1f)).magnitude);
        overview = middle - ahead * (spread * 1.5f) + Vector3.up * (spread * 1.1f);
        viewer = eye;

        var note = new System.Text.StringBuilder();
        foreach (Piece p in pieces) note.Append($" {p.name} ({Vector3.Distance(eye, p.land):0} m)");
        Debug.Log($"[Tutorial] Meteor: breaks up at {burst} ({Vector3.Distance(eye, burst):0} m away), pieces to:{note}; the last one down is {nearest.name}.", this);
    }

    // ---------------- The film's camera ----------------

    private void StartShots()
    {
        gameplayCamera = Camera.main;
        if (gameplayCamera == null) { Debug.LogWarning("[Tutorial] Meteor: no main camera, so no shots.", this); return; }
        Shots = true;
        viewer = overview;
        gameplayCameraWasOn = gameplayCamera.enabled;
        shot = new GameObject("Meteor camera").AddComponent<Camera>();
        shot.transform.SetParent(transform, false);
        shot.CopyFrom(gameplayCamera);
        shot.targetTexture = null;
        shot.depth = gameplayCamera.depth + 1f;
        shot.tag = "MainCamera";
        var theirs = gameplayCamera.GetComponent<UniversalAdditionalCameraData>();
        if (theirs != null)
        {
            var ours = shot.GetUniversalAdditionalCameraData();
            ours.renderPostProcessing = theirs.renderPostProcessing;
            ours.antialiasing = theirs.antialiasing;
            ours.antialiasingQuality = theirs.antialiasingQuality;
            ours.requiresDepthOption = theirs.requiresDepthOption;
            ours.requiresColorOption = theirs.requiresColorOption;
        }
        gameplayCamera.enabled = false;

        var hud = FindFirstObjectByType<CrosshairHUD>();
        crosshair = hud != null ? hud.GetComponentInChildren<Canvas>(true) : null;
        if (crosshair != null && crosshair.enabled) crosshair.enabled = false; else crosshair = null;

        bars = new GameObject("Meteor bars");
        bars.transform.SetParent(transform, false);
        var canvas = bars.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 4990;   // under the exit sequence's white (5000)
        topBar = Bar("Top");
        bottomBar = Bar("Bottom");
        SetBars(0f);
        Debug.Log("[Tutorial] Meteor: shots on (the player's camera is off until they end).", this);
    }

    private RectTransform Bar(string name)
    {
        var image = new GameObject(name).AddComponent<Image>();
        image.transform.SetParent(bars.transform, false);
        image.color = Color.black;
        image.raycastTarget = false;
        return image.rectTransform;
    }

    private void SetBars(float shown)
    {
        barsShown = shown;
        float h = barHeight * shown;
        topBar.anchorMin = new Vector2(0f, 1f - h);
        topBar.anchorMax = Vector2.one;
        bottomBar.anchorMin = Vector2.zero;
        bottomBar.anchorMax = new Vector2(1f, h);
        topBar.offsetMin = topBar.offsetMax = bottomBar.offsetMin = bottomBar.offsetMax = Vector2.zero;
    }

    /// <summary>Back to the player's camera. Safe to call at any time, more than once.</summary>
    public void EndShots()
    {
        if (shot != null) { shot.enabled = false; Destroy(shot.gameObject); shot = null; }
        if (gameplayCamera != null) { gameplayCamera.enabled = gameplayCameraWasOn; gameplayCamera = null; }
        if (crosshair != null) { crosshair.enabled = true; crosshair = null; }
        if (bars != null) { Destroy(bars); bars = null; }
        ShotsDone = true;
    }

    // A cut: the camera stands at a place and looks at a point, or keeps looking at something that moves.
    private void Cut(Vector3 position, float fieldOfView, Vector3 at, Transform keepOn, Vector3 driftPerSecond)
    {
        ShotNumber++;
        shotAt = Time.time;
        ride = null;
        if (shot == null) return;
        shot.transform.position = position;
        shot.fieldOfView = fieldOfView;
        lookAt = at;
        follow = keepOn;
        drift = driftPerSecond;
        Aim();
    }

    private void Aim()
    {
        Vector3 at = follow != null ? follow.position : lookAt;
        if (shake > 0f) at += Random.insideUnitSphere * shake;
        Vector3 to = at - shot.transform.position;
        if (to.sqrMagnitude > 0.01f) shot.transform.rotation = Quaternion.LookRotation(to, Vector3.up);
    }

    private void LateUpdate()
    {
        if (shot != null)
        {
            if (ride != null) shot.transform.position = ride.position + rideOffset;
            else shot.transform.position += drift * Time.deltaTime;
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 8f);
            Aim();
            if (barsShown < 1f) SetBars(Mathf.MoveTowards(barsShown, 1f, Time.deltaTime / 0.5f));
        }

        // Every line is as wide as its number of pixels from wherever it is seen now.
        Camera view = shot != null ? shot : Camera.main;
        if (view == null) return;
        float perPixel = 2f * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(ScreenHeightOverride > 0 ? ScreenHeightOverride : Screen.height, 1);
        Vector3 seenFrom = view.transform.position;
        for (int i = thins.Count - 1; i >= 0; i--)
        {
            Thin thin = thins[i];
            if (thin.line == null) { thins.RemoveAt(i); continue; }
            Vector3 p = thin.at != null ? thin.at.position : thin.place;
            float width = Mathf.Max(Vector3.Distance(seenFrom, p), 1f) * perPixel * thin.pixels;
            if (thin.line is TrailRenderer trail) trail.widthMultiplier = width;
            else ((LineRenderer)thin.line).widthMultiplier = width;
        }
    }

    // A place near a landing spot with a clear view of it, a little above the ground.
    private Vector3 CloseSpot(Vector3 land)
    {
        Vector3 toPlayer = eye - land;
        toPlayer.y = 0f;
        toPlayer = toPlayer.sqrMagnitude > 1f ? toPlayer.normalized : -ahead;
        for (int i = 0; i < 8; i++)
        {
            // Starts on the player's side and tries the other directions in turn.
            Vector3 dir = Quaternion.Euler(0f, (i % 2 == 0 ? 1f : -1f) * 45f * ((i + 1) / 2), 0f) * toPlayer;
            Vector3 spot = land + dir * 24f;
            if (!Physics.Raycast(spot + Vector3.up * 60f, Vector3.down, out RaycastHit hit, 140f, groundLayers, QueryTriggerInteraction.Ignore)) continue;
            spot = hit.point + Vector3.up * 4f;
            if (!Physics.Linecast(spot, land + Vector3.up * 3f, ~0, QueryTriggerInteraction.Ignore)) return spot;
        }
        return land + toPlayer * 24f + Vector3.up * 10f;
    }

    // ---------------- The meteor ----------------

    private IEnumerator Run()
    {
        // Down the sky. Shot 1: the camera flies beside the meteor, a little ahead of it, all the way down.
        float headSize = Shots ? 5f : Mathf.Clamp(Vector3.Distance(eye, burst) * 0.03f, 4f, 12f);
        Color white = new Color(1f, 0.96f, 0.86f);
        Transform head = Shard("Meteor", 1, headSize, "Light", white);
        head.position = from;
        Streaks(head, 6, 0.46f, 1.5f, white, 2.6f);
        Streaks(head, 1, 0f, 0.8f, white, 5.5f);
        Vector3 flight = (burst - from).normalized;
        Vector3 across = Vector3.Cross(flight, Vector3.up).normalized;
        float spin = 0f;
        Vector3 beside = across * (headSize * 4.2f) + flight * (headSize * 0.8f) + Vector3.up * (headSize * 0.5f);
        Cut(from + beside, 42f, from, head, Vector3.zero);
        ride = head;
        rideOffset = beside;
        for (float t = 0f; t < fallSeconds; t += Time.deltaTime)
        {
            float u = t / fallSeconds;
            head.position = Vector3.Lerp(from, burst, u * (0.55f + 0.45f * u));
            // Long point trailing, turning about its own line of flight, which braids the streaks.
            spin += 260f * Time.deltaTime;
            head.rotation = Quaternion.FromToRotation(Vector3.up, -flight) * Quaternion.AngleAxis(spin, Vector3.up);
            Focus = head.position;
            yield return null;
        }
        head.position = burst;
        Split = true;
        SplitAt = Time.unscaledTime;
        // From here the player's own view turns to the landing places, for when the controls come back.
        Focus = new Vector3(middle.x, eye.y + 25f, middle.z);
        Debug.Log("[Tutorial] Meteor: broke up.", this);

        // The break-up: rings and rays, splinters, and a crystal for every region. Shot 2: from further off,
        // shaken by the burst.
        head.GetComponent<MeshRenderer>().enabled = false;
        Destroy(head.gameObject, 2f);
        Vector3 burstSeenFrom = Shots ? burst + across * 60f - Vector3.up * 14f : eye;
        Vector3 facing = (burstSeenFrom - burst).normalized;
        Vector3 ringRight = Vector3.Cross(Vector3.up, facing).normalized;
        StartCoroutine(Burst(burst, headSize, white, ringRight, Vector3.Cross(facing, ringRight), 0f));
        StartCoroutine(Splinters(burst, headSize));
        float pieceSize = 3f;
        for (int i = 0; i < pieces.Count; i++)
        {
            Piece p = pieces[i];
            p.body = Shard("Piece - " + p.name, 10 + i, pieceSize, p.theme, p.tint);
            p.body.position = burst;
            Streaks(p.body, 3, 0.44f, 1.2f, p.tint, 2.4f);
            Streaks(p.body, 1, 0f, 0.6f, p.tint, 4f);
        }
        shake = 6f;
        Cut(burstSeenFrom, 50f, burst, null, across * 6f);

        float longest = 0f;
        foreach (Piece p in pieces) longest = Mathf.Max(longest, p.seconds);
        float end = longest + (Shots ? 0.9f : 0.1f);
        int cut = 2;
        for (float t = 0f; t < end; t += Time.deltaTime)
        {
            // Shot 3: the whole map from high above while the far pieces come down.
            if (cut == 2 && t >= 0.9f)
            {
                cut = 3;
                Cut(overview, 65f, middle + Vector3.up * 30f, null, ahead * 6f);
            }
            // Shot 4: the last piece lands close by.
            if (cut == 3 && t >= nearest.seconds - 1.1f)
            {
                cut = 4;
                Vector3 spot = CloseSpot(nearest.land);
                Cut(spot, 48f, nearest.land + Vector3.up * 7f, null, (nearest.land - spot).normalized * 1.5f);
            }
            foreach (Piece p in pieces)
            {
                if (p.down) continue;
                float u = Mathf.Clamp01(t / p.seconds);
                // Slow out of the break-up, faster towards the ground.
                float e = u * (0.45f + 0.55f * u);
                Vector3 next = Vector3.Lerp(burst, p.land, e) + Vector3.up * (Mathf.Sin(e * Mathf.PI) * p.arc);
                Vector3 moved = next - p.body.position;
                if (moved.sqrMagnitude > 1e-6f) p.heading = moved.normalized;
                p.body.position = next;
                p.spin += 300f * Time.deltaTime;
                p.body.rotation = Quaternion.FromToRotation(Vector3.up, -p.heading) * Quaternion.AngleAxis(p.spin, Vector3.up);
                if (u >= 1f) Land(p, pieceSize);
            }
            yield return null;
        }
        foreach (Piece p in pieces) if (!p.down) Land(p, pieceSize);
        Debug.Log($"[Tutorial] Meteor: {Landed} pieces down.", this);
        // The exit sequence cuts back under a white; if nothing does, cut back here after a moment.
        ShotsDone = true;
        if (Shots)
        {
            yield return new WaitForSeconds(1.5f);
            if (InShots) { Debug.LogWarning("[Tutorial] Meteor: nothing ended the shots; cutting back.", this); EndShots(); }
        }

        // The columns stand, then fade, and everything is cleared away.
        yield return new WaitForSeconds(beaconSeconds + 3f);
        Destroy(gameObject);
    }

    private void Land(Piece p, float size)
    {
        p.down = true;
        Landed++;
        // Planted where it fell, its long point up along the way it came.
        if (p.heading.y > -0.35f) p.heading = (p.heading + Vector3.down * 0.6f).normalized;
        p.body.rotation = Quaternion.FromToRotation(Vector3.up, -p.heading) * Quaternion.AngleAxis(p.spin, Vector3.up);
        p.body.position = p.land - p.heading * (size * 0.25f);
        if (p == nearest && shot != null) shake = 2.5f;
        StartCoroutine(Burst(p.land + Vector3.up * 0.3f, size, p.tint, Vector3.right, Vector3.forward, 1.2f));
        if (beaconSeconds > 0f) StartCoroutine(Beacon(p, size));
    }

    // Rings widening and rays shooting out from a point, in the plane of right and up; lift tips the rays out of
    // that plane (the ground's rings lie flat and their rays go up).
    private IEnumerator Burst(Vector3 centre, float size, Color color, Vector3 right, Vector3 up, float lift)
    {
        const int Rings = 3, Rays = 9;
        Vector3 normal = Vector3.Cross(right, up).normalized;
        var rings = new LineRenderer[Rings];
        for (int i = 0; i < Rings; i++) rings[i] = Line("Ring", 56, true, 3f - 0.5f * i, centre);
        var rays = new LineRenderer[Rays];
        var rayDirections = new Vector3[Rays];
        var rayReach = new float[Rays];
        for (int i = 0; i < Rays; i++)
        {
            rays[i] = Line("Ray", 2, false, 2.4f, centre);
            float a = (i + Mathf.Repeat(i * 0.37f, 0.6f)) / Rays * Mathf.PI * 2f;
            rayDirections[i] = ((right * Mathf.Cos(a) + up * Mathf.Sin(a)) + normal * lift).normalized;
            rayReach[i] = 0.6f + Mathf.Repeat(i * 0.53f, 0.7f);
        }
        const float Life = 1.15f;
        for (float t = 0f; t < Life; t += Time.deltaTime)
        {
            for (int i = 0; i < Rings; i++)
            {
                float f = Mathf.Clamp01((t - 0.12f * i) / (Life - 0.12f * i));
                float grown = 1f - (1f - f) * (1f - f);
                Circle(rings[i], centre, right, up, size * (0.6f + grown * (5f + 3.5f * i)));
                Tone(rings[i], color, t < 0.12f * i ? 0f : (1f - f) * (1f - f));
            }
            float r = Mathf.Clamp01(t / 0.6f);
            float thrown = 1f - (1f - r) * (1f - r);
            for (int i = 0; i < Rays; i++)
            {
                float far = size * (1.2f + 9f * thrown * rayReach[i]);
                rays[i].SetPosition(0, centre + rayDirections[i] * Mathf.Lerp(size * 0.7f, far, r * 0.8f));
                rays[i].SetPosition(1, centre + rayDirections[i] * far);
                Tone(rays[i], color, 1f - r);
            }
            yield return null;
        }
        foreach (LineRenderer line in rings) Destroy(line.gameObject);
        foreach (LineRenderer line in rays) Destroy(line.gameObject);
    }

    // Small pale crystals thrown out of the break-up, shrinking to nothing as they fall.
    private IEnumerator Splinters(Vector3 centre, float size)
    {
        const int Count = 10;
        var bodies = new Transform[Count];
        var speeds = new Vector3[Count];
        var sizes = new float[Count];
        for (int i = 0; i < Count; i++)
        {
            sizes[i] = size * (0.12f + 0.14f * Mathf.Repeat(i * 0.47f, 1f));
            bodies[i] = Shard("Splinter", 30 + i, sizes[i], "Stone", Color.white);
            bodies[i].position = centre;
            Vector3 dir = Quaternion.Euler(Mathf.Repeat(i * 97f, 360f), Mathf.Repeat(i * 151f, 360f), 0f) * Vector3.forward;
            speeds[i] = dir * (28f + 26f * Mathf.Repeat(i * 0.29f, 1f));
            bodies[i].rotation = Quaternion.LookRotation(dir);
        }
        const float Life = 1.3f;
        for (float t = 0f; t < Life; t += Time.deltaTime)
        {
            float left = 1f - t / Life;
            for (int i = 0; i < Count; i++)
            {
                speeds[i] += Vector3.down * (14f * Time.deltaTime);
                bodies[i].position += speeds[i] * Time.deltaTime;
                bodies[i].Rotate(220f * Time.deltaTime, 140f * Time.deltaTime, 0f, Space.Self);
                bodies[i].localScale = Vector3.one * sizes[i] * left;
            }
            yield return null;
        }
        foreach (Transform body in bodies) Destroy(body.gameObject);
    }

    // A thin column of light over the landing place with rings rising up it: bright at once, then slowly gone,
    // and the crystal goes with it.
    private IEnumerator Beacon(Piece p, float size)
    {
        LineRenderer column = Line("Beacon - " + p.name, 2, false, 3f, p.land + Vector3.up * 20f);
        column.SetPosition(0, p.land);
        column.SetPosition(1, p.land + Vector3.up * beaconHeight);
        const int Rings = 3;
        var rings = new LineRenderer[Rings];
        for (int i = 0; i < Rings; i++) rings[i] = Line("Beacon ring", 40, true, 2f, p.land + Vector3.up * 10f);
        for (float t = 0f; t < beaconSeconds; t += Time.deltaTime)
        {
            float left = 1f - t / beaconSeconds;
            // A burst of light on landing, then a steady column that fades over its last third.
            float strike = Mathf.Clamp01(1f - t / 0.7f);
            float shine = Mathf.Clamp01(left * 3f) * (0.55f + 0.45f * strike);
            column.startColor = new Color(p.tint.r * shine, p.tint.g * shine, p.tint.b * shine, 1f);
            column.endColor = Color.black;
            for (int i = 0; i < Rings; i++)
            {
                float up = Mathf.Repeat(t / 5f + i / (float)Rings, 1f);
                Circle(rings[i], p.land + Vector3.up * (0.5f + up * beaconHeight * 0.45f), Vector3.right, Vector3.forward, size * (0.9f + 1.6f * up));
                Tone(rings[i], p.tint, shine * (1f - up) * (1f - up) * Mathf.Clamp01(up * 12f));
            }
            float remaining = beaconSeconds - t;
            if (remaining < 1.5f && p.body != null) p.body.localScale = Vector3.one * size * (remaining / 1.5f);
            yield return null;
        }
        Destroy(column.gameObject);
        foreach (LineRenderer line in rings) Destroy(line.gameObject);
        if (p.body != null) Destroy(p.body.gameObject);
    }

    // ---------------- What it is drawn with ----------------

    // A faceted crystal: a ring of corners with a long point above and a short one below, flat faces. One unit
    // across; in flight the long point trails.
    private static Mesh ShardMesh(int seed)
    {
        if (shardMeshes.TryGetValue(seed, out Mesh cached) && cached != null) return cached;
        var random = new System.Random(seed * 7919 + 13);
        float Next() => (float)random.NextDouble();
        int sides = 5 + seed % 2;
        Vector3 top = new Vector3((Next() - 0.5f) * 0.14f, 1.15f + Next() * 0.3f, (Next() - 0.5f) * 0.14f);
        Vector3 bottom = new Vector3((Next() - 0.5f) * 0.1f, -0.5f - Next() * 0.2f, (Next() - 0.5f) * 0.1f);
        var ring = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = (i + Next() * 0.5f) / sides * Mathf.PI * 2f;
            float r = 0.36f + Next() * 0.16f;
            ring[i] = new Vector3(Mathf.Cos(a) * r, (Next() - 0.5f) * 0.3f, Mathf.Sin(a) * r);
        }
        var corners = new List<Vector3>();
        void Face(Vector3 a, Vector3 b, Vector3 c)
        {
            // Faces look outwards whichever way the ring runs.
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f) { Vector3 swap = b; b = c; c = swap; }
            corners.Add(a); corners.Add(b); corners.Add(c);
        }
        for (int i = 0; i < sides; i++)
        {
            Face(top, ring[i], ring[(i + 1) % sides]);
            Face(bottom, ring[(i + 1) % sides], ring[i]);
        }
        var triangles = new int[corners.Count];
        for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
        var mesh = new Mesh { name = "Meteor shard " + seed, hideFlags = HideFlags.DontSave };
        mesh.SetVertices(corners);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        shardMeshes[seed] = mesh;
        return mesh;
    }

    private Transform Shard(string name, int seed, float size, string theme, Color fallback)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * size;
        go.AddComponent<MeshFilter>().sharedMesh = ShardMesh(seed);
        var renderer = go.AddComponent<MeshRenderer>();
        // The stylised decor look of the world; these materials are StylizedLook's own and are not destroyed here.
        Material material = StylizedLook.MaterialFor(theme);
        if (material == null)
        {
            Shader glow = Shader.Find("Capstone/Cave/Glow");
            material = new Material(glow != null ? glow : Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.DontSave };
            material.color = fallback;
            made.Add(material);
        }
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go.transform;
    }

    // Thin streaks left behind a crystal from points round it; as it turns they braid.
    private void Streaks(Transform body, int count, float radius, float seconds, Color color, float pixels)
    {
        for (int i = 0; i < count; i++)
        {
            var at = new GameObject("Streak").transform;
            at.SetParent(body, false);
            float a = i / (float)Mathf.Max(count, 1) * Mathf.PI * 2f;
            at.localPosition = new Vector3(Mathf.Cos(a) * radius, -0.1f, Mathf.Sin(a) * radius);
            var trail = at.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = lineMaterial;
            trail.time = seconds * (0.7f + 0.3f * Mathf.Repeat(i * 0.61f, 1f));
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.15f);
            trail.widthMultiplier = 0.2f;
            trail.minVertexDistance = 0.4f;
            trail.numCapVertices = 2;
            trail.alignment = LineAlignment.View;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            // Additive lines: they fade by going dark, not by alpha.
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.Lerp(color, Color.white, 0.6f), 0f), new GradientColorKey(color, 0.3f), new GradientColorKey(Color.black, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            trail.colorGradient = fade;
            thins.Add(new Thin { line = trail, at = at, pixels = pixels });
        }
    }

    private LineRenderer Line(string name, int points, bool loop, float pixels, Vector3 place)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = lineMaterial;
        line.useWorldSpace = true;
        line.loop = loop;
        line.positionCount = points;
        line.widthMultiplier = 0.2f;
        line.alignment = LineAlignment.View;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.startColor = line.endColor = Color.black;
        thins.Add(new Thin { line = line, place = place, pixels = pixels });
        return line;
    }

    private static void Circle(LineRenderer line, Vector3 centre, Vector3 right, Vector3 up, float radius)
    {
        int n = line.positionCount;
        for (int i = 0; i < n; i++)
        {
            float a = i / (float)n * Mathf.PI * 2f;
            line.SetPosition(i, centre + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius);
        }
    }

    private static void Tone(LineRenderer line, Color color, float shine)
    {
        line.startColor = line.endColor = new Color(color.r * shine, color.g * shine, color.b * shine, 1f);
    }

    // A colour for each region, so the pieces read as different things.
    private static Color Tint(string region)
    {
        switch (region)
        {
            case "Flower Field": return new Color(1f, 0.62f, 0.8f);
            case "Cave": return new Color(0.5f, 0.9f, 1f);
            case "Mining Island": return new Color(1f, 0.85f, 0.4f);
            case "Mushroom Basin": return new Color(0.6f, 1f, 0.62f);
            case "Tower": return new Color(0.78f, 0.62f, 1f);
            default: return new Color(1f, 0.95f, 0.8f);
        }
    }

    // The stylised look's theme for each region's crystal.
    private static string Theme(string region)
    {
        switch (region)
        {
            case "Flower Field": return "Heat";
            case "Cave": return "Time";
            case "Mining Island": return "Light";
            case "Mushroom Basin": return "Life";
            default: return "Stone";
        }
    }

    private void OnDestroy()
    {
        EndShots();
        foreach (Material material in made) if (material != null) Destroy(material);
    }
}
