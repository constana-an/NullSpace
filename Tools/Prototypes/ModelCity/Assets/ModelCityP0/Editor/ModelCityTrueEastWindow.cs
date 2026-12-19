using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityTrueEastWindow
{
 const string D="Assets/ModelCityP0/Hero/P3G ";
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
 static Color H(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
 static void Need(bool yes,string why){if(!yes)throw new Exception(why);}
 static string Phys(Collider x)=>FormattableString.Invariant($"{x.GetInstanceID()}|{x.name}|{x.GetType().Name}|{x.enabled}|{x.isTrigger}|{x.gameObject.activeInHierarchy}|{x.gameObject.layer}|{x.bounds.min:F5}|{x.bounds.max:F5}|{x.transform.rotation:F6}");
 static string LightSeal(Light l)=>FormattableString.Invariant($"{l.name}|{l.intensity:F5}|{l.range:F4}|{l.spotAngle:F3}|{l.color}|{l.transform.position:F4}|{l.transform.rotation:F6}|{l.shadows}|{l.enabled}|{l.cullingMask}|{(l.cookie?l.cookie.GetInstanceID():0)}");
 static Material Unlit(string id,string hex,Texture2D texture=null)
 {
   var m=new Material(Shader.Find(texture?"Unlit/Texture":"Unlit/Color")){name=id};
   if(texture)m.mainTexture=texture;else m.color=H(hex);
   AssetDatabase.CreateAsset(m,D+id+".mat");return m;
 }
 static Texture2D Day()
 {
   var t=new Texture2D(768,416,TextureFormat.RGB24,true,false){name="Dry pale winter sky behind both actual rows of tiled roofs",filterMode=FilterMode.Trilinear,anisoLevel=4,wrapMode=TextureWrapMode.Clamp};
   var c=new Color[t.width*t.height];
   for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
      float u=i/(float)(t.width-1),v=j/(float)(t.height-1);
      var a=Color.Lerp(H("b8c5c2"),H("8da7b4"),Mathf.Clamp01((v-.10f)*1.32f));
      float cloud=.971f+.092f*Mathf.PerlinNoise(u*8.1f+Mathf.PerlinNoise(v*6f,u*6f),v*6.5f)+.060f*Mathf.PerlinNoise(u*4.4f,v*3.3f);
      float spread=1.037f+.069f*Mathf.Exp(-Mathf.Pow((u-.27f)/.34f,2)-Mathf.Pow((v-.43f)/.38f,2));
      c[j*t.width+i]=a*cloud*spread;
   }
   t.SetPixels(c);t.Apply(true);AssetDatabase.CreateAsset(t,D+"late blue daylight fades behind the distant roof geometry.asset");return t;
 }
 static Transform G(string n,Transform p,Vector3 pos){
   var o=new GameObject(n).transform;o.SetParent(p,true);o.position=pos;o.gameObject.layer=p.gameObject.layer;return o;
 }
 static Mesh cube;
 static Renderer R(string n,Transform p,Mesh m,Vector3 pos,Vector3 dim,Material[] mat)
 {
   var t=G(n,p,pos);t.localScale=dim;
   t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
   var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mat;
   // The existing interior daylight/eave is preserved: exterior geometry cannot cast over a puzzle.
   r.shadowCastingMode=ShadowCastingMode.Off;return r;
 }
 static Renderer B(string n,Transform p,Vector3 at,Vector3 dim,Material m)=>R(n,p,cube,at,dim,new[]{m});
 class Geo
 {
   readonly List<Vector3> v=new();readonly List<Vector2> u=new();readonly List<int>[] tr;
   public Geo(int n){tr=Enumerable.Range(0,n).Select(_=>new List<int>()).ToArray();}
   public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int k,bool reverse=false,Vector2[] uv=null)
   {
      int j=v.Count;v.AddRange(new[]{a,b,c,d});u.AddRange(uv??new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
      tr[k].AddRange(new[]{j,j+1,j+2,j,j+2,j+3});
      if(!reverse)Q(d,c,b,a,k,true,uv?.Reverse().ToArray());
   }
   public void T(Vector3 a,Vector3 b,Vector3 c,int k,bool reverse=false)
   {
      int j=v.Count;v.AddRange(new[]{a,b,c});u.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.up});tr[k].AddRange(new[]{j,j+1,j+2});
      if(!reverse)T(c,b,a,k,true);
   }
   public Mesh Save(string n){
      var a=new Mesh{name=n};a.SetVertices(v);a.SetUVs(0,u);a.subMeshCount=tr.Length;
      for(int i=0;i<tr.Length;i++)a.SetTriangles(tr[i],i);
      a.RecalculateBounds();a.RecalculateNormals();AssetDatabase.CreateAsset(a,D+n+".asset");return a;
   }
 }
 static Mesh Roof(string name,float x0,float x1,float z0,float z1,float y,float ridgeAt,float yTop,bool seam)
 {
   var g=new Geo(5);
   // Both sloped surfaces, both gables, drip edges, and a short raised ridge: not a pasted silhouette.
   float a=z0-.64f,b=z1+.61f;
   g.Q(V(x0,y,a),V(x0,y,b),V(ridgeAt,yTop,b),V(ridgeAt,yTop,a),0);
   g.Q(V(ridgeAt,yTop,a),V(ridgeAt,yTop,b),V(x1,y-.12f,b),V(x1,y-.12f,a),1);
   foreach(float z in new[]{z0,z1})g.T(V(x0+.32f,y-.34f,z),V(ridgeAt,yTop-.37f,z),V(x1-.38f,y-.34f,z),2);
   g.Q(V(x0,y-.64f,a),V(x0,y-.64f,b),V(x0,y,b),V(x0,y,a),3);
   g.Q(V(x1,y-.77f,a),V(x1,y-.77f,b),V(x1,y-.12f,b),V(x1,y-.12f,a),3);
   foreach(float z in new[]{a,b}){
      g.Q(V(x0,y,a==z?a:b),V(ridgeAt,yTop,z),V(ridgeAt,yTop-.18f,z),V(x0,y-.166f,z),4);
      g.Q(V(ridgeAt,yTop,z),V(x1,y-.12f,z),V(x1,y-.28f,z),V(ridgeAt,yTop-.18f,z),4);
   }
   g.Q(V(ridgeAt-.47f,yTop+.065f,a),V(ridgeAt-.47f,yTop+.065f,b),V(ridgeAt,yTop+.261f,b),V(ridgeAt,yTop+.261f,a),4);
   g.Q(V(ridgeAt,yTop+.261f,a),V(ridgeAt,yTop+.261f,b),V(ridgeAt+.53f,yTop+.036f,b),V(ridgeAt+.53f,yTop+.036f,a),3);
   if(seam)for(int j=0;j<9;j++){
      float z=Mathf.Lerp(a+.82f,b-.72f,j/8f);
      g.Q(V(x0+.041f,y+.048f,z),V(ridgeAt-.41f,yTop-.14f,z),V(ridgeAt-.41f,yTop-.14f,z+.12f),V(x0+.041f,y+.048f,z+.12f),3);
   }
   return g.Save(name);
 }
 static Mesh HeightField()
 {
   var g=new Geo(3);
   Vector3 A(int x,int z){
     float px=327f+x*16.5f,pz=-116+z*12f;float h=25.8f+6.4f*Mathf.Sin(pz*.029f+.23f*x)+4.3f*Mathf.Sin(pz*.058f-.31f*x)+8f*x/4f;
     return V(px,h,pz);
   }
   for(int x=0;x<4;x++)for(int z=0;z<29;z++)
   {
      var a=A(x,z);var b=A(x,z+1);
      g.Q(a,b,A(x+1,z+1),A(x+1,z),x<2?0:1);
      if(x==0)g.Q(V(a.x,-20f,a.z),V(b.x,-20f,b.z),b,a,2);
   }
   return g.Save("continuous real hillside behind the outside rooftops");
 }
 static Mesh VoidSky()
 {
   var g=new Geo(1);
   g.Q(V(418,-60,-356),V(418,-60,410),V(418,237,410),V(418,237,-356),0);
   return g.Save("outermost sky well beyond every near building");
 }
 static void NearHome(Transform root,string id,float x0,float x1,float z0,float z1,float eave,float n,Material[] m,bool chimney)
 {
   var p=G(id,root,Vector3.zero);float center=(z0+z1)*.5f,baseY=-20f;
   B("Near exterior lime facade continues down to its actual court floor",p,V((x0+x1)*.5f,(baseY+eave-.12f)*.5f,center),V(x1-x0-1.0f,eave-.12f-baseY,z1-z0),m[2]);
   B("Lime plaster return on the side turns away from glass",p,V((x0+x1)*.5f,(baseY+eave-.20f)*.5f,z0-.10f),V(x1-x0-1.0f,eave-.20f-baseY,.27f),m[1]);
   R("Actual zig roof forms the first exterior depth layer",p,Roof("first and closest roof "+id,x0,x1,z0,z1,eave,Mathf.Lerp(x0,x1,.48f),n,true),Vector3.zero,Vector3.one,new[]{m[0],m[1],m[2],m[3],m[4]});
   B("Solid paint under the exterior eave picks up the sky",p,V(x0+.47f,eave-.94f,center),V(.63f,1.07f,z1-z0-.16f),m[3]);
   B("Quiet rear band on the exterior shell, below the sloping roof",p,V(x0+.45f,eave-5.42f,center),V(.25f,.87f,z1-z0-.20f),m[4]);
   for(int i=0;i<3;i++){
      float z=Mathf.Lerp(z0,z1,(i+1)/4f);
      B("Actual recessed nearby attic opening is deliberately unlit",p,V(x0+.336f,eave-4.80f,z),V(.14f,2.17f,2.62f),m[3]);
      B("Short subdued pale edge under an exterior attic opening",p,V(x0+.27f,eave-5.95f,z),V(.30f,.33f,2.78f),m[4]);
   }
   if(chimney){
      float x=Mathf.Lerp(x0,x1,.39f),z=Mathf.Lerp(z0,z1,.71f);
      B("Near roof chimney is solid and passes through the near roof",p,V(x,n+.24f,z),V(2.58f,6.56f,2.03f),m[2]);
      B("Recess underneath the actual cap separates two roof silhouettes",p,V(x,n+3.45f,z),V(3.12f,.43f,2.41f),m[3]);
      B("Low skylight curb lives on the first actual west-facing plane",p,V(x-5.04f,eave+2.13f,z-8.34f),V(3.48f,.62f,4.02f),m[4]).transform.rotation=Quaternion.Euler(0,0,19f);
   }
 }
 static void FarHome(Transform root,string id,float x,float w,float z,float dz,float y,float h,Material[] m,bool cap)
 {
   var p=G(id,root,Vector3.zero);var z0=z-dz*.50f;
   B("Distant structure has its own wall silhouette, not a plane decal",p,V(x+w*.5f,(y-20f)*.5f,z),V(w-.9f,y+20f,dz),m[2]);
   R("Distant real sloped roof behind nearer exterior court",p,Roof("second row "+id,x,x+w,z0,z+dz*.50f,y,x+w*.51f,y+h,false),Vector3.zero,Vector3.one,new[]{m[0],m[1],m[2],m[3],m[4]});
   B("Soft far storey line",p,V(x+.41f,y-4.03f,z),V(.33f,.44f,dz-.8f),m[1]);
   if(cap){
      B("Structural wall and chimney share an actual roof angle",p,V(x+w*.64f,y+h-.37f,z-3.31f),V(3.98f,5.95f,3.51f),m[2]);
      B("Far chimney ledge catches muted exterior light",p,V(x+w*.64f,y+h+2.5f,z-3.31f),V(4.42f,.37f,3.91f),m[4]);
   }
 }
 static float YR(Vector3 eye,Vector3 t,float x)
  =>Mathf.LerpUnclamped(eye.y,t.y,(x-eye.x)/(t.x-eye.x));
 static float ZR(Vector3 eye,Vector3 t,float x)
  =>Mathf.LerpUnclamped(eye.z,t.z,(x-eye.x)/(t.x-eye.x));
 public static void Prepare()
 {
   string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
   try{
      var s=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
      var p=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityP0>(true)).Single();
      var old=p.city.GetComponentsInChildren<MeshRenderer>(true);
      var wall=old.Single(r=>r.name=="Outer east workshop wall");
      var east3=old.Where(r=>r.bounds.center.x>184f&&(r.name=="Open-air gradient behind original timber and inset sill"||
         r.name=="Far continuous skyline beyond the panes"||r.name=="Nearer soft roof silhouettes leave the daylight untouched")).ToArray();
      Need(east3.Length==3&&east3.All(r=>!r.GetComponent<Collider>())&&!wall.GetComponent<Collider>(),"remove only current render-only east backdrop in the existing shell");
      var oldRig=p.city.Cast<Transform>().Where(t=>t.name.StartsWith("P3B / one drawn street")||t.name.StartsWith("P3D / one model plate")||t.name.StartsWith("P3E / paper court")||t.name.StartsWith("P3F / real daylight")).ToArray();
      Need(oldRig.Length==4,"prior approved candidate missing its original puzzle art");
      var guarded=old.Where(r=>oldRig.Any(t=>r.transform.IsChildOf(t))||r.name.Contains("Q04_Pencil_")||r.name.StartsWith("The same lamp now fills the sky")||
         r.name.StartsWith("Q04 paired shortcut")||r.transform.parent?.name=="P0H double-sided lacquered section frame"||
         r.name=="Curved exposed plywood frame of the chair"||r.name=="Working desk cap on the workshop's independent floor"||
         r.name.StartsWith("East window")||r.name.StartsWith("Light leak cut by mullion")).ToArray();
      var refSig=guarded.Select(r=>(r.enabled,r.bounds,r.GetComponent<MeshFilter>().sharedMesh,r.sharedMaterial)).ToArray();
      var stars=s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Light>(true)).ToArray();var lighting=stars.Select(LightSeal).ToArray();
      Physics.SyncTransforms();var before=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Phys).ToArray();
      var root=G("P3G / east window opens onto a real exterior court",p.city,Vector3.zero);
      var section=G("Existing wall rebuilt at its own boundary, physically open only at the east sash",root,Vector3.zero);
      var outside=G("Three actual depths behind the unchanged window mullions",root,Vector3.zero);
      var up=GameObject.CreatePrimitive(PrimitiveType.Cube);cube=up.GetComponent<MeshFilter>().sharedMesh;UnityEngine.Object.DestroyImmediate(up);
      var original=wall.sharedMaterial;
      wall.enabled=false;foreach(var r in east3)r.enabled=false;
      const float x0=186.18f,x1=189.38f,y0=13.99f,y1=54.01f,z0=-18.01f,z1=100.01f;
      var lo=wall.bounds.min;var hi=wall.bounds.max;
      void Solid(string name,float ya,float yb,float za,float zb,Material m)
        =>B(name,section,V((x0+x1)*.5f,(ya+yb)*.5f,(za+zb)*.5f),V(x1-x0,yb-ya,zb-za),m);
      Solid("Full original lower shell stays below the sill",lo.y,y0,lo.z,hi.z,original);
      Solid("Full original upper shell stays above the lintel",y1,hi.y,lo.z,hi.z,original);
      Solid("Left exterior cheek ends exactly at the window opening",y0,y1,lo.z,z0,original);
      Solid("Right exterior cheek ends exactly at the window opening",y0,y1,z1,hi.z,original);
      var lintel=Unlit("Muted outside plaster reveals exposed from the interior","a1aa9d");
      var side=Unlit("East sill top slightly more exposed to washed daylight","adbbad");
      B("Low exterior sill at the physically open boundary",section,V((x0+x1)*.5f,13.84f,40.99f),V(3.29f,.36f,118.14f),side);
      B("Short actual depth on the exterior top sill",section,V((x0+x1)*.5f,54.31f,40.99f),V(3.32f,.48f,118.4f),lintel);
      foreach(float z in new[]{-18.36f,100.35f})
         B("Side cut of the existing window into space",section,V((x0+x1)*.5f,34.02f,z),V(3.24f,39.92f,.60f),lintel);
      var nc=new[]{Unlit("Near outside muted slate actual sun plane","879b9e"),Unlit("Near tilt with its structure in cooler air","7d9098"),
          Unlit("Low exterior wall under near slate side","a3adab"),Unlit("Closed volume of the near cut edge","71858d"),Unlit("Dull highlight across the old exterior ridge","91a3a5")};
      var fc=new[]{Unlit("Distant blue grey exterior roof sunlight","9eafb2"),Unlit("Different distant roof shaded face","91a4ab"),
          Unlit("Air light gathers on the far walls","b2bdbb"),Unlit("Diffuse edge detail from far away","8c9ea5"),Unlit("Light across the far ridge","a9b6b7")};
      var el=new[]{Unlit("Far green-grey slope face","a9bbba"),Unlit("Upper distant slope disappears into bright haze","b2c2c0"),
          Unlit("Far terrain rises above the workshop sky line","a4b5b6")};
      B("Exterior paving extends under every house, beyond the original workshop wall",outside,V(283f,-20.41f,47.2f),V(192f,.84f,370f),Unlit("Low outside court with cool daylight","a4b3b0"));
      R("Haze slope is behind the far three-dimensional roofs",outside,HeightField(),Vector3.zero,Vector3.one,el);
      R("Outer sky is genuinely beyond the facade, roofs and haze slope",outside,VoidSky(),Vector3.zero,Vector3.one,
         new[]{Unlit("Wider late-day atmospheric color","ffffff",Day())});
      NearHome(outside,"Near north-facing slate row",201.96f,225.6f,46.6f,81.48f,23.6f,36.7f,nc,true);
      NearHome(outside,"Near separate lower left roof",215.1f,234.9f,-8.2f,18.25f,17.23f,26.15f,nc,false);
      FarHome(outside,"Back roof through the central clear sash",263.4f,23.6f,42.7f,28.1f,27.0f,13.4f,fc,true);
      FarHome(outside,"Upper left sloped roof, not aligned to the old flat panorama",280.6f,17.2f,-7.07f,34.2f,31.3f,7.2f,fc,true);
      FarHome(outside,"Third far low roof below the eastern light",266.6f,25.8f,92.52f,27.9f,28.3f,10.9f,fc,false);
      // Two visibly different roof bands reach an actual shared glazing aperture from a real approach.
      var start=V(72.81f,1.65f,31.04f);var end=V(84.62f,1.65f,31.08f);
      var n=V(213.4f,35.6f,56.6f);var f=V(273.3f,38.9f,49.8f);
      bool Open(Vector3 eye,Vector3 t)=>YR(eye,t,x0)>y0+.3f&&YR(eye,t,x0)<y1-.3f&&ZR(eye,t,x0)>z0+.3&&ZR(eye,t,x0)<z1-.3;
      Need(Open(start,n)&&Open(end,n)&&Open(start,f)&&Open(end,f),"chosen real geometry must look through the opening, not around its absent wall");
      Need(lighting.SequenceEqual(stars.Select(LightSeal)),"P3F light and other stages must not be changed");
      Need(refSig.SequenceEqual(guarded.Select(r=>(r.enabled,r.bounds,r.GetComponent<MeshFilter>().sharedMesh,r.sharedMaterial))),"existing red gate, lamp, glazing sash or route art has changed");
      Physics.SyncTransforms();
      Need(before.SequenceEqual(s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Phys)),"gameplay collider changed under new external court");
      Need(root.GetComponentsInChildren<Collider>(true).Length==0,"outside is nonwalkable through old gameplay boundary; scenic only");
      PlayerSettings.bundleVersion="0.57.0";EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"failed to save isolated source");AssetDatabase.SaveAssets();
      File.WriteAllText(Path.Combine(qa,"p3g-seal.txt"),$"{before.Length} P0 collision signatures and {refSig.Length} existing bridge/gate/window-trim/assembled art signatures unchanged; no exterior colliders. All {lighting.Length} scene light signatures unchanged including P3F daylight. Only east cosmetic wall and three visual card planes replaced. Direct lines from two original feet toward near and farther roof pass through the aperture. The distant sky plane overscans all corners of the real open sash. Opening x={x0:F2} to {x1:F2}, y={y0:F2} to {y1:F2}, z={z0:F2} to {z1:F2}. Near roofs start x=201.96 and 215.1; far roofs start x=263.4–280.6; actual sky stands x=418m.\n");
      EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3g-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(89);}
 }
}
