using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// moves the water and the beads of light, and sends them to every shader as globals
// everything is a function of time, so the film loops and also shows in the editor without play
// keys: 1 water lines, 2 waves, 3 mirror, 4 toon / clear water, 5 old look
// in free look hold the left mouse button to pull the beads in front of you
[ExecuteAlways]
[DefaultExecutionOrder(1000)]
public class WaterDirector : MonoBehaviour
{
    public const float Period = 20f;
    const int Beads = 5;
    const int Waves = 10;
    const int MaxCaps = 96;
    const int LensSize = 256;

    // a bead's fall from the lake, in shares of the period
    const float Fall0 = 0.74f;
    const float Fall1 = 0.80f;

    public float lakeY = 11f;
    public float floorY = 0.3f;

    // 0 = the waves are only light, 1 = they also move the water
    [Range(0f, 1.5f)] public float waveRelief = 1f;

    // rings painted from one viewpoint instead of lying on the sand
    public bool anamorphicRings = false;
    // keep that viewpoint in one place, where the film camera is at ringEyeTime
    public bool ringEyePinned = false;
    public float ringEyeTime = 7.5f;
    // seconds the viewpoint trails behind the camera
    [Min(0f)] public float ringEyeTrail = 0.4f;

    // a fine mesh on the floor that the rock shader raises into ridges
    public bool sandRidges = true;

    public Transform[] beadBodies = new Transform[0];
    public Material lensMaterial;
    public Color[] beadColors = new Color[0];

    // set by the recorder to render frame by frame
    public static float? FixedTime;
    public bool FreeLook { get; set; }

    Vector4[] caps = new Vector4[MaxCaps * 2];
    Vector4[] groups = new Vector4[16];
    Vector4[] ranges = new Vector4[16];
    Vector4[] bead = new Vector4[Beads];
    Vector4[] beadTint = new Vector4[Beads];
    Vector4[] wave = new Vector4[Waves];
    Vector4[] waveTint = new Vector4[Waves];
    Vector4[] ringCentre = new Vector4[Beads];
    Vector3[] pulled = new Vector3[Beads];
    float[] pull = new float[Beads];
    int capCount;
    int groupCount;

    GraphicsBuffer buffer;
    MaterialPropertyBlock block;
    RenderTexture lens;
    GameObject sand;

    bool contours = true;
    bool waves = true;
    bool mirror = true;
    float toon = 1f;
    float toonTarget = 1f;
    // 1 = the water moves the rock lines, 0 = the old look where it draws its own
    float knead = 1f;
    float kneadTarget = 1f;

    Vector3 followEye;
    bool following;

    static readonly Vector3 BlobA = new Vector3(-6f, 2.9f, 3f);
    static readonly Vector3 BlobB = new Vector3(5.5f, 4.6f, 4.5f);
    static readonly Vector3 BlobC = new Vector3(1.5f, 7f, -4.5f);

    Vector3 LakeIn
    {
        get { return new Vector3(-0.5f, lakeY, -0.5f); }
    }

    Vector3 LakeOut
    {
        get { return new Vector3(-5.5f, lakeY, -2.5f); }
    }

    Vector3 Ground
    {
        get { return new Vector3(-5.5f, floorY, -2.5f); }
    }

