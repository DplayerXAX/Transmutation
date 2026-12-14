using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Warm air rising out of a deep canyon.
///   - Steam: slow, wide puffs seep up from the floor along the whole canyon, swell as they rise and hang about
///     the rim, so looking down from the plateau the floor is half hidden.
///   - Updraft: only straight above a geothermal vent. A fire bubble that drifts into a vent's column is carried
///     up and out of the canyon, then drifts over the plateau and comes down there; elsewhere bubbles float as
///     usual and stay in the canyon.
/// Built by FlameCanyonSetup, which gives it the seep points along the canyon floor.
/// </summary>
[DisallowMultipleComponent]
public sealed class CanyonSteam : MonoBehaviour
{
    [Header("Canyon")]
    [Tooltip("World points on the canyon floor that steam seeps up from.")]
    [SerializeField] private List<Vector3> seeps = new List<Vector3>();
    [Tooltip("World height of the canyon rim.")]
    [SerializeField] private float rimHeight = 42f;
    [Tooltip("World height of the canyon floor. Fire bubbles stop rising at a fixed world height meant for a floor at y = 0; " +
             "bubbles born in this canyon have it moved by this much, so a canyon set lower in a bigger map behaves the same.")]
    [SerializeField] private float floorHeight = 0f;

    [Header("Steam")]
    [Tooltip("Puffs per second from each seep.")]
    [Min(0f)] [SerializeField] private float puffsPerSecond = 0.9f;
    [Tooltip("Width of a seep (the canyon floor is narrow; keep it under the floor's half width).")]
    [Min(0.1f)] [SerializeField] private float seepRadius = 2.2f;
    [Tooltip("Size of a puff when it leaves the floor and when it reaches the rim.")]
    [SerializeField] private Vector2 puffSize = new Vector2(3f, 11f);
    [Tooltip("Strongest opacity of a puff (it is thinnest low down and thickest about the rim).")]
    [Range(0f, 1f)] [SerializeField] private float opacity = 0.32f;

    [Header("Updraft")]
    [Tooltip("Bubbles are carried up to this far above the rim before they start to fall.")]
    [Min(0f)] [SerializeField] private float liftAboveRim = 14f;
    [Tooltip("Rising speed of a bubble in the updraft (m/s).")]
    [Min(0.1f)] [SerializeField] private float liftSpeed = 3.5f;
    [Tooltip("Radius of the warm column over each geothermal vent. A bubble that drifts into it is caught and carried out.")]
    [Min(0.5f)] [SerializeField] private float columnRadius = 4f;

    private readonly List<ParticleSystem> plumes = new List<ParticleSystem>();
    private GeothermalVent[] vents;
    private readonly HashSet<FireBubble> lowered = new HashSet<FireBubble>();
    private float nextScan;

    public void Setup(List<Vector3> seepPoints, float rim)
    {
        seeps = new List<Vector3>(seepPoints);
        rimHeight = rim;
    }

    public enum Look { Shimmer, DottedShells, SmokePuffs }

    [Header("Look")]
    [Tooltip("Shimmer: rising heat waves that bend what is behind them, with a few warm dots climbing (default). " +
             "DottedShells: stacked heat-haze shells. SmokePuffs: the first soft smoke puffs.")]
    [SerializeField] private Look look = Look.Shimmer;
    [Tooltip("Width of a shimmer column (metres).")]
    [Min(1f)] [SerializeField] private float shimmerWidth = 7f;
    [Tooltip("How far the shimmer bends the view (share of the screen).")]
    [Range(0f, 0.05f)] [SerializeField] private float shimmerStrength = 0.012f;

    private static Material shimmerMaterial;

    private void Start()
    {
        foreach (Vector3 seep in seeps)
        {
            if (look == Look.Shimmer) BuildShimmer(seep);
            else if (look == Look.DottedShells) BuildHazeColumn(seep);
            else plumes.Add(BuildPlume(seep));
        }
    }

