using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Procedural first-person body with translucent four-digit skinned hands and two-bone arm/leg IK.
/// Arms hang from the camera so they stay in view; legs hang from the body so they show when looking down.
/// Hands follow whatever the player is doing: idle sway while walking, the right hand holding a carried
/// creature, a quick reach on interact, and real grips on the wall while <see cref="HandClimber"/> climbs.
/// </summary>
[DefaultExecutionOrder(1200)]
public sealed class FirstPersonBody : MonoBehaviour
{
    [Header("References (found automatically when empty)")]
    [SerializeField] private SmoothFirstPersonController controller;
    [SerializeField] private Camera viewCamera;
    [SerializeField] private PlayerCreatureCarrier carrier;
    [SerializeField] private HandClimber climber;

    [Header("Look")]
    [SerializeField] private Material limbMaterial;
    [SerializeField] private Material jointMaterial;
    [SerializeField] private Material gooMaterial;
    [SerializeField] private Material bloodCoatMaterial;
    [SerializeField, Range(0.001f, 0.012f)] private float bloodCoatGap = 0.0035f;
    [Min(0.01f)] [SerializeField] private float armThickness = 0.075f;
    [Min(0.01f)] [SerializeField] private float legThickness = 0.11f;
    [SerializeField] private bool showLegs = true;

    [Header("Arms (camera space)")]
    [SerializeField] private Vector3 shoulderOffset = new Vector3(0.24f, -0.3f, -0.05f);
    [Tooltip("Extra shoulder width when the arms hang from the body (walking, running, climbing), so they read as coming from real shoulders.")]
    [Min(0f)] [SerializeField] private float shoulderWiden = 0.08f;
    [Tooltip("How far out from the body the hanging hands rest, metres.")]
    [Min(0f)] [SerializeField] private float armHangOut = 0.14f;
    [SerializeField] private Vector3 idleHandOffset = new Vector3(0.24f, -0.34f, 0.5f);
    [Min(0.05f)] [SerializeField] private float upperArmLength = 0.36f;
    [Min(0.05f)] [SerializeField] private float forearmLength = 0.34f;
    [Tooltip("How quickly hands chase their targets.")]
    [Min(0.1f)] [SerializeField] private float handFollow = 18f;
    [Tooltip("How far the arms swing forward and back when walking and running (1 = the original swing).")]
    [Range(0.5f, 2f)] [SerializeField] private float armSwingScale = 1.43f;
    [Tooltip("Shoulders, a collar between them and a slim torso down to the hips, so the arms are joined to a " +
             "body when the camera clips into something and the tops of the arms come into view.")]
    [SerializeField] private bool showTorso = true;
    [Tooltip("Eye height above the middle of the player's 2 m capsule (the camera marker's height). 0.75 puts the eyes " +
             "about 1.75 m off the ground, so the torso between shoulders and hips has a grown-up length. " +
             "0 leaves the marker where it is in the prefab (0.565).")]
    [Min(0f)] [SerializeField] private float eyeHeight = 0.75f;

    [Header("Legs (body space)")]
    [SerializeField] private float hipHeight = -0.05f;
    [SerializeField] private float hipWidth = 0.14f;
    [Min(0.05f)] [SerializeField] private float thighLength = 0.5f;
    [Min(0.05f)] [SerializeField] private float shinLength = 0.48f;
    [Min(0.05f)] [SerializeField] private float strideLength = 0.9f;
    [Tooltip("Steps per second when walking and at full sprint. Faster movement takes longer strides instead of " +
             "ever quicker steps. 2 per second lands on the beat of the 120 BPM music (footsteps follow these steps).")]
    [SerializeField] private Vector2 stepRate = new Vector2(2f, 3f);
    [Tooltip("Speeds (m/s) that count as walking and as full sprint, for the step rate above.")]
    [SerializeField] private Vector2 gaitSpeeds = new Vector2(5f, 7.5f);
    // How long each stride is right now (metres), which sets how far arms and legs swing.
    private float currentStride = 0.9f;

    private sealed class Limb
    {
        public Transform upper, lower, elbow, end;
        public WebbedPlayerHand webbedHand;
        public Transform[] fingers;     // Two segments per finger, null for legs.
        public Vector3 current;         // Smoothed target, relative to the camera (arms) or the body (legs).
        public bool started;
        public float grip;              // 0 open, 1 closed.
        public float bodyFrame;         // Arms: 0 = hang from the camera, 1 = from the body.
        // Fingers (index to little): how closed each one should be and is (0 open .. 1 fist), and how splayed.
        public readonly float[] fingerGoal = new float[4];
        public readonly float[] fingerCurl = new float[4];
        public float spreadGoal, spread;
    }

    // Index fingers move first and fastest, little fingers last, so grabs ripple across the hand.
    private static readonly float[] FingerSpeed = { 9f, 7.5f, 6f, 5f };

