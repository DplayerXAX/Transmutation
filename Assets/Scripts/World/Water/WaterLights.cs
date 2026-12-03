using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The light beads in the water (the look of the shader showcase, Assets/ShaderShowcase, 2026-12-03). Added by WaterSystem.
///   - every gravity blob has one or two beads wandering through it, every stream one that runs along it,
///   - under each ceiling lake of the caves (HangingLake) beads go round: along the water, down as a lit drop, a wave of
///     light where they land, and slowly up again.
/// The nearest ones to the camera are sent to the water shaders (WaterLight.hlsl), drawn as small spheres, and in the
/// dark caves also uncover the rock round them (CaveReveal, the terrain keeps its own shader). Light only: no colliders,
/// no effect on creatures or the player. Runs before CaveReveal's LateUpdate.
/// </summary>
public sealed class WaterLights : MonoBehaviour
{
    /// <summary>Beads sent to the water shaders (GraphicsQuality: 16 High, 10 Medium, 5 Low). 0 = off.</summary>
    public static int MaxBeads = 16;
    private const int Max = 16;          // WATER_BEAD_MAX
    private const float Range = 110f;    // further beads are left out

    public static readonly Color[] Colors =
    {
        new Color(1f, 0.3f, 0.22f), new Color(0.15f, 0.85f, 1f), new Color(1f, 0.72f, 0.12f),
        new Color(0.6f, 0.3f, 1f), new Color(0.3f, 1f, 0.5f)
    };

    private struct Bead { public Vector3 at; public float strength, reach, size, reveal, away; public Color color; }

    private sealed class Lake
    {
        public Transform owner;
        public Vector3[] tips;
        public float[] floors;
        public float seed;
        public int beads;
    }

    private sealed class Body
    {
        public Transform t;
        public MeshRenderer renderer;
        public CaveReveal.Light light;
        public float strength;
    }