    /// <summary>
    /// A column of rising heat over a seep: a camera-facing quad from the floor to above the rim drawn with
    /// Capstone/Effects/HeatShimmer, which bends the scene behind it in climbing waves (strongest low down).
    /// </summary>
    private void BuildShimmer(Vector3 at)
    {
        if (shimmerMaterial == null)
        {
            Shader shader = Resources.Load<Shader>("HeatShimmer");
            if (shader == null) { BuildHazeColumn(at); return; }
            shimmerMaterial = new Material(shader) { name = "Canyon heat shimmer (runtime)", hideFlags = HideFlags.DontSave };
            shimmerMaterial.SetFloat("_Strength", shimmerStrength);
        }
        float height = Mathf.Max(6f, rimHeight - at.y + 10f), w = shimmerWidth * 0.5f;
        var mesh = new Mesh { name = "Canyon heat shimmer", hideFlags = HideFlags.DontSave };
        mesh.SetVertices(new[] { new Vector3(-w, 0f, 0f), new Vector3(w, 0f, 0f), new Vector3(w, height, 1f), new Vector3(-w, height, 1f) });
        mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
        // The vertex shader turns the quad to the camera, so give the bounds the full round size.
        mesh.bounds = new Bounds(new Vector3(0f, height * 0.5f, 0f), new Vector3(shimmerWidth, height, shimmerWidth) + Vector3.one * height * 0.5f);
        var go = new GameObject("Canyon Heat Shimmer");
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(at + Vector3.up * 0.2f, Quaternion.identity);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = shimmerMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var block = new MaterialPropertyBlock();
        block.SetFloat("_Seed", Random.Range(0f, 100f));
        renderer.SetPropertyBlock(block);
    }

    /// <summary>
    /// Heat rising from a seep as stacked HeatHaze shells: small, hot and quick at the floor, wider, paler and slower
    /// towards the rim, each layer swelling out in folded dotted shells (Capstone/Effects/HeatHaze).
    /// </summary>
    private void BuildHazeColumn(Vector3 at)
    {
        float climb = Mathf.Max(4f, rimHeight - at.y);
        int layers = climb > 24f ? 4 : 3;
        for (int i = 0; i < layers; i++)
        {
            float t = layers == 1 ? 0f : i / (float)(layers - 1);
            var go = new GameObject("Canyon Heat");
            go.transform.SetParent(transform, false);
            go.transform.position = at + Vector3.up * (0.6f + climb * Mathf.Lerp(0.04f, 0.8f, t));
            var haze = go.AddComponent<HeatHaze>();
            haze.baseline = Mathf.Lerp(0.95f, 0.55f, t);
            haze.inner = Mathf.Lerp(0.6f, 2.5f, t);
            haze.radius = Mathf.Lerp(seepRadius * 1.8f, puffSize.y * 0.9f, t);
            haze.shells = 3;
            haze.dotsPerShell = Mathf.RoundToInt(Mathf.Lerp(700f, 1600f, t));
            haze.cycle = Mathf.Lerp(2.6f, 6f, t) + Random.Range(-0.3f, 0.3f);
            haze.fold = Mathf.Lerp(0.08f, 0.13f, t);
            haze.opacity = Mathf.Lerp(0.5f, 0.28f, t);
            haze.heatColor = Color.Lerp(new Color(1f, 0.42f, 0.08f), new Color(1f, 0.78f, 0.55f), t);
            haze.troughColor = Color.Lerp(new Color(0.6f, 0.05f, 0.03f), new Color(0.55f, 0.38f, 0.3f), t);
        }
    }

