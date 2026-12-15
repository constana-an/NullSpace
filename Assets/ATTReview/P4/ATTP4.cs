using System;
using System.IO;
using UnityEngine;
using NullSpace.Player;
using NullSpace.Puzzles;
using static ATT.Route4;

namespace ATT {
public partial class ATTP4:MonoBehaviour {
    public ATTP3 space;
    public ATTLock ship;
    public ATTCafe cafe;
    public ATTLockSurface cabin;
    public Transform shutter,upperGuard,lowerGuard,flood,returnDoor,middle,switchLamp,deadEnd;
    public Renderer lens;
    ChapterSave w;
    PlayerMotor actor;
    Camera eye;
    float yaw,pitch,travel,noticeFor;
    int zone=-1,falls;
    bool paused,quiet,simple,review,replay,protectedFile;
    string folder,notice,last,prior;
    enum Press { E,Q,F,Space,G }
    P3State State(int n)=>w.states[n-3];
    P3State Tower=>State(7);
    Vector3 Feet=>actor.FeetPosition;
    bool Pilot=>ship.IsPilot&&!w.landed;
    bool During=>space.TideTime>=0;
    static float Direction(Vector3 d)=>Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
    bool Near(Vector3 p,float radius)=>Vector3.Distance(Feet,p)<radius;
    static void Active(Transform t,bool show){if(t.gameObject.activeSelf!=show)t.gameObject.SetActive(show);}
    void Tip(string text){notice=text;noticeFor=2.6f;}
    void Init4(){
        space.passage9=nine;actor=space.Bind4();eye=space.eye;
        cafe.Attach(actor,eye);ship.Attach(actor,eye);
        MovingSurfaces.Register(cabin);
        folder=Path.Combine(Application.persistentDataPath,"ATT_P4");
    }
    void OnDisable(){
        if(!actor)return;
        MovingSurfaces.Unregister(cabin);space.Dispose4();ship.Release4();
        if(viewRT)viewRT.Release();
        if(Application.isPlaying){Time.timeScale=1;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
    }
    void Place(Vector3 p,float y,float tilt=9){
        actor.Teleport(p+Vector3.up*.022f,Quaternion.Euler(0,y,0));yaw=y;pitch=tilt;
        Physics.SyncTransforms();Pose();
    }
    void Pose(){
        eye.transform.SetPositionAndRotation(Feet+Vector3.up*space.tuning.eyeHeight,Quaternion.Euler(pitch,yaw,0));
    }
    int Locate(){
        var p=Feet;
        if(w.completed)return 10;
        if(w.seaTower||During||Tower.dry&&p.y<.75f)return 7;
        if(Pilot)return 2;
        if(p.x< -186)return p.z<12&&p.x> -207?1:0;
        if(p.x< -100)return p.z>36.9f?2:8;
        if(p.x< -73&&p.z<106.5f)return p.z<82.8f?8:3;
        if(p.x> -47&&p.x< -29.15f&&p.z>=107.16f&&p.z<124)return 4;
        if(p.z>=122.15f&&p.z<158&&Mathf.Abs(p.x)<6)return 5;
        if(p.z>157&&p.x< -5)return 9;
        if(p.x>=178&&p.z>=82.15f&&p.y>18&&p.y<26)return 6;
        if(p.x>208&&p.z<80||p.y<.75f&&Tower.dry)return 7;
        return 8;
    }
    void Zone(){
        int next=Locate();
        if(next==zone)return;
        zone=next;noticeFor=0;
        space.Link(State(zone>=3&&zone<=7?zone:zone==9?5:3));
        space.Lighting4();eye.cullingMask=~(1<<17);
        if(zone!=2)ship.film.enabled=false;
        if(zone==8&&Feet.z>118){space.Link(State(6));space.Lighting4();}
    }
    void Extras(float dt){
        float u=travel>0?Mathf.SmoothStep(0,1,1-travel/4):0;
        float y=12*(w.up?1-u:u);
        cabin.MoveTo(cabin.transform,Lift+P(0,y-.15f,0),dt);
        Active(upperGuard,!w.up||travel>0);Active(lowerGuard,w.up||travel>0);
        Active(flood,!Tower.dry);
        Active(shutter,!w.laundry);
        switchLamp.localRotation=Quaternion.Euler(0,0,w.alley?90:0);
        if(!State(5).crossed&&!State(6).towerRoute&&!Tower.dry)space.sea.position=P(0,-.12f,0);
        else if(!During&&!Tower.dry)space.sea.position=P(0,-7.12f,0);
    }
    void Restore4(ChapterSave data){
        if(nine){dial9=-1;space.Reset9();nine.passage.gameObject.SetActive(!data.states[4].dry&&!data.completed);}
        w=data;zone=-1;travel=noticeFor=0;paused=false;
        if(Application.isPlaying){Time.timeScale=1;space.horn.Stop();}
        Active(space.skiff,true);space.Clear4();cafe.Rebuild(w.completed?false:w.open);
        foreach(var state in w.states){space.Link(state);space.Sync4();}
        ship.Rebuild(w.dock,w.alley,w.landed);
        Extras(0);Physics.SyncTransforms();
        if(!Pilot)Place(w.feet,w.yaw,w.pitch);
        else {yaw=ship.Look4;pitch=ship.Tilt4;}
        Zone();
        last=JsonUtility.ToJson(w);
        if(w.completed)Noon();
    }
    void Noon(){
        space.sea.position=P(0,-.12f,0);
        space.fleet.position=P(0,32,0);
        Active(space.ropes,false);Active(space.skiff,false);
        space.Link(State(3));space.Lighting4();
    }
    string PathOf(bool before)=>Path.Combine(folder,before?"before.json":"chapter.json");
    void Load4(bool before=false){
        var path=PathOf(before);
        try{
            var json=review?(before?prior:last):File.Exists(path)?File.ReadAllText(path):null;
            if(json==null&&before){Tip("还没有退潮前的记录");return;}
            var data=json==null?new ChapterSave():ChapterSave.Parse(json);
            replay=before;Restore4(data);
        }catch(Exception e){
            protectedFile=true;Debug.LogWarning(e.Message);
            if(w==null)Restore4(new ChapterSave());
            Tip("记录无法读取，已保留原文件");
        }
    }
    void Save4(string id,bool before=false){
        if(travel>0||During||!space.Stable||cafe.Moving||!ship.Stable||(!Pilot&&!actor.IsGrounded))return;
        if(zone==2){
            var d=ship.Capture4();if(d==null||!d.Valid())return;w.dock=d;
        }
        w.open=cafe.Raised||w.open&&w.completed;
        w.point=id;w.feet=Feet;w.yaw=Mathf.DeltaAngle(0,yaw);w.pitch=pitch;
        var json=JsonUtility.ToJson(w);
        if(!before&&json==last)return;
        if(review&&!w.Valid())throw new InvalidDataException(json);
        if(before)prior=json;else last=json;
        Evidence(id,json,before);
        if(review||replay||protectedFile)return;
        if(Campaign12){Save12(json,before);return;}
        try{if(nine)Commit9(json,before);else ChapterSave.Write(PathOf(before),json);}
        catch(Exception e){protectedFile=true;Debug.LogWarning(e.Message);Tip("写入失败，原存档已保留");}
    }
    void Checkpoint(){
        if(!actor.IsGrounded&&!Pilot||w.completed||During||travel>0||!space.Stable||cafe.Moving)return;
        string mark=null;
        if(zone==0&&Near(P(-208,3.3f,2),1))mark="Entrance";
        if(zone==1&&Near(P(-200,3.3f,4),1.1f))mark=cafe.Raised?"Open":"Cafe";
        if(zone==1&&Near(P(-190,3.3f,4),.94f))mark="Arch";
        if(zone==1&&cafe.Raised&&w.point!="Open"&&Feet.x< -198.65f&&Feet.x> -202)mark="Open";
        if(zone==2){
            if(ship.InGarden)w.salt=true;
            var snap=ship.Capture4();
            if(snap!=null&&snap.Valid()&&ship.Stable) {
                mark=ship.BerthHigh?(w.alley?"Alley":"Fourth"):ship.InGarden?"Salt":snap.place+"_"+snap.level;
                if(mark==w.point&&JsonUtility.ToJson(w.dock)==JsonUtility.ToJson(snap)&&w.alley==savedAlley)return;
                savedAlley=w.alley;Save4(mark);return;
            }
        }
        if(zone==8){
            if(Near(P(-80,12.3f,76),1))mark="Balcony";
            if(Near(P(-68,15.3f,107),1))mark="Bell";
            if(Near(Lift+(w.up?Vector3.up*12:Vector3.zero),.83f))mark=w.up?"LiftTop":"LiftBase";
            if(Near(P(0,6.3f,121),1))mark="Bay";
            if(Near(P(0,6.3f,164),1))mark="Church";
            if(Near(P(95,6.3f,84),1))mark="Aqueduct";
        }
        if(zone==3){
            if(Near(Pool+P(0,0,-2.6f),1.25f))mark=State(3).tied?"Tied":"Station";
            if(Near(Pool+P(0,1.5f,3),1.5f))mark="RaisedA";
            if(Near(Pool+P(0,State(3).lifted?3:1.5f,9),1.64f))mark=State(3).box?"Box":State(3).lifted?"RaisedB":"Joined";
            if(Near(Pool+P(0,3,16),1))mark="C";
        }
        if(zone==4){
            var d=State(4);
            if(Feet.z<110.5f)mark="Dock"+d.turns+(d.port?"P":"S")+(d.launched?"Out":"");
            if(d.raised&&Near(Port+P(0,3,6),.8f))mark="High";
            if(Near(Port+P(6.6f,3,6),1))mark="Gallery";
        }
        if(zone==5&&State(5).bridge){
            if(Feet.z<130)mark="Bridge";
            else if(Feet.z>152)mark="Mirror";
            else if(Feet.z>141&&Feet.z<144)mark="Across";
        }
        if(zone==9&&w.laundry)mark="Laundry";
        if(zone==6) {
            var t=State(6);
            if(Near(Canal+ATTP3.Corner(t.next),1.55f))mark="Bend"+t.next+"_"+t.laps;
            if(t.towerRoute&&Near(Canal+ATTP3.Corner(4),1.6f))mark="Redirect";
        }
        if(zone==7){
            if(Near(Landing,1.6f))mark=Tower.dry?"Dusk":Tower.Intersect?"Aligned":Tower.gateA?"LockedA":"Tower";
            if(w.seaTower&&(!nine||AtWheel9||AtReturn9))mark=nine&&AtReturn9?"SeaDoor":Tower.gateB?"LockedB":"Sea";
            if(Near(Turn(Count/2),1.8f))mark="Middle";
            if(nine&&!Tower.dry&&AtLanding9)mark="ShoreDoor";
            if(Tower.dry){
                if(Near(Coast(11,10),1))mark="Dyke";
                if(Near(Coast(94,-29),1.3f))mark="Dry";
                if(Near(Coast(200,-29),1.3f)){Tower.street=true;mark="Town";}
                if(Near(Coast(382,-30),1.4f))mark="Last";
            }
        }
        if(mark!=null&&mark!=w.point)Save4(mark);
    }
    bool savedAlley;

    bool Action4(Press k=Press.E){
        if(!Campaign12||replay)return ApplyAction4(k);
        // Several mechanisms save synchronously inside ApplyAction4.
        run12.moves++;
        if(ApplyAction4(k))return true;
        run12.moves--;
        return false;
    }
    bool ApplyAction4(Press k){
        if(paused||w.completed||During||travel>0)return false;
        if(zone==1&&k==Press.E)return cafe.Operate();
        if(zone==2){
            if(nine&&ship.InWarehouse&&(k==Press.F||k==Press.Q))return ship.Stable&&SwitchPort9(k);
            if(k==Press.F&&ship.InWarehouse&&ship.Stable){
                w.alley=!w.alley;ship.SetRoute(w.alley);Tip(w.alley?"门已接到后巷":"门已接到四楼阳台");return true;
            }
            if(ship.BerthHigh&&k==Press.E){
                if(w.alley){Tip("后巷不通，按 S 倒回仓库");return false;}
                if(!w.landed){
                    w.dock=ship.Capture4();w.landed=true;ship.Stand();yaw=0;pitch=9;return true;
                }
            }
            if(k!=Press.E&&k!=Press.Q)return false;
            bool ok=ship.Operate(k==Press.Q);
            yaw=ship.Look4;pitch=ship.Tilt4;
            return ok;
        }
        if(!actor.IsGrounded)return false;
        if(w.landed&&zone==8&&Near(Balcony+P(0,.3f,10),1.55f)&&k==Press.E){
            w.landed=false;ship.Board();yaw=0;pitch=4;Zone();return true;
        }
        if(zone==8&&k==Press.E){
            bool above=Near(Lift+Vector3.up*12,2.65f),below=Near(Lift,2.65f);
            if(above||below){
                if(!w.cage&&!below){Tip("门闩在倒港一侧");return false;}
                if(!w.cage){w.cage=true;Save4("LiftOpen");Tip("笼门已开，站到中央按 E");return true;}
                if(w.up&&below||!w.up&&above){travel=4;return true;}
                if(!ReferenceEquals(actor.GroundSurface,cabin)||!Near(Lift+Vector3.up*(w.up?12:0),.86f)){
                    Tip("站到升降笼中央");return false;
                }
                travel=4;return true;
            }
        }
        if(zone==9&&Near(P(-14,6.3f,163),2.1f)&&k==Press.E){
            w.laundry=true;Tip("破洞里能看见第二座灯塔");return true;
        }
        if(zone>=3&&zone<=6){
            if(zone==6&&k==Press.E&&State(6).towerRoute&&Near(Canal+ATTP3.Corner(4),2.25f)){
                Place(Landing,Direction(Axis),12);Zone();return true;
            }
            bool ok=space.Use4((int)k);
            if(zone==6&&ok&&(k==Press.E||k==Press.Q)){
                yaw=eye.transform.eulerAngles.y;pitch=10;
            }
            return ok;
        }
        if(zone!=7)return false;
        if(Tower.dry&&Near(Coast(384,-30),2.6f)&&k==Press.E){
            w.completed=true;Tower.street=true;cafe.Rebuild(false);
            if(lastLight)Place(Meridian.Entry,77,7);
            else Place(P(-202,3.3f,4),90,6);
            Zone();Noon();
            Tip("退潮之后");return true;
        }
        if(k==Press.F&&!Tower.dry){
            if(w.seaTower){
                if(nine&&!AtReturn9){Tip("上楼回到红门");return false;}
                w.seaTower=Tower.atB=false;
                if(nine)Place(Tideglass.ShoreDoor,Direction(-Axis),10);
                else Place(Turn(Count/2),Direction(Axis),6);
                return true;
            }
            if(nine?AtLanding9:Near(Turn(Count/2),3.32f)){
                w.seaTower=Tower.atB=true;Place(BDoor,Direction(-Axis),1);return true;
            }
        }
        if(nine&&w.seaTower&&!AtWheel9){Tip("下楼到海塔透镜前");return false;}
        if(!w.seaTower&&!Near(Landing,2.35f))return false;
        if(k==Press.G&&Tower.Intersect&&!Tower.atB&&!Tower.dry){
            if(nine&&!actor.IsGrounded)return false;
            Save4("Aligned");Save4("Before",true);
            yaw=Direction(Axis)+(lastLight?LastLight.Yaw:0);pitch=lastLight?LastLight.Pitch:12;
            if(Application.isPlaying)space.horn.Play();
        }
        bool changed=space.Use4((int)k);
        if(changed&&!During){space.Sync4();Save4(w.seaTower?"LensB":"LensA");}
        return changed;
    }
    void Sim(Vector2 input,float dt){
        if(paused)return;
        if(Campaign12&&!replay&&!w.completed)run12.seconds+=dt;
        int n=Mathf.Max(1,Mathf.CeilToInt(dt*60));float h=dt/n;
        for(int i=0;i<n;i++){
            noticeFor-=h;Zone();
            if(w.completed){
                Pose();if(actor.IsGrounded&&w.point!="End")Save4("End");
                if(!actor.IsGrounded){actor.MoveInput=Vector2.zero;actor.Simulate(h);}
                continue;
            }
            if(travel>0){
                travel=Mathf.Max(0,travel-h);
                if(travel==0)w.up=!w.up;
                input=Vector2.zero;
            }
            Extras(h);
            if(zone==1){cafe.Run(input,h,yaw,pitch,quiet);if(!cafe.Moving)w.open=cafe.Raised;}
            else if(zone==2){
                ship.Run(input,h,yaw,pitch);
                yaw=ship.Look4;pitch=ship.Tilt4;
            }
            else if(zone>=3&&zone<=6||During){
                space.Run(input,h,yaw,pitch,quiet,simple);
                if(zone==7&&Tower.dry)Active(flood,false);
            }else{
                if(w.seaTower&&!nine)input=Vector2.zero;
                actor.MoveInput=Vector2.ClampMagnitude(input,1);
                actor.transform.rotation=Quaternion.Euler(0,yaw,0);
                Physics.SyncTransforms();actor.Simulate(h);Pose();
            }
            if(!Pilot&&(!actor.IsGrounded&&actor.Velocity.y< -9||Feet.y< -31.5f)){
                falls++;Restore4(ChapterSave.Parse(last));Tip("已回到上一个落脚点");return;
            }
            if(zone==7&&Tower.dry)Active(flood,false);
            if(Locate()==zone)Checkpoint();
        }
    }
}
}
