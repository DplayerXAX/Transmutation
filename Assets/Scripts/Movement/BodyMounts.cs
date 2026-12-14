using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player's inventory: four slots, like a hotbar. The selected slot is the hand.
///
/// - Right click picks a creature up as before: it goes into the selected slot (which must be empty, as the hand is).
/// - The mouse wheel or number keys 1–4 select another slot: whatever the hand holds is put away on the body (each slot has its own
///   body part), and the creature of the newly selected slot comes into the hand.
/// - Putting down or throwing (right click) empties the selected slot.
/// - CreatureHotbarHUD draws four dots along the bottom of the screen (hollow = empty, solid = holding) and an
///   arrow over the selected one. No text.
///
/// Creatures put away stay alive on their body part (StowedCreature) and share heat with their neighbours.
///
/// Special body parts (Special Mounts, e.g. "Feet", "Head"): a creature whose SpecialMount names one goes there when put away,
/// instead of its slot's usual part, while it keeps its slot. One creature per special part; a second copy goes to its
/// slot's usual part and moves over once the special part is free.
///
/// Tool slot: one extra slot after the four (SetTool), for a special thing that can never be dropped (the conductor
/// baton). The wheel or key 5 reaches it once a tool is set; selecting it puts the hand's creature away and
/// brings the tool out, leaving it hides the tool again. The HUD draws it as a diamond.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(1010)] // After PlayerCreatureCarrier.
public sealed class BodyMounts : MonoBehaviour
{
    [System.Serializable]
    public struct Mount
    {
        public string name;
        [Tooltip("Where its middle sits, from the eye in the body's heading (right, up, forward).")]
        public Vector3 offset;
        [Tooltip("Largest size a creature is shrunk to here (metres).")]
        [Min(0.05f)] public float size;
        [Tooltip("How quickly it swings round after the body turns (lower = more delay).")]
        [Min(0.5f)] public float swingRate;
        [Tooltip("Tilt of the creature on this part (degrees).")]
        public Vector3 tilt;
        [Tooltip("Offset measured from the bottom of the player's body (the soles) instead of the eye, so it stays at the feet when crouching.")]
        public bool fromFeet;
        [Tooltip("Always face the body's heading here, instead of keeping the way it faced when put away.")]
        public bool faceForward;
        [Tooltip("Never hidden for blocking the view: shown even high in the screen (the Cave Parachute over the head).")]
        public bool alwaysVisible;
        [Tooltip("Placed in the view's frame (pitch included), not the body's: it stays at the same spot on screen however far " +
                 "the player looks up or down. Off for every default part.")]
        public bool viewLocked;
    }

    [Tooltip("One body part per slot, in the order of the dots on screen (left to right).")]
    [SerializeField] private Mount[] mounts =
    {
        // Low on the body and out to the sides, so nothing hangs in front of the eyes: hips at the sides, the belly
        // low and small, the back behind the shoulders.
        new Mount { name = "Left hip", offset = new Vector3(-0.3f, -0.9f, 0.02f), size = 0.24f, swingRate = 8f, tilt = new Vector3(0f, 0f, 12f) },
        new Mount { name = "Belly", offset = new Vector3(0f, -0.82f, 0.2f), size = 0.2f, swingRate = 11f, tilt = new Vector3(-12f, 0f, 0f) },
        new Mount { name = "Back", offset = new Vector3(0f, -0.5f, -0.32f), size = 0.3f, swingRate = 6f, tilt = new Vector3(12f, 0f, 0f) },
        new Mount { name = "Right hip", offset = new Vector3(0.3f, -0.9f, 0.02f), size = 0.24f, swingRate = 9f, tilt = new Vector3(0f, 0f, -12f) },
    };

    [Tooltip("Body parts only some creatures use (Creature.SpecialMount names one). Not slots: the creature keeps its slot.")]
    [SerializeField] private Mount[] specialMounts = DefaultSpecialMounts();

    /// <summary>The special parts every scene has. A saved list missing one (saved before it existed) gets it at Awake.</summary>
    private static Mount[] DefaultSpecialMounts() => new[]
    {
        // Under the soles, facing forward: a Skate Gecko worn as a board.
        new Mount { name = "Feet", offset = new Vector3(0f, 0.06f, 0.05f), size = 0.95f, swingRate = 16f, fromFeet = true, faceForward = true },
        // A fixed spot above the head, a little forward (not tied to the view): a worn Cave Parachute floats there. The
        // player sees it by looking up, and its canopy and light show plainly while it slows a fall.
        new Mount { name = "Head", offset = new Vector3(0f, 0.62f, 0.18f), size = 0.16f, swingRate = 7f, alwaysVisible = true },
    };

