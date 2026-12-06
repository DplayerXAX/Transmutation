using UnityEngine;

/// <summary>
/// Glim Lantern: a small floating cyan heart inside a black skin bell that swims like a jelly, trailing soft glowing
/// tentacles (look in <see cref="GlimLanternBody"/>). It is a living lamp: its light reaches a few metres and can be carried (RMB) to see further in the tunnels.
/// Chain: it drifts to Bell Snails (feeds round their amber shells), flees the Lure Maw's voice, and is the Maw's prey.
/// Baton: played alone it floats straight to the guide point (it flies, so it can cross gaps and climb shafts).
/// Eaten, it bursts and a new one buds from a Bell Snail a while later.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public sealed class GlimLantern : CaveGlowCreature
{
    [SerializeField] private float size = 0.32f;
    [SerializeField] private float driftSpeed = 0.7f;
    [SerializeField] private float guidedSpeed = 7f;
    [SerializeField] private float fleeSpeed = 3.2f;
    [Tooltip("Seconds before an eaten glim buds again from a snail.")]
    [SerializeField] private float regrowSeconds = 25f;

    public override string MusicLayer => "BGM_glim";
    public override bool IgnoreCarrySizeLimit => true;
    public override bool CanBeCarried => !Hidden;
    public override Vector3 AimPoint => body != null ? body.position : transform.position;

    private Transform body;
    private GlimLanternBody look;
    private Vector3 velocity, home, wander;
    private float wanderTimer, phase, regrow;
    private bool wasCarried;
    private SphereCollider sphere;
    private Renderer[] renderers;

    public void SetHome(Vector3 point) { home = point; wander = point; }

    protected override void InitializeCreature()
    {
        base.InitializeCreature();
        glowColor = new Color(0.25f, 0.95f, 1f);
        voiceReach = 12f;
        phase = Random.value * 10f;
        home = wander = transform.position;
        var rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        sphere = gameObject.AddComponent<SphereCollider>();
        sphere.radius = size * 0.7f;

        body = new GameObject("Bulb").transform;
        body.SetParent(transform, false);
        look = new GlimLanternBody(body, size, GlowMaterial(glowColor * 2.2f, 0.9f, 1.4f),
            GlowMaterial(glowColor * 0.8f, 0.5f, 1.2f), GlowMaterial(glowColor * 2.6f, 1f, 1f), glowColor);
        AddHalo(body, Vector3.zero, 2.4f, 0.9f);
        AddLamp(body, 5.5f, 1.6f);
        renderers = GetComponentsInChildren<Renderer>();
    }

    protected override void TickCreature(float deltaTime)
    {
        if (Hidden)
        {
            regrow -= deltaTime;
            if (regrow <= 0f) Regrow();
            UpdateGlow(0f, deltaTime);
            return;
        }
        if (wasCarried && !IsCarried) { home = wander = transform.position; velocity = Vector3.zero; }
        wasCarried = IsCarried;
        if (!IsCarried && !IsBubbleCaptured)
        {
            Vector3 desired = Vector3.zero;
            float speed = driftSpeed;
            if (Muted)
                desired = Vector3.zero;
            else if (Guide.HasValue)
            {
                desired = GuidedTarget(size * 0.6f, false, Vector3.up) - transform.position;
                speed = guidedSpeed;
                // Wherever it is led, it settles there.
                if (desired.magnitude < 1.5f) { home = transform.position; wander = home; }
            }
            else
            {
                LureMaw maw = Hear<LureMaw>(out float fear);
                Vector3 fearFrom = maw != null ? maw.transform.position : transform.position;
                if (Hear<ToneCrate>(out float bang) is ToneCrate crate && crate.Thumping && bang > fear) { fear = bang; fearFrom = crate.transform.position; }
                BellSnail snail = Hear<BellSnail>(out float hunger, 1.6f);
                if (fear > 0.05f)
                {
                    desired = transform.position - fearFrom;
                    desired.y *= 0.3f;
                    speed = fleeSpeed * Mathf.Lerp(0.5f, 1f, fear);
                }
                else if (snail != null && !snail.Closed)
                {
                    // Circle the snail's shell, a little off its surface.
                    float a = Time.time * 0.6f + phase;
                    Vector3 around = snail.SurfaceNormal * 1.1f + new Vector3(Mathf.Cos(a), 0.3f * Mathf.Sin(a * 1.7f), Mathf.Sin(a)) * 0.9f;
                    desired = snail.transform.position + around - transform.position;
                    if (Vector3.Distance(home, snail.transform.position) > 2f) home = snail.transform.position + snail.SurfaceNormal * 1.2f;
                }
                else
                {
                    wanderTimer -= deltaTime;
                    if (wanderTimer <= 0f || Vector3.Distance(transform.position, wander) < 0.3f)
                    {
                        wanderTimer = Random.Range(2.5f, 5f);
                        wander = home + Random.insideUnitSphere * 2.5f;
                    }
                    desired = wander - transform.position;
                }
            }
            Vector3 want = desired.sqrMagnitude > 1e-4f ? Vector3.ClampMagnitude(desired, speed) : Vector3.zero;
            // A gentle bob even when it holds still.
            want += Vector3.up * Mathf.Sin(Time.time * 1.3f + phase) * 0.12f;
            velocity = Follow(velocity, want, Guide.HasValue ? 7f : 1.4f, deltaTime);
            Vector3 p = transform.position;
            Fly(ref p, velocity * deltaTime, size * 0.6f);
            MoveCreature(p - transform.position);
        }
        else velocity = Vector3.zero;

        Animate(deltaTime);
        UpdateGlow(Muted ? 0.22f : 1f, deltaTime);
    }

    private void Animate(float deltaTime)
    {
        body.localRotation = Quaternion.Euler(velocity.z * 12f, 0f, -velocity.x * 12f);
        look.Animate(deltaTime, velocity, Muted, shownGlow);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        look?.Dispose();
    }

    /// <summary>Taken by the Lure Maw: bursts and goes dark, to bud again later.</summary>
    public void Eaten()
    {
        if (Hidden || IsCarried) return;
        Hidden = true;
        regrow = regrowSeconds;
        SetSolo(false);
        sphere.enabled = false;
        foreach (Renderer r in renderers) if (r != null) r.enabled = false;
    }

    private void Regrow()
    {
        // Buds from the nearest open snail to its old home, or at its old home.
        BellSnail best = null;
        float bestD = float.MaxValue;
        foreach (CaveGlowCreature c in All)
            if (c is BellSnail s && !s.Closed)
            {
                float d = Vector3.Distance(s.transform.position, home);
                if (d < bestD) { bestD = d; best = s; }
            }
        Vector3 at = best != null ? best.transform.position + best.SurfaceNormal * 1.1f : home;
        transform.position = at;
        home = wander = at;
        velocity = Vector3.zero;
        look.ResetArms();
        Hidden = false;
        shownGlow = 0f;
        sphere.enabled = true;
        foreach (Renderer r in renderers) if (r != null) r.enabled = true;
    }

    protected override void OnCarryStarted()
    {
        velocity = Vector3.zero;
        SetSolo(false);
    }

    // Held: left click sends it to the point under the crosshair; it glows there a while, then goes back to its own ways.
    [Tooltip("Seconds a lantern sent from the hand stays at the point it was sent to.")]
    [Min(0.5f)] [SerializeField] private float sentSeconds = 8f;
    public override bool CanUseWhileCarried => !IsDead;
    public override string CarriedPrompt => IsDead ? null : "[LMB] Send to the crosshair";
    public override void ReceiveInteraction(CreatureInteraction interaction)
    {
        if (!IsCarried || IsDead) return;
        Vector3 from = Carrier.CarryCamera != null ? Carrier.CarryCamera.transform.position : transform.position;
        Vector3 direction = interaction.Direction.sqrMagnitude > 1e-4f ? interaction.Direction.normalized : transform.forward;
        Vector3 goal = Physics.Raycast(from, direction, out RaycastHit hit, 25f, ~(1 << 2), QueryTriggerInteraction.Ignore)
            ? hit.point - direction * 0.6f : from + direction * 12f;
        Carrier.Release();
        SetSolo(true);
        SetGuide(goal);
        StopAllCoroutines();
        StartCoroutine(ComeBackLater());
    }

    private System.Collections.IEnumerator ComeBackLater()
    {
        yield return new WaitForSeconds(sentSeconds);
        SetSolo(false);
    }
}
