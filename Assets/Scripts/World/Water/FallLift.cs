using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player carried up a reverse waterfall (2026-12-05, Daniel: entering the rising water should take you up, not
/// push you away). Works for every fall that flows upwards: the time-water fall in the caves under the crack
/// (ReverseWaterfall) and any WaterBody Fall whose water rises (the Sky Fall in RegionWater).
///   - In: touch the column (on foot, in the air, or swimming in the pool it rises from). The current speed is kept
///     and eased into the flow, no snap.
///   - Up: carried along the curve, speeding up smoothly to Cruise Speed (W faster, S slower). A/D drift sideways in
///     the column; held long enough the player swims out of its side. Space jumps off where the player looks,
///     Left Ctrl lets go. The view stays free (the camera is not turned).
///   - Top: eased off, then set down in the blob/pool the fall pours into (head blob, lip pool), or a short glide
///     onward when there is none. A WaterBody Fall with a Set Down place carries the player only as far as the point
///     nearest to it, then tosses them onto it (2026-12-07: the Sky Fall at Rest 4, the ground waterway at the Sink bowl).
///     The toss is a plain arc under gravity: the keys do nothing until it lands. Leaving a fall never adds speed
///     (it used Fling before, and holding W while flung pushed the player without a limit).
/// Not while climbing, rewinding (kinematic or restricted) or inside a bubble (the bubble is carried instead).
/// Creatures, bubbles, rejuvenation and Rewind Coil refills are unchanged (ReverseWaterfall / WaterSystem).
/// Called by WaterSystem each physics step.
/// </summary>
public static class FallLift
{
    public static float CruiseSpeed = 8f, FastSpeed = 10f, SlowSpeed = 5f, Acceleration = 7f, JumpSpeed = 7f;
    private const float Reach = 0.8f, Again = 0.8f;

    /// <summary>The fall the player is being carried up, if any (a ReverseWaterfall or a WaterStream).</summary>
    public static IWaterVolume Current { get; private set; }

    private static SmoothFirstPersonController player;
    private static Rigidbody body;
    private static float speed, along, offset, nextRide, stuck, tossFrom, tossUntil;
    private static bool spaceHeld;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Current = null; player = null; body = null; nextRide = 0f; stuck = 0f; }

    private static bool Blocked => body.isKinematic || player.Climbing || player.Restricted || player.BubbleMovementBlocked;

    // ---------------- The two kinds of fall ----------------

    // Rises: a ReverseWaterfall always; a WaterStream when it belongs to a Fall body and its end is well above its start.
    private static bool IsLift(IWaterVolume v)
    {
        if (v is ReverseWaterfall) return true;
        return v is WaterStream s && s.Body != null && s.Body.shape == WaterBody.Shape.Fall && s.End.y > s.Start.y + 5f;
    }

    private static void Locate(IWaterVolume v, Vector3 p, out float metres, out Vector3 axis, out Vector3 tangent, out float r)
    {
        if (v is ReverseWaterfall f)
        {
            f.Nearest(p, out metres, out axis);
            tangent = f.TangentAt(metres);
            r = f.RadiusAt(metres);
            return;
        }
        ((WaterStream)v).Locate(p, out metres, out axis, out tangent, out r);
    }

    // Where the carrying ends: the top, or sooner where a fall has a set-down place (WaterBody.setDown).
    private static float EndAt(IWaterVolume v)
    {
        if (v is ReverseWaterfall f) return f.Length - 1f;
        var s = (WaterStream)v;
        Transform down = SetDown(v);
        if (down == null) return s.ExitAt;
        s.Locate(down.position, out float m, out _, out _, out _);
        return Mathf.Min(s.ExitAt, m);
    }

    private static Transform SetDown(IWaterVolume v) => v is WaterStream s && s.Body != null ? s.Body.setDown : null;
    private static Vector3 Top(IWaterVolume v) => v is ReverseWaterfall f ? f.Top : ((WaterStream)v).End;

    // ---------------- Getting on and off ----------------

    /// <summary>Looks for a fall to be carried up, or lets go when something else takes the player over.</summary>
    public static void Step()
    {
        if (player == null) { player = Object.FindFirstObjectByType<SmoothFirstPersonController>(); body = player != null ? player.GetComponent<Rigidbody>() : null; }
        if (player == null || body == null) return;
        // A toss that cannot run (climbing, rewinding) or has run out is given up here.
        if (player.ExternalMotion == (System.Func<Rigidbody, bool>)Toss && (Blocked || Time.time >= tossUntil)) EndToss();
        if (Current != null)
        {
            if (Blocked || player.ExternalMotion != (System.Func<Rigidbody, bool>)Motion) Stop();
            return;
        }
        if (Time.time < nextRide || Blocked) return;
        // Swimming in a blob or pool is fine (the fall may rise out of it); any other takeover is not.
        if (player.ExternalMotion != null && GravityWell.PlayerWell == null) return;
        Vector3 p = body.worldCenterOfMass;
        foreach (IWaterVolume v in WaterSystem.Volumes)
        {
            if (!IsLift(v)) continue;
            Bounds b = v.WaterBounds;
            b.Expand(2f);
            if (!b.Contains(p)) continue;
            Locate(v, p, out float m, out Vector3 axis, out Vector3 tangent, out float r);
            if (m > EndAt(v) - 1.5f || Vector3.Distance(p, axis) > r + Reach) continue;
            Begin(v, m, tangent);
            return;
        }
    }

    private static void Begin(IWaterVolume v, float at, Vector3 tangent)
    {
        if (GravityWell.PlayerWell != null) GravityWell.PlayerWell.ReleasePlayer(false);
        Current = v;
        along = at;
        offset = 0f;
        stuck = 0f;
        // Keeps what it had along the flow (never less than a slow start), so getting in is not a snap.
        speed = Mathf.Clamp(Vector3.Dot(body.linearVelocity, tangent), 3f, CruiseSpeed);
        spaceHeld = Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
        player.ExternalMotion = Motion;
        body.useGravity = false;
        LastLift = Time.time;
    }

    private static void Stop()
    {
        Current = null;
        nextRide = Time.time + Again;
        if (player == null || body == null) return;
        // A toss that cannot run (climbing, rewinding) or has run out is given up here.
        if (player.ExternalMotion == (System.Func<Rigidbody, bool>)Toss && (Blocked || Time.time >= tossUntil)) EndToss();
        if (player.ExternalMotion == (System.Func<Rigidbody, bool>)Motion)
        {
            player.ExternalMotion = null;
            if (!body.isKinematic) body.useGravity = true;
        }
    }

    // The arc onto a set-down place: gravity only, the keys do nothing, until it lands or its time is up.
    private static bool Toss(Rigidbody rb)
    {
        if (Time.time < tossUntil && !(Time.time > tossFrom + 0.3f && player.Grounded)) return true;
        EndToss();
        return false;
    }

    private static void EndToss()
    {
        if (player.ExternalMotion == (System.Func<Rigidbody, bool>)Toss) player.ExternalMotion = null;
        // What is left of the arc is kept until the landing, not cut to walking speed.
        if (!body.isKinematic) player.AddMovementImpulse(Vector3.zero, 0.1f);
    }

    /// <summary>For tests: when the player was last taken into a fall.</summary>
    public static float LastLift { get; private set; } = -1f;
    /// <summary>For tests: when the player was last tossed onto a set-down place.</summary>
    public static float LastSetDown { get; private set; } = -1f;

    // ---------------- Being carried ----------------

    // Instead of walking while in a rising fall.
    private static bool Motion(Rigidbody rb)
    {
        IWaterVolume v = Current;
        if (v == null || !(v as MonoBehaviour) || !((MonoBehaviour)v).isActiveAndEnabled) { Stop(); return false; }
        float dt = Time.fixedDeltaTime;
        Vector3 p = rb.worldCenterOfMass;
        Locate(v, p, out float m, out Vector3 axis, out Vector3 tangent, out float r);
        // The curve can pass near itself: never jump far along it.
        along = Mathf.Abs(m - along) < 4f ? m : along;
        Vector3 input = Input();
        Transform view = View;

        // Space: jump off where the player looks. Left Ctrl: let go.
        if (input.z > 0.5f)
        {
            Stop();
            WaterRide.Release(player, rb, view.forward * JumpSpeed + Vector3.up * 2f);
            return false;
        }
        if (input.z < -0.5f)
        {
            Stop();
            rb.linearVelocity = tangent * speed * 0.3f;
            return false;
        }

        // At the top: into the blob or pool it pours into, or a short glide onward.
        float end = EndAt(v);
        if (along >= end)
        {
            Transform down = SetDown(v);
            Stop();
            if (down != null)
            {
                // Tossed in an arc onto the set-down place (a stone beside the fall).
                Vector3 to = down.position - rb.worldCenterOfMass;
                float seconds = Mathf.Clamp(0.45f + to.magnitude * 0.07f, 0.7f, 1.6f);
                rb.linearVelocity = to / seconds - 0.5f * Physics.gravity * seconds;
                tossFrom = Time.time;
                tossUntil = Time.time + seconds + 0.15f;
                player.ExternalMotion = Toss;
                LastSetDown = Time.time;
                return true;
            }
            GravityWell into = WaterSystem.Sample(Top(v), 0.5f, true).Well;
            if (into != null && into.isActiveAndEnabled)
            {
                rb.linearVelocity = tangent * Mathf.Min(speed, 4f);
                into.Capture();
                return true;
            }
            WaterRide.Release(player, rb, tangent * Mathf.Min(speed, 6f) + Vector3.up * 1.5f);
            return false;
        }

        // Speeds up smoothly; eases off before the top so the arrival is soft.
        float want = input.y > 0.1f ? FastSpeed : input.y < -0.1f ? SlowSpeed : CruiseSpeed;
        want = Mathf.Min(want, Mathf.Max(2.5f, (end - along) * 1.8f));
        speed = Mathf.MoveTowards(speed, want, Acceleration * dt);

        // A/D drift across the column; far enough out, the player swims out of its side.
        Vector3 right = Vector3.ProjectOnPlane(view.right, tangent);
        if (right.sqrMagnitude > 1e-4f) right.Normalize();
        offset = Mathf.MoveTowards(offset, input.x * (r + 1.4f), 2.5f * dt);
        if (Mathf.Abs(offset) > r + 1.2f)
        {
            Stop();
            rb.linearVelocity = right * Mathf.Sign(offset) * 4f + tangent * speed * 0.4f;
            return false;
        }
        Vector3 toLine = Vector3.ProjectOnPlane(axis + right * offset - p, tangent);
        Vector3 target = tangent * speed + Vector3.ClampMagnitude(toLine * 4f, 5f);
        // Held up by rock or a ledge for a while: let go instead of pushing on.
        stuck = rb.linearVelocity.magnitude < 0.5f && speed > 2f ? stuck + dt : 0f;
        if (stuck > 0.8f) { Stop(); return false; }
        // Eased towards the flow (no snap on entry, no jolt on turns).
        rb.linearVelocity = Vector3.MoveTowards(rb.linearVelocity, target, 18f * dt);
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

    // x = right, y = forward, z = up (a new Space press) / down (Left Ctrl).
    private static Vector3 Input()
    {
        Vector3 input = GravityWell.ScriptedSwim;
        Keyboard k = Keyboard.current;
        if (k != null && Application.isFocused)
        {
            input += new Vector3((k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f),
                (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f), k.leftCtrlKey.isPressed ? -1f : 0f);
            // Only a new press of Space counts (it may still be held from swimming or jumping in).
            if (k.spaceKey.isPressed && !spaceHeld) input.z = 1f;
            spaceHeld = k.spaceKey.isPressed;
        }
        return input;
    }
}
