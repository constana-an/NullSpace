using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityModelMount
{
    const string D="Assets/ModelCityP0/Hero/P3D ";
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static Color H(string s){ColorUtility.TryParseHtmlString("#"+s,out var c);return c;}
    static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
    static string Seal(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F5}|{c.bounds.max:F5}|{c.transform.rotation:F6}");
    static Transform G(string n,Transform p,Vector3 at)
    {
       var o=new GameObject(n).transform;o.SetParent(p,true);o.position=at;o.gameObject.layer=p.gameObject.layer;return o;
    }
    static Mesh cube,cyl;
    static Mesh Unit(PrimitiveType t)
    {
       var o=GameObject.CreatePrimitive(t);var m=o.GetComponent<MeshFilter>().sharedMesh;UnityEngine.Object.DestroyImmediate(o);return m;
    }
    static Renderer R(string n,Transform h,Mesh m,Vector3 pos,Vector3 dim,Material[] mats,bool cast)
    {
       var o=G(n,h,pos);o.localScale=dim;o.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
       var r=o.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mats;r.shadowCastingMode=cast?ShadowCastingMode.On:ShadowCastingMode.Off;return r;
    }
    static Transform Box(string n,Transform h,Vector3 pos,Vector3 dim,Material m,bool cast=false)=>R(n,h,cube,pos,dim,new[]{m},cast).transform;
    static Transform Rod(string n,Transform h,Vector3 a,Vector3 b,float dia,Material m,bool cast=false)
    {
       var t=R(n,h,cyl,(a+b)*.5f,V(dia,(b-a).magnitude*.5f,dia),new[]{m},cast).transform;t.rotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);return t;
    }
    static Material M(string name,string hex,float lum,float polish=.17f,Texture2D pattern=null)
    {
       var m=new Material(Shader.Find("Standard")){color=H(hex),mainTexture=pattern};m.SetFloat("_Glossiness",polish);
       if(lum>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(hex)*lum);if(pattern)m.SetTexture("_EmissionMap",pattern);}
       AssetDatabase.CreateAsset(m,D+name+".mat");return m;
    }
    static Texture2D Grain(string n,bool wood)
    {
       var t=new Texture2D(640,384,TextureFormat.RGB24,true,false){filterMode=FilterMode.Trilinear,anisoLevel=6};
       var p=new Color[t.width*t.height];
       for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
          float u=i/(float)(t.width-1),v=j/(float)(t.height-1);
          float w=Mathf.PerlinNoise(u*6.8f+v*.09f,v*6.4f);
          float a=wood?Mathf.PerlinNoise(u*(77.6f+5f*w)+w*.78f,v*2.28f):Mathf.PerlinNoise(u*61.3f,v*51.7f);
          float x=.68f+.13f*w+.133f*a+.07f*Mathf.PerlinNoise(u*197.2f,v*146.5f);
          if(wood)x-=.075f*Mathf.Pow((Mathf.Sin(128*u+1.79f*w)*.5f+.5f),11f);
          p[j*t.width+i]=new Color(x,x,x);
       }
       t.SetPixels(p);t.Apply(true);AssetDatabase.CreateAsset(t,D+n+".asset");return t;
    }
    sealed class Geo
    {
       readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] tri;
       public Geo(int n){tri=Enumerable.Range(0,n).Select(_=>new List<int>()).ToArray();}
       public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int k,bool back=true,Vector2[] tex=null)
       {
          int j=v.Count;v.AddRange(new[]{a,b,c,d});uv.AddRange(tex??new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
          tri[k].AddRange(new[]{j,j+1,j+2,j,j+2,j+3});if(back)Q(d,c,b,a,k,false,tex?.Reverse().ToArray());
       }
       public void T(Vector3 a,Vector3 b,Vector3 c,int k,Vector2 at,Vector2 bt,Vector2 ct,bool back=false)
       {
          int j=v.Count;v.AddRange(new[]{a,b,c});uv.AddRange(new[]{at,bt,ct});tri[k].AddRange(new[]{j,j+1,j+2});
          if(!back)T(c,b,a,k,ct,bt,at,true);
       }
       public Mesh Save(string n)
       {
          var m=new Mesh{name=n};m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=tri.Length;
          for(int k=0;k<tri.Length;k++)m.SetTriangles(tri[k],k);
          m.RecalculateBounds();m.RecalculateNormals();AssetDatabase.CreateAsset(m,D+n+".asset");return m;
       }
    }
    static Mesh Board(string n,float x1,float x2,float z1,float z2,float top,float thickness)
    {
       var b=new Geo(5);
       float cx=(x1+x2)*.5f,cz=(z1+z2)*.5f;
       var rim=new[]{new Vector2(x1,z1+.95f),new Vector2(x1+.95f,z1),new Vector2(x2-1.10f,z1),new Vector2(x2,z1+.96f),new Vector2(x2,z2-.96f),new Vector2(x2-1.04f,z2),new Vector2(x1+1.31f,z2),new Vector2(x1,z2-.95f)};
       Vector3 At(Vector2 a,float d,float inset=0)
          =>V(Mathf.MoveTowards(a.x,cx,inset),top-d,Mathf.MoveTowards(a.y,cz,inset));
       Vector2 UV(Vector3 a)=>new((a.x-x1)/9.7f,(a.z-z1)/17.7f);
       var cuts=new[] {0f,.11f,.255f,.30f,.47f,.54f,.68f,1f};
       var matByLayer=new[]{1,2,3,1,3,2,4};
       for(int i=0;i<rim.Length;i++){
          var a=rim[i];var c=rim[(i+1)%rim.Length];
          var va=At(a,0,.082f);var vc=At(c,0,.082f);var co=V(cx,top,cz);
          b.T(co,vc,va,0,UV(co),UV(vc),UV(va));
          for(int layer=0;layer<cuts.Length-1;layer++){
             float da=cuts[layer]*thickness,db=cuts[layer+1]*thickness;
             float ia=layer==0?.082f:layer==cuts.Length-2?.14f:0;
             float ib=layer==cuts.Length-2?.34f:0;
             float u=Vector2.Distance(a,c)/18f;
             b.Q(At(a,da,ia),At(c,da,ia),At(c,db,ib),At(a,db,ib),matByLayer[layer],true,
                 new[]{new Vector2(0,da/4f),new Vector2(u,da/4f),new Vector2(u,db/4f),new Vector2(0,db/4f)});
          }
          b.T(V(cx,top-thickness,cz),At(a,thickness,.34f),At(c,thickness,.34f),4,UV(co),UV(va),UV(vc));
       }
       return b.Save(n);
    }
    static Mesh ClampProfile()
    {
       var q=new Geo(3);
       var path=new[]{new Vector2(-.82f,.54f),new Vector2(-.34f,.80f),new Vector2(.67f,.84f),new Vector2(1.05f,.62f),
         new Vector2(1.30f,.16f),new Vector2(1.35f,-.15f),new Vector2(1.35f,-2.67f),new Vector2(1.22f,-3.02f),
         new Vector2(.85f,-3.32f),new Vector2(.22f,-3.45f),new Vector2(-.92f,-3.40f)};
       Vector3 At(int i,int d,float bevel)
       {
          var a=path[Mathf.Max(0,i-1)];var b=path[Mathf.Min(i+1,path.Length-1)];
          var r=new Vector2(-(b.y-a.y),b.x-a.x).normalized;
          var off=r*((d%2==0?1f:-1f)*(.236f-bevel));
          return V((d<2?1f:-1f)*(.315f-bevel),path[i].y+off.y,path[i].x+off.x);
       }
       for(int i=0;i<path.Length-1;i++)
       {
          q.Q(At(i,0,.048f),At(i+1,0,.048f),At(i+1,1,.048f),At(i,1,.048f),0);
          q.Q(At(i,2,.048f),At(i+1,2,.048f),At(i+1,3,.048f),At(i,3,.048f),0);
          foreach(int edge in new[]{0,1}){
             var a=At(i,edge,0);var b=At(i+1,edge,0);a.x=.269f;b.x=.269f;
             var c=a;var d=b;c.x=-.269f;d.x=-.269f;
             q.Q(a,b,d,c,1);
             q.Q(At(i,edge,.048f),At(i+1,edge,.048f),b,a,2);
             q.Q(c,d,At(i+1,edge+2,.048f),At(i,edge+2,.048f),2);
          }
       }
       q.Q(At(0,0,.048f),At(0,1,.048f),At(0,3,.048f),At(0,2,.048f),0);
       int j=path.Length-1;q.Q(At(j,0,.048f),At(j,1,.048f),At(j,3,.048f),At(j,2,.048f),0);
       return q.Save("one cast C clamp with genuine open throat and bevelled rim");
    }
    static void Clamp(Transform p,Mesh m,float x,float z,float y,float k,Material cast,Material paint,Material edge,Material spindle,Material pad)
    {
       var g=G("Side holdfast clamps a shim against the removable street plate",p,V(x,y,z));
       R("Rounded body passes around the true exposed edge",g,m,V(x,y,z),V(k,1f,k),new[]{paint,cast,edge},false);
       Vector3 P(float a,float b,float c)=>V(x+a*k,y+b,z+c*k);
       var dim=V(1.18f*k,.29f,1.64f*k);
       Box("Compressed birch shim stops the jaw denting the model",g,P(0,.133f,-.68f),dim,pad,true);
       Rod("Upper captive pad actually presses the birch shim",g,P(0,.265f,-.80f),P(0,.386f,-.80f),.70f*k,cast);
       Rod("Rough exposed threaded vertical spindle",g,P(0,-4.17f,-.82f),P(0,-2.31f,-.82f),.27f*k,spindle);
       Rod("Wide swivel foot catches under the real board",g,P(0,-2.47f,-.82f),P(0,-2.23f,-.82f),.69f*k,cast);
       for(int j=0;j<5;j++)Rod("Short thread highlight",g,P(0,-3.04f-.113f*j,-.82f),P(0,-3.09f-.113f*j,-.82f),.306f*k,cast);
       Rod("Loose sliding handle is tilted by weight",g,P(-.84f,-4.18f,-.82f),P(.94f,-3.97f,-.82f),.17f*k,spindle);
       Rod("Small captive weight on the end of the handle",g,P(.86f,-3.99f,-.82f),P(1.02f,-3.97f,-.82f),.294f*k,cast);
    }
    static bool PlaceholderPart(string name)
    {
       if(!name.StartsWith("SM_MC_L1_Q10_",StringComparison.Ordinal))return false;
       return name.Contains("Pier")||name.Contains("RoofCrossRib")||name.Contains("Balcony")||name.Contains("Landing")||name.Contains("BridgeKit")||name.Contains("Installed_T");
    }
    public static void Prepare()
    {
       string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          var s=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
          var p=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityP0>(true)).Single();
          var old=p.city.GetComponentsInChildren<MeshRenderer>(true);
          var guard=old.Where(o=>o.name.StartsWith("The same lamp now fills the sky")||o.name.Contains("Q04_Pencil_")||o.name.StartsWith("Q04 paired shortcut")||o.name.Contains("L1 G04")||o.transform.IsChildOf(p.city.Cast<Transform>().Single(t=>t.name=="P3B / one drawn street, two separated banks"))).ToArray();
          var original=guard.Select(r=>(r.GetInstanceID(),r.enabled,r.bounds,r.sharedMaterial,r.GetComponent<MeshFilter>().sharedMesh)).ToArray();
          Need(guard.Length>=20,"unchanged proof needs the original pencil, scale lamp, drawn canyon, and existing shortcut gate");
          Physics.SyncTransforms();
          var before=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Seal).ToArray();
          var support=old.Single(r=>r.name=="City support beyond second bank as before");
          Need(support.enabled&&!support.GetComponent<Collider>()&&Mathf.Abs(support.bounds.max.y+2.32f)<.027f,"the original flat city support must be decorative only");
          var eastPaper=old.Where(r=>r.name.StartsWith("Clipped card cover sits on the existing presentation board")&&r.bounds.center.x>81.9f&&r.bounds.center.y<-2.25f).ToArray();
          Need(eastPaper.Length==2&&eastPaper.All(r=>!r.GetComponent<Collider>()),"the east felt pieces must be visual covers only");
          var q10=old.Where(r=>PlaceholderPart(r.name)).ToArray();
          Need(q10.Length==34&&q10.All(r=>r.GetComponent<Collider>()),"do not mistake original prototype frame for removable set dressing");
          var retainedQ10=q10.Select(r=>(r.GetInstanceID(),r.enabled,r.bounds,r.GetComponent<MeshFilter>().sharedMesh)).ToArray();
          var floating=old.Where(r=>r.name.StartsWith("Workbench distant low tube ")).ToArray();
          Need(floating.Length==4&&floating.All(r=>!r.GetComponent<Collider>()),"the unrelated distant floating tube proxies must be render-only");
          float outerFloorY=old.Single(r=>r.name=="Outer real floor beneath workbench").bounds.max.y;
          Need(Mathf.Abs(outerFloorY+19.80f)<.03f,"far replacement furniture must sit on actual outer floor");
          var fit=G("P3D / one model plate secured on the real table",p.city,Vector3.zero);
          var gallery=G("P3D / open timber gallery remains the real original walkable pieces",fit,Vector3.zero);
          var work=G("P3D / removed pieces stay in a separate shallow tray",fit,Vector3.zero);
          cube=Unit(PrimitiveType.Cube);cyl=Unit(PrimitiveType.Cylinder);
          var hardwood=Grain("thin oak grain seen at 50 to one",true);var card=Grain("grey paper stock low contrast tooth",false);
          var blue=M("slate green hand rubbed model base","697872",.14f,.14f,card);
          var ash=M("end-grain cut maple veneer","af926a",.12f,.22f,hardwood);
          var dark=M("saturated old oak on the structural frame","77604b",.103f,.16f,hardwood);
          var pack=M("dark glue thickness at the card joint","474641",.115f,.15f);
          var linen=M("warm raw fibre of the plies","c0a477",.11f,.18f,hardwood);
          var felt=M("muted bench felt pressed flat","4e6060",.13f,.12f,card);
          var lacquer=M("old graphite blue enamel on the cast holdfast","465a62",.15f,.29f);
          var steel=M("rubbed steel where the fingerprints polish the screw","7d817b",.10f,.28f);
          var copper=M("dark threaded collars with worn bronze lips","77644f",.115f,.28f);
          var red=M("dim oxidized red witness accents on offcuts","8c5547",.088f,.16f,card);
          var fibrous=M("unpainted craft board side of the timber gallery","9a7959",.11f,.17f,hardwood);
          var under=M("underlay shadow below the real gallery base","575b53",.13f,.15f,card);
          support.enabled=false;
          foreach(var e in eastPaper)e.sharedMaterial=felt;
          R("The main street plate ends before the second model, leaving the old table visible",fit,Board("main cut base with freshly exposed patient layers",36.01f,74.06f,6.0f,41.62f,-2.318f,2.361f),Vector3.zero,Vector3.one,new[]{blue,ash,linen,pack,dark},true);
          R("Separate carrier under the actual far timber gallery",gallery,Board("separate raised base follows the old gallery footprint",26.22f,54.43f,46.22f,67.95f,-1.31f,1.04f),Vector3.zero,Vector3.one,new[]{under,ash,linen,pack,dark},true);
          foreach(float x in new[]{47.16f,65.15f})
             Box("Two low support runners bear the big plate over the original real tabletop",fit,V(x,-4.982f,23.72f),V(2.18f,.638f,34.64f),dark,true);
          foreach(float x in new[]{39.79f,51.55f})
             Box("Gallery support runners connect the original desk to the separate tray",gallery,V(x,-3.814f,57.1f),V(2.02f,2.99f,17.86f),dark,true);
          foreach(float x in new[]{28.15f,33.05f,38f,43f,48.50f,52.15f})
             foreach(float z in new[]{49f,65.2f})
                Box("Small cork block under the exact old gallery footprint, not a new walking surface",gallery,V(x,-.795f,z),V(1.16f,1.06f,1.15f),pack,true);
          foreach(var r in q10){
             bool upright=r.name.Contains("Pier");
             r.sharedMaterials=r.sharedMaterials.Select(_=>upright?dark:r.name.Contains("RoofCrossRib")?ash:fibrous).ToArray();
             if(!upright)continue;
             var c=r.bounds.center;var yz=r.bounds.size;
             Box("Timber plinth collar fitted around original post",gallery,V(c.x,.24f,c.z),V(yz.x+.18f,.435f,yz.z+.18f),ash,true);
             Box("Exposed narrow end-grain shoe under original cross rib",gallery,V(c.x,5.55f,c.z),V(yz.x+.19f,.36f,yz.z+.17f),ash,true);
             Box("Pressed hardwood slip catches light inside the genuine structure",gallery,V(c.x+.292f,2.96f,c.z-.15f),V(.024f,4.43f,.087f),fibrous);
          }
          var f=old.Single(o=>o.name=="SM_MC_L1_S17_InfiniteGallery");
          var finishFloor=f.GetComponent<Collider>();var floorMesh=f.GetComponent<MeshFilter>().sharedMesh;
          Need(finishFloor&&floorMesh,"gallery needs its real floor and footprint");
          f.sharedMaterials=f.sharedMaterials.Select(_=>blue).ToArray();
          // Lean cards remain off the walking deck. The notched ends and one partly assembled body read as a physical model-making job.
          R("Offcuts sit in their own low wooden offcuts tray underneath the model lip",work,Board("narrow retained bench tray between the two displays",52.25f,66.0f,42.70f,45.78f,-4.92f,.38f),Vector3.zero,Vector3.one,new[]{felt,ash,linen,pack,dark},false);
          for(int i=0;i<3;i++){
             float a=i==0?0f:i==1?-.60f:.63f;
             var off=Box("Stacked offcut shows paper grain and a torn unpainted edge "+i,work,V(60.62f+a,-4.78f+i*.17f,44.28f),V(3.48f-i*.39f,.19f,1.95f-i*.19f),i==1?linen:blue,true);
             off.rotation=Quaternion.Euler(0,3f+i*10f,0);
          }
          var discarded=Box("One discarded red facade rib with an unpainted edge, no false doorway",work,V(56.66f,-4.82f,43.98f),V(3.09f,.211f,.48f),red,true);
          discarded.rotation=Quaternion.Euler(0,-11.5f,0);
          var brace=Box("Broad protective paper wedge sits under the curving cut edge",work,V(54.46f,-4.69f,44.63f),V(1.14f,.42f,1.02f),linen);
          brace.rotation=Quaternion.Euler(0,12f,0);
          // The old distant decorative boxes levitated at y>1. Ground the replacement against the peripheral window wall,
          // beyond the old tabletop's far z edge (93), so it cannot masquerade as a floating model part.
          foreach(var r in floating)r.enabled=false;
          const float benchZ=98.4f;
          Box("Low outlying materials shelf beneath the far window",work,V(53.6f,outerFloorY+7.77f,benchZ),V(43.71f,1.03f,7.24f),dark);
          Box("Deep low shadow below the cap of the far materials shelf",work,V(53.6f,outerFloorY+6.59f,benchZ),V(42.6f,1.41f,6.3f),pack);
          foreach(float x in new[]{34.4f,53.6f,72.4f})foreach(float z in new[]{95.58f,101.18f})
             Box("Rear storage feet rest on the real workshop floor",work,V(x,outerFloorY+3.63f,z),V(1.82f,7.28f,1.65f),dark);
          Box("One low horizontal shelf in the shade above the floor",work,V(53.6f,outerFloorY+1.71f,benchZ),V(41.8f,.67f,6.31f),dark);
          for(int i=0;i<3;i++)
             Box("Low material case placed atop the grounded storage bench",work,V(38.4f+i*16.54f,outerFloorY+9.33f,benchZ+.12f*i),V(8.42f,2.21f,5.48f),i==1?ash:felt);
          var m=ClampProfile();
          Clamp(fit,m,70.93f,41.60f,-2.31f,1.00f,pack,lacquer,copper,steel,linen);
          Clamp(fit,m,49.89f,41.60f,-2.31f,.83f,pack,lacquer,copper,steel,linen);
          // Existing model landings and drop agents stay exactly as in P3C.
          Physics.SyncTransforms();
          Need(before.SequenceEqual(s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Seal)),"existing path collider or active status changed");
          Need(original.SequenceEqual(guard.Select(r=>(r.GetInstanceID(),r.enabled,r.bounds,r.sharedMaterial,r.GetComponent<MeshFilter>().sharedMesh))),"existing puzzle, lamp or selected gates visually changed");
          Need(retainedQ10.SequenceEqual(q10.Select(r=>(r.GetInstanceID(),r.enabled,r.bounds,r.GetComponent<MeshFilter>().sharedMesh))),"old gallery meshes or original positions changed");
          Need(f.GetComponent<Collider>()==finishFloor&&f.GetComponent<MeshFilter>().sharedMesh==floorMesh,"must keep actual gallery floor");
          Need(!fit.GetComponentsInChildren<Collider>(true).Any(),"additional clamp and plates must not become navigable");
          EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"isolated model-city scene save failed");
          PlayerSettings.bundleVersion="0.54.0";AssetDatabase.SaveAssets();
          File.WriteAllText(Path.Combine(qa,"p3d-seal.txt"),$"{before.Length} exact original P0 collider signatures, {guard.Length} existing pencil, original lamp and selected canyon signatures preserved. {q10.Length} actual far gallery pieces retain their real meshes, bounds, renderer state and collision; only finish and decorative collars changed. One identified decorative carrier is split into two boards secured by genuine profile clamps; third scrap tray sits on original outer tabletop. 4 unrelated floating render-only placeholders replaced by storage on the actual outside workshop floor; none adds physics.\n");
          EditorApplication.Exit(0);
       }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3d-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(89);}
    }
}
