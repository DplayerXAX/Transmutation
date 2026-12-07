using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tone Mesa look (the living parts; the rock itself is the mesa mesh in <see cref="ToneCrate"/>).
/// Its note crystals are slit eyes sunk in dark sockets: they blink on their own, squint while it slides, clench at a
/// thump and open wide and round when its note sounds. Fleshy roots reach out from its foot over the floor, each tipped
/// with a light in the note's colour; they are soft chains, so when the mesa shoots off they drag behind and only
/// slowly reach out again, and a thump makes them flinch. Plain class, the mesa drives it.
/// </summary>
public sealed class ToneCrateBody
{
    const int Links = 7, RootRings = 14, RootSides = 6;

    sealed class Eye { public Transform slit, socket; public float blink = 1f, next, velocity; public Vector3 slitScale; }

    readonly Transform owner;
    readonly List<Eye> eyes = new List<Eye>();
    readonly List<SoftChain> roots = new List<SoftChain>();
    readonly List<Vector3> rootAnchor = new List<Vector3>(), rootOut = new List<Vector3>();
    readonly List<Transform> tips = new List<Transform>();
    Mesh rootMesh;
    MeshRenderer rootRenderer;
    Vector3[] rootVertices;
    readonly Vector3[] line = new Vector3[RootRings];
    readonly float scale;
    readonly Bounds bounds;
    readonly System.Random random;
    float clock, wasThump;
    bool primed;

    public ToneCrateBody(Transform crate, float width, float tall)
    {
        owner = crate;
        scale = width / 7f;
        bounds = new Bounds(new Vector3(0f, tall * 0.4f, 0f), new Vector3(width + 8f, tall + 3f, width + 8f));
        random = new System.Random(crate.GetInstanceID());
    }

    /// <summary>An eye at a surface point (local to the mesa), facing out along the surface normal.</summary>
    public void AddEye(Transform parent, Vector3 local, Vector3 normal, Material slitGlow, Material socketInk)
    {
        Quaternion facing = Quaternion.LookRotation(normal, Vector3.up);
        var socket = VisualPrimitive.Create(PrimitiveType.Sphere);
        socket.name = "Eye socket";
        socket.layer = 0;
        socket.transform.SetParent(parent, false);
        socket.transform.SetLocalPositionAndRotation(local - normal * 0.05f, facing);
        socket.transform.localScale = new Vector3(0.6f, 0.85f, 0.3f);
        var sr = socket.GetComponent<MeshRenderer>();
        sr.sharedMaterial = socketInk;
        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var slit = VisualPrimitive.Create(PrimitiveType.Sphere);
        slit.name = "Eye slit";
        slit.layer = 0;
        slit.transform.SetParent(parent, false);
        slit.transform.SetLocalPositionAndRotation(local + normal * 0.06f, facing);
        var r = slit.GetComponent<MeshRenderer>();
        r.sharedMaterial = slitGlow;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        eyes.Add(new Eye { slit = slit.transform, socket = socket.transform, slitScale = new Vector3(0.16f, 0.6f, 0.14f), next = (float)random.NextDouble() * 5f });
    }

    /// <summary>Roots from the foot ring of the mesa mesh (its first ring of vertices).</summary>
    public void BuildRoots(Mesh mesa, int around, Material skin, Material tipGlow)
    {
        Vector3[] v = mesa.vertices;
        int count = 9;
        for (int i = 0; i < count; i++)
        {
            int index = (i * around / count + random.Next(0, 3)) % around;
            Vector3 foot = v[index];
            Vector3 outward = new Vector3(foot.x, 0f, foot.z).normalized;
            rootAnchor.Add(new Vector3(foot.x * 0.95f, (0.5f + 0.15f * (float)random.NextDouble()) * scale, foot.z * 0.95f));
            rootOut.Add(outward);
            float link = (0.42f + 0.22f * (float)random.NextDouble()) * scale;
            var chain = new SoftChain(Links, link);
            chain.Reset(owner.TransformPoint(rootAnchor[i]), (owner.TransformDirection(outward) + Vector3.down * 0.1f).normalized);
            roots.Add(chain);
            var tip = VisualPrimitive.Create(PrimitiveType.Sphere);
            tip.name = "Root light";
            tip.transform.SetParent(owner, false);
            tip.transform.localScale = Vector3.one * 0.26f * scale;
            var tr = tip.GetComponent<MeshRenderer>();
            tr.sharedMaterial = tipGlow;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tips.Add(tip.transform);
        }
        var tris = new List<int>();
        rootVertices = new Vector3[count * RootRings * RootSides];
        var surface = new List<Vector3>();
        var limb = new List<Vector2>();
        for (int i = 0; i < count; i++)
        {
            OrganicMesh.Strip(tris, i * RootRings * RootSides, RootRings, RootSides, true, false);
            for (int r = 0; r < RootRings; r++)
            for (int c = 0; c < RootSides; c++)
            {
                float a = c * Mathf.PI * 2f / RootSides;
                surface.Add(new Vector3(r * 0.3f + i * 4f, Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f));
                limb.Add(new Vector2(i + 1, 0f));
            }
        }
        rootMesh = OrganicMesh.NewDynamic("Tone mesa roots", rootVertices, tris, bounds);
        rootMesh.SetUVs(0, surface);
        rootMesh.SetUVs(1, limb);
        rootRenderer = OrganicMesh.AddRenderer("Roots", owner, rootMesh, skin);
    }