    void OnEnable()
    {
        buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, MaxCaps * 2, 16);
        lens = new RenderTexture(LensSize * Beads, LensSize, 0, RenderTextureFormat.RHalf);
        lens.name = "water maps";
        lens.wrapMode = TextureWrapMode.Clamp;
    }

    void OnDisable()
    {
        ClearSand();

        if (buffer != null) buffer.Release();
        buffer = null;

        if (lens != null)
        {
            lens.Release();
            DestroyImmediate(lens);
        }

        Shader.SetGlobalFloat("_groupCount", 0f);
        Shader.SetGlobalFloat("_waveRelief", 0f);
        Shader.SetGlobalVector("_ringEye", Vector4.zero);
    }

    void Update()
    {
        if (Application.isPlaying) Keys();
        LaySand();
        At(FixedTime.HasValue ? FixedTime.Value : Time.time);
    }

    // the sand mesh is its own hidden object next to the cave, with the cave's material
    // nothing of it is saved in the scene
    void LaySand()
    {
        if ((sand != null) == sandRidges) return;
        if (sand != null)
        {
            ClearSand();
            return;
        }

        Transform cave = transform.parent != null ? transform.parent.Find("Cave") : null;
        MeshRenderer rock = cave != null ? cave.GetComponent<MeshRenderer>() : null;
        if (rock == null) return;

        sand = new GameObject("sand ridges");
        sand.hideFlags = HideFlags.HideAndDontSave;
        sand.layer = cave.gameObject.layer;
        sand.transform.SetPositionAndRotation(cave.position, cave.rotation);
        sand.AddComponent<MeshFilter>().sharedMesh = SandBed.MakeMesh();

        MeshRenderer sandRenderer = sand.AddComponent<MeshRenderer>();
        sandRenderer.sharedMaterial = rock.sharedMaterial;
        sandRenderer.shadowCastingMode = ShadowCastingMode.Off;
        sandRenderer.receiveShadows = false;
    }

    void ClearSand()
    {
        if (sand == null) return;

        MeshFilter filter = sand.GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null) DestroyImmediate(filter.sharedMesh);
        DestroyImmediate(sand);
        sand = null;
    }

    void Keys()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null) return;

        if (keys.digit1Key.wasPressedThisFrame) contours = !contours;
        if (keys.digit2Key.wasPressedThisFrame) waves = !waves;
        if (keys.digit3Key.wasPressedThisFrame) mirror = !mirror;
        if (keys.digit4Key.wasPressedThisFrame) toonTarget = 1f - toonTarget;
        if (keys.digit5Key.wasPressedThisFrame) kneadTarget = 1f - kneadTarget;
        toon = Mathf.MoveTowards(toon, toonTarget, Time.deltaTime);
        knead = Mathf.MoveTowards(knead, kneadTarget, Time.deltaTime * 0.7f);

        // conducting: the beads circle a point in front of the camera
        bool conduct = FreeLook && Mouse.current != null && Mouse.current.leftButton.isPressed && Camera.main != null;
        for (int i = 0; i < Beads; i++)
        {
            pull[i] = Mathf.MoveTowards(pull[i], conduct ? 1f : 0f, Time.deltaTime * 0.8f);
            if (!conduct) continue;

            Transform cam = Camera.main.transform;
            float angle = Time.time * 0.9f + i * Mathf.PI * 0.4f;
            Vector3 goal = cam.position + cam.forward * 6f + (cam.right * Mathf.Cos(angle) + cam.up * Mathf.Sin(angle)) * 0.9f;
            goal.y = Mathf.Min(goal.y, lakeY - 0.5f);

            if (pull[i] < 0.05f) pulled[i] = goal;
            else pulled[i] = Vector3.Lerp(pulled[i], goal, 1f - Mathf.Exp(-4f * Time.deltaTime));
        }
    }

    // puts the whole scene at this second of the film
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
        Shader.SetGlobalFloat("_waterTime", time);
        Shader.SetGlobalFloat("_knead", knead);
        Shader.SetGlobalFloat("_waveRelief", waveRelief * knead);

        // the middle of each set of rings is the floor under a bead
        for (int i = 0; i < Beads; i++) ringCentre[i] = new Vector4(bead[i].x, floorY, bead[i].z, 0f);
        Vector3 ringEye = RingEye(time);
        Shader.SetGlobalVectorArray("_ringCentres", ringCentre);
        Shader.SetGlobalVector("_ringEye", new Vector4(ringEye.x, ringEye.y, ringEye.z, anamorphicRings ? 1f : 0f));

        if (lensMaterial != null && contours) Graphics.Blit(null, lens, lensMaterial);
        Shader.SetGlobalTexture("_waterMaps", lens);
    }

    // where the anamorphic rings are seen from
    Vector3 RingEye(float time)
    {
        Camera view = Camera.main;
        if (ringEyePinned || view == null)
        {
            following = false;
            return FilmCamera.EyeAt(ringEyeTime);
        }

        Vector3 eye = view.transform.position;
        if (FixedTime.HasValue || !Application.isPlaying)
        {
            // frame by frame: on the film path the trail is the path a little earlier
            following = false;
            bool onPath = (eye - FilmCamera.EyeAt(time)).sqrMagnitude < 0.0004f;
            return onPath ? FilmCamera.EyeAt(time - ringEyeTrail) : eye;
        }

        if (following && ringEyeTrail > 0f) followEye = Vector3.Lerp(followEye, eye, 1f - Mathf.Exp(-Time.deltaTime / ringEyeTrail));
        else followEye = eye;
        following = true;
        return followEye;
    }

    // water

    void BuildWater(float t)
    {
        capCount = 0;
        groupCount = 0;

        Blob(BlobA, t, 0f, 1.25f);
        Blob(BlobB, t, 2f, 1.0f);
        Blob(BlobC, t, 4f, 1.15f);

        // three streams, each cut into two groups of four capsules
        for (int k = 0; k < 3; k++)
        {
            Vector3 last = Stream(k, 0f, t);
            for (int part = 0; part < 2; part++)
            {
                int first = capCount;
                for (int j = 1; j <= 4; j++)
                {
                    float u0 = (part * 4 + j - 1) / 8f;
                    float u1 = (part * 4 + j) / 8f;
                    Vector3 p = Stream(k, u1, t);
                    Cap(last, Thickness(k, u0, t), p, Thickness(k, u1, t));
                    last = p;
                }
                Group(first);
            }
        }

        // drops fall with the beads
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

    void Blob(Vector3 centre, float t, float seed, float size)
    {
        int first = capCount;
        for (int i = 0; i < 4; i++)
        {
            float a = i * 2.4f + seed;
            Vector3 off = Vector3.zero;
            if (i != 0) off = new Vector3(Mathf.Cos(a), Mathf.Sin(a * 1.7f) * 0.6f, Mathf.Sin(a)) * (size * 0.85f);
            off += new Vector3(Mathf.Sin(Loop(t, 3, a)), Mathf.Sin(Loop(t, 2, a * 2f)), Mathf.Cos(Loop(t, 4, a))) * (0.16f * size);

            Vector3 p = centre + off;
            float r = size * (i == 0 ? 1f : 0.62f) * (1f + 0.05f * Mathf.Sin(Loop(t, 5, a)));
            Cap(p, r, p, r);
        }
        Group(first);
    }

    // an angle that comes round a whole number of times in one period, so the film loops
    static float Loop(float t, int turns, float offset)
    {
        return t * turns * Mathf.PI * 2f / Period + offset;
    }

    Vector3 Stream(int k, float u, float t)
    {
        Vector3 a = k == 0 ? BlobA : k == 1 ? BlobB : BlobC;
        Vector3 b = k == 0 ? BlobB : k == 1 ? BlobC : LakeIn;
        Vector3 bow = k == 0 ? new Vector3(0f, -3.2f, 3.5f) : k == 1 ? new Vector3(4.5f, 1f, -1.5f) : new Vector3(-2.2f, -0.2f, -1.6f);

        Vector3 p = Vector3.Lerp(a, b, u) + bow * (4f * u * (1f - u) * 0.6f);
        float sway = Mathf.Sin(u * Mathf.PI) * 0.45f;
        p += new Vector3(Mathf.Sin(u * 9f - Loop(t, 8, k)), Mathf.Cos(u * 7f - Loop(t, 6, k)), Mathf.Sin(u * 8f - Loop(t, 7, k * 2f))) * sway;
        p.y = Mathf.Max(p.y, floorY + 0.7f);
        return p;
    }

    static float Thickness(int k, float u, float t)
    {
        float r = 0.24f + 0.07f * Mathf.Sin(u * 14f - Loop(t, 16, k));
        return k == 2 ? r + 0.75f * Mathf.Pow(u, 6f) : r;
    }

    void Cap(Vector3 a, float ra, Vector3 b, float rb)
    {
        if (capCount >= MaxCaps) return;

        caps[capCount * 2] = new Vector4(a.x, a.y, a.z, ra);
        caps[capCount * 2 + 1] = new Vector4(b.x, b.y, b.z, rb);
        capCount++;
    }

    // a sphere round the capsules added since first, rays that miss it skip them
    void Group(int first)
    {
        if (groupCount >= groups.Length) return;

        Vector3 lo = Vector3.one * 1e4f;
        Vector3 hi = -lo;
        for (int i = first * 2; i < capCount * 2; i++)
        {
            lo = Vector3.Min(lo, caps[i]);
            hi = Vector3.Max(hi, caps[i]);
        }

        Vector3 c = (lo + hi) * 0.5f;
        float r = 0f;
        for (int i = first * 2; i < capCount * 2; i++) r = Mathf.Max(r, Vector3.Distance(c, caps[i]) + caps[i].w);

        groups[groupCount] = new Vector4(c.x, c.y, c.z, r);
        ranges[groupCount] = new Vector4(first, capCount - first, 0f, 0f);
        groupCount++;
    }

    // light

    static float Phase(int i, float t)
    {
        return Mathf.Repeat(t / Period + i / (float)Beads, 1f);
    }

    Vector3 FallPoint(float u)
    {
        return Vector3.Lerp(LakeOut, Ground + Vector3.up * 0.3f, u * u);
    }

    // the same path for anything that travels with the water
    public Vector3 PathPoint(float s, float time)
    {
        return BeadPoint(s, time);
    }

    // where a bead is, s = how far it is through its round (0 to 1)
    Vector3 BeadPoint(float s, float t)
    {
        if (s < 0.06f) return BlobA;
        if (s < 0.26f) return Stream(0, Mathf.SmoothStep(0f, 1f, (s - 0.06f) / 0.2f), t);
        if (s < 0.31f) return BlobB;
        if (s < 0.48f) return Stream(1, Mathf.SmoothStep(0f, 1f, (s - 0.31f) / 0.17f), t);
        if (s < 0.53f) return BlobC;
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

        // rests where it landed, then drifts back up into the first blob
        float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, s));
        return Vector3.Lerp(Ground + Vector3.up * 0.3f, BlobA, back) + Vector3.up * (Mathf.Sin(back * Mathf.PI) * 1.2f);
    }

    void BuildLight(float t)
    {
        if (block == null) block = new MaterialPropertyBlock();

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

            // a wave where the bead reaches the lake and one where it lands
            Wave(i * 2, LakeIn, (s - 0.64f) * Period, c, 1f);
            Wave(i * 2 + 1, Ground, (s - Fall1) * Period, c, 0.7f);
        }
    }

    void Wave(int i, Vector3 at, float age, Color c, float strength)
    {
        if (age < 0f) age += Period;

        wave[i] = new Vector4(at.x, at.y, at.z, age * 6f);
        float fade = Mathf.Clamp01(1f - age / 4.5f);
        waveTint[i] = new Vector4(c.r, c.g, c.b, fade * fade * strength);
    }
}
