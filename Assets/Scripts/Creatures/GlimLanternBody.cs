using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Glim Lantern look: a lumpy glowing heart hung inside a black skin bell with a scalloped rim. The bell swims like a
/// jelly: a squeeze starts at the crown and runs down to the rim, faster when it hurries, barely at all when muted.
/// Light leaks through small drifting tears in the bell and from beads on the rim lobes. Under it trail soft glowing
/// tentacles (world-space chains, so they lag behind every turn), with a bead of light sliding down each one.
/// Built by <see cref="GlimLantern"/> under its "Bulb" transform; plain class, the lantern drives it.
/// </summary>
public sealed class GlimLanternBody
{
    const int Lat = 8, Lon = 12;                 // heart
    const int BellRows = 9, BellCols = 28, Lobes = 7;
    const int Arms = 5, Links = 8, ArmRings = 12, ArmSides = 5;
    const float RimTheta = 0.62f * Mathf.PI;

    readonly Transform bulb;
    readonly float s;
    readonly Mesh heartMesh, bellMesh, armMesh;
    readonly MeshRenderer bellRenderer;
    readonly Vector3[] heartDirections, heartVertices, bellVertices, armVertices;
    readonly Transform[] rimBeads = new Transform[Lobes], armBeads = new Transform[Arms];
    readonly SoftChain[] arms = new SoftChain[Arms];
    readonly Vector3[] armRoot = new Vector3[Arms];
    readonly Vector3[] armLine = new Vector3[ArmRings];
    readonly float[] beadOffset = new float[Arms];
    readonly Bounds bounds;
    readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
    float swim, rate = 1.2f, depth = 1f, clock;
    bool primed;

    public GlimLanternBody(Transform bulbTransform, float size, Material heartGlow, Material armGlow, Material beadGlow, Color glow)
    {
        bulb = bulbTransform;
        s = size;
        bounds = new Bounds(new Vector3(0f, -0.3f, 0f), new Vector3(2.4f, 3f, 2.4f) * Mathf.Max(0.3f, s * 3f));

        var tris = new List<int>();
        heartDirections = OrganicMesh.Sphere(Lat, Lon, tris, 0);
        heartVertices = new Vector3[heartDirections.Length];
        LayoutHeart();
        heartMesh = OrganicMesh.NewDynamic("Glim heart", heartVertices, tris, bounds);
        OrganicMesh.AddRenderer("Heart", bulb, heartMesh, heartGlow);

        // Bell: rows from the crown down to the scalloped rim; one open sheet seen from both sides.
        tris = new List<int>();
        bellVertices = new Vector3[BellRows * BellCols];
        OrganicMesh.Strip(tris, 0, BellRows, BellCols, true, false);
        var surface = new List<Vector3>();
        var limb = new List<Vector2>();
        for (int r = 0; r < BellRows; r++)
        for (int c = 0; c < BellCols; c++)
        {
            float phi = c * Mathf.PI * 2f / BellCols;
            surface.Add(new Vector3(Mathf.Cos(phi) * 1.4f, r * 0.25f, Mathf.Sin(phi) * 1.4f));
            limb.Add(new Vector2(1f, 0f));
        }
        for (int i = 0; i < Lobes; i++) rimBeads[i] = Bead("Rim light", beadGlow, 0.045f * s / 0.32f);
        LayoutBell();
        bellMesh = OrganicMesh.NewDynamic("Glim bell", bellVertices, tris, bounds);
        bellMesh.SetUVs(0, surface);
        bellMesh.SetUVs(1, limb);
        var skin = OrganicMesh.Membrane("Glim bell", new Color(0.03f, 0.035f, 0.04f), glow * 0.45f, 0.13f, 7f, 30f);
        if (skin.HasProperty("_RimBrightness")) skin.SetFloat("_RimBrightness", 0.55f);
        bellRenderer = OrganicMesh.AddRenderer("Bell", bulb, bellMesh, skin);


        tris = new List<int>();
        armVertices = new Vector3[Arms * ArmRings * ArmSides];
        for (int a = 0; a < Arms; a++)
        {
            OrganicMesh.Strip(tris, a * ArmRings * ArmSides, ArmRings, ArmSides, true, false);
            float phi = (a + 0.3f * Mathf.Sin(a * 2.3f)) * Mathf.PI * 2f / Arms;
            armRoot[a] = new Vector3(Mathf.Cos(phi) * 0.26f, -0.32f, Mathf.Sin(phi) * 0.26f) * s;
            float link = (0.055f + 0.02f * Mathf.Sin(a * 1.7f)) * s / 0.32f;
            arms[a] = new SoftChain(Links, link);
            arms[a].Reset(bulb.TransformPoint(armRoot[a]), Vector3.down);
            armBeads[a] = Bead("Arm light", beadGlow, 0.03f * s / 0.32f);
            beadOffset[a] = a * 0.37f;
        }
        armMesh = OrganicMesh.NewDynamic("Glim arms", armVertices, tris, bounds);
        OrganicMesh.AddRenderer("Arms", bulb, armMesh, armGlow);
    }

