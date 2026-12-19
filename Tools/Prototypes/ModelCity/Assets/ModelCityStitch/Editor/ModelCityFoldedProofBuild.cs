using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
public static class ModelCityFoldedProofBuild {
 const string Folder="Assets/ModelCityStitch/P5A";
 const string City="Assets/ModelCityP0/ModelCity_P0.unity",Pair="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
 static T[] All<T>(Scene s) where T:Component => s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<T>(true)).ToArray();
 static void Need(bool b,string n){if(!b)throw new InvalidOperationException(n);}
 static MeshRenderer Pick(Scene s,string name)=>All<MeshRenderer>(s).Single(x=>x.name==name);
 static Material Mat(string name,string hex,float smooth=.13f,bool textured=false){
   var path=Folder+"/"+name+".mat";var r=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(!r){r=new Material(Shader.Find("Standard")){name=name};AssetDatabase.CreateAsset(r,path);}
   Need(ColorUtility.TryParseHtmlString("#"+hex,out var c),"color "+name);
   r.color=c;r.SetFloat("_Glossiness",smooth);
   r.mainTexture=textured?AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ModelCityBeyond/P3Q soft south dust in daylight.asset"):null;
   EditorUtility.SetDirty(r);return r;
 }
 sealed class Sheet{
   readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] f;
   public Sheet(int a){f=Enumerable.Range(0,a).Select(i=>new List<int>()).ToArray();}
   public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,int slot,float scale=.81f) {
      int i=v.Count;
      foreach(var x in new[]{a,b,c,d}){
        v.Add(x);uv.Add((Math.Abs(normal.y)>.5f?new Vector2(x.x,x.z):Math.Abs(normal.z)>.5f?new Vector2(x.x,x.y):new Vector2(x.z,x.y))*scale);
      }
      f[slot].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)>0?new[]{i,i+1,i+2,i,i+2,i+3}:new[]{i,i+2,i+1,i,i+3,i+2});
   }
   public void B(Vector3 a,Vector3 d,int k){
      Need(d.x>a.x&&d.y>a.y&&d.z>a.z,"stock positive thickness");
      var b=V(d.x,a.y,a.z);var c=V(d.x,d.y,a.z);var e=V(a.x,d.y,a.z);
      var A=V(a.x,a.y,d.z);var B=V(d.x,a.y,d.z);var E=V(a.x,d.y,d.z);
      Q(a,b,c,e,Vector3.back,k);Q(A,B,d,E,Vector3.forward,k);Q(a,A,E,e,Vector3.left,k);Q(b,B,d,c,Vector3.right,k);
      Q(e,c,d,E,Vector3.up,k);Q(a,b,B,A,Vector3.down,k);
   }
   public void Beam(Vector3 p,Vector3 q,float width,float depth,int slot){
      var d=(q-p).normalized;var n=Mathf.Abs(Vector3.Dot(d,Vector3.up))>.95f?Vector3.forward:Vector3.up;
      Vector3 a=Vector3.Cross(n,d).normalized*width*.5f,b=Vector3.Cross(d,a).normalized*depth*.5f;
      Q(p-a-b,q-a-b,q+a-b,p+a-b,-b,slot);Q(p-a+b,q-a+b,q+a+b,p+a+b,b,slot);
      Q(p-a-b,p-a+b,q-a+b,q-a-b,-a,slot);Q(p+a-b,p+a+b,q+a+b,q+a-b,a,slot);
      Q(p-a-b,p+a-b,p+a+b,p-a+b,-d,slot);Q(q-a-b,q+a-b,q+a+b,q-a+b,d,slot);
   }
   public Mesh Save(string name) {
      var path=Folder+"/"+name+".asset";
      var m=new Mesh{name=name}; m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=f.Length;
      for(int i=0;i<f.Length;i++)m.SetTriangles(f[i],i);
      m.RecalculateNormals();m.RecalculateBounds();
      var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
      if(!old){AssetDatabase.CreateAsset(m,path);return m;}
      EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;
   }
 }
 static MeshRenderer Put(Transform parent,string name,int layer,Mesh asset,Material[] material,Vector3 at,Quaternion q,float scale=1f) {
   var o=new GameObject(name){layer=layer};o.transform.position=at;o.transform.rotation=q;o.transform.localScale=Vector3.one*scale;o.transform.SetParent(parent,true);
   o.AddComponent<MeshFilter>().sharedMesh=asset;
   var r=o.AddComponent<MeshRenderer>();r.sharedMaterials=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;return r;
 }
 static Mesh ActualBlank(){
    var form=new Sheet(5);
    // Scale-invariant geometry. The missing end, diagonal wedge and split copper
    // cramp are selected by shape; none are a marker painted on the real puzzle.
    float[] xs={0f,.75f,1.24f,2.16f,2.48f,3.10f,3.65f,4.26f,4.68f,5.42f,6.58f,6.84f};
    float[] lips={2.80f,2.52f,2.78f,2.81f,3.43f,3.50f,3.02f,2.84f,2.82f,3.18f,3.20f,3.44f};
    float[] raised={2.70f,2.73f,2.82f,2.94f,3.10f,3.17f,3.15f,3.11f,2.95f,2.92f,2.94f,2.98f};
    Vector3 A(int i,float along,float y=0){
       float z=Mathf.Lerp(lips[i],5.60f,along);
       float h=raised[i]+Mathf.Sin(along*Mathf.PI)*.20f+.17f*along;
       return V(xs[i],h+y,z);
    }
    for(int i=0;i<xs.Length-1;i++){
       var a=A(i,0);var b=A(i+1,0);var c=A(i+1,1);var d=A(i,1);var th=Vector3.up*.094f;
       form.Q(a,b,c,d,Vector3.up,0);
       form.Q(a-th,b-th,c-th,d-th,Vector3.down,1);
       form.Q(a,b,b-th*.66f,a-th*.66f,Vector3.back,2);
       form.Q(a-th*.67f,b-th*.67f,b-th,a-th,Vector3.back,3);
       form.Q(d,c,c-th,d-th,Vector3.forward,2);
       if(i==0)form.Q(a,d,d-th,a-th,Vector3.left,2);
       if(i==xs.Length-2)form.Q(b,c,c-th,b-th,Vector3.right,2);
    }
    foreach(int i in new[]{1,4,8,10}){
       float x=xs[i],h=raised[i];var a=V(x,h-.058f,5.61f);
       var b=V(x,h-.17f,3.14f);var end=V(x-.055f,h-.31f,1.59f+(i==4?.16f:i==8?.40f:0));
       form.Beam(a,b,.18f,.19f,3);form.Beam(b,end,.14f,.17f,2);
       form.Beam(end,end+V(.033f,.041f,.178f),.18f,.195f,2);
    }
    // One unfastened offcut hangs from the aperture, with a stepped missing
    // corner and bluish back. The LOWER edge remains above ordinary feet and eye.
    // The same diagonal has depth and reversed face in the tiny model.
    var jo=new[]{
       V(1.28f,2.823f,2.902f),V(1.84f,2.864f,2.814f),V(2.48f,3.011f,3.430f),
       V(3.11f,3.080f,3.444f),V(3.73f,3.082f,2.996f)
    };
    var loose=new[]{
       V(1.40f,2.155f,2.655f),V(1.96f,2.107f,2.544f),V(2.56f,2.405f,3.061f),
       V(3.23f,2.456f,3.105f),V(3.81f,2.811f,2.828f)
    };
    for(int j=0;j<jo.Length-1;j++){
       var a=jo[j];var b=jo[j+1];var d=loose[j];var c=loose[j+1];
       var off=Vector3.forward*.024f;
       form.Q(a,b,c,d,Vector3.back,0);
       form.Q(a+off,b+off,c+off,d+off,Vector3.forward,1);
       form.Q(d,c,c+off,d+off,Vector3.down,2);
       if(j==0)form.Q(a,d,d+off,a+off,Vector3.left,2);
       if(j==jo.Length-2)form.Q(b,c,c+off,b+off,Vector3.right,2);
    }
    form.Beam(jo[0]+V(-.047f,.015f,-.031f),loose[0]+V(-.032f,.01f,-.018f),.067f,.045f,3);
    form.Beam(V(1.815f,2.926f,2.889f),V(2.077f,2.964f,3.122f),.16f,.112f,4);
    // A low loose tail extends along the existing model street, meeting
    // the far pier off the usable passage. Narrow ribs leave open sky.
    form.Beam(V(6.79f,2.924f,5.49f),V(6.88f,3.06f,5.77f),.315f,.26f,3);
    form.Beam(V(.55f,2.655f,5.57f),V(6.84f,2.854f,5.56f),.24f,.19f,3);
    // Distinct split copper-and-oxide shoe wraps the same actual ripped front.
    form.Beam(V(2.44f,3.015f,3.52f),V(3.12f,3.215f,3.53f),.24f,.105f,4);
    form.Beam(V(2.49f,2.945f,3.43f),V(2.80f,2.995f,3.48f),.103f,.14f,4);
    form.Beam(V(2.91f,2.987f,3.48f),V(3.11f,3.093f,3.49f),.103f,.12f,4);
    form.Beam(V(3.13f,3.095f,3.66f),V(3.15f,3.26f,4.00f),.12f,.12f,4);
    return form.Save("same interrupted roof stock scaled fifty times exactly");
 }
 static Mesh WorkspaceStock(){
    var f=new Sheet(4);
    // The real desk carries the original miniature. Its near-edge lies over
    // the table apron, pinned in two places and not a second floating table.
    Vector3 W(float u,float t,float off=0){
       float x=Mathf.Lerp(-37.87f,-37.27f,u)+Mathf.Sin(t*5.5f+u*12f)*.010f*t;
       float z=Mathf.Lerp(-2.378f,-1.626f,t)+.011f*Mathf.Sin(u*8.34f)*Mathf.Pow(1-t,2);
       float h=.829f+off-.009f*Mathf.Pow(Mathf.Max(0,(-2.38f-z)/.043f),1.4f)+.003f*Mathf.Sin(t*4f+u*2f);
       return V(x,h,z);
    }
    for(int i=0;i<20;i++)for(int j=0;j<16;j++){
       float a=i/20f,b=(i+1)/20f,t=j/16f,T=(j+1)/16f;
       if(j==0&&i>=11&&i<=13)continue;
       f.Q(W(a,t),W(b,t),W(b,T),W(a,T),Vector3.up,0,8);
       f.Q(W(a,t,-.0028f),W(b,t,-.0028f),W(b,T,-.0028f),W(a,T,-.0028f),Vector3.down,1,8);
       if(j==0)f.Q(W(a,t),W(b,t),W(b,t,-.0028f),W(a,t,-.0028f),Vector3.back,1,8);
    }
    for(int i=0;i<19;i++){
       float t=.08f+.82f*i/19f,T=.08f+.82f*(i+1)/19f;
       foreach(var u in new[]{.16f,.72f})
          f.Q(W(u,t,.0009f),W(u+.012f,t,.0009f),W(u+.012f,T,.0009f),W(u,T,.0009f),Vector3.up,3,8);
    }
    // The unfinished work is pinned near its cuts. The backing rises behind,
    // against the old tabletop; camera-facing dark stock now reads as layered.
    f.B(V(-37.777f,.829f,-2.328f),V(-37.753f,1.021f,-2.292f),2);
    f.B(V(-37.686f,.829f,-2.324f),V(-37.659f,1.021f,-2.291f),2);
    f.B(V(-37.82f,.83f,-1.69f),V(-37.78f,.922f,-1.642f),2);
    f.B(V(-37.308f,.83f,-1.69f),V(-37.277f,.895f,-1.64f),2);
    Vector3 Fold(float u,float t,float off=0){
       float x=Mathf.Lerp(-37.86f,-37.277f,u)+.014f*Mathf.Sin(u*9.7f)*t;
       float z=Mathf.Lerp(-1.857f,-1.639f,Mathf.Pow(t,.56f))+.016f*Mathf.Sin(u*5.4f)*t+off;
       float h=.834f+.303f*Mathf.Pow(t,1.92f)*(.93f-.16f*u+.10f*Mathf.Sin(u*4.8f));
       return V(x,h,z);
    }
    for(int j=0;j<19;j++)for(int i=0;i<31;i++){
       float a=i/31f,b=(i+1)/31f,t=j/19f,T=(j+1)/19f;
       if(j>=16&&i>=9-(j-16)&&i<=15+(j-16))continue;
       f.Q(Fold(a,t),Fold(b,t),Fold(b,T),Fold(a,T),Vector3.back,0,8);
       f.Q(Fold(a,t,.004f),Fold(b,t,.004f),Fold(b,T,.004f),Fold(a,T,.004f),Vector3.forward,1,8);
    }
    f.Beam(Fold(.038f,.43f),Fold(.052f,.90f),.020f,.017f,3);
    f.Beam(Fold(.86f,.42f),Fold(.887f,.88f),.018f,.014f,3);
    return f.Save("scored board held against the original near working edge");
 }
 static Mesh Receiver(){
    var f=new Sheet(2);
    Vector3 P(float u,float t,float h=0){
       var same=V(Mathf.Lerp(110.27f,111.02f,u),3.097f+.093f*Mathf.Sin(Mathf.PI*u),56.873f+.208f*Mathf.Sin(u*3.62f)-.14f*u*u);
       var fold=V(Mathf.Lerp(110.26f,111.88f,u),3.423f+.123f*Mathf.Sin(u*Mathf.PI),57.83f+u*.30f);
       var paper=V(Mathf.Lerp(110.35f,112.91f,u),2.51f+.273f*Mathf.Sin(u*2.54f)+.19f*u,59.72f+.12f*Mathf.Sin(u*2.91f));
       Vector3 target=t<.51f?Vector3.Lerp(same,fold,Mathf.SmoothStep(0,1,t/.51f)):Vector3.Lerp(fold,paper,Mathf.InverseLerp(.51f,1,t));
       return target+Vector3.up*h;
    }
    for(int i=0;i<20;i++)for(int j=0;j<17;j++){
      float a=i/20f,b=(i+1)/20f,t=j/17f,T=(j+1)/17f;
      f.Q(P(a,t,.0008f),P(b,t,.0008f),P(b,T,.0008f),P(a,T,.0008f),Vector3.up,0);
      f.Q(P(a,t,-.036f),P(b,t,-.036f),P(b,T,-.036f),P(a,T,-.036f),Vector3.down,1);
      if(i==0)f.Q(P(a,t),P(a,T),P(a,T,-.036f),P(a,t,-.036f),Vector3.left,1);
      if(i==19)f.Q(P(b,t),P(b,T),P(b,T,-.036f),P(b,t,-.036f),Vector3.right,1);
      if(j==16)f.Q(P(a,T),P(b,T),P(b,T,-.036f),P(a,T,-.036f),Vector3.forward,1);
    }
    return f.Save("same traced low paper rises into its second asymmetric pleat");
 }
 static Mesh NorthApron(){
    var f=new Sheet(4);
    // The retired blocking plane had no collider. The doorway and sill retain
    // their real route. Two side cheeks are actual recesses, not wall decals.
    float[][] posts={
      new[]{107.11f,107.75f,62.37f,64.44f},
      new[]{110.19f,110.85f,62.90f,65.11f}
    };
    for(int i=0;i<posts.Length;i++){
       var p=posts[i];float a=p[0],b=p[1],z=p[2],Z=p[3],s=i==0?1:-1;
       float x=s>0?b:a, outer=s>0?a:b;
       // A laminate below the shoulders leads into the true gallery slab.
       f.B(V(a,4.198f,z),V(b,4.44f,Z),3);
       f.Beam(V(x,4.44f,z),V(x,6.49f,z+.13f),.16f,.22f,3);
       f.Beam(V(x-s*.09f,4.44f,Z),V(x+s*.13f,6.82f,Z-.13f),.17f,.19f,3);
       Vector3 C(float u,float v){
          return V(Mathf.Lerp(outer,x,u)+s*.080f*Mathf.Sin(v*Mathf.PI)*Mathf.Sin(u*2.8f),
                   Mathf.Lerp(6.54f,7.01f,u)+.34f*v-.21f*u*v,Mathf.Lerp(z,Z,v));
       }
       for(int u=0;u<6;u++)for(int t=0;t<13;t++){
          float j=u/6f,J=(u+1)/6f,k=t/13f,K=(t+1)/13f;
          f.Q(C(j,k),C(J,k),C(J,K),C(j,K),Vector3.up,i,1.2f);
          f.Q(C(j,k)-Vector3.up*.09f,C(J,k)-Vector3.up*.09f,C(J,K)-Vector3.up*.09f,C(j,K)-Vector3.up*.09f,Vector3.down,3,1.2f);
       }
       f.Beam(C(1,0),C(1,1),.094f,.095f,2);
       f.Beam(V(x,4.45f,z+.12f),V(outer,5.66f,Z-.20f),.115f,.125f,3);
    }
    // A single cut crosspiece edges the opening but leaves the actual far worktable
    // on the forward axis and lets the later west shelf move at a different speed.
    f.Beam(V(107.53f,7.32f,63.62f),V(110.48f,7.49f,63.85f),.25f,.21f,3);
    f.Beam(V(107.80f,7.33f,64.49f),V(110.51f,7.59f,64.88f),.24f,.20f,3);
    return f.Save("asymmetric apron exposes the true room beyond the north door");
 }
 static void Stamp(Scene s,out string[] c,out string[] l){
    Physics.SyncTransforms();c=All<Collider>(s).Select(ModelCityWorkingSectionBuild.C).ToArray();
    l=All<Light>(s).Select(ModelCityWorkingSectionBuild.L).ToArray();
 }
 static string Check(Scene s,string[] c,string[] l,int coll){
    Stamp(s,out var C,out var L);Need(c.Length==coll&&c.SequenceEqual(C)&&l.SequenceEqual(L),s.name+" collision/light photograph changed");
    Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"save authored scene");
    return $"{s.name}: {c.Length} complete collider hashes and {l.Length} original lights identical. ";
 }
 public static void Prepare(){try{
    if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/ModelCityStitch","P5A");
    var Blue=Mat("01 weathered dyed blue paper face","506b77",.13f,true);
    var Deep=Mat("02 cool folded board underside","4b5558",.08f,true);
    var Edge=Mat("03 exposed pale fibre along the broken skin","bb9f72",.09f,true);
    var Oak=Mat("04 sepia backing cut under the unfinished roof","795b43",.17f,true);
    var Oxide=Mat("05 warm oxide pressure shoe weathered against the card","995541",.24f,true);
    var Plan=Mat("06 uncoated hand cut drafting sheet","cbb98f",.095f,true);
    var Ink=Mat("07 quiet graphite pencil witness","5c6057",.1f,true);
    var Veneer=Mat("08 raked bay paper softly away from the worktable","aea185",.10f,true);
    var slab=ActualBlank();
    var a=EditorSceneManager.OpenScene(City);
    Stamp(a,out var ca,out var la);
    var early=All<ModelCityP0>(a).Single();
    var refSmall=Pick(a,"The actual reachable edge of the solid working table");
    var largeOld=Pick(a,"Overhead cut into the miniature model");
    var largeFace=Pick(a,"Creased thinner underside and layered front of the existing low canopy");
    Need(largeOld.enabled&&largeFace.enabled&&refSmall.GetComponent<Collider>()&&early.firstGateRegister,"frozen P4V canopy and real old working edge");
    var scope=new GameObject("P5A / one broken roof blank in the workshop and street").AddComponent<ModelCityFoldedProof>();
    var street=Put(early.city,"P5A L1 walk under the interrupted original roof stock",9,slab,new[]{Blue,Deep,Edge,Oak,Oxide},V(10.37f,0,12.113f),Quaternion.identity);
    var small=Put(refSmall.transform.parent,"P5A L0 model shares the exact street mesh and split pressure shoe",8,slab,new[]{Blue,Deep,Edge,Oak,Oxide},V(-37.797f,.962f,-2.378f),Quaternion.identity,.02f);
    var work=Put(refSmall.transform.parent,"P5A actual near desktop carries the working stock and two hold-downs",8,WorkspaceStock(),new[]{Plan,Edge,Oxide,Ink},Vector3.zero,Quaternion.identity);
    scope.replaced=new Renderer[]{largeOld,largeFace};scope.made=new Renderer[]{street,small,work};scope.exactBlank=small;scope.ForReview(true);
    Need(street.GetComponent<MeshFilter>().sharedMesh==small.GetComponent<MeshFilter>().sharedMesh&&street.sharedMaterials.SequenceEqual(small.sharedMaterials)&&
      Mathf.Abs(street.bounds.size.x/small.bounds.size.x-50)<.01f&&Mathf.Abs(street.bounds.size.y/small.bounds.size.y-50)<.01f&&
      small.bounds.max.y<1.06f&&small.bounds.min.x>refSmall.bounds.min.x&&small.bounds.max.x<refSmall.bounds.max.x,
      FormattableString.Invariant($"exact physical 50:1 counterpart on true reachable old bench: {street.bounds.size:F5} vs {small.bounds.size:F5}. actual bench {refSmall.bounds.min:F5}..{refSmall.bounds.max:F5}; new desk witness {small.bounds.min:F5}..{small.bounds.max:F5}; parent scale {refSmall.transform.parent.lossyScale:F5}"));
    string proof=Check(a,ca,la,547)+FormattableString.Invariant($"Shared {slab.vertexCount} vertices and 5 materials; actual outline {street.bounds.size:F4} / desktop {small.bounds.size:F4}. Roof stock lives in existing city cut. Original red leaf, register and square retained.\n");
    var b=EditorSceneManager.OpenScene(Pair);Stamp(b,out ca,out la);
    var pair=All<ModelCityQ056>(b).Single();var oldPanel=Pick(b,"Actual paper aperture back plane beyond playable floor");
    Need(oldPanel.enabled&&!oldPanel.GetComponent<Collider>()&&pair.sun.bridgeSurface.Length==1,"remove only previous non-solid screen, not the gate");
    var recv=All<ModelCityCenteredPaperReceiver>(b).Single();
    var far=new GameObject("P5A / paper turns from the light into the real north working room").AddComponent<ModelCityFoldedProof>();
    var r1=Put(far.transform,"P5A lit stock widens below the actual east projection into a second pleat",0,Receiver(),new[]{recv.curl.sharedMaterial,Edge},Vector3.zero,Quaternion.identity);
    var r2=Put(far.transform,"P5A original north opening reads as an open-sided section, not a flat end panel",0,NorthApron(),new[]{Veneer,Plan,Edge,Oak},Vector3.zero,Quaternion.identity);
    far.replaced=new Renderer[]{oldPanel};far.made=new Renderer[]{r1,r2};far.actualReceiver=r1;far.northThreshold=r2;far.ForReview(true);
    Need(r1.bounds.max.y<3.60f&&r1.bounds.min.x>110.14f&&oldPanel.transform.parent&&
      All<ModelCityNorthFoldedOptics>(b).Length==1&&All<ModelCityBeyond>(b).Length==1,
      "same shadow support, actual source, north mirror and exterior stay independent");
    proof+=Check(b,ca,la,429)+"One old non-solid view obstruction exchanged for a fitted open paper section. The existing low light meets an attached second pleat, all original support and lamp state retained.\n";
    PlayerSettings.bundleVersion="0.99.0";AssetDatabase.SaveAssets();File.WriteAllText("qa/p5a-build-seal.txt",proof);EditorApplication.Exit(0);
 }catch(Exception e){Debug.LogException(e);Directory.CreateDirectory("qa");File.WriteAllText("qa/p5a-build-error.txt",e.ToString());EditorApplication.Exit(94);}}
}
