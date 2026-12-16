using UnityEngine;
using static ATT.Route4;
namespace ATT {
public partial class ATTP4 {
    public LastLight lastLight;
}
public sealed class LastLight:MonoBehaviour {
    public const float Yaw=-6,Pitch=17.7f, Rest=-19.67f;
    public const int Segments=12;
    public Transform quay;
    public Renderer cliff;
    public Material[] stratum,original;
    bool sunset;
    internal void Dusk11(bool dusk){
        if(sunset==dusk)return;
        cliff.sharedMaterials=dusk?stratum:original;
        sunset=dusk;
    }
    public Transform[] lengths;
    public float sag {get;private set;}
    public float lengthError {get;private set;}
    public static Vector3 Block(int side)=>P(side*4.22f,17.5f,-4.55f);
    static Vector3 Knot(int side)=>P(side*3.08f,.56f,-.52f);
    // Fixed length hawser sampled along a bowed line. Both eyes stay on the moving hull.
    static Vector3 Point(Vector3 a,Vector3 b,float bow,int i){
        float x=i/(float)Segments;
        return Vector3.Lerp(a,b,x)-Vector3.up*(4*bow*x*(1-x));
    }
    float Chain(Vector3 a,Vector3 b,float bow,int first=-1){
        float len=0;
        for(int i=0;i<Segments;i++){
            var start=Point(a,b,bow,i);
            var v=Point(a,b,bow,i+1)-start;
            float d=v.magnitude;len+=d;
            if(first<0)continue;
            var t=lengths[first+i];
            t.SetPositionAndRotation(start,Quaternion.LookRotation(v));
            t.localScale=P(1,1,d+.014f);
        }
        return len;
    }
    public void Move(Afterlight p,float water,float phase,bool quiet){
        if(!quay.gameObject.activeInHierarchy)return;
        float lift=Mathf.Max(0,water+.03f-Rest);
        float wave=quiet?0:Mathf.Clamp01(lift)*Mathf.Sin(phase*1.67f);
        var center=quay.TransformPoint(P(0,29+Rest,-5.03f));
        var ship=p.boat;
        ship.SetPositionAndRotation(center+Vector3.up*(lift+.052f*wave),quay.rotation*Quaternion.Euler(0,90,wave*1.4f));
        lengthError=0;
        for(int i=0;i<2;i++){
            int side=i*2-1;
            var anchor=quay.TransformPoint(Block(side));
            var knot=Knot(side);
            var end=ship.position+ship.rotation*Quaternion.Euler(0,-90,0)*knot;
            float limit=Vector3.Distance(anchor,center+quay.rotation*knot);
            float lo=0,hi=lift>.0001f?limit:0;
            if(hi>0)for(int j=0;j<14;j++){
                float m=(lo+hi)*.5f;
                if(Chain(anchor,end,m)<limit)lo=m;else hi=m;
            }
            sag=(lo+hi)*.5f;
            float actual=Chain(anchor,end,sag,i*Segments);
            lengthError=Mathf.Max(lengthError,Mathf.Abs(limit-actual));
        }
        var v=ship.forward;
        Shader.SetGlobalVector("_Hull11",new Vector4(center.x,center.z,v.x,v.z));
    }
}
public partial class Afterlight {
    // Render a second view of the actual café. A dry-game save must never see
    // the noon water level, even if the offscreen pass is interrupted.
    float sampledAt=-1;
    Vector3 lastViewer;
    int priorDetail=-1;
    static Vector3 CafeEye(Vector3 viewer){
        var offset=new Vector3(viewer.x,viewer.y-.115f,Mathf.Clamp(3.10f+viewer.z,-2.35f,1.4f));
        return Meridian.Entry+Vector3.up*1.66f+Quaternion.Euler(7,77,0)*offset;
    }
    void Window11(){
        var e=Eye.transform;
        var pos=e.position;var rot=e.rotation;
        // Transform the observer, not the gaze, into the fixed aperture basis.
        // A turn in place changes only the screen coverage of the portal quad.
        var viewer=Quaternion.Inverse(bearing)*(pos-noon.position);
        if(priorDetail==coast.Detail7&&(viewer-lastViewer).sqrMagnitude<.000001f&&
            time>=sampledAt&&time-sampledAt<.04f)return;
        var half=noon.lossyScale*.5f;
        float depth=Mathf.Max(.58f,-viewer.z);
        float near=Eye.nearClipPlane;
        float scale=near/depth;
        var projection=Matrix4x4.Frustum((-half.x-viewer.x)*scale,(half.x-viewer.x)*scale,
            (-half.y-viewer.y)*scale,(half.y-viewer.y)*scale,near,Eye.farClipPlane);
        var target=Eye.targetTexture;var aspect=Eye.aspect;var fov=Eye.fieldOfView;
        var mask=Eye.cullingMask;var seaPos=S.sea.position;

        try{
            if(C.cafe.Raised)C.cafe.Rebuild(false);
            Switch(false);Eye.cullingMask&=~(1<<18);
            S.sea.position=P(0,-.12f,0);
            var q=Quaternion.Euler(7,77,0);
            // At normal viewing distance the centre ray lands on the End pose.
            // Keep the virtual eye clear of the back wall at the interaction limit.
            e.SetPositionAndRotation(CafeEye(viewer),q);
            Eye.targetTexture=noonRT;Eye.aspect=half.x/half.y;
            Eye.projectionMatrix=projection;
            coast.Draw7(time);
            Shader.SetGlobalFloat("_Day6",1);Shader.SetGlobalFloat("_Water7",0);
            Eye.Render();
            sampledAt=time;lastViewer=viewer;priorDetail=coast.Detail7;
        }finally{
            Eye.ResetProjectionMatrix();
            Eye.targetTexture=target;Eye.aspect=aspect;Eye.fieldOfView=fov;Eye.cullingMask=mask;
            e.SetPositionAndRotation(pos,rot);S.sea.position=seaPos;
            Switch(true);
        }
    }
}
}
