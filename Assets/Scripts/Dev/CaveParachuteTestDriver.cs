using System.Collections;
using System.Text;
using UnityEngine;

/// <summary>
/// Play Mode check for the Cave Parachute (started by Tools > Creatures > Cave Parachute > Validate (Play Mode)).
/// Builds a small test yard high above the open scene (floor, ramp, wall, sloping roof), spawns a school, and drives
/// the scene's player through the carried dash cases. Everything it made is destroyed afterwards; the report goes to
/// the Console and Temp/CaveParachuteValidation/report.txt.
/// </summary>
public sealed class CaveParachuteTestDriver : MonoBehaviour
{
    static readonly Vector3 Yard = new Vector3(0f, 900f, 0f);
    readonly StringBuilder report = new StringBuilder();
    int failures;
    GameObject yard;

    public static void Run()
    {
        var go = new GameObject("Cave Parachute Test");
        go.AddComponent<CaveParachuteTestDriver>();
    }

    void Start() => StartCoroutine(Main());

    void Check(bool ok, string what)
    {
        if (!ok) failures++;
        report.AppendLine((ok ? "PASS  " : "FAIL  ") + what);
    }

    GameObject Block(string name, Vector3 local, Vector3 scale, Quaternion rotation)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(yard.transform, false);
        go.transform.localPosition = local;
        go.transform.localScale = scale;
        go.transform.localRotation = rotation;
        go.layer = 7; // Ground
        return go;
    }

    IEnumerator Main()
    {
        var player = FindFirstObjectByType<SmoothFirstPersonController>();
        var carrier = player != null ? player.GetComponentInChildren<PlayerCreatureCarrier>() : null;
        if (player == null || carrier == null || player.Body == null)
        {
            Debug.LogError("Cave Parachute test: no player with a PlayerCreatureCarrier in this scene.");
            Destroy(gameObject);
            yield break;
        }
        Rigidbody rb = player.Body;
        Vector3 startPos = rb.position;

        yard = new GameObject("Cave Parachute Test Yard");
        yard.transform.position = Yard;
        Block("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(80f, 1f, 80f), Quaternion.identity);
        Block("Roof", new Vector3(0f, 9f, 0f), new Vector3(80f, 1f, 80f), Quaternion.identity);
        // Ramp straight ahead (+Z) of lane A, 25 degrees.
        Block("Ramp", new Vector3(-20f, 0.6f, 12f), new Vector3(6f, 0.4f, 12f), Quaternion.Euler(-25f, 0f, 0f));
        // Wall ahead of lane B.
        Block("Wall", new Vector3(0f, 2.5f, 8f), new Vector3(6f, 5f, 0.6f), Quaternion.identity);
        // Roof sloping down ahead of lane C (low point 2.2 m over the floor).
        Block("Low roof", new Vector3(20f, 4.6f, 10f), new Vector3(6f, 0.4f, 12f), Quaternion.Euler(18f, 0f, 0f));

        // ---- School drift ----
        var jellies = new CaveParachute[5];
        for (int i = 0; i < jellies.Length; i++)
        {
            var go = new GameObject("Test Cave Parachute " + i);
            go.transform.position = Yard + new Vector3(-30f + i * 1.2f, 2.5f + (i % 2) * 0.5f, -25f);
            go.AddComponent<Rigidbody>();
            jellies[i] = go.AddComponent<CaveParachute>();
        }
        player.transform.position = Yard + new Vector3(-30f, 0.2f, -20f);
        rb.position = player.transform.position;
        rb.linearVelocity = Vector3.zero;
        yield return new WaitForSeconds(0.5f);
        float maxH = 0f, maxV = 0f, minY = float.MaxValue, maxY = float.MinValue;
        bool finite = true;
        float until = Time.time + 10f;
        while (Time.time < until)
        {
            yield return new WaitForFixedUpdate();
            foreach (var j in jellies)
            {
                var b = j.GetComponent<Rigidbody>();
                Vector3 v = b.linearVelocity;
                maxH = Mathf.Max(maxH, new Vector2(v.x, v.z).magnitude);
                maxV = Mathf.Max(maxV, Mathf.Abs(v.y));
                minY = Mathf.Min(minY, b.position.y - Yard.y);
                maxY = Mathf.Max(maxY, b.position.y - Yard.y);
                finite &= !float.IsNaN(b.position.x);
            }
        }
        report.AppendLine($"drift: max horizontal {maxH:F2} m/s, max vertical {maxV:F2} m/s, height {minY:F2}..{maxY:F2} m");
        Check(finite, "drift stays finite");
        Check(maxH <= 0.7f, "horizontal drift is slow (<= 0.7 m/s)");
        Check(maxV > maxH, "vertical motion is faster than horizontal");
        Check(minY > 0.3f && maxY < 8.6f, "school floats between floor and roof");

        // ---- Startle dash (free) ----
        var startled = jellies[0];
        Vector3 before = startled.transform.position;
        Vector3 driftDir = startled.GetComponent<Rigidbody>().linearVelocity.normalized;
        Check(startled.Startle(Vector3.forward), "startle accepted");
        yield return new WaitForSeconds(0.8f);
        Vector3 moved = startled.transform.position - before;
        report.AppendLine($"startle: moved {moved.magnitude:F2} m, along drift {Vector3.Dot(moved, driftDir):F2} m");
        Check(moved.magnitude > 0.8f && moved.magnitude < 4f, "startle is a short fast float (0.8..4 m)");
        Check(Vector3.Dot(moved, driftDir) > 0.5f, "startle follows the way it was drifting");

        // ---- Carried dashes ----
        var held = jellies[1];
        var r1 = Dash(player, carrier, held, "moving forward, looking right", new Vector3(-10f, 0.1f, -20f), 90f, Vector3.forward * 6f);
        yield return r1.wait;
        report.AppendLine($"  displacement {r1.Moved}  dy {r1.Dy:F3}");
        Check(Vector3.Dot(r1.Moved, Vector3.forward) > 2.5f, "moving dash goes along the movement (> 2.5 m forward)");
        Check(Mathf.Abs(r1.Moved.x) < 0.6f, "moving dash ignores the view direction");
        Check(r1.MinDyDashing > -0.02f, "moving dash keeps height");

        var r2 = Dash(player, carrier, held, "standing, looking right", new Vector3(-10f, 0.1f, -10f), 90f, Vector3.zero);
        yield return r2.wait;
        report.AppendLine($"  displacement {r2.Moved}");
        Check(r2.Moved.x > 2.5f && Mathf.Abs(r2.Moved.z) < 0.6f, "standing still on the ground dashes the full way towards the view");

        var r3 = Dash(player, carrier, held, "into the ramp", new Vector3(-20f, 0.1f, 7.5f), 0f, Vector3.forward * 6f);
        yield return r3.wait;
        report.AppendLine($"  displacement {r3.Moved}  max rise {r3.MaxDy:F2}");
        Check(r3.MaxDy > 0.4f, "dash into a ramp slides upward");

        var r4 = Dash(player, carrier, held, "into the wall", new Vector3(0f, 0.1f, 5f), 0f, Vector3.forward * 6f);
        yield return r4.wait;
        report.AppendLine($"  displacement {r4.Moved}");
        Check(rb.position.z - Yard.z < 8f, "the wall blocks the dash");

        var r5 = Dash(player, carrier, held, "mid-air", new Vector3(10f, 4f, -20f), 0f, Vector3.forward * 6f);
        yield return r5.wait;
        report.AppendLine($"  displacement {r5.Moved}  lowest dy {r5.MinDy:F3}, while dashing {r5.MinDyDashing:F3} trace{r5.Trace}");
        Check(r5.MinDyDashing > -0.02f, "mid-air dash does not lose height while dashing");

        var r6 = Dash(player, carrier, held, "under the sloping roof", new Vector3(20f, 2.6f, 8f), 0f, Vector3.forward * 6f);
        yield return r6.wait;
        report.AppendLine($"  displacement {r6.Moved}  lowest dy while dashing {r6.MinDyDashing:F3}");
        Check(r6.Moved.z > 0.5f, "dash under a sloping roof still moves along it");

        // ---- Ground check: one air dash per landing ----
        {
            yield return new WaitForSeconds(1.2f); // land after the last case
            Vector3 high = Yard + new Vector3(10f, 4f, -20f);
            rb.position = high; player.transform.position = high; rb.linearVelocity = Vector3.zero;
            player.SetLook(0f, 0f);
            yield return new WaitForSeconds(0.05f);
            bool first = !player.Grounded && held.TryPlayerDash();
            yield return new WaitForSeconds(0.7f); // past the cooldown, still falling
            bool airborne = !player.Grounded;
            bool second = held.TryPlayerDash();
            float landBy = Time.time + 3f;
            while (!player.Grounded && Time.time < landBy) yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            bool recharged = held.AirDashReady && held.CanDash;
            report.AppendLine($"air dash: first {first}, second before landing {second} (airborne {airborne}), ready after landing {recharged}");
            Check(first, "a dash in the air works after touching the ground");
            Check(airborne && !second, "a second air dash before landing is refused");
            Check(recharged, "landing gives the dash back");
        }

        // ---- Worn on the body: the player falls at half speed; held, normal; two worn count once ----
        var mounts = player.GetComponentInChildren<BodyMounts>();
        if (mounts == null) mounts = FindFirstObjectByType<BodyMounts>();
        // Scenes without the inventory (Scene_Yoyo) get a temporary one on the carrier, removed afterwards.
        BodyMounts addedMounts = null;
        bool hadHud = FindFirstObjectByType<CreatureHotbarHUD>() != null;
        if (mounts == null) mounts = addedMounts = carrier.gameObject.AddComponent<BodyMounts>();
        Check(mounts != null, "player has BodyMounts");
        if (mounts != null)
        {
            if (carrier.CarriedCreature != held) { if (carrier.CarriedCreature != null) carrier.Release(); carrier.TryCarryFromInteraction(held); }
            yield return new WaitForSeconds(0.3f);
            Check(carrier.CarriedCreature == held && !held.IsWorn, "held in the hand: not worn");
            var heldFall = new float[1];
            var heldLong = new float[1];
            yield return Fall(player, heldFall, 0.1f);
            yield return Fall(player, heldLong, 0.4f);
            report.AppendLine($"worn: held fall speed after 0.1 s {heldFall[0]:F2} m/s, after 0.4 s {heldLong[0]:F2} m/s, influence {player.Influence.FallSpeed:F2}");
            Check(Mathf.Approximately(player.Influence.FallSpeed, 1f) && float.IsInfinity(player.Influence.MaxFallSpeed), "held: no fall influence");
            Check(heldLong[0] > 12f, "held: normal falls have no top speed");

            int handSlot = mounts.Selected;
            mounts.Select((handSlot + 1) % 4);
            yield return new WaitForSeconds(0.6f); // the flight onto the body part
            Check(held.IsWorn && held.WornBy == mounts, "put away on the body: worn");
            var wornFall = new float[1];
            var wornLong = new float[1];
            var wornFast = new float[1];
            yield return Fall(player, wornFall, 0.1f);
            yield return Fall(player, wornLong, 0.6f);
            yield return Fall(player, wornFast, 0.5f, 25f);
            float cap = player.Influence.MaxFallSpeed;
            float ratio = wornFall[0] / Mathf.Max(0.01f, heldFall[0]);
            report.AppendLine($"  worn fall speed after 0.1 s {wornFall[0]:F2} m/s (x{ratio:F2}), after 0.6 s {wornLong[0]:F2} m/s, " +
                              $"from 25 m/s after 0.5 s {wornFast[0]:F2} m/s; influence {player.Influence.FallSpeed:F2}, top {cap:F1} m/s");
            Check(Mathf.Abs(player.Influence.FallSpeed - 0.5f) < 0.01f, "worn: fall influence 0.5");
            Check(ratio > 0.4f && ratio < 0.6f, "worn: the fall speeds up half as fast");
            Check(Mathf.Abs(wornLong[0] - cap) < 0.3f, "worn: the fall tops out at the parachute's top speed");
            Check(Mathf.Abs(wornFast[0] - cap) < 0.3f, "worn: an already fast fall is slowed to the top speed");

            // A second jelly worn too: still one parachute.
            var second = jellies[2];
            carrier.TryCarryFromInteraction(second);
            yield return new WaitForSeconds(0.3f);
            mounts.Select((handSlot + 2) % 4);
            yield return new WaitForSeconds(0.6f);
            report.AppendLine($"  two worn: influence {player.Influence.FallSpeed:F2}");
            Check(second.IsWorn && held.IsWorn && Mathf.Abs(player.Influence.FallSpeed - 0.5f) < 0.01f, "two worn of one kind count once");

            // Back into the hand (its own slot): the effect stops at once.
            mounts.Select(handSlot);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Check(carrier.CarriedCreature == held && !held.IsWorn, "taken back into the hand: not worn");
            Check(second.IsWorn && Mathf.Abs(player.Influence.FallSpeed - 0.5f) < 0.01f, "the other worn jelly still acts");
            Destroy(second.gameObject);
            yield return new WaitForSeconds(0.1f);
            yield return new WaitForFixedUpdate();
            Check(Mathf.Approximately(player.Influence.FallSpeed, 1f), "a worn jelly destroyed: influence gone");
            Check(Mathf.Approximately(player.JumpMultiplier, 1f), "jump unaffected");
            mounts.Select(handSlot);
            if (addedMounts != null) Destroy(addedMounts);
            if (addedMounts != null && !hadHud && FindFirstObjectByType<CreatureHotbarHUD>() is CreatureHotbarHUD hud) Destroy(hud);
        }

        // ---- Clean up ----
        if (carrier.CarriedCreature != null) carrier.Release();
        player.ExternalMotion = null;
        foreach (var j in jellies) if (j != null) Destroy(j.gameObject);
        Destroy(yard);
        rb.position = startPos;
        player.transform.position = startPos;
        rb.linearVelocity = Vector3.zero;

        string text = $"Cave Parachute validation: {(failures == 0 ? "ALL PASSED" : failures + " FAILED")}\n{report}";
        System.IO.Directory.CreateDirectory("Temp/CaveParachuteValidation");
        System.IO.File.WriteAllText("Temp/CaveParachuteValidation/report.txt", text);
        if (failures == 0) Debug.Log(text); else Debug.LogError(text);
        Destroy(gameObject);
    }

    sealed class DashResult
    {
        public IEnumerator wait;
        public Vector3 Moved;
        public float Dy, MinDy = float.MaxValue, MaxDy = float.MinValue, MinDyDashing = float.MaxValue;
        public string Trace = "";
    }

    /// <summary>Drops the player in open air (from rest, or already falling at startSpeed) and reports its downward speed after seconds.</summary>
    IEnumerator Fall(SmoothFirstPersonController player, float[] speed, float seconds, float startSpeed = 0f)
    {
        Rigidbody rb = player.Body;
        Vector3 at = Yard + new Vector3(10f, 30f, -20f); // high above the yard, so nothing is near during the drop
        rb.position = at; player.transform.position = at; rb.linearVelocity = Vector3.zero;
        yield return new WaitForFixedUpdate();
        rb.linearVelocity = Vector3.down * startSpeed;
        float until = Time.time + seconds;
        var trace = new System.Text.StringBuilder();
        while (Time.time < until) { yield return new WaitForFixedUpdate(); trace.Append($" {-rb.linearVelocity.y:F1}"); }
        speed[0] = -rb.linearVelocity.y;
        if (startSpeed > 0f) report.AppendLine("  trace" + trace);
        yield return new WaitForSeconds(0.8f); // land
    }

    DashResult Dash(SmoothFirstPersonController player, PlayerCreatureCarrier carrier, CaveParachute jelly, string label,
        Vector3 at, float lookYaw, Vector3 velocity)
    {
        var r = new DashResult();
        r.wait = DashRoutine(player, carrier, jelly, label, at, lookYaw, velocity, r);
        return r;
    }

    IEnumerator DashRoutine(SmoothFirstPersonController player, PlayerCreatureCarrier carrier, CaveParachute jelly, string label,
        Vector3 at, float lookYaw, Vector3 velocity, DashResult r)
    {
        Rigidbody rb = player.Body;
        if (carrier.CarriedCreature != jelly)
        {
            if (carrier.CarriedCreature != null) carrier.Release();
            jelly.transform.position = rb.position + Vector3.up;
            yield return new WaitForFixedUpdate();
            carrier.TryCarryFromInteraction(jelly);
        }
        yield return new WaitForSeconds(0.7f); // the dash cooldown runs out
        Vector3 start = Yard + at;
        bool airborne = at.y > 1f;
        rb.position = start;
        player.transform.position = start;
        rb.linearVelocity = Vector3.zero;
        player.SetLook(lookYaw, 0f);
        yield return new WaitForSeconds(airborne ? 0.05f : 0.4f); // land first, unless the case is in the air
        if (velocity != Vector3.zero)
        {
            yield return new WaitForFixedUpdate();
            rb.linearVelocity = velocity;
        }
        Vector3 p0 = rb.position;
        bool ok = carrier.CarriedCreature == jelly && jelly.TryPlayerDash();
        report.AppendLine($"dash {label}: started {ok}");
        Check(ok, $"dash {label} starts");
        float end = Time.time + 0.5f;
        while (Time.time < end)
        {
            yield return new WaitForFixedUpdate();
            float dy = rb.position.y - p0.y;
            r.MinDy = Mathf.Min(r.MinDy, dy);
            if (jelly.PlayerDashing) r.MinDyDashing = Mathf.Min(r.MinDyDashing, dy);
            r.Trace += $" {dy:F2}{(jelly.PlayerDashing ? "d" : "")}";
            r.MaxDy = Mathf.Max(r.MaxDy, dy);
        }
        r.Moved = rb.position - p0;
        r.Dy = r.Moved.y;
    }
}
