using System.Collections.Generic;
using UnityEngine;

/// <summary>Independent of species collision callbacks; only reports contact entry, never resting contact.</summary>
[DisallowMultipleComponent]
public sealed class CreatureImpactRelay : MonoBehaviour
{
    private Creature owner;
    private Rigidbody body;
    private Vector3 velocityBeforeStep;
    private float reportedStep = float.NegativeInfinity;
    private readonly HashSet<int> reportedBodies = new HashSet<int>();

    private float nextBodyLookup;
    private int listIndex = -1;

    // One shared FixedUpdate samples every relay (hundreds of them) instead of one script call each per physics step.
    private static readonly List<CreatureImpactRelay> active = new List<CreatureImpactRelay>();
    private static Sampler sampler;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { active.Clear(); sampler = null; }

    internal void Initialize(Creature creature)
    {
        owner = creature;
        TryGetComponent(out body);
    }

    private void OnEnable()
    {
        if (listIndex >= 0) return;
        listIndex = active.Count;
        active.Add(this);
        if (sampler == null && Application.isPlaying)
        {
            var host = new GameObject("Creature impact sampler") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(host);
            sampler = host.AddComponent<Sampler>();
        }
    }

    private void OnDisable()
    {
        if (listIndex < 0) return;
        int last = active.Count - 1;
        if (listIndex < last && listIndex < active.Count)
        {
            active[listIndex] = active[last];
            active[listIndex].listIndex = listIndex;
        }
        if (last >= 0) active.RemoveAt(last);
        listIndex = -1;
    }

    private void SampleVelocity()
    {
        if (body == null)
        {
            // A body may be added after the relay; look again now and then, not every physics step.
            if (Time.fixedTime < nextBodyLookup) { velocityBeforeStep = Vector3.zero; return; }
            nextBodyLookup = Time.fixedTime + 1f;
            // TryGetComponent: a failed GetComponent builds an error message in the editor.
            TryGetComponent(out body);
            if (body == null) { velocityBeforeStep = Vector3.zero; return; }
        }
        velocityBeforeStep = !body.isKinematic ? body.linearVelocity : Vector3.zero;
    }

    [DefaultExecutionOrder(1000)]
    private sealed class Sampler : MonoBehaviour
    {
        private void FixedUpdate()
        {
            // Runs after other scripts' FixedUpdate, so velocities they set this step are included, as the physics step sees them.
            for (int i = 0; i < active.Count; i++)
            {
                var relay = active[i];
                if (relay != null) relay.SampleVelocity();
            }
        }

        private void OnDestroy() { if (sampler == this) sampler = null; }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (owner == null || CreatureThrower.IsFlying(owner) ||
            CreatureThrower.IsFlying(CreatureSpatialQuery.Owner(collision.collider))) return;
        // Unity reports other-minus-receiver. Match the API's receiver-minus-other convention.
        CreatureImpact strongest = default;
        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            Vector3 relative = -collision.relativeVelocity;
            var impact = new CreatureImpact(collision.collider, contact.point, contact.normal, relative, velocityBeforeStep);
            if (impact.NormalSpeed > strongest.NormalSpeed) strongest = impact;
        }
        Dispatch(owner, strongest);
    }

    /// <summary>Shared filtering and per-physics-step body-pair deduplication for both producers.</summary>
    internal static void Dispatch(Creature receiver, CreatureImpact impact)
    {
        // A creature a Thief Swift holds is not hit itself: the thief is, and lets go of it.
        if (receiver != null && receiver.TryGetComponent<ThiefGrip>(out var grip) && grip.IsHeld) receiver = grip.Thief;
        if (receiver == null || !receiver.CanReceiveImpact(impact)) return;
        var relay = receiver.GetComponent<CreatureImpactRelay>();
        if (relay == null) return;
        if (relay.reportedStep != Time.fixedTime)
        {
            relay.reportedStep = Time.fixedTime;
            relay.reportedBodies.Clear();
        }
        if (!relay.reportedBodies.Add(impact.OtherBodyId)) return;
        try { receiver.ReceiveImpact(impact); }
        catch (System.Exception exception) { Debug.LogException(exception, receiver); }
    }
}
