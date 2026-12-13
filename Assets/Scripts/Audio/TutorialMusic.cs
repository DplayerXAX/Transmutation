using UnityEngine;

/// <summary>
/// Tutorial music, played through Wwise (Play_Tutorial). The stems intro_1..5 loop together and
/// each fades in when its tutorial step is unlocked (they stack up). Finish lets the current loop
/// end, plays the outro (intro_end, whole), then brings the game music back.
///
/// The outro is its own event (Play_Tutorial_Outro, 2026-12-09). The playlist would reach the outro by itself after
/// the loop, but the loop is endless and the Wwise Break action does not end it (tried in Play: nothing happened).
/// So Finish watches the loop's position and, in the last frame before it comes round, stops the stems and posts
/// the outro. The switch can only happen on a frame, so the outro comes in up to one frame early.
/// Finish(true) uses the next bar line of the loop.
/// The scripted walk uses BeginExitMix instead: it keeps the choir on the same loop and uses the next
/// bar only as a visual timing cue. EndExitMix hands over to world audio at the end of the cutscene.
/// Finish, the outro's start and its end each write one line to the console, so a play test shows what happened.
/// </summary>
public sealed class TutorialMusic : MonoBehaviour
{
    public static TutorialMusic Instance { get; private set; }

    [SerializeField] private string tutorialEvent = "Play_Tutorial";
    [Tooltip("Plays the outro segment alone. Posted where the stems' loop ends, after Finish.")]
    [SerializeField] private string outroEvent = "Play_Tutorial_Outro";
    [Tooltip("Game Parameters (0..100) that fade the stems in, one per tutorial step.")]
    [SerializeField] private string[] stemParameters = { "Tutorial_1", "Tutorial_2", "Tutorial_3", "Tutorial_4", "Tutorial_5" };
    [Tooltip("The isolated choir stem that continues through the exit cutscene.")]
    [SerializeField] private string exitChoirParameter = "Tutorial_5";
    [Tooltip("Main music event stopped during the tutorial and started again at the end. Empty = leave it.")]
    [SerializeField] private string mainMusicEvent = "PlayBGM";
    [SerializeField] private bool playOnStart;
    [Min(0f)] [SerializeField] private float fadeSeconds = 2f;
    [Tooltip("How fast the stems go quiet when the outro takes over (the outro carries their ring-out).")]
    [Range(0f, 0.5f)] [SerializeField] private float handOverSeconds = 0.06f;
    [Tooltip("Longest wait after Finish (one loop of the stems is 14.375 s, the outro intro_end 5.625 s). If the outro has not " +
             "ended by then, the tutorial music fades out and the game music starts anyway.")]
    [Min(1f)] [SerializeField] private float finishTimeout = 20f;
    [Tooltip("One bar of the stems in seconds (96 BPM, four beats). Finish(true) hands over on the next one.")]
    [Min(0.1f)] [SerializeField] private float barSeconds = 2.5f;

    [Header("Runtime State (Read Only)")]
    [SerializeField] private bool playing;
    [SerializeField] private bool finishing;
    [SerializeField] private bool outro;
    [SerializeField] private int unlocked;
    [Tooltip("Where the stems' loop is, in seconds (only followed after Finish).")]
    [SerializeField] private float loopPosition;

    private uint playingId;
    private float finishDeadline;
    private AkSegmentInfo segment;
    private int lastPosition;
    private int blindFrames;
    private bool onBar;
    private int barTarget;
    private bool exitMix;
    private bool mainStarted;

    public bool Playing => playing;
    public bool Finishing => finishing;
    /// <summary>True while the outro itself is sounding.</summary>
    public bool InOutro => outro;
    /// <summary>Time.unscaledTime at which the outro was last posted.</summary>
    public float OutroStartedAt { get; private set; }
    /// <summary>Time.unscaledTime of the exit mix's next-bar cue, or -1 while waiting.</summary>
    public float ExitCueStartedAt { get; private set; } = -1f;
    /// <summary>For checks: true when the last Finish ran out of time instead of ending with the outro.</summary>
    public bool TimedOut { get; private set; }
    public int Unlocked => unlocked;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    private void OnDisable()
    {
        if (exitMix && AkUnitySoundEngine.IsInitialized()) EndExitMix(0f);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (segment != null) { segment.Dispose(); segment = null; }
    }

    private void Start()
    {
        if (playOnStart) Begin();
    }

