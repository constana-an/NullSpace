using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Cinematic v2 aerial perspective (Hidden/NullSpace/SanctuaryAtmosphere), injected only into the Sanctuary player
    /// camera from <see cref="RenderPipelineManager.beginCameraRendering"/>, so no renderer asset changes. Parameters come
    /// from <see cref="SanctuaryLook"/>; with zero density nothing is enqueued.
    /// </summary>
    public sealed class SanctuaryAtmosphere : MonoBehaviour
    {
        static readonly int s_Cool = Shader.PropertyToID("_AtmoCool");
        static readonly int s_Warm = Shader.PropertyToID("_AtmoWarm");
        static readonly int s_Sun = Shader.PropertyToID("_AtmoSun");
        static readonly int s_Params = Shader.PropertyToID("_AtmoParams");
        static readonly int s_Params2 = Shader.PropertyToID("_AtmoParams2");

        Camera m_Camera;
        Material m_Material;
        Pass m_Pass;
        float m_Strength;

        public void Bind(Camera camera)
        {
            m_Camera = camera;
            var shader = Resources.Load<Shader>("Sanctuary/SanctuaryAtmosphere");
            if (!shader || !shader.isSupported) { Debug.LogWarning("[SanctuaryLook] atmosphere shader unavailable"); return; }
            m_Material = CoreUtils.CreateEngineMaterial(shader);
            m_Pass = new Pass(m_Material) { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
            if (m_Camera) m_Camera.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
            RenderPipelineManager.beginCameraRendering += Enqueue;
        }

        public void Set(Color cool, Color warm, Vector3 toSun, Vector4 p, Vector4 p2)
        {
            if (!m_Material) return;
            m_Material.SetColor(s_Cool, cool);
            m_Material.SetColor(s_Warm, warm);
            m_Material.SetVector(s_Sun, toSun.normalized);
            m_Material.SetVector(s_Params, p);
            m_Material.SetVector(s_Params2, p2);
            m_Strength = p.y * p.z;
        }

        void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (m_Pass == null || camera != m_Camera || m_Strength <= 0) return;
            var data = camera.GetUniversalAdditionalCameraData();
            if (data == null || data.scriptableRenderer == null) return;
            m_Pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            data.scriptableRenderer.EnqueuePass(m_Pass);
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            CoreUtils.Destroy(m_Material);
        }

        sealed class Pass : ScriptableRenderPass
        {
            readonly Material m_Material;
            class Data { public Material material; }

            public Pass(Material material)
            {
                m_Material = material;
                requiresIntermediateTexture = true;
                profilingSampler = new ProfilingSampler("Sanctuary Atmosphere");
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;
                using var builder = renderGraph.AddRasterRenderPass<Data>("Sanctuary Atmosphere", out var data, profilingSampler);
                data.material = m_Material;
                if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc((Data d, RasterGraphContext ctx) =>
                    ctx.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3));
            }
        }
    }
}
