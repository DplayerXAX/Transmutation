using UnityEngine;
using UnityEngine.InputSystem;

// the player rides the water the way the beads do: touch a blob or a stream and it carries you
// up to the lake, across it and down again as a drop. space lets go
public class WaterRider : MonoBehaviour
{
    public WaterDirector director;
    public float reach = 0.9f;
    public float pull = 5f;
    public float maxSpeed = 16f;

    SmoothFirstPersonController controller;
    System.Func<Rigidbody, bool> step;
    bool riding;
    bool hadGravity;
    float along;      // how far through a bead's round, 0 to 1
    float joined;
    float nextRide;

    // the parts of a bead's round that are water: three streams, each with the blob it leaves
    static readonly Vector2[] Water = { new Vector2(0.02f, 0.26f), new Vector2(0.28f, 0.48f), new Vector2(0.50f, 0.64f) };
    const float End = 0.80f;

    public bool Riding
    {
        get { return riding; }
    }

    void Awake()
    {
        step = Carry;
    }

    void FixedUpdate()
    {
        if (director == null) return;
        if (controller == null) FindPlayer();
        if (controller == null || !controller.isActiveAndEnabled || controller.Body == null) return;

        if (riding)
        {
            // something else took the player over
            if (controller.ExternalMotion != step) LetGo(false);
            return;
        }

        if (Time.time < nextRide || controller.ExternalMotion != null || controller.Climbing || controller.Restricted) return;

        Vector3 p = controller.Body.worldCenterOfMass;
        float best = reach;
        float bestAlong = -1f;
        for (int k = 0; k < Water.Length; k++)
        {
            for (int i = 0; i <= 24; i++)
            {
                float s = Mathf.Lerp(Water[k].x, Water[k].y, i / 24f);
                float d = Vector3.Distance(p, director.PathPoint(s, Time.time));
                // a blob is much wider than a stream
                if (InBlob(s)) d -= 1f;
                if (d < best)
                {
                    best = d;
                    bestAlong = s;
                }
            }
        }
        if (bestAlong < 0f) return;
        if (!controller.TryClaimExternalMotion(step)) return;

        riding = true;
        along = bestAlong;
        joined = Time.time;
        hadGravity = controller.Body.useGravity;
        controller.Body.useGravity = false;
    }

    void Update()
    {
        Keyboard keys = Keyboard.current;
        if (riding && keys != null && keys.spaceKey.wasPressedThisFrame && Time.time > joined + 0.4f) LetGo(true);
    }

    // one physics step of the ride, called by the player controller
    bool Carry(Rigidbody body)
    {
        if (!riding) return false;

        along += Time.fixedDeltaTime / WaterDirector.Period;
        if (along >= End)
        {
            LetGo(false);
            return false;
        }

        Vector3 target = director.PathPoint(along, Time.time);
        // keep the head under the lake and the feet off the floor
        target.y = Mathf.Clamp(target.y, director.floorY + 1.3f, director.lakeY - 1.7f);

        // the water takes hold gradually
        float hold = Mathf.Clamp01((Time.time - joined) / 0.5f);
        Vector3 velocity = (target - body.worldCenterOfMass) * (pull * hold);
        body.linearVelocity = Vector3.ClampMagnitude(velocity, maxSpeed);
        return true;
    }

    // the player belongs to WalkMode and is switched off while the film camera is on
    void FindPlayer()
    {
        WalkMode walk = GetComponent<WalkMode>();
        if (walk != null && walk.player != null) controller = walk.player.GetComponentInChildren<SmoothFirstPersonController>(true);
    }

    // the beads rest in a blob at the start of each stream
    static bool InBlob(float s)
    {
        return s < 0.06f || (s > 0.26f && s < 0.31f) || (s > 0.48f && s < 0.53f);
    }

    void LetGo(bool jump)
    {
        riding = false;
        nextRide = Time.time + 1.5f;
        if (controller == null) return;

        controller.ReleaseExternalMotion(step);
        Rigidbody body = controller.Body;
        if (body == null) return;

        body.useGravity = hadGravity;
        if (jump) body.linearVelocity = body.linearVelocity * 0.5f + Vector3.up * 4f;
        else body.linearVelocity = Vector3.zero;
    }

    void OnDisable()
    {
        if (riding) LetGo(false);
    }
}
