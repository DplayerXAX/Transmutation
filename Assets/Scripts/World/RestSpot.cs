using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The resting creature: a portable low stone seat (RestingCreature prefab, its model under "Model"). Sit on it,
/// then enter the reflection space. A small glyph ("New Rest Marker") can hover over it.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public sealed class RestSpot : Creature
{
    public const string PrefabPath = "Assets/Prefabs/Creatures/RestingCreature.prefab";

    [SerializeField, Min(0f)] private float discoveryRadius = 10f;
    [SerializeField] private bool showDiscoveryRange;
    [Tooltip("Glyph hovering over the seat while it is new; hidden by default.")]
    [SerializeField] private Transform marker;
    public float DiscoveryRadius => discoveryRadius;
    public bool Fixed { get; private set; }
    /// <summary>Spawned by RestSpotSystem.AddSpot rather than placed in the scene.</summary>
    internal bool Spawned { get; set; }
    public bool CanSit => !IsCarried && !IsDead && !waitingForGround && (Fixed ||
        (GetComponent<Rigidbody>().linearVelocity.sqrMagnitude < 0.25f &&
        ReflectionPhysics.Raycast(Seat, Vector3.down, 0.8f, 1 << 7, QueryTriggerInteraction.Ignore)));
    public override bool CanBeCarried => !Fixed && !waitingForGround && !(RestSpotSystem.Instance != null && RestSpotSystem.Instance.Sitting);
    public override bool IgnoreCarrySizeLimit => true;
    public override bool CanBeConsumed => false;
    public override bool Invulnerable => true;
    public override bool CanUseWhileCarried => true;
    public override string InteractionPrompt => IsCarried ? null : "Sit";
    public override void Die() { }
    public override void ReceiveInteraction(CreatureInteraction interaction)
    {
        if (!IsCarried) RestSpotSystem.Instance?.TrySit(this);
    }

    public void MakeFixed()
    {
        Fixed = true;
        waitingForGround = false;
        GetComponent<Rigidbody>().isKinematic = true;
    }

    // Held still until a generating ProceduralWorld has built the ground under it, then set down on that ground.
    private ProceduralWorld groundWorld;
    private bool waitingForGround;

    protected override void InitializeCreature()
    {
        SetCreatureName("Resting Creature");
        Rigidbody body = GetComponent<Rigidbody>();
        body.constraints = RigidbodyConstraints.FreezeRotation;
        body.mass = 8f;
        if (!Application.isPlaying) return;
        RestSpotSystem.EnsureInScene(gameObject.scene);
        RestSpotSystem.Instance?.Register(this);
        groundWorld = FindFirstObjectByType<ProceduralWorld>();
        if (groundWorld != null && groundWorld.gameObject.scene == gameObject.scene && !groundWorld.GenerationComplete && !body.isKinematic)
        {
            waitingForGround = true;
            body.isKinematic = true;
        }
    }

    private void OnDrawGizmos()
    {
        if (!showDiscoveryRange || Fixed) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, discoveryRadius);
    }

    // The view composed for this place when none was recorded (RestSpotSystem.ViewFor).
    [System.NonSerialized] public RestSpotSystem.ViewData autoView;

    /// <summary>Where the player sits.</summary>
    public Vector3 Seat => transform.position + Vector3.up * 0.45f;

    public void SetNew(bool isNew)
    {
        if (marker != null) marker.gameObject.SetActive(isNew);
    }

    protected override void TickCreature(float dt)
    {
        if (waitingForGround) SettleWhenGroundReady();
        if (marker != null && marker.gameObject.activeSelf)
        {
            marker.localPosition = new Vector3(0f, 1.6f + Mathf.Sin(Time.time * 1.5f) * 0.08f, 0f);
            marker.Rotate(Vector3.up, 40f * Time.deltaTime, Space.World);
        }
    }

    private void SettleWhenGroundReady()
    {
        if (groundWorld != null && !groundWorld.GenerationComplete) return;
        waitingForGround = false;
        Rigidbody body = GetComponent<Rigidbody>();
        Vector3 at = body.position;
        // Authored cave floors can have their own colliders above the procedural backing rock.
        if (gameObject.scene.GetPhysicsScene().Raycast(at + Vector3.up * 0.5f, Vector3.down, out RaycastHit floor,
            4.5f, 1 << 7, QueryTriggerInteraction.Ignore))
            at.y = floor.point.y;
        body.position = at;
        transform.position = at;
        body.isKinematic = false;
    }
}
