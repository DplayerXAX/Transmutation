using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Makes the cave lights (CaveReveal) and the player's own sight show every opaque object, not only terrain: underground,
/// the main camera draws the opaque objects once more with Capstone/Cave/ObjectLight, whatever their own material is.
/// Terrain and self-lit things opt out by using the pass tag UniversalForwardOnly. Transparent or vertex-moved materials
/// are not covered; those that matter include CaveReveal.hlsl themselves. Off above ground. Made by itself.
/// </summary>
public sealed class CaveObjectLight : MonoBehaviour
{
    public static bool On = true;
    /// <summary>How far the player's own sight reaches on objects, in times the cave's sight distance.</summary>
    public static float EyeReach = 2.4f;

    private static readonly int EyeId = Shader.PropertyToID("_CaveEyeLight");
    private static readonly int StrengthId = Shader.PropertyToID("_CaveObjectStrength");
    private LightPass pass;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        Shader.SetGlobalVector(EyeId, Vector4.zero);
        var go = new GameObject("Cave Object Light") { hideFlags = HideFlags.DontSave };
        DontDestroyOnLoad(go);
        go.AddComponent<CaveObjectLight>();
    }

    private void OnEnable() => RenderPipelineManager.beginCameraRendering += Begin;
    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Begin;
        Shader.SetGlobalVector(EyeId, Vector4.zero);
    }

    private void Begin(ScriptableRenderContext context, Camera camera)
    {
        Shader.SetGlobalFloat(StrengthId, On ? DarkTunnels.Darkness : 0f);
        if (!On || DarkTunnels.Darkness < 0.01f || camera != Camera.main) return;
        if (pass == null)
        {
            Shader shader = Shader.Find("Capstone/Cave/ObjectLight");
            if (shader == null) return;
            pass = new LightPass(shader) { renderPassEvent = RenderPassEvent.AfterRenderingOpaques };
        }
        Vector3 eye = camera.transform.position;
        // The fog's end is the sight distance while it is fully dark.
        float reach = Mathf.Min(RenderSettings.fogEndDistance, 5f) * EyeReach;
        Shader.SetGlobalVector(EyeId, new Vector4(eye.x, eye.y, eye.z, reach));
        camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
    }

    private sealed class LightPass : ScriptableRenderPass
    {
        private static readonly ShaderTagId Forward = new ShaderTagId("UniversalForward");
        private readonly Shader shader;

        public LightPass(Shader s) { shader = s; }

        private class Data { public RendererListHandle list; }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var rendering = frame.Get<UniversalRenderingData>();
            var camera = frame.Get<UniversalCameraData>();
            var resources = frame.Get<UniversalResourceData>();
            var desc = new RendererListDesc(Forward, rendering.cullResults, camera.camera)
            {
                renderQueueRange = RenderQueueRange.opaque,
                sortingCriteria = SortingCriteria.OptimizeStateChanges,
                overrideShader = shader,
                overrideShaderPassIndex = 0,
            };
            using (var builder = graph.AddRasterRenderPass<Data>("Cave Object Light", out Data data))
            {
                data.list = graph.CreateRendererList(desc);
                builder.UseRendererList(data.list);
                builder.SetRenderAttachment(resources.activeColorTexture, 0);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                builder.SetRenderFunc(static (Data d, RasterGraphContext c) => c.cmd.DrawRendererList(d.list));
            }
        }
    }
}
