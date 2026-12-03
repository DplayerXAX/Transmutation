using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Runs the shader showcase: moves the water and the beads of light, and hands them to every material as globals.
/// Everything is a function of time (At), so the film loops and can be previewed in the editor without Play.
/// Keys (Play): 1 projected lines, 2 waves, 3 mirror, 4 toon/clear water, hold LMB (free look) to conduct the beads.
/// </summary>
[ExecuteAlways]
[DefaultExecutionOrder(1000)]
public sealed class ShowcaseDirector : MonoBehaviour
{
    public const float Period = 20f;
    private const int Beads = 5, Waves = 10, MaxCaps = 96;

    public float lakeY = 11f;
    public float floorY = 0.3f;
    public Transform[] beadBodies = new Transform[0];
    public Material lensMaterial;
    public Color[] beadColors = new Color[0];

    private readonly Vector4[] caps = new Vector4[MaxCaps * 2];
    private readonly Vector4[] groups = new Vector4[16], ranges = new Vector4[16];
    private readonly Vector4[] bead = new Vector4[Beads], beadTint = new Vector4[Beads];
    private readonly Vector4[] wave = new Vector4[Waves], waveTint = new Vector4[Waves];
    private readonly Vector3[] pulled = new Vector3[Beads];
    private readonly float[] pull = new float[Beads];
    private GraphicsBuffer buffer;
    private MaterialPropertyBlock block;
    private RenderTexture lens;
    private int capCount, groupCount;
    private bool contours = true, waves = true, mirror = true;
    private float toon = 1f, toonTarget = 1f;

    /// <summary>Set by the recorder to drive the film frame by frame.</summary>
    public static float? FixedTime;
    public bool FreeLook { get; set; }

    private static readonly Vector3 A = new Vector3(-6f, 2.9f, 3f), B = new Vector3(5.5f, 4.6f, 4.5f), C = new Vector3(1.5f, 7f, -4.5f);
    private Vector3 LakeIn => new Vector3(-0.5f, lakeY, -0.5f);
    private Vector3 LakeOut => new Vector3(-5.5f, lakeY, -2.5f);
    private Vector3 Ground => new Vector3(-5.5f, floorY, -2.5f);

    private const int LensSize = 256;