    private void AddMissingSpecialMounts()
    {
        var list = new System.Collections.Generic.List<Mount>(specialMounts ?? new Mount[0]);
        foreach (Mount d in DefaultSpecialMounts())
        {
            int at = list.FindIndex(m => m.name == d.name);
            if (at < 0) { list.Add(d); continue; }
            // The first Head (2026-12-06) sat at the top edge of the view and followed it; owner feedback 2026-12-07:
            // it read as too close and as moving with the view. A saved copy of that one gets the fixed spot above the head.
            if (d.name == "Head" && list[at].viewLocked && list[at].offset == new Vector3(0f, 0.27f, 0.52f)) list[at] = d;
        }
        specialMounts = list.ToArray();
    }

    [Header("Wheel")]
    [Tooltip("Scroll needed for one step. The Input System reports about 1 per wheel notch on Windows (older versions " +
             "120), and a touchpad sends many small amounts, so a small threshold plus a short pause works for all.")]
    [Min(0.01f)] [SerializeField] private float wheelThreshold = 0.5f;
    [Tooltip("Shortest time between two steps, so one fast flick or a touchpad swipe does not skip several slots.")]
    [Min(0f)] [SerializeField] private float stepPause = 0.12f;
    [Tooltip("Scrolling down moves the arrow right. Off: scrolling up does.")]
    [SerializeField] private bool downMovesRight = true;

    [Header("Living On The Body")]
    [Tooltip("Parts closer than this (metres between their mount points) are neighbours and share heat.")]
    [Min(0f)] [SerializeField] private float neighbourDistance = 0.65f;
    [Tooltip("Share of the heat difference that flows between two neighbours each second.")]
    [Range(0f, 2f)] [SerializeField] private float heatShare = 0.25f;
    [Tooltip("Most heat per second that flows between two neighbours.")]
    [Min(0f)] [SerializeField] private float maxHeatFlow = 3f;
    [Tooltip("How far (metres per m/s of body speed) the creatures lag behind when the body moves, easing back at Inertia Rate.")]
    [Range(0f, 0.05f)] [SerializeField] private float inertia = 0.012f;
    [Min(0.5f)] [SerializeField] private float inertiaRate = 5f;
    [Tooltip("A creature on the body is hidden while it would show above this height of the screen (0 = bottom, " +
             "1 = top) or closer to the eye than Clear Distance, so it never covers the view. Looking down it shows.")]
    [Range(0f, 1f)] [SerializeField] private float clearAbove = 0.3f;
    [Min(0f)] [SerializeField] private float clearDistance = 0.35f;
    [Tooltip("Looking down more than this many degrees below level, everything on the body shows.")]
    [Range(0f, 90f)] [SerializeField] private float lookDownToSee = 40f;
    [Tooltip("While hand climbing, mounts are pulled this far back so they never touch the wall.")]
    [Min(0f)] [SerializeField] private float climbTuck = 0.2f;

    private StowedCreature[] stowed;   // per slot; the selected slot's creature is in the hand instead
    private Creature[] inHand;          // per slot: what the hand held while that slot was selected
    private int[] special;              // per slot: index into specialMounts its creature rides, or -1 for the usual part
    private Collider playerShape;
    private int selected;
    private float scrollAccumulated;
    private float nextStepAt;
    private PlayerCreatureCarrier carrier;
    private SmoothFirstPersonController controller;
    private HandClimber climber;
    private Rigidbody playerBody;
    private float tuck;
    private Vector3 sway;
    private Vector3 lastEye;

    public int SlotCount => mounts.Length + 1;
    /// <summary>The extra slot for a tool that is never dropped (after the four creature slots).</summary>
    public int ToolSlot => mounts.Length;
    public bool HasTool => tool != null;
    public Creature Tool => tool;
    private Creature tool;
    public int Selected => selected;
    /// <summary>True when slot i holds a creature (in the hand or on the body).</summary>
    public bool IsFilled(int i) => i == ToolSlot ? HasTool : i == selected ? HandCreature() != null : Ensure() && stowed[i] != null && stowed[i].Creature != null;
    /// <summary>The creature of slot i (in the hand or on the body), or null.</summary>
    public Creature SlotCreature(int i) => i == ToolSlot ? tool : i == selected ? HandCreature() : Ensure() ? stowed[i]?.Creature : null;
    /// <summary>Last time the selection changed or a slot filled / emptied, for the HUD's little pulse.</summary>
    public float LastChange { get; private set; } = -10f;

