using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Echo Bat: a small, sleepy ink bat with cupped violet ears, carried like the Rewind Coil. Held (RMB) and used
/// (LMB) it screeches: one echo scan (<see cref="EchoSight.Scan"/>) runs out from the player, and terrain, buildings
/// and creatures it touches show as glowing outlines for a few seconds, then fade back. Each screech costs one charge (the glowing beads
/// down its spine); charges regrow by themselves. Set down, it folds its wings and stays where it is.
/// The look (skin, wings, ears, rings of sound) is in <see cref="EchoBatVisuals"/>.
/// One is placed beside every Rewind Coil a scene starts with (see <see cref="PlaceBesideCoils"/>).
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public sealed class EchoBat : Creature
{
    [Header("Echo")]
    [Min(1)] [SerializeField] private int maxCharges = 3;
    [Min(0)] [SerializeField] private int startCharges = 3;
    [Tooltip("Seconds for one charge to regrow.")]
    [Min(1f)] [SerializeField] private float chargeRegrowSeconds = 10f;
    [SerializeField] private float size = 0.18f;

    private Rigidbody body;
    private SphereCollider bodyCollider;
    private EchoBatVisuals visuals;
    private float charge, screechTime = -10f;
    private bool groundFound;
    private readonly RaycastHit[] rayHits = new RaycastHit[16];

    public int Charges => Mathf.FloorToInt(charge + 0.0001f);
    public bool CanScreech => !IsDead && Charges >= 1;
    /// <summary>Charges as a smooth number (the bead being regrown fills slowly).</summary>
    public float ChargeLevel => charge;
    public float LastScreechTime => screechTime;

    public override bool IgnoreCarrySizeLimit => true;
    public override bool CanUseWhileCarried => !IsDead;
    public override string InteractionPrompt => IsCarried && !IsDead ? (CanScreech ? "Screech" : "Tired") : null;
    public override string CarriedPrompt => CanScreech ? "[LMB] Screech: echo scan" : "Tired: resting...";

    protected override void InitializeCreature()
    {
        SetCreatureName("Echo Bat");
        SetFoodAndDiet(FoodTag.Meat, FoodTag.None);
        body = GetComponent<Rigidbody>();
        body.isKinematic = false;
        body.useGravity = true;
        body.mass = 0.4f;
        body.linearDamping = 0.6f;
        body.angularDamping = 2f;
        body.constraints = RigidbodyConstraints.FreezeRotation;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        bodyCollider = GetComponent<SphereCollider>();
        if (bodyCollider == null) bodyCollider = gameObject.AddComponent<SphereCollider>();
        bodyCollider.radius = size * 1.1f;
        bodyCollider.center = new Vector3(0f, size * 0.2f, 0f);
        charge = Mathf.Min(startCharges, maxCharges);
        if (!TryGetComponent(out visuals)) visuals = gameObject.AddComponent<EchoBatVisuals>();
        visuals.Build(this, size, maxCharges);
    }

    public override void ReceiveInteraction(CreatureInteraction interaction) => TryScreech();

    /// <summary>Screech while held: one charge, one echo scan from the holder.</summary>
    public bool TryScreech()
    {
        if (!IsCarried || !CanScreech) return false;
        var controller = Carrier.PlayerController;
        if (controller == null) return false;
        if (!controller.TryGetComponent<EchoSight>(out var sight)) sight = controller.gameObject.AddComponent<EchoSight>();
        sight.Scan();
        charge -= 1f;
        screechTime = Time.time;
        return true;
    }

    protected override void TickCreature(float deltaTime)
    {
        if (charge < maxCharges) charge = Mathf.Min(maxCharges, charge + deltaTime / chargeRegrowSeconds);
    }

    // Placed in a scene, it hangs still until the generated ground under it exists, then drops (like the coil).
    void FixedUpdate()
    {
        if (groundFound || !SimulationEnabled || body == null) return;
        if (IsCarried || TryGetComponent<SettleWhenGroundReady>(out _)) { groundFound = true; return; }
        bool found = false;
        int count = Physics.RaycastNonAlloc(transform.position, Vector3.down, rayHits, 6f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count && !found; i++) found = !rayHits[i].collider.transform.IsChildOf(transform);
        body.isKinematic = !found;
        groundFound = found;
    }

    // ---------------- Placement ----------------

    public static bool AutoPlace = true;
    static readonly System.Collections.Generic.HashSet<int> placedFor = new();

    // Play Mode may start without a domain reload: forget the previous run's coils.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetPlacement() => placedFor.Clear();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        SceneManager.sceneLoaded += SceneLoaded;
        PlaceBesideCoils(SceneManager.GetActiveScene());
    }

    static void SceneLoaded(Scene scene, LoadSceneMode mode) => PlaceBesideCoils(scene);

    /// <summary>One Echo Bat beside each Rewind Coil the scene was saved with, so it is found where the coil is.</summary>
    public static void PlaceBesideCoils(Scene scene)
    {
        if (!AutoPlace || !scene.IsValid()) return;
        foreach (var coil in Object.FindObjectsByType<RewindCoil>(FindObjectsSortMode.None))
        {
            if (coil.gameObject.scene != scene || !placedFor.Add(coil.GetInstanceID())) continue;
            Vector3 side = Vector3.ProjectOnPlane(coil.transform.right, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            var go = new GameObject("Echo Bat");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = coil.transform.position + side.normalized * 0.9f + Vector3.up * 0.1f;
            go.transform.rotation = Quaternion.LookRotation(-side, Vector3.up);
            go.AddComponent<Rigidbody>().isKinematic = true;
            go.AddComponent<EchoBat>();
        }
    }
}
