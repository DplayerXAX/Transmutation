using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Upstream fish: a small shoal that lives only in the reverse waterfall (ReverseWaterfall). Heads always pointed into
/// the current, tails beating, they work their way up the rising column against it, slower than the water, and once at
/// the top they slip back down outside the column and rest in the pool at its foot before the next climb.
///   - Where the shoal is, the current slows (ReverseWaterfall asks FlowScale): the column stops throwing the player
///     out there, and a player who swims into the shoal is carried up with it, WASD/Space to move about. Leave the
///     shoal and the current throws you out as before.
///   - Each fish is a small Creature, food for birds (it carries the Plant tag birds eat) and for bone children, which
///     snap up a fish they pass close to. Eaten fish come back at the foot of the column after a while.
/// Made by itself in any scene with a reverse waterfall (Scene_World). Scenery-sized: ten fish, no physics.
/// </summary>
public sealed class FishShoal : MonoBehaviour
{
    public static FishShoal Instance { get; private set; }

    [Tooltip("Fish in the shoal.")]
    public int count = 10;
    [Tooltip("How fast the shoal works its way up against the current (m/s).")]
    public float climbSpeed = 1.3f;
    [Tooltip("Share of the current left where the shoal is.")]
    [Range(0f, 1f)] public float calmFlow = 0.2f;
    [Tooltip("Metres along the column, either side of the shoal, where the water is calm.")]
    public float calmReach = 3.5f;
    [Tooltip("Seconds before an eaten fish comes back.")]
    public float regrowSeconds = 25f;

    private enum Phase { Climb, Return, Rest }
    private Phase phase = Phase.Rest;
    private float along, restUntil;
    private readonly List<ShoalFish> fish = new List<ShoalFish>();
    private readonly List<float> regrow = new List<float>();
    private Material bodyMaterial, finMaterial;
    private SmoothFirstPersonController player;
    private Rigidbody playerBody;
    private bool riding;

