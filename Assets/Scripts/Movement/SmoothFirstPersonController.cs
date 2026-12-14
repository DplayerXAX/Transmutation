using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Faithful Input System port of FullMovement's PlayerMovementAdvanced,
/// PlayerCam, MoveCamera and Sliding scripts, merged into one component.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody), typeof(PlayerCreatureStats))]
public sealed class SmoothFirstPersonController : MonoBehaviour
{
    public enum MovementState
    {
        Freeze,
        Unlimited,
        Walking,
        Sprinting,
        WallRunning,
        Climbing,
        Crouching,
        Sliding,
        Air,
        ChainsawDrive
    }

    [Header("Feature Toggles")]
    [SerializeField] private bool allowCrouch;
    [SerializeField] private bool allowDoubleJump;
    [Tooltip("Jump again in mid-air (every jump cooldown). Off: only from the ground, plus a short moment after walking off an edge. " +
             "Renamed from Allow Ungrounded Jump, so the old setting saved in every scene (on) no longer applies.")]
    [SerializeField] private bool allowAirJump;
    [SerializeField] private bool allowSliding;
    [SerializeField] private bool enableCameraFovAndTilt;

    [Header("Movement — FullMovement Values")]
    [SerializeField] private float walkSpeed = 7f;
    [SerializeField] private float sprintSpeed = 10f;
    [SerializeField] private float slideSpeed = 30f;
    [SerializeField] private float wallRunSpeed = 8.5f;
    [SerializeField] private float climbSpeed = 3f;
    [SerializeField] private float airMinSpeed = 7f;
    [SerializeField] private float speedIncreaseMultiplier = 1.5f;
    [Tooltip("Scales walk, sprint, crouch and air speed together (1 = values above).")]
    [Range(0.2f, 2f)] [SerializeField] private float moveSpeedScale = 0.75f;
    [SerializeField] private float slopeIncreaseMultiplier = 2.5f;
    [SerializeField] private float groundDrag = 4f;
    private PlayerSkateShoes skateShoes;
    public bool WearingSkateShoes => skateShoes != null && skateShoes.Equipped;
    public bool RidingGecko
    {
        get
        {
            // Mounting can add the drive after Start, before the next movement step.
            if (skateShoes == null) TryGetComponent<PlayerSkateShoes>(out skateShoes); // Try: a miss costs nothing (GetComponent builds an error text in the editor)
            return skateShoes != null && skateShoes.Gecko != null;
        }
    }

    [Header("Jumping — FullMovement Values")]
    [SerializeField] private float jumpForce = 12f;
    [SerializeField] private float jumpCooldown = 0.25f;
    [SerializeField] private float airMultiplier = 0.4f;

    [Header("View")]
    [Tooltip("Vertical field of view of the player's camera, set at start. 62 (since 2026-12-05) is about 95 degrees across on a wide screen, so far land and landmarks read bigger; 72 (about 104 across) was the earlier wide view. 0 leaves the camera as it is.")]
    [Range(0f, 110f)] [SerializeField] private float fieldOfView = 62f;

    [Header("Getting Unstuck")]
    [Tooltip("Count any solid, walkable surface underfoot as ground, whatever its layer (otherwise only What Is Ground).")]
    [SerializeField] private bool groundOnAnyLayer = true;
    [Tooltip("Give the body a frictionless material, so it slides off edges and out of corners instead of sticking to them " +
             "(walking speed and stopping are set by the movement itself, not by friction).")]
    [SerializeField] private bool frictionlessBody = true;
    [Tooltip("Pushing against something without moving for this long gives a small hop up and back to get free (0 = off).")]
    [Min(0f)] [SerializeField] private float unstickAfter = 0.45f;
    private float stuckFor;
    private Vector3 lastStuckCheck;

    [Header("Feel")]
    [Tooltip("How fast walking reaches full speed (m/s gained per second). Set to 0 for the old force-and-drag movement.")]
    [Min(0f)] [SerializeField] private float groundAcceleration = 60f;
    [Tooltip("How fast walking stops when the keys are let go (m/s lost per second).")]
    [Min(0f)] [SerializeField] private float groundDeceleration = 80f;
    [Tooltip("Steering in the air (m/s per second); with no keys held the air slowly takes the sideways speed.")]
    [Min(0f)] [SerializeField] private float airAcceleration = 22f;
    [Min(0f)] [SerializeField] private float airBrake = 4f;
    [Tooltip("Gravity times this while falling, so jumps come down quickly instead of hanging.")]
    [Min(1f)] [SerializeField] private float fallGravityMultiplier = 1.7f;
    [Tooltip("How quickly (m/s per second) a fall faster than an influence's top fall speed (worn Cave Parachute) is slowed to it.")]
    [Min(1f)] [SerializeField] private float fallBrake = 60f;
    [Tooltip("Gravity times this while still rising after a jump once the jump key is let go (tap = short hop).")]
    [Min(1f)] [SerializeField] private float shortHopGravityMultiplier = 2.4f;
    [Tooltip("A jump still works this long after walking off an edge (seconds).")]
    [Min(0f)] [SerializeField] private float coyoteTime = 0.1f;
    [Tooltip("A jump pressed this long before landing still happens on landing (seconds).")]
    [Min(0f)] [SerializeField] private float jumpBuffer = 0.12f;

    [Header("Crouching — FullMovement Values")]
    [SerializeField] private float crouchSpeed = 3.5f;
    [SerializeField] private float crouchYScale = 0.5f;

    [Header("Sliding — FullMovement Values")]
    [SerializeField] private float maxSlideTime = 2f;
    [SerializeField] private float slideForce = 200f;
    [SerializeField] private float slideYScale = 0.5f;

    [Header("Keys")]
    [SerializeField] private Key jumpKey = Key.Space;
    [SerializeField] private Key sprintKey = Key.LeftShift;
    [SerializeField] private Key crouchAndSlideKey = Key.LeftCtrl;

    [Header("Ground Check — FullMovement Values")]
    [SerializeField] private float playerHeight = 2f;
    [SerializeField] private LayerMask whatIsGround;

    [Header("Slope Handling — FullMovement Values")]
    [SerializeField] private float maxSlopeAngle = 40f;

    [Header("Required References")]
    [Tooltip("The yaw-only Orientation child under Player.")]
    [SerializeField] private Transform orientation;
    [Tooltip("The CameraPos child on Player. CameraHolder follows this marker exactly like FullMovement's MoveCamera script.")]
    [SerializeField] private Transform cameraPosition;
    [Tooltip("The empty CameraHolder sibling of Player, containing PlayerCamera.")]
    [SerializeField] private Transform cameraHolder;
    [Tooltip("The Camera component on PlayerCamera.")]
    [SerializeField] private Camera playerCamera;

    [Header("Moving Frames")]
    [Tooltip("While inside a MovingFrame (the flying island), the view yaw turns with the frame's heading.")]
    [SerializeField] private bool turnWithMovingFrame = true;

