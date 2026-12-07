using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Echo Bat look. A lumpy ink body (head grown out of it), two cupped ears whose hollow glows violet,
/// membrane wings stretched over pale finger bones, and violet beads down the spine that are its charges.
/// All skin is rebuilt each frame in the body's local space. Every part chases its own smoothed target
/// with its own delay (outer fingers later than inner, one ear later than the other), so motion is slow and soft.
/// A screech: light runs up the spine beads, the ears flare, the body lunges, the wings beat once
/// with a wave running out to the tips, and broken violet rings leave the mouth.
/// </summary>
[DisallowMultipleComponent]
public sealed class EchoBatVisuals : MonoBehaviour
{
    static readonly Color Violet = new Color(0.78f, 0.3f, 1f);
    static readonly Color Skin = new Color(0.045f, 0.035f, 0.06f);
    static readonly int CenterId = Shader.PropertyToID("_Center");
    static readonly int ActivityId = Shader.PropertyToID("_Activity");
    static readonly int InnerId = Shader.PropertyToID("_InnerColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");

    const int Lat = 9, Lon = 14;              // body skin
    const int EarRings = 9, EarSides = 7;     // open cup, not a closed tube
    const int Spokes = 4;                     // three fingers + the trailing edge down to the hip
    const int GapCols = 3;                    // membrane columns between two spokes
    const int WingCols = (Spokes - 1) * GapCols + 1;
    const int WingRows = 8;
    const int BoneRings = 8, BoneSides = 4;
    const float WristT = 0.32f;               // share of a finger spoke used by the forearm
    const int RingCount = 3, RingSegments = 40;

    EchoBat bat;
    float s;                                   // body size
    Transform visual, pose;
    Mesh bodyMesh, earMesh, wingMesh, boneMesh;
    MeshRenderer bodyRenderer, earRenderer, wingRenderer, boneRenderer;
    Renderer[] lineRenderers;
    Vector3[] bodyDirections, bodyVertices, earVertices, wingVertices, boneVertices;
    Bounds bounds;
    MaterialPropertyBlock block;
    Transform[] beads;
    Renderer[] beadRenderers;
    Transform[] eyes;
    Renderer[] eyeRenderers;
    Light lamp;

    // Smoothed state.
    float clock, pitch, pitchVelocity, flapPhase, flapAmp, flapAmpVelocity, flapSpeed = 4f;
    readonly float[] open = new float[Spokes], openVelocity = new float[Spokes];
    readonly float[] ear = new float[2], earVelocity = new float[2];
    float earGlow = 1f, squint, activity, nextTwitch = 3f, nextStretch = 8f, stretchUntil = -1f, deadSettle = 2f;
    float lastScreech = -100f;
    System.Random random;

    // Sound rings leave the bat and stay in the world.
    sealed class Ring { public MeshRenderer renderer; public Mesh mesh; public Vector3[] points; public Color[] colors; public float age = 99f, delay; public Vector3 origin, direction; public float seed; }
    Ring[] rings;
    Transform ringRoot;

    // Per-frame scratch.
    readonly Vector3[][] spoke = { new Vector3[WingRows], new Vector3[WingRows], new Vector3[WingRows], new Vector3[WingRows] };
    readonly Vector3[] boneLine = new Vector3[BoneRings];
    readonly Vector3[] earLine = new Vector3[EarRings];

    // Wing poses for the right side (x is mirrored for the left).
    static readonly Vector3 WristOpen = new Vector3(1f, 0.25f, 0.2f), WristFolded = new Vector3(0.3f, 0.95f, -0.12f);
    static readonly Vector3[] FingerOpen = { new Vector3(1f, 0.15f, 0.4f), new Vector3(1f, -0.1f, -0.15f), new Vector3(0.6f, -0.25f, -0.75f) };
    static readonly Vector3[] FingerFolded = { new Vector3(0.25f, -1f, 0.3f), new Vector3(0.3f, -1f, 0.08f), new Vector3(0.3f, -1f, -0.15f) };
    static readonly float[] FingerLength = { 0.95f, 0.9f, 0.75f };

