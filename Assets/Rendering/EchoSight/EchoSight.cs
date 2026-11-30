using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Echo sight (like a sonar / "radar sense"), switched on for a while by an Echo Bat's screech (EchoBat.cs);
/// a debug key can also switch it (keyEnabled, off by default). Terrain, buildings and other
/// shapes within <see cref="radius"/> of the player's eye are drawn as glowing outlines on black, a pulse sweeps
/// outwards every few seconds, and creatures in range glow warm, even through walls (dimmer there).
/// Rendering is done by Capstone.Rendering.EchoSightFeature on the URP renderer; this only drives it.
/// Attaches itself to every SmoothFirstPersonController at scene load (turn off with <see cref="AutoAttach"/>).
/// </summary>
[DisallowMultipleComponent]
public sealed class EchoSight : MonoBehaviour
{
    public static bool AutoAttach = true;

    [Header("Control")]
    public Key toggleKey = Key.V;
    [Tooltip("Debug: let the key switch it. Off: only code switches it (Echo Bat, SetOn / Activate).")]
    public bool keyEnabled;
    public bool startOn;

    [Header("Range")]
    [Min(1)] public float radius = 60f;
    [Tooltip("Up close the real colours are partly kept, so the player can still read what is in front of them.")]
    [Min(0)] public float nearRadius = 3f;
    [Tooltip("Seconds for the view to spread out to the full radius when switched on.")]
    [Min(0.01f)] public float expandSeconds = 0.9f;
    [Min(0.01f)] public float fadeSeconds = 0.3f;

    [Header("Pulse")]
    [Tooltip("Seconds between pulses while on. 0: one pulse only, when switched on (Ping() sends more).")]
    [Min(0)] public float pulseInterval = 2.5f;
    [Min(0.05f)] public float pulseSeconds = 1.8f;
    [Min(0)] public float pulseStrength = 1f;

    [Header("Scan (Echo Bat)")]
    [Tooltip("How fast the scan wave travels out, m/s.")]
    [Min(1f)] public float scanSpeed = 40f;
    [Tooltip("Seconds what the wave touched stays outlined before fading back to the normal view.")]
    [Min(0.1f)] public float scanHold = 4f;

    [Header("Creatures")]
    public bool showCreatures = true;
    [Min(0)] public int maxCreatureRenderers = 256;

    public static EchoSight Current { get; private set; }
    public Camera ViewCamera { get; private set; }
    public bool IsOn { get; private set; }
    public bool IsVisible => (blend > 0.001f || scanning) && ViewCamera != null && isActiveAndEnabled;
    public bool IsScanning => scanning;
    public IReadOnlyList<Renderer> CreatureRenderers => creatureRenderers;

    static readonly int OriginId = Shader.PropertyToID("_EchoOrigin");
    static readonly int ParamsId = Shader.PropertyToID("_EchoParams");
    static readonly int PulseId = Shader.PropertyToID("_EchoPulse");
    static readonly int ScanId = Shader.PropertyToID("_EchoScan");

    readonly List<Renderer> creatureRenderers = new();
    readonly Dictionary<Creature, Renderer[]> rendererCache = new();
    readonly Plane[] frustum = new Plane[6];
    SmoothFirstPersonController controller;
    float blend, spread, pulseAge = float.MaxValue, sincePulse, offAt = -1f, scanAge;
    bool scanning;

    /// <summary>
    /// One scan: a wave runs out from the player to <see cref="radius"/>; what it touches is drawn as outlines and
    /// fades back to the normal view <see cref="scanHold"/> seconds later. The rest of the view stays normal.
    /// </summary>
    public void Scan() { scanning = true; scanAge = 0f; }

    float ScanSeconds => radius / scanSpeed + scanHold;

    /// <summary>Seconds left of a timed <see cref="Activate"/>; infinite when switched on without a timer.</summary>
    public float RemainingSeconds => !IsOn ? 0f : offAt < 0f ? float.PositiveInfinity : Mathf.Max(0f, offAt - Time.time);

    /// <summary>On for this many seconds (extends a running timer, sends a fresh pulse if already on).</summary>
    public void Activate(float seconds)
    {
        bool was = IsOn;
        SetOn(true);
        offAt = Mathf.Max(offAt, Time.time + seconds);
        if (was) Ping();
    }

    public void SetOn(bool on)
    {
        offAt = -1f;
        if (on == IsOn) return;
        IsOn = on;
        if (on) { spread = 0f; Ping(); }
    }

    public void Toggle() => SetOn(!IsOn);

    /// <summary>Sends one pulse out from the player now.</summary>
    public void Ping() { pulseAge = 0f; sincePulse = 0f; }

