using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player riding a thin stream (WaterStream.Ridable): a one-way water road from one blob to the next.
///   - In: touch it in the air, or swim towards its mouth from inside the blob it leaves.
///   - On it: carried at a steady speed to the far end; W faster, S slower, A/D lean sideways. The view stays free.
///   - Out: Space jumps off where the player looks, Left Ctrl lets go; at the end it sets the player down in the blob.
/// Chevrons on the ribbon show which streams can be ridden and which way. The two reverse waterfalls cannot be.
/// Called by WaterSystem each physics step.
/// </summary>
public static class WaterRide
{
    public static float CruiseSpeed = 7f, FastSpeed = 11f, SlowSpeed = 2.5f, JumpSpeed = 8f;
    private const float Reach = 0.8f, Again = 0.9f;

    /// <summary>The stream the player is riding, if any.</summary>
    public static WaterStream Current { get; private set; }

    private static SmoothFirstPersonController player;
    private static Rigidbody body;
    private static float speed, along, offset, nextRide, stuck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Current = null; player = null; body = null; nextRide = 0f; stuck = 0f; }

    private static bool Blocked => body.isKinematic || player.Climbing || player.Restricted || player.BubbleMovementBlocked;

    /// <summary>Looks for a stream to get onto, or lets go when something else takes the player over.</summary>
    public static void Step()
    {
        if (player == null) { player = Object.FindFirstObjectByType<SmoothFirstPersonController>(); body = player != null ? player.GetComponent<Rigidbody>() : null; }
        if (player == null || body == null) return;
        if (Current != null)
        {
            if (Blocked || !Current.isActiveAndEnabled || player.ExternalMotion != (System.Func<Rigidbody, bool>)Motion) Stop();
            return;
        }
        if (Time.time < nextRide || Blocked) return;
        GravityWell well = GravityWell.PlayerWell;
        if (player.ExternalMotion != null && well == null) return;
        Vector3 p = body.worldCenterOfMass;
        Vector3 wish = Wish();
        foreach (IWaterVolume v in WaterSystem.Volumes)
        {
            if (!(v is WaterStream s) || !s.Ridable) continue;
            Bounds b = s.WaterBounds;
            b.Expand(4f);
            if (!b.Contains(p)) continue;
            s.Locate(p, out float m, out Vector3 axis, out Vector3 tangent, out float r);
            float off = Vector3.Distance(p, axis);
            if (m > s.ExitAt - 1.5f) continue;
            if (well != null)
            {
                // From the blob it leaves: only by swimming out through the mouth.
                if (well != s.From || off > 1.6f + r || m < s.MouthAt - 1.4f || Vector3.Dot(wish, tangent) < 0.45f) continue;
            }
            else if (off > r + Reach) continue;
            Begin(s, m);
            return;
        }
    }

    private static void Begin(WaterStream s, float at)
    {
        if (GravityWell.PlayerWell != null) GravityWell.PlayerWell.ReleasePlayer(false);
        s.Locate(body.worldCenterOfMass, out _, out _, out Vector3 tangent, out _);
        Current = s;
        along = at;
        offset = 0f;
        stuck = 0f;
        speed = Mathf.Clamp(Vector3.Dot(body.linearVelocity, tangent), SlowSpeed, CruiseSpeed);
        player.ExternalMotion = Motion;
        body.useGravity = false;
    }

    private static void Stop()
    {
        Current = null;
        nextRide = Time.time + Again;
        if (player == null || body == null) return;
        if (player.ExternalMotion == (System.Func<Rigidbody, bool>)Motion)
        {
            player.ExternalMotion = null;
            if (!body.isKinematic) body.useGravity = true;
        }
    }

    // Instead of walking while on a stream.
    private static bool Motion(Rigidbody rb)
    {
        WaterStream s = Current;
        if (s == null) { Stop(); return false; }
        float dt = Time.fixedDeltaTime;
        Vector3 p = rb.worldCenterOfMass;
        s.Locate(p, out float m, out Vector3 axis, out Vector3 tangent, out float r);
        // The line can pass close to itself: never jump far along it.
        along = Mathf.Abs(m - along) < 4f ? m : along;
        Vector3 input = Input();
        Vector3 look = View.forward;

        if (input.z > 0.5f)
        {
            Stop();
            player.Fling(look * JumpSpeed + Vector3.up * 3f, 0.6f);
            return false;
        }
        if (input.z < -0.5f)
        {
            Stop();
            rb.linearVelocity = tangent * speed * 0.35f;
            return false;
        }
        if (along >= s.ExitAt)
        {
            GravityWell to = s.To;
            Stop();
            if (to != null && to.isActiveAndEnabled) { rb.linearVelocity = tangent * Mathf.Min(speed, 5f); to.Capture(); return true; }
            player.Fling(tangent * Mathf.Min(speed, 8f), 0.4f);
            return false;
        }

        float want = input.y > 0.1f ? FastSpeed : input.y < -0.1f ? SlowSpeed : CruiseSpeed;
        // Eases off before the end, so the arrival is soft.
        want = Mathf.Min(want, Mathf.Max(SlowSpeed, (s.ExitAt - along) * 2.2f));
        speed = Mathf.MoveTowards(speed, want, 14f * dt);
        Vector3 right = Vector3.ProjectOnPlane(View.right, tangent);
        if (right.sqrMagnitude > 1e-4f) right.Normalize();
        offset = Mathf.MoveTowards(offset, input.x * (r + 0.6f), 3f * dt);
        Vector3 side = Vector3.ProjectOnPlane(axis + right * offset - p, tangent);
        Vector3 v = tangent * speed + Vector3.ClampMagnitude(side * 5f, 6f);
        // Held up by something for a while: let go instead of pushing on.
        stuck = rb.linearVelocity.magnitude < 0.6f ? stuck + dt : 0f;
        if (stuck > 0.7f) { Stop(); return false; }
        rb.linearVelocity = Vector3.MoveTowards(rb.linearVelocity, v, 45f * dt);
        return true;
    }

    // ---------------- Input ----------------

    private static Transform View
    {
        get
        {
            Camera c = player.PlayerCamera != null ? player.PlayerCamera : Camera.main;
            return c != null ? c.transform : player.transform;
        }
    }

    // x = right, y = forward, z = up (Space) / down (Left Ctrl).
    private static Vector3 Input()
    {
        Vector3 input = GravityWell.ScriptedSwim;
        Keyboard k = Keyboard.current;
        if (k != null && Application.isFocused)
            input += new Vector3((k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f),
                (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f),
                0f) - new Vector3(0f, 0f, k.leftCtrlKey.isPressed ? 1f : 0f);
        // Only a new press of Space counts (it may still be held from swimming).
        if (k != null && Application.isFocused && k.spaceKey.isPressed && !spaceHeld) input.z = 1f;
        spaceHeld = k != null && k.spaceKey.isPressed;
        return input;
    }

    private static bool spaceHeld;

    private static Vector3 Wish()
    {
        Vector3 i = GravityWell.ScriptedSwim;
        Keyboard k = Keyboard.current;
        if (k != null && Application.isFocused)
            i += new Vector3((k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f), (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f), 0f);
        spaceHeld = k != null && k.spaceKey.isPressed;
        return Vector3.ClampMagnitude(View.forward * i.y + View.right * i.x, 1f);
    }
}
