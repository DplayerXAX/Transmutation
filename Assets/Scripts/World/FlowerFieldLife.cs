using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The flower field's small ecosystem in Scene_World (2026-12-05), two loops woven together:
///   A. Seed bubbles: the instanced bubble lilies near the player release bubbles; wherever a bubble pops over the
///      field (timed out, against rock, popped by the player, shot from a carried lily) a seed drops to the ground
///      below and a new lily grows there. The lily count stays the same: an old lily out of view (or a lily that was
///      carried off, or one in the clearing) withers and its slot is reused, so the field slowly moves to where the
///      bubbles go. Three wild Bellows round the clearing sigh every few seconds and blow bubbles (and so seeds) along.
///   B. Bloom tide: every couple of minutes (or at once when the player shoots a bubble into one of the three heart
///      flowers round the clearing) a wave of bloom sweeps from that heart through the clearing. Lilies swell as it
///      passes and release bubbles (which seed, so the paths tides take grow denser), and the lilies round the clearing
///      send a spiral stair of bubbles up round the clearing towards the Spring stone (RegionWater.FallSpring) for a
///      while. Hop up it from bubble to bubble (Space bursts out upwards).
/// Added by itself when Scene_World loads (the scene file is not changed); starts once the terrain is complete.
/// FlowerFieldLife.Enabled = false leaves it out; StairToSpring = false keeps the stair low (a lookout).
/// </summary>
public sealed class FlowerFieldLife : MonoBehaviour
{
    public static bool Enabled = true;
    /// <summary>The tide's bubble stair climbs to the Spring stone (a second way up); false = a low lookout stair.</summary>
    public static bool StairToSpring = true;
    public static FlowerFieldLife Instance { get; private set; }
    /// <summary>Petal-wall labyrinth round the clearing (PetalLabyrinth).</summary>
    public static bool UseLabyrinth = true;
    /// <summary>Scene decor in the field that looked interactive or out of place (Daniel 2026-12-05); hidden in Play.</summary>
    public static readonly string[] HiddenDecor = { "05e Lily groves — flower field vignettes" };
    /// <summary>The Spring stone's pool (same as RegionWater.FallSpring, sky climb 2026-12-05); the clearing lies under it.</summary>
    public static readonly Vector3 SpringPoint = new Vector3(-60f, 57.2f, 31.2f);

    // ---------------- Tuning ----------------

    [Header("A. Seed bubbles")]
    public float ambientInterval = 0.7f;
    public float ambientRange = 38f;
    public int fieldBubbleCap = 22;
    public float seedDelay = 2.5f, witherSeconds = 5f, growSeconds = 8f;
    public float seedSpacing = 0.9f;
    [Header("B. Bloom tide")]
    public float clearingRadius = 8f, heartDistance = 15f;
    public float tidePeriod = 120f, tideCooldown = 30f, tideSpeed = 9f, tideLength = 60f, tideHalfWidth = 14f;
    public int tideBubbles = 16;
    public float stairStep = 3f, stairArc = 2.8f, stairLife = 55f;
    [Header("Bellows")]
    public int bellowsCount = 3;
    public float bellowsDistance = 26f;
    public Vector2 sighEvery = new Vector2(9f, 13f);

    // ---------------- Boot ----------------