    private void Awake()
    {
        AddMissingSpecialMounts();
        Ensure();
        carrier = GetComponent<PlayerCreatureCarrier>();
        if (carrier == null) carrier = FindFirstObjectByType<PlayerCreatureCarrier>();
        controller = GetComponentInParent<SmoothFirstPersonController>();
        if (controller == null) controller = FindFirstObjectByType<SmoothFirstPersonController>();
        playerBody = controller != null ? controller.GetComponent<Rigidbody>() : null;
        playerShape = controller != null ? controller.GetComponent<Collider>() : null;
        climber = GetComponentInParent<HandClimber>();
        if (climber == null) climber = FindFirstObjectByType<HandClimber>();
        if (FindFirstObjectByType<CreatureHotbarHUD>() == null) gameObject.AddComponent<CreatureHotbarHUD>().Bind(this);
    }

    /// <summary>
    /// The slot arrays. Unity cannot keep them over a script reload in Play mode (StowedCreature is not serializable)
    /// and Awake does not run again, so they are made on first use. Creatures that were on the body at a reload
    /// stay where they are (still owned by the carrier) until picked up again.
    /// </summary>
    private bool Ensure()
    {
        if (stowed == null || stowed.Length != mounts.Length) stowed = new StowedCreature[mounts.Length];
        if (inHand == null || inHand.Length != mounts.Length) inHand = new Creature[mounts.Length];
        if (special == null || special.Length != mounts.Length)
        {
            special = new int[mounts.Length];
            for (int i = 0; i < special.Length; i++) special[i] = -1;
        }
        selected = Mathf.Clamp(selected, 0, HasTool ? ToolSlot : mounts.Length - 1);
        return true;
    }

    private Creature HandCreature() => carrier != null ? carrier.CarriedCreature : null;

    internal bool PickupBlocked => carrier && carrier.PickupBlocked;

    internal void EmptyForMerge()
    {
        Ensure();
        if (selected == ToolSlot && tool) tool.gameObject.SetActive(false);
        for (int i = 0; i < mounts.Length; i++) TakeAway(i);
        selected = 0;
        System.Array.Clear(inHand, 0, inHand.Length);
        scrollAccumulated = 0;
    }

    private void Update()
    {
        if (carrier == null || PickupBlocked) return;
        Ensure();
        Prune();
        FillSpecialMounts();
        SyncWorn();
        // The hand is the selected slot: note pickups, putdowns and throws.
        Creature hand = HandCreature();
        if (selected < mounts.Length && hand != inHand[selected]) { inHand[selected] = hand; LastChange = Time.time; }
        // The tool can never be lost: if anything took it out of the hand, it comes straight back.
        if (selected == ToolSlot && tool != null && hand == null && carrier.PendingCreature == null)
        {
            tool.gameObject.SetActive(true);
            if (!tool.IsCarried) carrier.TryCarryFromInteraction(tool);
        }

        Mouse mouse = Mouse.current;
        if (BoneAwakeningCutscene.Playing || RestSpotSystem.BlocksInteraction || MeditationController.BlocksPlayerInput || ThoughtJournal.IsOpen) { scrollAccumulated = 0f; return; }
        if (!Application.isFocused && !Application.isBatchMode) return;
        // Dragging with a held left click uses the wheel for distance (PlayerCreaturePetter).
        if (mouse != null && mouse.leftButton.isPressed) { scrollAccumulated = 0f; return; }
        if (TrySelectNumberedSlot(Keyboard.current))
        {
            scrollAccumulated = 0f;
            nextStepAt = Time.unscaledTime + stepPause;
            return;
        }
        if (mouse == null) return;
        scrollAccumulated += mouse.scroll.ReadValue().y;
        if (Time.unscaledTime < nextStepAt) { scrollAccumulated = 0f; return; }
        if (Mathf.Abs(scrollAccumulated) < wheelThreshold) return;
        nextStepAt = Time.unscaledTime + stepPause;
        int step = scrollAccumulated > 0f ? 1 : -1;
        if (downMovesRight) step = -step;
        scrollAccumulated = 0f;
        int count = HasTool ? mounts.Length + 1 : mounts.Length;
        Select((selected + step + count) % count);
    }

