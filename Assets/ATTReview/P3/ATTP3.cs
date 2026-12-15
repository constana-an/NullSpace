using UnityEngine;
using UnityEngine.InputSystem;
using NullSpace.Player;
using NullSpace.Puzzles;
using System;
using System.IO;
using System.Collections.Generic;

namespace ATT {
public partial class ATTP3 : MonoBehaviour {
    public PlayerTuning tuning;
    public Camera eye;
    public Light sun;
    public Transform[] rooms=new Transform[5];
    public Transform[] pools=new Transform[3];
    public ATTLockSurface a,b,crate,launch;
    public Transform tether,feed,flow,boxGate,abGate,stairGate,blocker,channel;
    public Transform drum,portGate,wrong,boatStop,pierStop,lowerWater,dockBridge,dockExit;
    public Transform mirrorWater,city,real,under,ring,left,right,bridge,westStop,eastStop,lamps;
    public Transform[] tabs=new Transform[3],floats=new Transform[3],beams=new Transform[2];
    public Transform petal,weight,branch,sea,skiff,ropes,fleet,sluice,streetFloor,exitSeal,halo;
    public AudioSource horn;
    public Material glass,flatMirror;
    public Renderer lake,sky;
    public Vector3 boatAnchor;

    P3State s;
    PlayerMotor motor;
    Transform room;
    float yaw,pitch,clock,motion,elapsed,duration,still,fold,ebb=-1;
    int task;
    bool paused,testing,recording,quiet,lowCost,hide,detail;
    string notice,folder;
    float noticeTime;
    int rescues;
    bool jam,replaying;
    readonly HashSet<string> protectedFiles=new HashSet<string>();
    enum Key { Use,Back,Alt,Space,Master }
    static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
    static readonly Vector3 dir=P(-335,0,-202).normalized, lateral=Vector3.Cross(Vector3.up,dir);
    public static Vector3 Coast(float d,float h,float x=0)=>P(240,h,70)+dir*d+lateral*x;
    static void Active(Transform t,bool on){if(t.gameObject.activeSelf!=on)t.gameObject.SetActive(on);}
    static void Lift(Transform t,float h){var p=t.localPosition;p.y=h;t.localPosition=p;}
    static void Span(Transform t,Vector3 u,Vector3 v,float w){
        t.position=(u+v)*.5f;t.rotation=Quaternion.LookRotation(v-u);
        t.localScale=P(w,w,(v-u).magnitude);
    }
    Vector3 Feet=>motor.FeetPosition-room.position;
    bool Busy=>task!=0||ebb>=0||fold>0;
    bool On(ATTLockSurface x)=>ReferenceEquals(motor.GroundSurface,x);
    int Level=>s.level;
    void Say(string msg){notice=msg;noticeTime=2.35f;}
    bool Refuse(string msg){Say(msg);return false;}
    void Init(){
        var body=new GameObject("P3 | walker");
        body.transform.SetParent(transform);
        motor=body.AddComponent<PlayerMotor>();motor.enabled=false;
        motor.GetComponent<PlayerGravity>().Tuning=tuning;
        motor.Tuning=tuning;
        if(!Application.isPlaying)typeof(PlayerMotor).GetMethod("Awake",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(motor,null);
        motor.ApplyCapsuleDimensions();
        foreach(var p in new[]{a,b,launch,crate})MovingSurfaces.Register(p);
        MakeHorn();
        folder=Path.Combine(Application.persistentDataPath,"ATT_P3");
    }
    public void Release(){
        foreach(var p in new[]{a,b,launch,crate})MovingSurfaces.Unregister(p);
    }
    void OnDisable(){Release();if(Application.isPlaying){Time.timeScale=1;if(reflection)reflection.Release();}if(Application.isPlaying&&!recording){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}}
    void Place(Vector3 feet,float look=0,float tilt=10) {
        yaw=look;pitch=tilt;
        motor.Teleport(room.position+feet+Vector3.up*.025f,Quaternion.Euler(0,look,0));
        Physics.SyncTransforms();Pose();
    }
    void Face(Vector3 v){
        var r=Quaternion.LookRotation(v).eulerAngles;
        yaw=r.y;pitch=Mathf.DeltaAngle(0,r.x);
    }
    void Pose(){
        Vector3 p=motor.FeetPosition+Vector3.up*tuning.eyeHeight;
        if(detail && Level==7)p=Coast(200,Mathf.Max(-13.7f,SeaY+3),1.5f);
        float roll=fold>0&&!quiet?Mathf.SmoothStep(0,180,1-fold/1.25f):0;
        if(passage9)roll=fold>0?Tideglass.Roll(1-fold/span9,still9):0;
        else if(roll>90)roll-=180;
        eye.transform.SetPositionAndRotation(p,Quaternion.Euler(pitch,yaw,roll));
    }
    string FileOf(int level,bool replay=false)=>Path.Combine(folder,"station-"+level+(replay?"-before":"")+".json");
    string cached;
    void Save(bool replay=false){
        if(testing||recording||replaying||Busy||!motor.IsGrounded||still>0||jam)return;
        string path=FileOf(Level,replay);
        if(protectedFiles.Contains(path))return;
        string json=JsonUtility.ToJson(s);
        if(!replay && cached==json)return;
        try{
            P3State.Write(path,s);
            if(!replay)cached=json;
        }catch(Exception e){protectedFiles.Add(path);Debug.LogWarning(e.Message);Say("存档未写入，请检查可用空间");}
    }
    void Select(int level,bool fresh=false,bool replay=false) {
        P3State data=null;bool bad=false;
        string path=FileOf(level,replay);
        if(!fresh && !testing && !recording){
            try{data=P3State.Read(path,level);}
            catch(Exception e){bad=true;protectedFiles.Add(path);Debug.LogWarning(e.Message);}
        }
        if(replay&&data==null){Say("还没有退潮前的记录");return;}
        replaying=replay;
        Apply(data??new P3State{level=level});
        if(bad)Say("这份记录无法读取，已保留原文件");
    }
    void Apply(P3State data){
        s=data;room=rooms[Level-3];
        foreach(Transform z in rooms)Active(z,z==room);
        foreach(var p in new[]{a,b,launch,crate})MovingSurfaces.Register(p);
        if(Application.isPlaying){horn.Stop();Time.timeScale=1;}eye.cullingMask=~0;
        clock=motion=elapsed=still=noticeTime=fold=0;task=0;ebb=-1;
        jam=detail=paused=false;cached=null;
        Active(blocker,false);
        SetLight();
        Refresh(0);
        Respawn();
    }
    void Respawn(){
        switch(Level){
            case 3:
                if(s.spot==3)Place(P(0,3,16));
                else if(s.spot==2)Place(P(0,s.lifted?3:1.5f,9.4f));
                else if(s.spot==1)Place(P(0,s.filled?1.5f:0,3.2f));
                else Place(P(0,0,-2.8f),0,8);
                break;
            case 4:
                if(s.spot==3)Place(P(6.65f,3,6),90);
                else if(s.raised)Place(P(0,3,6),90);
                else if(s.launched)Place(P(-5.6f,0,6),90);
                else Place(P(-2.45f,0,-6.1f),16,-14);
                break;
            case 5:Place(P(0,0,s.spot==2?23.5f:s.spot==1?s.crossed?12:8:-3.7f),s.spot==2?180:0,10);break;
            case 6:
                if(s.next==3&&s.towerRoute)Place(P(4.55f,-4,0),270);
                else if(s.next==0)Place(P(0,0,2));
                else Place(Corner(s.next),s.next*90);break;
            case 7:
                if(s.street)Place(Coast(200,-29),Heading(dir),1);
                else TowerPose();break;
        }
    }
    static float Heading(Vector3 v)=>Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
    void TowerPose(){
        if(s.atB)Place(Coast(383,-3),Heading(-dir),2);
        else Place(Coast(4.48f,36),Heading(dir),12);
    }
    bool Begin(int id,float seconds){
        task=id;duration=seconds;elapsed=motion=0;return true;
    }
    bool Act(Key k=Key.Use){
        if(paused||fold>0||ebb>=0||!motor.IsGrounded)return false;
        if(task!=0){
            if(jam&&k==Key.Back){
                jam=false;task=31;elapsed=duration-elapsed;motion=1-motion;return true;
            }
            return false;
        }
        Vector3 p=Feet;
        switch(Level){
            case 3:
                if(p.z>15&&s.box&&k==Key.Use){Select(4);return true;}
                if(p.z<0 && k==Key.Use){s.tied=true;Say("缆绳已系好");return true;}
                if(On(a)&&k==Key.Use&&!s.filled) {
                    if(!s.tied)return Refuse("船还没系好");
                    if(p.z<.8f||p.z>5.2f)return Refuse("先站到浮桥中央");
                    return Begin(30,2.1f);
                }
                if(On(b)&&s.filled&&p.z>6.75f&&p.z<11.48f){
                    if(k==Key.Use&&!s.lifted)return Begin(32,2.2f);
                    if(k==Key.Back&&s.lifted&&!s.box)return Begin(33,2.2f);
                    if(k==Key.Alt&&s.lifted)return Begin(s.box?35:34,1.25f);
                }
                return Refuse("从乙池浮桥操作换水和浮箱");
            case 4:
                if(p.x>5.4f&&s.raised&&k==Key.Use){Select(5);return true;}
                if(!s.launched && p.z< -4){
                    if(k==Key.Use&&s.turns<2)return Begin(40,1.6f);
                    if(k==Key.Back){s.port=!s.port;return true;}
                    if(k==Key.Alt){
                        if(s.turns!=2)return Refuse("船底还没朝下");
                        if(!s.port)return Begin(41,1.6f);
                        return Begin(42,2.6f);
                    }
                }
                if(s.launched&&!s.raised&&On(launch)&&Mathf.Abs(p.x)<.72f&&k==Key.Use)return Begin(43,2.85f);
                return Refuse("到侧廊操作手轮，或站稳在船中央");
            case 5:
                if(s.bridge&&s.crossed&&p.z>22&&k==Key.Use){Select(6);return true;}
                if(s.bridge||p.z>-.45f)return false;
                if(k==Key.Use){s.tide=(s.tide+1)%3;still=1.3f;}
                else if(k==Key.Back)s.ring=s.ring==1?-1:s.ring+1;
                else if(k==Key.Alt)s.left=!s.left;
                else if(k==Key.Space)s.right=!s.right;
                else return false;
                return true;
            case 6:return CanalKey(k,p);
            case 7:return TowerKey(k);
        }
        return false;
    }
    void Finish(){
        switch(task){
            case 30:s.filled=true;s.spot=1;break;
            case 31:s.filled=false;break;
            case 32:s.lifted=true;s.spot=2;break;
            case 33:s.lifted=false;s.spot=2;break;
            case 34:s.box=true;break;
            case 35:s.box=false;break;
            case 40:s.turns++;break;
            case 41:Say("船已收回，换到下方的出口");break;
            case 42:s.launched=true;s.spot=1;break;
            case 43:s.raised=true;s.spot=2;break;
        }
        task=0;motion=elapsed=0;
    }
    public static Vector3 Corner(int i){
        switch(i){
            case 0:return P(0,0,0);
            case 1:return P(0,-1,60);
            case 2:return P(60,-2,60);
            case 3:return P(60,-3,0);
            default:return P(3.8f,-4,0);
        }
    }
    Vector3 Petal(float t){
        float v=Mathf.Repeat(t,16)/4;int i=(int)v;
        return Vector3.Lerp(Corner(i),Corner(i+1),v-i)+Quaternion.Euler(0,90*i,0)*P(.92f,.16f,0);
    }
    bool Near(Vector3 p,float r)=>Vector3.Distance(Feet,p)<r;
    bool CanalKey(Key k,Vector3 p) {
        if(Near(Corner(4),2.25f) && s.next==3){
            if(k==Key.Alt&&s.tabs==7){s.towerRoute=!s.towerRoute;return true;}
            if(k==Key.Use){
                if(s.towerRoute&&s.tabs==7){Select(7);return true;}
                s.laps++;s.next=0;Place(Corner(0),0,9);return true;
            }
        }
        if(k==Key.Back&&s.laps>0 && Near(Corner(0),3.5f)){
            s.next=3;Place(P(4.55f,-4,0),270,10);return true;
        }
        return Refuse("沿水流踩过三片铜舌，再去第四弯");
    }
    bool TowerKey(Key k) {
        if(s.dry){
            if(k==Key.Use&&!s.street && streetFloor.gameObject.activeSelf){
                s.street=true;detail=false;Place(Coast(200,-29),Heading(dir),1);return true;
            }
            return false;
        }
        if(k==Key.Master) {
            if(s.atB||!s.Intersect)return Refuse("两束光还没在中央浮标合拢");
            Save();Save(true);ebb=0;detail=false;Face(dir+Vector3.down*.22f);
            if(Application.isPlaying&&!recording)horn.Play();return true;
        }
        if(k==Key.Alt) {
            s.atB=!s.atB;TowerPose();return true;
        }
        if(k==Key.Use) {
            if(!s.split){
                s.aimA=(s.aimA+1)%3;s.aimB=(s.aimB+1)%3;
                s.lockA=s.lockB=s.gateA=s.gateB=false;
            } else if(s.atB){s.aimB=(s.aimB+1)%3;s.lockB=s.gateB=false;}
            else {s.aimA=(s.aimA+1)%3;s.lockA=s.gateA=false;}
            return true;
        }
        if(k==Key.Back){
            if(s.atB){s.lockB=!s.lockB;s.gateB=false;}
            else {s.lockA=!s.lockA;s.gateA=false;}
            return true;
        }
        if(k==Key.Space){
            if(s.atB&&!s.split){s.split=true;return true;}
            if(s.atB&&s.lockB){s.gateB=!s.gateB;return true;}
            if(!s.atB&&s.lockA){s.gateA=!s.gateA;return true;}
            return Refuse("先锁住透镜");
        }
        return false;
    }
    float AHeight=>task==30?motion*1.5f:task==31?(1-motion)*1.5f:s.filled?1.5f-Transfer:0;
    float Transfer=>1.5f*(task==32?motion:task==33?1-motion:s.lifted?1:0);
    float SeaY=>s.dry?-32:ebb<0?-7:ebb<=12?Mathf.Lerp(-7,-19.7f,ebb/12):Mathf.Lerp(-19.7f,-32,(ebb-12)/20);
    static void Move(ATTLockSurface p,Vector3 pos,float dt)=>p.MoveTo(p.transform,pos,dt);
    void Refresh(float dt){
        if(Level==3){
            float h=AHeight,k=1.5f+Transfer;
            for(int i=0;i<3;i++){
                var t=pools[i];float hi=(i==0?h:i==1?k:3)-.22f;
                t.localScale=P(9.95f,hi+3,5.96f);
                Lift(t,(hi-3)/2);
            }
            Move(a,P(0,h-.12f,3),dt);Move(b,P(0,k-.12f,9),dt);
            float boxOffset=task==34?1-motion:task==35?motion:s.box?0:1;
            Move(crate,P(3*boxOffset,k-.32f,13),dt);
            Span(tether,room.position+P(-1.32f,.84f,-.6f),room.position+P(-2.6f,h+.11f,.48f),.067f);
            Active(tether,s.tied);Active(feed,task==30&&!jam);Active(flow,task==32||task==33);
            Active(abGate,!s.filled||s.lifted||task!=0);
            Active(stairGate,s.filled||task!=0);Active(boxGate,!s.box||task!=0);
            Lift(channel,h);
        } else if(Level==4){
            drum.localRotation=Quaternion.Euler(0,0,180-90*(s.turns+(task==40?motion:0)));
            Active(portGate,!s.port);
            wrong.localRotation=Quaternion.Euler(0,0,s.port?90:0);
            float height=3*(s.raised?1:task==43?motion:0);
            float progress=s.launched?1:task==42?motion:task==41?.173f*Mathf.Sin(motion*Mathf.PI):0;
            Vector3 start=P(0,3.8f,0)+drum.localRotation*P(0,-3.8f,0);
            launch.transform.localRotation=drum.localRotation;
            Move(launch,start+drum.localRotation*P(0,-.115f,0)+P(0,height,6*progress),dt);
            Lift(lowerWater,height-.44f);
            Active(boatStop,!s.launched||task==43||s.raised);
            Active(pierStop,!s.raised);Active(dockBridge,s.launched&&!s.raised&&task!=43);
            Active(dockExit,s.raised);
        } else if(Level==5){
            float surface=-.83f+s.tide*.45f;
            Lift(mirrorWater,surface);
            Lift(under,2*surface);
            ring.localPosition=P(s.ring*1.35f,1.76f,1.88f);
            left.localRotation=Quaternion.Euler(0,0,s.left?0:-32);
            right.localRotation=Quaternion.Euler(0,0,s.right?0:32);
            Active(bridge,s.bridge);Active(lamps,s.bridge);
            Active(westStop,!s.bridge);Active(eastStop,!s.bridge);
            bool other=s.crossed;
            Active(city,other);Active(real,!other);
            Active(under,!other);
            if(lake.sharedMaterial!=(lowCost||other?flatMirror:glass))lake.sharedMaterial=lowCost||other?flatMirror:glass;
            eye.cullingMask=lowCost&&!other?~0:~(1<<17);
        } else if(Level==6){
            petal.localPosition=Petal(clock);
            for(int i=0;i<3;i++)Active(tabs[i],(s.tabs&(1<<i))!=0);
            Lift(weight,s.towerRoute?-1.6f:-3.4f);
            Active(branch,s.towerRoute);
        } else if(Level==7){
            float y=SeaY;Lift(sea,y-.12f);Lift(fleet,y+32);
            skiff.position=P(boatAnchor.x,Mathf.Max(y+.03f,-19.67f),boatAnchor.z);
            Active(ropes,y<=-19.699f);
            for(int i=0;i<3;i++){
                var t=floats[i];t.position=Coast(174,y,i*39-39);
                Active(t,ebb<1&&!s.dry);
            }
            for(int i=0;i<2;i++){
                var end=floats[i==0?s.aimA:s.aimB].position+Vector3.up*.66f;
                Span(beams[i],i==0?Coast(5.7f,38.28f,2.54f):passage9?Coast(370.97f,-4.03f):Coast(381.78f,-.72f,-2.54f),end,(i==0?s.gateA:s.gateB)?.49f:.105f);
                Active(beams[i],ebb<1&&!s.dry);
            }
            halo.position=floats[1].position+Vector3.up*.5f;
            Active(halo,s.Intersect&&ebb<1&&!s.dry);
            Active(streetFloor,s.dry);Active(sluice,!s.dry);Active(exitSeal,!s.dry);
            SetLight();
        }
        Physics.SyncTransforms();
    }
    void Observe(){
        if(!motor.IsGrounded)return;
        var p=Feet;
        if(Level==3&&s.box&&p.z>15)s.spot=3;
        if(Level==4&&s.raised&&p.x>5.3f)s.spot=3;
        if(Level==5&&s.bridge&&fold<=0){
            if((!s.crossed&&p.z>10.35f)||(s.crossed&&p.z<9.65f)) {
                s.spot=1;
                if(passage9)Begin9();
                else {s.crossed=!s.crossed;fold=quiet?.32f:1.25f;SetLight();}
            }
            if(p.z>22)s.spot=2;
            if(p.z<-.35f)s.spot=0;
        }
        if(Level==6 && s.next<3 && Near(Corner(s.next+1),2.1f)){
            s.tabs|=1<<s.next;s.next++;
        }
    }
    void Step(Vector2 keys,float dt){
        if(paused)return;
        noticeTime-=dt;
        int n=Mathf.Max(1,Mathf.CeilToInt(dt*60));
        float h=dt/n;
        for(int i=0;i<n;i++){
            clock+=h;
            if(task!=0){
                float u=Mathf.Clamp01((elapsed+h)/duration);
                jam=task==30 && Physics.CheckBox(room.position+P(0,1.5f*Mathf.SmoothStep(0,1,u)+tuning.height+.025f,3),
                    P(1.14f,.04f,2.89f),Quaternion.identity,1<<2,QueryTriggerInteraction.Ignore);
                if(!jam){elapsed+=h;motion=Mathf.SmoothStep(0,1,u);if(u>=1)Finish();}
            }
            if(Level==5){
                still=Mathf.Max(0,still-h);
                if(fold>0){fold=Mathf.Max(0,fold-h);if(passage9)Switch9();}
                if(!s.bridge&&(passage9?Align9(h):s.Aligned&&still==0)){s.bridge=true;Say("两端已合拢，桥面锁定");}
            }
            if(ebb>=0){
                ebb=Mathf.Min(32,ebb+h);if(ebb>31.999f)ebb=32;
                if(ebb>=32 && SeaY<=-32){
                    Active(streetFloor,true);Physics.SyncTransforms();
                    bool Safe(float distance)=>Physics.Raycast(Coast(distance,-27.7f),Vector3.down,out var hit,3)&&hit.collider.transform.IsChildOf(streetFloor);
                    if(Safe(92)&&Safe(200)&&Safe(384)){
                        s.dry=true;ebb=-1;detail=false;Say("海堤已开放");
                    }
                }
            }
            Refresh(h);
            bool stop=task!=0||Level==7&&!s.street||passage9&&fold>0;
            motor.MoveInput=stop?Vector2.zero:Vector2.ClampMagnitude(keys,1);
            motor.transform.rotation=Quaternion.Euler(0,yaw,0);
            motor.Simulate(h);
            Observe();
            if(Feet.y<(Level==7?-32:Level==6?-6:-2.2f)) {rescues++;Respawn();}
        }
        Pose();Save();
    }
    public void Preview(){
        s=new P3State{level=3};room=rooms[0];
        foreach(var r in rooms)Active(r,r==room);
        Active(blocker,false);Refresh(0);SetLight();
        eye.transform.SetPositionAndRotation(room.position+P(0,1.65f,-2.8f),Quaternion.Euler(8,0,0));
    }
}
}