    private Limb leftArm, rightArm, leftLeg, rightLeg;
    public bool TryGetFootPose(bool right, out Vector3 position, out Quaternion rotation)
    {
        Transform foot = (right ? rightLeg : leftLeg)?.end;
        position = foot != null ? foot.position : Vector3.zero;
        rotation = foot != null ? foot.rotation : Quaternion.identity;
        return foot != null;
    }
    private Transform root;
    private Rigidbody body;
    private float walkPhase;
    /// <summary>Leg cycle in radians. A foot plants each time it passes PI/2 + n*PI (even n = right).</summary>
    public float WalkPhase => walkPhase;
    private float interactTimer;
    // Seconds off the ground, so short hops over bumps do not throw the arms up.
    private float airTime;
    private const float GrabTime = 0.45f;
    private PlayerCreaturePetter petter;
    // Vertical speed while airborne, and the landing that follows a real fall or jump.
    private float airSpeed;
    private float airPhase;
    private float landTimer;
    private float landStrength;
    // 0..1 values shared by arms and legs this frame.
    private float rising, falling, airborne, landing;
    private const float LandTime = 0.4f;
    private MaterialPropertyBlock block;
    private Renderer[] renderers;
    private readonly System.Collections.Generic.HashSet<Renderer> mimicRenderers = new System.Collections.Generic.HashSet<Renderer>();
    private Material mimicMaterial;
    internal System.Collections.Generic.IEnumerable<Renderer> MergeSkin => mimicRenderers;
    private PlayerGooCoating gooCoating;
    private readonly System.Collections.Generic.List<Renderer> gooRenderers = new System.Collections.Generic.List<Renderer>();
    private readonly System.Collections.Generic.List<Renderer> bloodRenderers = new System.Collections.Generic.List<Renderer>();
    private readonly System.Collections.Generic.List<Renderer> bloodSources = new System.Collections.Generic.List<Renderer>();
    private PlayerCreatureStats bloodStats;
    private Material bloodMaterialInstance;
    private bool bloodVisible;

    private void Awake()
    {
        if (controller == null) controller = FindFirstObjectByType<SmoothFirstPersonController>();
        if (viewCamera == null) viewCamera = Camera.main;
        if (carrier == null) carrier = FindFirstObjectByType<PlayerCreatureCarrier>();
        if (climber == null) climber = FindFirstObjectByType<HandClimber>();
        body = controller != null ? controller.Body : null;
        if (body == null && controller != null) body = controller.GetComponent<Rigidbody>();

        if (eyeHeight > 0f && controller != null)
        {
            Transform marker = controller.transform.Find("CameraPos");
            if (marker == null) marker = controller.transform.Find("CameraPosition");
            if (marker != null) marker.localPosition = new Vector3(marker.localPosition.x, eyeHeight, marker.localPosition.z);
        }
        root = new GameObject("First Person Body").transform;
        leftArm = BuildLimb("Left Arm", armThickness, hand: true, side: -1f);
        rightArm = BuildLimb("Right Arm", armThickness, hand: true, side: 1f);
        if (showLegs)
        {
            leftLeg = BuildLimb("Left Leg", legThickness, hand: false, side: -1f);
            rightLeg = BuildLimb("Right Leg", legThickness, hand: false, side: 1f);
        }
        if (showTorso) BuildTorso();
        renderers = root.GetComponentsInChildren<Renderer>();
        foreach (Renderer part in renderers)
            if ((limbMaterial != null && part.sharedMaterial == limbMaterial) ||
                part.sharedMaterial == leftArm.webbedHand.Skin || part.sharedMaterial == rightArm.webbedHand.Skin ||
                (showLegs && (part.sharedMaterial == leftLeg.webbedHand.Skin || part.sharedMaterial == rightLeg.webbedHand.Skin)))
                mimicRenderers.Add(part);
        // Tentacle creatures ride on the right hand.
        if (carrier != null)
        {
            carrier.HandAnchor = rightArm.end;
            carrier.LeftHandAnchor = leftArm.end;
        }
        // The left hand pets creatures.
        petter = FindFirstObjectByType<PlayerCreaturePetter>();
        if (petter == null) petter = gameObject.AddComponent<PlayerCreaturePetter>();
        gooCoating = controller != null ? controller.GetComponent<PlayerGooCoating>() : null;
        if (gooMaterial != null)
        {
            BuildGooArm(leftArm);
            BuildGooArm(rightArm);
        }
        BuildBloodCoat();
    }

    private void BuildBloodCoat()
    {
        bloodStats = PlayerCreatureStats.EnsureFor(controller);
        if (bloodCoatMaterial == null) bloodCoatMaterial = Resources.Load<Material>("AsuraBloodCoat");
        if (bloodStats == null || bloodCoatMaterial == null) return;
        bloodMaterialInstance = new Material(bloodCoatMaterial) { name = "Player blood shell", hideFlags = HideFlags.DontSave };
        bloodMaterialInstance.SetFloat("_Gap", bloodCoatGap);
        foreach (Renderer source in renderers)
        {
            // Copy only anatomical skin, leaving bones, veins, torso, held items and goo untouched.
            bool skin = source.sharedMaterial == leftArm.webbedHand.Skin || source.sharedMaterial == rightArm.webbedHand.Skin ||
                (showLegs && (source.sharedMaterial == leftLeg.webbedHand.Skin || source.sharedMaterial == rightLeg.webbedHand.Skin));
            if (!skin) continue;
            var shell = new GameObject("Blood shell") { layer = source.gameObject.layer };
            shell.transform.SetParent(source.transform, false);
            Renderer renderer;
            if (source is SkinnedMeshRenderer skinned)
            {
                var copy = shell.AddComponent<SkinnedMeshRenderer>();
                copy.sharedMesh = skinned.sharedMesh; copy.bones = skinned.bones; copy.rootBone = skinned.rootBone;
                copy.localBounds = skinned.localBounds; copy.updateWhenOffscreen = true;
                renderer = copy;
            }
            else
            {
                shell.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
                renderer = shell.AddComponent<MeshRenderer>();
            }
            renderer.sharedMaterial = bloodMaterialInstance;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false; renderer.enabled = false;
            bloodSources.Add(source); bloodRenderers.Add(renderer);
        }
    }

