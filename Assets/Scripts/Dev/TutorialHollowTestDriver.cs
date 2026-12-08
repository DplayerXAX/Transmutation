using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// Play Mode check for Scene_Tutorial's area D, the Tutorial Hollow (Docs/LevelDesign/TutorialHollow.md). Uses the
/// scene's own creatures (under "Tutorial Hollow Contents") and terrain: measures the pad apex, then bounces the
/// player up each step with W + Shift pressed through the Input System, worn / held / no parachute, and throws a
/// checks the glide island G (worn glide only) and the Head mount with its canopy. Moves creatures for the test (it does not put them back): run it, read the report, exit Play.
/// Start: TutorialHollowTestDriver.Run(). Report: Console and Temp/TutorialHollowValidation/report.txt.
/// </summary>
public sealed class TutorialHollowTestDriver : MonoBehaviour
{
    readonly StringBuilder report = new StringBuilder();
    SmoothFirstPersonController player;
    PlayerCreatureCarrier carrier;
    BodyMounts mounts;
    Rigidbody rb;

    public static void Run() => new GameObject("Tutorial Hollow Test").AddComponent<TutorialHollowTestDriver>();
    /// <summary>Only the Thief Swift and the shroom hard-hit checks (Phase 2).</summary>
    public static void RunThief() => new GameObject("Tutorial Hollow Test").AddComponent<TutorialHollowTestDriver>().thiefOnly = true;
    /// <summary>Round 5 only: the D4 -> grove steps and gourd, the grove SE stone, and the worn canopy peeking into view.</summary>
    public static void RunRound5() => new GameObject("Tutorial Hollow Test").AddComponent<TutorialHollowTestDriver>().round5Only = true;
    bool thiefOnly, round5Only;

    void Start() => StartCoroutine(thiefOnly ? ThiefChecks() : round5Only ? Round5() : Main());

    /// <summary>Round 5 (owner): plain-jump steps D4 -> gourd -> grove; one stone from the SE boulders that makes a pad
    /// jump to the grove; the worn jelly's open canopy shows a sliver at the top of the view looking ahead.</summary>
    IEnumerator Round5()
    {
        player = FindFirstObjectByType<SmoothFirstPersonController>();
        carrier = player != null ? player.GetComponentInChildren<PlayerCreatureCarrier>() : null;
        mounts = player != null ? player.GetComponentInChildren<BodyMounts>() : null;
        if (player == null || carrier == null || mounts == null) { Debug.LogError("Hollow test: no player with carrier and BodyMounts."); yield break; }
        rb = player.Body;
        foreach (var t in FindObjectsByType<ThiefSwift>(FindObjectsSortMode.None)) t.enabled = false;
        yield return new WaitForSeconds(1f);
        var r = new float[3];

        // D4 -> step 1 -> 2 -> 3 -> gourd bulb -> grove, plain walking jumps.
        Vector3 d4Rim = Ground(new Vector3(6.5f, -5f, -90.5f));
        Vector3 j1 = Ground(new Vector3(7.5f, -3f, -95f)), j2 = Ground(new Vector3(11f, -1f, -97.5f)), j3 = Ground(new Vector3(14.5f, 0.5f, -96f));
        Vector3 bulb = Ground(new Vector3(12.9f, 2.5f, -92.6f)), neck = Ground(new Vector3(15.3f, 4.5f, -91.8f));
        Vector3 grove = Ground(new Vector3(19.5f, 5f, -91.5f));
        report.AppendLine($"tops: D4 rim {d4Rim.y:F2}, step 1 {j1.y:F2}, step 2 {j2.y:F2}, step 3 {j3.y:F2}, gourd bulb {bulb.y:F2}, neck {neck.y:F2}, grove {grove.y:F2}");
        yield return Hop("D4 -> grove step 1", d4Rim + Vector3.up * 1.2f, j1, 2.8f, r);
        report.AppendLine(r[0] > j1.y - 0.4f ? "PASS  D4 -> grove step 1 with a plain jump" : "FAIL  D4 -> grove step 1");
        yield return Hop("step 1 -> step 2", j1 + Vector3.up * 1.2f, j2, 3.1f, r);
        report.AppendLine(r[0] > j2.y - 0.4f ? "PASS  grove step 1 -> 2 with a plain jump" : "FAIL  grove step 1 -> 2");
        yield return Hop("step 2 -> step 3", j2 + Vector3.up * 1.2f, j3, 2.8f, r);
        report.AppendLine(r[0] > j3.y - 0.4f ? "PASS  grove step 2 -> 3 with a plain jump" : "FAIL  grove step 2 -> 3");
        yield return Hop("step 3 -> gourd bulb", j3 + Vector3.up * 1.2f, bulb, 2.6f, r);
        report.AppendLine(r[0] > bulb.y - 0.5f ? "PASS  grove step 3 -> gourd bulb with a plain jump" : "FAIL  grove step 3 -> gourd bulb");
        yield return Hop("gourd bulb -> neck", bulb + Vector3.up * 1.2f, neck, 1.6f, r);
        // The neck slopes up from the bulb (about +2.3) to the grove's edge: landing anywhere on it counts.
        report.AppendLine(r[0] > bulb.y + 0.6f ? "PASS  gourd bulb -> neck with a plain jump" : "FAIL  gourd bulb -> neck");
        yield return Hop("neck -> grove", neck + Vector3.up * 1.2f, grove, 2.6f, r);
        report.AppendLine(r[0] > grove.y - 0.6f ? "PASS  gourd neck -> grove" : "FAIL  gourd neck -> grove");

        // SE boulders: top boulder -> new stone (sprint jump), then the grove needs a pad from the stone.
        Vector3 boulder = Ground(new Vector3(34.8f, -6f, -101f)), stone = Ground(new Vector3(32.6f, -4f, -97.6f));
        Vector3 groveSE = new Vector3(26f, 3.6f, -93.5f);
        report.AppendLine($"tops: top SE boulder {boulder.y:F2}, grove SE stone {stone.y:F2}");
        yield return Hop("top SE boulder -> SE stone", boulder + Vector3.up * 1.2f, stone, 3.5f, r);
        report.AppendLine(r[0] > stone.y - 0.4f ? "PASS  top SE boulder -> SE stone with a plain jump" : "FAIL  top SE boulder -> SE stone");
        System.Func<Vector3, bool> offStone = p => new Vector2(p.x - stone.x, p.z - stone.z).magnitude > 1.1f;
        yield return Leap("SE stone -> grove, plain", stone + Vector3.up * 1.1f, groveSE, offStone, null, r);
        report.AppendLine(r[0] < 2f ? "PASS  SE stone -> grove needs a pad (a plain jump falls short)" : "FAIL  grove reached from the SE stone without a pad");
        BounceShroom[] floorShrooms = Shrooms("D1 Floor");
        yield return Bounce("SE stone -> grove pad", floorShrooms[1], stone, groveSE, null, r);
        report.AppendLine(r[0] > 3f ? "PASS  SE stone -> grove with one pad" : "FAIL  SE stone -> grove with one pad");

        // Worn canopy: wear the tunnel jelly, fall from high over the floor looking level; the open bell's rim must show
        // a little at the top of the view (viewport y just under 1).
        var tunnelJellies = GameObject.Find("Tutorial Hollow Contents/Approach Tunnel").GetComponentsInChildren<CaveParachute>();
        CaveParachute jelly = tunnelJellies.Length > 0 ? tunnelJellies[0] : FindFirstObjectByType<CaveParachute>();
        Put(Ground(new Vector3(20f, -12f, -100f)) + Vector3.up * 1.1f, 0f);
        yield return new WaitForSeconds(0.4f);
        if (carrier.CarriedCreature != null) carrier.Release();
        jelly.transform.position = rb.position + Vector3.up;
        yield return new WaitForFixedUpdate();
        carrier.TryCarryFromInteraction(jelly);
        yield return new WaitForSeconds(0.2f);
        mounts.Select((mounts.Selected + 1) % 4);
        yield return new WaitForSeconds(0.8f);
        report.AppendLine($"jelly worn: {jelly.IsWorn}");
        float lowLevel = LowestViewportY(jelly);
        Put(new Vector3(20f, 18f, -100f), 0f);
        float t0 = Time.time;
        while (Time.time - t0 < 3f && jelly.Canopy < 0.99f) yield return null;
        yield return new WaitForSeconds(0.25f);
        player.SetLook(0f, 0f);
        yield return null;
        float lowOpen = LowestViewportY(jelly);
        report.AppendLine($"canopy {jelly.Canopy:F2}, growth {jelly.CanopyGrowth:F2}: bell rim viewport y closed {lowLevel:F2}, open {lowOpen:F2}");
        report.AppendLine(lowLevel > 1f && lowOpen < 0.99f && lowOpen > 0.9f
            ? "PASS  looking ahead, the closed jelly is out of view and the open canopy shows a sliver at the top"
            : "FAIL  canopy sliver at the top of the view");
        // Hold the frame so a game view capture can be taken (Temp/TutorialHollowValidation/canopy-frozen.txt marks it).
        Time.timeScale = 0f;
        System.IO.Directory.CreateDirectory("Temp/TutorialHollowValidation");
        System.IO.File.WriteAllText("Temp/TutorialHollowValidation/canopy-frozen.txt", "frozen");
        float real = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - real < 8f) yield return null;
        Time.timeScale = 1f;
        System.IO.File.Delete("Temp/TutorialHollowValidation/canopy-frozen.txt");

