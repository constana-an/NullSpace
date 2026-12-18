using System;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityQ06 : MonoBehaviour
{
    public enum Detent { High, Middle, Low }
    [Serializable] public sealed class Record {
        public Detent angle;
        public int bank;
        public bool crossed;
    }
    [Serializable] public sealed class Registration {
        public Transform shaft, pin, shoe;
        public Vector3 signedLocalAxis;
        public float residual=>Vector3.Distance(pin.position,shoe.position);
        public void Move(float signedDegrees){ shaft.localRotation=Quaternion.AngleAxis(signedDegrees,signedLocalAxis); }
    }
    public static readonly Vector3 Near=new Vector3(109f,4.2f,49.87f);
    public static readonly Vector3 Far=new Vector3(109f,4.2f,61.92f);
    public bool LinkedMode;
    public CharacterController player;
    public Camera eyes;
    public Light daylight;
    public Light[] lampGlow;
    public Transform[] console, lampSpindles, needles;
    public Registration nearRegister, farRegister;
    public Renderer[] bridgeSurface, highCast, midCast, engagedMark;
    public Collider[] bridgeCollision;
    public Record State {get;private set;}
    public bool LowGraphics {get;private set;}
    public bool ActiveBridge {get;private set;}
    public bool Moving {get;private set;}
    public int Recoveries {get;private set;}
    public string Notice {get;private set;}="";
    public Transform Body=>player.transform;
    public float VisualDegrees {get;private set;}
    public Detent Target {get;private set;}
    float progress, from, pitch, grav, noticeUntil, resetUntil;
    bool testing,ready;
    string scratchSave;
    ShadowQuality previousShadows;
    int previousPixelLights;

    string SavePath=>scratchSave??Path.Combine(Application.persistentDataPath,"model-city-q06-v1.json");
    public static float Degrees(Detent d)=>d==Detent.High?52f:d==Detent.Middle?31f:12f;
    public static string Label(Detent d)=>d==Detent.High?"HIGH · 52°":d==Detent.Middle?"MIDDLE · 31°":"LOW · 12°";
    static bool Valid(Detent d)=>d>=Detent.High&&d<=Detent.Low;
    static bool Valid(Record r)=>r!=null&&Valid(r.angle)&&(r.bank==0||r.bank==1);

    void Start(){
        if(LinkedMode)return;
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-q06-player-smoke")>=0){NativeSmoke();return;}
        if(!ready)Initialize(false);
    }
    public void Initialize(bool quiet){
       ready=true;testing=quiet;Recoveries=0;State=new Record();
       previousShadows=QualitySettings.shadows;previousPixelLights=QualitySettings.pixelLightCount;
       bool loaded=false;
       if(!testing)try{if(File.Exists(SavePath))loaded=TryLoad(File.ReadAllText(SavePath));}catch(IOException){}catch(ArgumentException){}
       if(!loaded){
          SyncEnd();
          PlaceSouthRamp();
       }
    }
    void PlaceSouthRamp(){
       player.enabled=false;
       var along=new Vector3(109,5.4f,43.45f);
       Physics.SyncTransforms();
       if(Physics.Raycast(along,Vector3.down,out var hit,3.0f)&&hit.collider.name.EndsWith("Q06_LinkIntoCourt",StringComparison.Ordinal))Place(hit.point,2f);
       else Place(Near,0f);
    }
    void Place(Vector3 foot,float h){
       player.enabled=false;Body.SetPositionAndRotation(foot,Quaternion.Euler(0,h,0));pitch=0;
       eyes.transform.localRotation=Quaternion.identity;
       player.enabled=true;grav=0;Physics.SyncTransforms();
    }
    public void ResetHere(){
       Recoveries++;
       Place(State.bank==0?Near:Far,State.bank==0?0:180);
       Say("Back at the last safe landing; the lamp setting is unchanged.");
    }
    public string Encode()=>JsonUtility.ToJson(State);
    public bool BindLink(string raw){
        Record s;
        try{s=JsonUtility.FromJson<Record>(raw);}catch(ArgumentException){return false;}
        if(!Valid(s))return false;
        ready=true;testing=true;grav=0;State=s;SyncEnd();
        return true;
    }
    public bool TryLoad(string raw){
       Record saved;
       try{saved=JsonUtility.FromJson<Record>(raw);}catch(ArgumentException){return false;}
       if(!Valid(saved))return false;
       State=saved;SyncEnd();Place(saved.bank==0?Near:Far,saved.bank==0?0:180);return true;
    }
    void Persist(){
       if(testing&&scratchSave==null)return;
       try{
          var f=SavePath;File.WriteAllText(f+".tmp",Encode());
          if(File.Exists(f))File.Replace(f+".tmp",f,null);else File.Move(f+".tmp",f);
       }catch(IOException){Say("The setting changed, but the local checkpoint could not be written.");}
        catch(UnauthorizedAccessException){Say("The setting changed, but the local checkpoint could not be written.");}
    }
    void Say(string m){Notice=m;noticeUntil=Time.unscaledTime+4.25f;}
    static void On(Renderer[] list,bool active){foreach(var v in list)if(v)v.enabled=active;}
    void Supported(bool active){
       ActiveBridge=active;
       On(bridgeSurface,active);
       On(engagedMark,active);
       foreach(var c in bridgeCollision)if(c)c.enabled=active;
       Physics.SyncTransforms();
    }
    void Animate(float degrees) {
       VisualDegrees=degrees;
       var delta=degrees-Degrees(Detent.Low);
       nearRegister.Move(delta);farRegister.Move(delta);
       for(int i=0;i<lampSpindles.Length;i++)if(lampSpindles[i])lampSpindles[i].localRotation=Quaternion.AngleAxis(-delta,Vector3.right);
       for(int i=0;i<needles.Length;i++)if(needles[i])needles[i].localRotation=Quaternion.Euler(0,(degrees-31)*2.3f,0);
       for(int i=0;i<lampGlow.Length;i++)if(lampGlow[i]){
          lampGlow[i].intensity=.48f+Mathf.InverseLerp(52,12,degrees)*.21f;
       }
    }
    void SyncEnd(){
       Moving=false;Target=State.angle;
       Animate(Degrees(State.angle));
       On(highCast,State.angle==Detent.High);
       On(midCast,State.angle==Detent.Middle);
       // Both receivers must seat. The state never samples pixels, shadow maps or GPU data.
       Supported(State.angle==Detent.Low&&nearRegister.residual<=.034f&&farRegister.residual<=.034f);
    }
    public bool BridgeProtected(){
       var p=Body.position;var r=player.radius;
       return p.x>=108.18f-r&&p.x<=109.82f+r&&p.z>=51.91f-r&&p.z<=60.09f+r&&p.y>=3.91f&&p.y<=4.56f;
    }
    public bool Request(Detent goal){
       if(!Valid(goal)||Moving||State.angle==goal)return false;
       if(ActiveBridge&&BridgeProtected()){
          Say("Step off the shadow bridge before changing the lamp.");
          return false;
       }
       Target=goal;from=VisualDegrees;progress=0;Moving=true;
       On(highCast,false);On(midCast,false);Supported(false);
       Say("The two physical projectors are moving.");
       return true;
    }
    public bool AtConsole(out bool north){
       var here=Body.position;north=false;
       if((here-(console[0].position-Vector3.up*.97f)).sqrMagnitude<=2.14f*2.14f)return true;
       if((here-(console[1].position-Vector3.up*.97f)).sqrMagnitude<=2.14f*2.14f){north=true;return true;}
       return false;
    }
    public bool Turn(int increment){
       if(!AtConsole(out _)){Say("Walk to a brass lamp dial.");return false;}
       if(increment!=1&&increment!=-1)return false;
       return Request((Detent)(((int)State.angle+increment+3)%3));
    }
    public void AdvanceLinkedMotion(float dt){
       if(Moving){
          progress=Mathf.Clamp01(progress+dt/.56f);
          Animate(Mathf.Lerp(from,Degrees(Target),Mathf.SmoothStep(0f,1f,progress)));
          if(progress>=1f){
              State.angle=Target;SyncEnd();Persist();
              Say(ActiveBridge?"Both receivers seated. The shadow bridge holds.":
                  State.angle==Detent.Low?"Low is selected, but one of the two receiver shoes is not seated.":
                  State.angle==Detent.High?"High shadow stops before the gap.":"Middle shadow breaks into two pieces below the floor.");
          }
       }
    }
    public void Step(Vector3 world,float dt){
       AdvanceLinkedMotion(dt);
       if(player.isGrounded)grav=-1.5f;
       grav=Mathf.Max(-12,grav-18*dt);
       player.Move((Vector3.ClampMagnitude(new Vector3(world.x,0,world.z),1f)*3.2f+Vector3.up*grav)*dt);
       if(Body.position.y<3.2f&&(Body.position.z>51.68f||Body.position.z<42.0f)){ResetHere();return;}
       if(Body.position.y>4.02f&&Body.position.z>60.28f&&State.bank!=1){State.bank=1;Persist();}
       if(Body.position.y>4.02f&&Body.position.z<51.68f&&State.bank!=0){State.bank=0;Persist();}
       if(Body.position.z>61.52f&&Body.position.y>4f&&Mathf.Abs(Body.position.x-109f)<1f&&!State.crossed){
           State.crossed=true;Persist();Say("North gate crossed. The return dial uses the same mechanism.");
       }
    }
    public void SetLowGraphics(bool low){
       LowGraphics=low;
       QualitySettings.shadows=low?ShadowQuality.Disable:previousShadows;
       QualitySettings.pixelLightCount=low?0:previousPixelLights;
       if(daylight)daylight.intensity=low?.86f:1.06f;
    }
    void Update(){
       if(!ready||testing)return;
       float dt=Mathf.Min(.04f,Time.deltaTime);
       float h=(Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.LeftArrow)?1:0);
       float v=(Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.DownArrow)?1:0);
       float x=(Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0);
       float z=(Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0);
       if(Input.GetMouseButtonDown(0))Cursor.lockState=CursorLockMode.Locked;
       if(Input.GetKeyDown(KeyCode.Escape))Cursor.lockState=CursorLockMode.None;
       var mx=Cursor.lockState==CursorLockMode.Locked?Input.GetAxisRaw("Mouse X"):0;
       var my=Cursor.lockState==CursorLockMode.Locked?Input.GetAxisRaw("Mouse Y"):0;
       Body.Rotate(0,h*70*dt+mx*2.1f,0);pitch=Mathf.Clamp(pitch-v*65*dt-my*2.1f,-78,78);
       eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);
       Step(Body.right*x+Body.forward*z,dt);
       if(Input.GetKeyDown(KeyCode.E))Turn(1);
       if(Input.GetKeyDown(KeyCode.F))Turn(-1);
       if(Input.GetKeyDown(KeyCode.R))ResetHere();
       if(Input.GetKeyDown(KeyCode.V))SetLowGraphics(!LowGraphics);
       if(Input.GetKeyDown(KeyCode.N)){
          if(Time.unscaledTime<resetUntil&&!BridgeProtected()){State=new Record();SyncEnd();PlaceSouthRamp();Persist();}
          else {resetUntil=Time.unscaledTime+1.5f;Say("Press N again off the bridge to reset this isolated scene.");}
       }
    }
    void OnGUI(){
       if(!ready||testing)return;
       var style=new GUIStyle(GUI.skin.label){fontSize=17,normal={textColor=new Color(.92f,.91f,.84f)},wordWrap=true};
       GUI.color=new Color(.055f,.072f,.093f,.88f);GUI.DrawTexture(new Rect(24,24,555,100),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(24,Screen.height-81,809,54),Texture2D.whiteTexture);GUI.color=Color.white;
       GUI.Label(new Rect(39,34,530,25),"THE MODEL CITY  /  Q06 ARTIFICIAL SUN",style);
       GUI.Label(new Rect(39,66,520,51),noticeUntil>Time.unscaledTime?Notice:
                State.crossed?"Look back through the upper gate.":"Three stops. Find one where both shoes line up.",style);
       bool here=AtConsole(out var north);
       GUI.Label(new Rect(39,Screen.height-76,785,25),
          (here?(north?"Return dial":"Lamp dial")+"  •  E / F next / prior   |   ":"Lamp:   ")+(Moving?"Moving to "+Label(Target):Label(State.angle)),style);
       GUI.Label(new Rect(39,Screen.height-52,785,24),"WASD walk  •  Mouse or arrows look  •  R recover  •  V no shadows  •  N twice reset",style);
       GUI.DrawTexture(new Rect(Screen.width/2-1,Screen.height/2-1,2,2),Texture2D.whiteTexture);
    }
}
