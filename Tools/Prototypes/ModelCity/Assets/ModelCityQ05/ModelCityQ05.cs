using System;
using System.IO;
using UnityEngine;

// Same upright controller contract as P0. Isolated from P0 scenes, saves and progression.
public sealed partial class ModelCityQ05 : MonoBehaviour
{
    public enum Plate { Empty, Stair, Span, Offset }
    [Serializable] public sealed class Layout {
        public Plate left;
        public Plate right;
        public int lastBank;
        public bool visitNorth;
    }
    [Serializable] public sealed class Seat {
        public Plate plate;
        public int slot;
        public Renderer[] visibleParts;
        public Collider[] physicalParts;
        public Bounds supportedFeet;
        public void Apply(bool active){
            foreach(var r in visibleParts) if(r)r.enabled=active;
            foreach(var c in physicalParts) if(c)c.enabled=active;
        }
    }
    public static readonly Vector3 West=new Vector3(92.43f,0f,34.27f);
    public static readonly Vector3 North=new Vector3(108.70f,3.2f,40.02f);
    public bool LinkedMode;
    public CharacterController player;
    public Camera eyes;
    public Light sun;
    public Seat[] seats;
    public Transform[] handlesWest,handlesNorth;
    public Renderer[] samples;
    public Material sampleDefault, sampleSelected;
    public Transform northDoor;
    public Layout State {get;private set;}
    public Plate Picked {get;private set;}=Plate.Stair;
    public bool Low {get;private set;}
    public int Recoveries {get;private set;}
    public bool OnNorthBank=>player.transform.position.x>107.12f&&player.transform.position.y>2.90f;
    public bool HasJoint=>State.left==Plate.Stair&&State.right==Plate.Span;
    public string LastNotice {get;private set;}="";
    public float noticeTime, pitch,fall;
    bool testing,ready;
    float resetTime;
    ShadowQuality priorShadows;
    int priorLights;
    string smokeSave;
    string SavePath=>smokeSave??Path.Combine(Application.persistentDataPath,"model-city-q05-v1.json");
    public Transform Body=>player.transform;
    static bool Valid(Plate p)=>p>=Plate.Empty&&p<=Plate.Offset;
    static bool Valid(Layout l)=>l!=null&&Valid(l.left)&&Valid(l.right)&&
        (l.left==Plate.Empty||l.left!=l.right)&&(l.lastBank==0||l.lastBank==1);

