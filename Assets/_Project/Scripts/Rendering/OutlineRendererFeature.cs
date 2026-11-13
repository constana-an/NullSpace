using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Screen-space Navy outline (GDD 5.1 / C.5, VerticalSlice_v0.2_Plan §4.2), Render Graph only.
    /// 1. Mask pass: renderers on <see cref="ExcludeRenderingLayer"/> (glass, membranes) are drawn depth-tested into an
    ///    R8 mask so they neither get lines nor cause them.
    /// 2. Edge pass: a full-screen triangle reads the depth and normals prepass textures and alpha-blends Navy lines
    ///    onto the camera colour before transparents (so glass tints lines behind it and the HUD is never outlined).
    /// Settings come from the <see cref="NullSpaceOutline"/> volume component; when it is inactive nothing is
    /// enqueued and no normals prepass is requested.
    /// Comic edges (<see cref="NullSpaceOutline.comicEdges"/>, chapter 3 trial): an extra R8 ink mask is filled from
    /// renderers with a <c>NullSpaceInkMask</c> pass (the light shaft), and the edge pass is compiled with _COMIC_EDGES.
    /// </summary>
    public sealed class OutlineRendererFeature : ScriptableRendererFeature
    {
        /// <summary>Rendering layer bit for "never outline" (bit 1; bit 0 is Default).</summary>
        public const uint ExcludeRenderingLayer = 1u << 1;

        public const string ShaderName = "NullSpace/SHD_Stylized_Outline";

        [SerializeField] Shader shader;

        Material m_Material;
        OutlinePass m_Pass;

        public override void Create()
        {
            if (shader == null) shader = Shader.Find(ShaderName);
            if (shader == null) return;
            m_Material = CoreUtils.CreateEngineMaterial(shader);
            m_Pass = new OutlinePass(m_Material) { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (m_Pass == null) return;
            CameraType type = renderingData.cameraData.cameraType;
            if (type != CameraType.Game && type != CameraType.SceneView) return;
            var settings = VolumeManager.instance.stack.GetComponent<NullSpaceOutline>();
            if (settings == null || !settings.IsActive()) return;
            m_Pass.Settings = settings;
            m_Pass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            renderer.EnqueuePass(m_Pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(m_Material);
        }

        sealed class OutlinePass : ScriptableRenderPass
        {
            static readonly int s_Params = Shader.PropertyToID("_OutlineParams");
            static readonly int s_Fade = Shader.PropertyToID("_OutlineFade");
            static readonly int s_Color = Shader.PropertyToID("_OutlineColor");
            static readonly int s_Mask = Shader.PropertyToID("_OutlineMask");
            static readonly int s_InkMask = Shader.PropertyToID("_InkMask");
            static readonly ShaderTagId s_InkTag = new ShaderTagId("NullSpaceInkMask");
            const string ComicKeyword = "_COMIC_EDGES";

            static readonly List<ShaderTagId> s_Tags = new List<ShaderTagId>
            {
                new ShaderTagId("UniversalForward"), new ShaderTagId("UniversalForwardOnly"), new ShaderTagId("SRPDefaultUnlit"),
            };

            readonly Material m_Material;
            public NullSpaceOutline Settings;

            public OutlinePass(Material material)
            {
                m_Material = material;
                requiresIntermediateTexture = true; // we read depth/normals and blend onto colour, never the backbuffer
                profilingSampler = new ProfilingSampler("NullSpace Outline");
            }

            class MaskData
            {
                public RendererListHandle list;
            }

            class EdgeData
            {
                public Material material;
                public TextureHandle mask;
                public TextureHandle ink;
                public bool comic;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                var camera = frameData.Get<UniversalCameraData>();
                var rendering = frameData.Get<UniversalRenderingData>();
                var lights = frameData.Get<UniversalLightData>();
                if (resources.isActiveTargetBackBuffer) return;

                var desc = renderGraph.GetTextureDesc(resources.activeColorTexture);
                desc.name = "_OutlineMask";
                desc.colorFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm;
                desc.depthBufferBits = DepthBits.None;
                desc.msaaSamples = MSAASamples.None;
                desc.clearBuffer = true;
                desc.clearColor = Color.clear;
                desc.filterMode = FilterMode.Point;
                TextureHandle mask = renderGraph.CreateTexture(desc);

                using (var builder = renderGraph.AddRasterRenderPass<MaskData>("NullSpace Outline Mask", out var data, profilingSampler))
                {
                    var draw = RenderingUtils.CreateDrawingSettings(s_Tags, rendering, camera, lights, SortingCriteria.CommonOpaque);
                    draw.overrideMaterial = m_Material;
                    draw.overrideMaterialPassIndex = 1;
                    var filter = new FilteringSettings(RenderQueueRange.all) { renderingLayerMask = ExcludeRenderingLayer };
                    data.list = renderGraph.CreateRendererList(new RendererListParams(rendering.cullResults, draw, filter));
                    builder.UseRendererList(data.list);
                    builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    builder.SetRenderFunc((MaskData d, RasterGraphContext ctx) => ctx.cmd.DrawRendererList(d.list));
                }

                bool comic = Settings.comicEdges.value;
                TextureHandle ink = TextureHandle.nullHandle;
                if (comic)
                {
                    desc.name = "_InkMask";
                    ink = renderGraph.CreateTexture(desc);
                    using (var builder = renderGraph.AddRasterRenderPass<MaskData>("NullSpace Ink Mask", out var data, profilingSampler))
                    {
                        var draw = RenderingUtils.CreateDrawingSettings(s_InkTag, rendering, camera, lights, SortingCriteria.CommonTransparent);
                        var filter = new FilteringSettings(RenderQueueRange.all);
                        data.list = renderGraph.CreateRendererList(new RendererListParams(rendering.cullResults, draw, filter));
                        builder.UseRendererList(data.list);
                        builder.SetRenderAttachment(ink, 0, AccessFlags.Write);
                        builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                        builder.SetRenderFunc((MaskData d, RasterGraphContext ctx) => ctx.cmd.DrawRendererList(d.list));
                    }
                }

                float height = camera.cameraTargetDescriptor.height;
                float halfWidthPx = Settings.width.value * (height / 1080f);
                m_Material.SetVector(s_Params, new Vector4(halfWidthPx, Settings.depthThreshold.value,
                    Mathf.Cos(Settings.normalThreshold.value * Mathf.Deg2Rad), 0f));
                m_Material.SetVector(s_Fade, new Vector4(Settings.fadeStart.value,
                    Mathf.Max(Settings.fadeEnd.value, Settings.fadeStart.value + 0.01f), Settings.farStrength.value, 0f));
                // _OutlineColor is not a declared material property, so SetColor passes it through unconverted: the
                // Art styles' line colour has always been the sRGB value read as linear (a lighter navy, tuned that
                // way). Comic ink must be the palette's display colour, so it is converted here, in comic mode only.
                Color lineColor = Settings.color.value;
                if (comic && QualitySettings.activeColorSpace == ColorSpace.Linear) lineColor = lineColor.linear;
                m_Material.SetColor(s_Color, lineColor);

                using (var builder = renderGraph.AddRasterRenderPass<EdgeData>("NullSpace Outline Edges", out var data, profilingSampler))
                {
                    data.material = m_Material;
                    data.mask = mask;
                    data.ink = ink;
                    data.comic = comic;
                    builder.UseTexture(mask, AccessFlags.Read);
                    if (comic) builder.UseTexture(ink, AccessFlags.Read);
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    if (resources.cameraNormalsTexture.IsValid()) builder.UseTexture(resources.cameraNormalsTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc((EdgeData d, RasterGraphContext ctx) =>
                    {
                        d.material.SetTexture(s_Mask, d.mask);
                        if (d.comic)
                        {
                            d.material.EnableKeyword(ComicKeyword);
                            d.material.SetTexture(s_InkMask, d.ink);
                        }
                        else d.material.DisableKeyword(ComicKeyword);
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3);
                    });
                }
            }
        }
    }
}
