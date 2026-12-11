using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Code-built bodies for the four Asura fighters, so each one's job reads from its shape (visual only: colliders,
/// combat timing and the motor are untouched; added by <see cref="AsuraPresentation"/>).
/// <list type="bullet">
/// <item>Melee, "knuckle brute": a hunched sack of a torso with no head, a grimacing glow slit and three eyes, walking
/// on two huge knuckled fists. Fists come up when it closes in, cock back on the windup and piston out on the hit
/// (alternating fists).</item>
/// <item>Ranged, "spitting stalk": an ammunition sac on three insect stilts, carrying glowing blisters (its shots).
/// A vertebra neck arches over its back like a scorpion tail and ends in a toothed funnel that aims; on the windup a
/// bead of light runs up the neck, bulging it; on the shot the funnel flares and one blister empties and slowly refills.</item>
/// <item>General, "mortar matriarch": a heavy dome on four stumps, bone plates on its back and a crown of horns. Its
/// front is a fleshy maw held shut by six bone claws, with the blast core it drops on death glowing inside. On the windup
/// the claws open and the core heats white; the shot kicks the maw back.</item>
/// <item>Rolling bomber, "fuse pillbug": curled armour plates round a glowing core, an eye at each hub. Armed, the plates
/// bristle open and the core flickers white-hot; spent (carried), it goes dark.</item>
/// </list>
/// Everything hangs under the prefab's "Visual", so AsuraPresentation's recoil, jab and roll still apply.
/// The placeholder cubes/spheres are hidden, not removed.
/// </summary>
[DisallowMultipleComponent]
public sealed class AsuraBody : MonoBehaviour
{
    enum Kind { Melee, Ranged, General, Rolling }
    enum Role { Skin, Bone, Flesh, Glow }

    static readonly int CenterId = Shader.PropertyToID("_Center");
    static readonly int ActivityId = Shader.PropertyToID("_Activity");
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    Kind kind;
    Creature creature;
    AsuraMotor motor;
    CreatureCombat combat;
    RollingAsura roller;
    Transform visual, pivot, body;
    readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
    readonly List<Role> roles = new List<Role>();
    MeshRenderer key;
    MaterialPropertyBlock block, glowBlock;
    CreaturePolarity shownPolarity = (CreaturePolarity)(-1);
    bool shownDead, primed;
    float clock, stride, ready, dead, carried, windup, punch, lastWindupStart = -1f;
    int seenReleases, punchSide;
    Vector3 lastPosition;

    // Melee
    Transform torso;
    readonly Transform[] shoulders = new Transform[2], fists = new Transform[2], hips = new Transform[4];
    readonly float[] armAngle = new float[2];
    static readonly float[] FistSize = { 0.82f, 1.28f };   // lopsided: one small fist, one hammer

    // Ranged
    Transform sac, head, bead;
    MeshRenderer beadRenderer, mouthGlow;
    readonly List<Transform> neck = new List<Transform>();
    readonly List<Transform> blisters = new List<Transform>();
    readonly List<Transform> teeth = new List<Transform>();
    float reload = 1f;
    int blisterIndex;
    readonly Vector3[] neckPath = new Vector3[4];

    // General
    Transform maw;
    MeshRenderer core;
    readonly List<Transform> claws = new List<Transform>();
    float clawOpen, kick;

    // Rolling
    readonly List<Transform> plates = new List<Transform>();
    float armed;

    const float MeleeArmRest = 12f;

    void Start()
    {
        creature = GetComponent<Creature>();
        if (creature is MeleeAsura) kind = Kind.Melee;
        else if (creature is RangedAsura) kind = Kind.Ranged;
        else if (creature is GeneralAsura) kind = Kind.General;
        else if (creature is RollingAsura r) { kind = Kind.Rolling; roller = r; }
        else { enabled = false; return; }
        visual = transform.Find("Visual");
        if (visual == null) { enabled = false; return; }
        motor = GetComponent<AsuraMotor>();
        combat = GetComponent<CreatureCombat>();
        pivot = transform.Find("Firing Pivot");
        block = new MaterialPropertyBlock();
        glowBlock = new MaterialPropertyBlock();

        // Hide the placeholder shapes (they keep their transforms, which other scripts may move).
        foreach (var old in visual.GetComponentsInChildren<Renderer>(true)) old.enabled = false;
        if (pivot != null) foreach (var old in pivot.GetComponentsInChildren<Renderer>(true)) old.enabled = false;

        body = AsuraLook.Joint("Asura body", visual, Vector3.zero, Quaternion.identity);
        switch (kind)
        {
            case Kind.Melee: BuildMelee(); break;
            case Kind.Ranged: BuildRanged(); break;
            case Kind.General: BuildGeneral(); break;
            default: BuildRolling(); break;
        }
        MergeStaticParts();
        if (combat != null) seenReleases = combat.Releases;
        lastPosition = transform.position;
        clock = (GetInstanceID() & 255) * 0.37f;
        ApplyPalette();
        Tick(0f);
    }

    MeshRenderer Add(MeshRenderer renderer, Role role)
    {
        renderers.Add(renderer);
        roles.Add(role);
        return renderer;
    }

    MeshRenderer Part(string name, Transform parent, Mesh mesh, Role role, Vector3 position, Quaternion rotation, bool shadows = false) =>
        Add(AsuraLook.Part(name, parent, mesh, null, position, rotation, shadows), role);

    MeshRenderer Glow(string name, Transform parent, Vector3 position, float size) =>
        Add(AsuraLook.Bead(name, parent, null, position, size), Role.Glow);