    private void OnEnable()
    {
        if (bloodStats == null) return;
        bloodStats.CoatChanged += OnBloodCoat;
        OnBloodCoat(bloodStats.CoatHealth, bloodStats.Polarity);
    }
    private void OnDisable()
    {
        if (bloodStats != null) bloodStats.CoatChanged -= OnBloodCoat;
        foreach (Renderer shell in bloodRenderers) if (shell != null) shell.enabled = false;
    }
    private void OnBloodCoat(float health, CreaturePolarity polarity)
    {
        bloodVisible = health > 0f;
        Color color = AsuraBloodPalette.For(polarity); color.a = 0.27f;
        if (bloodMaterialInstance != null) bloodMaterialInstance.SetColor("_BaseColor", color);
        UpdateBloodCoat();
    }
    private void UpdateBloodCoat()
    {
        for (int i = 0; i < bloodRenderers.Count; i++)
            bloodRenderers[i].enabled = bloodVisible && bloodSources[i] != null && bloodSources[i].enabled && bloodSources[i].gameObject.activeInHierarchy;
    }

    internal Transform VisualRoot => root;

    private void OnDestroy()
    {
        if (root != null) Destroy(root.gameObject);
        if (mimicMaterial != null) Destroy(mimicMaterial);
        if (bloodMaterialInstance != null) Destroy(bloodMaterialInstance);
    }

    /// <summary>Borrow a material for the originally white parts; dark joints keep their own appearance.</summary>
    public void ApplyMimicMaterial(Material source)
    {
        if (source == null || mimicRenderers.Count == 0) return;
        var snapshot = new Material(source) { name = source.name + " (Player Mimic)", hideFlags = HideFlags.DontSave };
        foreach (Renderer part in mimicRenderers)
        {
            if (part == null) continue;
            part.sharedMaterial = snapshot;
            part.SetPropertyBlock(null);
        }
        if (mimicMaterial != null) Destroy(mimicMaterial);
        mimicMaterial = snapshot;
    }

    private void LateUpdate()
    {
        if (controller == null || viewCamera == null) return;
        float deltaTime = Time.deltaTime;
        Transform view = viewCamera.transform;

        Vector3 velocity = controller.LocomotionVelocity;
        float speed = controller.WalkingAnimationActive ? new Vector2(velocity.x, velocity.z).magnitude : 0f;
        bool grounded = controller.Grounded;
        bool climbing = climber != null && climber.IsClimbing;
        if (grounded && !climbing && !controller.WearingSkateShoes)
        {
            // Below walking speed steps slow down with the speed; above it the stride grows instead.
            float rate = speed < gaitSpeeds.x
                ? stepRate.x * speed / Mathf.Max(0.01f, gaitSpeeds.x)
                : Mathf.Lerp(stepRate.x, stepRate.y, Mathf.InverseLerp(gaitSpeeds.x, gaitSpeeds.y, speed));
            walkPhase += rate * Mathf.PI * deltaTime;
            float stride = rate > 0.05f ? speed / rate : strideLength;
            currentStride = Mathf.Lerp(currentStride, stride, 1f - Mathf.Exp(-4f * deltaTime));
        }

        Mouse mouse = Mouse.current;
        if (BoneRide.Mount == null && !MeditationController.BlocksPlayerInput && mouse != null && mouse.leftButton.wasPressedThisFrame
            && !(carrier != null && carrier.CarriesTentacle)
            && !(CreatureThrower.Instance != null && CreatureThrower.Instance.HoldingThrowable)) interactTimer = 0.3f;
        interactTimer = Mathf.Max(0f, interactTimer - deltaTime);
        bool inAir = !grounded && !climbing;
        // Landing after a real jump or fall: knees bend, arms dip, harder the faster the fall.
        if (!inAir && airTime > 0.35f)
        {
            landTimer = LandTime;
            landStrength = climbing ? 0f : Mathf.Clamp01(0.3f - airSpeed / 10f);
        }
        if (inAir) airSpeed = velocity.y;
        airTime = inAir ? airTime + deltaTime : 0f;
        landTimer = Mathf.Max(0f, landTimer - deltaTime);
        // Flailing gets faster with the speed of the fall.
        airPhase += deltaTime * (6f + Mathf.Clamp(-velocity.y, 0f, 15f) * 0.6f);
        airborne = Mathf.Clamp01((airTime - 0.15f) / 0.25f);
        rising = airborne * Mathf.Clamp01(airSpeed / 4f);
        falling = airborne * Mathf.Clamp01(-airSpeed / 8f);
        landing = landTimer > 0f ? Mathf.Sin(landTimer / LandTime * Mathf.PI) * landStrength : 0f;

        UpdateArm(leftArm, -1f, view, speed, grounded, climbing, deltaTime);
        UpdateArm(rightArm, 1f, view, speed, grounded, climbing, deltaTime);
        if (showLegs)
        {
            UpdateLeg(leftLeg, -1f, speed, grounded, climbing, deltaTime);
            UpdateLeg(rightLeg, 1f, speed, grounded, climbing, deltaTime);
        }

        block ??= new MaterialPropertyBlock();
        var luminosity = controller != null ? controller.GetComponent<PlayerCreatureStats>() : null;
        Color emission = LuminosityLighting.Emission(PlayerLuminosityVisuals.Tint,
            luminosity != null && luminosity.IsAvailableForPerception && controller.enabled ? luminosity.Luminosity : 0f);
        leftArm.webbedHand.UpdateEmission(emission);
        rightArm.webbedHand.UpdateEmission(emission);
        if (torsoAnatomy != null) torsoAnatomy.UpdateEmission(emission);
        if (showLegs) { leftLeg.webbedHand.UpdateEmission(emission); rightLeg.webbedHand.UpdateEmission(emission); }
        foreach (Renderer part in renderers)
        {
            if (mimicMaterial != null && mimicRenderers.Contains(part)) continue;
            if (torsoAnatomy != null && torsoAnatomy.OwnsRenderer(part)) continue;
            if (leftArm.webbedHand.OwnsRenderer(part) || rightArm.webbedHand.OwnsRenderer(part) ||
                (showLegs && (leftLeg.webbedHand.OwnsRenderer(part) || rightLeg.webbedHand.OwnsRenderer(part)))) continue;
            part.GetPropertyBlock(block);
            block.SetVector("_Center", view.position);
            block.SetFloat("_Activity", climbing ? 1f : Mathf.Clamp01(speed / 8f));
            block.SetColor("_EmissionColor", emission);
            part.SetPropertyBlock(block);
        }
        UpdateGooCoating();
        UpdateBloodCoat();
        if (torso != null) PoseTorso();
        LimbsPosed?.Invoke();
    }