    private void OnEnable()
    {
        buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, MaxCaps * 2, 16);
        lens = new RenderTexture(LensSize * Beads, LensSize, 0, RenderTextureFormat.RHalf) { name = "Showcase lens", wrapMode = TextureWrapMode.Clamp };
    }

    private void OnDisable()
    {
        buffer?.Release();
        buffer = null;
        if (lens != null) { lens.Release(); DestroyImmediate(lens); }
        Shader.SetGlobalFloat("_groupCount", 0f);
    }

    private void Update()
    {
        if (Application.isPlaying) Keys();
        At(FixedTime ?? Time.time);
    }

    private void Keys()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return;
        if (k.digit1Key.wasPressedThisFrame) contours = !contours;
        if (k.digit2Key.wasPressedThisFrame) waves = !waves;
        if (k.digit3Key.wasPressedThisFrame) mirror = !mirror;
        if (k.digit4Key.wasPressedThisFrame) toonTarget = 1f - toonTarget;
        toon = Mathf.MoveTowards(toon, toonTarget, Time.deltaTime);
        bool conduct = FreeLook && Mouse.current != null && Mouse.current.leftButton.isPressed && Camera.main != null;
        for (int i = 0; i < Beads; i++)
        {
            pull[i] = Mathf.MoveTowards(pull[i], conduct ? 1f : 0f, Time.deltaTime * 0.8f);
            if (!conduct) continue;
            Transform c = Camera.main.transform;
            float a = Time.time * 0.9f + i * Mathf.PI * 0.4f;
            Vector3 goal = c.position + c.forward * 6f + (c.right * Mathf.Cos(a) + c.up * Mathf.Sin(a)) * 0.9f;
            goal.y = Mathf.Min(goal.y, lakeY - 0.5f);
            pulled[i] = pull[i] < 0.05f ? goal : Vector3.Lerp(pulled[i], goal, 1f - Mathf.Exp(-4f * Time.deltaTime));
        }
    }

    /// <summary>Puts the whole scene at a moment of the film.</summary>
    public void At(float time)
    {
        if (buffer == null) return;
        BuildWater(time);
        BuildLight(time);
        buffer.SetData(caps);
        Shader.SetGlobalBuffer("_capsules", buffer);
        Shader.SetGlobalVectorArray("_groupSphere", groups);
        Shader.SetGlobalVectorArray("_groupRange", ranges);
        Shader.SetGlobalFloat("_groupCount", groupCount);
        Shader.SetGlobalVectorArray("_beads", bead);
        Shader.SetGlobalVectorArray("_beadColors", beadTint);
        Shader.SetGlobalVectorArray("_waves", wave);
        Shader.SetGlobalVectorArray("_waveColors", waveTint);
        Shader.SetGlobalVector("_show", new Vector4(contours ? 1 : 0, waves ? 1 : 0, mirror ? 1 : 0, toon));
        Shader.SetGlobalFloat("_showTime", time);
        if (lensMaterial != null && contours) Graphics.Blit(null, lens, lensMaterial);
        Shader.SetGlobalTexture("_waterMaps", lens);
    }

    // ---------------- Water ----------------

    private void BuildWater(float t)
    {
        capCount = groupCount = 0;
        Blob(A, t, 0f, 1.25f);
        Blob(B, t, 2f, 1.0f);
        Blob(C, t, 4f, 1.15f);
        for (int k = 0; k < 3; k++)
        {
            Vector3 last = Stream(k, 0f, t);
            for (int part = 0; part < 2; part++)
            {
                int first = capCount;
                for (int j = 1; j <= 4; j++)
                {
                    float u0 = (part * 4 + j - 1) / 8f, u1 = (part * 4 + j) / 8f;
                    Vector3 p = Stream(k, u1, t);
                    Cap(last, Thickness(k, u0, t), p, Thickness(k, u1, t));
                    last = p;
                }
                Group(first);
            }
        }
        // Drops fall with the beads.
        for (int i = 0; i < Beads; i++)
        {
            float s = Phase(i, t);
            if (s < Fall0 || s > Fall1) continue;
            float u = (s - Fall0) / (Fall1 - Fall0);
            Vector3 p = FallPoint(u);
            int first = capCount;
            Cap(p, 0.34f, p + Vector3.up * (0.25f + 1.1f * u), 0.06f);
            Group(first);
        }
    }

    private void Blob(Vector3 centre, float t, float seed, float size)
    {
        int first = capCount;
        for (int i = 0; i < 4; i++)
        {
            float a = i * 2.4f + seed;
            Vector3 off = i == 0 ? Vector3.zero : new Vector3(Mathf.Cos(a), Mathf.Sin(a * 1.7f) * 0.6f, Mathf.Sin(a)) * (size * 0.85f);
            off += new Vector3(Mathf.Sin(Loop(t, 3, a)), Mathf.Sin(Loop(t, 2, a * 2f)), Mathf.Cos(Loop(t, 4, a))) * (0.16f * size);
            Vector3 p = centre + off;
            float r = size * (i == 0 ? 1f : 0.62f) * (1f + 0.05f * Mathf.Sin(Loop(t, 5, a)));
            Cap(p, r, p, r);
        }
        Group(first);
    }

    // An angle that comes round a whole number of times in one period, so the film loops.
    private static float Loop(float t, int turns, float offset) => t * turns * Mathf.PI * 2f / Period + offset;

    private Vector3 Stream(int k, float u, float t)
    {
        Vector3 a = k == 0 ? A : k == 1 ? B : C, b = k == 0 ? B : k == 1 ? C : LakeIn;
        Vector3 bow = k == 0 ? new Vector3(0f, -3.2f, 3.5f) : k == 1 ? new Vector3(4.5f, 1f, -1.5f) : new Vector3(-2.2f, -0.2f, -1.6f);
        Vector3 p = Vector3.Lerp(a, b, u) + bow * (4f * u * (1f - u) * 0.6f);
        float sway = Mathf.Sin(u * Mathf.PI) * 0.45f;
        p += new Vector3(Mathf.Sin(u * 9f - Loop(t, 8, k)), Mathf.Cos(u * 7f - Loop(t, 6, k)), Mathf.Sin(u * 8f - Loop(t, 7, k * 2f))) * sway;
        p.y = Mathf.Max(p.y, floorY + 0.7f);
        return p;
    }

    private static float Thickness(int k, float u, float t)
    {
        float r = 0.24f + 0.07f * Mathf.Sin(u * 14f - Loop(t, 16, k));
        return k == 2 ? r + 0.75f * Mathf.Pow(u, 6f) : r;
    }

    private void Cap(Vector3 a, float ra, Vector3 b, float rb)
    {
        if (capCount >= MaxCaps) return;
        caps[capCount * 2] = new Vector4(a.x, a.y, a.z, ra);
        caps[capCount * 2 + 1] = new Vector4(b.x, b.y, b.z, rb);
        capCount++;
    }

    private void Group(int first)
    {
        if (groupCount >= groups.Length) return;
        Vector3 lo = Vector3.one * 1e4f, hi = -lo;
        for (int i = first * 2; i < capCount * 2; i++) { lo = Vector3.Min(lo, caps[i]); hi = Vector3.Max(hi, caps[i]); }
        Vector3 c = (lo + hi) * 0.5f;
        float r = 0f;
        for (int i = first * 2; i < capCount * 2; i++) r = Mathf.Max(r, Vector3.Distance(c, caps[i]) + caps[i].w);
        groups[groupCount] = new Vector4(c.x, c.y, c.z, r);
        ranges[groupCount++] = new Vector4(first, capCount - first, 0f, 0f);
    }

    // ---------------- Light ----------------

    // Parts of a bead's round, in shares of the period.
    private const float Fall0 = 0.74f, Fall1 = 0.80f;

    private static float Phase(int i, float t) => Mathf.Repeat(t / Period + i / (float)Beads, 1f);

    private Vector3 FallPoint(float u) => Vector3.Lerp(LakeOut, Ground + Vector3.up * 0.3f, u * u);

    private Vector3 BeadPoint(float s, float t)
    {
        if (s < 0.06f) return A;
        if (s < 0.26f) return Stream(0, Mathf.SmoothStep(0f, 1f, (s - 0.06f) / 0.2f), t);
        if (s < 0.31f) return B;
        if (s < 0.48f) return Stream(1, Mathf.SmoothStep(0f, 1f, (s - 0.31f) / 0.17f), t);
        if (s < 0.53f) return C;
        if (s < 0.64f)
        {
            float u = Mathf.Pow((s - 0.53f) / 0.11f, 1.4f);
            return Stream(2, u, t) - Vector3.up * (0.25f * u);
        }
        if (s < Fall0)
        {
            float u = Mathf.SmoothStep(0f, 1f, (s - 0.64f) / (Fall0 - 0.64f));
            return Vector3.Lerp(LakeIn, LakeOut, u) + new Vector3(0f, -0.25f, Mathf.Sin(u * Mathf.PI) * 2.5f);
        }
        if (s < Fall1) return Vector3.Max(FallPoint((s - Fall0) / (Fall1 - Fall0)) - Vector3.up * 0.25f, Ground + Vector3.up * 0.3f);
        // Rests where it landed, then drifts back up into the first blob.
        float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, s));
        return Vector3.Lerp(Ground + Vector3.up * 0.3f, A, back) + Vector3.up * (Mathf.Sin(back * Mathf.PI) * 1.2f);
    }

    private void BuildLight(float t)
    {
        block ??= new MaterialPropertyBlock();
        for (int i = 0; i < Beads; i++)
        {
            float s = Phase(i, t);
            Vector3 p = BeadPoint(s, t);
            if (pull[i] > 0f) p = Vector3.Lerp(p, pulled[i], Mathf.SmoothStep(0f, 1f, pull[i]));
            Color c = i < beadColors.Length ? beadColors[i] : Color.white;
            bead[i] = p;
            beadTint[i] = new Vector4(c.r, c.g, c.b, 1f);
            if (i < beadBodies.Length && beadBodies[i] != null)
            {
                beadBodies[i].position = p;
                block.SetColor("_Color", c);
                beadBodies[i].GetComponent<Renderer>().SetPropertyBlock(block);
            }
            Wave(i * 2, LakeIn, (s - 0.64f) * Period, c, 1f);
            Wave(i * 2 + 1, Ground, (s - Fall1) * Period, c, 0.7f);
        }
    }

    private void Wave(int i, Vector3 at, float age, Color c, float strength)
    {
        if (age < 0f) age += Period;
        wave[i] = new Vector4(at.x, at.y, at.z, age * 6f);
        float fade = Mathf.Clamp01(1f - age / 4.5f);
        waveTint[i] = new Vector4(c.r, c.g, c.b, fade * fade * strength);
    }
}
