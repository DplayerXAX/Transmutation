using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A cold hearth at the foot of a hollow ruin tower (Scene_World, ruins city). Heat set down on it (any creature's
/// Heat inside the probe sphere, e.g. a carried fire source) warms the shaft: the ShaftDraft on this object starts to
/// lift the player up the shaft. An ember light shows how warm it is. Same rule as the Hanging Spire's hearth.
/// </summary>
[RequireComponent(typeof(ShaftDraft))]
public sealed class RuinHearth : MonoBehaviour
{
    [Tooltip("Where heat is measured (world space): just above the hearth slab.")]
    public Vector3 heatProbe;
    [Min(0.5f)] public float heatRadius = 2.6f;
    [Tooltip("Summed Heat for the draft to lift at full strength.")]
    [Min(1f)] public float heatForLift = 25f;
    [Tooltip("Upward speed at full warmth, m/s.")]
    [Min(0f)] public float liftSpeed = 9f;
    [Tooltip("Optional ember light at the hearth; its intensity follows the warmth.")]
    public Light ember;
    [Min(0f)] public float emberIntensity = 6f;

    /// <summary>0..1, public for tests.</summary>
    public float Warmth { get; private set; }

    private ShaftDraft draft;
    private float nextCheck, target;
    private readonly Collider[] hits = new Collider[32];
    private readonly HashSet<Creature> counted = new HashSet<Creature>();

    private void Awake()
    {
        draft = GetComponent<ShaftDraft>();
        draft.lift = 0f;
        if (ember != null) ember.intensity = 0f;
    }

    private void Update()
    {
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + 0.5f;
            float heat = 0f;
            counted.Clear();
            int count = Physics.OverlapSphereNonAlloc(heatProbe, heatRadius, hits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Creature creature = hits[i].GetComponentInParent<Creature>();
                if (creature != null && counted.Add(creature)) heat += Mathf.Max(0f, creature.Heat);
            }
            target = Mathf.Clamp01(heat / heatForLift);
        }
        // Warms over a few seconds, cools more slowly.
        Warmth = Mathf.MoveTowards(Warmth, target, Time.deltaTime * (target > Warmth ? 0.3f : 0.1f));
        draft.lift = Warmth > 0.15f ? liftSpeed * Warmth : 0f;
        if (ember != null) ember.intensity = emberIntensity * Warmth;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(heatProbe, heatRadius);
    }
}