    // ---------------- Torso ----------------

    private Transform torso;
    private PlayerTorsoAnatomy torsoAnatomy;
    private Vector3 leftShoulder, rightShoulder;

    private void BuildTorso()
    {
        torso = new GameObject("Torso - turtle skeleton and human vessels").transform;
        torso.SetParent(root, false);
        torsoAnatomy = torso.gameObject.AddComponent<PlayerTorsoAnatomy>();
        torsoAnatomy.Build(leftArm.webbedHand.Skin, leftArm.webbedHand.Bone, leftArm.webbedHand.Vein);
    }

    /// <summary>Joins the two shoulders to each other and, through a slim spine, to the hips.</summary>
    private void PoseTorso()
    {
        Transform orientation = controller.Orientation != null ? controller.Orientation : controller.transform;
        // The chest belongs to the body, even when carrying hands follow camera pitch.
        Vector3 neck = viewCamera.transform.position + Vector3.up * shoulderOffset.y
            + orientation.forward * (shoulderOffset.z - .04f);
        Vector3 hips = controller.transform.position + Vector3.up * hipHeight;
        // Keep the flat side of the torso facing forward.
        Vector3 down = hips - neck;
        if (down.sqrMagnitude > 1e-4f)
        {
            torso.SetPositionAndRotation(hips, Quaternion.LookRotation(Vector3.ProjectOnPlane(orientation.forward, down).normalized, -down.normalized));
            torso.localScale = new Vector3(Mathf.Clamp((shoulderOffset.x + shoulderWiden) * 2f / .64f, .8f, 1.3f), down.magnitude, .8f);
        }
    }

    /// <summary>Raised after the arms and legs are posed each frame, for things that must stick to them exactly.</summary>
    public static event System.Action LimbsPosed;

    private void BuildGooArm(Limb arm)
    {
        // Anatomical progress increases from shoulder (0) to fingertip (1), independently of pose.
        AddGooPart(arm.upper, 0f, 0.38f, Vector3.up);
        if (arm.webbedHand == null) AddGooPart(arm.elbow, 0.35f, 0.41f, Vector3.up);
        AddGooPart(arm.lower, 0.38f, 0.78f, Vector3.up);
        if (arm.webbedHand != null)
        {
            foreach (var skin in arm.end.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (skin.sharedMaterial != arm.webbedHand.Skin) continue;
                var shell = new GameObject("Goo Coating", typeof(SkinnedMeshRenderer));
                shell.transform.SetParent(skin.transform, false);
                var renderer = shell.GetComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = skin.sharedMesh;
                renderer.bones = skin.bones; renderer.rootBone = skin.rootBone;
                renderer.localBounds = skin.localBounds; renderer.sharedMaterial = gooMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.enabled = false;
                var properties = new MaterialPropertyBlock();
                Bounds bounds = skin.sharedMesh.bounds;
                properties.SetVector("_PathRange", new Vector4(0.78f, 1f, bounds.min.z, 1f / Mathf.Max(bounds.size.z, 0.001f)));
                properties.SetVector("_AxisOS", Vector3.forward);
                renderer.SetPropertyBlock(properties); gooRenderers.Add(renderer);
            }
            return;
        }
        foreach (MeshFilter mesh in arm.end.GetComponentsInChildren<MeshFilter>())
        {
            bool palm = mesh.name == "Palm";
            bool thumb = mesh.transform.parent.name == "Thumb";
            bool tip = mesh.transform.parent.name == "Knuckle";
            AddGooPart(mesh.transform, palm ? 0.78f : thumb ? 0.84f : tip ? 0.95f : 0.9f,
                palm ? 0.9f : thumb ? 0.98f : tip ? 1f : 0.95f, Vector3.forward);
        }
    }

    private void AddGooPart(Transform part, float pathStart, float pathEnd, Vector3 axisOS)
    {
        Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
        var shell = new GameObject("Goo Coating", typeof(MeshFilter), typeof(MeshRenderer));
        shell.transform.SetParent(part, false);
        shell.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = shell.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = gooMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.enabled = false;
        Bounds boundsOS = mesh.bounds;
        float minimumOS = Vector3.Dot(boundsOS.min, axisOS);
        float lengthOS = Vector3.Dot(boundsOS.size, axisOS);
        var properties = new MaterialPropertyBlock();
        properties.SetVector("_PathRange", new Vector4(pathStart, pathEnd, minimumOS, 1f / Mathf.Max(lengthOS, 0.001f)));
        properties.SetVector("_AxisOS", axisOS);
        renderer.SetPropertyBlock(properties);
        gooRenderers.Add(renderer);
    }

