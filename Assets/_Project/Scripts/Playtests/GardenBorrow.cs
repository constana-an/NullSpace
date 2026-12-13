using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.Playtests
{
    public sealed partial class GardenM1
    {
        // Only the window camera sees these render-only copies. Physics stays on the real groups.
        const int SillLayer=25, FarCopy=26, NearCopy=27, TowerLayer=28, TerraceLayer=29;
        Camera borrowCamera;
        MeshRenderer sill;
        GameObject borrowRoot;
        Material borrowMaterial;
        RenderTexture opposite;
        float borrowMix;

        void PrepareBorrow()
        {
            sill=parts["Study"].GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="H02 / sill cloud");
            sill.gameObject.layer=SillLayer;
            sill.enabled=false;
            borrowMaterial=sill.material;
            borrowRoot=new GameObject("H02 / optical models");
            borrowRoot.SetActive(false);
            foreach(string key in new[]{"Far","Peak","Summit","PineGarden"}){
                bool far=key=="Far";
                var source=parts[key];
                var instance=Instantiate(source.transform.GetChild(0).gameObject,borrowRoot.transform,false);
                var originals=source.transform.GetChild(0).GetComponentsInChildren<MeshRenderer>(true);
                var copies=instance.GetComponentsInChildren<MeshRenderer>(true);
                for(int i=0;i<copies.Length;i++){
                    var r=copies[i];
                    originals[i].gameObject.layer=far?TowerLayer:TerraceLayer;
                    r.gameObject.layer=far?FarCopy:NearCopy;
                    r.lightmapIndex=originals[i].lightmapIndex;
                    r.lightmapScaleOffset=originals[i].lightmapScaleOffset;
                    r.shadowCastingMode=ShadowCastingMode.Off;
                }
                if(far){
                    instance.transform.localPosition=Datum+(instance.transform.localPosition-Datum)/Expansion;
                    instance.transform.localScale/=Expansion;
                }
            }
            cam.cullingMask&=~((1<<FarCopy)|(1<<NearCopy));
            borrowCamera=new GameObject("H02 / opposite view").AddComponent<Camera>();
            borrowCamera.enabled=false;
            borrowCamera.GetUniversalAdditionalCameraData().renderShadows=false;
            opposite=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32){wrapMode=TextureWrapMode.Clamp};
            borrowMaterial.SetTexture("_Opposite",opposite);
        }

        void DrawBorrow(Vector3 eye,Vector3 forward)
        {
            sill.enabled=false;
            borrowMix=0;
            if(zone>3 || eye.z<=19.55f || eye.z>=22.18f || eye.y<9.1f ||
                Mathf.Abs(eye.x-23.4f)>1.48f || forward.z<-.85f)return;
            float near=Mathf.SmoothStep(0,1,Mathf.InverseLerp(19.55f,22.18f,eye.z));
            if(!summit)near*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.04f,1.48f,Mathf.Abs(eye.x-23.4f)));
            borrowMix=summit?1-near:near;
            if(borrowMix<=.0001f)return;

            borrowCamera.CopyFrom(cam);
            borrowCamera.enabled=false;
            borrowCamera.transform.SetPositionAndRotation(eye,cam.transform.rotation);
            borrowCamera.targetTexture=opposite;
            borrowCamera.aspect=cam.aspect;
            borrowCamera.cullingMask=(cam.cullingMask & ~((1<<SillLayer)|(1<<TowerLayer)|(1<<TerraceLayer))) |
                (1<<(summit?FarCopy:NearCopy));
            borrowRoot.SetActive(true);
            try {borrowCamera.Render();}
            finally {borrowRoot.SetActive(false);}
            borrowMaterial.SetFloat("_Near",near);
            borrowMaterial.SetFloat("_Inside",summit?1f:0f);
            sill.enabled=true;
        }

        void DisposeBorrow()
        {
            if(borrowCamera){borrowCamera.targetTexture=null;Destroy(borrowCamera.gameObject);}
            if(opposite){opposite.Release();Destroy(opposite);}
            if(borrowRoot)Destroy(borrowRoot);
            if(borrowMaterial)Destroy(borrowMaterial);
        }
    }
}
