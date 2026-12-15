using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Spatial;

namespace ATT {
public partial class ATTLock : MonoBehaviour {
    public Camera eye;
    public PlayerTuning tuning;
    public Transform water,boat,stairStop,entryStop,entryBar,dial,winch,sluice,pipe,floatMark,headStream,drain;
    public Transform cleat,rope,coil,bolt,door,helmPin,deckStop,awning,plank,backStop,storeStop;
    public Transform latch,ladder,lever,gate,low,high,blockLow,blockHigh;
    public ATTLockSurface hull,raft;
    const float X=LockState.Track, Z=LockState.Berth;
    static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
    static readonly Vector3 StartFeet=P(-.33f,1.8f,-9.36f);
    LockState s=new LockState();
    PlayerMotor motor;
    MaterialPropertyBlock props;
    bool paused,recording,testing,preventWrite;
    float yaw,pitch,noticeFor,climb,rebound;
    string notice,file,lastJson;
    bool climbingUp;
    Vector3 climbFrom;
    int rescues;
    Vector3 Feet=>motor.FeetPosition-transform.position;
    bool OnDeck=>ReferenceEquals(motor.GroundSurface,hull);
    bool OnFloat=>ReferenceEquals(motor.GroundSurface,raft);
    bool Occupied=>Feet.z> -6.44f && Feet.x<4 && !OnDeck && !OnFloat;
    static void Active(Transform t,bool on){if(t.gameObject.activeSelf!=on)t.gameObject.SetActive(on);}
    static void Height(Transform t,float y){var p=t.localPosition;p.y=y;t.localPosition=p;}
    static DoorFrame Frame(Transform t,bool reverse)=>new DoorFrame(t.position,Quaternion.Euler(0,reverse?180:0,0),2.2f,2.2f,.26f,Vector3.down,t.position-Vector3.up*.6f);
    Vector3 BoatPosition() {
        var p=P(X*Mathf.SmoothStep(0,1,s.tow)+s.lateral,s.Deck,s.z);
        return s.upper?DoorTraversalSolver.RigidPoint(Frame(low,false),Frame(high,true),transform.position+p)-transform.position:p;
    }
    public void Preview() {
        Active(awning,false);Active(blockLow,false);Active(blockHigh,false);
        Sync(0);
    }
    void Sync(float dt) {
        Height(water,s.water-.03f);
        hull.MoveTo(boat,BoatPosition(),dt);
        raft.MoveTo(raft.transform,P(X*Mathf.SmoothStep(0,1,s.tow),s.Deck-.1f,-4.55f),dt);
        bool ramp=s.Full;
        Active(plank,ramp);Active(storeStop,!ramp);Active(deckStop,!ramp);
        Active(entryBar,!s.Mid);Active(entryStop,!s.Mid);Active(backStop,!s.Mid);
        Active(stairStop,s.water>0||!s.Idle);
        Active(ladder,s.ladder);Active(door,!s.bolt);Active(bolt,!s.bolt);
        Active(rope,!s.free);Active(coil,s.free);
        if(!s.free) {
            var a=cleat.localPosition+Vector3.up*.45f;
            var b=boat.localPosition+P(-.51f,.09f,1.64f);
            rope.localPosition=(a+b)/2;rope.localRotation=Quaternion.LookRotation(b-a);rope.localScale=P(.046f,.046f,(a-b).magnitude);
        }
        bool up=s.valve==LockState.Valve.Head,down=s.valve==LockState.Valve.Well;
        dial.localRotation=Quaternion.Euler(0,0,-s.water*185);
        pipe.localRotation=Quaternion.Euler(0,0,up?-55:down?55:0);
        Height(sluice,1.06f+(up||down?1.09f:0));
        winch.localRotation=Quaternion.Euler(0,0,-s.tow*545+Mathf.Sin(rebound*8)*30);
        Height(floatMark,s.Deck);
        Active(headStream,up&&!s.jam);Active(drain,down);Height(drain,s.water+.008f);
        Height(gate,s.side?7.33f:4.15f);
        lever.localRotation=Quaternion.Euler(0,0,s.side?-90:0);
        // Two static approaches, one active view. Never duplicate the rider or hull.
        eye.cullingMask=~(1<<(s.upper?Interior:Balcony));
        if(props==null)props=new MaterialPropertyBlock();
        props.SetFloat("_Flow",up?1:down?-1:0);water.GetComponent<Renderer>().SetPropertyBlock(props);
        Physics.SyncTransforms();
    }
    void Place(Vector3 f,float direction,float tilt=10) {
        yaw=direction;pitch=tilt;
        motor.Teleport(transform.position+f+Vector3.up*.018f,Quaternion.Euler(0,yaw,0));Pose();
    }
    void Pose(){
        var p=s.helm?boat.position+P(0,.83f,0):motor.FeetPosition+Vector3.up*tuning.eyeHeight;
        eye.transform.SetPositionAndRotation(p,Quaternion.Euler(pitch,yaw,0));
    }
    void Init() {
        var player=new GameObject("Lock rider");player.transform.SetParent(transform,false);
        motor=player.AddComponent<PlayerMotor>();motor.enabled=false;
        motor.GetComponent<PlayerGravity>().Tuning=tuning; motor.Tuning=tuning;
        if(!Application.isPlaying)typeof(PlayerMotor).GetMethod("Awake",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(motor,null);
        motor.ApplyCapsuleDimensions();
        MovingSurfaces.Register(hull);MovingSurfaces.Register(raft);
        file=Path.Combine(Application.persistentDataPath,"ATT_P2","lock-v1.json");
        Preview();
    }
    void Seat(bool sit) {
        s.helm=sit;
        if(sit) {
            motor.EnterStasis();motor.GetComponent<CapsuleCollider>().height=1.03f;
            motor.transform.position=boat.position+Vector3.up*.515f;
            yaw=0;pitch=4;Pose();
        } else {
            motor.ExitStasis();motor.ApplyCapsuleDimensions();
            Place(P(X,3.3f,Z),90);
        }
    }
    void Restore(LockSave data){
        s=LockState.Restore(data);climb=noticeFor=rebound=0;
        motor.ExitStasis();motor.ApplyCapsuleDimensions();
        Sync(0);
        switch(data.place) {
            case "arch":Place(P(-1,.03f,4),180);break;
            case "store":Place(P(5.65f,3.3f,-1.45f),0);break;
            case "boat":Place(P(X,s.Deck,Z),90);break;
            case "helm":Seat(true);break;
            default:Place(StartFeet,0);break;
        }
        Pose();
    }
    LockSave Snapshot() {
        if(!s.Idle||climb>0||s.Traffic||Mathf.Abs(s.speed)>.001f)return null;
        string where;
        if(s.helm)where="helm";
        else if(!motor.IsGrounded)return null;
        else if(OnDeck)where="boat";
        else if(OnFloat) return null;
        else if(Feet.z< -6.46f)where="quay";
        else if(Feet.x>4.4f && Feet.y>3.21f)where="store";
        else if(s.water==0 && Feet.z>2.3f && Feet.y<.1f)where="arch";
        else return null;
        return new LockSave{level=s.Level,free=s.free,rail=s.Rail,bolt=s.bolt,ladder=s.ladder,side=s.side,place=where,z=s.z};
    }
    void SaveSafe() {
        if(recording||testing||preventWrite)return;
        var data=Snapshot(); if(data==null || !data.Valid())return;
        var json=JsonUtility.ToJson(data);if(json==lastJson)return;
        try {data.Write(file);lastJson=json;}
        catch(Exception ex){preventWrite=true;Debug.LogWarning(ex.Message);Say("无法写入进度，本次可继续游玩");}
    }
    void Load() {
        var data=LockSave.Read(file,out string reason);
        Restore(data??new LockSave());
        if(reason!=null) {
            preventWrite=true;Debug.LogWarning("ATT_LOCK retained "+reason);
            Say("旧记录无法读取，已保留原文件");
        } else if(data!=null)Say("已回到上次停靠点");
    }
    bool Ceiling(float h) {
        // Query the next common clearance envelope before moving the water or any rider.
        float top=OnDeck||OnFloat? tuning.height+.04f:.58f;
        return Physics.CheckBox(transform.position+P(boat.localPosition.x,h+.3f+top*.5f,Z),
            P(.675f,top*.5f,1.8f),Quaternion.identity,1<<2,QueryTriggerInteraction.Ignore);
    }
    bool ExitBlocked(bool toHigh) {
        // Test destination geometry even though we hide that environment from this camera.
        var frame=toHigh?high:low;
        return Physics.CheckBox(frame.position+P(0,.46f,toHigh?2.03f:-2.03f),
            P(.675f,.89f,2.12f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
    }
    void Say(string message){notice=message;noticeFor=2.2f;}
    enum Use { None,Dial,Winch,Cleat,Bolt,Chain,Latch,Climb,Lever,Helm,Drive }
    Use Nearby() {
        if(s.helm)return Use.Drive;
        if(!motor.IsGrounded || climb>0)return Use.None;
        var p=Feet;
        if(OnDeck)return s.side?Use.Helm:Use.Chain;
        if(OnFloat)return Use.None;
        if(p.z< -6.05f) {
            if(s.ladder && Mathf.Abs(p.x-5.67f)<1.28f && p.z> -8.2f)return Use.Climb;
            if(p.z> -8.68f&&Mathf.Abs(p.x)<2.15f)return p.x<0?Use.Dial:Use.Winch;
        }
        if(p.y<.13f && p.z>6.61f) {
            if(!s.free && Vector3.Distance(p,cleat.localPosition)<2.1f)return Use.Cleat;
            if(s.free && !s.bolt && p.z>=12 && p.z<14)return Use.Bolt;
        }
        if(p.x>4.15f&&p.y>3.22f) {
            if(p.z< -2.03f)return s.ladder?Use.Climb:Use.Latch;
            if(p.z>-.67f && p.z<2.85f && p.x<6.49f)return Use.Lever;
        }
        return Use.None;
    }
    bool Act(bool alt=false) {
        if(paused||climb>0)return false;
        switch(Nearby()) {
            case Use.Dial:
                if(s.Route(alt?-1:1,Occupied,false))return true;
                Say(s.side?"先合上仓库侧闸":Occupied?"先退回闸台":s.Idle?"已经到头了":"闸板还没合上");break;
            case Use.Winch:
                if(s.Tow())return true;
                rebound=.39f;Say(!s.free?"船尾还系着绳":s.Rail?"船已靠岸":"水线还没对上导轨");break;
            case Use.Cleat:
                if(s.water==0 && s.Idle){s.free=true;Say("短缆已解开");return true;}break;
            case Use.Bolt:s.bolt=true;return true;
            case Use.Chain:
                if(!s.jam && (Feet.z<Z-1.24f || Feet.x>X+.23f)) {Say("先站到甲板中央");return false;}
                if(s.Route(alt?-1:1,false,true))return true;
                Say(s.jam?"上方有遮挡，拉短链退水":"链条拉不动了");break;
            case Use.Latch:s.ladder=true;Say("吊梯已放下");return true;
            case Use.Climb:
                climbingUp=Feet.y<3;climb=1.2f;climbFrom=Feet;motor.EnterStasis();return true;
            case Use.Lever:
                if(s.Gate())return true;
                Say(!s.ladder?"先放下回程梯":"水线还没齐平");break;
            case Use.Helm:Seat(true);return true;
            case Use.Drive:
                if(alt) {
                    if(!s.Gate()){Say("船身仍在门内");break;}
                    Say(s.side?"侧闸已打开":"侧闸已关闭");return true;
                }
                if(s.z==Z && s.speed==0){Seat(false);return true;}
                Say("靠回下层泊位才能离座");break;
        }
        return false;
    }
    void Step(Vector2 input,float dt) {
        if(paused)return;
        noticeFor-=dt;rebound=Mathf.Max(0,rebound-dt);
        int n=Mathf.Max(1,Mathf.CeilToInt(dt*60));
        float h=dt/n;
        for(int j=0;j<n;j++) {
            if(climb>0) {
                climb=Mathf.Max(0,climb-h);
                float u=1-climb/1.2f;
                var end=climbingUp?P(5.67f,3.3f,-3.05f):P(5.67f,1.8f,-7.1f);
                var p=Vector3.Lerp(climbFrom,end,Mathf.SmoothStep(0,1,climbingUp?u*1.55f-.55f:u*1.55f));
                p.y=Mathf.Lerp(climbFrom.y,end.y,Mathf.SmoothStep(0,1,climbingUp?u*2:u*2-1));
                motor.transform.position=transform.position+p+Vector3.up*.92f;
                if(climb==0){motor.ExitStasis();Place(end,climbingUp?0:180);}
                continue;
            }
            if(s.helm) {
                s.Sail(h,input,ExitBlocked);Sync(h);
                motor.transform.position=boat.position+Vector3.up*.515f;
                if(s.speed==0 && input.y!=0 && Mathf.Abs(Mathf.Abs(s.z-LockState.Seam)-LockState.Reserve)<.01f)Say("出口有障碍，先退回去");
                continue;
            }
            s.Advance(h,Ceiling);
            Sync(h);
            if(!s.Idle && (OnDeck||OnFloat))input=Vector2.zero;
            motor.transform.rotation=Quaternion.Euler(0,yaw,0);
            motor.MoveInput=Vector2.ClampMagnitude(input,1);
            motor.Simulate(h);
            if(Feet.y<-.35f) {rescues++;Place(StartFeet,0);Say("已回到闸台");}
        }
        Pose();SaveSafe();
    }
    void Pause(bool state) {
        paused=state;Cursor.visible=paused;Cursor.lockState=paused?CursorLockMode.None:CursorLockMode.Locked;
        motor.ClearInput();
        if(Keyboard.current!=null){InputSystem.ResetDevice(Keyboard.current);if(!paused)Keyboard.current.SetIMEEnabled(false);}
    }
    void Start(){
        Init();
        var args=Environment.GetCommandLineArgs(); int k=Array.IndexOf(args,"-attLockRecord");
        if(Application.isBatchMode&&k>=0&&k+1<args.Length) {
            recording=true;StartCoroutine(Record(args[k+1]));return;
        }
        int probe=Array.IndexOf(args,"-attLockProbe");
        if(Application.isBatchMode&&probe>=0&&probe+2<args.Length) {
            try { ResumeProbe(args[probe+1],args[probe+2]); Application.Quit(0); }
            catch(Exception e) {Debug.LogError(e.ToString());Application.Quit(1);}
            recording=true;return;
        }
        Load();Pause(false);
    }
    void OnApplicationFocus(bool active){if(!active && motor&&!recording&&!testing)Pause(true);}
    void OnDisable(){
        if(hull)MovingSurfaces.Unregister(hull);
        if(raft)MovingSurfaces.Unregister(raft);
        if(!recording&&Application.isPlaying){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
    }
    bool hideHints;
    // Same focused-player release check as ATTInput. Never poll a key that Unity reports up.
    #if UNITY_STANDALONE_OSX && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
    [return:System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.I1)]
    static extern bool CGEventSourceKeyState(int source,ushort code);
    #endif
    static int Held(UnityEngine.InputSystem.Controls.KeyControl key,ushort code) {
        if(!key.isPressed)return 0;
        #if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        if(!Application.isBatchMode&&!key.wasPressedThisFrame&&!CGEventSourceKeyState(0,code))return 0;
        #endif
        return 1;
    }
    float restartTime;
    void Update(){
        if(recording||testing)return;
        var k=Keyboard.current;var m=Mouse.current;if(k==null||m==null)return;
        if(k.escapeKey.wasPressedThisFrame){Pause(!paused);return;}
        if(paused){if(m.leftButton.wasPressedThisFrame)Pause(false);return;}
        if(k.hKey.wasPressedThisFrame)hideHints=!hideHints;
        if(k.f5Key.wasPressedThisFrame){Load();return;}
        restartTime=k.rKey.isPressed?restartTime+Time.unscaledDeltaTime:0;
        if(restartTime>1.1f) {
            Preview();Restore(new LockSave());restartTime=-100;lastJson=null;Say("船闸已重置");return;
        }
        if(k.f8Key.wasPressedThisFrame && !s.helm && s.water<=1.5f && s.Idle)Active(awning,!awning.gameObject.activeSelf);
        if(k.f9Key.wasPressedThisFrame && !s.Reserved){
            var dest=s.upper?blockLow:blockHigh;Active(dest,!dest.gameObject.activeSelf);
            Say(dest.gameObject.activeSelf?"测试挡板已放下":"测试挡板已移走");
        }
        var delta=m.delta.ReadValue();
        yaw+=delta.x*.1f;pitch=Mathf.Clamp(pitch-delta.y*.1f,-82,82);
        if(k.eKey.wasPressedThisFrame||m.leftButton.wasPressedThisFrame)Act();
        else if(k.qKey.wasPressedThisFrame||m.rightButton.wasPressedThisFrame)Act(true);
        Step(new Vector2(Held(k.dKey,2)-Held(k.aKey,0),Held(k.wKey,13)-Held(k.sKey,1)),Mathf.Min(Time.deltaTime,.08f));
    }
    GUIStyle style;
    string Hint(){
        if(restartTime>0)return "按住 R 重置船闸";
        if(noticeFor>0)return notice;
        if(s.jam)return "上方受阻     Q  退水";
        if(!s.Idle)return s.towing?"牵引中":s.valve==LockState.Valve.Switching?"闸板已闭":"";
        switch(Nearby()) {
            case Use.Dial:return "闸轮     Q  排水     E  注水";
            case Use.Winch:return "E  转动绞盘";
            case Use.Cleat:return "E  解开船尾短缆";
            case Use.Bolt:return "E  拔开门栓";
            case Use.Chain:return s.Level==1?"E  拉长链":"Q  拉短链";
            case Use.Latch:return "E  放下吊梯";
            case Use.Climb:return "E  沿梯子"+(Feet.y>3?"下去":"上楼");
            case Use.Lever:return s.side?"E  关侧闸":"E  开侧闸";
            case Use.Helm:return "E  坐下掌舵";
            case Use.Drive:return !s.side?"Q  打开侧闸":s.z==Z?"W  前进     E  离座":s.z==LockState.End?"已到四楼阳台     S  倒船":s.Traffic?"船尾未离开，闸门锁定":"W  前进     S  倒船";
            default:return "";
        }
    }
    void OnGUI(){
        if(recording||testing||!motor)return;
        if(style==null) {
            style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter};
            style.font=Font.CreateDynamicFontFromOSFont(new[]{"PingFang SC","Heiti SC","Arial Unicode MS"},30);
            style.normal.textColor=Color.white;
        }
        int em=style.fontSize=Mathf.Clamp(Screen.height/39,16,34);
        void Panel(string text,float x,float y,float w,float h) {
            var r=new Rect(x-w*.5f,y-h*.5f,w,h);
            GUI.color=new Color(.02f,.115f,.15f,.91f);GUI.DrawTexture(r,Texture2D.whiteTexture);
            GUI.color=Color.white;GUI.Label(r,text,style);
        }
        if(paused){Panel("退潮之后   /   船闸\n\n点击继续     F5  回到停靠点     长按 R  重来\nH  切换操作提示",Screen.width*.5f,Screen.height*.5f,em*24,em*7);return;}
        if(hideHints)return;
        string line=Hint();
        if(line!="")Panel(line,Screen.width*.5f,Screen.height*.862f,Mathf.Min(Screen.width,em*Mathf.Max(9,line.Length+1)),2*em);
        string gauge=s.helm?(s.upper?"四层  +12 m":"一层  +3 m"):s.water.ToString("F2")+" m";
        Panel(gauge,5*em,2*em,8*em,1.9f*em);
    }
}
}
