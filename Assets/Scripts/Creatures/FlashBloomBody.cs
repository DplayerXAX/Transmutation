using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Flash Bloom look: a bud of black, curling lids clenched round the glowing sac, with pale feelers hanging
/// underneath (each ending in a small light). At rest a slow wave runs round the lids, opening thin slits
/// that leak light, and two white eyes peek through them. A flash snaps every lid wide open (the magenta
/// inside shows), the sac swells and the feelers fling out; then the lids close again one after another as the light fades,
/// and stay clenched while it recovers. The lids are rebuilt each frame in the body's local space; feelers are
/// simple world-space chains so they swing behind the body. The old primitive petals and eyes are hidden; the
/// prefab's "Glow sac" stays and is the light.
/// </summary>
[DisallowMultipleComponent]
public sealed class FlashBloomBody : MonoBehaviour
{
    static readonly Color Inner = new Color(0.95f, 0.1f, 0.48f);
    static readonly Color LampColor = new Color(0.75f, 0.95f, 1f);
    static readonly int CenterId = Shader.PropertyToID("_Center");
    static readonly int ActivityId = Shader.PropertyToID("_Activity");
    static readonly int InnerId = Shader.PropertyToID("_InnerColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");

    const int Lids = 6, LidCols = 8, LidRows = 10;
    const int Feelers = 5, Links = 5, FeelerRings = 9, FeelerSides = 4;
    const float Radius = 0.37f;
    const float ThetaBottom = 0.97f * Mathf.PI, ThetaTop = 0.05f * Mathf.PI, ThetaHinge = 0.8f * Mathf.PI;
    const float LinkLength = 0.06f;

    FlashBloom bloom;
    Transform visual, sac;
    Vector3 sacScale;
    Mesh lidMesh, feelerMesh;
    MeshRenderer lidRenderer, feelerRenderer;
    Vector3[] lidVertices, feelerVertices;
    Bounds bounds;
    MaterialPropertyBlock block;
    Transform[] tips, eyes;
    Renderer[] tipRenderers, eyeRenderers;

    // Each lid: where it sits, how wide, and its own smoothed opening (base and tip, the tip lags).
    readonly float[] lidAngle = new float[Lids], lidWidth = new float[Lids], lidRadius = new float[Lids], lidPhase = new float[Lids];
    readonly float[] baseOpen = new float[Lids], baseVelocity = new float[Lids], tipOpen = new float[Lids], tipVelocity = new float[Lids];
    float clock, tight, tightVelocity, swell, swellVelocity, glow, activity, peek, deadSettle = 2.5f;
    bool wasFlashing;

    // Feelers: world-space chains (Verlet), roots fixed to the body.
    readonly Vector3[,] point = new Vector3[Feelers, Links], previous = new Vector3[Feelers, Links], held = new Vector3[Feelers, Links];
    readonly Vector3[] feelerRoot = new Vector3[Feelers];
    readonly Vector3[] line = new Vector3[FeelerRings];
    bool chainsReady, wasPaused;
    readonly RaycastHit[] hits = new RaycastHit[8];

