using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Test rig of the light sky-climb scene (Scene_SkyClimbTest, made by Editor/SkyClimbTestScene from Scene_World): the
/// climb's stones, creatures and water on a baked copy of the ground and the island, without the generated world.
/// Developer keys (not part of the game):
///   F1 Start, F2 Rest 1, F3 Rest 2, F4 Sink bowl, F5 Rest 3, F6 Spring, F7 Rest 4, F8 Rim c, F9 the waterway's foot
///   on the ground; F12 hides this list. Stop and start Play to close the waterway again.
/// Falling off the baked ground puts the player back at the last place jumped to.
/// The ground waterway's opening is not saved here (SpringWaterway.Persist = false), so every Play shows it opening.
/// SelfCheck rides the water stretch by itself and writes what happened to Report (Editor/SkyClimbTestScene "play").
/// </summary>
public sealed class SkyClimbTestRig : MonoBehaviour
{
    public static SkyClimbTestRig Instance { get; private set; }

    public bool showKeys = true;
    [Tooltip("Below this height the player is put back at the last place jumped to.")]
    public float fallLimit = -25f;

    /// <summary>Set when SelfCheck has finished.</summary>
    public string Report { get; private set; }
    public bool Checking { get; private set; }

    private const string Prefix = "Sky Climb — ";
    private static readonly (Key key, string label, string stone, Vector3 offset)[] Stops =
    {
        (Key.F1, "Start", "Start", Vector3.zero), (Key.F2, "Rest 1", "Rest 1", Vector3.zero), (Key.F3, "Rest 2", "Rest 2", Vector3.zero),
        (Key.F4, "Sink bowl", "Sink bowl", Vector3.zero), (Key.F5, "Rest 3", "Rest 3", Vector3.zero),
        // Off the middle: the pool with the Sky Fall is there.
        (Key.F6, "Spring", "Spring", new Vector3(-1.7f, 0f, -2f)), (Key.F7, "Rest 4", "Rest 4", Vector3.zero), (Key.F8, "Rim c", "Rim c", Vector3.zero),
    };

    private SmoothFirstPersonController player;
    private Rigidbody body;
    private Vector3 last;
    private readonly List<string> errors = new List<string>();

    private void Awake()
    {
        Instance = this;
        SpringWaterway.Persist = false;
        Application.logMessageReceived += OnLog;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Application.logMessageReceived -= OnLog;
    }

    private void OnLog(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        string line = message.Length > 160 ? message.Substring(0, 160) : message;
        if (errors.Count < 8 && !errors.Contains(line)) errors.Add(line);
    }

