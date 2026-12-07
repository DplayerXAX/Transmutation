using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(AsuraMotor))]
[RequireComponent(typeof(AsuraBloodDrop))]
public sealed class RollingAsura : Creature
{
    [SerializeField] private float speed = 5f;
    [SerializeField] private float fuseSeconds = 0.6f;
    [SerializeField] private float triggerGap = 0.65f;
    private readonly List<ICombatTarget> nearby = new List<ICombatTarget>();
    private readonly List<int> indices = new List<int>();
    private RaycastHit[] hits = new RaycastHit[16];
    private AsuraMotor motor;
    private ICombatTarget target;
    private float nextSearch, fuse;
    private bool spent, detonated;
    private Vector3 lastPosition;
    public bool Detonated => detonated;
    public ICombatTarget Target => CombatTarget.Exists(target) ? target : null;
    public bool Armed { get; private set; }
    /// <summary>A fuse lit by something else (a Scavcrow): it burns on even in a hand, and nothing puts it out.</summary>
    public bool Lit { get; private set; }
    public bool Spent => spent;
    public float RollDegrees { get; private set; }
    protected override void InitializeCreature()
    { SetCreatureName("Rolling Asura"); SetFoodAndDiet(FoodTag.Meat, FoodTag.None); motor = GetComponent<AsuraMotor>(); lastPosition = transform.position; }
    protected override void TickCreature(float dt)
    {
        float distance = Vector3.ProjectOnPlane(transform.position - lastPosition, Vector3.up).magnitude;
        lastPosition = transform.position;
        RollDegrees += Mathf.Min(distance, 0.3f) / 0.45f * Mathf.Rad2Deg;
        if (Lit)
        {
            motor.Stop(); fuse -= dt;
            if (fuse <= 0f && !detonated) Detonate();
            return;
        }
        if (spent || IsCarried || IsBubbleCaptured) { motor.Stop(); return; }
        if (target != null && !Valid(target)) { target = null; Armed = false; fuse = 0f; }
        if (Armed)
        {
            motor.Stop(); fuse -= dt * AsuraBreachMomentum.AttackSpeed(this);
            if (fuse <= 0f && !detonated) Detonate();
            return;
        }
        if (target == null && Time.time >= nextSearch)
        {
            nextSearch = Time.time + AsuraTerritoryMember.SearchInterval(this, 0.25f);
            CreatureSpatialQuery.NearbyCombat(gameObject.scene, AimPosition, AsuraTerritoryMember.DetectionRange(this, 20f), nearby, indices);
            float best = float.PositiveInfinity;
            foreach (var candidate in nearby)
            {
                if (!Valid(candidate)) continue;
                float d = (candidate.AimPosition - AimPosition).sqrMagnitude;
                if (d < best && CreatureSpatialQuery.Visible(this, candidate, AimPosition, ref hits)) { best = d; target = candidate; }
            }
        }
        if (target == null) { if(!AsuraTerritoryMember.TryMarch(this,motor,speed))motor.Stop(); return; }
        Vector3 delta = target.AimPosition - AimPosition;
        motor.SetIntent(delta.normalized * speed * AsuraBreachMomentum.Speed(this), delta);
        if (CreatureSpatialQuery.TryGetSolid(target, out var solid) && CreatureSpatialQuery.TryGetSolid(this, out var own))
        {
            Vector3 point = solid.ClosestPoint(own.bounds.center);
            if ((point - own.ClosestPoint(point)).sqrMagnitude <= triggerGap * triggerGap && CreatureSpatialQuery.Visible(this, target, AimPosition, ref hits))
            { Armed = true; fuse = fuseSeconds; motor.Stop(); }
        }
    }
    private bool Valid(ICombatTarget other) => CombatTarget.Eligible(this, other) && (!(TryGetComponent<AsuraTerritoryMember>(out _)) || (other is Creature c && (AsuraTerritory.IsFighter(c) || (c is AsuraLinkage link && !link.Permanent)))) &&
        (other.AimPosition - AimPosition).sqrMagnitude < Mathf.Pow(AsuraTerritoryMember.DetectionRange(this, 25f, true),2) && CreatureSpatialQuery.TryGetSolid(other, out _);
    private void Detonate()
    {
        detonated = true; Armed = false; Lit = false;
        ExplosionResolver.Request(gameObject.scene, AimPosition, 2.8f, 45f * AsuraBreachMomentum.Damage(this) * Random.Range(0.75f, 1.25f), 9f, this);
        Die();
    }

    /// <summary>Lights the fuse from outside, or resets a lit one to this long. Picking it up no longer disarms it,
    /// so it can be carried and thrown before it goes off.</summary>
    public void LightFuse(float seconds)
    {
        if (detonated || IsDead) return;
        fuse = seconds;
        Lit = true; Armed = true; spent = false;
        motor.Stop();
    }

    public float FuseLeft => Lit || Armed ? fuse : 0f;
    private void Disarm() { Armed = false; Lit = false; spent = true; motor.Stop(); }
    protected override void OnCarryStarted() { if (!Lit) Disarm(); }
    protected override void OnCaptureStarted() => Disarm();
    protected override void OnSimulationChanged() { if (!SimulationEnabled) motor.Stop(); }
    protected override void OnDeath() { Armed = false; Lit = false; motor.Stop(); }
}



