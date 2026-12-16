using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace NullSpace.Playtests
{
    // Local to the dressed garden. In particular the framing views and the
    // summit window must not shade an already rendered picture a second time.
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class C8ContactShade : MonoBehaviour
    {
        public Camera viewer;
        public Material material;
        ContactPass pass;

        void OnEnable() => RenderPipelineManager.beginCameraRendering += BeginCamera;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= BeginCamera;

        void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera!=viewer || camera.orthographic || !material ||
                GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset pipeline) return;
            // A plain PF_Player uses the pipeline default renderer.
            var renderer=camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)
                ? data.scriptableRenderer : pipeline.scriptableRenderer;
            if (renderer==null) return;
            pass ??= new ContactPass();
            pass.material=material;
            renderer.EnqueuePass(pass);
        }

        sealed class ContactPass : ScriptableRenderPass
        {
            public Material material;
            sealed class PassData { internal Material material; internal bool inStudy; }

            public ContactPass()
            {
                renderPassEvent=RenderPassEvent.BeforeRenderingTransparents;
                ConfigureInput(ScriptableRenderPassInput.Depth);
                requiresIntermediateTexture=true;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var targets=frame.Get<UniversalResourceData>();
                if (!targets.cameraDepthTexture.IsValid() || targets.isActiveTargetBackBuffer) return;
                using var builder=graph.AddRasterRenderPass<PassData>("Garden contact shade",out var data);
                data.material=material;
                var eye=frame.Get<UniversalCameraData>().camera.transform.position;
                data.inStudy=Mathf.Abs(eye.x-23.4f)<5 && Mathf.Abs(eye.z-19.7f)<5 &&
                    eye.y>7.9f && eye.y<12 && material.passCount>1;
                builder.UseTexture(targets.cameraDepthTexture,AccessFlags.Read);
                builder.SetRenderAttachment(targets.activeColorTexture,0,AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (PassData p,RasterGraphContext ctx) =>
                {
                    ctx.cmd.DrawProcedural(Matrix4x4.identity,p.material,0,MeshTopology.Triangles,3);
                    if(p.inStudy)
                        ctx.cmd.DrawProcedural(Matrix4x4.identity,p.material,1,MeshTopology.Triangles,3);
                });
            }
        }
    }
}
