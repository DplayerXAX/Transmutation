using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The ground waterway of the sky climb (2026-12-07, Daniel: reaching the middle water stretch should open a water
/// road between that place and the ground, both ways). Sits on the stone where the climb's first water sets the
/// player down (the Sink bowl; at first it was on the Spring stone, hence the name), saved in the scene by
/// Editor/SkyClimbLevel (only these settings; the water itself is built at run time, under this object).
/// The first time the player comes within Open Radius the waterway opens for good (LandmarkProgress unlock
/// "spring-waterway", kept between sessions):
///   - Down: a thin falling strand from the stone's rim to the ground outside the petal labyrinth. Walk into its
///     mouth and ride it (WaterRide); it sets the player down beside the foot pool.
///   - Up: a thick rising strand from a foot pool on the ground to the stone. Walk into the pool and be carried up
///     (FallLift); at the top the player is tossed onto the stone (WaterBody.setDown).
/// The first opening is shown: the falling strand pours at once, the pool and the rising strand follow when it has
/// reached the ground. Later sessions start with everything there. No text, no marker (Design guide UI-01).
/// SpringWaterway.Enabled = false leaves it out.
/// </summary>
public sealed class SpringWaterway : MonoBehaviour
{
    public const string UnlockId = "spring-waterway";
    public static bool Enabled = true;
    /// <summary>False keeps the opening out of the save file: every Play starts closed (the sky climb test scene).</summary>
    public static bool Persist = true;
    public static SpringWaterway Instance { get; private set; }

    [Tooltip("Ground end (world x, z), outside the petal labyrinth. The height is taken from the ground.")]
    public Vector2 foot = new Vector2(-18f, 18f);
    [Tooltip("The player coming this close to this object (the middle of its stone's top) opens the waterway for good.")]
    [Min(1f)] public float openRadius = 7f;
    [Tooltip("Where the rising strand sets the player down on the stone (world; about 1 m above the top).")]
    public Vector3 setDown;
    [Tooltip("Where the falling strand leaves the stone (world; just above the rim).")]
    public Vector3 mouth;
    [Tooltip("Half-width of the rising strand (m).")]
    [Min(0.3f)] public float risingRadius = 0.9f;
    [Tooltip("Half-width of the falling strand (m).")]
    [Min(0.2f)] public float fallingRadius = 0.38f;
    [Tooltip("Distance on the ground between the foot pool (up) and where the falling strand sets down (m).")]
    [Min(3f)] public float strandsApart = 6f;

    /// <summary>The waterway has been opened (now or in an earlier session).</summary>
    public bool Open { get; private set; }
    public WaterBody Rising { get; private set; }
    public WaterBody Falling { get; private set; }
    public WaterBody FootPool { get; private set; }
    /// <summary>For checks: what was built, or why not.</summary>
    public string Note { get; private set; } = "";

    private ProceduralWorld world;
    private Transform player;
    private bool started;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; Persist = true; }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Update()
    {
        if (!Enabled || started) return;
        if (!GroundReady()) return;
        if (Persist && LandmarkProgress.HasUnlock(UnlockId)) { Begin(true); return; }
        if (player == null)
        {
            var controller = FindFirstObjectByType<SmoothFirstPersonController>();
            if (controller == null) return;
            player = controller.transform;
        }
        if ((player.position - transform.position).sqrMagnitude > openRadius * openRadius) return;
        if (Persist) LandmarkProgress.AddUnlock(UnlockId);
        Begin(false);
    }

    /// <summary>Opens the waterway without the player being there (checks). Not saved.</summary>
    public void OpenNow()
    {
        if (!started && GroundReady()) Begin(true);
    }

    // The generated ground is complete; in a scene without a generated world (the sky climb test scene) the ground is
    // simply there.
    private bool GroundReady()
    {
        if (world == null) world = FindFirstObjectByType<ProceduralWorld>();
        return world != null ? world.GenerationComplete : Time.timeSinceLevelLoad > 0.5f;
    }

    private void Begin(bool atOnce)
    {
        started = true;
        Open = true;
        StartCoroutine(Pour(atOnce));
    }

    private IEnumerator Pour(bool atOnce)
    {
        int mask = (1 << (world != null ? world.TerrainLayer : 7)) | 1;
        Vector3 top = transform.position;
        float from = top.y - 12f;   // starts under the stones of the climb
        if (!Ground(foot, from, mask, out Vector3 pool)) { Note = "no ground at the foot " + foot; yield break; }
        Vector3 away = new Vector3(pool.x - top.x, 0f, pool.z - top.z).normalized, side = Vector3.Cross(Vector3.up, away);
        // The falling strand stays on the side of the rising one where its mouth is, so the two never cross.
        if (Vector3.Dot(mouth - setDown, side) < 0f) side = -side;
        if (!Ground(foot + new Vector2(side.x, side.z) * strandsApart, from, mask, out Vector3 landing)) landing = pool + side * strandsApart;

        // Falling: level off the rim, then steeper and steeper, like poured water.
        Vector3 a = mouth, b = landing + Vector3.up * 1.3f;
        var down = new List<Vector3>();
        for (int i = 0; i <= 8; i++)
        {
            float t = i / 8f;
            down.Add(new Vector3(Mathf.Lerp(a.x, b.x, t), a.y - (a.y - b.y) * t * t, Mathf.Lerp(a.z, b.z, t)));
        }
        Falling = Strand("Ground waterway (falling)", WaterBody.Shape.Column, down, fallingRadius, 6f);
        float length = 0f;
        for (int i = 1; i < down.Count; i++) length += Vector3.Distance(down[i - 1], down[i]);
        if (!atOnce) yield return new WaitForSeconds(length / 7f);

        // The foot pool, and the rising strand out of its middle: straight up at first, levelling off towards the stone.
        Vector3 centre = pool + Vector3.up * 0.5f;
        FootPool = Body("Ground waterway foot pool", WaterBody.Shape.Blob, centre);
        FootPool.lobes = new List<Vector4> { new Vector4(0f, 0f, 0f, 2.4f), new Vector4(1.5f, -0.3f, 0.7f, 1.6f), new Vector4(-1.2f, -0.4f, -1f, 1.5f) };
        FootPool.tintDepth = 5f;
        Vector3 release = setDown + away * 4.5f + Vector3.up * 1.8f;   // clear of the stone's rim
        var up = new List<Vector3> { centre + Vector3.down * 1.5f, centre + Vector3.up * 3.5f };
        for (int i = 1; i <= 8; i++)
        {
            float s = i / 8f, left = (1f - s) * (1f - s);
            up.Add(new Vector3(Mathf.Lerp(centre.x, release.x, s), Mathf.Max(centre.y + 3.5f + s, release.y - (release.y - centre.y) * left), Mathf.Lerp(centre.z, release.z, s)));
        }
        Rising = Strand("Ground waterway (rising)", WaterBody.Shape.Fall, up, risingRadius, 4.5f);
        Transform onStone = new GameObject("Ground waterway set-down").transform;
        onStone.SetParent(transform, false);
        onStone.position = setDown;
        Rising.setDown = onStone;
        Note = $"foot pool {centre}, falling strand {length:0} m to {landing}, release {release}";
    }

    private WaterBody Strand(string name, WaterBody.Shape shape, List<Vector3> world, float radius, float speed)
    {
        WaterBody body = Body(name, shape, world[0]);
        var local = new List<Vector3>(world.Count);
        foreach (Vector3 p in world) local.Add(body.transform.InverseTransformPoint(p));
        body.points = local;
        body.columnRadius = radius;
        body.flowSpeed = speed;
        body.gravityMode = WaterBody.GravityMode.None;
        body.clarity = 0.75f; body.tintDepth = 5f;
        return body;
    }

    private WaterBody Body(string name, WaterBody.Shape shape, Vector3 at)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(at, Quaternion.identity);
        WaterBody body = go.AddComponent<WaterBody>();
        body.shape = shape;
        return body;
    }

    private static bool Ground(Vector2 xz, float from, int mask, out Vector3 point)
    {
        bool hit = Physics.Raycast(new Vector3(xz.x, from, xz.y), Vector3.down, out RaycastHit h, from + 120f, mask, QueryTriggerInteraction.Ignore);
        point = hit ? h.point : default;
        return hit;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.95f, 0.85f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, openRadius);
        Gizmos.DrawWireSphere(setDown, 0.5f);
        Gizmos.DrawWireSphere(mouth, 0.4f);
        Vector3 ground = new Vector3(foot.x, transform.position.y - 50f, foot.y);
        Gizmos.DrawLine(mouth, ground);
        Gizmos.DrawWireSphere(ground, 2.4f);
    }
}
