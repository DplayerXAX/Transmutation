using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Filter Moss: a low cushion of dark moss with glassy tips that grows at the edge of water. It only glows while sunlight
/// reaches it THROUGH water (a lake it lines, a gravity blob hanging over it, a fall in front of it): the light picks up
/// the water's tint, and more water on the way means a deeper, stronger glow. With no water between it and the sun
/// (the water drained, the blob drifted off, carried somewhere dry) it fades back to black. Lit patches carry a soft
/// unfogged halo and a small lamp, so they read as landmarks from far away. Under rock in the dark caves there is no halo
/// or lamp: the tips glow and uncover the ground round them like the other cave creatures (CaveReveal).
/// Carry it (RMB) to move a light: set it down under water somewhere else and that spot lights up.
/// Water is read through WaterSystem.Sample; the sun is the scene's main directional light.
/// </summary>
public sealed class FilterMoss : Creature
{
    [Header("Filter Moss")]
    [Tooltip("Radius of the cushion (metres).")]
    [SerializeField] private float size = 0.9f;
    [Tooltip("Furthest distance towards the sun searched for water (metres).")]
    [SerializeField] private float reach = 45f;
    [Tooltip("Metres of water on the way that give full glow.")]
    [SerializeField] private float fullWater = 4f;
    [Tooltip("Seconds between light checks.")]
    [SerializeField] private float checkInterval = 0.35f;
    [Tooltip("Lamps are only switched on within this distance of the camera; the halo shows from any distance.")]
    [SerializeField] private float lampRange = 140f;

    /// <summary>0..1, eased.</summary>
    public float Glow => glow;
    /// <summary>Metres of water the sunlight crossed at the last check.</summary>
    public float WaterOnPath { get; private set; }

    private static readonly List<FilterMoss> all = new List<FilterMoss>();
    public static IReadOnlyList<FilterMoss> All => all;

    private float glow, target, nextCheck;
    private Color tint = new Color(0.45f, 1f, 0.85f), shownTint;
    private Material tipMaterial, haloMaterial;
    private Light lamp;
    // Under rock it lights like the other cave creatures: small lit tips that uncover the ground (CaveReveal), no halo.
    private CaveReveal.Light reveal;
    private bool underground, roofed;
    private static readonly Color CaveTint = new Color(0.45f, 1f, 0.85f);
    private Transform halo;
    private static Mesh sphereMesh, quadMesh;
    private static Light sun;
    private static readonly int ColorId = Shader.PropertyToID("_Color"), GlowId = Shader.PropertyToID("_Glow"), SizeId = Shader.PropertyToID("_Size");

    public override bool IgnoreCarrySizeLimit => true;

    protected override void InitializeCreature()
    {
        SetCreatureName("Filter Moss");
        SetFoodAndDiet(FoodTag.None, FoodTag.None);
        var rb = GetComponent<Rigidbody>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        if (GetComponent<Collider>() == null)
        {
            var box = gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(size * 1.6f, size * 0.5f, size * 1.6f);
            box.center = Vector3.up * size * 0.2f;
        }
        Build();
        nextCheck = Time.time + Random.value * checkInterval;
        shownTint = tint;
    }

    protected override void OnEnable() { base.OnEnable(); if (!all.Contains(this)) all.Add(this); }
    protected override void OnDisable() { all.Remove(this); base.OnDisable(); }

    private void OnDestroy()
    {
        if (reveal != null) CaveReveal.Remove(reveal);
        if (halo != null) Destroy(halo.gameObject);
        if (tipMaterial != null) Destroy(tipMaterial);
        if (haloMaterial != null) Destroy(haloMaterial);
    }

    // ---------------- Look ----------------