    private void UpdateGooCoating()
    {
        float coverage = gooCoating != null && gooCoating.CanClimb ? gooCoating.Coverage : 0f;
        float extra = gooCoating != null ? gooCoating.ExtraThickness : 0f;
        foreach (Renderer renderer in gooRenderers)
        {
            renderer.enabled = coverage > 0f;
            if (!renderer.enabled) continue;
            renderer.GetPropertyBlock(block);
            block.SetFloat("_Coverage", coverage);
            block.SetFloat("_Thickness", Mathf.Lerp(0.002f, 0.006f, extra));
            renderer.SetPropertyBlock(block);
        }
    }

    // ---------------- Arms ----------------

    private void UpdateArm(Limb arm, float side, Transform view, float speed, bool grounded, bool climbing, float deltaTime)
    {
        // A carried tentacle creature sits on the back now, so the right hand is free.
        bool tentacleOnHand = false;
        bool carrying = side > 0f && carrier != null && carrier.CarriedCreature != null && !carrier.CarriesTentacle;
        bool petting = side < 0f && petter != null && petter.IsPetting && !climbing;
        bool riding = carrier != null && carrier.TentacleLockedForRide;
        bool poking = side < 0f && interactTimer > 0f && !petting;
        // Right hand reaching out for a creature when the pickup button is pressed.
        float grabAge = side > 0f && carrier != null ? Time.time - carrier.LastGrabTime : 10f;
        // Ends as soon as the creature is in hand; from then on the holding pose takes over.
        bool grabbing = grabAge < GrabTime && !climbing && carrier.CarriedCreature == null;
        carrying |= grabbing;
        // Arms hang from the body (so looking around does not swing them), except while holding or poking something in view.
        arm.bodyFrame = Mathf.MoveTowards(arm.bodyFrame, riding || carrying || poking || petting || (tentacleOnHand && !climbing) ? 0f : 1f, deltaTime * 5f);

        Vector3 eye = view.position;
        Transform orientation = controller.Orientation != null ? controller.Orientation : controller.transform;
        Vector3 bodyRight = orientation.right, bodyUp = Vector3.up, bodyForward = orientation.forward;
        if (climbing && climber != null) climber.GetClimbFrame(out eye, out bodyRight, out bodyUp, out bodyForward);
        Vector3 bodyShoulder = eye + bodyRight * ((shoulderOffset.x + shoulderWiden) * side) + bodyUp * shoulderOffset.y + bodyForward * shoulderOffset.z;
        Vector3 viewShoulder = view.TransformPoint(Vector3.Scale(shoulderOffset, new Vector3(side, 1f, 1f)));
        Vector3 shoulder = Vector3.Lerp(viewShoulder, bodyShoulder, arm.bodyFrame);
        if (side > 0f) rightShoulder = shoulder; else leftShoulder = shoulder;
        // Elbows point down and out.
        Vector3 pole = Vector3.Lerp(-view.up + view.right * side * 0.6f - view.forward * 0.2f,
                                    -bodyUp + bodyRight * side * 0.6f - bodyForward * 0.2f, arm.bodyFrame);
        Vector3 target;
        Vector3 palmNormal = -view.forward;
        float grip = 0.15f;
        float spread = 0f;
        int pointing = -1;   // A finger that stays straight (index finger when poking).
        float flutter = 0f;  // Small independent finger movement.

        if (riding)
        {
            // Each hand holds a rein; pulling it brings that hand back towards the shoulder.
            bool pulling = side < 0f ? BoneRide.LeftReinHeld : BoneRide.RightReinHeld;
            Vector3 local = new Vector3(side * 0.3f, pulling ? -0.32f : -0.42f, pulling ? 0.3f : 0.58f);
            target = Vector3.Lerp(arm.end.position, view.TransformPoint(local), 1f - Mathf.Exp(-12f * deltaTime));
            palmNormal = -view.up;
            grip = pulling ? 1f : 0.7f;
        }
        else if (climbing && climber.GetHand(side > 0f ? 1 : 0, out Vector3 hold, out Vector3 wallNormal, out bool gripping))
        {
            Vector3 alongPalm = Vector3.ProjectOnPlane(hold - shoulder, wallNormal).normalized;
            // The IK endpoint is the wrist; the palm centre is 4.75 cm further along the hand.
            target = hold + wallNormal * 0.014f - alongPalm * 0.0475f;
            palmNormal = wallNormal;
            if (gripping)
            {
                // Holding on: a full grip that tightens and trembles a little while the arms pull.
                float strain = climber.PullStrain;
                grip = 0.92f + strain * 0.08f;
                flutter = strain * 0.04f;
            }
            else
            {
                // Reaching: fingers open wide, ready to catch the hold.
                grip = 0.05f;
                spread = 1f;
            }
        }
        else if (petting)
        {
            // Stroking: the palm rests on the creature and slides back and forth along its surface.
            Vector3 normal = petter.TouchNormal;
            Vector3 along = Vector3.ProjectOnPlane(view.up, normal);
            if (along.sqrMagnitude < 1e-4f) along = Vector3.ProjectOnPlane(view.forward, normal);
            along.Normalize();
            Vector3 across = Vector3.Cross(normal, along);
            float stroke = Mathf.Sin(Time.time * 4.2f);
            if (petter.DraggingBody)
            {
                Vector3 alongPalm = Vector3.ProjectOnPlane(petter.TouchPoint - shoulder, normal).normalized;
                target = petter.TouchPoint + normal * 0.014f - alongPalm * 0.0475f;
            }
            else target = petter.TouchPoint + normal * 0.05f + along * (stroke * 0.08f) + across * (Mathf.Sin(Time.time * 2.1f) * 0.03f);
            palmNormal = normal;
            grip = petter.DraggingBody ? 0.95f : 0.25f + 0.1f * Mathf.Max(0f, stroke);
            flutter = petter.DraggingBody ? 0f : 0.08f;
        }
        else if (side > 0f && TentacleTether.Instance != null && TentacleTether.Instance.Aiming)
        {
            // Aiming a tentacle shot: the right arm points out at the marker, hand open.
            Vector3 toGoal = TentacleTether.Instance.AimPoint - shoulder;
            target = shoulder + Vector3.ClampMagnitude(toGoal, (upperArmLength + forearmLength) * 0.95f);
            palmNormal = -toGoal.normalized;
            grip = 0.1f;
            spread = 1f;
        }
        else if (grabbing)
        {
            // Reach out towards what was clicked, open, then close the hand and bring it back.
            float reachOut = Mathf.Sin(Mathf.Clamp01(grabAge / GrabTime) * Mathf.PI);
            Vector3 rest = view.TransformPoint(Vector3.Scale(idleHandOffset, new Vector3(side, 1f, 1f)));
            Vector3 toGoal = carrier.LastGrabPoint - shoulder;
            Vector3 goal = shoulder + Vector3.ClampMagnitude(toGoal, (upperArmLength + forearmLength) * 0.97f);
            target = Vector3.Lerp(rest, goal, reachOut);
            palmNormal = -toGoal.normalized;
            grip = grabAge < GrabTime * 0.45f ? 0.05f : 0.85f;
            spread = grabAge < GrabTime * 0.45f ? 1f : 0f;
        }
        else if (tentacleOnHand && !climbing)
        {
            // Holding the tentacle creature up a little so it can be seen coiled round the hand.
            target = view.TransformPoint(new Vector3(0.28f, -0.42f, 0.46f) + new Vector3(0f, Mathf.Sin(Time.time * 1.3f) * 0.01f, 0f));
            palmNormal = -view.up;
            grip = 0.55f;
            flutter = 0.06f;
        }
        else if (carrying)
        {
            // Right hand closes around the held creature, pulled back towards the shoulder if it drifts away.
            // Its grip point, not its pivot: many pivots sit at the feet or off to one side.
            Vector3 held = carrier.HeldHandPoint;
            Vector3 toHeld = held - shoulder;
            float reach = (upperArmLength + forearmLength) * 0.95f;
            target = shoulder + Vector3.ClampMagnitude(toHeld, reach) - toHeld.normalized * 0.12f;
            palmNormal = -toHeld.normalized;
            grip = 0.85f;
            flutter = 0.02f;
        }
        else if (poking)
        {
            // Left hand pokes forward on interact.
            float poke = Mathf.Sin(interactTimer / 0.3f * Mathf.PI);
            Vector3 idle = Vector3.Scale(idleHandOffset, new Vector3(side, 1f, 1f)) + new Vector3(0.12f, 0.1f, 0.25f) * poke;
            target = view.TransformPoint(idle);
            grip = 0.8f;
            pointing = 0;
        }
        else
        {
            // Hands hang loosely at the sides. Walking and running swing them forward and back in turn,
            // each arm against the leg on its own side; at the front of a swing the hand comes up into view.
            float run = grounded ? Mathf.Clamp01(speed / 5f) : 0f;
            float swing = Mathf.Sin(walkPhase + (side > 0f ? Mathf.PI : 0f));
            float forward = Mathf.Max(0f, swing);
            // 0 at a walking stride, 1 at a long running stride: bigger swings.
            float reach = Mathf.InverseLerp(strideLength, strideLength * 2.2f, currentStride);
            // Arms hang a little out from the body, from shoulders wider than the hips.
            Vector3 hang = bodyShoulder - bodyUp * (upperArmLength + forearmLength) * 0.9f + bodyRight * (armHangOut * side) + bodyForward * 0.06f;
            // Running: elbows bent and fists pumping in front of the chest, swinging in towards the middle,
            // so at the top of each swing the hand comes up into the bottom of the view, first-person style.
            Vector3 pump = bodyShoulder
                + bodyForward * (0.24f + (0.26f + 0.12f * reach) * swing * armSwingScale)
                + bodyUp * (-0.4f + ((0.24f + 0.1f * reach) * forward - 0.1f * Mathf.Max(0f, -swing)) * armSwingScale)
                - bodyRight * (side * (0.03f + 0.12f * forward));
            target = Vector3.Lerp(hang, pump, run);
            target += bodyUp * (Mathf.Sin(Time.time * 1.7f + side) * 0.006f);
            // In the air (only a real jump or fall, not a short drop over a bump): arms out for balance,
            // swung forward and up on the way up, thrown up and flailing on the way down.
            float calm = airborne * (1f - Mathf.Max(rising, falling));
            target += (bodyUp * 0.2f + bodyRight * (0.15f * side) + bodyForward * 0.08f) * calm;
            target += (bodyUp * 0.3f + bodyForward * 0.25f + bodyRight * (0.06f * side)) * rising;
            target += (bodyUp * 0.5f + bodyRight * (0.28f * side)) * falling;
            target += (bodyUp * Mathf.Sin(airPhase + side * 1.7f) * 0.09f + bodyForward * Mathf.Cos(airPhase * 1.3f + side) * 0.1f) * falling;
            // Landing: hands drop and come forward to take the jolt.
            target += (bodyForward * 0.18f - bodyUp * 0.12f + bodyRight * (0.05f * side)) * landing;
            // palmNormal is the way the back of the hand faces: outward, so the palms face the legs.
            palmNormal = Vector3.Slerp(bodyRight * side, -bodyUp, falling);
            // Loose and relaxed at rest, curled a bit more when running, splayed and fluttering when falling.
            grip = Mathf.Lerp(0.3f, 0.8f, run); // loose at rest, loose fists when running
            grip = Mathf.Lerp(grip, 0.05f, falling);
            grip = Mathf.Lerp(grip, 0.65f, landing);
            spread = falling;
            flutter = 0.05f + falling * 0.12f;
        }

        // Smooth in camera space, so the hands never trail behind when the view moves fast.
        Vector3 localTarget = view.InverseTransformPoint(target);
        // The climber already animates each reach. Another camera-space filter makes planted hands slide.
        arm.current = arm.started && !climbing && !(petting && petter.DraggingBody)
            ? Vector3.Lerp(arm.current, localTarget, 1f - Mathf.Exp(-handFollow * deltaTime)) : localTarget;
        arm.started = true;
        arm.grip = Mathf.MoveTowards(arm.grip, grip, deltaTime * 6f);
        for (int f = 0; f < 4; f++)
        {
            float wobble = Mathf.Sin(Time.time * (2.1f + f * 0.7f) + f * 1.3f + side) * flutter;
            arm.fingerGoal[f] = f == pointing ? 0.05f : Mathf.Clamp01(grip + wobble + (f - 1.5f) * 0.03f);
        }
        arm.spreadGoal = spread;

        SolveTwoBone(arm, shoulder, view.TransformPoint(arm.current), pole, upperArmLength, forearmLength, out Vector3 wrist);
        PoseHand(arm, wrist, palmNormal, view, side, deltaTime);
    }

