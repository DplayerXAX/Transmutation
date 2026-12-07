using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bell Snail look: a gnarled coiled shell whose amber light burns inside a black, holed crust (the holes drift
/// slowly, so the light patterns crawl), on a soft black slug body. A wave runs along the sole from tail to head as it
/// creeps; two eye stalks sway and lag, tipped with amber. When it shuts in, the body draws back under the shell,
/// the stalks pull in and the holes in the crust close up so the light is sealed inside.
/// Built by <see cref="BellSnail"/>; plain class, the snail drives it.
/// </summary>
public sealed class BellSnailBody
{
    const int CoilRings = 44, CoilSides = 12;
    const int Lat = 9, Lon = 16;
    const int Stalks = 4, StalkRings = 8, StalkSides = 5;

    readonly Transform root, shell;
    readonly float s;
    readonly Mesh glowMesh, crustMesh, bodyMesh, stalkMesh;
    readonly MeshRenderer crustRenderer, bodyRenderer;
    readonly Vector3[] coilLine = new Vector3[CoilRings];
    readonly float[] coilRadius = new float[CoilRings];
    readonly Vector3[] glowVertices, crustVertices, bodyDirections, bodyVertices, stalkVertices;
    readonly Vector3[] stalkLine = new Vector3[StalkRings];
    readonly Transform[] stalkTips = new Transform[Stalks];
    readonly float[] stalkSway = new float[Stalks], stalkVelocity = new float[Stalks];
    readonly Bounds bounds;
    readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
    float clock, creep, lastYaw;
    bool primed;

    public BellSnailBody(Transform snail, Transform shellTransform, float size, Material shellGlow, Material tipGlow, Color glow)
    {
        root = snail;
        shell = shellTransform;
        s = size;
        bounds = new Bounds(new Vector3(0f, 0.3f * s, 0f), new Vector3(2f, 2f, 2.6f) * s);

        // The shell: a widening spiral tube, built once (the light holes in the crust do the moving).
        BuildCoil();
        var tris = new List<int>();
        OrganicMesh.Strip(tris, 0, CoilRings, CoilSides, true, false);
        glowVertices = new Vector3[CoilRings * CoilSides];
        crustVertices = new Vector3[CoilRings * CoilSides];
        OrganicMesh.Tube(glowVertices, 0, coilLine, CoilRings, CoilSides, t => Radius(t) * 0.9f);
        OrganicMesh.Tube(crustVertices, 0, coilLine, CoilRings, CoilSides, t => Radius(t) * (1f + 0.05f * Mathf.Sin(t * 37f)));
        var surface = new List<Vector3>();
        var limb = new List<Vector2>();
        for (int r = 0; r < CoilRings; r++)
        for (int c = 0; c < CoilSides; c++)
        {
            float a = c * Mathf.PI * 2f / CoilSides;
            surface.Add(new Vector3(r * 0.18f, Mathf.Cos(a) * 0.8f, Mathf.Sin(a) * 0.8f));
            limb.Add(new Vector2(1f, 0f));
        }
        var shellBounds = new Bounds(Vector3.zero, Vector3.one * 1.4f * s);
        glowMesh = OrganicMesh.NewDynamic("Bell snail light", glowVertices, tris, shellBounds);
        OrganicMesh.AddRenderer("Shell light", shell, glowMesh, shellGlow);
        crustMesh = OrganicMesh.NewDynamic("Bell snail crust", crustVertices, tris, shellBounds);
        crustMesh.SetUVs(0, surface);
        crustMesh.SetUVs(1, limb);
        var crust = OrganicMesh.Membrane("Bell snail crust", new Color(0.035f, 0.03f, 0.025f), glow * 0.35f, 0.4f, 5.5f, 16f);
        if (crust.HasProperty("_TearDrift")) crust.SetFloat("_TearDrift", 0.09f);
        crustRenderer = OrganicMesh.AddRenderer("Shell crust", shell, crustMesh, crust);

        // The slug body.
        tris = new List<int>();
        bodyDirections = OrganicMesh.Sphere(Lat, Lon, tris, 0);
        bodyVertices = new Vector3[bodyDirections.Length];
        surface = new List<Vector3>();
        foreach (var d in bodyDirections) surface.Add(d * 1.6f);
        LayoutBody(0f);
        bodyMesh = OrganicMesh.NewDynamic("Bell snail body", bodyVertices, tris, bounds);
        bodyMesh.SetUVs(0, surface);
        bodyMesh.SetUVs(1, Limb(bodyVertices.Length, 0));
        var skin = OrganicMesh.Membrane("Bell snail skin", new Color(0.03f, 0.028f, 0.03f), glow * 0.25f, 0f, 3f, 18f);
        bodyRenderer = OrganicMesh.AddRenderer("Body", root, bodyMesh, skin);

        // Two long eye stalks and two short feelers.
        tris = new List<int>();
        stalkVertices = new Vector3[Stalks * StalkRings * StalkSides];
        for (int i = 0; i < Stalks; i++)
        {
            OrganicMesh.Strip(tris, i * StalkRings * StalkSides, StalkRings, StalkSides, true, false);
            var go = VisualPrimitive.Create(PrimitiveType.Sphere);
            go.name = "Stalk light";
            go.transform.SetParent(root, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = tipGlow;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            stalkTips[i] = go.transform;
        }
        stalkMesh = OrganicMesh.NewDynamic("Bell snail stalks", stalkVertices, tris, bounds);
        OrganicMesh.AddRenderer("Stalks", root, stalkMesh, skin);
        lastYaw = root.eulerAngles.y;
    }

    static List<Vector2> Limb(int count, int id)
    {
        var list = new List<Vector2>(count);
        for (int i = 0; i < count; i++) list.Add(new Vector2(id, 0f));
        return list;
    }

    /// <summary>Tube radius along the coil (t = 0 at the mouth, 1 at the tip), with growth ridges.</summary>
    float Radius(float t) => coilRadius[Mathf.Clamp(Mathf.RoundToInt(t * (CoilRings - 1)), 0, CoilRings - 1)];

    void BuildCoil()
    {
        for (int r = 0; r < CoilRings; r++)
        {
            float t = r / (float)(CoilRings - 1);
            // Mouth at the front, spiralling up and back, drifting sideways like a turban shell.
            float a = t * Mathf.PI * 3.3f;
            float coil = Mathf.Lerp(0.34f, 0.03f, Mathf.Pow(t, 0.7f)) * s;
            float wobble = 1f + 0.08f * Mathf.Sin(t * 11f);
            coilLine[r] = new Vector3(0.22f * s * t * t + 0.03f * s * Mathf.Sin(t * 17f), Mathf.Sin(a) * coil * wobble, Mathf.Cos(a) * coil * wobble * 1.1f);
            float ridge = 1f + 0.2f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 30f)), 6f);
            coilRadius[r] = Mathf.Lerp(0.21f, 0.015f, Mathf.Pow(t, 0.65f)) * s * ridge * (1f + 0.12f * Mathf.Sin(t * 7f + 1.3f));
        }
    }

    void LayoutBody(float open)
    {
        // Long low slug: head up at the front, tail thinning behind; the sole carries a wave tail to head.
        float length = Mathf.Lerp(0.42f, 1.15f, open) * s;
        for (int i = 0; i < bodyDirections.Length; i++)
        {
            Vector3 d = bodyDirections[i];
            float front = Mathf.Max(0f, d.z);
            float tail = Mathf.Max(0f, -d.z);
            float width = (0.26f + 0.05f * front - 0.12f * tail * tail) * s;
            float tall = (0.12f + 0.14f * front * front * open) * s;
            Vector3 p = new Vector3(d.x * width, d.y * tall + 0.11f * s, d.z * length * 0.5f);
            p.y += 0.12f * s * front * front * open;             // the head lifts
            float wave = Mathf.Sin(d.z * 7f - creep * 3f) * (d.y < -0.2f ? 1f : 0.3f);
            p.z += 0.025f * s * wave * open;
            p.y += 0.012f * s * Mathf.Max(0f, wave) * open;
            p.x *= 1f + 0.08f * Mathf.Sin(d.z * 5f + clock * 0.7f);
            p.z -= (1f - open) * 0.12f * s;                       // drawn back under the shell
            if (p.y < 0.005f * s) p.y = 0.005f * s;               // the sole stays on the rock
            bodyVertices[i] = p;
        }
    }

    void LayoutStalks(float open)
    {
        float length = 0.42f * s;
        for (int i = 0; i < Stalks; i++)
        {
            bool eye = i < 2;
            float side = (i % 2 == 0) ? -1f : 1f;
            float reach = (eye ? 1f : 0.45f) * open;
            Vector3 baseAt = new Vector3(side * (eye ? 0.07f : 0.13f) * s, (eye ? 0.36f : 0.22f) * s * Mathf.Max(0.3f, open), (0.5f * open + 0.05f) * s);
            float sway = stalkSway[i];
            Vector3 up = new Vector3(side * 0.35f + sway * 0.6f, eye ? 1f : 0.15f, eye ? 0.35f : 1f).normalized;
            Vector3 tip = baseAt + up * (length * Mathf.Max(0.02f, reach));
            Vector3 control = baseAt + Vector3.up * (length * 0.5f * reach) + new Vector3(sway * 0.12f * s, 0f, 0f);
            for (int r = 0; r < StalkRings; r++)
            {
                float t = r / (float)(StalkRings - 1), u = 1f - t;
                stalkLine[r] = u * u * baseAt + 2f * u * t * control + t * t * tip;
            }
            float thick = (eye ? 0.03f : 0.025f) * s;
            OrganicMesh.Tube(stalkVertices, i * StalkRings * StalkSides, stalkLine, StalkRings, StalkSides, t => thick * Mathf.Lerp(1.3f, 0.6f, t));
            stalkTips[i].localPosition = tip;
            stalkTips[i].localScale = Vector3.one * ((eye ? 0.075f : 0.04f) * s * Mathf.Clamp01(open * 1.5f));
        }
    }

    /// <summary>open: 1 out and about, 0 shut in. moving: how fast it creeps (m/s).</summary>
    public void Animate(float deltaTime, float open, float moving)
    {
        float dt = Mathf.Min(deltaTime, 1f / 30f);
        clock += dt;
        creep += dt * (0.6f + moving * 25f);

        // Eye stalks lag a turn: a yaw change swings them the other way, then they spring back.
        float yaw = root.eulerAngles.y;
        float turn = Mathf.DeltaAngle(lastYaw, yaw);
        lastYaw = yaw;
        for (int i = 0; i < Stalks; i++)
        {
            stalkVelocity[i] -= turn * 0.05f;
            float idle = 0.25f * Mathf.Sin(clock * (0.7f + i * 0.23f) + i * 1.9f);
            OrganicMesh.Spring(ref stalkSway[i], ref stalkVelocity[i], idle, 18f + i * 4f, 4f, dt);
        }

        // The shell rocks a little on the body's stride.
        shell.localRotation = Quaternion.Euler(Mathf.Sin(creep * 3f) * 2.5f * open, 0f, Mathf.Sin(creep * 1.5f) * 2f * open);

        if (primed && !bodyRenderer.isVisible && !crustRenderer.isVisible) return;
        primed = true;
        LayoutBody(open);
        LayoutStalks(open);
        OrganicMesh.Push(bodyMesh, bodyVertices, bounds);
        OrganicMesh.Push(stalkMesh, stalkVertices, bounds);
        crustRenderer.GetPropertyBlock(block);
        block.SetFloat("_TearAmount", Mathf.Lerp(0.03f, 0.4f, open));
        block.SetVector("_Center", shell.position);
        crustRenderer.SetPropertyBlock(block);
        bodyRenderer.GetPropertyBlock(block);
        block.SetVector("_Center", root.position);
        bodyRenderer.SetPropertyBlock(block);
    }

    public void Dispose()
    {
        Object.Destroy(glowMesh);
        Object.Destroy(crustMesh);
        Object.Destroy(bodyMesh);
        Object.Destroy(stalkMesh);
    }
}
