using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityNorthCinematic
{
    const string PathBase="Assets/ModelCityQ07";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Color Hex(string hex){if(!ColorUtility.TryParseHtmlString("#"+hex,out var c))throw new Exception(hex);return c;}
    static Material M(string label,string hex,float gloss,Texture2D pattern=null,string emitted=null)
    {
       string path=PathBase+"/P2C "+label+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
       if(!m){m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,path);}
       m.color=Hex(hex);m.SetFloat("_Glossiness",gloss);m.mainTexture=pattern;
       if(emitted!=null){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",Hex(emitted));}
       EditorUtility.SetDirty(m);return m;
    }
    static Texture2D T(string label,int x,int y,Func<float,float,Color> f)
    {
       string path=PathBase+"/P2C "+label+".asset";var seen=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(seen)return seen;
       var tex=new Texture2D(x,y,TextureFormat.RGB24,true,false);tex.filterMode=FilterMode.Trilinear;tex.wrapMode=TextureWrapMode.Clamp;tex.anisoLevel=8;
       var pix=new Color[x*y];for(int j=0;j<y;j++)for(int i=0;i<x;i++)pix[j*x+i]=f(i/(float)(x-1),j/(float)(y-1));
       tex.SetPixels(pix);tex.Apply(true);AssetDatabase.CreateAsset(tex,path);return tex;
    }
    static Transform G(string n,Transform p,Vector3 at)
    {
       var t=new GameObject(n).transform;t.SetParent(p);t.position=at;t.gameObject.layer=p.gameObject.layer;return t;
    }
    static Transform B(string n,Transform p,Vector3 at,Vector3 dims,Material m,bool cast=true,PrimitiveType type=PrimitiveType.Cube)
    {
       var go=GameObject.CreatePrimitive(type);go.name=n;
       go.transform.position=at;go.transform.localScale=dims;go.transform.SetParent(p,true);go.layer=p.gameObject.layer;
       var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=m;
       if(!cast) r.shadowCastingMode=ShadowCastingMode.Off;
       UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go.transform;
    }
    static Transform B(string n,Transform p,float x,float y,float z,float a,float b,float c,Material m,bool cast=true)=>B(n,p,V(x,y,z),V(a,b,c),m,cast);
    static void Rod(string n,Transform t,Vector3 a,Vector3 b,float width,float depth,Material m,bool cast=true)
    {
       var r=B(n,t,(a+b)*.5f,V(width,Vector3.Distance(a,b),depth),m,cast);
       r.rotation=Quaternion.FromToRotation(Vector3.up,b-a);
    }
    static void Arch(string label,Transform p,Vector3 origin,float half,float rise,float thick,float depth,Material material,bool split)
    {
       const int steps=24;var verts=new List<Vector3>();var tex=new List<Vector2>();var inds=new List<int>();
       void Add(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
       {
          int k=verts.Count;verts.Add(a);verts.Add(b);verts.Add(c);verts.Add(d);
          tex.Add(new Vector2(0,0));tex.Add(new Vector2(1,0));tex.Add(new Vector2(1,1));tex.Add(new Vector2(0,1));
          inds.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
       }
       Vector3 A(float v,float side,float z)=>V(Mathf.Cos(v)*(half+side*thick),Mathf.Sin(v)*(rise+side*thick*.72f),z);
       for(int i=0;i<steps;i++){
          float n=i*Mathf.PI/steps+(split&&i%4==0?.0035f:0), q=(i+1)*Mathf.PI/steps-(split&&i%4==3?.0035f:0);
          Vector3 a=A(n,0,-depth/2),b=A(q,0,-depth/2),c=A(q,1,-depth/2),d=A(n,1,-depth/2);
          Vector3 e=A(n,0,depth/2),f=A(q,0,depth/2),g=A(q,1,depth/2),h=A(n,1,depth/2);
          Add(d,c,b,a);Add(e,f,g,h);Add(a,b,f,e);Add(h,g,c,d);
       }
       string path=PathBase+"/P2C "+label+".asset";if(AssetDatabase.LoadAssetAtPath<Mesh>(path))AssetDatabase.DeleteAsset(path);
       var mesh=new Mesh{name=label};mesh.SetVertices(verts);mesh.SetUVs(0,tex);mesh.SetTriangles(inds,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
       AssetDatabase.CreateAsset(mesh,path);
       var child=G(label,p,origin);child.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
       child.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
    }
    static string Sig(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F5}|{c.bounds.max:F5}|{c.transform.rotation:F6}");
    static void Need(bool ok,string m){if(!ok)throw new Exception(m);}
    static MeshRenderer R(Transform p,string label)=>p.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name==label);
    public static void Prepare()
    {
       string f=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(f);
       try{
          var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
          var l=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
          var q=l.northGallery;
          var old=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).ToArray();
          Physics.SyncTransforms();var check=old.Select(Sig).ToArray();
          Need(q && !q.transform.Cast<Transform>().Any(t=>t.name=="P2C / one real structure for the three views"),"use v38 base and only add the next candidate once");
          var r=G("P2C / one real structure for the three views",q.transform,Vector3.zero);
          var l1=G("North print room, at the table scale",r,Vector3.zero);
          var l2=G("Continuous mortised aperture above the original crossing",r,Vector3.zero);
          var under=G("Lower gallery grounded to the enclosing room",r,Vector3.zero);
          var show=q.transform.Cast<Transform>().SingleOrDefault(t=>t.name=="L1 / exterior museum and table");
          var inner=q.transform.Cast<Transform>().SingleOrDefault(t=>t.name=="L2 / offset section through the inner gallery");
          Need(show&&inner,"missing the original table and walkway");
          var paperT=T("fibres in pressed mineral paper",512,512,(u,v)=>{
             float g=.84f+.10f*Mathf.PerlinNoise(u*59,v*43)+.075f*Mathf.PerlinNoise(u*16,v*10);return new Color(g,g,g);
          });
          var woodT=T("long fibres of laminated gallery ash",512,768,(u,v)=>{
             float g=.76f+.19f*Mathf.PerlinNoise(u*5.9f,v*131)+.06f*Mathf.PerlinNoise(u*17,v*43);return new Color(g,g,g);
          });
          var floorT=T("repair patches in oiled floor",768,768,(u,v)=>{
             float g=.79f+.14f*Mathf.PerlinNoise(u*21,v*17)+.073f*Mathf.PerlinNoise(u*230,v*233);
             float patch=.04f*Mathf.SmoothStep(.0f,1f,Mathf.PerlinNoise(u*6.1f,v*5.4f));return new Color(g-patch,g-patch,g-patch);
          });
          var lightT=T("daylit saffron and cool overcast on wide glazing",512,512,(u,v)=>{
             Color a=Color.Lerp(Hex("7d9992"),Hex("cec7a5"),Mathf.Sqrt(v));
             float t=.85f+.15f*Mathf.PerlinNoise(u*4.3f,v*4.7f);return a*t;
          });
          var lime=M("mottled mineral of the carved hall","d2bda1",.16f,paperT);
          var ivory=M("fed paper and face plaster","e3caab",.21f,paperT);
          var ash=M("old ash bevel","b28256",.28f,woodT);
          var brown=M("warm cut under mineral","856147",.22f,woodT);
          var dark=M("deep timber edges","594330",.22f,woodT);
          var blue=M("same bridge pigments at both levels","386862",.23f,floorT);
          var teal=M("milled dark green dados","354e49",.25f,paperT);
          var stone=M("low printed pavers in opposing light","6d7770",.22f,floorT);
          var bronze=M("dull brass edges","a8895c",.37f,woodT);
          var oxide=M("red printed hinge pivot","943f31",.24f,paperT);
          var glazing=M("future daylight through the enclosing windows","ffffff",.19f,lightT);
          glazing.shader=Shader.Find("Unlit/Texture");glazing.mainTexture=lightT;
          var glass=M("old sealed display acrylic","c6ded6",.71f);
          glass.SetFloat("_Mode",2);glass.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);glass.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
          glass.SetInt("_ZWrite",0);glass.EnableKeyword("_ALPHABLEND_ON");glass.renderQueue=3000;glass.SetOverrideTag("RenderType","Transparent");
          glass.color=new Color(.67f,.82f,.80f,.065f);
          var chalk=M("soft ochre paper model and underbridge panels","b09271",.14f,paperT);
          var lumen=M("bright opaline registration strip","efddba",.22f,null,"bc9b65");

          // One occupied building encloses both halves. This is a visible non-walkable floor just below the platforms;
          // no decorative surface blocks existing sensor rays or claims to carry the player.
          B("Structural basement under the two display wings",under,115.94f,2.33f,73.35f,22.90f,.54f,18.35f,stone,false);
          B("Deep west foundation across the full lower board",under,103.05f,4.34f,72.4f,.51f,3.88f,20.72f,teal,false);
          B("West lintel over a real recessed lightwell",under,103.00f,12.31f,72.3f,.56f,1.42f,20.76f,teal,false);
          B("Deep far west cheek beside the daylight arch",under,103.11f,8.56f,79.38f,.61f,5.48f,6.72f,teal,false);
          B("Deep near west cheek behind the actual Q06 models",under,103.04f,8.56f,64.58f,.60f,5.48f,4.52f,teal,false);
          B("West stud divides the recessed open bay",under,103.02f,8.49f,73.65f,.68f,5.79f,4.82f,brown,false);
          B("Recessed bay floor beyond the small-room side, continuous with the architecture",under,100.58f,6.06f,69.04f,5.82f,.45f,5.60f,brown,false);
          B("True closer cheek creating dark-to-light depth by the table",under,100.35f,8.95f,66.18f,4.91f,5.87f,.38f,lime,false);
          B("Recessed bay far side catches daylight and reflects it",under,100.4f,9.12f,71.14f,5.71f,5.65f,.34f,chalk,false);
          B("Light is behind the carved opening, never printed on the same face",under,97.63f,8.79f,68.72f,.27f,5.48f,5.11f,glazing,false);
          B("Inner shadow tick on the left of the real sunlight plane",under,97.91f,8.85f,67.33f,.48f,5.30f,.19f,teal,false);
          B("Inner central west glass stop",under,97.91f,8.85f,69.19f,.48f,5.30f,.19f,teal,false);
          B("Inner west transom line reads past the arch",under,97.89f,9.62f,68.7f,.49f,.20f,5.42f,ash,false);
          var bent=G("Hewn arch is the actual forward boundary of the visual bay",under,V(102.95f,9.33f,68.82f));
          Arch("West day-room heavy cut arch",bent,bent.position,2.17f,1.37f,.42f,.92f,ivory,true);
          bent.rotation=Quaternion.Euler(0,90,0);
          foreach(float z in new[]{66.45f,71.18f}) B("West stone pier carries visible cross beam",under,102.96f,7.73f,z,.94f,3.20f,.43f,lime,false);
          B("Low west stone sill behind lower printed floor",under,102.59f,6.36f,68.8f,1.26f,.28f,4.67f,ash,false);
          foreach(float z in new[]{75.8f,78.03f,80.39f}){
              B("Three inset framed display bays reduce the blank side wall",under,103.45f,8.21f,z,.27f,2.0f,1.68f,brown,false);
              B("Blue-backed glazed panel behind the series",under,103.61f,8.24f,z,.18f,1.66f,1.38f,stone,false);
              B("Small foot rounds only at base beside display floor",under,103.58f,7.16f,z,.55f,.128f,1.81f,ash,false);
          }
          B("Ceiling connects the west lightwell to the actual high framing",under,101.69f,12.02f,68.59f,4.47f,.41f,5.93f,teal,false);
          B("Main north backing wall captures afternoon cool light",under,116.15f,6.70f,82.59f,27.17f,8.89f,.46f,teal,false);
          B("First stage south retaining wall stays below the Q06 entrance",under,115.88f,3.12f,64.25f,22.95f,1.98f,.61f,brown,false);
          B("High room roof, above both gaze cones",under,116.29f,13.28f,73.77f,26.47f,.51f,17.8f,teal,false);
          B("Sun through high clerestory bathes the working paper",under,116.39f,11.77f,82.80f,25.36f,3.08f,.13f,glazing,false);
          foreach(float x in new[]{104.0f,107.3f,110.7f,114.8f,119.0f,123.3f,127.4f}){
             B("Real shared mullion supports the north stair light",under,x,11.81f,82.45f,.14f,3.08f,.41f,dark,false);
             B("Crossing roof leaves a deep gap between its actual beams",under,x,12.95f,73.65f,.52f,.44f,17.5f,dark,false);
          }
          foreach(float y in new[]{10.26f,11.21f,13.12f})B("North crossbar between two planes",under,116.1f,y,82.42f,25.63f,.16f,.42f,ash,false);
          B("Outer east mineral cheek enclosing the suspended span",under,127.18f,7.38f,73.89f,.42f,9.8f,17.99f,lime,false);
          B("A strip of usable daylight in the same physical room",under,127.14f,12.00f,74.16f,.13f,2.66f,17.93f,glazing,false);
          foreach(float z in new[]{66.1f,69.37f,72.73f,76.1f,79.42f,82.31f})
           B("Continuing outer east post",under,126.89f,7.6f,z,.47f,10.64f,.35f,brown,false);
          foreach(float z in new[]{68.1f,71.45f,74.71f,78.5f,81.82f}){
             B("Deep bay shadow under the suspended galleries",under,116.91f,2.63f,z,21.26f,.067f,.063f,teal,false);
             B("Inset stone cut of the lower floor",under,117.19f,2.65f,z+.038f,21.27f,.025f,.041f,chalk,false);
          }
          B("Top of the lower observation floor stool bay",under,116.77f,3.27f,77.72f,6.46f,1.19f,4.87f,chalk,false);
          B("Mass on second level extends under the original doorway",under,110.10f,3.38f,74.85f,7.06f,.47f,3.65f,brown,false);
          foreach(float x in new[]{106.27f,111.76f,122.39f,125.65f})foreach(float z in new[]{66.30f,77.40f}){
             B("Actual footing from the low floor to the beam benches",under,x,4.82f,z,.37f,4.46f,.43f,teal,false);
             B("Base blocks meet the lower floor",under,x,2.81f,z,.59f,.43f,.65f,dark,false);
          }
          // L2 original geometry stays in place. New cheek/openings give each physical beam bearing a visible load path.
          R(inner,"Inner entry deck").sharedMaterial=stone;R(inner,"Inner far deck").sharedMaterial=ivory;
          R(inner,"Visible below-grade catch basin / do not walk it").sharedMaterial=teal;
          R(inner,"Open roof header keeps the high west window readable").enabled=false;
          foreach(var rr in inner.GetComponentsInChildren<MeshRenderer>(true)){
              if(rr.name=="High opening end columns")rr.sharedMaterial=brown;
              if(rr.name=="True low railing around the floor")rr.sharedMaterial=teal;
              if(rr.name=="Layered window sill"||rr.name=="West window physical transom shows parallax")rr.sharedMaterial=ash;
              if(rr.name=="Thin east cut returns toward the frame")rr.sharedMaterial=lime;
          }
          B("Actual near winding stair has a cap overhead",l2,124,11.45f,67.03f,3.88f,.31f,4.59f,teal,false);
          B("Near dark cap strip gives light a cut",l2,124,11.24f,69.28f,3.95f,.13f,.22f,brown,false);
          B("Far roof same family, seen beyond the gap",l2,124,11.72f,78.40f,4.11f,.35f,7.31f,teal,false);
          B("Internal rafters end on the actual upper bank",l2,124,11.49f,75.26f,3.91f,.29f,.27f,ash,false);
          foreach(float zz in new[]{66.33f,68.29f,75.21f,78.97f,81.15f}){
             foreach(float xx in new[]{122.33f,125.68f}){
                 B("Visible mortised upright beyond the existing low rail",l2,xx,9.98f,zz,.22f,2.72f,.32f,ash,false);
                 B("Offset flattened dark heel of steel hanger",l2,xx,8.78f,zz,.39f,.52f,.44f,dark,false);
             }
          }
          // Structural framing repeats the geometry of the same hinge on both banks; it does not extend the deck.
          foreach(float z in new[]{70.075f,74.935f}){
             B("Bridge receiver bears onto its old upper platform",l2,124,8.13f,z,2.63f,.42f,.39f,ash,false);
             foreach(float x in new[]{122.75f,125.24f}){
                B("Metal shoulder between beam lip and its platform",l2,x,8.32f,z,.17f,.14f,.42f,bronze,false);
                Rod("Visible forged knee under each actual bridge bearing",l2,V(x,8.08f,z),V(x<124?122.29f:125.71f,7.33f,z+(z<72?-.27f:.27f)),.14f,.15f,teal,false);
             }
          }
          foreach(float z in new[]{70.04f,74.96f}){
              var guard=z<72?q.trackGate:q.farGate;
              guard.GetComponent<MeshRenderer>().sharedMaterial=teal;
              B("Actual blocking shoulder carries the moving rail",guard,124,9.49f,z,2.59f,.056f,.19f,bronze,false);
              // Thin, physical coloured indicator on a real blocking rail, not a replacement collision or debug label.
              foreach(float xx in new[]{123.13f,124.87f}) B("Pressed red capped groove",guard,xx,8.96f,z-.079f,.091f,.31f,.021f,oxide,false);
          }
          q.bridge.GetComponent<MeshRenderer>().sharedMaterial=blue;
          var oldMini=R(q.scaleBeam,"Mini blue beam");oldMini.sharedMaterial=blue;
          var beam=q.upperBeam;
          Need(Vector3.Distance(beam.parent.position,V(124,8.4f,72.5f))<.051f,"actual pivot no longer matches route");
          // Use local positions relative to the actual already posed (off-center) timber, and let its original movement own the visuals.
          void MovingFace(string n,Transform host,Vector3 local,Vector3 dim,Material m){
             var g=B(n,host,host.TransformPoint(local),dim,m,false);g.localRotation=Quaternion.identity;
          }
          foreach(float x in new[]{-1.136f,1.136f}) MovingFace("Joint strip on the physical guide, follows the moving beam",beam,V(x,.006f,0),V(.10f,.013f,4.98f),bronze);
          foreach(float z in new[]{-2.38f,2.38f})for(int lane=0;lane<2;lane++){
             float x=lane==0?-.63f:.63f;
             MovingFace("Matched inset on actual bridge deck",beam,V(x,.007f,z),V(.15f,.014f,.15f),oxide);
             MovingFace("Same brass cut on the small tabletop bridge",q.scaleBeam,V(x*.108f,.085f,z*.147f),V(.026f,.007f,.036f),oxide);
          }
          foreach(float z in new[]{-1.68f,-.86f,.0f,.87f,1.70f})
             MovingFace("Deliberately quiet floor seam between plies",beam,V(0,.0075f,z),V(2.14f,.004f,.009f),teal);
          R(q.clamp,"Visible moved jaw").sharedMaterial=oxide;R(q.witness,"Visible clamp witness").sharedMaterial=oxide;
          foreach(var d in new[]{q.witness,q.clamp}){
               float k=d==q.clamp?1f:.29f;
               MovingFace("Brass registration around the release jaw",d,V(.055f*k,.194f*k,-.117f*k),V(.208f*k,.042f*k,.025f*k),bronze);
          }

          // A deep two-sided frame at the red far door. A side view still shows the real Q10 sample; it never closes a route.
          Arch("Far soft-cut mineral inner arch",l2,V(124.24f,10.36f,79.07f),1.29f,.94f,.29f,.33f,lime,true);
          Arch("Thin brass inset under the distant arch",l2,V(124.24f,10.36f,78.90f),1.286f,.94f,.054f,.061f,bronze,false);
          Arch("Second staggered arch lights the far aperture",l2,V(124.22f,10.38f,80.78f),1.32f,.95f,.23f,.34f,brown,true);
          foreach(float xx in new[]{122.78f,125.72f}){
             B("Hewn plaster springs to the bearing around the frame",l2,xx,9.42f,79.07f,.201f,1.93f,.38f,lime,false);
             B("Metal dado meets the solid upright at actual standing height",l2,xx,8.696f,79.04f,.226f,.54f,.42f,teal,false);
          }
          B("Top ash cap over the far retained opening",l2,124.19f,11.51f,80.8f,3.41f,.23f,.39f,brown,false);
          var oldEast=q.GetComponentsInChildren<TextMesh>(true).Single(t=>t.text=="EAST WINDOW");
          oldEast.GetComponent<MeshRenderer>().enabled=false;
          B("Recessed physical east-window plate under the actual red lintel",l2,124.42f,10.95f,80.59f,1.61f,.17f,.09f,teal,false);
          var letters=G("EAST WINDOW printed on the real copper plate, never floating",l2,V(124.42f,10.95f,80.537f));
          var word=letters.gameObject.AddComponent<TextMesh>();word.text="EAST WINDOW";word.alignment=TextAlignment.Center;
          word.anchor=TextAnchor.MiddleCenter;word.fontSize=64;word.characterSize=.033f;word.color=Hex("e6c6a0");
          // The angled window beside the living bank intentionally stays visually clear of the old ray to the table.
          foreach(float z in new[]{75.30f,79.15f}) B("Deep bronze shade frames the correct high look-down aperture",l2,122.27f,10.19f,z,.31f,1.69f,.128f,bronze,false);
          B("Warm highlighted handrail closest to the player's eye",l2,122.29f,9.303f,77.17f,.25f,.080f,3.97f,ash,false);
          foreach(float z in new[]{75.66f,77.78f,78.70f})B("Legible bridge stanchion under the eye line",l2,122.28f,8.67f,z,.184f,.54f,.095f,brown,false);

          // Lower table wing: remove the flat display cheek visually, cut a protected slit that can actually be seen from above.
          R(show,"L1 walkable slab, 12cm seated against Q06 threshold").sharedMaterial=stone;
          R(show,"L1 west wall").sharedMaterial=lime;R(show,"L1 far wall behind the paired frame").sharedMaterial=teal;
          var q8=l.desk.GetComponentsInChildren<MeshRenderer>(true).Where(o=>o.name=="L1 retained wall outside the specified G1S aperture"&&o.bounds.center.y>5f).OrderBy(o=>o.bounds.center.z).ToArray();
          Need(q8.Length==2,"expected current Q08 split panels, never edit door threshold");
          var panel=q8[0];var pb=panel.bounds;float y0=pb.min.y,y1=pb.max.y,z0=pb.min.z,z1=pb.max.z;
          var gap0=70.05f;var gap1=72.56f;var low=5.13f;var high=6.62f;
          Need(z0<gap0&&z1>gap1&&y0<low&&y1>high,"table display aperture changed");
          panel.enabled=false;
          void PaperWall(string n,float a,float b,float j,float k){
              B(n,l1,pb.center.x,(j+k)/2,(a+b)/2,pb.size.x,k-j,b-a,lime,false);
          }
          PaperWall("Down-view wall above elongated glazing",z0,z1,high,y1);
          PaperWall("Down-view solid plinth retains the existing railing",z0,z1,y0,low);
          PaperWall("Actual drawing glass jamb at daylight edge",z0,gap0,low,high);
          PaperWall("Actual drawing glass jamb at stage door edge",gap1,z1,low,high);
          B("Transparent face covers the retained table wall collider",l1,pb.center.x+.063f,(low+high)/2,(gap0+gap1)/2,.025f,high-low,gap1-gap0,glass,false);
          foreach(float z in new[]{gap0-.02f,gap1+.02f})
              B("Deep raking timber ends locate the model table from above",l1,pb.center.x,5.87f,z,.45f,1.57f,.107f,ash,false);
          foreach(float y in new[]{low,high})
              B("Table observation join fits the passage dip",l1,pb.center.x,y,(gap0+gap1)/2,.48f,.102f,gap1-gap0+.12f,bronze,false);
          B("Outer daylight frame comes to ground below the real Q08 route",l1,113.21f,4.07f,71.40f,1.40f,.28f,3.36f,ash,false);
          B("Night panel replaced by high full-width north paper-light",l1,109,7.55f,77.235f,7.1f,1.35f,.15f,glazing,false);
          foreach(float x in new[]{106.12f,107.77f,109.61f,111.38f})
              B("Small gallery physical cuts in the transom",l1,x,7.55f,77.18f,.13f,1.36f,.26f,ash,false);
          B("Bay upper west top separates Q06 sky from the museum",l1,106.22f,7.72f,70.81f,1.82f,.27f,12.0f,brown,false);
          B("Cut gallery overhang shades just one side of the table",l1,108.77f,8.06f,71.32f,7.27f,.36f,2.45f,teal,false);
          B("Lighting slot in side-wall under the lintel",l1,105.67f,6.26f,70.91f,.20f,.145f,6.47f,lumen,false);
          for(int n=0;n<4;n++)
             B("Vertical reveal from original lower work light",l1,105.64f,5.78f,67.34f+n*2.36f,.28f,2.91f,.18f,ash,false);
          var table=q.scaleBeam.parent;
          R(table,"Solid table top").sharedMaterial=ash;R(table,"Section model lower wall").sharedMaterial=ivory;
          foreach(var p in table.GetComponentsInChildren<MeshRenderer>(true).Where(x=>x.name=="Tab leg"))p.sharedMaterial=dark;
          foreach(float z in new[]{70.79f,72.33f})B("Table bevel of the very model controlling the tall bridge",l1,110.85f,5.18f,z,2.33f,.047f,.065f,brown,false);
          foreach(float z in new[]{71.29f,71.93f})B("Small model deck bearing repeats the full-scale double shoulder",l1,110.85f,5.415f,z,1.46f,.028f,.087f,bronze,false);
          Arch("Tiny material model echoes tall alder arch",l1,V(111.69f,5.455f,71.85f),.194f,.148f,.056f,.081f,ash,false);
          B("Crate position doubles as visual north on the miniature",l1,111.67f,5.403f,71.85f,.08f,.18f,.27f,oxide,false);
          B("Actual carpet surrounds the display without standing clearance changes",l1,109.42f,4.204f,71.45f,3.49f,.008f,3.59f,teal,false);
          // Small mast in the actual lower space, leaving the two physical observation rays unblocked.
          B("Display task light hangs above the edge of the actual tabletop",l1,111.58f,6.65f,71.88f,1.62f,.105f,.29f,dark,false);
          B("The fitted shade catches both the small and tall timber",l1,111.58f,6.58f,71.88f,1.41f,.047f,.20f,lumen,false);
          var key=G("Raking late-morning warm light enters the near upper bank",r,V(126.63f,12.62f,70.20f));
          key.rotation=Quaternion.LookRotation(V(123.43f,8.56f,76.2f)-key.position);
          var a=key.gameObject.AddComponent<Light>();a.type=LightType.Spot;a.range=21f;a.spotAngle=62;a.innerSpotAngle=31;a.intensity=1.87f;a.color=Hex("f9deb0");
          a.shadows=LightShadows.Soft;a.shadowStrength=.69f;a.shadowBias=.083f;a.cullingMask=~(1<<29);
          var well=G("Daylight resolves the underside and lower model workstation",r,V(111.52f,6.52f,71.79f));
          well.rotation=Quaternion.LookRotation(V(110.62f,4.86f,71.52f)-well.position);
          var b=well.gameObject.AddComponent<Light>();b.type=LightType.Spot;b.range=6.2f;b.spotAngle=69;b.innerSpotAngle=39;b.intensity=1.18f;b.color=Hex("fff1bf");b.cullingMask=~(1<<29);
          var fill=G("Cool lower room still has air in shadow",r,V(116.50f,8.71f,76.96f));
          fill.rotation=Quaternion.LookRotation(V(111.41f,3.74f,68.27f)-fill.position);
          var c=fill.gameObject.AddComponent<Light>();c.type=LightType.Spot;c.range=20;c.spotAngle=72;c.innerSpotAngle=43;c.intensity=.61f;c.color=Hex("c6e0e3");c.cullingMask=~(1<<29);
          var reflected=G("Visible bay light grazes the old paper-room west edges",r,V(102.51f,8.98f,68.92f));
          reflected.rotation=Quaternion.LookRotation(V(110.47f,4.91f,71.52f)-reflected.position);
          var reflectedLight=reflected.gameObject.AddComponent<Light>();reflectedLight.type=LightType.Spot;reflectedLight.range=13.2f;reflectedLight.spotAngle=64;reflectedLight.innerSpotAngle=33;reflectedLight.intensity=.61f;reflectedLight.color=Hex("ffe1ad");reflectedLight.cullingMask=~(1<<29);
          Physics.SyncTransforms();
          Need(old.Select(Sig).SequenceEqual(check),"visual pass altered a serialized collider signal");
          Need(s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Count()==old.Length,"do not add collision in the lower ground or around visual details");
          File.WriteAllText(Path.Combine(f,"p2-north-seal.txt"),$"{old.Length} collision records retain identical states, layers, transforms and world bounds; no extra collider. Original bridge, model and clamp game scripts unmodified. Reworked glazed table sightline retains physical wall barrier. All fixed structures only represent actual visual mass, never a new traversable route.\n");
          EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save the v39 North Gallery candidate");
          AssetDatabase.SaveAssets();EditorApplication.Exit(0);
       }
       catch(Exception e){File.WriteAllText(Path.Combine(f,"prepare-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(79);}
    }
}
