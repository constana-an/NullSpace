using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public static class ModelCityLightThroughSheet
{
 const string DirectoryPath="Assets/ModelCityQ056/P3L ";
 static Vector3 V(float a,float b,float c)=>new(a,b,c);
 static void Need(bool yes,string why){if(!yes)throw new Exception(why);}
 static Color H(string x){ColorUtility.TryParseHtmlString("#"+x,out var c);return c;}
 static Texture2D Fibres()
 {
    var t=new Texture2D(624,416,TextureFormat.RGB24,true,false){name="vellum paper fibres darker at a worn edge",filterMode=FilterMode.Trilinear,anisoLevel=8};
    var p=new Color[t.width*t.height];
    for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
       float u=i/(float)(t.width-1),v=j/(float)(t.height-1);
       float f=Mathf.PerlinNoise(u*5.4f,v*8.2f);
       float w=.754f+.115f*f+.137f*Mathf.PerlinNoise(u*27.1f,v*154f+f*.21f)+.045f*Mathf.PerlinNoise(u*173f,v*191f);
       p[j*t.width+i]=new Color(w,w,w);
    }
    t.SetPixels(p);t.Apply(true);AssetDatabase.CreateAsset(t,DirectoryPath+"fibres.asset");return t;
 }
 static Material Mat(string n,string c,Texture2D t,float glow=.026f)
 {
    var m=new Material(Shader.Find("Standard")){name=n,color=H(c),mainTexture=t};m.SetFloat("_Glossiness",.15f);
    if(glow>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(c)*glow);}
    AssetDatabase.CreateAsset(m,DirectoryPath+n+".mat");return m;
 }
 class Geo
 {
    readonly List<Vector3> points=new();
    readonly List<Vector2> tex=new();
    readonly List<int>[] ix=Enumerable.Range(0,9).Select(i=>new List<int>()).ToArray();
    public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int m,Vector3 n)
    {
        var p=new[]{a,b,c,d};int k=points.Count;points.AddRange(p);
        tex.AddRange(p.Select(v=>new Vector2(.31f*(Mathf.Abs(n.x)>.7f?v.z:v.x)+.012f*v.z,.46f*(Mathf.Abs(n.y)>.7f?v.z:v.y))));
        if(Vector3.Dot(n,Vector3.Cross(b-a,c-a))>0)ix[m].AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
        else ix[m].AddRange(new[]{k,k+2,k+1,k,k+3,k+2});
    }
    public void B(Vector3 a,Vector3 b,int face,int edge=-1,int top=-1)
    {
       int e=edge<0?face:edge,t=top<0?face:top;
       var p=V(a.x,a.y,a.z);var q=V(b.x,a.y,a.z);var r=V(a.x,b.y,a.z);var s=V(b.x,b.y,a.z);
       var tt=V(a.x,a.y,b.z);var u=V(b.x,a.y,b.z);var v=V(a.x,b.y,b.z);var w=V(b.x,b.y,b.z);
       Q(p,q,s,r,face,Vector3.back);Q(tt,u,w,v,face,Vector3.forward);
       Q(p,tt,v,r,e,Vector3.left);Q(q,u,w,s,e,Vector3.right);Q(r,s,w,v,t,Vector3.up);Q(p,q,u,tt,e,Vector3.down);
    }
    public Mesh Mesh(string n)
    {
       var m=new Mesh{name=n};m.SetVertices(points);m.SetUVs(0,tex);m.subMeshCount=ix.Length;
       for(int i=0;i<ix.Length;i++)m.SetTriangles(ix[i],i);
       m.RecalculateNormals();m.RecalculateBounds();AssetDatabase.CreateAsset(m,DirectoryPath+n+".asset");return m;
    }
 }
 static Transform Group(string n,Vector3 pos,int layer,Transform p=null)
 {
    var t=new GameObject(n){layer=layer}.transform;
    if(p)t.SetParent(p,true);t.position=pos;return t;
 }
 static MeshRenderer Install(Transform t,string msg,Mesh m,Material[] a,Vector3 off,float yaw=0,bool shadows=false)
 {
    var x=Group(msg,off,t.gameObject.layer,t);x.rotation=Quaternion.Euler(0,yaw,0);
    x.gameObject.AddComponent<MeshFilter>().sharedMesh=m;var r=x.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=a;
    r.shadowCastingMode=shadows?ShadowCastingMode.TwoSided:ShadowCastingMode.Off;r.receiveShadows=true;return r;
 }
 static Mesh SameFolio()
 {
    var g=new Geo();
    // An asymmetric white chip caught in the fold and old worn enamel are legible before and after the real door loading.
    const float x0=-1.006f,x1=1.015f,y0=.022f,y1=2.012f;
    float T(float x)=>1.041f+.143f*x+.029f*Mathf.Sin(x*4.14f);
    Vector3 F(float x,float y,float z)=>V(x,y,z+.075f*Mathf.Abs(x-.075f)+.013f*Mathf.Sin(x*3+y*2.2f));
    for(int i=0;i<60;i++){
       float x=Mathf.Lerp(x0,x1,i/60f),z=Mathf.Lerp(x0,x1,(i+1)/60f);
       void Band(float a,float b,float c,float d,int m,float y=0)=>g.Q(F(x,a,y),F(z,b,y),F(z,d,y),F(x,c,y),m,Vector3.back);
       float S(float t)=>Mathf.Clamp01((t-.44f)/.53f);
       var u=Mathf.Lerp(y1,1.718f,S(x));var v=Mathf.Lerp(y1,1.718f,S(z));
       Band(y0,y0,.122f,.122f,7);
       Band(.122f,.122f,T(x)-.109f,T(z)-.109f,0);
       Band(T(x)-.109f,T(z)-.109f,T(x)-.075f,T(z)-.075f,6,-.018f);
       Band(T(x)-.075f,T(z)-.075f,T(x)+.061f,T(z)+.061f,2,-.013f);
       Band(T(x)+.061f,T(z)+.061f,T(x)+.114f,T(z)+.114f,4);
       Band(T(x)+.114f,T(z)+.114f,u-.06f,v-.06f,1);
       Band(u-.06f,v-.06f,u,v,4);
       g.Q(F(x,u,0),F(z,v,0),F(z,v,.113f),F(x,u,.113f),5,Vector3.up);
    }
    g.B(V(-.988f,.025f,.127f),V(1.004f,1.696f,.273f),7,4,2);
    g.B(V(-.858f,.011f,-.089f),V(-.706f,.257f,.06f),5,6,4);
    g.B(V(.644f,.014f,-.083f),V(.807f,.222f,.065f),5,6,4);
    g.B(V(-.705f,1.58f,-.06f),V(-.552f,1.661f,.048f),6,5,4);
    return g.Mesh("the same worn folded folio shown on the two sides of the gate");
 }
 static Mesh GalleryShell()
 {
    var g=new Geo();
    const float south=30.852f,deep=29.587f;
    // This section occupies only the outside of the legal floor x90.53..95.64 z>=31.20,
    // leaving both the existing correct acrylic stair and the wrong test fixtures free.
    g.B(V(90.46f,-2.43f,29.85f),V(110.81f,-.97f,south),7,2,3);
    g.B(V(90.46f,-.97f,30.48f),V(110.81f,1.02f,south+.017f),0,7,4);
    g.B(V(90.46f,.98f,30.21f),V(110.81f,1.195f,south+.08f),5,6,2);
    foreach(var (x,w) in new[]{(90.64f,.46f),(95.97f,.59f),(102.22f,.36f),(106.30f,.49f),(110.39f,.31f)}){
       g.B(V(x-w,-.96f,30.35f),V(x+w,5.921f,south+.063f),7,5,2);
       g.B(V(x-w+.105f,1.18f,south+.067f),V(x-w+.216f,5.66f,south+.118f),4,2,2);
    }
    var v=new[]{(90.87f,95.77f,3.35f,5.95f),(96.12f,102.07f,3.77f,6.29f),(102.39f,106.22f,3.12f,5.62f),(106.58f,110.52f,4.18f,6.62f)};
    int i=0;
    foreach(var (x,y,l,h) in v){
       // True deep openings in the model shell: a secondary bay behind, two setbacks, and an open path to real sky.
       g.B(V(x,1.194f,30.715f),V(y,l-.14f,south-.034f),i%2==0?1:0,7,2);
       g.B(V(x,l-.137f,30.209f),V(y,l+.034f,south+.095f),4,7,2);
       g.B(V(x,h-.18f,30.005f),V(y,h+.179f,south-.024f),1,7,2);
       g.B(V(x-.023f,h-.135f,south+.011f),V(y+.022f,h-.017f,south+.057f),2,3,4);
       float right=Mathf.Lerp(x,y,i==1?.47f:.66f);
       g.B(V(right-.057f,l+.035f,30.287f),V(right+.064f,h-.1f,30.6f),5,2,4);
       float from=i==0?x+.57f:x+.17f, to=i==2?y-.81f:Mathf.Lerp(x,y,.63f);
       g.B(V(from,l-.144f,deep-.472f),V(to,l+(i==0?1.34f:1.76f),deep-.255f),i%2==0?4:8,7,1);
       g.B(V(from-.09f,l-.17f,deep-1.17f),V(to+.09f,l+.061f,deep-.223f),2,7,4);
       i++;
    }
    // Grounded gallery roof over the actual material racks, and cover that never descends into a head volume.
    g.B(V(90.22f,5.847f,29.78f),V(95.83f,6.285f,33.10f),7,2,4);
    g.B(V(95.72f,6.25f,29.72f),V(102.3f,6.595f,32.4f),0,2,4);
    g.B(V(102.28f,5.797f,29.78f),V(106.39f,6.06f,32.4f),7,2,4);
    return g.Mesh("attached true depth and transparent sky slots outside original glass hall");
 }
 static Mesh Bank(Bounds b)
 {
    var g=new Geo();float ax=b.min.x,bx=b.max.x,z=b.min.z,w=b.max.z,y=b.max.y+.0038f;
    Vector3 T(float x,float z0)=>V(x,y,z0);
    float C(float a)=>Mathf.Lerp(92.10f,93.315f,Mathf.InverseLerp(z,w,a))+.038f*Mathf.Sin(a*7.34f);
    for(int j=0;j<77;j++){
       float a=Mathf.Lerp(z,w,j/77f),t=Mathf.Lerp(z,w,(j+1)/77f);
       float k=C(a),v=C(t);
       g.Q(T(ax,a),T(k,a),T(v,t),T(ax,t),2,Vector3.up);
       g.Q(T(k,a),T(k+.088f,a),T(v+.088f,t),T(v,t),6,Vector3.up);
       g.Q(T(k+.088f,a),T(k+.212f,a),T(v+.212f,t),T(v+.088f,t),4,Vector3.up);
       g.Q(T(k+.212f,a),T(bx,a),T(bx,t),T(v+.212f,t),8,Vector3.up);
    }
    return g.Mesh("original lower glass workroom slab skinned to its real cut");
 }
 static Mesh ReopenCourt(Bounds old)
 {
    var g=new Geo();
    // The former gallery backdrop crossed the actual bridge region AND obscured both projections.
    // The old scene already had no collider here. Retain the backed side and upper side of the same assembly.
    // Clip to a real silhouette with no surface across the original receiver/camera/exit vessel.
    float lo=old.min.x,hi=old.max.x,cap=old.max.y,zb=old.max.z,za=old.min.z;
    float at=114.22f;
    g.B(V(at,old.min.y,za),V(hi,cap,zb),8,4,7);
    g.B(V(at-.19f,old.min.y,za-.075f),V(at+.045f,8.708f,zb+.065f),7,4,2);
    float Y(float x)=>8.79f+.50f*Mathf.Sin(Mathf.PI*(x-lo)/(at-lo))-.018f*Mathf.Sin(x*4.7f);
    for(int i=0;i<61;i++){
       float a=Mathf.Lerp(lo,at,i/61f),b=Mathf.Lerp(lo,at,(i+1)/61f),y=Y(a),w=Y(b);
       foreach(float z in new[]{za,zb}){
          Vector3 n=z==za?Vector3.back:Vector3.forward;
          g.Q(V(a,y,z),V(b,w,z),V(b,cap,z),V(a,cap,z),8,n);
          g.Q(V(a,y-.126f,z),V(b,w-.126f,z),V(b,w,z),V(a,y,z),4,n);
       }
       g.Q(V(a,y,za),V(b,w,za),V(b,w,zb),V(a,y,zb),2,Vector3.down);
    }
    return g.Mesh("original high backdrop resectioned around real sight path");
 }
 static Mesh Tracing()
 {
    var g=new Geo();
    float Start(float x)=>51.53f+.028f*Mathf.Sin(x*11.1f)+.016f*Mathf.Sin(x*24.4f)+.080f*(x-106f);
    float End(float x)=>60.39f-.047f*Mathf.Sin(x*9.77f)-.020f*Mathf.Sin(x*17.5f);
    const float y=.9074f;
    for(int i=0;i<140;i++){
       float a=Mathf.Lerp(106.58f,112.71f,i/140f),b=Mathf.Lerp(106.58f,112.71f,(i+1)/140f);
       float z=Start(a),t=Start(b),e=End(a),f=End(b);
       g.Q(V(a,y,z),V(b,y,t),V(b,y,t+.091f),V(a,y,z+.091f),4,Vector3.up);
       g.Q(V(a,y,z+.091f),V(b,y,t+.091f),V(b,y,f-.038f),V(a,y,e-.038f),3,Vector3.up);
       g.Q(V(a,y,e-.038f),V(b,y,f-.038f),V(b,y,f),V(a,y,e),4,Vector3.up);
    }
    g.B(V(106.48f,.9075f,52.08f),V(106.594f,.942f,59.89f),5,7,4);
    g.B(V(112.688f,.9075f,52.38f),V(112.815f,.934f,59.85f),5,7,4);
    // Small offset marking only at the quiet sheet margins; no mark between the projected tips.
    foreach(var (x,z) in new[]{(106.74f,53.45f),(112.48f,57.69f),(106.82f,59.12f)}){
       g.B(V(x-.135f,.9075f,z-.013f),V(x+.135f,.9105f,z+.013f),6);
       g.B(V(x-.009f,.9075f,z-.15f),V(x+.009f,.9105f,z+.09f),6);
    }
    return g.Mesh("true lower tracing paper picks up the shapes below the old walking height");
 }
 static string CS(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.enabled}|{c.isTrigger}|{c.gameObject.layer}|{c.gameObject.activeInHierarchy}|{c.bounds.min:F6}|{c.bounds.max:F6}|{c.transform.rotation:F6}");
 static string LS(Light l)=>FormattableString.Invariant($"{l.GetInstanceID()}|{l.type}|{l.enabled}|{l.intensity:F6}|{l.color}|{l.shadows}|{l.transform.position:F5}|{l.transform.rotation:F6}");
 static string Census(Scene s,Type t)
 {
    Physics.SyncTransforms();
    return t==typeof(Collider)?string.Join("\n",s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Select(CS)):
         string.Join("\n",s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Light>(true)).Select(LS));
 }
 static void Persist(Scene s,string col,string light){
    Need(col==Census(s,typeof(Collider))&&light==Census(s,typeof(Light)),"physical or actual light signature changed");
    EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"candidate scene save");
 }
 public static void Prepare()
 {
    var q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(q);
    try{
       var city=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
       string cc=Census(city,typeof(Collider)),cl=Census(city,typeof(Light));
       var p=city.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityP0>(true)).Single();
       var existing=p.city.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="Recess deep old foundation far behind the red frame");
       Need(existing.enabled&&Mathf.Abs(existing.bounds.min.x-90.038f)<.008f,"same opaque old lining frames the real red door");
       var t=Fibres();
       var a=new[]{
          Mat("quiet pressed green paper","687d72",t,.040f),Mat("warm old base board","c5ac89",t,.046f),
          Mat("old birch face echos the pencil bank","ac9071",t,.030f),Mat("creamy paper for the two existing low projections","c0b69c",t,.060f),
          Mat("unglazed thick edge of old walnut card stock","d5b68f",t),
          Mat("old house's dark smoked frames","5f5145",t),Mat("soft charcoal between real translucent pieces","4b665e",t),
          Mat("cut edge only under the shell","6e7161",t),Mat("precut slate blue for gallery and shadow court","81938c",t,.046f)};
       var shared=SameFolio();
       var r=Group("P3L / folio on the other side of the original red door",Vector3.zero,9,p.city);
       var folioA=Install(r,"P3L folio visible through original pencil-canyon red door",shared,a,V(89.904f,.236f,32.655f),90f);
       // It rests against the left side of the old panel, not in the red door throat.
       Need(folioA.bounds.min.z>=31.62f&&folioA.bounds.max.x>existing.bounds.min.x,"folio seated into the old card placed beyond the actual door throat");
       Persist(city,cc,cl);

       var pair=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
       string pc=Census(pair,typeof(Collider)),pl=Census(pair,typeof(Light));
       var main=pair.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
       var all=pair.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
       MeshRenderer Find(string n)=>all.Single(x=>x.name==n);
       var g=Group("P3L / the glass sheets hung in an actual working room",Vector3.zero,0);
       var h=Group("P3L / light crosses the existing optical court",Vector3.zero,0);
       var bank=Find("Near bank; actual P0Q stair toe line");
       var gap=Find("Well base visible below both ends, never a walking shadow");
       var ob=Find("Q06 north office silhouette dies into a real south backdrop");
       Need(bank.GetComponent<BoxCollider>()&&gap.GetComponent<BoxCollider>()&&!ob.GetComponent<Collider>()&&ob.enabled,"identify old original floor and actual visible later obstruction, not a physical barrier");
       Need(ob.transform.parent.name=="Deep west architecture visible from the current red windows"&&ob.bounds.min.z>54.5f&&ob.bounds.max.z<55.17f&&ob.bounds.min.x<109&&ob.bounds.max.x>109,"only retire the intrusive wall established by the same-camera mask");
       Install(g,"P3L the Q05 south display enclosure with real depth",GalleryShell(),a,Vector3.zero);
       Install(g,"P3L first Q05 bank remains its original walkable rectangle",Bank(bank.bounds),a,Vector3.zero);
       // Match composition across the actual scene cut, but keep independent legitimate anchored render meshes.
       var b=Install(g,"P3L same folded folio now seated in the glass hall",shared,a,V(96.73f,-.032f,37.78f));
       Need(b.GetComponent<MeshFilter>().sharedMesh==shared&&b.bounds.min.z>37.51f,"same object, left of the original approach");
       var br=new Geo();
       br.B(V(95.716f,-.715f,37.740f),V(97.749f,-.03f,38.118f),7,5,2);
       Install(g,"P3L folio rests on true backing and off the original walking bank",br.Mesh("solid folio's grounded timber return"),a,Vector3.zero);
       var ramp=new Geo();
       // The collar extends the actual header along the original accessible ramp; no glass plane crosses walking.
       ramp.B(V(107.805f,6.455f,42.14f),V(110.195f,6.793f,43.005f),7,5,4);
       ramp.B(V(107.811f,6.361f,42.13f),V(110.188f,6.463f,42.285f),2,5,4);
       for(int i=0;i<3;i++){
          float z=42.444f+i*.235f;
          ramp.B(V(108.020f,6.307f,z),V(109.980f,6.442f,z+.087f),i==1?5:2,6,4);
       }
       foreach(float x in new[]{107.880f,110.035f})
          ramp.B(V(x,3.538f,42.638f),V(x+.127f,6.451f,42.828f),7,4,2);
       Install(g,"P3L visible ply collar follows the already open Q05 to Q06 ramp",ramp.Mesh("no cap placed over the original foot route"),a,Vector3.zero);
       var va=ob.bounds;var original=ob.sharedMaterial;ob.enabled=false;
       var replace=a.ToArray();replace[8]=original;
       Install(h,"P3L actual gap sight line cut out of the old offshoot gallery backdrop",ReopenCourt(va),replace,Vector3.zero);
       var lower=Install(h,"P3L vellum laid under the two existing lower shadows",Tracing(),a,Vector3.zero);
       Need(Mathf.Abs(gap.bounds.max.y-.905f)<.003f&&lower.bounds.max.y<.945f&&main.sun.bridgeCollision.Single() is MeshCollider linkedBridge&&linkedBridge.transform.TransformPoint(linkedBridge.sharedMesh.bounds.center).y>3.8f,
         "new parchment never disguises a physical foot-level opening");
       Persist(pair,pc,pl);
       PlayerSettings.bundleVersion="0.62.0";AssetDatabase.SaveAssets();
       int N(string x)=>x.Split('\n').Length;
       File.WriteAllText(Path.Combine(q,"p3l-seal.txt"),$"City {N(cc)} original colliders and {N(cl)} lights; linked rooms {N(pc)} original colliders and {N(pl)} lights. All exact. The only retired render object is a verified Q07 scenery plane physically spanning the Q06 sight line, with no collider; its side wall and high header remain as true geometry. The original Q05 supports/seat arrays and the complete Q06 projection and actual bridge are unchanged. Matched object across the Q04 red door uses the same mesh in both scenes, no camera/gameplay/runtime visibility switches.\n");
       EditorApplication.Exit(0);
    }catch(Exception e){File.WriteAllText(Path.Combine(q,"p3l-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(90);}
 }
}
