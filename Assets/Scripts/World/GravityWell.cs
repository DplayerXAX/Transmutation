using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A floating block of water with its own gravity (the gravity water over the crack, World/WaterTerrain).
/// Shape: a few soft spheres ("lobes") blended into one irregular blob; drawn by ray marching (shader
/// Capstone/World/GravityWater), its lobes shared with the GPU through one structured buffer for all blobs.
/// Inside it:
///   - the player swims: the blob's own gravity (weakened by buoyancy) and water drag replace walking; W/S/A/D swim
///     along the view, Space swims "up" (against the blob's gravity), Left Ctrl dives. The camera does not turn. It uses the player
///     controller's ExternalMotion hook,
///   - creatures and loose bodies drift along the blob's gravity; bubbles pop (whoever was inside drops into the water),
///   - fire bubbles boil it away: it shrinks, and refills slowly from the fall,
///   - a Cistern Snail inside drinks from it (it shrinks); a snail spraying next to it makes it grow.
/// Leaving through its "down" side launches the player along that gravity to the next blob (or onto the landing
/// point of the last one); leaving elsewhere keeps the swimming speed.
/// A pool (IsPool) is the same water with ordinary gravity and no launch (the pool under the fall).
/// </summary>
public sealed class GravityWell : MonoBehaviour, IWaterVolume
{
    public static readonly List<GravityWell> All = new List<GravityWell>();

    [Header("Gravity")]
    [Tooltip("Strength of the blob's own gravity (m/s²).")]
    public float gravity = 9.81f;
    [Tooltip("Share of that gravity cancelled by buoyancy for bodies inside (1 = weightless).")]
    [Range(0f, 1.2f)] public float buoyancy = 0.78f;
    [Tooltip("Water drag (per second).")]
    public float drag = 1.4f;

    [Header("Swimming")]
    public float swimAcceleration = 12f;
    public float swimSpeed = 5f;
    [Tooltip("Seconds of flight a launch to the next blob takes, per 10 m.")]
    public float launchSecondsPer10m = 0.75f;

    [Header("Water")]
    [Tooltip("How full it is: lobe size follows the cube root. Fire takes it down, the fall and snails fill it.")]
    [Range(0.1f, 1.6f)] public float fill = 1f;
    public float minFill = 0.3f, maxFill = 1.45f;
    [Tooltip("Fill regained per second while below 1 (fed by the fall).")]
    public float refillPerSecond = 0.012f;
    [Tooltip("Fill boiled away per second by one touching fire bubble.")]
    public float boilPerSecond = 0.22f;

    public Vector3 Down { get; set; } = Vector3.down;
    /// <summary>Gravity points at the blob's centre instead of along Down (no launch then).</summary>
    public bool TowardCentre { get; set; }
    /// <summary>The authored WaterBody this blob was built for (null for plain runtime blobs).</summary>
    public WaterBody Body { get; set; }
    /// <summary>Gravity direction at a point (unit).</summary>
    public Vector3 GravityAt(Vector3 p)
    {
        if (!TowardCentre) return Down;
        Vector3 d = Centre - p;
        return d.sqrMagnitude > 1e-4f ? d.normalized : Down;
    }
    public bool IsPool { get; private set; }
    public GravityWell Next { get; set; }
    /// <summary>Where the last blob throws the player (when it has no Next).</summary>
    public Vector3? Landing { get; set; }
    public Vector3 Centre => lobes.Count > 0 ? lobes[0].world : transform.position;
    public float BoundRadius { get; private set; }
    public int LobeCount => lobes.Count;

    private struct Lobe { public Vector3 offset; public float radius, phase; public Vector3 world; public float size; }
    private readonly List<Lobe> lobes = new List<Lobe>();
    private const float Blend = 1.6f;

    // ---------------- Joins with streams (visual only) ----------------

    // Where a stream meets the blob the surface flares out along it (a "neck" in the shader's field, not in Distance),
    // and the stream fades in over the neck. WaterStream attaches itself; the meeting point is found again each frame
    // because the blob breathes and fills.
    public const int MaxNecks = 4;
    private readonly List<WaterStream> joined = new List<WaterStream>();
    private readonly Vector4[] neckA = new Vector4[MaxNecks], neckB = new Vector4[MaxNecks];
    private int neckCount;
    private static readonly int NeckAId = Shader.PropertyToID("_NeckA"), NeckBId = Shader.PropertyToID("_NeckB"),
        NeckCountId = Shader.PropertyToID("_NeckCount");

