using UnityEngine;
using UnityEngine.Rendering;
namespace ATT {
    // The sea bed roofs and the low-detail backdrop belong to other views.
    // Suppress only their drawing, only for the main camera during this pass.
    public sealed class RivieraVista : MonoBehaviour {
        public Camera eye;
        public Renderer[] substitutes;
        bool[] prior;
        bool active;
        void OnEnable(){
            RenderPipelineManager.beginCameraRendering+=Before;
            RenderPipelineManager.endCameraRendering+=After;
        }
        void OnDisable(){
            RenderPipelineManager.beginCameraRendering-=Before;
            RenderPipelineManager.endCameraRendering-=After;
            Restore();
        }
        void Before(ScriptableRenderContext context,Camera camera){
            if(camera!=eye||substitutes==null)return;
            Restore();
            var p=camera.transform.position;
            bool slope=p.x>=24&&p.x<=168&&Mathf.Abs(p.z-84)<=15&&p.y>=7.1f;
            bool canal=p.x>=148&&p.x<=244&&p.z>=80&&p.z<=148&&p.y>=20;
            float level=Shader.GetGlobalFloat("_Water7");
            bool tower=level<=-6.95f&&((p.x>=212&&p.x<=254&&p.z>=47&&p.z<=81&&p.y>7)||
                (p.x>=-107&&p.x<=-68&&p.z>=-146&&p.z<=-106&&p.y>-7)||
                (p-Route4.Coast(79,-6,-6)).sqrMagnitude<1);
            if(!tower&&((!slope&&!canal)||Mathf.Abs(level+7)>.02f))return;
            if(prior==null||prior.Length!=substitutes.Length)prior=new bool[substitutes.Length];
            active=true;
            for(int i=0;i<substitutes.Length;i++){
                var r=substitutes[i];
                if(!r)continue;
                prior[i]=r.forceRenderingOff;
                // The submerged high street and its clock must rise into view during the ebb.
                if(!tower||r.transform.parent.name=="7 | Towers")r.forceRenderingOff=true;
            }
        }
        void After(ScriptableRenderContext context,Camera camera){
            if(camera==eye)Restore();
        }
        void Restore(){
            if(!active)return;
            for(int i=0;i<substitutes.Length;i++)if(substitutes[i])substitutes[i].forceRenderingOff=prior[i];
            active=false;
        }
    }
}