    private bool TrySelectNumberedSlot(Keyboard keyboard)
    {
        if (keyboard == null) return false;
        for (int i = 0; i < 5; i++)
        {
            if (!keyboard[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame &&
                !keyboard[(Key)((int)Key.Numpad1 + i)].wasPressedThisFrame) continue;
            // An absent tool slot must not clamp key 5 to the last creature slot.
            if (i < mounts.Length || (i == ToolSlot && HasTool)) Select(i);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Gives the player a tool for the extra slot (it can never be dropped). With select on, the tool slot becomes the
    /// hand at once (the hand's creature is put away on its body part as usual).
    /// </summary>
    public void SetTool(Creature item, bool select)
    {
        if (item == null || carrier == null) return;
        Ensure();
        tool = item;
        if (select && selected != ToolSlot) Select(ToolSlot);
        else if (selected != ToolSlot && carrier.CarriedCreature != item) item.gameObject.SetActive(false);
        LastChange = Time.time;
    }

    /// <summary>Makes slot i the hand. Public so tests can drive it.</summary>
    public bool Select(int index)
    {
        if (carrier == null || PickupBlocked) return false;
        Ensure();
        index = Mathf.Clamp(index, 0, HasTool ? ToolSlot : mounts.Length - 1);
        if (index == selected || carrier.PendingCreature != null || carrier.TentacleLockedForRide) return false;
        Creature hand = HandCreature();
        // A tentacle creature rides on the back with its own rig; it is never put away, so the slot stays.
        if (hand != null && carrier.CarriesTentacle) return false;

        if (selected == ToolSlot)
        {
            // The tool is not put on the body: it is simply put away (hidden) until its slot is picked again.
            if (hand != null) carrier.Release();
            if (tool != null) tool.gameObject.SetActive(false);
        }
        else
        {
            // Put away what the hand holds onto this slot's body part.
            if (hand != null)
            {
                carrier.Release();
                if (StowedCreature.CanStow(hand))
                {
                    special[selected] = FreeSpecialMount(hand);
                    Mount m = MountOf(selected);
                    stowed[selected] = new StowedCreature(hand, carrier, selected, m.size, BodyYaw());
                    if (m.faceForward) stowed[selected].FaceFrame();
                }
            }
            inHand[selected] = null;
        }
        selected = index;
        LastChange = Time.time;

        if (selected == ToolSlot)
        {
            if (tool != null)
            {
                tool.gameObject.SetActive(true);
                carrier.TryCarryFromInteraction(tool);
            }
            AudioManager.PostEvent("Play_PickUp", gameObject);
            return true;
        }

        // Take this slot's creature into the hand.
        StowedCreature next = stowed[selected];
        stowed[selected] = null;
        special[selected] = -1;
        if (next != null && next.Creature != null)
        {
            TakeOff(next);
            if (carrier.TryCarry(next.Creature, true)) inHand[selected] = next.Creature;
        }
        AudioManager.PostEvent("Play_PickUp", gameObject);
        return true;
    }

    /// <summary>
    /// Takes creature slot i's creature away from the player (a Thief Swift's snatch): out of the hand if it is the
    /// selected slot, otherwise off its body part, restored to full size. Never the tool slot. Null if empty.
    /// </summary>
    public Creature TakeAway(int i)
    {
        if (carrier == null || i < 0 || i >= mounts.Length) return null;
        Ensure();
        if (i == selected)
        {
            Creature hand = HandCreature();
            if (hand == null || carrier.CarriesTentacle) return null;
            carrier.Release();
            inHand[i] = null;
            LastChange = Time.time;
            return hand;
        }
        StowedCreature s = stowed[i];
        if (s == null || s.Creature == null) return null;
        stowed[i] = null;
        special[i] = -1;
        TakeOff(s);
        LastChange = Time.time;
        return s.Creature;
    }

    /// <summary>The body part slot i's creature rides: its special part, or the slot's usual one.</summary>
    private Mount MountOf(int i) => special[i] >= 0 && special[i] < specialMounts.Length ? specialMounts[special[i]] : mounts[i];

    /// <summary>Name of the body part slot i's creature is on now (a special part or the slot's usual one), or null when empty.</summary>
    public string MountNameOf(int i) =>
        Ensure() && i >= 0 && i < stowed.Length && stowed[i] != null && stowed[i].Creature != null ? MountOf(i).name : null;

    /// <summary>Name of the body part this stowed creature is on now, or null when it is not stowed here.</summary>
    public string MountNameOf(Creature creature)
    {
        if (creature == null || !Ensure()) return null;
        for (int i = 0; i < stowed.Length; i++)
            if (stowed[i] != null && stowed[i].Creature == creature) return MountOf(i).name;
        return null;
    }

    /// <summary>The special part this creature wants, if no other slot's creature is on it, else -1.</summary>
    private int FreeSpecialMount(Creature creature)
    {
        string want = creature != null ? creature.SpecialMount : null;
        if (string.IsNullOrEmpty(want)) return -1;
        for (int k = 0; k < specialMounts.Length; k++)
        {
            if (specialMounts[k].name != want) continue;
            for (int i = 0; i < stowed.Length; i++)
                if (special[i] == k && stowed[i] != null && stowed[i].Creature != null) return -1;
            return k;
        }
        return -1;
    }

    /// <summary>A copy waiting on its slot's usual part moves to its special part once that is free.</summary>
    private void FillSpecialMounts()
    {
        for (int i = 0; i < stowed.Length; i++)
        {
            if (stowed[i] == null || stowed[i].Creature == null || special[i] >= 0) continue;
            int k = FreeSpecialMount(stowed[i].Creature);
            if (k < 0) continue;
            special[i] = k;
            stowed[i].MoveTo(i, specialMounts[k].size, BodyYaw());
            if (specialMounts[k].faceForward) stowed[i].FaceFrame();
            LastChange = Time.time;
        }
    }

    /// <summary>A creature on body part i is worn once it is alive, still ours and has arrived there.</summary>
    private bool WornAt(int i) =>
        stowed[i] != null && stowed[i].Valid && stowed[i].Arrived && !stowed[i].Creature.IsDead;

    /// <summary>Fills list with the creatures worn on the body now (not the hand, not the tool).</summary>
    public void CollectWorn(List<Creature> list)
    {
        list.Clear();
        if (!Ensure() || !isActiveAndEnabled) return;
        for (int i = 0; i < stowed.Length; i++)
        {
            bool worn = WornAt(i);
            if (stowed[i] != null && stowed[i].Creature != null) stowed[i].Creature.SetWorn(worn ? this : null);
            if (worn) list.Add(stowed[i].Creature);
        }
    }

    /// <summary>Takes a creature off its body part: no longer worn, given back as it was.</summary>
    private void TakeOff(StowedCreature s)
    {
        if (s == null) return;
        if (s.Creature != null) s.Creature.SetWorn(null);
        s.Restore();
    }

    private void SyncWorn()
    {
        for (int i = 0; i < stowed.Length; i++)
            if (stowed[i] != null && stowed[i].Creature != null) stowed[i].Creature.SetWorn(WornAt(i) ? this : null);
    }

    private void Prune()
    {
        // Something that died or was taken by something else falls off the body.
        for (int i = 0; i < stowed.Length; i++)
        {
            if (stowed[i] == null || stowed[i].Valid) continue;
            TakeOff(stowed[i]);
            stowed[i] = null;
            special[i] = -1;
            LastChange = Time.time;
        }
    }

    private void ShareHeat(float deltaTime)
    {
        if (heatShare <= 0f || deltaTime <= 0f) return;
        float k = 1f - Mathf.Exp(-heatShare * deltaTime);
        for (int a = 0; a < stowed.Length; a++)
        for (int b = a + 1; b < stowed.Length; b++)
        {
            if (stowed[a] == null || stowed[b] == null) continue;
            Mount ma = MountOf(a), mb = MountOf(b);
            if (ma.fromFeet != mb.fromFeet || Vector3.Distance(ma.offset, mb.offset) > neighbourDistance) continue;
            HeatFlow.Share(stowed[a].Creature, stowed[b].Creature, k, maxHeatFlow * deltaTime);
        }
    }

    /// <summary>The camera's rotation without roll (yaw and pitch), for view-locked parts.</summary>
    private Quaternion ViewFrame(Quaternion fallback)
    {
        Camera cam = carrier != null ? carrier.CarryCamera : null;
        if (cam == null) return fallback;
        Vector3 f = cam.transform.forward;
        return Mathf.Abs(Vector3.Dot(f, Vector3.up)) < 0.999f ? Quaternion.LookRotation(f, Vector3.up) : fallback;
    }

    private Quaternion BodyYaw()
    {
        Camera cam = carrier != null ? carrier.CarryCamera : null;
        Vector3 forward = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up) : transform.forward;
        return forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward.normalized, Vector3.up) : Quaternion.identity;
    }

    // After the camera has moved, so the mounts never trail the view.
    private void LateUpdate()
    {
        Ensure();
        if (carrier == null || carrier.CarryCamera == null) return;
        float dt = Time.deltaTime;
        ShareHeat(dt);
        tuck = Mathf.MoveTowards(tuck, climber != null && climber.IsClimbing ? 1f : 0f, dt * 3f);
        Vector3 eye = carrier.CarryCamera.transform.position;
        Quaternion yaw = BodyYaw();
        // Inertia: moving leaves the creatures a little behind, then they ease back (never further than 8 cm).
        Vector3 velocity = playerBody != null ? playerBody.linearVelocity : (dt > 0f ? (eye - lastEye) / dt : Vector3.zero);
        lastEye = eye;
        Vector3 wantSway = Vector3.ClampMagnitude(Quaternion.Inverse(yaw) * -velocity * inertia, 0.08f);
        sway = Vector3.Lerp(sway, wantSway, 1f - Mathf.Exp(-inertiaRate * dt));
        for (int i = 0; i < stowed.Length; i++)
        {
            StowedCreature s = stowed[i];
            if (s == null || s.Creature == null) continue;
            Mount m = MountOf(i);
            Vector3 origin = eye;
            if (m.fromFeet && playerShape != null) origin = new Vector3(eye.x, playerShape.bounds.min.y, eye.z);
            Quaternion frame = m.viewLocked ? ViewFrame(yaw) : yaw;
            s.Ride(origin, frame, m.offset + Vector3.back * (climbTuck * tuck) + sway, Quaternion.Euler(m.tilt), m.swingRate, 0f, dt);
            s.SetHidden(!m.alwaysVisible && BlocksView(s));
        }
    }

    /// <summary>True when a creature on the body would sit in the middle of the view or right against the eye.</summary>
    private bool BlocksView(StowedCreature s)
    {
        Camera cam = carrier.CarryCamera;
        Vector3 to = s.Centre - cam.transform.position;
        if (to.magnitude - s.Radius < clearDistance) return true;
        // Looking well down at the body is looking at what it carries: then everything on it shows.
        if (Vector3.Angle(cam.transform.forward, Vector3.down) < 90f - lookDownToSee) return false;
        Vector3 vp = cam.WorldToViewportPoint(s.Centre);
        if (vp.z <= 0f) return false;                                      // behind the camera: not seen
        if (vp.x < -0.1f || vp.x > 1.1f || vp.y < -0.1f) return false;     // off screen
        // Its top edge in the view: hidden when that reaches above the low band of the screen.
        float top = cam.WorldToViewportPoint(s.Centre + cam.transform.up * s.Radius).y;
        return top > clearAbove + 0.25f;
    }

    private void OnDisable()
    {
        if (stowed == null) return;
        for (int i = 0; i < stowed.Length; i++)
        {
            TakeOff(stowed[i]);
            stowed[i] = null;
            if (special != null && i < special.Length) special[i] = -1;
        }
    }
}

/// <summary>
/// Heat moving between two creatures that touch: the warmer gives the colder part of the difference, at most
/// maxAmount (so a big fire next to a small fuzz warms it steadily instead of all at once).
/// </summary>
public static class HeatFlow
{
    public static void Share(Creature a, Creature b, float fraction, float maxAmount)
    {
        if (a == null || b == null || a.IsDead || b.IsDead) return;
        float flow = Mathf.Clamp((a.Heat - b.Heat) * 0.5f * Mathf.Clamp01(fraction), -maxAmount, maxAmount);
        if (Mathf.Abs(flow) < 1e-5f) return;
        if (flow > 0f) { a.SetHeat(a.Heat - flow); b.AddHeat(flow); }
        else { b.SetHeat(b.Heat + flow); a.AddHeat(-flow); }
    }
}
