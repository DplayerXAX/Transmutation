using UnityEngine;

/// <summary>
/// Plays the tutorial music along the underground tutorial (2026-12-09, Daniel: the five tutorial stems come in one by
/// one as the player gets on, the combined ending plays on walking out of the cave, then the normal music with its
/// region changes takes over).
///   - While the player is in the tutorial the game music is not started (AudioManager.HoldStartMusic) and
///     TutorialMusic plays the stems. Each stage below turns one more stem on, the first when the tutorial starts.
///     Stages only ever go up: walking back does not take a stem away.
///   - Near the top of the exit ramp the exit sequence takes over (TutorialExitSequence, 2026-12-10): the player
///     is walked out, the outro starts on the loop's next bar, the screen goes white on its last hit and the game
///     music starts when it ends. Without a player controller, TutorialMusic.Finish alone lets the loop end.
///   - A player who does not start in the tutorial, or a game not running on Wwise, gets the game music at once.
/// The stage boxes are in the tutorial's own metres: this object sits at the tutorial's origin, which is the world
/// origin in Scene_Tutorial and the group "Underground Tutorial — Forest exit" in Scene_World. Added at run time by
/// SceneAudioBoot, so neither scene file holds it.
/// </summary>
public sealed class TutorialMusicRoute : MonoBehaviour
{
    [System.Serializable]
    public struct Stage
    {
        public string name;
        public Vector3 min, max;
        public Stage(string name, Vector3 min, Vector3 max) { this.name = name; this.min = min; this.max = max; }
        public bool Holds(Vector3 p) => p.x >= min.x && p.x <= max.x && p.y >= min.y && p.y <= max.y && p.z >= min.z && p.z <= max.z;
    }

    [Tooltip("One per stem after the first, in order (tutorial metres; see TutorialCave/README and Docs/LevelDesign/TutorialHollow.md).")]
    public Stage[] stages =
    {
        // 2: the east half of chamber 1, up to the foot of the cliff.
        new Stage("Chamber 1, east half", new Vector3(12f, -12f, -24f), new Vector3(40f, 4.5f, 26f)),
        // 3: chamber 2, from the top of the cliff (floor about +6).
        new Stage("Chamber 2", new Vector3(34f, 4.5f, -46f), new Vector3(100f, 31f, 50f)),
        // 4: the approach tunnel's last stretch, the overlook and the whole Hollow.
        new Stage("The Hollow", new Vector3(-40f, -14f, -125f), new Vector3(60f, 31f, -46f)),
        // 5: the exit ledge (D6, top +4, lip at x -28.5), the exit tunnel and the rest room.
        new Stage("Exit ledge and rest room", new Vector3(-90f, 2f, -125f), new Vector3(-29.5f, 31f, -40f)),
    };

    [Tooltip("The whole tutorial block. Outside it the player has left by some other way: the music is handed over at once, without the outro.")]
    public Vector3 blockMin = new Vector3(-90f, -32f, -130f), blockMax = new Vector3(105f, 34f, 56f);
    [Tooltip("The exit ramp: west of this x ...")]
    public float exitWestOf = -30f;
    [Tooltip("... and above this height: about 13 m before the tunnel mouth (the ramp tops out at +30; the rest room floor is at +8 to +10.5).")]
    public float exitAbove = 25.5f;

    [Header("Runtime State (Read Only)")]
    [SerializeField] private int reached;
    [SerializeField] private string state = "waiting";

    private TutorialMusic music;
    private Transform player;
    private float waited;

    /// <summary>Stems switched on so far (1 to 5), 0 before the music starts.</summary>
    public int Reached => reached;
    /// <summary>"waiting", "playing", "leaving" (the outro is on its way) or "done".</summary>
    public string State => state;

    private void Update()
    {
        if (state == "waiting") Wait();
        else if (state == "playing") Follow();
        else if (state == "leaving" && (music == null || !music.Playing)) Done();
    }

    // The audio manager has to have started (backend chosen, bank loaded) before the first stem can play.
    private void Wait()
    {
        waited += Time.unscaledDeltaTime;
        AudioManager audio = AudioManager.Instance;
        if (audio == null || !audio.Ready)
        {
            if (waited > 5f) GiveUp("no audio manager");
            return;
        }
        if (!audio.UsingWwise) { GiveUp("not running on Wwise"); return; }
        if (player == null)
        {
            SmoothFirstPersonController controller = FindFirstObjectByType<SmoothFirstPersonController>();
            if (controller != null) player = controller.transform;
            else if (Camera.main != null) player = Camera.main.transform;
        }
        if (player == null)
        {
            if (waited > 5f) GiveUp("no player");
            return;
        }
        Vector3 p = transform.InverseTransformPoint(player.position);
        if (!Inside(p) || Leaving(p)) { GiveUp("the player does not start in the tutorial"); return; }

        music = TutorialMusic.Instance != null ? TutorialMusic.Instance : gameObject.AddComponent<TutorialMusic>();
        music.Begin();
        if (!music.Playing) { GiveUp("the tutorial music did not start"); return; }
        reached = 1;
        state = "playing";
        Follow();
        if (state == "playing") music.Unlock(reached);
    }

    private void Follow()
    {
        if (player == null || music == null || !music.Playing) { Done(); return; }
        Vector3 p = transform.InverseTransformPoint(player.position);
        if (!Inside(p))
        {
            // Left some other way (a teleport, a fall out of the block): no outro, just hand over.
            music.End();
            state = "leaving";
            return;
        }
        if (Leaving(p))
        {
            // All five on, then the walk out with the outro and the white (TutorialExitSequence starts the
            // outro on the next bar). Without a controller to walk: the outro after the loop, as before.
            music.Unlock(stages.Length + 1);
            SmoothFirstPersonController controller = player.GetComponentInParent<SmoothFirstPersonController>();
            Debug.Log($"[Audio] Tutorial music route: the player reached the exit ramp at {p} (tutorial metres).", this);
            if (controller == null || TutorialExitSequence.Begin(transform, controller, music) == null) music.Finish();
            state = "leaving";
            return;
        }
        int now = reached;
        for (int i = 0; i < stages.Length; i++)
            if (i + 2 > now && stages[i].Holds(p)) now = i + 2;
        if (now == reached) return;
        reached = now;
        music.Unlock(reached);
    }

    private bool Inside(Vector3 p) =>
        p.x >= blockMin.x && p.x <= blockMax.x && p.y >= blockMin.y && p.y <= blockMax.y && p.z >= blockMin.z && p.z <= blockMax.z;

    private bool Leaving(Vector3 p) => p.x < exitWestOf && p.y > exitAbove;

    // No tutorial music after all: the game music starts as it would have without this component.
    private void GiveUp(string why)
    {
        Debug.Log("[Audio] Tutorial music not used (" + why + ").", this);
        AudioManager.HoldStartMusic = false;
        AudioManager audio = AudioManager.Instance;
        if (audio != null && audio.Ready && !string.IsNullOrEmpty(audio.StartEvent)) AudioManager.PostEvent(audio.StartEvent);
        Done();
    }

    private void Done()
    {
        state = "done";
        enabled = false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.7f);
        foreach (Stage s in stages) Gizmos.DrawWireCube((s.min + s.max) * 0.5f, s.max - s.min);
        Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.5f);
        Gizmos.DrawWireCube((blockMin + blockMax) * 0.5f, blockMax - blockMin);
    }
}
