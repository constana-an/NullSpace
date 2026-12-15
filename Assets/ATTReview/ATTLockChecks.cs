using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using NullSpace.Puzzles;
using NullSpace.Player;

namespace ATT {
public partial class ATTLock {
    string stage;
    int tick;
    void Need(bool ok,string label) {
        if(!ok)throw new Exception("ATT_LOCK_FAIL "+stage+" "+label+" at "+Feet.ToString("F3")+" near="+Nearby()+" level="+s.water+" grounded="+motor.IsGrounded+" surface="+motor.GroundCollider+" rescues="+rescues);
    }
    void Mark(string name) {
        stage=name;
        Debug.Log("ATT_LOCK_STEP "+tick+" "+name+" "+Feet.ToString("F2")+" h="+s.water+" z="+s.z);
    }
    const float H=1f/60;
    void Tick(Vector2 d) { Step(d,H);tick++; }
    IEnumerable<int> Hold(float sec,float angle,float tilt=13, float drive=0) {
        for(int i=0;i<Mathf.RoundToInt(sec*60);i++){
            yaw=Mathf.MoveTowardsAngle(yaw,angle,2.6f);pitch=Mathf.MoveTowards(pitch,tilt,1.4f);
            Tick(new Vector2(0,drive));yield return tick;
        }
    }
    IEnumerable<int> Go(float x,float z,float angle,float tilt=16) {
        var goal=P(x,0,z);
        for(int i=0;i<480;i++){
            var d=goal-Feet;d.y=0;
            yaw=Mathf.MoveTowardsAngle(yaw,angle,3);pitch=Mathf.MoveTowards(pitch,tilt,1.28f);
            if(d.magnitude<.09f)break;
            var local=Quaternion.Euler(0,-yaw,0)*d;
            Tick(new Vector2(local.x,local.z)*1.49f);
            yield return tick;
        }
        foreach(int f in Hold(.27f,angle,tilt))yield return f;
        var delta=Feet-goal;
        Need(Mathf.Abs(delta.x)<.21f&&Mathf.Abs(delta.z)<.21f,"walk "+goal);
    }
    void UseIt(Use expected,bool alt=false) {
        Need(Nearby()==expected && Act(alt),"operate "+expected);
        Mark(expected+(alt?" alternate":""));
    }
    IEnumerable<int> Route(bool visit,bool back) {
        tick=0;rescues=0;Restore(new LockSave());
        Mark("start");
        foreach(int f in Hold(.8f,0,12))yield return f;
        foreach(int f in Go(-1.11f,-7.82f,0,16))yield return f;
        UseIt(Use.Dial,true);
        Need(!Act() && Snapshot()==null,"switch interlock");
        foreach(int f in Hold(2.85f,8,24))yield return f;
        Need(s.water==0 && s.Idle,"drained");
        foreach(int f in Go(-3.11f,-7.16f,0,22))yield return f;
        foreach(int f in Go(-3.11f,3.45f,0,22))yield return f;
        foreach(int f in Go(-1.01f,4.58f,0,4))yield return f;
        foreach(int f in Go(-1.05f,7.57f,-56,24))yield return f;
        Need(!s.Route(1,Occupied,false),"occupied arch");
        UseIt(Use.Cleat);
        foreach(int f in Hold(.61f,-86,28))yield return f;
        if(visit){
            foreach(int f in Go(-1,12.91f,0))yield return f;
            UseIt(Use.Bolt);
            foreach(int f in Go(-1,16,0))yield return f;
            Need(!s.Route(1,Occupied,false),"salt chamber");
        }
        foreach(int f in Go(-1,3.53f,180,9))yield return f;
        foreach(int f in Go(-3.1f,3.48f,204,10))yield return f;
        foreach(int f in Go(-3.1f,-7.57f,180,-4))yield return f;
        foreach(int f in Go(-1.12f,-7.74f,0,15))yield return f;
        UseIt(Use.Dial);
        foreach(int f in Hold(2.8f,7,22))yield return f;
        foreach(int f in Go(1.01f,-7.71f,0,14))yield return f;
        UseIt(Use.Winch);
        foreach(int f in Hold(2.6f,4,20))yield return f;
        foreach(int f in Go(X,-7.36f,0,22))yield return f;
        foreach(int f in Go(X,-1.45f,0,21))yield return f;
        Need(OnDeck && Snapshot()?.place=="boat","boarded");
        UseIt(Use.Chain);
        foreach(int f in Hold(2.85f,83,10)) {
            Need(OnDeck && Mathf.Abs(Feet.y-s.Deck)<.044f,"rider drift");yield return f;
        }
        Need(s.Full && plank.gameObject.activeSelf,"landing");
        foreach(int f in Go(5.57f,-1.37f,90,16))yield return f;
        Mark("warehouse");
        foreach(int f in Go(5.6f,-2.73f,180,18))yield return f;
        UseIt(Use.Latch);
        foreach(int f in Hold(.62f,180,32))yield return f;
        if(back) {
            UseIt(Use.Climb);
            foreach(int f in Hold(1.7f,0,12))yield return f;
            Need(Feet.y<2 && s.ladder,"ladder down");
            UseIt(Use.Climb);
            foreach(int f in Hold(1.7f,0,12))yield return f;
        }
        foreach(int f in Go(5.32f,-.06f,-27,18))yield return f;
        UseIt(Use.Lever);
        foreach(int f in Hold(.74f,-24,7))yield return f;
        foreach(int f in Go(5.41f,Z,-90,15))yield return f;
        foreach(int f in Go(X,Z,-90,16))yield return f;
        UseIt(Use.Helm);
        foreach(int f in Hold(.61f,0,8))yield return f;
        foreach(int f in Hold(8.94f,0,5,1))yield return f;
        Need(s.z==LockState.End && s.transfers==1 && s.upper,"balcony");
        Mark("upper quay");
        foreach(int f in Hold(1.16f,58,8))yield return f;
        if(back) {
            foreach(int f in Hold(8.94f,180,6,-1))yield return f;
            Need(s.z==Z && s.transfers==2 && !s.upper,"reverse");
            UseIt(Use.Drive);
            foreach(int f in Hold(.43f,90,12))yield return f;
        }
        Need(rescues==0,"rescue");
        Mark(visit?"salt complete":"direct complete");
    }
    public void Check() {
        testing=true;Init();
        try {
            foreach(var _ in Route(false,true)){}
            foreach(var _ in Route(true,false)){}
            Extras();
        } finally {
            MovingSurfaces.Unregister(hull);MovingSurfaces.Unregister(raft);
        }
    }

