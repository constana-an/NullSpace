using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NullSpace.Playtests
{
    public sealed partial class GardenM1
    {
        public Material morning;
        Camera canopy;
        RenderTexture dayView;
        MeshRenderer waterSkin;
        bool shoreValid;
        int shoreCount;
        Vector3 lastBankEye,lastBankForward;
        void PrepareShore()
        {
            waterSkin=parts["Garden"].GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name.Contains("_D05_"));
            canopy=new GameObject("C8 / lake bank").AddComponent<Camera>();
            canopy.enabled=false;
            canopy.GetUniversalAdditionalCameraData().renderShadows=false;
            canopy.clearFlags=CameraClearFlags.Skybox;
            canopy.cullingMask=cam.cullingMask;
            canopy.nearClipPlane=.04f;canopy.farClipPlane=136;
            canopy.allowMSAA=false;canopy.allowHDR=false;
            dayView=new RenderTexture(896,504,24,RenderTextureFormat.ARGB32);
            dayView.wrapMode=TextureWrapMode.Clamp;
            canopy.targetTexture=dayView;
            pool.SetTexture("_Canopy",dayView);
        }
        void ReflectBank(Vector3 eye,Vector3 look)
        {
            if(!waterSkin.enabled || eye.y<=-.39f)return;
            GeometryUtility.CalculateFrustumPlanes(cam,lakePlanes);
            if(!GeometryUtility.TestPlanesAABB(lakePlanes,waterSkin.bounds))return;
            if(shoreValid && dayView.IsCreated() && (eye-lastBankEye).sqrMagnitude<.000001f &&
                (look-lastBankForward).sqrMagnitude<.000001f)return;
            Vector3 n=Vector3.up;
            Vector3 p=eye-n*(2*(eye.y+.45f));
            var rotation=Quaternion.LookRotation(Vector3.Reflect(look,n),-Vector3.Reflect(cam.transform.up,n));
            canopy.transform.SetPositionAndRotation(p,rotation);
            canopy.fieldOfView=cam.fieldOfView;canopy.aspect=cam.aspect;
            canopy.ResetProjectionMatrix();
            var view=canopy.worldToCameraMatrix;
            Vector3 nw=view.MultiplyVector(n),pt=view.MultiplyPoint(new Vector3(0,-.44f,0));
            canopy.projectionMatrix=canopy.CalculateObliqueMatrix(new Vector4(nw.x,nw.y,nw.z,-Vector3.Dot(nw,pt)));
            waterSkin.enabled=false;
            try {canopy.Render();}
            finally {waterSkin.enabled=true;}
            pool.SetMatrix("_DayVP",GL.GetGPUProjectionMatrix(canopy.projectionMatrix,true)*view);
            lastBankEye=eye;lastBankForward=look;shoreValid=true;shoreCount++;
        }
    }
}
