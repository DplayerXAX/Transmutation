using UnityEngine;

/// <summary>
/// Temporary stronger jumps from eating Mushroom Essence. While it lasts it adds its multiplier to the player's
/// influence (IPlayerInfluenceSource); when it ends the component removes itself and the influence is gone.
/// Eating more refreshes the time; the strongest multiplier wins.
/// </summary>
[RequireComponent(typeof(SmoothFirstPersonController))]
[DisallowMultipleComponent]
public sealed class JumpBoostEffect : MonoBehaviour, IPlayerInfluenceSource
{
    [SerializeField, Min(1f)] private float multiplier = 1f;
    [SerializeField, Min(0f)] private float remaining;
    private SmoothFirstPersonController controller;

    public float Multiplier => multiplier;
    public float Remaining => remaining;

    public object InfluenceKind => typeof(JumpBoostEffect);
    public void AddInfluence(ref PlayerInfluence influence)
    {
        if (remaining > 0f) influence.Jump *= multiplier;
    }

    public static JumpBoostEffect Apply(SmoothFirstPersonController target, float jumpMultiplier, float seconds)
    {
        if (float.IsNaN(jumpMultiplier) || float.IsInfinity(jumpMultiplier) || jumpMultiplier < 1f)
            throw new System.ArgumentOutOfRangeException(nameof(jumpMultiplier));
        if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f)
            throw new System.ArgumentOutOfRangeException(nameof(seconds));
        var effect = target.GetComponent<JumpBoostEffect>();
        if (effect == null) effect = target.gameObject.AddComponent<JumpBoostEffect>();
        effect.multiplier = Mathf.Max(effect.remaining > 0f ? effect.multiplier : 1f, jumpMultiplier);
        effect.remaining = Mathf.Max(effect.remaining, seconds);
        return effect;
    }

    private void OnEnable() => controller = GetComponent<SmoothFirstPersonController>();

    private void Update()
    {
        // Paused while the controller is off (meditation, cutscenes), like the honey effects.
        if (controller != null && !controller.enabled) return;
        remaining = Mathf.Max(0f, remaining - Time.deltaTime);
        if (remaining <= 0f) Destroy(this);
    }
}