        foreach (var t in FindObjectsByType<ThiefSwift>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) t.enabled = true;
        Finish();
    }

    /// <summary>The lowest viewport y of the jelly's bell (its mantle mesh), among points in front of the camera.</summary>
    static float LowestViewportY(CaveParachute jelly)
    {
        float low = float.MaxValue;
        Camera cam = Camera.main;
        foreach (MeshFilter f in jelly.GetComponentsInChildren<MeshFilter>())
        {
            if (f.name != "Mantle" || f.sharedMesh == null) continue;
            foreach (Vector3 v in f.sharedMesh.vertices)
            {
                Vector3 p = cam.WorldToViewportPoint(f.transform.TransformPoint(v));
                if (p.z > 0f) low = Mathf.Min(low, p.y);
            }
        }
        return low;
    }

    static BounceShroom[] Shrooms(string group)
    {
        var g = GameObject.Find("Tutorial Hollow Contents/" + group);
        return g != null ? g.GetComponentsInChildren<BounceShroom>() : new BounceShroom[0];
    }

    void Keys(params Key[] keys)
    {
        if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys));
    }

    void Put(Vector3 at, float yaw)
    {
        rb.position = at; player.transform.position = at; rb.linearVelocity = Vector3.zero;
        player.SetLook(yaw, 0f);
    }

    static float Yaw(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;

    static Vector3 GroundNormal(Vector3 near) =>
        Physics.Raycast(near + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 12f, 1 << 7, QueryTriggerInteraction.Ignore) ? hit.normal : Vector3.up;

    static Vector3 Ground(Vector3 near)
    {
        return Physics.Raycast(near + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 12f, 1 << 7, QueryTriggerInteraction.Ignore)
            ? hit.point : near;
    }

    IEnumerator Expand(BounceShroom shroom, Vector3 groundPoint)
    {
        var body = shroom.GetComponent<Rigidbody>();
        if (body != null) { body.linearVelocity = Vector3.zero; body.position = groundPoint + Vector3.up * 0.3f; }
        shroom.transform.position = groundPoint + Vector3.up * 0.3f;
        yield return new WaitForSeconds(0.4f);
        shroom.ReceiveInteraction(new CreatureInteraction(player.gameObject, shroom.transform.position, Vector3.down));
        yield return new WaitForSeconds(0.9f);
    }

    /// <summary>Drops the player onto a pad, holds W + Shift toward a target, optionally dashes at the apex.</summary>
    IEnumerator Bounce(string label, BounceShroom pad, Vector3 padGround, Vector3 toward, CaveParachute dashWith, float[] result)
    {
        yield return Expand(pad, padGround);
        Vector3 start = pad.transform.position + Vector3.up * 2.2f;
        Put(start, Yaw(start, toward));
        Keys(Key.W, Key.LeftShift);
        float apex = float.MinValue, t0 = Time.time;
        bool left = false, dashed = false;
        Vector3 landed = start;
        while (Time.time - t0 < 6f)
        {
            yield return new WaitForFixedUpdate();
            float y = rb.position.y;
            if (y > apex) apex = y;
            if (!left && rb.linearVelocity.y > 5f) left = true;
            if (left && dashWith != null && !dashed && rb.linearVelocity.y < 0.5f)
            {
                player.SetLook(Yaw(rb.position, toward), 0f);
                dashed = dashWith.TryPlayerDash();
            }
            if (left && rb.linearVelocity.y <= 0f && player.Grounded) { landed = rb.position; break; }
            landed = rb.position;
        }
        Keys();
        float feet = rb.position.y - 1f;
        report.AppendLine($"{label}: apex {apex - 1f - padGround.y:F1} m above pad ground, landed at {landed} " +
                          $"(feet y {landed.y - 1f:F1}){(dashWith != null ? ", dashed " + dashed : "")}");
        result[0] = landed.y - 1f; result[1] = landed.x; result[2] = landed.z;
        yield return new WaitForSeconds(0.3f);
    }

    IEnumerator Main()
    {
        player = FindFirstObjectByType<SmoothFirstPersonController>();
        carrier = player != null ? player.GetComponentInChildren<PlayerCreatureCarrier>() : null;
        mounts = player != null ? player.GetComponentInChildren<BodyMounts>() : null;
        if (player == null || carrier == null || mounts == null) { Debug.LogError("Hollow test: no player with carrier and BodyMounts."); yield break; }
        rb = player.Body;
        // The D5 thief would take the creatures these checks use; it has its own run (RunThief).
        foreach (var t in FindObjectsByType<ThiefSwift>(FindObjectsSortMode.None)) t.enabled = false;
        yield return new WaitForSeconds(1f);

        // Input check and walking speed.
        Vector3 floor = Ground(new Vector3(20f, -12f, -100f)) + Vector3.up * 1.1f;
        Put(floor, 0f);
        yield return new WaitForSeconds(0.5f);
        Keys(Key.W, Key.LeftShift);
        yield return new WaitForSeconds(1f);
        Vector3 a = rb.position; yield return new WaitForSeconds(0.5f);
        float speed = Vector3.Distance(new Vector3(a.x, 0, a.z), new Vector3(rb.position.x, 0, rb.position.z)) / 0.5f;
        Keys();
        report.AppendLine($"sprint speed with simulated keys: {speed:F1} m/s (0 = input not reaching the controller)");

        // Jump height.
        Put(floor, 0f); yield return new WaitForSeconds(0.6f);
        float y0 = rb.position.y, top = y0;
        Keys(Key.Space);
        for (float t = 0; t < 1.2f; t += Time.fixedDeltaTime) { yield return new WaitForFixedUpdate(); top = Mathf.Max(top, rb.position.y); }
        Keys();
        report.AppendLine($"plain jump height: {top - y0:F2} m");

        BounceShroom[] floorShrooms = Shrooms("D1 Floor");
        var jellies = GameObject.Find("Tutorial Hollow Contents/D1 Floor").GetComponentsInChildren<CaveParachute>();
        if (floorShrooms.Length < 4 || jellies.Length < 2) { report.AppendLine("not enough creatures found"); Finish(); yield break; }
        var r = new float[3];

        // Floor -> D4 (mesa top -5.5, centre (6, -86)).
        Vector3 d4 = new Vector3(6f, -5.5f, -86f);
        yield return Bounce("floor -> D4", floorShrooms[0], Ground(new Vector3(16.6f, -12f, -86f)), d4, null, r);
        report.AppendLine(r[0] > -6.5f ? "PASS  floor -> D4 with one pad" : "FAIL  floor -> D4 with one pad");

        // D4 -> D5 (island top +1, centre (-8, -96)).
        Vector3 d5 = new Vector3(-8f, 2.5f, -96f);
        yield return Bounce("D4 -> D5", floorShrooms[1], Ground(new Vector3(2.6f, -5f, -88.4f)), d5, null, r);
        report.AppendLine(r[0] > 1.5f ? "PASS  D4 -> D5 with one pad" : "FAIL  D4 -> D5 with one pad");

        // D5 -> D6 (exit ledge top +4, lip x ≈ -28.5): no parachute must fall short.
        Vector3 d6 = new Vector3(-30f, 4f, -98f);
        Vector3 d5Pad = Ground(new Vector3(-12.4f, 3f, -96.4f));
        yield return Bounce("D5 -> D6 unworn", floorShrooms[2], d5Pad, d6, null, r);
        report.AppendLine(r[0] < 2.5f ? "PASS  D5 -> D6 without a parachute falls short" : "FAIL  D5 -> D6 reachable without a parachute");
        yield return new WaitForSeconds(11.5f); // the pad shrinks back before it is moved to the very lip
        yield return Bounce("D5 -> D6 unworn, pad at the lip", floorShrooms[2], Ground(new Vector3(-13.4f, 3f, -96.6f)), d6, null, r);
        report.AppendLine(r[0] < 2.5f ? "PASS  D5 -> D6 without a parachute falls short, pad at the lip" : "NOTE  D5 -> D6 reachable without a parachute with the pad at the lip");

        // Worn: carry a jelly, then switch slots so it goes onto the body.
        CaveParachute jelly = jellies[0];
        if (carrier.CarriedCreature != null) carrier.Release();
        jelly.transform.position = rb.position + Vector3.up;
        yield return new WaitForFixedUpdate();
        carrier.TryCarryFromInteraction(jelly);
        yield return new WaitForSeconds(0.2f);
        mounts.Select((mounts.Selected + 1) % 4);
        yield return new WaitForSeconds(0.7f);
        report.AppendLine($"jelly worn: {jelly.IsWorn}, fall influence {player.Influence.FallSpeed:F2}");
        yield return Bounce("D5 -> D6 worn", floorShrooms[2], d5Pad, d6, null, r);
        report.AppendLine(r[0] > 3f ? "PASS  D5 -> D6 with a worn parachute" : "FAIL  D5 -> D6 with a worn parachute");

        // Held: bring the jelly back to the hand and dash at the top of the bounce.
        mounts.Select((mounts.Selected + 3) % 4);
        yield return new WaitForSeconds(0.7f);
        report.AppendLine($"jelly in hand: {carrier.CarriedCreature == jelly}");
        yield return Bounce("D5 -> D6 held dash", floorShrooms[3], d5Pad, d6, jelly, r);
        report.AppendLine(r[0] > 3f ? "PASS  D5 -> D6 with a held dash" : "FAIL  D5 -> D6 with a held dash");

        // Dash refresh on a pad: dash in the air, land on a pad, check.
        yield return new WaitForSeconds(0.8f);
        report.AppendLine($"after the held-dash run: air dash ready {jelly.AirDashReady}");

        // Glide island G (top -5.5 at (18, -74)): from the overlook only a worn glide reaches it.
        Vector3 g = new Vector3(18f, -5.5f, -74f);
        Vector3 runUp = new Vector3(40.5f, 9.2f, -59f);
        System.Func<Vector3, bool> atBalconyEdge = p => p.x < 36.8f;
        yield return Leap("D0 -> G unworn, jump + held dash", runUp, g, atBalconyEdge, jelly, r);
        report.AppendLine(r[0] < -6.5f ? "PASS  D0 -> G without wearing falls short" : "FAIL  D0 -> G reachable without wearing");
        int jellySlot = mounts.Selected;
        mounts.Select((jellySlot + 1) % 4);
        yield return new WaitForSeconds(0.7f);
        report.AppendLine($"jelly put away: worn {jelly.IsWorn}, on body part '{mounts.MountNameOf(jellySlot)}'");
        report.AppendLine(mounts.MountNameOf(jellySlot) == "Head" ? "PASS  a put-away Cave Parachute rides on the Head" : "FAIL  the Cave Parachute is not on the Head");
        // Fixed above the head (round 3, owner): out of the view looking ahead, seen by looking up.
        player.SetLook(Yaw(rb.position, g), 0f);
        yield return new WaitForSeconds(0.6f);
        Vector3 vLevel = Camera.main.WorldToViewportPoint(jelly.transform.position);
        player.SetLook(Yaw(rb.position, g), -70f);
        yield return new WaitForSeconds(0.6f);
        Vector3 vUp = Camera.main.WorldToViewportPoint(jelly.transform.position);
        bool upSeen = vUp.z > 0f && vUp.x > 0.05f && vUp.x < 0.95f && vUp.y > 0.05f && vUp.y < 0.95f;
        report.AppendLine(vLevel.y > 1f && upSeen
            ? $"PASS  the Head jelly is above the view looking ahead (viewport y {vLevel.y:F2}) and seen looking up 70 degrees ({vUp.x:F2}, {vUp.y:F2}, {vUp.z:F2} m)"
            : $"FAIL  Head jelly: level viewport y {vLevel.y:F2}, looking up {vUp}");
        player.SetLook(Yaw(rb.position, g), 0f);
        yield return Leap("D0 -> G worn glide", runUp, g, atBalconyEdge, null, r);
        report.AppendLine(r[0] > -6.5f ? "PASS  D0 -> G with a worn glide" : "FAIL  D0 -> G with a worn glide");
        report.AppendLine(maxCanopy > 0.9f ? $"PASS  the canopy opened while gliding ({maxCanopy:F2})" : $"FAIL  canopy only {maxCanopy:F2}");

        // G -> D4: take the jelly back into the hand and jump + dash.
        mounts.Select(jellySlot);
        yield return new WaitForSeconds(0.7f);
        System.Func<Vector3, bool> offG = p => new Vector2(p.x - g.x, p.z - g.z).magnitude > 2.8f;
        yield return Leap("G -> D4 jump + held dash", g + new Vector3(1.2f, 1.2f, 1.2f), new Vector3(6f, -5.5f, -86f), offG, jelly, r);
        report.AppendLine(r[0] > -6.5f && r[0] < -4f ? "PASS  G -> D4 with a held dash" : "FAIL  G -> D4 with a held dash");
        if (carrier.CarriedCreature != null) carrier.Release();

        // Round 4: plain-jump stepping stones D4 -> S1 -> S2 -> S3 (no creature), then a pad from S3 up to D5.
        Vector3 s1 = new Vector3(-0.5f, -3.7f, -91f), s2 = new Vector3(-3.5f, -2.6f, -88.5f), s3 = new Vector3(-6f, -2f, -86.5f);
        Vector3 d5Top = new Vector3(-8f, 2.7f, -96f);
        yield return Hop("D4 -> S1 plain jump", new Vector3(3.5f, -4.1f, -88.2f), s1, 3.0f, r);
        report.AppendLine(r[0] > -4.4f ? "PASS  D4 -> stepping stone 1 with a plain jump" : "FAIL  D4 -> stepping stone 1");
        yield return Hop("S1 -> S2 plain jump", s1 + Vector3.up * 1.2f, s2, 2.7f, r);
        report.AppendLine(r[0] > -3.3f ? "PASS  stepping stone 1 -> 2 with a plain jump" : "FAIL  stepping stone 1 -> 2");
        yield return Hop("S2 -> S3 plain jump", s2 + Vector3.up * 1.2f, s3, 2.9f, r);
        report.AppendLine(r[0] > -2.6f ? "PASS  stepping stone 2 -> 3 with a plain jump" : "FAIL  stepping stone 2 -> 3");
        yield return Hop("S3 -> D5 plain jump", s3 + Vector3.up * 1.2f, d5Top, 7.3f, r);
        report.AppendLine(r[0] < 2f ? "PASS  stepping stone 3 -> D5 needs a pad (a plain jump falls short)" : "FAIL  D5 reached from stone 3 without a pad");
        yield return Bounce("S3 -> D5 pad", floorShrooms[1], Ground(s3 + Vector3.up * 3f), d5Top, null, r);
        report.AppendLine(r[0] > 2f ? "PASS  stepping stone 3 -> D5 with one pad" : "FAIL  stepping stone 3 -> D5 with one pad");
        // D4 -> the D7 grove island with one pad.
        yield return Bounce("D4 -> grove", floorShrooms[2], Ground(new Vector3(10.5f, -4f, -87.5f)), new Vector3(21f, 4f, -91f), null, r);
        report.AppendLine(r[0] > 3f ? "PASS  D4 -> D7 grove island with one pad" : "FAIL  D4 -> D7 grove island with one pad");

        // Playtest 3 (F6): stacking a second pad in mid-air must not make D5 -> D6 without a jelly.
        if (carrier.CarriedCreature != null) carrier.Release();
        yield return StackBounce("D5 -> D6 stacked pads, no jelly", floorShrooms[4], Ground(new Vector3(-13.4f, 3f, -96.6f)), new Vector3(-30f, 4f, -98f), floorShrooms[5], r);
        report.AppendLine(r[0] < 2.5f ? "PASS  D5 -> D6 with two stacked pads and no jelly falls short" : "FAIL  D5 -> D6 reachable with two stacked pads (no jelly)");

        // Playtest 3: the D4 side terrace must not make floor -> D4 a plain jump (with the automatic pull-up).
        Vector3 terrace = Ground(new Vector3(11.5f, -9f, -81f));
        yield return Hop("terrace -> D4 plain jump", terrace + Vector3.up * 1.2f, new Vector3(6f, -5.35f, -86f), 7.2f, r);
        report.AppendLine(r[0] < -6.5f ? $"PASS  D4 needs a pad even from its side terrace (terrace top {terrace.y:F1})" : $"FAIL  D4 reached from the terrace without a pad (terrace top {terrace.y:F1})");

        foreach (var t in FindObjectsByType<ThiefSwift>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) t.enabled = true;
        Finish();
    }

    /// <summary>Like Bounce, but a second shroom is carried and expanded under the feet near the top of the first launch
    /// (stacking pads), with no parachute.</summary>
    IEnumerator StackBounce(string label, BounceShroom pad, Vector3 padGround, Vector3 toward, BounceShroom second, float[] result)
    {
        yield return Expand(pad, padGround);
        Vector3 start = pad.transform.position + Vector3.up * 2.2f;
        Put(start, Yaw(start, toward));
        second.transform.position = start + Vector3.up;
        var sb = second.GetComponent<Rigidbody>(); if (sb != null) { sb.position = second.transform.position; sb.linearVelocity = Vector3.zero; }
        yield return new WaitForSeconds(0.1f);
        bool carried = carrier.TryCarryFromInteraction(second);
        Put(start, Yaw(start, toward));
        Keys(Key.W, Key.LeftShift);
        float apex = float.MinValue, t0 = Time.time;
        bool left = false, lookedDown = false, stacked = false;
        while (Time.time - t0 < 8f)
        {
            yield return new WaitForFixedUpdate();
            apex = Mathf.Max(apex, rb.position.y);
            if (!left && rb.linearVelocity.y > 5f) left = true;
            if (left && !lookedDown && rb.linearVelocity.y < 2.5f) { player.SetLook(Yaw(rb.position, toward), 80f); lookedDown = true; }
            if (lookedDown && !stacked && rb.linearVelocity.y < 0.5f && carrier.CarriedCreature == second)
            {
                second.ReceiveInteraction(new CreatureInteraction(player.gameObject, second.transform.position, Vector3.down));
                stacked = true;
                player.SetLook(Yaw(rb.position, toward), 0f);
            }
            if (left && stacked && rb.linearVelocity.y <= 0f && player.Grounded) break;
        }
        Keys();
        result[0] = rb.position.y - 1f;
        report.AppendLine($"{label}: carried second {carried}, stacked {stacked}, apex {apex - 1f - padGround.y:F1} m, landed at {rb.position} (feet y {result[0]:F1})");
        yield return new WaitForSeconds(0.3f);
    }

    /// <summary>A walking (not sprinting) plain jump: W toward the target, Space when within jumpDistance of it
    /// (horizontally), W let go once over it.</summary>
    IEnumerator Hop(string label, Vector3 start, Vector3 target, float jumpDistance, float[] result)
    {
        Put(start, Yaw(start, target));
        yield return new WaitForSeconds(0.8f);
        player.SetLook(Yaw(rb.position, target), 0f);
        Keys(Key.W);
        bool jumped = false, left = false;
        float t0 = Time.time;
        while (Time.time - t0 < 5f)
        {
            yield return new WaitForFixedUpdate();
            float flat = new Vector2(rb.position.x - target.x, rb.position.z - target.z).magnitude;
            if (!jumped && flat < jumpDistance) { Keys(Key.W, Key.Space); jumped = true; }
            if (jumped && !player.Grounded) left = true;
            if (left && flat < 0.6f) Keys();
            if (left && player.Grounded) break;
        }
        Keys();
        result[0] = rb.position.y - 1f;
        report.AppendLine($"{label}: landed at {rb.position} (feet y {result[0]:F1})");
        yield return new WaitForSeconds(0.3f);
    }

    float maxCanopy;

    // ---- Phase 2: the Thief Swift on D5, and the Bounce Shroom's hard-hit reaction.

    IEnumerator ThiefChecks()
    {
        player = FindFirstObjectByType<SmoothFirstPersonController>();
        carrier = player != null ? player.GetComponentInChildren<PlayerCreatureCarrier>() : null;
        mounts = player != null ? player.GetComponentInChildren<BodyMounts>() : null;
        ThiefSwift thief = FindFirstObjectByType<ThiefSwift>();
        if (player == null || carrier == null || mounts == null || thief == null) { report.AppendLine("no player, BodyMounts or Thief Swift"); Finish(); yield break; }
        rb = player.Body;
        BounceShroom[] floorShrooms = Shrooms("D1 Floor");
        var jellies = GameObject.Find("Tutorial Hollow Contents/D1 Floor").GetComponentsInChildren<CaveParachute>();
        yield return new WaitForSeconds(1f);
        report.AppendLine($"thief roost {thief.transform.position}, ground under it {Ground(thief.transform.position)}");

        Vector3 arrive = Ground(new Vector3(-3f, 1f, -97f)) + Vector3.up * 1.1f;
        Vector3 away = Ground(new Vector3(20f, -12f, -100f)) + Vector3.up * 1.1f;
        var calm = typeof(ThiefSwift).GetField("calmUntil", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        // Theft 1: a jelly worn on the Head, a shroom in the hand. Recovered by simply picking the loot up.
        Put(away, 0f);
        yield return Load(jellies[0], floorShrooms[0]);
        Put(arrive, Yaw(arrive, thief.transform.position));
        Creature loot = null;
        yield return WaitForTheft(thief, 8f, c => loot = c);
        if (loot == null) { report.AppendLine("FAIL  no theft within 8 s on D5"); Finish(); yield break; }
        bool offPlayer = loot != carrier.CarriedCreature && !loot.IsCarried && !loot.IsWorn;
        Vector3 at = loot.transform.position;
        float fromCentre = new Vector2(at.x + 8f, at.z + 96f).magnitude;
        report.AppendLine($"theft 1: took {loot.name}; off the player {offPlayer}; loot at {at}, {fromCentre:F1} m from D5's centre, {Vector3.Distance(at, rb.position):F1} m from the player");
        report.AppendLine(offPlayer && at.y > 0f && fromCentre < 6f && fromCentre > 2.5f
            ? "PASS  the thief takes a carried creature and sits with it near D5's edge" : "FAIL  theft or its spot");
        // Stays put while the player stands there (no second theft this visit).
        yield return new WaitForSeconds(4f);
        report.AppendLine(thief.IsGuarding && thief.Loot == loot ? "PASS  it keeps sitting on the loot" : $"FAIL  thief state {thief.StateName}");
        // Take it back: walk over and pick it up.
        Put(at + (rb.position - at).normalized * 1.8f + Vector3.up * 0.6f, Yaw(rb.position, at));
        yield return new WaitForSeconds(0.3f);
        if (carrier.CarriedCreature != null) mounts.Select(EmptySlot()); // a full hand picks nothing up: switch to an empty slot first
        yield return new WaitForSeconds(0.5f);
        bool back = carrier.TryCarryFromInteraction(loot);
        yield return new WaitForSeconds(1.5f);
        report.AppendLine(back && carrier.CarriedCreature == loot && !thief.IsHoldingLoot
            ? $"PASS  picking the loot up takes it back (thief now {thief.StateName})" : $"FAIL  pickup back: {back}, thief {thief.StateName}");
        yield return new WaitForSeconds(4f);
        Creature extra = null;
        foreach (int i in new[] { 0, 1, 2, 3 }) if (mounts.SlotCreature(i) != null) extra = mounts.SlotCreature(i);
        report.AppendLine(!thief.IsHoldingLoot && extra != null
            ? "PASS  no second theft while the player stays" : "FAIL  it stole again during the same visit");

        // The tutorial's thief steals once: leave and come back (cooldown skipped), and it stays put.
        var thefts = typeof(ThiefSwift).GetField("thefts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Put(away, 0f);
        yield return new WaitForSeconds(1f);
        calm?.SetValue(thief, 0f);
        Put(arrive, Yaw(arrive, thief.transform.position));
        yield return new WaitForSeconds(6f);
        report.AppendLine(!thief.IsHoldingLoot && thief.StateName == "Roost"
            ? "PASS  the tutorial's thief steals only once (theft limit 1)" : $"FAIL  it stole again despite the limit ({thief.StateName})");

        // Theft 2 (limit reset for the test). Recovered by poking the thief (LMB).
        Put(away, 0f);
        yield return new WaitForSeconds(1f);
        calm?.SetValue(thief, 0f);
        thefts?.SetValue(thief, 0);
        Put(arrive, Yaw(arrive, thief.transform.position));
        loot = null;
        yield return WaitForTheft(thief, 8f, c => loot = c);
        if (loot == null) report.AppendLine("FAIL  no second theft after leaving and coming back");
        else
        {
            thief.ReceiveInteraction(new CreatureInteraction(player.gameObject, thief.transform.position, Vector3.down));
            yield return new WaitForSeconds(15f); // long enough for a freed jelly to drift off, if it would
            at = loot.transform.position;
            float off = new Vector2(at.x + 8f, at.z + 96f).magnitude;
            report.AppendLine(!thief.IsHoldingLoot && !loot.IsCarried && at.y > 1.5f && off < 6.3f
                ? $"PASS  LMB on the thief makes it drop {loot.name}; after 15 s it is still on D5 at {at} ({off:F1} m from centre)"
                : $"FAIL  poke: thief holding {thief.IsHoldingLoot}, loot at {at} ({off:F1} m from centre)");
            carrier.TryCarryFromInteraction(loot);
            yield return new WaitForSeconds(0.5f);
        }

        // Theft 3: hit it with a thrown creature.
        Put(away, 0f);
        yield return new WaitForSeconds(1f);
        calm?.SetValue(thief, 0f);
        thefts?.SetValue(thief, 0);
        Put(arrive, Yaw(arrive, thief.transform.position));
        loot = null;
        yield return WaitForTheft(thief, 8f, c => loot = c);
        if (loot == null) report.AppendLine("FAIL  no third theft");
        else
        {
            // Strike the loot (not the thief) from the side at throw speed: the hit goes to the thief, which lets go.
            yield return Strike(jellies[1], loot.transform.position + Vector3.up * 0.25f, new Vector3(2f, 1.2f, 0.3f));
            yield return new WaitForSeconds(1.5f);
            report.AppendLine(!thief.IsHoldingLoot && !loot.IsCarried && loot.transform.position.y > 0f
                ? $"PASS  a thrown creature knocks {loot.name} loose; it stays on D5" : $"FAIL  throw: thief holding {thief.IsHoldingLoot} ({CreatureThrower.Instance.LastHit})");
        }

        // Bounce Shroom: a thrown creature that strikes a compact shroom expands it.
        if (carrier.CarriedCreature != null) carrier.Release();
        thief.enabled = false;
        BounceShroom target = floorShrooms[4];
        Vector3 spot = Ground(new Vector3(20f, -12f, -104f));
        target.transform.position = spot + Vector3.up * 0.3f;
        if (target.TryGetComponent(out Rigidbody tb)) { tb.position = target.transform.position; tb.linearVelocity = Vector3.zero; }
        Put(spot + new Vector3(0f, 1.1f, 5f), 180f);
        yield return new WaitForSeconds(1f);
        yield return Strike(floorShrooms[5], target.GetComponentInChildren<Collider>().bounds.center, new Vector3(0f, 1.5f, 2.5f));
        yield return new WaitForSeconds(1f);
        report.AppendLine(target.CurrentState != BounceShroom.ShroomState.Compact
            ? $"PASS  a thrown creature hitting a shroom expands it ({target.CurrentState})" : $"FAIL  shroom stayed compact (throw hit {CreatureThrower.Instance.LastHit})");

        // Throw sweep that starts touching the ground: the hit must be where the step starts, never the world origin.
        var find = typeof(CreatureThrower).GetMethod("FindFlightHit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Vector3 touching = Ground(new Vector3(20f, -12f, -100f)) + Vector3.up * 0.1f;
        var args = new object[] { touching, touching + new Vector3(0.5f, -0.2f, 0f), null, null };
        bool found = find != null && (bool)find.Invoke(CreatureThrower.Instance, args);
        Vector3 hitPoint = found ? ((RaycastHit)args[3]).point : Vector3.zero;
        report.AppendLine(found && Vector3.Distance(hitPoint, touching) < 1f
            ? $"PASS  a throw step that starts touching the ground hits at {hitPoint}, not the origin" : $"FAIL  touching sweep: found {found}, point {hitPoint}");

        // Ledge-shy jelly: one on D5 pushed toward the west lip stays over the island.
        CaveParachute drifter = jellies[jellies.Length - 1];
        if (drifter.IsCarried) carrier.Release();
        Vector3 nearLip = new Vector3(-12.5f, 5f, -97f);
        drifter.transform.position = nearLip;
        var drb = drifter.GetComponent<Rigidbody>();
        drb.position = nearLip; drb.linearVelocity = Vector3.zero;
        Put(arrive, 0f); // keep the player near, so it is simulated
        yield return new WaitForSeconds(2f);
        drb.linearVelocity = new Vector3(-1.2f, 0f, 0f);
        float worst = 0f;
        for (float t = 0f; t < 20f; t += 0.5f)
        {
            yield return new WaitForSeconds(0.5f);
            worst = Mathf.Max(worst, new Vector2(drifter.transform.position.x + 8f, drifter.transform.position.z + 96f).magnitude);
        }
        Vector3 dp = drifter.transform.position;
        float dOff = new Vector2(dp.x + 8f, dp.z + 96f).magnitude;
        report.AppendLine(dOff < 6.3f && dp.y > 2.5f
            ? $"PASS  a jelly pushed off D5's lip comes back over the island (furthest {worst:F1} m from centre, now {dOff:F1} m, y {dp.y:F1})"
            : $"FAIL  ledge-shy jelly now {dOff:F1} m from D5's centre, y {dp.y:F1} (furthest {worst:F1})");

        // Worn Skate Gecko on D5's dome: standing still, the player does not slide off.
        var gecko = GameObject.Find("Tutorial Hollow Contents/Gecko Pocket")?.GetComponentInChildren<SkateGecko>();
        if (gecko == null) report.AppendLine("NOTE  no gecko found");
        else
        {
            if (carrier.CarriedCreature != null) carrier.Release();
            mounts.Select(EmptySlot());
            yield return new WaitForSeconds(0.4f);
            Vector3 slope = Ground(new Vector3(-4f, 3f, -96f)) + Vector3.up * 1.1f; // on the dome's east side
            Put(slope, 90f);
            // Bring it beside the player on the ground, then catch it (LMB when close) and pick it up.
            bool caught = false;
            for (int attempt = 0; attempt < 10 && !caught; attempt++)
            {
                Vector3 beside = Ground(rb.position + player.transform.forward * 1.6f) + Vector3.up * 0.2f;
                gecko.transform.position = beside;
                if (gecko.TryGetComponent(out Rigidbody grb)) { grb.position = beside; grb.linearVelocity = Vector3.zero; }
                yield return new WaitForSeconds(0.3f);
                caught = gecko.TryCatch(player) || gecko.CanBeCarried;
            }
            bool got = caught && carrier.TryCarryFromInteraction(gecko);
            report.AppendLine($"gecko caught {caught}");
            yield return new WaitForSeconds(0.3f);
            mounts.Select(EmptySlot());
            yield return new WaitForSeconds(1f);
            Put(slope, 90f);
            yield return new WaitForSeconds(0.5f);
            Vector3 s0 = rb.position;
            yield return new WaitForSeconds(3f);
            float slid = Vector3.Distance(new Vector3(s0.x, 0, s0.z), new Vector3(rb.position.x, 0, rb.position.z));
            report.AppendLine($"gecko carried {got}, worn {gecko.IsWorn}");
            report.AppendLine(gecko.IsWorn && slid < 0.5f
                ? $"PASS  with the gecko worn, standing on D5's dome the player stays put (slid {slid:F2} m in 3 s)"
                : $"FAIL  worn gecko on D5: slid {slid:F2} m in 3 s (worn {gecko.IsWorn})");
            // Control: the same with the standing grip off should slide (otherwise the check above proves nothing).
            var shoes = player.GetComponent<PlayerSkateShoes>();
            var hold = typeof(PlayerSkateShoes).GetField("holdSlopeAngle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (shoes != null && hold != null)
            {
                float was = (float)hold.GetValue(shoes);
                hold.SetValue(shoes, 0f);
                Put(slope, 90f);
                yield return new WaitForSeconds(0.5f);
                s0 = rb.position;
                yield return new WaitForSeconds(3f);
                float slidOff = Vector3.Distance(new Vector3(s0.x, 0, s0.z), new Vector3(rb.position.x, 0, rb.position.z));
                hold.SetValue(shoes, was);
                report.AppendLine($"control, grip off: slid {slidOff:F2} m in 3 s (ground slope {Vector3.Angle(Vector3.up, GroundNormal(slope)):F0} degrees)");
            }
            if (carrier.CarriedCreature != null) carrier.Release();
        }

        thief.enabled = true;
        Finish();
    }

    IEnumerator Load(CaveParachute jelly, BounceShroom shroom)
    {
        if (carrier.CarriedCreature != null) carrier.Release();
        // Right after Play starts a pickup can be refused; try a few times.
        for (int attempt = 0; attempt < 5 && carrier.CarriedCreature != jelly; attempt++)
        {
            jelly.transform.position = rb.position + Vector3.up;
            yield return new WaitForSeconds(0.3f);
            carrier.TryCarryFromInteraction(jelly);
        }
        yield return new WaitForSeconds(0.2f);
        mounts.Select((mounts.Selected + 1) % 4); // the jelly goes onto the Head
        yield return new WaitForSeconds(0.7f);
        for (int attempt = 0; attempt < 5 && carrier.CarriedCreature != shroom; attempt++)
        {
            shroom.transform.position = rb.position + Vector3.up;
            yield return new WaitForSeconds(0.3f);
            carrier.TryCarryFromInteraction(shroom);
        }
        yield return new WaitForSeconds(0.4f);
        report.AppendLine($"loaded: jelly worn {jelly.IsWorn}, shroom in hand {carrier.CarriedCreature == shroom}");
    }

    /// <summary>Sends a free creature into a point at 12 m/s (a throw's speed), starting at point + from.</summary>
    IEnumerator Strike(Creature missile, Vector3 point, Vector3 from)
    {
        if (missile.IsCarried) carrier.Release();
        Vector3 start = point + from;
        missile.transform.position = start;
        var body = missile.GetComponent<Rigidbody>();
        if (body == null) yield break;
        missile.SetSimulationEnabled(false); // as a throw does: its own hopping must not steer it
        body.isKinematic = false;
        body.position = start;
        body.linearVelocity = -from.normalized * 12f;
        yield return new WaitForSeconds(0.4f);
        missile.SetSimulationEnabled(true);
        report.AppendLine($"struck {point} with {missile.name} ({(missile is BounceShroom s ? s.CurrentState.ToString() : "")}) from {start}; it is now at {missile.transform.position}, v {body.linearVelocity}");
    }

    int EmptySlot()
    {
        for (int i = 0; i < 4; i++) if (i != mounts.Selected && !mounts.IsFilled(i)) return i;
        return mounts.Selected;
    }

    IEnumerator WaitForTheft(ThiefSwift thief, float seconds, System.Action<Creature> took)
    {
        float t0 = Time.time;
        while (Time.time - t0 < seconds && !thief.IsGuarding)
        {
            // Look at it: its warning only counts while it is in view (round 4).
            Vector3 to = thief.transform.position - (Camera.main != null ? Camera.main.transform.position : rb.position + Vector3.up * 0.6f);
            float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            player.SetLook(Yaw(rb.position, thief.transform.position), pitch);
            yield return null;
        }
        report.AppendLine($"theft wait: {Time.time - t0:F1} s, state {thief.StateName}");
        took(thief.IsGuarding ? thief.Loot : null);
    }

    /// <summary>Stands `distance` from the target (on the player's side), aims at it and throws the held creature.</summary>
    IEnumerator Throw(Vector3 target, float distance)
    {
        Vector3 flat = rb.position - target; flat.y = 0f;
        Vector3 stand = Ground(target + flat.normalized * distance) + Vector3.up * 1.1f;
        Put(stand, Yaw(stand, target));
        yield return new WaitForSeconds(0.5f);
        Vector3 eye = Camera.main.transform.position;
        float pitch = Mathf.Atan2(eye.y - target.y, new Vector2(target.x - eye.x, target.z - eye.z).magnitude) * Mathf.Rad2Deg + 9f; // the throw lobs about 10 degrees above the view
        player.SetLook(Yaw(eye, target), pitch);
        yield return null;
        Vector3 hand = carrier.CarriedCreature != null ? carrier.CarriedCreature.transform.position : eye;
        string blocked = Physics.SphereCast(hand, 0.25f, (target - hand).normalized, out RaycastHit hit, Vector3.Distance(hand, target), 1 << 7, QueryTriggerInteraction.Ignore)
            ? $"terrain in the way at {hit.point}" : "clear line";
        CreatureThrower.Instance.Throw(1f);
        report.AppendLine($"threw from {stand} (hand {hand}) at {target}, pitch {pitch:F0}, {blocked}");
    }

    /// <summary>Runs (W + Shift) from start toward target, jumps once jumpWhen says so, optionally dashes at the apex.</summary>
    IEnumerator Leap(string label, Vector3 start, Vector3 target, System.Func<Vector3, bool> jumpWhen, CaveParachute dashWith, float[] result)
    {
        Put(start, Yaw(start, target));
        yield return new WaitForSeconds(0.8f); // land, and the dash cooldown runs out
        player.SetLook(Yaw(rb.position, target), 0f);
        Keys(Key.W, Key.LeftShift);
        bool jumped = false, dashed = false, left = false;
        maxCanopy = 0f;
        float t0 = Time.time;
        while (Time.time - t0 < 8f)
        {
            yield return new WaitForFixedUpdate();
            foreach (var j in FindObjectsByType<CaveParachute>(FindObjectsSortMode.None)) if (j.IsWorn) maxCanopy = Mathf.Max(maxCanopy, j.Canopy);
            if (!jumped && jumpWhen(rb.position)) { Keys(Key.W, Key.LeftShift, Key.Space); jumped = true; }
            if (jumped && !player.Grounded) left = true;
            if (left && dashWith != null && !dashed && rb.linearVelocity.y < 0.5f)
            {
                player.SetLook(Yaw(rb.position, target), 0f);
                dashed = dashWith.TryPlayerDash();
            }
            if (left && player.Grounded) break;
        }
        Keys();
        result[0] = rb.position.y - 1f;
        report.AppendLine($"{label}: landed at {rb.position} (feet y {result[0]:F1}){(dashWith != null ? ", dashed " + dashed : "")}");
        yield return new WaitForSeconds(0.3f);
    }

    void Finish()
    {
        Keys();
        string text = "Tutorial Hollow validation\n" + report;
        Debug.Log(text);
        System.IO.Directory.CreateDirectory("Temp/TutorialHollowValidation");
        System.IO.File.WriteAllText("Temp/TutorialHollowValidation/report.txt", text);
        Destroy(gameObject);
    }
}
