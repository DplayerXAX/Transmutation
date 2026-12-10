using UnityEngine;
using UnityEngine.InputSystem;

// film path (a 40 s loop) or free look, tab switches
// free look: mouse, WASD, Q / E down and up, shift faster. H shows the keys
[DefaultExecutionOrder(1500)]
public class FilmCamera : MonoBehaviour
{
    public const float Length = 40;
    public WaterDirector director;

    bool free;
    bool help;
    float yaw;
    float pitch;

    static readonly Vector3[] Eye =
    {
        new Vector3(-11f, 2.4f, 9f), new Vector3(-2f, 2.2f, 11f), new Vector3(9f, 3.4f, 9f), new Vector3(11f, 6f, 0f),
        new Vector3(5f, 8.6f, -9f), new Vector3(-4f, 6.8f, -9f), new Vector3(-10f, 3f, -5f), new Vector3(-12.5f, 2.2f, 3f)
    };

    static readonly Vector3[] Look =
    {
        new Vector3(-3f, 3.4f, 1f), new Vector3(-1f, 4.6f, 0f), new Vector3(1f, 5.5f, 1f), new Vector3(0f, 8.5f, -1f),
        new Vector3(0f, 10f, 0f), new Vector3(-1f, 9.4f, 1f), new Vector3(-3f, 6f, 0f), new Vector3(-2f, 6f, 0f)
    };

    void LateUpdate()
    {
        Keyboard keys = Keyboard.current;
        if (keys != null)
        {
            if (keys.tabKey.wasPressedThisFrame) SetFree(!free);
            if (keys.hKey.wasPressedThisFrame) help = !help;
        }

        if (free) Fly(keys);
        else Place(WaterDirector.FixedTime.HasValue ? WaterDirector.FixedTime.Value : Time.time);
    }

    void SetFree(bool on)
    {
        free = on;
        if (director != null) director.FreeLook = on;
        Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;

        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = Mathf.DeltaAngle(0, angles.x);
    }

    void Fly(Keyboard keys)
    {
        if (Mouse.current != null)
        {
            Vector2 delta = Mouse.current.delta.ReadValue() * 0.1f;
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, -88, 88);
        }
        transform.rotation = Quaternion.Euler(pitch, yaw, 0);
        if (keys == null) return;

        float right = Axis(keys.dKey.isPressed, keys.aKey.isPressed);
        float up = Axis(keys.eKey.isPressed, keys.qKey.isPressed);
        float forward = Axis(keys.wKey.isPressed, keys.sKey.isPressed);
        float speed = keys.leftShiftKey.isPressed ? 9 : 4;
        Vector3 pos = transform.position + transform.rotation * new Vector3(right, up, forward) * (speed * Time.deltaTime);

        // stay under the lake and inside the cave
        Vector2 flat = Vector2.ClampMagnitude(new Vector2(pos.x, pos.z), 14);
        transform.position = new Vector3(flat.x, Mathf.Clamp(pos.y, 1.2f, 10.5f), flat.y);
    }

    static float Axis(bool plus, bool minus)
    {
        return (plus ? 1 : 0) - (minus ? 1 : 0);
    }

    // where the film camera is at this second
    public static Vector3 EyeAt(float time)
    {
        return Spline(Eye, Mathf.Repeat(time / Length, 1f) * Eye.Length);
    }

    // puts the camera on the film path
    public void Place(float time)
    {
        float u = Mathf.Repeat(time / Length, 1f) * Eye.Length;
        transform.position = Spline(Eye, u);
        transform.rotation = Quaternion.LookRotation(Spline(Look, u) - transform.position);
    }

    // catmull-rom through a closed list of points
    static Vector3 Spline(Vector3[] points, float u)
    {
        int n = points.Length;
        int i = Mathf.FloorToInt(u);
        float t = u - i;

        Vector3 a = points[(i + n - 1) % n];
        Vector3 b = points[i % n];
        Vector3 c = points[(i + 1) % n];
        Vector3 d = points[(i + 2) % n];
        return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
    }

    void OnGUI()
    {
        if (!help) return;

        string text = "Tab  film path / free look    WASD QE Shift  fly    hold LMB  conduct the lights\n" +
            "1 water on the rock   2 light waves   3 mirror   4 toon / clear water   5 kneaded / separate lines   H hide";
        GUI.Label(new Rect(16, 16, 700, 160), text);
    }
}
