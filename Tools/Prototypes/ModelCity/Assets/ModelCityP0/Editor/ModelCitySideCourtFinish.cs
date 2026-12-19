using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCitySideCourtFinish
{
 const string D="Assets/ModelCityP0/Hero/P3E ";
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
 static Color H(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
 static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
 static string Seal(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F5}|{c.bounds.max:F5}|{c.transform.rotation:F6}");
 static Mesh cube,cyl;
 static Mesh Prim(PrimitiveType t){var a=GameObject.CreatePrimitive(t);var m=a.GetComponent<MeshFilter>().sharedMesh;UnityEngine.Object.DestroyImmediate(a);return m;}
 static Transform G(string n,Transform h,Vector3 p)
 {
   var o=new GameObject(n).transform;o.SetParent(h,true);o.position=p;o.gameObject.layer=h.gameObject.layer;return o;
 }
 static Renderer R(string n,Transform h,Mesh m,Vector3 at,Vector3 dim,Material[] mats,bool shadow=false)
 {
   var o=G(n,h,at);o.localScale=dim;o.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
   var r=o.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mats;r.shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off;return r;
 }
 static Transform B(string name,Transform h,Vector3 p,Vector3 d,Material mat,bool shadow=false)=>R(name,h,cube,p,d,new[]{mat},shadow).transform;
 static Transform Rod(string name,Transform h,Vector3 a,Vector3 b,float dia,Material mat)
 {
   var t=R(name,h,cyl,(a+b)*.5f,V(dia,(b-a).magnitude*.50f,dia),new[]{mat}).transform;
   t.rotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);return t;
 }
 static Material M(string title,string hex,float lum=.095f,float gloss=.17f,Texture2D t=null)
 {
   var m=new Material(Shader.Find("Standard")){color=H(hex),mainTexture=t};m.SetFloat("_Glossiness",gloss);
   if(lum>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(hex)*lum);if(t)m.SetTexture("_EmissionMap",t);}
   AssetDatabase.CreateAsset(m,D+title+".mat");return m;
 }
 static Texture2D Grain(string n,bool paper)
 {
   var t=new Texture2D(512,384,TextureFormat.RGB24,true,false){name=n,filterMode=FilterMode.Trilinear,anisoLevel=4};
   var p=new Color[t.width*t.height];
   for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
     float u=i/(float)(t.width-1),v=j/(float)(t.height-1);
     float k=Mathf.PerlinNoise(u*8.3f,v*5.3f);
     float a=paper?Mathf.PerlinNoise(u*67.7f,v*56.4f):Mathf.PerlinNoise(u*88f+k*.51f,v*3.8f);
     float x=.70f+.10f*k+.125f*a+.054f*Mathf.PerlinNoise(u*189f,v*133.7f);
     p[j*t.width+i]=new Color(x,x,x);
   }
   t.SetPixels(p);t.Apply(true);AssetDatabase.CreateAsset(t,D+n+".asset");return t;
 }
 class Geo{
   readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] k;
   public Geo(int m){k=Enumerable.Range(0,m).Select(_=>new List<int>()).ToArray();}
   public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int i,bool back=true,Vector2[] tex=null)
   {
      int j=v.Count;v.AddRange(new[]{a,b,c,d});uv.AddRange(tex??new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
      k[i].AddRange(new[]{j,j+1,j+2,j,j+2,j+3});if(back)Q(d,c,b,a,i,false,tex?.Reverse().ToArray());
   }
   public Mesh Save(string title)
   {
      var m=new Mesh{name=title};m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=k.Length;
      for(int i=0;i<k.Length;i++)m.SetTriangles(k[i],i);
      m.RecalculateBounds();m.RecalculateNormals();AssetDatabase.CreateAsset(m,D+title+".asset");return m;
   }
 }
 static Mesh NorthCourtCladding(Bounds b,bool rear)
 {
   var g=new Geo(5);
   var s=b.min;var e=b.max;var zmid=(s.z+e.z)*.5f;
   float h=e.y,dx=e.x-s.x,dz=e.z-s.z,lip=rear?.18f:.13f;
   // Continuous folded wet-paper mantle follows the box face. Recesses are raised frames on the real envelope:
   // they are visibly blind seams, not openings into collision.
   Vector3 S(float u,float y,float d)=>V(s.x+u*dx,y,s.z-d);
   Vector3 W(float u,float y,float d)=>V(s.x-d,y,s.z+u*dz);
   void Face(Func<float,float,float,Vector3> p,int cnt)
   {
     for(int i=0;i<cnt;i++){
       float u=i/(float)cnt,w=(i+1)/(float)cnt, edge=.017f;
       float yBottom=.24f+(i%2)*.085f,yTop=h-(rear?.82f:.61f);
       g.Q(p(u+edge,yBottom,.026f),p(w-edge,yBottom,.026f),p(w-edge,yTop,.041f),p(u+edge,yTop,.041f),i%3==1?1:0);
       // Vertically folded paper end with an actual exposed thickness; a black seam is only a score.
       g.Q(p(u,yBottom,.015f),p(u+edge,yBottom,.026f),p(u+edge,yTop,.041f),p(u,yTop,.015f),2);
       g.Q(p(w-edge,yBottom,.026f),p(w,yBottom,.016f),p(w,yTop,.013f),p(w-edge,yTop,.041f),2);
       for(int row=0;row<3;row++){
         float y=(rear?2.2f:1.86f)+row*(rear?2.07f:1.62f)+(i%3)*.10f;
         float a=Mathf.Lerp(u,w,.15f),c=Mathf.Lerp(u,w,.80f);
         g.Q(p(a,y,.047f),p(c,y,.047f),p(c,y+.077f,.047f),p(a,y+.077f,.047f),2);
         // One stopped panel per row with a narrow warm face and no lit interior, not a new red doorway.
         float sw=Mathf.Lerp(a,c,.22f+(i%3)*.13f);
         if((row+i)%4==0){
           g.Q(p(a,y-.20f,.091f),p(sw,y-.20f,.091f),p(sw,y-.035f,.091f),p(a,y-.035f,.091f),3);
           g.Q(p(a,y-.035f,.091f),p(sw,y-.035f,.091f),p(sw,y+.051f,.051f),p(a,y+.051f,.051f),4);
         }
       }
     }
   }
   Face(S,rear?4:4);Face(W,rear?5:4);
   // The original roof has its exact collision height. Turn the trim down, not into another standing platform.
   g.Q(V(s.x-lip,h-.064f,s.z-lip),V(e.x+.042f,h-.064f,s.z-lip),V(e.x+.042f,h+.027f,zmid),V(s.x-lip,h+.027f,zmid),3);
   g.Q(V(s.x-lip,h-.064f,s.z-lip),V(s.x-lip,h+.027f,zmid),V(s.x-lip,h-.17f,e.z+.048f),V(s.x-lip,h-.37f,e.z+.048f),2);
   g.Q(V(s.x-lip,h-.37f,s.z-lip),V(e.x+.042f,h-.37f,s.z-lip),V(e.x+.042f,h-.064f,s.z-lip),V(s.x-lip,h-.064f,s.z-lip),4);
   for(int j=0;j<5;j++){
      float x=s.x+dx*(.10f+j*.184f);
      g.Q(V(x,h-.058f,s.z-.105f),V(x+.052f,h-.058f,s.z-.105f),V(x+.052f,h+.031f,zmid),V(x,h+.031f,zmid),2);
   }
   return g.Save(rear?"folded higher workshop block keeps the existing north collision":"folded lower side building uses the original enclosure");
 }
 static Mesh LeanSheet(int index,float width,float height,float lean)
 {
   var g=new Geo(4);
   Vector3 A(float u,float v,float side)
   {
      float turn=.36f*Mathf.Sin(v*Mathf.PI)*Mathf.Pow(u-.51f,2f)+.35f*v*v;
      return V((u-.5f)*width,v*height,side+lean*v+turn);
   }
   for(int i=0;i<28;i++)for(int j=0;j<32;j++)
   {
      float a=i/28f,b=(i+1)/28f,c=j/32f,d=(j+1)/32f;
      g.Q(A(a,c,0),A(b,c,0),A(b,d,0),A(a,d,0),index==1?1:0,true,new[]{new Vector2(a,c),new Vector2(b,c),new Vector2(b,d),new Vector2(a,d)});
      if(i==0||i==27){float u=i==0?a:b;g.Q(A(u,c,0),A(u,d,0),A(u,d,.105f),A(u,c,.105f),2);}
   }
   void Line(float u,float v,float x,float y,float w)
   {
      var d=new Vector2(y-v,u-x).normalized*w;
      g.Q(A(u-d.x,v-d.y,-.016f),A(x-d.x,y-d.y,-.016f),A(x+d.x,y+d.y,-.016f),A(u+d.x,v+d.y,-.016f),3);
   }
   if(index!=2){
      Line(.13f,.20f,.84f,.20f,.0032f);Line(.13f,.79f,.84f,.79f,.0032f);
      Line(.13f,.20f,.13f,.79f,.0024f);Line(.84f,.20f,.84f,.79f,.0023f);
      for(int k=0;k<5;k++)
      {
         float a=.23f+k*.103f;
         Line(a,.31f,a,.61f,.0019f);Line(a,.59f,a+.078f,.51f,.0018f);
         Line(a,.31f,a+.079f,.31f,.0023f);
      }
      Line(.215f,.66f,.76f,.66f,.0022f);Line(.22f,.34f,.74f,.34f,.0018f);
   }
   return g.Save("soft bent working elevation "+index);
 }
 static bool CourtPart(string n)
 {
   return n=="SM_MC_L1_S15_ShadowCourtLower"||n=="SM_MC_L1_S16_NorthMuseumLower"||
          n=="SM_MC_L1_Q06_NPlatform"||n=="SM_MC_L1_Q06_WPlatform"||n=="SM_MC_L1_Q06_to_NorthMuseum"||
          (n.StartsWith("SM_MC_L1_Q07_")&&(n.Contains("_Col")||n.Contains("_OverheadBeam")||n.EndsWith("_NorthWall")||n.EndsWith("_HighNorthMuseum")));
 }
 public static void Prepare()
 {
   string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
   try{
     var s=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
     var p=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityP0>(true)).Single();
     var old=p.city.GetComponentsInChildren<MeshRenderer>(true);
     var guides=p.city.Cast<Transform>().Where(x=>x.name.StartsWith("P3B / one drawn street")||x.name.StartsWith("P3C / occupied studio")||x.name.StartsWith("P3D / one model plate")).ToArray();
     Need(guides.Length==3,"requires all three previous staged rounds");
     bool Guard(MeshRenderer r)=>r.name.Contains("Q04_Pencil_")||r.name.StartsWith("The same lamp now fills the sky")||r.name.Contains("L1 G04")||
         r.name.StartsWith("Q04 paired shortcut")||guides.Any(t=>r.transform.IsChildOf(t));
     var references=old.Where(Guard).ToArray();
     var states=references.Select(r=>(r.enabled,r.bounds,r.sharedMaterial,r.GetComponent<MeshFilter>().sharedMesh)).ToArray();
     var silhouettes=old.Where(r=>r.name=="SM_MC_L1_StreetMass12"||r.name=="SM_MC_L1_StreetMass13").OrderBy(r=>r.name).ToArray();
     var court=old.Where(r=>CourtPart(r.name)).ToArray();
     var easels=old.Where(r=>r.name.StartsWith("Easel sheets in the far room ")).ToArray();
     Need(silhouettes.Length==2&&silhouettes.All(r=>r.GetComponent<Collider>())&&court.Length==21&&court.All(r=>r.GetComponent<Collider>()),"original side buildings and gallery are not disposable graybox objects");
     Need(easels.Length==5&&easels.All(r=>!r.GetComponent<Collider>()),"change only the original noninteractive easel sheet props");
     var actual=silhouettes.Concat(court).ToArray();
     var body=actual.Select(r=>(r.enabled,r.bounds,r.GetComponent<MeshFilter>().sharedMesh)).ToArray();
     Physics.SyncTransforms();var before=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Seal).ToArray();
     var h=G("P3E / paper court sits left of the original approach",p.city,Vector3.zero);
     var side=G("The side court reads as folded models, not a new gate",h,Vector3.zero);
     var storage=G("Low full-scale rack holds the old tall sheets outside the model",h,Vector3.zero);
     cube=Prim(PrimitiveType.Cube);cyl=Prim(PrimitiveType.Cylinder);
     var paperTex=Grain("soft laid craft stock",true);var woodTex=Grain("strong grain at the cut edge only",false);
     var petrol=M("quiet dead blue-green paper cladding","6f7870",.12f,.15f,paperTex);
     var muted=M("slate clay surface behind the entrance","77786d",.10f,.16f,paperTex);
     var ink=M("recess dark old paper joint","4c5550",.12f);
     var edge=M("thin warm knife-cut card edge","a38a63",.106f,.18f,woodTex);
     var ash=M("existing workshop ash yellowed with use","8d7656",.125f,.18f,woodTex);
     var timber=M("burnished oak dark below the old court","655a49",.095f,.16f,woodTex);
     var paper=M("used tracing sheets after the light fades","bdad8c",.12f,.14f,paperTex);
     var faded=M("blue-green backer beside the linen","82918c",.13f,.17f,paperTex);
     var graphite=M("thin faint graphite, not a sign","676d61",.10f);
     foreach(var r in court)
     {
        var m=r.name.Contains("_Col")||r.name.Contains("_OverheadBeam")?timber:r.name.EndsWith("_NorthWall")?muted:petrol;
        r.sharedMaterials=r.sharedMaterials.Select(_=>m).ToArray();
        if(r.name.Contains("_Col")){
           var c=r.bounds.center;var z=r.bounds.size;
           B("Calm end-grain cap on retained actual north pillar",side,V(c.x,8.96f,c.z),V(z.x+.087f,.26f,z.z+.098f),edge);
           B("The north colonnade shoe remains over the same structural mesh",side,V(c.x,4.35f,c.z),V(z.x+.101f,.25f,z.z+.104f),timber);
        }
     }
     foreach(var r in silhouettes)
     {
        bool rear=r.name.EndsWith("12");
        r.sharedMaterials=r.sharedMaterials.Select(_=>rear?muted:petrol).ToArray();
        R(rear?"Higher side elevation follows the existing white block":"Folded street mass takes the glare out of the left edge",side,
           NorthCourtCladding(r.bounds,rear),Vector3.zero,Vector3.one,new[]{petrol,muted,ink,edge,ash});
        var lo=r.bounds.min;var hi=r.bounds.max;
        B("Thin stepped collar at the foot, not a horizontal route",side,V(lo.x-.057f,.139f,(lo.z+hi.z)*.5f),V(.18f,.19f,hi.z-lo.z+.10f),timber);
        B("Face at the original real corner meets the actual plank joint",side,V((lo.x+hi.x)*.5f,.101f,lo.z-.033f),V(hi.x-lo.x+.078f,.195f,.116f),ash);
        B("Fine quiet line under the folded sheet before entering the red gate",side,V(lo.x-.062f,hi.y-.63f,(lo.z+hi.z)*.5f),V(.155f,.095f,hi.z-lo.z-.08f),timber);
     }
     // Low rail and keyed paper edge under the ACTUAL side court, not a second crossing to that part of the model.
     B("Separate narrow ash carrier under the actual court, fully outside the Q04 plate",side,V(109.97f,-.742f,55.65f),V(24.63f,.91f,21.70f),timber);
     B("Exposed folded lighter court lamination faces the real floor edge",side,V(97.633f,-.588f,55.65f),V(.14f,.18f,21.1f),edge);
     B("The shadow line sits inside the old corner, below standing surfaces",side,V(109.97f,-.30f,44.77f),V(24.57f,.13f,.15f),ash);
     foreach(float x in new[]{100.1f,119.8f})B("Two solid runners carry the court down to the existing display board",side,V(x,-1.75f,55.65f),V(1.70f,1.15f,20.20f),ink);
     foreach(var a in easels)a.enabled=false;
     const float zc=101.8f;float floor=old.Single(o=>o.name=="Outer real floor beneath workbench").bounds.max.y;
     Need(Mathf.Abs(floor+19.8f)<.03f,"replacement rack must be set on the actual outer floor");
     // On the far side of the actual desk edge z=93, the old full-size working sheets sit in a physical storage rack.
     B("One low rail where old sheets really bear their bottom edge",storage,V(137.7f,floor+18.38f,zc-3.6f),V(46.7f,1.08f,9.01f),timber);
     B("Raised edge lip holds the three sheets away from the viewer",storage,V(137.7f,floor+19.54f,zc-7.50f),V(46.0f,2.18f,.82f),ash);
     B("An open shelf sits under the paper rack, grounded not floating",storage,V(137.7f,floor+4.2f,zc-2.0f),V(43.9f,.71f,7.13f),timber);
     foreach(float x in new[]{117.1f,132.3f,150.6f,158.2f}){
        foreach(float z in new[]{zc-6.29f,zc+1.30f})
           B("Floor bearing foot under the full size rack",storage,V(x,floor+9.1f,z),V(1.39f,18.20f,1.68f),timber);
        Rod("Rack brace behind the cards preserves the opening to the floor",storage,V(x,floor+18.56f,zc+1.05f),V(x,floor+38.7f,zc+7.2f),1.04f,timber);
     }
     Rod("Long back rail prevents the old sheets falling toward the window",storage,V(115.0f,15.1f,zc+.70f),V(159.3f,15.1f,zc+.70f),1.37f,ash);
     for(int j=0;j<3;j++)
     {
        float x=122.8f+j*13.68f, height=j==1?24.7f:j==2?17.08f:20.4f, a=j==1?-.29f:j==2?.14f:0;
        var r=R("Paper drawing seated in the far physical low rack "+j,storage,LeanSheet(j,13.13f-(j%2)*.56f,height,5.6f-(j%2)*.41f),
           V(x,floor+18.94f,zc-4.13f+a),Vector3.one,new[]{paper,faded,edge,graphite});
        r.transform.rotation=Quaternion.Euler(0,j==1?-7f:3f,0);
        B("One little wood block within the rack restrains the leaning sheet",storage,V(x+2.1f,floor+19.63f,zc-4.73f),V(2.25f,1.44f,1.23f),ash);
     }
     Physics.SyncTransforms();
     Need(before.SequenceEqual(s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Seal)),"changed original colliders/activation");
     Need(states.SequenceEqual(references.Select(r=>(r.enabled,r.bounds,r.sharedMaterial,r.GetComponent<MeshFilter>().sharedMesh))),"changed original entrance and workshop visual objects");
     Need(body.SequenceEqual(actual.Select(r=>(r.enabled,r.bounds,r.GetComponent<MeshFilter>().sharedMesh))),"changed active meshes or bounds of original side court");
     Need(!h.GetComponentsInChildren<Collider>(true).Any(),"set dressing only, there is no shortcut");
     EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"could not save isolated source");
     PlayerSettings.bundleVersion="0.55.0";AssetDatabase.SaveAssets();
     File.WriteAllText(Path.Combine(qa,"p3e-seal.txt"),$"{before.Length} original physics signatures unchanged. {actual.Length} original side-court mesh/bounds/active signatures unchanged; added folded treatment, a carrier and details. {states.Length} P3B/C/D and original Q04 hero references unchanged. Five render-only floating boards replaced by a grounded rack with three real sheet meshes, none collidable. No gameplay camera changes.\n");
     EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3e-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(89);}
 }
}