    public void Attach(WaterStream s) { if (s != null && !joined.Contains(s)) joined.Add(s); }
    public void Detach(WaterStream s) => joined.Remove(s);

    private MeshRenderer box;
    private MaterialPropertyBlock block;
    private int lobeStart;
    private float nextShed;

    // ---------------- Shared lobe buffer ----------------

    // Room for the regional layout (about 40 blobs). One blob ray-marches at most MaxLobesPerBlob of them.
    private const int MaxLobes = 512;
    public const int MaxLobesPerBlob = 12;
    private static GraphicsBuffer lobeBuffer;
    private static readonly Vector4[] lobeData = new Vector4[MaxLobes];
    private static int usedLobes;
    /// <summary>Lobes handed out in the shared buffer (for the perf log).</summary>
    public static int UsedLobes => usedLobes;
    private static Material material;
    /// <summary>The one material all blobs share (World/Water/WaterHalfRes switches its passes).</summary>
    public static Material SharedMaterial => material;
    private static readonly int LobesId = Shader.PropertyToID("_WaterLobes"), StartId = Shader.PropertyToID("_LobeStart"),
        CountId = Shader.PropertyToID("_LobeCount"), DownId = Shader.PropertyToID("_BlobDown"),
        LodId = Shader.PropertyToID("_Lod"), DepthScaleId = Shader.PropertyToID("_DepthScale"),
        ClarityId = Shader.PropertyToID("_Clarity"), TintColorId = Shader.PropertyToID("_TintColor"),
        TintDepthId = Shader.PropertyToID("_TintDepth");

    /// <summary>Look of this blob (WaterBody sets these); off = the shader's defaults.</summary>
    public bool CustomLook { get; set; }
    public float Clarity { get; set; } = 0.8f;
    public Color TintColor { get; set; } = new Color(0.62f, 0.95f, 0.86f);
    public float TintDepth { get; set; } = 14f;

    // ---------------- Distance culling and cheap far shading ----------------

    /// <summary>Camera position, set each frame by WaterTerrain before UpdateLobes.</summary>
    public static Vector3 ViewPoint;
    /// <summary>Blobs whose nearest side is further than this are not drawn at all.</summary>
    public static float CullDistance = 320f;
    /// <summary>Blobs whose nearest side is further than this use the cheap shading: fewer steps, no light shafts.</summary>
    public static float LodDistance = 45f;
    /// <summary>Drops are only shed by blobs this close to the camera.</summary>
    public static float ShedDistance = 140f;
    /// <summary>For the perf log: blobs drawn last frame, and how many of them used the cheap shading.</summary>
    public static int DrawnCount, CheapCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { All.Clear(); usedLobes = 0; PlayerWell = null; }

    /// <summary>The blob the player is swimming in, if any.</summary>
    public static GravityWell PlayerWell { get; private set; }

    // ---------------- Building ----------------

    /// <summary>Makes a blob: lobes = (offset from the centre, radius); down = its own gravity.</summary>
    public static GravityWell Create(Transform parent, string name, Vector3 centre, Vector3 down, Vector4[] lobeShape, bool pool = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = centre;
        var well = go.AddComponent<GravityWell>();
        well.Down = down.normalized;
        well.IsPool = pool;
        if (pool) { well.buoyancy = 1.08f; well.drag = 2.2f; }
        foreach (Vector4 l in lobeShape)
            if (well.lobes.Count < MaxLobesPerBlob) well.lobes.Add(new Lobe { offset = new Vector3(l.x, l.y, l.z), radius = l.w, phase = Random.value * 6.283f });
        well.lobeStart = usedLobes;
        usedLobes = Mathf.Min(MaxLobes, usedLobes + well.lobes.Count);
        well.BuildRenderer();
        well.UpdateLobes(0f);
        return well;
    }