    [Header("Camera — Input System Equivalent")]
    [Tooltip("Degrees per mouse-delta unit. This is not comparable to the old Input Manager value of 400.")]
    [SerializeField] private float sensitivityX = 0.12f;
    [SerializeField] private float sensitivityY = 0.12f;
    [Tooltip("Furthest the camera can look down / up, in degrees.")]
    [Range(0f, 90f)] [SerializeField] private float lookDownLimit = 60f;
    [Range(0f, 90f)] [SerializeField] private float lookUpLimit = 85f;
    [Tooltip("Look-down limit while climbing, so the view stays on the wall instead of inside it.")]
    [Range(0f, 90f)] [SerializeField] private float climbingLookDownLimit = 25f;

    [Header("Runtime State (Read Only)")]
    [SerializeField] private MovementState state;
    [SerializeField] private bool grounded;
    [SerializeField] private bool sliding;
    [SerializeField] private bool crouching;
    [SerializeField] private bool wallRunning;
    [SerializeField] private bool climbing;
    [SerializeField] private bool freeze;
    [SerializeField] private bool unlimited;
    [SerializeField] private bool restricted;
    [SerializeField] private float currentVelocity;

    public Transform Orientation => orientation;
    public Rigidbody Body => rb;
    internal MergeMotion MergeMotion { get; set; }
    public bool Grounded => grounded;
    public bool Sliding => sliding;
    public bool WallRunning => wallRunning;
    public bool Climbing => climbing;
    public bool Restricted => restricted;
    public MovementState State => state;
    public Vector3 LocomotionVelocity => rb != null ? rb.linearVelocity - rideVelocity - windVelocity : Vector3.zero;
    public bool WalkingAnimationActive => grounded && !BubbleMovementBlocked && FishingInputOwner == null &&
        !restricted && !WearingSkateShoes && (horizontalInput * horizontalInput + verticalInput * verticalInput > .01f) &&
        (state == MovementState.Walking || state == MovementState.Sprinting || state == MovementState.Crouching);
    public float CurrentVelocity => currentVelocity;
    public Camera PlayerCamera => playerCamera;
    public LayerMask GroundLayers => whatIsGround;
    private BubbleCapture bubbleCapture;
    private bool bubbleMovementLocked;
    private int suppressedJumpFrame = -1;
    public FishingPoleCreature FishingInputOwner { get; set; }
    /// <summary>
    /// External gravity hook: while set, something outside the controller (World/GravityWell water) moves the body
    /// each physics step instead of walking, jumping gravity and the speed limit. Return false to walk this step.
    /// Not called while climbing, restricted (Rewind Coil) or kinematic.
    /// </summary>
    public System.Func<Rigidbody, bool> ExternalMotion { get; set; }

    /// <summary>
    /// Claims <see cref="ExternalMotion"/> for one owner (a Cave Parachute dash, for example) only if nothing else
    /// holds it, so two systems never overwrite each other. Returns false when it is already taken.
    /// </summary>
    public bool TryClaimExternalMotion(System.Func<Rigidbody, bool> step)
    {
        if (step == null || ExternalMotion != null) return false;
        ExternalMotion = step;
        return true;
    }

    /// <summary>Gives <see cref="ExternalMotion"/> back, but only if this owner still holds it.</summary>
    public void ReleaseExternalMotion(System.Func<Rigidbody, bool> step)
    {
        if (step != null && ExternalMotion == step) ExternalMotion = null;
    }
    public bool IsFishingBlockedExternally => BoneRide.Busy || bubbleMovementLocked || (bubbleCapture != null && bubbleCapture.BlocksPlayerMovement);
    public bool BubbleMovementBlocked => FishingInputOwner != null || BoneRide.Busy || bubbleMovementLocked || suppressedJumpFrame == Time.frameCount ||
        (bubbleCapture != null && bubbleCapture.BlocksPlayerMovement);

    public bool IsContainingBubble(Collider collider) => bubbleCapture != null && bubbleCapture.IsCaptured &&
        collider.GetComponentInParent<TrappingBubble>() == bubbleCapture.OwningBubble;

    public void BeginBubbleMovementLock()
    {
        GetComponent<PlayerBugGrip>()?.Release(false);
        if (rb == null) TryGetComponent<Rigidbody>(out rb);
        bubbleCapture = GetComponent<BubbleCapture>();
        // Cancel traversal first: a ledge or hand climb may own a kinematic body.
        GetComponent<AdvancedFirstPersonTraversal>()?.StopForBubbleCapture();
        var climbers = FindObjectsByType<HandClimber>(FindObjectsSortMode.None);
        foreach (var climber in climbers) if (climber.Controls(this)) climber.StopForBubbleCapture();
        // Keep the current body scale while captured; movement updates are suspended below.
        bubbleMovementLocked = true;
        horizontalInput = verticalInput = 0f;
    }

    public void EndBubbleMovementLock()
    {
        bubbleMovementLocked = false;
        // A release of Ctrl during capture must not leave the restored player crouched or sliding.
        if (!IsKeyPressed(crouchAndSlideKey))
        {
            if (crouching) StopCrouch();
            if (sliding) StopSlide();
        }
    }
    public void SuppressJumpForCurrentFrame() => suppressedJumpFrame = Time.frameCount;
    /// <summary>Editor / development builds only: jump again in mid-air any number of times (F10, Dev/DevContinuousJump).</summary>
    public static bool DevContinuousJump;
    public void PrepareBubbleEscape()
    {
        // A grounded capture can retain ground drag through several fixed steps in the escape frame.
        grounded = false;
        rb.linearDamping = 0f;
        exitingSlope = true;
        CancelInvoke(nameof(ResetJump));
        Invoke(nameof(ResetJump), jumpCooldown);
        SuppressJumpForCurrentFrame();
    }

    private Rigidbody rb;
    private AdvancedFirstPersonTraversal advancedController;
    /// <summary>Editor / development builds only: extra walk, sprint and air speed (F11, Dev/DevSpeedBoost). 1 = normal.</summary>
    public static float DevSpeed = 1f;

    private float moveSpeed;
    private float desiredMoveSpeed;
    private float lastDesiredMoveSpeed;
    private float horizontalInput;
    private float verticalInput;
    private Vector3 moveDirection;
    private float startYScale;
    private bool readyToJump;
    private bool doubleJumpAvailable;
    private bool exitingSlope;
    private bool keepMomentum;
    private RaycastHit slopeHit;
    private float slideTimer;
    private float xRotation;
    private float yRotation;
    private Coroutine speedLerpCoroutine;
    private IRideSurface rideSurface;
    private RaycastHit rideGround;
    private Vector3 rideVelocity;
    private MovementFrameMember islandMember;
    private MovingFrame yawFrame;
    private float yawFrameHeading;

    private void Reset()
    {
        orientation = transform.Find("Orientation");
        cameraPosition = transform.Find("CameraPos");
        if (cameraPosition == null)
            cameraPosition = transform.Find("CameraPosition");

        if (transform.parent != null)
            cameraHolder = transform.parent.Find("CameraHolder");
        if (cameraHolder != null)
            playerCamera = cameraHolder.GetComponentInChildren<Camera>();
    }

