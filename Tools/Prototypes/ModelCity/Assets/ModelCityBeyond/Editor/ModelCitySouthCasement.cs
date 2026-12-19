using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCitySouthCasement
{
 const string A="Assets/ModelCityBeyond/P3Q ";
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
 static Vector3 W(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
 static void Need(bool b,string name){if(!b)throw new InvalidOperationException(name);}
 static Color H(string c){ColorUtility.TryParseHtmlString("#"+c,out var y);return y;}

 sealed class Geo{
    readonly List<Vector3> p=new();
    readonly List<Vector2> uvs=new();
    readonly List<int>[] tr=Enumerable.Range(0,12).Select(_=>new List<int>()).ToArray();
    public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int m,Vector3 normal)
    {
       int j=p.Count;
       foreach(var w in new[]{a,b,c,d}){
          p.Add(w);uvs.Add((Mathf.Abs(normal.x)>.6f?new Vector2(w.z,w.y):Mathf.Abs(normal.y)>.6f?new Vector2(w.x,w.z):new Vector2(w.x,w.y))*.097f);
       }
       if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)>0)tr[m].AddRange(new[]{j,j+1,j+2,j,j+2,j+3});
       else tr[m].AddRange(new[]{j,j+2,j+1,j,j+3,j+2});
    }
    public void B(float x,float y,float z,float X,float Y,float Z,int m,int end=-1,int top=-1)
    {
       Need(x<X&&y<Y&&z<Z,"positive mesa or timber cut section");
       if(end<0)end=m;if(top<0)top=m;
       var a=V(x,y,z);var b=V(X,y,z);var c=V(X,Y,z);var d=V(x,Y,z);
       var A=V(x,y,Z);var B=V(X,y,Z);var C=V(X,Y,Z);var D=V(x,Y,Z);
       Q(a,b,c,d,m,Vector3.back);Q(A,B,C,D,m,Vector3.forward);
       Q(a,A,D,d,end,Vector3.left);Q(b,B,C,c,end,Vector3.right);
       Q(d,c,C,D,top,Vector3.up);Q(a,b,B,A,m,Vector3.down);
    }
    public void Roof(Vector2 low,Vector2 high,float x,float X,float thick,int board,int edge)
    {
       Vector3 At(float xx,Vector2 t,float dy)=>V(xx,t.y+dy,t.x);
       var a=At(x,low,0);var b=At(X,low,0);var c=At(X,high,0);var d=At(x,high,0);
       var e=Vector3.up*thick;
       Q(a+e,b+e,c+e,d+e,board,Vector3.up);Q(a,b,c,d,edge,Vector3.down);
       Q(a,b,b+e,a+e,edge,Vector3.forward);Q(d,c,c+e,d+e,edge,Vector3.back);
       Q(a,d,d+e,a+e,edge,Vector3.left);Q(b,c,c+e,b+e,edge,Vector3.right);
    }
    public void Lathe(Vector3 anchor,float y0,float y1,float r0,float r1,int k,int cap=-1)
    {
       if(cap<0)cap=k;
       for(int j=0;j<36;j++){
          float a=j*Mathf.PI/18,b=(j+1)*Mathf.PI/18;
          Vector3 At(float t,float h,float r)=>anchor+V(Mathf.Cos(t)*r,h,Mathf.Sin(t)*r);
          var i=At(a,y0,r0);var h=At(b,y0,r0);var f=At(b,y1,r1);var g=At(a,y1,r1);
          Vector3 see=V(Mathf.Cos((a+b)/2),0,Mathf.Sin((a+b)/2));
          Q(i,h,f,g,k,see);
          Q(g,f,anchor+Vector3.up*y1,anchor+Vector3.up*y1,cap,Vector3.up);
       }
    }
    public Mesh Save(string n){
       var m=new Mesh{name=n,indexFormat=p.Count>=65000?IndexFormat.UInt32:IndexFormat.UInt16};
       m.SetVertices(p);m.SetUVs(0,uvs);m.subMeshCount=tr.Length;
       for(int i=0;i<tr.Length;i++)m.SetTriangles(tr[i],i);
       m.RecalculateNormals();m.RecalculateBounds();AssetDatabase.CreateAsset(m,A+n+".asset");return m;
    }
 }
 static Texture2D Tissue(string n,bool grain)
 {
    var t=new Texture2D(896,640,TextureFormat.RGB24,true,false){name=n,filterMode=FilterMode.Trilinear,anisoLevel=8};
    var p=new Color[t.width*t.height];
    for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
       float x=i/(float)t.width,y=j/(float)t.height;
       float mid=Mathf.PerlinNoise(4.5f*x,8.2f*y);
       float fuzz=Mathf.PerlinNoise(x*(grain?24:37)+mid*.44f,y*(grain?206:45));
       float a=.726f+.16f*mid+.088f*fuzz+.040f*Mathf.PerlinNoise(x*383,y*281);
       p[j*t.width+i]=new Color(a,a,a);
    }
    t.SetPixels(p);t.Apply(true);AssetDatabase.CreateAsset(t,A+n+".asset");return t;
 }
 static Material M(string n,string c,Texture2D t,float glow,float gloss=.16f){
    var m=new Material(Shader.Find("Standard")){name=n,color=H(c),mainTexture=t};
    m.SetFloat("_Glossiness",gloss);if(glow>.0001f){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(c)*glow);}
    AssetDatabase.CreateAsset(m,A+n+".mat");return m;
 }
 static Transform G(string name,Transform parent,Vector3 where)
 {
    var t=new GameObject(name){layer=ModelCityBeyond.ArtLayer}.transform;t.SetParent(parent,true);t.position=where;return t;
 }
 static void Put(string name,Transform parent,Mesh shape,Material[] m,bool casts=false,float shift=0)
 {
    var t=G(name,parent,ModelCityBeyond.StudioOrigin+Vector3.right*shift);
    t.gameObject.AddComponent<MeshFilter>().sharedMesh=shape;
    var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=m;
    r.shadowCastingMode=casts?ShadowCastingMode.On:ShadowCastingMode.Off;r.receiveShadows=true;
 }
 static string Coll(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.enabled}|{c.isTrigger}|{c.gameObject.layer}|{c.bounds.min:F6}|{c.bounds.max:F6}|{c.transform.rotation:F6}");
 static string LightSig(Light l)=>FormattableString.Invariant($"{l.GetInstanceID()}|{l.type}|{l.enabled}|{l.intensity:F6}|{l.color}|{l.shadows}|{l.transform.position:F6}|{l.transform.rotation:F6}");
 static string ArtSig(MeshRenderer r)=>FormattableString.Invariant($"{r.GetInstanceID()}|{r.enabled}|{r.bounds.min:F6}|{r.bounds.max:F6}|{r.GetComponent<MeshFilter>().sharedMesh.GetInstanceID()}");
 public static void Prepare()
 {
    var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
    try {
       var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
       var stage=s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ModelCityQ056>(true)).Single();
       var b=stage.beyond;
       var world=b.exactStudio.parent;
       var a=world.GetComponentsInChildren<MeshRenderer>(true);
       MeshRenderer R(string n)=>a.Single(r=>r.name==n);
       void Retire(MeshRenderer r){
          Need(r.enabled&&r.gameObject.layer==ModelCityBeyond.ArtLayer&&!r.GetComponent<Collider>(),"visual-only "+r.name);
          r.enabled=false;
       }
       var roots=s.GetRootGameObjects();Physics.SyncTransforms();
       var c0=roots.SelectMany(r=>r.GetComponentsInChildren<Collider>(true)).Select(Coll).ToArray();
       var lamps=roots.SelectMany(r=>r.GetComponentsInChildren<Light>(true)).ToArray();
       var fill=lamps.Single(l=>l.name=="Southeast window gives the offset elevation drawing a warm edge");
       var returning=lamps.Single(l=>l.name=="Morning light motivates a warm rim on the model and card peel");
       var stock=lamps.Where(l=>l!=fill&&l!=returning).Select(LightSig).ToArray();
       var keep=new[]{R("Original red lintel remains the way back"),R("P3N same three-bore seat at 50x holds the real studio board"),
          R("One complete drawing folds over the actual worktable"),R("Well-used dividers rest on two of the existing drawn intervals"),
          R("Deep turned seat below the table height"),R("Moving door leaf, not a camera effect")};
       var stamp=keep.Select(ArtSig).ToArray();
       var native=b.exactStudio.GetComponentsInChildren<MeshFilter>(true).Select(m=>m.sharedMesh).ToArray();
       Need(stage.exhibit&&stage.cargo&&ResourceAudioPresent(),"P3P audio and actual old stud and model parts");
       var soil=Tissue("soft south dust in daylight",false);var fibre=Tissue("curled warm timber grain",true);
       var m=new[]{
          M("oat limestone where the sill is cut","c6ae85",soil,.045f),M("lit mineral off white","dac9a8",soil,.13f),
          M("blue glazed wood inside the real jamb","3f545b",fibre,.046f),M("underexposed workshop oak","79523e",fibre,.047f),
          M("soft rounded boards at the desk edge","b78759",fibre,.054f),M("burnt pink shell in the remote sun","b96f59",soil,.111f),
          M("muted dry brick dark side","76564b",soil,.045f),M("satin grip and seams of the steel press","454a46",fibre,.027f,.33f),
          M("dulled brass collar on the screw","a77c4d",null,.042f,.34f),M("blue grey old paved slate","6a7c7b",soil,.095f),
          M("sun still bounces in the far mortar","e1c39b",soil,.118f),M("paper scraps in the small vise","d3b386",fibre,.080f)
       };

       var front=G("P3Q / the old south sash opens a real further yard",world,ModelCityBeyond.StudioOrigin);
       var former=R("High pane group at the far sash depth");var near=R("Far return of the atelier meets the floor");
       var trim=R("Thick sill rest behind the floor, not a billboard");
       Need(former.bounds.size.x>58f&&near.bounds.max.y>6.8f&&trim.bounds.max.z<137f,"confirmed opaque old pane and solid render apron");
       Retire(former);Retire(near);Retire(trim);
       var mult=a.Where(r=>
          r.name=="Set-back transom line divide far daylight"||
          r.name=="Massed narrow dark window stop"&&r.bounds.center.x>212.0f&&r.bounds.center.x<243.0f).ToArray();
       Need(mult.Length>=6,"central old grid only, side masonry survives");
       foreach(var r in mult)Retire(r);
       var frame=new Geo();
       // The opening has actual masonry thickness and original near timber remains outside it.
       frame.B(-48.50f,-9.78f,-49.44f,-22.6f,2.65f,-46.93f,0,1,1);
       frame.B(17.9f,-9.78f,-49.44f,40.5f,2.65f,-46.93f,0,1,1);
       frame.B(-22.6f,-9.8f,-49.44f,17.9f,-7.49f,-46.93f,0,1,1);
       frame.B(-22.59f,-7.49f,-50.91f,-19.40f,24.33f,-46.04f,0,1,4);
       frame.B(13.74f,-7.49f,-50.91f,17.92f,24.33f,-46.04f,0,1,4);
       frame.B(-19.40f,17.94f,-50.91f,13.74f,24.34f,-46.04f,0,1,4);
       frame.B(-19.59f,-7.49f,-51.42f,13.96f,-6.65f,-45.78f,1,4,10);
       frame.B(-19.40f,-6.65f,-50.94f,-18.75f,17.87f,-45.88f,3,2,4);
       frame.B(13.10f,-6.65f,-50.94f,13.75f,17.87f,-45.88f,3,2,4);
       frame.B(-19.42f,17.17f,-51.10f,13.77f,17.95f,-45.86f,3,2,4);
       frame.B(-19.41f,11.47f,-49.47f,13.76f,12.01f,-48.88f,2,3,4);
       frame.B(-16.17f,11.99f,-49.30f,-15.69f,17.17f,-48.94f,3,2,4);
       frame.B(5.72f,11.99f,-49.30f,6.22f,17.17f,-48.94f,3,2,4);
       foreach(float x in new[]{-18.75f,12.74f}){
          frame.B(x-.14f,-6.68f,-46.18f,x+.14f,17.2f,-45.83f,4,8,0);
          for(int j=0;j<3;j++)frame.B(x-.10f,-4.5f+j*8.68f,-45.83f,x+.12f,-4.0f+j*8.68f,-45.71f,8,7,4);
       }
       frame.B(-21.93f,23.99f,-51.46f,17.73f,24.66f,-45.79f,2,3,1);
       Put("P3Q true south window through the old opaque workshop frontage",front,frame.Save("old south front becomes a thick legible window"),m,true);

       var court=new Geo();
       // Finished flooring is visible from both player offsets. It starts below the window, not at the foot of the player.
       court.B(-38.63f,-10.17f,-103.40f,38.91f,-9.77f,-48.95f,9,0,1);
       court.B(-26.32f,-9.73f,-59.4f,20.84f,-9.14f,-48.9f,3,4,1);
       court.B(-23.21f,-9.17f,-59.26f,20.85f,-8.98f,-48.88f,4,0,1);
       foreach(float x in new[]{-18.20f,-9.85f,2.34f,11.55f,18.87f}){
          court.B(x-.075f,-8.980f,-58.98f,x+.075f,-8.964f,-49.2f,2,1,3);
       }
       float x0=-10.09f,x1=1.41f;
       for(int i=0;i<18;i++){
          float z=-61.10f-i*1.10f, y=-9.48f+i*.49f;
          court.B(x0,-9.77f,z-1.1f,x1,y,z,i%4==0?9:0,1,i%6==1?10:1);
          court.B(x0-.02f,y-.17f,z-.176f,x1+.02f,y-.016f,z+.024f,i%4==0?0:9,9,0);
          if(i%2==0){
             float arm=x0-.81f;
             court.B(arm,-9.76f,z-2.20f,x0-.018f,y+1.36f,z,5,6,0);
          }
       }
       court.B(-24.61f,-9.75f,-92.34f,13.26f,-.65f,-80.93f,6,5,1);
       court.B(-24.69f,-.67f,-92.47f,13.39f,-.48f,-80.84f,1,4,10);
       court.B(-36.05f,-9.76f,-93.30f,-13.36f,-.73f,-62.17f,0,6,1);
       court.B(-39.84f,-9.785f,-97.99f,-33.24f,8.59f,-62.36f,9,0,1);
       court.B(-39.96f,8.56f,-98.11f,-33.11f,9.06f,-62.25f,0,3,1);
       court.B(12.11f,-9.77f,-83.04f,19.1f,-4.23f,-58.81f,5,6,1);
       court.B(11.91f,-4.28f,-83.30f,19.3f,-3.88f,-58.58f,0,3,1);
       for(int j=0;j<14;j++){
          float z=-59.3f-j*1.83f;float phase=(j%2==0?.55f:0);
          court.B(3.03f+phase,-9.746f,z-.07f,11.4f,-9.732f,z+.07f,9,0,0);
          if(j<8)court.B(-33.01f,-.717f,z-11.0f,-14.08f,-.704f,z-10.907f,9,0,0);
       }
       // A second transverse walk catches sunlight a depth behind the exterior stairs.
       for(int j=0;j<3;j++){
          float x=-21.7f+j*12.82f;
          court.B(x-.31f,-9.72f,-89.65f,x+.31f,-.76f,-89.00f,3,4,1);
          court.B(x-.61f,-9.71f,-89.88f,x+.61f,-8.8f,-88.83f,9,0,1);
       }
       court.B(-23.9f,-.99f,-90.32f,7.4f,-.33f,-88.28f,3,4,1);
       Put("P3Q stepped sunlit yard with clear intermediate landing",front,court.Save("real outside ground, broad stair and second raised landing"),m,true);

       var facades=new Geo();
       // One high job space on the left and a lower horizontal span on the right.
       // The apertures are depth cut-outs in genuinely separate volumes, not dark slots pasted on a plane.
       facades.B(-38.6f,-9.76f,-105.80f,-26.95f,23.66f,-92.56f,5,6,10);
       facades.B(-26.95f,-9.76f,-105.80f,-6.42f,3.53f,-92.56f,6,5,1);
       facades.B(-26.95f,16.28f,-105.80f,-6.42f,23.66f,-92.56f,5,10,1);
       foreach(var slot in new[]{(-26.95f,-25.62f),(-18.05f,-16.34f),(-8.38f,-6.42f)})
          facades.B(slot.Item1,3.51f,-105.80f,slot.Item2,16.32f,-92.56f,5,6,1);
       facades.B(-26.96f,3.54f,-103.85f,-6.41f,15.78f,-103.28f,0,1,10);
       facades.B(-26.98f,3.46f,-96.87f,-6.38f,3.78f,-92.37f,1,0,10);
       facades.B(-26.99f,15.93f,-96.87f,-6.39f,16.28f,-92.36f,3,1,0);
       var s0=new Vector2(-92f,23.51f);var s1=new Vector2(-100f,29.31f);var s2=new Vector2(-108.14f,23.51f);
       facades.Roof(s0,s1,-39.24f,-5.77f,.51f,2,3);facades.Roof(s1,s2,-39.24f,-5.77f,.51f,2,3);
       for(int i=0;i<4;i++){
          float z=-92.21f-i*1.9f;float h=23.8f+i*1.39f;
          facades.B(-39.27f,h,z-.35f,-5.73f,h+.31f,z+.31f,9,2,1);
       }
       facades.B(-5.98f,-9.76f,-113.11f,31.42f,16.22f,-100.99f,0,1,1);
       facades.B(-3.48f,-9.76f,-101.75f,4.97f,16.25f,-98.27f,10,1,1);
       facades.B(13.37f,-9.76f,-101.75f,31.42f,16.25f,-98.27f,10,1,1);
       facades.B(4.97f,-3.11f,-101.69f,13.37f,5.08f,-98.27f,6,0,1);
       facades.B(4.97f,13.24f,-101.69f,13.37f,16.25f,-98.27f,1,10,1);
       facades.B(4.73f,4.91f,-102.52f,13.61f,5.38f,-98.11f,3,4,1);
       facades.B(4.76f,13.18f,-102.50f,13.59f,13.54f,-98.10f,3,4,1);
       facades.B(-6.32f,15.90f,-113.91f,32.05f,16.72f,-97.87f,4,3,1);
       for(int k=0;k<4;k++){
          float x=15.50f+k*3.78f;
          facades.B(x-.78f,5.52f,-98.16f,x+.78f,11.97f,-98.12f,9,0,0);
          facades.B(x-.99f,5.49f,-98.37f,x+.99f,5.74f,-97.76f,4,1,1);
       }
       // Far saw-tooth roofs and wall cross in a different depth and less contrast than the atrium.
       facades.B(-14.31f,-14.45f,-144.5f,24.12f,27.36f,-139.2f,9,0,1);
       facades.Roof(new Vector2(-137.8f,27.38f),new Vector2(-145.4f,32.83f),-14.94f,24.69f,.55f,5,6);
       facades.B(23.4f,-12.02f,-150.64f,55.51f,19.36f,-147.7f,5,6,10);
       facades.B(-49.01f,-12.02f,-150.64f,-25.1f,21.89f,-147.7f,0,1,10);
       Put("P3Q far sunlit workshop wings behind the distant roof line",front,facades.Save("two asymmetric work wings with cut rooms and distant pitched roofs"),m,true);

       var furniture=new Geo();
       // The real front desk remains above this. One paper clamp meets the old traced sheet
       // at its existing overhang; this model is entirely beyond the accessible mat.
       furniture.B(-11.11f,-2.47f,-17.24f,-1.28f,-2.12f,-16.42f,3,4,4);
       furniture.B(-11.34f,-2.56f,-17.41f,-.99f,-2.34f,-17.05f,4,3,1);
       furniture.B(-9.68f,-1.69f,-18.17f,-8.56f,-.38f,-17.23f,7,8,4);
       furniture.B(-9.72f,-1.35f,-18.49f,-8.51f,-.96f,-17.81f,7,8,4);
       furniture.B(-9.47f,-.80f,-18.55f,-8.75f,-.58f,-17.75f,7,8,4);
       furniture.Lathe(V(-9.08f,-2.89f,-18.17f),0,2.13f,.167f,.167f,7,8);
       for(int j=0;j<9;j++)furniture.Lathe(V(-9.08f,-2.89f,-18.17f),.21f*j,.21f*j+.084f,.193f,.201f,8,7);
       furniture.B(-10.00f,-2.84f,-18.28f,-8.15f,-2.64f,-18.07f,8,7,4);
       furniture.Lathe(V(-9.08f,-.82f,-18.35f),0,.34f,.49f,.61f,8,4);
       furniture.B(-10.55f,-.48f,-18.54f,-7.61f,-.391f,-17.98f,3,4,11);
       for(int j=0;j<4;j++){
          float k=j*.086f;
          furniture.B(-10.53f+k,-.384f+k*.152f,-18.52f+k,-7.77f+k,-.331f+k*.152f,-18.02f,11,0,1);
       }
       furniture.B(-9.55f,-.405f,-19.03f,-8.61f,-.255f,-18.30f,4,8,11);
       furniture.B(-9.43f,-.241f,-19.055f,-8.72f,-.208f,-18.31f,8,7,4);
       furniture.B(-9.40f,-.744f,-19.14f,-8.73f,-.232f,-18.96f,7,4,8);
       Put("P3Q the original overhanging print rests on an actual lower press jaw",front,furniture.Save("workholding screws and a weight in the paper cross-section"),m,true,4.65f);

       fill.transform.position=W(-5.7f,33.45f,-73.8f);
       fill.transform.rotation=Quaternion.LookRotation(W(-3.1f,-1.4f,-93.5f)-fill.transform.position);
       fill.intensity=2.26f;fill.range=88;
       fill.spotAngle=69;fill.innerSpotAngle=33;fill.shadows=LightShadows.Soft;fill.shadowBias=.065f;
       fill.color=H("fff1d1");Need(fill.cullingMask==(1<<ModelCityBeyond.ArtLayer),"final layer-only daylight");
       // The returning model's existing rim light now enters from the physical aperture behind the viewer.
       returning.transform.position=W(4.0f,9.05f,-53.36f);
       returning.transform.rotation=Quaternion.LookRotation(W(-4.70f,1.91f,-3.93f)-returning.transform.position);
       returning.range=81;returning.innerSpotAngle=22.5f;returning.spotAngle=33;
       returning.color=H("ffe2b1");returning.intensity=2.31f;
       returning.shadows=LightShadows.Soft;returning.shadowBias=.071f;returning.shadowNormalBias=.36f;
       Need(returning.cullingMask==(1<<ModelCityBeyond.ArtLayer),"actual new south beam cannot affect any other puzzle");
       Physics.SyncTransforms();
       var end=s.GetRootGameObjects();
       Need(c0.SequenceEqual(end.SelectMany(r=>r.GetComponentsInChildren<Collider>(true)).Select(Coll)),"original collider data untouched");
       Need(stock.SequenceEqual(end.SelectMany(r=>r.GetComponentsInChildren<Light>(true)).Where(x=>x!=fill&&x!=returning).Select(LightSig)),"all earlier lights and all remaining final lights unchanged");
       Need(end.SelectMany(r=>r.GetComponentsInChildren<Light>(true)).Count()==lamps.Length,"no new light component");
       Need(stamp.SequenceEqual(keep.Select(ArtSig))&&native.SequenceEqual(b.exactStudio.GetComponentsInChildren<MeshFilter>(true).Select(m=>m.sharedMesh)),"table, old red door, stencil, and the exact workshop are untouched");
       EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save scene");PlayerSettings.bundleVersion="0.67.0";AssetDatabase.SaveAssets();
       File.WriteAllText(Path.Combine(qa,"p3q-seal.txt"),$"{c0.Length} exact physical signatures; {lamps.Length} original lights survive, only two ending-layer spotlights adjusted: former easel wash goes onto the new courtyard, warm return through the actual casement instead of a near-camera fill. Verified retained old door, stool, exterior sheet/divider and room mesh IDs/transforms. Removed only verified visual occluders. Actual authored independent courtyard depths and under-table cast structure; no changed anchor, camera, scale or room tone.\n");
       EditorApplication.Exit(0);
    }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3q-prepare-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(96);}
 }
 static bool ResourceAudioPresent()=>AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ModelCityStitch/Resources/ModelCityFoley/latch_held.wav");
}