    void Start(){
        if(LinkedMode)return;
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-q05-player-smoke")>=0){NativeSmoke();return;}
        if(!ready)Initialize(false);
    }
    public void Initialize(bool quiet) {
        ready=true;testing=quiet;Recoveries=0;
        priorShadows=QualitySettings.shadows;priorLights=QualitySettings.pixelLightCount;
        State=new Layout();
        if(!testing)try{if(File.Exists(SavePath))TryLoad(File.ReadAllText(SavePath));}catch(IOException){}catch(ArgumentException){}
        Sync();
        Place(State.lastBank);
    }
    public static string Label(Plate p)=>p==Plate.Stair?"A / STAIR":p==Plate.Span?"B / SPAN":p==Plate.Offset?"C / OFFSET":"EMPTY";
    public void Select(Plate p) {
        if(p==Plate.Empty||!Valid(p))return;
        Picked=p;
        if(samples!=null)for(int i=0;i<samples.Length;i++)if(samples[i])samples[i].sharedMaterial=i==(int)p-1?sampleSelected:sampleDefault;
    }
    void Notice(string line){LastNotice=line;noticeTime=Time.unscaledTime+4.5f;}
    public string Encode()=>JsonUtility.ToJson(State);
    void Persist() {
        if(testing&&smokeSave==null)return;
        try{
            var file=SavePath;
            File.WriteAllText(file+".tmp",Encode());
            if(File.Exists(file))File.Replace(file+".tmp",file,null);else File.Move(file+".tmp",file);
        }catch(IOException){Notice("Slot changed. Could not write a new local checkpoint.");}
         catch(UnauthorizedAccessException){Notice("Slot changed. Could not write a new local checkpoint.");}
    }
    public bool BindLink(string raw){
        Layout s;
        try{s=JsonUtility.FromJson<Layout>(raw);}catch(ArgumentException){return false;}
        if(!Valid(s))return false;
        ready=true;testing=true;fall=0;State=s;Sync();
        return true;
    }
    public bool TryLoad(string raw) {
        Layout data;
        try{data=JsonUtility.FromJson<Layout>(raw);}catch(ArgumentException){return false;}
        if(!Valid(data))return false;
        State=data;Sync();Place(data.lastBank);return true;
    }
    void Sync() {
        foreach(var s in seats)s.Apply((s.slot==0?State.left:State.right)==s.plate);
        Physics.SyncTransforms();
    }
    void Place(int bank) {
        player.enabled=false;
        Body.position=bank==1?North:West;
        Body.rotation=Quaternion.Euler(0,bank==1?180:70,0);
        pitch=0;eyes.transform.localRotation=Quaternion.identity;
        player.enabled=true;fall=0;Physics.SyncTransforms();
    }
    public void ResetHere() {
        Recoveries++;
        Place(State.lastBank);
        Notice("Back at the last safe bank. Both slots kept.");
    }
    public bool Command(int slot,Plate p,bool pull) {
        if(slot!=0&&slot!=1||!Valid(p))return false;
        var old=slot==0?State.left:State.right;
        if(pull) {
            if(old==Plate.Empty){Notice("That socket is already empty.");return false;}
            var part=Array.Find(seats,x=>x.slot==slot&&x.plate==old);
            var foot=Body.position;
            // Expanded only in the foot plane; never matches the ground floor below the span.
            if(part.supportedFeet.Contains(foot)){Notice("Step off the piece before pulling it.");return false;}
            p=Plate.Empty;
        } else {
            if(p==Plate.Empty||old!=Plate.Empty){Notice("Pull the fitted piece before replacing it.");return false;}
            if(State.left==p||State.right==p){Notice("There is only one copy of each slice.");return false;}
        }
        if(slot==0)State.left=p;else State.right=p;
        Sync();Persist();
        if(pull)Notice("Piece returned to the rack.");
        else if(HasJoint)Notice("The stair and upper span share the same landing.");
        else Notice("Fitted "+Label(p)+". Check the cut from the side.");
        return true;
    }
    public int Nearby(out bool upper) {
        upper=false;int id=-1;
        float best=2.05f*2.05f;
        for(int zone=0;zone<2;zone++) {
            var a=zone==0?handlesWest:handlesNorth;
            for(int i=0;i<a.Length;i++){
                var foot=a[i].position-Vector3.up*.95f;var d=(foot-Body.position).sqrMagnitude;
                if(d<best){upper=zone==1;id=i;best=d;}
            }
        }
        return id;
    }
    public bool NearbyCommand(bool pull) {
        int s=Nearby(out _);
        if(s<0){Notice("Walk to a brass slot handle.");return false;}
        return Command(s,Picked,pull);
    }
    public void Step(Vector3 world,float dt){
        if(player.isGrounded)fall=-1.5f;
        fall=Mathf.Max(-12f,fall-18f*dt);
        player.Move((Vector3.ClampMagnitude(new Vector3(world.x,0,world.z),1f)*3.2f+Vector3.up*fall)*dt);
        if(Body.position.y<-.95f){ResetHere();return;}
        if(OnNorthBank&&State.lastBank!=1){State.lastBank=1;Persist();}
        if(OnNorthBank&&Body.position.z>41.10f&&Mathf.Abs(Body.position.x-108.76f)<1.02f&&!State.visitNorth){
            State.visitNorth=true;Persist();Notice("North door crossed. Walk back across the same span.");
        }
        if(Body.position.x<95.48f&&Body.position.y<.18f&&State.lastBank!=0){
            State.lastBank=0;Persist();
        }
    }
    public void SetLow(bool low) {
        Low=low;
        QualitySettings.shadows=low?ShadowQuality.Disable:priorShadows;
        QualitySettings.pixelLightCount=low?0:priorLights;
        if(sun)sun.intensity=low?.84f:1.06f;
    }
    void Update(){
        if(!ready||testing)return;
        float dt=Mathf.Min(.045f,Time.deltaTime);
        float x=(Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0);
        float z=(Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0);
        float h=(Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.LeftArrow)?1:0);
        float v=(Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.DownArrow)?1:0);
        if(Input.GetMouseButtonDown(0))Cursor.lockState=CursorLockMode.Locked;
        if(Input.GetKeyDown(KeyCode.Escape))Cursor.lockState=CursorLockMode.None;
        var mx=Cursor.lockState==CursorLockMode.Locked?Input.GetAxisRaw("Mouse X"):0;
        var my=Cursor.lockState==CursorLockMode.Locked?Input.GetAxisRaw("Mouse Y"):0;
        Body.Rotate(0,h*70*dt+mx*2.1f,0);
        pitch=Mathf.Clamp(pitch-v*65*dt-my*2.1f,-78,78);
        eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);
        Step(Body.right*x+Body.forward*z,dt);
        if(Input.GetKeyDown(KeyCode.Alpha1))Select(Plate.Stair);
        if(Input.GetKeyDown(KeyCode.Alpha2))Select(Plate.Span);
        if(Input.GetKeyDown(KeyCode.Alpha3))Select(Plate.Offset);
        if(Input.GetKeyDown(KeyCode.E))NearbyCommand(false);
        if(Input.GetKeyDown(KeyCode.F))NearbyCommand(true);
        if(Input.GetKeyDown(KeyCode.R))ResetHere();
        if(Input.GetKeyDown(KeyCode.V))SetLow(!Low);
        if(Input.GetKeyDown(KeyCode.N)){
           if(Time.unscaledTime<resetTime){State=new Layout();Sync();Place(0);Persist();Notice("Empty study reset.");resetTime=0;}
           else{resetTime=Time.unscaledTime+1.5f;Notice("Press N again to reset this study.");}
        }
    }
    void OnGUI(){
       if(!ready||testing)return;
       var style=new GUIStyle(GUI.skin.label){fontSize=17,normal={textColor=new Color(.91f,.91f,.85f)},wordWrap=true};
       GUI.color=new Color(.08f,.11f,.12f,.85f);
       GUI.DrawTexture(new Rect(24,24,485,102),Texture2D.whiteTexture);
       GUI.DrawTexture(new Rect(24,Screen.height-80,775,53),Texture2D.whiteTexture);
       GUI.color=Color.white;
       GUI.Label(new Rect(37,34,457,26),"THE MODEL CITY   /   Q05 SECTION STUDY",style);
       GUI.Label(new Rect(37,65,457,52),noticeTime>Time.unscaledTime?LastNotice:
           State.visitNorth?"North door crossed. Return to compare the cut.":
           "Look through the side cut. The north door is above you.",style);
       var s=Nearby(out bool upper);
       GUI.Label(new Rect(38,Screen.height-75,750,24),s>=0?
         $"{(upper?"Upper service":"Rack")} • {(s==0?"left":"right")}  E fit / F pull    |    Selected: {Label(Picked)}":
         $"1 / 2 / 3 choose a section    |    Selected: {Label(Picked)}",style);
       GUI.Label(new Rect(38,Screen.height-51,750,23),"WASD walk   •   Arrows or mouse look   •   R recover   •   V low graphics   •   N twice reset",style);
       GUI.DrawTexture(new Rect(Screen.width/2-1,Screen.height/2-1,2,2),Texture2D.whiteTexture);
    }
}
