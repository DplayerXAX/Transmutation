using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Under the crosshair, a small mouse icon whose left or right button lights up when that button does something
/// right now (pick up, put down, pet, use, aim and shoot, ride, sit...). The written hints are worked out as
/// before but hidden by default (Show Text brings them back); the icon reads which mouse buttons they mention.
/// Builds its own overlay Canvas, so it only needs to exist once in the scene.
/// </summary>
[DisallowMultipleComponent]
public sealed class InteractionPromptHUD : MonoBehaviour
{
    [Header("Visibility")]
    [Tooltip("Show the interaction names, action hints and mouse diagram. The crosshair and gameplay remain active when off.")]
    [SerializeField] private bool hintsVisible = true;
    public bool HintsVisible => hintsVisible;

    public void SetHintsVisible(bool visible)
    {
        hintsVisible = visible;
    }

    [Header("Player References (found automatically when empty)")]
    [SerializeField] private PlayerCreatureCarrier carrier;
    [SerializeField] private PlayerCreatureInteractor interactor;
    [SerializeField] private AdvancedFirstPersonTraversal traversal;
    [SerializeField] private HandClimber handClimber;

    [Header("Layout")]
    [Tooltip("Offset of the prompt block from the screen centre, in reference pixels (1920x1080).")]
    [SerializeField] private Vector2 offsetFromCentre = new Vector2(0f, -70f);
    [SerializeField] private int titleFontSize = 18;
    [SerializeField] private int hintFontSize = 22;
    [SerializeField] private Color titleColor = new Color(1f, 1f, 1f, 0.55f);
    [SerializeField] private Color hintColor = new Color(1f, 1f, 1f, 0.92f);
    [Tooltip("Seconds to fade the prompt in or out.")]
    [Min(0.01f)] [SerializeField] private float fadeTime = 0.12f;

    [Header("Mouse Icon")]
    [Tooltip("Off: no written hints, only the mouse icon. On: the old text hints as well.")]
    [SerializeField] private bool showText = false;
    [SerializeField] private Vector2 iconOffset = new Vector2(0f, -38f);
    [Min(0.3f)] [SerializeField] private float iconScale = 0.8f;
    private MouseButtonIcon icon;

    [Header("Text")]
    [SerializeField] private bool showCreatureName = true;
    [SerializeField] private string pickUpHint = "[RMB] Pick up";
    [SerializeField] private string putDownThrowHint = "Tap RMB: Put down · Hold RMB: Throw";
    [SerializeField] private string throwChargeHintFormat = "Throw {0}% · Release RMB to throw";
    [SerializeField] private string interactHintFormat = "[LMB]  {0}";
    [SerializeField] private string petHint = "[Hold LMB]  Pet";
    [SerializeField] private string pettingHint = "Petting...";
    private PlayerCreaturePetter petter;
    private BoneKiln rideMother;
    [SerializeField] private string climbHint = "[Hold W]  Climb";
    [SerializeField] private string climbJumpHint = "[Space]  Jump off wall";
    [SerializeField] private string wallRunHint = "[Hold W]  Wall run";
    [SerializeField] private string wallRunActiveHint = "[Space]  Wall jump    [Shift] / [Ctrl]  Up / Down";
    [SerializeField] private string ledgeHint = "[Space]  Jump    [WASD]  Let go";
    [SerializeField] private string handClimbHint = "[WASD]  Climb    [Space]  Push off";

    private CanvasGroup group;
    private Text titleText;
    private Text hintText;
    private bool bloodActionVisible;

    private void Awake()
    {
        if (carrier == null) carrier = FindFirstObjectByType<PlayerCreatureCarrier>();
        if (interactor == null) interactor = FindFirstObjectByType<PlayerCreatureInteractor>();
        petter = FindFirstObjectByType<PlayerCreaturePetter>();
        if (traversal == null) traversal = FindFirstObjectByType<AdvancedFirstPersonTraversal>();
        if (handClimber == null) handClimber = FindFirstObjectByType<HandClimber>();
        BuildCanvas();
    }

