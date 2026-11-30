using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Test tool, editor and development builds only: F11 turns "fast walk" on or off. While on, walking, sprinting and
/// air speed are three times normal, to cross the map quickly. A small blue dot in the top-left corner shows it is on.
/// Adds itself when Play starts; nothing in release builds.
/// F5, F7 and F10 were taken, so it uses F11.
/// </summary>
public sealed class DevSpeedBoost : MonoBehaviour
{
    public const float Boost = 3f;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => SmoothFirstPersonController.DevSpeed = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (FindFirstObjectByType<DevSpeedBoost>() != null) return;
        var go = new GameObject("Dev fast walk (F11)");
        DontDestroyOnLoad(go);
        go.AddComponent<DevSpeedBoost>();
    }

    private Texture2D dot;

    private void Update()
    {
        Keyboard k = Keyboard.current;
        if (k != null && k.f11Key.wasPressedThisFrame) Toggle();
    }

    /// <summary>Turns it on or off (F11; tests call this directly).</summary>
    public static void Toggle() => SmoothFirstPersonController.DevSpeed = SmoothFirstPersonController.DevSpeed > 1f ? 1f : Boost;

    private void OnGUI()
    {
        if (SmoothFirstPersonController.DevSpeed <= 1f || Event.current.type != EventType.Repaint) return;
        if (dot == null)
        {
            // A soft round dot, made once.
            const int S = 16;
            dot = new Texture2D(S, S, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                dot.SetPixel(x, y, new Color(0.4f, 0.8f, 1f, Mathf.Clamp01((1f - d) * 3f)));
            }
            dot.Apply();
        }
        // Next to the F10 jump dot.
        GUI.DrawTexture(new Rect(22f, 10f, 8f, 8f), dot);
    }

    private void OnDestroy()
    {
        if (dot != null) Destroy(dot);
    }
#endif
}