    /// <summary>velocity: its slide; noteFlash: its note just sounded (1, fading); thump: it just hit rock (1, fading).</summary>
    public void Animate(float deltaTime, Vector3 velocity, float noteFlash, float thump, float floorY)
    {
        float dt = Mathf.Min(deltaTime, 1f / 30f);
        clock += dt;
        float speed = velocity.magnitude;

        // A fresh thump: the roots flinch.
        if (thump > wasThump + 0.1f)
            foreach (var chain in roots)
                chain.Kick(new Vector3((float)random.NextDouble() - 0.5f, 0.8f, (float)random.NextDouble() - 0.5f) * (2.5f * thump * scale));
        wasThump = thump;

        for (int i = 0; i < roots.Count; i++)
        {
            Vector3 anchor = owner.TransformPoint(rootAnchor[i]);
            Vector3 outward = owner.TransformDirection(rootOut[i]);
            // Reaching roots grope slowly over the floor; they barely pull outward while it slides.
            Vector3 grope = new Vector3(Mathf.Sin(clock * 0.4f + i * 2.1f), 0f, Mathf.Cos(clock * 0.33f + i * 1.3f)) * 0.6f;
            Vector3 rest = (outward + Vector3.down * 0.15f).normalized;
            roots[i].Step(anchor, rest, Vector3.down * 9f + grope, speed > 0.5f ? 0.5f : 9f, 0.88f, dt, floorY + 0.06f * scale);
        }

        foreach (var eye in eyes)
        {
            // Blinks now and then; squints sliding; clenches at a thump; wide and round at its note.
            eye.next -= dt;
            float want = 1f;
            if (eye.next < 0f) { want = 0.05f; if (eye.next < -0.18f) eye.next = 2.5f + (float)random.NextDouble() * 6f; }
            if (speed > 0.5f) want = Mathf.Min(want, 0.35f);
            if (thump > 0.3f) want = 0.05f;
            float wide = Mathf.Clamp01(noteFlash);
            OrganicMesh.Spring(ref eye.blink, ref eye.velocity, want, 160f, 16f, dt);
            float open = Mathf.Clamp(eye.blink, 0.03f, 1.3f);
            eye.slit.localScale = new Vector3(eye.slitScale.x * (1f + 1.6f * wide), eye.slitScale.y * open * (1f - 0.35f * wide), eye.slitScale.z);
        }

        if (rootRenderer == null || (primed && !rootRenderer.isVisible)) return;
        primed = true;
        Matrix4x4 toLocal = owner.worldToLocalMatrix;
        for (int i = 0; i < roots.Count; i++)
        {
            roots[i].Sample(line, toLocal);
            float thick = 0.26f * scale;
            OrganicMesh.Tube(rootVertices, i * RootRings * RootSides, line, RootRings, RootSides,
                t => thick * Mathf.Lerp(1f, 0.12f, Mathf.Pow(t, 0.8f)) * (1f + 0.25f * Mathf.Sin(t * 13f + i)));
            tips[i].localPosition = line[RootRings - 1];
        }
        OrganicMesh.Push(rootMesh, rootVertices, bounds);
    }

    public void Dispose()
    {
        if (rootMesh != null) Object.Destroy(rootMesh);
    }
}
