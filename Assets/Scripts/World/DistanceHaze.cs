using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Soft aerial perspective in the near and middle distance, on top of <see cref="AerialPerspective"/>'s linear fog
/// (which keeps the first few hundred metres clear and then hides the far edge). Things a hundred metres off lose a
/// little contrast and take on the haze colour, so the eye reads depth and the land feels bigger.
/// Drawn once per frame over the opaque picture (before transparents, so fire, glows and water keep their colour)
/// for one camera only. The pass is added from script, so no renderer asset changes.
/// Driven by <see cref="WorldDistanceHaze"/> in Scene_World. Shift+F5 turns it off and on in Play.
/// </summary>
public static class DistanceHaze
{
    public struct Settings
    {
        public Color colour;
        /// <summary>Most the haze can cover (0..1).</summary>
        public float strength;
        /// <summary>Metres of ground-level air for the haze to reach 63% of its strength.</summary>
        public float distance;
        /// <summary>No haze nearer than this (metres).</summary>
        public float nearClear;
        /// <summary>World height where the air has density 1, and the height over which it thins to 37%.</summary>
        public float groundHeight, scaleHeight;
    }

    /// <summary>Session switch (Shift+F5). Off (the default since 2026-12-05, Daniel found the haze murky): nothing is drawn.</summary>
    public static bool On;
    /// <summary>Shows the haze amount as grey instead (for checking the curve).</summary>
    public static bool Debug;
    /// <summary>Frames the haze pass was added to (for checks).</summary>
    public static int Drawn;
    /// <summary>Review shots: draw for this camera instead of the main camera (null = main).</summary>
    public static Camera ViewOverride;

    /// <summary>The camera the haze follows: the review camera if set, else the main camera.</summary>
    public static Camera View => ViewOverride != null ? ViewOverride : Camera.main;

    /// <summary>Shift+F5 flips <see cref="On"/>. Call once a frame from the driver.</summary>
    public static void PollToggle()
    {
        var keys = UnityEngine.InputSystem.Keyboard.current;
        if (keys != null && keys.f5Key.wasPressedThisFrame && keys.shiftKey.isPressed) On = !On;
    }

    private static Camera target;
    private static Settings settings;
    private static Material material;
    private static HazePass pass;
    private static bool hooked;

    private static readonly int ColourId = Shader.PropertyToID("_HazeColour");
    private static readonly int ParamsId = Shader.PropertyToID("_HazeParams");
    private static readonly int AirId = Shader.PropertyToID("_HazeAir");

    /// <summary>Draw the haze in this camera's view this frame and on (call every frame; the last call wins).</summary>
    public static void Show(Camera view, in Settings s)
    {
        target = view;
        settings = s;
        if (hooked) return;
        hooked = true;
        RenderPipelineManager.beginCameraRendering += BeginCamera;
    }

    public static void Hide() => target = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        target = null;
        On = false;
        Debug = false;
        ViewOverride = null;
    }

    private static void BeginCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!On || camera == null || camera != target || settings.strength <= 0.001f) return;
        UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
        if (data == null || data.scriptableRenderer == null) return;
        if (material == null)
        {
            Shader shader = Shader.Find("Hidden/Capstone/DistanceHaze");
            if (shader == null || !shader.isSupported) return;
            material = CoreUtils.CreateEngineMaterial(shader);
        }
        material.SetColor(ColourId, settings.colour);
        material.SetVector(ParamsId, new Vector4(Mathf.Clamp01(settings.strength), Mathf.Max(1f, settings.distance),
            Mathf.Max(0f, settings.nearClear), Debug ? 1f : 0f));
        // Below the ground level (pits, the basin floor) the air is a little thicker, but never more than twice.
        material.SetVector(AirId, new Vector4(settings.groundHeight, Mathf.Max(1f, settings.scaleHeight), 2f, 0f));
        pass ??= new HazePass();
        pass.material = material;
        data.scriptableRenderer.EnqueuePass(pass);
        Drawn++;
    }

    private sealed class HazePass : ScriptableRenderPass
    {
        internal Material material;

        private sealed class PassData
        {
            internal Material material;
            internal TextureHandle depth;
        }

        internal HazePass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var res = frameData.Get<UniversalResourceData>();
            if (material == null || !res.cameraDepthTexture.IsValid() || !res.activeColorTexture.IsValid()) return;
            using var builder = graph.AddRasterRenderPass<PassData>("Distance Haze", out var data);
            data.material = material;
            data.depth = res.cameraDepthTexture;
            builder.UseTexture(res.cameraDepthTexture, AccessFlags.Read);
            builder.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc((PassData d, RasterGraphContext ctx) =>
                Blitter.BlitTexture(ctx.cmd, d.depth, new Vector4(1f, 1f, 0f, 0f), d.material, 0));
        }
    }
}
