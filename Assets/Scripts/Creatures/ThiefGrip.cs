using UnityEngine;

/// <summary>
/// A creature a Thief Swift is holding. Reversible ownership, like WebCapture: the thief's simulation pause, a
/// kinematic body and (while it flies) colliders off; Release gives every one of them back.
/// Picking the creature up (Creature.TryBeginCarry) releases it. A throw that hits it hits the thief instead
/// (CreatureImpactRelay.Dispatch), so the creature itself is never struck while held.
/// </summary>
[DisallowMultipleComponent]
public sealed class ThiefGrip : MonoBehaviour
{
    public ThiefSwift Thief { get; private set; }
    public Creature Creature { get; private set; }
    public bool IsHeld => Thief != null;
    /// <summary>Half the creature's visible height, and its visible centre relative to its pivot (taken at the grab).</summary>
    public float HalfHeight { get; private set; }
    public Vector3 CentreOffset { get; private set; }

    private Rigidbody body;
    private bool previousSimulation, previousKinematic, previousGravity;
    private CollisionDetectionMode previousMode;
    private Collider[] colliders;
    private bool[] colliderWasOn;

    /// <summary>Takes hold of a free creature (not carried, not dead, capturable). Null if it can't.</summary>
    public static ThiefGrip Attach(ThiefSwift thief, Creature target)
    {
        if (thief == null || target == null || target == thief || target.IsDead || target.IsCarried || !target.CanBeCaptured ||
            target.IsBubbleCaptured || (target.TryGetComponent<WebCapture>(out var web) && web.IsCaptured)) return null;
        if (!target.TryGetComponent(out ThiefGrip grip)) grip = target.gameObject.AddComponent<ThiefGrip>();
        if (grip.IsHeld) return null;
        grip.Begin(thief, target);
        return grip;
    }

    private void Begin(ThiefSwift thief, Creature target)
    {
        Thief = thief;
        Creature = target;
        // The semantic pause only; optimisation dormancy (CreatureSimulation) is not ours to keep or restore.
        previousSimulation = target.SimulationPermitted;
        target.Died += OnCreatureDied;
        target.SetSimulationEnabled(false);
        target.NotifyCaptureStarted();
        body = target.GetComponent<Rigidbody>();
        if (body != null)
        {
            previousKinematic = body.isKinematic;
            previousGravity = body.useGravity;
            previousMode = body.collisionDetectionMode;
            if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            body.useGravity = false;
        }
        colliders = target.GetComponentsInChildren<Collider>(true);
        colliderWasOn = new bool[colliders.Length];
        for (int i = 0; i < colliders.Length; i++) colliderWasOn[i] = colliders[i].enabled;
        Bounds bounds = VisibleBounds(target);
        HalfHeight = Mathf.Clamp(bounds.extents.y, 0.05f, 1.5f);
        CentreOffset = bounds.center - target.transform.position;
    }

    /// <summary>Colliders off while it is flown about (it would shove the player), back on when set down.</summary>
    public void SetSolid(bool solid)
    {
        if (colliders == null) return;
        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null && !colliders[i].isTrigger) colliders[i].enabled = solid && colliderWasOn[i];
    }

    /// <summary>Puts the creature's visible centre at this point.</summary>
    public void PlaceCentre(Vector3 centre)
    {
        Vector3 at = centre - CentreOffset;
        transform.position = at;
        if (body != null) body.position = at;
    }

    public void Release()
    {
        if (!IsHeld) return;
        ThiefSwift thief = Thief;
        Creature held = Creature;
        Thief = null;
        Creature = null;
        if (colliders != null)
            for (int i = 0; i < colliders.Length; i++)
                if (colliders[i] != null) colliders[i].enabled = colliderWasOn[i];
        colliders = null;
        if (body != null)
        {
            body.isKinematic = previousKinematic;
            body.useGravity = previousGravity;
            body.collisionDetectionMode = previousMode;
            if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; body.WakeUp(); }
        }
        if (held != null)
        {
            held.Died -= OnCreatureDied;
            held.SetSimulationEnabled(previousSimulation);
        }
        if (thief != null) thief.OnGripLost(this);
    }

    /// <summary>The solid body's bounds (a jelly's long arms do not count); the drawn bounds if it has no collider.</summary>
    private static Bounds VisibleBounds(Creature target)
    {
        bool any = false;
        var bounds = new Bounds(target.transform.position, Vector3.one * 0.2f);
        foreach (Collider c in target.GetComponentsInChildren<Collider>())
        {
            if (!c.enabled || c.isTrigger) continue;
            if (!any) { bounds = c.bounds; any = true; }
            else bounds.Encapsulate(c.bounds);
        }
        if (any) return bounds;
        foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return bounds;
    }

    private void OnCreatureDied(Creature dead) => Release();
    private void OnDisable() { if (!ReflectionPhysics.SwitchingWorldRoots) Release(); }
    private void OnDestroy() => Release();
}