    private static readonly List<Lake> lakes = new List<Lake>();
    private readonly List<Bead> found = new List<Bead>();
    private readonly Body[] bodies = new Body[Max];
    private readonly Vector4[] at = new Vector4[Max], tint = new Vector4[Max];
    private MaterialPropertyBlock block;
    private Material material;
    private static readonly Comparison<Bead> Nearest = (a, b) => a.away.CompareTo(b.away);
    private static readonly int AtId = Shader.PropertyToID("_WaterBead"), TintId = Shader.PropertyToID("_WaterBeadColor"),
        CountId = Shader.PropertyToID("_WaterBeadCount"), ColorId = Shader.PropertyToID("_Color");
    /// <summary>For tests: beads shown this frame, and the first one.</summary>
    public static int Shown { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { lakes.Clear(); MaxBeads = Max; Shown = 0; Shader.SetGlobalFloat(CountId, 0f); }

    /// <summary>Beads for a ceiling lake: its drip points, and the rock mask to find the floor under each.</summary>
    public static void AddLake(Transform owner, List<Vector3> tips, float radius, int mask)
    {
        if (tips.Count == 0) return;
        var floors = new float[tips.Count];
        for (int i = 0; i < floors.Length; i++)
            floors[i] = Physics.Raycast(tips[i] + Vector3.down * 0.2f, Vector3.down, out RaycastHit hit, 40f, mask, QueryTriggerInteraction.Ignore)
                ? hit.point.y + 0.15f : tips[i].y - 6f;
        // Placed by position, not by Random: the caves' own placement must not shift.
        float seed = Mathf.Abs(Mathf.Sin(owner.position.x * 12.9f + owner.position.z * 78.2f)) * 100f;
        lakes.Add(new Lake { owner = owner, tips = tips.ToArray(), floors = floors, seed = seed, beads = radius > 9.5f ? 3 : 2 });
        WaterSystem.Ensure();
    }

    private void Awake()
    {
        Shader shader = Shader.Find("Capstone/Cave/WaterBead");
        if (shader != null) material = new Material(shader) { name = "Water bead (runtime)" };
        block = new MaterialPropertyBlock();
        Mesh sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        for (int i = 0; i < Max; i++)
        {
            var go = new GameObject("Light bead");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = sphere;
            var b = new Body { t = go.transform, renderer = go.AddComponent<MeshRenderer>() };
            b.renderer.sharedMaterial = material;
            b.renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            b.renderer.receiveShadows = false;
            b.light = CaveReveal.Add(b.t, 3f, Color.white, () => b.strength);
            go.SetActive(false);
            bodies[i] = b;
        }
    }

    private void OnDestroy()
    {
        Shader.SetGlobalFloat(CountId, 0f);
        foreach (Body b in bodies) if (b != null) CaveReveal.Remove(b.light);
        if (material != null) Destroy(material);
    }

    // After the blobs moved this frame (WaterSystem.Update), before CaveReveal.LateUpdate.
    private void Update() => Refresh(Time.time);

    private void Refresh(float time)
    {
        found.Clear();
        Vector3 eye = GravityWell.ViewPoint;
        Camera view = Camera.main;
        if (view != null) eye = view.transform.position;
        int limit = Mathf.Min(MaxBeads, Max);
        if (limit > 0 && material != null)
        {
            Blobs(time, eye);
            Streams(time, eye);
            Lakes(time, eye);
            found.Sort(Nearest);
        }
        int n = Mathf.Min(limit, found.Count);
        Shown = n;
        for (int i = 0; i < Max; i++)
        {
            Body body = bodies[i];
            bool on = i < n;
            if (body.t.gameObject.activeSelf != on) body.t.gameObject.SetActive(on);
            if (!on) { at[i] = tint[i] = Vector4.zero; body.strength = 0f; continue; }
            Bead b = found[i];
            // The last of the nearest fade out, and so do the far ones: none pops when the order changes.
            float s = b.strength * Mathf.Clamp01((limit - i) / 4f) * Mathf.Clamp01((Range - b.away) / 20f);
            at[i] = new Vector4(b.at.x, b.at.y, b.at.z, b.reach);
            tint[i] = new Vector4(b.color.r * s, b.color.g * s, b.color.b * s, s);
            body.t.position = b.at;
            body.t.localScale = Vector3.one * (b.size * Mathf.Sqrt(s));
            body.renderer.enabled = b.size > 0.001f && s > 0.01f;
            block.SetColor(ColorId, b.color);
            body.renderer.SetPropertyBlock(block);
            body.light.radius = b.reveal;
            body.light.tint = Color.Lerp(Color.white, b.color, 0.75f);
            body.strength = b.reveal > 0.01f ? s : 0f;
        }
        Shader.SetGlobalVectorArray(AtId, at);
        Shader.SetGlobalVectorArray(TintId, tint);
        Shader.SetGlobalFloat(CountId, n);
    }

    private static float Rand(float x) => Mathf.Repeat(Mathf.Sin(x * 127.1f + 3.7f) * 43758.55f, 1f);
    private static Color ColorFor(float x) => Colors[Mathf.Min(Colors.Length - 1, (int)(Rand(x) * Colors.Length))];

    private void Add(Vector3 p, Vector3 eye, Color c, float strength, float reach, float size, float reveal)
    {
        float away = Vector3.Distance(p, eye);
        if (away > Range || strength <= 0.01f) return;
        found.Add(new Bead { at = p, color = c, strength = strength, reach = reach, size = size, reveal = reveal, away = away });
    }

    private void Blobs(float time, Vector3 eye)
    {
        for (int i = 0; i < GravityWell.All.Count; i++)
        {
            GravityWell w = GravityWell.All[i];
            if (w == null || Vector3.Distance(w.Centre, eye) - w.BoundRadius > Range) continue;
            int count = w.BoundRadius > 6f ? 2 : 1;
            float big = Mathf.Clamp(w.BoundRadius, 2f, 10f);
            for (int k = 0; k < count; k++)
            {
                float seed = i * 3.1f + k * 17.3f;
                Vector3 p = w.Wander(time * 0.12f + seed, seed);
                // Out of the water (between two far lobes) it dims.
                float s = Mathf.Clamp01((0.3f - w.Distance(p)) / 0.8f);
                bool under = p.y < -33f;
                // A bigger blob carries a stronger bead, or its glow would be lost in it.
                Add(p, eye, ColorFor(seed), s * Mathf.Lerp(1f, 1.9f, (big - 2f) / 8f), big * 1.6f, Mathf.Lerp(0.2f, 0.5f, (big - 2f) / 8f), under ? 7f : 0f);
            }
        }
    }

    private void Streams(float time, Vector3 eye)
    {
        for (int i = 0; i < WaterSystem.Volumes.Count; i++)
        {
            if (!(WaterSystem.Volumes[i] is WaterStream stream) || stream == null || stream.Metres < 1f) continue;
            float seed = i * 5.7f + 1.3f;
            float u = Mathf.Repeat(time * stream.Speed * 0.5f / stream.Metres + Rand(seed), 1f);
            Vector3 p = stream.PointAt(u);
            float s = Mathf.Clamp01(Mathf.Min(u, 1f - u) * stream.Metres / 1.5f);
            Add(p, eye, ColorFor(seed), s, 4.5f, 0.24f, p.y < -33f ? 5f : 0f);
        }
    }

    // Shares of a lake bead's round.
    private const float Period = 20f, Roam = 0.36f, Gather = 0.44f, Land = 0.52f;

    private void Lakes(float time, Vector3 eye)
    {
        for (int l = lakes.Count - 1; l >= 0; l--)
        {
            Lake lake = lakes[l];
            if (lake.owner == null) { lakes.RemoveAt(l); continue; }
            if (Vector3.Distance(lake.tips[0], eye) > Range + 30f) continue;
            for (int k = 0; k < lake.beads; k++)
            {
                float clock = time / Period + lake.seed + k / (float)lake.beads;
                int round = Mathf.FloorToInt(clock);
                float u = clock - round;
                int n = lake.tips.Length;
                int from = (int)(Rand(round - 1 + k * 7 + lake.seed) * n) % n, to = (int)(Rand(round + k * 7 + lake.seed) * n) % n;
                int next = to;   // it rises back to the tip the next round starts from
                Vector3 a = lake.tips[from], b = lake.tips[to];
                Color c = Colors[(l + k * 2) % Colors.Length];
                float drop = Mathf.Max(0.5f, b.y - lake.floors[to]);
                float landAt = Land;
                Vector3 p;
                if (u < Roam)
                {
                    // Along the water's underside, dipping to the tips at both ends.
                    float s = Mathf.SmoothStep(0f, 1f, u / Roam);
                    p = Vector3.Lerp(a, b, s) + Vector3.up * (0.35f * Mathf.Sin(s * Mathf.PI));
                }
                else if (u < Gather) p = b + Vector3.down * (0.12f * (u - Roam) / (Gather - Roam));
                else
                {
                    // Falls as a drop falls, capped so it always lands inside its share of the round.
                    float seconds = (u - Gather) * Period;
                    float fall = Mathf.Sqrt(2f * drop / 9.8f);
                    landAt = Gather + Mathf.Min(fall / Period, Land - Gather);
                    if (u < landAt) p = b + Vector3.down * (0.12f + (drop - 0.12f) * Mathf.Clamp01(seconds * seconds / Mathf.Max(0.01f, (landAt - Gather) * Period * (landAt - Gather) * Period)));
                    else
                    {
                        // Rests a moment, then floats up in a slow spiral.
                        float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - landAt - 0.06f) / (1f - landAt - 0.06f)));
                        float turn = s * 9f + lake.seed;
                        float wide = 0.7f * Mathf.Sin(s * Mathf.PI);
                        p = new Vector3(b.x + Mathf.Cos(turn) * wide, Mathf.Lerp(lake.floors[to], lake.tips[next].y, s), b.z + Mathf.Sin(turn) * wide);
                    }
                }
                Add(p, eye, c, 1f, 7f, 0.34f, 8f);
                // The wave of light where it landed: a light that opens quickly and dies away.
                float age = (u - landAt) * Period;
                if (age > 0f && age < 2.2f)
                    Add(new Vector3(b.x, lake.floors[to] + 0.4f, b.z), eye, c, Mathf.Pow(1f - age / 2.2f, 1.5f), 6f, 0f, 3f + age * 5.5f);
            }
        }
    }
}