    private void PoseHand(Limb arm, Vector3 wrist, Vector3 palmNormal, Transform view, float side, float deltaTime)
    {
        Vector3 forward = (wrist - arm.elbow.position).normalized;
        Vector3 up = Vector3.ProjectOnPlane(palmNormal, forward);
        if (up.sqrMagnitude < 1e-4f) up = view.up;
        Quaternion handRotation = Quaternion.LookRotation(forward, up.normalized);
        arm.end.SetPositionAndRotation(wrist, handRotation);
        if (arm.webbedHand != null)
        {
            // PlaceSegment points its Y axis from shoulder to elbow.
            Vector3 shoulder = arm.upper.position - arm.upper.up * arm.upper.localScale.y;
            arm.webbedHand.PoseArmSurface(shoulder, arm.elbow.position, wrist, armThickness);
        }

        if (arm.webbedHand != null)
        {
            // Webbing couples all three fingers, including the interaction pointing pose.
            arm.webbedHand.Pose(arm.fingerGoal[0], arm.grip, deltaTime);
            return;
        }

        // Fingers: two segments each. Each finger closes at its own speed, so a grab ripples from
        // the index finger to the little finger; open hands splay the fingers apart.
        arm.spread = Mathf.MoveTowards(arm.spread, arm.spreadGoal, deltaTime * 5f);
        for (int f = 0; f < 4; f++)
        {
            arm.fingerCurl[f] = Mathf.MoveTowards(arm.fingerCurl[f], arm.fingerGoal[f], deltaTime * FingerSpeed[f]);
            float curl = Mathf.Lerp(8f, 90f, arm.fingerCurl[f]);
            Transform first = arm.fingers[f * 2];
            Transform second = arm.fingers[f * 2 + 1];
            first.localRotation = Quaternion.Euler(curl + f * 4f, (f - 1.5f) * (6f + 9f * arm.spread) * side, 0f);
            second.localRotation = Quaternion.Euler(curl * 0.9f, 0f, 0f);
        }
    }

