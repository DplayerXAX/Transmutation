using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The reverse waterfall over the west crack (World/WaterTerrain): a thin glowing column of time water rising from a
/// pool in the dark caves, up a shaft it bored through the crack floor, out of the crack into the air, where it
/// feeds the gravity water blobs. Drawn as a ribbon (WaterStream.CreateVisual, 2026-12-02; before: a round RisingWater tube with climbing drops).
/// Touching it:
///   - creatures get younger: their remaining lifespan fills back towards what it was when the level started
///     (the opposite of erosive water's contact ageing); a Rewind Coil's beads fill at once,
///   - bubbles (with whoever is inside) and loose creatures are carried up to the top,
///   - the player who touches it is carried up to the top (FallLift, since 2026-12-05; it used to throw them out).
/// It slowly regrows rock along its path: a few small irregular ledges on the crack walls (ProceduralWorld.Deposit).
/// </summary>
public sealed class ReverseWaterfall : MonoBehaviour, IWaterVolume
{
    public static ReverseWaterfall Instance { get; private set; }

    [Tooltip("Speed of the water and of what it carries (m/s).")]
    public float flowSpeed = 6f, carrySpeed = 4.5f;
    [Tooltip("Share of a creature's starting lifespan given back per second of contact.")]
    public float rejuvenatePerSecond = 0.25f;
    [Tooltip("Seconds between two growth steps of the ledges.")]
    public float growInterval = 3f;

    // The sampled curve.
    private readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>(), binormals = new List<Vector3>();
    private readonly List<Vector3> tangents = new List<Vector3>();
    private readonly List<float> lengths = new List<float>(), radii = new List<float>();
    private Bounds bounds;
    public float Length { get; private set; }

    private WaterDrops drops;
    private ProceduralWorld world;
    private float nextGrow;

    // ---------------- Ledges ----------------

    // A ledge: three points off the wall that should become rock, each grown by a soft blob of new density.
    private sealed class Ledge { public Vector3[] centres; public float[] radius; }
    private readonly List<Ledge> ledges = new List<Ledge>();
    /// <summary>For tests: what each ledge was found on.</summary>
    public readonly List<string> LedgeNotes = new List<string>();
    public int LedgeCount => ledges.Count;
    public IEnumerable<Vector3> LedgeTops { get { foreach (Ledge l in ledges) yield return l.centres[1]; } }
    /// <summary>Share of ledge points that are rock now.</summary>
    public float LedgeGrowth { get { int solid = 0, all = 0; foreach (Ledge l in ledges) for (int i = 0; i < l.centres.Length; i++) { all++; if (Solid(l.centres[i])) solid++; } return all > 0 ? solid / (float)all : 0f; } }

    // ---------------- Lifespans ----------------

