using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using NullSpace.Player;

namespace ATT {
[Serializable] public class Site { public string id; public Vector3 p,dir,center,size; public string[] materials; public float[] color; }
[Serializable] public class Survey { public Site[] views,anchors,parts,palette; }
public partial class ATTWalk : MonoBehaviour {
 public PlayerTuning tuning;
 public TextAsset map;
 public Camera eye;
 public Material ochre,deck,seaGreen,vermilion;
 public Transform geography;
 Survey db;
 PlayerMotor motor;
 Transform walk;
 readonly List<Leg> legs=new List<Leg>();
 class Leg {
  public string key;public Vector3[] path;public float width;
  public Leg(string k,float w,Vector3[] pts){key=k;path=pts;width=w;}
  public Vector3 A=>path[0];public Vector3 B=>path[path.Length-1];
 }
 static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
 static readonly Vector3 axis=P(-335,0,-202).normalized;
 static Vector3 A(float d,float h)=>P(240,h,70)+axis*d;
 static Vector3 Spiral(int i){
  float a=i*Mathf.PI/18;return P(240,36-26f*i/144,70)+2.38f*(axis*Mathf.Cos(a)+Vector3.Cross(Vector3.up,axis)*Mathf.Sin(a));
 }
 void Add(string key,float width,params Vector3[] pts){legs.Add(new Leg(key,width,pts));}
 void Plan(){
  var west=new List<Vector3>();
  // Descend along the slot between the terraced houses.
  float[] z={144,128,112,96,80},h={35,27.5f,21.5f,15.5f,9.5f,3.3f};
  west.Add(P(-212,35,156));
  for(int i=0;i<5;i++){if(i>0)west.Add(P(-212,h[i],z[i]+12));west.Add(P(-212,h[i+1],z[i]));}
  west.AddRange(new[]{P(-212,3.3f,41),P(-208,3.3f,37),P(-208,3.3f,2),P(-203,3.3f,2),P(-201,3.3f,4),P(-199,3.3f,4)});
  Add("01   CAFE",4.9f,west.ToArray());
  Add("02   LOCK",2.55f,P(-133,3.3f,43),P(-133,3.3f,39),P(-114,3.3f,39),P(-110,3.3f,43),P(-110,3.44f,48),P(-37,3.44f,48),P(-37,3.44f,66.6f));
  Add("03   ROOF CANAL",2.6f,P(-37,12.44f,66.5f),P(-37,12.44f,59.5f),P(-29,12.44f,59.5f),P(-29,12.44f,66),P(-6.5f,12.44f,66),P(-6.5f,12.44f,126),P(31,12.44f,126),P(31,12.5f,118),P(44,12.52f,118),P(50,14.02f,118),P(62,14.02f,118),P(68,15.52f,118),P(82,15.52f,118),P(82,15.52f,105),P(82,6.17f,92));
  Add("05   DRY DOCK",2.2f,P(78,-6,85),P(76,-6,85),P(76,-6,65),P(62,-6,65),P(62,-5.88f,70),P(62,-5.88f,84),P(82.4f,-6,84),P(82.4f,-6,82.3f));
  Add("06   MIRROR BAY",2.9f,P(85,6.17f,78),P(102,6,78),P(102,6,89),P(122,6,89),P(122,6.05f,98),P(99,6.12f,98),P(99,6.12f,116),P(112,6.12f,116),P(132,6.12f,116),P(146.5f,6,116),P(146.5f,6,85),P(176.8f,24.24f,77.75f),P(180,24.24f,77));
  Add("07   AQUEDUCT",2.35f,P(180,24.24f,77),P(180,23.24f,137),P(240,22.24f,137),P(240,21.24f,77),P(183.8f,20.22f,77));
  var shaft=new List<Vector3>{A(4.48f,36)};
  for(int j=0;j<=144;j++)shaft.Add(Spiral(j));
  shaft.Add(A(6,10));shaft.Add(A(12,10));
  Add("08   BEACON",1.7f,shaft.ToArray());
  var coast=new List<Vector3>{A(12,10)};
  for(int i=0;i<5;i++){coast.Add(A(25+i*15,10-(i+1)*7.8f));coast.Add(A(27+i*15,10-(i+1)*7.8f));}
  coast.Add(A(204,-29));coast.Add(A(370,-29));coast.Add(A(385,-30));
  Add("09   OLD TOWN",7.8f,coast.ToArray());
  Add("S1   SALT",2,P(-169,-3,16),P(-169,-3,24),P(-172.4f,3.3f,37.8f),P(-174,3.3f,41));
  Add("S2   LAUNDRY",2,P(104,6,144),P(90,9,154),P(88,9,156));
  Add("K1   LADDER",2,P(-155,6.22f,58),P(-175,6.22f,58),P(-178.2f,3.3f,54));
  Add("K2   LIFT",2,P(20,-6,78),P(37,-6,78));
 }
 void CheckJoints(){
  float max=0;int count=0;
  var list=new List<string>{"leg,segment,x,y,z,edge_gap_m"};
  foreach(var l in legs){
   var parent=walk.Find(l.key);
   Vector3 prev=l.A;
   for(int j=1;j<l.path.Length;j++){
    var c=parent.Find("Section "+j);
    Vector3 a=c.TransformPoint(0,.5f,-.5f)+c.forward*.02f;
    Vector3 b=c.TransformPoint(0,.5f,.5f)-c.forward*.02f;
    float err=(prev-a).magnitude;max=Mathf.Max(max,err);count++;
    list.Add(FormattableString.Invariant($"{l.key},{j},{a.x:F4},{a.y:F4},{a.z:F4},{err:F6}"));
    prev=b;
   }
  }
  Directory.CreateDirectory("Logs");File.WriteAllLines("Logs/ATT_Joints.csv",list);
  Debug.Log("ATT_JOINTS sections="+count+" max_m="+max);
  if(max>.03f)throw new Exception("Walk surface mismatch");
 }
 int tide,leg,step,view=-1;float yaw,pitch;bool fly,solved=true,hide,auto;
 float[] water={0,-7,-22,-32};
 Transform Part(string id)=>geography.Find(id);
 Transform bridge,barrier;
 void Water(int t){
  tide=t;float level=water[t];
  Part("Tide").position=Vector3.up*(level-.12f);
  Part("Fleet").position=Vector3.up*(32+level);
  Part("DoorA").gameObject.SetActive(t!=3);
  if(barrier)barrier.gameObject.SetActive(t!=3);
  Part("Ropes").gameObject.SetActive(t>=2);
  var boat=Part("Boat");
  boat.position=t==0?P(-22,12.33f,66):P(53.129f,t==1?-6.97f:-19.67f,-46.137f);
  boat.rotation=Quaternion.Euler(0,t==0?79.2f:0,0);
  Debug.Log("ATT_TIDE "+t+" "+level);
 }
 void Solve(bool state){
  solved=state;Part("Solved").gameObject.SetActive(state);Part("Wall").gameObject.SetActive(!state);
  bridge.gameObject.SetActive(state);
 }
 GameObject Slab(Transform parent,string id,Vector3 a,Vector3 b,float width,float thickness,Material mat,bool physics){
  var d=b-a;var r=Quaternion.LookRotation(d,Vector3.up);
  var go=mat?GameObject.CreatePrimitive(PrimitiveType.Cube):new GameObject();
  go.name=id;go.transform.SetParent(parent,false);go.transform.SetPositionAndRotation((a+b)/2-r*Vector3.up*thickness*.5f,r);
  go.transform.localScale=P(width,thickness,d.magnitude+.04f);
  if(mat){go.GetComponent<Renderer>().sharedMaterial=mat;go.GetComponent<Collider>().enabled=false;}
  if(physics)go.AddComponent<BoxCollider>();
  return go;
 }
 void Surfaces(){
  walk=new GameObject("02_Walk").transform;walk.SetParent(transform);
  barrier=Slab(walk,"Sea gate",A(9.7f,12),A(10,12),6,2,vermilion,true).transform;
  foreach(var l in legs){
   var parent=new GameObject(l.key).transform;parent.SetParent(walk);
   for(int j=1;j<l.path.Length;j++){
    var a=l.path[j-1];var b=l.path[j];var u=(b-a).normalized;
    // The mirror gap spans the two springers, not the approach on the west bank.
    bool span=l==legs[4]&&Mathf.Abs(a.x-112)<.01f&&Mathf.Abs(b.x-132)<.01f;
    bool waterway=(l==legs[1]&&j>=4)||(l==legs[2]&&j<=4)||(l==legs[3]&&j==5);
    bool temp=l==legs[8]||l==legs[10]||(l==legs[4]&&j>=11)||waterway||span||(l==legs[4]&&(j==4||j==5))||(l==legs[2]&&j>=7&&j<=13);
    var plate=Slab(parent,"Section "+j,a,b,l.width,.14f,temp?deck:null,true);
    if(span)bridge=plate.transform;
    float run=Vector3.Distance(a,b);
    if(span||l==legs[6]&&j>1&&j<146)continue;
    for(float q=1;q<run;q+=4){
     var start=a+u*q+Vector3.up*.085f;
     var side=Vector3.Cross(Vector3.up,u).normalized*.14f;
     foreach(int k in new[]{1,-1})
      Slab(plate.transform.parent,"Waymark",start-u*.24f+k*side,start,.065f,.026f,l==legs[7]?seaGreen:ochre,false);
    }
   }
  }
 }

