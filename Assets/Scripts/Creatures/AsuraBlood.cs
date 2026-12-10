using UnityEngine;

/// <summary>Neutral pickup; donor color is data, never the pickup's combat allegiance.</summary>
[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public sealed class AsuraBlood : Creature
{
    private const float GroundLifetime = 35f;
    private static readonly int CenterId = Shader.PropertyToID("_Center");
    [SerializeField] private CreaturePolarity donorPolarity = CreaturePolarity.Light;
    private bool used;
    private bool applying;
    private MaterialPropertyBlock tint;
    private Renderer bloodRenderer;
    private Vector3 lastCenter;
    public CreaturePolarity DonorPolarity => donorPolarity;
    public bool Used => used;
    public override bool Invulnerable => true;
    public override bool CanBeCarried => false;
    public override bool CanBeCaptured => false;
    public override bool CanBeConsumed => false;
    public override string InteractionPrompt => used || IsDead ? null : $"Coat with {donorPolarity} blood";

    protected override void InitializeCreature()
    {
        SetCreatureName("Asura Blood");
        SetFoodAndDiet(FoodTag.None, FoodTag.None);
        SetResolvedPolarity(CreaturePolarity.None);
        ConfigureLifespan(300f, 0f);
        RefreshColor();
        // Spawn cleanup runs even when distance culling suspends creature ticks.
        Destroy(gameObject, GroundLifetime);
    }
    protected override void TickCreature(float dt) { }
    public void SetDonor(CreaturePolarity donor)
    {
        if (donor != CreaturePolarity.Light && donor != CreaturePolarity.Dark)
            throw new System.ArgumentOutOfRangeException(nameof(donor));
        donorPolarity = donor;
        RefreshColor();
    }
    private void RefreshColor()
    {
        if (bloodRenderer == null) bloodRenderer = GetComponentInChildren<Renderer>();
        if (bloodRenderer == null) return;
        tint ??= new MaterialPropertyBlock();
        Color color = AsuraBloodPalette.For(donorPolarity);
        tint.SetColor("_BaseColor", color);
        tint.SetColor("_LineColor", Color.Lerp(color, Color.white, 0.65f));
        tint.SetColor("_InnerColor", color * 0.35f);
        ApplyContourCenter(bloodRenderer.transform.position);
    }

    private void LateUpdate()
    {
        if (bloodRenderer != null && bloodRenderer.transform.position != lastCenter)
            ApplyContourCenter(bloodRenderer.transform.position);
    }

    private void ApplyContourCenter(Vector3 position)
    {
        lastCenter = position;
        tint.SetVector(CenterId, position - Vector3.up * 0.07f);
        bloodRenderer.SetPropertyBlock(tint);
    }
    public override void ReceiveInteraction(CreatureInteraction interaction)
    {
        if (interaction.Source == null) return;
        var interactor = interaction.Source.GetComponent<PlayerCreatureInteractor>();
        if (interactor != null) TryCoat(interactor);
    }
    public bool TryCoat(PlayerCreatureInteractor interactor)
    {
        if (used || applying || !IsCombatActive || interactor == null || !interactor.CanInteractWithBlood(this)) return false;
        var player = interactor.PlayerStats;
        if (player == null) return false;
        bool applied;
        applying = true;
        try { applied = player.TryApplyBlood(donorPolarity); }
        finally { applying = false; }
        if (!applied) return false;
        // Claim immediately; Destroy is deferred, so a second input in this frame must fail.
        used = true;
        gameObject.SetActive(false);
        Destroy(gameObject);
        return true;
    }
}