    private void Awake()
    {
        // RequireComponent does not repair already-authored scenes/prefabs.
        PlayerCreatureStats.EnsureFor(this);
    }

    private void Start()
    {
        rb = GetComponent<Rigidbody>();
        advancedController = GetComponent<AdvancedFirstPersonTraversal>();
        rb.freezeRotation = true;

        readyToJump = true;
        doubleJumpAvailable = allowDoubleJump;
        startYScale = transform.localScale.y;

        yRotation = orientation != null ? orientation.eulerAngles.y : transform.eulerAngles.y;
        xRotation = cameraHolder != null ? NormalizeAngle(cameraHolder.eulerAngles.x) : 0f;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (playerCamera != null && fieldOfView > 0f) playerCamera.fieldOfView = fieldOfView;
        if (frictionlessBody)
        {
            var slick = new PhysicsMaterial("Player (frictionless)")
            {
                dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum,
            };
            foreach (Collider own in GetComponents<Collider>()) if (!own.isTrigger) own.sharedMaterial = slick;
        }
        skateShoes = GetComponent<PlayerSkateShoes>();
    }

    // ---- Wind (Physics/Wind/README). The body moves at own velocity + windVelocity. Every movement step
    // strips the wind first, so steering, braking, speed limits and jumps only ever see the player's own
    // motion, then puts it back. Against a wind wall, the along-wind result is ownSpeed - windSpeed.
    private Vector3 windVelocity;
    private float windGrip;
    private PlayerCreatureStats windStats;
    /// <summary>Wind currently carrying the player (world space).</summary>
    public Vector3 WindVelocity => windVelocity;

    private bool WindBlocked => rb == null || rb.isKinematic || chainsaw != null || climbing || wallRunning ||
        restricted || freeze || BoneRide.Busy || bubbleMovementLocked || (bubbleCapture != null && bubbleCapture.BlocksPlayerMovement);

    private Vector3 StripWind()
    {
        Vector3 wind = windVelocity;
        if (wind != Vector3.zero && rb != null && !rb.isKinematic) rb.linearVelocity -= wind;
        return wind;
    }

    private void RestoreWind(Vector3 wind)
    {
        if (WindBlocked) { windVelocity = Vector3.zero; return; }
        windVelocity = wind;
        if (wind != Vector3.zero) rb.linearVelocity += wind;
    }

    private void StepWind(Vector3 previous)
    {
        if (WindBlocked || (WindArea.Active.Count == 0 && previous == Vector3.zero)) { windVelocity = Vector3.zero; return; }
        if (windStats == null) windStats = PlayerCreatureStats.EnsureFor(this);
        float resistance = windStats != null ? windStats.WindResistance : 0f;
        Vector3 next = WindField.StepOffset(previous, rb.worldCenterOfMass, resistance, ref windGrip, Time.fixedDeltaTime, out _);
        RestoreWind(next);
    }

    private void Update()
    {
        Vector3 wind = StripWind();
        try { UpdateMovement(); }
        finally { RestoreWind(wind); }
    }

    private void FixedUpdate()
    {
        RefreshInfluence();
        Vector3 wind = StripWind();
        try { FixedUpdateMovement(); }
        finally { StepWind(wind); }
    }

    private void UpdateMovement()
    {
        ValidateChainsaw();
        if (BubbleMovementBlocked)
        {
            horizontalInput = verticalInput = 0; jumpHeld = false; jumpPressedAt = float.MinValue;
            FollowCameraPosition();
            ReadCameraInput();
            return;
        }
        GroundCheck();
        if (grounded && Time.time >= groundBrakingResumesAt) impulseAirborne = false;

        if (grounded)
            doubleJumpAvailable = allowDoubleJump;

        ReadMovementInput();
        if (chainsaw == null)
        {
            SpeedControl();
            StateHandler();
        }
        else state = MovementState.ChainsawDrive;
        FollowCameraPosition();
        ReadCameraInput();

        rb.linearDamping = chainsaw == null && grounded && !Flung && !ImpulseMotion && !(skateShoes != null && skateShoes.CanDrive) && groundAcceleration <= 0f ? groundDrag : 0f;
        currentVelocity = rb.linearVelocity.magnitude;

        if (!allowCrouch && crouching)
            StopCrouch();
        if (!allowSliding && sliding)
            StopSlide();
    }

    private void FixedUpdateMovement()
    {
        ValidateChainsaw();
        if (FishingInputOwner != null && !IsFishingBlockedExternally)
        {
            // Fishing owns the keys, not the Rigidbody. Keep passive physics and
            // normal grounded stopping alive when a bite interrupts a walk.
            GroundCheck();
            InheritRideAcceleration();
            if (grounded && Time.time >= groundBrakingResumesAt) impulseAirborne = false;
            if (!rb.isKinematic)
            {
                rb.useGravity = true;
                rb.linearDamping = 0;
                if (grounded && !Flung && !ImpulseMotion)
                {
                    Vector3 relative = rb.linearVelocity - rideVelocity;
                    Vector3 flat = Vector3.MoveTowards(new Vector3(relative.x, 0, relative.z), Vector3.zero,
                        Mathf.Max(groundDeceleration, groundDrag) * Time.fixedDeltaTime);
                    rb.linearVelocity = rideVelocity + new Vector3(flat.x, relative.y, flat.z);
                }
                ExtraGravity();
                velocityBeforePhysics = rb.linearVelocity;
            }
            return;
        }
        if (BubbleMovementBlocked) return;
        // Rising ends at the apex even when riding skips the extra-gravity pass.
        // Otherwise a previous jump can permanently suppress skate support/braking.
        if (rb.linearVelocity.y <= 0f) ownJumpRising = false;
        if (ExternalMotion != null && !rb.isKinematic && !climbing && !restricted && ExternalMotion(rb))
        {
            velocityBeforePhysics = rb.linearVelocity;
            return;
        }
        UpdateRideSupport();
        InheritRideAcceleration();
        if (chainsaw != null)
        {
            StepChainsaw();
            ExtraGravity();
            velocityBeforePhysics = rb.linearVelocity;
            return;
        }
        MovePlayer();
        ExtraGravity();
        Unstick();

        if (sliding)
            SlidingMovement();
        velocityBeforePhysics = rb.isKinematic ? Vector3.zero : rb.linearVelocity;
    }
    private Chainsaw chainsaw;
    internal bool ChainsawRiding => chainsaw != null;
    private float sawHeading;
    private Collider sawRiderCollider;
    private bool SawMovementBlocked => rb == null || rb.isKinematic || BubbleMovementBlocked ||
        freeze || restricted || unlimited || climbing || wallRunning || crouching || sliding || Flung;

    internal bool EngageChainsaw(Chainsaw saw)
    {
        if (!isActiveAndEnabled || SawMovementBlocked || (chainsaw != null && chainsaw != saw)) return false;
        if (chainsaw == null) sawHeading = LookYaw;
        if (sawRiderCollider == null) TryGetComponent<Collider>(out sawRiderCollider);
        chainsaw = saw;
        return true;
    }

