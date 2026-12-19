using UnityEngine;

// Authored optical feedback only. All support, time and saves remain with the original controller.
public sealed class LinkedShadowProof : MonoBehaviour
{
    public ModelCityQ06 sun;
    public MeshRenderer nearInk,farInk;
    public bool workingLightPrint;
    public AnimationCurve easing=AnimationCurve.EaseInOut(0,0,1,1);
    MaterialPropertyBlock a,b;
    float residualAge;
    bool printing;
    public bool ActiveProjection {get;private set;}
    public float Progress {get;private set;}
    public bool LowerIsVisible=>nearInk.enabled&&farInk.enabled;
    public float NearTip=>nearInk.transform.position.z+nearInk.transform.localScale.z*.5f;
    public float FarTip=>farInk.transform.position.z-farInk.transform.localScale.z*.5f;
    public void Sync(float dt,bool fromSave=false){
       if(a==null){a=new MaterialPropertyBlock();b=new MaterialPropertyBlock();}
       if(fromSave){printing=false;residualAge=0;}
       ActiveProjection=sun.Moving&&sun.Target==ModelCityQ06.Detent.Low&&sun.VisualDegrees<33.5f;
       Progress=ActiveProjection?Mathf.Clamp01(Mathf.InverseLerp(33.5f,12f,sun.VisualDegrees)):0f;
       bool middle=!sun.Moving&&sun.State.angle==ModelCityQ06.Detent.Middle;
       if(ActiveProjection&&Progress>.84f&&!printing){printing=true;residualAge=0;}
       if(!ActiveProjection&&(!sun.ActiveBridge||!printing)){printing=false;residualAge=0;}
       bool residue=sun.ActiveBridge&&printing&&residualAge<.35f;
       if(residue)residualAge+=Mathf.Max(0,dt);
       nearInk.enabled=farInk.enabled=ActiveProjection||middle||residue;
       if(!LowerIsVisible)return;
       float f=residue?1f:easing.Evaluate(Progress);
       // The two sibling prints remain on the paper; both keep visible squared ends and narrow indexing folds.
       // P4D optical framing redirects the legible split fainter edge on the actual low vellum.
       // It holds the projection at the same height and still ends before the other live print.
       float ln=Mathf.Lerp(workingLightPrint?3.628f:3.02f,3.77f,f),lf=Mathf.Lerp(3.18f,3.77f,f);
       nearInk.transform.position=new Vector3(Mathf.Lerp(workingLightPrint?108.93f:108.31f,109f,f),.917f,52.01f+ln*.5f);
       farInk.transform.position=new Vector3(Mathf.Lerp(110.16f,109f,f),.918f,59.99f-lf*.5f);
       nearInk.transform.localScale=new Vector3(Mathf.Lerp(1.4f,1.64f,f),1,ln);
       farInk.transform.localScale=new Vector3(Mathf.Lerp(1.4f,1.64f,f),1,lf);
       float fade=residue?1f-Mathf.SmoothStep(0,1,residualAge/.35f):1f;
       a.SetFloat("_Strength",fade*Mathf.Lerp(.83f,.94f,f));
       b.SetFloat("_Strength",fade*Mathf.Lerp(.83f,.94f,f));
       a.SetFloat("_Turn",0);
       b.SetFloat("_Turn",1);
       nearInk.SetPropertyBlock(a);farInk.SetPropertyBlock(b);
    }
}
