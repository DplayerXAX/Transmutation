using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Journal and exhibit fixtures use the same click as normal creature interaction.</summary>
[DefaultExecutionOrder(-40)]
[DisallowMultipleComponent]
public sealed class ReflectionVisitor : MonoBehaviour
{
    [SerializeField] private float reach = 3.5f;
    [SerializeField] private float focusTime = 0.6f;
    private MeditationHUD hud;
    private SmoothFirstPersonController controller;
    private Transform cameraHolder;
    private Camera viewCamera;
    private SlabJournal focusJournal;
    private bool openJournal;
    private SlabJournalButton.Action initialTool;
    private readonly List<Renderer> hiddenPlayerVisuals = new();
    private Vector3 focusPosition, normalPosition;
    private Quaternion focusRotation, normalRotation;
    private float focusBlend;
    private bool active, focusLeaving;
    private static int ConsumedFrame = -1;
    public static bool ConsumedClick => ConsumedFrame == Time.frameCount;
    public bool IsDrawing => focusJournal != null;

    public void Begin(MeditationHUD display, SmoothFirstPersonController movement, Transform holder, Camera view)
    {
        hud = display;
        controller = movement;
        cameraHolder = holder;
        viewCamera = view;
        active = true;
    }

    public void End()
    {
        EndFocusNow();
        active = false;
        hud.SetHint(null, null);
    }

    private void Update()
    {
        if (!active || GetComponent<MeditationController>().Transitioning) return;
        if (IsDrawing) { UpdateJournal(); return; }
        if (RestSpotSystem.BlocksInteraction || ThoughtJournal.IsOpen || Mouse.current == null) { hud.SetHint(null, null); return; }
        var carrier = controller.GetComponentInChildren<PlayerCreatureCarrier>();
        if (carrier != null && (carrier.CarriedCreature != null || carrier.PendingCreature != null))
        { hud.SetHint(null, null); return; }

        Ray aim = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        var hits = ReflectionPhysics.RaycastAll(aim.origin, aim.direction, reach, ~(1 << 2), QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(controller.transform.root)) continue;
            var control = hit.collider.GetComponent<SlabJournalButton>();
            if (control != null)
            {
                hud.SetHint(null, "[LMB] " + control.Command);
                if (Mouse.current.leftButton.wasPressedThisFrame)
                {
                    ConsumedFrame = Time.frameCount;
                    switch (control.Command)
                    {
                        case SlabJournalButton.Action.Previous: control.Journal.Turn(-1); break;
                        case SlabJournalButton.Action.Next: control.Journal.Turn(1); break;
                        default: StartFocus(control.Journal, control.Command); break;
                    }
                }
                return;
            }
            var journal = hit.collider.GetComponent<SlabJournal>();
            var beam = hit.collider.GetComponentInParent<ReflectionSpotlight>();
            var creature = hit.collider.GetComponentInParent<Creature>();
            if (beam == null && creature != null) beam = ReflectionSpotlight.ForFrozen(creature);
            if (journal != null || beam != null)
            {
                hud.SetHint(null, journal != null ? "[LMB] Open journal" : beam.IsLit ? "[LMB] Release exhibit" : "[LMB] Turn on light");
                if (Mouse.current.leftButton.wasPressedThisFrame)
                {
                    ConsumedFrame = Time.frameCount;
                    if (journal != null) StartFocus(journal);
                    else beam.Toggle();
                }
                return;
            }
            break;
        }
        hud.SetHint(null, null);
    }

    private void LateUpdate()
    {
        if (IsDrawing) UpdateFocusCamera();
    }

    private void StartFocus(SlabJournal journal, SlabJournalButton.Action tool = SlabJournalButton.Action.Type)
    {
        normalPosition = cameraHolder.position;
        normalRotation = cameraHolder.rotation;
        controller.SetRestricted(true);
        controller.enabled = false;
        focusJournal = journal;
        openJournal = false;
        initialTool = tool;
        HidePlayerVisuals(controller.transform.root);
        var firstPerson = FindFirstObjectByType<FirstPersonBody>();
        if (firstPerson != null) HidePlayerVisuals(firstPerson.VisualRoot);
        focusBlend = 0f;
        focusLeaving = false;

        // Stand back far enough to see the whole spread.
        Vector2 size = journal.FocusSize;
        float halfFov = viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float fitHeight = size.y * 0.5f * 1.12f / Mathf.Tan(halfFov);
        float fitWidth = size.x * 0.5f * 1.12f / (Mathf.Tan(halfFov) * viewCamera.aspect);
        float distance = Mathf.Min(14f, Mathf.Max(fitHeight, fitWidth, 0.6f));
        Vector3 normal = journal.transform.forward;
        focusPosition = journal.FocusCenter + normal * distance;
        focusRotation = Quaternion.LookRotation(-normal, Vector3.up);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        hud?.SetHint(null, null);
    }

    private void UpdateJournal()
    {
        Keyboard keyboard = Keyboard.current;
        if (focusLeaving) return;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (focusJournal.CancelSticker()) return;
            LeaveFocus();
            return;
        }
        if (!openJournal && focusBlend >= 1f)
        {
            focusJournal.BeginEditing(initialTool, viewCamera);
            openJournal = true;
            hud?.SetCorner("[Esc] Step back");
        }
    }

    private void UpdateFocusCamera()
    {
        focusBlend = Mathf.MoveTowards(focusBlend, focusLeaving ? 0f : 1f, Time.deltaTime / focusTime);
        float t = Mathf.SmoothStep(0f, 1f, focusBlend);
        cameraHolder.position = Vector3.Lerp(normalPosition, focusPosition, t);
        cameraHolder.rotation = Quaternion.Slerp(normalRotation, focusRotation, t);
        if (focusLeaving && focusBlend <= 0f) FinishFocus();
    }

    private void LeaveFocus()
    {
        focusLeaving = true;
        focusJournal.EndEditing();
        hud?.SetCorner(null);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        hud?.SetHint(null, null);
    }

    private void FinishFocus()
    {
        RestorePlayerVisuals();
        controller.enabled = true;
        controller.SetRestricted(false);
        ConsumedFrame = Time.frameCount;
        focusJournal = null;
        focusLeaving = false;
    }

    private void EndFocusNow()
    {
        if (focusJournal == null) return;
        focusJournal.EndEditing();
        hud?.SetCorner(null);
        focusJournal = null;
        focusLeaving = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        cameraHolder.SetPositionAndRotation(normalPosition, normalRotation);
        RestorePlayerVisuals();
    }

    private void HidePlayerVisuals(Transform visuals)
    {
        if (visuals == null) return;
        foreach (Renderer renderer in visuals.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.forceRenderingOff) continue;
            renderer.forceRenderingOff = true;
            hiddenPlayerVisuals.Add(renderer);
        }
    }

    private void RestorePlayerVisuals()
    {
        foreach (Renderer renderer in hiddenPlayerVisuals)
            if (renderer != null) renderer.forceRenderingOff = false;
        hiddenPlayerVisuals.Clear();
    }

    private void OnDisable() => RestorePlayerVisuals();
}