    /// <summary>Starts the stems, all silent. Call when the tutorial starts.</summary>
    public void Begin()
    {
        if (playing) return;
        if (AudioManager.Instance == null || !AudioManager.Instance.UsingWwise)
        {
            Debug.LogWarning("[Audio] TutorialMusic needs the AudioManager running on Wwise.", this);
            return;
        }

        if (!string.IsNullOrEmpty(mainMusicEvent)) AudioManager.StopEvent(mainMusicEvent, null, fadeSeconds);
        unlocked = 0;
        SetStems(0);
        // The play position is what Finish follows to find the end of the loop.
        uint flags = (uint)AkCallbackType.AK_EndOfEvent | (uint)AkCallbackType.AK_EnableGetMusicPlayPosition;
        playingId = AkUnitySoundEngine.PostEvent(tutorialEvent, gameObject, flags, OnStemsEnd, null);
        if (playingId == AkUnitySoundEngine.AK_INVALID_PLAYING_ID)
        {
            Debug.LogWarning($"[Audio] Wwise could not post '{tutorialEvent}'. Is it in a loaded SoundBank?", this);
            return;
        }
        playing = true;
        finishing = false;
        outro = false;
        mainStarted = false;
    }

    /// <summary>Unlocks tutorial steps 1..stage: their stems fade in (0 = all silent).</summary>
    public void Unlock(int stage)
    {
        if (exitMix) return;
        if (!playing) Begin();
        unlocked = Mathf.Clamp(stage, 0, stemParameters.Length);
        SetStems(fadeSeconds);
    }

    public void UnlockNext() => Unlock(unlocked + 1);

    public bool BeginExitMix(float seconds)
    {
        if (exitMix) return true;
        if (!playing || outro || string.IsNullOrEmpty(exitChoirParameter) ||
            System.Array.IndexOf(stemParameters, exitChoirParameter) < 0) return false;

        exitMix = true;
        ExitCueStartedAt = -1f;
        int ms = Mathf.RoundToInt(seconds * 1000f);
        foreach (string parameter in stemParameters)
            AkUnitySoundEngine.SetRTPCValue(parameter, parameter == exitChoirParameter ? 100f : 0f,
                AkUnitySoundEngine.AK_INVALID_GAME_OBJECT, ms);
        AudioManager.Instance?.FadeTutorialWorldMix(0f, seconds);
        Finish(true);
        return true;
    }

    public void EndExitMix(float seconds)
    {
        if (!exitMix) return;
        exitMix = false;
        AudioManager.Instance?.FadeTutorialWorldMix(1f, seconds);
        // intro_end is never cut: the world music comes in under it and the outro rings out on its own.
        if (outro) StartMainMusic();
        else if (playing) End(seconds);
        else StartMainMusic();
    }

    /// <summary>Lets the current loop finish, plays the outro, then the game music returns.</summary>
    /// <param name="atNextBar">True: the outro starts on the loop's next bar line instead of at its end. A
    /// Finish that is already waiting for the loop's end can still be moved to the next bar this way.</param>
    public void Finish(bool atNextBar = false)
    {
        if (!playing || outro) return;
        if (finishing)
        {
            if (atNextBar && !onBar) { onBar = true; barTarget = -1; }
            return;
        }
        if (!exitMix)
            Debug.Log("[Audio] Tutorial music: finishing, the outro follows " + (atNextBar ? "on the next bar." : "when the loop ends."), this);
        onBar = atNextBar;
        barTarget = -1;
        finishing = true;
        TimedOut = false;
        finishDeadline = Time.unscaledTime + finishTimeout;
        lastPosition = -1;
        blindFrames = 0;
    }

    private void Update()
    {
        if (!playing || !finishing) return;
        if (exitMix && ExitCueStartedAt >= 0f) return;
        if (Time.unscaledTime >= finishDeadline)
        {
            if (exitMix)
            {
                ReachFinishPoint();
                return;
            }
            Debug.LogWarning("[Audio] The tutorial outro did not end in time; starting the game music anyway.", this);
            TimedOut = true;
            End();
            return;
        }
        if (!outro) WatchLoop();
    }

    // Waits for the last frame of the loop. Posting is only heard from the next audio frame on, so the outro is
    // posted when less than about one frame of the loop is left: a little early, never after the loop has restarted.
    private void WatchLoop()
    {
        if (segment == null) segment = new AkSegmentInfo();
        bool known = AkUnitySoundEngine.GetPlayingSegmentInfo(playingId, segment, true) == AKRESULT.AK_Success
                     && segment.iActiveDuration > 0;
        if (!known)
        {
            // No position to go by (it takes a frame or two after posting): after a short wait, hand over anyway.
            if (++blindFrames > 30) ReachFinishPoint();
            return;
        }
        blindFrames = 0;
        int position = segment.iCurrentPosition, end = segment.iActiveDuration;
        if (onBar)
        {
            int bar = Mathf.Max(100, Mathf.RoundToInt(barSeconds * 1000f));
            // The next bar line from where the loop was when this was first looked at; the loop's end is one too.
            if (barTarget < 0) barTarget = Mathf.Min((position / bar + 1) * bar, end);
            end = barTarget;
        }
        int left = end - position;
        loopPosition = position * 0.001f;
        int lead = Mathf.Clamp(Mathf.RoundToInt(Time.unscaledDeltaTime * 1000f), 10, 80);
        bool cameRound = lastPosition >= 0 && position < lastPosition - 1000;
        lastPosition = position;
        if (left <= lead || cameRound) ReachFinishPoint();
    }

