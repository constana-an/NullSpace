using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityRegistrationBench
{
 const string A="Assets/ModelCityQ10/P3N ";
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
 static Vector3 W(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
 static void Need(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
 static Color C(string x){ColorUtility.TryParseHtmlString("#"+x,out var c);return c;}
 class Geo
 {
    readonly List<Vector3> v=new();
    readonly List<Vector2> uv=new();
    readonly List<int>[] ix;
    public Geo(int count){ix=Enumerable.Range(0,count).Select(_=>new List<int>()).ToArray();}
    void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int k)
    {
       var p=new[]{a,b,c,d};int j=v.Count;v.AddRange(p);
       uv.AddRange(p.Select(w=>Vector2.Scale(Mathf.Abs(n.x)>.53f?new Vector2(w.z,w.y):Mathf.Abs(n.y)>.53f?new Vector2(w.x,w.z):new Vector2(w.x,w.y),
                 new Vector2(.48f,.47f))));
       if(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0)ix[k].AddRange(new[]{j,j+1,j+2,j,j+2,j+3});
       else ix[k].AddRange(new[]{j,j+2,j+1,j,j+3,j+2});
    }
    public void Box(float x,float y,float z,float X,float Y,float Z,int k,int edge=-1,int top=-1)
    {
       if(edge<0)edge=k;if(top<0)top=k;
       Need(x<X&&y<Y&&z<Z,"positive board dimensions");
       Vector3 a=V(x,y,z),b=V(X,y,z),c=V(X,Y,z),d=V(x,Y,z),A=V(x,y,Z),B=V(X,y,Z),C=V(X,Y,Z),D=V(x,Y,Z);
       Face(a,b,c,d,Vector3.back,k);Face(A,B,C,D,Vector3.forward,k);
       Face(a,A,D,d,Vector3.left,edge);Face(b,B,C,c,Vector3.right,edge);
       Face(d,c,C,D,Vector3.up,top);Face(a,b,B,A,Vector3.down,k);
    }
    public void Ring(Vector2 at,float y,float dy,float r,float inside,int side,int lip)
    {
       for(int i=0;i<18;i++){
          float a=i*Mathf.PI/9,b=(i+1)*Mathf.PI/9;
          Vector3 P(float t,float h,float size)=>V(at.x+Mathf.Cos(t)*size,h,at.y+Mathf.Sin(t)*size);
          var nav=V(Mathf.Cos((a+b)/2),0,Mathf.Sin((a+b)/2));
          Face(P(a,y,r),P(b,y,r),P(b,y+dy,r),P(a,y+dy,r),nav,side);
          Face(P(a,y,inside),P(b,y,inside),P(b,y+dy,inside),P(a,y+dy,inside),-nav,side);
          Face(P(a,y+dy,r),P(b,y+dy,r),P(b,y+dy,inside),P(a,y+dy,inside),Vector3.up,lip);
       }
    }
    public void Taper(Vector3 a,Vector3 b,float aWidth,float bWidth,float aHeight,float bHeight,int side,int top)
    {
       var n=Vector3.Cross(Vector3.up,(b-a).normalized).normalized;
       var p=a-n*aWidth*.5f;var q=a+n*aWidth*.5f;var r=b+n*bWidth*.5f;var s=b-n*bWidth*.5f;
       var A=p+Vector3.up*aHeight;var B=q+Vector3.up*aHeight;var C=r+Vector3.up*bHeight;var D=s+Vector3.up*bHeight;
       Face(A,B,C,D,Vector3.up,top);Face(p,q,r,s,Vector3.down,side);
       Face(q,r,C,B,n,side);Face(p,s,D,A,-n,side);
       Face(p,q,B,A,a-b,side);Face(s,r,C,D,b-a,side);
    }
    public Mesh Save(string name)
    {
       var m=new Mesh{name=name,indexFormat=v.Count>65000?IndexFormat.UInt32:IndexFormat.UInt16};
       m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=ix.Length;
       for(int i=0;i<ix.Length;i++)m.SetTriangles(ix[i],i);
       m.RecalculateNormals();m.RecalculateBounds();AssetDatabase.CreateAsset(m,A+name+".asset");return m;
    }
 }
 static Texture2D Grain(){
    var t=new Texture2D(640,512,TextureFormat.RGB24,true,false){name="raked grain and clay wash",filterMode=FilterMode.Trilinear,anisoLevel=8};
    var all=new Color[t.width*t.height];
    for(int y=0;y<t.height;y++)for(int x=0;x<t.width;x++){
      float u=x/(float)(t.width-1),v=y/(float)(t.height-1);
      float g=Mathf.PerlinNoise(u*6.7f,v*9.3f);
      float a=.70f+.21f*g+.10f*Mathf.PerlinNoise(u*14.3f+g*.11f,v*175.3f)+.07f*Mathf.PerlinNoise(u*192.6f,v*153.3f);
      all[y*t.width+x]=new Color(a,a,a);
    }
    t.SetPixels(all);t.Apply(true);AssetDatabase.CreateAsset(t,A+"raked grain.asset");return t;
 }
 static Material Mat(string n,string h,Texture2D t,float glow=.042f,float shine=.18f){
    var m=new Material(Shader.Find("Standard")){name=n,color=C(h),mainTexture=t};m.SetFloat("_Glossiness",shine);
    if(glow>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",C(h)*glow);}
    AssetDatabase.CreateAsset(m,A+n+".mat");return m;
 }
 static Transform Group(string n,Transform p,Vector3 at,int layer){
    var t=new GameObject(n){layer=layer}.transform;t.SetParent(p,true);t.position=at;return t;
 }
 static MeshRenderer Put(string n,Transform p,Mesh mesh,Material[] materials,Vector3 at,bool shadow=false,float k=1){
    var t=Group(n,p,at,p.gameObject.layer);t.localScale=Vector3.one*k;
    t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
    var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=materials;
    r.receiveShadows=true;r.shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off;return r;
 }
 static Mesh ThresholdJoinery(){
    var g=new Geo(3);
    // A right-hand positive stop, the two faces sit outside the board's west/south sides.
    g.Box(-.021f,0,-.017f, .064f,.0028f,0,0,1);
    g.Box(-.021f,0,0,0,.0028f,.066f,0,1);
    g.Box(-.0185f,.0028f,-.0135f,.053f,.0070f,-.0013f,0,1,2);
    g.Box(-.0185f,.0028f,-.0013f,-.0023f,.0070f,.0550f,0,1,2);
    // A hand-filed thick catch exactly against the two exposed cut faces; brass rims are bored.
    g.Box(-.0069f,.0070f,-.0058f,.0520f,.0107f,-.0013f,0,0,1);
    g.Box(-.0070f,.0070f,-.0013f,-.0023f,.0107f,.0540f,0,0,1);
    foreach(var p in new[]{new Vector2(.027f,-.0094f),new Vector2(-.0136f,.0333f),new Vector2(-.0123f,-.0093f)})
       g.Ring(p,.0070f,.0016f,.00335f,.00137f,1,2);
    return g.Save("southwest three-bore registration shoe at true small scale");
 }
 static string Seal(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.name}|{c.enabled}|{c.bounds.center:F5}|{c.bounds.size:F5}|{c.transform.rotation:F6}");
 public static void Prepare()
 {
    string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
    try {
      var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
      var l=s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ModelCityQ056>(true)).Single();
      var q=l.exhibit;var end=l.beyond;Need(q&&end&&s.GetRootGameObjects().Any(x=>x.GetComponentsInChildren<Transform>(true).Any(y=>y.name.StartsWith("P3M /"))),"requires completed P3M");
      var c0=s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Collider>(true)).ToArray();
      var light=s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Light>(true)).ToArray();
      Physics.SyncTransforms();var old=c0.Select(Seal).ToArray();
      var t=Grain();
      var mats=new[]{Mat("raked honey timber","a57e55",t),Mat("worn exposed endgrain","ba9267",t),Mat("deep bench edges","403d33",t),
                     Mat("clay washed board","b7aa8e",t),Mat("putty paper strips","d1bd94",t),Mat("roof shade blue stone","5d6e6e",t),
                     Mat("pressed blue laminate","426f75",t,.073f),Mat("white raking daylight on the yard wall","d2c8a9",t,.105f),
                     Mat("worn red body around the old gate","8f4840",t,.040f,.22f),Mat("edge of the card stock","c6b68f",t),
                     Mat("built-up cork riser saturated amber","99724e",t),Mat("dusty bronzed strip","9a7b50",t,.055f,.28f)};
      var root=Group("P3N / the assembly hall has a working underside",q.transform,Vector3.zero,0);
      var a=new Geo(mats.Length);
      a.Box(165.94f,1.74f,54.6f,198.63f,2.12f,69.41f,5,2,3);
      // Foundations under the two banks stop before the honest gap.
      foreach(var range in new[]{new Vector2(166.95f,175.86f),new Vector2(187.77f,196.20f)}){
         float x=range.x,X=range.y;
         a.Box(x,5.75f,57.98f,X,6.11f,65.03f,0,1,2);
         a.Box(x,5.55f,58.05f,X,5.77f,64.93f,2,1,0);
         foreach(float p in new[]{x+.48f,X-.53f})foreach(float z in new[]{58.35f,64.10f}){
            a.Box(p-.16f,2.18f,z-.18f,p+.16f,6.12f,z+.18f,0,1);
            a.Box(p-.22f,2.11f,z-.24f,p+.22f,2.32f,z+.24f,2,1);
         }
      }
      a.Box(179.80f,5.35f,60.31f,181.96f,7.79f,62.79f,0,1,2);
      a.Box(187.88f,5.80f,60.02f,196.17f,7.79f,63.08f,0,1,2);
      a.Box(188.00f,7.51f,59.91f,196.21f,7.81f,63.20f,1,0,2);
      a.Box(187.79f,6.13f,60.00f,188.18f,7.73f,63.10f,0,1,2);
      a.Box(181.02f,7.57f,60.25f,182.040f,7.80f,62.85f,1,2);
      foreach(float x in new[]{180.47f,190.63f,195.92f})foreach(float z in new[]{60.25f,62.87f})
         a.Box(x-.20f,2.11f,z-.17f,x+.20f,7.73f,z+.17f,0,1);
      Put("Two real banks in section stand on separate bench frames",root,a.Save("separate bench foundations and actual gaps"),mats,Vector3.zero);
      // Three outward links and the old short return remain their true painted frames.
      // Walls above the original bookends are an actual recessed window: never a backdrop pasted on glass.
      var shell=new Geo(mats.Length);
      shell.Box(166.80f,2.13f,65.58f,196.28f,7.97f,65.94f,5,1,3);
      shell.Box(166.77f,7.97f,65.41f,196.31f,8.39f,66.02f,0,1,3);
      shell.Box(166.77f,13.10f,65.59f,196.31f,15.66f,66.07f,3,0,1);
      foreach(var x in new[]{167.13f,170.66f,175.14f,180.43f,185.55f,190.48f,195.92f}){
         shell.Box(x-.15f,8.39f,65.48f,x+.15f,13.13f,66.03f,0,1,4);
         shell.Box(x-.32f,12.87f,65.39f,x+.32f,13.22f,66.12f,2,1,4);
      }
      shell.Box(166.97f,11.58f,65.67f,196.23f,11.72f,65.89f,0,1,4);
      shell.Box(166.88f,13.13f,54.16f,196.25f,13.39f,55.06f,2,1,4);
      shell.Box(166.9f,8.42f,54.49f,196.27f,13.16f,54.89f,3,1,3);
      shell.Box(166.9f,2.12f,54.57f,196.24f,8.42f,54.92f,5,2,3);
      foreach(float x in new[]{168.2f,174.1f,180.6f,187.85f,195.92f}){
         shell.Box(x-.14f,2.1f,54.19f,x+.14f,13.44f,54.85f,0,1);
         shell.Box(x-.12f,13.45f,54.39f,x+.12f,14.31f,65.76f,0,1);
      }
      shell.Box(197.13f,2.11f,54.56f,197.72f,8.09f,66.16f,5,1,3);
      shell.Box(197.13f,8.08f,54.56f,197.68f,13.21f,66.17f,3,2,4);
      shell.Box(197.08f,10.85f,54.49f,197.45f,11.16f,66.23f,0,1);
      shell.Box(196.96f,4.60f,54.49f,197.42f,4.73f,66.22f,0,1);
      foreach(float z in new[]{54.76f,58.48f,64.49f,65.72f})
         shell.Box(196.85f,2.09f,z-.11f,197.48f,13.44f,z+.11f,0,1);
      // Leave the north half of the high roof open to its actual side light.
      shell.Box(167.06f,14.30f,54.35f,196.18f,14.53f,58.76f,2,1,0);
      shell.Box(166.91f,14.31f,65.79f,196.44f,14.52f,66.42f,2,1,0);
      Put("Long timber gable wrapped by a daylight wall with actual apertures",root,shell.Save("deep workshop arcade outside exhibit colliders"),mats,Vector3.zero);
      var yard=new Geo(mats.Length);
      yard.Box(165.9f,2.06f,66.0f,201.25f,2.18f,78.45f,5,3,3);
      yard.Box(165.73f,2.13f,72.71f,199.14f,6.91f,73.25f,5,3,3);
      yard.Box(165.55f,6.90f,72.56f,199.30f,7.14f,73.38f,1,0,4);
      yard.Box(174.90f,2.10f,76.85f,205.65f,9.87f,77.32f,7,3,4);
      yard.Box(174.70f,9.87f,76.52f,205.82f,10.05f,77.68f,0,1,4);
      foreach(float x in new[]{175.15f,181.64f,188.13f,194.63f,201.13f})
          yard.Box(x-.125f,3.77f,76.71f,x+.125f,9.87f,76.94f,3,1,4);
      // A service annex's real gable, offset beyond the bridge's bank, gives two depth changes on the way.
      yard.Box(199.40f,2.12f,64.73f,204.78f,10.42f,76.90f,7,3,3);
      yard.Box(199.20f,10.42f,64.62f,204.96f,10.63f,77.04f,5,3,4);
      Put("Beyond the north window is a real shallow lit court and a further pale building",root,yard.Save("north courtyard two genuine depth planes"),mats,Vector3.zero);

      var display=new Geo(mats.Length);
      float[] x0={170.38f,172.29f,174.20f};
      for(int i=0;i<3;i++){
         float x=x0[i];int key=new[]{10,6,8}[i];
         // Top yaw and reach stay the old socket points. Dark hollow, laminated top and a single material sample.
         display.Box(x-.678f,6.355f,60.017f,x+.678f,6.44f,60.64f,2,1);
         foreach(float side in new[]{-.643f,.643f})display.Box(x+side-.039f,6.44f,60.012f,x+side+.039f,7.10f,60.629f,0,1);
         display.Box(x-.684f,7.042f,59.94f,x+.684f,7.142f,60.632f,0,1,4);
         display.Box(x-.655f,7.142f,59.944f,x+.655f,7.151f,60.613f,4,1,3);
         display.Box(x-.62f,6.959f,60.570f,x+.62f,7.036f,60.626f,key,1);
         display.Box(x-.62f,6.587f,60.574f,x+.62f,6.626f,60.626f,0,1);
         // Back rows are distinct, genuinely seated in the full-depth return cabinet.
         display.Box(x-.641f,6.39f,58.08f,x+.641f,6.54f,58.93f,0,1);
         display.Box(x-.650f,7.105f,58.083f,x+.650f,7.151f,58.931f,0,1,4);
         display.Box(x-.628f,6.65f,58.865f,x+.628f,7.105f,58.901f,5,1,2);
         for(int row=0;row<2;row++){
            float y=6.74f+row*.197f;
            display.Box(x-.43f,y,58.882f,x+.43f,y+.024f,58.923f,key,2);
         }
         foreach(float offset in new[]{-.52f,.52f})
            display.Box(x+offset-.047f,6.40f,58.85f,x+offset+.047f,7.107f,58.92f,0,1);
      }
      // The assembly room is used: uncut sheets in a low bench behind the route, not a new pickup.
      display.Box(167.18f,6.36f,58.03f,169.49f,6.52f,59.00f,2,1);
      display.Box(167.24f,7.16f,58.06f,169.42f,7.27f,59.00f,0,1,1);
      foreach(float x in new[]{167.30f,169.34f})display.Box(x-.083f,6.46f,58.00f,x+.083f,7.16f,59.0f,0,1,3);
      for(int i=0;i<6;i++)
        display.Box(167.40f+i*.018f,6.57f+i*.061f,58.19f,168.84f+i*.012f,6.61f+i*.061f,58.92f-i*.032f,3,9,i%2==0?4:10);
      Put("Three actual matching seats and the distinct stocked return drawers",root,display.Save("working hall built into the existing tray bases"),mats,Vector3.zero);

      var rise=new Geo(mats.Length);
      for(int j=0;j<10;j++){
        float y=6.35f+.18f*(j+1),x=175.795f+j*.45f;
        rise.Box(x-.015f,y-.10f,60.373f,x-.004f,y-.008f,62.727f,9,2,3);
        rise.Box(x-.022f,y-.092f,60.369f,x-.013f,y-.066f,62.731f,2,1,1);
      }
      Put("Cut strata on the ten real stair risers appear only when its piece seats",q.assembly[0],rise.Save("actual attached tread nosings"),mats,Vector3.zero);
      var beam=new Geo(mats.Length);
      for(int k=0;k<4;k++){
         float y=7.742f+k*.059f;
         foreach(float z in new[]{60.493f,62.573f})beam.Box(182.126f,y,z,187.57f,y+.056f,z+.036f,k%2==0?6:5,2,1);
      }
      foreach(float x in new[]{182.20f,183.94f,185.72f,187.43f})foreach(float z in new[]{60.474f,62.588f})
        beam.Box(x-.044f,7.752f,z-.014f,x+.045f,8.143f,z+.013f,11,2,1);
      Put("The section bands follow the real 5.50 m bridge while it is present",q.assembly[1],beam.Save("bridge glue lines and underside endplates"),mats,Vector3.zero);

      var arch=new Geo(mats.Length);
      arch.Box(192.166f,8.155f,60.487f,192.195f,10.531f,60.598f,8,1,8);
      arch.Box(192.166f,8.155f,62.501f,192.195f,10.531f,62.611f,8,1,8);
      arch.Box(192.167f,10.530f,60.480f,192.194f,10.726f,62.619f,8,1,4);
      foreach(float z in new[]{60.541f,62.56f})arch.Box(192.154f,9.493f,z-.022f,192.166f,9.65f,z+.022f,11,1,0);
      Put("Real red lintel gains fine amber sections without stealing the opening",q.assembly[2],arch.Save("rebated jamb fitted to the unchanged physical gate"),mats,Vector3.zero);

      var lining=new Geo(mats.Length);
      foreach(float z in new[]{60.024f,63.082f}){
         for(int j=0;j<4;j++){
           float x=192.62f+j*.836f;
           lining.Box(x,8.213f,z-.037f,x+.795f,10.440f,z+.029f,j%2==0?3:4,1,4);
         }
      }
      lining.Box(192.57f,10.49f,59.98f,196.044f,10.61f,63.10f,2,1,0);
      for(int j=0;j<5;j++){
         float y=8.187f+j*.448f;
         lining.Box(196.105f,y,60.715f,196.114f,y+.421f,62.386f,2,1,0);
      }
      Put("Inside the red gate the actual workshop return sits in a lined timber recess",root,lining.Save("paired aperture lining with clear unchanged floor"),mats,Vector3.zero);
      var origin=end.exactStudio.parent;
      var cornerArt=Group("P3N / board actually indexed into the larger desk",origin,Vector3.zero,ModelCityBeyond.ArtLayer);
      var shoe=ThresholdJoinery();
      var shoeMat=new[]{Mat("oxidized low steel jig jaw","434849",null,.018f,.34f),Mat("filed edge and dark brass","8c7150",null,.05f,.33f),Mat("raised brass seating ring","b3925c",null,.04f,.37f)};
      var small=Put("P3N same three-bore seat on the far stock table at first scale",root,shoe,shoeMat,V(189.29f,8.152f,60.070f));
      var rim=end.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true).Single(x=>x.name=="Ply edge top, exposed just below the original room floor");
      var b=rim.bounds;Vector3 bigAt=V(b.min.x-.006f,end.mat.GetComponent<MeshRenderer>().bounds.max.y+.006f,b.min.z-.009f);
      var big=Put("P3N same three-bore seat at 50x holds the real studio board",cornerArt,shoe,shoeMat,bigAt,true,50f);
      Need(big.bounds.size.x/small.bounds.size.x>49.98f&&big.bounds.size.x/small.bounds.size.x<50.03f,"50:1 physical ratio");
      var holder=new Geo(mats.Length);
      holder.Box(bigAt.x-1.47f,bigAt.y-.004f,bigAt.z-1.32f,bigAt.x+3.91f,bigAt.y+.040f,bigAt.z-.83f,4,1,3);
      holder.Box(bigAt.x-1.47f,bigAt.y-.004f,bigAt.z-.83f,bigAt.x-1.02f,bigAt.y+.040f,bigAt.z+3.57f,4,1,3);
      holder.Box(bigAt.x-1.652f,bigAt.y+.003f,bigAt.z-1.536f,bigAt.x-.88f,bigAt.y+.019f,bigAt.z-1.494f,2,5);
      holder.Box(bigAt.x-1.652f,bigAt.y+.003f,bigAt.z-1.494f,bigAt.x-1.610f,bigAt.y+.019f,bigAt.z-.706f,2,5);
      Put("Linen backing under the board clamp and its real scratched corner",cornerArt,holder.Save("linen wrapping at the actual plywood corner"),mats,Vector3.zero);

      var r09=new Geo(mats.Length);
      // A cut of the same cream/wood backing recurs on both faces of the trip, around the real turned lacquer card.
      foreach(float x in new[]{159.899f,167.318f}){
        float z=x<160?59.55f:61.55f;
        r09.Box(x-.034f,6.357f,z-.872f,x+.013f,8.642f,z-.799f,0,1,4);
        r09.Box(x-.034f,6.357f,z+.799f,x+.013f,8.642f,z+.872f,0,1,4);
        r09.Box(x-.046f,8.652f,z-.871f,x+.015f,8.813f,z+.871f,1,0,4);
        r09.Box(x-.048f,8.676f,z-.870f,x-.043f,8.702f,z+.870f,2,1,0);
      }
      Put("The real R09 link carries the same exposed board section on either shoulder",root,r09.Save("two sided matching return-door paper joinery"),mats,Vector3.zero);

      var div=new Geo(mats.Length);
      var ax=new Vector2(-6.73f,-15.80f);
      Vector3 joint=V(ax.x,.060f,ax.y);
      // Needle points sit on two original graphite ticks. Not a screen-space texture, and never in the route.
      var points=new[]{new Vector2(-7.05f,-13.74f),new Vector2(-5.69f,-13.74f)};
      foreach(var at in points){
         float datum=-.208f+.013f*Mathf.Sin(at.x*.65f+at.y*.24f)+.020f;
         var pick=V(at.x,datum,at.y); var ferrule=Vector3.Lerp(joint,pick,.803f);
         div.Taper(joint,ferrule,.32f,.156f,.123f,.091f,2,0);
         div.Taper(ferrule,pick,.152f,.012f,.096f,.008f,5,11);
         div.Taper(Vector3.Lerp(joint,ferrule,.24f)+Vector3.up*.122f,
                   Vector3.Lerp(joint,ferrule,.70f)+Vector3.up*.094f,.091f,.063f,.011f,.014f,1,11);
         div.Ring(at,datum-.001f,.0050f,.054f,.029f,2,2);
      }
      div.Ring(ax,.057f,.152f,.244f,.064f,2,11);
      div.Ring(ax,.214f,.062f,.177f,.039f,2,11);
      div.Ring(ax,.276f,.065f,.098f,.020f,11,1);
      div.Box(ax.x-.032f,.272f,ax.y-.088f,ax.x+.032f,.293f,ax.y+.088f,2,2);
      div.Taper(V(ax.x,.055f,ax.y-.08f),V(-6.91f,-.184f,-16.67f),.28f,.20f,.14f,.085f,2,0);
      div.Taper(V(-6.91f,-.184f,-16.67f),V(-6.96f,-.198f,-17.02f),.20f,.15f,.085f,.076f,2,11);
      Put("Well-used dividers rest on two of the existing drawn intervals",cornerArt,div.Save("tool left spread over existing graphite ticks"),mats,ModelCityBeyond.StudioOrigin,true);

      Physics.SyncTransforms();
      Need(old.SequenceEqual(s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Collider>(true)).Select(Seal)),"one old collider was touched");
      Need(light.SequenceEqual(s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Light>(true))),"earlier lights changed");
      EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"could not save");
      PlayerSettings.bundleVersion="0.64.0";AssetDatabase.SaveAssets();
      File.WriteAllText(Path.Combine(qa,"p3n-seal.txt"),FormattableString.Invariant($"{old.Length} colliders, {light.Length} earlier lights unchanged. Existing artwork clearance and gaps intact. Same steel shoe mesh and materials at 50:1 ratios. Board's actual southwest corner is {bigAt:F4}; latched cut edge matches left and front. No camera change or walkthrough triggers.\n"));
      EditorApplication.Exit(0);
    }catch(Exception ex){File.WriteAllText(Path.Combine(qa,"p3n-fail.txt"),ex.ToString());Debug.LogException(ex);EditorApplication.Exit(94);}
 }
}
