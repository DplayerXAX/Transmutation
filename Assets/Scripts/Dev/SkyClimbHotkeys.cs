#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Editor-only developer keys for the sky climb (owner request, 2026-12-07): in Play, in any scene that holds the
/// climb's stones (Scene_World, Scene_SkyClimbTest), Alt + 1..5 puts the player on a rest:
///   Alt+1 Rest 1, Alt+2 Rest 2, Alt+3 Rest 3, Alt+4 Rest 4, Alt+5 the last stone before the altar (Rim g).
/// Alt is needed because plain 1..5 choose the body slots (Movement/BodyMounts). Not in builds. Nothing is saved in a
/// scene: the listener makes itself when Play starts. SkyClimbHotkeys.Enabled = false switches it off.
/// </summary>
public sealed class SkyClimbHotkeys : MonoBehaviour
{
    public static bool Enabled = true;
    public const string Legend = "Alt+1 Rest 1   Alt+2 Rest 2   Alt+3 Rest 3   Alt+4 Rest 4   Alt+5 top (Rim g)";

    private const string Prefix = "Sky Climb — ";
    private static readonly string[] Stones = { "Rest 1", "Rest 2", "Rest 3", "Rest 4", "Rim g" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Make()
    {
        Enabled = true;
        var go = new GameObject("Sky Climb Hotkeys (editor only)") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(go);
        go.AddComponent<SkyClimbHotkeys>();
    }

    private void Update()
    {
        Keyboard k = Keyboard.current;
        if (!Enabled || k == null || !Application.isFocused || !(k.leftAltKey.isPressed || k.rightAltKey.isPressed)) return;
        for (int i = 0; i < Stones.Length; i++)
            if (k[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame || k[(Key)((int)Key.Numpad1 + i)].wasPressedThisFrame) Go(Stones[i]);
    }

    /// <summary>Puts the player on the middle of a climb stone's top. False when the scene has no such stone or no player.</summary>
    public static bool Go(string stone)
    {
        GameObject target = GameObject.Find(Prefix + stone);
        var player = FindFirstObjectByType<SmoothFirstPersonController>();
        if (target == null || player == null) return false;
        Vector3 at = target.transform.position + Vector3.up * 1.3f;   // a stone's position is the middle of its top
        // The test scene's rig also remembers the place, for its fall rescue.
        if (SkyClimbTestRig.Instance != null) { SkyClimbTestRig.Instance.Put(at); return true; }
        if (GravityWell.PlayerWell != null) GravityWell.PlayerWell.ReleasePlayer(false);
        Rigidbody body = player.GetComponent<Rigidbody>();
        if (body != null) { body.linearVelocity = Vector3.zero; body.position = at; }
        player.transform.position = at;
        return true;
    }
}
#endif
