using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ModelCityP0Build
{
  const string Folder="Assets/ModelCityP0";
  const string ScenePath=Folder+"/ModelCity_P0.unity";
  static string PathRoot=>Directory.GetParent(Application.dataPath).FullName;
  static string TestReport=>Path.Combine(PathRoot,"qa","P0_route.txt");
  static readonly List<string> telemetry=new List<string>();
  static void Need(bool test,string message){if(!test)throw new Exception(message);}
  static void Note(string text){telemetry.Add(text);Debug.Log("MODEL_CITY_TEST "+text);}
  static Material Paint(string name,Color c) {
    var m=new Material(Shader.Find("Standard"));m.color=c;m.name=name;
    string id=Folder+"/"+name+".mat";
    var old=AssetDatabase.LoadAssetAtPath<Material>(id);
    if(old!=null)return old;
    AssetDatabase.CreateAsset(m,id);return m;
  }
  static GameObject Cube(string name,Vector3 pos,Vector3 size,Material m,Transform parent) {
    var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=name;o.transform.position=pos;o.transform.localScale=size;if(parent)o.transform.SetParent(parent,true);
    o.GetComponent<Renderer>().sharedMaterial=m;
    return o;
  }
  static void Frame(string name,Vector3 ground,Material red,Transform parent){
    Cube(name+" left",ground+new Vector3(-.84f,1.10f,0),new Vector3(.26f,2.2f,.28f),red,parent);
    Cube(name+" right",ground+new Vector3(.84f,1.10f,0),new Vector3(.26f,2.2f,.28f),red,parent);
    Cube(name+" top",ground+new Vector3(0,2.22f,0),new Vector3(1.94f,.23f,.29f),red,parent);
  }
  static Transform Import(string file,string name,Vector3 offset){
    var src=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Map/"+file);
    Need(src!=null,"map not imported: "+file);
    var o=(GameObject)PrefabUtility.InstantiatePrefab(src);o.name=name;
    o.transform.SetPositionAndRotation(offset,Quaternion.Euler(0,180,0)*o.transform.rotation);
    foreach(var f in o.GetComponentsInChildren<MeshFilter>(true)){
       if(!f.sharedMesh||f.name.Contains("WitnessChip")||f.name.Contains("_Mini_")||f.name.Contains("Lamina")||f.name.Contains("Grid"))continue;
       var c=f.gameObject.AddComponent<MeshCollider>();c.sharedMesh=f.sharedMesh;
    }
    return o.transform;
  }
  static bool ContinuityLook => Environment.GetCommandLineArgs().Contains("-continuity-look");
  static bool StreetAxisLook => Environment.GetCommandLineArgs().Contains("-street-axis-look");
  static bool ThresholdLook => StreetAxisLook||Environment.GetCommandLineArgs().Contains("-threshold-look");
  static bool CourtyardLook => ThresholdLook||Environment.GetCommandLineArgs().Contains("-courtyard-look");
  static bool StreetLook => CourtyardLook||Environment.GetCommandLineArgs().Contains("-street-look");
  static bool JoineryLook => StreetLook||Environment.GetCommandLineArgs().Contains("-joinery-look");
  static bool DaylightLook => JoineryLook||Environment.GetCommandLineArgs().Contains("-daylight-look");
  static bool DepthLook => DaylightLook||Environment.GetCommandLineArgs().Contains("-depth-look");
  static bool FinaleLook => DepthLook||Environment.GetCommandLineArgs().Contains("-finale-look");
  static bool BlindLook => FinaleLook||Environment.GetCommandLineArgs().Contains("-blind-look");
  static bool EndLook => BlindLook||Environment.GetCommandLineArgs().Contains("-end-look");
  static bool CanyonLook => EndLook||Environment.GetCommandLineArgs().Contains("-canyon-look");
  static bool ExteriorLook => CanyonLook||Environment.GetCommandLineArgs().Contains("-exterior-look");
  static bool JointLook => ExteriorLook||Environment.GetCommandLineArgs().Contains("-joint-look");
  static bool HouseLook => JointLook||Environment.GetCommandLineArgs().Contains("-house-look");
  static bool WoodLook => HouseLook||Environment.GetCommandLineArgs().Contains("-wood-look");
  static bool OpeningLook => WoodLook||Environment.GetCommandLineArgs().Contains("-opening-look");
  static string VersionTag=>ContinuityLook?"P0R":StreetAxisLook?"P0Q":ThresholdLook?"P0P":CourtyardLook?"P0O":StreetLook?"P0N":JoineryLook?"P0M":DaylightLook?"P0L":DepthLook?"P0K":FinaleLook?"P0J":BlindLook?"P0I":EndLook?"P0H":CanyonLook?"P0G":ExteriorLook?"P0F":JointLook?"P0E":HouseLook?"P0D":WoodLook?"P0C":OpeningLook?"P0B":"P0A";
  static string Product=>"The Model City "+VersionTag;
  static ModelCityP0 SceneGen(){
    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
    var red=Paint("P0_Gate_Oxide",new Color(.53f,.091f,.047f));
    var white=Paint("P0_Plaster",new Color(.78f,.69f,.58f));
    var warm=Paint("P0_DeskClamps",new Color(.59f,.37f,.14f));
    var sky=Paint("P0_GrayBlue",new Color(.22f,.32f,.35f));
    var studio=Import("01_L0_Studio.fbx","L0 1 to 1 Studio",Vector3.left*35);
    var city=Import("02_L1_ModelCity.fbx","L1 1 to 50 Model City",Vector3.zero);
    Need(city.GetComponentsInChildren<Transform>().Any(t=>t.name.Contains("Q04_Socket_W")&&Mathf.Abs(t.position.x-74.125f)<.02f),"axes");
    Frame("Q02 paired shortcut",ModelCityP0.At(1,43.46f,23.29f),red,city);
    Frame("Q04 paired shortcut",ModelCityP0.At(1,71.15f,33.65f),red,city);
    // The old solid east rim physically crossed the outer stair. Model a real opening with wall returns.
    var east=city.GetComponentsInChildren<Transform>(true).Single(t=>t.name.EndsWith("House_EastRim"));
    east.gameObject.SetActive(false);
    Cube("Q03 east rim south return",new Vector3(59.83f,2.85f,27.33f),new Vector3(.34f,5.70f,.36f),white,city);
    Cube("Q03 east rim north solid",new Vector3(59.83f,2.85f,32.98f),new Vector3(.34f,5.70f,5.66f),white,city);
    // Macro cues behind the crossing; all nonblocking.
    foreach(float z in new[]{9f,24f,39f,54f,69f,84f}){
      var f=Cube("L0 horizon mullion",new Vector3(182,27,z),new Vector3(.85f,56,1.12f),warm,city);
      f.GetComponent<Collider>().enabled=false;
    }
    foreach(float y in new[]{2.6f,28f,54f}){
      var f=Cube("L0 horizon header",new Vector3(182,y,47),new Vector3(.91f,1.05f,78),warm,city);
      f.GetComponent<Collider>().enabled=false;
    }
    for(int i=0;i<4;i++){
      var f=Cube("L0 roof beam",new Vector3(113+19*i,39,57),new Vector3(1.12f,1.15f,94),sky,city);
      f.GetComponent<Collider>().enabled=false;
    }
    var lamp=new GameObject("L0 oversized drafting lamp");lamp.transform.SetParent(city,false);
    var lampDisk=GameObject.CreatePrimitive(PrimitiveType.Cylinder);lampDisk.name="L0 shade at 1:50";lampDisk.transform.SetParent(lamp.transform,false);
    lampDisk.transform.position=new Vector3(124.5f,37.15f,75);lampDisk.transform.localScale=new Vector3(21,1.2f,21);
    lampDisk.GetComponent<Collider>().enabled=false;lampDisk.GetComponent<Renderer>().sharedMaterial=warm;
    var arm=Cube("L0 lamp arm",new Vector3(136.6f,36.6f,75),new Vector3(29,1.7f,1.6f),warm,lamp.transform);arm.GetComponent<Collider>().enabled=false;
    var pillar=Cube("L0 lamp mast",new Vector3(150.5f,16.5f,75),new Vector3(1.92f,32,1.92f),warm,lamp.transform);pillar.GetComponent<Collider>().enabled=false;
    var deskBase=ModelCityP0.At(0,-1.13f,2.43f,1.03f);
    foreach(var t in studio.GetComponentsInChildren<Transform>(true))if(t.name.EndsWith("DeskCandidate_HOUSE"))t.gameObject.SetActive(false);
    var deskTurn=Cube("House core rotates", deskBase+new Vector3(-.18f,.065f,.012f),new Vector3(.18f,.16f,.11f),white,studio).transform;
    var deskA=Cube("House plug A", deskBase+new Vector3(.012f,.046f,.031f),new Vector3(.105f,.11f,.103f),sky,studio).transform;
    var deskB=Cube("House plug B", deskBase+new Vector3(.143f,.046f,.031f),new Vector3(.105f,.11f,.103f),warm,studio).transform;
    var deskStair=Cube("House exterior step", deskBase+new Vector3(.154f,.021f,-.104f),new Vector3(.10f,.046f,.11f),white,studio).transform;
    for(int n=0;n<4;n++) {
      var datum=Cube("West street brass direction datum "+n,new Vector3(12.1f+n*1.6f,.014f,15.40f+n*.61f),new Vector3(.32f,.022f,.11f),warm,city);
      datum.transform.rotation=Quaternion.Euler(0,-24,0);datum.GetComponent<Collider>().enabled=false;
    }
    foreach(var t in studio.GetComponentsInChildren<Transform>(true))t.gameObject.layer=8;
    foreach(var t in city.GetComponentsInChildren<Transform>(true))t.gameObject.layer=9;
    var rig=new GameObject("P0 upright first person player");
    var cc=rig.AddComponent<CharacterController>();cc.height=1.78f;cc.center=new Vector3(0,.89f,0);cc.radius=.27f;cc.stepOffset=.31f;cc.skinWidth=.032f;cc.minMoveDistance=0f;cc.slopeLimit=50f;
    var eye=new GameObject("Eyes 1.65m");eye.transform.SetParent(rig.transform,false);eye.transform.localPosition=new Vector3(0,1.65f,0);
    var cam=eye.AddComponent<Camera>();cam.tag="MainCamera";cam.fieldOfView=64;cam.nearClipPlane=.045f;cam.farClipPlane=550;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.52f,.57f,.60f);eye.AddComponent<AudioListener>();
    var light=new GameObject("P0 daylight");var sun=light.AddComponent<Light>();sun.type=LightType.Directional;sun.color=new Color(1,.89f,.74f);sun.intensity=1.24f;sun.shadows=LightShadows.Soft;sun.shadowBias=.042f;sun.shadowNormalBias=.16f;light.transform.rotation=Quaternion.Euler(47,-36,0);
    RenderSettings.ambientLight=new Color(.44f,.485f,.55f);
    bool heroLook=Environment.GetCommandLineArgs().Contains("-hero-look");
    if(heroLook)ModelCityHeroArt.Apply(studio,city,sun,cam,OpeningLook,WoodLook);
    if(heroLook&&HouseLook)ModelCityHeroArt.HousePass(studio,city,deskTurn,deskA,deskB,deskStair);
    if(heroLook&&JointLook)ModelCityHeroArt.KeyedLandingPass(studio,city,deskA,deskB);
    if(heroLook&&ExteriorLook)ModelCityHeroArt.ExteriorPass(studio,city,deskStair);
    if(heroLook&&CanyonLook)ModelCityHeroArt.CanyonPass(city);
    if(heroLook&&EndLook)ModelCityHeroArt.EndFramePass(city);
    var finale=heroLook&&FinaleLook?ModelCityHeroArt.FinalePass(studio,city,cam):null;
    if(heroLook&&DepthLook)ModelCityHeroArt.DepthPass(studio,city,finale);
    if(heroLook&&DaylightLook)ModelCityHeroArt.DaylightPass(studio,city,finale,!Environment.GetCommandLineArgs().Contains("-daylight-no-canopy"));
    if(heroLook&&JoineryLook)ModelCityHeroArt.JoineryPass(studio,city,finale);
    if(heroLook&&StreetLook)ModelCityHeroArt.StreetPass(studio,city,finale);
    if(heroLook&&CourtyardLook)ModelCityHeroArt.CourtyardPass(studio,city,finale,ThresholdLook);
    if(heroLook&&StreetAxisLook)ModelCityHeroArt.StreetAxisPass(studio,city,finale);
    if(heroLook&&ContinuityLook)ModelCityHeroArt.ContinuityPass(studio,city);
    var world=new GameObject("P0 progression and control");
    var p=world.AddComponent<ModelCityP0>();p.studio=studio;p.city=city;p.playerCamera=cam;p.player=cc;p.deskTurn=deskTurn;p.deskA=deskA;p.deskB=deskB;p.deskStair=deskStair;p.heroLook=heroLook;p.blindPlaytest=BlindLook;p.finaleLook=finale;
    Need(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),ScenePath),"scene save failed");return p;
  }
  static float support(Vector3 at,float y=.50f) {
     return Physics.Raycast(new Vector3(at.x,y,at.z),Vector3.down,out var h,.97f)?h.point.y:float.MinValue;
  }
  static void Travel(ModelCityP0 p,int zone,float x,float z,float y=0,string label=null) {
    Need(p.Zone==zone,"zone mismatch at waypoint "+zone+" vs "+p.Zone);
    var goal=ModelCityP0.At(zone,x,z,y);
    var start=p.Body.position;
    int steps=0;float worstY=start.y;
    for(;steps<1000;steps++){
      var v=goal-p.Body.position;v.y=0;
      if(v.magnitude<.055f)break;
      p.SimMove(v.normalized*Mathf.Min(1,v.magnitude*9),.020f);
      worstY=Mathf.Min(worstY,p.Body.position.y);
      if(worstY<-1.2f)throw new Exception("fell at "+p.Body.position.ToString("F3")+" | aim "+goal.ToString("F3")+" "+label);
    }
    for(int i=0;i<7;i++)p.SimMove(Vector3.zero,.020f);
    Need(steps<1000,"blocked at "+p.Body.position.ToString("F3")+" | target "+goal.ToString("F3")+" "+label);
    Need(Mathf.Abs(p.Body.position.y-y)<.30f,"feet wrong at "+p.Body.position.ToString("F3")+" expected y="+y+" "+label);
    if(label!=null)Note(label+" : "+p.Body.position.ToString("F3")+" steps="+steps);
  }
  static void Use(ModelCityP0 p,string id,int expected){
     Need(p.InteractById(id),"cannot interact "+id+" stage="+p.State.stage+" at "+p.Body.position.ToString("F3"));
     Need(p.State.stage==expected,"stage changed wrong "+id);Note("interact "+id+" -> "+expected);
  }
  static void Snap(ModelCityP0 p,string n) { if(Capture==null)return; Capture(p,n); }
  public static Action<ModelCityP0,string> Capture;
  public static void Trial(ModelCityP0 p){
    p.Initialize(true);telemetry.Clear();
    Need(!p.InteractById("pencil_install")&&!p.InteractById("finish"),"early advancement");
    Snap(p,"00_Studio_Threshold");
    Travel(p,0,-.80f,-2.05f);Snap(p,"00C_Studio_Model_Desk");
    Travel(p,0,-5.85f,-3.48f,0,"studio gate approach");
    Use(p,"enter",1);
    Snap(p,"00A_City_Arrival");
    Travel(p,1,15.5f,16.68f);Travel(p,1,20.02f,19.50f);Snap(p,"00B_City_Lamp_Reveal");Travel(p,1,24.1f,18.0f);Travel(p,1,30.65f,18);
    Need(support(ModelCityP0.At(1,34,18))==float.MinValue,"wood hole was already bridged");
    Snap(p,"01_Wood_Gap");
    Use(p,"wood_seen",2);
    Travel(p,1,29.75f,19.17f);
    Use(p,"wood_back",2);
    StudioTo(p,-1.94f,1.25f);Use(p,"wood_install",3);
    Need(Math.Abs(support(ModelCityP0.At(1,34,18)))<.05f,"wood no floor after insert");
    StudioReturn(p);Use(p,"resume",3);
    Travel(p,1,29.15f,18.0f);Travel(p,1,37.72f,18.0f,0,"entire wood bridge");
    string savedWood=p.TestSerialization();Need(p.TestLoad(savedWood),"resume wood save");
    Need(p.State.stage==3 && p.Zone==1 && Math.Abs(support(ModelCityP0.At(1,34,18)))<.05f,"bridge lost on reload");
    Travel(p,1,37.65f,18);Travel(p,1,42.92f,19.0f);Travel(p,1,43.08f,21.36f);Travel(p,1,43.42f,24.04f,0,"house front");
    Use(p,"house_seen",4);Use(p,"house_back",4);
    StudioTo(p,-1.13f,1.25f);Use(p,"house_work",5);Use(p,"house_work",6);Use(p,"house_work",7);
    StudioReturn(p);Use(p,"resume",7);
    Travel(p,1,43.64f,26.10f);Travel(p,1,51.04f,26.10f,2.7f,"house first flight");
    Travel(p,1,50.79f,27.45f,2.7f);
    var roots=p.city.GetComponentsInChildren<Transform>(true);
    var real=roots.Single(a=>a.name.Contains("Q03_LiftedRoofPanel0"));
    var small=roots.Single(a=>a.name.Contains("Q03_SelfModel_TrackedRoof"));
    float aY=real.position.y, bY=small.position.y;
    Snap(p,"02_Roof_Closed");
    Use(p,"roof",8);
    Need(Math.Abs(real.position.y-aY-2.4f)<.001f&&Math.Abs(small.position.y-bY-.048f)<.001f,"roof sync deltas");
    Note("roof linked motion large=2.400 m, miniature=0.048 m");
    Snap(p,"03_Roof_Open");
    string savedRoof=p.TestSerialization();Need(p.TestLoad(savedRoof),"resume roof save");
    Need(p.State.stage==8&&p.State.at=="roof"&&Math.Abs(real.position.y-aY-2.4f)<.001f,"roof after resume");
    Travel(p,1,50.66f,29.40f,2.7f);Travel(p,1,44.07f,29.40f,5.4f,"house second flight");
    Travel(p,1,44.09f,33.22f,5.4f);Travel(p,1,55.63f,33.18f,5.4f);Travel(p,1,56.08f,28.80f,5.4f);
    Travel(p,1,63.30f,28.80f,2.7f,"outside stairs after roof");
    Travel(p,1,62.87f,28.80f,2.7f);Travel(p,1,62.87f,31.10f,2.7f);Travel(p,1,70.82f,31.10f,0,"canyon approach");
    Travel(p,1,72.65f,31f);
    Need(support(ModelCityP0.At(1,78,31))==float.MinValue,"pencil hole was already bridged");
    Snap(p,"04_Pencil_Gap");
    Use(p,"pencil_seen",9);
    Travel(p,1,71.42f,33.02f);Use(p,"pencil_back",9);
    StudioTo(p,-.32f,1.25f);Snap(p,"05_Install_Pencil_On_Workbench");Use(p,"pencil_install",10);
    Need(Math.Abs(support(ModelCityP0.At(1,78,31))-.012f)<.04f,"pencil no floor after insert");
    StudioReturn(p);Use(p,"resume",10);
    Travel(p,1,73.10f,31f);Snap(p,"06_Pencil_Path");
    Travel(p,1,84.9f,31f,0,"full pencil crossing");
    Travel(p,1,82.68f,31.86f);Snap(p,"06B_Pencil_Downlook");
    Travel(p,1,84.9f,31f);
    Snap(p,"06A_Pencil_Lookback");
    Travel(p,1,85.69f,31f);Use(p,"finish",11);Snap(p,"07_Exit");
    Need(p.Events.Count==17,"interaction count "+p.Events.Count);
    string done=p.TestSerialization();Need(p.TestLoad(done)&&p.State.stage==11,"ending save");
    Note("PASS: all 11 stages; 17 interactions; 2 blocked bridge tests; saves after wood / roof / exit; same in-world proximity gate and CharacterController as input.");
  }
  static void StudioTo(ModelCityP0 p,float x,float z){
     Travel(p,0,-3.36f,-1.93f);Travel(p,0,-2.83f,.74f);Travel(p,0,x,z);
  }
  static void StudioReturn(ModelCityP0 p){
     Travel(p,0,-1.03f,-.75f);Travel(p,0,1.39f,-1.57f);Travel(p,0,2.73f,-2.42f);
  }
  static void RenderReview(ModelCityP0 p,string name) {
    var cam=p.playerCamera; var orig=cam.transform.rotation; var origPos=cam.transform.position;
    Vector3 look;
    switch(name) {
       case "00_Studio_Threshold":cam.transform.position=ModelCityP0.At(0,-4.78f,-4.90f,1.65f);look=ModelCityP0.At(0,-2.41f,.82f,1.37f);break;
       case "00A_City_Arrival":cam.transform.position=new Vector3(10.35f,1.68f,14.70f);look=new Vector3(31f,2.42f,23f);break;
       case "00B_City_Lamp_Reveal":look=new Vector3(124.50f,23f,75);break;
       case "00C_Studio_Model_Desk":look=ModelCityP0.At(0,3.30f,1.12f,1.41f);break;
       case "06B_Pencil_Downlook":look=new Vector3(76.4f,-2.0f,30.30f);break;
       case "06A_Pencil_Lookback":cam.transform.position=new Vector3(83.77f,1.68f,31.10f);look=new Vector3(54.5f,1.55f,30.36f);break;
       default:
       switch(name.Substring(0,2)) {
      case "01":look=new Vector3(38.6f,.36f,18.02f);break;
      case "02":case "03":look=new Vector3(46.1f,5.37f,30.2f);break;
      case "04":case "06":look=new Vector3(90.8f,.81f,32.9f);break;
      case "05":look=ModelCityP0.At(0,-.32f,2.40f,1.03f);break;
      default:look=new Vector3(90.8f,1.04f,31.2f);break;
    }
    break;
    }
    cam.transform.rotation=Quaternion.LookRotation(look-cam.transform.position,Vector3.up);
    var target=new RenderTexture(1280,760,24,RenderTextureFormat.ARGB32);cam.targetTexture=target;
    var old=RenderTexture.active;
    try {
      cam.Render();RenderTexture.active=target;
      var src=new Texture2D(1280,760,TextureFormat.RGB24,false);src.ReadPixels(new Rect(0,0,1280,760),0,0);src.Apply();
      File.WriteAllBytes(Path.Combine(PathRoot,"qa",name+".png"),src.EncodeToPNG());UnityEngine.Object.DestroyImmediate(src);
    } finally {
      RenderTexture.active=old;cam.targetTexture=null;cam.transform.position=origPos;cam.transform.rotation=orig;target.Release();UnityEngine.Object.DestroyImmediate(target);
    }
  }
  public static void Run(){
    try {
      Directory.CreateDirectory(Path.GetDirectoryName(TestReport));telemetry.Clear();
      if(Environment.GetCommandLineArgs().Contains("-capture-p0") && SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null) Capture=RenderReview;
      var p=SceneGen();
      if(Environment.GetCommandLineArgs().Contains("-dump-art")) {
        string Desc(Renderer r)=>FormattableString.Invariant($"{r.name}|{r.bounds.min:F3}|{r.bounds.max:F3}|{r.enabled}|{r.gameObject.activeInHierarchy}");
        File.WriteAllLines(Path.Combine(PathRoot,"qa","art-city.txt"),p.city.GetComponentsInChildren<Renderer>(true).Select(Desc));
        File.WriteAllLines(Path.Combine(PathRoot,"qa","art-studio.txt"),p.studio.GetComponentsInChildren<Renderer>(true).Select(Desc));
        File.WriteAllLines(Path.Combine(PathRoot,"qa","colliders.txt"),p.city.GetComponentsInChildren<Collider>(true)
            .Where(c=>c.enabled&&c.gameObject.activeInHierarchy&&c.bounds.min.x<116f&&c.bounds.max.x>87f&&c.bounds.min.z<43f&&c.bounds.max.z>25f)
            .Select(c=>FormattableString.Invariant($"{c.name}|{c.bounds.min:F3}|{c.bounds.max:F3}|{c.GetType().Name}")));

        EditorApplication.Exit(0);return;
      }
      if(Environment.GetCommandLineArgs().Contains("-review-opening") && Capture!=null) {
         ModelCityP0OpeningProof.Review(p,PathRoot,StudioTravel: Travel);p=SceneGen();
      }
      if(Environment.GetCommandLineArgs().Contains("-review-wood") && Capture!=null) {
         ModelCityP0WoodProof.Review(p,PathRoot,Travel);p=SceneGen();
      }
      if(Environment.GetCommandLineArgs().Contains("-review-house") && Capture!=null) {
         ModelCityP0HouseProof.Review(p,PathRoot,Travel);p=SceneGen();
      }
      if(Environment.GetCommandLineArgs().Contains("-review-joint") && Capture!=null) {
         ModelCityP0JointProof.Review(p,PathRoot,Travel);p=SceneGen();
      }
      if(Environment.GetCommandLineArgs().Contains("-review-exterior") && Capture!=null) {
         ModelCityP0ExteriorProof.Review(p,PathRoot,Travel);p=SceneGen();
      }
      if(Environment.GetCommandLineArgs().Contains("-review-canyon") && Capture!=null) {
         ModelCityP0CanyonProof.Review(p,PathRoot,Travel);p=SceneGen();
      }
      if(Environment.GetCommandLineArgs().Contains("-review-end") && Capture!=null) {
         ModelCityP0EndProof.Review(p,PathRoot,Travel);p=SceneGen();
      }
      if(Environment.GetCommandLineArgs().Contains("-review-continuity")&&Capture!=null) { ModelCityP0ContinuityProof.Review(p,PathRoot);p=SceneGen(); }
      if(Environment.GetCommandLineArgs().Contains("-review-finale")&&Capture!=null) { ModelCityP0FinaleProof.Review(p,PathRoot,Travel);p=SceneGen(); }
      if(Environment.GetCommandLineArgs().Contains("-review-blind"))ModelCityP0BlindProof.Review(PathRoot);
      Trial(p);File.WriteAllLines(TestReport,telemetry);
      if(Environment.GetCommandLineArgs().Contains("-make-mac")) {
        EditorSceneManager.OpenScene(ScenePath);
        PlayerSettings.companyName="Null Space Prototypes";PlayerSettings.productName=Product;
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone,"com.nullspace.modelcity."+VersionTag.ToLowerInvariant());
        PlayerSettings.bundleVersion=ContinuityLook?"0.20.0":StreetAxisLook?"0.19.0":ThresholdLook?"0.18.0":CourtyardLook?"0.17.0":StreetLook?"0.16.0":JoineryLook?"0.15.0":DaylightLook?"0.14.0":DepthLook?"0.13.0":FinaleLook?"0.12.1":BlindLook?"0.11.1":EndLook?"0.10.0":CanyonLook?"0.9.0":ExteriorLook?"0.8.0":JointLook?"0.7.0":HouseLook?"0.6.0":WoodLook?"0.5.0":OpeningLook?"0.4.0":"0.3.0";QualitySettings.antiAliasing=4;PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=800;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.runInBackground=true;PlayerSettings.usePlayerLog=!BlindLook;
        string outdir=Path.Combine(PathRoot,"Build");Directory.CreateDirectory(outdir);
        var opts=new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName=Path.Combine(outdir,Product+".app"),target=BuildTarget.StandaloneOSX,options=BuildOptions.None};
        var rep=BuildPipeline.BuildPlayer(opts);
        Need(rep.summary.result==BuildResult.Succeeded,"Mac player build: "+rep.summary.result);
        Note("Mac build succeeded: "+rep.summary.totalSize+" bytes");
        File.WriteAllLines(TestReport,telemetry);
        string pack=Path.Combine(outdir,"ModelCity"+VersionTag+"_UnitySource.unitypackage");
        AssetDatabase.ExportPackage(new[]{Folder},pack,ExportPackageOptions.Recurse | ExportPackageOptions.IncludeDependencies);
      }
      EditorApplication.Exit(0);
    } catch(Exception e) {
      telemetry.Add("FAIL "+e.Message);File.WriteAllLines(TestReport,telemetry);Debug.LogException(e);EditorApplication.Exit(33);
    }
  }
}