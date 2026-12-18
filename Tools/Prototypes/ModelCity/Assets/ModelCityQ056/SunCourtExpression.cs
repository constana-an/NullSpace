using UnityEngine;

// Light and materials are feedback only. This component never owns support or progression.
public sealed class SunCourtExpression : MonoBehaviour
{
    public ModelCityQ06 sun;
    public Light practical;
    public MeshRenderer finalSurface;
    public Transform rootHead;
    MaterialPropertyBlock block;
    float settleAge;
    bool prev;
    public void RestoreCue(){
       prev=sun.ActiveBridge;
       settleAge=prev?.52f:0f;
       UpdateCue(0);
    }
    public void UpdateCue(float dt){
       if(block==null)block=new MaterialPropertyBlock();
       var shadow=sun.ActiveBridge;
       var opened=shadow&&!prev;
       if(opened)settleAge=0;
       if(shadow)settleAge=Mathf.Min(.52f,settleAge+dt);
       else settleAge=0f;
       var alpha=sun.Moving?Mathf.InverseLerp(50f,12f,sun.VisualDegrees):(sun.State.angle==ModelCityQ06.Detent.High?0:sun.State.angle==ModelCityQ06.Detent.Middle?.56f:1f);
       practical.intensity=Mathf.Lerp(.23f,1.36f,alpha);
       // A directional edge sweep is a light response only: legible end to end as soon as the real bridge exists.
       block.SetFloat("_JoinGlow",shadow?1-Mathf.SmoothStep(0,1,settleAge/.52f):0);
       block.SetFloat("_InkProgress",shadow?Mathf.SmoothStep(0,1,settleAge/.52f):0);
       finalSurface.SetPropertyBlock(block);
       prev=shadow;
    }
}
