using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The Play test steps of WaterTerrainCheck: layout, the bored shaft and ledges, screenshots (rim, inside the crack,
/// blobs, cave pool) to ArtCaptures/WaterTerrain, then a blob launch, a bubble ride up the fall, rejuvenation,
/// Rewind Coil beads, the player being knocked out of the fall, swimming in the pool and a fire bubble boiling a blob.
/// </summary>
public static class WaterTerrainTest
{
    private const string Folder = "ArtCaptures/WaterTerrain";
    private static System.Action<string> write;
    private static float t0, maxY;
    private static GravityWell target;
    private static Creature subject;
    private static float subjectAge;
    private static TrappingBubble bubble;
    private static bool reachedHead, reachedNext;
    private static double frameSum;
    private static int frames;

    public static void Step(ref int step, System.Action<string> log, System.Action<double> wait, System.Action<string> finish)
    {
        write = log;
        var water = WaterTerrain.Instance;
        var controller = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        if (water == null || !water.Built || controller == null)
        {
            if (Time.realtimeSinceStartup > 600f) finish("water terrain never built");
            return;
        }
        Rigidbody body = controller.GetComponent<Rigidbody>();
        Camera cam = controller.PlayerCamera != null ? controller.PlayerCamera : Camera.main;
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        ReverseWaterfall fall = water.Fall;
        switch (step)
        {
            case 0:
                log($"built: fall length {fall.Length:0.0} m from {fall.Bottom} to {fall.Top}, ledges {fall.LedgeCount}, blobs {water.Blobs.Length}, landing {water.Landing}");
                for (int i = 0; i < water.Blobs.Length; i++)
                    log($"  blob {i + 1}: centre {water.Blobs[i].Centre} reach {water.Blobs[i].BoundRadius:0.0} down {water.Blobs[i].Down}");
                log($"  pool {water.Pool.Centre}; flowers {Describe(water.Flowers)}");
                foreach (Vector3 l in fall.LedgeTops) log($"  ledge at {l}");
                foreach (string note in fall.LedgeNotes) log("  ledge found on " + note);
                Place(body, controller, new Vector3(-112f, 12f, 150f), fall.PointAt(fall.Length * 0.5f));
                wait(6);
                step++;
                break;
            case 1:
            {
                // The shaft is open once the bore batches went through.
                string shaft = "";
                for (float y = -46f; y <= -32f; y += 2f)
                {
                    Vector3 p = new Vector3(-104.1f, y, 170.2f);
                    shaft += $" {y:0}:{world.SampleDensity(p):0.0}";
                }
                log($"shaft density (negative = air):{shaft}; terrain edits pending {world.UpdatesPending}; ledges grown {fall.LedgeGrowth:P0}");
                bool open = !Physics.Raycast(new Vector3(-104.1f, -30f, 170.2f), Vector3.down, out RaycastHit hit, 30f, 1 << world.TerrainLayer) || hit.point.y < -55f;
                log($"shaft open from the crack floor to the cave: {open} (ray down hits {(hit.collider != null ? hit.point.y.ToString("0.0") : "nothing")})");
                foreach (Vector3 l in fall.LedgeTops)
                    log($"  ledge rock at {l}: density {world.SampleDensity(l):0.00}");
                Vector3 rim = Ground(new Vector3(-110f, 0f, 152f), world) + Vector3.up * 1.7f;
                ShotFrom(cam, rim, fall.PointAt(fall.Length * 0.62f), "01_fall_from_crack_rim");
                ShotFrom(cam, new Vector3(-109.5f, -31.2f, 163.5f), fall.PointAt(fall.Length * 0.75f), "02_fall_from_inside_crack");
                ShotFrom(cam, new Vector3(-121f, 31f, 168f), water.Blobs[3].Centre, "03_blobs_over_crack");
                ShotFrom(cam, water.Blobs[1].Centre + new Vector3(-9f, 3f, -6f), water.Blobs[1].Centre, "04_head_of_fall_blob");
                ShotFrom(cam, new Vector3(-94f, -60.5f, 158f), water.Pool.Centre + Vector3.up * 2f, "05_cave_pool");
                ShotFrom(cam, new Vector3(-92f, 4f, 160f), fall.PointAt(fall.Length * 0.55f), "06_fall_side_ledges");
                ShotFrom(cam, water.Blobs[2].Centre + new Vector3(0.5f, 0.3f, 0.4f), water.Blobs[3].Centre, "07_inside_a_blob");
                // Into blob 3, then let its gravity carry the player out and on.
                target = water.Blobs[2];
                Place(body, controller, target.Centre, target.Centre + target.Down * 5f);
                t0 = Time.time; reachedNext = false;
                wait(0.4);
                step++;
                break;
            }
            case 2:
                log($"in blob 3: swimming {GravityWell.PlayerWell == target}, external motion {controller.ExternalMotion != null}, gravity {body.useGravity}");
                // Swim up (Space = against the blob's gravity) for a moment.
                GravityWell.ScriptedSwim = new Vector3(0f, 0f, 1f);
                wait(0.7);
                step++;
                break;
            case 3:
                if (GravityWell.ScriptedSwim != Vector3.zero)
                {
                    log($"swim up (Space): still in blob 3 {GravityWell.PlayerWell == target}, speed against its gravity {Vector3.Dot(body.linearVelocity, -target.Down):0.0} m/s");
                    GravityWell.ScriptedSwim = Vector3.zero;
                    t0 = Time.time;
                }
                if (GravityWell.PlayerWell == target.Next) reachedNext = true;
                if (!reachedNext && Time.time - t0 < 9f) { wait(0.05); break; }
                log($"blob launch: launched {GravityWell.LastLaunchTime >= t0} at {GravityWell.LastLaunch.magnitude:0.0} m/s, reached the next blob {reachedNext} after {Time.time - t0:0.0} s, player at {body.position}");
                if (reachedNext) Shot(cam, "08_arrived_in_next_blob");
                wait(0.1);
                step++;
                break;
            case 4:
            {
                // Bubble ride: a bubble with the player inside, by the fall just above the crack floor.
                float s = AlongAtHeight(fall, -30f);
                Place(body, controller, fall.PointAt(s) + Vector3.right * 2.2f, fall.PointAt(s + 12f));
                bubble = MakeBubble(water, body.position);
                bool held = bubble != null && bubble.TryCapture(controller.gameObject);
                log($"bubble ride: bubble {(bubble != null ? "made" : "none")}, player captured {held}, start y {body.position.y:0.0}");
                t0 = Time.time; maxY = body.position.y; reachedHead = false;
                wait(0.1);
                step++;
                break;
            }
            case 5:
                maxY = Mathf.Max(maxY, body.position.y);
                if (GravityWell.PlayerWell == water.Blobs[1]) reachedHead = true;
                if (!reachedHead && Time.time - t0 < 20f) { wait(0.1); break; }
                log($"bubble ride: highest {maxY:0.0} (fall top {fall.Top.y:0.0}), into the head blob {reachedHead} after {Time.time - t0:0.0} s, bubble popped {(bubble == null || bubble.IsPopped)}");
                if (reachedHead) Shot(cam, "09_bubble_ride_arrived");
                // Rejuvenation: an old creature put into the fall.
                subject = PickCreature(water);
                if (subject != null)
                {
                    ReverseWaterfall.DebugSetAge(subject, 3f);
                    subjectAge = subject.Age;
                    Vector3 at = fall.PointAt(AlongAtHeight(fall, -22f));
                    subject.transform.position = at;
                    if (subject.TryGetComponent(out Rigidbody r)) { r.position = at; if (!r.isKinematic) r.linearVelocity = Vector3.zero; }
                }
                Place(body, controller, Ground(new Vector3(-110f, 0f, 152f), world) + Vector3.up * 1.2f, fall.PointAt(AlongAtHeight(fall, -22f)));
                wait(1.5);
                step++;
                break;
            case 6:
            {
                if (subject != null)
                    log($"rejuvenation: {subject.GetType().Name} '{subject.name}' age {subjectAge:0.0} -> {subject.Age:0.0} s (start lifespan {ReverseWaterfall.FullAgeOf(subject):0.0}), rejuvenation steps {ReverseWaterfall.Rejuvenated}");
                else log("rejuvenation: no creature to test");
                var coil = Object.FindFirstObjectByType<RewindCoil>();
                if (coil != null)
                {
                    var field = typeof(RewindCoil).GetField("beadCharge", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    field?.SetValue(coil, 0f);
                    int before = coil.Beads;
                    Vector3 at = fall.PointAt(AlongAtHeight(fall, -24f));
                    coil.transform.position = at;
                    if (coil.TryGetComponent(out Rigidbody r)) { r.position = at; }
                    subject = coil;
                    subjectAge = before;
                }
                wait(0.6);
                step++;
                break;
            }
            case 7:
            {
                if (subject is RewindCoil coil) log($"rewind coil beads: {subjectAge:0} -> {coil.Beads}");
                // The player alone in the fall is thrown out.
                Vector3 axis = fall.PointAt(AlongAtHeight(fall, -26f));
                Place(body, controller, axis, axis + Vector3.forward * 5f);
                t0 = Time.time;
                wait(0.8);
                step++;
                break;
            }
            case 8:
            {
                float d = fall.Nearest(body.worldCenterOfMass, out float along, out _);
                log($"player in the fall alone: knocked out {ReverseWaterfall.LastShove >= t0}, now {d:0.0} m from its axis (radius {fall.RadiusAt(along):0.0}), y {body.position.y:0.0}");
                // The pool.
                Place(body, controller, water.Pool.Centre + Vector3.up * 0.2f, water.Pool.Centre + Vector3.forward * 5f);
                wait(1.0);
                step++;
                break;
            }
            case 9:
            {
                log($"cave pool: swimming {GravityWell.PlayerWell == water.Pool}, y {body.position.y:0.0} (pool surface about {water.Pool.Centre.y:0.0})");
                Shot(cam, "10_in_the_cave_pool");
                // A fire bubble dipped into blob 4 boils it smaller.
                target = water.Blobs[3];
                var fire = Object.FindFirstObjectByType<FireBubble>();
                if (fire != null)
                {
                    subject = fire;
                    subjectAge = target.fill;
                    fire.SetHeat(Mathf.Max(fire.Heat, 30f));
                    fire.transform.position = target.Centre;
                    if (fire.TryGetComponent(out Rigidbody r)) { r.position = target.Centre; }
                }
                else subject = null;
                Place(body, controller, new Vector3(-112f, 12f, 150f), target.Centre);
                t0 = Time.time;
                step++;
                break;
            }
            case 10:
                if (subject is FireBubble dipped && Time.time - t0 < 2f)
                {
                    // Held in the water, as if dipped in by hand.
                    dipped.transform.position = target.Centre;
                    if (dipped.TryGetComponent(out Rigidbody hr)) { hr.position = target.Centre; if (!hr.isKinematic) hr.linearVelocity = Vector3.zero; }
                    break;
                }
                if (subject is FireBubble f) log($"fire bubble in blob 4: fill {subjectAge:0.00} -> {target.fill:0.00}, fire heat now {f.Heat:0.0}");
                else log("fire bubble: none in the scene");
                // Rough frame time beside the fall (batch, so only a hint).
                Place(body, controller, new Vector3(-109.5f, -31.2f, 163.5f), fall.PointAt(30f));
                frameSum = 0; frames = 0; t0 = Time.realtimeSinceStartup;
                step++;
                break;
            case 11:
                frameSum += Time.unscaledDeltaTime; frames++;
                if (Time.realtimeSinceStartup - t0 < 5f) break;
                log($"frame time beside the fall (batch mode, Intel GPU): {frameSum / Mathf.Max(1, frames) * 1000.0:0.0} ms over {frames} frames; drops {Object.FindFirstObjectByType<WaterDrops>()?.Count}; ledges grown {fall.LedgeGrowth:P0}");
                Shot(cam, "11_from_crack_floor");
                finish("test done");
                step++;
                break;
        }
    }

    private static string Describe(BubbleFlower[] flowers)
    {
        string s = "";
        foreach (var f in flowers) s += f != null ? f.transform.position + " " : "missing ";
        return s;
    }

    private static TrappingBubble MakeBubble(WaterTerrain water, Vector3 at)
    {
        foreach (BubbleFlower f in water.Flowers)
        {
            if (f == null) continue;
            if (!f.EmitGroundBubble() || f.LastShot == null) continue;
            TrappingBubble b = f.LastShot;
            b.transform.position = at;
            if (b.TryGetComponent(out Rigidbody r)) r.position = at;
            return b;
        }
        return null;
    }

    private static float AlongAtHeight(ReverseWaterfall fall, float y)
    {
        for (float s = 0f; s <= fall.Length; s += 0.25f)
            if (fall.PointAt(s).y >= y) return s;
        return fall.Length * 0.5f;
    }

    // An ordinary creature with a lifespan remembered from the start, not a bubble, not structural.
    private static Creature PickCreature(WaterTerrain water)
    {
        Creature best = null;
        foreach (Creature c in Object.FindObjectsByType<Creature>(FindObjectsSortMode.None))
        {
            if (c == null || c.IsDead || c.Invulnerable || c is LeashBubble || c is BubbleFlower || c is RewindCoil || c.IsCarried) continue;
            if (ReverseWaterfall.FullAgeOf(c) < 10f) continue;
            if (!c.TryGetComponent(out Rigidbody r) || r.isKinematic) continue;
            if (best == null || c.AgeRate > best.AgeRate) best = c;
        }
        return best;
    }

    private static Vector3 Ground(Vector3 spot, ProceduralWorld world) =>
        Physics.Raycast(new Vector3(spot.x, 70f, spot.z), Vector3.down, out RaycastHit hit, 160f, 1 << world.TerrainLayer) ? hit.point : new Vector3(spot.x, 10f, spot.z);

    private static void Place(Rigidbody body, SmoothFirstPersonController controller, Vector3 at, Vector3 lookAt)
    {
        body.position = at;
        body.transform.position = at;
        if (!body.isKinematic) body.linearVelocity = Vector3.zero;
        Vector3 d = lookAt - at;
        controller.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg);
    }

    private static void Shot(Camera cam, string name)
    {
        Directory.CreateDirectory(Folder);
        const int W = 1600, H = 900;
        var rt = new RenderTexture(W, H, 24);
        var old = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = old;
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        RenderTexture.active = null;
        File.WriteAllBytes(Folder + "/" + name + ".png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        write?.Invoke("screenshot " + Folder + "/" + name + ".png");
    }

    private static void ShotFrom(Camera cam, Vector3 from, Vector3 at, string name)
    {
        var look = new GameObject("Water check camera").AddComponent<Camera>();
        look.CopyFrom(cam);
        look.transform.position = from;
        look.transform.LookAt(at);
        Shot(look, name);
        Object.DestroyImmediate(look.gameObject);
    }
}
