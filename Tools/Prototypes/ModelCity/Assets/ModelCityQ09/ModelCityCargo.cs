using System;
using UnityEngine;

public sealed class ModelCityCargo : MonoBehaviour
{
    [Serializable] public sealed class Record {
        public int shelf; // zero source, one receiver, two matching mount
        public bool entered, passed;
    }
    public const string ShellID="R09";
    public const float Full=.60f, RailSize=.012f, BadSize=30f, Slot=.90f;
    public ModelCityQ056 link;
    public Transform shell, bearing, scaleStick, frontShutter, gateCap, compareLever;
    public Transform checkFoot,l0Door,l1Door,sourceFoot,receiveFoot,mountFoot,surfaceFoot,insideDoor,shortDoor;
    public Record State{get;private set;}=new Record();
    public int Falls{get;private set;}
    public bool Moving=>task!=0;
    public string Notice{get;private set;}="";
    public static Vector3 Q09Entry=>new Vector3(139.8f,6.35f,63.73f);
    public static Vector3 Q09Source=>new Vector3(140.7f,6.35f,59.81f);
    public static Vector3 Q09Inside=>new Vector3(152.85f,6.35f,59.55f);
    public static Vector3 Q09Out=>new Vector3(157.90f,6.35f,59.55f);
    public const int EntryAnchor=10,SourceAnchor=11,InsideAnchor=12,OutAnchor=13;
    static readonly Vector3 A=new Vector3(143.0f,7.33f,59.20f);
    static readonly Vector3 J=new Vector3(143.0f,7.61f,59.93f);
    static readonly Vector3 K=new Vector3(143.0f,7.61f,62.93f);
    static readonly Vector3 B=new Vector3(143.0f,7.33f,65.06f);
    static readonly Vector3 Seat=new Vector3(145.62f,7.31f,65.04f);
    int task;
    float progress,grav,jam;
    public bool Active {
        get {var p=link.Body.position;return p.x>=137.13f&&p.x<161.5f&&p.z>55.3f&&p.z<67.7f&&p.y<8.0f;}
    }
    public bool SourceSide=>Active&&link.Body.position.x<150.5f&&link.Body.position.z<61.51f;
    public bool InRoom=>Active&&link.Body.position.x>=151.45f&&link.Body.position.z<61.51f;
    public int CurrentAnchor{
        get {
            var p=link.Body.position;
            if(!Active||p.y<6.0f)return -1;
            if(InRoom)return State.passed&&p.x>=157.65f?OutAnchor:InsideAnchor;
            if(SourceSide)return SourceAnchor;
            return EntryAnchor;
        }
    }
    public static bool Valid(Record r,int anchor,bool unlocked){
        if(r==null||r.shelf<0||r.shelf>2||(r.entered&&r.shelf!=2)||(r.passed&&!r.entered))return false;
        if((r.shelf!=0||anchor>=EntryAnchor)&&!unlocked)return false;
        if(anchor>=InsideAnchor&&!r.entered)return false;
        return anchor!=OutAnchor||r.passed;
    }
    public int Mask=>State.shelf|(State.entered?4:0)|(State.passed?8:0);
    public void Restore(Record r){
        State=r??new Record();task=0;progress=0;grav=0;jam=0;Falls=0;Notice="";Paint();
    }
    bool Near(Transform t,float range=1.09f)=>(t.position-link.Body.position).sqrMagnitude<=range*range;
    public string Prompt()
    {
        if(InRoom){
            if(Near(insideDoor))return "[ E ] Return through the same room surface";
            if(State.passed&&Near(shortDoor))return "[ E ] Short return to the north museum";
            return "";
        }
        if(SourceSide){
            if(Near(l0Door))return "[ E ] Return to the receiving gallery";
            if(Near(sourceFoot))return State.shelf==0?"[ E ] Send R09 through the scale lock":"Source empty / R09 is across the lock";
            return "";
        }
        if(Near(l1Door))return "[ E ] Go to the workbench on the source side";
        if(Near(checkFoot))return "[ E ] Try the unscaled opening";
        if(Near(receiveFoot))return State.shelf==1?"R09 has arrived / move to the matching recess":"Receiver / R09";
        if(Near(mountFoot))return "[ E ] Seat R09 in matching recess";
        if(Near(surfaceFoot))return State.shelf==2?"[ E ] Enter R09 / same mark, same direction":"The recess must be filled first";
        return "";
    }
    public bool Operate(bool reverse)
    {
        if(!link.desk.State.passed)return false;
        // Doorways never consume or reconstruct the transported object.
        if(InRoom){
            if(reverse)return false;
            if(Near(insideDoor)){
                link.CargoWarp(EntryAnchor,new Vector3(147.04f,6.35f,63.72f));return true;
            }
            if(State.passed&&Near(shortDoor)){
                link.NorthWarp(ModelCityNorthGallery.YardAnchor,ModelCityNorthGallery.L1Yard,0f);return true;
            }
            return false;
        }
        if(SourceSide){
            if(!reverse&&Near(l0Door)){
                link.CargoWarp(EntryAnchor,new Vector3(140.70f,6.35f,62.83f));return true;
            }
            if(!Near(sourceFoot,1.19f)||Moving)return false;
            if(reverse){Notice="The guide rejects a backward feed. R09 remains on its tray.";jam=.33f;return false;}
            if(State.shelf!=0){Notice="R09 has already left the source. There is no second copy.";return false;}
            task=1;progress=0;Notice="The same marked shell enters the sealed guide.";Paint();return true;
        }
        if(!reverse&&Near(l1Door)){link.CargoWarp(SourceAnchor,Q09Source);return true;}
        if(Near(checkFoot)){
            Notice="Without the lock: 0.60 m × 50 = 30 m. This recess is only 0.90 m.";jam=.40f;return false;
        }
        if(!reverse&&Near(surfaceFoot)){
            if(State.shelf!=2||Moving){Notice="R09 is not seated.";return false;}
            State.entered=true;link.CargoWarp(InsideAnchor,Q09Inside);return true;
        }
        if(Near(mountFoot,1.16f)&&!Moving){
            if(reverse){Notice="The key rejects reversed mounting. R09 stays in its last support.";jam=.33f;return false;}
            if(State.shelf!=1){Notice=State.shelf==0?"The receiver is empty.":"R09 is already mounted.";return false;}
            task=2;progress=0;Notice="The offset red key slides into the matching recess.";Paint();return true;
        }
        return false;
    }
    static Vector3 Linear(Vector3 a,Vector3 b,float p)=>Vector3.Lerp(a,b,Mathf.Clamp01(p));
    void Paint()
    {
        Vector3 t=State.shelf==0?A:State.shelf==1?B:Seat;float size=Full;
        if(task==1){
            if(progress<.22f){t=Linear(A,J,progress/.22f);size=Mathf.Lerp(Full,RailSize,progress/.22f);}
            else if(progress<.74f){t=Linear(J,K,(progress-.22f)/.52f);size=RailSize;}
            else{t=Linear(K,B,(progress-.74f)/.26f);size=Mathf.Lerp(RailSize,Full,(progress-.74f)/.26f);}
        }
        else if(task==2)t=Linear(B,Seat,progress);
        // Only this object ever represents the cargo. The static interior and recess are not collectable pieces.
        shell.position=t;shell.localScale=Vector3.one*size;
        if(bearing){
            bearing.gameObject.SetActive(task==1);
            bearing.position=t-Vector3.up*(size*.20f+.040f);
        }
        if(scaleStick)scaleStick.localRotation=Quaternion.Euler(0,0,-14f*Mathf.Sin(jam*Mathf.PI*2.5f));
        if(compareLever)compareLever.localRotation=Quaternion.Euler(0,-21f*Mathf.Sin(jam*Mathf.PI*2.5f),0);
        frontShutter.gameObject.SetActive(State.shelf!=2);
        gateCap.gameObject.SetActive(!State.passed);
        Physics.SyncTransforms();
    }
    public void Advance(float dt)
    {
        if(jam>0){jam=Mathf.Max(0,jam-dt);Paint();}
        if(!Moving)return;
        progress=Mathf.Min(1,progress+dt/(task==1?2.55f:.59f));
        if(progress>=1f){State.shelf=task;task=0;Notice=State.shelf==1?"R09 is now on the receiving support.":"Room R09 is seated. The surface door is ready.";}
        Paint();
    }
    public void Step(Vector3 world,float dt)
    {
        if(link.glass.player.isGrounded)grav=-1.5f;
        grav=Mathf.Max(-12,grav-18f*dt);
        link.glass.player.Move((Vector3.ClampMagnitude(new Vector3(world.x,0,world.z),1f)*3.2f+Vector3.up*grav)*dt);
        var p=link.Body.position;
        if(p.y<5.46f){Falls++;link.Recover();return;}
        if(InRoom&&State.entered&&p.x>=157.55f&&p.y>6.06f&&!State.passed)
        {
            State.passed=true;Notice="The room opens into the next exhibition landing.";Paint();
        }
    }
}