    public void Build(EchoBat owner, float size, int charges)
    {
        if (visual != null) return;
        bat = owner;
        s = size;
        random = new System.Random(GetInstanceID());
        block = new MaterialPropertyBlock();
        bounds = new Bounds(new Vector3(0f, 0.1f * s, 0f), new Vector3(5f, 3.5f, 3.5f) * s);

        // "Visual" lets the shared hurt response recoil it; "Pose" carries the lunge.
        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        pose = new GameObject("Pose").transform;
        pose.SetParent(visual, false);

        var bodyMaterial = OrganicMesh.Membrane("Echo bat skin", Skin, new Color(0.5f, 0.1f, 0.8f), 0f, 3f, 11f);
        var earMaterial = OrganicMesh.Membrane("Echo bat ears", Skin, Violet, 0f, 3f, 14f);
        var wingMaterial = OrganicMesh.Membrane("Echo bat wings", Skin, new Color(0.3f, 0.07f, 0.5f), 0.1f, 4f, 9f);
        var boneMaterial = OrganicMesh.Bone("Echo bat bones", new Color(0.9f, 0.9f, 0.88f), new Color(0.06f, 0.06f, 0.07f), 22f);

        // Body: one sphere of skin; the head is a swelling of it.
        var tris = new List<int>();
        bodyDirections = OrganicMesh.Sphere(Lat, Lon, tris, 0);
        bodyVertices = new Vector3[bodyDirections.Length];
        var surface = new List<Vector3>();
        foreach (var d in bodyDirections) { surface.Add(d * 1.6f); }
        LayoutBody();
        bodyMesh = OrganicMesh.NewDynamic("Echo bat body", bodyVertices, tris, bounds);
        bodyMesh.SetUVs(0, surface);
        bodyMesh.SetUVs(1, Limb(bodyVertices.Length, 0));
        bodyRenderer = OrganicMesh.AddRenderer("Skin", pose, bodyMesh, bodyMaterial);

        // Ears: two open cups. The hollow (back faces) is the glowing inner colour.
        tris = new List<int>();
        earVertices = new Vector3[2 * EarRings * EarSides];
        surface = new List<Vector3>();
        for (int e = 0; e < 2; e++)
        {
            OrganicMesh.Strip(tris, e * EarRings * EarSides, EarRings, EarSides, false, false);
            for (int r = 0; r < EarRings; r++)
            for (int c = 0; c < EarSides; c++) surface.Add(new Vector3(r * 0.4f, c * 0.3f, e * 5f));
        }
        LayoutEars();
        earMesh = OrganicMesh.NewDynamic("Echo bat ears", earVertices, tris, bounds);
        earMesh.SetUVs(0, surface);
        earMesh.SetUVs(1, Limb(earVertices.Length, 3));
        earRenderer = OrganicMesh.AddRenderer("Ears", pose, earMesh, earMaterial);

        // Wings: a sheet per side spanning the finger spokes; bones are thin pale tubes along the fingers.
        tris = new List<int>();
        int sheet = WingRows * WingCols;
        wingVertices = new Vector3[2 * sheet];
        surface = new List<Vector3>();
        var limbs = new List<Vector2>();
        for (int w = 0; w < 2; w++)
        {
            OrganicMesh.Strip(tris, w * sheet, WingRows, WingCols, false, w == 1);
            for (int r = 0; r < WingRows; r++)
            for (int c = 0; c < WingCols; c++) { surface.Add(new Vector3(r * 0.5f, c * 0.35f, w * 7f)); limbs.Add(new Vector2(1 + w, 0f)); }
        }
        var boneTris = new List<int>();
        boneVertices = new Vector3[2 * 3 * BoneRings * BoneSides];
        for (int i = 0; i < 6; i++) OrganicMesh.Strip(boneTris, i * BoneRings * BoneSides, BoneRings, BoneSides, true, false);
        LayoutWings();
        wingMesh = OrganicMesh.NewDynamic("Echo bat wings", wingVertices, tris, bounds);
        wingMesh.SetUVs(0, surface);
        wingMesh.SetUVs(1, limbs);
        wingRenderer = OrganicMesh.AddRenderer("Wings", pose, wingMesh, wingMaterial);
        boneMesh = OrganicMesh.NewDynamic("Echo bat bones", boneVertices, boneTris, bounds);
        boneRenderer = OrganicMesh.AddRenderer("Bones", pose, boneMesh, boneMaterial);
        lineRenderers = new Renderer[] { bodyRenderer, wingRenderer, boneRenderer };

        // Spine beads (charges) and eyes: small glowing knots half sunk in the skin.
        beads = new Transform[charges];
        beadRenderers = new Renderer[charges];
        for (int i = 0; i < charges; i++)
        {
            beads[i] = Knot("Charge " + i, Violet, out beadRenderers[i]);
        }
        eyes = new Transform[2];
        eyeRenderers = new Renderer[2];
        for (int i = 0; i < 2; i++) eyes[i] = Knot(i == 0 ? "Eye L" : "Eye R", Violet, out eyeRenderers[i]);

        var light = new GameObject("Ear glow");
        light.transform.SetParent(pose, false);
        light.transform.localPosition = new Vector3(0f, 1.05f * s, 0.1f * s);
        lamp = light.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = Violet;
        lamp.range = 2f;
        lamp.shadows = LightShadows.None;

        // Sound rings: a few reusable line loops under their own scene root.
        ringRoot = new GameObject(name + " Echo Rings").transform;
        var lineMaterial = OrganicMesh.GlowLine("Echo bat rings");
        rings = new Ring[RingCount];
        for (int i = 0; i < RingCount; i++)
        {
            var ring = new Ring { points = new Vector3[RingSegments * 2], colors = new Color[RingSegments * 2] };
            var indices = new int[RingSegments * 2];
            for (int k = 0; k < indices.Length; k++) indices[k] = k;
            ring.mesh = new Mesh { name = "Echo ring", hideFlags = HideFlags.DontSave };
            ring.mesh.MarkDynamic();
            ring.mesh.vertices = ring.points;
            ring.mesh.colors = ring.colors;
            ring.mesh.SetIndices(indices, MeshTopology.Lines, 0);
            var r = OrganicMesh.AddRenderer("Ring " + i, ringRoot, ring.mesh, lineMaterial);
            ring.renderer = r;
            r.enabled = false;
            rings[i] = ring;
        }

        Apply(0f, true);
    }

