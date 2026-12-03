using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Film path (a 40 s closed loop) or free look. Tab switches; free look: mouse, WASD, Q/E down/up, Shift faster.
/// H shows or hides the key list.
/// </summary>
[DefaultExecutionOrder(1500)]
public sealed class ShowcaseCamera : MonoBehaviour
{
    public const float Length = 40f;
    public ShowcaseDirector director;
    private bool free, help;
    private float yaw, pitch;

    private static readonly Vector3[] Eye =
    {
        new Vector3(-11f, 2.4f, 9f), new Vector3(-2f, 2.2f, 11f), new Vector3(9f, 3.4f, 9f), new Vector3(11f, 6f, 0f),
        new Vector3(5f, 8.6f, -9f), new Vector3(-4f, 6.8f, -9f), new Vector3(-10f, 3f, -5f), new Vector3(-12.5f, 2.2f, 3f)
    };
    private static readonly Vector3[] Look =
    {
        new Vector3(-3f, 3.4f, 1f), new Vector3(-1f, 4.6f, 0f), new Vector3(1f, 5.5f, 1f), new Vector3(0f, 8.5f, -1f),
        new Vector3(0f, 10f, 0f), new Vector3(-1f, 9.4f, 1f), new Vector3(-3f, 6f, 0f), new Vector3(-2f, 6f, 0f)
    };

    private void LateUpdate()
    {
        Keyboard k = Keyboard.current;
        if (k != null)
        {
            if (k.tabKey.wasPressedThisFrame) SetFree(!free);
            if (k.hKey.wasPressedThisFrame) help = !help;
        }
        if (free) Fly(k); else Place(ShowcaseDirector.FixedTime ?? Time.time);
    }

    private void SetFree(bool on)
    {
        free = on;
        if (director != null) director.FreeLook = on;
        Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
        Vector3 e = transform.eulerAngles;
        yaw = e.y;
        pitch = Mathf.DeltaAngle(0f, e.x);
    }

    private void Fly(Keyboard k)
    {
        if (Mouse.current != null)
        {
            Vector2 d = Mouse.current.delta.ReadValue() * 0.1f;
            yaw += d.x;
            pitch = Mathf.Clamp(pitch - d.y, -88f, 88f);
        }
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        if (k == null) return;
        Vector3 m = new Vector3(Axis(k.dKey.isPressed, k.aKey.isPressed), Axis(k.eKey.isPressed, k.qKey.isPressed), Axis(k.wKey.isPressed, k.sKey.isPressed));
        Vector3 p = transform.position + transform.rotation * m * ((k.leftShiftKey.isPressed ? 9f : 4f) * Time.deltaTime);
        // Stay under the lake and inside the cave.
        Vector2 flat = Vector2.ClampMagnitude(new Vector2(p.x, p.z), 14f);
        transform.position = new Vector3(flat.x, Mathf.Clamp(p.y, 1.2f, 10.5f), flat.y);
    }

    private static float Axis(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);

    /// <summary>Puts the camera on the film path.</summary>
    public void Place(float time)
    {
        float u = Mathf.Repeat(time / Length, 1f) * Eye.Length;
        transform.position = Spline(Eye, u);
        transform.rotation = Quaternion.LookRotation(Spline(Look, u) - transform.position);
    }

    private static Vector3 Spline(Vector3[] p, float u)
    {
        int n = p.Length, i = Mathf.FloorToInt(u);
        float t = u - i;
        Vector3 a = p[(i + n - 1) % n], b = p[i % n], c = p[(i + 1) % n], d = p[(i + 2) % n];
        return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
    }

    private void OnGUI()
    {
        if (!help) return;
        GUI.Label(new Rect(16, 16, 700, 160), "Tab  film path / free look    WASD QE Shift  fly    hold LMB  conduct the lights\n" +
            "1 projected lines   2 light waves   3 mirror   4 toon / clear water   H hide");
    }
}