    void Awake() => controller = GetComponent<SmoothFirstPersonController>();

    void OnEnable()
    {
        Current = this;
        if (startOn) SetOn(true);
    }

    void OnDisable()
    {
        if (Current == this) Current = null;
        blend = 0f;
        scanning = false;
        creatureRenderers.Clear();
    }

    void Update()
    {
        if (keyEnabled && Keyboard.current != null && Keyboard.current[toggleKey].wasPressedThisFrame) Toggle();
        if (IsOn && offAt >= 0f && Time.time >= offAt) SetOn(false);
    }

    void LateUpdate()
    {
        ViewCamera = controller != null && controller.PlayerCamera != null ? controller.PlayerCamera : Camera.main;
        float dt = Time.deltaTime;
        blend = Mathf.MoveTowards(blend, IsOn ? 1f : 0f, dt / fadeSeconds);
        if (IsOn) spread = Mathf.MoveTowards(spread, 1f, dt / expandSeconds);

        if (IsOn && pulseInterval > 0f && (sincePulse += dt) >= pulseInterval) Ping();
        pulseAge += dt;
        if (scanning && (scanAge += dt) >= ScanSeconds) scanning = false;

        if (!IsVisible) { creatureRenderers.Clear(); return; }

        Vector3 origin = ViewCamera.transform.position;
        float currentRadius, pulseRadius, pulse;
        // Continuous sight (SetOn / debug key) wins over a scan.
        bool scanMode = scanning && blend <= 0.001f;
        if (scanMode)
        {
            float front = scanAge * scanSpeed;
            currentRadius = radius;
            pulseRadius = front < radius ? front : 0f;
            pulse = front < radius ? pulseStrength * (1f - 0.5f * front / radius) : 0f;
        }
        else
        {
            float eased = 1f - (1f - spread) * (1f - spread);
            currentRadius = Mathf.Max(0.01f, radius * eased);
            float t = pulseAge / pulseSeconds;
            pulseRadius = t < 1f ? radius * (1f - (1f - t) * (1f - t)) : 0f;
            pulse = t < 1f ? pulseStrength * (1f - t) : 0f;
        }

        Shader.SetGlobalVector(OriginId, origin);
        Shader.SetGlobalVector(ParamsId, new Vector4(currentRadius, nearRadius, scanMode ? 1f : blend, radius));
        Shader.SetGlobalVector(PulseId, new Vector4(pulseRadius, pulse, 0f, 0f));
        Shader.SetGlobalVector(ScanId, new Vector4(scanAge, scanSpeed, scanHold, scanMode ? 1f : 0f));

        GatherCreatures(origin, currentRadius);
    }

    void GatherCreatures(Vector3 origin, float range)
    {
        creatureRenderers.Clear();
        if (!showCreatures) return;
        GeometryUtility.CalculateFrustumPlanes(ViewCamera, frustum);
        var all = CreatureRegistry.All;
        for (int i = 0; i < all.Count && creatureRenderers.Count < maxCreatureRenderers; i++)
        {
            var creature = all[i];
            if (creature == null || !creature.isActiveAndEnabled || creature.IsCarried) continue;
            if (!rendererCache.TryGetValue(creature, out var renderers))
                rendererCache[creature] = renderers = FindRenderers(creature);
            foreach (var r in renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Bounds b = r.bounds;
                if (b.SqrDistance(origin) > range * range || !GeometryUtility.TestPlanesAABB(frustum, b)) continue;
                creatureRenderers.Add(r);
                if (creatureRenderers.Count >= maxCreatureRenderers) break;
            }
        }
        // Creatures build or swap their meshes over time; rebuild the lookup now and then.
        if (Time.frameCount % 120 == 0) rendererCache.Clear();
    }

    static Renderer[] FindRenderers(Creature creature)
    {
        var list = new List<Renderer>();
        foreach (var r in creature.GetComponentsInChildren<Renderer>(true))
            if (r is MeshRenderer || r is SkinnedMeshRenderer) list.Add(r);
        return list.ToArray();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        SceneManager.sceneLoaded += SceneLoaded;
        AttachToPlayers();
    }

    static void SceneLoaded(Scene scene, LoadSceneMode mode) => AttachToPlayers();

    static void AttachToPlayers()
    {
        if (!AutoAttach) return;
        foreach (var player in Object.FindObjectsByType<SmoothFirstPersonController>(FindObjectsSortMode.None))
            if (!player.TryGetComponent<EchoSight>(out _)) player.gameObject.AddComponent<EchoSight>();
    }
}
