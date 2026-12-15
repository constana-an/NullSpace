using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace ATT {
public partial class ATTP3 {
    int tick;
    void Need(bool ok,string what){
        if(!ok)throw new Exception("ATT_P3_FAIL "+Level+" "+what+" tick="+tick+" feet="+Feet.ToString("F3")+" ground="+motor.GroundCollider+" rescues="+rescues+" task="+task);
    }
    void Use(Key k=Key.Use){Need(Act(k),"action "+k);}
    void Tick(Vector2 keys){
        Step(keys,1f/60);tick++;
        if(Level==3 && (task==32||task==33)){
            float Top(int i)=>pools[i].localPosition.y+pools[i].localScale.y/2+.22f;
            Need(Mathf.Abs(Top(0)+Top(1)-3)<.0001f&&Mathf.Abs(Top(2)-3)<.0001f,"conservation");
            Need(Mathf.Abs(Feet.y-Top(1))<.1f,"rider");
        }
        Need(rescues==0,"unexpected fall");
    }
    void Rest(float t){for(int i=0;i<Mathf.RoundToInt(t*60);i++)Tick(Vector2.zero);}
    IEnumerable<int> Hold(float t,float heading,float tilt=12){
        for(int i=0;i<Mathf.RoundToInt(t*60);i++){
            yaw=Mathf.MoveTowardsAngle(yaw,heading,2.63f);
            pitch=Mathf.MoveTowards(pitch,tilt,1.25f);
            Tick(Vector2.zero);yield return tick;
        }
    }
    IEnumerable<int> Go(float x,float z,float look,float tilt=14){
        Vector3 goal=P(x,0,z);
        for(int i=0;i<1680;i++){
            Vector3 d=goal-Feet;d.y=0;
            if(d.magnitude<.085f)break;
            yaw=Mathf.MoveTowardsAngle(yaw,look,3);
            pitch=Mathf.MoveTowards(pitch,tilt,1.4f);
            Vector3 local=Quaternion.Euler(0,-yaw,0)*d;
            Tick(new Vector2(local.x,local.z)*1.49f);yield return tick;
        }
        foreach(int i in Hold(.29f,look,tilt))yield return i;
        var delta=Feet-goal;
        Need(Mathf.Abs(delta.x)<.22f&&Mathf.Abs(delta.z)<.22f,"walk "+goal);
    }
    void ResetTrial(int level){
        rescues=tick=0;quiet=lowCost=false;
        Select(level,true);Rest(.35f);Need(motor.IsGrounded,"start");
    }
    void RestoreTrial(){
        Need(s.Valid(Level)&&!Busy,"stable");
        Apply(JsonUtility.FromJson<P3State>(JsonUtility.ToJson(s)));Rest(.32f);
        Need(motor.IsGrounded,"load");
    }
    IEnumerable<int> PoolsRoute(){
        ResetTrial(3);
        foreach(int i in Hold(.9f,0,13))yield return i;
        Use();
        foreach(int i in Go(0,3,0,18))yield return i;
        if(testing){
            Active(blocker,true);Physics.SyncTransforms();Use();Rest(2.4f);
            float h=Feet.y;Rest(.28f);Need(jam&&Mathf.Abs(Feet.y-h)<.02f,"obstruction");
            Use(Key.Back);Rest(2.3f);Active(blocker,false);Need(!s.filled&&On(a),"lower");
        }
        Use();foreach(int i in Hold(2.45f,-16,20))yield return i;
        Need(!Act()&&s.filled&&On(a),"must cross");
        foreach(int i in Go(0,9,0,19))yield return i;
        for(int j=0;j<3;j++){
            Use();foreach(int i in Hold(2.55f,j==2?24:152,28))yield return i;
            Need(s.lifted&&On(b),"raised");
            if(j<2){
                Use(Key.Back);foreach(int i in Hold(2.52f,158,26))yield return i;
                Need(!s.lifted&&On(b),"lowered");if(!testing)j++;
            }
        }
        for(int j=0;j<3;j++){
            Use(Key.Alt);foreach(int i in Hold(1.58f,13,25))yield return i;
        }
        Need(s.box,"box recovery");
        if(testing)RestoreTrial();
        foreach(int i in Go(0,16,0,16))yield return i;
        Need(s.spot==3,"exit C");
        Debug.Log("ATT_P3_POOLS OK cycles="+(testing?2:1)+" C=3 box=out-in-out");
    }
    IEnumerable<int> DockRoute(){
        ResetTrial(4);
        foreach(int i in Hold(.84f,21,-18))yield return i;
        Use();foreach(int i in Hold(1.91f,41,-11))yield return i;
        Need(s.turns==1&&!Act(Key.Alt),"wrong gravity");
        Use();foreach(int i in Hold(1.95f,19,6))yield return i;
        Use(Key.Alt);foreach(int i in Hold(2,17,8))yield return i;
        Need(!s.launched&&launch.transform.localPosition.z<.01f,"wrong port");
        Use(Key.Back);Use(Key.Alt);
        foreach(int i in Hold(3,10,9))yield return i;
        Need(s.launched&&launch.transform.up.y>.99f&&eye.transform.right.y<.01f,"upright");
        foreach(int i in Go(-5.62f,-6,0,3))yield return i;
        foreach(int i in Go(-5.62f,6,13,12))yield return i;
        foreach(int i in Go(0,6,90,19))yield return i;
        Use();foreach(int i in Hold(3.2f,90,9))yield return i;
        Need(s.raised&&On(launch)&&Mathf.Abs(Feet.y-3)<.08f,"lift");
        if(testing)RestoreTrial();
        foreach(int i in Go(6.6f,6,90,12))yield return i;
        Need(s.spot==3,"gallery");
        Debug.Log("ATT_P3_DOCK OK turns=2 wrong=returned lift=3");
    }
    IEnumerable<int> BayRoute(){
        ResetTrial(5);
        foreach(int i in Hold(1.3f,0,16))yield return i;
        Use(Key.Back);Use(Key.Alt);Use();
        foreach(int i in Hold(1.8f,0,11))yield return i;
        Need(!s.bridge&&!bridge.gameObject.activeSelf,"single arch");
        if(testing){
            Use();Use(Key.Space);Rest(1.4f);Need(!s.bridge,"high water");
            Use();Use();Rest(.82f);Need(!s.bridge,"ripples");Use(Key.Space);
        }
        Use(Key.Space);
        foreach(int i in Hold(1.4f,0,12))yield return i;
        Need(s.bridge&&bridge.gameObject.activeSelf&&lamps.gameObject.activeSelf,"latch");
        foreach(int i in Go(0,11.6f,0,8))yield return i;
        foreach(int i in Hold(1.52f,4,1))yield return i;
        Need(s.crossed&&motor.IsGrounded,"fold");
        if(testing){
            RestoreTrial();
            Need(s.crossed&&s.bridge&&Feet.z>10,"same side");
        }
        quiet=lowCost=true;
        foreach(int i in Go(0,6,180,16))yield return i;
        foreach(int i in Hold(.7f,180,14))yield return i;
        Need(s.bridge&&!s.crossed&&motor.IsGrounded,"reverse");
        foreach(int i in Hold(1.25f,0,11))yield return i;
        foreach(int i in Go(0,23.6f,0,1))yield return i;
        Need(s.spot==2&&s.crossed&&motor.IsGrounded,"lit town");
        Debug.Log("ATT_P3_BAY OK single=blocked midpoint=grounded return=1 simple=1");
    }
    IEnumerable<int> CanalRoute(){
        ResetTrial(6);
        Need(!Act(Key.Alt)&&!Act()&&!Act(Key.Back),"shortcut");
        Need(Vector3.Distance(Petal(0),Petal(16))<.01f,"petal");
        for(int j=0;j<2;j++){
            for(int k=1;k<=4;k++){
                Vector3 p=Corner(k);
                foreach(int i in Go(p.x+(k==4?.64f:0),p.z,90*(k-1),9))yield return i;
                Need(Mathf.Abs(Feet.y+k)<.18f&&s.next==Math.Min(k,3),"slope "+k);
            }
            Need(s.tabs==7,"tabs");Use();
            foreach(int i in Hold(.8f,0))yield return i;
            Need(s.laps==j+1&&Mathf.Abs(Feet.y)<.09f,"lap");
        }
        Use(Key.Back);foreach(int i in Hold(.64f,270))yield return i;
        Use(Key.Alt);
        foreach(int i in Hold(1.52f,270))yield return i;
        float begin=room.position.y,end=motor.FeetPosition.y;
        Need(Mathf.Abs(begin-end-4)<.14f,"portal");
        if(testing){
            RestoreTrial();Need(s.towerRoute,"redirect saved");
            foreach(int i in Go(4.55f,0,270))yield return i;
            Use();Rest(.5f);
            Need(Level==7&&Mathf.Abs(motor.FeetPosition.y-begin-12)<.14f&&Mathf.Abs(motor.FeetPosition.y-end-16)<.14f,"tower height");
        }
        Debug.Log("ATT_P3_CANAL OK laps=2 tabs=7 white=16s");
    }
    IEnumerable<int> TowerRoute(){
        ResetTrial(7);float angle=Heading(dir);
        foreach(int i in Hold(1,angle))yield return i;
        Need(!Act(Key.Master),"early");
        Use();Use(Key.Back);Use(Key.Space);
        foreach(int i in Hold(.81f,angle))yield return i;
        Use(Key.Alt);
        foreach(int i in Hold(1,angle+180,1))yield return i;
        Use(Key.Space);Use(Key.Back);Use(Key.Space);
        foreach(int i in Hold(1.25f,angle+180,1))yield return i;
        Use(Key.Alt);foreach(int i in Hold(.82f,angle))yield return i;
        Need(s.gateA&&s.gateB&&s.aimA!=s.aimB&&!Act(Key.Master),"different targets");
        Use(Key.Alt);foreach(int i in Hold(.5f,angle+180,1))yield return i;
        Use();Need(s.lockA&&s.gateA&&!s.lockB&&!s.gateB,"independent reset");
        Use(Key.Back);Need(!s.Intersect,"single gate");Use(Key.Space);
        foreach(int i in Hold(1.14f,angle+180,1))yield return i;
        Use(Key.Alt);foreach(int i in Hold(1.48f,angle))yield return i;
        Need(s.Intersect&&halo.gameObject.activeSelf,"two beams");
        Debug.Log("ATT_P3_TOWERS OK mismatch=denied independent=1 both=1");
    }
    IEnumerable<int> StreetRoute(){
        tick=0;Use();Rest(.45f);
        for(int i=0;i<3000&&Vector3.Dot(Feet-Coast(0,0),dir)<383.72f;i++){
            pitch=Mathf.MoveTowards(pitch,4,.2f);Tick(Vector2.up);yield return tick;
        }
        foreach(int n in Hold(.9f,Heading(dir),1))yield return n;
        Need(motor.IsGrounded&&Vector3.Distance(Feet,Coast(384,-30))<.53f,"sea tower entrance");
        Debug.Log("ATT_P3_STREET OK walk=184 door="+Feet.ToString("F2"));
    }
    public void Check(){
        testing=true;Init();
        try{
            foreach(var path in new[]{PoolsRoute(),DockRoute(),BayRoute(),CanalRoute(),TowerRoute()})
                foreach(int i in path){}
            RestoreTrial();Use(Key.Master);Rest(8);
            float h=SeaY;paused=true;Rest(3);Need(SeaY==h,"pause");paused=false;
            yaw+=180;Rest(4.1f);
            Need(!Act()&&ropes.gameObject.activeSelf&&!streetFloor.gameObject.activeSelf,"ropes");
            float anchor=skiff.position.y;Rest(19.8f);
            Need(!s.dry&&!Act()&&anchor==skiff.position.y&&exitSeal.gameObject.activeSelf,"early gate");
            Rest(.32f);Need(s.dry&&!exitSeal.gameObject.activeSelf&&SeaY==-32,"dry");
            foreach(int i in StreetRoute()){}
            RestoreTrial();Need(s.street&&motor.IsGrounded,"street");
            Debug.Log("ATT_P3_EBB OK pause=3 turn=180 release=32 street=grounded");
        }finally{Release();}
    }
}
}