    internal void EndChainsaw(Chainsaw saw)
    {
        if (chainsaw == saw) chainsaw = null;
    }

    private void ValidateChainsaw()
    {
        if (chainsaw != null && (SawMovementBlocked || !chainsaw.CanDrive(this)))
            chainsaw.CancelRide();
    }

    private void OnDisable()
    {
        if (chainsaw != null) chainsaw.CancelRide();
    }

    private void StepChainsaw()
    {
        rb.useGravity = true;
        rb.linearDamping = 0f;
        RaycastHit ground = rideGround;
        grounded = (rideSurface != null || CastGround(out ground)) &&
            Vector3.Angle(ground.normal, Vector3.up) <= chainsaw.MaximumSlope &&
            !(ownJumpRising && (exitingSlope || rb.linearVelocity.y > 0f));
        float dt = Time.fixedDeltaTime;
        Vector3 heading = Quaternion.Euler(0f, sawHeading, 0f) * Vector3.forward;
        Vector3 relative = rb.linearVelocity - rideVelocity;
        Vector3 tangent = Vector3.ProjectOnPlane(relative, ground.normal);
        float speed = tangent.magnitude;
        if (grounded)
        {
            float turn = horizontalInput * chainsaw.TurnRate * dt;
            // Limit slip so sustained steering cannot wind the nose a full turn ahead of travel.
            if (speed > 1f && turn != 0f)
            {
                float travelYaw = Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg;
                float slip = Mathf.DeltaAngle(travelYaw, sawHeading);
                if (Mathf.Sign(turn) == Mathf.Sign(slip))
                    turn = Mathf.Sign(turn) * Mathf.Min(Mathf.Abs(turn), Mathf.Max(0f, 30f - Mathf.Abs(slip)));
            }
            sawHeading += turn;
            yRotation += turn;
            heading = Quaternion.Euler(0f, sawHeading, 0f) * Vector3.forward;
            Vector3 wanted = Vector3.ProjectOnPlane(heading, ground.normal).normalized;
            Vector3 direction = wanted;
            if (speed >= 0.001f)
            {
                float maxDegrees = chainsaw.SideAcceleration * dt / speed * Mathf.Rad2Deg;
                float angle = Vector3.SignedAngle(tangent, wanted, ground.normal);
                direction = Quaternion.AngleAxis(Mathf.Clamp(angle, -maxDegrees, maxDegrees), ground.normal) * (tangent / speed);
            }
            float nextSpeed = Mathf.MoveTowards(speed, chainsaw.TopSpeed, chainsaw.Acceleration * dt);
            rb.linearVelocity = rideVelocity + direction * nextSpeed;
            // Teeth provide traction along the grade. Gravity still loads the body against the ground.
            rb.AddForce(-Vector3.ProjectOnPlane(Physics.gravity, ground.normal), ForceMode.Acceleration);
        }
        chainsaw.UpdateRidePose(rb.position, heading, ground, grounded, speed);
    }