    // ---------------- Legs ----------------

    private void UpdateLeg(Limb leg, float side, float speed, bool grounded, bool climbing, float deltaTime)
    {
        leg.webbedHand.SetFootVisible(!controller.WearingSkateShoes || controller.RidingGecko);
        Transform orientation = controller.Orientation != null ? controller.Orientation : controller.transform;
        Vector3 centre = controller.transform.position;
        Vector3 hip = centre + Vector3.up * hipHeight + orientation.right * (hipWidth * side);
        float legLength = thighLength + shinLength;
        Vector3 target;

        if (climbing && climber.GetFoot(side > 0f ? 1 : 0, out Vector3 foothold))
        {
            target = foothold;
        }
        else if (grounded && controller.WearingSkateShoes)
        {
            // Plant both feet in a staggered skating stance instead of running in place.
            target = hip + Vector3.down * (legLength * 0.91f) +
                orientation.forward * (side * 0.12f) + orientation.right * (side * 0.08f);
            target += Vector3.up * (0.12f * landing);
        }
        else if (grounded)
        {
            float phase = walkPhase + (side > 0f ? 0f : Mathf.PI);
            float amount = Mathf.Clamp01(speed / 6f);
            // Longer strides swing the legs further and lift the knees higher.
            Vector3 swing = orientation.forward * (Mathf.Sin(phase) * Mathf.Min(currentStride * 0.4f, 0.55f) * amount);
            float lift = Mathf.Max(0f, Mathf.Cos(phase)) * Mathf.Lerp(0.18f, 0.32f, Mathf.InverseLerp(strideLength, strideLength * 2.2f, currentStride)) * amount;
            target = hip + Vector3.down * (legLength * 0.97f - lift) + swing + orientation.right * (0.03f * side);
            // Landing: knees bend to take the jolt.
            target += Vector3.up * (0.28f * landing) + orientation.forward * (0.08f * landing);
        }
        else
        {
            // Airborne: knees up and feet tucked on the way up; on the way down the legs pedal
            // and reach for the ground, wilder the faster the fall.
            float sidePhase = side > 0f ? 0f : Mathf.PI;
            target = hip + Vector3.down * (legLength * Mathf.Lerp(0.82f, 0.7f, rising)) + orientation.forward * (0.08f + 0.1f * rising);
            target += orientation.forward * (Mathf.Sin(airPhase + sidePhase) * 0.2f * falling);
            target += Vector3.up * (Mathf.Max(0f, Mathf.Cos(airPhase + sidePhase)) * 0.15f * falling);
            target += orientation.right * (0.06f * side * falling);
        }

        // Smooth relative to the hip, so the feet never trail behind when the body moves fast.
        leg.current = leg.started ? Vector3.Lerp(leg.current, target - hip, 1f - Mathf.Exp(-14f * deltaTime)) : target - hip;
        leg.started = true;
        Vector3 pole = orientation.forward + orientation.right * (0.15f * side);
        SolveTwoBone(leg, hip, hip + leg.current, pole, thighLength, shinLength, out Vector3 ankle);
        leg.end.SetPositionAndRotation(ankle + orientation.forward * 0.06f, Quaternion.LookRotation(orientation.forward, Vector3.up));
        leg.webbedHand.PoseArmSurface(hip, leg.elbow.position, ankle, legThickness);
    }