    private static bool hooked;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { hooked = false; Instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (hooked) return;
        SceneManager.sceneLoaded += OnSceneLoaded;
        hooked = true;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!Enabled || scene.name != RegionTitles.WorldSceneName || FindFirstObjectByType<FlowerFieldLife>() != null) return;
        var go = new GameObject("Flower Field Life");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<FlowerFieldLife>();
    }

    // ---------------- State ----------------

    private ProceduralWorld world;
    private LilyField field;
    private TrappingBubble bubblePrefab;
    private bool started;
    private Camera eye;
    private Rect fieldArea;
    private Vector3 clearing;
    private readonly List<int> scratch = new List<int>();
    private readonly RaycastHit[] hits = new RaycastHit[16];

    private readonly List<TrappingBubble> fieldBubbles = new List<TrappingBubble>();
    private float nextAmbient;

    private struct Seed { public Vector3 at; public float when, giveUp; }
    private readonly List<Seed> seeds = new List<Seed>();
    private readonly Queue<int> freeSlots = new Queue<int>();
    private sealed class Change { public int lily; public float from, to, start, seconds; public Vector3 moveTo; public bool move; public float yaw; }
    private readonly List<Change> changes = new List<Change>();
    private readonly HashSet<int> busy = new HashSet<int>();

    private sealed class Heart { public Transform t; public Vector3 at; public float pulse; }
    private readonly List<Heart> hearts = new List<Heart>();
    private float nextTide, lastTide = -999f;
    private int nextHeart;

    private bool tideRunning;
    private Vector3 tideFrom, tideDir;
    private float tideFront;
    private readonly List<int> lane = new List<int>();
    private readonly List<float> laneAlong = new List<float>();
    private int laneNext, tideMade;
    private bool stairLaunched;

    private sealed class Step { public TrappingBubble bubble; public Vector3 slot; public float until; }
    private readonly List<Step> stair = new List<Step>();
    private readonly List<Vector3> stairSlots = new List<Vector3>();

    private sealed class Bellows { public BellowsCreature b; public float next; }
    private readonly List<Bellows> bellows = new List<Bellows>();

    public int SeedsPlanted { get; private set; }
    public int TidesRun { get; private set; }
    public int StairSteps => stairSlots.Count;
    public string Report { get; private set; } = "";
    public Vector3 Clearing => clearing;
    /// <summary>Starts a bloom tide from the next heart now (for checks).</summary>
    public void TriggerTide() { if (started && !tideRunning && hearts.Count > 0) StartTide(nextHeart); }

    private void Awake() => Instance = this;
    private void OnEnable() => TrappingBubble.Popped += OnBubblePopped;
    private void OnDisable() => TrappingBubble.Popped -= OnBubblePopped;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Update()
    {
        if (!started) { TryStart(); return; }
        float now = Time.time;
        if (eye == null || !eye.isActiveAndEnabled) eye = Camera.main;
        UpdateAmbient(now);
        UpdateSeeds(now);
        UpdateChanges(now);
        UpdateTide(now);
        UpdateHearts(now);
        UpdateBellows(now);
    }

    private void FixedUpdate()
    {
        if (!started) return;
        // Stair bubbles are pulled to their places unless someone rides them.
        for (int i = stair.Count - 1; i >= 0; i--)
        {
            Step s = stair[i];
            if (s.bubble == null || s.bubble.IsPopped) { stair.RemoveAt(i); continue; }
            if (s.bubble.IsOccupied || s.bubble.IsLeashed) continue;
            Vector3 to = s.slot - s.bubble.transform.position;
            s.bubble.Tug(Vector3.ClampMagnitude(to * 1.4f, 7f));
        }
    }

    private void TryStart()
    {
        if (world == null) world = FindFirstObjectByType<ProceduralWorld>();
        if (world == null || !world.GenerationComplete) return;
        field = FindFirstObjectByType<LilyField>();
        if (field == null || field.Count == 0 || field.LivePrefab == null || field.LivePrefab.BubblePrefab == null)
        {
            Report = "no lily field";
            enabled = false;
            return;
        }
        bubblePrefab = field.LivePrefab.BubblePrefab;
        started = true;
        field.TryFieldBounds(out Bounds b);
        fieldArea = Rect.MinMaxRect(b.min.x - 6f, b.min.z - 6f, b.max.x + 6f, b.max.z + 6f);

        Vector3 spring = SpringPoint;
        // The field's ground under the Spring stone (terrain only, not the stone itself).
        clearing = Ground(new Vector3(spring.x, spring.y, spring.z), out _, 0f, 160f, TerrainMask);
        // The clearing: its lilies wither at once and wait as free slots for seeds.
        scratch.Clear();
        field.LiliesNear(clearing, clearingRadius, scratch);
        foreach (int i in scratch) { field.SetGrowth(i, 0f); freeSlots.Enqueue(i); }

        int cleared = scratch.Count;

        HideOldDecor();
        BuildHearts();
        PlanBellows();
        if (UseLabyrinth) BuildLabyrinth();
        BuildBellows();
        BuildStairSlots();
        nextTide = Time.time + 25f;
        Report = $"clearing {clearing:0}, {cleared} lilies cleared, {hearts.Count} hearts, stair {stairSlots.Count} steps, {bellows.Count} bellows, " +
            $"labyrinth {labyrinth.walls} walls / {labyrinth.blades} blades / {labyrinth.metres:0} m";
        Debug.Log("Flower Field Life: " + Report);
    }

    // ---------------- Ground ----------------

    // The highest solid surface below a point (terrain, stones), ignoring creatures, bubbles and triggers.
    private Vector3 Ground(Vector3 above, out Vector3 normal, float from = 6f, float depth = 120f, int mask = ~0)
    {
        normal = Vector3.up;
        int n = Physics.RaycastNonAlloc(above + Vector3.up * from, Vector3.down, hits, depth, mask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue; Vector3 point = above;
        for (int i = 0; i < n; i++)
        {
            if (hits[i].distance >= best || hits[i].collider.GetComponentInParent<Creature>() != null) continue;
            if (hits[i].collider.GetComponentInParent<SmoothFirstPersonController>() != null) continue;
            if (hits[i].collider.GetComponentInParent<WaterBody>() != null) continue;
            best = hits[i].distance; point = hits[i].point; normal = hits[i].normal;
        }
        if (best == float.MaxValue) { point.y = WorldMapTerrain.Height(above.x, above.z); }
        return point;
    }

    private int TerrainMask => world != null ? (1 << world.TerrainLayer) : ~0;

    private bool InField(Vector3 p)
    {
        if (!fieldArea.Contains(new Vector2(p.x, p.z))) return false;
        // Only where lilies already grow near by (not out over the mushroom basin or the crack).
        scratch.Clear();
        field.LiliesNear(p, 12f, scratch);
        return scratch.Count >= 3;
    }

    private bool InClearing(Vector3 p) => new Vector2(p.x - clearing.x, p.z - clearing.z).sqrMagnitude < clearingRadius * clearingRadius;

    // ---------------- A. Bubbles from the lilies ----------------

    private TrappingBubble Launch(Vector3 at)
    {
        TrappingBubble bubble = Instantiate(bubblePrefab, at, Quaternion.identity);
        SceneManager.MoveGameObjectToScene(bubble.gameObject, gameObject.scene);
        bubble.LifetimeLimited = true;
        bubble.Launch(null, null, Vector3.zero);
        return bubble;
    }

    private void UpdateAmbient(float now)
    {
        if (now < nextAmbient || eye == null) return;
        nextAmbient = now + ambientInterval;
        fieldBubbles.RemoveAll(b => b == null || b.IsPopped);
        if (fieldBubbles.Count >= fieldBubbleCap || TrappingBubble.LiveCount >= BubbleFlower.AmbientBubbleCap) return;
        Vector3 player = eye.transform.position;
        if (!fieldArea.Contains(new Vector2(player.x, player.z))) return;
        // A random grown lily within range; a few tries so the pick is spread over the area.
        for (int attempt = 0; attempt < 4; attempt++)
        {
            Vector2 r = Random.insideUnitCircle * ambientRange;
            scratch.Clear();
            field.LiliesNear(player + new Vector3(r.x, 0f, r.y), 3f, scratch);
            if (scratch.Count == 0) continue;
            int i = scratch[Random.Range(0, scratch.Count)];
            if (busy.Contains(i) || field.IsLiveOrTaken(i) || field.Growth(i) < 0.95f) continue;
            fieldBubbles.Add(Launch(field.LilyHead(i) + Vector3.up * 0.55f));
            return;
        }
    }

    // ---------------- A. Seeds ----------------

    private void OnBubblePopped(TrappingBubble bubble, Vector3 at)
    {
        if (!started || seeds.Count >= 40 || !InField(at) || InClearing(at)) return;
        foreach (Heart h in hearts) if ((h.at - at).sqrMagnitude < 9f) return;
        seeds.Add(new Seed { at = at, when = Time.time + seedDelay, giveUp = Time.time + 25f });
    }

    private void UpdateSeeds(float now)
    {
        for (int s = seeds.Count - 1; s >= 0; s--)
        {
            Seed seed = seeds[s];
            if (now < seed.when) continue;
            if (now > seed.giveUp) { seeds.RemoveAt(s); continue; }
            Vector3 ground = Ground(seed.at, out Vector3 normal, 1f);
            if (normal.y < 0.7f || InClearing(ground)) { seeds.RemoveAt(s); continue; }
            // Not on top of another lily: small random offsets, never a grid.
            if (!FindRoom(ref ground)) { seeds.RemoveAt(s); continue; }
            int slot = TakeSlot(ground);
            if (slot < 0) { seed.when = now + 2f; seeds[s] = seed; continue; }
            seeds.RemoveAt(s);
            SeedsPlanted++;
            busy.Add(slot);
            float yaw = Random.Range(0f, 360f);
            float waitWither = field.Growth(slot) > 0.05f ? witherSeconds : 0f;
            changes.Add(new Change { lily = slot, from = field.Growth(slot), to = 0f, start = now, seconds = Mathf.Max(0.01f, waitWither), move = true, moveTo = ground, yaw = yaw });
        }
    }

    private bool FindRoom(ref Vector3 ground)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            scratch.Clear();
            field.LiliesNear(ground, seedSpacing, scratch);
            bool crowded = false;
            foreach (int i in scratch) if (field.Growth(i) > 0.05f || busy.Contains(i)) { crowded = true; break; }
            if (!crowded) return true;
            Vector2 r = Random.insideUnitCircle.normalized * Random.Range(seedSpacing, seedSpacing * 2.2f);
            ground = Ground(ground + new Vector3(r.x, 2f, r.y), out Vector3 normal, 1f);
            if (normal.y < 0.7f) return false;
        }
        return false;
    }

    // A free slot (clearing, carried off), else an old lily out of the player's view near the seed.
    private int TakeSlot(Vector3 near)
    {
        while (freeSlots.Count > 0)
        {
            int i = freeSlots.Dequeue();
            if (!busy.Contains(i) && (!field.IsLiveOrTaken(i) || field.IsTaken(i))) return i;
        }
        Vector3 view = eye != null ? eye.transform.position : near;
        Vector3 look = eye != null ? eye.transform.forward : Vector3.forward;
        for (int ring = 0; ring < 3; ring++)
        {
            scratch.Clear();
            field.LiliesNear(near, 24f + ring * 24f, scratch);
            if (scratch.Count == 0) continue;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                int i = scratch[Random.Range(0, scratch.Count)];
                if (busy.Contains(i) || field.IsLiveOrTaken(i) || field.Growth(i) < 0.95f) continue;
                Vector3 p = field.LilyPosition(i);
                if (InClearing(p)) continue;
                Vector3 d = p - view;
                // Out of sight: behind the player, or far off.
                if (d.sqrMagnitude > 45f * 45f || Vector3.Dot(d.normalized, look) < -0.1f) return i;
            }
        }
        return -1;
    }

    private void UpdateChanges(float now)
    {
        for (int c = changes.Count - 1; c >= 0; c--)
        {
            Change ch = changes[c];
            float t = Mathf.Clamp01((now - ch.start) / ch.seconds);
            float eased = t * t * (3f - 2f * t);
            if (field.IsLiveOrTaken(ch.lily) && !field.IsTaken(ch.lily))
            {
                // A real flower stands in for it now (only full-size lilies are swapped): leave it at full size.
                field.SetGrowth(ch.lily, 1f);
                busy.Remove(ch.lily); changes.RemoveAt(c); continue;
            }
            field.SetGrowth(ch.lily, Mathf.Lerp(ch.from, ch.to, eased));
            if (t < 1f) continue;
            if (ch.move)
            {
                // Withered: move to the seed and grow from nothing.
                field.SetGrowth(ch.lily, 0f);
                field.Relocate(ch.lily, ch.moveTo, ch.yaw);
                field.SetGrowth(ch.lily, 0f);
                ch.move = false; ch.from = 0f; ch.to = 1f; ch.start = now; ch.seconds = growSeconds;
                continue;
            }
            busy.Remove(ch.lily);
            changes.RemoveAt(c);
        }
    }

    // ---------------- B. Hearts and the bloom tide ----------------

    private void BuildHearts()
    {
        float[] angles = { 150f, 270f, 30f };
        var root = new GameObject("Heart flowers").transform;
        root.SetParent(transform, false);
        for (int k = 0; k < angles.Length; k++)
        {
            float a = angles[k] * Mathf.Deg2Rad;
            Vector3 at = Ground(clearing + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * heartDistance, out _, 20f, 60f, TerrainMask);
            var go = new GameObject("Heart flower " + (k + 1));
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.transform.localScale = Vector3.one * 3.2f;
            go.AddComponent<MeshFilter>().sharedMesh = field.LilyMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            Material look = field.LiveToneMaterial(k) != null ? field.LiveToneMaterial(k) : field.ToneMaterial(k);
            var mats = new Material[Mathf.Max(1, field.LilyMesh.subMeshCount)];
            for (int m = 0; m < mats.Length; m++) mats[m] = look;
            renderer.sharedMaterials = mats;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // The cup catches bubbles: a trigger round the head.
            var cup = go.AddComponent<SphereCollider>();
            cup.isTrigger = true;
            cup.center = Vector3.up * field.LilyMesh.bounds.max.y * 0.8f;
            cup.radius = 0.45f;
            go.AddComponent<HeartCatch>().owner = this;
            hearts.Add(new Heart { t = go.transform, at = go.transform.position + Vector3.up * 3.2f * field.LilyMesh.bounds.max.y * 0.8f });
        }
        // Lilies standing in a heart flower's place make room.
        foreach (Heart h in hearts)
        {
            scratch.Clear();
            field.LiliesNear(h.t.position, 2.2f, scratch);
            foreach (int i in scratch) { field.SetGrowth(i, 0f); freeSlots.Enqueue(i); }
        }
    }

    private sealed class HeartCatch : MonoBehaviour
    {
        public FlowerFieldLife owner;
        private void OnTriggerEnter(Collider other)
        {
            var bubble = other.GetComponentInParent<TrappingBubble>();
            if (bubble == null || bubble.IsPopped || bubble.IsOccupied || owner == null) return;
            owner.HeartFed(this, bubble);
        }
    }

    private void HeartFed(HeartCatch heart, TrappingBubble bubble)
    {
        int k = hearts.FindIndex(h => h.t == heart.transform);
        if (k < 0) return;
        bubble.Pop();
        hearts[k].pulse = 1f;
        if (!tideRunning && Time.time - lastTide > tideCooldown) StartTide(k);
    }

    private void UpdateHearts(float now)
    {
        float charge = Mathf.Clamp01(1f - (nextTide - now) / tidePeriod);
        foreach (Heart h in hearts)
        {
            h.pulse = Mathf.MoveTowards(h.pulse, 0f, Time.deltaTime * 0.8f);
            float breathe = 1f + 0.04f * Mathf.Sin(now * (1.2f + charge * 3f)) + h.pulse * 0.25f;
            h.t.localScale = Vector3.one * 3.2f * breathe;
        }
        if (!tideRunning && now >= nextTide)
        {
            Vector3 player = eye != null ? eye.transform.position : clearing;
            if ((player - clearing).sqrMagnitude < 110f * 110f) StartTide(nextHeart);
            else nextTide = now + 10f;
        }
    }

    private void StartTide(int heart)
    {
        tideRunning = true;
        lastTide = Time.time;
        nextHeart = (heart + 1) % Mathf.Max(1, hearts.Count);
        TidesRun++;
        tideFrom = hearts[heart].t.position;
        tideDir = clearing - tideFrom; tideDir.y = 0f; tideDir.Normalize();
        tideFront = 0f; laneNext = 0; tideMade = 0; stairLaunched = false;
        // The lane: lilies in a band from the heart through the clearing and beyond, sorted by distance along it.
        lane.Clear(); laneAlong.Clear(); scratch.Clear();
        Vector3 mid = tideFrom + tideDir * tideLength * 0.5f;
        field.LiliesNear(mid, Mathf.Sqrt(tideLength * tideLength * 0.25f + tideHalfWidth * tideHalfWidth), scratch);
        var sorted = new List<KeyValuePair<float, int>>();
        foreach (int i in scratch)
        {
            Vector3 d = field.LilyPosition(i) - tideFrom; d.y = 0f;
            float along = Vector3.Dot(d, tideDir);
            if (along < 0f || along > tideLength) continue;
            if ((d - tideDir * along).sqrMagnitude > tideHalfWidth * tideHalfWidth) continue;
            sorted.Add(new KeyValuePair<float, int>(along, i));
        }
        sorted.Sort((a, b) => a.Key.CompareTo(b.Key));
        foreach (var p in sorted) { lane.Add(p.Value); laneAlong.Add(p.Key); }
    }

    private void UpdateTide(float now)
    {
        if (!tideRunning) return;
        tideFront += tideSpeed * Time.deltaTime;
        int stride = Mathf.Max(1, lane.Count / Mathf.Max(1, tideBubbles));
        while (laneNext < lane.Count && laneAlong[laneNext] <= tideFront)
        {
            int i = lane[laneNext];
            if (!busy.Contains(i) && !field.IsLiveOrTaken(i) && field.Growth(i) > 0.95f)
            {
                // A bloom pulse: swell and settle back.
                busy.Add(i);
                changes.Add(new Change { lily = i, from = 1.45f, to = 1f, start = now, seconds = 1.6f });
                field.SetGrowth(i, 1.45f);
                if (laneNext % stride == 0 && tideMade < tideBubbles && TrappingBubble.LiveCount < BubbleFlower.AmbientBubbleCap + 20)
                {
                    tideMade++;
                    fieldBubbles.Add(Launch(field.LilyHead(i) + Vector3.up * 0.55f));
                }
            }
            laneNext++;
        }
        float toClearing = Vector3.Distance(new Vector3(tideFrom.x, 0f, tideFrom.z), new Vector3(clearing.x, 0f, clearing.z));
        if (!stairLaunched && tideFront >= toClearing - clearingRadius) { stairLaunched = true; LaunchStair(); }
        if (tideFront > tideLength + 3f)
        {
            tideRunning = false;
            nextTide = now + tidePeriod;
        }
    }

    // ---------------- B. The bubble stair ----------------

    private void BuildStairSlots()
    {
        stairSlots.Clear();
        float bottom = clearing.y + 3f, top = clearing.y + 14f, radius = clearingRadius - 1f;
        if (StairToSpring && FindSpringStone(out float stoneTop, out float stoneEdge))
        {
            top = stoneTop - 1.2f;
            radius = Mathf.Max(radius, stoneEdge + 2.5f);
        }
        int steps = Mathf.Max(3, Mathf.CeilToInt((top - bottom) / stairStep) + 1);
        float rise = (top - bottom) / (steps - 1);
        float dTheta = stairArc / radius;
        // Start on the side facing the field's low end, wind anticlockwise.
        float theta = Mathf.Atan2(-1f, 1f);
        for (int s = 0; s < steps; s++)
        {
            stairSlots.Add(new Vector3(clearing.x + Mathf.Cos(theta) * radius, bottom + rise * s, clearing.z + Mathf.Sin(theta) * radius));
            theta += dTheta;
        }
    }

    // The Spring stone's top height and how far its rim reaches from the spring (sky climb thread, 2026-12-05).
    private bool FindSpringStone(out float topY, out float edge)
    {
        Vector3 spring = SpringPoint;
        topY = 0f; edge = 0f;
        bool any = false;
        for (float r = 0f; r <= 14f; r += 1f)
        {
            bool ring = false;
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                Vector3 from = spring + new Vector3(Mathf.Cos(a) * r, 8f, Mathf.Sin(a) * r);
                if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 14f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.collider.GetComponentInParent<Creature>() != null) continue;
                ring = true;
                if (!any || hit.point.y > topY) topY = hit.point.y;
                any = true;
            }
            if (ring) edge = r; else if (any) break;
        }
        return any && topY > clearing.y + 10f;
    }

    private void LaunchStair()
    {
        if (stairSlots.Count == 0) return;
        for (int i = stair.Count - 1; i >= 0; i--) if (stair[i].bubble == null || stair[i].bubble.IsPopped) stair.RemoveAt(i);
        // Each step comes from a lily round the clearing, nearest its slot, and flies up into place.
        for (int s = 0; s < stairSlots.Count; s++)
        {
            if (stair.Exists(x => x.slot == stairSlots[s])) continue;
            Vector3 slot = stairSlots[s];
            scratch.Clear();
            field.LiliesNear(new Vector3(slot.x, clearing.y, slot.z), clearingRadius + 8f, scratch);
            int best = -1; float bestD = float.MaxValue;
            foreach (int i in scratch)
            {
                if (field.IsLiveOrTaken(i) || field.Growth(i) < 0.9f) continue;
                float d = (field.LilyPosition(i) - new Vector3(slot.x, clearing.y, slot.z)).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            Vector3 from = best >= 0 ? field.LilyHead(best) + Vector3.up * 0.55f : new Vector3(slot.x, clearing.y + 1.5f, slot.z);
            TrappingBubble b = Launch(from);
            stair.Add(new Step { bubble = b, slot = slot, until = Time.time + stairLife });
        }
    }

    // ---------------- Old decor, labyrinth ----------------

    private PetalLabyrinth.Result labyrinth;

    private void HideOldDecor()
    {
        foreach (string name in HiddenDecor)
        {
            GameObject go = GameObject.Find(name);
            if (go != null) go.SetActive(false);
        }
    }

    private void BuildLabyrinth()
    {
        // Nothing may wall in a creature, the rest spot, a heart flower or a bellows.
        var keep = new List<Vector3>();
        foreach (Heart h in hearts) keep.Add(h.t.position);
        foreach (var (at, _) in bellowsPlan) keep.Add(at);
        foreach (Creature c in FindObjectsByType<Creature>(FindObjectsSortMode.None))
            if (!(c is LeashBubble) && (c.transform.position - clearing).sqrMagnitude < 90f * 90f) keep.Add(c.transform.position);
        labyrinth = PetalLabyrinth.Build(transform, clearing,
            flat =>
            {
                Vector3 g = Ground(flat + Vector3.up * 30f, out Vector3 normal, 0f, 80f, TerrainMask);
                bool ok = normal.y > 0.55f && !InClearing(g) && Mathf.Abs(g.y - flat.y) < 26f && OnFieldFloor(g);
                return (ok, g);
            },
            keep,
            at =>
            {
                scratch.Clear();
                field.LiliesNear(at, 0.9f, scratch);
                foreach (int i in scratch) if (field.Growth(i) > 0f) { field.SetGrowth(i, 0f); freeSlots.Enqueue(i); }
            },
            p => fieldArea.Contains(new Vector2(p.x, p.z)) && LiliesWithin(p, 10f) >= 3);
    }

    // On the field's floor, not on a floating stone: lilies near by grow at about this height (or none are near).
    private bool OnFieldFloor(Vector3 g)
    {
        scratch.Clear();
        field.LiliesNear(g, 6f, scratch);
        if (scratch.Count == 0) return true;
        float nearest = float.MaxValue, y = g.y;
        foreach (int i in scratch)
        {
            Vector3 p = field.LilyPosition(i);
            float d = new Vector2(p.x - g.x, p.z - g.z).sqrMagnitude;
            if (d < nearest) { nearest = d; y = p.y; }
        }
        return Mathf.Abs(y - g.y) < 3f;
    }

    private int LiliesWithin(Vector3 p, float r)
    {
        scratch.Clear();
        field.LiliesNear(p, r, scratch);
        return scratch.Count;
    }

    // ---------------- Wild bellows ----------------

    // In the labyrinth's corridors, facing along them, so their breath sends bubbles (and seeds) round the rings.
    private static readonly (float radius, float angle)[] BellowsSpots = { (24f, 140f), (24f, 300f), (32f, 200f) };
    private readonly List<(Vector3 at, Vector3 face)> bellowsPlan = new List<(Vector3, Vector3)>();

    private void PlanBellows()
    {
        bellowsPlan.Clear();
        for (int k = 0; k < BellowsSpots.Length && k < bellowsCount; k++)
        {
            float a = BellowsSpots[k].angle * Mathf.Deg2Rad;
            Vector3 at = Ground(clearing + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * BellowsSpots[k].radius, out Vector3 normal, 20f, 60f, TerrainMask);
            if (normal.y < 0.6f) continue;
            bellowsPlan.Add((at, new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a))));
        }
    }

    private void BuildBellows()
    {
        var root = new GameObject("Wild bellows").transform;
        root.SetParent(transform, false);
        for (int k = 0; k < bellowsPlan.Count; k++)
        {
            var (at, face) = bellowsPlan[k];
            var go = new GameObject("Wild Bellows " + (k + 1));
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(at + Vector3.up * 1.1f, Quaternion.LookRotation(face));
            go.AddComponent<Rigidbody>();
            go.AddComponent<SphereCollider>();
            var creature = go.AddComponent<BellowsCreature>();
            bellows.Add(new Bellows { b = creature, next = Time.time + Random.Range(sighEvery.x, sighEvery.y) });
            // Lilies under it make room.
            scratch.Clear();
            field.LiliesNear(at, 1.6f, scratch);
            foreach (int i in scratch) { field.SetGrowth(i, 0f); freeSlots.Enqueue(i); }
        }
    }

    private void UpdateBellows(float now)
    {
        foreach (Bellows w in bellows)
        {
            if (w.b == null || w.b.IsDead || w.b.IsCarried || w.b.IsBubbleCaptured || now < w.next) continue;
            w.next = now + Random.Range(sighEvery.x, sighEvery.y);
            // The warm field keeps them filled (heat 22 of 30: swollen, never floating off).
            if (w.b.Heat < 22f) w.b.SetHeat(22f);
            w.b.Squeeze(0.7f, 2.2f, w.b.transform.forward, false);
        }
    }
}
