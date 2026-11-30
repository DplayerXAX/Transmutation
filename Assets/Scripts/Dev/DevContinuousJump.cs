using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Test tool, editor and development builds only: F10 turns "continuous jump" on or off. While on, the player can
/// jump again in mid-air any number of times (chain jumps to fly around). A small dot in the top-left corner shows it
/// is on. Adds itself when Play starts; nothing in release builds.
/// F7 (rest spot view) and F5 (graphics presets) were taken, so it uses F10.
/// </summary>
public sealed class DevContinuousJump : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => SmoothFirstPersonController.DevContinuousJump = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (FindFirstObjectByType<DevContinuousJump>() != null) return;
        var go = new GameObject("Dev continuous jump (F10)");
        DontDestroyOnLoad(go);
        go.AddComponent<DevContinuousJump>();
    }

    private Texture2D dot;

    private void Update()
    {
        Keyboard k = Keyboard.current;
        if (k != null && k.f10Key.wasPressedThisFrame) Toggle();
    }

    /// <summary>Turns it on or off (F10; tests call this directly).</summary>
    public static void Toggle() => SmoothFirstPersonController.DevContinuousJump = !SmoothFirstPersonController.DevContinuousJump;

    private void OnGUI()
    {
        if (!SmoothFirstPersonController.DevContinuousJump || Event.current.type != EventType.Repaint) return;
        if (dot == null)
        {
            // A soft round dot, made once.
            const int S = 16;
            dot = new Texture2D(S, S, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                dot.SetPixel(x, y, new Color(1f, 0.85f, 0.3f, Mathf.Clamp01((1f - d) * 3f)));
            }
            dot.Apply();
        }
        GUI.DrawTexture(new Rect(10f, 10f, 8f, 8f), dot);
    }

    private void OnDestroy()
    {
        if (dot != null) Destroy(dot);
    }
#endif
}
