using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Capstone.Rendering
{
    /// <summary>
    /// URP Render Graph feature for <see cref="EchoSight"/>: while the device is on (or fading), turns the player
    /// camera's view into outlines within the echo radius, then draws nearby creatures as glowing silhouettes.
    /// Does nothing (no passes, no depth/normal requests) while the device is off.
    /// </summary>
    public sealed class EchoSightFeature : ScriptableRendererFeature
    {
        public Material material;
        public RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingPostProcessing;
        EchoPass pass;
        Material fallback;

        public override void Create() => pass = new EchoPass();

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var sight = EchoSight.Current;
            if (sight == null || !sight.IsVisible ||
                renderingData.cameraData.camera != sight.ViewCamera ||
                renderingData.cameraData.renderType == CameraRenderType.Overlay)
                return;
            var mat = material;
            if (mat == null)
            {
                if (fallback == null)
                {
                    var shader = Shader.Find("Capstone/Echo Sight");
                    if (shader != null) fallback = CoreUtils.CreateEngineMaterial(shader);
                }
                mat = fallback;
            }
            if (mat == null || mat.passCount < 2) return;
            pass.material = mat;
            pass.creatures = sight.CreatureRenderers;
            pass.renderPassEvent = injectionPoint;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(fallback);

        sealed class EchoPass : ScriptableRenderPass
        {
            internal Material material;
            internal IReadOnlyList<Renderer> creatures;
            readonly List<Renderer> drawList = new();

            sealed class CompositeData { internal Material material; internal TextureHandle source; }
            sealed class CreatureData { internal Material material; internal List<Renderer> renderers; }

            internal EchoPass()
            {
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var res = frameData.Get<UniversalResourceData>();
                if (res.isActiveTargetBackBuffer || !res.cameraDepthTexture.IsValid()) return;

                var desc = graph.GetTextureDesc(res.activeColorTexture);
                desc.name = "Echo Sight";
                desc.clearBuffer = false;
                desc.msaaSamples = MSAASamples.None;
                desc.bindTextureMS = false;
                desc.depthBufferBits = DepthBits.None;
                var dest = graph.CreateTexture(desc);

                using (var builder = graph.AddRasterRenderPass<CompositeData>("Echo Sight / Composite", out var data))
                {
                    data.material = material;
                    data.source = res.activeColorTexture;
                    builder.UseTexture(res.activeColorTexture, AccessFlags.Read);
                    builder.UseTexture(res.cameraDepthTexture, AccessFlags.Read);
                    if (res.cameraNormalsTexture.IsValid()) builder.UseTexture(res.cameraNormalsTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(dest, 0, AccessFlags.Write);
                    builder.SetRenderFunc((CompositeData d, RasterGraphContext ctx) =>
                        Blitter.BlitTexture(ctx.cmd, d.source, new Vector4(1, 1, 0, 0), d.material, 0));
                }

                drawList.Clear();
                if (creatures != null)
                    for (int i = 0; i < creatures.Count; i++)
                        if (creatures[i] != null) drawList.Add(creatures[i]);

                if (drawList.Count > 0)
                {
                    using var builder = graph.AddRasterRenderPass<CreatureData>("Echo Sight / Creatures", out var data);
                    data.material = material;
                    data.renderers = drawList;
                    builder.UseTexture(res.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(dest, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc((CreatureData d, RasterGraphContext ctx) =>
                    {
                        foreach (var r in d.renderers)
                        {
                            if (r == null) continue;
                            int subs = r is SkinnedMeshRenderer s && s.sharedMesh != null ? s.sharedMesh.subMeshCount
                                     : r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null ? f.sharedMesh.subMeshCount : 1;
                            for (int sub = 0; sub < subs; sub++) ctx.cmd.DrawRenderer(r, d.material, sub, 1);
                        }
                    });
                }

                res.cameraColor = dest;
            }
        }
    }
}