    void Start()
    {
        bloom = GetComponent<FlashBloom>();
        if (bloom == null) { enabled = false; return; }
        var random = new System.Random(GetInstanceID());
        float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
        block = new MaterialPropertyBlock();
        bounds = new Bounds(Vector3.zero, Vector3.one * 2.2f);

        // Hide the placeholder petals and eyes; keep the glow sac (the luminosity light reads it).
        foreach (Transform child in transform)
            if (child.name.StartsWith("Protective petal") || child.name == "Left eye" || child.name == "Right eye")
                if (child.TryGetComponent<Renderer>(out var old)) old.enabled = false;
        sac = transform.Find("Glow sac");
        if (sac != null) sacScale = sac.localScale;

        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        visual.rotation = Quaternion.identity;

        for (int k = 0; k < Lids; k++)
        {
            lidAngle[k] = (k + Range(-0.12f, 0.12f)) * Mathf.PI * 2f / Lids;
            lidWidth[k] = Mathf.PI * 2f / Lids * Range(1.3f, 1.45f);       // overlapping
            lidRadius[k] = Radius * (1f + 0.04f * (k % 2) + Range(-0.008f, 0.008f));
            lidPhase[k] = Range(0f, 6f);
        }

        var tris = new List<int>();
        var surface = new List<Vector3>();
        var limbs = new List<Vector2>();
        int sheet = LidRows * LidCols;
        lidVertices = new Vector3[Lids * sheet];
        for (int k = 0; k < Lids; k++)
        {
            OrganicMesh.Strip(tris, k * sheet, LidRows, LidCols, false, true);
            for (int r = 0; r < LidRows; r++)
            for (int c = 0; c < LidCols; c++) { surface.Add(new Vector3(c * 0.3f + k * 3f, r * 0.35f, k)); limbs.Add(new Vector2(k + 1, 0f)); }
        }
        LayoutLids(false, Vector3.zero, 0f);
        lidMesh = OrganicMesh.NewDynamic("Flash bloom lids", lidVertices, tris, bounds);
        lidMesh.SetUVs(0, surface);
        lidMesh.SetUVs(1, limbs);
        lidRenderer = OrganicMesh.AddRenderer("Lids", visual, lidMesh,
            OrganicMesh.Membrane("Flash bloom lids", new Color(0.04f, 0.04f, 0.05f), Inner, 0.07f, 3.5f, 9f));

        var feelerTris = new List<int>();
        feelerVertices = new Vector3[Feelers * FeelerRings * FeelerSides];
        for (int f = 0; f < Feelers; f++) OrganicMesh.Strip(feelerTris, f * FeelerRings * FeelerSides, FeelerRings, FeelerSides, true, false);
        feelerMesh = OrganicMesh.NewDynamic("Flash bloom feelers", feelerVertices, feelerTris, bounds);
        feelerRenderer = OrganicMesh.AddRenderer("Feelers", visual, feelerMesh,
            OrganicMesh.Bone("Flash bloom feelers", new Color(0.88f, 0.9f, 0.9f), new Color(0.05f, 0.05f, 0.06f), 30f));

        tips = new Transform[Feelers];
        tipRenderers = new Renderer[Feelers];
        for (int f = 0; f < Feelers; f++)
        {
            float a = (f + Range(-0.3f, 0.3f)) * Mathf.PI * 2f / Feelers;
            float theta = Range(0.86f, 0.92f) * Mathf.PI;
            feelerRoot[f] = new Vector3(Mathf.Sin(theta) * Mathf.Cos(a), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(a)) * (Radius * 0.95f);
            tips[f] = Knot("Feeler light " + f, LampColor, out tipRenderers[f]);
        }
        eyes = new Transform[2];
        eyeRenderers = new Renderer[2];
        for (int i = 0; i < 2; i++) eyes[i] = Knot(i == 0 ? "Eye L" : "Eye R", Color.white, out eyeRenderers[i]);

        Animate(0f, true);
    }

