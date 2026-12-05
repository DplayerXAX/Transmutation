using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Draws the ray-marched water blobs (GravityWell, shader Capstone/World/GravityWater) at half resolution and lays the
/// picture over the frame, before the other transparent things. The blobs were about half the frame cost in water views
/// (fill bound), and a half-size picture costs about a quarter. Same shader (its WaterHalfRes pass); while this is on, the
/// material's full-size UniversalForward pass is switched off for that camera. Approved by Daniel 2026-12-05.
/// Only the game and scene view cameras use it; other cameras keep the full-size pass. Made by itself.
/// </summary>
public sealed class WaterHalfRes : MonoBehaviour
{
    /// <summary>On (default): half-size water. Off: the old full-size pass.</summary>
    public static bool On = true;
    /// <summary>Size of the water picture, times the camera's.</summary>
    public static float Scale = 0.5f;

    private HalfPass pass;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var go = new GameObject("Water Half Res") { hideFlags = HideFlags.DontSave };
        DontDestroyOnLoad(go);
        go.AddComponent<WaterHalfRes>();
    }

    private void OnEnable() => RenderPipelineManager.beginCameraRendering += Begin;
    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Begin;
        if (GravityWell.SharedMaterial != null) GravityWell.SharedMaterial.SetShaderPassEnabled("UniversalForward", true);
    }

    private void Begin(ScriptableRenderContext context, Camera camera)
    {
        Material water = GravityWell.SharedMaterial;
        if (water == null) return;
        bool use = On && (camera.cameraType == CameraType.Game || camera.cameraType == CameraType.SceneView)
                   && (camera.hideFlags & HideFlags.DontSave) == 0; // not the mirror pool camera (water is hidden there anyway)
        if (use && pass == null)
        {
            Shader composite = Shader.Find("Hidden/Capstone/WaterHalfResComposite");
            if (composite == null) use = false;
            else pass = new HalfPass(CoreUtils.CreateEngineMaterial(composite)) { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
        }
        UniversalAdditionalCameraData data = use ? camera.GetUniversalAdditionalCameraData() : null;
        if (data == null || data.scriptableRenderer == null) use = false;
        water.SetShaderPassEnabled("UniversalForward", !use);
        if (!use) return;
        pass.ConfigureInput(ScriptableRenderPassInput.Color | ScriptableRenderPassInput.Depth);
        data.scriptableRenderer.EnqueuePass(pass);
    }

    private sealed class HalfPass : ScriptableRenderPass
    {
        private static readonly ShaderTagId Tag = new ShaderTagId("WaterHalfRes");
        private readonly Material composite;

        public HalfPass(Material m) { composite = m; }

        private class DrawData { public RendererListHandle list; }
        private class CompositeData { public TextureHandle source; public Material material; }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var rendering = frame.Get<UniversalRenderingData>();
            var camera = frame.Get<UniversalCameraData>();
            var resources = frame.Get<UniversalResourceData>();

            RenderTextureDescriptor desc = camera.cameraTargetDescriptor;
            desc.width = Mathf.Max(1, Mathf.RoundToInt(desc.width * Scale));
            desc.height = Mathf.Max(1, Mathf.RoundToInt(desc.height * Scale));
            desc.depthStencilFormat = GraphicsFormat.None;
            desc.depthBufferBits = 0;
            desc.msaaSamples = 1;
            desc.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat; // needs alpha (cover) and HDR glow
            TextureHandle half = UniversalRenderer.CreateRenderGraphTexture(graph, desc, "Water half res", false, FilterMode.Bilinear);

            var listDesc = new RendererListDesc(Tag, rendering.cullResults, camera.camera)
            {
                renderQueueRange = RenderQueueRange.transparent,
                sortingCriteria = SortingCriteria.CommonTransparent,
            };
            using (var builder = graph.AddRasterRenderPass<DrawData>("Water half res", out DrawData data))
            {
                data.list = graph.CreateRendererList(listDesc);
                builder.UseRendererList(data.list);
                builder.UseAllGlobalTextures(true); // scene depth and the opaque picture
                builder.SetRenderAttachment(half, 0);
                builder.SetRenderFunc(static (DrawData d, RasterGraphContext c) =>
                {
                    c.cmd.ClearRenderTarget(false, true, Color.clear);
                    c.cmd.DrawRendererList(d.list);
                });
            }
            using (var builder = graph.AddRasterRenderPass<CompositeData>("Water half res composite", out CompositeData data))
            {
                data.source = half;
                data.material = composite;
                builder.UseTexture(half);
                builder.SetRenderAttachment(resources.activeColorTexture, 0);
                builder.SetRenderFunc(static (CompositeData d, RasterGraphContext c) =>
                    Blitter.BlitTexture(c.cmd, d.source, new Vector4(1f, 1f, 0f, 0f), d.material, 0));
            }
        }
    }
}
