using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed partial class ModelCityP0 : MonoBehaviour
{
  public Transform studio, city;
  public CharacterController player;
  public Camera playerCamera;
  public bool heroLook;
  public ModelCityP0FinaleLook finaleLook;
  public Transform deskTurn, deskA, deskB, deskStair;
  public ModelCityGateRegister firstGateRegister;
  float gateRegisterTime = -1f;
  Vector3 deskANormal,deskBNormal;
  [Serializable] public class Progress { public int stage; public string at="studio"; public string returnFrom=""; }
  public Progress State {get; private set;}
  public readonly List<string> Events = new List<string>();
  internal class Hot { public string id,title; public Vector3 p; public int zone; public float r; public GameObject sign; }
  readonly List<Hot> hot = new List<Hot>();
  Transform[] roofs, smallRoof;
  Vector3[] highRoofs, highEcho;
  GameObject[] firstStair, landingStair, exterior, wood, pencil, studioWood, studioPencil;
  float pitch,fall,roofOpen,noticeUntil,faceTimer; int zone; bool silent,configured;
  string notice=""; static readonly Vector3 StudioShift=Vector3.left*35f;
  string SavePath=>Path.Combine(Application.persistentDataPath,"model-city-p0-local.json");
  public Transform Body=>player.transform;
  public int Zone=>zone;
  public static Vector3 At(int zone,float x,float z,float y=0) => new Vector3(x,y,z)+(zone==0?StudioShift:Vector3.zero);
  static readonly string[] Goals={
     "Find the red scale door.  Connect the studio to the city.",
     "Walk down the white street and inspect the broken bridge.",
     "Return to the studio and install the wooden bridge model.",
     "Cross your bridge.  Inspect the misaligned house.",
     "At the workbench: rotate the core one detent clockwise.",
     "At the same bench: swap the two keyed walkway modules.",
     "At the same bench: install the exterior stair.",
     "Climb to the first landing and lift the small model roof.",
     "Descend outside.  Find what fits the two canyon clamps.",
     "Return to the studio.  Install the broad carpenter pencil.",
     "Cross your pencil bridge and reach the red gate.",
     "P0 complete.  You've walked a route you built."
  };
  static readonly HashSet<string> RedDoors=new HashSet<string>{"enter","home","resume","wood_back","house_back","pencil_back","finish"};

  void Start(){
    var args=Environment.GetCommandLineArgs();var i=Array.IndexOf(args,"-p0-firstplay-check");
    if(i>=0&&i+1<args.Length){CheckFirstPlay(args[i+1]);return;}
    // Native full-route fixture initializes once itself; the loaded scene initially stores raised roof transforms.
    if(ModelCityChapterStitch.Active&&(ModelCityChapterStitch.Phase=="fresh"||ModelCityChapterStitch.Phase=="north"||ModelCityChapterStitch.Phase=="desk"||ModelCityChapterStitch.Phase=="cargo"||ModelCityChapterStitch.Phase=="exhibit"||ModelCityChapterStitch.Phase=="beyond")){
      CheckFirstPlay(ModelCityChapterStitch.Report,true);return;
    }
    if(!configured)Initialize(false);
    if(ModelCityChapterStitch.Active)BeginChapterStitch();
  }
  public void Initialize(bool testing) {
    silent=testing;configured=true;hot.Clear();Events.Clear();CancelFirstRegister();
    if(deskA && deskB){deskANormal=deskA.position;deskBNormal=deskB.position;}
    State=new Progress();
    PrepareBlind();
    if(!silent&&!blindPlaytest){try{if(File.Exists(SavePath)){var st=JsonUtility.FromJson<Progress>(File.ReadAllText(SavePath));if(Valid(st))State=st;}}catch(IOException){}catch(ArgumentException){}}
    var cs=city.GetComponentsInChildren<Transform>(true);var ss=studio.GetComponentsInChildren<Transform>(true);
    Transform[] Pick(Transform[] src,string token)=>src.Where(o=>o.name.Contains(token)).ToArray();
    GameObject[] ActiveParts(Transform[] src,string t)=>Pick(src,t).Select(x=>x.gameObject).ToArray();
    roofs=Pick(cs,"Q03_LiftedRoofPanel"); highRoofs=roofs.Select(t=>t.localPosition).ToArray();
    smallRoof=Pick(cs,"Q03_SelfModel_TrackedRoof"); highEcho=smallRoof.Select(t=>t.localPosition).ToArray();
    firstStair=ActiveParts(cs,"Q02_StairCore_Installed");landingStair=ActiveParts(cs,"Q02_DetentSlotAB_Installed");
    exterior=ActiveParts(cs,"Q03_OutsideDown_");
    wood=ActiveParts(cs,"Q01_WoodBridge_Installed");pencil=ActiveParts(cs,"Q04_Pencil_");
    studioWood=ActiveParts(ss,"Q01_WoodBridge_Installed"); studioPencil=ActiveParts(ss,"Q04_Pencil_");
    looseWoodVisual=ss.FirstOrDefault(t=>t.name=="P0C Loose first bridge witness")?.gameObject;
    endFrameArt=cs.Any(t=>t.name=="P0H / the last red frame");
    canyonArt=cs.Any(t=>t.name=="P0G / paired canyon saddles");
    houseArt=cs.Any(t=>t.name=="P0D / two flights and moving cut roof");
    visualKeyA=ss.FirstOrDefault(t=>t.name=="P0E_Work_Key_A");
    visualKeyB=ss.FirstOrDefault(t=>t.name=="P0E_Work_Key_B");
    jointFirst=cs.FirstOrDefault(t=>t.name=="P0E_City_Path_First")?.gameObject;
    jointWrong=cs.FirstOrDefault(t=>t.name=="P0E_City_Path_Wrong")?.gameObject;
    exteriorCassette=ss.FirstOrDefault(t=>t.name=="P0F_Work_Exterior_Cassette");
    if(exteriorCassette){exteriorDock=exteriorCassette.position;exteriorDockRotation=exteriorCassette.rotation;}
    exteriorVisual=ActiveParts(cs,"P0F_City_");
    jointJoined=cs.FirstOrDefault(t=>t.name=="P0E_City_Path_Joined")?.gameObject;
    Add("enter",0,-5.85f,-2.88f,0,"Connect / enter the model city",1.8f);
    Add("resume",0,3.60f,-2.47f,0,"Return to the last paired site",1.85f);
    Add("wood_install",0,-1.94f,2.08f,0,"Seat the wooden model bridge",1.65f);
    Add("house_work",0,-1.13f,2.08f,0,"Adjust the house on its jig",1.55f);
    Add("pencil_install",0,-.32f,2.08f,0,"Fit the broad pencil to both clamps",1.65f);
    Add("home",1,8.42f,14.3f,0,"Return to the studio",1.6f);
    Add("wood_seen",1,30.95f,18f,0,"Inspect the empty wood-bridge sockets",1.5f);
    Add("wood_back",1,29.25f,19.8f,0,"Return to the studio — bridge pair",1.55f);
    Add("house_seen",1,43.66f,24.56f,0,"Check the house's misaligned opening",1.50f);
    Add("house_back",1,43.46f,23.29f,0,"Return to the studio — house pair",1.4f);
    Add("roof",1,51.32f,27.65f,2.7f,"Lift the small red roof",1.22f);
    Add("pencil_seen",1,73.02f,31f,0,"Inspect the open canyon clamps",1.45f);
    Add("pencil_back",1,71.15f,33.65f,0,"Return to the studio — canyon pair",1.65f);
    Add("finish",1,86.77f,31f,0,endFrameArt?"Finish at the red frame":"Finish the first slice",1.70f);
    SyncParts(true); Warp(State.at,false);
  }
  static bool Valid(Progress s) => s!=null && s.stage>=0&&s.stage<=11&&
       new[]{"studio","entry","woodW","house","roof","penW","end"}.Contains(s.at)&&
       new[]{"","woodW","house","penW"}.Contains(s.returnFrom);
  void PutSave() {
    if(ModelCityChapterStitch.Active){ModelCityChapterStitch.SaveCity(TestSerialization());return;}
    if(silent||blindPlaytest)return;
    try {Directory.CreateDirectory(Path.GetDirectoryName(SavePath));File.WriteAllText(SavePath,JsonUtility.ToJson(State));}
    catch(IOException e){Debug.LogWarning("MC_P0_SAVE "+e.Message);}
  }
  public string TestSerialization()=>JsonUtility.ToJson(State);
  public bool TestLoad(string value) {
    Progress p;try{p=JsonUtility.FromJson<Progress>(value);}catch(ArgumentException){return false;}
    if(!Valid(p))return false;CancelFirstRegister();State=p;SyncParts(true);Warp(State.at,false);return true;
  }
  void Place(Vector3 point,int space,float heading) {
    bool enabled=player.enabled;
    player.enabled=false;Body.SetPositionAndRotation(point+Vector3.up*.035f,Quaternion.Euler(0,heading,0));player.enabled=enabled;
    pitch=0;fall=0;zone=space; playerCamera.cullingMask=(1<<(space==0?8:9))|1; Physics.SyncTransforms();
    ModelCitySound.Reset(player,playerCamera);
  }
  void Warp(string id,bool write=true) {
    switch(id){
      case "entry":Place(At(1,10.03f,14.3f),1,58);break;
      case "woodW":Place(At(1,28.87f,18.10f),1,90);break;
      case "house":Place(At(1,43.73f,24.01f),1,6);break;
      case "roof":Place(At(1,50.75f,27.11f,2.7f),1,25);break;
      case "penW":Place(At(1,70.94f,31.02f),1,90);break;
      case "end":Place(At(1,85.89f,31.0f),1,90);break;
      default:id="studio";Place(heroLook?At(0,-4.78f,-4.9f):At(0,-3.84f,-3.69f),0,heroLook?20:-40);break;
    }
    State.at=id; if(write)PutSave();
  }
  void Add(string id,int area,float x,float z,float y,string title,float range) {
    var p=At(area,x,z,y);
    var r=new Hot{id=id,p=p,zone=area,r=range,title=title};
    // The real paired wood shapes are the cues in the art pass; the original interaction and HUD remain.
    bool pairedWoodCue=looseWoodVisual&&(id=="wood_seen"||id=="wood_install");
    bool pairedHouseCue=houseArt&&(id=="house_seen"||id=="house_work"||id=="roof");
    bool physicalCanyonCue=canyonArt&&(id=="pencil_seen"||(finaleLook&&id=="pencil_install"));
    if(!RedDoors.Contains(id)&&!pairedWoodCue&&!pairedHouseCue&&!physicalCanyonCue){r.sign=plate(p+new Vector3(0,1.13f,.0f),id);r.sign.layer=area==0?8:9;}
    hot.Add(r);
  }
  static Material mat;
  static GameObject plate(Vector3 p,string id) {
    if(mat==null){var s=Shader.Find("Standard")??Shader.Find("Universal Render Pipeline/Lit");if(s!=null){mat=new Material(s);mat.color=new Color(.79f,.365f,.13f);}}
    var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name="Interact marker "+id;g.transform.position=p;g.transform.localScale=new Vector3(.11f,.11f,.11f);
    var co=g.GetComponent<Collider>();co.enabled=false;
    if(mat!=null)g.GetComponent<Renderer>().sharedMaterial=mat;
    return g;
  }
  void H(GameObject[] o,bool v){if(o!=null)foreach(var x in o)x.SetActive(v);}
  GameObject looseWoodVisual;
  bool houseArt,canyonArt,endFrameArt;
  Transform visualKeyA,visualKeyB;
  GameObject jointFirst,jointWrong,jointJoined;
  float keyBlend;
  Transform exteriorCassette;
  GameObject[] exteriorVisual;
  Vector3 exteriorDock;
  Quaternion exteriorDockRotation;
  float exteriorBlend;
  void UpdateExteriorVisual(float f) {
    if(!exteriorCassette)return;
    float t=Mathf.SmoothStep(0f,1f,f);
    exteriorCassette.SetPositionAndRotation(exteriorDock+new Vector3(.015f,0,-.174f)*(1f-t)+Vector3.up*.058f*Mathf.Sin(t*Mathf.PI),
       exteriorDockRotation*Quaternion.Euler(0,-22f*(1-t),0));
  }
  public void AdvanceExteriorMotion(float dt) {
    if(!exteriorCassette)return;
    float target=State.stage>=7?1f:0f;
    if(Mathf.Abs(exteriorBlend-target)<.0001f)return;
    exteriorBlend=Mathf.MoveTowards(exteriorBlend,target,dt/.59f);
    UpdateExteriorVisual(exteriorBlend);
  }
  void UpdateJointVisual(float v) {
    if(!visualKeyA||!visualKeyB)return;
    float t=Mathf.SmoothStep(0,1,v), arc=Mathf.Sin(Mathf.PI*t);
    visualKeyA.position=Vector3.Lerp(deskANormal,deskBNormal,t)+new Vector3(0,.033f,.078f)*arc;
    visualKeyB.position=Vector3.Lerp(deskBNormal,deskANormal,t)+new Vector3(0,.018f,-.078f)*arc;
  }
  public void AdvanceJointMotion(float dt) {
    if(!visualKeyA)return;
    float target=State.stage>=6?1:0;
    if(Mathf.Abs(target-keyBlend)<.0001f)return;
    keyBlend=Mathf.MoveTowards(keyBlend,target,dt/.44f);
    UpdateJointVisual(keyBlend);
  }
  public void SyncParts(bool snap=false) {
    if(finaleLook)finaleLook.SetStage(State.stage,snap);
    if(looseWoodVisual)looseWoodVisual.SetActive(State.stage<3);
    H(wood,State.stage>=3);H(studioWood,State.stage>=3);H(pencil,State.stage>=10);H(studioPencil,State.stage>=10);
    H(firstStair,State.stage>=5);H(landingStair,State.stage>=6);H(exterior,State.stage>=7);
    if(deskTurn)deskTurn.localRotation=Quaternion.Euler(0,State.stage>=5?90:0,0);
    if(deskA&&deskB){deskA.position=State.stage>=6?deskBNormal:deskANormal;deskB.position=State.stage>=6?deskANormal:deskBNormal;}
    if(deskStair)deskStair.gameObject.SetActive(State.stage>=7);
    H(exteriorVisual,State.stage>=7);
    if(snap&&exteriorCassette){exteriorBlend=State.stage>=7?1:0;UpdateExteriorVisual(exteriorBlend);}
    if(jointFirst)jointFirst.SetActive(State.stage>=5);
    if(jointWrong)jointWrong.SetActive(State.stage==5);
    if(jointJoined)jointJoined.SetActive(State.stage>=6);
    if(snap&&visualKeyA){keyBlend=State.stage>=6?1:0;UpdateJointVisual(keyBlend);}
    foreach(var item in hot) if(item.sign!=null)item.sign.SetActive(Can(item));
    if(snap){roofOpen=State.stage>=8?1f:0f;UpdateRoof(roofOpen);}
    Physics.SyncTransforms();
  }
  void UpdateRoof(float f) {
    for(int i=0;i<roofs.Length;i++)roofs[i].localPosition=highRoofs[i]+Vector3.down*(1-f)*2.4f;
    for(int i=0;i<smallRoof.Length;i++)smallRoof[i].localPosition=highEcho[i]+Vector3.down*(1-f)*.048f;
  }
  bool Can(Hot h) {
    switch(h.id) {
      case "enter":return true;
      case "resume":return !string.IsNullOrEmpty(State.returnFrom);
      case "home":return State.stage>=1;
      case "wood_back":return State.stage>=2;
      case "house_back":return State.stage>=4;
      case "pencil_back":return State.stage>=9;
      case "wood_seen":return State.stage==1;
      case "wood_install":return State.stage==2;
      case "house_seen":return State.stage==3;
      case "house_work":return State.stage>=4&&State.stage<=6;
      case "roof":return State.stage==7;
      case "pencil_seen":return State.stage==8;
      case "pencil_install":return State.stage==9;
      case "finish":return State.stage==10;
      default:return false;
    }
  }
  Hot Near() {
    return hot.Where(h=>h.zone==zone&&Can(h)&&InReach(h)).OrderBy(h=>(Body.position-h.p).sqrMagnitude).FirstOrDefault();
  }
  bool InReach(Hot h) {
    var d=h.p-Body.position;
    return Mathf.Abs(d.y)<.77f && new Vector2(d.x,d.z).sqrMagnitude<h.r*h.r;
  }
  void Announce(string t){
    if(spoilerFree&&!silent){
       notice=t.StartsWith("Returned to",StringComparison.Ordinal)?"Returned to a safe spot.":
              t.StartsWith("Press N",StringComparison.Ordinal)?"Press N again to restart this run.":
              t.StartsWith("Local notes unavailable",StringComparison.Ordinal)?t:"";
    }else notice=t;
    noticeUntil=Time.unscaledTime+4.2f;
    if(!blindPlaytest||silent)Debug.Log("MODEL_CITY_P0 "+t);
  }
  // The existing E contact accepts the old G01 reach and commits the same action one short
  // physical stroke later. The clock has no save state; the body and camera remain controllable.
  bool PressFirstRegister(Hot h) {
    if(!firstGateRegister||h==null||h.id!="enter"||zone!=0||State.stage!=0||
       !InReach(h)||!Can(h)||gateRegisterTime>=0)return false;
    gateRegisterTime=0f;firstGateRegister.Pose(0);return true;
  }
  void CancelFirstRegister(){
    gateRegisterTime=-1f;
    if(firstGateRegister)firstGateRegister.Pose(0);
  }
  void AdvanceFirstRegister(float dt){
    if(gateRegisterTime<0)return;
    if(zone!=0||State.stage!=0){CancelFirstRegister();return;}
    gateRegisterTime+=Mathf.Max(0,dt);
    firstGateRegister.Pose(gateRegisterTime/ModelCityGateRegister.StrokeSeconds);
    if(gateRegisterTime>=ModelCityGateRegister.StrokeSeconds){
       gateRegisterTime=-1f;
       InteractCore("enter",false,true); // checked against the original reach at the accepted E press
       firstGateRegister.Pose(0);
    }
  }
  public bool InteractById(string id,bool animatedReview=false)=>InteractCore(id,animatedReview,false);
  bool InteractCore(string id,bool animatedReview,bool firstRegisterAccepted){
    var h=hot.FirstOrDefault(x=>x.id==id);
    if(h==null||h.zone!=zone||!Can(h)||(!firstRegisterAccepted&&!InReach(h)))return false;
    int prior=State.stage;
    switch(id){
      case "enter":
        if(State.stage==0){State.stage=1;Announce("G01 connected. Same room. A different scale.");}
        Warp("entry");break;
      case "resume": Warp(State.returnFrom);break;
      case "home":Warp("studio");break;
      case "wood_back":State.returnFrom="woodW"; Warp("studio");break;
      case "house_back":State.returnFrom="house"; Warp("studio");break;
      case "pencil_back":State.returnFrom="penW"; Warp("studio");break;
      case "wood_seen":State.stage=2;State.at="woodW";Announce("Two empty wood seats. The bridge is out on the workbench.");break;
      case "wood_install":State.stage=3;Announce("The bridge clicks into both sockets.");break;
      case "house_seen":State.stage=4;State.at="house";Announce("Rotate the core, swap the walkway, then add the outside stair.");break;
      case "house_work":
        State.stage++;
        Announce(State.stage==5?"Core turned. The first flight now meets the landing.":State.stage==6?"A and B aligned. The upper flight fits.":"Exterior stair locked onto the facade.");
        break;
      case "roof":State.stage=8;State.at="roof";Announce("The little roof lifts. Your ceiling rises with it.");break;
      case "pencil_seen":State.stage=9;State.at="penW";Announce("The width and spacing match the broad blue pencil.");break;
      case "pencil_install":State.stage=10;Announce("Both pencil clamps click. The same chipped blue surface is now a path.");break;
      case "finish":State.stage=11;State.at="end";Announce("P0 complete — The Model City");break;
    }
    if(spoilerFree)HideHint();
    Events.Add(id+":"+State.stage+"@"+Body.position.ToString("F2"));
    RecordBlindInteraction(id);
    SyncParts(silent&&!animatedReview);PutSave();
    if(ModelCitySound.Enabled){
       Vector3 at=(id=="enter"||id=="resume"||id=="home"||id.EndsWith("_back",StringComparison.Ordinal))?
          Body.position+Body.forward*.58f+Vector3.up*.92f:h.p+Vector3.up*.86f;
       string cue=id=="enter"||id=="resume"||id=="home"||id.EndsWith("_back",StringComparison.Ordinal)?"latch_held":
          id=="wood_install"?"wood_seat":id=="house_work"?"bench_notch":
          id=="roof"?"roof_slide":id=="pencil_install"?"clip_pair":"";
       if(cue!="")ModelCitySound.Cue(cue,at,playerCamera,.84f,cue=="bench_notch"?.94f+(prior-4)*.085f:1f,id);
    }
    return true;
  }
  public void SimMove(Vector3 d,float dt) {
    var target=Vector3.ClampMagnitude(new Vector3(d.x,0,d.z),1f);
    if(player.isGrounded)fall=-1.5f;
    fall=Mathf.Max(-12,fall-18*dt);
    var start=Body.position;
    player.Move((target*3.2f+Vector3.up*fall)*dt);
    ModelCitySound.Move(player,playerCamera,start,target,dt,zone==0?0:1,(1<<(zone==0?8:9))|1);
    AdvanceFirstRegister(dt);
  }
  public void ResetHere(){CancelFirstRegister();Warp(State.at);Announce("Returned to your last safe anchor.");}
  void NewGame(){
    CancelFirstRegister();ResetBlind();State=new Progress();SyncParts(true);
    if(ModelCityChapterStitch.Active){BeginBlind(false);ModelCityChapterStitch.RestartCity(TestSerialization());}
    Warp("studio");Announce("New P0 run.");
  }
  int B(bool v)=>v?1:0;
  void Update() {
    if(!configured||silent)return;
    if(blindWaiting){PollBlindEntry();return;}
    float dt=Time.deltaTime; float x=0,z=0,a=0,v=0;Vector2 m=Vector2.zero;
    bool use=false,res=false,esc=false,lockMouse=false,newGame=false,hint=false,mute=false;
#if ENABLE_INPUT_SYSTEM
    var k=Keyboard.current; var mouse=Mouse.current;
    if(k!=null) {
      x=B(k.dKey.isPressed)-B(k.aKey.isPressed);z=B(k.wKey.isPressed)-B(k.sKey.isPressed);
      a=B(k.rightArrowKey.isPressed)-B(k.leftArrowKey.isPressed);v=B(k.downArrowKey.isPressed)-B(k.upArrowKey.isPressed);
      use=k.eKey.wasPressedThisFrame;res=k.rKey.wasPressedThisFrame;esc=k.escapeKey.wasPressedThisFrame;newGame=k.nKey.wasPressedThisFrame;hint=k.hKey.wasPressedThisFrame;mute=k.mKey.wasPressedThisFrame;
    }
    if(mouse!=null){m=mouse.delta.ReadValue()*.12f;lockMouse=mouse.leftButton.wasPressedThisFrame;}
#elif ENABLE_LEGACY_INPUT_MANAGER
    x=B(Input.GetKey(KeyCode.D))-B(Input.GetKey(KeyCode.A));z=B(Input.GetKey(KeyCode.W))-B(Input.GetKey(KeyCode.S));
    a=B(Input.GetKey(KeyCode.RightArrow))-B(Input.GetKey(KeyCode.LeftArrow));v=B(Input.GetKey(KeyCode.DownArrow))-B(Input.GetKey(KeyCode.UpArrow));
    use=Input.GetKeyDown(KeyCode.E);res=Input.GetKeyDown(KeyCode.R);esc=Input.GetKeyDown(KeyCode.Escape);newGame=Input.GetKeyDown(KeyCode.N);hint=Input.GetKeyDown(KeyCode.H);mute=Input.GetKeyDown(KeyCode.M);
    lockMouse=Input.GetMouseButtonDown(0);m=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*2;
#endif
    if(esc){Cursor.lockState=CursorLockMode.None;HideHint();}
    if(lockMouse)Cursor.lockState=CursorLockMode.Locked;
    if(Cursor.lockState!=CursorLockMode.Locked)m=Vector2.zero;
    Body.Rotate(0,a*70*dt+m.x,0);pitch=Mathf.Clamp(pitch+v*65*dt-m.y,-78,78);playerCamera.transform.localRotation=Quaternion.Euler(pitch,0,0);
    SimMove(Body.right*x+Body.forward*z,dt);
    if(hint&&spoilerFree)RequestHint();
    if(use){if(ModelCityChapterStitch.Active&&AtStudyGate()&&ModelCityChapterStitch.Forward(this))return;var h=Near();if(h!=null&&!(firstGateRegister&&State.stage==0&&h.id=="enter"&&
       (gateRegisterTime>=0||PressFirstRegister(h))))InteractById(h.id);}
    if(res||Body.position.y<-1.7f)ResetHere();
    if(mute)ModelCitySound.Toggle();
    if(newGame){ if(faceTimer>Time.unscaledTime)NewGame();else {faceTimer=Time.unscaledTime+3;Announce("Press N again to clear this preview's local save.");} }
    AdvanceRoofMotion(dt);
    AdvanceJointMotion(dt);AdvanceExteriorMotion(dt);
    if(finaleLook)finaleLook.Advance(dt);
    SampleBlind(Time.unscaledDeltaTime);
  }
  // The identical gameplay angle and motion are also driven from the controller replay.
  public void AdvanceRoofMotion(float dt) {
    float target=State.stage>=8?1:0;
    if(Mathf.Abs(roofOpen-target)>.0002f){roofOpen=Mathf.MoveTowards(roofOpen,target,dt*1.03f);UpdateRoof(Mathf.SmoothStep(0,1,roofOpen));}
  }
  void OnGUI() {
    if(!configured||silent || State==null)return;
    if(blindWaiting){DrawBlindEntry();return;}
    float scale=Mathf.Max(.72f,Screen.height/900f);
    GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(scale,scale,1));
    float W=Screen.width/scale,H=Screen.height/scale;
    GUIStyle s=new GUIStyle(GUI.skin.label){fontSize=19,wordWrap=true};
    s.normal.textColor=new Color(1,.96f,.89f,1);
    GUIStyle small=new GUIStyle(s){fontSize=14};small.normal.textColor=new Color(.94f,.94f,.91f);
    void Panel(Rect r){var old=GUI.color;GUI.color=new Color(.095f,.118f,.136f,.91f);GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
    if(spoilerFree){
      DrawFirstPlay(w:W,h:H,panel:Panel,s:s,small:small);
      return;
    }
    Panel(new Rect(22,22,Mathf.Min(590,W-46),76));
    GUI.Label(new Rect(35,28,520,25),zone==0?"THE MODEL CITY  //  1:1 STUDIO":"THE MODEL CITY  //  1:50 MODEL CITY",small);
    GUI.Label(new Rect(35,51,Mathf.Min(570,W-65),43),
       State.stage!=11?Goals[State.stage]:blindPlaytest?"P0 complete.":endFrameArt?"P0 complete. Step through the red frame and look back.":Goals[11],s);
    var near=Near();
    if(near!=null){
      Panel(new Rect(W*.5f-245,H-155,490,46));s.alignment=TextAnchor.MiddleCenter;
      GUI.Label(new Rect(W*.5f-245,H-155,490,46),"[ E ]  "+near.title,s);
    }
    if(Time.unscaledTime<noticeUntil){Panel(new Rect(W*.5f-306,H-210,612,44));s.alignment=TextAnchor.MiddleCenter;GUI.Label(new Rect(W*.5f-305,H-210,610,43),notice,s);}
    Panel(new Rect(22,H-47,Mathf.Min(720,W-44),34));
    GUI.Label(new Rect(34,H-42,W-48,30),"WASD   move     Mouse / arrows   look     E   interact     R   recover     N twice   restart",small);
    GUI.DrawTexture(new Rect(W*.5f-1,H*.5f-1,2,2),Texture2D.whiteTexture);
  }
}