 string dest;bool recording,verify;int frames,ticks,air,maxAir,failed;bool[] unlocked=new bool[2];
 static float Flat(Vector3 v)=>Mathf.Sqrt(v.x*v.x+v.z*v.z);
 void Place(Vector3 a,Vector3 b){
  var d=b-a;
  yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;pitch=8;
  lastFloor=lastStable=a;unsupported=0;groundTime=0;moving=false;
  motor.Teleport(a+Vector3.up*.045f,Quaternion.Euler(0,yaw,0));fly=false;view=-1;
 }
 void Enter(int n){
  leg=n;step=1;ticks=0;
  if(n==4||n==0)bridgePass=0;
  if(n==5||n==0)bends=0;
  var line=legs[n]; Place(line.A,line.path[1]);
  if(n==6)pitch=18;Debug.Log("ATT_ENTRY "+line.key+" frame "+frames);
 }
 public void Init(){
  db=JsonUtility.FromJson<Survey>(map.text);
  Plan();Surfaces();BuildSupport();
  if(!Application.isPlaying)CheckJoints();
  var body=new GameObject("ATT | Walk motor");body.transform.SetParent(transform);
  motor=body.AddComponent<PlayerMotor>();motor.enabled=false;
  motor.GetComponent<PlayerGravity>().Tuning=tuning;
  motor.Tuning=tuning;
  if(!Application.isPlaying)typeof(PlayerMotor).GetMethod("Awake",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(motor,null);
  motor.ApplyCapsuleDimensions();
  eye.fieldOfView=tuning.fieldOfView;
  Water(0);Solve(true);Enter(0);Physics.SyncTransforms();
 }
 void Start(){
  Init();
  var args=Environment.GetCommandLineArgs();int k=Array.IndexOf(args,"-attRecord");
  if(Application.isBatchMode&&Array.IndexOf(args,"-attKeyCheck")>=0){verify=true;StartCoroutine(CheckRelease());return;}
  if(k>=0){dest=args[k+1];Directory.CreateDirectory(dest);recording=true;StartCoroutine(Record());return;}
  Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;Flush(true);
 }
 void Move(Vector2 input,float dt){
  motor.MoveInput=input;
  motor.transform.rotation=Quaternion.Euler(0,yaw,0);
  int steps=Mathf.Max(1,Mathf.CeilToInt(dt*60));
  for(int i=0;i<steps;i++)motor.Simulate(dt/steps);
 }
 void Pose(){
  if(view>=0){var v=db.views[view];eye.transform.SetPositionAndRotation(v.p,Quaternion.LookRotation(v.dir));}
  else{
   if(!fly)eye.transform.position=motor.FeetPosition+Vector3.up*tuning.eyeHeight;
   eye.transform.rotation=Quaternion.Euler(pitch,yaw,0);
   if((auto||recording)&&leg==6&&step<=145){
    Vector3 look=legs[leg].path[Mathf.Min(145,step+4)]+Vector3.up*.15f-eye.transform.position;
    eye.transform.rotation=Quaternion.LookRotation(look);
   }
  }
 }
 bool Near(Vector3 p,float d=1.6f)=>Vector3.Distance(motor.FeetPosition,p)<d;
 bool AtEnd()=>Near(legs[leg].B,leg==6?1.25f:1.7f);
 bool Portal(){
  if(!AtEnd())return false;
  if(leg==7){
   if(tide!=3)return false;
   Water(0);Place(P(-201.64f,3.3f,6.12f),P(-198,3.3f,5.15f));leg=0;step=legs[0].path.Length-1;pitch=4;return true;
  }
  if(leg>=8){ReturnFromSide();return true;}
  if(!solved)return false;
  if(leg==4&&bridgePass!=3)return Deny("沿断桥从西岸走到东岸");
  if(leg==5&&bends!=3)return Deny("沿引水渠依次经过三个转角");
  if(leg==6&&tide!=3)return false;
  if(leg==4||leg==6){if(!Near(legs[leg].B,verify||recording||auto?.4f:1.65f))return false;leg++;step=1;ticks=0;if(leg==5)bends=0;}
  else Enter(leg+1);
  return true;
 }
 // These landing pads are for the review scene only. They never bind J02/J04/J05/J10 as player doors.
 int parentLeg,priorStep;Vector3 returnPt;float priorYaw;
 int Side(){
  if(leg==1&&Near(legs[1].A,2.4f))return 8;
  if(leg==4&&bridgePass==3&&Near(P(146.5f,6,116),3))return 9;
  if(leg==1&&Near(P(-110,3.44f,48),3))return 10;
  if(leg==3&&Near(P(76,-6,65),3))return 11;
  if(leg==0&&Near(P(-208,3.3f,37),3))return unlocked[0]?10:-2;
  if(leg==2&&Near(P(-6.5f,12.44f,78),3))return unlocked[1]?11:-2;
  return -1;
 }
 bool TakeSide(){
  int s=Side();
  if(s<8||!solved)return false;
  parentLeg=leg;priorStep=step;returnPt=motor.FeetPosition;priorYaw=yaw;
  if(s>=10)unlocked[s-10]=true;
  Enter(s);return true;
 }
 void ReturnFromSide(){
  if(leg==10&&AtEnd()){
   if(parentLeg==1)Resume(0,P(-208,3.3f,37),P(-208,3.3f,2));
   else Resume(1,P(-110,3.44f,48),P(-37,3.44f,48));
  }else if(leg==11&&AtEnd()){
   if(parentLeg==3)Resume(2,P(-6.5f,12.44f,78),P(-6.5f,12.44f,126));
   else Resume(3,P(76,-6,65),P(62,-6,65));
  }else{
   leg=parentLeg;step=priorStep;Place(returnPt,returnPt+Quaternion.Euler(0,priorYaw,0)*Vector3.forward);
  }
 }
 void Resume(int n,Vector3 a,Vector3 b){
  leg=n;step=Array.IndexOf(legs[n].path,b);if(step<1)step=1;Place(a,b);
 }
 void LevelEvent(){
  ObserveCrossing();
 }
 bool finished;float elapsed;
 bool Follow(){
  if(finished)return false;
  var route=legs[leg];var target=route.path[step];Vector3 d=target-motor.FeetPosition;
  if(++ticks>4800||motor.FeetPosition.y<target.y-45||air>50){
   Debug.LogError("ATT_BLOCK "+leg+":"+step+" "+motor.FeetPosition.ToString("F3")+" goal "+target+" air "+air);failed++;finished=true;return false;
  }
  if(Flat(d)<.22f && Mathf.Abs(d.y)<.52f){
   ticks=0;
   if(step+1<route.path.Length){step++;return true;}
   Debug.Log("ATT_REACHED "+route.key+" surface "+motor.FeetPosition.ToString("F3")+" t="+tide);
   if(leg>=8){finished=true;return false;}
   if(leg==5){if(tide!=1||!Portal()){failed++;finished=true;return false;}Water(2);Water(3);}
   else if(leg==7){if(!Portal())failed++;finished=true;return false;}
   else if(!Portal()){failed++;finished=true;return false;}
   return true;
  }
  yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
  pitch=Mathf.Clamp(9-Mathf.Atan2(d.y,Mathf.Max(.5f,Flat(d)))*Mathf.Rad2Deg*.56f,-18,35);
  Move(Vector2.up*Mathf.Min(1,Flat(d)*2.3f),1f/60);elapsed+=1f/60;
  air=motor.IsGrounded?0:air+1;maxAir=Mathf.Max(maxAir,air);
  if(motor.IsGrounded){lastFloor=lastStable=motor.FeetPosition;unsupported=groundTime=0;}
  LevelEvent();return true;
 }
 public void AuditSight(){
  foreach(Transform part in geography){
   if(!part.gameObject.activeSelf||part.name=="Tide"||part.name=="Fleet")continue;
   var mesh=part.GetComponentInChildren<MeshFilter>();
   mesh.gameObject.layer=2;
   if(!mesh.TryGetComponent<MeshCollider>(out _))mesh.gameObject.AddComponent<MeshCollider>().sharedMesh=mesh.sharedMesh;
  }
  Physics.SyncTransforms();
  bool backs=Physics.queriesHitBackfaces;
  Physics.queriesHitBackfaces=true;
  try{
   foreach(var l in legs)for(int i=1;i<l.path.Length;i++){
    Vector3 p=l.path[i-1]+Vector3.up*tuning.eyeHeight;Vector3 d=l.path[i]-l.path[i-1];
    foreach(var hit in Physics.RaycastAll(p,d.normalized,d.magnitude,1<<2))
     Debug.Log("ATT_CROSS "+l.key+"."+i+" "+hit.collider.name+" "+hit.point.ToString("F2"));
   }
  }finally{Physics.queriesHitBackfaces=backs;}
 }
 public void Check(){
  Init();verify=true;
  for(int i=0;i<4;i++){
   Water(i);Physics.SyncTransforms();
   var bounds=Part("Tide").GetComponentInChildren<Renderer>().bounds;
   if(Mathf.Abs(bounds.max.y-water[i])>.005f)throw new Exception("Sea level "+bounds.max);
  }
  Water(0);TestManual();CheckDetours();Enter(0);while(Follow()){}
  int mainFail=failed;
  for(int i=8;i<=11;i++){
   int k=i-8;Vector3[] points={legs[1].A,P(146.5f,6,116),P(-110,3.44f,48),P(76,-6,65)};
   int[] from={1,4,1,3};
   if(i>=10){
    leg=i==10?0:2;var pos=i==10?P(-208,3.3f,37):P(-6.5f,12.44f,78);
    Place(pos,pos+Vector3.forward);if(Side()!=-2)failed++;
   }
   leg=from[k];if(leg==4)bridgePass=3;Place(points[k],points[k]+Vector3.forward);
   if(!TakeSide()){failed++;continue;}
   air=0;finished=false;while(Follow()){}
   if(!AtEnd()){failed++;continue;}ReturnFromSide();
   if(i>=10){
    if(!TakeSide()){failed++;continue;}
    air=0;finished=false;while(Follow()){}ReturnFromSide();
   }
   if(leg!=from[k]||!Near(points[k],.35f))failed++;
  }
  Debug.Log("ATT_MOTOR mainErrors="+mainFail+" totalErrors="+failed+" longestAirTicks="+maxAir+" seconds="+elapsed);
  Water(3);AuditSight();if(failed>0)throw new Exception("ATT motor sweep failed");
 }
 void Update(){
  if(recording||verify)return;
  var kb=Keyboard.current;if(kb==null||!kb.enabled||!Application.isFocused){StopDrive();return;}
  if(kb.escapeKey.wasPressedThisFrame){auto=false;Flush(false);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;return;}
  if(Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
  bool active=Cursor.lockState==CursorLockMode.Locked;
  if(active!=capturing)Flush(active);
  if(!active)return;
  if(kb.hKey.wasPressedThisFrame)hide=!hide;
  if(kb.rKey.wasPressedThisFrame){Water(0);Solve(true);Enter(0);auto=false;finished=false;air=0;unlocked=new bool[2];}
  if(kb.pKey.wasPressedThisFrame){StopDrive();if(!auto){Water(0);Enter(0);}auto=!auto;finished=false;air=0;view=-1;fly=false;Solve(true);}
  if(auto){
   for(int i=0;i<Mathf.Clamp(Mathf.RoundToInt(Time.deltaTime*60),1,6);i++)if(!Follow()){auto=false;break;}
   Pose();return;
  }
  if(kb.tKey.wasPressedThisFrame){
   if((leg==7||leg==6&&Near(A(10,10),2))&&tide==3&&view<0&&!fly)Deny("请在固定机位预览涨潮");
   else Water((tide+1)%4);
  }
  if(kb.bKey.wasPressedThisFrame)ToggleBridge();
  for(int i=0;i<8;i++)if(kb[(Key)((int)Key.Digit1+i)].wasPressedThisFrame){StopDrive();view=i;fly=false;}
  if(kb.digit0Key.wasPressedThisFrame){view=-1;fly=false;if(leg==7)Water(3);}
  if(kb.fKey.wasPressedThisFrame){
   StopDrive();fly=!fly;view=-1;if(!fly&&leg==7)Water(3);var ang=eye.transform.eulerAngles;yaw=ang.y;pitch=Mathf.DeltaAngle(0,ang.x);
  }
  if(view<0&&Cursor.lockState==CursorLockMode.Locked){
   Vector2 m=Mouse.current!=null?Mouse.current.delta.ReadValue():Vector2.zero;
   yaw+=m.x*.13f;pitch=Mathf.Clamp(pitch-m.y*.13f,-85,85);
   var input=Direction(kb);
   if(fly){
    eye.transform.position+=Time.deltaTime*(kb.leftShiftKey.isPressed?42:12)*(eye.transform.rotation*P(input.x,0,input.y)+Vector3.up*((kb.spaceKey.isPressed?1:0)-(kb.leftCtrlKey.isPressed?1:0)));
   }else{
    Manual(input,Mathf.Min(.08f,Time.deltaTime));
    if(kb.eKey.wasPressedThisFrame)Portal();
    if(kb.qKey.wasPressedThisFrame){if(leg>=8)ReturnFromSide();else TakeSide();}
    if(leg==4&&AtEnd())Portal();
    if(leg==6&&AtEnd()&&tide==3)Portal();
    if(leg==6&&Near(legs[6].A,2)&&kb.gKey.wasPressedThisFrame)Water(Mathf.Min(tide+1,3));
    if(step<legs[leg].path.Length-1&&Near(legs[leg].path[step],leg==6?.47f:1.32f))step++;
   }
  }
  Pose();
 }
 Font hudFont;
 void OnGUI(){
  if(hide||recording||verify)return;
  if(!hudFont)hudFont=Font.CreateDynamicFontFromOSFont(new string[]{"PingFang SC","Hiragino Sans GB","Arial Unicode MS","Arial"},22);
  GUI.color=Color.white;
  float scale=Mathf.Clamp(Screen.width/1560f,1,2.5f);
  GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
  float sw=Screen.width/scale,sh=Screen.height/scale;
  var label=new GUIStyle(GUI.skin.label){fontSize=16,font=hudFont};label.normal.textColor=Color.white;
  var small=new GUIStyle(label){fontSize=14};
  var hint=new GUIStyle(label){alignment=TextAnchor.MiddleCenter};
  if(!capturing){GUI.Box(new Rect(sw/2-146,sh/2-26,292,52),"");GUI.Label(new Rect(sw/2-146,sh/2-26,292,52),"单击窗口继续",hint);return;}
  GUI.Box(new Rect(16,16,410,93),"");
  string mode=auto?"导览中  P 接手":view>=0?"机位 "+(view+1):fly?"飞行":legs[leg].key;
  GUI.Label(new Rect(29,23,380,25),"AFTER THE TIDE    /    "+mode+"     T"+tide+"    "+water[tide]+" m",label);
  GUI.Label(new Rect(29,50,380,23),"WASD 移动    E 通过    Q 支路    T 潮位    B 断桥",small);
  GUI.Label(new Rect(29,73,390,23),"P 导览   F 飞行   1–8 机位   0 返回   R 重来   H 隐藏",small);
  if(view>=0||fly||auto)return;
  string action=leg==6&&Near(legs[6].A,2)&&tide<3?"G　降低海面，直到街道露出":AtEnd()?"E　进入下一段":Side()==-2?"先从另一侧开启捷径":Side()>=8?"Q   "+legs[Side()].key:leg>=8?"Q　回到入口":"";
  if(!solved)action="B　恢复桥面和通路";
  if(Time.unscaledTime<noticeUntil)action=notice;
  if(action!=""){var rect=new Rect(sw/2-155,sh-74,310,38);GUI.Box(rect,"");GUI.Label(rect,action,hint);}
  Vector3 target=legs[leg].path[step];var pt=eye.WorldToScreenPoint(target+.35f*Vector3.up);
  if(pt.z>.1f&&pt.y>0)GUI.Box(new Rect(pt.x/scale-24,sh-pt.y/scale-12,48,24),Mathf.CeilToInt(Vector3.Distance(target,motor.FeetPosition))+" m");
 }

 System.Collections.IEnumerator Record(){
  yield return null;
  var wait=new WaitForEndOfFrame();
  var rt=new RenderTexture(960,540,24,RenderTextureFormat.ARGB32);
  rt.Create();eye.enabled=false;eye.targetTexture=rt;eye.aspect=16f/9f;
  var buffer=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
  void Save(string id){
   eye.Render();var old=RenderTexture.active;RenderTexture.active=rt;
   buffer.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);buffer.Apply();RenderTexture.active=old;
   File.WriteAllBytes(Path.Combine(dest,id+".jpg"),buffer.EncodeToJPG(87));
  }
  for(int v=0;v<8;v++)for(int t=0;t<4;t++){
   Solve(false);view=v;Water(t);Pose();yield return wait;Save("V0"+(v+1)+"_T"+t);
  }
  Solve(true);Water(0);Enter(0);view=-1;
  int roll=1;
  var record=new List<string>{"clip,frame,leg,tide,x,y,z,grounded"};
  while(!finished){
   int stride=leg==6?4:20;
   for(int i=0;i<stride&&!finished;i++){
    if(leg==5&&step==4&&Near(legs[5].B,.24f)){
     if(!Portal()){failed++;finished=true;break;}
     view=6;Pose();yield return wait;Save("A"+frames++.ToString("D4"));
     roll=2;frames=0;
     for(int j=1;j<4;j++){
      Water(j);view=6;Pose();yield return wait;for(int hold=0;hold<18;hold++)Save("B"+frames++.ToString("D4"));
     }
     view=-1;
    }
    Follow();
   }
   var feet=motor.FeetPosition;
   record.Add(FormattableString.Invariant($"{roll},{frames},{leg},{tide},{feet.x:F3},{feet.y:F3},{feet.z:F3},{motor.IsGrounded}"));
   Pose();yield return wait;Save((roll==1?"A":"B")+frames++.ToString("D4"));
  }
  if(roll==2&&failed==0)for(int hold=0;hold<24;hold++)Save("B"+frames++.ToString("D4"));
  File.WriteAllLines(Path.Combine(dest,"Motion.csv"),record);
  Debug.Log("ATT_CAPTURE done "+failed+" seconds "+elapsed);
  Application.Quit(failed);
 }
}
}
