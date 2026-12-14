using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What is acting on the player's body right now, as multipliers (1 = no change). Creatures worn on the body
/// (Creature.AddWornInfluence) and effect components on the player (IPlayerInfluenceSource) each scale a field.
/// The controller reads the total in a few fixed places; nothing else writes to the controller.
/// Add a field here when a creature needs a stat that does not exist yet, and read it once in the controller.
/// </summary>
public struct PlayerInfluence
{
    /// <summary>Walk, sprint, crouch and air steering speed.</summary>
    public float MoveSpeed;
    /// <summary>How fast the player falls: scales the downward pull while falling (0.5 = falls half as fast).</summary>
    public float FallSpeed;
    public float Gravity;
    /// <summary>Jump impulse.</summary>
    public float Jump;
    /// <summary>
    /// Top falling speed in m/s. Infinity = none (normal: a fall keeps speeding up until landing). Not a multiplier:
    /// lower it with LimitFall, so the lowest limit wins.
    /// </summary>
    public float MaxFallSpeed;

    public static PlayerInfluence None => new PlayerInfluence { MoveSpeed = 1f, FallSpeed = 1f, Gravity = 1f, Jump = 1f, MaxFallSpeed = float.PositiveInfinity };

    /// <summary>Caps the fall at speed (m/s) unless something already caps it lower.</summary>
    public void LimitFall(float speed) => MaxFallSpeed = Mathf.Min(MaxFallSpeed, speed);

    internal void Clamp()
    {
        MoveSpeed = Sane(MoveSpeed, 0f, 5f);
        FallSpeed = Sane(FallSpeed, 0.05f, 4f);
        Gravity = Sane(Gravity, 0.05f, 4f);
        Jump = Sane(Jump, 0f, 5f);
        MaxFallSpeed = float.IsNaN(MaxFallSpeed) ? float.PositiveInfinity : Mathf.Max(0.5f, MaxFallSpeed);
    }

    private static float Sane(float v, float min, float max) => float.IsNaN(v) || float.IsInfinity(v) ? 1f : Mathf.Clamp(v, min, max);
}

/// <summary>
/// An effect component on the player's GameObject that adds to the influence while it exists (a timed effect such as
/// JumpBoostEffect). It is asked every physics step, so removing the component removes the effect.
/// </summary>
public interface IPlayerInfluenceSource
{
    /// <summary>Sources with the same kind apply once (see PlayerInfluences). Return a unique object to stack.</summary>
    object InfluenceKind { get; }
    void AddInfluence(ref PlayerInfluence influence);
}

/// <summary>
/// Gathers the player's influence from scratch on every Refresh: the creatures worn on BodyMounts, then the
/// IPlayerInfluenceSource components on the player. Nothing registers or unregisters, so a creature that is taken
/// into the hand, thrown, eaten or dies simply is not asked next time and its influence is gone.
///
/// Rule: one influence per kind. Two of the same species worn count once (the kind is the creature's type by
/// default). A creature that should stack can return its own kind per instance.
/// </summary>
public sealed class PlayerInfluences
{
    private readonly SmoothFirstPersonController controller;
    private PlayerMergeController merge;
    private BodyMounts mounts;
    private float nextSearch;
    private readonly List<Creature> worn = new List<Creature>(4);
    private readonly List<IPlayerInfluenceSource> sources = new List<IPlayerInfluenceSource>(4);
    private readonly HashSet<object> kinds = new HashSet<object>();

    public PlayerInfluences(SmoothFirstPersonController controller) => this.controller = controller;

    /// <summary>The total from the last Refresh.</summary>
    public PlayerInfluence Current { get; private set; } = PlayerInfluence.None;

    public PlayerInfluence Refresh()
    {
        var total = PlayerInfluence.None;
        kinds.Clear();
        // Scenes without an inventory: look again only now and then.
        if (mounts == null && controller != null && Time.unscaledTime >= nextSearch)
        {
            nextSearch = Time.unscaledTime + 1f;
            mounts = controller.GetComponentInChildren<BodyMounts>();
            if (mounts == null) mounts = Object.FindFirstObjectByType<BodyMounts>();
        }
        if (mounts != null)
        {
            mounts.CollectWorn(worn);
            if (worn.Count > 0 && !merge && controller) controller.TryGetComponent(out merge);
            foreach (Creature c in worn)
            {
                if (c is CaveParachute && merge && merge.Has(MergeProperty.Buoyancy)) continue;
                if (kinds.Add(c.WornInfluenceKind ?? c)) c.AddWornInfluence(ref total);
            }
        }
        if (controller != null)
        {
            controller.GetComponents(sources);
            foreach (IPlayerInfluenceSource s in sources)
                if (s is Behaviour b && b != null && b.enabled && kinds.Add(s.InfluenceKind ?? s)) s.AddInfluence(ref total);
        }
        total.Clamp();
        Current = total;
        return total;
    }
}