    private Vector3 velocityBeforePhysics;
    public event System.Action<float> Landed;
    private void OnCollisionEnter(Collision collision)
    {
        if (rb == null || rb.isKinematic) return;
        float speed = 0f;
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            if (normal.y < 0.55f) continue;
            speed = Mathf.Max(speed, Mathf.Max(-Vector3.Dot(velocityBeforePhysics, normal), Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal))));
        }
        if (speed > 1f) Landed?.Invoke(speed);
    }

    private void GroundCheck()
    {
        if (skateShoes != null && skateShoes.SuppressGrounding)
        {
            grounded = false;
            rideSurface = null;
            rideVelocity = Vector3.zero;
            return;
        }
        grounded = CastGround(out _);
        UpdateRideSupport();
    }

    private object lastRideOwner;
    private Vector3 lastRideVelocity;
    /// <summary>
    /// When the thing carrying the player (a moving frame it is inside, or a ride surface under it) changes
    /// speed or direction between physics steps, the player changes with it at once, as dynamic creatures
    /// on a frame do. Otherwise that change reads as the player's own relative motion, which ground braking
    /// (a few metres per second per second) can only remove over several steps: on the moving island's far
    /// edges, where turning moves the deck sideways fastest, that lag was a visible sideways shake.
    /// Horizontal only: grounded riders already take the support's vertical speed in UpdateRideSupport.
    /// </summary>
    private void InheritRideAcceleration()
    {
        object owner = islandMember != null && islandMember.Frame != null ? islandMember.Frame : rideSurface;
        if (owner != null && ReferenceEquals(owner, lastRideOwner) && rb != null && !rb.isKinematic)
        {
            Vector3 change = rideVelocity - lastRideVelocity;
            rb.linearVelocity += new Vector3(change.x, 0f, change.z);
        }
        lastRideOwner = owner;
        lastRideVelocity = rideVelocity;
    }

    private void UpdateRideSupport()
    {
        rideSurface = null;
        rideVelocity = Vector3.zero;
        if (islandMember == null) TryGetComponent<MovementFrameMember>(out islandMember);
        if (islandMember != null && islandMember.Frame != null && rb != null && !rb.isKinematic)
            rideVelocity = islandMember.Frame.VelocityAt(rb.position);
        if (rb == null || rb.isKinematic || climbing || restricted || wallRunning ||
            (BubbleMovementBlocked && FishingInputOwner == null) || IsFishingBlockedExternally ||
            (skateShoes != null && skateShoes.SuppressGrounding) ||
            (ownJumpRising && (exitingSlope || rb.linearVelocity.y > 0f))) return;
        // The same ray as the ground check; only ride surfaces (compost backs, the Ore Colossus) accept it here.
        if (!GroundRay(whatIsGround, out RaycastHit ground)) return;
        var surface = ground.collider.GetComponentInParent<IRideSurface>();
        if (surface == null || !surface.Supports(ground.collider) || Vector3.Angle(ground.normal, Vector3.up) > maxSlopeAngle) return;
        rideSurface = surface;
        rideGround = ground;
        grounded = true;
        rideVelocity = surface.VelocityAt(rb.position);
        if (islandMember != null && islandMember.Frame != null && !ownJumpRising)
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, rideVelocity.y, rb.linearVelocity.z);
    }

    // ---- Ground check: the FullMovement tutorial's single ray. ----
    // One ray from the middle of the body straight down, half the standing height plus a little. Starting
    // in the middle means it always begins inside the body, never inside the floor, so slopes up to
    // maxSlopeAngle, crouching and sliding (a shorter body, nearer the floor) all just work.
    private const float GroundRayExtra = 0.2f;

    /// <summary>Middle of the body. Mounted on a gecko or chainsaw, the physics pose: interpolation can leave
    /// the rendered transform behind the mount's height change, and mounting must not read as a jump.</summary>
    private Vector3 BodyCenter => chainsaw != null || RidingGecko ? rb.position : transform.position;

    private float MergeSize => MergeMotion ? MergeMotion.Size : 1f;
    private float GroundRayLength => playerHeight * 0.5f * MergeSize + GroundRayExtra + (RidingGecko ? SkateGecko.RideHeight : 0f);

    /// <summary>The nearest hit of the ground ray on these layers, skipping the player's own colliders.</summary>
    private bool GroundRay(int mask, out RaycastHit hit)
    {
        int count = ReflectionPhysics.RaycastNonAlloc(BodyCenter, Vector3.down, groundHits, GroundRayLength, mask, QueryTriggerInteraction.Ignore);
        hit = default;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit candidate = groundHits[i];
            if (candidate.distance >= nearest || candidate.collider.attachedRigidbody == rb ||
                candidate.collider.transform.IsChildOf(transform)) continue;
            nearest = candidate.distance;
            hit = candidate;
        }
        return hit.collider != null;
    }

    private bool CastChainsawGround(out RaycastHit hit)
    {
        // Match the player's rounded foot. A thin box can begin inside an uphill face.
        Bounds bounds = sawRiderCollider.bounds;
        float radius = Mathf.Min(Mathf.Min(bounds.extents.x, bounds.extents.z), bounds.extents.y);
        Vector3 footCenter = rb.position + Vector3.up * (bounds.min.y - transform.position.y + radius);
        float lift = 0.35f;
        int mask = groundOnAnyLayer ? AnyGroundMask | whatIsGround.value : whatIsGround.value;
        int count = ReflectionPhysics.SphereCastNonAlloc(footCenter + Vector3.up * lift, radius * 0.94f,
            Vector3.down, groundHits, lift + 0.22f, mask, QueryTriggerInteraction.Ignore);
        hit = default;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit candidate = groundHits[i];
            if (candidate.distance <= 0f || candidate.distance >= nearest ||
                candidate.collider.attachedRigidbody == rb || candidate.collider.transform.IsChildOf(chainsaw.transform) ||
                Vector3.Angle(candidate.normal, Vector3.up) > chainsaw.MaximumSlope) continue;
            nearest = candidate.distance;
            hit = candidate;
        }
        return hit.collider != null;
    }

    internal bool CastGround(out RaycastHit hit)
    {
        if (chainsaw != null) return CastChainsawGround(out hit);
        if (WearingSkateShoes)
        {
            // Skates keep their own wider probe (a sphere just above the feet), unchanged by the ray revert.
            Vector3 feet = BodyCenter + Vector3.up * (-playerHeight * 0.5f + 0.25f - (RidingGecko ? SkateGecko.RideHeight : 0f));
            float lift = RidingGecko ? .85f : .4f;
            if (ReflectionPhysics.SphereCast(feet + Vector3.up * lift, 0.2f,
                Vector3.down, out hit, lift + .05f, whatIsGround, QueryTriggerInteraction.Ignore)) return true;
        }
        if (GroundRay(whatIsGround, out hit)) return true;
        // Anything else solid and flat enough underfoot counts too (bones, rocks, decor on other layers):
        // standing on it without counting as grounded left the player floating, unable to walk or jump.
        return groundOnAnyLayer && GroundRay(AnyGroundMask, out hit) && Vector3.Angle(hit.normal, Vector3.up) <= maxSlopeAngle + 5f;
    }

    private readonly RaycastHit[] groundHits = new RaycastHit[16];
    // Every layer except Ignore Raycast (2), Water (4), UI (5) and Player (6).
    private const int AnyGroundMask = ~((1 << 2) | (1 << 4) | (1 << 5) | (1 << 6));

    /// <summary>For automated tests with no keyboard: the WASD axes to use.</summary>
    public Vector2 ScriptedMove { get; set; }

    private void ReadMovementInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (ThoughtJournal.IsOpen || WorldDebugMenu.BlocksPlayerInput)
        {
            // Thinking: stand still and keep what was typed out of movement.
            horizontalInput = verticalInput = 0f;
            jumpHeld = false;
            jumpPressedAt = float.MinValue;
            return;
        }
        if (keyboard == null)
        {
            horizontalInput = ScriptedMove.x;
            verticalInput = ScriptedMove.y;
            return;
        }

        horizontalInput = ReadAxis(keyboard, Key.A, Key.D);
        verticalInput = ReadAxis(keyboard, Key.S, Key.W);

        // One jump per key press; holding the key no longer hops again on landing. A press just before landing,
        // or just after walking off an edge, still counts.
        if (keyboard[jumpKey].wasPressedThisFrame) jumpPressedAt = Time.time;
        jumpHeld = keyboard[jumpKey].isPressed;
        if (grounded) lastGroundedAt = Time.time;
        bool wantsJump = Time.time - jumpPressedAt <= Mathf.Max(jumpBuffer, 0.0001f);
        if (MergeMotion && MergeMotion.OnSurface)
        {
            if (wantsJump) MergeMotion.JumpOff();
            jumpPressedAt = float.MinValue;
            return;
        }
        bool canJump = grounded || allowAirJump || DevContinuousJump || (Time.time - lastGroundedAt <= coyoteTime && !ownJumpRising);
        if (wantsJump && readyToJump && canJump)
        {
            readyToJump = false;
            jumpPressedAt = float.MinValue;
            Jump();
            Invoke(nameof(ResetJump), jumpCooldown);
        }
        else if (allowDoubleJump && keyboard[jumpKey].wasPressedThisFrame && !wantsJump &&
                 doubleJumpAvailable && !wallRunning)
        {
            doubleJumpAvailable = false;
            Jump();
        }

        if (chainsaw != null) return;

        if (allowCrouch && keyboard[crouchAndSlideKey].wasPressedThisFrame &&
            horizontalInput == 0f && verticalInput == 0f)
        {
            StartCrouch();
        }

        if (allowSliding && keyboard[crouchAndSlideKey].wasPressedThisFrame &&
            (horizontalInput != 0f || verticalInput != 0f))
        {
            StartSlide();
        }

        if (keyboard[crouchAndSlideKey].wasReleasedThisFrame)
        {
            if (crouching)
                StopCrouch();
            if (sliding)
                StopSlide();
        }
    }

    private static float ReadAxis(Keyboard keyboard, Key negative, Key positive)
    {
        return (keyboard[positive].isPressed ? 1f : 0f) -
               (keyboard[negative].isPressed ? 1f : 0f);
    }

    /// <summary>
    /// Turns the view with the frame's rendered heading, so riders keep facing the same way
    /// relative to the deck while it banks around a turn. Position already follows through the
    /// frame's point velocity. Uses the rendered (interpolated) pose, the same timeline the
    /// camera draws on.
    /// </summary>
    private void FollowFrameYaw()
    {
        if (islandMember == null) TryGetComponent<MovementFrameMember>(out islandMember);
        MovingFrame frame = turnWithMovingFrame && islandMember != null ? islandMember.Frame : null;
        if (frame == null) { yawFrame = null; return; }
        Vector3 forward = Vector3.ProjectOnPlane(frame.transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 1e-6f) return;
        float heading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        if (frame == yawFrame)
        {
            float delta = Mathf.DeltaAngle(yawFrameHeading, heading);
            yRotation += delta;
            sawHeading += delta;
        }
        yawFrame = frame;
        yawFrameHeading = heading;
    }

    private void ReadCameraInput()
    {
        FollowFrameYaw();
        if (ThoughtJournal.IsOpen || WorldDebugMenu.BlocksPlayerInput || Mouse.current == null || orientation == null || cameraHolder == null)
            return;

        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        float mouseX = mouseDelta.x * sensitivityX;
        float mouseY = mouseDelta.y * sensitivityY;

        yRotation = chainsaw == null ? yRotation + mouseX :
            sawHeading + Mathf.Clamp(Mathf.DeltaAngle(sawHeading, yRotation) + mouseX, -85f, 85f);
        xRotation -= mouseY;
        // Positive xRotation looks down. When the limit tightens (starting a climb), ease up to it.
        float lookDown = climbing ? Mathf.Min(lookDownLimit, climbingLookDownLimit) : lookDownLimit;
        xRotation = Mathf.Clamp(xRotation, -lookUpLimit, Mathf.Max(lookDown, xRotation - 150f * Time.deltaTime));

        cameraHolder.rotation = Quaternion.Euler(xRotation, yRotation, 0f);
        orientation.rotation = Quaternion.Euler(0f, yRotation, 0f);
    }

    private void FollowCameraPosition()
    {
        if (cameraHolder != null && cameraPosition != null)
            cameraHolder.position = cameraPosition.position;
    }

    /// <summary>
    /// Puts the camera on the eye point now. For code that moves the player itself after this component's
    /// Update (a rewind, a scripted pull): without it the view trails one frame behind and sees the body from outside.
    /// </summary>
    public void SnapCameraToEye() => FollowCameraPosition();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal void TeleportForDebug(Vector3 position, float yaw)
    {
        GetComponent<MovementFrameMember>()?.Leave();
        BeginSkateLaunch();
        lastRideOwner = null;
        lastRideVelocity = windVelocity = velocityBeforePhysics = Vector3.zero;
        horizontalInput = verticalInput = 0f;
        jumpHeld = false;
        jumpPressedAt = float.MinValue;
        rb.position = position;
        transform.position = position;
        rb.linearVelocity = rb.angularVelocity = Vector3.zero;
        SetLook(yaw, 0f);
        SnapCameraToEye();
    }
