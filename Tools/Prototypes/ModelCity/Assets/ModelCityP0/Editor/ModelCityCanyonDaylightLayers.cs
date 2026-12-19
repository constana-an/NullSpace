using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityCanyonDaylightLayers
{
 const string D="Assets/ModelCityP0/Hero/P3F ";
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
 static Color H(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
 static void Need(bool yes,string why){if(!yes)throw new Exception(why);}
 static string Phys(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F5}|{c.bounds.max:F5}|{c.transform.rotation:F6}");
 static string Lum(Light l)=>FormattableString.Invariant($"{l.name}|{l.enabled}|{l.type}|{l.cullingMask}|{l.transform.position:F3}|{l.transform.rotation:F5}|{l.color}|{l.range:F3}|{l.intensity:F3}|{l.shadowStrength:F3}|{l.shadows}");
 static Material M(string n,string col,float em=.08f,float s=.19f,Texture2D t=null)
 {
   var m=new Material(Shader.Find("Standard")){color=H(col),mainTexture=t};m.SetFloat("_Glossiness",s);
   if(em>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(col)*em);if(t)m.SetTexture("_EmissionMap",t);}
   AssetDatabase.CreateAsset(m,D+n+".mat");return m;
 }
 static Texture2D Fibre()
 {
   var t=new Texture2D(576,352,TextureFormat.RGB24,true,false){name="Cross-cut strips still absorb blue light",filterMode=FilterMode.Trilinear,anisoLevel=8};
   var p=new Color[t.width*t.height];
   for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
     float u=i/(float)(t.width-1),v=j/(float)(t.height-1);
     float tone=.69f+.14f*Mathf.PerlinNoise(u*5.7f,v*4.9f)+.13f*Mathf.PerlinNoise(u*2.14f,v*46.6f)+.062f*Mathf.PerlinNoise(u*161f,v*114f);
     p[j*t.width+i]=new Color(tone,tone,tone);
   }
   t.SetPixels(p);t.Apply(true);AssetDatabase.CreateAsset(t,D+"pressed card under the old eave.asset");return t;
 }
 static Texture2D ShutterCookie()
 {
   var t=new Texture2D(384,384,TextureFormat.RGBA32,true,true){name="A broad soft-edged off-axis strip, interrupted once by the sill",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
   var p=new Color[t.width*t.height];
   for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
      float x=i/(float)(t.width-1)-.5f,y=j/(float)(t.height-1)-.5f;
      float u=x*.965f+y*.263f,v=y*.965f-x*.263f;
      float a=1-Mathf.SmoothStep(.0f,1f,(Mathf.Abs(u+.033f)-.135f)/.18f);
      float b=1-Mathf.SmoothStep(.0f,1f,(Mathf.Abs(v-.008f)-.153f)/.22f);
      // Soft window edges, never stripes that read as a route or UI.
      float ledge=1-.24f*Mathf.Exp(-Mathf.Pow((v+.108f)/.064f,2));
      float border=Mathf.SmoothStep(0,1,(.495f-Mathf.Max(Mathf.Abs(x),Mathf.Abs(y)))*13f);
      float shade=a*b*ledge*border;
      p[j*t.width+i]=new Color(shade,shade,shade,shade);
   }
   t.SetPixels(p);t.Apply(true);AssetDatabase.CreateAsset(t,D+"real spotlight soft sash cookie.asset");return t;
 }
 static Texture2D SkyDiffusion()
 {
   var t=new Texture2D(704,440,TextureFormat.RGB24,true,false){name="Window brightness recedes toward the top of the true room",filterMode=FilterMode.Trilinear,anisoLevel=4,wrapMode=TextureWrapMode.Clamp};
   var p=new Color[t.width*t.height];
   for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
      float u=i/(float)(t.width-1),v=j/(float)(t.height-1);
      var a=Color.Lerp(H("adbdbd"),H("7e97a3"),v);
      float spread=1.016f+.084f*Mathf.Exp(-Mathf.Pow((u-.31f)/.31f,2)-Mathf.Pow((v-.33f)/.47f,2));
      float grain=.99f+.069f*Mathf.PerlinNoise(u*8.5f,v*4.1f)+.037f*Mathf.PerlinNoise(u*144f,v*143f);
      p[j*t.width+i]=a*spread*grain;
   }
   t.SetPixels(p);t.Apply(true);AssetDatabase.CreateAsset(t,D+"outside sky seen through the tall east sash.asset");return t;
 }
 class Geo
 {
   readonly List<Vector3> pts=new(); readonly List<Vector2> uv=new(); readonly List<int>[] ix;
   public Geo(int m){ix=Enumerable.Range(0,m).Select(_=>new List<int>()).ToArray();}
   public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int m)
   {
     int i=pts.Count;pts.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
     ix[m].AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
   }
   public Mesh Save(string n)
   {
     var a=new Mesh{name=n};a.SetVertices(pts);a.SetUVs(0,uv);a.subMeshCount=ix.Length;
     for(int i=0;i<ix.Length;i++)a.SetTriangles(ix[i],i);
     a.RecalculateBounds();a.RecalculateNormals();AssetDatabase.CreateAsset(a,D+n+".asset");return a;
   }
 }
 static Vector3 At(float u,float v,float y)
 {
   float x=Mathf.Lerp(69.96f,75.30f,u),z=Mathf.Lerp(33.70f,36.08f,v);
   float surface=3.61f+v*.235f+.072f*Mathf.Sin(u*Mathf.PI);
   z+=.14f*u*u*(1-v);
   return V(x,surface+y,z);
 }
 static Mesh Plenum()
 {
   // Physical tuck-under on the actual west model shop eave. Opaque, closed shadow caster with a card edge.
   var g=new Geo(4);const int n=16,m=8;
   for(int i=0;i<n;i++)for(int j=0;j<m;j++)
   {
      float a=i/(float)n,b=(i+1)/(float)n,c=j/(float)m,d=(j+1)/(float)m;
      var a0=At(a,c,0);var b0=At(b,c,0);var c0=At(b,d,0);var d0=At(a,d,0);
      var a1=At(a,c,-.19f);var b1=At(b,c,-.19f);var c1=At(b,d,-.19f);var d1=At(a,d,-.19f);
      g.Q(a0,d0,c0,b0,0);g.Q(a1,b1,c1,d1,1);
      if(j==0){
         g.Q(a0,b0,At(b,c,-.048f),At(a,c,-.048f),2);
         g.Q(At(a,c,-.048f),At(b,c,-.048f),At(b,c,-.105f),At(a,c,-.105f),3);
         g.Q(At(a,c,-.105f),At(b,c,-.105f),b1,a1,2);
      }
      if(j==m-1)g.Q(c0,d0,d1,c1,3);
      if(i==0)g.Q(d0,a0,a1,d1,2);
      if(i==n-1)g.Q(b0,c0,c1,b1,2);
   }
   return g.Save("closed existing canopy extension casts a real shadow across the first half of the pencil");
 }
 static Transform G(string n,Transform p,Vector3 at)
 {
   var o=new GameObject(n).transform;o.SetParent(p,true);o.position=at;o.gameObject.layer=p.gameObject.layer;return o;
 }
 static void PrepareLook(Light l,Vector3 at,Vector3 look) { l.transform.SetPositionAndRotation(at,Quaternion.LookRotation(look-at)); }
 public static void Prepare()
 {
   string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
   try{
      var s=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
      var p=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityP0>(true)).Single();
      var old=p.city.GetComponentsInChildren<MeshRenderer>(true);
      var lights=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Light>(true)).ToArray();
      var sun=lights.Single(l=>l.name=="P0 daylight");
      var warm=lights.Single(l=>l.name.StartsWith("Daylight falls diagonally through the model canopy"));
      var wash=lights.Single(l=>l.name=="Pencil cross section window bounce");
      var well=lights.Single(l=>l.name.StartsWith("Loose board daylight reveals two torn plies"));
      var held=lights.Where(l=>l!=warm&&l!=wash&&l!=well).ToArray();
      var heldSig=held.Select(Lum).ToArray();
      var rig=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityP0FinaleLook>(true)).Single();
      var mix=rig.lights.ToArray();var oldMix=mix.Select(e=>(e.source,e.day,e.dusk)).ToArray();
      var sky=old.Single(r=>r.name=="Open-air gradient behind original timber and inset sill"&&r.bounds.center.x>170f);
      var guards=p.city.Cast<Transform>().Where(t=>t.name.StartsWith("P3B / one drawn street")||t.name.StartsWith("P3C / occupied studio")||t.name.StartsWith("P3D / one model plate")||t.name.StartsWith("P3E / paper court")).ToArray();
      Need(guards.Length==4,"P3B / P3C / P3D / P3E scene is not the clean baseline");
      var keep=old.Where(r=>r!=sky&&(guards.Any(t=>r.transform.IsChildOf(t))||r.name.Contains("Q04_Pencil_")||r.name.StartsWith("The same lamp now fills the sky")||
                   r.name.StartsWith("Q04 paired shortcut")||r.transform.parent?.name=="P0H double-sided lacquered section frame")).ToArray();
      var refSig=keep.Select(r=>(r.enabled,r.bounds,r.sharedMaterial,r.GetComponent<MeshFilter>().sharedMesh)).ToArray();
      Physics.SyncTransforms();var before=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Phys).ToArray();
      Need(sun.type==LightType.Directional&&sun.shadows!=LightShadows.None&&Math.Abs(sun.transform.forward.y)>.5f,"scene requires the original actual daylight");
      float GroundYaw(float x,float z)
      {
         var p0=V(x,.014f,z);return -((3.69f-p0.y)/sun.transform.forward.y);
      }
      bool BehindEave(float x,float z)
      {
         var at=V(x,.014f,z)-sun.transform.forward*GroundYaw(x,z);
         return at.x>70.1f&&at.x<75.14f&&at.z>33.88f&&at.z<35.91f;
      }
      Need(BehindEave(75.95f,31f)&&!BehindEave(81.22f,31f),"the true light geometry must shadow the near pencil, not whole bridge");
      var root=G("P3F / real daylight falls across the pencil approach",p.city,Vector3.zero);
      var wood=Fibre();
      var cast=M("same side eave colour under cool window shade","64736c",.10f,.15f,wood);
      var back=M("dark underside of the existing eave","3e4a4c",.07f,.16f,wood);
      var raw=M("exposed true fold raw paper line","af916d",.10f,.20f,wood);
      var glue=M("short shadow seam in the folded edge","5a5246",.10f,.16f,wood);
      var t=G("Opaque folded eave physically shades the original pencil",root,Vector3.zero);
      t.gameObject.AddComponent<MeshFilter>().sharedMesh=Plenum();
      var r0=t.gameObject.AddComponent<MeshRenderer>();r0.sharedMaterials=new[]{cast,back,raw,glue};
      r0.shadowCastingMode=ShadowCastingMode.TwoSided;r0.receiveShadows=true;
      // Keep another, brighter portion on the destination. This is a static window-shaped fill using the original fixture,
      // with an actual soft shadow + projected sash; no exposure ramp or camera lock.
      PrepareLook(warm,V(83.96f,3.69f,27.43f),V(86.86f,1.31f,31.17f));
      warm.intensity=4.24f;warm.color=H("ffe7c5");warm.range=10.50f;warm.spotAngle=60f;warm.innerSpotAngle=37f;
      warm.cookie=ShutterCookie();warm.shadows=LightShadows.Soft;warm.shadowStrength=.56f;warm.shadowBias=.071f;warm.shadowNormalBias=.26f;
      for(int idx=0;idx<mix.Length;idx++)if(mix[idx].source==warm){mix[idx].day=mix[idx].dusk=4.24f;}
      // Keep cool subsurface fill in the canyon; only one local overly flat fill is reduced in both existing mixer entries.
      wash.color=H("b3c8d0");
      for(int idx=0;idx<mix.Length;idx++)if(mix[idx].source==wash)mix[idx].day=mix[idx].dusk=.37f;
      wash.intensity=.37f;
      well.intensity=.63f;well.color=H("c7d8dd");
      for(int idx=0;idx<mix.Length;idx++)if(mix[idx].source==well)mix[idx].day=mix[idx].dusk=.63f;
      rig.lights=mix;
      // Short reflected daylight from the workshop paper beyond the doorway, softly spreads across the floor
      // without a second hard shadow. Out of reach of the original descent or other puzzles.
      var returnLight=G("Reflected light from the actual drafting paper beyond the red frame",root,V(88.02f,3.68f,32.70f)).gameObject.AddComponent<Light>();
      returnLight.type=LightType.Spot;returnLight.cullingMask=1<<9;returnLight.renderMode=LightRenderMode.ForcePixel;
      returnLight.color=H("f3ead7");returnLight.intensity=1.35f;returnLight.range=6.05f;
      returnLight.spotAngle=74f;returnLight.innerSpotAngle=44f;returnLight.shadows=LightShadows.None;
      PrepareLook(returnLight,V(88.02f,3.68f,32.70f),V(87.03f,.08f,30.80f));
      var diffused=new Material(sky.sharedMaterial){name="P3F same east glass, separated daylight plateau",mainTexture=SkyDiffusion()};
      AssetDatabase.CreateAsset(diffused,D+"same outside east glass with softer distant brightness.mat");sky.sharedMaterial=diffused;
      Need(heldSig.SequenceEqual(held.Select(Lum)),"any light outside these three existing Q04 sources must be unchanged");
      for(int i=0;i<mix.Length;i++)if(mix[i].source!=warm&&mix[i].source!=wash&&mix[i].source!=well)Need(oldMix[i]==(mix[i].source,mix[i].day,mix[i].dusk),"changing the ambient or outside puzzle lighting is out of scope");
      Need(refSig.SequenceEqual(keep.Select(r=>(r.enabled,r.bounds,r.sharedMaterial,r.GetComponent<MeshFilter>().sharedMesh))),"changed original pencil, gates, or previous art geometry/material");
      Need(sky.GetComponent<MeshFilter>().sharedMesh&&root.GetComponentsInChildren<Collider>(true).Length==0,"daylight rig must not add collision");
      Physics.SyncTransforms();
      Need(before.SequenceEqual(s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Phys)),"original physics changed");
      EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"cannot save independent test");
      PlayerSettings.bundleVersion="0.56.0";AssetDatabase.SaveAssets();
      File.WriteAllText(Path.Combine(qa,"p3f-seal.txt"),$"{before.Length} unchanged original P0 colliders and {keep.Length} selected original/previous round meshes and materials; deliberately no collision on the eave. {heldSig.Length} unmodified light signatures outside the three local fixtures, same world ambient and daylight direction. An additional short, non-shadow-casting paper bounce stays entirely on the far approach. The new eave physically intersects the original sunlight ray at x=75.95m of the pencil but not x=81.22m. Only the existing east unlit sky material is diffused. Degree of shadow and readability verified on actual rendered frames, not this geometric inference.\n");
      File.WriteAllLines(Path.Combine(qa,"p3f-fixtures.txt"),new[]{Lum(sun),Lum(warm),Lum(wash),Lum(well),Lum(returnLight)});
      EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3f-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(89);}
 }
}
