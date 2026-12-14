using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The way out of the underground tutorial (Daniel, 2026-12-10): near the top of the exit ramp the game takes the
/// controls, walks the player up the tunnel, and fades the sound down to the tutorial choir.
///   - Started by TutorialMusicRoute when the player reaches the top stretch of the ramp; added at run time, nothing
///     of it is in a scene.
///   - The walk follows the tunnel's centre line (the last points of "exit_tunnel" in TutorialHollow.layer.json, in
///     tutorial metres, so it works wherever the tutorial group stands in Scene_World).
///   - Under the white the player is put just outside the tunnel mouth if the walk has not got there, so the white
///     always clears on the open world.
///   - In Scene_World a meteor comes down as the white clears and breaks up over the regions (TutorialMeteor): the
///     game keeps the controls a little longer, stands the player still and turns the view to it.
/// The white keeps its timing from the next bar, where intro_end takes over from the choir (2026-12-13). At the last
/// meteor landing the world mix fades in. Without a meteor that handoff happens when the controls return.
/// </summary>
public sealed class TutorialExitSequence : MonoBehaviour
{
    [Tooltip("Centre line of the last stretch of the exit tunnel and a point outside its mouth, in tutorial metres.")]
    public Vector3[] path =
    {
        new Vector3(-66f, 19.3f, -51f), new Vector3(-60f, 24.3f, -39f), new Vector3(-54f, 34f, -17f), new Vector3(-51.9f, 34f, -9.3f),
    };
    [Tooltip("Where the tunnel floor meets the surface, as metres along the path's third stretch from its start.")]
    public float mouthAlong = 19f;
    [Tooltip("Walking pace while the game has the controls (the player's own walk is 7).")]
    [Min(0.5f)] public float walkSpeed = 4f;
    [Tooltip("Seconds after the next-bar cue at which the screen is fully white.")]
    public float whiteAt = 1.9f;
    [Min(0.05f)] public float whiteIn = 0.45f;
    [Tooltip("Seconds the screen stays white.")]
    [Min(0f)] public float whiteHold = 0.55f;
    [Min(0.05f)] public float whiteOut = 1.3f;
    [Tooltip("Longest wait for the next-bar cue before the white comes anyway (a bar is 2.5 s).")]
    public float outroWait = 3.2f;
    [Tooltip("Seconds to fade the accompaniment and game sounds down as the exit walk starts.")]
    [Min(0f)] public float choirIsolationSeconds = 2.2f;
    [Tooltip("Seconds to fade out the choir and bring up the world mix at the last meteor landing.")]
    [Min(0f)] public float worldCrossfadeSeconds = 3f;
    [Tooltip("Scene_World only: a meteor comes down as the white clears and its pieces fall on the regions.")]
    public bool meteor = true;
    [Tooltip("The meteor is shown as a short film with its own camera and black bars. Off: seen from where the player stands.")]
    public bool meteorShots = true;
    [Tooltip("Seconds the game keeps the view on the meteor after it breaks up, before the controls come back.")]
    [Min(0f)] public float watchAfterSplit = 1.1f;

    [Header("Runtime State (Read Only)")]
    [SerializeField] private string state = "idle";
    [SerializeField] private float white;

    private Transform frame;
    private SmoothFirstPersonController controller;
    private TutorialMusic music;
    private bool choirMix;
    private Func<Rigidbody, bool> step;
    private bool steering;
    private float lookYaw, lookPitch;
    private Image cover;
    private TutorialMeteor falling;

    /// <summary>"idle", "walking", "white", "clearing", "meteor" or "done".</summary>
    public string State => state;
    public bool Running => state != "idle" && state != "done";

    /// <summary>Starts the sequence. <paramref name="tutorialFrame"/> is the tutorial's origin (TutorialMusicRoute's transform).</summary>
    public static TutorialExitSequence Begin(Transform tutorialFrame, SmoothFirstPersonController player, TutorialMusic tutorialMusic)
    {
        if (tutorialFrame == null || player == null) return null;
        var sequence = tutorialFrame.gameObject.GetComponent<TutorialExitSequence>();
        if (sequence == null) sequence = tutorialFrame.gameObject.AddComponent<TutorialExitSequence>();
        if (sequence.Running) return sequence;
        sequence.frame = tutorialFrame;
        sequence.controller = player;
        sequence.music = tutorialMusic;
        sequence.StartCoroutine(sequence.Run());
        return sequence;
    }