#endif

    private void StateHandler()
    {
        float scale = moveSpeedScale * DevSpeed * Influence.MoveSpeed;
        if (freeze)
        {
            state = MovementState.Freeze;
            rb.linearVelocity = Vector3.zero;
            desiredMoveSpeed = 0f;
        }
        else if (unlimited)
        {
            state = MovementState.Unlimited;
            desiredMoveSpeed = 999f;
        }
        else if (climbing)
        {
            state = MovementState.Climbing;
            desiredMoveSpeed = climbSpeed;
        }
        else if (wallRunning)
        {
            state = MovementState.WallRunning;
            desiredMoveSpeed = wallRunSpeed;
        }
        else if (sliding)
        {
            state = MovementState.Sliding;

            if (OnSlope() && rb.linearVelocity.y < 0.1f)
            {
                desiredMoveSpeed = slideSpeed;
                keepMomentum = true;
            }
            else
            {
                desiredMoveSpeed = sprintSpeed;
            }
        }
        else if (crouching)
        {
            state = MovementState.Crouching;
            desiredMoveSpeed = crouchSpeed * scale;
        }
        else if (grounded && IsKeyPressed(sprintKey))
        {
            state = MovementState.Sprinting;
            desiredMoveSpeed = sprintSpeed * scale;
        }
        else if (grounded)
        {
            state = MovementState.Walking;
            desiredMoveSpeed = walkSpeed * scale;
        }
        else
        {
            state = MovementState.Air;

            if (moveSpeed < airMinSpeed * scale)
                desiredMoveSpeed = airMinSpeed * scale;
        }

        bool desiredMoveSpeedHasChanged = desiredMoveSpeed != lastDesiredMoveSpeed;
        if (desiredMoveSpeedHasChanged)
        {
            if (keepMomentum)
            {
                if (speedLerpCoroutine != null)
                    StopCoroutine(speedLerpCoroutine);
                speedLerpCoroutine = StartCoroutine(SmoothlyLerpMoveSpeed());
            }
            else
            {
                moveSpeed = desiredMoveSpeed;
            }
        }

        lastDesiredMoveSpeed = desiredMoveSpeed;

        if (Mathf.Abs(desiredMoveSpeed - moveSpeed) < 0.1f)
            keepMomentum = false;
    }

    private IEnumerator SmoothlyLerpMoveSpeed()
    {
        float time = 0f;
        float difference = Mathf.Abs(desiredMoveSpeed - moveSpeed);
        float startValue = moveSpeed;

        while (time < difference)
        {
            moveSpeed = Mathf.Lerp(startValue, desiredMoveSpeed, time / difference);

            if (OnSlope())
            {
                float slopeAngle = Vector3.Angle(Vector3.up, slopeHit.normal);
                float slopeAngleIncrease = 1f + slopeAngle / 90f;
                time += Time.deltaTime * speedIncreaseMultiplier * slopeIncreaseMultiplier * slopeAngleIncrease;
            }
            else
            {
                time += Time.deltaTime * speedIncreaseMultiplier;
            }

            yield return null;
        }

        moveSpeed = desiredMoveSpeed;
        speedLerpCoroutine = null;
    }

    private void MovePlayer()
    {
        if (advancedController != null && advancedController.ExitingClimbWall)
            return;
        if (restricted)
            return;
        if (orientation == null)
            return;

        moveDirection = orientation.forward * verticalInput + orientation.right * horizontalInput;

        if (MergeMotion && MergeMotion.Steer(moveDirection, moveSpeed)) return;

        if (ImpulseMotion)
        {
            // A blast changes velocity once. Steering stays responsive without ground braking or slope glue.
            if (moveDirection.sqrMagnitude > 0.01f)
            {
                Vector3 flat = Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up);
                Vector3 wish = moveDirection.normalized * moveSpeed;
                if (flat.magnitude < moveSpeed || Vector3.Dot(flat, wish) < 0f)
                    flat = Vector3.MoveTowards(flat, wish, airAcceleration * Time.fixedDeltaTime);
                rb.linearVelocity = new Vector3(flat.x, rb.linearVelocity.y, flat.z);
            }
            rb.useGravity = true;
            return;
        }

        if (skateShoes == null) TryGetComponent<PlayerSkateShoes>(out skateShoes);
        if (skateShoes != null)
        {
            bool support = !skateShoes.SuppressGrounding && CastGround(out skateGround);
            if (skateShoes.Move(moveDirection, moveSpeed, grounded && support && !exitingSlope && !ownJumpRising,
                skateGround, rideVelocity, maxSlopeAngle, Time.fixedDeltaTime, !exitingSlope && !ownJumpRising)) return;
        }

        if (groundAcceleration > 0f && !sliding && !wallRunning && !Flung)
        {
            SteerVelocity();
            rb.useGravity = !OnSlope();
            return;
        }

        if (OnSlope() && !exitingSlope)
        {
            rb.AddForce(GetSlopeMoveDirection(moveDirection) * moveSpeed * 20f, ForceMode.Force);

            if (rb.linearVelocity.y > 0f)
                rb.AddForce(Vector3.down * 80f, ForceMode.Force);
        }
        else if (grounded)
        {
            rb.AddForce(moveDirection.normalized * moveSpeed * 10f, ForceMode.Force);
        }
        else
        {
            rb.AddForce(moveDirection.normalized * moveSpeed * 10f * airMultiplier, ForceMode.Force);
        }

        rb.useGravity = !OnSlope();
    }

    private float jumpPressedAt = float.MinValue, lastGroundedAt = float.MinValue;
    private RaycastHit skateGround;
    private bool jumpHeld, ownJumpRising;

    /// <summary>
    /// Direct, predictable movement: the velocity is steered towards where the keys point, quickly on the
    /// ground (and stops quickly), more gently in the air. Speed from a throw or a bounce is kept in the air.
    /// </summary>
    private void SteerVelocity()
    {
        float dt = Time.fixedDeltaTime;
        bool input = moveDirection.sqrMagnitude > 0.01f;
        Vector3 velocity = rb.linearVelocity - rideVelocity;
        if (OnSlope() && !exitingSlope)
        {
            // Along the slope, so walking up and down hills keeps an even pace and does not bounce off.
            Vector3 wish = input ? GetSlopeMoveDirection(moveDirection) * moveSpeed : Vector3.zero;
            rb.linearVelocity = rideVelocity + Vector3.MoveTowards(velocity, wish, (input ? groundAcceleration : groundDeceleration) * dt);
            return;
        }
        Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
        Vector3 target = input ? moveDirection.normalized * moveSpeed : Vector3.zero;
        if (grounded)
            flat = Vector3.MoveTowards(flat, target, (input ? groundAcceleration : groundDeceleration) * dt);
        else if (input)
        {
            // Never brakes a launch that is already faster than walking in the direction held.
            if (flat.magnitude <= moveSpeed + 0.1f || Vector3.Dot(flat, target) < 0f)
                flat = Vector3.MoveTowards(flat, target, airAcceleration * dt);
        }
        else if (flat.magnitude <= moveSpeed + 0.1f)
            flat = Vector3.MoveTowards(flat, Vector3.zero, airBrake * dt);
        rb.linearVelocity = rideVelocity + new Vector3(flat.x, velocity.y, flat.z);
    }

    /// <summary>
    /// Off the ground but not falling (wedged in a corner, caught on a lip): the keys push but the body has not moved for a moment. A small hop
    /// up and back frees it.
    /// </summary>
    private void Unstick()
    {
        if (unstickAfter <= 0f || grounded || rb.isKinematic || restricted || climbing || wallRunning || Flung)
        {
            stuckFor = 0f;
            lastStuckCheck = rb.position;
            return;
        }
        bool pushing = moveDirection.sqrMagnitude > 0.01f;
        Vector3 moved = rb.position - lastStuckCheck;
        lastStuckCheck = rb.position;
        float expected = moveSpeed * Time.fixedDeltaTime;
        if (pushing && new Vector2(moved.x, moved.z).magnitude < expected * 0.08f) stuckFor += Time.fixedDeltaTime;
        else stuckFor = 0f;
        if (stuckFor < unstickAfter) return;
        stuckFor = 0f;
        Vector3 back = -moveDirection.normalized * 1.2f;
        rb.linearVelocity = new Vector3(back.x, 4.5f, back.z);
    }

    /// <summary>Heavier falls, and short hops when the jump key is let go early.</summary>
    private void ExtraGravity()
    {
        // Rider and airborne gecko share ordinary gravity so a straight jump stays together.
        if (skateShoes != null && skateShoes.Gecko != null) return;
        if (rb.isKinematic || !rb.useGravity || grounded || Flung || restricted || climbing || wallRunning) return;
        float vy = rb.linearVelocity.y;
        if (vy <= 0f) ownJumpRising = false;
        float multiplier = vy < 0f ? fallGravityMultiplier * Influence.FallSpeed : ownJumpRising && !jumpHeld ? shortHopGravityMultiplier : 1f;
        multiplier *= Influence.Gravity;
        // Below 1 (a worn Cave Parachute) this takes back part of the Rigidbody's own gravity.
        if (!Mathf.Approximately(multiplier, 1f)) rb.AddForce(Physics.gravity * (multiplier - 1f), ForceMode.Acceleration);
        // Top fall speed, only when an influence sets one (a worn Cave Parachute). Eased, so putting one on while
        // already falling fast brakes like a canopy opening instead of stopping dead.
        float cap = Influence.MaxFallSpeed;
        float pull = Physics.gravity.y * multiplier * Time.fixedDeltaTime; // what this step's gravity will add
        if (!float.IsInfinity(cap) && vy + pull < -cap)
        {
            Vector3 v = rb.linearVelocity;
            // Cancel this step's gravity too, so the step ends at the eased speed and holds there.
            v.y = Mathf.MoveTowards(vy, -cap, fallBrake * Time.fixedDeltaTime) - pull;
            rb.linearVelocity = v;
        }
    }

    private float flungUntil;
    private float groundBrakingResumesAt;
    private bool impulseAirborne;
    public bool ImpulseMotion => Time.time < groundBrakingResumesAt || (impulseAirborne && !grounded);

    public bool BlastMotion => ImpulseMotion;

    public void AddBlastImpulse(Vector3 velocityChange, float groundBrakeDelay = 0.18f) => AddMovementImpulse(velocityChange, groundBrakeDelay);

    public void AddMovementImpulse(Vector3 velocityChange, float groundBrakeDelay = 0.18f)
    {
        if (rb == null || rb.isKinematic) return;
        rb.linearVelocity += velocityChange;
        groundBrakingResumesAt = Mathf.Max(groundBrakingResumesAt, Time.time + groundBrakeDelay);
        impulseAirborne = true;
        ownJumpRising = false;
    }

    /// <summary>
    /// Something outside the player (a stretched tentacle cord, a spring) throws the body: the walking speed
    /// limit and ground drag are lifted for a moment so the throw is not cut short.
    /// </summary>
    public void Fling(Vector3 velocity, float seconds = 0.8f)
    {
        if (rb == null || rb.isKinematic) return;
        rb.linearVelocity = velocity;
        flungUntil = Time.time + seconds;
    }

    public bool Flung => Time.time < flungUntil;

    /// <summary>Jump impulse scale from the current influence (JumpBoostEffect, worn creatures). Gathered fresh when read.</summary>
    public float JumpMultiplier => RefreshInfluence().Jump;

    // ---- Influence (Movement/README "Worn creatures and influence"): multipliers from worn creatures and effect
    // components, gathered from scratch each physics step and read only here: move speed (StateHandler), fall
    // (ExtraGravity) and jump (Jump).
    private PlayerInfluences influences;
    /// <summary>The total influence acting on the player, from the last physics step.</summary>
    public PlayerInfluence Influence => influences != null ? influences.Current : PlayerInfluence.None;
    /// <summary>Gathers the influence now (normally once per physics step).</summary>
    public PlayerInfluence RefreshInfluence()
    {
        if (influences == null) influences = new PlayerInfluences(this);
        return influences.Refresh();
    }

    private void SpeedControl()
    {
        if (MergeMotion && MergeMotion.ControlsSpeed) return;
        // A climber drives the body kinematically; its velocity cannot be set.
        if (rb.isKinematic)
            return;
        if (Flung || ImpulseMotion || ExternalMotion != null) return;
        if (skateShoes != null && skateShoes.CanDrive) return;
        // The walking limit applies relative to a moving back, including its turn at this contact point.
        if (rideSurface != null || (islandMember != null && islandMember.Frame != null))
        {
            Vector3 relative = rb.linearVelocity - rideVelocity;
            Vector3 flat = new Vector3(relative.x, 0f, relative.z);
            flat = Vector3.ClampMagnitude(flat, moveSpeed);
            rb.linearVelocity = rideVelocity + new Vector3(flat.x, relative.y, flat.z);
            return;
        }
        if (OnSlope() && !exitingSlope)
        {
            if (rb.linearVelocity.magnitude > moveSpeed)
                rb.linearVelocity = rb.linearVelocity.normalized * moveSpeed;
        }
        else
        {
            Vector3 flatVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

            if (flatVelocity.magnitude > moveSpeed)
            {
                Vector3 limitedVelocity = flatVelocity.normalized * moveSpeed;
                rb.linearVelocity = new Vector3(limitedVelocity.x, rb.linearVelocity.y, limitedVelocity.z);
            }
        }
    }

    private void Jump()
    {
        if (rb.isKinematic)
            return;
        exitingSlope = true;
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, rideVelocity.y, rb.linearVelocity.z);
        rb.AddForce(transform.up * jumpForce * RefreshInfluence().Jump, ForceMode.Impulse);
        ownJumpRising = true;
    }

    private void ResetJump()
    {
        readyToJump = true;
        doubleJumpAvailable = allowDoubleJump;
        exitingSlope = false;
    }

    private void StartCrouch()
    {
        transform.localScale = new Vector3(transform.localScale.x, crouchYScale * MergeSize, transform.localScale.z);
        rb.AddForce(Vector3.down * 5f, ForceMode.Impulse);
        crouching = true;
    }

    private void StopCrouch()
    {
        transform.localScale = new Vector3(transform.localScale.x, startYScale * MergeSize, transform.localScale.z);
        crouching = false;
    }

    private void StartSlide()
    {
        if (wallRunning)
            return;

        sliding = true;
        transform.localScale = new Vector3(transform.localScale.x, slideYScale * MergeSize, transform.localScale.z);
        rb.AddForce(Vector3.down * 5f, ForceMode.Impulse);
        slideTimer = maxSlideTime;
    }

    private void SlidingMovement()
    {
        Vector3 inputDirection = orientation.forward * verticalInput + orientation.right * horizontalInput;

        if (!OnSlope() || rb.linearVelocity.y > -0.1f)
        {
            rb.AddForce(inputDirection.normalized * slideForce, ForceMode.Force);
            slideTimer -= Time.deltaTime;
        }
        else
        {
            rb.AddForce(GetSlopeMoveDirection(inputDirection) * slideForce, ForceMode.Force);
        }

        if (slideTimer <= 0f)
            StopSlide();
    }

    private void StopSlide()
    {
        sliding = false;
        transform.localScale = new Vector3(transform.localScale.x, startYScale * MergeSize, transform.localScale.z);
    }

    public bool OnSlope()
    {
        bool hasGround;
        if (rideSurface != null) { slopeHit = rideGround; hasGround = true; }
        else hasGround = CastGround(out slopeHit);
        if (hasGround && grounded)
        {
            float angle = Vector3.Angle(Vector3.up, slopeHit.normal);
            if (angle < maxSlopeAngle && angle != 0f)
                return true;
        }

        return false;
    }

    public Vector3 GetSlopeMoveDirection(Vector3 direction)
    {
        return Vector3.ProjectOnPlane(direction, slopeHit.normal).normalized;
    }

    public void SetWallRunning(bool value)
    {
        wallRunning = value;
    }

    internal void BeginSkateLaunch()
    {
        grounded = false;
        rideSurface = null;
        rideVelocity = Vector3.zero;
        lastGroundedAt = float.MinValue;
    }

    public void SetClimbing(bool value)
    {
        climbing = value;
    }

    /// <summary>Where the view looks: yaw and pitch in degrees (positive pitch looks down).</summary>
    public float LookYaw => yRotation;
    public float LookPitch => xRotation;

    /// <summary>Turns the view (used to turn the seated player towards a rest spot's scenic view).</summary>
    public void SetLook(float yaw, float pitch)
    {
        yRotation = chainsaw == null ? yaw : sawHeading + Mathf.Clamp(Mathf.DeltaAngle(sawHeading, yaw), -85f, 85f);
        xRotation = pitch;
        if (cameraHolder != null) cameraHolder.rotation = Quaternion.Euler(xRotation, yRotation, 0f);
        if (orientation != null) orientation.rotation = Quaternion.Euler(0f, yRotation, 0f);
    }

    public void SetRestricted(bool value)
    {
        restricted = value;
    }

    public void SetFreeze(bool value)
    {
        freeze = value;
    }

    public void SetUnlimited(bool value)
    {
        unlimited = value;
    }

    public void DoFov(float endValue)
    {
        if (!enableCameraFovAndTilt || playerCamera == null)
            return;

        playerCamera.DOFieldOfView(endValue, 0.25f);
    }

    public void DoTilt(float zTilt)
    {
        if (!enableCameraFovAndTilt || playerCamera == null)
            return;

        playerCamera.transform.DOLocalRotate(new Vector3(0f, 0f, zTilt), 0.25f);
    }

    private static bool IsKeyPressed(Key key)
    {
        return Keyboard.current != null && Keyboard.current[key].isPressed;
    }

    private static float NormalizeAngle(float angle)
    {
        return angle > 180f ? angle - 360f : angle;
    }

    private void OnValidate()
    {
        playerHeight = Mathf.Max(0.1f, playerHeight);
    }

    private void OnDrawGizmosSelected()
    {
        // The ground ray: green while grounded.
        Vector3 origin = Application.isPlaying && rb != null ? BodyCenter : transform.position;
        float length = Application.isPlaying && rb != null ? GroundRayLength : playerHeight * 0.5f + GroundRayExtra;
        Gizmos.color = grounded ? new Color(0.2f, 1f, 0.35f, 0.9f) : new Color(1f, 0.55f, 0.15f, 0.9f);
        Gizmos.DrawLine(origin, origin + Vector3.down * length);
    }
}
