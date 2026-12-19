using System;
using UnityEngine;

public sealed class ModelCityBeyond : MonoBehaviour
{
    [Serializable] public sealed class Record { public bool visited, open, crossed, finished; }
    public ModelCityQ056 link;
    public Transform hallFoot, studioReturn, exitFoot, doorPivot, witness, exactStudio, mat;
    public Light lateWindow;
    public ModelCityGateRegister returnGateRegister;
    public Record State{get;private set;}=new Record();
    public bool Opening{get;private set;}
    public int Falls{get;private set;}
    public string Notice{get;private set;}="";
    public static Vector3 StudioOrigin=>new Vector3(230,4.20f,180);
    public static Vector3 W(float x,float y,float z)=>StudioOrigin+new Vector3(x,y,z);
    public static Vector3 ReturnFeet=>W(2.77f,0,-2.43f);
    public static Vector3 DoorFeet=>W(-1.62f,0,-4.49f);
    public static Vector3 MatFeet=>W(-1.62f,-.24f,-7.25f);
    public static Vector3 OutFeet=>W(-10.22f,-.24f,-14.54f);
    public const int StudioAnchor=18, DoorAnchor=19, MatAnchor=20, AwayAnchor=21, ArtLayer=29;
    float phase,grav,shade;
    public bool Active {
        get {var p=link.Body.position;return p.x>=208f&&p.x<260f&&p.z>=154&&p.z<208f;}
    }
    public bool CloseToTable => Active && (link.Body.position-W(1.56f,0,-1.16f)).sqrMagnitude<7.84f;
    public int CurrentAnchor{
        get {var p=link.Body.position;
            if(!Active||p.y<3.80f)return -1;
            if(State.finished&&p.z<=171.18f)return AwayAnchor;
            if(State.crossed&&p.z<174.15f)return MatAnchor;
            if(p.z<175.65f&&p.x>227.42f&&p.x<229.37f)return DoorAnchor;
            if(p.z>=175.66f)return StudioAnchor;
            return -1;}
    }
    public long Mask=>(State.visited?1:0)+(State.open?2:0)+(State.crossed?4:0)+(State.finished?8:0);
    public static bool Valid(Record r,int anchor,bool cleared)
    {
        if(r==null||(r.visited||anchor>=StudioAnchor)&&!cleared||r.open&&!r.visited||r.crossed&&!r.open||r.finished&&!r.crossed)return false;
        if(anchor>=StudioAnchor&&!r.visited)return false;if(anchor>=MatAnchor&&!r.crossed)return false;
        return anchor!=AwayAnchor||r.finished;
    }
    public void Restore(Record v)
    {
        State=v??new Record();phase=State.open?1f:0f;Opening=false;grav=0;shade=1;Falls=0;Notice="";Pose();
    }
    void Pose()
    {
        doorPivot.localRotation=Quaternion.Euler(0,108f*Mathf.SmoothStep(0,1,phase),0);
        if(returnGateRegister)returnGateRegister.OnReturnDoor(phase);
        Physics.SyncTransforms();
    }
    bool Near(Transform t,float n=1.08f)=>(t.position-link.Body.position).sqrMagnitude<n*n;
    public string Prompt(){
        if(!link.exhibit.State.exited)return "";
        if(!Active&&Near(hallFoot))return "[ E ] Return to the workshop";
        if(!Active)return "";
        if(Near(studioReturn))return "[ E ] Return to the exhibition";
        if(!State.open&&Near(exitFoot))return Opening?"":"[ E ] Open the workshop door";
        return "";
    }
    public bool Try(bool backward,out bool ok)
    {
        ok=false;
        if(!link.exhibit.State.exited)return false;
        if(!Active&&Near(hallFoot)){
           if(!backward){
               State.visited=true;link.CargoWarp(StudioAnchor,ReturnFeet);ok=true;
               Notice="";
           }
           return true;
        }
        if(!Active)return false;
        if(Near(studioReturn)){
           if(!backward){link.CargoWarp(ModelCityExhibit.ExitAnchor,ModelCityExhibit.ExitFeet);ok=true;Notice="";}
           return true;
        }
        if(Near(exitFoot)&&!State.open){
           if(!backward&&!Opening){Opening=true;phase=0;ok=true;}
           return true;
        }
        return true;
    }
    public void Step(Vector3 w,float dt)
    {
        if(Opening){
           phase=Mathf.Clamp01(phase+dt/.56f);Pose();
           if(phase>=1){Opening=false;State.open=true;}
        }
        var p=link.Body.position;
        var u=p-StudioOrigin;
        shade=Mathf.MoveTowards(shade,CloseToTable?.78f:1f,dt*.62f);
        lateWindow.intensity=.84f*shade;
        // A restrained 1:50 on-board silhouette inherits only horizontal displacement, no tracking camera.
        witness.position=W(3.2f+Mathf.Clamp(u.x,-8.3f,8.3f)*.020f,1.013f,
                           .42f+Mathf.Clamp(u.z,-5.2f,5.2f)*.020f);
        if(link.glass.player.isGrounded)grav=-1.5f;
        grav=Mathf.Max(-12,grav-18f*dt);
        link.glass.player.Move((Vector3.ClampMagnitude(new Vector3(w.x,0,w.z),1f)*3.2f+Vector3.up*grav)*dt);
        p=link.Body.position;
        if(p.y<3.45f){Falls++;link.Recover();return;}
        if(State.open&&p.z<=174.18f&&Mathf.Abs(p.x-228.38f)<1.12f&&p.y>3.88f)State.crossed=true;
        if(State.crossed&&p.z<=171.12f&&p.y>3.86f)State.finished=true;
    }
}