    /// <summary>
    /// Under each joint, parts of the same material that are not animated on their own become one renderer.
    /// Animated pieces (the key body, blisters, beads, cores, throat light) stay separate.
    /// </summary>
    void MergeStaticParts()
    {
        var keep = new HashSet<MeshRenderer> { key, beadRenderer, mouthGlow, core };
        foreach (var b in blisters) keep.Add(b.GetComponent<MeshRenderer>());
        var joints = new List<Transform>(body.GetComponentsInChildren<Transform>());
        for (int j = 0; j < joints.Count; j++)
        {
            Transform joint = joints[j];
            for (int role = 0; role < 4; role++)
            {
                var group = new List<MeshRenderer>();
                for (int i = 0; i < renderers.Count; i++)
                    if ((int)roles[i] == role && renderers[i] != null && renderers[i].transform.parent == joint &&
                        renderers[i].transform.childCount == 0 && !keep.Contains(renderers[i]))
                        group.Add(renderers[i]);
                if (group.Count < 2) continue;
                // Same kind, same build order: the joint's index among the body's transforms names it.
                var mesh = AsuraLook.Merged(kind + " joint " + j + " role " + role, group, joint);
                bool shadows = group.Exists(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off);
                foreach (var r in group)
                {
                    int index = renderers.IndexOf(r);
                    renderers.RemoveAt(index);
                    roles.RemoveAt(index);
                    Destroy(r.gameObject);
                }
                Add(AsuraLook.Part("Merged " + (Role)role, joint, mesh, null, Vector3.zero, Quaternion.identity, shadows), (Role)role);
            }
        }
    }

    void ApplyPalette()
    {
        bool isDead = creature.IsDead || (roller != null && roller.Spent);
        if (creature.Polarity == shownPolarity && isDead == shownDead) return;
        shownPolarity = creature.Polarity;
        shownDead = isDead;
        var p = AsuraLook.For(shownPolarity, isDead);
        for (int i = 0; i < renderers.Count; i++)
            if (renderers[i] != null)
                renderers[i].sharedMaterial = roles[i] == Role.Skin ? p.Skin : roles[i] == Role.Bone ? p.Bone : roles[i] == Role.Flesh ? p.Flesh : p.Glow;
    }