    private IEnumerator Run()
    {
        state = "walking";
        Debug.Log("[Tutorial] Exit sequence: the game takes the controls on the exit ramp.", this);
        // Let go of any wall first: climbing hands would hold the player back.
        var climber = FindFirstObjectByType<HandClimber>();
        if (climber != null && climber.IsClimbing) climber.StopForBubbleCapture();
        step = Walk;
        lookYaw = controller.LookYaw;
        lookPitch = controller.LookPitch;
        steering = true;
        choirMix = music != null && music.BeginExitMix(choirIsolationSeconds);
        if (!choirMix && music != null) music.Finish(true);

        // Walk until the next bar (or the fallback outro starts), or give up waiting.
        float waited = 0f;
        while (music != null && music.Playing && MusicCueAt() < 0f && waited < outroWait)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        float start = MusicCueAt();
        if (start < 0f)
        {
            Debug.LogWarning("[Tutorial] Exit sequence: the music cue did not arrive; starting the white fade.", this);
            start = Time.unscaledTime - Mathf.Max(0f, whiteAt - whiteIn);
        }

        // Keep the white fade on the same beat as the previous outro.
        float fullAt = start + whiteAt;
        while (Time.unscaledTime < fullAt)
        {
            SetWhite(Mathf.InverseLerp(fullAt - whiteIn, fullAt, Time.unscaledTime));
            yield return null;
        }
        SetWhite(1f);
        state = "white";
        PutOutside();
        float clearAt = Time.unscaledTime + whiteHold;
        while (Time.unscaledTime < clearAt) yield return null;

        // The white clears and the player has the controls again from halfway through.
        state = "clearing";
        // In the world a meteor is already coming down as the white clears; the game then keeps the controls
        // until just after it has broken up.
        if (meteor && SceneManager.GetActiveScene().name == "Scene_World" && controller != null)
            falling = TutorialMeteor.Begin(Eye(), controller.GroundLayers, meteorShots);
        float clearedAt = clearAt + whiteOut;
        while (Time.unscaledTime < clearedAt)
        {
            float t = Mathf.InverseLerp(clearAt, clearedAt, Time.unscaledTime);
            SetWhite(1f - t * t * (3f - 2f * t));
            if (t > 0.4f && falling == null)
            {
                Release();
                HandoffAudio();
            }
            yield return null;
        }
        SetWhite(0f);
        if (falling != null)
        {
            state = "meteor";
            float giveUp = Time.unscaledTime + 14f;
            while (falling != null && Time.unscaledTime < giveUp && !falling.ShotsDone)
            {
                if (falling.AllPiecesLanded) HandoffAudio();
                if (!falling.Shots && falling.Split && Time.unscaledTime >= falling.SplitAt + watchAfterSplit) Release();
                yield return null;
            }
            HandoffAudio();
            if (falling != null && falling.InShots)
            {
                // The cut back to the player's own eyes is hidden under a short white.
                for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime) { SetWhite(t / 0.2f); yield return null; }
                SetWhite(1f);
                falling.EndShots();
                yield return null;
                for (float t = 0f; t < 0.45f; t += Time.unscaledDeltaTime) { SetWhite(1f - t / 0.45f); yield return null; }
            }
        }
        Finish();
    }

    private float MusicCueAt()
    {
        if (music == null) return -1f;
        if (choirMix) return music.ExitCueStartedAt;
        return music.InOutro ? music.OutroStartedAt : -1f;
    }

    private void HandoffAudio()
    {
        if (!choirMix) return;
        choirMix = false;
        if (music != null) music.EndExitMix(worldCrossfadeSeconds);
    }

    private void Finish()
    {
        HandoffAudio();
        Release();
        if (falling != null) falling.EndShots();
        falling = null;
        SetWhite(0f);
        if (cover != null) { Destroy(cover.transform.parent.gameObject); cover = null; }
        state = "done";
        Debug.Log("[Tutorial] Exit sequence: done, the player has the controls.", this);
    }

    private void OnDisable()
    {
        if (!Running) return;
        StopAllCoroutines();
        Finish();
    }

    private void Release()
    {
        steering = false;
        if (controller != null && step != null) controller.ReleaseExternalMotion(step);
    }

    private void Update()
    {
        // The controls are taken through the controller's own hook for outside movement. Something else may hold
        // it for a moment (a jelly's dash): ask again until it is free.
        if (steering && controller != null && controller.ExternalMotion != step) controller.TryClaimExternalMotion(step);
    }

    private void LateUpdate()
    {
        if (!steering || controller == null || frame == null) return;
        if (falling != null)
        {
            // Watching the meteor: the view follows it down the sky.
            Vector3 to = falling.Focus - Eye();
            if (to.sqrMagnitude > 1f)
            {
                float swing = 110f * Time.deltaTime;
                lookYaw = Mathf.MoveTowardsAngle(lookYaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, swing);
                float up = Mathf.Asin(Mathf.Clamp(to.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                lookPitch = Mathf.MoveTowards(lookPitch, -Mathf.Clamp(up, -20f, 75f), swing);
                controller.SetLook(lookYaw, lookPitch);
            }
            return;
        }
        // Turn the view along the tunnel. The view is kept here and written every frame, so the mouse does
        // nothing while the game steers.
        Vector3 ahead = frame.TransformDirection(Heading(frame.InverseTransformPoint(controller.transform.position), out float rise));
        float turn = 140f * Time.deltaTime;
        lookYaw = Mathf.MoveTowardsAngle(lookYaw, Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, turn);
        // Positive pitch looks down: a little up the ramp while it climbs.
        lookPitch = Mathf.MoveTowards(lookPitch, rise > 0.05f ? -12f : -4f, turn * 0.5f);
        controller.SetLook(lookYaw, lookPitch);
    }

    // One physics step of the walk: along the tunnel at walking pace. Climbing the ramp is given to the body while
    // it is on the ground (its own ray: the controller's ground check may not run while something else moves the
    // body); in the air gravity has it.
    private bool Walk(Rigidbody body)
    {
        if (!steering || frame == null) return false;
        if (falling != null)
        {
            // Watching the meteor: stand still, gravity keeps the body on the ground.
            body.linearVelocity = new Vector3(0f, Mathf.Min(body.linearVelocity.y, 0f), 0f);
            return true;
        }
        Vector3 flat = Heading(frame.InverseTransformPoint(body.position), out float rise);
        Vector3 velocity = frame.TransformDirection(flat) * walkSpeed;
        bool onGround = Physics.Raycast(body.position, Vector3.down, 1.6f, controller.GroundLayers, QueryTriggerInteraction.Ignore);
        velocity.y = onGround ? Mathf.Max(0f, rise * walkSpeed) : Mathf.Min(body.linearVelocity.y, 0f);
        body.linearVelocity = velocity;
        return true;
    }

    // Which way the tunnel goes at a point (tutorial metres): level heading towards a spot a little ahead on the
    // centre line, and the centre line's rise per metre walked there.
    private Vector3 Heading(Vector3 p, out float rise)
    {
        int best = 0;
        float bestT = 0f, bestDistance = float.MaxValue;
        for (int i = 0; i + 1 < path.Length; i++)
        {
            Vector3 a = Flat(path[i]), ab = Flat(path[i + 1]) - a;
            float t = Mathf.Clamp01(Vector3.Dot(Flat(p) - a, ab) / ab.sqrMagnitude);
            float d = (a + ab * t - Flat(p)).sqrMagnitude;
            if (d < bestDistance) { bestDistance = d; best = i; bestT = t; }
        }
        Vector3 from = path[best], to = path[best + 1];
        float length = Flat(to - from).magnitude;
        // Aim 3 m ahead on the line, into the next stretch if this one ends before that.
        float aimT = bestT + 3f / Mathf.Max(length, 0.01f);
        Vector3 aim = aimT <= 1f || best + 2 >= path.Length
            ? Vector3.LerpUnclamped(from, to, aimT)
            : Vector3.MoveTowards(to, path[best + 2], (aimT - 1f) * length);
        Vector3 heading = Flat(aim - p);
        if (heading.sqrMagnitude < 0.01f) heading = Flat(to - from);
        rise = (to.y - from.y) / Mathf.Max(length, 0.01f);
        return heading.normalized;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private Vector3 Eye()
    {
        // The player's own eyes, not the main camera: during the meteor's shots that is the film's camera.
        if (controller != null) return controller.transform.position + Vector3.up * 0.6f;
        Camera view = Camera.main;
        return view != null ? view.transform.position : transform.position;
    }

    // Under the white: if the walk has not reached the open air yet, put the player on the ground just outside the
    // tunnel mouth, looking the way the tunnel was going.
    private void PutOutside()
    {
        if (controller == null || controller.Body == null || frame == null || path.Length < 4) return;
        Rigidbody body = controller.Body;
        Vector3 local = frame.InverseTransformPoint(body.position);
        Vector3 a = Flat(path[1]), ab = Flat(path[2]) - a;
        float along = Vector3.Dot(Flat(local) - a, ab.normalized);
        bool outside = along >= mouthAlong + 1.5f;
        Vector3 forward = frame.TransformDirection(Flat(path[3] - path[2]).normalized);
        if (!outside)
        {
            Vector3 above = frame.TransformPoint(new Vector3(path[3].x, path[3].y + 8f, path[3].z));
            if (Physics.Raycast(above, Vector3.down, out RaycastHit ground, 24f, controller.GroundLayers, QueryTriggerInteraction.Ignore))
            {
                Vector3 at = ground.point + Vector3.up * 1.1f;
                body.position = at;
                body.transform.position = at;
                body.linearVelocity = forward * walkSpeed;
                controller.SnapCameraToEye();
                Debug.Log($"[Tutorial] Exit sequence: the player was put outside the tunnel mouth at {at}.", this);
            }
            else Debug.LogWarning("[Tutorial] Exit sequence: no ground found outside the tunnel mouth; the player stays where the walk got to.", this);
        }
        lookYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        lookPitch = -4f;
        controller.SetLook(lookYaw, lookPitch);
    }

    private void SetWhite(float amount)
    {
        white = Mathf.Clamp01(amount);
        if (cover == null)
        {
            if (white <= 0f) return;
            var canvasObject = new GameObject("Tutorial exit white (runtime)");
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            var imageObject = new GameObject("White");
            imageObject.transform.SetParent(canvasObject.transform, false);
            cover = imageObject.AddComponent<Image>();
            cover.raycastTarget = false;
            var rect = cover.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        cover.color = new Color(1f, 1f, 1f, white);
    }
}
