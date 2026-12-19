using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class ModelCityWorkOfMaking
{
 const string A="Assets/ModelCityQ056/P3M ";
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
 static void Need(bool f,string n){if(!f)throw new Exception(n);}
 static Color H(string h){ColorUtility.TryParseHtmlString("#"+h,out var c);return c;}
 class Geo
 {
    readonly List<Vector3> v=new();
    readonly List<Vector2> uv=new();
    readonly List<int>[] ix=Enumerable.Range(0,10).Select(_=>new List<int>()).ToArray();
    public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int k,Vector3 direct,bool norm=false)
    {
       var p=new[]{a,b,c,d};int j=v.Count;v.AddRange(p);
       uv.AddRange(norm?new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1)}:
          p.Select(w=>new Vector2((Mathf.Abs(direct.x)>.6f?w.z:w.x)*.31f,(Mathf.Abs(direct.y)>.6f?w.z:w.y)*.49f)));
       if(Vector3.Dot(Vector3.Cross(b-a,c-a),direct)>0)ix[k].AddRange(new[]{j,j+1,j+2,j,j+2,j+3});
       else ix[k].AddRange(new[]{j,j+2,j+1,j,j+3,j+2});
    }
    public void Box(Vector3 a,Vector3 b,int m,int e=-1,int top=-1)
    {
       if(e<0)e=m;if(top<0)top=e;
       Vector3 o=V(a.x,a.y,a.z),p=V(b.x,a.y,a.z),q=V(a.x,b.y,a.z),r=V(b.x,b.y,a.z);
       Vector3 s=V(a.x,a.y,b.z),t=V(b.x,a.y,b.z),w=V(a.x,b.y,b.z),x=V(b.x,b.y,b.z);
       Q(o,p,r,q,m,Vector3.back);Q(s,t,x,w,m,Vector3.forward);
       Q(o,s,w,q,e,Vector3.left);Q(p,t,x,r,e,Vector3.right);
       Q(q,r,x,w,top,Vector3.up);Q(o,p,t,s,e,Vector3.down);
    }
    public Mesh Save(string n)
    {
       var m=new Mesh{name=n};m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=ix.Length;
       for(int i=0;i<ix.Length;i++)m.SetTriangles(ix[i],i);
       m.RecalculateNormals();m.RecalculateBounds();AssetDatabase.CreateAsset(m,A+n+".asset");return m;
    }
 }
 static Texture2D Grain()
 {
    var t=new Texture2D(704,512,TextureFormat.RGB24,true,false){name="oiled wood pores and burnished hand wear",filterMode=FilterMode.Trilinear,anisoLevel=8};
    var p=new Color[t.width*t.height];
    for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
       float x=i/(float)(t.width-1),z=j/(float)(t.height-1);
       float fold=Mathf.PerlinNoise(x*6.2f,z*7.1f),tube=Mathf.PerlinNoise(x*87.3f+fold*.53f,z*7.2f);
       float a=.78f+.12f*fold+.09f*tube+.067f*Mathf.PerlinNoise(x*92.25f,z*143.67f);
       p[j*t.width+i]=new Color(a,a,a);
    }
    t.SetPixels(p);t.Apply(true);AssetDatabase.CreateAsset(t,A+"true grain.asset");return t;
 }
 static Material Mat(string n,string h,Texture2D t,float glow=.036f,float shine=.19f)
 {
    var m=new Material(Shader.Find("Standard")){name=n,color=H(h),mainTexture=t};
    m.SetFloat("_Glossiness",shine);
    if(glow>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(h)*glow);}
    AssetDatabase.CreateAsset(m,A+n+".mat");return m;
 }
 static Transform Root(string n,int layer,Transform p)
 {
    var t=new GameObject(n){layer=layer}.transform;t.SetParent(p,true);t.position=Vector3.zero;return t;
 }
 static MeshRenderer Add(string n,Transform p,Mesh mesh,Material[] m,Vector3 pos,float rot=0,bool local=false,float scale=1,bool shadow=false)
 {
    var g=new GameObject(n){layer=p.gameObject.layer};
    g.transform.SetParent(p,!local);
    if(local){g.transform.localPosition=pos;g.transform.localRotation=Quaternion.Euler(0,rot,0);g.transform.localScale=Vector3.one*scale;}
    else{g.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,rot,0));g.transform.localScale*=scale;}
    g.AddComponent<MeshFilter>().sharedMesh=mesh;
    var r=g.AddComponent<MeshRenderer>();r.sharedMaterials=m;r.shadowCastingMode=shadow?ShadowCastingMode.TwoSided:ShadowCastingMode.Off;r.receiveShadows=true;return r;
 }
 static Mesh Drawer(Bounds top)
 {
    var g=new Geo();
    // The drawer spans a physical four-legged bench. Its lip never rises above the old top,
    // so neither the miniature, the actual slot interact nor the moving beam is hidden.
    float x0=top.min.x,x1=top.max.x,za=top.min.z,zb=top.max.z;
    g.Box(V(x0+.029f,4.628f,za+.082f),V(x1-.13f,4.700f,zb-.086f),6,2,4);
    g.Box(V(x0+.455f,4.691f,za+.08f),V(x0+.535f,5.036f,zb-.083f),5,7,4);
    foreach(float z in new[]{za+.075f,za+.666f,zb-.091f})
    {
       g.Box(V(x0+.02f,4.668f,z),V(x0+.52f,5.063f,z+.088f),1,2,6);
       g.Box(V(x0+.009f,4.684f,z-.008f),V(x0+.03f,5.063f,z+.09f),4,2,2);
    }
    g.Box(V(x0-.007f,5.003f,za+.064f),V(x0+.408f,5.064f,zb-.065f),0,4,4);
    // Paper rests in the open compartments; it is not an interactable menu prop.
    for(int i=0;i<5;i++)
    {
       var z=za+.137f+i*.055f;
       g.Box(V(x0+.071f+i*.007f,4.704f+i*.021f,z),V(x0+.387f,4.722f+i*.021f,z+.352f-i*.037f),i%2==0?2:4,1,2);
    }
    g.Box(V(x0+.091f,4.695f,za+.829f),V(x0+.432f,4.762f,zb-.174f),7,4,1);
    g.Box(V(x0+.064f,4.772f,za+.845f),V(x0+.353f,4.807f,zb-.19f),1,3,4);
    g.Box(V(x0+.02f,4.655f,zb-.198f),V(x0+.415f,4.711f,zb-.167f),8,5,2);
    return g.Save("real compartments under the actual model table's unchanged top");
 }
 static Mesh JointBoard(Bounds wall)
 {
    var g=new Geo();float x=wall.max.x,depth=x+.183f;
    // The file case follows an already solid side, well back from the Q07 route. Only three
    // asymmetric bays with a visible backing: no fake doors or extra interaction signs.
    float[][] bay={new[]{66.07f,68.41f,5.025f,6.062f},new[]{68.57f,71.82f,4.85f,6.286f},new[]{71.98f,74.27f,5.135f,6.04f}};
    foreach(float[] a in bay){
       float z=a[0],w=a[1],lo=a[2],hi=a[3];
       g.Box(V(x+.008f,lo,z),V(x+.044f,hi,w),5,6,4);
       g.Box(V(x+.027f,lo-.072f,z-.045f),V(depth+.076f,lo+.007f,w+.047f),2,4,2);
       g.Box(V(x+.024f,hi-.007f,z-.03f),V(depth+.017f,hi+.073f,w+.033f),6,1,4);
       g.Box(V(x+.033f,lo,z-.098f),V(depth,hi+.068f,z+.045f),7,2,4);
       g.Box(V(x+.033f,lo,w-.046f),V(depth-.023f,hi+.045f,w+.088f),7,2,4);
    }
    // Three shaped cardboard tests, irregular tops and actual space between them.
    for(int i=0;i<8;i++){
       float z=69.01f+i*.311f,h=(i%3)*.125f+.28f;
       g.Box(V(x+.071f,4.861f,z),V(x+.114f,4.861f+h,z+.104f),i%4==1?8:0,2,4);
    }
    return g.Save("asymmetric actual document stations recessed behind the real table");
 }
 static Mesh Reel(Bounds former)
 {
    var g=new Geo();
    float cx=114.72f,cy=3.47f,z0=74.685f,z1=76.247f;
    const int n=70;
    var rim=new[]{(r:1.098f,k:7),(r:.968f,k:1),(r:.92f,k:2),(r:.72f,k:7),(r:.66f,k:0),(r:.305f,k:1),(r:.247f,k:5),(r:.061f,k:8)};
    Vector3 X(int i,float r,float z)=>V(cx+Mathf.Cos(Mathf.PI*2*i/n)*r,cy+Mathf.Sin(Mathf.PI*2*i/n)*r,z);
    for(int i=0;i<n;i++){
      for(int j=0;j<rim.Length-1;j++)foreach(float z in new[]{z0,z1}){
         var outer=rim[j];var inner=rim[j+1];Vector3 normal=z==z0?Vector3.back:Vector3.forward;
         float d=j==0?0:j<3?.027f:j<6?.048f:.016f;
         float e=z==z0?z+d:z-d;
         g.Q(X(i,outer.r,e),X(i+1,outer.r,e),X(i+1,inner.r,e),X(i,inner.r,e),outer.k,normal);
      }
      var a=X(i,rim[0].r,z0);var b=X(i+1,rim[0].r,z0);
      g.Q(a,b,X(i+1,rim[0].r,z1),X(i,rim[0].r,z1),i%13<2?4:7,new Vector3(a.x-cx,a.y-cy,0));
      g.Q(X(i,.061f,z0+.013f),X(i+1,.061f,z0+.013f),V(cx,cy,z0+.013f),V(cx,cy,z0+.013f),6,Vector3.back);
    }
    g.Box(V(former.min.x+.135f,former.min.y,74.719f),V(former.max.x-.114f,2.807f,76.234f),7,5,2);
    // The thin ribbon curls out of the real housing and feeds the existing incline.  It is outside
    // the actual lane until it terminates underneath the real ramp, not a new supported surface.
    Vector3 G(float t,float w)
    {
       float x=Mathf.Lerp(cx-.47f,115.174f,t);
       float y=Mathf.Lerp(4.432f,4.183f,t)+.106f*Mathf.Sin(t*Mathf.PI);
       float z=Mathf.Lerp(74.921f,74.439f,t)+w;
       return V(x,y,z);
    }
    for(int i=0;i<32;i++){
       float a=i/32f,b=(i+1)/32f;
       g.Q(G(a,-.15f),G(b,-.15f),G(b,.15f),G(a,.15f),i%9==1?0:4,Vector3.up);
       g.Q(G(a,.15f),G(b,.15f),G(b,.15f)-V(0,.045f,0),G(a,.15f)-V(0,.045f,0),2,Vector3.forward);
       g.Q(G(a,-.15f),G(b,-.15f),G(b,-.15f)-V(0,.045f,0),G(a,-.15f)-V(0,.045f,0),6,Vector3.back);
    }
    return g.Save("solid rolled tape housing and ribbon touching the original incline");
 }
 static Mesh RulerSeating(Bounds physical)
 {
    var g=new Geo();
    const float r=.18838f;float Y(float x)=>4.2f+(x-115f)*r;
    // Sit immediately beneath the already visible checked ramp. Expose three thin brass/plaster plies.
    float a=115.025f,b=121.37f;
    foreach(float z in new[]{72.801f,74.575f}){
       float norm=z<73? -1:1;
       var nn=V(0,0,norm);
       foreach(var (y,w,m) in new[]{(-.174f,.065f,7),(-.109f,.023f,4),(-.086f,.040f,0),(-.046f,.022f,8)}){
          float q=z+norm*.012f;
          g.Q(V(a,Y(a)+y,q),V(b,Y(b)+y,q),V(b,Y(b)+y+w,q),V(a,Y(a)+y+w,q),m,nn);
       }
    }
    // Scored marking along the true side only. Fall profile and whole playable top are the old mesh.
    for(int i=0;i<14;i++){
       float x=115.29f+i*.43f,y=Y(x)-.112f;
       g.Box(V(x-.019f,y-.031f,74.601f),V(x+.018f,y+.027f,74.613f),6,3,4);
    }
    return g.Save("same old ruler visibly extruded and marked only along its fixed actual sides");
 }
 static Mesh MovingBind()
 {
    var g=new Geo();
    // Local % positions are on the sheet's actual pivot and rise with the old red line.
    // Leave the red main crease around z=-.543 and original printed floorplan untouched.
    for(int j=0;j<40;j++){
       float x=Mathf.Lerp(-2.486f,2.491f,j/40f),z=Mathf.Lerp(-2.486f,2.491f,(j+1)/40f);
       float A0(float a)=>-1.72f-.024f*Mathf.Sin(a*6.7f)-.016f*Mathf.Sin(a*15.1f);
       float f=A0(x),h=A0(z);
       foreach(float y in new[]{-.094f,.095f}){
         Vector3 d=y<0?Vector3.down:Vector3.up;
         g.Q(V(x,y,f),V(z,y,h),V(z,y,h+.052f),V(x,y,f+.052f),4,d);
         g.Q(V(x,y,f+.052f),V(z,y,h+.052f),V(z,y,h+.076f),V(x,y,f+.076f),3,d);
         g.Q(V(x,y,f+.076f),V(z,y,h+.076f),V(z,y,h+.141f),V(x,y,f+.141f),0,d);
       }
       g.Q(V(x,-.094f,f),V(z,-.094f,h),V(z,.095f,h),V(x,.095f,f),2,Vector3.back);
    }
    return g.Save("pressed edge bound to the actual animated page and the visible assembled wall");
 }
 static Mesh ClampedPress()
 {
    var g=new Geo();
    // Original carriage x143.0 is a much narrower 12 mm shell. Keep its whole visible tunnel clear.
    foreach(float x in new[]{142.571f,143.23f}){
       float u=x+(.206f);
       g.Box(V(x,7.119f,59.918f),V(u,8.286f,60.116f),7,2,4);
       g.Box(V(x+.034f,7.287f,59.893f),V(u-.028f,8.17f,59.927f),1,6,4);
       g.Box(V(x+.075f,7.46f,59.895f),V(u-.052f,7.931f,59.919f),8,2,4);
    }
    g.Box(V(142.533f,8.221f,59.625f),V(143.478f,8.378f,60.071f),6,2,1);
    g.Box(V(142.533f,8.244f,59.577f),V(143.478f,8.326f,59.647f),2,6,4);
    // Wear strip binds the front to the workbench without crossing the existing tiny carriage.
    foreach(float x in new[]{142.601f,143.301f})
       g.Box(V(x,7.139f,59.299f),V(x+.122f,7.169f,59.61f),2,7,4);
    return g.Save("accessible original scale press with solid panel and visually uninterrupted inner track");
 }
 static Mesh CopperTag()
 {
    var g=new Geo();
    const float xl=-.058f,xr=.057f;
    for(int i=0;i<30;i++){
       float a=Mathf.Lerp(xl,xr,i/30f),b=Mathf.Lerp(xl,xr,(i+1)/30f);
       float Crest(float x)=>.0405f-.0195f*Mathf.InverseLerp(.023f,xr,x)-.0031f*Mathf.Sin((x-xl)*62.1f);
       float Se(float x)=>.0159f+.040f*x+.0013f*Mathf.Sin((x-xl)*47f);
       Vector3 P(float x,float y)=>V(x,y,-.002f+.005f*Mathf.Abs(x/.058f));
       var m=Se(a);var n=Se(b);var q=Crest(a);var w=Crest(b);
       g.Q(P(a,.001f),P(b,.001f),P(b,n),P(a,m),8,Vector3.back);
       g.Q(P(a,m),P(b,n),P(b,n+.003f),P(a,m+.003f),4,Vector3.back);
       g.Q(P(a,m+.003f),P(b,n+.003f),P(b,w),P(a,q),9,Vector3.back);
       g.Q(P(a,q),P(b,w),P(b,w)+V(0,0,.004f),P(a,q)+V(0,0,.004f),2,Vector3.up);
    }
    g.Box(V(-.036f,.008f,-.007f),V(-.029f,.026f,-.001f),6,5,1);
    g.Box(V(.013f,.008f,-.007f),V(.018f,.023f,-.001f),6,5,1);
    return g.Save("one bent copper inventory leaf at the source at 12 mm and at room scale");
 }
 static Mesh SideCubby(Bounds b)
 {
    var g=new Geo();
    // Only the lower solid wall is the backing. The existing big opposite scallop still shows the
    // old pencil/workroom. No new gap, collider, platform or opening to walk through.
    float z=b.max.z+.006f, x=153.77f,w=158.38f;
    g.Box(V(x,6.811f,z),V(w,8.464f,z+.028f),5,7,1);
    g.Box(V(x-.045f,6.719f,z+.026f),V(w+.032f,6.844f,z+.203f),2,6,4);
    g.Box(V(x-.119f,8.41f,z+.026f),V(w+.127f,8.579f,z+.228f),7,2,4);
    foreach(float f in new[]{x-.105f,x+.687f,w-.044f})
      g.Box(V(f,6.817f,z+.019f),V(f+.072f,8.439f,z+.169f),7,2,4);
    g.Box(V(x+.01f,6.397f,z+.017f),V(w,6.511f,z+.067f),7,5,1);
    for(int i=0;i<4;i++){
       float t=x+.153f+i*.109f,l=7.029f+(i%3)*.259f;
       g.Box(V(t,6.839f,z+.048f),V(t+.056f,l,z+.151f),i%2==0?1:0,4,2);
    }
    return g.Save("occupied side display bay anchored into the actual full-size counterpart of the shell");
 }
 static string Sig(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.enabled}|{c.isTrigger}|{c.gameObject.layer}|{c.gameObject.activeInHierarchy}|{c.bounds.min:F6}|{c.bounds.max:F6}|{c.transform.rotation:F6}");
 static string LightSig(Light l)=>FormattableString.Invariant($"{l.GetInstanceID()}|{l.enabled}|{l.type}|{l.intensity:F6}|{l.color}|{l.shadows}|{l.transform.position:F5}|{l.transform.rotation:F6}");
 public static void Prepare()
 {
    var q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(q);
    try{
       var scene=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");var roots=scene.GetRootGameObjects();
       var e=roots.SelectMany(a=>a.GetComponentsInChildren<ModelCityQ056>(true)).Single();
       Physics.SyncTransforms();
       var phys=roots.SelectMany(a=>a.GetComponentsInChildren<Collider>(true)).Select(Sig).ToArray();
       var lights=roots.SelectMany(a=>a.GetComponentsInChildren<Light>(true)).Select(LightSig).ToArray();
       var all=roots.SelectMany(a=>a.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
       MeshRenderer Old(string n)=>all.Single(r=>r.name==n);
       var f=Grain();
       var mats=new[]{
          Mat("dust green repair pigment in an actual showcase","6b8278",f,.055f),
          Mat("earlier ochre folded paper","b59a73",f,.048f),
          Mat("uneven warm end grain","c3a484",f),Mat("thin compressed indigo join","525d56",f),
          Mat("quiet pale card in the crease","d6ba90",f,.053f),
          Mat("inside old slate workshop shadow","53605c",f,.058f),
          Mat("dark edge which makes the gap visible","4b443d",f),
          Mat("oiled wood support darkened by hand use","86725a",f),
          Mat("red copper index leaf across scales","bb754c",f,.079f,.25f),
          Mat("soft light where touching the true lamp","c5aa7e",f)};
       var n=e.northGallery;var d=e.desk;var c=e.cargo;
       var record=Root("P3M / the north gallery is a working repair bench",0,n.transform);
       var spiral=Root("P3M / the original ruler visibly unspools into the folded room",0,d.transform);
       var press=Root("P3M / press and scaled shell keep the same mark",0,c.transform);
       var room=Root("P3M / inside the carried room, the real bent metal label",0,c.transform);
       var tab=Old("Solid table top");var wall=Old("L1 west wall");
       Need(tab.GetComponent<BoxCollider>()&&wall.GetComponent<BoxCollider>()&&tab.bounds.min.x>109.68f,"not a placeholder table or side");
       var drawer=Add("P3M true filled apron under the north gallery table",record,Drawer(tab.bounds),mats,Vector3.zero);
       Add("P3M three backed tool-rack pockets along the actual wall",record,JointBoard(wall.bounds),mats,Vector3.zero);
       Need(drawer.bounds.max.y<tab.bounds.max.y&&drawersDonotExtend(drawer.bounds,tab.bounds),"drawer cannot cover the beam or where the player walks");
       var oldRoll=Old("Old tape housing seen from the lower board");
       var tapes=all.Single(t=>t.name=="Only the visible inclined solid supports feet"&&t.transform.parent.name=="Tape measure / controlled walkable ramp");
       Need(!oldRoll.GetComponent<Collider>()&&oldRoll.enabled&&tapes.GetComponent<BoxCollider>(),"the former reel is only a display rectangle, but the tape is still the actual ramp");
       var core=Add("P3M actual used open reel on the same original tape",spiral,Reel(oldRoll.bounds),mats,Vector3.zero);
       oldRoll.enabled=false;
       var grip=Old("Wear patch on the tape housing grip");Need(!grip.GetComponent<Collider>(),"do not remove a real step at the spool");grip.enabled=false;
       Add("P3M measuring tape side marks through the actual climb",spiral,RulerSeating(tapes.bounds),mats,Vector3.zero);
       var fbind=Add("P3M binding rises on the same real folding card",d.goodFlap,MovingBind(),mats,Vector3.zero,0,true);
       Need(fbind.transform.parent==d.goodFlap&&fbind.transform.localRotation==Quaternion.identity,"do not place a fake stationary crease over the animated card");

       var tunnel=Add("P3M actual left and right supports of the 12 mm receiving press",press,ClampedPress(),mats,Vector3.zero);
       Need(tunnel.bounds.min.y>7.1f,"press additions must not leave original the floor");
       var panel=Old("L2 matching left side");
       Need(panel.GetComponent<BoxCollider>()&&Mathf.Abs(panel.bounds.max.z-57.915f)<.002f,"this is the existing plain inner wall, not the original open curved paper side");
       Add("P3M small backed inner cabinet cut is not a new passage",room,SideCubby(panel.bounds),mats,Vector3.zero);
       var mesh=CopperTag();
       var little=Add("P3M one copper tag remains on actual transporting shell",c.shell,mesh,mats,V(.296f,.284f,-.463f),0,true);
       var bracket=new Geo();
       bracket.Box(V(.244f,.284f,-.458f),V(.349f,.299f,-.393f),7,5,4);
       Add("P3M same shell leaf clips on the actual lintel fascia",c.shell,bracket.Save("small copper tag real underside tab touches actual shell"),mats,Vector3.zero,0,true);

       var big=Add("P3M same copper tag lives on the inner R09 work surface",room,mesh,mats,V(156.44f,7.14f,58.101f),180,false,30f);
       Need(little.transform.parent==c.shell&&Mathf.Abs(big.transform.lossyScale.x/(little.transform.lossyScale.x)-50)<.001f,"one mesh at exact full transport scale 50:1 when the .60m shell is at rest");
       Need(phys.SequenceEqual(scene.GetRootGameObjects().SelectMany(a=>a.GetComponentsInChildren<Collider>(true)).Select(Sig))&&
         lights.SequenceEqual(scene.GetRootGameObjects().SelectMany(a=>a.GetComponentsInChildren<Light>(true)).Select(LightSig)),"the actual linked physical environment and existing lighting cannot change");
       EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"save build source");
       PlayerSettings.bundleVersion="0.63.0";AssetDatabase.SaveAssets();
       File.WriteAllText(Path.Combine(q,"p3m-seal.txt"),$"{phys.Length} original collision signatures and {lights.Length} original lights exact. Original table, three notches, upper beam, true tape ramp, moving fold pivot, sole shell, guide, receiver and both original R09 doors retained. Only two old decorative rectangular spool renderers retired; new trough under the same real wheel, no new walking surfaces. Exact same copper leaf mesh attached to original moving shell and 50:1 real inner compartment.\n");
       EditorApplication.Exit(0);
    }catch(Exception ex){File.WriteAllText(Path.Combine(q,"p3m-fail.txt"),ex.ToString());Debug.LogException(ex);EditorApplication.Exit(90);}
 }
 static bool drawersDonotExtend(Bounds b,Bounds a)=>b.min.x>a.min.x-.04f&&b.max.x<=a.max.x+.001f&&b.min.z>=a.min.z-.005f&&b.max.z<=a.max.z+.005f;
}
