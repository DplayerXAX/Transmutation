using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Echo Bat: a small, sleepy dark bat with glowing violet ears, carried like the Rewind Coil. Held (RMB) and used
/// (LMB) it screeches: one echo scan (<see cref="EchoSight.Scan"/>) runs out from the player, and terrain, buildings
/// and creatures it touches show as glowing outlines for a few seconds, then fade back. Each screech costs one charge (the glowing dots on its
/// chest); charges regrow by themselves. Set down, it folds its wings and stays where it is.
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

    static readonly Color EarColor = new Color(0.85f, 0.35f, 1f);

    private Rigidbody body;
    private SphereCollider bodyCollider;
    private Transform model, wingL, wingR;
    private Material earMaterial;
    private Material[] chargeMaterials;
    private Light lamp;
    private float charge, flap, earGlow = 1f, screechTime = -10f;
    private bool groundFound;
    private readonly RaycastHit[] rayHits = new RaycastHit[16];

    public int Charges => Mathf.FloorToInt(charge + 0.0001f);
    public bool CanScreech => !IsDead && Charges >= 1;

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
        if (model == null) Build();
        charge = Mathf.Min(startCharges, maxCharges);
    }

    void Build()
    {
        var ink = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Echo bat ink" };
        ink.SetColor("_BaseColor", new Color(0.05f, 0.04f, 0.06f));
        ink.SetFloat("_Smoothness", 0.3f);
        var membrane = new Material(ink) { name = "Echo bat wing" };
        membrane.SetColor("_BaseColor", new Color(0.12f, 0.07f, 0.14f));
        earMaterial = GlowMaterial("Echo bat ears");

        model = new GameObject("Model").transform;
        model.SetParent(transform, false);
        Part(PrimitiveType.Sphere, model, Vector3.zero, new Vector3(0.9f, 1.1f, 0.8f) * size, ink);                 // body
        Part(PrimitiveType.Sphere, model, new Vector3(0f, size * 0.75f, size * 0.1f), Vector3.one * size * 0.62f, ink); // head
        for (int side = -1; side <= 1; side += 2)
        {
            var ear = Part(PrimitiveType.Capsule, model, new Vector3(side * size * 0.27f, size * 1.05f, size * 0.05f),
                new Vector3(0.2f, 0.17f, 0.07f) * size, earMaterial);
            ear.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 38f);
            Part(PrimitiveType.Sphere, model, new Vector3(side * size * 0.12f, size * 0.82f, size * 0.36f),
                Vector3.one * size * 0.09f, earMaterial);                                                            // eyes
            var pivot = new GameObject(side < 0 ? "Wing L" : "Wing R").transform;
            pivot.SetParent(model, false);
            pivot.localPosition = new Vector3(side * size * 0.35f, size * 0.2f, 0f);
            Part(PrimitiveType.Cube, pivot, new Vector3(side * size * 0.55f, -size * 0.15f, 0f),
                new Vector3(size * 1.1f, size * 0.6f, 0.01f), membrane);
            if (side < 0) wingL = pivot; else wingR = pivot;
        }
        // Charges: glowing dots down the chest, lit while charged.
        chargeMaterials = new Material[maxCharges];
        for (int i = 0; i < maxCharges; i++)
        {
            chargeMaterials[i] = GlowMaterial("Echo bat charge");
            float y = size * (0.3f - i * 0.25f);
            Part(PrimitiveType.Sphere, model, new Vector3(0f, y, size * 0.4f), Vector3.one * size * 0.13f, chargeMaterials[i]);
        }

        var go = new GameObject("Ear glow");
        go.transform.SetParent(model, false);
        go.transform.localPosition = new Vector3(0f, size * 1.2f, 0f);
        lamp = go.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = EarColor;
        lamp.range = 2f;
        lamp.intensity = 1f;
        lamp.shadows = LightShadows.None;
        UpdateGlow(0f, true);
    }

    static Material GlowMaterial(string name)
    {
        var shader = Shader.Find("Capstone/Cave/Glow");
        var m = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        if (shader != null) { m.SetFloat("_Core", 0.8f); m.SetFloat("_Rim", 1.6f); }
        return m;
    }

    static void SetGlow(Material m, Color c) { m.SetColor("_Color", c); m.SetColor("_BaseColor", c); }

    static GameObject Part(PrimitiveType type, Transform parent, Vector3 local, Vector3 scale, Material material)
    {
        var go = VisualPrimitive.Create(type);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localScale = scale;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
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
        UpdateGlow(deltaTime, false);

        // Wings: a burst of flapping on a screech, folded the rest of the time (in the hand too, out of the view).
        bool screeching = Time.time - screechTime < 0.8f;
        Wings(screeching ? 1f : 0f, 22f, deltaTime);
    }

    void UpdateGlow(float deltaTime, bool snap)
    {
        float want = CanScreech ? 1f : 0.15f;
        if (Time.time - screechTime < 0.4f) want = 2f; // flare on the screech
        earGlow = snap ? want : Mathf.MoveTowards(earGlow, want, deltaTime * 3f);
        SetGlow(earMaterial, EarColor * Mathf.Lerp(0.25f, 2.4f, earGlow));
        if (lamp != null) lamp.intensity = Mathf.Lerp(0.15f, 1f, earGlow);
        for (int i = 0; i < chargeMaterials.Length; i++)
        {
            float lit = Mathf.Clamp01(charge - i); // the dot being regrown fills slowly
            SetGlow(chargeMaterials[i], EarColor * Mathf.Lerp(0.08f, 2f, lit * lit));
        }
    }

    void Wings(float open, float speed, float deltaTime)
    {
        if (wingL == null) return;
        flap += deltaTime * speed;
        float spread = Mathf.Lerp(-80f, 0f, open) + Mathf.Sin(flap) * 40f * open;
        wingL.localRotation = Quaternion.Slerp(wingL.localRotation, Quaternion.Euler(0f, 0f, -spread), deltaTime * 12f);
        wingR.localRotation = Quaternion.Slerp(wingR.localRotation, Quaternion.Euler(0f, 0f, spread), deltaTime * 12f);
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