    // The lifespan each creature had when first seen (the start of the level): what the water gives back.
    private static readonly Dictionary<Creature, float> fullAge = new Dictionary<Creature, float>();
    public static int Rejuvenated { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { fullAge.Clear(); Rejuvenated = 0; Instance = null; }

    /// <summary>Remembers every creature's lifespan now (call at the start of the level).</summary>
    public static void RememberLifespans()
    {
        foreach (Creature c in CreatureRegistry.All)
            if (c != null && !fullAge.ContainsKey(c)) fullAge[c] = c.Age;
    }

    // ---------------- Building ----------------

    public static ReverseWaterfall Create(Transform parent, Vector3[] controls, float radius, ProceduralWorld world, WaterDrops drops)
    {
        var go = new GameObject("Reverse Waterfall");
        go.transform.SetParent(parent, false);
        var fall = go.AddComponent<ReverseWaterfall>();
        fall.world = world;
        fall.drops = drops;
        fall.Sample(controls, radius);
        fall.BuildLook();
        drops.StreamPoint = fall.StreamPoint;
        drops.StreamTangent = fall.TangentAt;
        drops.StreamLength = fall.Length;
        Instance = fall;
        return fall;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Catmull-Rom through the control points, every ~0.6 m, with a frame carried along (no twisting).
    private void Sample(Vector3[] c, float baseRadius)
    {
        points.Clear();
        for (int i = 0; i < c.Length - 1; i++)
        {
            Vector3 p0 = c[Mathf.Max(0, i - 1)], p1 = c[i], p2 = c[i + 1], p3 = c[Mathf.Min(c.Length - 1, i + 2)];
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(p1, p2) / 0.6f));
            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)steps;
                points.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t));
            }
        }
        points.Add(c[c.Length - 1]);
        lengths.Clear(); tangents.Clear(); normals.Clear(); binormals.Clear(); radii.Clear();
        float total = 0f;
        bounds = new Bounds(points[0], Vector3.zero);
        for (int i = 0; i < points.Count; i++)
        {
            if (i > 0) total += Vector3.Distance(points[i - 1], points[i]);
            lengths.Add(total);
            Vector3 t = (points[Mathf.Min(points.Count - 1, i + 1)] - points[Mathf.Max(0, i - 1)]).normalized;
            tangents.Add(t);
            Vector3 n = i == 0 ? Vector3.Cross(t, Vector3.right).normalized : Vector3.ProjectOnPlane(normals[i - 1], t).normalized;
            normals.Add(n);
            binormals.Add(Vector3.Cross(t, n));
            bounds.Encapsulate(points[i]);
        }
        Length = total;
        // Wide where it leaves the pool and where it spreads into the blob at the top, thin in between, never even.
        for (int i = 0; i < points.Count; i++)
        {
            float s = lengths[i];
            float r = baseRadius * (1f + 0.22f * (Mathf.PerlinNoise(s * 0.09f, 3.7f) - 0.5f) * 2f + 0.08f * Mathf.Sin(s * 0.7f));
            r *= 1f + 0.9f * Mathf.Exp(-s / 2.5f) + 0.6f * Mathf.Exp(-(Length - s) / 3f);
            radii.Add(r);
        }
        bounds.Expand(baseRadius * 4f + 2f);
    }

    // Drawn by a ribbon like every other stream (joined to the pool and the head blob); the physics stay on this curve.
    private void BuildLook() => WaterStream.CreateVisual(transform, "Reverse Waterfall (look)", points.ToArray(), LookRadius, flowSpeed);

    private const float LookRadius = 0.85f;

    // ---------------- The curve ----------------

    private int IndexAt(float s)
    {
        int lo = 0, hi = lengths.Count - 1;
        while (hi - lo > 1) { int m = (lo + hi) / 2; if (lengths[m] <= s) lo = m; else hi = m; }
        return lo;
    }

    public Vector3 PointAt(float s)
    {
        s = Mathf.Clamp(s, 0f, Length);
        int i = IndexAt(s), j = Mathf.Min(i + 1, points.Count - 1);
        float t = lengths[j] > lengths[i] ? (s - lengths[i]) / (lengths[j] - lengths[i]) : 0f;
        return Vector3.Lerp(points[i], points[j], t);
    }

    public Vector3 TangentAt(float s) => tangents[IndexAt(Mathf.Clamp(s, 0f, Length))];
    public float RadiusAt(float s) => radii[IndexAt(Mathf.Clamp(s, 0f, Length))];
    public Vector3 Top => points[points.Count - 1];
    public Vector3 Bottom => points[0];

    private Vector3 StreamPoint(float s, float angle, float offset)
    {
        int i = IndexAt(Mathf.Clamp(s, 0f, Length));
        return PointAt(s) + (normals[i] * Mathf.Cos(angle) + binormals[i] * Mathf.Sin(angle)) * offset;
    }

    // ---------------- Water volume (WaterSystem) ----------------

    private void OnEnable() => WaterSystem.Register(this);
    private void OnDisable() => WaterSystem.Unregister(this);
    public Bounds WaterBounds => bounds;
    public bool GenericContact => false;   // rejuvenating, carrying and shoving are done here (Step)
    public bool Swimmable => false;
    public WaterBody Body => null;

    public bool SampleWater(Vector3 p, float margin, ref WaterSample s)
    {
        if (points.Count < 2) return false;
        float d = Nearest(p, out float along, out Vector3 axis) - RadiusAt(along);
        if (d > margin) return false;
        s.inside = d < 0f;
        s.depth = -d;
        s.flow = TangentAt(along) * carrySpeed * FishShoal.FlowScale(along); // calm where the fish shoal is
        s.gravity = Vector3.zero;
        s.timeDirection = -1f;
        return true;
    }

    /// <summary>Nearest point of the axis: distance along it, and how far the point is from it.</summary>
    public float Nearest(Vector3 p, out float along, out Vector3 axis)
    {
        float best = float.MaxValue;
        along = 0f; axis = points[0];
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector3 a = points[i], ab = points[i + 1] - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            Vector3 q = a + ab * t;
            float d = (p - q).sqrMagnitude;
            if (d >= best) continue;
            best = d; along = Mathf.Lerp(lengths[i], lengths[i + 1], t); axis = q;
        }
        return Mathf.Sqrt(best);
    }

    // ---------------- Terrain ----------------

    /// <summary>The shaft the water bored up through the crack floor, between two heights (world y).</summary>
    public void BoreShaft(float fromY, float toY, float radius)
    {
        if (world == null) return;
        for (float s = 0f; s <= Length; s += 0.8f)
        {
            Vector3 p = PointAt(s);
            if (p.y < fromY || p.y > toY) continue;
            world.Bore(p, radius, 12f);
        }
    }

    /// <summary>Finds wall spots near the column at these heights for ledges, and grows them partly at once.</summary>
    public void PlanLedges(float[] heights, int terrainMask, float startGrown)
    {
        Random.State saved = Random.state;
        Random.InitState(9031);
        float lastAngle = 0f;
        foreach (float y in heights)
        {
            Vector3 axis = points[0];
            float bestY = float.MaxValue;
            foreach (Vector3 p in points) if (Mathf.Abs(p.y - y) < bestY) { bestY = Mathf.Abs(p.y - y); axis = p; }
            // Look round for rock 3-11 m away, away from the last ledge's side so they wind round the crack.
            RaycastHit chosen = default;
            float chosenScore = float.MaxValue;
            for (int k = 0; k < 18; k++)
            {
                float a = k / 18f * 360f + Random.Range(-6f, 6f);
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                // Only the world's own rock (decor stones share its layer).
                if (!WallHit(axis, dir, terrainMask, out RaycastHit hit) || hit.distance < 3f) continue;
                float score = hit.distance + Mathf.Max(0f, 60f - Mathf.Abs(Mathf.DeltaAngle(a, lastAngle))) * 0.08f + Random.value * 1.5f;
                if (score < chosenScore) { chosenScore = score; chosen = hit; lastAngle = a; }
            }
            if (chosen.collider == null) continue;
            Vector3 along = Vector3.Cross(Vector3.up, chosen.normal).normalized;
            Vector3 outward = Vector3.ProjectOnPlane(chosen.normal, Vector3.up).normalized;
            var ledge = new Ledge { centres = new Vector3[3], radius = new float[3] };
            for (int i = 0; i < 3; i++)
            {
                ledge.centres[i] = chosen.point + outward * (i == 1 ? Random.Range(1.3f, 1.8f) : Random.Range(0.7f, 1.2f)) + along * (i - 1) * Random.Range(1.1f, 1.6f) + Vector3.up * Random.Range(-0.5f, 0.4f);
                ledge.radius[i] = Random.Range(1.1f, 1.7f);
            }
            ledges.Add(ledge);
            LedgeNotes.Add($"{chosen.collider.name} at {chosen.distance:0.0} m, density there {(world != null ? world.SampleDensity(chosen.point - chosen.normal * 0.3f) : 0f):0.00} / centre {(world != null ? world.SampleDensity(ledge.centres[1]) : 0f):0.00}");
        }
        Random.state = saved;
        // Part grown already (the water has been at it for a long time); the rest comes while you watch.
        foreach (Ledge l in ledges) for (int i = 0; i < l.centres.Length; i++) if (Random.value < startGrown) Grow(l, i, 1f);
        nextGrow = Time.time + growInterval;
    }

    private readonly RaycastHit[] wallHits = new RaycastHit[16];

    private bool WallHit(Vector3 from, Vector3 dir, int mask, out RaycastHit best)
    {
        best = default;
        int n = Physics.RaycastNonAlloc(from, dir, wallHits, 11f, mask, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        for (int i = 0; i < n; i++)
            if (wallHits[i].distance < nearest && (world == null || world.OwnsCollider(wallHits[i].collider)))
            { nearest = wallHits[i].distance; best = wallHits[i]; }
        return best.collider != null;
    }

    private bool Solid(Vector3 p) => world != null && world.SampleDensity(p) > 0.3f;

    // Adds new rock round one point of a ledge: a share of what it still needs to be solid (the density field is steep
    // near rock, so the amount is measured, not fixed).
    private void Grow(Ledge l, int i, float share)
    {
        if (world == null) return;
        float need = 1.5f - world.SampleDensity(l.centres[i]);
        // The grid samples round the point sit part way down the soft falloff, so twice the need is sent.
        if (need > 0f) world.Deposit(l.centres[i], Mathf.Max(l.radius[i], world.CellSize * 2f), need * share * 2f);
    }

    // ---------------- Contact ----------------

    private static SmoothFirstPersonController player;
    private static Rigidbody playerBody;

    /// <summary>Physics step (WaterTerrain.FixedUpdate).</summary>
    private int ledgeCursor;
    private bool passAllSolid;
    private readonly List<Creature> inside = new List<Creature>();
    private float nextInsideScan;

    private static readonly Unity.Profiling.ProfilerMarker MarkLedges = new Unity.Profiling.ProfilerMarker("Fall.Ledges"),
        MarkScan = new Unity.Profiling.ProfilerMarker("Fall.Scan"), MarkTouch = new Unity.Profiling.ProfilerMarker("Fall.Touch");

    public void Step(float dt)
    {
        using (MarkLedges.Auto()) StepLedges();
        if (player == null) { player = FindFirstObjectByType<SmoothFirstPersonController>(); playerBody = player != null ? player.GetComponent<Rigidbody>() : null; }
        using (MarkScan.Auto()) ScanInside();
        using (MarkTouch.Auto()) TouchInside(dt);
    }

    private void StepLedges()
    {
        // Ledges: one small step now and then, on one ledge at a time.
        if (Time.time >= nextGrow && ledges.Count > 0)
        {
            nextGrow = Time.time + growInterval;
            // At most a few density samples per tick (each is a full density-field evaluation in a volume world):
            // a cursor walks the ledge points, and once a whole pass finds them all solid the check slows to every
            // 30 s (it used to sample every point of every ledge every 3 s, a periodic hitch; 2026-12-06).
            int total = 0;
            foreach (Ledge l in ledges) total += l.centres.Length;
            for (int k = 0; k < 4 && total > 0; k++)
            {
                if (ledgeCursor >= total) { ledgeCursor = 0; if (passAllSolid) { nextGrow = Time.time + 30f; break; } passAllSolid = true; }
                int index = ledgeCursor++;
                Ledge l = null; int i = index;
                foreach (Ledge candidate in ledges) { if (i < candidate.centres.Length) { l = candidate; break; } i -= candidate.centres.Length; }
                if (l == null || Solid(l.centres[i])) continue;
                Grow(l, i, 0.45f);
                passAllSolid = false;
                ledgeCursor = index; // keep growing this point until it is rock
                break;
            }
        }
    }

    private void ScanInside()
    {
        // The player is carried up the fall by FallLift (it used to be knocked out sideways).
        // Only creatures in or near the column's bounds, listed ten times a second: scanning every creature on the
        // map each physics step cost about 1 ms per step in Scene_World (2026-12-06).
        if (Time.time >= nextInsideScan)
        {
            nextInsideScan = Time.time + 0.1f;
            inside.Clear();
            Bounds near = bounds;
            near.Expand(6f);
            IReadOnlyList<Creature> all = CreatureRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                Creature c = all[i];
                if (c != null && !CreatureSimulation.IsDistanceDormant(c) && near.Contains(c.transform.position)) inside.Add(c);
            }
        }
    }

    private void TouchInside(float dt)
    {
        for (int i = 0; i < inside.Count; i++)
        {
            Creature c = inside[i];
            if (c == null || !c.isActiveAndEnabled || c.IsDead) continue;
            Vector3 p = c.transform.position;
            if (!bounds.Contains(p)) continue;
            float d = Nearest(p, out float along, out Vector3 axis);
            float reach = RadiusAt(along) + (c is TrappingBubble b ? b.Radius : 0.5f);
            if (d > reach) continue;
            Touch(c, along, axis, dt);
        }
    }

    private void Touch(Creature c, float along, Vector3 axis, float dt)
    {
        Rejuvenate(c, dt);
        if (c is RewindCoil coil) coil.RefillBeads();
        if (c.IsCarried || along > Length - 0.3f) return;
        Vector3 flow = TangentAt(along) * carrySpeed * FishShoal.FlowScale(along);
        Vector3 toAxis = axis - c.transform.position;
        // A bubble (and whoever is inside) is pulled up the column.
        if (c is TrappingBubble bubble)
        {
            if (bubble.IsPopped) return;
            // Held by the water: it does not burst on the shaft walls or run out of time on the way (it bursts in the blob).
            bubble.LifetimeLimited = false;
            bubble.RequiresExplicitInteraction = true;
            bubble.Tug(flow + toAxis * 2f - Vector3.up * 1f);
            return;
        }
        if (c.IsBubbleCaptured || !c.TryGetComponent(out Rigidbody rb) || rb.isKinematic) return;
        if (rb.useGravity) rb.AddForce(-Physics.gravity, ForceMode.Acceleration);
        rb.linearVelocity = Vector3.MoveTowards(rb.linearVelocity, flow + toAxis * 1.2f, 20f * dt);
    }

    private void Rejuvenate(Creature c, float dt)
    {
        if (!fullAge.TryGetValue(c, out float full)) { full = c.Age; fullAge[c] = full; }
        if (c.Age >= full || c.IsConsumptionPending) return;
        c.SetRemainingAge(Mathf.Min(full, c.Age + Mathf.Max(full, 10f) * rejuvenatePerSecond * dt));
        Rejuvenated++;
        if (drops != null && Random.value < dt * 20f)
            drops.Add(c.transform.position + Random.insideUnitSphere * 0.5f, Vector3.up * 1.5f, Vector3.zero, 0.9f, 0.05f);
    }

    /// <summary>For tests: makes a creature old.</summary>
    public static void DebugSetAge(Creature c, float age) { if (c != null) c.SetRemainingAge(age); }
    public static float FullAgeOf(Creature c) => c != null && fullAge.TryGetValue(c, out float f) ? f : -1f;

    /// <summary>Kept for older tests: the player is no longer knocked out (FallLift carries them up), so it stays -1.</summary>
    public static float LastShove => -1f;

    // ---------------- Look ----------------

    private void Update()
    {
        if (drops == null) return;
        // A little spray where it leaves the pool.
        if (Random.value < Time.deltaTime * 3f)
            drops.Add(Bottom + Random.insideUnitSphere * 1.2f, Vector3.up * Random.Range(2f, 4f) + Random.insideUnitSphere, Vector3.up * 0.5f, 1.6f, 0.07f);
    }
}