    private bool FindPlayer()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<SmoothFirstPersonController>();
            body = player != null ? player.GetComponent<Rigidbody>() : null;
            if (body != null) last = body.position;
        }
        return body != null;
    }

    private void Update()
    {
        if (!FindPlayer()) return;
        if (body.position.y < fallLimit) Put(last);
        Keyboard k = Keyboard.current;
        if (k == null || Checking) return;
        foreach (var stop in Stops)
            if (k[stop.key].wasPressedThisFrame && StoneTop(stop.stone, out Vector3 top)) Put(top + stop.offset + Vector3.up * 1.3f);
        if (k[Key.F9].wasPressedThisFrame && SpringWaterway.Instance != null)
        {
            Vector2 f = SpringWaterway.Instance.foot;
            // Beside the foot, not in the pool.
            if (Physics.Raycast(new Vector3(f.x - 6f, 45f, f.y - 2f), Vector3.down, out RaycastHit hit, 120f, 1 << 7, QueryTriggerInteraction.Ignore)) Put(hit.point + Vector3.up * 1.3f);
        }
        if (k[Key.F12].wasPressedThisFrame) showKeys = !showKeys;
    }

    private static bool StoneTop(string stone, out Vector3 top)
    {
        GameObject go = GameObject.Find(Prefix + stone);
        top = go != null ? go.transform.position : default;   // a stone's position is the middle of its top
        return go != null;
    }

    /// <summary>Puts the player's feet-or-centre at a place, still, out of any water.</summary>
    public void Put(Vector3 at)
    {
        if (!FindPlayer()) return;
        if (GravityWell.PlayerWell != null) GravityWell.PlayerWell.ReleasePlayer(false);
        last = at;
        body.linearVelocity = Vector3.zero;
        body.position = at;
        player.transform.position = at;
    }

    // Puts the body's centre of mass exactly at a point (to step into a stream or a pool).
    private void PutCentre(Vector3 at)
    {
        Vector3 offset = body.worldCenterOfMass - body.position;
        Put(at - offset);
    }

    private void OnGUI()
    {
        if (!showKeys) return;
        var lines = new List<string> { "Sky climb test (F12 hides)" };
        string row = "";
        foreach (var stop in Stops) row += stop.key + " " + stop.label + "   ";
        lines.Add(row);
        lines.Add("F9 waterway foot");
#if UNITY_EDITOR
        lines.Add(SkyClimbHotkeys.Legend);
#endif
        SpringWaterway way = SpringWaterway.Instance;
        lines.Add("waterway " + (way == null ? "missing" : way.Open ? (way.Rising != null ? "open" : "pouring") : "closed")
            + "   lift " + (FallLift.Current != null ? "on" : "-") + "   ride " + (WaterRide.Current != null ? "on" : "-"));
        GUI.color = new Color(1f, 1f, 1f, 0.8f);
        GUI.Label(new Rect(12f, 10f, 900f, 110f), string.Join("\n", lines));
    }

    // ---------------- Self check ----------------

    public void BeginSelfCheck()
    {
        if (!Checking && Report == null) StartCoroutine(SelfCheck());
    }

    private IEnumerator Until(System.Func<bool> done, float seconds)
    {
        float end = Time.time + seconds;
        while (!done() && Time.time < end) yield return null;
    }

    private string Where(string stone)
    {
        Vector3 p = body.position;
        if (!StoneTop(stone, out Vector3 top)) return "at " + p.ToString("0.0") + " (no stone " + stone + ")";
        float flat = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(top.x, top.z));
        bool ground = Physics.Raycast(body.worldCenterOfMass, Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore);
        return "at " + p.ToString("0.0") + ", " + flat.ToString("0.0") + " m from the middle of " + stone + ", " + (p.y - top.y).ToString("0.0")
            + " m above its top, standing on " + (ground ? hit.collider.name : "nothing");
    }

    // Steps into a stream at its head and lets it carry the player; logs how fast and where they end up.
    private IEnumerator Ride(string what, string objectName, string stone, List<string> log)
    {
        GameObject go = GameObject.Find(objectName);
        WaterBody stream = go != null ? go.GetComponent<WaterBody>() : null;
        if (stream == null || stream.Stream == null) { log.Add("!! no " + what); yield break; }
        PutCentre(stream.Stream.PointAt(0.05f));
        yield return Until(() => WaterRide.Current != null, 3f);
        bool on = WaterRide.Current != null;
        float t0 = Time.time, fastest = 0f;
        while (WaterRide.Current != null && Time.time - t0 < 25f) { fastest = Mathf.Max(fastest, body.linearVelocity.magnitude); yield return null; }
        float rode = Time.time - t0;
        yield return new WaitForSeconds(1.5f);
        log.Add((on ? what + ": rode " + rode.ToString("0.0") + " s, up to " + fastest.ToString("0.0") + " m/s, " : "!! " + what + ": not taken, ") + Where(stone));
    }

    private IEnumerator SelfCheck()
    {
        Checking = true;
        var log = new List<string>();
        yield return Until(FindPlayer, 10f);
        if (!FindPlayer()) { Report = "FAILED no player in the scene"; Checking = false; yield break; }
        yield return new WaitForSeconds(2f);
        log.Add("player starts " + Where("Start"));

        // 1. The Sky Fall.
        yield return Until(() => RegionWater.Instance != null && RegionWater.Instance.Fall != null, 6f);
        RegionWater region = RegionWater.Instance;
        log.Add(region == null ? "!! no RegionWater" : "region water: " + string.Join(" | ", region.Notes));

        // 2. The sink stream, the first water of the climb: carried from Rest 2 into the bowl; arriving opens the waterway.
        SpringWaterway way = SpringWaterway.Instance;
        yield return new WaitForSeconds(1.5f);   // streams settle off the rock about 1 s after they appear
        log.Add("waterway open before the first water: " + (way != null && way.Open));
        yield return Ride("sink stream", "Sink stream (Rest 2 to the Sink bowl)", "Sink bowl", log);
        log[log.Count - 1] += "; waterway open " + (way != null && way.Open);
        Shot("test_sink_stream", new Vector3(-41f, 45f, -19f), new Vector3(-29f, 38.5f, -2f));   // from the south-west, side on

        // 3. The waterway pours.
        if (way == null) log.Add("!! no SpringWaterway in the scene");
        else
        {
            if (!way.Open) way.OpenNow();
            yield return Until(() => way.Rising != null && way.Rising.Stream != null, 30f);
            yield return new WaitForSeconds(2.5f);
            log.Add("waterway: falling " + (way.Falling != null && way.Falling.Stream != null) + ", rising " + (way.Rising != null && way.Rising.Stream != null) + ", " + way.Note);
            Shot("test_waterway_from_ground", new Vector3(way.foot.x + 14f, 12f, way.foot.y - 22f), way.transform.position + new Vector3(0f, -12f, 0f));
            Shot("test_waterway_from_bowl", way.transform.position + new Vector3(-7f, 4f, -3f), new Vector3(way.foot.x, 10f, way.foot.y));
        }

        // 4. Up the Sky Fall from the Spring's pool: tossed onto Rest 4.
        if (region != null && region.Fall != null)
        {
            PutCentre(RegionWater.FallSpring + Vector3.up * 0.6f);
            float before = FallLift.LastSetDown, lift = FallLift.LastLift;
            yield return Until(() => FallLift.LastLift > lift, 5f);
            bool on = FallLift.LastLift > lift;
            yield return Until(() => FallLift.LastSetDown > before || (on && FallLift.Current == null), 40f);
            bool tossed = FallLift.LastSetDown > before;
            yield return new WaitForSeconds(2.5f);
            log.Add((on ? "sky fall: lifted, " : "!! sky fall: not taken, ") + (tossed ? "tossed, " : "!! not tossed, ") + Where("Rest 4"));
            Shot("test_sky_fall_rest4", new Vector3(-86f, 72f, 30f), new Vector3(-62f, 72f, 42f));
        }

        // 5. Down the falling strand, then up the rising one.
        if (way != null && way.Falling != null && way.Falling.Stream != null && way.Rising != null)
        {
            PutCentre(way.Falling.Stream.PointAt(0.03f));
            yield return Until(() => WaterRide.Current != null, 3f);
            bool on = WaterRide.Current != null;
            float t0 = Time.time;
            yield return Until(() => WaterRide.Current == null, 40f);
            float rode = Time.time - t0;
            yield return new WaitForSeconds(1.5f);
            bool ground = Physics.Raycast(body.worldCenterOfMass, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore);
            log.Add((on ? "falling strand: rode " + rode.ToString("0.0") + " s, " : "!! falling strand: not taken, ") + "at " + body.position.ToString("0.0")
                + ", standing on " + (ground ? hit.collider.name : "nothing") + ", " + Vector3.Distance(body.position, way.FootPool.transform.position).ToString("0.0") + " m from the foot pool");

            PutCentre(way.FootPool.transform.position + Vector3.up * 0.3f);
            float before = FallLift.LastSetDown, lift = FallLift.LastLift;
            yield return Until(() => FallLift.LastLift > lift, 5f);
            on = FallLift.LastLift > lift;
            yield return Until(() => FallLift.LastSetDown > before || (on && FallLift.Current == null), 50f);
            bool tossed = FallLift.LastSetDown > before;
            yield return new WaitForSeconds(2.5f);
            log.Add((on ? "rising strand: lifted, " : "!! rising strand: not taken, ") + (tossed ? "tossed, " : "!! not tossed, ") + Where("Sink bowl")
                + "; on a stream again " + (WaterRide.Current != null));
        }

        // 6. The slide from Rest 3 to the Spring.
        if (FallLift.Current != null || WaterRide.Current != null) yield return new WaitForSeconds(1f);
        yield return Ride("slide", "Water slide (Rest 3 to the Spring)", "Spring", log);

        // 7. The coil on Start: its thread has no longest length, so carrying the mark 45 m away must not rewind.
        if (FallLift.Current != null || WaterRide.Current != null || GravityWell.PlayerWell != null) yield return new WaitForSeconds(1.5f);
        if (StoneTop("Start", out Vector3 start))
        {
            Put(start + Vector3.up * 1.3f);
            yield return new WaitForSeconds(1f);
            RewindCoil coil = FindObjectsByType<RewindCoil>(FindObjectsSortMode.None)
                .OrderBy(c => Vector3.Distance(c.transform.position, start)).FirstOrDefault();
            if (coil == null) log.Add("!! no coil");
            else
            {
                coil.ReceiveInteraction(new CreatureInteraction(player.gameObject, coil.transform.position, Vector3.forward));
                bool tied = coil.TiedToPlayer;
                bool byItself = false;
                // 5 m a frame: under the coil's respawn jump (12 m), which would drop the thread.
                for (int i = 0; i < 9; i++)
                {
                    body.linearVelocity = Vector3.zero;
                    body.position += Vector3.up * 5f;
                    player.transform.position = body.position;
                    yield return null;
                    byItself |= coil.Rewinding;
                }
                float until = Time.time + 0.6f;
                while (Time.time < until) { byItself |= coil.Rewinding; yield return null; }
                float length = coil.ThreadLength;
                bool still = coil.Recording;
                bool began = coil.Rewind();
                yield return Until(() => !coil.Rewinding, 8f);
                yield return new WaitForSeconds(0.3f);
                log.Add((tied && still && !byItself && began ? "coil: " : "!! coil: ") + "tied " + tied + ", thread " + length.ToString("0") + " m, rewound by itself " + byItself
                    + ", still marked " + still + ", own rewind began " + began + ", then " + Where("Start"));
            }
        }

        // 8. A carried coil that is put down gives up its mark.
        yield return new WaitForSeconds(0.8f);
        RewindCoil held = FindObjectsByType<RewindCoil>(FindObjectsSortMode.None)
            .OrderBy(c => Vector3.Distance(c.transform.position, body.position)).FirstOrDefault();
        var carrier = FindFirstObjectByType<PlayerCreatureCarrier>();
        var begin = typeof(PlayerCreatureCarrier).GetMethod("BeginCarry", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (held == null || carrier == null || begin == null) log.Add("!! coil drop: no coil, carrier or BeginCarry");
        else
        {
            begin.Invoke(carrier, new object[] { held });
            yield return new WaitForSeconds(0.8f);
            bool carried = held.IsCarried;
            held.ReceiveInteraction(new CreatureInteraction(player.gameObject, held.transform.position, Vector3.forward));
            yield return new WaitForSeconds(0.6f);
            bool marked = held.Recording;
            carrier.Release();
            yield return new WaitForSeconds(0.6f);
            log.Add((carried && marked && !held.Recording ? "coil drop: " : "!! coil drop: ") + "carried " + carried + ", marked while held " + marked
                + ", still marked after putting it down " + held.Recording);
        }

#if UNITY_EDITOR
        // 9. The Alt+1..5 places exist.
        var reached = new List<string>();
        foreach (string stone in new[] { "Rest 1", "Rest 2", "Rest 3", "Rest 4", "Rim g" })
        {
            bool went = SkyClimbHotkeys.Go(stone);
            yield return new WaitForSeconds(0.7f);
            reached.Add(stone + (went ? " " + Where(stone).Split(new[] { "standing on " }, System.StringSplitOptions.None).Last() : " MISSING"));
        }
        log.Add("hotkey places stand on: " + string.Join(" | ", reached));
#endif

        log.Add(errors.Count == 0 ? "no errors logged" : "errors logged: " + string.Join(" || ", errors));
        Report = string.Join("\n", log);
        Checking = false;
    }

    // A still from a place (review shots of the water, which only exists in Play). Editor only.
    private static void Shot(string name, Vector3 from, Vector3 look)
    {
#if UNITY_EDITOR
        Camera main = Camera.main;
        var go = new GameObject("sky climb test camera");
        var cam = go.AddComponent<Camera>();
        if (main != null) cam.CopyFrom(main);
        cam.transform.position = from;
        cam.transform.LookAt(look);
        cam.fieldOfView = 64f; cam.farClipPlane = 1200f;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
        System.IO.Directory.CreateDirectory("ArtCaptures/SkyClimb");
        System.IO.File.WriteAllBytes("ArtCaptures/SkyClimb/" + name + ".png", image.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Destroy(rt); Destroy(image); Destroy(go);
#endif
    }
}