    /// <summary>A closed ring (lip) round the Z axis.</summary>
    static Mesh Ring(string key, float radius, float thickness)
    {
        var points = new Vector3[17];
        for (int i = 0; i < points.Length; i++)
        {
            float a = i / 16f * Mathf.PI * 2f;
            points[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius * (1f + 0.06f * Mathf.Sin(a * 5f));
        }
        return AsuraLook.Tube(key, points, t => thickness, 33, 6, 0f, false);
    }

    // ------------------------------------------------------------------ Melee

    // Broad, lopsided shoulders over a pinched belly, a hump that hides the head.
    static float MeleeTorsoShape(Vector3 d) =>
        1f + 0.3f * Mathf.Max(0f, d.y) * Mathf.Max(0f, d.z + 0.3f) + 0.32f * Mathf.Max(0f, d.y + 0.2f) * Mathf.Abs(d.x) * (d.x > 0f ? 1.25f : 0.8f)
           - 0.22f * Mathf.Max(0f, -d.y) * (1f - Mathf.Abs(d.x));
    static readonly Vector3 MeleeTorsoScale = new Vector3(0.48f, 0.38f, 0.36f);

    void BuildMelee()
    {
        torso = AsuraLook.Joint("Torso", body, new Vector3(0f, 0.6f, -0.05f), Quaternion.Euler(24f, 0f, 0f));
        key = Part("Torso skin", torso, AsuraLook.Lumpy("melee torso", MeleeTorsoScale, 0.09f, 1.3f, MeleeTorsoShape), Role.Skin, Vector3.zero, Quaternion.identity, true);
        Vector3 Surface(Vector3 d, float lift) => AsuraLook.OnSurface(d, MeleeTorsoScale, 0.09f, 1.3f, MeleeTorsoShape, lift);

        // No head: a vertical maw splits the chest, fringed with small bone teeth and glowing inside.
        var lips = new Vector3[8];
        var slit = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            float u = i / 7f;
            float y = 0.35f - 1.05f * u;
            Vector3 d = new Vector3(0.06f * Mathf.Sin(u * 5f), y, 1f);
            lips[i] = Surface(d, -0.01f);
            slit[i] = Surface(d, 0.012f);
        }
        Part("Chest maw lips", torso, AsuraLook.Tube("melee maw lips", lips, t => 0.012f + 0.075f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t)), 14, 8), Role.Flesh, Vector3.zero, Quaternion.identity);
        Add(AsuraLook.Part("Chest maw", torso, AsuraLook.Tube("melee maw slit", slit, t => 0.004f + 0.03f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t)), 14, 6), null, Vector3.zero, Quaternion.identity), Role.Glow);
        var fang = AsuraLook.Tube("melee fang", new[] { Vector3.zero, new Vector3(0f, 0.04f, 0.015f), new Vector3(0f, 0.075f, 0.04f) }, t => Mathf.Lerp(0.018f, 0.002f, t), 6, 5);
        for (int i = 1; i < 7; i++)
            for (int side = -1; side <= 1; side += 2)
            {
                float u = i / 7f;
                Vector3 d = new Vector3(0.06f * Mathf.Sin(u * 5f) + side * 0.13f * Mathf.Sin(Mathf.PI * u), 0.35f - 1.05f * u, 1f);
                Part("Fang", torso, fang, Role.Bone, Surface(d, -0.005f), Quaternion.LookRotation(Vector3.forward, new Vector3(-side, 0f, 0f)) * Quaternion.Euler(0f, 0f, 0f));
            }
        // A crust of small eyes over the hump, more on the big-fisted side.
        Vector3[] eyeAt = { new Vector3(0.1f, 0.62f, 0.75f), new Vector3(0.3f, 0.5f, 0.75f), new Vector3(0.45f, 0.62f, 0.5f), new Vector3(-0.2f, 0.58f, 0.8f), new Vector3(0.22f, 0.78f, 0.5f), new Vector3(-0.38f, 0.45f, 0.75f) };
        for (int i = 0; i < eyeAt.Length; i++)
            Glow("Eye", torso, Surface(eyeAt[i], 0.005f), i < 2 ? 0.06f : 0.035f + 0.01f * (i % 2));

        var spur = AsuraLook.Tube("melee spur", new[] { Vector3.zero, new Vector3(0f, 0.1f, -0.02f), new Vector3(0f, 0.19f, -0.08f) }, t => Mathf.Lerp(0.05f, 0.004f, t), 8, 6);
        Vector3[] back = { new Vector3(0.25f, 1f, -0.1f), new Vector3(0.05f, 0.85f, -0.5f), new Vector3(-0.05f, 0.5f, -0.85f), new Vector3(0f, 0.1f, -1f), new Vector3(0.6f, 0.7f, -0.3f) };
        for (int i = 0; i < back.Length; i++)
            Part("Back spur", torso, spur, Role.Bone, Surface(back[i], -0.02f), Quaternion.FromToRotation(Vector3.up, back[i].normalized)).transform.localScale = Vector3.one * (1.2f + 0.5f * Mathf.Abs(Mathf.Sin(i * 1.7f)));

        var leg = AsuraLook.Tube("melee leg", new[] { Vector3.zero, new Vector3(0f, -0.14f, 0.04f), new Vector3(0f, -0.26f, 0f) }, t => Mathf.Lerp(0.1f, 0.07f, t));
        var foot = AsuraLook.Lumpy("melee foot", new Vector3(0.1f, 0.05f, 0.14f), 0.1f, 2.7f);
        for (int s = 0; s < 2; s++)
        {
            float side = s == 0 ? -1f : 1f;
            hips[s] = AsuraLook.Joint("Hip", body, new Vector3(side * 0.17f, 0.32f, -0.12f), Quaternion.identity);
            Part("Leg", hips[s], leg, Role.Skin, Vector3.zero, Quaternion.identity);
            Part("Foot", hips[s], foot, Role.Bone, new Vector3(0f, -0.28f, 0.04f), Quaternion.identity);
        }

        // Fists: a knuckle-plate of bone across the front with spikes, the hitting face.
        var fist = AsuraLook.Lumpy("melee fist", new Vector3(0.2f, 0.17f, 0.21f), 0.12f, 2.1f, d => 1f + 0.16f * Mathf.Max(0f, d.z));
        var plate = AsuraLook.Lumpy("melee knuckle plate", new Vector3(0.21f, 0.11f, 0.06f), 0.12f, 3.3f, d => 1f + 0.2f * Mathf.Abs(d.x));
        var spike = AsuraLook.Tube("melee knuckle spike", new[] { Vector3.zero, new Vector3(0f, 0f, 0.06f), new Vector3(0f, 0.01f, 0.11f) }, t => Mathf.Lerp(0.03f, 0.003f, t), 6, 6);
        for (int s = 0; s < 2; s++)
        {
            float side = s == 0 ? -1f : 1f;
            shoulders[s] = AsuraLook.Joint("Shoulder", body, new Vector3(side * (0.38f + 0.05f * s), 0.72f + 0.08f * s, 0.02f), Quaternion.identity);
            var arm = AsuraLook.Tube(s == 0 ? "melee arm L" : "melee arm R",
                new[] { Vector3.zero, new Vector3(side * 0.1f, -0.16f, 0.06f), new Vector3(side * 0.13f, -0.38f, 0.16f) }, t => Mathf.Lerp(0.13f, 0.09f, t));
            Part("Arm", shoulders[s], arm, Role.Skin, Vector3.zero, Quaternion.identity);
            fists[s] = AsuraLook.Joint("Fist", shoulders[s], new Vector3(side * 0.14f, -0.42f, 0.2f), Quaternion.identity);
            Part("Fist", fists[s], fist, Role.Skin, Vector3.zero, Quaternion.identity, true);
            Part("Knuckle plate", fists[s], plate, Role.Bone, new Vector3(0f, 0.02f, 0.2f), Quaternion.Euler(-10f, 0f, 0f));
            for (int k = 0; k < 3; k++)
                Part("Knuckle spike", fists[s], spike, Role.Bone, new Vector3(-0.1f + 0.1f * k, 0.05f - Mathf.Abs(k - 1) * 0.02f, 0.24f), Quaternion.Euler(-8f, (k - 1) * 18f, 0f));
            Part("Forearm guard", shoulders[s], spur, Role.Bone, new Vector3(side * 0.12f, -0.3f, 0.06f), Quaternion.Euler(-150f, 0f, side * 10f));
            if (s == 1)
            {
                // The hammer arm wears a cracked bone pauldron with a horn.
                Part("Pauldron", shoulders[s], AsuraLook.Lumpy("melee pauldron", new Vector3(0.2f, 0.09f, 0.22f), 0.2f, 4.4f, d => 1f + 0.3f * Mathf.Max(0f, d.y)),
                    Role.Bone, new Vector3(0.03f, 0.06f, 0f), Quaternion.Euler(0f, 0f, -25f), true);
                Part("Pauldron horn", shoulders[s], spur, Role.Bone, new Vector3(0.08f, 0.12f, -0.02f), Quaternion.Euler(0f, 0f, -35f)).transform.localScale = Vector3.one * 1.6f;
            }
            armAngle[s] = MeleeArmRest;
        }
    }

    void AnimateMelee(float dt, bool moving)
    {
        float walk = moving ? Mathf.Sin(stride) : 0f;
        for (int s = 0; s < 2; s++)
        {
            float side = s == 0 ? 1f : -1f;
            hips[s].localRotation = Quaternion.Euler(walk * side * 28f * (1f - dead), 0f, 0f);
            // Knuckle walk: each fist swings against the leg on its side; up into a guard when fighting.
            float target = Mathf.Lerp(MeleeArmRest - walk * side * 22f, 38f, ready);
            target = Mathf.Lerp(target, -32f, windup);                                 // cocked back
            if (s == punchSide) target = Mathf.Lerp(target, 92f, punch);             // the hit
            else target = Mathf.Lerp(target, -8f, punch);
            target = Mathf.Lerp(target, 4f + Mathf.Sin(clock * 3f + s) * 8f, carried); // dangling
            target = Mathf.Lerp(target, 62f, dead);
            armAngle[s] = s == punchSide && punch > 0.6f ? target : Mathf.Lerp(armAngle[s], target, 1f - Mathf.Exp(-18f * dt));
            shoulders[s].localRotation = Quaternion.Euler(-armAngle[s], 0f, side * 6f * ready);
            float swell = 1f + 0.22f * windup + 0.12f * (s == punchSide ? punch : 0f) + 0.03f * Mathf.Sin(clock * 5f + s * 2f) * ready;
            fists[s].localScale = Vector3.one * swell * FistSize[s];
        }
        float breathe = 1f + 0.025f * Mathf.Sin(clock * 2.2f);
        torso.localScale = new Vector3(2f - breathe, breathe, 1f);
        torso.localRotation = Quaternion.Euler(24f + 8f * ready + 6f * windup - 10f * punch + 30f * dead, 0f, -7f + (punchSide == 1 ? -5f : 5f) * punch);
    }

    // ------------------------------------------------------------------ Ranged

    static readonly Vector3 SacScale = new Vector3(0.27f, 0.25f, 0.31f);
    static float SacShape(Vector3 d) => 1f + 0.12f * Mathf.Max(0f, -d.y) + 0.08f * Mathf.Max(0f, -d.z);

    void BuildRanged()
    {
        sac = AsuraLook.Joint("Sac", body, new Vector3(0f, 0.42f, -0.06f), Quaternion.identity);
        key = Part("Sac skin", sac, AsuraLook.Lumpy("ranged sac", SacScale, 0.1f, 4.2f, SacShape), Role.Skin, Vector3.zero, Quaternion.identity, true);
        Vector3[] blisterAt = { new Vector3(-0.7f, 0.45f, -0.45f), new Vector3(0.7f, 0.4f, -0.5f), new Vector3(0f, 0.35f, -0.95f), new Vector3(-0.2f, -0.1f, -1f) };
        var rim = AsuraLook.Lumpy("ranged blister rim", new Vector3(0.075f, 0.03f, 0.075f), 0.15f, 5.5f);
        foreach (var d in blisterAt)
        {
            Vector3 at = AsuraLook.OnSurface(d, SacScale, 0.1f, 4.2f, SacShape, -0.01f);
            Part("Blister rim", sac, rim, Role.Flesh, at, Quaternion.FromToRotation(Vector3.up, d.normalized));
            blisters.Add(Glow("Ammo blister", sac, at + d.normalized * 0.015f, 0.1f).transform);
        }

        var leg = AsuraLook.Tube("ranged leg", new[] { Vector3.zero, new Vector3(0f, 0.17f, 0.18f), new Vector3(0f, 0.02f, 0.34f), new Vector3(0f, -0.3f, 0.42f) },
            t => Mathf.Lerp(0.036f, 0.012f, t), 14, 6);
        float[] yaw = { 55f, -55f, 180f };
        for (int k = 0; k < 3; k++)
        {
            Vector3 dir = Quaternion.Euler(0f, yaw[k], 0f) * Vector3.forward;
            hips[k] = AsuraLook.Joint("Hip", body, new Vector3(0f, 0.32f, -0.06f) + dir * 0.17f, Quaternion.Euler(0f, yaw[k], 0f));
            Part("Stilt", hips[k], leg, Role.Bone, Vector3.zero, Quaternion.identity);
        }

        var segment = AsuraLook.Tube("ranged neck", new[] { Vector3.zero, new Vector3(0f, 0f, 0.5f), new Vector3(0f, 0f, 1f) },
            t => 0.75f + 0.25f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t)), 6, 8);
        var collar = AsuraLook.Lumpy("ranged collar", new Vector3(1.25f, 1.25f, 0.3f), 0.08f, 6.6f);
        for (int i = 0; i < 7; i++)
        {
            var joint = AsuraLook.Joint("Neck", body, Vector3.zero, Quaternion.identity);
            Part("Neck skin", joint, segment, Role.Skin, Vector3.zero, Quaternion.identity);
            Part("Vertebra", joint, collar, Role.Bone, Vector3.zero, Quaternion.identity);
            neck.Add(joint);
        }

        head = AsuraLook.Joint("Funnel head", body, new Vector3(0f, 0.8f, 0.3f), Quaternion.identity);
        Part("Funnel", head, AsuraLook.Tube("ranged funnel", new[] { new Vector3(0f, 0f, -0.12f), new Vector3(0f, 0f, 0.02f), new Vector3(0f, 0f, 0.13f) },
            t => 0.055f + 0.085f * t * t, 10, 10, 0f, false), Role.Skin, Vector3.zero, Quaternion.identity);
        Part("Funnel throat", head, AsuraLook.Tube("ranged throat", new[] { new Vector3(0f, 0f, -0.1f), new Vector3(0f, 0f, 0.12f) },
            t => 0.045f + 0.075f * t * t, 6, 10, 2f, false), Role.Flesh, Vector3.zero, Quaternion.identity);
        Part("Funnel lip", head, Ring("ranged lip", 0.138f, 0.018f), Role.Bone, new Vector3(0f, 0f, 0.125f), Quaternion.identity);
        mouthGlow = Glow("Throat light", head, new Vector3(0f, 0f, 0.0f), 0.085f);
        var tooth = AsuraLook.Tube("ranged tooth", new[] { Vector3.zero, new Vector3(0f, 0.025f, 0.04f), new Vector3(0f, 0.02f, 0.08f) }, t => Mathf.Lerp(0.016f, 0.002f, t), 6, 5);
        for (int k = 0; k < 5; k++)
        {
            float a = k * 72f + 36f;
            Vector3 radial = Quaternion.Euler(0f, 0f, a) * Vector3.up;
            var j = AsuraLook.Joint("Tooth", head, radial * 0.13f + Vector3.forward * 0.12f, Quaternion.LookRotation(Vector3.forward, radial));
            Part("Tooth", j, tooth, Role.Bone, Vector3.zero, Quaternion.identity);
            teeth.Add(j);
        }
        Glow("Eye L", head, new Vector3(-0.05f, 0.075f, -0.07f), 0.04f);
        Glow("Eye R", head, new Vector3(0.045f, 0.08f, -0.08f), 0.03f);

        beadRenderer = Glow("Shot bead", body, Vector3.zero, 0.09f);
        bead = beadRenderer.transform;
    }

    void AnimateRanged(float dt, bool moving)
    {
        for (int k = 0; k < 3; k++)
        {
            float phase = stride * 1.3f + k * 2.094f;
            float lift = moving ? Mathf.Max(0f, Mathf.Sin(phase)) : 0f;
            float sweep = moving ? Mathf.Cos(phase) : 0f;
            float hang = carried * (25f + Mathf.Sin(clock * 4f + k) * 10f);
            hips[k].localRotation = Quaternion.Euler(0f, (k == 0 ? 55f : k == 1 ? -55f : 180f) + sweep * 14f, 0f) * Quaternion.Euler(-lift * 22f + hang - dead * 30f, 0f, 0f);
        }
        sac.localPosition = new Vector3(0f, 0.42f - 0.12f * dead + (moving ? Mathf.Abs(Mathf.Sin(stride * 1.3f)) * 0.02f : 0f), -0.06f);
        float breathe = 1f + 0.03f * Mathf.Sin(clock * 2.6f);
        sac.localScale = new Vector3(breathe, 2f - breathe, breathe);

        // Aim: the funnel sits just behind the real muzzle, so the shot leaves its mouth.
        Vector3 forward = Vector3.forward, mouth = new Vector3(0f, 0.8f, 0.4f);
        if (pivot != null)
        {
            forward = visual.InverseTransformDirection(pivot.forward).normalized;
            mouth = visual.InverseTransformPoint(pivot.TransformPoint(new Vector3(0f, 0f, 0.42f)));
        }
        if (!(ready > 0.01f)) forward = Vector3.Slerp(forward, Vector3.forward, 0.5f);
        Vector3 droop = new Vector3(0f, 0.15f, 0.42f);
        mouth = Vector3.Lerp(mouth, droop, dead);
        forward = Vector3.Slerp(forward, new Vector3(0f, -0.8f, 0.6f).normalized, dead).normalized;
        Vector3 basePoint = sac.localPosition + new Vector3(0f, 0.2f, -0.06f);
        float sway = Mathf.Sin(clock * 1.7f) * 0.03f * (1f - ready);
        neckPath[0] = basePoint;
        neckPath[1] = basePoint + new Vector3(sway, 0.34f, -0.16f) * (1f - 0.6f * dead);
        neckPath[2] = mouth - forward * 0.2f + new Vector3(-sway, 0.22f, 0f) * (1f - dead);
        neckPath[3] = mouth - forward * 0.1f;
        float beadT = windup > 0f ? windup : -1f;
        for (int i = 0; i < neck.Count; i++)
        {
            float t0 = i / (float)neck.Count, t1 = (i + 1f) / neck.Count;
            Vector3 a = AsuraLook.Curve(neckPath, t0), b = AsuraLook.Curve(neckPath, t1);
            Vector3 along = b - a;
            float length = Mathf.Max(0.01f, along.magnitude) * 1.15f;
            float tm = (t0 + t1) * 0.5f;
            float bulge = beadT >= 0f ? 0.75f * Mathf.Exp(-Mathf.Pow((tm - beadT) / 0.12f, 2f)) : 0f;
            float r = Mathf.Lerp(0.062f, 0.045f, tm) * (1f + bulge);
            neck[i].localPosition = a;
            neck[i].localRotation = Quaternion.LookRotation(along.sqrMagnitude > 1e-8f ? along : Vector3.up, Vector3.up);
            neck[i].localScale = new Vector3(r, r, length);
        }
        head.localPosition = neckPath[3];
        head.localRotation = Quaternion.LookRotation(forward, Vector3.up);
        float flare = 1f + 0.4f * punch + 0.1f * windup;
        head.localScale = Vector3.one * flare;
        for (int k = 0; k < teeth.Count; k++)
            teeth[k].localScale = Vector3.one * (1f + 0.5f * punch);
        mouthGlow.transform.localScale = Vector3.one * (0.06f + 0.06f * windup + 0.1f * punch);

        bool showBead = beadT >= 0f;
        beadRenderer.enabled = showBead;
        if (showBead) bead.localPosition = AsuraLook.Curve(neckPath, beadT);

        reload = Mathf.MoveTowards(reload, 1f, dt / 1.1f);
        for (int i = 0; i < blisters.Count; i++)
        {
            float fill = i == blisterIndex ? Mathf.SmoothStep(0.2f, 1f, reload) : 1f;
            float throb = 1f + 0.08f * Mathf.Sin(clock * 6f + i * 1.7f) * ready;
            blisters[i].localScale = Vector3.one * 0.1f * fill * throb * (1f - 0.6f * dead);
        }
    }

    void RangedShot()
    {
        blisterIndex = (blisterIndex + 1) % Mathf.Max(1, blisters.Count);
        reload = 0f;
    }

    // ------------------------------------------------------------------ General

    static readonly Vector3 DomeScale = new Vector3(0.86f, 0.62f, 0.78f);
    static float DomeShape(Vector3 d) => 1f + 0.12f * Mathf.Max(0f, d.y) - 0.2f * d.y * d.y * (d.y < 0f ? 1f : 0f) + 0.06f * Mathf.Max(0f, -d.z);

    void BuildGeneral()
    {
        torso = AsuraLook.Joint("Dome", body, new Vector3(0f, 0.98f, -0.08f), Quaternion.identity);
        key = Part("Dome skin", torso, AsuraLook.Lumpy("general dome", DomeScale, 0.1f, 5.5f, DomeShape), Role.Skin, Vector3.zero, Quaternion.identity, true);
        Vector3 Surface(Vector3 d, float lift) => AsuraLook.OnSurface(d, DomeScale, 0.1f, 5.5f, DomeShape, lift);

        var plate = AsuraLook.Lumpy("general plate", new Vector3(0.42f, 0.07f, 0.34f), 0.15f, 6.1f, d => 1f + 0.4f * Mathf.Max(0f, d.y) * (1f - d.x * d.x));
        Vector3[] plateAt = { new Vector3(0f, 1f, -0.15f), new Vector3(-0.62f, 0.8f, -0.35f), new Vector3(0.62f, 0.78f, -0.38f), new Vector3(0f, 0.65f, -0.9f), new Vector3(-0.35f, 0.9f, 0.3f) };
        for (int i = 0; i < plateAt.Length; i++)
            Part("Back plate", torso, plate, Role.Bone, Surface(plateAt[i], -0.015f), Quaternion.FromToRotation(Vector3.up, plateAt[i].normalized) * Quaternion.Euler(0f, i * 37f, 0f), true);

        var horn = AsuraLook.Tube("general horn", new[] { Vector3.zero, new Vector3(0f, 0.2f, 0.04f), new Vector3(0f, 0.36f, 0.14f), new Vector3(0f, 0.44f, 0.27f) }, t => Mathf.Lerp(0.07f, 0.006f, t), 12, 7);
        float[] hornAt = { -165f, -128f, -95f, 95f, 128f, 165f, 180f, -60f, 60f };
        for (int i = 0; i < hornAt.Length; i++)
        {
            float a = hornAt[i] * Mathf.Deg2Rad;
            Vector3 outward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            Vector3 d = (outward * 0.62f + Vector3.up * 0.8f).normalized;
            var j = AsuraLook.Joint("Horn", torso, Surface(d, -0.03f), Quaternion.LookRotation(outward, d));
            j.localScale = Vector3.one * (0.75f + 0.45f * Mathf.Abs(Mathf.Sin(i * 2.3f)));
            Part("Horn", j, horn, Role.Bone, Vector3.zero, Quaternion.identity);
        }
        for (int i = 0; i < 6; i++)
        {
            float x = -0.5f + i * 0.2f;
            Glow("Brow eye", torso, Surface(new Vector3(x, 0.5f - Mathf.Abs(x) * 0.25f, 0.85f), 0.01f), i % 2 == 0 ? 0.085f : 0.06f);
        }

        var leg = AsuraLook.Tube("general leg", new[] { Vector3.zero, new Vector3(0f, -0.26f, 0.03f), new Vector3(0f, -0.48f, 0f) }, t => Mathf.Lerp(0.2f, 0.15f, t) + 0.02f * Mathf.Sin(t * 9f));
        var pad = AsuraLook.Lumpy("general foot", new Vector3(0.22f, 0.08f, 0.25f), 0.12f, 7.1f);
        var ring = AsuraLook.Lumpy("general leg ring", new Vector3(0.22f, 0.05f, 0.22f), 0.1f, 7.7f);
        for (int k = 0; k < 4; k++)
        {
            float x = k % 2 == 0 ? -0.52f : 0.52f, z = k < 2 ? 0.38f : -0.42f;
            hips[k] = AsuraLook.Joint("Hip", body, new Vector3(x, 0.56f, z), Quaternion.identity);
            Part("Leg", hips[k], leg, Role.Skin, Vector3.zero, Quaternion.identity, true);
            Part("Leg ring", hips[k], ring, Role.Bone, new Vector3(0f, -0.3f, 0.02f), Quaternion.identity);
            Part("Foot pad", hips[k], pad, Role.Bone, new Vector3(0f, -0.5f, 0.03f), Quaternion.identity);
        }

        // The maw rides the firing pivot (aimed by combat); its mouth is just behind the real muzzle.
        maw = AsuraLook.Joint("Maw", body, new Vector3(0f, 1.17f, 0.55f), Quaternion.identity);
        Part("Maw flesh", maw, AsuraLook.Tube("general maw", new[] { new Vector3(0f, 0f, -0.3f), new Vector3(0f, 0f, 0.02f), new Vector3(0f, 0f, 0.3f) },
            t => 0.2f + 0.12f * t * t, 10, 12, 1f, false), Role.Skin, Vector3.zero, Quaternion.identity);
        Part("Maw throat", maw, AsuraLook.Tube("general throat", new[] { new Vector3(0f, 0f, -0.28f), new Vector3(0f, 0f, 0.26f) },
            t => 0.17f + 0.1f * t * t, 6, 12, 2f, false), Role.Flesh, Vector3.zero, Quaternion.identity);
        Part("Maw lip", maw, Ring("general lip", 0.32f, 0.045f), Role.Bone, new Vector3(0f, 0f, 0.29f), Quaternion.identity);
        core = Add(AsuraLook.Bead("Blast core", maw, null, new Vector3(0f, 0f, -0.08f), 0.4f), Role.Glow);
        var claw = AsuraLook.Tube("general claw", new[] { Vector3.zero, new Vector3(0f, 0.08f, 0.12f), new Vector3(0f, 0.05f, 0.27f), new Vector3(0f, -0.06f, 0.36f) },
            t => Mathf.Lerp(0.055f, 0.01f, t), 12, 7);
        for (int k = 0; k < 6; k++)
        {
            Vector3 radial = Quaternion.Euler(0f, 0f, k * 60f + 30f) * Vector3.up;
            var j = AsuraLook.Joint("Claw", maw, radial * 0.3f + Vector3.forward * 0.18f, Quaternion.LookRotation(Vector3.forward, radial));
            Part("Claw", j, claw, Role.Bone, Vector3.zero, Quaternion.identity);
            claws.Add(j);
        }
    }

    void AnimateGeneral(float dt, bool moving)
    {
        for (int k = 0; k < 4; k++)
        {
            bool pairA = k == 0 || k == 3;
            float swing = moving ? Mathf.Sin(stride * 0.8f + (pairA ? 0f : Mathf.PI)) : 0f;
            hips[k].localRotation = Quaternion.Euler(swing * 18f * (1f - dead) + carried * Mathf.Sin(clock * 2f + k) * 12f, 0f, (k % 2 == 0 ? -1f : 1f) * 25f * dead);
        }
        float heave = moving ? Mathf.Abs(Mathf.Sin(stride * 0.8f)) * 0.03f : 0f;
        float breathe = 1f + 0.02f * Mathf.Sin(clock * 1.6f);
        torso.localPosition = new Vector3(0f, 0.98f + heave - 0.28f * dead, -0.08f);
        torso.localScale = new Vector3(breathe, 2f - breathe, breathe);

        Vector3 forward = Vector3.forward, at = new Vector3(0f, 1.17f, 0.55f);
        if (pivot != null)
        {
            forward = visual.InverseTransformDirection(pivot.forward).normalized;
            at = visual.InverseTransformPoint(pivot.TransformPoint(new Vector3(0f, 0f, 0.55f)));
        }
        kick = Mathf.MoveTowards(kick, 0f, dt * 2.5f);
        maw.localPosition = at - forward * (0.16f * kick) + Vector3.down * 0.25f * dead;
        maw.localRotation = Quaternion.LookRotation(Vector3.Slerp(forward, Vector3.down, 0.35f * dead), Vector3.up);
        maw.localScale = Vector3.one * (1f + 0.15f * windup + 0.1f * kick);

        // Claws: clenched at rest, part a little when fighting, wide on the windup, flared by the shot.
        float target = Mathf.Max(0.15f * ready, Mathf.Max(windup, kick)) * (1f - dead);
        clawOpen = Mathf.Lerp(clawOpen, target, 1f - Mathf.Exp(-10f * dt));
        for (int k = 0; k < claws.Count; k++)
            claws[k].localRotation = Quaternion.LookRotation(Vector3.forward, Quaternion.Euler(0f, 0f, k * 60f + 30f) * Vector3.up) *
                Quaternion.Euler(Mathf.Lerp(28f, -40f, clawOpen) + Mathf.Sin(clock * 3f + k) * 3f, 0f, 0f);

        float heat = Mathf.Clamp01(0.35f + 0.15f * Mathf.Sin(clock * 3f) + 0.25f * ready + windup * 0.9f - kick * 0.4f) * (1f - dead);
        Color c = Color.Lerp(AsuraLook.CoreColor * 0.4f, new Color(3.2f, 2.6f, 1.6f), windup) * Mathf.Lerp(0.5f, 1.4f, heat);
        glowBlock.SetColor(ColorId, c);
        glowBlock.SetColor(BaseColorId, c);
        core.SetPropertyBlock(glowBlock);
        core.transform.localScale = Vector3.one * (0.36f + 0.1f * windup + 0.03f * Mathf.Sin(clock * 6f));
    }

    // ------------------------------------------------------------------ Rolling

    void BuildRolling()
    {
        core = Add(AsuraLook.Bead("Fuse core", body, null, Vector3.zero, 0.76f), Role.Glow);
        key = core;
        var plate = AsuraLook.Plate("roll plate", 0.43f, 0.4f, 0.64f, 0.05f);
        for (int k = 0; k < 8; k++)
        {
            var j = AsuraLook.Joint("Plate", body, Vector3.zero, Quaternion.Euler(k * 45f, 0f, 0f));
            Part("Armour plate", j, plate, Role.Bone, Vector3.zero, Quaternion.identity, true);
            plates.Add(j);
        }
        var hub = AsuraLook.Lumpy("roll hub", new Vector3(0.07f, 0.2f, 0.2f), 0.12f, 8.3f);
        for (int s = -1; s <= 1; s += 2)
        {
            Part("Hub", body, hub, Role.Skin, new Vector3(s * 0.37f, 0f, 0f), Quaternion.identity);
            Glow("Hub eye", body, new Vector3(s * 0.43f, 0f, 0f), 0.12f);
        }
    }

    void AnimateRolling(float dt)
    {
        bool isArmed = roller.Armed;
        armed = Mathf.MoveTowards(armed, isArmed ? 1f : 0f, dt * 6f);
        float flicker = isArmed ? Mathf.PingPong(Time.time * 14f, 1f) : 0f;
        for (int k = 0; k < plates.Count; k++)
        {
            Quaternion around = Quaternion.Euler(k * 45f, 0f, 0f);
            float lift = armed * (0.06f + 0.04f * Mathf.Sin(clock * 30f + k * 1.9f)) + 0.008f * Mathf.Sin(clock * 2f + k);
            plates[k].localPosition = around * Vector3.up * lift;
            plates[k].localRotation = around * Quaternion.Euler(-armed * 14f, 0f, 0f);
        }
        float pulse = 0.5f + 0.5f * Mathf.Sin(clock * 3f);
        Color baseColor = AsuraLook.For(creature.Polarity, false).GlowColor;
        Color c = roller.Spent || creature.IsDead ? new Color(0.08f, 0.08f, 0.08f) : Color.Lerp(baseColor * (0.35f + 0.25f * pulse), new Color(4f, 3.4f, 2.4f), armed * (0.5f + 0.5f * flicker));
        glowBlock.SetColor(ColorId, c);
        glowBlock.SetColor(BaseColorId, c);
        core.SetPropertyBlock(glowBlock);
        core.transform.localScale = Vector3.one * (0.76f + 0.06f * armed);
    }

    // ------------------------------------------------------------------ Shared

    void Update() => Tick(Time.deltaTime);

    void Tick(float dt)
    {
        if (key == null) return;
        bool isCarried = creature.IsCarried || creature.IsBubbleCaptured;
        if (primed && (CreatureSimulation.IsDistanceDormant(creature) || (!key.isVisible && !isCarried))) return;
        primed = true;
        ApplyPalette();
        clock += dt;

        float moved = Vector3.ProjectOnPlane(transform.position - lastPosition, Vector3.up).magnitude;
        lastPosition = transform.position;
        bool moving = motor != null && motor.Locomoting && creature.SimulationEnabled && !isCarried && !creature.IsDead;
        if (moving) stride += Mathf.Min(moved, 0.2f) * 10f / Mathf.Max(0.5f, transform.lossyScale.x);

        var state = combat != null ? combat.State : CreatureCombatState.Idle;
        bool fighting = combat != null && combat.Target != null && !creature.IsDead &&
            (state == CreatureCombatState.Approach || state == CreatureCombatState.Windup || state == CreatureCombatState.Recovery || state == CreatureCombatState.Release);
        ready = Mathf.MoveTowards(ready, fighting ? 1f : 0f, dt * 3f);
        dead = Mathf.MoveTowards(dead, creature.IsDead ? 1f : 0f, dt * 1.5f);
        carried = Mathf.MoveTowards(carried, isCarried ? 1f : 0f, dt * 4f);

        float windupSeconds = kind == Kind.Melee ? 0.1f : kind == Kind.Ranged ? 0.25f : 0.6f;
        if (state == CreatureCombatState.Windup)
        {
            if (lastWindupStart < 0f) lastWindupStart = Time.time;
            windup = Mathf.Clamp01((Time.time - lastWindupStart) / windupSeconds);
        }
        else { lastWindupStart = -1f; windup = Mathf.MoveTowards(windup, 0f, dt * 8f); }
        if (combat != null && combat.Releases != seenReleases)
        {
            seenReleases = combat.Releases;
            punch = 1f;
            windup = 0f;
            punchSide = 1 - punchSide;
            if (kind == Kind.Ranged) RangedShot();
            if (kind == Kind.General) kick = 1f;
        }
        punch = Mathf.MoveTowards(punch, 0f, dt / 0.28f);

        switch (kind)
        {
            case Kind.Melee: AnimateMelee(dt, moving); break;
            case Kind.Ranged: AnimateRanged(dt, moving); break;
            case Kind.General: AnimateGeneral(dt, moving); break;
            default: AnimateRolling(dt); break;
        }

        // Contour rings run up the skin as level bands (centre below the feet), faster while it fights.
        // Membrane renderers must carry a property block: without one they drew flat blue (batched path) in the test.
        // Bone and glow parts have none, so they stay batched.
        block.SetVector(CenterId, transform.position - Vector3.up * 2f * transform.lossyScale.y);
        block.SetFloat(ActivityId, Mathf.Max(ready, windup) * (1f - dead));
        for (int i = 0; i < renderers.Count; i++)
            if ((roles[i] == Role.Skin || roles[i] == Role.Flesh) && renderers[i] != null) renderers[i].SetPropertyBlock(block);
    }
}