    public int FishCount => fish.Count;
    public bool Climbing => phase == Phase.Climb;
    public bool Riding => riding;
    /// <summary>Metres up the column the shoal is.</summary>
    public float Along => along;
    public Vector3 Centre { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
        Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || Instance != null) return;
        var go = new GameObject("Fish Shoal");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<FishShoal>();
    }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; Ride(false); }

    /// <summary>How much of the reverse waterfall's current is left at a distance along it (1 away from the shoal).</summary>
    public static float FlowScale(float alongColumn)
    {
        FishShoal s = Instance;
        if (s == null || s.phase != Phase.Climb || s.fish.Count == 0) return 1f;
        float d = Mathf.Abs(alongColumn - s.along);
        return Mathf.Lerp(s.calmFlow, 1f, Mathf.SmoothStep(0f, 1f, (d - s.calmReach * 0.5f) / (s.calmReach * 0.5f)));
    }

    private void Update()
    {
        ReverseWaterfall fall = ReverseWaterfall.Instance;
        if (fall == null || fall.Length < 4f) return;
        if (bodyMaterial == null) Build(fall);
        float dt = Time.deltaTime;
        Regrow(fall, dt);
        Advance(fall, dt);
        MoveFish(fall, dt);
        BoneChildrenEat();
        Rider(fall);
    }

    // ---------------- The shoal's way up and back ----------------

    private void Advance(ReverseWaterfall fall, float dt)
    {
        switch (phase)
        {
            case Phase.Climb:
                // A little slower while someone is following, so they can keep up.
                along += climbSpeed * (riding ? 0.8f : 1f) * dt;
                if (along >= fall.Length - 2f) phase = Phase.Return;
                break;
            case Phase.Return:
                along -= climbSpeed * 4f * dt;
                if (along <= 1.2f) { phase = Phase.Rest; restUntil = Time.time + Random.Range(3f, 6f); }
                break;
            default:
                along = 1.2f;
                if (Time.time >= restUntil && fish.Count > 0) phase = Phase.Climb;
                break;
        }
        Vector3 c = fall.PointAt(along);
        if (phase == Phase.Return) c += Outward(fall.TangentAt(along)) * (fall.RadiusAt(along) * 2.2f + 0.8f);
        Centre = c;
    }

    private static Vector3 Outward(Vector3 tangent)
    {
        Vector3 side = Vector3.Cross(tangent, Vector3.up);
        if (side.sqrMagnitude < 0.01f) side = Vector3.right;
        return side.normalized;
    }

    private void MoveFish(ReverseWaterfall fall, float dt)
    {
        Vector3 t = fall.TangentAt(along);
        Vector3 n = Outward(t), b = Vector3.Cross(t, n).normalized;
        float r = Mathf.Max(0.3f, fall.RadiusAt(along));
        for (int i = 0; i < fish.Count; i++)
        {
            ShoalFish f = fish[i];
            if (f == null || f.IsCarried) continue;
            // Each fish keeps its own place in the shoal, turning slowly round the column's middle.
            float a = f.Angle + Time.time * 0.35f;
            float spread = phase == Phase.Rest ? 1.8f : 1f;
            Vector3 goal = Centre + (n * Mathf.Cos(a) + b * Mathf.Sin(a)) * r * f.Ring * spread + t * f.Lead
                           + Vector3.up * Mathf.Sin(Time.time * 1.7f + f.Angle * 3f) * 0.08f;
            Vector3 p = f.transform.position;
            Vector3 next = Vector3.Lerp(p, goal, 1f - Mathf.Exp(-3f * dt));
            float maxStep = 9f * dt;
            if ((next - p).magnitude > maxStep) next = p + (next - p).normalized * maxStep;
            // Head into the current: down the rising column, whichever way it is going.
            Vector3 head = phase == Phase.Rest ? (goal - p).sqrMagnitude > 0.01f ? (goal - p).normalized : -t : -t;
            head = (head + n * Mathf.Sin(Time.time * 2.3f + f.Angle) * 0.15f).normalized;
            f.transform.SetPositionAndRotation(next, Quaternion.Slerp(f.transform.rotation, Quaternion.LookRotation(head, Vector3.up), 1f - Mathf.Exp(-5f * dt)));
            f.Beat(phase == Phase.Climb ? 1f : phase == Phase.Return ? 1.4f : 0.4f);
        }
    }

    // ---------------- Fish ----------------

    private void Build(ReverseWaterfall fall)
    {
        Shader glow = Shader.Find("Capstone/Cave/Glow");
        bodyMaterial = new Material(glow) { name = "Shoal fish" };
        bodyMaterial.SetColor("_Color", new Color(1f, 0.52f, 0.16f) * 1.6f);
        finMaterial = new Material(glow) { name = "Shoal fish fins" };
        finMaterial.SetColor("_Color", new Color(1f, 0.86f, 0.45f) * 1.4f);
        along = 1.2f;
        restUntil = Time.time + 2f;
        for (int i = 0; i < count; i++) fish.Add(MakeFish(fall.PointAt(1.2f), i));
    }

    private ShoalFish MakeFish(Vector3 at, int index)
    {
        var go = new GameObject("Shoal fish");
        go.transform.SetParent(transform, false);
        go.transform.position = at + Random.insideUnitSphere * 0.6f;
        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        var trigger = go.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.22f;
        var f = go.AddComponent<ShoalFish>();
        f.Shape(bodyMaterial, finMaterial, index, count);
        return f;
    }

    private void Regrow(ReverseWaterfall fall, float dt)
    {
        for (int i = fish.Count - 1; i >= 0; i--)
        {
            ShoalFish f = fish[i];
            if (f != null && !f.IsDead && !f.IsConsumptionPending && f.gameObject.activeInHierarchy) continue;
            fish.RemoveAt(i);
            regrow.Add(Time.time + regrowSeconds);
        }
        for (int i = regrow.Count - 1; i >= 0; i--)
        {
            if (Time.time < regrow[i]) continue;
            regrow.RemoveAt(i);
            fish.Add(MakeFish(fall.PointAt(1.2f), Random.Range(0, count)));
        }
    }

    private void BoneChildrenEat()
    {
        foreach (BoneChild child in BoneChild.All)
        {
            if (child == null) continue;
            Vector3 c = child.transform.position;
            for (int i = 0; i < fish.Count; i++)
            {
                ShoalFish f = fish[i];
                if (f == null || f.IsCarried || (f.transform.position - c).sqrMagnitude > 1.6f * 1.6f) continue;
                if (WaterSystem.Drops != null)
                    for (int k = 0; k < 6; k++)
                        WaterSystem.Drops.Add(f.transform.position, Random.insideUnitSphere * 1.5f, Vector3.down * 4f, 0.7f, 0.05f);
                Destroy(f.gameObject);
                fish[i] = null;
                break; // one bite at a time
            }
        }
    }

    // ---------------- The player in the shoal ----------------

    private void Rider(ReverseWaterfall fall)
    {
        if (player == null) { player = FindFirstObjectByType<SmoothFirstPersonController>(); playerBody = player != null ? player.GetComponent<Rigidbody>() : null; }
        if (player == null || playerBody == null || riding) return;
        if (!InShoal(fall, playerBody.worldCenterOfMass) || player.ExternalMotion != null || playerBody.isKinematic ||
            player.Climbing || player.Restricted || player.BubbleMovementBlocked) return;
        Ride(true);
    }

    private bool InShoal(ReverseWaterfall fall, Vector3 p)
    {
        if (phase != Phase.Climb || fish.Count == 0) return false;
        float d = fall.Nearest(p, out float at, out _);
        return d < fall.RadiusAt(at) + 0.7f && Mathf.Abs(at - along) < calmReach;
    }

    private void Ride(bool on)
    {
        if (riding == on || player == null || playerBody == null) { riding = on && riding; return; }
        riding = on;
        if (on)
        {
            player.ExternalMotion = Swim;
            playerBody.useGravity = false;
            playerBody.linearVelocity *= 0.4f;
        }
        else
        {
            if (player.ExternalMotion == (System.Func<Rigidbody, bool>)Swim) player.ExternalMotion = null;
            if (!playerBody.isKinematic) playerBody.useGravity = true;
        }
    }

    // Carried up with the shoal; WASD moves along the view, Space up the column.
    private bool Swim(Rigidbody rb)
    {
        ReverseWaterfall fall = ReverseWaterfall.Instance;
        if (fall == null || !InShoal(fall, rb.worldCenterOfMass) || player.Climbing || player.Restricted || player.BubbleMovementBlocked)
        {
            Ride(false);
            return false;
        }
        fall.Nearest(rb.worldCenterOfMass, out float at, out Vector3 axis);
        Vector3 t = fall.TangentAt(at);
        Camera view = player.PlayerCamera != null ? player.PlayerCamera : Camera.main;
        Vector3 wish = Vector3.zero;
        Keyboard k = Keyboard.current;
        if (k != null && view != null)
        {
            if (k.wKey.isPressed) wish += view.transform.forward;
            if (k.sKey.isPressed) wish -= view.transform.forward;
            if (k.dKey.isPressed) wish += view.transform.right;
            if (k.aKey.isPressed) wish -= view.transform.right;
            if (k.spaceKey.isPressed) wish += t;
        }
        Vector3 v = t * climbSpeed * (riding ? 0.8f : 1f) + Vector3.ClampMagnitude(wish, 1f) * 2.4f + (axis - rb.worldCenterOfMass) * 1.2f;
        rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, v, 1f - Mathf.Exp(-6f * Time.fixedDeltaTime));
        return true;
    }
}
