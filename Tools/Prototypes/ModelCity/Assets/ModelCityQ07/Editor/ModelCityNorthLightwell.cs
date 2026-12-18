using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityNorthLightwell
{
    const string Dir="Assets/ModelCityQ07";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Color H(string s){if(!ColorUtility.TryParseHtmlString("#"+s,out var k))throw new Exception(s);return k;}
    static void Need(bool b,string msg){if(!b)throw new Exception(msg);}
    static string Sig(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F5}|{c.bounds.max:F5}|{c.transform.rotation:F6}");
    static Transform G(string n,Transform p,Vector3 at)
    {
       var g=new GameObject(n);g.layer=p.gameObject.layer;g.transform.SetParent(p);g.transform.position=at;return g.transform;
    }
    static Transform B(string name,Transform p,float x,float y,float z,float a,float b,float c,Material m)
    {
       var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.layer=p.gameObject.layer;go.transform.position=V(x,y,z);go.transform.localScale=V(a,b,c);go.transform.SetParent(p,true);
       var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;
       UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go.transform;
    }
    static Material M(string label,string hex,float gloss,Texture2D tex=null,float bounce=0)
    {
       var m=new Material(Shader.Find("Standard")){color=H(hex),mainTexture=tex};
       m.SetFloat("_Glossiness",gloss);
       if(bounce>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(hex)*bounce);if(tex)m.SetTexture("_EmissionMap",tex);}
       AssetDatabase.CreateAsset(m,Dir+"/Lightwell "+label+".mat");return m;
    }
    static Texture2D T(string n,int w,int h,Func<float,float,Color> f,bool repeat=true)
    {
       var path=Dir+"/Lightwell "+n+".asset";
       var t=new Texture2D(w,h,TextureFormat.RGB24,true,false){filterMode=FilterMode.Trilinear,anisoLevel=8,wrapMode=repeat?TextureWrapMode.Repeat:TextureWrapMode.Clamp};
       var pix=new Color[w*h];for(int j=0;j<h;j++)for(int i=0;i<w;i++)pix[j*w+i]=f(i/(float)(w-1),j/(float)(h-1));
       t.SetPixels(pix);t.Apply(true);AssetDatabase.CreateAsset(t,path);return t;
    }
    static void Light(string n,Transform p,Vector3 pos,Vector3 target,string hex,float lux,float range,float cone,float inner)
    {
       var o=G(n,p,pos);o.rotation=Quaternion.LookRotation(target-pos);
       var l=o.gameObject.AddComponent<Light>();l.type=LightType.Spot;l.color=H(hex);l.intensity=lux;l.range=range;l.spotAngle=cone;l.innerSpotAngle=inner;
       l.cullingMask=~(1<<29);l.shadows=LightShadows.None;
    }
    sealed class Surf
    {
       readonly List<Vector3> v=new();readonly List<Vector2> u=new();readonly List<int> j=new();
       public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float us=1,float vs=1,bool both=false)
       {
           int k=v.Count;v.AddRange(new[]{a,b,c,d});u.AddRange(new[]{Vector2.zero,new Vector2(us,0),new Vector2(us,vs),new Vector2(0,vs)});
           j.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
           if(both){v.AddRange(new[]{d,c,b,a});u.AddRange(new[]{new Vector2(0,vs),new Vector2(us,vs),new Vector2(us,0),Vector2.zero});j.AddRange(new[]{k+4,k+5,k+6,k+4,k+6,k+7});}
       }
       public void Make(string tag,Transform r,Material mat)
       {
          var mesh=new Mesh{name=tag};mesh.SetVertices(v);mesh.SetUVs(0,u);mesh.SetTriangles(j,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
          AssetDatabase.CreateAsset(mesh,Dir+"/Lightwell "+tag+".asset");
          var m=G(tag,r,Vector3.zero);m.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
          var mr=m.gameObject.AddComponent<MeshRenderer>();mr.sharedMaterial=mat;mr.shadowCastingMode=ShadowCastingMode.Off;
       }
    }
    static void Vault(Transform p,Material limestone,Material returnStone,Material lower)
    {
       // Not an arch pasted onto plaster: the chamber has a continuous shallow arch intrados at three physical depths.
       const int n=40;float mid=68.90f;float[] xs={103.38f,102.75f,100.55f,98.9f};
       float[] half={3.26f,3.20f,3.61f,3.84f};
       float[] spring={8.54f,8.56f,8.77f,9.03f};
       float[] rise={2.91f,2.84f,3.06f,3.17f};
       var front=new Surf();var vault=new Surf();var face=new Surf();
       Vector3 Arc(int s,float theta)=>V(xs[s],spring[s]+rise[s]*Mathf.Sin(theta),mid+half[s]*Mathf.Cos(theta));
       for(int i=0;i<n;i++){
          float a=i*Mathf.PI/n,b=(i+1)*Mathf.PI/n;
          for(int x=0;x<xs.Length-1;x++)vault.Quad(Arc(x,b),Arc(x,a),Arc(x+1,a),Arc(x+1,b),.36f,.82f,true);
          var va=Arc(0,a);var vb=Arc(0,b);
          front.Quad(va,vb,V(xs[0],13.24f,vb.z),V(xs[0],13.24f,va.z),.28f,1,true);
          Vector3 S(float t)=>V(xs[0]+.14f,spring[0]+(rise[0]+.21f)*Mathf.Sin(t),mid+(half[0]+.22f)*Mathf.Cos(t));
          face.Quad(S(a),S(b),vb+Vector3.right*.14f,va+Vector3.right*.14f,.20f,1,true);
       }
       for(int s=0;s<xs.Length-1;s++){
           foreach(float m in new[]{0f,Mathf.PI}){
              Vector3 a=Arc(s,m),b=Arc(s+1,m);
              vault.Quad(a,b,V(b.x,5.05f,b.z),V(a.x,5.17f,a.z),.98f,1,true);
           }
       }
       front.Make("continuous massive wall follows shallow vault curve",p,limestone);
       vault.Make("plastered intrados follows the widening chamber",p,returnStone);
       face.Make("single thin carved stone edge catches window light",p,returnStone);
       B("Heavy seat below the only real splayed daylight vault",p,101,4.99f,mid,5.12f,.43f,8.31f,lower);
       foreach(float z in new[]{mid-3.365f,mid+3.365f}) B("Call back the tall light from the three layered material life",p,103.40f,6.83f,z,.24f,3.35f,.26f,returnStone);
    }
    public static void Prepare()
    {
       string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
          var l=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
          var q=l.northGallery;
          var oldArt=q.transform.Cast<Transform>().Single(t=>t.name=="P2C / one real structure for the three views");
          var inner=q.transform.Cast<Transform>().Single(t=>t.name=="L2 / offset section through the inner gallery");
          var show=q.transform.Cast<Transform>().Single(t=>t.name=="L1 / exterior museum and table");
          Need(l.beyond.exactStudio.parent.Cast<Transform>().Any(t=>t.name=="P2F / the day court"),"start with the delivered v42 scene");
          Need(!q.transform.Cast<Transform>().Any(t=>t.name=="P2G / one north lightwell"),"isolated preparation can be applied only once");
          Physics.SyncTransforms();var all=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).ToArray();var prior=all.Select(Sig).ToArray();
          var keep=new[]{q.bridge.GetComponent<Renderer>(),q.trackGate.GetComponent<Renderer>(),q.farGate.GetComponent<Renderer>(),q.sideGate.GetComponent<Renderer>(),
             q.scaleBeam.GetComponentsInChildren<MeshRenderer>(true).Single(o=>o.name=="Mini blue beam"),q.clamp.GetComponentsInChildren<MeshRenderer>(true).Single(o=>o.name=="Visible moved jaw")};
          var materials=keep.Select(r=>r.sharedMaterial).ToArray();var poses=keep.Select(r=>r.transform.localPosition).ToArray();
          var gallery=G("P2G / one north lightwell",q.transform,Vector3.zero);
          var back=G("Deep west architecture visible from the current red windows",gallery,Vector3.zero);
          var mid=G("Lower room glazing and revealing edges",gallery,Vector3.zero);
          var near=G("One foreground rail shadows the advancing eye",gallery,Vector3.zero);
          var ray=G("Light belongs to shafts and real position of the working model",gallery,Vector3.zero);

          var plaster=T("stone plaster hand smoothed with warm and cool strata",768,768,(u,v)=>{
             float f=Mathf.PerlinNoise(u*4.1f+.1f,v*7.9f+8f),g=Mathf.PerlinNoise(u*72.3f,v*67.7f),k=Mathf.PerlinNoise(u*255.49f+2.3f,v*247.2f);
             float bad=Mathf.PerlinNoise(u*9.13f,v*2.51f)*Mathf.Pow(1-v,1.65f);
             return Color.Lerp(H("a3a397"),H("e0d4bb"),Mathf.Clamp01(.37f+.48f*f+.13f*g+.08f*k-.27f*bad));
          });
          var wood=T("aged ash with planed vertical pores",512,768,(u,v)=>{
             float f=Mathf.PerlinNoise(u*76.4f,v*7.94f),g=Mathf.PerlinNoise(u*28.2f+3.5f,v*22.5f),k=Mathf.PerlinNoise(u*188,v*31);
             float b=.72f+.13f*f+.13f*g+.06f*k;return new Color(b,b,b);
          });
          var skyMap=T("actual shaded daylight through north wall",768,512,(u,v)=>{
             float f=.73f*Mathf.PerlinNoise(u*4.2f+.23f,v*7.3f+.85f)+.27f*Mathf.PerlinNoise(u*11,v*19);
             return Color.Lerp(Color.Lerp(H("c4c8ab"),H("7fa7b2"),Mathf.SmoothStep(0,1,v)),
                              H("e1ddc1"),.32f*Mathf.SmoothStep(0,1,(f-.36f)*1.6f));
          },false);
          var pale=M("warm lime directly below the only daylight aperture","c6b695",.20f,plaster,.11f);
          var raking=M("return lime chalk catches sky blue","a8ada0",.18f,plaster,.14f);
          var teal=M("deep grey-green kept below eye line","465b54",.23f,plaster,.075f);
          var charcoal=M("hand formed black metal not another gold band","434d42",.30f,plaster,.085f);
          var timber=M("matte workroom oak","8f7655",.28f,wood,.085f);
          var oil=M("warmed cut endgrain chestnut","a78762",.23f,wood,.091f);
          var floor=M("gallery warm mineral with quiet variations","a39e8a",.18f,plaster,.075f);
          var foot=M("deep gray where rail meets floor","68726a",.22f,plaster,.08f);
          var spring=M("warm distant north stair returning in sunlight","d5c19c",.22f,plaster,.20f);
          var brass=M("low saturation workroom brass","9e8258",.32f,wood,.06f);
          var glaze=M("clear neutral dark edge across old collision wall","cedad2",.43f);
          glaze.SetFloat("_Mode",2);glaze.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);glaze.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
          glaze.SetInt("_ZWrite",0);glaze.EnableKeyword("_ALPHABLEND_ON");glaze.SetOverrideTag("RenderType","Transparent");glaze.renderQueue=3000;glaze.color=new Color(.65f,.75f,.67f,.036f);
          var sky=new Material(Shader.Find("Unlit/Texture")){mainTexture=skyMap};AssetDatabase.CreateAsset(sky,Dir+"/Lightwell day background.mat");

          var removes=new[]{"West lintel over","Deep far west cheek","Deep near west cheek","West stud divides","Recessed bay floor","True closer cheek","Recessed bay far side","Light is behind","Inner shadow tick","Inner central west","Inner west transom","West day-room heavy","West stone pier","Low west stone sill","Three inset framed","Blue-backed glazed panel","Small foot rounds","Ceiling connects the west",
                            "High room roof","North crossbar","Sun through high clerestory","Real shared mullion","Crossing roof leaves","Continuing outer east post","Visible mortised upright","Offset flattened dark heel","Warm highlighted handrail","Legible bridge stanchion","Deep bronze shade",
                            "Down-view wall above","Down-view solid plinth","Actual drawing glass jamb","Transparent face covers","Deep raking timber ends","Table observation join","Cut gallery overhang","Vertical reveal from","Display task light hangs","The fitted shade catches","Far roof same family","Internal rafters end","Near dark cap strip"};
          bool Del(MeshRenderer m)=>removes.Any(x=>m.name.StartsWith(x,StringComparison.Ordinal));
          var rm=oldArt.GetComponentsInChildren<MeshRenderer>(true).Where(m=>m.enabled&&Del(m)).ToArray();
          Need(rm.Length>=46&&rm.All(m=>m.GetComponent<Collider>()==null),"replace only render-only duplicates, found "+rm.Length);
          foreach(var m in rm)m.enabled=false;
          // The current safety rail stays an actual visible polygon in exactly the original place.
          foreach(var m in inner.GetComponentsInChildren<MeshRenderer>(true)){
             if(m.name=="True low railing around the floor")m.sharedMaterial=teal;
             if(m.name=="Layered window sill")m.sharedMaterial=charcoal;
             if(m.name=="West window physical transom shows parallax")m.sharedMaterial=charcoal;
             if(m.name=="High opening end columns")m.sharedMaterial=timber;
             if(m.name=="Visible below-grade catch basin / do not walk it")m.sharedMaterial=foot;
             if(m.name=="Thin east cut returns toward the frame")m.sharedMaterial=teal;
             if(m.name=="Inner far deck"||m.name=="Inner entry deck")m.sharedMaterial=floor;
          }
          foreach(var m in show.GetComponentsInChildren<MeshRenderer>(true)){
             if(m.name=="L1 west wall"||m.name=="L1 far wall behind the paired frame")m.sharedMaterial=raking;
             if(m.name=="L1 walkable slab, 12cm seated against Q06 threshold")m.sharedMaterial=floor;
          }

          // Actual deep section. Nothing here creates another walk or passes through the active lower door.
          Vault(back,pale,raking,foot);
          B("Quiet plaster closes west room after the daylight curve",back,103.30f,8.22f,77.53f,.55f,10.04f,10.56f,raking);
          B("Left west shoulder before slit begins",back,103.29f,8.21f,63.95f,.55f,10.05f,3.31f,pale);
          B("Low green dado beneath the splayed opening",back,103.52f,3.69f,68.98f,.54f,2.52f,7.11f,teal);
          B("Floor under a visible lower workshop level climbs onto the old slab",back,115.99f,2.67f,74.65f,23.41f,.12f,15.71f,floor);
          B("Quiet broad plinth beneath the real low display room",back,109.03f,3.57f,71.13f,7.58f,1.08f,11.47f,teal);
          B("Notch opening reveals a further plaster volume against a calm sky",back,95.77f,11.84f,68.94f,.11f,14.55f,16.5f,sky);
          B("Court lower step continues truly away from the window",back,97.4f,4.63f,68.96f,3.6f,.54f,8.55f,spring);
          B("Outside stone wall gives depth below the taller daylight",back,96.27f,6.33f,69.0f,.37f,3.02f,8.11f,pale);
          B("Single outside wall cap shadows below the bottom aperture",back,96.51f,7.91f,68.99f,.84f,.24f,8.26f,raking);
          B("Far leaf of gallery outside admits a slice of sky",back,96.45f,10.87f,72.83f,.58f,5.88f,2.63f,spring);
          B("Rest of outside wall behind side stone reveals",back,98.66f,8.98f,74.06f,4.64f,7.89f,.43f,raking);
          B("Old grey void behind the brass lamp becomes a real return wall",back,100.56f,9.51f,61.21f,.45f,9.18f,8.87f,pale);
          B("Wall opposite the Q06 walk carries light but leaves its whole route open",back,92.9f,10.87f,61.92f,.43f,14.17f,13.91f,sky);
          // Behind the lamp this is still a true model wing with real depth. Preserve daylight negative space above and don't interfere with the Q06 court.
          B("Q06 north office silhouette dies into a real south backdrop",back,114.91f,6.39f,54.85f,17.2f,10.43f,.62f,raking);
          B("One broad raised window behind the low scale lighting device",back,111.18f,11.95f,54.75f,11.2f,2.81f,.47f,sky);
          B("Lightwell hanging solid behind the visible artificial sun",back,121.59f,9.97f,55.12f,4.9f,8.22f,1.10f,pale);
          B("South room wing cornice deliberately only visible behind the lamp",back,114.66f,11.69f,54.57f,17.78f,.54f,1.19f,timber);
          B("Beyond the south bay a second head with sunlight making a pale distance",back,112.61f,15.08f,50.52f,24.83f,6.87f,.68f,spring);
          B("Quiet pale card blocks the backface of the existing north clue without hiding its intended front",back,109f,6.668f,61.232f,1.73f,.265f,.083f,raking);
          B("Roof plate terminates at the clerestory, no simulated paper horizon",back,114.99f,13.26f,73.86f,23.84f,.63f,17.93f,teal);
          B("Large exposed roof edge at the back of the splayed lightwell",back,104.10f,13.07f,69.40f,3.14f,.55f,8.13f,timber);
          B("Broad upper roof panel crosses half the chamber instead of seven stripes",back,120.53f,12.86f,78.91f,13.22f,.37f,7.62f,charcoal);
          B("Only structural fallen grid member directs gaze into the light",back,115.98f,12.52f,74.21f,22.71f,.36f,.42f,timber);
          B("Far roof depth is a single reveal, not a sequence of matching headers",back,115.95f,12.26f,81.84f,22.8f,.26f,.86f,raking);
          B("Single covered clerestory tangent to the top of gallery wall",back,111.03f,11.72f,82.62f,13.77f,2.70f,.13f,sky);
          B("Stone casing terminates the clerestory to the far right",back,118.45f,11.43f,82.37f,1.35f,2.44f,.60f,pale);
          B("Deep north sill folds below daylight at top",back,111.13f,10.41f,82.32f,14.34f,.24f,.95f,raking);
          B("Narrow shadow walk at bottom of background room shows distance",back,114.27f,3.025f,81.68f,18.09f,.41f,1.67f,raking);

          // The lower safe cut was already a solid wall. Make its real window almost full width but preserve all fixed blockers and the adjacent red door.
          float zl=69.796f,zr=72.81f,yb=4.20f,yt=6.91f,lo=4.81f,hi=6.73f;
          float wo=69.905f,wi=72.682f,x0=112.58f;
          void Wall(string n,float a,float b,float c,float d,Material m){
              B(n,mid,x0,(c+d)*.5f,(a+b)*.5f,.24f,d-c,b-a,m);
          }
          Wall("Single low window plinth under open table view",zl,zr,yb,lo,teal);
          Wall("Top of observation opening is on original wall plane",zl,zr,hi,yt,pale);
          Wall("Warm end left under the deep window opening",zl,wo,lo,hi,pale);
          Wall("Warm end right avoids the lower working red door",wi,zr,lo,hi,pale);
          B("Protected cut across original barrier, almost invisible glazing",mid,x0+.06f,(lo+hi)*.5f,(wo+wi)*.5f,.019f,hi-lo,wi-wo,glaze);
          // Splayed opening ends return over the apparent wall depth without piercing the gamespace.
          var returnWall=new Surf();
          foreach(float z in new[]{wo,wi}){
              float sign=z==wo?-1f:1f;
              returnWall.Quad(V(112.42f,lo,z),V(112.42f,hi,z),V(113.08f,hi+.095f,z+sign*.095f),V(113.08f,lo-.09f,z+sign*.095f),1,1,true);
          }
          returnWall.Quad(V(112.42f,lo,wo),V(112.42f,lo,wi),V(113.08f,lo-.09f,wi+.095f),V(113.08f,lo-.09f,wo-.095f),1,1,true);
          returnWall.Make("real chamfered cut turns back to the miniature",mid,raking);
          B("Single quietly scaled brass datum on the closest sill",mid,113.03f,lo-.114f,(wo+wi)*.5f,.12f,.052f,wi-wo+.24f,brass);
          B("Shallow lime backing one floor down, not a luminant label",mid,108.06f,6.77f,71.58f,.42f,2.35f,8.56f,raking);
          // Backing must stay to the west of the table and out of its walkable observation zone. Its world limit is the real wall instead of new room collision.
          mid.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Shallow lime backing one floor down, not a luminant label").position=V(105.303f,6.82f,71.59f);
          B("One loaded shelf elsewhere, below the receiving model",mid,105.67f,5.10f,72.18f,.70f,.13f,4.91f,timber);

          // Narrower, darker hand rail retains full safety geometry. The approach has one long head and a clear bright destination.
          foreach(float z in new[]{67.23f,77.55f}){
              float len=z<70?4.48f:5.07f;
              for(int j=0;j<2;j++){
                float x=j==0?(z<70?122.77f:122.375f):(z<70?125.23f:125.625f);
                B("Near gallery dark top returns into the original rail",near,x,9.300f,z,.102f,.058f,len,charcoal);
              }
          }
          B("Approach a single solid shadow head before the gap",near,124,11.58f,68.62f,3.93f,.26f,3.96f,teal);
          B("Far overhead appears once and does not compete with the red threshold",near,124.0f,11.65f,79.71f,3.36f,.39f,3.84f,teal);
          B("East back wall vertical warm return not repeat of the foreground railing",near,126.89f,9.61f,79.14f,.245f,4.45f,1.27f,pale);

          // Weights: warmest light is an actual table and a narrower receiving threshold, not every piece of trim.
          var former=oldArt.GetComponentsInChildren<Light>(true).Single(t=>t.name=="Raking late-morning warm light enters the near upper bank");
          former.intensity=1.07f;
          var oldStudy=oldArt.GetComponentsInChildren<Light>(true).Single(t=>t.name=="Daylight resolves the underside and lower model workstation");
          oldStudy.intensity=.44f;
          Light("Vertical well lights the tiny original guide rail",ray,V(107.41f,9.73f,70.36f),V(110.80f,5.25f,71.58f),"ffe5b9",1.64f,12.8f,35f,17f);
          Light("Upper threshold catches one coherent band, not every plank",ray,V(126.28f,12.22f,77.25f),V(124.43f,8.84f,79.64f),"ffe8bd",1.31f,10f,59f,34f);
          Light("Blue shadow bounce from deep vault into gallery",ray,V(101.81f,10.96f,67.85f),V(108.10f,4.87f,72.93f),"c6ddd2",.86f,15.14f,52,31);
          Light("Lime light across real exposed wall edge from the court",ray,V(114.67f,10.86f,69.27f),V(112.52f,5.52f,71.39f),"e8e1be",.69f,9.2f,60,42);
          Need(gallery.GetComponentsInChildren<Renderer>(true).All(r=>r.sharedMaterials.All(m=>m&&m.name!="Default-Material")),"new shell uses authored materials");
          Physics.SyncTransforms();Need(prior.SequenceEqual(all.Select(Sig))&&s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Count()==all.Length,"arts must leave all colliders unchanged");
          Need(materials.SequenceEqual(keep.Select(r=>r.sharedMaterial))&&poses.SequenceEqual(keep.Select(r=>r.transform.localPosition))&&keep.All(r=>r.enabled),"original red door, moving miniature, crossing, clamp and physical blocker art all retained");
          File.WriteAllText(Path.Combine(qa,"northwell-seal.txt"),$"{all.Length} identical collider signatures; {rm.Length} redundant render-only strips disabled, {gallery.GetComponentsInChildren<Renderer>(true).Length} authored renderers. Every original bridge, spring latch, gate or miniature beam material and position remains. No new controls or sight/look override, walkable route unchanged.\n");
          EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save isolated candidate");AssetDatabase.SaveAssets();EditorApplication.Exit(0);
       }catch(Exception e){File.WriteAllText(Path.Combine(qa,"prepare-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(79);}
    }
}
