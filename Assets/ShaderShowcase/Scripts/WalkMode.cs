using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

// the game's player in the cave, enter switches between walking and the film camera
// the player is off in the saved scene, so the film renders the same as before
public class WalkMode : MonoBehaviour
{
    public GameObject player;
    public GameObject filmCamera;
    // creatures that are only there while walking
    public GameObject creatures;
    public bool walkOnPlay = true;
    public Vector3 lookAt = new Vector3(0f, 3f, 0f);

    bool walking;
    bool ready;
    float hintUntil;
    Vector3 start;
    SmoothFirstPersonController controller;

    void Start()
    {
        if (walkOnPlay) Walk(true);
    }

    void Update()
    {
        Keyboard keys = Keyboard.current;
        if (keys != null && keys.enterKey.wasPressedThisFrame) Walk(!walking);

        // fell out of the cave, back to the start
        if (walking && controller != null && controller.Body != null && controller.Body.position.y < start.y - 12f)
        {
            controller.Body.position = start;
            controller.Body.linearVelocity = Vector3.zero;
        }
    }

    void Walk(bool on)
    {
        if (player == null || filmCamera == null) return;

        bool first = on && !ready;
        if (first) Prepare();
        walking = on;
        filmCamera.SetActive(!on);
        player.SetActive(on);
        if (first) AddPlayerParts();
        if (creatures != null) creatures.SetActive(on);
        hintUntil = Time.unscaledTime + 6f;

        if (on)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    // runs once, before the player wakes up
    void Prepare()
    {
        ready = true;
        controller = player.GetComponentInChildren<SmoothFirstPersonController>(true);
        start = controller != null ? controller.transform.position : player.transform.position;

        // face the middle of the cave, the controller reads its first look from these two
        Vector3 toMiddle = lookAt - start;
        float yaw = Mathf.Atan2(toMiddle.x, toMiddle.z) * Mathf.Rad2Deg;
        foreach (Transform t in player.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Orientation" || t.name == "CameraHolder") t.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        // the water and the bloom need the same camera settings as the film camera
        foreach (Camera cam in player.GetComponentsInChildren<Camera>(true))
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;

            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.requiresDepthTexture = true;
            data.requiresColorTexture = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }
    }

    // the game adds these to the player it finds when a scene loads, ours is still switched off then
    // without the tether a carried tentacle creature cannot shoot its arms
    void AddPlayerParts()
    {
        PlayerCreatureCarrier carrier = player.GetComponentInChildren<PlayerCreatureCarrier>(true);
        if (carrier == null) return;

        if (carrier.GetComponent<TentacleTether>() == null) carrier.gameObject.AddComponent<TentacleTether>();
        if (FindFirstObjectByType<CrosshairHUD>() == null)
        {
            GameObject hud = new GameObject("Crosshair HUD");
            hud.transform.SetParent(player.transform, false);
            hud.AddComponent<CrosshairHUD>();
        }
    }

    void OnGUI()
    {
        if (Time.unscaledTime > hintUntil) return;

        string text = walking ? "Enter  film camera      touch the water to ride it, Space lets go" : "Enter  walk";
        GUI.Label(new Rect(16, Screen.height - 36, 700, 24), text);
    }
}
