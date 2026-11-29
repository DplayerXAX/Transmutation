using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Echo sight device (like a sonar / "radar sense"): press the key to switch it on. Terrain, buildings and other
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
    [Tooltip("Off: only code can switch the device (SetOn / Toggle), e.g. once it is found or crafted.")]
    public bool keyEnabled = true;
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

    [Header("Creatures")]
    public bool showCreatures = true;
    [Min(0)] public int maxCreatureRenderers = 256;

    public static EchoSight Current { get; private set; }
    public Camera ViewCamera { get; private set; }
    public bool IsOn { get; private set; }
    public bool IsVisible => blend > 0.001f && ViewCamera != null && isActiveAndEnabled;
    public IReadOnlyList<Renderer> CreatureRenderers => creatureRenderers;

    static readonly int OriginId = Shader.PropertyToID("_EchoOrigin");
    static readonly int ParamsId = Shader.PropertyToID("_EchoParams");
    static readonly int PulseId = Shader.PropertyToID("_EchoPulse");

    readonly List<Renderer> creatureRenderers = new();
    readonly Dictionary<Creature, Renderer[]> rendererCache = new();
    readonly Plane[] frustum = new Plane[6];
    SmoothFirstPersonController controller;
    float blend, spread, pulseAge = float.MaxValue, sincePulse;

    public void SetOn(bool on)
    {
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
        creatureRenderers.Clear();
    }

    void Update()
    {
        if (keyEnabled && Keyboard.current != null && Keyboard.current[toggleKey].wasPressedThisFrame) Toggle();
    }

    void LateUpdate()
    {
        ViewCamera = controller != null && controller.PlayerCamera != null ? controller.PlayerCamera : Camera.main;
        float dt = Time.deltaTime;
        blend = Mathf.MoveTowards(blend, IsOn ? 1f : 0f, dt / fadeSeconds);
        if (IsOn) spread = Mathf.MoveTowards(spread, 1f, dt / expandSeconds);

        if (IsOn && pulseInterval > 0f && (sincePulse += dt) >= pulseInterval) Ping();
        pulseAge += dt;

        if (!IsVisible) { creatureRenderers.Clear(); return; }

        Vector3 origin = ViewCamera.transform.position;
        float eased = 1f - (1f - spread) * (1f - spread);
        float currentRadius = Mathf.Max(0.01f, radius * eased);
        float t = pulseAge / pulseSeconds;
        float pulseRadius = t < 1f ? radius * (1f - (1f - t) * (1f - t)) : 0f;
        float pulse = t < 1f ? pulseStrength * (1f - t) : 0f;

        Shader.SetGlobalVector(OriginId, origin);
        Shader.SetGlobalVector(ParamsId, new Vector4(currentRadius, nearRadius, blend, radius));
        Shader.SetGlobalVector(PulseId, new Vector4(pulseRadius, pulse, 0f, 0f));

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
            if (creature == null || !creature.isActiveAndEnabled) continue;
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