    // ---------------- IK ----------------

    /// <summary>Analytic two-bone IK; places both segments and the middle joint.</summary>
    private static void SolveTwoBone(Limb limb, Vector3 start, Vector3 target, Vector3 pole, float a, float b, out Vector3 end)
    {
        Vector3 toTarget = target - start;
        float distance = Mathf.Clamp(toTarget.magnitude, 0.01f, a + b - 0.001f);
        Vector3 direction = toTarget.sqrMagnitude > 1e-8f ? toTarget.normalized : Vector3.down;
        float along = (a * a + distance * distance - b * b) / (2f * distance);
        float height = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
        Vector3 bend = Vector3.ProjectOnPlane(pole, direction);
        bend = bend.sqrMagnitude > 1e-6f ? bend.normalized : Vector3.Cross(direction, Vector3.right).normalized;

        Vector3 middle = start + direction * along + bend * height;
        end = start + direction * distance;

        PlaceSegment(limb.upper, start, middle);
        PlaceSegment(limb.lower, middle, end);
        limb.elbow.position = middle;
    }

    private static void PlaceSegment(Transform segment, Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float length = delta.magnitude;
        if (length < 1e-4f) return;
        // Capsule primitives are 2 units tall along Y.
        segment.SetPositionAndRotation(from + delta * 0.5f, Quaternion.FromToRotation(Vector3.up, delta / length));
        Vector3 scale = segment.localScale;
        segment.localScale = new Vector3(scale.x, length * 0.5f, scale.z);
    }

    // ---------------- Construction ----------------

    private Limb BuildLimb(string limbName, float thickness, bool hand, float side)
    {
        var limbRoot = new GameObject(limbName).transform;
        limbRoot.SetParent(root, false);
        var limb = new Limb
        {
            upper = Part(PrimitiveType.Capsule, "Upper", limbRoot, limbMaterial, new Vector3(thickness, 0.2f, thickness), hand),
            lower = Part(PrimitiveType.Capsule, "Lower", limbRoot, limbMaterial, new Vector3(thickness * 0.85f, 0.2f, thickness * 0.85f), hand),
            elbow = Part(PrimitiveType.Sphere, "Joint", limbRoot, jointMaterial, Vector3.one * thickness * 1.15f, hand),
        };

        if (hand)
        {
            // Unscaled hand pivot at the wrist; all sizes below are in metres.
            limb.end = new GameObject("Hand").transform;
            limb.end.SetParent(limbRoot, false);
            limb.webbedHand = limb.end.gameObject.AddComponent<WebbedPlayerHand>();
            limb.webbedHand.Initialize(side);
            limb.webbedHand.DressArm(limb.upper);
            limb.webbedHand.DressArm(limb.lower);
            limb.elbow.GetComponent<Renderer>().enabled = false;
            limb.webbedHand.CreateArmSurface(limbRoot);

        }
        else
        {
            limb.end = new GameObject("Foot").transform;
            limb.end.SetParent(limbRoot,false);
            limb.webbedHand = limb.end.gameObject.AddComponent<WebbedPlayerHand>();
            limb.webbedHand.InitializeFoot(side);
            limb.webbedHand.DressArm(limb.upper);
            limb.webbedHand.DressArm(limb.lower);
            limb.elbow.GetComponent<Renderer>().enabled = false;
            limb.webbedHand.CreateArmSurface(limbRoot);
        }
        return limb;
    }

    private static Transform Part(PrimitiveType type, string partName, Transform parent, Material material, Vector3 scale, bool viewOnly)
    {
        GameObject part = VisualPrimitive.Create(type);
        part.name = partName;
        part.transform.SetParent(parent, false);
        part.transform.localScale = scale;
        var renderer = part.GetComponent<MeshRenderer>();
        if (material != null) renderer.sharedMaterial = material;
        // Arms float in front of the camera, so their shadows would look detached.
        renderer.shadowCastingMode = viewOnly ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
        return part.transform;
    }
}