    private void Update()
    {
        if (!hintsVisible || BoneAwakeningCutscene.Playing || ThoughtJournal.IsOpen)
        {
            group.alpha = 0f;
            if (icon != null) icon.Show(false, false, false, false, fadeTime);
            return;
        }
        string title = null;
        string hint = null;
        ChoosePrompt(ref title, ref hint);

        // Which mouse buttons the hint mentions: those are the ones that do something now.
        bool leftUsable = hint != null && hint.Contains("LMB");
        bool rightUsable = hint != null && hint.Contains("RMB");
        if (!leftUsable && !rightUsable && RestSpotSystem.Instance != null && RestSpotSystem.Instance.RightClickSits) rightUsable = true;
        if (petter != null && petter.IsPetting) leftUsable = true;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (icon != null)
            icon.Show(leftUsable, rightUsable, mouse != null && mouse.leftButton.isPressed, mouse != null && mouse.rightButton.isPressed, fadeTime);
        // Blood has a contextual keyboard action; a mouse diagram cannot communicate its binding.
        if (!showText && !bloodActionVisible) hint = null;

        bool visible = !string.IsNullOrEmpty(hint);
        if (visible)
        {
            titleText.text = title ?? string.Empty;
            titleText.gameObject.SetActive(!string.IsNullOrEmpty(title));
            hintText.text = hint;
        }

        float target = visible ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / fadeTime);
    }

    /// <summary>Highest priority first: what the player is doing, then what they could do.</summary>
    private void ChoosePrompt(ref string title, ref string hint)
    {
        bloodActionVisible = false;
        BubbleCapture capture = carrier != null ? carrier.GetComponentInParent<BubbleCapture>() : null;
        if (capture != null && capture.IsCaptured)
        {
            title = "TRAPPED IN BUBBLE";
            hint = "[Space] Escape";
            Creature held = carrier.CarriedCreature;
            if (held != null)
            {
                if (held.CanUseWhileCarried && !string.IsNullOrEmpty(held.CarriedPrompt)) hint += "\n" + held.CarriedPrompt;
                hint += "\n" + DropHint();
            }
            return;
        }
        if (BoneRide.Mount != null)
        {
            title = BoneRide.Mount is BoneKiln ? "BONE MOTHER" : "BONE CHILD";
            Creature inHand = carrier != null ? carrier.CarriedCreature : null;
            hint = inHand != null && (inHand is TentacleCreature || inHand.CanUseWhileCarried) ? "[RMB] Dismount" : "[LMB / RMB] Dismount";
            if (carrier != null && carrier.CarriesTentacle)
            {
                hint += "    [W/S] Up / Down    [A/D] Left / Right    [Space / Ctrl] Forward / Back";
                hint += TentacleTether.Instance != null && TentacleTether.Instance.AimingAtBone
                    ? "\n[Release LMB] Transfer to bone" : "\n[LMB] Aim / release to pull to wall    [W] Catch and climb";
                PlayerGooCoating goo = carrier.GetComponentInParent<PlayerGooCoating>();
                if (goo == null || !goo.CanClimb) hint += "\nApply goo before transferring to a climbing wall";
            }
            else if (inHand is FireSource) hint += "\n[LMB] Shoot fire bubbles ahead to lure it";
            else hint += "    Carry a tentacle to steer, or a fire source to lure it";
            if (BoneRide.Mount is BoneChild mountedChild) hint += $"\nFire reserve: {mountedChild.StoredBubbleCount}/{mountedChild.bubbleCapacity}";
            if (BoneRide.Mount is BoneKiln mountedMother && !mountedMother.Awake)
                hint += $"\nFire bubbles: {mountedMother.AttachedFireCount}/{mountedMother.RequiredFireBubbles}";
            return;
        }
        if (BoneRide.Approaching)
        {
            title = "BOARDING";
            hint = "Pulling onto back    [RMB] Cancel";
            return;
        }
        if (TentacleTether.Instance != null && TentacleTether.Instance.AimingAtBone)
        {
            title = "BONE GRAPPLE";
            hint = "[Release LMB] Pull to bone and ride";
            return;
        }
        string rideHint = null;
        bool heldOwnsLeft = carrier != null && carrier.CarriedCreature != null &&
            (carrier.CarriesTentacle || carrier.CarriedCreature.CanUseWhileCarried);
        if (!heldOwnsLeft && BoneRide.TryNearby(out Component nearbyBone, out _))
        {
            rideMother = nearbyBone as BoneKiln;
            rideHint = nearbyBone is BoneKiln ? "[LMB] Ride bone mother" : "[LMB] Ride bone child";
        }
        if (rideHint != null)
        {
            title = rideHint.Contains("mother") ? "BONE MOTHER" : "BONE CHILD";
            hint = rideHint;
            if (rideMother != null && !rideMother.Awake && title == "BONE MOTHER")
                hint += $"\nFire bubbles: {rideMother.AttachedFireCount}/{rideMother.RequiredFireBubbles}";
            if (carrier == null || !carrier.CarriesTentacle) hint += "    Carry a tentacle to steer";
            return;
        }
        if (carrier != null && carrier.CarriedCreature != null)
        {
            title = NameOf(carrier.CarriedCreature);
            hint = DropHint();
            string extra = carrier.CarriedCreature.CarriedPrompt;
            if (!string.IsNullOrEmpty(extra)) hint = extra + "\n" + hint;
            if (interactor != null && !string.IsNullOrEmpty(interactor.ContextualBloodPrompt))
            {
                hint = interactor.ContextualBloodPrompt + "\n" + hint;
                bloodActionVisible = true;
            }
            // What the player points at comes before what they hold, so its prompt goes first.
            if (!carrier.CarriesTentacle && interactor != null)
            {
                Creature target = interactor.FindCreature();
                if (target == carrier.CarriedCreature || target == carrier.PendingCreature) target = null;
                if (target != null && !string.IsNullOrEmpty(target.InteractionPrompt))
                {
                    hint = string.Format(interactHintFormat, target.InteractionPrompt) + "\n" + hint;
                    bloodActionVisible = target is AsuraBlood;
                }
            }
            return;
        }

        if (petter == null) petter = FindFirstObjectByType<PlayerCreaturePetter>();
        if (petter != null && petter.IsPetting)
        {
            title = NameOf(petter.Petted);
            hint = petter.Petted is TentacleCreature spring && spring.Suspended
                ? "[Hold LMB + walk back] Draw slingshot    [Release LMB] Launch    [Scroll] Distance"
                : petter.Petted is TentacleCreature ? "[Hold LMB] Drag    [Scroll] Distance    [Release LMB] Let go" : pettingHint;
            return;
        }

        if (handClimber != null && handClimber.isActiveAndEnabled && handClimber.IsClimbing)
        {
            if (handClimber.OnBugGrip)
            {
                title = "BAT BUG";
                hint = "[Hold LMB] Ride bug / aim at another bug to transfer\n[W] Reach a ledge or Goo wall    [Space] Jump off    [Release LMB] Let go";
                return;
            }
            if (!handClimber.IsMantling) hint = handClimbHint;
            return;
        }

        if (traversal != null && traversal.isActiveAndEnabled)
        {
            if (traversal.HoldingLedge) { hint = ledgeHint; return; }
            if (traversal.IsWallRunning) { hint = wallRunActiveHint; return; }
            if (traversal.IsClimbing && traversal.CanClimbJump) { hint = climbJumpHint; return; }
        }

        SkateShoesPickup shoes = interactor != null && interactor.isActiveAndEnabled ? interactor.FindSkateShoes() : null;
        if (shoes != null)
        {
            title = "SKATE SHOES";
            hint = "[LMB] Put on    Glide downhill / use ramps to take off    [K] Switch shoes";
            return;
        }

        Creature carryTarget = carrier != null && carrier.isActiveAndEnabled ? carrier.FindCreature() : null;
        Creature interactTarget = interactor != null && interactor.isActiveAndEnabled ? interactor.FindCreature() : null;
        string interactVerb = interactTarget != null ? interactTarget.InteractionPrompt : null;
        bloodActionVisible = interactTarget is AsuraBlood;
        if (string.IsNullOrEmpty(interactVerb)) interactTarget = null;

        Creature petTarget = petter != null && petter.isActiveAndEnabled ? petter.FindPettable() : null;
        if (carryTarget != null || interactTarget != null || petTarget != null)
        {
            Creature shown = carryTarget != null ? carryTarget : interactTarget != null ? interactTarget : petTarget;
            title = NameOf(shown);
            string petLine = petTarget == shown ? (petTarget is TentacleCreature spring && spring.Suspended
                ? "[Hold LMB] Pull body back / release to launch"
                : petTarget is TentacleCreature ? "[Hold LMB] Drag    [Scroll] Distance" : petHint) : null;
            if (carryTarget == null && interactTarget == null)
            {
                hint = petLine;
                return;
            }
            if (interactTarget != null && carryTarget != null && interactTarget != carryTarget)
                carryTarget = null; // Different targets: favour the one left-click reaches.

            string interactLine = interactTarget != null ? string.Format(interactHintFormat, interactVerb) : null;
            string carryLine = carryTarget != null ? PickupTargetHint(carryTarget) : null;
            hint = interactLine != null && carryLine != null
                ? interactLine + "    " + carryLine
                : interactLine ?? carryLine;
            if (petLine != null) hint += "    " + petLine;
            return;
        }

        if (handClimber != null && handClimber.isActiveAndEnabled && handClimber.CanStartClimb)
        {
            hint = climbHint;
            return;
        }

        if (traversal != null && traversal.isActiveAndEnabled)
        {
            if (traversal.CanStartClimb) { hint = climbHint; return; }
            if (traversal.CanStartWallRun) { hint = wallRunHint; return; }
        }
    }

    private string PickupTargetHint(Creature target) => string.IsNullOrEmpty(target.PickupActionPrompt)
        ? pickUpHint : "[RMB] " + target.PickupActionPrompt;

    private string DropHint() =>
        carrier != null && carrier.TentacleLockedForRide ? "Dismount before dropping the tentacle" :
        carrier != null && carrier.IsChargingThrow ? "[Release RMB] Throw"
        : carrier != null && !carrier.ThrowEnabled ? "[RMB] Put down" : putDownThrowHint;

    private string NameOf(Creature creature)
    {
        if (!showCreatureName || creature == null) return null;
        string name = creature.CreatureName;
        return string.IsNullOrEmpty(name) || name == "Unnamed Creature" ? null : name.ToUpperInvariant();
    }

    private void BuildCanvas()
    {
        var canvasObject = new GameObject("InteractionPromptCanvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);

        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        group = canvasObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        var stack = new GameObject("Prompt", typeof(RectTransform));
        stack.transform.SetParent(canvasObject.transform, false);
        var stackRect = (RectTransform)stack.transform;
        stackRect.anchorMin = stackRect.anchorMax = new Vector2(0.5f, 0.5f);
        stackRect.pivot = new Vector2(0.5f, 1f);
        stackRect.anchoredPosition = offsetFromCentre;
        stackRect.sizeDelta = new Vector2(1200f, 0f);

        var layout = stack.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.spacing = 4f;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = stack.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // The icon sits on its own canvas so the text's fading never hides it.
        var iconCanvas = new GameObject("MouseIconCanvas", typeof(RectTransform));
        iconCanvas.transform.SetParent(transform, false);
        var iconRoot = iconCanvas.AddComponent<Canvas>();
        iconRoot.renderMode = RenderMode.ScreenSpaceOverlay;
        iconRoot.sortingOrder = 101;
        var iconScaler = iconCanvas.AddComponent<CanvasScaler>();
        iconScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        iconScaler.referenceResolution = new Vector2(1920f, 1080f);
        iconScaler.matchWidthOrHeight = 0.5f;
        icon = MouseButtonIcon.Build(iconCanvas.transform, iconOffset, iconScale);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        titleText = CreateText(stack.transform, "Title", font, titleFontSize, titleColor);
        hintText = CreateText(stack.transform, "Hint", font, hintFontSize, hintColor);
    }

    private static Text CreateText(Transform parent, string name, Font font, int size, Color color)
    {
        var textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);

        var text = textObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.raycastTarget = false;

        // A soft dark edge keeps white text readable over both the pale ground and dark tops.
        var shadow = textObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        return text;
    }
}