    void WaitSteps(float sec,int hz=60,Vector2 d=default) {
        for(int i=0;i<Mathf.RoundToInt(hz*sec);i++)Step(d,1f/hz);
    }
    static LockSave Dock(string where="boat",int level=1,bool ladder=false)=>new LockSave{
        level=level,rail=true,free=true,ladder=ladder,side=where=="helm",place=where};
    void Extras(){
        Mark("cold start");
        Restore(new LockSave());WaitSteps(.3f);
        foreach(var _ in Go(1,-7.65f,0)){}
        Need(!Act() && !s.towing && !s.free,"premature tow");
        foreach(var _ in Go(-3.13f,-7,0)){}
        WaitSteps(1.5f,60,Vector2.up);
        Need(Feet.z< -6 && eye.transform.position.z-transform.position.z< -6,"stairs flooded");
        Need(!s.Route(-1,true,false),"occupied inlet");
        Restore(new LockSave());WaitSteps(.3f);
        Need(s.Route(-1,false,false),"drain");WaitSteps(.53f);
        float previous=s.water;
        paused=true;WaitSteps(.5f);
        Need(previous==s.water && s.valve==LockState.Valve.Well && !s.Route(1,false,false),"pause swap");
        paused=false;WaitSteps(2.5f);
        Need(s.valve==LockState.Valve.Closed && s.water==0,"stable low");
        Need(s.Route(1,false,false) && s.valve==LockState.Valve.Switching,"disconnect");
        WaitSteps(.48f);Need(s.valve==LockState.Valve.Head && s.water>0 && s.water<.3f,"slow fill");
        Debug.Log("ATT_LOCK cold winch, occupied inlet, stairs, pause, valve dwell OK");
        foreach(int hz in new[]{30,60,120}){
            Restore(Dock());WaitSteps(.35f,hz);
            float maxError=0,drift=0;float baseline=Feet.y;
            for(int k=0;k<8;k++){
                Need(Act(k%2!=0),"chain "+hz);
                for(int i=0;i<3*hz;i++){
                    float before=s.water;Step(Vector2.zero,1f/hz);
                    Need(Mathf.Abs(s.water-before)<=.721f/hz && OnDeck,"common step");
                    maxError=Mathf.Max(maxError,Mathf.Abs(Feet.y-s.Deck),Mathf.Abs(raft.transform.localPosition.y+.1f-s.Deck));
                }
                Need(s.Idle && s.water==(k%2==0?3:1.5f),"detent");
                if(k%2!=0)drift=Mathf.Max(drift,Mathf.Abs(Feet.y-baseline));
            }
            Need(maxError<.025f&&drift<.001f,"drift");
            Debug.Log("ATT_LOCK hz="+hz+" cycles=4 maxGap_m="+maxError+" drift_m="+drift);
        }
        Active(awning,true);Physics.SyncTransforms();
        Need(Act(),"awning pull");WaitSteps(3.3f);
        Need(s.jam && s.water>1.5f && s.water<3 && !plank.gameObject.activeSelf&&Snapshot()==null,"obstruction");
        var y=Feet.y;float waterAtStop=s.water;WaitSteps(.65f);
        Need(waterAtStop==s.water && Mathf.Abs(Feet.y-y)<.002f&&OnDeck,"stop under roof");
        Need(Act(true),"emergency lower");WaitSteps(3);
        Need(s.Mid && OnDeck,"jam cleared");Active(awning,false);
        Debug.Log("ATT_LOCK ceiling arrested h="+waterAtStop+" reversed to "+s.water);
        Restore(Dock("store",2,true));WaitSteps(.3f);
        foreach(var _ in Go(5.64f,-2.8f,180)){}
        UseIt(Use.Climb);WaitSteps(1.7f);
        foreach(var _ in Go(-1,-7.42f,0)){}
        UseIt(Use.Dial,true);WaitSteps(2.95f);
        UseIt(Use.Dial,true);WaitSteps(2.95f);
        foreach(var _ in Go(5.61f,-7.34f,0)){}
        UseIt(Use.Climb);WaitSteps(1.7f);
        Need(Feet.y>3.29f&&s.water==0&&s.ladder&&motor.IsGrounded,"return dry");
        Debug.Log("ATT_LOCK ladder revisited while drained");
        PortalCases();
        Files();
    }
    void PortalCases(){
        Mark("mouth tests");
        Restore(Dock("helm",2,true));WaitSteps(.3f);
        Need(Mathf.Abs(high.position.y-low.position.y-9)<.001f && hull.GetComponent<BoxCollider>().bounds.size.z>3.599f,"geometry");
        var id=boat.GetInstanceID();var person=motor.GetInstanceID();
        WaitSteps(2.1f,60,Vector2.up);WaitSteps(.55f);
        Need(s.AtGate && !Act(true)&&s.side,"tail occupied");
        WaitSteps(1.2f,60,Vector2.up);WaitSteps(.55f);
        Need(!s.Traffic && Act(true)&&!s.side,"tail clear");
        WaitSteps(2,60,Vector2.down);
        Need(s.z>=6+LockState.Half+.2f && s.speed==0 && Act(true),"closed gate");
        Active(blockHigh,true);Physics.SyncTransforms();
        WaitSteps(3,60,Vector2.one);
        Need(s.z==11.75f && !s.upper && s.speed==0,"blocked before bow");
        WaitSteps(.6f,60,Vector2.down);WaitSteps(.6f);
        Need(s.z<11,"blocked retreat");Active(blockHigh,false);Physics.SyncTransforms();
        for(int i=0;i<240&&s.z<12.36f;i++)Tick(Vector2.one);
        WaitSteps(.64f);
        Need(s.Reserved && !s.upper && s.lateral==0 && s.speed==0 && !Act(true) && Snapshot()==null,"park before");
        WaitSteps(1,60,Vector2.down);WaitSteps(.6f);
        Need(!s.Reserved && s.transfers==0,"bow out");
        for(int i=0;i<240&&s.z<13.6f;i++)Tick(Vector2.up);
        WaitSteps(.6f);
        Need(s.Reserved && s.upper && s.transfers==1 && Snapshot()==null,"park after");
        Need(Mathf.Abs(Feet.y-12.3f)<.001f&&Mathf.Abs(eye.transform.position.y-13.13f)<.001f,"pilot");
        WaitSteps(1.39f,60,Vector2.down);WaitSteps(.55f);
        Need(!s.upper && !s.Reserved&&s.transfers==2,"reverse from seam");
        WaitSteps(5,60,Vector2.up);WaitSteps(.55f);
        Need(s.upper && s.transfers==3,"recross");
        Active(blockLow,true);Physics.SyncTransforms();
        WaitSteps(4,60,Vector2.down);
        Need(s.z==16.25f && s.upper,"reverse obstruction");
        Active(blockLow,false);Physics.SyncTransforms();
        WaitSteps(7,60,Vector2.down);WaitSteps(.6f);
        Need(s.z==Z && s.transfers==4 && boat.GetInstanceID()==id && person==motor.GetInstanceID() &&
             GetComponentsInChildren<PlayerMotor>(true).Length==1 && GetComponentsInChildren<ATTLockSurface>(true).Length==2,"single ownership");
        Debug.Log("ATT_LOCK J03 span=9 clearanceSide=.425 draft=.415 seatTop=1.33 transfers=4 gate/steer/stop/reverse/obstructions OK");
    }
    // Runs in distinct player processes, deliberately separated from the user's save directory.
    void ResumeProbe(string id,string phase) {
        if(!Guid.TryParseExact(id,"N",out _))throw new ArgumentException("Need a unique probe identifier");
        file=Path.Combine(Path.GetTempPath(),"ATTLockProbe-"+id,"checkpoint.json");
        if(phase=="seed") {
            Need(!File.Exists(file),"probe exists");
            foreach(int _ in Route(false,false)){}
            Need(s.upper&&s.z==24&&!preventWrite,"initial dock");
            for(int i=0;i<360 && s.z>13.45f;i++)Tick(Vector2.down);
            Need(s.Reserved && !s.upper && Snapshot()==null,"exit on way down");
        } else {
            Need(File.Exists(file),"checkpoint missing");
            Load();WaitSteps(.21f);
            Need(s.helm&&s.free&&s.ladder&&s.side&&!preventWrite,"lost progress");
            if(phase=="return") {
                Need(s.upper&&s.z==24,"reload on balcony");
                Debug.Log("ATT_PROBE reload upper z="+s.z+" h="+boat.position.y);
                WaitSteps(4.74f,60,Vector2.down);WaitSteps(.72f);
                Need(!s.upper&&!s.Traffic&&s.z>8.2f&&s.z<11.75f,"lower berth");
                for(int i=0;i<360 && s.z<14.55f;i++)Tick(Vector2.up);
                Need(s.Reserved && s.upper && Snapshot()==null,"exit on way up");
            } else if(phase=="finish") {
                Need(!s.upper&&s.z>8.2f&&s.z<11.75f,"reload under arch");
                Debug.Log("ATT_PROBE reload lower z="+s.z+" h="+boat.position.y);
                WaitSteps(4.75f,60,Vector2.down);
                Need(s.z==Z&&Act(),"disembark after reload");WaitSteps(.3f);
                Need(OnDeck&&s.free&&s.ladder&&s.side,"returned");
                File.Delete(file);Directory.Delete(Path.GetDirectoryName(file));
            } else throw new ArgumentException("Unknown probe phase");
        }
        Debug.Log("ATT_PROBE "+phase+" OK z="+s.z+" upper="+s.upper+" reserved="+s.Reserved);
    }
    void Files(){
        string path=Path.Combine(Application.temporaryCachePath,"LockQA",Guid.NewGuid().ToString("N"),"state.json");
        var archive=Dock("store",0,true);archive.bolt=true;
        archive.Write(path);
        Restore(LockSave.Read(path,out _));WaitSteps(.3f);
        Need(s.free&&s.ladder&&s.bolt&&s.water==0&&Feet.y>3,"stable shore");
        foreach(bool upper in new[]{false,true}) {
            var data=Dock("helm",2,true);data.z=upper?18:10;
            Restore(data);WaitSteps(.4f);
            Snapshot().Write(path);
            WaitSteps(1.57f,60,upper?Vector2.down:Vector2.up);
            Need(s.Reserved && Snapshot()==null,"do not overwrite");
            Restore(LockSave.Read(path,out _));WaitSteps(.4f);
            Need(s.helm&&s.upper==upper&&s.z==data.z&&s.side&&s.ladder&&s.free,"restore side");
        }
        Restore(Dock());WaitSteps(.36f);Snapshot().Write(path);
        Need(Act(),"raise after checkpoint");WaitSteps(1);
        Need(Snapshot()==null,"moving snapshot");
        Restore(LockSave.Read(path,out _));WaitSteps(.35f);
        Need(OnDeck && s.Mid && s.free,"restore rider");
        foreach(string bad in new[]{"{","{}","{\"version\":999}"}){
            File.WriteAllText(path,bad);
            Need(LockSave.Read(path,out var reason)==null&&reason!=null&&File.ReadAllText(path)==bad,"incompatible");
        }
        File.Delete(path);Directory.Delete(Path.GetDirectoryName(path));
        Debug.Log("ATT_LOCK save: dry store, rider, rail, bolt, both sides, half lift, three invalid files OK");
    }

}
}