    private void BuildRenderer()
    {
        if (material == null)
        {
            Shader shader = Shader.Find("Capstone/World/GravityWater");
            if (shader != null) material = new Material(shader) { name = "Gravity Water (runtime)" };
        }
        var go = new GameObject("Water (ray marched)");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        box = go.AddComponent<MeshRenderer>();
        box.sharedMaterial = material;
        box.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        box.receiveShadows = false;
        block = new MaterialPropertyBlock();
    }

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); WaterSystem.Register(this); }
    private void OnDisable()
    {
        All.Remove(this);
        WaterSystem.Unregister(this);
        if (PlayerWell == this) ReleasePlayer(false);
    }

    // ---------------- Water volume (WaterSystem) ----------------

    public Bounds WaterBounds => new Bounds(Centre, Vector3.one * (BoundRadius * 2f + 0.2f));
    public bool GenericContact => false;   // contact and swimming are done here
    public bool Swimmable => false;

    public bool SampleWater(Vector3 p, float margin, ref WaterSample s)
    {
        float d = Distance(p);
        if (d > margin) return false;
        s.inside = d < 0f;
        s.depth = -d;
        s.gravity = GravityAt(p) * gravity;
        s.flow = Body != null ? Body.flow : Vector3.zero;
        s.timeDirection = Body != null ? Body.timeDirection : 0f;
        s.heat = Body != null ? Body.heat : 0f;
        return true;
    }

    /// <summary>The blob's lobes as (offset from the centre, radius), as given at Create.</summary>
    public Vector4[] GetLobes()
    {
        var l = new Vector4[lobes.Count];
        for (int i = 0; i < lobes.Count; i++) l[i] = new Vector4(lobes[i].offset.x, lobes[i].offset.y, lobes[i].offset.z, lobes[i].radius);
        return l;
    }

    // ---------------- Shape ----------------

    /// <summary>Signed distance from a point to the water (negative inside), the same blend as the shader.</summary>
    public float Distance(Vector3 p)
    {
        float d = 1e4f;
        for (int i = 0; i < lobes.Count; i++)
        {
            float l = Vector3.Distance(p, lobes[i].world) - lobes[i].size;
            float h = Mathf.Clamp01(0.5f + 0.5f * (l - d) / Blend);
            d = Mathf.Lerp(l, d, h) - Blend * h * (1f - h);
        }
        return d;
    }

    /// <summary>A place inside for a wandering light (WaterLights): out from the core to a lobe and back, lobe after lobe.</summary>
    public Vector3 Wander(float turn, float seed)
    {
        if (lobes.Count == 0) return transform.position;
        Vector3 core = lobes[0].world;
        float size = lobes[0].size;
        Vector3 swing = new Vector3(Mathf.Sin(turn * 4.1f + seed), Mathf.Sin(turn * 3.3f + seed * 2f), Mathf.Cos(turn * 3.7f + seed * 1.3f));
        if (lobes.Count == 1) return core + swing * size * 0.45f;
        int trip = Mathf.FloorToInt(turn);
        Lobe to = lobes[1 + (int)Mathf.Repeat(trip * 3 + (int)seed, lobes.Count - 1)];
        float s = Mathf.Sin((turn - trip) * Mathf.PI);
        s *= s;
        return Vector3.Lerp(core, to.world, s) + swing * Mathf.Lerp(size, to.size, s) * 0.3f;
    }

    /// <summary>Outward direction of the surface near a point.</summary>
    public Vector3 Normal(Vector3 p)
    {
        const float e = 0.1f;
        return new Vector3(Distance(p + Vector3.right * e) - Distance(p - Vector3.right * e),
            Distance(p + Vector3.up * e) - Distance(p - Vector3.up * e),
            Distance(p + Vector3.forward * e) - Distance(p - Vector3.forward * e)).normalized;
    }

    /// <summary>Called every frame by WaterSystem: lobes breathe, fill changes size, data goes to the GPU.</summary>
    public void UpdateLobes(float time)
    {
        float scale = Mathf.Pow(Mathf.Clamp(fill, 0.05f, maxFill), 1f / 3f);
        Vector3 c = transform.position;
        Bounds b = new Bounds(c, Vector3.zero);
        for (int i = 0; i < lobes.Count; i++)
        {
            Lobe l = lobes[i];
            Vector3 drift = new Vector3(Mathf.Sin(time * 0.31f + l.phase), Mathf.Sin(time * 0.23f + l.phase * 1.7f), Mathf.Cos(time * 0.27f + l.phase)) * 0.35f * l.radius * 0.2f;
            l.world = c + l.offset * scale + drift;
            l.size = l.radius * scale * (1f + 0.04f * Mathf.Sin(time * 0.9f + l.phase));
            lobes[i] = l;
            b.Encapsulate(new Bounds(l.world, Vector3.one * (l.size + Blend) * 2f));
            if (lobeStart + i < MaxLobes) lobeData[lobeStart + i] = new Vector4(l.world.x, l.world.y, l.world.z, l.size);
        }
        float reach = 0f;
        for (int i = 0; i < lobes.Count; i++) reach = Mathf.Max(reach, Vector3.Distance(lobes[i].world, lobes[0].world) + lobes[i].size + Blend);
        BoundRadius = reach;
        neckCount = 0;
        for (int i = 0; i < joined.Count; i++)
        {
            if (neckCount >= MaxNecks) break;
            if (joined[i] == null || !joined[i].FindNeck(this, out Vector4 from, out Vector4 to)) continue;
            neckA[neckCount] = from;
            neckB[neckCount++] = to;
            b.Encapsulate(new Bounds(to, Vector3.one * (to.w * 2f + 2f)));
        }
        if (box != null)
        {
            // Far away (measured from its nearest side): not drawn, or drawn cheaply.
            float away = Vector3.Distance(ViewPoint, b.center) - reach;
            bool drawn = away < CullDistance;
            bool cheap = away > LodDistance;
            box.transform.position = b.center;
            box.transform.rotation = Quaternion.identity;
            box.transform.localScale = b.size + Vector3.one * 0.6f;
            block.SetFloat(StartId, lobeStart);
            block.SetFloat(CountId, Mathf.Min(lobes.Count, MaxLobes - lobeStart));
            block.SetVector(DownId, Down);
            block.SetFloat(NeckCountId, neckCount);
            if (neckCount > 0) { block.SetVectorArray(NeckAId, neckA); block.SetVectorArray(NeckBId, neckB); }
            box.enabled = drawn;
            if (drawn) { DrawnCount++; if (cheap) CheapCount++; }
            block.SetFloat(LodId, cheap ? 1f : 0f);
            // Bigger blobs take longer steps through the water.
            block.SetFloat(DepthScaleId, Mathf.Max(1f, reach / 7f));
            if (CustomLook)
            {
                block.SetFloat(ClarityId, Clarity);
                block.SetColor(TintColorId, TintColor);
                block.SetFloat(TintDepthId, TintDepth);
            }
            box.SetPropertyBlock(block);
        }
    }

    /// <summary>Sends every blob's lobes to the GPU (once a frame, after all of them moved).</summary>
    public static void UploadAll()
    {
        if (lobeBuffer == null || !lobeBuffer.IsValid()) lobeBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, MaxLobes, 16);
        lobeBuffer.SetData(lobeData);
        Shader.SetGlobalBuffer(LobesId, lobeBuffer);
    }

    public static void ReleaseBuffer()
    {
        lobeBuffer?.Release();
        lobeBuffer = null;
        usedLobes = 0;
        if (material != null) Destroy(material);
        material = null;
    }

    // ---------------- What is inside ----------------

    private static SmoothFirstPersonController player;
    private static Rigidbody playerBody;
    private static GravityWell arriving;
    private static float arrivingUntil;

    /// <summary>Physics step for every blob (WaterSystem.FixedUpdate).</summary>
    public static void StepAll(float dt, WaterDrops drops)
    {
        if (player == null) { player = FindFirstObjectByType<SmoothFirstPersonController>(); playerBody = player != null ? player.GetComponent<Rigidbody>() : null; }
        StepPlayer();
        // Only creatures near some water (WaterSystem keeps that list fresh ten times a second).
        IReadOnlyList<Creature> creatures = WaterSystem.NearWater;
        for (int i = 0; i < creatures.Count; i++)
        {
            Creature c = creatures[i];
            if (c == null || !c.isActiveAndEnabled || c.IsDead) continue;
            WaterSample s = WaterSystem.Sample(c.transform.position, 0.35f, true);
            if (s.Well != null) s.Well.Touch(c, -s.depth, dt, drops);
        }
        foreach (GravityWell well in All) well.Refill(dt, drops);
    }

    private readonly Dictionary<CisternSnail, float> sips = new Dictionary<CisternSnail, float>();

    private void Touch(Creature c, float d, float dt, WaterDrops drops)
    {
        // Fire boils the water away (carried fire too: dipping it in is how you shrink a blob).
        if (c is FireBubble fire && fire.Heat > 0f)
        {
            fill = Mathf.Max(minFill, fill - boilPerSecond * dt);
            fire.SetHeat(Mathf.Max(0f, fire.Heat - 6f * dt));
            if (drops != null && Random.value < dt * 30f)
                drops.Add(c.transform.position + Random.insideUnitSphere * 0.4f, -Down * 2f + Random.insideUnitSphere * 1.5f, Vector3.up * 1.5f, 1.2f, 0.07f);
            return;
        }
        // A snail in the water drinks it.
        if (c is CisternSnail snail && d < 0f)
        {
            sips.TryGetValue(snail, out float next);
            if (Time.time >= next && snail.Stored < snail.Capacity && fill > minFill)
            {
                snail.SetStored(snail.Stored + 1);
                fill = Mathf.Max(minFill, fill - 0.02f);
                sips[snail] = Time.time + 0.25f;
            }
        }
        if (d > 0f || c.IsCarried || c.IsBubbleCaptured) return;
        // Bubbles burst in the water; whoever was inside is let go into it.
        if (c is TrappingBubble bubble)
        {
            if (bubble.IsPopped || d > -0.4f) return;
            // The player who rode it here (up the fall) is taken into this water, not dropped past its edge.
            if (bubble.Occupant != null && player != null && bubble.Occupant.gameObject == player.gameObject) { arriving = this; arrivingUntil = Time.time + 1f; }
            bubble.Pop();
            return;
        }
        if (!c.TryGetComponent(out Rigidbody rb) || rb.isKinematic) return;
        Vector3 a = GravityAt(c.transform.position) * gravity * (1f - buoyancy);
        if (rb.useGravity) a -= Physics.gravity;
        rb.AddForce(a, ForceMode.Acceleration);
        rb.linearVelocity *= Mathf.Exp(-drag * 0.6f * dt);
    }

    private void Refill(float dt, WaterDrops drops)
    {
        if (fill < 1f) fill = Mathf.Min(1f, fill + refillPerSecond * dt);
        // Now and then a drop leaves the blob along its gravity.
        if (drops == null || Time.time < nextShed || lobes.Count == 0) return;
        nextShed = Time.time + Random.Range(0.25f, 0.9f);
        if ((Centre - ViewPoint).sqrMagnitude > ShedDistance * ShedDistance) return;
        Lobe l = lobes[Random.Range(0, lobes.Count)];
        Vector3 from = l.world + Down * l.size * 0.95f + Random.insideUnitSphere * l.size * 0.3f;
        drops.Add(from, Down * 0.5f, Down * gravity * 0.6f, 2.5f, Random.Range(0.05f, 0.11f));
    }

    /// <summary>A Cistern Snail released water next to the blob: it grows.</summary>
    public static void SnailSprayed(CisternSnail snail, int count)
    {
        if (snail == null) return;
        foreach (GravityWell well in All)
            if (!well.IsPool && well.Distance(snail.ShellCentre) < 4f)
            {
                well.fill = Mathf.Min(well.maxFill, well.fill + count * 0.03f);
                return;
            }
    }

    // ---------------- The player ----------------

    private static void StepPlayer()
    {
        if (player == null || playerBody == null) return;
        if (PlayerWell != null)
        {
            // Climbing, rewinding (kinematic, restricted) or a bubble take over: let go without a launch.
            if (playerBody.isKinematic || player.Climbing || player.Restricted || player.BubbleMovementBlocked || !PlayerWell.isActiveAndEnabled)
                PlayerWell.ReleasePlayer(false);
            return;
        }
        if (playerBody.isKinematic || player.Climbing || player.Restricted || player.BubbleMovementBlocked || player.ExternalMotion != null) return;
        Vector3 p = playerBody.worldCenterOfMass;
        if (arriving != null && Time.time < arrivingUntil && arriving.isActiveAndEnabled)
        {
            GravityWell well = arriving;
            arriving = null;
            // Pulled in a little, so the swim starts inside the water.
            playerBody.position += (well.Centre - p).normalized * Mathf.Max(0f, well.Distance(p) + 0.6f);
            well.Capture();
            return;
        }
        WaterSample s = WaterSystem.Sample(p, 0f, true);
        if (s.Well != null && s.depth > 0.15f) s.Well.Capture();
    }

    /// <summary>Takes the player into this blob (also the end of a stream ride).</summary>
    public void Capture()
    {
        if (!player.TryClaimExternalMotion(Swim)) return;
        PlayerWell = this;
        playerBody.useGravity = false;
        // Hitting the water slows the body.
        playerBody.linearVelocity *= 0.55f;
    }

    public void ReleasePlayer(bool launch)
    {
        if (PlayerWell != this) return;
        PlayerWell = null;
        if (player == null || playerBody == null) return;
        player.ReleaseExternalMotion(Swim);
        if (playerBody.isKinematic) return;
        playerBody.useGravity = true;
        if (!launch || IsPool) return;
        Vector3 from = playerBody.position;
        Vector3? target = Next != null ? Next.Centre : Landing;
        if (target == null) return;
        Vector3 to = target.Value - from;
        float seconds = Mathf.Clamp(to.magnitude / 10f * launchSecondsPer10m, 0.6f, 2.2f);
        Vector3 velocity = to / seconds - 0.5f * Physics.gravity * seconds;
        player.Fling(velocity, seconds + 0.25f);
        LastLaunch = velocity;
        LastLaunchTime = Time.time;
    }

    private bool AimsAtNext(Vector3 p)
    {
        Vector3? target = Next != null ? Next.Centre : Landing;
        if (target == null) return false;
        Vector3 to = (target.Value - p).normalized;
        Camera view = player.PlayerCamera != null ? player.PlayerCamera : Camera.main;
        Vector3 wish = SwimInput(GravityAt(p));
        return wish.sqrMagnitude > 0.1f && Vector3.Dot(wish.normalized, to) > 0.35f || view != null && Vector3.Dot(view.transform.forward, to) > 0.7f;
    }

    /// <summary>For tests: the velocity and time of the last launch.</summary>
    public static Vector3 LastLaunch { get; private set; }
    public static float LastLaunchTime { get; private set; } = -1f;

    // Called by the player controller instead of walking while the player is in this blob.
    private bool Swim(Rigidbody rb)
    {
        Vector3 p = rb.worldCenterOfMass;
        float d = Distance(p);
        if (d > 0.2f)
        {
            // Out through the side its gravity pulls to: thrown on to the next blob.
            // Only when swimming or looking that way; drifting out elsewhere just lets go.
            bool downSide = !TowardCentre && Vector3.Dot(Normal(p), Down) > 0.25f && AimsAtNext(p);
            ReleasePlayer(downSide);
            return false;
        }
        float dt = Time.fixedDeltaTime;
        Vector3 v = rb.linearVelocity;
        Vector3 g = GravityAt(p);
        Vector3 wish = SwimInput(g);
        // With input the swim goes where it points; without, the body slows and hangs still (no drift out of the blob).
        if (wish.sqrMagnitude > 0.001f) v = Vector3.MoveTowards(v, wish * swimSpeed, swimAcceleration * 1.6f * dt);
        else
        {
            if (IsPool) v += g * gravity * (1f - buoyancy) * dt;
            v *= Mathf.Exp(-drag * 2f * dt);
        }
        rb.linearVelocity = v;
        return true;
    }

    /// <summary>Scripted swim input for tests (x = right, y = forward, z = up), used when there is no keyboard.</summary>
    public static Vector3 ScriptedSwim;

    private Vector3 SwimInput(Vector3 down)
    {
        Camera view = player.PlayerCamera != null ? player.PlayerCamera : Camera.main;
        Vector3 forward = view != null ? view.transform.forward : player.transform.forward;
        Vector3 right = view != null ? view.transform.right : player.transform.right;
        Vector3 input = ScriptedSwim;
        Keyboard k = Keyboard.current;
        if (k != null && Application.isFocused)
            input += new Vector3((k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f),
                (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f),
                (k.spaceKey.isPressed ? 1f : 0f) - (k.leftCtrlKey.isPressed ? 1f : 0f));
        // Space swims against the blob's gravity, Left Ctrl dives along it.
        Vector3 wish = forward * input.y + right * input.x - down * input.z;
        return Vector3.ClampMagnitude(wish, 1f);
    }
}
