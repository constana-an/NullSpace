using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;

// P2J: one die-cut side elevation, instanced on the transported shell and the occupied interior.
// Render-only. The under-window glass follows the original collision plane. No forced gaze.
public static class ModelCityR09ThumbCut {
  const string D="Assets/ModelCityQ09/";
  const int Isolated=26;
  static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
  static Material A(string pat)=>AssetDatabase.LoadAssetAtPath<Material>(D+"R09 gallery "+pat+".mat");
  static Color H(string s){ ColorUtility.TryParseHtmlString("#"+s,out var c);return c; }
  static Material M(string n,string color,float metal=0,float gloss=.22f,float bounce=.15f){
    var m=new Material(Shader.Find("Standard")){color=H(color)};m.SetFloat("_Glossiness",gloss);m.SetFloat("_Metallic",metal);
    if(bounce>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(color)*bounce);}
    AssetDatabase.CreateAsset(m,D+"P2J "+n+".mat");return m;
  }
  static Transform N(string name,Transform parent,Vector3 pos){
    var g=new GameObject(name).transform;g.SetParent(parent,false);g.localPosition=pos;g.gameObject.layer=parent.gameObject.layer;return g;
  }
  static Transform Box(string n,Transform p,Vector3 pos,Vector3 dim,Material m){
    var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;g.layer=p.gameObject.layer;g.transform.SetParent(p,false);g.transform.localPosition=pos;g.transform.localScale=dim;
    UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());g.GetComponent<MeshRenderer>().sharedMaterial=m;return g.transform;
  }
  sealed class Geo {
    readonly List<Vector3> p=new(); readonly List<Vector2> uv=new(); readonly List<int>[] ix;
    public Geo(int mats){ix=Enumerable.Range(0,mats).Select(_=>new List<int>()).ToArray();}
    public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int k,bool two=true){
       int i=p.Count;p.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});ix[k].AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
       if(two)Q(d,c,b,a,k,false);
    }
    public void Tube(IList<Vector3> path,float rad,int mat){
       for(int i=0;i<path.Count-1;i++){
         Vector3 axis=(path[i+1]-path[i]).normalized;
         Vector3 a=Vector3.Cross(axis,Vector3.forward).normalized;
         if(a.sqrMagnitude<.01f)a=Vector3.right;
         Vector3 b=Vector3.Cross(axis,a);
         for(int j=0;j<10;j++){
           Vector3 v(float u)=>rad*(a*Mathf.Cos(u)+b*Mathf.Sin(u)); float t=j*2*Mathf.PI/10,e=(j+1)*2*Mathf.PI/10;
           Q(path[i]+v(t),path[i+1]+v(t),path[i+1]+v(e),path[i]+v(e),mat);
         }
       }
    }
    public Mesh Save(string n){
       var m=new Mesh{name=n};m.SetVertices(p);m.SetUVs(0,uv);m.subMeshCount=ix.Length;for(int j=0;j<ix.Length;j++)m.SetTriangles(ix[j],j);
       m.RecalculateNormals();m.RecalculateBounds();AssetDatabase.CreateAsset(m,D+"P2J "+n+".asset");return m;
    }
  }
  static Transform Instance(string n,Transform p,Mesh mesh,Material[] mats,Vector3 at,Vector3 size,float yaw=0){
    var g=N(n,p,at);g.localRotation=Quaternion.Euler(0,yaw,0);g.localScale=size;
    g.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;g.gameObject.AddComponent<MeshRenderer>().sharedMaterials=mats;
    return g;
  }
  static float Lip(float t) {
    float x=(t-.53f)/.423f;
    if(Mathf.Abs(x)>=1)return 1;
    return 1-.77f*Mathf.Sqrt(Mathf.Max(0,1-x*x));
  }
  static Mesh Cut(){
    // The exposed cut edge actually has five distinct thicknesses, not a decal on a rectangular wall.
    var g=new Geo(4);var z=new[]{-.5f,-.39f,-.18f,.10f,.38f,.50f};var layer=new[]{1,2,1,3,1};
    var ts=Enumerable.Range(0,89).Select(k=>k/88f).Concat(new[]{.107f,.953f}).Distinct().OrderBy(k=>k).ToArray();
    for(int k=0;k<ts.Length-1;k++){
      float x=ts[k],y=ts[k+1],a=Lip(x),b=Lip(y);
      g.Q(V(x,0,z[0]),V(y,0,z[0]),V(y,b,z[0]),V(x,a,z[0]),0);
      g.Q(V(x,a,z[5]),V(y,b,z[5]),V(y,0,z[5]),V(x,0,z[5]),0);
      for(int j=0;j<5;j++)g.Q(V(x,a,z[j]),V(y,b,z[j]),V(y,b,z[j+1]),V(x,a,z[j+1]),layer[j]);
      // Paper facing is recessed below the cut, revealing a thin warm skin along the scoop.
      g.Q(V(x,a-.025f,z[0]-.002f),V(y,b-.025f,z[0]-.002f),V(y,b,z[0]-.002f),V(x,a,z[0]-.002f),1);
    }
    return g.Save("common scalloped wall - five exposed plies");
  }
  static Mesh Clip(){
    var g=new Geo(3);
    // Cross-section of a bent spring-steel clip, running along the real rim of card.
    var p=new[]{new Vector2(-.24f,.12f),new Vector2(-.205f,.20f),new Vector2(-.30f,.58f),new Vector2(-.24f,.73f),new Vector2(.18f,.73f),new Vector2(.27f,.58f),new Vector2(.18f,.18f),new Vector2(.23f,.12f)};
    for(int j=0;j<p.Length-1;j++){var a=p[j];var b=p[j+1];g.Q(V(-.55f,a.y,a.x),V(.55f,a.y,a.x),V(.55f,b.y,b.x),V(-.55f,b.y,b.x),j==0||j==6?1:0);}
    foreach(float s in new[]{-1f,1f}){
       var path=new List<Vector3>();Vector3 L(float x,float y)=>V(x,y,s*(.234f+.17f*y));
       path.Add(L(-.47f,.17f));path.Add(L(-.38f,.17f));path.Add(L(-.31f,.26f));path.Add(L(-.12f,1.15f));
       for(int j=0;j<=20;j++){float a=Mathf.PI-Mathf.PI*j/20;path.Add(L(.18f*Mathf.Cos(a),1.48f+.20f*Mathf.Sin(a)));}
       path.Add(L(.12f,1.15f));path.Add(L(.31f,.26f));path.Add(L(.38f,.17f));path.Add(L(.47f,.17f));g.Tube(path,.031f,1);
    }
    g.Q(V(-.38f,.62f,-.302f),V(-.20f,.62f,-.302f),V(-.20f,.48f,-.280f),V(-.38f,.48f,-.280f),2);
    return g.Save("one black spring clip with folded jaw and twin wire bails");
  }
  static Transform Find(Transform t,string n)=>t.GetComponentsInChildren<Transform>(true).First(x=>x.name==n);
  static void Hide(Transform t,string n){Find(t,n).GetComponent<MeshRenderer>().enabled=false;}
  static string Seal(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.enabled}|{c.gameObject.activeInHierarchy}|{c.transform.localScale:F5}|{c.bounds.min:F5}|{c.bounds.max:F5}");
  static void FinishDoor(ModelCityQ056 l){
    var cargo=l.cargo;var data=Find(cargo.transform,"P2J / the binding of R09");
    var interior=Find(data,"Card at walking scale");
    // Remove the long, bright glass-edge line; discrete glazing cleats and subtle reflections still explain the wall.
    Hide(interior,"Quiet safety-glass top edge along recessed card");
    var iron=A("dark anodised feed slot darker than the face");
    foreach(float x in new[]{153.06f,155.16f,157.43f,159.64f}){
      float height=6.35f+2.55f*Lip((x-151.90f)/8.12f);
      Box("Shallow bronze cleat let into the plywood cut",interior,V(x,height+.008f,61.32f),V(.106f,.05f,.23f),iron);
    }
    var d=Find(l.exhibit.transform,"Pair from R09 to the assembly exhibit");
    var src=Find(d,"Physical door face allows explicit interaction; no invisible teleport strip");
    var paint=src.GetComponent<MeshRenderer>().sharedMaterial;src.GetComponent<MeshRenderer>().enabled=false;
    Hide(interior,"Vertical inset in original red exit leaf");Hide(interior,"Single folded brass pull catches light");
    var back=A("warm painted hardboard in the enclosed side");
    var cream=A("paper lamina carries into the full standing threshold");
    var folded=M("warm returning face of red card","b65f45",0,.20f,.19f);
    // The red threshold is now a folded index leaf, not a household door with a bar handle.
    // The reverse face can be seen at its dog-ear; two compressed paper layers catch light around the actual cut.
    Box("Shaded substrate behind the turned corner",d,V(0,1.11f,.035f),V(1.37f,2.22f,.10f),back);
    var mesh=new Geo(4);
    Vector3 P(float x,float y,float z=-.078f)=>V(x,y,z);
    mesh.Q(P(-.683f,.012f),P(.682f,.012f),P(.682f,1.794f),P(-.683f,1.794f),0);
    mesh.Q(P(-.683f,1.794f),P(.682f,1.794f),P(.316f,2.209f),P(-.683f,2.209f),0);
    mesh.Q(P(.682f,1.794f),P(.316f,2.209f),P(.292f,2.199f,-.14f),P(.659f,1.784f,-.14f),1);
    mesh.Q(P(.659f,1.784f,-.14f),P(.292f,2.199f,-.14f),P(.267f,1.807f,-.16f),P(.27f,1.786f,-.16f),2);
    mesh.Q(P(-.683f,2.209f),P(.316f,2.209f),P(.316f,2.209f,.015f),P(-.683f,2.209f,.015f),1);
    mesh.Q(P(.682f,.012f),P(.682f,1.794f),P(.682f,1.794f,.015f),P(.682f,.012f,.015f),1);
    float cx=-.424f,cy=1.10f;
    for(int i=0;i<40;i++){
      float a=i*Mathf.PI/20,b=(i+1)*Mathf.PI/20;
      Vector3 O(float rad,float t,float depth)=>P(cx+rad*Mathf.Cos(t),cy+rad*Mathf.Sin(t),depth);
      mesh.Q(O(.083f,a,-.082f),O(.083f,b,-.082f),O(.063f,b,-.090f),O(.063f,a,-.090f),1);
      mesh.Q(O(.063f,a,-.090f),O(.063f,b,-.090f),O(.056f,b,-.087f),O(.056f,a,-.087f),3);
      mesh.Q(O(.056f,a,-.087f),O(.056f,b,-.087f),P(cx,cy,-.087f),P(cx,cy,-.087f),3);
    }
    Instance("Turned index card with real diagonal cut and pressed finger eye",d,mesh.Save("turned red index leaf at the next room"),new[]{paint,cream,folded,iron},Vector3.zero,Vector3.one);
    // Keep the door and action marker itself, all floor and barrier colliders and its active state.
    if(!src.GetComponent<BoxCollider>() || d.GetComponentsInChildren<Collider>(true).Length!=4)throw new Exception("Q10 transition door physics changed");
    PlayerSettings.bundleVersion="0.46.0";
  }
  public static void FinishExisting(){
    try{var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
      var l=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
      FinishDoor(l);EditorSceneManager.MarkSceneDirty(s);if(!EditorSceneManager.SaveScene(s))throw new Exception("Save failed");
      AssetDatabase.SaveAssets();EditorApplication.Exit(0);
    }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(78);}
  }
  public static void Prepare(){
   string root=Directory.GetParent(Application.dataPath).FullName;
   try{
    var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
    var l=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityQ056>(true)).Single();var cargo=l.cargo;
    var p2i=Find(cargo.transform,"P2I / one recognisable room at every scale");
    Physics.SyncTransforms();var old=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Select(Seal).ToArray();
    var rootArt=N("P2J / the binding of R09",cargo.transform,Vector3.zero);
    var outside=N("Workshop glimpsed through the actual cut",rootArt,Vector3.zero);outside.gameObject.layer=Isolated;
    var inside=N("Card at walking scale",rootArt,Vector3.zero);
    var ivory=A("paper lamina carries into the full standing threshold");var oak=A("exposed ash fibres at the bevel");
    var ash=A("condensed oak below tabletop");var pale=A("warm stone paper section to the eye");
    var ink=M("dark spring steel","263c3d",.28f,.35f);var silver=M("brushed warm silver","d1ccb7",.48f,.35f,.25f);
    var vermilion=M("small vermilion mark","b05238");var oil=M("blue bookbinders cloth","365b64",0,.23f,.15f);
    var light=M("sunlit paper inside the knife cut","dec99a",0,.21f,.24f);
    var wall=M("quiet plaster beyond workbench","c7bca0",0,.16f,.31f);
    var far=M("far clerestory shadow","8f9d95",0,.19f,.21f);
    var sun=M("pale glazing","f0dcb1",0,.18f,.72f);
    var cut=Cut();var clip=Clip();var edge=new[]{oil,light,ash,ivory};var metal=new[]{ink,silver,vermilion};
    // +X in the room is into the specimen; +Z is the visible scalloped side on the player's left.
    Hide(cargo.transform,"L2 matching right side");Hide(cargo.transform,"L2 fixed right ceiling lip");
    foreach(string n in new[]{"Right clerestory has an actual inside rail with a long visible underside","A distant return wing gives the backlight depth on turning","Finish pale paper floor held by a warm edge, not upper decorative tape","Wider rolling sky break at the exit instead of a solid ceiling","Deep empty space stays above native player eye height"})Hide(p2i,n);
    var little=cargo.shell.GetComponentsInChildren<MeshRenderer>(true).First(r=>r.name=="One actual shell side"&&r.transform.localPosition.x<0);little.enabled=false;
    Instance("Die cut at the left long side of the only model",cargo.shell,cut,edge,V(-.44f,-.31f,-.39f),V(.86f,.68f,.12f),-90);
    Instance("Full-sized relief cut in the left hand card",inside,cut,edge,V(151.90f,6.35f,61.32f),V(8.12f,2.55f,.24f));
    // The same small prop sits toward the far corner of both shells, not on the player's route.
    Instance("Actual folded jaw on the traveling model",cargo.shell,clip,metal,V(-.44f,.078f,.336f),Vector3.one*.21f,-90);
    Instance("Wire clip that holds the far leaf of this room",inside,clip,metal,V(158.82f,7.58f,61.33f),Vector3.one);
    // Preserve the protective glass implied by the solid wall and signal it with its slight edge.
    Box("Quiet safety-glass top edge along recessed card",inside,V(156.05f,7.47f,61.36f),V(6.46f,.018f,.035f),silver);
    // OUTSIDE: deep real workbench with a curled sheet. The far sash does not move when the player moves.
    Box("Mat extends beyond the edge of the scallop",outside,V(156.50f,6.18f,64.15f),V(13.8f,.30f,6.7f),ash);
    Box("Warm laid sheet on the actual bench",outside,V(156.45f,6.35f,64.35f),V(11.4f,.035f,4.17f),ivory).localRotation=Quaternion.Euler(0,8,0);
    var roll=new Geo(3);
    for(int k=0;k<51;k++){float a=-1.38f+4.16f*k/51f,b=-1.38f+4.16f*(k+1)/51f;
     Vector3 P(float x,float t,float r)=>V(x,.65f+r*Mathf.Sin(t),.32f+r*Mathf.Cos(t));
     roll.Q(P(-2.32f,a,.62f),P(2.32f,a,.62f),P(2.32f,b,.62f),P(-2.32f,b,.62f),0);
     roll.Q(P(-2.32f,a,.59f),P(2.32f,a,.59f),P(2.32f,b,.59f),P(-2.32f,b,.59f),1);
     foreach(float x in new[]{-2.32f,2.32f})roll.Q(P(x,a,.62f),P(x,b,.62f),P(x,b,.59f),P(x,a,.59f),2);
    }
    Instance("The blueprint curling away from a drawn line",outside,roll.Save("rolled tracing vellum with a visible inner face"),new[]{light,pale,ash},V(155.48f,6.33f,64.41f),Vector3.one,-40);
    for(int j=0;j<2;j++){var b=Box("Graphite construction lines on the sheet",outside,V(155.5f+j*.26f,6.376f,64.1f),V(.018f,.008f,3.25f),oil);b.localRotation=Quaternion.Euler(0,8,0);}
    Box("The room beyond the desk, at a third depth",outside,V(157.1f,8.9f,69.4f),V(18,7,.36f),wall);
    Box("Broad opaline workshop daylight",outside,V(156.45f,9.9f,69.11f),V(11.06f,3.56f,.18f),sun);
    Box("Far wall side return",outside,V(163.1f,8.67f,65.88f),V(.32f,6.43f,7.66f),far);
    Box("Deep sill projects at the far edge of the light",outside,V(156.45f,8.05f,68.78f),V(11.52f,.21f,.87f),pale);
    foreach(float x in new[]{151.04f,154.05f,159.14f,161.86f})Box("Workshop sash fixed to distant wall",outside,V(x,9.9f,68.99f),V(.11f,3.64f,.24f),ash);
    Box("Upper sash crossing the tall glazed panes",outside,V(156.46f,10.73f,68.99f),V(10.92f,.09f,.24f),ash);
    // Finish the end as a recessed doorway rather than a red proxy suspended in the sky.
    var door=Find(l.exhibit.transform,"Pair from R09 to the assembly exhibit");
    var redFace=Find(door,"Physical door face allows explicit interaction; no invisible teleport strip");
    var redM=M("worn oxide lacquer on the exit","974b39",0,.29f,.15f);redFace.GetComponent<MeshRenderer>().sharedMaterial=redM;
    Box("Left deep case in the blind end",inside,V(160.13f,7.71f,60.86f),V(.43f,2.73f,1.02f),pale);
    Box("Right deep case in the blind end",inside,V(160.13f,7.71f,58.25f),V(.43f,2.73f,.99f),pale);
    Box("Continuous wall above the exit, carried down both sides",inside,V(160.13f,9.23f,59.56f),V(.43f,1.06f,3.58f),pale);
    Box("Closely fitted warm shadow at top of the inset",inside,V(159.84f,8.74f,59.56f),V(.18f,.09f,1.63f),ash);
    Box("Single vertical seam in the outer end sheet",inside,V(159.907f,7.75f,60.82f),V(.012f,2.65f,.018f),oak);
    Box("Vertical inset in original red exit leaf",inside,V(159.956f,7.47f,59.98f),V(.019f,.32f,.076f),ink);
    Box("Single folded brass pull catches light",inside,V(159.92f,7.47f,59.98f),V(.065f,.235f,.037f),silver);
    // The previously opaque transport stop remains a solid, state-controlled gate, but now frames the
    // actual exit through a wire-glass panel before it releases. Its geometry follows the original gate.
    var gate=cargo.gateCap;gate.GetComponent<MeshRenderer>().enabled=false;
    
    var trans=new Material(Shader.Find("Standard"));trans.name="P2J protective window";
    trans.SetFloat("_Mode",3);trans.SetInt("_SrcBlend",1);trans.SetInt("_DstBlend",10);
    trans.SetInt("_ZWrite",0);trans.EnableKeyword("_ALPHAPREMULTIPLY_ON");trans.renderQueue=3000;
    trans.color=new Color(.52f,.60f,.60f,.06f);trans.SetFloat("_Glossiness",.10f);AssetDatabase.CreateAsset(trans,D+"P2J protective window.mat");
    Box("The transparent safety pane sits on the existing solid gate",gate,Vector3.zero,V(.34f,.94f,.97f),trans);
    Box("The safety pane has grounded feet",gate,V(0,-.446f,0),V(.80f,.108f,1),oil);
    Box("The cap of the closed glazed transport stop",gate,V(0,.48f,0),V(.8f,.038f,1),oak);
    foreach(float z in new[]{-.48f,.48f})Box("Stiles of retaining gate with clear view to real red door",gate,V(0,0,z),V(.83f,.98f,.037f),oil);
    Box("The stop has a single waist rail, not a second door",gate,V(0,-.04f,0),V(.74f,.044f,1),oak);
    // Turn the side door into a fitted pocket return rather than a competing red exit.
    Find(cargo.transform,"Short return panel beyond the R09 after-section").GetComponent<MeshRenderer>().sharedMaterial=oil;
    Box("Oxide strip on secondary service door",inside,V(158.82f,7.48f,58.112f),V(.078f,1.82f,.016f),redM);
    // The free end of the pencil repeats the blue of the canyon. A full six-sided wood/graphite
    // profile and worn gold ferrule remain legible from the centre as well as when approaching the sill.
    var blue=M("worn drafting pencil blue","315c77",0,.28f,.27f);
    var wood=M("sharpened pencil cedar","cb9a67",0,.18f,.21f);var pb=M("graphite at the end of the line","343e42",.12f,.22f,.13f);
    var brass=M("rolled pencil brass","a88c54",.30f,.32f,.17f);var eraser=M("old pink rubber","bd7465",0,.15f);
    var penc=new Geo(5);
    var sections=new[]{(-3.70f,.002f,2),(-3.43f,.078f,2),(-2.68f,.245f,1),(2.40f,.245f,0),(2.49f,.255f,3),(2.53f,.25f,3),(2.62f,.255f,3),(2.90f,.255f,3),(2.94f,.232f,3),(3.31f,.230f,4),(3.38f,.196f,4),(3.38f,.002f,4)};
    for(int j=1;j<sections.Length;j++){var a=sections[j-1];var b=sections[j];for(int h=0;h<6;h++){
      Vector3 P(float x,float r,int side)=>V(x,r*Mathf.Cos((side+.5f)*Mathf.PI/3),r*Mathf.Sin((side+.5f)*Mathf.PI/3));
      penc.Q(P(a.Item1,a.Item2,h),P(b.Item1,b.Item2,h),P(b.Item1,b.Item2,h+1),P(a.Item1,a.Item2,h+1),b.Item3);
    }}
    Instance("Blue drafting pencil resting on the rolled plan",outside,penc.Save("a spent hexagonal pencil not a round beam"),new[]{blue,wood,pb,brass,eraser},V(158.33f,6.58f,63.33f),Vector3.one,-29);
    // The end of the working space is not a dark billboard. A second sash faces east and sees
    // the sunlit plaster outside, behind the clip/wire silhouette.
    Hide(outside,"Far wall side return");
    Box("Far desk returns below the actual east glazing",outside,V(165.55f,6.25f,65.55f),V(.75f,2.55f,9.72f),pale);
    Box("East clerestory diffuses the rim behind the clip",outside,V(166.25f,9.27f,65.12f),V(.12f,4.20f,9.9f),sun);
    foreach(float z in new[]{61.13f,66.35f,69.46f})Box("Depth between east sash and ground glass",outside,V(165.54f,9.30f,z),V(.32f,4.34f,.11f),ash);
    Box("East sash lintel",outside,V(165.51f,11.35f,65.25f),V(.55f,.15f,9.29f),oak);
    // Back the scalloped window with protective glass, so its unchanged physical boundary is legible.
    Box("Continuous clear glazing over the low scallop",inside,V(156.02f,7.69f,61.355f),V(7.78f,2.53f,.024f),trans);
    // The inherited slab drooped over the view without a terminating wall. Seat a half-roof
    // on the intact long wall, leaving the cutaway side genuinely open toward the high window.
    Hide(p2i,"Warm endgrain of tall raised ceiling follows surviving model lamination");
    Box("One timber plate is supported by the entire intact side wall",inside,V(156.03f,9.42f,58.53f),V(8.17f,.20f,1.82f),oak).localRotation=Quaternion.Euler(7,0,0);
    Box("Ivory lower face of the card hood and its far return",inside,V(156.03f,9.285f,58.53f),V(8.17f,.046f,1.82f),light).localRotation=Quaternion.Euler(7,0,0);
    // Replace featureless strip lighting with plausible daylight through the desk windows.
    var lit=N("Warm bounce into the leaf and far door",inside,V(156.45f,9.08f,61.12f));lit.rotation=Quaternion.LookRotation(V(159.97f,7.32f,59.59f)-lit.position);
    var lum=lit.gameObject.AddComponent<Light>();lum.type=LightType.Spot;lum.color=H("ffddac");lum.intensity=1.45f;lum.range=7.4f;lum.spotAngle=73;lum.innerSpotAngle=40;lum.cullingMask=~(1<<29);
    // Right wall stays closed; a timber skirting and a quiet paper facing take harsh blue out of the return.
    Find(cargo.transform,"L2 matching left side").GetComponent<MeshRenderer>().sharedMaterial=A("warm painted hardboard in the enclosed side");
    var low=Box("Faceted underside of the intact right wall",inside,V(156.17f,8.96f,58.17f),V(7.62f,.18f,.66f),oak);
    low.localRotation=Quaternion.Euler(8,0,0);
    FinishDoor(l);
    Physics.SyncTransforms();var after=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Select(Seal).ToArray();
    if(!old.SequenceEqual(after))throw new Exception("Physics diverged");
    if(!Find(cargo.shell,"Die cut at the left long side of the only model").GetComponent<MeshFilter>().sharedMesh.Equals(Find(inside,"Full-sized relief cut in the left hand card").GetComponent<MeshFilter>().sharedMesh))throw new Exception("Not a shared section mesh");
    EditorSceneManager.MarkSceneDirty(s);if(!EditorSceneManager.SaveScene(s))throw new Exception("Scene save failed");
    File.WriteAllText(Path.Combine(root,"qa/p2j-seal.txt"),$"{old.Length} collider identities, active states and bounds unchanged. Same mesh for both wall sections and both spring clips. Only the loose desk and distant light are on interior-only layer {Isolated}.\n");
    AssetDatabase.SaveAssets();EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(root,"qa/p2j-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(78);}
  }
}
