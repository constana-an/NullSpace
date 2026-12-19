using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityPaperDryingCourt
{
 const string A="Assets/ModelCityQ056/P3O ";
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
 static Vector2 U(float z,float y)=>new(z,y);
 static void Need(bool b,string n){if(!b)throw new InvalidOperationException(n);}
 class Geo
 {
    readonly List<Vector3> v=new();
    readonly List<Vector2> uv=new();
    readonly List<int>[] ids=Enumerable.Range(0,12).Select(_=>new List<int>()).ToArray();
    public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 axis,int k,bool doubled=false)
    {
       var all=new[]{a,b,c,d};int j=v.Count;v.AddRange(all);
       uv.AddRange(all.Select(p=>Mathf.Abs(axis.x)>.51f?new Vector2(p.z*.43f,p.y*.56f):Mathf.Abs(axis.y)>.51f?new Vector2(p.x*.44f,p.z*.49f):new Vector2(p.x*.44f,p.y*.47f)));
       var order=Vector3.Dot(Vector3.Cross(b-a,c-a),axis)>0?new[]{j,j+1,j+2,j,j+2,j+3}:new[]{j,j+2,j+1,j,j+3,j+2};
       ids[k].AddRange(order);
       if(doubled)ids[k].AddRange(order.Reverse());
    }
    public void B(float x,float y,float z,float X,float Y,float Z,int k,int trim=-1,int top=-1)
    {
       if(trim<0)trim=k;if(top<0)top=k;
       Need(x<X&&y<Y&&z<Z,$"positive box {x}/{X} {y}/{Y} {z}/{Z}");
       var a=V(x,y,z);var b=V(X,y,z);var c=V(X,Y,z);var d=V(x,Y,z);
       var A=V(x,y,Z);var B=V(X,y,Z);var C=V(X,Y,Z);var D=V(x,Y,Z);
       Face(a,b,c,d,Vector3.back,k);Face(A,B,C,D,Vector3.forward,k);
       Face(a,A,D,d,Vector3.left,trim);Face(b,B,C,c,Vector3.right,trim);
       Face(d,c,C,D,Vector3.up,top);Face(a,b,B,A,Vector3.down,k);
    }
    public void XPrism(float x,float X,Vector2 a,Vector2 b,Vector2 c,Vector2 d,int shell,int inner){
       Vector3 P(float q,Vector2 v)=>V(q,v.y,v.x);
       Face(P(x,a),P(x,b),P(x,c),P(x,d),Vector3.left,shell);
       Face(P(X,a),P(X,b),P(X,c),P(X,d),Vector3.right,shell);
       var v=new[]{a,b,c,d};
       for(int i=0;i<4;i++){
          var w=v[i];var e=v[(i+1)%4];var n=V(0,w.x-e.x,e.y-w.y).normalized;
          Face(P(x,w),P(x,e),P(X,e),P(X,w),n,inner);
       }
    }
    public void Link(Vector3 p,Vector3 q,float r,int k,float rw=1)
    {
       var a=(q-p).normalized;var f=Vector3.Cross(a,Vector3.up).normalized;if(f.sqrMagnitude<.1f)f=Vector3.right;
       var u=Vector3.Cross(f,a).normalized;
       Vector3 P(Vector3 o,int j)=>o+(Mathf.Cos(j*Mathf.PI/5)*f+Mathf.Sin(j*Mathf.PI/5)*u*rw)*r;
       for(int j=0;j<10;j++)Face(P(p,j),P(p,j+1),P(q,j+1),P(q,j),(P(q,j)-q).normalized,k);
    }
    public Mesh Save(string n){
       var m=new Mesh{name=n,indexFormat=v.Count>=65000?IndexFormat.UInt32:IndexFormat.UInt16};
       m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=ids.Length;
       for(int i=0;i<ids.Length;i++)m.SetTriangles(ids[i],i);
       m.RecalculateNormals();m.RecalculateBounds();AssetDatabase.CreateAsset(m,A+n+".asset");return m;
    }
 }
 static Texture2D Fibre(bool paper){
    var t=new Texture2D(768,640,TextureFormat.RGB24,true,false){name=paper?"paper fibre":"chalk-rendered stock",anisoLevel=8,filterMode=FilterMode.Trilinear};
    var px=new Color[t.width*t.height];
    for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
      float x=i/(float)t.width,y=j/(float)t.height;float k=Mathf.PerlinNoise(x*6.2f,y*6.3f);
      float a=.74f+.12f*k+.095f*Mathf.PerlinNoise(x*(paper?139:14),y*(paper?21:45))+.055f*Mathf.PerlinNoise(x*252,y*224);
      px[j*t.width+i]=new Color(a,a,a);
    }
    t.SetPixels(px);t.Apply(true);AssetDatabase.CreateAsset(t,A+t.name+".asset");return t;
 }
 static Material M(string n,string h,Texture2D t,float e=.056f,float g=.18f){
    ColorUtility.TryParseHtmlString("#"+h,out var c);
    var m=new Material(Shader.Find("Standard")){name=n,mainTexture=t,color=c};
    m.SetFloat("_Glossiness",g);
    if(e>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*e);}
    AssetDatabase.CreateAsset(m,A+n+".mat");return m;
 }
 static Transform G(string n,Transform parent=null){
    var p=new GameObject(n).transform;if(parent)p.SetParent(parent,true);return p;
 }
 static MeshRenderer Put(string n,Mesh m,Material[] a,Transform parent,bool shadow=false)
 {
    var p=G(n,parent);p.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
    var r=p.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=a;r.receiveShadows=true;
    r.shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off;return r;
 }
 static void XWall(Geo g,Bounds b,float z0,float z1,float cap,int baseM,int garnish)
 {
    g.B(b.min.x,b.min.y,b.min.z,b.max.x,cap,b.max.z,baseM,garnish);
    g.B(b.min.x,cap,b.min.z,b.max.x,b.max.y,z0,baseM,garnish);
    g.B(b.min.x,cap,z1,b.max.x,b.max.y,b.max.z,baseM,garnish);
 }
 static void DryingSheet(Geo g,float ax,float az,float y,float w,float h,float turn,int pigment,float curl)
 {
    Vector3 origin=V(ax,y,az), right=V(Mathf.Cos(turn),0,Mathf.Sin(turn)),n=Vector3.Cross(right,Vector3.up);
    Vector3 P(float u,float v){
       float wave=Mathf.Sin(u*4.55f+v*3.38f)+.29f*Mathf.Sin(u*10.12f+v*7.96f);
       float lower=(.030f*Mathf.Sin(u*9.7f)+.018f*Mathf.Sin(u*18.2f))*v*v;
       return origin+right*((u-.5f)*w+.065f*v*v)+Vector3.down*(h*(v+lower))+n*(wave*curl*.64f*v*v+.013f*Mathf.Sin(u*9.2f));}
    for(int j=0;j<22;j++)for(int i=0;i<28;i++){
       float x=i/28f,u=(i+1)/28f,z=j/22f,v=(j+1)/22f;
       bool hem=i==0||i==27||j==0||j==21;
       var a=P(x,z);var b=P(u,z);var c=P(u,v);var d=P(x,v);
       var del=n*.0105f;
       // Two separated fibre surfaces, independently outward-facing. Sharing vertices with reverse
       // triangles would average their normals to zero and make the sheet shimmer in motion.
       bool mark=pigment==2&&(Mathf.FloorToInt(ax+az)%2==0)&&
          (i==5&&(j>=4&&j<=17)||j==17&&(i>=6&&i<=10)||j==4&&(i>=6&&i<=8));
       g.Face(a+del,b+del,c+del,d+del,n,hem?4:mark?6:pigment);
       g.Face(a-del,b-del,c-del,d-del,-n,hem?4:pigment);
       if(i==0)g.Face(a-del,a+del,d+del,d-del,-right,4);
       if(i==27)g.Face(b-del,b+del,c+del,c-del,right,4);
    }
    g.Link(P(0,0)+Vector3.up*.038f,P(1,0)+Vector3.up*.038f,.037f,7);
    foreach(float p in new[]{.08f,.91f})g.Link(P(p,0)+Vector3.up*.082f,P(p,.060f),.055f,8,.55f);
 }
 static string CS(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.enabled}|{c.isTrigger}|{c.gameObject.layer}|{c.bounds.min:F5}|{c.bounds.max:F5}|{c.transform.rotation:F6}");
 static string LS(Light l)=>FormattableString.Invariant($"{l.GetInstanceID()}|{l.type}|{l.enabled}|{l.intensity:F6}|{l.color}|{l.shadows}|{l.transform.position:F5}|{l.transform.rotation:F6}");

 public static void Prepare()
 {
    var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
    try {
      var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
      var roots=s.GetRootGameObjects();var l=roots.SelectMany(r=>r.GetComponentsInChildren<ModelCityQ056>(true)).Single();
      var a=roots.SelectMany(r=>r.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
      MeshRenderer Find(string name)=>a.Single(r=>r.name==name);
      Physics.SyncTransforms();
      var cs=roots.SelectMany(r=>r.GetComponentsInChildren<Collider>(true)).Select(CS).ToArray();
      var ls=roots.SelectMany(r=>r.GetComponentsInChildren<Light>(true)).Select(LS).ToArray();
      Need(l.beyond&&l.exhibit&&Find("P3N same three-bore seat at 50x holds the real studio board"),"actual P3N baseline");
      var p=Fibre(true);var f=Fibre(false);
      Material[] m={M("warm paper courtyard limestone","c0aa85",f),M("chalky faces in daylight","d3c5a4",f,.088f),
           M("white linen beside the optical well","e0cdc1",p,.097f),M("quiet smoked oak","705b46",f),
           M("exposed warm paper grain","d1aa7a",p,.067f),M("pressed blue clay in deep shade","56717a",f),
           M("pressed sheets of olive paper","8e9a79",p,.085f),M("soot dark metal frame","3c4c4a",null,.027f,.24f),
           M("old brown copper grip","a08056",f,.052f,.28f),M("washed oxide paper","a8564d",p,.071f),
           M("near turned brown brick","9a7359",f,.056f),M("far clear warm wall catching skylight","dac4a1",p,.13f)};

      var glass=G("P3O / three real recesses behind the glass study");
      var far=Find("Far tall workshop return");var g0=far.bounds;
      Need(far.enabled&&far.GetComponent<BoxCollider>()&&Mathf.Abs(g0.min.x-110.83f)<.003f,"retain the physical Q05 wall");
      far.enabled=false;
      var face=new Geo();
      XWall(face,g0,33.04f,41.29f,1.66f,5,1);
      face.B(g0.min.x,5.95f,33.04f,g0.max.x,g0.max.y,41.29f,0,1);
      face.B(110.69f,1.575f,33.01f,111.36f,1.70f,41.36f,3,4,1);
      face.B(110.73f,5.925f,33.03f,111.35f,6.043f,41.33f,3,4,1);
      foreach(float z in new[]{33.03f,35.57f,38.61f,41.28f}){
         face.B(110.65f,1.66f,z-.09f,111.20f,5.997f,z+.09f,0,3,1);
         face.B(110.62f,5.79f,z-.143f,111.21f,6.11f,z+.143f,4,3,1);
      }
      face.B(110.82f,4.69f,33.029f,111.17f,4.809f,41.31f,7,3,4);
      face.B(110.57f,1.18f,28.74f,111.16f,1.34f,43.52f,0,3);
      Put("Q05 three actual recessed daylight cuts in the retained far wall",face.Save("Q05 folded section around the original frame"),m,glass,true);
      // Real depth through the apertures. This shelf run is behind the intact physics wall.
      var alcove=new Geo();
      alcove.B(111.11f,-1.66f,32.17f,116.05f,-1.39f,42.91f,0,4,1);
      alcove.B(115.93f,-1.39f,32.20f,116.45f,2.55f,42.94f,5,1,4);
      alcove.B(115.80f,2.45f,32.13f,116.62f,2.68f,42.97f,3,0,4);
      alcove.B(117.12f,-1.29f,33.15f,117.72f,5.53f,42.32f,11,0,1);
      alcove.B(116.94f,5.52f,33.12f,117.85f,5.719f,42.39f,5,3,1);
      alcove.B(115.31f,2.62f,33.4f,115.57f,6.21f,33.67f,3,4);
      alcove.B(115.31f,2.62f,40.72f,115.57f,6.21f,40.99f,3,4);
      alcove.B(115.24f,6.12f,33.37f,115.60f,6.30f,41.01f,3,4);
      for(int j=0;j<3;j++){
        float z=34.36f+j*2.75f;
        alcove.B(112.48f,.23f,z-.85f,114.55f,.397f,z+.92f,3,4);
        foreach(float x in new[]{112.59f,114.37f})foreach(float zz in new[]{z-.72f,z+.78f})
            alcove.B(x-.064f,-1.39f,zz-.065f,x+.064f,.43f,zz+.065f,3,4);
        for(int k=0;k<5;k++)alcove.B(112.70f+k*.045f,.414f+k*.067f,z-.36f+k*.018f,114.16f-k*.027f,.458f+k*.067f,z+.32f,4,3,j==1?6:2);
      }
      Put("Glass room distant beds and actual timber depth can be read through the fixed cuts",alcove.Save("Q05 warm real working bays beyond the gallery"),m,glass,true);
      var stained=new Geo();
      DryingSheet(stained,115.48f,35.79f,5.67f,1.90f,2.86f,Mathf.PI*.54f,2,.24f);
      DryingSheet(stained,115.52f,37.90f,5.63f,1.64f,2.42f,Mathf.PI*.49f,6,.18f);
      DryingSheet(stained,115.46f,39.97f,5.64f,1.72f,2.72f,Mathf.PI*.53f,2,.25f);
      Put("P3O cut paper hung behind the actual Q05 windows",stained.Save("first dry rack with suspended fibres and real clamps"),m,glass,true).receiveShadows=false;

      var light=G("P3O / working daylight leads into the optical well");
      var tower=Find("Open central court west shadow tower");var tb=tower.bounds;
      Need(tower.enabled&&tower.GetComponent<BoxCollider>()&&tb.max.x<105.68f&&tb.min.z>51.97f,"keep actual side tower collider");
      var oldEdge=Find("Exposed paler cut edge on the end of the west card");
      Need(!oldEdge.GetComponent<Collider>()&&oldEdge.enabled,"can retire the original plain horizontal trim");
      oldEdge.enabled=false;tower.enabled=false;
      var cut=new Geo();
      const float o0=52.65f,o1=55.902f,ys=4.42f;
      XWall(cut,tb,o0,o1,ys,5,0);
      float Top(float z){
        float u=Mathf.InverseLerp(o0,o1,z);
        return 5.34f+1.246f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(u*Mathf.PI)),.63f)+.068f*u;
      }
      for(int i=0;i<47;i++){
         float z=Mathf.Lerp(o0,o1,i/47f), Z=Mathf.Lerp(o0,o1,(i+1)/47f),y=Top(z),Y=Top(Z);
         cut.XPrism(tb.min.x,tb.max.x,U(z,y),U(Z,Y),U(Z,tb.max.y),U(z,tb.max.y),5,1);
         cut.XPrism(tb.max.x-.039f,tb.max.x+.043f,U(z,y-.11f),U(Z,Y-.11f),U(Z,Y+.008f),U(z,y+.008f),4,1);
      }
      cut.B(tb.min.x-.08f,ys-.085f,o0-.02f,tb.max.x+.16f,ys+.037f,o1+.02f,3,4,1);
      cut.B(tb.max.x-.041f,ys,o0-.069f,tb.max.x+.054f,5.495f,o0+.049f,0,1,4);
      cut.B(tb.max.x-.041f,ys,o1-.053f,tb.max.x+.054f,5.505f,o1+.069f,0,1,4);
      Put("P3O open west eye at the original optical tower frame",cut.Save("deep cut arch around the unchanged west barricade"),m,light,true);
      var shelf=new Geo();
      shelf.B(97.01f,.51f,50.94f,104.03f,.755f,57.43f,5,1,0);
      shelf.B(98.25f,.75f,51.07f,98.69f,3.64f,57.39f,0,1,1);
      shelf.B(98.10f,3.61f,51.04f,98.84f,3.78f,57.46f,0,3,4);
      shelf.B(100.51f,.77f,53.05f,103.82f,.99f,56.03f,5,0,4);
      shelf.B(100.41f,3.05f,51.46f,102.12f,3.27f,56.82f,3,4,1);
      foreach(float z in new[]{51.62f,56.62f})foreach(float x in new[]{100.60f,101.91f})
          shelf.B(x-.11f,.76f,z-.09f,x+.11f,3.11f,z+.09f,3,4);
      foreach(float z in new[]{51.55f,56.77f})shelf.B(101.70f,3.27f,z-.098f,101.9f,6.89f,z+.098f,3,4);
      shelf.B(101.65f,6.77f,51.43f,101.97f,7.010f,56.87f,3,4,1);
      // Behind the translucent sheet racks are staggered outdoor levels, not fixed video parallax.
      shelf.B(97.53f,.77f,54.87f,101.24f,1.32f,57.41f,0,1,1);
      shelf.B(97.53f,1.31f,55.36f,100.73f,1.89f,57.42f,0,1,1);
      shelf.B(97.53f,1.87f,55.87f,99.68f,2.45f,57.44f,0,1,1);
      Put("Detached handling table, steps and farther sunlit siding beyond Q06",shelf.Save("true off-route Q06 court depths and fixed rack arms"),m,light,true);
      var damp=new Geo();
      DryingSheet(damp,101.82f,52.46f,6.55f,1.18f,2.48f,1.63f,2,.23f);
      DryingSheet(damp,101.79f,54.06f,6.58f,1.65f,2.59f,1.52f,9,.28f);
      DryingSheet(damp,102.65f,56.16f,6.69f,1.49f,2.63f,1.55f,2,.22f);
      damp.Link(V(101.85f,6.78f,55.39f),V(102.68f,6.765f,55.43f),.050f,3,1.4f);
      damp.Link(V(101.85f,6.78f,56.91f),V(102.68f,6.765f,56.93f),.050f,3,1.4f);
      Put("P3O three real hanging sheets in the west optical cut",damp.Save("west courtyard sheets hung freely above the dry well"),m,light,true).receiveShadows=false;

      // The west-angle recording exposed the existing later level's broad return with sky beneath it.
      // Physically align a visible plinth and masonry/board bents under that unchanged render panel.
      var carrier=Find("Old grey void behind the brass lamp becomes a real return wall");var cb=carrier.bounds;
      Need(!carrier.GetComponent<Collider>()&&cb.min.y>4.90f&&cb.min.z>56.74f,"identify the real hanging west background");
      var baseWest=new Geo();
      baseWest.B(97.61f,.52f,56.73f,104.04f,.766f,65.55f,5,0,1);
      baseWest.B(cb.min.x-.21f,4.61f,cb.min.z-.04f,cb.max.x+.18f,cb.min.y+.010f,cb.max.z+.063f,3,4,1);
      baseWest.B(cb.min.x-.29f,.77f,cb.min.z-.08f,cb.max.x+.23f,1.422f,cb.max.z+.053f,5,0,1);
      float[] bent={cb.min.z+.29f,60.61f,64.77f};
      foreach(float z in bent){
         baseWest.B(cb.min.x-.148f,1.36f,z-.251f,cb.max.x+.13f,4.61f,z+.251f,0,1,4);
         baseWest.B(cb.min.x-.205f,4.279f,z-.346f,cb.max.x+.166f,4.619f,z+.346f,3,0,1);
         baseWest.B(cb.min.x-.24f,.753f,z-.309f,cb.max.x+.187f,1.51f,z+.309f,5,0,4);
      }
      baseWest.B(99.25f,.767f,58.76f,99.60f,3.61f,65.31f,5,0,1);
      baseWest.B(99.13f,3.61f,58.68f,99.73f,3.759f,65.41f,3,1,4);
      Put("Three grounded west piers really take the back wall down through the void",
          baseWest.Save("raised paper studio return finally founded down to the existing lower design"),m,light,true);

      var hall=G("P3O / rear gallery opens to the working paper loft",l.exhibit.transform);
      var north=a.Where(r=>r.name=="Hall turns give an honest edge, not invisible collision").Single(r=>r.bounds.center.z>63f);
      var hb=north.bounds;
      Need(north.enabled&&north.GetComponent<BoxCollider>()&&hb.min.z>63.08f&&Mathf.Abs(hb.min.y-8.15f)<.003f,"retain real exhibit barrier and its old physical floor");
      north.enabled=false;
      var exchange=new Geo();
      exchange.B(hb.min.x,hb.min.y,hb.min.z,hb.max.x,9.066f,hb.max.z,5,0,1);
      exchange.B(hb.min.x-.012f,9.018f,hb.min.z-.119f,hb.max.x+.012f,9.125f,hb.max.z+.119f,3,4,1);
      exchange.B(hb.min.x,10.354f,hb.min.z,hb.max.x,hb.max.y,hb.max.z,3,4,1);
      foreach(float x in new[]{187.74f,189.26f,191.16f,193.05f,195.01f,196.12f})
         exchange.B(x-.075f,9.125f,hb.min.z-.036f,x+.075f,10.354f,hb.max.z+.036f,3,4,1);
      exchange.B(187.61f,9.888f,hb.min.z-.015f,196.23f,9.946f,hb.max.z+.016f,7,3,4);
      Put("Final exhibit keeps the real guard below a band of open light",exchange.Save("three dimensional sill and deep jambs on old solid barrier"),m,hall,true);

      var old=Find("Beyond the north window is a real shallow lit court and a further pale building");
      Need(old.enabled&&!old.GetComponent<Collider>()&&old.sharedMaterials.Length>6,"only fit the render-only yard, not the exhibit floor");
      var yard=new Geo();
      yard.B(163.95f,2.06f,66.01f,205.92f,2.19f,82.78f,5,3,1);
      // The primary court remains low at the actual sightline. Warm stairs lead up to the visible loft platform behind it.
      yard.B(166.00f,2.19f,71.16f,183.21f,6.01f,71.69f,0,1,1);
      yard.B(165.89f,5.98f,71.09f,183.28f,6.16f,71.78f,3,1,4);
      yard.B(192.46f,2.19f,72.47f,205.80f,6.24f,73.05f,0,1,1);
      yard.B(192.41f,6.22f,72.39f,205.88f,6.39f,73.13f,3,1,4);
      for(int k=0;k<11;k++){
         float y=3.00f+.37f*k,z=69.178f+k*.438f;
         yard.B(183.71f,2.16f,z,187.36f,y,z+.446f,10,0,k%3==0?4:1);
      }
      yard.B(182.61f,6.40f,74.01f,195.72f,6.75f,77.29f,3,4,1);
      foreach(float x in new[]{183.17f,188.29f,193.53f})foreach(float z in new[]{74.45f,76.78f}){
        yard.B(x-.181f,2.19f,z-.155f,x+.181f,6.70f,z+.155f,3,4,0);
        yard.B(x-.256f,2.11f,z-.227f,x+.256f,2.42f,z+.227f,5,1,4);
      }
      // A pair of backed rooms visible below and over the real staggered rack, not a horizontal flat horizon.
      yard.B(171.04f,2.19f,80.73f,204.49f,7.47f,81.19f,5,0,1);
      yard.B(173.03f,7.46f,80.78f,182.46f,13.02f,81.33f,0,1,11);
      yard.B(182.44f,10.54f,80.78f,188.08f,13.01f,81.33f,5,1,11);
      yard.B(188.57f,10.54f,81.17f,197.15f,15.28f,81.65f,11,1,1);
      yard.B(196.89f,8.19f,81.11f,204.33f,13.92f,81.64f,0,1,4);
      yard.B(172.82f,13.00f,80.65f,188.31f,13.20f,81.53f,3,4,1);
      yard.B(188.41f,15.24f,80.84f,197.30f,15.45f,81.77f,5,0,4);
      yard.B(196.79f,13.88f,80.9f,204.48f,14.14f,81.87f,3,4,1);
      foreach(float x in new[]{174.39f,177.37f,181.02f,199.45f,202.52f}){
         yard.B(x-.61f,9.63f,80.69f,x+.61f,11.62f,80.79f,5,3,2);
         yard.B(x-.78f,9.52f,80.59f,x+.78f,9.68f,80.79f,3,1,4);
         yard.B(x-.039f,9.69f,80.58f,x+.039f,11.58f,80.71f,3,4,0);
      }
      old.GetComponent<MeshFilter>().sharedMesh=yard.Save("far retained yard object now stairs real dock and three depths");
      old.sharedMaterials=m;
      var workshop=new Geo();
      foreach(float x in new[]{183.05f,186.78f,190.49f,194.50f})foreach(float z in new[]{74.62f,77.01f}){
         workshop.B(x-.137f,6.71f,z-.126f,x+.137f,11.07f,z+.126f,3,0,1);
         workshop.B(x-.225f,6.75f,z-.21f,x+.225f,7.06f,z+.21f,7,8,3);
      }
      workshop.B(182.85f,10.83f,74.42f,194.70f,11.13f,74.84f,3,0,1);
      workshop.B(182.85f,11.54f,76.92f,194.70f,11.83f,77.14f,3,4,0);
      for(int i=0;i<8;i++){
        float a0=183.13f+i*1.62f;
        workshop.Link(V(a0,11.065f,74.34f),V(a0-.17f,11.68f,77.12f),.115f,3);
      }
      // Half roof is intentional: the silhouettes along the front are readable against the longer dark recess rather than the sky alone.
      for(int k=0;k<3;k++){
        float z=75.73f+k*.45f,y=11.23f+k*.115f;
        workshop.B(182.71f,y,z,194.89f,y+.096f,z+.47f,5,4,k%2==0?0:1);
      }
      Put("Deep exposed drying shelter in front of the farther yard workshop",workshop.Save("true timber paper shelter open to raking daylight"),m,hall,true);
      var endPaper=new Geo();
      DryingSheet(endPaper,184.52f,74.73f,10.68f,1.76f,2.36f,-.092f,2,.18f);
      DryingSheet(endPaper,186.54f,74.74f,10.65f,1.51f,2.21f,.017f,6,.26f);
      DryingSheet(endPaper,188.56f,74.75f,10.61f,1.47f,2.47f,-.081f,2,.27f);
      DryingSheet(endPaper,190.38f,74.75f,10.64f,1.69f,2.59f,.087f,9,.26f);
      DryingSheet(endPaper,192.22f,74.75f,10.639f,1.49f,2.25f,.045f,2,.34f);
      DryingSheet(endPaper,187.39f,76.93f,11.45f,1.38f,2.65f,-.15f,2,.23f);
      DryingSheet(endPaper,191.28f,76.88f,11.42f,1.59f,2.78f,-.145f,6,.30f);
      Put("P3O paper drying terrace with two genuine depths and seven clipped sheets",endPaper.Save("paper loft ordered in two parallax runs"),m,hall,true).receiveShadows=false;

      // Three fitted Fresnel-like collars sit on the opal wafer of the existing head.
      // Their pivot is the real moving shade; they do not change a Light or own the state.
      var diffuser=Find("Opal disc recessed within the true shade thickness").transform;
      Need(diffuser.IsChildOf(l.sun.lampSpindles.Last())&&!diffuser.GetComponent<Collider>(),"retain real Q06 moving head");
      var optical=new Geo();
      void Band(float ri,float ro,float start,float stop,float y,int mat,int edge){
         int n=Mathf.Max(4,Mathf.CeilToInt((stop-start)*20));
         Vector3 Point(float r,float t,float h)=>V(Mathf.Cos(t)*r,h,Mathf.Sin(t)*r);
         for(int i=0;i<n;i++){
            float a0=Mathf.Lerp(start,stop,i/(float)n),a1=Mathf.Lerp(start,stop,(i+1)/(float)n);
            optical.Face(Point(ri,a0,y),Point(ro,a0,y),Point(ro,a1,y),Point(ri,a1,y),Vector3.down,mat);
            optical.Face(Point(ro,a0,y),Point(ro,a1,y),Point(ro,a1,y+.31f),Point(ro,a0,y+.31f),V(Mathf.Cos((a0+a1)/2f),0,Mathf.Sin((a0+a1)/2f)),edge);
         }
      }
      Band(.456f,.492f,0,Mathf.PI*2,-1.116f,8,7);
      Band(.394f,.431f,0,Mathf.PI*2,-1.077f,11,8);
      Band(.292f,.327f,0,Mathf.PI*2,-1.05f,2,8);
      Band(.168f,.224f,-.58f,2.17f,-1.053f,11,8);
      foreach(float angle in new[]{.45f,1.77f,3.72f,5.20f})Band(.307f,.485f,angle,angle+.048f,-1.141f,7,8);
      var lenses=Put("P3O real optic rings follow the master sun head",optical.Save("thin brass and frosted collars fit the actual opal wafer"),m,diffuser);
      lenses.transform.localPosition=Vector3.zero;lenses.transform.localRotation=Quaternion.identity;lenses.transform.localScale=Vector3.one;
      lenses.receiveShadows=false;
      var outer=new Geo();
      const int rolls=112;
      for(int j=0;j<rolls;j++){
         float a0=j*Mathf.PI*2/rolls,a1=(j+1)*Mathf.PI*2/rolls;
         Vector3 P(float r,float x,float y)=>V(Mathf.Cos(x)*r,y,Mathf.Sin(x)*r);
         var n=V(Mathf.Cos((a0+a1)*.5f),0,Mathf.Sin((a0+a1)*.5f));
         outer.Face(P(1.471f,a0,-.097f),P(1.471f,a1,-.097f),P(1.463f,a1,-.012f),P(1.463f,a0,-.012f),n,j%28<4?7:8);
         outer.Face(P(1.426f,a0,-.105f),P(1.426f,a1,-.105f),P(1.471f,a1,-.097f),P(1.471f,a0,-.097f),Vector3.down,8);
         outer.Face(P(1.462f,a0,-.012f),P(1.462f,a1,-.012f),P(1.418f,a1,.016f),P(1.418f,a0,.016f),Vector3.up,j%28<4?8:4);
      }
      // The annulus remains legible even with the high-angle lens tilted away from the player.
      var collar=Put("P3O turned baffle collar remains visible at both settled angles",
         outer.Save("turned outer metal ring on the original master shade"),m,diffuser.parent);
      collar.transform.localPosition=Vector3.zero;collar.transform.localRotation=Quaternion.identity;collar.transform.localScale=Vector3.one;
      collar.receiveShadows=false;

      // A sightline from the original dial had revealed the side of the disconnected annex in
      // empty space. A real deep side service return occludes that view, not the in-game camera.
      var endwall=new Geo();
      endwall.B(120.94f,-1.47f,41.03f,124.33f,2.03f,60.32f,5,0,3);
      endwall.B(121.35f,2.01f,41.16f,121.83f,12.45f,48.97f,5,0,4);
      endwall.B(121.36f,2.01f,48.97f,121.83f,10.62f,60.32f,0,1,4);
      endwall.B(121.13f,10.56f,48.91f,122.02f,10.82f,60.42f,3,1,4);
      endwall.B(121.12f,12.37f,40.99f,122.03f,12.62f,49.05f,3,1,4);
      endwall.B(121.35f,2.01f,40.95f,127.63f,7.32f,41.32f,3,0,1);
      foreach(float z in new[]{43.38f,47.75f,51.93f,57.01f}){
         endwall.B(121.18f,5.54f,z-.72f,121.33f,8.14f,z+.72f,7,5,1);
         endwall.B(120.98f,5.45f,z-.86f,121.40f,5.61f,z+.86f,3,4,1);
      }
      Put("Grounded east service return blocks the floating annex in the real dial view",endwall.Save("substantial east return behind the court's original shoulder"),m,light);

      Physics.SyncTransforms();
      var final=s.GetRootGameObjects();
      Need(cs.SequenceEqual(final.SelectMany(r=>r.GetComponentsInChildren<Collider>(true)).Select(CS)),"exact original collision lost");
      Need(ls.SequenceEqual(final.SelectMany(r=>r.GetComponentsInChildren<Light>(true)).Select(LS)),"original light signatures changed");
      Need(l.sun.bridgeSurface.Length==1&&l.sun.bridgeCollision.Length==1&&l.shadowLook.farInk&&l.shadowLook.nearInk,"the real shadow and supports remain the original state machine");
      EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"scene write");
      PlayerSettings.bundleVersion="0.65.0";AssetDatabase.SaveAssets();
      File.WriteAllText(Path.Combine(qa,"p3o-seal.txt"),$"{cs.Length} existing physical signatures and {ls.Length} earlier light signatures exact. Three original BoxCollider surfaces are untouched; only the visual shells in front of the glazing/cuts were replaced. One nonphysical yard MeshFilter advanced to a real stepped court with two rows of hanging sheets. The same mounted opal head has true curved rings fixed to its actual moving spindle. Both projected shapes and original only walkable bridge are unchanged.\n");
      EditorApplication.Exit(0);
    }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3o-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(95);}
 }
}
