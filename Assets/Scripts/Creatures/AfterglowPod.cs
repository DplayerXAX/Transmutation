using System.Collections.Generic;
using UnityEngine;

/// <summary>A biological light reservoir: a brief strong source becomes a long, portable, gentle lure.</summary>
[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public sealed class AfterglowPod : Creature
{
    [Header("Light storage")]
    [SerializeField, Min(0f)] private float detectionRadius = 12f;
    [SerializeField, Min(0f)] private float minimumSourceLuminosity = 300f;
    [SerializeField, Min(0f)] private float minimumChargeBrightness = 10f;
    [SerializeField, Min(0f)] private float releaseDelay = 1.2f;
    [SerializeField, Min(0.1f)] private float glowSeconds = 18f;
    [SerializeField, Min(0f)] private float storedLuminosity = 100f;
    [SerializeField, Min(0f)] private float restingLuminosity = 0.5f;
    private readonly List<LuminosityReading> readings = new List<LuminosityReading>();
    private float delayRemaining, glowRemaining, searchAt;
    public bool HasStoredLight => delayRemaining > 0f || glowRemaining > 0f;
    public bool IsReleasing => delayRemaining <= 0f && glowRemaining > 0f;
    public float GlowRemaining => glowRemaining;

    protected override void InitializeCreature()
    {
        SetCreatureName("Afterglow Pod");
        SetFoodAndDiet(FoodTag.Plant, FoodTag.None);
        SetLuminosity(restingLuminosity);
        GetComponent<Rigidbody>().mass = 0.5f;
        GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.Interpolate;
        GetComponent<SphereCollider>().radius = 0.3f;
        Transform core = transform.Find("Stored light");
        if (core != null && !core.TryGetComponent<GlowBeeLight>(out _))
            core.gameObject.AddComponent<GlowBeeLight>().Configure(core.GetComponent<Renderer>(), new Color(0.5f, 1f, 0.65f), 7f);
    }

    public void SenseCharge()
    {
        if (!SimulationEnabled || !IsAvailableForPerception || HasStoredLight) return;
        // Photon storage is a chemical reaction, not vision. Blindness must not stop charging.
        LuminosityQuery.Nearby(gameObject.scene, EmissionPosition, detectionRadius, minimumChargeBrightness,
            null, LuminosityQuery.DefaultObstructionMask, readings);
        foreach (var reading in readings)
        {
            if (ReferenceEquals(reading.Source, this) || reading.EmittedLuminosity < minimumSourceLuminosity) continue;
            delayRemaining = releaseDelay;
            glowRemaining = glowSeconds;
            return;
        }
    }

    protected override void TickCreature(float deltaTime)
    {
        AdvanceLight(deltaTime);
        if (Time.time >= searchAt) { searchAt = Time.time + 0.1f; SenseCharge(); }
    }

    public void AdvanceLight(float seconds)
    {
        if (!SimulationEnabled || !IsAvailableForPerception) return;
        float dt = Mathf.Max(0f, seconds);
        float waiting = Mathf.Min(delayRemaining, dt);
        delayRemaining -= waiting;
        dt -= waiting;
        if (delayRemaining <= 0f) glowRemaining = Mathf.Max(0f, glowRemaining - dt);
        float amount = IsReleasing ? storedLuminosity * Mathf.Lerp(0.2f, 1f, glowRemaining / Mathf.Max(0.1f, glowSeconds)) : restingLuminosity;
        // A held burst fades from its peak back to rest.
        pulseRemaining = Mathf.Max(0f, pulseRemaining - Mathf.Max(0f, seconds));
        float pulse = pulseRemaining / Mathf.Max(0.05f, pulseSeconds);
        if (pulseRemaining > 0f) amount = Mathf.Max(amount, Mathf.Lerp(restingLuminosity, pulsePeak, pulse * pulse));
        HoneyLuminosityEffect.SetNativeLuminosity(this, amount);
    }

    protected override void OnDeath()
    {
        delayRemaining = glowRemaining = pulseRemaining = 0f;
        SetLuminosity(0f);
    }

    // Held: left click dumps all stored light at once as one bright pulse that lures moths, then the pod is spent.
    [Header("Held pulse")]
    [Tooltip("Peak luminosity of a full pulse; scaled by how much light is still stored.")]
    [SerializeField, Min(0f)] private float pulseLuminosity = 2500f;
    [Tooltip("Seconds the pulse takes to fade back to resting glow.")]
    [SerializeField, Min(0.05f)] private float pulseSeconds = 2.5f;
    [Tooltip("Seconds after a pulse before another can be fired.")]
    [SerializeField, Min(0f)] private float pulseCooldown = 1f;
    private float pulseRemaining, pulsePeak, nextPulse;
    public override bool CanUseWhileCarried => !IsDead;
    public override string CarriedPrompt => IsDead ? null : HasStoredLight ? "[LMB] Pulse" : "Empty: charge in strong light";
    public override void ReceiveInteraction(CreatureInteraction interaction)
    {
        if (!IsCarried || IsDead || !SimulationEnabled || !HasStoredLight || Time.time < nextPulse) return;
        // A still-waiting charge counts as full; a fading glow gives what is left.
        float left = delayRemaining > 0f ? 1f : Mathf.Clamp01(glowRemaining / Mathf.Max(0.1f, glowSeconds));
        delayRemaining = glowRemaining = 0f;
        pulsePeak = Mathf.Max(storedLuminosity, pulseLuminosity * Mathf.Lerp(0.3f, 1f, left));
        pulseRemaining = pulseSeconds;
        nextPulse = Time.time + pulseSeconds + pulseCooldown;
        HoneyLuminosityEffect.SetNativeLuminosity(this, pulsePeak);
        GetComponentInChildren<GlowBeeLight>()?.Refresh();
    }
}