    static List<Vector2> Limb(int count, int id)
    {
        var list = new List<Vector2>(count);
        for (int i = 0; i < count; i++) list.Add(new Vector2(id, 0f));
        return list;
    }

    Transform Knot(string knotName, Color color, out Renderer renderer)
    {
        var go = VisualPrimitive.Create(PrimitiveType.Sphere);
        go.name = knotName;
        go.transform.SetParent(pose, false);
        renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = OrganicMesh.Glow("Echo bat " + knotName, color);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    // ---------------- Shape ----------------

    // Fixed lopsided swellings (shoulder hump, belly sag, a knot by one ear) so it is never a clean egg.
    static readonly (Vector3 d, float w)[] Bumps =
    {
        (new Vector3(0.5f, 0.45f, -0.6f).normalized, 0.22f), (new Vector3(-0.2f, -0.7f, 0.6f).normalized, 0.18f),
        (new Vector3(-0.7f, 0.2f, -0.3f).normalized, 0.12f), (new Vector3(0.35f, -0.2f, 0.85f).normalized, 0.1f),
    };
    static readonly Vector3 HeadDirection = new Vector3(0f, 0.92f, 0.32f).normalized;
    Vector3 BodyRadii => new Vector3(0.42f, 0.5f, 0.38f) * s;

    /// <summary>Skin point in a direction: ellipsoid body, head swelling, slow lumps and breathing.</summary>
    Vector3 SkinPoint(Vector3 d)
    {
        float t = clock;
        float lump = Mathf.Sin(d.x * 4.1f + t * 0.9f) * 0.5f + Mathf.Sin(d.y * 5.3f - t * 1.3f + d.z * 3f) * 0.3f +
                     Mathf.Sin(d.z * 6.7f + t * 0.7f) * 0.2f;
        float breath = 1f + 0.05f * Mathf.Sin(t * 2.2f) * (bat != null && bat.IsDead ? 0f : 1f);
        float knots = 0f;
        foreach (var b in Bumps) knots += b.w * Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, b.d)), 6f);
        Vector3 p = Vector3.Scale(d, BodyRadii) * (1f + 0.16f * lump + knots);
        p.x *= breath; p.z *= breath; p.y *= 2f - breath;
        float head = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, HeadDirection)), 4f);
        return p + HeadDirection * (0.34f * s * head);
    }

    void LayoutBody()
    {
        for (int i = 0; i < bodyDirections.Length; i++) bodyVertices[i] = SkinPoint(bodyDirections[i]);
    }

    void LayoutEars()
    {
        for (int e = 0; e < 2; e++)
        {
            float side = e == 0 ? -1f : 1f;
            float v = ear[e];
            Vector3 relaxed = new Vector3(side * 0.35f, 1f, -0.2f).normalized;
            Vector3 tipDirection = v >= 0f
                ? Vector3.Slerp(relaxed, new Vector3(side * 0.85f, 0.6f, 0.35f).normalized, v)
                : Vector3.Slerp(relaxed, new Vector3(side * 0.95f, -0.35f, -0.35f).normalized, -v);
            Vector3 root = SkinPoint(new Vector3(side * 0.42f, 0.86f, 0.12f).normalized) * 0.9f;
            float length = 0.62f * s * (1f + 0.15f * Mathf.Max(0f, v));
            Vector3 tip = root + tipDirection * length;
            // Bent back a little in the middle, like soft cartilage.
            Vector3 control = root + tipDirection * (length * 0.5f) + new Vector3(side * 0.06f, 0f, -0.08f) * s;
            for (int r = 0; r < EarRings; r++)
            {
                float t = r / (float)(EarRings - 1);
                float u = 1f - t;
                earLine[r] = u * u * root + 2f * u * t * control + t * t * tip;
            }
            // The cup opens forward and a little outward; more so when flared.
            Vector3 face = new Vector3(side * (0.3f + 0.25f * Mathf.Max(0f, v)), -0.1f * Mathf.Max(0f, -v), 1f).normalized;
            float halfArc = Mathf.Deg2Rad * (112f + 18f * v);
            int start = e * EarRings * EarSides;
            for (int r = 0; r < EarRings; r++)
            {
                float t = r / (float)(EarRings - 1);
                Vector3 tangent = (earLine[Mathf.Min(r + 1, EarRings - 1)] - earLine[Mathf.Max(r - 1, 0)]).normalized;
                Vector3 openDirection = Vector3.ProjectOnPlane(face, tangent).normalized;
                Vector3 across = Vector3.Cross(openDirection, tangent);
                float width = 0.2f * s * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * (0.1f + 0.9f * t))), 0.7f);
                float wobble = 1f + 0.12f * Mathf.Sin(t * 7f + clock * 1.7f + e * 2f);
                for (int c = 0; c < EarSides; c++)
                {
                    float a = Mathf.Lerp(-halfArc, halfArc, c / (float)(EarSides - 1));
                    Vector3 offset = -openDirection * (Mathf.Cos(a) * 0.55f) + across * Mathf.Sin(a);
                    earVertices[start + r * EarSides + c] = earLine[r] + offset * (width * wobble);
                }
            }
        }
    }

    void LayoutWings()
    {
        int sheet = WingRows * WingCols;
        Vector3 bodyRadii = BodyRadii * 1.1f;
        Vector3 headCentre = HeadDirection * 0.62f * s;
        Vector3 headRadii = Vector3.one * 0.27f * s;
        for (int w = 0; w < 2; w++)
        {
            float side = w == 0 ? -1f : 1f;
            Vector3 mirror = new Vector3(side, 1f, 1f);
            Vector3 shoulder = new Vector3(side * 0.33f, 0.16f, 0.02f) * s;
            Vector3 hip = new Vector3(side * 0.24f, -0.4f, -0.06f) * s;
            Vector3 flapAxis = Vector3.forward;

            for (int k = 0; k < Spokes; k++)
            {
                float o = open[k];
                Vector3[] line = spoke[k];
                if (k == Spokes - 1)
                {
                    // Trailing edge: shoulder down to the hip with a slack sag.
                    for (int r = 0; r < WingRows; r++)
                    {
                        float t = r / (float)(WingRows - 1);
                        Vector3 p = Vector3.Lerp(shoulder, hip, t) + new Vector3(side * 0.12f * o, 0f, -0.06f) * (s * Mathf.Sin(t * Mathf.PI));
                        line[r] = Flap(p, shoulder, flapAxis, side, t * 0.5f, k);
                    }
                    continue;
                }
                Vector3 wrist = shoulder + Vector3.Scale(Vector3.Slerp(WristFolded, WristOpen, open[0]).normalized, mirror) * (0.42f * s);
                Vector3 direction = Vector3.Scale(Vector3.Slerp(FingerFolded[k].normalized, FingerOpen[k].normalized, o), mirror);
                float length = FingerLength[k] * s * Mathf.Lerp(0.85f, 1f, o);
                Vector3 tip = wrist + direction * length;
                // Knuckle bend: the finger leaves the wrist along the forearm, then curves to its tip.
                Vector3 forearm = (wrist - shoulder).normalized;
                Vector3 control = wrist + Vector3.Slerp(forearm, direction, 0.6f) * (length * 0.45f);
                for (int r = 0; r < WingRows; r++)
                {
                    float t = r / (float)(WingRows - 1);
                    Vector3 p;
                    if (t <= WristT) p = Vector3.Lerp(shoulder, wrist, t / WristT);
                    else
                    {
                        float q = (t - WristT) / (1f - WristT), u = 1f - q;
                        p = u * u * wrist + 2f * u * q * control + q * q * tip;
                    }
                    line[r] = Flap(p, shoulder, flapAxis, side, t, k);
                }
            }

            // Membrane: blend neighbouring spokes; the free edge scallops in between fingers.
            for (int g = 0; g < Spokes - 1; g++)
            for (int c = 0; c <= GapCols; c++)
            {
                if (c == GapCols && g < Spokes - 2) continue; // next gap starts on this spoke
                float f = c / (float)GapCols;
                int column = g * GapCols + c;
                float scallop = (g == Spokes - 2 ? 0.18f : 0.28f) * Mathf.Sin(f * Mathf.PI);
                for (int r = 0; r < WingRows; r++)
                {
                    float t = r / (float)(WingRows - 1);
                    Vector3 p = Vector3.Lerp(spoke[g][r], spoke[g + 1][r], f);
                    p -= (p - shoulder) * (scallop * t * t * t);
                    p = OrganicMesh.PushOut(p, Vector3.zero, bodyRadii);
                    p = OrganicMesh.PushOut(p, headCentre, headRadii);
                    wingVertices[w * sheet + r * WingCols + column] = p;
                }
            }

            // Finger bones, pushed out of the body the same way so they ride on the membrane.
            for (int k = 0; k < 3; k++)
            {
                int start = (w * 3 + k) * BoneRings * BoneSides;
                float from = k == 0 ? 0f : WristT;
                for (int r = 0; r < BoneRings; r++)
                {
                    float t = Mathf.Lerp(from, 1f, r / (float)(BoneRings - 1));
                    float x = t * (WingRows - 1);
                    int i = Mathf.Min((int)x, WingRows - 2);
                    Vector3 p = Vector3.Lerp(spoke[k][i], spoke[k][i + 1], x - i);
                    p = OrganicMesh.PushOut(p, Vector3.zero, bodyRadii);
                    boneLine[r] = OrganicMesh.PushOut(p, headCentre, headRadii);
                }
                float rootRadius = (k == 0 ? 0.04f : 0.028f) * s;
                OrganicMesh.Tube(boneVertices, start, boneLine, BoneRings, BoneSides,
                    t => Mathf.Lerp(rootRadius, 0.004f * s, t * t) * (1f + 0.5f * Mathf.Exp(-Mathf.Pow((t - 0.12f) / 0.08f, 2f))));
            }
        }
    }

    /// <summary>Beat: a rotation about the shoulder that grows along the wing and arrives later at the tips.</summary>
    Vector3 Flap(Vector3 p, Vector3 shoulder, Vector3 axis, float side, float t, int k)
    {
        if (flapAmp < 0.01f) return p;
        float wave = Mathf.Sin(flapPhase - t * 1.7f - k * 0.35f);
        float angle = side * flapAmp * wave * Mathf.SmoothStep(0f, 1f, t * 3f) * (0.35f + 0.65f * open[k]);
        return shoulder + Quaternion.AngleAxis(angle, axis) * (p - shoulder);
    }

    void LayoutKnots()
    {
        int n = beads.Length;
        float charge = bat != null ? bat.ChargeLevel : n;
        float since = bat != null ? Time.time - bat.LastScreechTime : 99f;
        for (int i = 0; i < n; i++)
        {
            // Tail to neck; the bead nearest the head is spent first.
            Vector3 d = Vector3.Slerp(new Vector3(0f, -0.25f, -1f), new Vector3(0f, 0.8f, -0.55f), (i + 0.5f) / n).normalized;
            float lit = Mathf.Clamp01(charge - i);
            lit *= lit;
            float run = since < 0.6f ? 3f * Mathf.Exp(-Mathf.Pow((since - i * 0.07f) / 0.05f, 2f)) : 0f;
            beads[i].localPosition = SkinPoint(d) * 0.97f;
            beads[i].localScale = Vector3.one * (0.11f * s * (0.8f + 0.3f * lit + 0.35f * run));
            SetGlow(beadRenderers[i], Violet * (Mathf.Lerp(0.06f, 2f, lit) + run));
        }
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            eyes[i].localPosition = SkinPoint(new Vector3(side * 0.3f, 0.62f, 0.74f).normalized) * 0.985f;
            eyes[i].localScale = new Vector3(0.085f, 0.085f * Mathf.Lerp(1f, 0.25f, squint), 0.085f) * s;
            SetGlow(eyeRenderers[i], Violet * Mathf.Lerp(0.2f, 1.8f, Mathf.Clamp01(earGlow)));
        }
    }

    void SetGlow(Renderer renderer, Color color)
    {
        renderer.GetPropertyBlock(block);
        block.SetColor(ColorId, color);
        renderer.SetPropertyBlock(block);
    }

    // ---------------- Animation ----------------

    void LateUpdate()
    {
        if (bat == null || visual == null) return;
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
        bool dead = bat.IsDead;
        bool live = !dead && bat.SimulationEnabled;
        if (dead) deadSettle -= dt; else deadSettle = 2f;
        // Paused (bubble, frozen, far away) or settled after death: hold the last pose, it moves with the body.
        if (!live && (!dead || deadSettle <= 0f)) { UpdateRings(dt); return; }
        Apply(dt, false);
        UpdateRings(dt);
    }

    void Apply(float dt, bool snap)
    {
        bool dead = bat.IsDead;
        if (!dead) clock += dt;
        float since = Time.time - bat.LastScreechTime;
        bool screech = !dead && since < 1.1f;
        bool tired = !dead && !bat.CanScreech;
        if (bat.LastScreechTime > lastScreech + 0.01f)
        {
            lastScreech = bat.LastScreechTime;
            if (!snap && since < 0.5f) OnScreech();
        }

        // Now and then a resting bat half opens its wings in a slow stretch, or flicks an ear.
        if (!dead && clock > nextStretch) { stretchUntil = clock + 1.6f; nextStretch = clock + 9f + (float)random.NextDouble() * 9f; }
        bool stretching = clock < stretchUntil && !bat.IsCarried;
        if (!dead && clock > nextTwitch)
        {
            earVelocity[random.Next(2)] += ((float)random.NextDouble() - 0.3f) * 9f;
            nextTwitch = clock + 1.5f + (float)random.NextDouble() * 4f;
        }

        float openTarget = dead ? 0.4f : screech ? 1f : bat.IsCarried ? 0.5f : stretching ? 0.75f : tired ? 0.04f : 0f;
        float ampTarget = dead ? 0f : screech ? 52f * (1f - since / 1.1f) : bat.IsCarried ? 9f : stretching ? 5f : 0f;
        float speedTarget = screech ? 13f : 4.5f;
        for (int k = 0; k < Spokes; k++)
        {
            float delay = (screech ? 0.06f : 0.16f) + k * (screech ? 0.04f : 0.1f);
            if (snap) open[k] = openTarget;
            else open[k] = Mathf.SmoothDamp(open[k], openTarget, ref openVelocity[k], delay, Mathf.Infinity, dt);
        }
        flapAmp = snap ? ampTarget : Mathf.SmoothDamp(flapAmp, ampTarget, ref flapAmpVelocity, 0.18f, Mathf.Infinity, dt);
        flapSpeed = Mathf.MoveTowards(flapSpeed, speedTarget, dt * 30f);
        flapPhase += dt * flapSpeed;

        float earTarget = dead ? -0.85f : since < 0.9f ? 1f : tired ? -0.45f : bat.IsCarried ? 0.3f : 0.12f;
        for (int e = 0; e < 2; e++)
        {
            if (snap) { ear[e] = earTarget; continue; }
            OrganicMesh.Spring(ref ear[e], ref earVelocity[e], earTarget, e == 0 ? 90f : 65f, e == 0 ? 11f : 9f, dt);
        }

        // The lunge: pitch springs forward on a screech and wobbles back.
        float pitchTarget = dead ? 12f : tired ? 8f : 0f;
        OrganicMesh.Spring(ref pitch, ref pitchVelocity, pitchTarget, 110f, 10f, dt);
        pose.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        float glowTarget = dead ? 0f : since < 0.35f ? 2.4f : bat.CanScreech ? 1f : 0.2f;
        earGlow = snap ? glowTarget : Mathf.MoveTowards(earGlow, glowTarget, dt * (glowTarget > earGlow ? 12f : 2.5f));
        squint = Mathf.MoveTowards(squint, dead ? 1f : tired ? 0.7f : 0f, dt * 2f);
        activity = Mathf.MoveTowards(activity, screech ? 1f : bat.IsCarried ? 0.4f : 0f, dt * 2f);

        if (lamp != null) lamp.intensity = Mathf.Lerp(0f, 1f, Mathf.Clamp01(earGlow * 0.5f)) * (dead ? 0f : 1f);

        bool visible = snap || bodyRenderer.isVisible || wingRenderer.isVisible || bat.IsCarried;
        if (!visible) return;
        LayoutBody();
        LayoutEars();
        LayoutWings();
        LayoutKnots();
        OrganicMesh.Push(bodyMesh, bodyVertices, bounds);
        OrganicMesh.Push(earMesh, earVertices, bounds);
        OrganicMesh.Push(wingMesh, wingVertices, bounds);
        OrganicMesh.Push(boneMesh, boneVertices, bounds);

        Vector3 centre = pose.position;
        foreach (var r in lineRenderers)
        {
            r.GetPropertyBlock(block);
            block.SetVector(CenterId, centre);
            block.SetFloat(ActivityId, activity);
            r.SetPropertyBlock(block);
        }
        earRenderer.GetPropertyBlock(block);
        block.SetVector(CenterId, centre);
        block.SetFloat(ActivityId, activity);
        block.SetColor(InnerId, Violet * Mathf.Lerp(0.12f, 2.4f, Mathf.Clamp01(earGlow / 1.5f)));
        earRenderer.SetPropertyBlock(block);
    }

    void OnScreech()
    {
        pitchVelocity -= 260f;           // throw the head back...
        pitch = Mathf.Min(pitch, 0f);
        earVelocity[0] += 6f;
        earVelocity[1] += 4f;
        // ...and the sound leaves the mouth, toward where the holder looks.
        Vector3 mouth = pose.TransformPoint(SkinPoint(new Vector3(0f, 0.55f, 0.83f).normalized) + new Vector3(0f, 0f, 0.05f * s));
        Vector3 direction = pose.forward;
        if (bat.IsCarried && Camera.main != null) direction = Camera.main.transform.forward;
        for (int i = 0; i < rings.Length; i++)
        {
            rings[i].age = 0f;
            rings[i].delay = i * 0.09f;
            rings[i].origin = mouth;
            rings[i].direction = direction;
            rings[i].seed = (float)random.NextDouble() * 10f;
        }
    }

    void UpdateRings(float dt)
    {
        if (rings == null) return;
        foreach (var ring in rings)
        {
            var renderer = ring.renderer;
            ring.age += dt;
            float t = (ring.age - ring.delay) / 0.95f;
            if (t < 0f || t > 1f) { renderer.enabled = false; continue; }
            renderer.enabled = true;
            float ease = 1f - (1f - t) * (1f - t);
            float radius = Mathf.Lerp(0.04f, 1.3f, ease);
            Vector3 centre = ring.origin + ring.direction * (2.4f * ease);
            Quaternion facing = Quaternion.LookRotation(ring.direction);
            Color color = Violet * (1.6f * (1f - t) * (1f - t));
            for (int i = 0; i < RingSegments; i++)
            {
                float a0 = i * Mathf.PI * 2f / RingSegments, a1 = (i + 1) * Mathf.PI * 2f / RingSegments;
                // Broken, wobbly loop: some segments missing, the radius never quite round.
                bool keep = Mathf.Sin(i * 12.9898f + ring.seed * 78.233f) * 0.5f + 0.5f > 0.3f;
                float r0 = radius * (1f + 0.14f * Mathf.Sin(a0 * 3f + ring.seed + t * 4f));
                float r1 = radius * (1f + 0.14f * Mathf.Sin(a1 * 3f + ring.seed + t * 4f));
                ring.points[i * 2] = centre + facing * new Vector3(Mathf.Cos(a0) * r0, Mathf.Sin(a0) * r0, 0f);
                ring.points[i * 2 + 1] = centre + facing * new Vector3(Mathf.Cos(a1) * r1, Mathf.Sin(a1) * r1, 0f);
                ring.colors[i * 2] = ring.colors[i * 2 + 1] = keep ? color : Color.black;
            }
            ring.mesh.vertices = ring.points;
            ring.mesh.colors = ring.colors;
            ring.mesh.RecalculateBounds();
        }
    }

    void OnDisable()
    {
        if (rings == null) return;
        foreach (var ring in rings) if (ring.renderer != null) ring.renderer.enabled = false;
    }

    void OnDestroy()
    {
        if (ringRoot != null) Destroy(ringRoot.gameObject);
        foreach (var m in new[] { bodyMesh, earMesh, wingMesh, boneMesh }) if (m != null) Destroy(m);
        if (rings != null) foreach (var ring in rings) if (ring.mesh != null) Destroy(ring.mesh);
    }
}
