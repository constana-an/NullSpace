using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class ModelCityHeroArt
{
    const string Folder="Assets/ModelCityP0/Hero";
    static readonly Dictionary<string,Material> mats=new Dictionary<string,Material>();
    static Mesh bevel,crown;
    static Color Hex(string h){Color c;if(!ColorUtility.TryParseHtmlString("#"+h,out c))return Color.magenta;return c;}
    static Material M(string n,string look,string dark,float mode,float amounts=.48f,float metal=0,float gloss=.26f,float scale=1){
        if(mats.TryGetValue(n,out var hit))return hit;
        var shader=Shader.Find("NullSpace/ModelCity/BurnishedModel");
        if(!shader||!shader.isSupported)throw new Exception("art shader unavailable");
        string path=Folder+"/"+n+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(shader);m.name=n;AssetDatabase.CreateAsset(m,path);}
        m.shader=shader;
        m.SetColor("_Color",Hex(look));m.SetColor("_Secondary",Hex(dark));m.SetFloat("_Mode",mode);m.SetFloat("_Grain",amounts);
        m.SetFloat("_Metal",metal);m.SetFloat("_Gloss",gloss);m.SetFloat("_GrainScale",scale);mats.Add(n,m);return m;
    }
    static Mesh SaveMesh(string n,List<Vector3> v,List<int> i) {
        string path=Folder+"/"+n+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(mesh==null){mesh=new Mesh();mesh.name=n;AssetDatabase.CreateAsset(mesh,path);}
        mesh.Clear();mesh.SetVertices(v);mesh.SetTriangles(i,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);return mesh;
    }
    static Mesh BuildChamfer(){
        var v=new List<Vector3>();var i=new List<int>();
        var ring=new Vector2[]{new Vector2(-.43f,-.5f),new Vector2(.43f,-.5f),new Vector2(.5f,-.43f),new Vector2(.5f,.43f),new Vector2(.43f,.5f),new Vector2(-.43f,.5f),new Vector2(-.5f,.43f),new Vector2(-.5f,-.43f)};
        var ys=new[]{-.5f,-.457f,.457f,.5f}; var sc=new[]{.93f,1f,1f,.93f};
        void Face(params Vector3[] f){int q=v.Count;v.AddRange(f);for(int a=1;a<f.Length-1;a++){i.Add(q);i.Add(q+a);i.Add(q+a+1);}}
        Vector3 P(int l,int j)=>new Vector3(ring[j%8].x*sc[l],ys[l],ring[j%8].y*sc[l]);
        for(int y=0;y<3;y++)for(int j=0;j<8;j++)Face(P(y,j),P(y+1,j),P(y+1,j+1),P(y,j+1));
        Face(Enumerable.Range(0,8).Select(j=>P(0,j)).ToArray());
        Face(Enumerable.Range(0,8).Reverse().Select(j=>P(3,j)).ToArray());
        return SaveMesh("MC_Author_Chamfer",v,i);
    }
    static Mesh BuildShade(){
        var v=new List<Vector3>();var idx=new List<int>(); const int seg=64;
        // Real spun-metal profile: turned edge, shallow bell, smaller crown and interior.
        var r=new[]{.15f,.30f,.58f,.77f,.90f,.98f,1f,.97f,.89f,.76f,.57f,.29f,.15f};
        var h=new[]{.23f,.213f,.175f,.131f,.087f,.017f,-.025f,-.042f,.040f,.087f,.125f,.165f,.182f};
        for(int b=0;b<r.Length;b++)for(int j=0;j<seg;j++) {
           float a=j*2*Mathf.PI/seg;v.Add(new Vector3(Mathf.Cos(a)*r[b]*.5f,h[b],Mathf.Sin(a)*r[b]*.5f));
        }
        for(int b=0;b<r.Length-1;b++)for(int j=0;j<seg;j++){
          int a=b*seg+j, z=b*seg+(j+1)%seg;
          idx.AddRange(new[]{a,z,z+seg,a,z+seg,a+seg});
        }
        return SaveMesh("MC_Author_SpunLamp",v,idx);
    }
    static GameObject V(string n,Transform t,Vector3 p,Vector3 dims,Material m, bool cham=false) {
      GameObject g;
      if(cham){g=new GameObject(n);g.AddComponent<MeshFilter>().sharedMesh=bevel;g.AddComponent<MeshRenderer>();}
      else{g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;var c=g.GetComponent<Collider>();UnityEngine.Object.DestroyImmediate(c);}
      g.transform.position=p;g.transform.localScale=dims;g.transform.SetParent(t,true);g.layer=t.gameObject.layer;
      g.GetComponent<Renderer>().sharedMaterial=m;return g;
    }
    static GameObject Cyl(string n,Transform t,Vector3 p,Vector3 scale,Material m,Quaternion q){
      var o=GameObject.CreatePrimitive(PrimitiveType.Cylinder);o.name=n;
      UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());
      o.transform.SetPositionAndRotation(p,q);o.transform.localScale=scale;o.transform.SetParent(t,true);
      o.layer=t.gameObject.layer;o.GetComponent<Renderer>().sharedMaterial=m;return o;
    }
    static void Rod(string name,Transform root,Vector3 a,Vector3 b,float d,Material mat){
      var u=b-a;Cyl(name,root,(a+b)*.5f,new Vector3(d,u.magnitude*.5f,d),mat,Quaternion.FromToRotation(Vector3.up,u.normalized));
    }
    static Transform Group(string n,Transform root,int l) {
        var o=new GameObject(n);o.transform.SetParent(root,false);o.layer=l;return o.transform;
    }
    static void Shade(string n,Transform parent,Vector3 at,float k,Material shell,Material lip,Material white) {
       var o=new GameObject(n);o.AddComponent<MeshFilter>().sharedMesh=crown;o.AddComponent<MeshRenderer>().sharedMaterial=shell;
       o.transform.position=at;o.transform.localScale=new Vector3(.46f,.46f,.46f)*k;o.transform.SetParent(parent,true);o.layer=parent.gameObject.layer;
       Cyl(n+"_warm_diffuser",parent,at+Vector3.down*k*.019f,new Vector3(.392f,.007f,.392f)*k,white,Quaternion.identity);
       Cyl(n+"_spun_collar",parent,at+Vector3.up*k*.111f,new Vector3(.084f,.030f,.084f)*k,lip,Quaternion.identity);
    }
    static GameObject NoShadow(GameObject o) {
       o.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
       return o;
    }
    static Material SoftPanel(string name,string hue) {
       if(mats.TryGetValue(name,out var already))return already;
       string path=Folder+"/"+name+".mat";
       var result=AssetDatabase.LoadAssetAtPath<Material>(path);
       if(!result){result=new Material(Shader.Find("Unlit/Color"));result.name=name;AssetDatabase.CreateAsset(result,path);}
       result.color=Hex(hue);EditorUtility.SetDirty(result);mats.Add(name,result);return result;
    }
    static void EastWindow(Transform root,float x,float low,float highs,float z0,float z1,Material frame) {
       // These are physically inset in the big surrounding workshop wall.
       for(int i=0;i<5;i++){
         float z=Mathf.Lerp(z0,z1,i/5f), next=Mathf.Lerp(z0,z1,(i+1)/5f);
         var panel=SoftPanel("MC_Outer_Sheet_"+i,new[]{"b7c3bd","c7d2cc","d2dacb","dce0cc","ccd6c7"}[i]);
         NoShadow(V("Outside east panel "+i,root,new Vector3(x,(low+highs)*.5f,(z+next)*.5f),new Vector3(.114f,highs-low,next-z),panel));
         NoShadow(V("Light leak cut by mullion "+i,root,new Vector3(x-.19f,(low+highs)*.5f,z),new Vector3(1.1f,highs-low+1.4f,.85f),frame,true));
       }
       NoShadow(V("East window north frame",root,new Vector3(x-.19f,(low+highs)*.5f,z1),new Vector3(1.1f,highs-low+1.4f,.86f),frame,true));
       foreach(float y in new[]{low,low+7f,highs})NoShadow(V("East window horizon "+y,root,new Vector3(x-.23f,y,(z1+z0)*.5f),new Vector3(1.0f,.71f,z1-z0+.6f),frame,true));
    }
    static Light Key(string name,Vector3 at,Vector3 atTarget,Color color,float intensity,float range,float cone,int layer,bool casts=false){
       var o=new GameObject(name);var l=o.AddComponent<Light>();
       l.type=LightType.Spot;l.color=color;l.intensity=intensity;l.range=range;l.spotAngle=cone;
       l.innerSpotAngle=cone*.56f;l.cullingMask=1<<layer;l.renderMode=LightRenderMode.ForcePixel;
       l.shadows=casts?LightShadows.Soft:LightShadows.None;l.shadowStrength=.75f;
       l.shadowBias=.045f;l.shadowNormalBias=.15f;o.transform.position=at;o.transform.LookAt(atTarget);
       return l;
    }
    static void Windows(Transform root,Material wood,Material cool,Material sash,bool big) {
       if(big){
          // Real volume behind city, with offset layers so the silhouette changes as the player moves.
          NoShadow(V("Outer west wall cream reveal",root,new Vector3(-27,24,40),new Vector3(1.25f,84,248),M("MC_WallWarm","b7a896","a7947d",0,.42f)));
          NoShadow(V("Outer south eraser-room wall",root,new Vector3(80,24,-78),new Vector3(218,84,1.5f),M("MC_WallReturn","b0a28e","918377",0,.40f)));
          NoShadow(V("Outer real floor beneath workbench",root,new Vector3(81,-20.5f,41),new Vector3(220,1.4f,250),wood));
          NoShadow(V("Outer east workshop wall",root,new Vector3(187,24,41),new Vector3(1.28f,84,244),M("MC_WallReturn","b0a28e","918377",0,.40f)));
          EastWindow(root,186.24f,14f,54f,-18f,100f,sash);
          EastWindow(root,-26.27f,11f,55f,-31f,69f,sash);
          // Model-board painted plinth and oversized label drawers give the studio a human reference.
          for(int i=0;i<5;i++){
             float z=10+i*12.6f;
             NoShadow(V("Cabinet below workshop east window "+i,root,new Vector3(181,4.62f,z),new Vector3(6.4f,14.8f,12.37f),wood,true));
             for(int row=0;row<3;row++){
                V("Scratch shadow drawer "+i+"/"+row,root,new Vector3(177.72f,1+row*3.63f,z),new Vector3(.23f,3.27f,11.53f),sash,true);
                V("Large brass drawer pull "+i+"/"+row,root,new Vector3(177.34f,1.07f+row*3.63f,z),new Vector3(.51f,.62f,3.3f),wood,true);
             }
          }
          NoShadow(V("Outer north high plinth",root,new Vector3(79,4.5f,112),new Vector3(220,35.0f,1.2f),M("MC_WallWarm","b7a896","a7947d",0,.42f)));
          NoShadow(V("Outer atelier high-lit glazing",root,new Vector3(79,42.5f,113.7f),new Vector3(218,47,.65f),SoftPanel("MC_Exterior_LateSky","c9d7cf")));
          NoShadow(V("Outer ceiling slab and shadow room",root,new Vector3(80,64,41),new Vector3(219,2.5f,250),M("MC_Ceiling","c5b49b","a28d75",0,.34f)));
          for(int i=0;i<10;i++)V("Outer glazing upright "+i,root,new Vector3(-25+21.4f*i,42.2f,112.9f),new Vector3(1.32f,47.6f,1.06f),wood);
          foreach(float y in new[]{20.6f,39.7f,61.7f})V("Outer glazing transom "+y,root,new Vector3(75,y,112.95f),new Vector3(205,1.16f,1.09f),wood);
          for(int c=0;c<6;c++)V("Outer ceiling timber "+c,root,new Vector3(c*35-14,61.35f,17),new Vector3(1.64f,2.78f,192),sash);
          for(int i=0;i<5;i++){
             var v=V("Easel sheets in the far room "+i,root,new Vector3(135+4.1f*i,16.5f,95+1.25f*i),new Vector3(3.3f,33,.55f),M("MC_Paper","e2d1b0","bfb29a",2,.54f),true);
             v.transform.rotation=Quaternion.Euler(-11+i*2,-6+i*5,i*2-9);
          }
          for(int i=0;i<4;i++)V("Workbench distant low tube "+i,root,new Vector3(24+i*8f,4.7f,84+2f*i),new Vector3(17,7,7),wood,true);
       } else {
          NoShadow(V("Studio exterior daylight wash",root,new Vector3(-35,3.2f,6.86f),new Vector3(19,6.1f,.14f),SoftPanel("MC_Studio_Frosted_Sky","cad9d6")));
          for(int i=0;i<4;i++)NoShadow(V("Studio soft cool daylight edge "+i,root,new Vector3(-41.85f+i*4.3f,4.25f,6.76f),new Vector3(4.35f,3.9f,.082f),SoftPanel("MC_Studio_Frosted_Upper_"+i,new[]{"aebfbf","c1d0cf","c4d2cd","d2dad1"}[i])));
          // A second layer behind the glass gives a true slow moving silhouette, not a screen ornament.
          for(int i=0;i<7;i++)V("Back building volumes "+i,root,new Vector3(-43.6f+i*2.87f,.87f+(i%3)*.17f,6.28f),new Vector3(2.15f,1.8f+(i%3)*.34f,.22f),sash);
          for(int i=0;i<5;i++)V("North frame sill depth "+i,root,new Vector3(-41.8f+i*3.45f,.86f,5.325f),new Vector3(3.38f,.10f,.34f),wood,true);
          NoShadow(V("L0 ceiling high plaster panel",root,new Vector3(-35,5.86f,-.2f),new Vector3(18,.14f,10.95f),M("MC_Ceiling","c5b49b","a28d75",0,.34f)));
          for(int i=0;i<4;i++)V("L0 ceiling perpendicular beam "+i,root,new Vector3(-41.8f+4.65f*i,5.68f,0),new Vector3(.17f,.28f,10.95f),wood,true);
       }
    }
    static void MarkerFrame(string id,Transform t,Vector3 ground,bool alongX,Material paint,Material edge,Material gold) {
       var cross=alongX?Vector3.forward:Vector3.right;var depth=alongX?Vector3.right:Vector3.forward;
       float gap=alongX?.995f:.873f;
       for(int s=-1;s<=1;s+=2) {
          Vector3 at=ground+cross*s*gap+Vector3.up*1.14f;
          var dim=alongX?new Vector3(.326f,2.30f,.325f):new Vector3(.325f,2.30f,.326f);
          V(id+" split lacquer post "+s,t,at,dim,paint,true);
          V(id+" boxed plywood reveal "+s,t,at-depth*.178f+cross*s*.042f,alongX?new Vector3(.043f,2.236f,.209f):new Vector3(.209f,2.236f,.043f),edge,true);
          V(id+" sill shoe "+s,t,ground+cross*s*gap+Vector3.up*.087f,alongX?new Vector3(.34f,.16f,.35f):new Vector3(.35f,.16f,.34f),gold,true);
       }
       V(id+" head raised edge",t,ground+Vector3.up*2.455f,alongX?new Vector3(.36f,.261f,2.31f):new Vector3(2.058f,.265f,.36f),paint,true);
       for(int j=-1;j<=1;j++)V(id+" button "+j,t,ground+Vector3.up*2.483f+cross*.286f*j+depth*.196f,alongX?new Vector3(.058f,.068f,.084f):new Vector3(.084f,.068f,.058f),gold,true);
    }
    static void ApplyMaterials(Transform root,Material plaster,Material cream,Material floor,Material cut,Material wood,Material red,Material blue,Material brass,Material mat,Material paper,Material wallCool){
       foreach(var r in root.GetComponentsInChildren<Renderer>(true)){
         var a=r.sharedMaterials;for(int j=0;j<a.Length;j++){
           var m=a[j];if(!m)continue;string name=m.name;
           if(name.Contains("Q03_")||name.Contains("Acrylic"))continue;
           Material next=null;
           if(name.EndsWith("Plaster"))next=plaster;
           else if(name.EndsWith("White"))next=cream;
           else if(name.EndsWith("Floor"))next=floor;
           else if(name.EndsWith("Plywood"))next=wood;
           else if(name.EndsWith("Cut")||name.EndsWith("Lamina"))next=cut;
           else if(name.EndsWith("Brass"))next=brass;
           else if(name.EndsWith("Vermilion"))next=red;
           else if(name.EndsWith("Azure"))next=blue;
           else if(name.EndsWith("Sage"))next=mat;
           else if(name.EndsWith("Paper"))next=paper;
           else if(name.EndsWith("BlueDark"))next=wallCool;
           if(next)a[j]=next;
         }
         r.sharedMaterials=a;
       }
    }
    static void PanelFacade(Transform root,float x,float wide,float faceZ,float h,int n,Material cold,Material pale,Material dark,Material trim,bool south=true) {
       float polarity=south?-1:1;
       // Backed relief, flush external plinth, layered recess and clear exception to the red real portals.
       for(int i=0;i<n;i++){
          float v=x+wide*(i+.5f)/n-wide/2;
          V("Sealed model inset shadow "+x+"/"+i,root,new Vector3(v,h*.566f,faceZ+polarity*.010f),new Vector3((wide/n)*.74f,h*.547f,.028f),dark,true);
          V("Cyanite inset backed "+x+"/"+i,root,new Vector3(v,h*.573f,faceZ+polarity*.030f),new Vector3((wide/n)*.665f,h*.47f,.046f),cold,true);
          for(int j=0;j<2;j++)V("Inset capped plaster mullion "+x+"/"+i+"/"+j,root,new Vector3(v,h*(.472f+j*.15f),faceZ+polarity*.067f),new Vector3((wide/n)*.70f,.037f,.070f),pale,true);
          V("Inset plinth facing grading "+x+"/"+i,root,new Vector3(v,h*.28f,faceZ+polarity*.07f),new Vector3((wide/n)*.82f,.067f,.16f),trim,true);
       }
       V("Upper layers at roof cut "+x,root,new Vector3(x,h-.156f,faceZ+polarity*.030f),new Vector3(wide,.112f,.222f),trim,true);
       V("Lower honest continuous bead "+x,root,new Vector3(x,h*.065f,faceZ+polarity*.041f),new Vector3(wide,.093f,.098f),pale,true);
    }
    static bool IsOpening(Collider c){
       for(Transform t=c.transform;t;t=t.parent)if(t.name==OpeningGroup)return true;
       return false;
    }
    static string PhysicsMark(IEnumerable<Transform> roots) {
      return string.Join(";",roots.SelectMany(t=>t.GetComponentsInChildren<Collider>(true)).Where(c=>!IsOpening(c)).OrderBy(c=>c.name).Select(c=>c.name+"|"+c.enabled+"|"+c.transform.position.ToString("F4")+"|"+c.transform.rotation.ToString("F5")+"|"+c.transform.lossyScale.ToString("F4")));
    }
    const string OpeningGroup="P0B / scale threshold and lamp reveal";
    static GameObject Physical(GameObject obj){obj.AddComponent<BoxCollider>();return obj;}
    static void OpeningPass(Transform city,Material brass,Material pale,Material blue,Material trim) {
       var o=Group(OpeningGroup,city,9);
       var core=M("MC_CutWalnut_Opening","615041","352a26",1,.63f,0,.20f,.46f);
       var face=M("MC_BlueBlack_ModelCard","273a40","20292d",2,.38f,0,.18f,.56f);
       var ply=M("MC_CutEnd_Biscuit","bf9060","7e5536",2,.39f,0,.24f,.66f);
       var inside=M("MC_CutEnd_Inner","9b7250","684733",1,.43f,0,.22f,.6f);
       var edge=M("MC_ChalkFloor_Opening","cfc8b3","a79b86",2,.31f,0,.23f,.72f);
       // The same navigable surface now passes under a genuinely modeled, shallow plywood cut.
       // 2.54 m low trim. Real entrance shell collision is tracked separately from all original pieces.
       Physical(V("Overhead cut into the miniature model",o,new Vector3(13.72f,3.036f,15.00f),new Vector3(6.72f,.440f,5.79f),core,true));
       V("East facing cavity fascia not a door",o,new Vector3(17.082f,2.852f,15.02f),new Vector3(.261f,.775f,5.83f),face,true);
       for(int i=0;i<5;i++){
          float x=10.71f+i*1.47f;
          V("Underside layered plywood beam "+i,o,new Vector3(x,2.748f,15.0f),new Vector3(.103f,.185f,5.87f),inside,true);
          V("Brass scale edge rivet "+i,o,new Vector3(x,2.649f,17.17f),new Vector3(.069f,.023f,.086f),brass,true);
       }
       // Front and rear shoulders sit beyond the center route, and are not additional openings.
       foreach(float z in new[]{12.19f,17.86f}) {
          Physical(V("Model canopy end shoulder "+z,o,new Vector3(16.96f,1.535f,z),new Vector3(.52f,3.075f,.445f),core,true));
          V("Canopy transverse section veneer "+z,o,new Vector3(17.234f,1.543f,z),new Vector3(.057f,3.12f,.48f),ply,true);
          for(int i=0;i<6;i++){
             float k=z-.203f+.077f*i;
             V("Exposed lamination slice "+z+"/"+i,o,new Vector3(17.265f,1.54f,k),new Vector3(.014f,3.06f,.013f),i%2==0?core:inside);
          }
          V("Canopy post pegged joint "+z,o,new Vector3(17.26f,2.584f,z),new Vector3(.033f,.143f,.29f),brass,true);
       }
       foreach(float z in new[]{12.3f,17.77f}){
          Physical(V("Floor to ceiling thick shoulder return "+z,o,new Vector3(12.61f,1.412f,z),new Vector3(7.28f,2.78f,.29f),z>15?core:face,true));
          if(z<15)V("Inset break painted grain-shadow "+z,o,new Vector3(12.66f,2.304f,z+.154f),new Vector3(6.78f,.085f,.046f),inside,true);
          V("Pale paper cut at the bottom "+z,o,new Vector3(12.64f,.123f,z+(z>15?-.166f:.166f)),new Vector3(7.11f,.07f,.053f),ply,true);
       }
       // The edge shadow and route mark curve toward daylight as actual volumes, not emissive breadcrumbs.
       foreach(var item in new[]{new Vector4(12.22f,14.98f,4.50f,16f),new Vector4(15.92f,16.45f,3.36f,20f),new Vector4(18.34f,17.63f,2.43f,23f)}){
          var strip=V("Continuous blind route chalk inlay "+item.x,o,new Vector3(item.x,.008f,item.y),new Vector3(item.z,.009f,.078f),edge,true);
          strip.transform.rotation=Quaternion.Euler(0,-item.w,0);
       }
       // The old street wall's upper half cut across the lamp a second time further down the street.
       // The former collision is retained: at this place the player is always at street level with no jump.
       // The replacement is still a sealed 2.15m minimum wall over the exact old footprint, no fake walk-through.
       var baseWall=city.GetComponentsInChildren<Renderer>(true).Single(r=>r.name.EndsWith("StreetMass04",StringComparison.Ordinal));
       var header=city.GetComponentsInChildren<Renderer>(true).Single(r=>r.name.EndsWith("StreetCoping04",StringComparison.Ordinal));
       baseWall.enabled=false;header.enabled=false;
       var oldGreen=city.GetComponentsInChildren<Renderer>(true).Where(r=>
          r.name.Contains("26.5/",StringComparison.Ordinal)||r.name.EndsWith(" roof cut 26.5",StringComparison.Ordinal)||
          r.name.EndsWith(" continuous bead 26.5",StringComparison.Ordinal)).ToArray();
       foreach(var r in oldGreen)r.enabled=false;
       V("First cut northern street wall continues at human-solid height",o,new Vector3(26.5f,1.073f,20.5f),new Vector3(6.80f,2.146f,.620f),pale,true);
       V("Quiet basal timber course of the whole street wall",o,new Vector3(26.5f,.17f,20.171f),new Vector3(6.82f,.229f,.064f),inside,true);
       V("Open top laid over one plaster profile",o,new Vector3(25.03f,2.136f,20.51f),new Vector3(3.86f,.120f,.66f),ply,true);
       V("Upper standing piece at far side of street wall",o,new Vector3(28.42f,2.349f,20.51f),new Vector3(2.96f,.442f,.62f),pale,true);
       V("Top east edge left intentionally uncut",o,new Vector3(28.44f,2.571f,20.51f),new Vector3(2.97f,.121f,.665f),trim,true);
       V("Exposed join between broken and unbroken cut",o,new Vector3(26.931f,2.353f,20.51f),new Vector3(.049f,.419f,.632f),ply,true);
       PanelFacade(o,25.07f,3.85f,20.192f,2.081f,2,blue,pale,core,ply);
       PanelFacade(o,28.44f,2.97f,20.192f,2.491f,2,blue,pale,core,ply);
       // Silhouette is framed by the dark cut and narrow model sections, not same-sized blocks across the whole image.
       // This is an architectural section marker, out of reach of the source corridor, not a carrying prop.
       Physical(V("Far cut model plinth in warm light",o,new Vector3(22.60f,.176f,20.54f),new Vector3(2.31f,.34f,.62f),inside,true));
       Physical(V("Tall but narrow model slice",o,new Vector3(22.98f,.744f,20.59f),new Vector3(.268f,1.468f,.40f),core,true));
       V("Bright edge on the distant slice",o,new Vector3(22.831f,.744f,20.60f),new Vector3(.042f,1.46f,.30f),ply,true);

       // Under the shade real warm bounced light preserves legibility on dark material, not a global exposure change.
       Key("P0B amber return near the edge",new Vector3(16.51f,2.29f,16.95f),new Vector3(13.37f,.85f,15.10f),Hex("ffdbb5"),.70f,5.8f,69f,9);
       Key("P0B subdued paper bounce at entry",new Vector3(10.46f,2.14f,14.41f),new Vector3(14.33f,.38f,15.14f),Hex("a7cbd3"),.41f,6.7f,60f,9);
       // Dark edge actually intercepts the shade from the threshold. Motion reveals the 50x original without moving it.
    }
    static Mesh Q01BridgeWitness() {
       // A single object-space cut shared by the workpiece, miniature city and full playable bridge.
       var plan=new[] { new Vector2(-2.10f,-.670f),new Vector2(-2.024f,-.750f),new Vector2(1.752f,-.750f),
            new Vector2(2.100f,-.418f),new Vector2(2.100f,.682f),new Vector2(2.035f,.750f),
            new Vector2(-2.035f,.750f),new Vector2(-2.100f,.676f)};
       float[] y={-.240f,-.213f,-.031f,0};
       float[] k={.972f,1,1,.983f};
       var v=new List<Vector3>();var a=new List<int>();
       Vector3 At(int i,int j){var p=plan[j%plan.Length];return new Vector3(p.x*k[i],y[i],p.y*k[i]);}
       void Face(params Vector3[] p){int start=v.Count;v.AddRange(p);for(int n=1;n+1<p.Length;n++)a.AddRange(new[]{start,start+n,start+n+1});}
       for(int i=0;i<3;i++)for(int j=0;j<plan.Length;j++)Face(At(i,j),At(i+1,j),At(i+1,j+1),At(i,j+1));
       Face(Enumerable.Range(0,8).Select(i=>At(0,i)).ToArray());
       Face(Enumerable.Range(0,8).Reverse().Select(i=>At(3,i)).ToArray());
       return SaveMesh("MC_Q01_Identical_Clipped_Birch",v,a);
    }
    static Transform Q01WitnessInstance(string n,Transform parent,Vector3 p,float k,Mesh mesh,Material board,Material ink,Material edge,float yaw=0){
       var g=new GameObject(n);g.layer=parent.gameObject.layer;g.transform.SetParent(parent,false);g.transform.position=p;g.transform.rotation=Quaternion.Euler(0,yaw,0);g.transform.localScale=Vector3.one*k;
       g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=board;
       void Mark(string name,Vector3 pos,Vector3 size,Material m,float turn=0){
          var w=V(name,g.transform,Vector3.zero,Vector3.one,m,true);w.transform.localPosition=pos;w.transform.localScale=size;w.transform.localRotation=Quaternion.Euler(0,turn,0);
       }
       // The direction and clipped corner are deliberately asymmetric, so a flipped generic plank is not equivalent.
       Mark("Double bent blue pencil line long",new Vector3(1.218f,.0038f,-.558f),new Vector3(.774f,.0055f,.179f),ink,-8f);
       Mark("Double bent blue pencil line short",new Vector3(1.597f,.0039f,-.503f),new Vector3(.248f,.006f,.158f),ink,-34f);
       Mark("Wood end lamina visible above shadow A",new Vector3(-2.092f,-.079f,-.005f),new Vector3(.020f,.013f,1.287f),edge);
       Mark("Wood end lamina visible above shadow B",new Vector3(-2.093f,-.155f,-.005f),new Vector3(.020f,.016f,1.290f),edge);
       return g.transform;
    }
    static void WoodBridgePass(Transform studio,Transform city,Material brass){
       var s=Group("P0C / first bridge bench and matching part",studio,8);
       var c=Group("P0C / first bridge impact and model cut",city,9);
       var board=M("MC_Q01_Birch_Cut","b98b60","795233",1,.59f,0,.21f,.92f);
       var smallBoard=M("MC_Q01_Birch_50th","b98b60","795233",1,.59f,0,.21f,46f);
       var charred=M("MC_Q01_Dark_Edge","574435","352a24",1,.50f,0,.18f,.9f);
       var band=M("MC_Q01_CutEnd","d7ae7b","9e6e49",2,.48f,0,.22f,.80f);
       var blue=M("MC_Q01_Blue_Rub","345e71","1e3547",3,.34f,0,.20f,.94f);
       var blueChalk=M("MC_Q01_Patina_Inlay","607b82","4d5d67",0,.40f,0,.21f);
       var slate=M("MC_Q01_Base_Drawing","4d525f","343b46",2,.39f,0,.16f);
       var cutPly=M("MC_BoardEdges","b18459","765030",2,.64f);
       var pale=M("MC_Q01_Paper_Jig","e0c9a7","c7a98c",2,.50f,0,.14f);
       var quietPlaster=M("MC_Q01_Receiving_Chalk","c5baa5","a59686",0,.39f,0,.20f);
       // Use the receiving landing to frame the cue; don't alter the first street or sanctuary light rig.
       var landing=city.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name.EndsWith("S11_EastLanding",StringComparison.Ordinal));
       landing.sharedMaterials=landing.sharedMaterials.Select(_=>quietPlaster).ToArray();
       V("One quiet cut on receiving wall away from the bridge",c,new Vector3(37.88f,1.72f,21.398f),new Vector3(2.62f,2.73f,.031f),quietPlaster,true);
       V("Exposed side of that board",c,new Vector3(36.412f,1.975f,21.65f),new Vector3(.093f,3.88f,.378f),band,true);
       V("Dull dark join under receiving wall panel",c,new Vector3(37.88f,.283f,21.380f),new Vector3(2.62f,.067f,.039f),charred,true);
       var originalWest=city.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="West city plinth deliberately stops before the pencil cut");
       originalWest.enabled=false; // This is the P0A decorative backing only, never a walk surface.
       void Fill(string n,float x0,float x1,float z0,float z1){
          V(n,c,new Vector3((x0+x1)*.5f,-3.50f,(z0+z1)*.5f),new Vector3(x1-x0,2.36f,z1-z0),cutPly,true);
       }
       Fill("West city support as before", -2.04f,31.99f,6f,70f);
       Fill("City support beyond second bank as before",36.01f,74.06f,6f,70f);
       Fill("Back support ends outside wood route",31.99f,36.01f,6f,14.28f);
       Fill("North support starts outside wood route",31.99f,36.01f,22.21f,70f);
       foreach(int sign in new[]{-1,1}){
          float edge=sign<0?32:36;
          var z=18.01f+(sign>0?.33f:0);
          // In the fore-and-back sightline you see broad ivory veneer, then the dark cut, then the drawing plane.
          V("First cut exposed birch panel "+sign,c,new Vector3(edge+sign*.071f,-.318f,z),new Vector3(.144f,.524f,6.38f),band,true);
          V("Separate deep cut face "+sign,c,new Vector3(edge+sign*.096f,-2.019f,z),new Vector3(.172f,2.963f,6.40f),charred,true);
          for(int i=0;i<5;i++){
             float y=-.239f-.111f*i;
             V("Lamination colour break "+sign+"/"+i,c,new Vector3(edge+sign*.052f,y,z),new Vector3(.080f,.044f,6.39f-i*.038f),i%2==0?charred:band,true);
          }
          for(int j=0;j<2;j++){
             float seatZ=j==0?17.20f:18.80f;float x=sign<0?31.70f:36.30f;
             V("Seat matched dark base "+sign+"/"+j,c,new Vector3(x,.058f,seatZ),new Vector3(.423f,.104f,.244f),charred,true);
             V("Seat matching lip "+sign+"/"+j,c,new Vector3(x-sign*.028f,.120f,seatZ),new Vector3(.296f,.103f,.185f),brass,true);
             V("Seat negative face across board "+sign+"/"+j,c,new Vector3(x-sign*.176f,.113f,seatZ),new Vector3(.020f,.124f,.188f),blue,true);
             Cyl("Counter-sunk first fixture pin "+sign+"/"+j,c,new Vector3(x,.181f,seatZ),new Vector3(.059f,.012f,.059f),band,Quaternion.identity);
          }
       }
       foreach(var obj in city.GetComponentsInChildren<MeshRenderer>(true).Where(x=>x.name.Contains("Q01_socket_")).ToArray()) obj.enabled=false;
       foreach(float z in new[]{17.265f,18.735f}){
          V("Axis before cut and seat "+z,c,new Vector3(30.060f,.0081f,z),new Vector3(3.57f,.011f,.067f),blueChalk,true);
          V("Same axis on opposite landing "+z,c,new Vector3(37.675f,.0081f,z),new Vector3(3.077f,.011f,.067f),blueChalk,true);
       }
       V("Deep sheet beneath real hole",c,new Vector3(34,-5.23f,18.24f),new Vector3(4.38f,.113f,7.84f),slate,true);
       V("Drawn datum under level gap",c,new Vector3(34.11f,-5.170f,18.122f),new Vector3(4.24f,.007f,.054f),blueChalk,true);
       V("Paper folded but still pinned to cutting bench",c,new Vector3(34.8f,-5.137f,16.71f),new Vector3(1.18f,.043f,1.022f),pale,true).transform.rotation=Quaternion.Euler(-6f,33f,0);
       foreach(var r in new[]{studio,city}.SelectMany(t=>t.GetComponentsInChildren<MeshRenderer>(true))
                          .Where(r=>r.name.Contains("Q01_WoodBridge_Installed")||r.name.EndsWith("DeskCandidate_BRIDGE",StringComparison.Ordinal)).ToArray())r.enabled=false;
       var mesh=Q01BridgeWitness();
       Q01WitnessInstance("Q01_WoodBridge_Installed / full-size identical witness",c,new Vector3(34,0,18),1,mesh,board,blue,band);
       Q01WitnessInstance("Q01_WoodBridge_Installed / tabletop city identical witness",s,new Vector3(-33.36f,.963f,-.50f)+new Vector3(34,0,18)*.02f,.02f,mesh,smallBoard,blue,band);
       Q01WitnessInstance("P0C Loose first bridge witness",s,new Vector3(-36.94f,1.006f,2.383f),.02f,mesh,smallBoard,blue,band,-12f);
       // Small piece is physically proportionate; this surrounding tray points at it without scaling it up.
       V("Dense blue backing for a small birch offcut",s,new Vector3(-36.94f,.9935f,2.380f),new Vector3(.292f,.018f,.212f),slate,true);
       V("Recessed clean paper bridge-seat drawing",s,new Vector3(-36.94f,1.0033f,2.38f),new Vector3(.155f,.0033f,.104f),pale,true);
       for(int i=0;i<2;i++) V("Minimum 1 to 50 alignment seat engraving "+i,s,new Vector3(-36.94f+(i==0?-.050f:.050f),1.0061f,2.379f),new Vector3(.012f,.0048f,.036f),brass,true);
       var straight=V("Bench straightedge beside offcut",s,new Vector3(-36.934f,1.005f,2.451f),new Vector3(.208f,.006f,.011f),band,true);
       straight.transform.rotation=Quaternion.Euler(0,5f,0);
       var foil=V("Folded thin stencil near the piece",s,new Vector3(-36.798f,1.005f,2.347f),new Vector3(.052f,.005f,.075f),pale,true);
       foil.transform.rotation=Quaternion.Euler(-3,12,4);
       Key("Cut reflected softly into the first model gap",new Vector3(34.02f,3.48f,15.61f),new Vector3(34.2f,-3.44f,19.02f),Hex("a8c1d2"),.56f,12.5f,71f,9);
    }
    public static void HousePass(Transform studio,Transform city,Transform rotate,Transform slotA,Transform slotB,Transform lastStep) {
       var originalPhysics=PhysicsMark(new[]{studio,city});
       var s=Group("P0D / wrong house jig still reads at 1 to 1",studio,8);
       var c=Group("P0D / two flights and moving cut roof",city,9);
       var cream=M("MC_House_Limewash","cfc6b5","b3a393",0,.38f,0,.23f);
       var blue=M("MC_House_Blue_Key","506f77","2f4854",3,.38f,0,.19f);
       var streak=M("MC_House_Blue_Tread","738e90","405b64",1,.46f,0,.22f);
       var wood=M("MC_House_Birch_Honey","b38a64","805e43",1,.43f,0,.25f);
       var end=M("MC_House_Stair_Edge","cbb18a","9d7d58",2,.42f,0,.22f);
       var dark=M("MC_House_Deep_Timber","594a41","382d26",1,.53f,0,.24f);
       var roof=M("MC_House_Cloth_Oxide","9f432d","593229",3,.42f,0,.20f);
       var roofSmall=M("MC_House_Cloth_Oxide_Replica","9f432d","593229",3,.42f,0,.20f,50);
       var brass=M("MC_House_Old_Clip","aa8450","6b4d33",5,.45f,.19f,.31f);
       var pale=M("MC_House_Cut_Linen","e1c8a5","bea283",2,.41f,0,.22f);
       // Rebuild visual shapes on the exact same pivots; collage and routing remain independent.
       foreach(var t in new[]{rotate,slotA,slotB,lastStep})t.GetComponent<Renderer>().enabled=false;
       Vector3 B(float x,float y,float z)=>new Vector3(x,y,z);
       var jig=ModelCityP0.At(0,-1.13f,2.43f,1.0f);
       V("Blue backing unites the three house edits",s,jig+B(.025f,-.002f,.025f),B(.501f,.013f,.311f),dark,true);
       V("Loose chalk recess on the rear part of the jig",s,jig+B(-.156f,.008f,.019f),B(.162f,.006f,.161f),cream,true);
       V("Before the turn, blue scale slot runs sideways",s,jig+B(-.174f,.014f,.018f),B(.152f,.009f,.040f),blue,true);
       V("After the turn, the chalk notch faces the far landing",s,jig+B(-.076f,.011f,.015f),B(.044f,.013f,.033f),pale,true);
       // A 114 mm flight (5.7 m at 1:50) rotates on the original quarter-turn pivot.
       var core=rotate.position;
       for(int i=0;i<8;i++) {
          float m=(i+.5f)/8, top=1.017f+.054f*(i+1)/8;
          V("Actual workshop stair rail miniature tread "+i,rotate,B(core.x,top-.005f,core.z-.057f+.114f*m),B(.029f,.010f,.014f),i==7?blue:cream,true);
       }
       V("The quarter turn brass pivot",rotate,B(core.x,1.018f,core.z),B(.046f,.016f,.046f),brass,true);
       foreach(var (slot,paint,n) in new[]{(slotA,blue,"zig"),(slotB,wood,"step")}){
          var q=slot.position;
          V("Keyed "+n+" first layer",slot,B(q.x,1.031f,q.z),B(.094f,.034f,.067f),paint,true);
          V("Keyed "+n+" unequal receiving end",slot,B(q.x+(n=="zig"?-.021f:.022f),1.054f,q.z-.005f),B(.048f,.027f,.055f),end,true);
          V("Visible "+n+" key offset",slot,B(q.x+(n=="zig"?.031f:-.026f),1.053f,q.z+.022f),B(.019f,.006f,.016f),n=="zig"?blue:brass,true);
       }
       var ex=lastStep.position;
       V("Exterior stair recessed position before final edit",s,B(ex.x,1.009f,ex.z),B(.101f,.009f,.086f),blue,true);
       for(int i=0;i<7;i++){
          float z=ex.z-.0345f+i*.0117f;
          V("Exterior model stair by the front of the jig "+i,lastStep,B(ex.x,1.024f+i*.006f,z),B(.035f,.011f,.0118f),wood,true);
       }
       V("Raw end grain at desk name-free reference",s,jig+B(-.045f,.009f,-.12f),B(.442f,.010f,.013f),end);
       var rim=city.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.Contains("House_")&&r.name.Contains("Rim")).ToArray();
       foreach(var r in rim)r.sharedMaterials=r.sharedMaterials.Select(_=>cream).ToArray();
       // Empty offset receiving keys: readable before either flight spawns, non-traversable and out of the new route's center.
       V("Cobalt bottom receiving mark at the inaccessible first rise",c,B(44.15f,.008f,26.10f),B(.445f,.016f,1.278f),blue,true);
       V("Cobalt high empty landing where the first rise should arrive",c,B(50.48f,2.709f,26.10f),B(.826f,.014f,1.251f),blue,true);
       V("Far landing clearly has a ledge but no approach yet",c,B(50.087f,2.562f,26.10f),B(.038f,.221f,1.250f),dark,true);
       foreach(int sign in new[]{-1,1}){
          float z=26.10f+sign*.774f;
          V("Ground stair mounting clip near the true takeoff "+sign,c,B(44.281f,.097f,z),B(.243f,.176f,.097f),blue,true);
          V("Floor clip matches the colour and tenon geometry "+sign,c,B(44.365f,.162f,z),B(.098f,.046f,.111f),brass,true);
          V("Far lip matching two keyed ends "+sign,c,B(50.024f,2.612f,26.10f+sign*.540f),B(.037f,.202f,.159f),blue,true);
          V("Brass end left empty, not a floating objective "+sign,c,B(50.002f,2.651f,26.10f+sign*.540f),B(.012f,.058f,.104f),brass,true);
       }
       V("Second lane deliberately offset from the first",c,B(50.48f,2.708f,29.40f),B(.824f,.012f,1.248f),wood,true);
       V("Guide line joins the two exposed ledges",c,B(51.67f,2.706f,27.74f),B(.065f,.011f,2.99f),end,true);
       // Real shadow and large two-tone architectural fields, not tracing the window as an extra door.
       V("West shell cool inner field within existing wall envelope",c,B(42.416f,2.81f,27.83f),B(.044f,5.30f,5.92f),streak,true);
       V("Dark liner low enough to end on the actual stairs",c,B(42.452f,1.984f,28.26f),B(.037f,2.86f,4.70f),dark,true);
       V("Wall trim strokes toward actual stair turn",c,B(42.457f,3.79f,29.16f),B(.032f,.127f,5.84f),end,true);
       V("Paired corner uses broad cut-lime and blue return",c,B(46.13f,2.59f,35.623f),B(5.67f,4.71f,.051f),cream,true);
       // Broad background colour matches the whole wall, leaving the paired roofs and opening as the story.
       var slightCool=M("MC_House_Full_Wall_Paper","b6baaf","aaa79b",0,.28f,0,.20f);
       foreach(var north in rim.Where(r=>r.name.EndsWith("House_NorthRim",StringComparison.Ordinal)))
          north.sharedMaterials=north.sharedMaterials.Select(_=>slightCool).ToArray();
       V("One rail lit after the patio opens",c,B(53.11f,1.066f,35.581f),B(9.43f,.089f,.052f),end,true);
       V("Topmost projecting model sill barely retains its shadow",c,B(43.99f,5.232f,32.74f),B(1.716f,.142f,1.1f),wood,true);
       var roofTags=new[]{"Q03_LiftedRoofPanel0","Q03_LiftedRoofPanel1"};
       var plates=roofTags.Select(n=>city.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name.Contains(n)).transform).ToArray();
       var small=city.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name.Contains("Q03_SelfModel_TrackedRoof")).transform;
       small.GetComponent<Renderer>().enabled=false;
       void Skin(Transform p,Vector3 at,float k,string n,Material red){
          // Both skins are the same geometry, one measured 1:50. Existing transforms drive them as children.
          V(n+" quarter exposed roof",p,at,B(5.818f,.306f,8.146f)*k,red,true);
          V(n+" rolled underside facing player",p,at+B(0,-.142f,-.03f)*k,B(5.65f,.036f,7.96f)*k,red,true);
          V(n+" dark ink seam at top noninteractive",p,at+B(-1.46f,.1543f,0)*k,B(.064f,.0062f,7.953f)*k,dark,true);
          for(int i=0;i<3;i++) V(n+" dark frame underside "+i,p,at+B(0,-.176f,-2.59f+i*2.59f)*k,B(5.56f,.078f,.181f)*k,dark,true);
          foreach(float v in new[]{-3.981f,3.981f})
             V(n+" pale revealed cut plywood "+v,p,at+B(0,-.032f,v)*k,B(5.79f,.214f,.184f)*k,end,true);
          var key=V(n+" asymmetric painted flat corner mark",p,at+B(-1.883f,-.171f,-2.91f)*k,B(.825f,.015f,.171f)*k,pale,true);
          key.transform.rotation=Quaternion.Euler(0,-25f,0);
       }
       for(int i=0;i<2;i++){
          plates[i].GetComponent<Renderer>().enabled=false;
          Skin(plates[i],plates[i].position,1,"Matched overhead red wing "+i,roof);
          Skin(small,small.position+B((i==0?-2.95f:2.95f)*.02f,0,0),.02f,"Matched little red wing "+i,roofSmall);
       }
       // Dress the existing reachable model. Dark backing makes the red part read at normal eye distance.
       var bs=small.position;
       V("House cut model low aperture behind scale roof",c,B(bs.x,3.587f,bs.z+.013f),B(.310f,.060f,.204f),dark,true);
       foreach(var r in city.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.Contains("Q03_SelfModel_Column_")).ToArray())r.enabled=false;
       foreach(float xp in new[]{-.093f,.093f})foreach(float zp in new[]{-.062f,.062f}){
          V("Mini roof rests on correctly inset card posts "+xp+"/"+zp,c,B(bs.x+xp,3.6524f,bs.z+zp),B(.019f,.118f,.019f),pale,true);
          V("Slender guide above those little posts "+xp+"/"+zp,c,B(bs.x+xp,3.738f,bs.z+zp),B(.0083f,.071f,.0083f),brass,true);
       }
       V("Small model roof cut points toward real head-room",c,B(bs.x,3.596f,bs.z-.116f),B(.310f,.028f,.037f),end,true);
       // Sheet thickness reads in side profile; board leaving the small housing sends light through the real roof opening.
       foreach(var item in new[]{(Parent:"Q02_StairCore_Installed",A:B(44.4f,0,26.10f),B:B(50.10f,2.7f,26.10f)),
                                 (Parent:"Q02_DetentSlotAB_Installed",A:B(50.10f,2.7f,29.40f),B:B(44.45f,5.4f,29.40f)),
                                 (Parent:"Q03_OutsideDown_A",A:B(56.25f,5.4f,28.80f),B:B(62.47f,2.7f,28.80f))}){
          var rr=city.GetComponentsInChildren<MeshRenderer>(true).Where(o=>o.name.Contains(item.Parent+"_T")).OrderBy(o=>o.name).ToArray();
          if(rr.Length!=16)throw new Exception("unresolved original house steps "+item.Parent+" "+rr.Length);
          for(int i=0;i<rr.Length;i++){
             var a=Vector3.Lerp(item.A,item.B,(i+1f)/16);
             var x=Vector3.Lerp(item.A,item.B,(i+.19f)/16);
             rr[i].sharedMaterials=rr[i].sharedMaterials.Select(_=>i>=13?cream:wood).ToArray();
             V("Read the real tread riser "+i,rr[i].transform,B(x.x,a.y+.006f,x.z),B(.075f,.013f,item.Parent=="Q03_OutsideDown_A"?1.52f:1.33f),i==0||i==15?blue:end,true);
          }
       }
       // Existing sun can cast through the actual opening; a low local bounce preserves features in the closed state.
       Key("Lower plaster side bounce before roof opens",B(51.12f,4.95f,26.86f),B(46.5f,2.03f,26.08f),Hex("cad4df"),.50f,10.0f,77f,9);
       if(originalPhysics!=PhysicsMark(new[]{studio,city}))throw new Exception("P0D changed an existing collider");
       Debug.Log("P0D_HOUSE_ART Original collision states, transforms, route and raised roof anchors unchanged.");
       AssetDatabase.SaveAssets();
    }
    public static void KeyedLandingPass(Transform studio,Transform city,Transform oldA,Transform oldB) {
       var before=PhysicsMark(new[]{studio,city});
       var bench=Group("P0E / physical paired keys on the workbench",studio,8);
       var room=Group("P0E / same keyed landing at body scale",city,9);
       var wood=M("MC_P0E_Key_Boxwood","bc976d","815c40",1,.49f,0,.24f,28f);
       var ash=M("MC_P0E_Key_BlueAsh","586b70","374b53",2,.40f,0,.20f,25f);
       var liner=M("MC_P0E_InkBlue","65919c","375868",3,.32f,0,.21f,14f);
       var cityLiner=M("MC_P0E_InkBlue_City","59818a","3e606a",3,.34f,0,.22f,.65f);
       var socket=M("MC_P0E_Registration_BrownedPly","6d584c","443833",1,.41f,0,.23f,.8f);
       var brim=M("MC_P0E_Cream_Edge","ded2b6","bca884",2,.43f,0,.26f,18f);
       var metal=M("MC_P0E_Worn_Brass","b39963","775737",5,.42f,.25f,.32f);
       var cityWood=M("MC_P0E_Floor_Birch_Inset","bca990","978772",1,.30f,0,.23f,.66f);
       var cityAsh=M("MC_P0E_Floor_Slate_Inset","a1a9a2","858f8a",2,.28f,0,.22f,.60f);
       foreach(var t in new[]{oldA,oldB})foreach(var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled=false;
       foreach(var r in city.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Guide line joins the two exposed ledges"||r.name=="Second lane deliberately offset from the first"))r.enabled=false;
       var baseA=oldA.position;
       var baseB=oldB.position;
       float seam=(baseB.x-baseA.x)*.5f;
       if(Mathf.Abs(seam-.0655f)>.0001f)throw new Exception("P0E physical slot spacing changed");
       Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);

       void Stroke(string name,Transform p,Vector3 a,Vector3 b,float width,float th,Material mat,bool local=false){
          var d=b-a;
          var o=V(name,p,Vector3.zero,Vector3.one,mat);
          var scale=P(d.magnitude,th,width);
          var align=Quaternion.Euler(0,-Mathf.Atan2(d.z,d.x)*Mathf.Rad2Deg,0);
          if(local){o.transform.localPosition=(a+b)*.5f;o.transform.localRotation=align;o.transform.localScale=scale;}
          else {o.transform.position=(a+b)*.5f;o.transform.rotation=align;var sz=p.lossyScale;o.transform.localScale=P(scale.x/sz.x,scale.y/sz.y,scale.z/sz.z);}
       }
       void Polyline(string name,Transform p,float width,float t,Material mat,bool local,params Vector3[] points){
          for(int n=0;n<points.Length-1;n++){
             var a=points[n];var b=points[n+1];var u=(b-a).normalized;
             Stroke(name+" "+n,p,a-(n==0?Vector3.zero:u*width*.39f),b+(n==points.Length-2?Vector3.zero:u*width*.39f),width,t,mat,local);
          }
       }
       Mesh KeyShape(string name,bool fork) {
          float sx=seam-.0010f;
          var p=fork?new[]{new Vector2(-sx,-.062f),new Vector2(sx,-.062f),new Vector2(sx,.051f),new Vector2(.046f,.060f),new Vector2(-sx,.060f)}:
                    new[]{new Vector2(-sx,-.060f),new Vector2(.037f,-.060f),new Vector2(sx,-.033f),new Vector2(sx,.058f),new Vector2(-sx,.058f)};
          var v=new List<Vector3>();var j=new List<int>();
          void Face(params Vector3[] w){int b=v.Count;v.AddRange(w);for(int n=1;n+1<w.Length;n++)j.AddRange(new[]{b,b+n,b+n+1});}
          Vector3 At(int u,float y,float sc=1)=>new Vector3(p[u%p.Length].x*sc,y,p[u%p.Length].y*sc);
          for(int n=0;n<p.Length;n++){Face(At(n,-.066f,.952f),At(n,-.061f),At(n+1,-.061f),At(n+1,-.066f,.952f));Face(At(n,-.061f),At(n,-.036f),At(n+1,-.036f),At(n+1,-.061f));Face(At(n,-.036f),At(n,-.031f,.976f),At(n+1,-.031f,.976f),At(n+1,-.036f));}
          Face(Enumerable.Range(0,p.Length).Select(u=>At(u,-.066f,.952f)).ToArray());
          Face(Enumerable.Range(0,p.Length).Reverse().Select(u=>At(u,-.031f,.976f)).ToArray());
          return SaveMesh(name,v,j);
       }
       void LocalBlock(string n,Transform p,Vector3 at,Vector3 sz,Material mat){
          var o=V(n,p,Vector3.zero,Vector3.one,mat,true);
          o.transform.localPosition=at;o.transform.localScale=sz;o.transform.localRotation=Quaternion.identity;
       }
       Transform MakeKey(string n,Vector3 pos,bool fork) {
          var group=Group(n,bench,8);
          group.position=pos;group.rotation=Quaternion.identity;
          var under=new GameObject("Visible thick shoulder and shaped cut");under.layer=8;under.transform.SetParent(group,false);
          under.AddComponent<MeshFilter>().sharedMesh=KeyShape(fork?"MC_P0E_Unequal_Fork":"MC_P0E_Nose_Cut",fork);
          under.AddComponent<MeshRenderer>().sharedMaterial=fork?ash:wood;
          float y=-.0301f;
          if(fork){
             Polyline("Blue path enters the gap side and turns out",group,.0157f,.0033f,liner,true,
                      P(-seam,y,.022f),P(.006f,y,.022f),P(.029f,y,-.003f),P(.029f,y,-.059f));
             LocalBlock("The metal fork's exposed lap one",group,P(-.046f,-.027f,.0445f),P(.021f,.009f,.012f),brim);
             LocalBlock("The metal fork's other exposed lap",group,P(-.046f,-.027f,-.0035f),P(.021f,.009f,.012f),brim);
          } else {
             Polyline("Blue path crosses flat then steps right to the keyed seam",group,.0157f,.0033f,liner,true,
                      P(-seam,y,-.018f),P(-.016f,y,-.018f),P(.026f,y,.022f),P(seam,y,.022f));
             LocalBlock("One plain brass bar distinguishes the tongue",group,P(.037f,-.027f,.045f),P(.026f,.010f,.010f),metal);
          }
          var port=Group(fork?"P0E_BlueSeam_A":"P0E_BlueSeam_B",group,8);
          port.localPosition=P(fork?-seam:seam,y,.022f);
          return group;
       }
       MakeKey("P0E_Work_Key_A",baseA,true);
       MakeKey("P0E_Work_Key_B",baseB,false);
       // In the jig the fixed incoming ink trail is not a tooltip. Its lip is the left seat's real edge.
       float z=baseA.z;
       V("Fixed approach to the two keyed stations",bench,P(baseA.x-seam-.032f,baseA.y-.0327f,z-.018f),P(.065f,.006f,.032f),brim,true);
       Polyline("Ink on fixed approach",bench,.0157f,.0033f,liner,false,
                P(baseA.x-seam-.063f,baseA.y-.0301f,z-.018f),P(baseA.x-seam,baseA.y-.0301f,z-.018f));
       V("Fixed throat points toward the existing exterior step",bench,P(baseB.x+.029f,baseB.y-.0327f,z-.087f),P(.038f,.006f,.054f),brim,true);
       Polyline("Ink on fixed throat",bench,.0157f,.0033f,liner,false,
                P(baseB.x+.029f,baseB.y-.0301f,z-.059f),P(baseB.x+.029f,baseB.y-.0301f,z-.113f));
       foreach(var pair in new[]{(baseA,"left"),(baseB,"right")}){
          V("Fixed seating rim of "+pair.Item2,bench,pair.Item1+P(0,-.064f,.062f),P(.127f,.011f,.014f),socket,true);
          V("Fixed seating rim of "+pair.Item2+" front",bench,pair.Item1+P(0,-.064f,-.060f),P(.127f,.011f,.013f),socket,true);
       }
       // The model and the real switchback use the same palette and the same break/then-continuity.
       const float height=2.717f;
       var near=Group("P0E_City_Path_First",room,9);
       var incomplete=Group("P0E_City_Path_Wrong",room,9);
       var joined=Group("P0E_City_Path_Joined",room,9);
       Polyline("Fixed trace follows the first flight to the work seam",near,.070f,.007f,cityLiner,false,
                P(50.336f,height,26.10f),P(50.74f,height,26.10f),P(50.83f,height,26.35f),P(50.83f,height,27.31f));

       Stroke("First closed-path marker",near,P(50.83f,height+.0015f,27.14f),P(50.83f,height+.0015f,27.31f),.064f,.006f,cityLiner);
       Polyline("Incorrect key makes a clear lateral dead edge",incomplete,.070f,.007f,cityLiner,false,
                P(50.83f,height,27.31f),P(50.83f,height,27.466f),P(51.02f,height,27.61f),P(51.02f,height,27.82f));
       Polyline("Other key begins off-axis without implying a traversable shortcut",incomplete,.070f,.007f,cityLiner,false,
                P(50.47f,height,28.12f),P(50.47f,height,28.34f),P(50.83f,height,28.51f),P(50.83f,height,28.70f));

       Polyline("Joined key visibly replaces the dead end",joined,.070f,.007f,cityLiner,false,
                P(50.83f,height,27.31f),P(50.83f,height,27.61f),P(50.99f,height,27.83f),P(50.99f,height,28.04f),
                P(50.83f,height,28.24f),P(50.83f,height,29.18f),P(50.68f,height,29.40f),P(50.15f,height,29.40f));
       // Make the result a joined pair of shallow floor panels, not a projected navigation line.
       foreach(var set in new[]{(incomplete,true),(joined,false)}){
          for(int j=0;j<2;j++){
             float zc=j==0?27.60f:28.252f;
             bool blueFirst=(j==0)==set.Item2;
             Material finish=blueFirst?cityAsh:cityWood;
             var patch=V("Visible fitted surface of "+(blueFirst?"dark fork":"birch tongue")+" "+j,set.Item1,
                         P(50.850f,2.7036f,zc),P(1.025f,.0077f,j==0?.567f:.671f),finish,true);
             NoShadow(patch);
             V("One real edge joint slot of "+(blueFirst?"fork":"tongue")+" "+j,set.Item1,
               P(51.298f,2.710f,zc+(blueFirst?.164f:-.162f)),P(.082f,.010f,.047f),metal,true);
          }
       }
       if(PhysicsMark(new[]{studio,city})!=before)throw new Exception("P0E keyed-landing art changed physics");
       Debug.Log("P0E_JOINT_ART unchanged original collision and door transforms.");
       AssetDatabase.SaveAssets();
    }
    public static void Apply(Transform studio,Transform city,Light original,Camera cam,bool openingLook=false,bool woodLook=false) {
       mats.Clear();bevel=BuildChamfer();crown=BuildShade();
       var clay = M("MC_ClayChalk","e3d6bc","c8b597",0,.37f);
       var pale = M("MC_MattePlaster","f2e8d4","d1bfa4",0,.36f);
       var path = M("MC_BasePaving","cfbea5","ae9d84",2,.48f);
       var wood = M("MC_PaleTimber","b68d62","885e3a",1,.60f);
       var cut = M("MC_BoardEdges","b18459","765030",2,.64f);
       var dark = M("MC_ScoreBrown","634631","4a3427",1,.61f);
       var slate= M("MC_PencilBlue","3b7f88","254e5c",3,.52f,0,.26f);
       var warm = M("MC_BurnishedBrass","b48a4e","8c5d2e",5,.52f,.32f,.36f);
       var amber= M("MC_DeepBrass","8d5c35","765035",5,.54f,.38f,.30f);
       var red= M("MC_Vermilion","b4462f","78332b",3,.44f,0,.38f);
       var mat= M("MC_CuttingMat","4e6b63","405a50",2,.61f,0,.19f);
       var paper=M("MC_Parchment","ebdbc2","cdbc9d",2,.50f);
       var chalk=M("MC_WindowPorcelain","bcc9c2","a6b9b8",0,.39f,0,.28f);
       var cool=M("MC_DuskBlue","819597","687f84",4,.56f,0,.28f);
       var rim=M("MC_GuideGrid","799082","607a71",2,.47f);
       var oldQ=PhysicsMark(new[]{studio,city});
       ApplyMaterials(studio,clay,pale,path,cut,wood,red,slate,warm,mat,paper,cool);
       ApplyMaterials(city,clay,pale,path,cut,wood,red,slate,warm,mat,paper,cool);
       var s=Group("HERO 01 / workbench and threshold",studio,8);
       var c=Group("HERO 01 / outer workshop envelope",city,9);
       var pp=Group("HERO 02 / pencil cutaway",city,9);
       // First scale keeper: same spun lamp from the desk to the city sky.
       foreach(var o in studio.GetComponentsInChildren<MeshRenderer>(true))if(o.name.Contains("StudioDeskLamp")&&!o.name.Contains("HERO"))o.enabled=false;
       foreach(var o in city.GetComponentsInChildren<MeshRenderer>(true))if(o.transform.parent&&o.transform.parent.name=="L0 oversized drafting lamp")o.enabled=false;
       foreach(var o in city.GetComponentsInChildren<MeshRenderer>(true))if(o.name.StartsWith("L0 horizon")||o.name.StartsWith("L0 roof beam"))o.enabled=false;
       var small=Group("Witness / tabletop lamp at original anchor",s,8);
       Shade("Same spun brass lamp at workshop scale",small,new Vector3(-30.87f,1.703f,1f),1,warm,amber,SoftPanel("MC_Lamp_Diffuser","ffe6ae"));
       Rod("L0 mast",small,new Vector3(-30.35f,.983f,1),new Vector3(-30.35f,1.630f,1),.036f,warm);
       Rod("L0 hinged arm",small,new Vector3(-30.35f,1.630f,1),new Vector3(-30.87f,1.713f,1),.029f,warm);
       Cyl("L0 weighted lamp foot",small,new Vector3(-30.35f,.974f,1),new Vector3(.245f,.020f,.245f),amber,Quaternion.identity);
       var large=Group("Witness / exact optical 50x drafting lamp",c,9);
       Shade("The same lamp now fills the sky",large,new Vector3(124.50f,37f,75),50,warm,amber,SoftPanel("MC_Lamp_Diffuser","ffe6ae"));
       Rod("L1 oversize mast",large,new Vector3(150.5f,-.65f,75),new Vector3(150.5f,33.35f,75),1.8f,warm);
       Rod("L1 oversize hinged arm",large,new Vector3(150.5f,33.35f,75),new Vector3(124.50f,37.15f,75),1.45f,warm);
       Cyl("L1 weighted lamp foot",large,new Vector3(150.50f,-2.28f,75),new Vector3(12.25f,1,12.25f),amber,Quaternion.identity);
       Windows(s,wood,chalk,cool,false); Windows(c,wood,chalk,dark,true);
       MarkerFrame("L0 G01",s,new Vector3(-40.85f,0,-2.80f),false,red,cut,warm);
       MarkerFrame("L1 G01",c,new Vector3(8.40f,0,14.30f),true,red,cut,warm);
       // Shallow arch return: actual profiles reveal the table when you move beyond them.
       foreach(float z in new[]{-5.306f,5.263f}){
         V("Studio wall timber skirting "+z,s,new Vector3(-35.5f,.12f,z),new Vector3(15.4f,.105f,.09f),dark);
       }
       for(int i=0;i<3;i++){
         var folio=V("Studio drafted plans "+i,s,new Vector3(-31.02f+i*.145f,.957f,-.434f+i*.036f),new Vector3(.48f,.004f,.266f),paper,true);
         folio.transform.rotation=Quaternion.Euler(0,8-i*14,0);
       }
       V("Studio drafting brass rule",s,new Vector3(-32.19f,.958f,-.395f),new Vector3(.46f,.010f,.029f),warm,true);
       for(int i=0;i<6;i++)V("Studio desk assembly mark "+i,s,new Vector3(-32.4f+i*.076f,.965f,-.394f),new Vector3(.003f,.0015f,.021f),dark);
       // The camera passes these actual layers before and after scale change.
       V("Studio thick tiger oak model-table apron",s,new Vector3(-32,.835f,-.258f),new Vector3(2.62f,.113f,.113f),dark,true);
       V("Studio deep ink drafting mat",s,new Vector3(-32.76f,.945f,-.34f),new Vector3(.69f,.012f,.274f),mat,true);
       for(int i=0;i<3;i++){
          var sheet=V("Pinned section and unfolded elevations "+i,s,new Vector3(-26.217f,1.89f+.11f*(i%2),2.41f+1.05f*i),new Vector3(.022f,.71f+.31f*(i%2),.89f),paper,true);
          sheet.transform.rotation=Quaternion.Euler(i*6f-4f,0,0);
          for(int j=0;j<4;j++)V("Pencil strokes on drafting elevation "+i+"/"+j,s,new Vector3(-26.233f,1.72f+j*.14f+.11f*(i%2),2.41f+1.05f*i),new Vector3(.013f,.006f,.66f-(j%3)*.088f),cool,true);
       }
       // Clear finishing on the table leg and on full workshop walls, not another traversable route.
       NoShadow(V("Studio east closure behind real exit frame",s,new Vector3(-26.095f,2.86f,-2.795f),new Vector3(.17f,5.74f,5.018f),clay));
       for(int j=0;j<4;j++)V("Studio drawer carcass "+j,s,new Vector3(-33.75f+j*.27f,.391f,1.93f),new Vector3(.249f,.67f,.39f),j%3==0?wood:dark,true);
       V("Deep burgundy binder face",s,new Vector3(-31.778f,.965f,.854f),new Vector3(.51f,.046f,.28f),red,true);
       V("Cream deckled edges under binder face",s,new Vector3(-31.782f,.947f,.854f),new Vector3(.49f,.023f,.279f),paper,true);
       var ts=Group("Scale witness / deep blue 43cm twin folding rule",s,8);
       var tl=Group("Scale witness / true 50x twin folding rule",c,9);
       void TwinRule(string label,Transform dest,Vector3 at,float k) {
          V(label+" rounded blue rule",dest,at,new Vector3(.438f,.018f,.046f)*k,slate,true);
          V(label+" narrow white inlay",dest,at+new Vector3(0,.0093f,.0095f)*k,new Vector3(.404f,.0017f,.0053f)*k,paper,true);
          for(int i=0;i<9;i++){
             V(label+" etched inch mark "+i,dest,at+new Vector3(-.191f+i*.0479f,.0100f,-.0045f)*k,new Vector3(.0023f,.0017f,i%2==0?.027f:.016f)*k,dark,true);
          }
          Cyl(label+" flush hinge pin",dest,at+new Vector3(.177f,.0092f,0)*k,new Vector3(.023f,.0025f,.023f)*k,warm,Quaternion.identity);
       }
       var ruleCity=new Vector3(28.2f,-.557f,4.7f);
       var ruleStudio=new Vector3(-33.36f,.963f,-.50f)+ruleCity/50f;
       TwinRule("At the side of the tabletop city",ts,ruleStudio,1);
       TwinRule("The blue folding rule extends beside the south street",tl,ruleCity,50);
       var street=Group("HERO 01 / route-facing model sections",c,9);
       PanelFacade(street,14.1f,4.86f,17.65f,3.90f,3,cool,pale,dark,wood);
       PanelFacade(street,20.7f,4.17f,15.52f,2.95f,3,cool,pale,dark,wood,false);
       PanelFacade(street,26.5f,6.77f,20.19f,3.55f,4,cool,pale,dark,wood);
       V("West gallery carved end solid",street,new Vector3(11.636f,1.725f,18.19f),new Vector3(.032f,2.64f,.67f),dark,true);
       V("West gallery sealed end plaster panel",street,new Vector3(11.615f,1.725f,18.19f),new Vector3(.038f,2.51f,.54f),cool,true);
       V("West model sectional roof pearl skin",street,new Vector3(14.09f,4.275f,18.33f),new Vector3(4.95f,.367f,.71f),pale,true);
       V("West model sectional roof wood line",street,new Vector3(14.09f,4.167f,18.065f),new Vector3(4.96f,.075f,.12f),wood,true);
       // L1 street under the atelier shelf: the world opens over a real desk surface, not grey infinity.
       V("Full scale model desk - lowered presentation sheet",c,new Vector3(70,-6.13f,37),new Vector3(150,1.66f,112),wood,true);
       V("West city plinth deliberately stops before the pencil cut",c,new Vector3(36.01f,-3.50f,38),new Vector3(76.10f,2.36f,64),cut,true);
       V("East city plinth deliberately begins beyond the pencil cut",c,new Vector3(103.05f,-3.50f,38),new Vector3(42.20f,2.36f,64),cut,true);
       V("Workshop bench front deep shadow",c,new Vector3(71,-7.48f,-18.7f),new Vector3(151,2.0f,1.52f),dark,true);
       for(int i=0;i<3;i++)V("Desk stack broken depth "+i,c,new Vector3(30+34*i,-4.84f,80+i*3.7f),new Vector3(40-i*6,.37f,15-i*.9f),i==2?mat:paper,true);
       V("Model maker notebook as distant binder",c,new Vector3(147,-2.25f,45),new Vector3(15,.79f,32),cool,true);
       for(int j=0;j<6;j++)V("Notebook shows paper block "+j,c,new Vector3(147,-2.7f+j*.094f,45),new Vector3(15.18f,.048f,31.72f),(j==0||j==5)?dark:paper,true);
       // The desk has real tapered supports and inset panels; no spanning top at city height.
       foreach(float x in new[]{2f,137f})foreach(float z in new[]{-17f,86f}){
          V("Macro bench supporting leg "+x+"/"+z,c,new Vector3(x,-12.90f,z),new Vector3(3.48f,13.8f,3.48f),dark,true);
       }
       // Pencil canyon skin tapers below existing colliders and never fills the top gap.
       foreach(int sign in new[]{-1,1}){
          float edge=sign<0?74.125f:81.875f;float x=edge-(sign*.034f);
          V("Cut visible board return "+sign,pp,new Vector3(x,-.85f,31),new Vector3(.068f,1.32f,9.90f),cut,true);
          foreach(float y in new[]{-.24f,-.49f,-1.30f,-1.65f}){
            V("Cut strata "+sign+"/"+y,pp,new Vector3(x-sign*.053f,y,31),new Vector3(.047f,y==-.49f?.145f:.083f,9.78f),y==-.49f?dark:wood,true);
          }
          V("Canyon lower card shadow "+sign,pp,new Vector3(x+sign*.067f,-3.31f,31.05f),new Vector3(.054f,2.77f,9.58f),dark,true);
          for(int j=0;j<11;j++){
             var strip=V("Exposed corrugated core "+sign+"/"+j,pp,new Vector3(x-sign*.065f,-.48f,27.21f+j*.65f),new Vector3(.049f,.285f,.16f),wood,true);
             strip.transform.rotation=Quaternion.Euler(0,0,j%2==0?13:-12);
          }
          foreach(int j in new[]{-1,1}){
            V("Countersunk matching clamp foot "+sign+"/"+j,pp,new Vector3(edge+sign*-.21f,.047f,31+j*.722f),new Vector3(.90f,.105f,.51f),amber,true);
            Cyl("Clamp visible turning wheel "+sign+"/"+j,pp,new Vector3(edge+sign*-.30f,.165f,31+j*.9f),new Vector3(.20f,.034f,.20f),warm,Quaternion.Euler(90,0,0));
          }
       }
       V("Mat below paper canyon",pp,new Vector3(78.1f,-5.011f,30.95f),new Vector3(10.41f,.128f,12.55f),mat,true);
       for(int i=0;i<=12;i++)V("Canyon measured Z line "+i,pp,new Vector3(78.0f,-4.943f,25.06f+i*.97f),new Vector3(10.15f,.009f,.017f),rim);
       for(int i=0;i<=10;i++)V("Canyon measured X line "+i,pp,new Vector3(73.15f+i*.97f,-4.941f,31.12f),new Vector3(.017f,.010f,11.6f),rim);
       for(int n=0;n<4;n++) {
          var o=V("Torn paper shard "+n,pp,new Vector3(75.99f+n*1.31f,-4.91f,28.17f+(n%2)*5.03f),new Vector3(.45f+n*.28f,.022f,.43f+n*.071f),paper,true);
          o.transform.rotation=Quaternion.Euler(0,n*41-22,0);
       }
       V("Mat kraft-triangle strip under cut edge",pp,new Vector3(78.15f,-4.906f,26.83f),new Vector3(4.81f,.028f,.284f),paper,true).transform.rotation=Quaternion.Euler(0,-24,0);
       V("Folded cutting template below edge",pp,new Vector3(79.43f,-4.808f,28.36f),new Vector3(1.57f,.055f,1.38f),paper,true).transform.rotation=Quaternion.Euler(7,-30,-6);
       V("Turning edge of the cutting template",pp,new Vector3(80.05f,-4.673f,28.64f),new Vector3(.49f,.039f,1.36f),cut,true).transform.rotation=Quaternion.Euler(9,-30,19);
       // The bridge exit and the return view frame the same model landmarks without a fake wall or hand rail.
       V("Pencil west wing concrete cove",pp,new Vector3(68.90f,1.2f,34.72f),new Vector3(7.65f,2.52f,.28f),clay,true);
       V("Pencil west wing timber coping",pp,new Vector3(68.90f,2.49f,34.72f),new Vector3(7.81f,.15f,.48f),wood,true);
       for(int i=0;i<4;i++){
          V("Pencil near face inset joint "+i,pp,new Vector3(67+i*1.34f,1.23f,34.551f),new Vector3(.035f,2.35f,.015f),cut);
       }
       PanelFacade(pp,70.1f,5.18f,34.89f,3.6f,3,cool,pale,dark,wood);
       PanelFacade(pp,88.8f,2.93f,27.226f,2.65f,2,cool,pale,dark,wood,false);
       PanelFacade(pp,84.5f,3.56f,34.61f,3.60f,2,cool,pale,dark,wood);
       // Landmark scaffold looks like a real incomplete scaled object, not an untextured feature.
       foreach(float y in new[]{1.86f,3.54f,6.93f}){
          V("Tower west riser with cut-ply edge "+y,pp,new Vector3(85.805f,y,32.75f),new Vector3(.076f,.093f,2.79f),wood,true);
       }
       Rod("Tower cross-cut thin bracing",pp,new Vector3(86.14f,1.95f,31.64f),new Vector3(86.14f,3.38f,33.88f),.041f,dark);
       Rod("Tower pencil-level brass guard",pp,new Vector3(86.35f,3.71f,31.49f),new Vector3(88.98f,3.71f,31.49f),.051f,warm);
       MarkerFrame("Pencil target red",pp,new Vector3(86.78f,0,31),true,red,cut,warm);
       original.color=Hex("ffebca");original.intensity=1.13f;original.cullingMask=1<<9;
       original.transform.rotation=Quaternion.Euler(34,157,0);original.shadowStrength=.86f;
       var ls=new GameObject("Studio window late-afternoon sunlight");var studioSun=ls.AddComponent<Light>();
       studioSun.type=LightType.Directional;studioSun.intensity=1.04f;studioSun.color=Hex("ffe9c7");studioSun.cullingMask=1<<8;
       studioSun.shadows=LightShadows.Soft;studioSun.shadowStrength=.85f;ls.transform.rotation=Quaternion.Euler(33,151,0);
       Key("Studio model table warm pool",new Vector3(-30.71f,4.32f,1.93f),new Vector3(-32.1f,.96f,.07f),Hex("ffe0ae"),1.05f,9.0f,62f,8);
       Key("Studio weak bounce below glazed panel",new Vector3(-38.41f,2.92f,-4.90f),new Vector3(-30.63f,1.32f,1.49f),Hex("cedce5"),.46f,15f,63f,8);
       Key("Macro drafting light reaches model near second gap",new Vector3(124.5f,35.4f,75),new Vector3(86f,1f,32f),Hex("ffdfac"),1.18f,102f,65f,9);
       Key("Pencil cross section window bounce",new Vector3(78.1f,5.3f,32.9f),new Vector3(78.1f,-3.5f,31),Hex("b6d6d3"),.98f,14f,79f,9);
       studioSun.shadowBias=.08f;studioSun.shadowNormalBias=.29f;
       RenderSettings.ambientMode=AmbientMode.Trilight;
       RenderSettings.ambientSkyColor=Hex("adbcc4");RenderSettings.ambientEquatorColor=Hex("8c8378");RenderSettings.ambientGroundColor=Hex("5d5146");
       RenderSettings.ambientIntensity=1.02f;cam.backgroundColor=Hex("aeb5a7");
       QualitySettings.pixelLightCount=6;QualitySettings.shadowDistance=125;QualitySettings.shadowResolution=ShadowResolution.High;QualitySettings.shadowCascades=2;QualitySettings.antiAliasing=4;
       if(openingLook)OpeningPass(city,warm,pale,slate,wood);
       if(woodLook)WoodBridgePass(studio,city,warm);
       string newQ=PhysicsMark(new[]{studio,city});
       if(oldQ!=newQ)throw new Exception("visual pass touched a gameplay collider");
       Debug.Log("MC_P0A_ART_NO_COLLIDER_CHANGES : "+
         studio.GetComponentsInChildren<Collider>(true).Count(c=>!IsOpening(c))+" + "+city.GetComponentsInChildren<Collider>(true).Count(c=>!IsOpening(c))+
         " source colliders exactly unchanged; P0B shell only: "+city.GetComponentsInChildren<Collider>(true).Count(IsOpening));
       AssetDatabase.SaveAssets();
    }
}
