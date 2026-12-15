using System;
using UnityEngine;
using UnityEngine.InputSystem;
using NullSpace.Player;

namespace ATT {
public partial class ATTCafe : MonoBehaviour {
    public PlayerTuning tuning;
    public Camera eye;
    public Transform frame, wheel, cell, room, beacon;
    public BoxCollider stop, deck;
    public Renderer water, seal;
    public Material ready;
    public Vector3 startEye;
    public Quaternion startView;

    PlayerMotor motor;
    Material idle;
    MaterialPropertyBlock props;
    float yaw,pitch,phase,clock,noticeTime;
    bool opening,turning,paused,quiet,arrived,returned,recording;
    string notice;
    Vector3 Feet=>frame.InverseTransformPoint(motor.FeetPosition);
    const float Dry=-.65f;

    public void SetPose(float value) {
        phase=value;
        float angle=Mathf.SmoothStep(-90,0,phase);
        cell.localRotation=Quaternion.Euler(0,0,angle);
        // Keep the near corner on the far side of the red door throughout the turn.
        float a=angle*Mathf.Deg2Rad;
        cell.localPosition=new Vector3(.22f+3*(Mathf.Cos(a)-Mathf.Sin(a)),2.81f,0);
        wheel.localRotation=Quaternion.Euler(angle+90,0,0);
        deck.enabled=phase==1;
        stop.enabled=!deck.enabled;
    }
    void Init() {
        var body=new GameObject("Cafe | first person");
        body.transform.SetParent(transform);
        motor=body.AddComponent<PlayerMotor>();
        motor.enabled=false;
        motor.GetComponent<PlayerGravity>().Tuning=tuning;
        motor.Tuning=tuning;
        if(!Application.isPlaying)typeof(PlayerMotor).GetMethod("Awake",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(motor,null);
        motor.ApplyCapsuleDimensions();
        idle=seal.sharedMaterial;
        props=new MaterialPropertyBlock();
        Restart();
    }
    void Restart() {
        opening=turning=arrived=returned=false;
        clock=noticeTime=0;
        seal.sharedMaterial=idle;
        yaw=startView.eulerAngles.y; pitch=startView.eulerAngles.x;
        motor.Teleport(startEye-Vector3.up*(tuning.eyeHeight-.025f),Quaternion.Euler(0,yaw,0));
        SetPose(0); Pose(); Physics.SyncTransforms();
    }
    void Pose() {
        eye.transform.SetPositionAndRotation(motor.FeetPosition+Vector3.up*tuning.eyeHeight,Quaternion.Euler(pitch,yaw,0));
        props.SetFloat("_Clock",clock);
        water.SetPropertyBlock(props);
    }
    void Show(string message) { notice=message; noticeTime=2; }
    bool Focus {
        get {
            var d=wheel.position-eye.transform.position;
            return d.sqrMagnitude<=8.41f && Vector3.Dot(d.normalized,eye.transform.forward)>.952f &&
                   !Physics.Raycast(eye.transform.position,d.normalized,d.magnitude-.10f,~0,QueryTriggerInteraction.Ignore);
        }
    }
    bool TryTurn() {
        if(paused||turning)return false;
        if(Feet.x>Dry||!motor.IsGrounded) {
            Show("先退到门内的铜线后面"); return false;
        }
        if(!Focus)return false;
        opening=phase<.5f;
        turning=true;
        stop.enabled=true;
        deck.enabled=false;
        return true;
    }
    void Stop() {
        motor.ClearInput();
        if(motor.HorizontalSpeed>.001f)motor.Place(motor.transform.position,motor.transform.rotation,Vector3.Project(motor.Velocity,Vector3.up));
    }
    void Step(Vector2 input,float dt) {
        if(paused)return;
        noticeTime-=dt;
        if(!quiet)clock+=dt;
        if(turning) {
            float goal=opening?1:0;
            float value=Mathf.MoveTowards(phase,goal,dt/(quiet?.45f:1.85f));
            if(quiet && value!=goal)phase=value;
            else SetPose(value);
            if(phase==goal)turning=false;
        }
        if(input==Vector2.zero)Stop();
        motor.transform.rotation=Quaternion.Euler(0,yaw,0);
        motor.MoveInput=Vector2.ClampMagnitude(input,1);
        int n=Mathf.Max(1,Mathf.CeilToInt(dt*60));
        for(int i=0;i<n;i++)motor.Simulate(dt/n);
        if(Feet.y<-.5f){Restart();Show("已回到咖啡馆");return;}
        if(Feet.x>=7.58f && !arrived && motor.IsGrounded) {
            arrived=true; seal.sharedMaterial=ready; Show("已到拱门，可以回去了");
        }
        if(arrived && Feet.x<Dry && !returned && motor.IsGrounded) {
            returned=true; Show("往返完成");
        }
        Pose();
    }

    void Start() {
        Init();
        var args=Environment.GetCommandLineArgs();
        int k=Array.IndexOf(args,"-attCafeRecord");
        if(k>=0 && k+1<args.Length && Application.isBatchMode) {
            recording=true; StartCoroutine(Record(args[k+1]));return;
        }
        Pause(false);
    }
    void Pause(bool state) {
        paused=state; Stop();
        Cursor.lockState=paused?CursorLockMode.None:CursorLockMode.Locked;
        Cursor.visible=paused;
        if(Keyboard.current!=null) {
            InputSystem.ResetDevice(Keyboard.current);
            if(!paused)Keyboard.current.SetIMEEnabled(false);
        }
    }
    void OnApplicationFocus(bool active) { if(!active && motor && !recording)Pause(true); }
    void OnDisable() {
        if(!recording&&Application.isPlaying) { Cursor.lockState=CursorLockMode.None; Cursor.visible=true; }
    }
    void Update() {
        if(recording)return;
        var k=Keyboard.current; var m=Mouse.current;
        if(k==null||m==null)return;
        if(k.escapeKey.wasPressedThisFrame){Pause(!paused);return;}
        if(k.mKey.wasPressedThisFrame && !turning){quiet=!quiet; Show(quiet?"低动态已开启":"低动态已关闭");}
        if(k.rKey.wasPressedThisFrame){Restart();Pause(false);return;}
        if(paused){if(m.leftButton.wasPressedThisFrame)Pause(false);return;}
        var delta=m.delta.ReadValue();
        yaw+=delta.x*.095f; pitch=Mathf.Clamp(pitch-delta.y*.095f,-84,84);
        Pose();
        if(k.eKey.wasPressedThisFrame||m.leftButton.wasPressedThisFrame)TryTurn();
        Step(new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0)),Mathf.Min(Time.deltaTime,.08f));
    }
    GUIStyle label;
    void OnGUI() {
        if(recording||!motor)return;
        if(label==null) {
            label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter};
            label.font=Font.CreateDynamicFontFromOSFont(new[]{"PingFang SC","Heiti SC","Arial Unicode MS"},28);
            label.normal.textColor=Color.white;
        }
        float x=Screen.width*.5f,y=Screen.height*.5f;
        label.fontSize=Mathf.Clamp(Screen.height/38,16,38);
        void Panel(string text,float top,float width,float h) {
            var rect=new Rect(x-width/2,top,width,h);
            GUI.color=new Color(.025f,.095f,.14f,.92f);
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=Color.white;GUI.Label(rect,text,label);
        }
        if(paused){
            Panel("退潮之后     /     咖啡馆\n\n点击继续     R  重来     M  低动态"+(quiet?"（开）":"（关）"),y-85,Mathf.Min(x*2,24*label.fontSize),170);
            return;
        }
        bool focus=!turning && Focus;
        GUI.color=new Color(.03f,.1f,.14f,.69f);
        GUI.DrawTexture(new Rect(x-3,y-3,6,6),Texture2D.whiteTexture);
        GUI.color=focus?new Color(1,.75f,.25f):Color.white;
        GUI.DrawTexture(new Rect(x-2,y-2,4,4),Texture2D.whiteTexture);
        GUI.color=Color.white;
        if(noticeTime>0)Panel(notice,1.65f*y,14*label.fontSize,2*label.fontSize);
        else if(focus)Panel("E  /  点击",1.25f*y,6*label.fontSize,2*label.fontSize);
    }
}
}
