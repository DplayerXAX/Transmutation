using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public sealed class Bloodstone : Creature
{
    public override FurnaceIngredient IngredientKind => FurnaceIngredient.Bloodstone;
    public override bool CanBeConsumed => false;
    protected override void InitializeCreature()
    {
        SetCreatureName("Bloodstone");
        SetResolvedPolarity(CreaturePolarity.None);
        SetFoodAndDiet(FoodTag.Matter, FoodTag.None);
        ConfigureLifespan(300f, 0f);
        ShowHeatGlow();
    }
    protected override void TickCreature(float dt) { }

    // Held: left click draws heat out of the creature in front; the stone glows red with what it holds.
    [Header("Held Heat Draw")]
    [Tooltip("How far in front of the player the stone can draw heat from, in metres.")]
    [Min(0.5f)] [SerializeField] private float drawRange = 4f;
    [Tooltip("Most Heat taken from the target with one click.")]
    [Min(0f)] [SerializeField] private float drawAmount = 15f;
    [Tooltip("Seconds between two draws.")]
    [Min(0.1f)] [SerializeField] private float drawCooldown = 1f;
    [Tooltip("Heat at which the stone glows at full red.")]
    [Min(1f)] [SerializeField] private float fullGlowHeat = 60f;
    private float nextDrawTime;
    private Renderer[] glowRenderers;
    private MaterialPropertyBlock glowBlock;

    public override bool CanUseWhileCarried => !IsDead;
    public override string CarriedPrompt => IsDead ? null : "[LMB] Draw heat";
    public override void ReceiveInteraction(CreatureInteraction interaction)
    {
        if (!IsCarried || IsDead || Time.time < nextDrawTime || Carrier.CarryCamera == null) return;
        Transform eye = Carrier.CarryCamera.transform;
        Vector3 direction = interaction.Direction.sqrMagnitude > 1e-4f ? interaction.Direction.normalized : eye.forward;
        Creature source = CreatureAim.Find(gameObject.scene.GetPhysicsScene(), new Ray(eye.position, direction),
            drawRange, ~(1 << 2), Carrier, out _);
        if (source == null || source == this || source.IsDead || source.Heat <= 0f) return;
        nextDrawTime = Time.time + drawCooldown;
        float taken = Mathf.Min(drawAmount, source.Heat);
        source.SetHeat(source.Heat - taken);
        AddHeat(taken);
    }

    protected override void OnHeatChanged() => ShowHeatGlow();

    // Tints every renderer toward glowing red; one property block, only when Heat changes.
    private void ShowHeatGlow()
    {
        if (glowRenderers == null) glowRenderers = GetComponentsInChildren<Renderer>();
        if (glowBlock == null) glowBlock = new MaterialPropertyBlock();
        float glow = Mathf.Clamp01(Heat / fullGlowHeat);
        foreach (Renderer r in glowRenderers)
        {
            if (r == null || r.sharedMaterial == null) continue;
            Material m = r.sharedMaterial;
            r.GetPropertyBlock(glowBlock);
            if (m.HasProperty("_BaseColor")) glowBlock.SetColor("_BaseColor", Color.Lerp(m.GetColor("_BaseColor"), new Color(1f, 0.15f, 0.08f), glow * 0.7f));
            if (m.HasProperty("_EmissionColor")) glowBlock.SetColor("_EmissionColor", m.GetColor("_EmissionColor") + new Color(1f, 0.12f, 0.05f) * glow * 2.5f);
            r.SetPropertyBlock(glowBlock);
        }
    }
}