    private void FixedUpdate()
    {
        if (Time.time < nextScan) return;
        nextScan = Time.time + 0.4f;
        // Time to climb out, plus a little drifting once over the plateau.
        float ceiling = rimHeight + liftAboveRim;
        if (vents == null) vents = FindObjectsByType<GeothermalVent>(FindObjectsSortMode.None);
        if (lowered.Count > 256) lowered.RemoveWhere(b => b == null);
        // From the creature registry: a scene-wide search every 0.4 s walks every object of Scene_World (2.4 ms a frame, 2026-12-11).
        IReadOnlyList<Creature> all = CreatureRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (!(all[i] is FireBubble bubble) || bubble == null || bubble.gameObject.scene != gameObject.scene) continue;
            Vector3 at = bubble.transform.position;
            if (floorHeight != 0f && at.y < rimHeight && NearSeep(at, 30f) && lowered.Add(bubble))
                bubble.FallStartWorldY += floorHeight;
            if (at.y < rimHeight && InColumn(at))
                bubble.Updraft(ceiling, liftSpeed, (ceiling - at.y) / liftSpeed + 8f);
        }
    }

    private bool NearSeep(Vector3 at, float range)
    {
        foreach (Vector3 seep in seeps)
            if (new Vector2(at.x - seep.x, at.z - seep.z).sqrMagnitude < range * range) return true;
        return false;
    }

    /// <summary>Inside the rising column of warm air straight above a vent.</summary>
    private bool InColumn(Vector3 at)
    {
        foreach (GeothermalVent vent in vents)
        {
            if (vent == null || !vent.Settled || vent.gameObject.scene != gameObject.scene) continue;
            Vector3 offset = at - vent.transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude < columnRadius * columnRadius) return true;
        }
        return false;
    }

    private ParticleSystem BuildPlume(Vector3 at)
    {
        var go = new GameObject("Canyon Steam");
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(at + Vector3.up * 0.3f, Quaternion.Euler(-90f, 0f, 0f));
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // Long-lived puffs that slow as they rise, so they gather in a loose band round the rim.
        float climb = rimHeight - at.y + 6f;
        float life = 26f;
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life * 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0f);
        main.startSize = new ParticleSystem.MinMaxCurve(puffSize.x * 0.8f, puffSize.x * 1.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = Color.white;
        main.maxParticles = 80;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.prewarm = true;

        var emission = ps.emission;
        emission.rateOverTime = puffsPerSecond;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = seepRadius;
        shape.rotation = new Vector3(0f, 0f, 0f);

        // Rising speed over life: quick out of the floor, slowing to a hang near the rim. The curve's area is the
        // climb, so the puffs settle round the rim whatever the depth.
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        var rise = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.35f, 0.75f), new Keyframe(0.7f, 0.12f), new Keyframe(1f, 0.04f));
        const float area = 0.48f; // integral of the curve above over 0..1
        velocity.y = new ParticleSystem.MinMaxCurve(climb / (life * area), rise);
        velocity.x = new ParticleSystem.MinMaxCurve(0f, AnimationCurve.Constant(0f, 1f, 0f));
        velocity.z = new ParticleSystem.MinMaxCurve(0f, AnimationCurve.Constant(0f, 1f, 0f));

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.6f;
        noise.frequency = 0.08f;
        noise.scrollSpeed = 0.05f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        float grow = puffSize.y / Mathf.Max(0.1f, puffSize.x);
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.5f, grow * 0.7f), new Keyframe(1f, grow)));

        var rotation = ps.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

        // Faintly lit by the fires low down, pale and thick about the rim, then thinning away above it.
        var colour = ps.colorOverLifetime;
        colour.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.62f, 0.4f), 0f), new GradientColorKey(new Color(0.92f, 0.82f, 0.74f), 0.35f),
                    new GradientColorKey(new Color(0.86f, 0.84f, 0.82f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(opacity * 0.35f, 0.12f), new GradientAlphaKey(opacity, 0.55f),
                    new GradientAlphaKey(opacity * 0.8f, 0.8f), new GradientAlphaKey(0f, 1f) });
        colour.color = gradient;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = GeothermalVent.SteamMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        renderer.maxParticleSize = 6f;
        ps.Play();
        return ps;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.6f);
        foreach (Vector3 seep in seeps) Gizmos.DrawWireSphere(seep, seepRadius);
    }
}