    // The exit walk's bar cue is also where the outro (intro_end, played whole) takes over from the choir.
    private void ReachFinishPoint()
    {
        if (exitMix) ExitCueStartedAt = Time.unscaledTime;
        StartOutro();
    }

    // The outro plays on an object of its own. Tutorial_Outro sits inside the Tutorial playlist, so stopping the stems' event
    // on this object stopped the outro with it: it ended 0.05 s after it was posted and was never heard (2026-12-13).
    private GameObject outroEmitter;
    private GameObject OutroEmitter
    {
        get
        {
            if (outroEmitter == null)
            {
                outroEmitter = new GameObject("Tutorial outro (runtime)");
                outroEmitter.transform.SetParent(transform, false);
            }
            return outroEmitter;
        }
    }

    private void StartOutro()
    {
        uint id = AkUnitySoundEngine.PostEvent(outroEvent, OutroEmitter, (uint)AkCallbackType.AK_EndOfEvent, OnOutroEnd, null);
        if (id == AkUnitySoundEngine.AK_INVALID_PLAYING_ID)
        {
            Debug.LogWarning($"[Audio] Wwise could not post '{outroEvent}' (is it in the loaded SoundBank?). " +
                             "The tutorial music ends without its outro.", this);
            End();
            return;
        }
        outro = true;
        OutroStartedAt = Time.unscaledTime;
        Debug.Log($"[Audio] Tutorial music: outro posted (playing id {id}) with the loop at {loopPosition:0.00} s.", this);
        AkUnitySoundEngine.ExecuteActionOnEvent(tutorialEvent, AkActionOnEventType.AkActionOnEventType_Stop,
            gameObject, Mathf.RoundToInt(handOverSeconds * 1000f));
    }

    /// <summary>Stops the tutorial music right away (with a fade) and brings the game music back.</summary>
    public void End() => End(fadeSeconds);

    private void End(float seconds)
    {
        if (!playing) return;
        int ms = Mathf.RoundToInt(seconds * 1000f);
        AkUnitySoundEngine.ExecuteActionOnEvent(tutorialEvent, AkActionOnEventType.AkActionOnEventType_Stop, gameObject, ms);
        if (outro)
            AkUnitySoundEngine.ExecuteActionOnEvent(outroEvent, AkActionOnEventType.AkActionOnEventType_Stop, OutroEmitter, ms);
        Ended();
    }

    // The stems only end by themselves if something else stopped them; once the outro has taken over, their end
    // is expected and the outro's end is the one that counts.
    private void OnStemsEnd(object cookie, AkCallbackType type, AkCallbackInfo info)
    {
        if (playing && !outro && info is AkEventCallbackInfo callback && callback.playingID == playingId) Ended();
    }

    private void OnOutroEnd(object cookie, AkCallbackType type, AkCallbackInfo info)
    {
        // The outro is 5.625 s long: a much shorter time here means the event ran but played nothing.
        if (playing && outro) Debug.Log($"[Audio] Tutorial music: outro ended {Time.unscaledTime - OutroStartedAt:0.00} s after it was posted.", this);
        if (playing && outro) Ended();
    }

    private void Ended()
    {
        playing = false;
        finishing = false;
        outro = false;
        unlocked = 0;
        if (!exitMix && !mainStarted) StartMainMusic();
    }

    private void StartMainMusic()
    {
        if (mainStarted) return;
        mainStarted = true;
        AudioManager.HoldStartMusic = false;
        if (!string.IsNullOrEmpty(mainMusicEvent)) AudioManager.PostEvent(mainMusicEvent);
    }

    private void SetStems(float seconds)
    {
        int ms = Mathf.RoundToInt(seconds * 1000f);
        for (int i = 0; i < stemParameters.Length; i++)
            AkUnitySoundEngine.SetRTPCValue(stemParameters[i], i < unlocked ? 100f : 0f, AkUnitySoundEngine.AK_INVALID_GAME_OBJECT, ms);
    }
}