    Transform Bead(string beadName, Material material, float diameter)
    {
        var go = VisualPrimitive.Create(PrimitiveType.Sphere);
        go.name = beadName;
        go.transform.SetParent(bulb, false);
        go.transform.localScale = Vector3.one * diameter;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    /// <summary>0 = relaxed, 1 = fully squeezed, for a point at this height of the bell (the squeeze runs crown to rim).</summary>
    float Squeeze(float v) => depth * Mathf.Pow(0.5f - 0.5f * Mathf.Cos(swim - v * 1.8f), 2f);

    void LayoutHeart()
    {
        // Swells as the bell relaxes, like a beat pushed round.
        float beat = 1f + 0.1f * (1f - Squeeze(0.5f)) - 0.04f;
        for (int i = 0; i < heartDirections.Length; i++)
        {
            Vector3 d = heartDirections[i];
            float lump = Mathf.Sin(d.x * 3.7f + clock * 1.1f) * 0.5f + Mathf.Sin(d.y * 5.1f - clock * 1.6f + d.z * 2f) * 0.3f +
                         Mathf.Sin(d.z * 4.3f + clock * 0.8f) * 0.2f;
            // A heart a little heavier at the bottom, with a dent on one side.
            float sag = d.y < 0f ? 1.12f : 0.95f;
            float dent = 1f - 0.18f * Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, new Vector3(0.7f, 0.2f, 0.68f))), 5f);
            heartVertices[i] = new Vector3(d.x, d.y * sag, d.z) * (0.36f * s * beat * (1f + 0.13f * lump) * dent) + new Vector3(0f, -0.04f * s, 0f);
        }
    }

    void LayoutBell()
    {
        float radius = 0.5f * s;
        for (int r = 0; r < BellRows; r++)
        {
            float v = r / (float)(BellRows - 1);
            float squeeze = Squeeze(v);
            for (int c = 0; c < BellCols; c++)
            {
                float phi = c * Mathf.PI * 2f / BellCols;
                // Scalloped rim: each lobe hangs lower than the notch between lobes.
                float lobe = Mathf.Abs(Mathf.Sin(phi * Lobes * 0.5f));
                float theta = Mathf.Lerp(0.02f, RimTheta + 0.16f * lobe - 0.06f, v);
                float ripple = 1f + 0.05f * Mathf.Sin(phi * 3f + clock * 0.9f + v * 4f);
                // The squeeze narrows the bell, more toward the rim, and pulls the rim in and down.
                float rr = radius * ripple * (1f - 0.3f * squeeze * v);
                Vector3 p = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi)) * rr;
                p.y -= 0.08f * s * squeeze * v * v;
                bellVertices[r * BellCols + c] = p;
            }
        }
        for (int i = 0; i < Lobes; i++)
        {
            // A bead at each lobe tip (the lowest point of the rim).
            float phi = (i + 0.5f) * Mathf.PI * 2f / Lobes;
            int c = Mathf.RoundToInt(phi / (Mathf.PI * 2f) * BellCols) % BellCols;
            rimBeads[i].localPosition = bellVertices[(BellRows - 1) * BellCols + c] * 1.02f;
        }
    }

    /// <summary>Velocity: the lantern's own, for swim speed and the trailing arms. Muted: barely swims.</summary>
    public void Animate(float deltaTime, Vector3 velocity, bool muted, float glow)
    {
        float dt = Mathf.Min(deltaTime, 1f / 30f);
        clock += dt;
        float speed = velocity.magnitude;
        rate = Mathf.MoveTowards(rate, muted ? 0.35f : 1.1f + Mathf.Min(speed, 7f) * 0.6f, dt * 3f);
        depth = Mathf.MoveTowards(depth, muted ? 0.25f : 1f, dt);
        swim += dt * rate * Mathf.PI * 2f;

        Matrix4x4 toLocal = bulb.worldToLocalMatrix;
        // Each squeeze also gives the arms a small backward flick, so the beat runs on down the tentacles.
        float flick = Mathf.Max(0f, Mathf.Sin(swim)) * depth;
        for (int a = 0; a < Arms; a++)
        {
            Vector3 root = bulb.TransformPoint(armRoot[a]);
            Vector3 rest = (Vector3.down + (root - bulb.position).normalized * (0.25f + 0.25f * flick) - velocity * 0.05f).normalized;
            Vector3 drift = new Vector3(Mathf.Sin(clock * 0.8f + a * 1.9f), 0f, Mathf.Cos(clock * 0.6f + a * 2.7f)) * 0.3f;
            arms[a].Step(root, rest, Vector3.down * 1.2f + drift, muted ? 2f : 6f, 0.9f, dt);
        }

        if (primed && !bellRenderer.isVisible) return;
        primed = true;
        LayoutHeart();
        LayoutBell();
        OrganicMesh.Push(heartMesh, heartVertices, bounds);
        OrganicMesh.Push(bellMesh, bellVertices, bounds);
        for (int a = 0; a < Arms; a++)
        {
            arms[a].Sample(armLine, toLocal);
            float thick = 0.022f * s / 0.32f;
            OrganicMesh.Tube(armVertices, a * ArmRings * ArmSides, armLine, ArmRings, ArmSides,
                t => thick * Mathf.Lerp(1f, 0.15f, t) * (1f + 0.35f * Mathf.Max(0f, Mathf.Sin(t * 10f - swim + a))));
            // A bead of light slides down each arm and fades at the tip.
            float along = Mathf.Repeat(clock * 0.35f * rate + beadOffset[a], 1f);
            float x = along * (ArmRings - 1);
            int i = Mathf.Min((int)x, ArmRings - 2);
            armBeads[a].localPosition = Vector3.Lerp(armLine[i], armLine[i + 1], x - i);
            armBeads[a].localScale = Vector3.one * (0.03f * s / 0.32f * Mathf.Sin(along * Mathf.PI) * Mathf.Clamp01(glow + 0.2f));
        }
        OrganicMesh.Push(armMesh, armVertices, bounds);
        bellRenderer.GetPropertyBlock(block);
        block.SetVector("_Center", bulb.position);
        block.SetFloat("_Activity", Mathf.Clamp01(rate / 4f));
        bellRenderer.SetPropertyBlock(block);
    }

    /// <summary>After a teleport (budding again): arms hang straight from the new place.</summary>
    public void ResetArms()
    {
        for (int a = 0; a < Arms; a++) arms[a].Reset(bulb.TransformPoint(armRoot[a]), Vector3.down);
    }

    public void Dispose()
    {
        Object.Destroy(heartMesh);
        Object.Destroy(bellMesh);
        Object.Destroy(armMesh);
    }
}