    private void Build()
    {
        if (sphereMesh == null || quadMesh == null)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere); sphereMesh = s.GetComponent<MeshFilter>().sharedMesh; Destroy(s);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); quadMesh = q.GetComponent<MeshFilter>().sharedMesh; Destroy(q);
        }
        var random = new System.Random(GetInstanceID());
        float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());

        // Dark cushion: a few flattened lumps.
        var cushion = new List<CombineInstance>();
        for (int i = 0; i < 6; i++)
        {
            float a = R(0f, Mathf.PI * 2f), d = R(0f, size * 0.6f);
            Vector3 at = new Vector3(Mathf.Cos(a) * d, size * 0.05f, Mathf.Sin(a) * d);
            Vector3 scale = new Vector3(R(0.7f, 1.1f), R(0.22f, 0.38f), R(0.7f, 1.1f)) * size;
            cushion.Add(new CombineInstance { mesh = sphereMesh, transform = Matrix4x4.TRS(at, Quaternion.Euler(0f, R(0f, 360f), 0f), scale) });
        }
        // Glassy tips: small beads on short stalks all over the cushion.
        var tips = new List<CombineInstance>();
        for (int i = 0; i < 34; i++)
        {
            float a = R(0f, Mathf.PI * 2f), d = Mathf.Sqrt(R(0f, 1f)) * size * 0.9f;
            float h = size * (0.18f + 0.14f * (1f - d / size)) + R(0f, 0.05f);
            Vector3 at = new Vector3(Mathf.Cos(a) * d, h, Mathf.Sin(a) * d);
            tips.Add(new CombineInstance { mesh = sphereMesh, transform = Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * R(0.05f, 0.11f)) });
        }
        Part("Cushion", cushion, Ink());
        Shader glowShader = Shader.Find("Capstone/Cave/Glow");
        tipMaterial = new Material(glowShader != null ? glowShader : Shader.Find("Universal Render Pipeline/Unlit")) { name = "Filter Moss tips" };
        tipMaterial.SetFloat("_Core", 0.9f); tipMaterial.SetFloat("_Rim", 1.2f);
        Part("Tips", tips, tipMaterial);

        Shader haloShader = Shader.Find("Capstone/Cave/GlowHalo");
        if (haloShader != null)
        {
            // Outside the creature so the carry size and colliders only see the cushion.
            halo = new GameObject("Filter Moss halo").transform;
            halo.gameObject.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            haloMaterial = new Material(haloShader) { name = "Filter Moss halo" };
            haloMaterial.SetFloat(SizeId, size * 7f);
            var r = halo.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = haloMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        lamp = new GameObject("Filter Moss lamp").AddComponent<Light>();
        lamp.transform.SetParent(transform, false);
        lamp.transform.localPosition = Vector3.up * size * 0.8f;
        lamp.type = LightType.Point;
        lamp.shadows = LightShadows.None;
        lamp.enabled = false;
        reveal = CaveReveal.Add(lamp.transform, size * 3.4f, CaveTint, () => underground ? glow * 0.8f : 0f);
        Apply();
    }

    private void Part(string name, List<CombineInstance> parts, Material material)
    {
        var mesh = new Mesh { name = "Filter Moss " + name };
        mesh.CombineMeshes(parts.ToArray(), true, true);
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static Material inkMaterial;
    private static Material Ink()
    {
        if (inkMaterial != null) return inkMaterial;
        inkMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Filter Moss cushion" };
        inkMaterial.SetColor("_BaseColor", new Color(0.035f, 0.045f, 0.04f));
        inkMaterial.SetFloat("_Smoothness", 0.25f);
        return inkMaterial;
    }

    // ---------------- Light through water ----------------

    protected override void TickCreature(float deltaTime)
    {
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + checkInterval;
            target = Measure();
        }
        float rate = target > glow ? 0.9f : 0.45f;
        glow = Mathf.MoveTowards(glow, target, deltaTime * rate);
        shownTint = Color.Lerp(shownTint, tint, deltaTime * 2f);
        Apply();
    }

    /// <summary>How much sunlight reaches the moss through water (0..1); also picks the water's tint.</summary>
    private float Measure()
    {
        Vector3 from = transform.position + transform.up * size * 0.3f;
        roofed = DarkTunnelShape.Darkness(from) > 0.3f && UnderRock(from);
        Vector3 toSun = SunDirection();
        float day = Mathf.Clamp01(toSun.y * 3f + 0.25f);
        // Rock between the moss and the sun stops the light, unless the water is on this side of the rock.
        float open = reach;
        if (Physics.Raycast(from + toSun * 0.2f, toSun, out RaycastHit hit, reach, 1 << 7, QueryTriggerInteraction.Ignore)) open = hit.distance;
        float water = 0f;
        Color found = tint;
        const float step = 0.6f;
        for (float d = 0f; d < open; d += step)
        {
            WaterSample s = WaterSystem.Sample(from + toSun * d);
            if (!s.inside) continue;
            water += step;
            if (s.Body != null) found = s.Body.tintColor;
            // Deep water: no need to look further.
            if (water >= fullWater) break;
        }
        // At the water line the cushion is wet and catches the light the surface throws (half glow at most).
        WaterSample edge = WaterSystem.Sample(from, 3f);
        if (edge.inside)
        {
            water = Mathf.Max(water, fullWater * 0.5f);
            if (edge.Body != null) found = edge.Body.tintColor;
        }
        WaterOnPath = water;
        if (water <= 0f) return 0f;
        tint = Color.Lerp(found, new Color(0.35f, 1f, 0.8f), 0.35f);
        return Mathf.Clamp01(water / fullWater) * Mathf.Lerp(0.35f, 1f, day);
    }

    // Straight up alone is not enough: under a shaft (the reverse fall's) that ray reaches the sky.
    private static bool UnderRock(Vector3 from)
    {
        int hits = 0;
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            if (Physics.Raycast(from + Vector3.up * 0.3f, new Vector3(Mathf.Cos(a) * 0.6f, 1f, Mathf.Sin(a) * 0.6f).normalized, 60f, 1 << 7, QueryTriggerInteraction.Ignore)) hits++;
        }
        return hits >= 3;
    }

    private static Vector3 SunDirection()
    {
        if (sun == null || !sun.isActiveAndEnabled)
        {
            sun = RenderSettings.sun;
            if (sun == null)
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.isActiveAndEnabled) { sun = l; break; }
        }
        return sun != null ? -sun.transform.forward : Vector3.up;
    }

    private void Apply()
    {
        // In the dark view of the caves never a halo, whatever is overhead.
        underground = roofed || DarkTunnels.Darkness > 0.1f;
        Color c = shownTint;
        if (tipMaterial != null) { tipMaterial.SetColor(ColorId, c * (0.03f + glow * (underground ? 1.1f : 3.2f))); tipMaterial.SetFloat(GlowId, 1f); }
        if (halo != null)
        {
            halo.position = transform.position + Vector3.up * size * 0.6f;
            halo.gameObject.SetActive(glow > 0.03f && !underground);
            haloMaterial.SetColor(ColorId, c);
            haloMaterial.SetFloat(GlowId, glow * 1.6f);
        }
        if (lamp != null)
        {
            Camera cam = Camera.main;
            bool near = cam == null || (cam.transform.position - transform.position).sqrMagnitude < lampRange * lampRange;
            lamp.enabled = glow > 0.1f && near && !underground;
            lamp.color = c;
            lamp.intensity = glow * 2.4f;
            lamp.range = 5f + glow * 9f;
        }
    }
}