    Transform Knot(string knotName, Color color, out Renderer renderer)
    {
        var go = VisualPrimitive.Create(PrimitiveType.Sphere);
        go.name = knotName;
        go.transform.SetParent(visual, false);
        renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = OrganicMesh.Glow("Flash bloom " + knotName, color);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    static Vector3 Polar(float theta, float phi) =>
        new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));

    /// <summary>
    /// Each lid is a curved shell from the bottom pole to the crown. Opening turns it about a hinge below the
    /// equator by an angle that grows toward the tip, so it curls back like a petal rather than swinging stiffly.
    /// </summary>
    void LayoutLids(bool hasGround, Vector3 groundNormal, float groundOffset)
    {
        int sheet = LidRows * LidCols;
        float hingeV = (ThetaBottom - ThetaHinge) / (ThetaBottom - ThetaTop);
        float clench = 1f - 0.035f * tight;
        for (int k = 0; k < Lids; k++)
        {
            float mid = lidAngle[k];
            Vector3 radial = new Vector3(Mathf.Cos(mid), 0f, Mathf.Sin(mid));
            Vector3 axis = new Vector3(Mathf.Sin(mid), 0f, -Mathf.Cos(mid)); // turning about it moves the crown outward
            Vector3 hinge = Polar(ThetaHinge, mid) * lidRadius[k] * clench;
            for (int r = 0; r < LidRows; r++)
            {
                float v = r / (float)(LidRows - 1);
                float theta = Mathf.Lerp(ThetaBottom, ThetaTop, v);
                float above = Mathf.Clamp01((v - hingeV) / (1f - hingeV));
                float opening = Mathf.Lerp(baseOpen[k], tipOpen[k], above);
                // Closed, the lids are overlapping wedges that seal the crown; opening, they narrow into pointed petals.
                float petal = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.18f, 1f, v))), 0.55f);
                float spread = lidWidth[k] * Mathf.Lerp(0.85f + 0.15f * petal, petal, Mathf.Clamp01(opening * 3f));
                float angle = 95f * opening * above * above; // curls: the tip turns most, the base hardly
                Quaternion turn = Quaternion.AngleAxis(angle, axis);
                for (int c = 0; c < LidCols; c++)
                {
                    float u = c / (float)(LidCols - 1);
                    float phi = mid + (u - 0.5f) * spread;
                    // Cupped across, a soft breathing lump along.
                    float bulge = 1f + 0.07f * Mathf.Sin(u * Mathf.PI) + 0.025f * Mathf.Sin(v * 7f + clock * 1.3f + lidPhase[k]);
                    // The free edge curls outward a little more than the middle of the lid.
                    float lip = 1f + 0.08f * opening * Mathf.Abs(u - 0.5f) * 2f * above;
                    Vector3 p = Polar(theta, phi) * (lidRadius[k] * clench * bulge * lip);
                    if (above > 0f) p = hinge + turn * (p - hinge);
                    if (hasGround)
                    {
                        float depth = Vector3.Dot(groundNormal, p) - groundOffset;
                        if (depth < 0f) p -= groundNormal * depth;
                    }
                    lidVertices[k * sheet + r * LidCols + c] = p;
                }
            }
        }
    }

    void LateUpdate()
    {
        if (bloom == null || visual == null) return;
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
        bool dead = bloom.IsDead;
        bool live = !dead && bloom.SimulationEnabled;
        if (dead) deadSettle -= dt; else deadSettle = 2.5f;
        bool paused = !live && !dead;
        if (paused || deadSettle <= -1f)
        {
            // Bubble, frozen, far away: the whole pose, feelers too, rides along with the body.
            HoldFeelers();
            wasPaused = true;
            return;
        }
        KeepUpright(dt);
        Animate(dt, false);
    }

    /// <summary>The ball body may roll; the bud softly rights itself so it always grows upward.</summary>
    void KeepUpright(float dt)
    {
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(transform.up, Vector3.up);
        if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
        Quaternion upright = Quaternion.LookRotation(forward.normalized, Vector3.up);
        visual.rotation = Quaternion.Slerp(visual.rotation, upright, 1f - Mathf.Exp(-dt * 5f));
    }

    void Animate(float dt, bool snap)
    {
        bool dead = bloom.IsDead;
        if (!dead) clock += dt;
        bool flashing = !dead && bloom.IsFlashing;
        float age = bloom.FlashAge;
        bool recovering = !dead && !flashing && bloom.CooldownRemaining > 0f;
        if (flashing && !wasFlashing && !snap) OnFlash();
        wasFlashing = flashing;

        float openNow = flashing ? (age < 0.25f ? 1f : Mathf.Clamp01(1f - (age - 0.25f) / 0.9f)) : 0f;
        for (int k = 0; k < Lids; k++)
        {
            // Calm: a slow wave runs round the bud, so thin slits of light travel round it.
            float calm = (bloom.IsCarried ? 0.1f : 0.06f) + 0.045f * Mathf.Sin(clock * 1.1f - k * Mathf.PI * 2f / Lids);
            float target = dead ? 0.45f : flashing ? openNow : recovering ? 0f : calm;
            if (snap) { baseOpen[k] = tipOpen[k] = target; continue; }
            bool snapOpen = flashing && age < 0.25f;
            // Opening is a reflex; closing goes lid after lid, the tips later than the bases.
            float baseTime = snapOpen ? 0.03f + k * 0.008f : 0.14f + ((k + 2) % Lids) * 0.05f;
            float tipTime = snapOpen ? 0.06f + k * 0.01f : baseTime * 1.5f;
            baseOpen[k] = Mathf.SmoothDamp(baseOpen[k], target, ref baseVelocity[k], baseTime, Mathf.Infinity, dt);
            tipOpen[k] = Mathf.SmoothDamp(tipOpen[k], target, ref tipVelocity[k], tipTime, Mathf.Infinity, dt);
        }
        tight = Mathf.SmoothDamp(tight, recovering ? 1f : 0f, ref tightVelocity, 0.4f, Mathf.Infinity, dt);
        OrganicMesh.Spring(ref swell, ref swellVelocity, 0f, 60f, 7f, dt);
        glow = Mathf.MoveTowards(glow, flashing ? Mathf.Clamp01(1f - age / 1.4f) : 0f, dt * (flashing ? 20f : 3f));
        activity = Mathf.MoveTowards(activity, flashing ? 1f : bloom.IsCarried ? 0.4f : 0.1f, dt * 2f);
        // The timid eyes show only while it is calm and open enough to look out.
        float wantPeek = dead || flashing || recovering ? 0f : Mathf.Clamp01((baseOpen[0] - 0.04f) * 12f);
        peek = Mathf.MoveTowards(peek, wantPeek, dt * (wantPeek > peek ? 1.5f : 6f));

        if (sac != null)
        {
            float breath = dead ? 0f : 0.04f * Mathf.Sin(clock * 1.7f);
            sac.localScale = sacScale * (0.88f + breath + swell - 0.04f * tight);
        }

        // Ground under the body (one ray), so lids and feelers rest on it instead of sinking in.
        bool hasGround = FindGround(out Vector3 groundPoint, out Vector3 groundNormal);
        Vector3 localNormal = Vector3.up;
        float localOffset = 0f;
        if (hasGround)
        {
            localNormal = visual.InverseTransformDirection(groundNormal).normalized;
            localOffset = Vector3.Dot(localNormal, visual.InverseTransformPoint(groundPoint)) + 0.01f;
        }

        StepFeelers(dt, snap, hasGround, groundPoint, groundNormal);
        bool visible = snap || lidRenderer.isVisible || feelerRenderer.isVisible || bloom.IsCarried;
        if (!visible) return;

        LayoutLids(hasGround, localNormal, localOffset);
        OrganicMesh.Push(lidMesh, lidVertices, bounds);
        LayoutFeelers();

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            eyes[i].localPosition = Polar(0.42f * Mathf.PI, Mathf.PI * 0.5f + side * 0.22f) * (Radius * 0.93f);
            eyes[i].localScale = Vector3.one * (0.05f * peek);
            eyes[i].gameObject.SetActive(peek > 0.02f);
        }

        Vector3 centre = visual.position;
        lidRenderer.GetPropertyBlock(block);
        block.SetVector(CenterId, centre);
        block.SetFloat(ActivityId, activity);
        block.SetColor(InnerId, Inner * Mathf.Lerp(0.6f, 2.5f, glow));
        lidRenderer.SetPropertyBlock(block);
        feelerRenderer.GetPropertyBlock(block);
        block.SetVector(CenterId, centre);
        block.SetFloat(ActivityId, activity);
        feelerRenderer.SetPropertyBlock(block);
        float tipLight = dead ? 0f : Mathf.Lerp(0.5f, 1f, 0.5f + 0.5f * Mathf.Sin(clock * 2f)) * (1f - 0.7f * tight) + glow * 3f;
        foreach (var r in tipRenderers)
        {
            r.GetPropertyBlock(block);
            block.SetColor(ColorId, LampColor * tipLight);
            r.SetPropertyBlock(block);
        }
    }

    void OnFlash()
    {
        swellVelocity += 1.8f;
        // Fling the feelers outward from the body.
        Vector3 centre = visual.position;
        for (int f = 0; f < Feelers; f++)
        for (int j = 1; j < Links; j++)
        {
            Vector3 away = (point[f, j] - centre).normalized;
            previous[f, j] -= away * (0.03f * j);
        }
    }

    bool FindGround(out Vector3 point, out Vector3 normal)
    {
        point = default;
        normal = Vector3.up;
        if (bloom.IsCarried) return false;
        int count = Physics.RaycastNonAlloc(visual.position, Vector3.down, hits, 1.2f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider.transform.IsChildOf(transform) || hits[i].distance >= best) continue;
            best = hits[i].distance;
            point = hits[i].point;
            normal = hits[i].normal;
        }
        return best < float.MaxValue;
    }

    void StepFeelers(float dt, bool snap, bool hasGround, Vector3 groundPoint, Vector3 groundNormal)
    {
        Vector3 down = Vector3.down;
        for (int f = 0; f < Feelers; f++)
        {
            Vector3 root = visual.TransformPoint(feelerRoot[f]);
            Vector3 outward = (root - visual.position).normalized;
            bool reset = !chainsReady || snap || (point[f, 0] - root).sqrMagnitude > 1f;
            for (int j = 0; j < Links; j++)
            {
                if (reset)
                {
                    point[f, j] = previous[f, j] = root + (outward * 0.3f + down).normalized * (LinkLength * j);
                    continue;
                }
                if (j == 0) { point[f, 0] = previous[f, 0] = root; continue; }
                if (wasPaused) previous[f, j] = point[f, j];
                Vector3 velocity = (point[f, j] - previous[f, j]) * 0.92f;
                previous[f, j] = point[f, j];
                // Mostly hanging, with a slight spread away from the body and a slow sway.
                Vector3 sway = new Vector3(Mathf.Sin(clock * 0.9f + f * 1.7f + j * 0.6f), 0f, Mathf.Cos(clock * 0.7f + f * 2.3f)) * 0.25f;
                point[f, j] += velocity + (down * 2.5f + outward * 0.8f + sway) * (dt * dt);
            }
        }
        wasPaused = false;
        chainsReady = true;
        for (int pass = 0; pass < 2; pass++)
        for (int f = 0; f < Feelers; f++)
        for (int j = 1; j < Links; j++)
        {
            Vector3 delta = point[f, j] - point[f, j - 1];
            float length = delta.magnitude;
            if (length > 1e-5f) point[f, j] = point[f, j - 1] + delta * (LinkLength / length);
            // Keep out of the bud and above the ground.
            Vector3 fromCentre = point[f, j] - visual.position;
            float minimum = Radius * 1.02f * visual.lossyScale.x;
            if (fromCentre.sqrMagnitude < minimum * minimum) point[f, j] = visual.position + fromCentre.normalized * minimum;
            if (hasGround)
            {
                float depth = Vector3.Dot(groundNormal, point[f, j] - groundPoint) - 0.008f;
                if (depth < 0f) point[f, j] -= groundNormal * depth;
            }
        }
        for (int f = 0; f < Feelers; f++)
        for (int j = 0; j < Links; j++) held[f, j] = visual.InverseTransformPoint(point[f, j]);
    }

    void HoldFeelers()
    {
        if (!chainsReady) return;
        for (int f = 0; f < Feelers; f++)
        for (int j = 0; j < Links; j++) point[f, j] = visual.TransformPoint(held[f, j]);
    }

    void LayoutFeelers()
    {
        for (int f = 0; f < Feelers; f++)
        {
            // Smooth curve through the chain (Catmull-Rom), in the body's local space.
            for (int r = 0; r < FeelerRings; r++)
            {
                float x = r / (float)(FeelerRings - 1) * (Links - 1);
                int i = Mathf.Min((int)x, Links - 2);
                float t = x - i;
                Vector3 p0 = held[f, Mathf.Max(i - 1, 0)], p1 = held[f, i], p2 = held[f, i + 1], p3 = held[f, Mathf.Min(i + 2, Links - 1)];
                line[r] = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
            }
            OrganicMesh.Tube(feelerVertices, f * FeelerRings * FeelerSides, line, FeelerRings, FeelerSides,
                t => Mathf.Lerp(0.013f, 0.004f, t));
            tips[f].localPosition = line[FeelerRings - 1];
            tips[f].localScale = Vector3.one * 0.032f;
        }
        OrganicMesh.Push(feelerMesh, feelerVertices, bounds);
    }

    void OnDestroy()
    {
        if (lidMesh != null) Destroy(lidMesh);
        if (feelerMesh != null) Destroy(feelerMesh);
    }
}
