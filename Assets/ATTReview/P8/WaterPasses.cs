using UnityEngine;
using static ATT.Route4;
namespace ATT {
public partial class Harbour {
    // Only static secondary views can be reused. The water itself always runs at display rate.
    internal struct SampleView {
        Vector3 origin; Quaternion rotation;
        float fov,aspect,plane,time;
        int key;
        bool valid;
        public bool Refresh(Camera camera,int state,float height,float now,float period){
            var tr=camera.transform;
            if(valid&&state==key&&origin==tr.position&&rotation==tr.rotation&&
                camera.fieldOfView==fov&&aspect==camera.aspect&&Mathf.Abs(height-plane)<.046f&&
                now>=time&&now-time<period)return false;
            origin=tr.position;rotation=tr.rotation;key=state;time=now;
            aspect=camera.aspect;fov=camera.fieldOfView;plane=height;valid=true;return true;
        }
    }
    internal SampleView bay,oldTown;
    internal int lakes,streets;
    readonly Plane[] planes=new Plane[6];
    Vector3 last;
    bool fine;
    internal bool See(Renderer r){
        GeometryUtility.CalculateFrustumPlanes(Eye,planes);
        return GeometryUtility.TestPlanesAABB(planes,r.bounds);
    }
    internal void Dress(bool optimized,float level){
        // At full tide the entire street is below the opaque sea. The two towers are separate.
        bool visible=!optimized||level<-.5f;
        if(city.activeSelf!=visible)city.SetActive(visible);
        if(!visible)return;
        Vector3 position=Eye.transform.position;
        if(fine==optimized&&(position-last).sqrMagnitude<25)return;
        last=position;fine=optimized;
        foreach(var r in trim)r.forceRenderingOff=optimized&&(r.bounds.center-position).sqrMagnitude>112*112;
    }
    internal void ResetViews(){
        bay=default;oldTown=default;lakes=streets=0;last=Vector3.positiveInfinity;
    }
}
public partial class Afterlight {
    float arrivedAt = float.NegativeInfinity;
    internal void Frame8(Harbour game,bool optimized,float second){
        time=second;
        game.Dress(optimized,Height);
        if(C.nine)C.nine.Paint(C);
        if(C.salt)C.salt.Dress(C,time,Height);
        if(!testing)Eye.fieldOfView=C.District==1||C.District==10?57:66;
        if(!optimized){Paint();return;}
        // Only a live crossing should brighten the room. Loading the completed
        // save or replaying the morning visit must start at normal exposure.
        if(late&&!Dusk&&C.Story.completed&&priorDetail>=0)arrivedAt=time;
        if(!C.Story.completed || time<arrivedAt)arrivedAt=float.NegativeInfinity;
        float adapt=C.Quiet5?0:1-Mathf.SmoothStep(0,1,(time-arrivedAt)/.61f);
        Shader.SetGlobalFloat("_NoonAdapt",adapt);
        Switch(Dusk);
        if(C.lastLight){
            C.lastLight.Dusk11(late);
            if(late&&opened>=0)Window11();else priorDetail=-1;
        }
        if(adapt>0){
            // Match the last view through the threshold, then settle at the
            // saved pose. Only the render camera moves, never the motor.
            var eye=Eye.transform;
            eye.position=Vector3.Lerp(eye.position,CafeEye(lastViewer),adapt);
            Eye.fieldOfView=57+8*adapt;
        }
        bool lake=S.lake.enabled&&(Eye.transform.position-Bay).sqrMagnitude<59*59;
        var state=C.Story.states[2];
        bool skip=lake&&(!game.See(S.lake)||!game.bay.Refresh(Eye,
            coast.Detail7+(state.crossed?4:0)+(state.bridge?8:0)+16*state.tide+
            (C.nine?(state.left?64:0)+(state.right?128:0):0),
            S.lake.transform.position.y,time,.067f));
        // Draw6 owns the reflection material. Retain it when no new image is needed.
        if(skip)S.lake.enabled=false;
        try{coast.Draw7(time);}finally{if(skip)S.lake.enabled=true;}
        if(lake&&!skip)game.lakes++;
        Present();
        if(late){
            float d=Vector3.Distance(Eye.transform.position,Landing);
            Eye.fieldOfView=C.Story.seaTower?62:Mathf.SmoothStep(C.lastLight?41:31,65,Mathf.Clamp01((d-2.5f)/6));
            if(d<2.48f&&(lens||!testing&&UnityEngine.InputSystem.Keyboard.current!=null&&UnityEngine.InputSystem.Keyboard.current.zKey.isPressed)){
                if(C.lastLight){
                    Eye.transform.position=Coast(79,-6,-6);
                    Eye.transform.LookAt(boat.position+Vector3.up*1.25f);Eye.fieldOfView=34;
                }else{Eye.transform.position=Coast(79,.25f,1.23f);Eye.fieldOfView=43;}
            }
            Shader.SetGlobalFloat("_Day6",Mathf.Lerp(.23f,.052f,Tide/32));
            if(game.oldTown.Refresh(Eye,coast.Detail7+(opened>=0?4:0),Mathf.Max(-29,Height),time,
                opened>=0&&opened<1.4f?(C.lastLight?.031f:0):.084f)){
                Reflections();game.streets++;
            }
        }else if(testing)Eye.fieldOfView=57+8*adapt;
    }
}
}
