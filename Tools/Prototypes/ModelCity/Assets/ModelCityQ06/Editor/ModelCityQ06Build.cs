using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static partial class ModelCityQ06Build
{
    const string Dir="Assets/ModelCityQ06";
    const string Original="Assets/ModelCityP0/ModelCity_P0.unity";
    const string SceneFile=Dir+"/Q06_ArtificialSun.unity";
    static readonly string Root=Directory.GetParent(Application.dataPath).FullName;
    static readonly string QA=Path.Combine(Root,"qa");
    static Material paper,stone,shadow,shadeRim,slate,oxide,nickel,brass,engaged,linen,copper,underlay;
    static void Need(bool yes,string reason){if(!yes)throw new Exception("Q06: "+reason);}
    static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
    static Material M(string n,string value,float gloss=.17f,float metallic=0,string emission=null){
        var path=Dir+"/"+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,path);}
        Need(ColorUtility.TryParseHtmlString("#"+value,out var c),"material "+n);m.color=c;m.name=n;
        m.SetFloat("_Glossiness",gloss);m.SetFloat("_Metallic",metallic);
        if(emission!=null){
            Need(ColorUtility.TryParseHtmlString("#"+emission,out var e),"emission "+n);
            m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",e*.47f);
        }
        EditorUtility.SetDirty(m);return m;
    }
    static Transform G(string name,Transform parent=null){
       var t=new GameObject(name).transform;if(parent)t.SetParent(parent);return t;
    }
    static GameObject Box(string n,Transform g,Vector3 at,Vector3 scale,Material m,bool solid=true) {
       var b=GameObject.CreatePrimitive(PrimitiveType.Cube);b.name=n;b.transform.SetParent(g);b.transform.position=at;b.transform.localScale=scale;
       b.GetComponent<Renderer>().sharedMaterial=m;
       if(!solid)UnityEngine.Object.DestroyImmediate(b.GetComponent<Collider>());
       return b;
    }
    static GameObject Bar(string n,Transform g,Vector3 a,Vector3 b,float width,float depth,Material m,bool solid=false){
       var o=Box(n,g,(a+b)*.5f,P(width,(b-a).magnitude,depth),m,solid);
       o.transform.rotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);return o;
    }
    static GameObject Round(string n,Transform g,Vector3 pos,Vector3 sizes,Material m,Quaternion turn){
       var o=GameObject.CreatePrimitive(PrimitiveType.Cylinder);o.name=n;o.transform.SetParent(g);o.transform.SetPositionAndRotation(pos,turn);o.transform.localScale=sizes;
       o.GetComponent<Renderer>().sharedMaterial=m;UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());return o;
    }
    static TextMesh Text(string n,Transform g,Vector3 pos,Vector3 toward,float size,Color c) {
       var o=G(n,g);o.position=pos;o.rotation=Quaternion.LookRotation(-toward,Vector3.up);
       var t=o.gameObject.AddComponent<TextMesh>();t.text=n;t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;t.characterSize=size;t.fontSize=52;t.color=c;return t;
    }
    struct Piece{public string n;public Mesh v,c;public Vector3 p,s;public Quaternion r;}
    static Piece[] OriginalGeometry(){
       EditorSceneManager.OpenScene(Original,OpenSceneMode.Single);
       var root=SceneManager.GetActiveScene().GetRootGameObjects().Single(t=>t.name=="L1 1 to 50 Model City");
       var rr=root.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.Contains("SM_MC_L1_Q06_")).ToArray();
       Need(rr.Length>=16,"Q06 anchor FBX objects are missing");
       return rr.Select(r=>new Piece{n=r.name,p=r.transform.position,r=r.transform.rotation,s=r.transform.lossyScale,
                  v=r.GetComponent<MeshFilter>().sharedMesh,c=r.GetComponent<MeshCollider>()?.sharedMesh}).ToArray();
    }
    static GameObject UseOriginal(Piece s,Transform g,Material m,bool solid=true) {
       var t=G(s.n,g);t.SetPositionAndRotation(s.p,s.r);t.localScale=s.s;
       t.gameObject.AddComponent<MeshFilter>().sharedMesh=s.v;t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=m;
       if(solid){
          Need(s.c!=null,"expected FBX collision on "+s.n);t.gameObject.AddComponent<MeshCollider>().sharedMesh=s.c;
       }
       return t.gameObject;
    }
    static void Outline(Transform f,string n,float y,Material m,params Vector2[] points){
        var verts=points.Select(v=>P(v.x,y,v.y)).ToArray();
        var surf=new List<int>();for(int i=1;i<verts.Length-1;i++){surf.Add(0);surf.Add(i);surf.Add(i+1);}
        var trial=Vector3.Cross(verts[1]-verts[0],verts[2]-verts[0]).y;
        if(trial<0)for(int i=0;i<surf.Count;i+=3){int swap=surf[i+1];surf[i+1]=surf[i+2];surf[i+2]=swap;}
        var source=Dir+"/"+n+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(source);if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,source);}
        mesh.Clear();mesh.vertices=verts;mesh.triangles=surf.ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
        var t=G(n,f);t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var rr=t.gameObject.AddComponent<MeshRenderer>();rr.sharedMaterial=m;rr.shadowCastingMode=ShadowCastingMode.Off;rr.receiveShadows=false;
    }
    static ModelCityQ06.Registration BuildRegister(Transform parent,bool far,Transform marks) {
       Vector3 baseP=far?P(111.03f,4.72f,60.79f):P(106.69f,4.72f,51.19f);
       Vector3 dock=far?P(109.929f,4.255f,60.12f):P(108.071f,4.255f,51.88f);
       var housing=G(far?"North projector brass shoe":"South projector brass shoe",parent);
       Box("Actuator stone foot mortised into the existing platform",housing,baseP+P(0,-.42f,0),P(.69f,.18f,.47f),paper);
       Box("Axle plate",housing,baseP+P(0,-.14f,0),P(.38f,.62f,.24f),slate,true);
       Round("Outer bearing ring",housing,baseP,P(.34f,.073f,.34f),brass,Quaternion.Euler(90,0,0));
       Round("Inner recessed axle cap",housing,baseP+P(0,0,.08f),P(.22f,.021f,.22f),nickel,Quaternion.Euler(90,0,0));
       var shaft=G("Rotating projector vane (real pivot)",housing);shaft.position=baseP;
       Bar("Actual lift arm, can be read from on foot",shaft,baseP,dock,.134f,.206f,copper);
       var pivotVane=Box("Physical cut mask following the arm",shaft,Vector3.Lerp(baseP,dock,.57f)+P(0,.121f,0),P(.28f,.442f,.537f),slate,false);
       pivotVane.transform.rotation=Quaternion.Euler(0,far?28:-24,far?11:-12);
       var pin=G("Center of actual joint pin",shaft);pin.position=dock;
       Round("Pale pin on the end of the moving projector",pin,dock,P(.117f,.082f,.117f),nickel,Quaternion.identity);
       var shoe=G("Center of mechanical receiver",parent);shoe.position=dock;
       var outerDX=far?.052f:-.052f;
       var insideDX=far?-.055f:.055f;
       foreach(float dz in new[]{-.10f,.10f})Box("Brass receiver's two observable walls",shoe,dock+P(outerDX,-.076f,dz),P(.216f,.124f,.072f),brass);
       Box("Key only seats at the metal floor, not at a light sample",shoe,dock+P(outerDX,-.139f,0),P(.218f,.101f,.246f),ironless(),true);
       Box("Receiver window shines only after both pins seat",marks,dock+P(insideDX,-.014f,0),P(.110f,.029f,.112f),engaged,false);
       return new ModelCityQ06.Registration{shaft=shaft,pin=pin,shoe=shoe,signedLocalAxis=far?Vector3.back:Vector3.forward};
    }
    static Material ironless()=>slate;
    static (Transform reference,Transform spindle,Transform needle,Light glow) Console(Transform art,bool far){
       var n=G(far?"North service dial tied to same projector pair":"Original small artificial sun and three mechanical detents",art);
       var p=far?P(111.60f,4.2f,62.08f):P(112.10f,4.2f,50.22f);
       Box("Close panel body anchored on real floor",n,p+P(0,.410f,0),P(.78f,.82f,1.14f),cutForCabinet());
       Box("Solid chamfered dark case between worktop and floor",n,p+P(-.42f,.441f,0),P(.061f,.78f,1.08f),slate);
       Box("Brass hardware tray surface",n,p+P(-.045f,.885f,0),P(.893f,.128f,1.20f),brass);
       var anchor=G("Standing point for the lamp console",n);anchor.position=p+P(-.30f,.97f,0);
       var wheel=p+P(-.115f,1.001f,.075f);
       Round("Cut-metal dial housing",n,wheel,P(.565f,.057f,.565f),slate,Quaternion.identity);
       Round("Face is solid brushed nickel; notch words read nearby",n,wheel+P(0,.057f,0),P(.474f,.017f,.474f),nickel,Quaternion.identity);
       for(int i=0;i<3;i++){
          float a=(-48+i*48)*Mathf.Deg2Rad;
          var mark=wheel+P(-.205f*Mathf.Cos(a),.081f,.205f*Mathf.Sin(a));
          Box("Cut detent slot number "+i,n,mark,P(.055f,.018f,.045f),i==2?copper:paper,false).transform.rotation=Quaternion.Euler(0,(-48+i*48),0);
       }
       var point=G("Mechanical selector between three detents",n);point.position=wheel+P(0,.079f,0);
       Bar("Selector lever visible and moves",point,point.position,point.position+P(-.213f,.012f,0),.071f,.061f,copper);
       Round("Central bolt turned by dial",point,point.position+P(0,.041f,0),P(.080f,.042f,.080f),slate,Quaternion.identity);
       Box("Engraved detent strip on the cabinet lip",n,p+P(-.481f,.891f,.055f),P(.036f,.127f,1.12f),slate,false);
       Text("H   M   L",n,p+P(-.501f,.894f,.036f),Vector3.left,.031f,new Color(.88f,.88f,.78f));
       var lampBase=p+P(.18f,.96f,-.294f);
       Round("Pedestal for same workshop desk-lamp silhouette",n,lampBase,P(.267f,.042f,.264f),slate,Quaternion.identity);
       Bar("Balanced desk lamp mast",n,lampBase,lampBase+P(0,.396f,0),.039f,.040f,slate);
       var spindle=G("Lamp head rotates with the brass detent",n); spindle.position=lampBase+P(0,.395f,0);
       Bar("Lamp arm",spindle,spindle.position,spindle.position+P(-.29f,.103f,0),.033f,.042f,brass);
       var at=spindle.position+P(-.329f,.093f,0);
       Round("Iconic dark enamel bell",spindle,at,P(.299f,.044f,.299f),slate,Quaternion.identity);
       Round("Stepped cone and copper collar",spindle,at+P(0,.064f,0),P(.212f,.041f,.212f),slate,Quaternion.identity);
       Round("Cream diffuser seen from the side",spindle,at+P(0,-.046f,0),P(.254f,.009f,.254f),linen,Quaternion.identity);
       var light=G("Secondary local indicator spill, never makes collision",spindle);light.position=at+P(0,-.048f,0);
       var glow=light.gameObject.AddComponent<Light>();glow.type=LightType.Point;glow.range=1.52f;glow.intensity=.48f;glow.color=new Color(1,.76f,.51f);glow.shadows=LightShadows.None;
       return (anchor,spindle,point,glow);
    }
    static Material cutForCabinet()=>underlay;
    static Transform MasterHead(Transform art){
       // Draw one large source above the actual mounting block; its motion is visible but never decides collision.
       var root=G("Oversized artificial sun above the east building",art);
       var heel=P(114.29f,7.985f,58.34f);
       Round("Weighted plinth actually stands on the cornice",root,heel,P(1.01f,.105f,1.02f),slate,Quaternion.identity);
       var mast=heel+P(0,1.135f,0);
       Bar("Enamel mast on an actual mounting foot",root,heel,mast,.220f,.214f,slate);
       Round("Exposed copper pivot at the master sun fixture",root,mast,P(.424f,.122f,.424f),copper,Quaternion.Euler(90,0,0));
       var arm=G("The same three detents turn the far silhouette",root);arm.position=mast;
       var shade=arm.position+P(-1.893f,-.061f,-.294f);
       Bar("Master arm",arm,arm.position,shade,.203f,.255f,brass);
       var shadeTilt=Quaternion.Euler(4,0,-11);
       Round("Deep enamel lower rim gives the projected sun physical thickness",arm,shade,P(2.81f,.149f,2.87f),slate,shadeTilt);
       Round("Upper satin collar",arm,shade+P(0,.161f,0),P(2.23f,.138f,2.29f),slate,shadeTilt);
       Round("Warm undersurface; not a second sunlight source",arm,shade+P(-.026f,-.141f,0),P(2.61f,.044f,2.68f),linen,shadeTilt);
       return arm;
    }
    static ModelCityQ06 BuildScene(){
       var old=OriginalGeometry();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
       paper=M("Paper sections","c2b6a2",.13f);stone=M("Matte plaster platforms","959d9b",.19f);
       shadow=M("Felt-dark solid low projection","2d3c4a",.08f);
       shadeRim=M("Legible cooled shadow edge","6c8187",.18f);
       slate=M("Blue enamel and old iron","344954",.20f,.13f);
       oxide=M("Reserved oxide red frame","984537",.20f);
       nickel=M("Scraped satin pin","9c9e99",.30f,.14f);
       brass=M("Aged guide brass","a07a50",.24f,.22f);
       copper=M("Mode-selector patinated copper","805e45",.22f,.26f);
       engaged=M("Seated endpoint opal","e1bd7f",.27f,.15f,"dfaa63");
       linen=M("Lamp's warm frosted diffuser","e2c999",.16f,0,"c59c5f");
       underlay=M("Dark cut binder board","6e6456",.17f);
       var art=G("Q06 S15 independent live daylight plaza");
       var floor=G("Original P0 ramp, two landing decks and red north gate",art);
       foreach(string tag in new[]{"LinkIntoCourt","WPlatform","NPlatform","NorthArch_Jamb-1","NorthArch_Jamb1","NorthArch_Lintel",
                    "NorthArch_Stud0","NorthArch_Stud1","NorthArch_Stud2","PhysicalShoe_52.15","PhysicalShoe_59.85"}){
          UseOriginal(old.Single(x=>x.n.EndsWith("Q06_"+tag,StringComparison.Ordinal)),floor,tag.Contains("Arch_")?
                     (tag.Contains("Stud")?brass:oxide):tag.Contains("Shoe")?brass:stone);
       }
       Box("Near plinth fills down to the lower paper model",floor,P(109.30f,2.03f,49.62f),P(7.66f,4.04f,4.30f),underlay);
       Box("Far plinth thick sections support the north gate",floor,P(109.81f,2.03f,62.18f),P(8.10f,4.04f,4.34f),paper);
       Box("Well base visible below both ends, never a walking shadow",floor,P(109.73f,.69f,56.01f),P(17.16f,.43f,15.91f),paper);
       Box("Paper cut valley scale, away from reachable edges",floor,P(105.50f,1.31f,56.0f),P(.42f,.99f,8.23f),underlay);
       Box("Companion wall returns along the lower projected cuts",floor,P(114.74f,1.95f,55.89f),P(.68f,2.20f,8.63f),underlay);
       foreach(float z in new[]{53.16f,56.08f,59.07f})
          Box("Ink sketch on the paper floor reads as below the gap",floor,P(109.62f,.909f,z),P(6.70f,.006f,.026f),shadeRim,false);
       Box("Far exit extension gives a genuinely walkable step beyond the frame",floor,P(109f,4.07f,64.03f),P(2.80f,.26f,1.85f),stone);
       Box("Solid end closure at rear of the isolate",floor,P(109f,5.62f,64.87f),P(3.0f,2.85f,.33f),slate);
       foreach(float x in new[]{108.05f,109.95f}){
          var a=P(x,4.445f,41.34f);var b=P(x,5.025f,47.85f);
          Bar("True low retaining edge follows the original entrance ramp",floor,a,b,.090f,.093f,slate,true);
       }
       foreach(float x in new[]{106.87f,111.13f}){
          Box("Exposed toe markers on the existing raised south bank",floor,P(x,4.230f,51.74f),P(.30f,.058f,.12f),brass,false);
          Box("North turn clarity below the return canal rail",floor,P(x,4.227f,60.23f),P(.30f,.055f,.12f),brass,false);
       }
       foreach(var w in new[]{(x:106.82f,l:1.78f),(x:111.45f,l:3.24f)}){
          Box("Opaque south edge rail outside both receiver shoes",floor,P(w.x,4.61f,51.86f),P(w.l,.73f,.125f),slate);
          Box("Opaque north edge rail outside the passage",floor,P(w.x,4.61f,60.05f),P(w.l,.73f,.125f),slate);
       }
       var architecture=G("Two offset paper buildings frame the gap",art);
       Box("South west close ply shoulder",architecture,P(106.03f,5.37f,45.70f),P(.55f,3.34f,4.69f),underlay);
       Box("Open central court west shadow tower",architecture,P(104.86f,3.79f,54.13f),P(1.62f,6.09f,4.30f),slate);
       Box("Tower parapet snaps the distant opening",architecture,P(104.85f,6.92f,54.24f),P(1.89f,.22f,4.52f),paper);
       Box("Daylit east building with deep cornice",architecture,P(114.38f,4.27f,56.96f),P(1.74f,7.12f,4.50f),paper);
       Box("A single raked cornice gives shadow",architecture,P(114.15f,7.87f,56.98f),P(2.05f,.22f,4.69f),slate);
       for(int i=0;i<3;i++){
          Box("Deep routed perforation on east model face",architecture,P(113.49f,5.16f,55.44f+i*1.28f),P(.036f,1.53f,.68f),slate,false);
          Box("Recess catches a narrow light edge",architecture,P(113.44f,4.39f,55.44f+i*1.28f),P(.126f,.072f,.76f),brass,false);
       }
       Box("North workshop deep return behind the red frame",architecture,P(106.37f,6.02f,63.52f),P(.43f,3.71f,2.19f),paper);
       Box("The upper opening only borrows a patch of sky",architecture,P(111.96f,6.29f,64.59f),P(2.88f,4.02f,.30f),paper);
       Box("Simple canopy exposes its layered edges",architecture,P(109.94f,7.68f,64.05f),P(6.26f,.21f,1.24f),slate);
       Box("Cladding timber seam beneath real north opening",architecture,P(108.99f,6.79f,61.38f),P(2.39f,.07f,.38f),underlay,false);
       Text("NORTH",architecture,P(109.00f,6.665f,61.127f),Vector3.back,.088f,new Color(.94f,.86f,.67f));

       var high=G("High cast stays on the existing two landings",art);
       var mid=G("Middle broken projection lives on the lower newspaper floor",art);
       var bridge=G("Low cast fixed mesh and independent signed-off physics",art);
       var marks=G("Two matched keys and a light strip under both feet",art);
       Outline(high,"High South Penumbra",4.204f,shadow,new Vector2(108.06f,50.48f),new Vector2(109.36f,50.58f),new Vector2(109.11f,51.75f),new Vector2(108.23f,51.89f));
       Outline(high,"High North Penumbra",4.204f,shadow,new Vector2(110.01f,60.14f),new Vector2(108.85f,60.34f),new Vector2(109.02f,61.52f),new Vector2(110.17f,61.34f));
       Outline(mid,"Lower South Broken Projection",.913f,shadow,new Vector2(107.15f,51.82f),new Vector2(108.42f,51.64f),new Vector2(109.13f,55.12f),new Vector2(107.79f,55.38f));
       Outline(mid,"Lower North Broken Projection",.913f,shadow,new Vector2(110.15f,56.48f),new Vector2(111.38f,56.74f),new Vector2(110.61f,60.21f),new Vector2(109.43f,60.47f));
       var usable=UseOriginal(old.Single(x=>x.n.EndsWith("Q06_ShadowBridge_Installed",StringComparison.Ordinal)),bridge,shadow);
       foreach(float x in new[]{108.19f,109.81f})
         Box("Continuous edge just below the correct dark surface",bridge,P(x,4.178f,56.0f),P(.041f,.058f,8.17f),shadeRim,false);
       foreach(float z in new[]{52.107f,59.894f}){
         Box("Both end shoes visibly mark the same joined plane",marks,P(109f,4.232f,z),P(1.49f,.031f,.107f),engaged,false);
       }
       var near=BuildRegister(art,false,marks);var far=BuildRegister(art,true,marks);
       var left=Console(art,false);var right=Console(art,true);var master=MasterHead(art);

       var rig=G("Old P0 upright controller reused for Q06");
       var cc=rig.gameObject.AddComponent<CharacterController>();cc.height=1.78f;cc.center=P(0,.89f,0);cc.radius=.27f;cc.stepOffset=.31f;cc.skinWidth=.032f;cc.minMoveDistance=0;cc.slopeLimit=50;
       var eye=G("Eyes at real P0 player height",rig);eye.localPosition=P(0,1.65f,0);
       eye.gameObject.tag="MainCamera";var cam=eye.gameObject.AddComponent<Camera>();cam.fieldOfView=64;cam.nearClipPlane=.045f;cam.farClipPlane=220;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.595f,.664f,.687f);eye.gameObject.AddComponent<AudioListener>();
       var key=new GameObject("Muted afternoon paper-stage sun");var light=key.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.06f;light.color=new Color(1f,.88f,.73f);
       light.shadows=LightShadows.Soft;light.shadowBias=.036f;light.shadowNormalBias=.17f;key.transform.rotation=Quaternion.Euler(47,-42,0);
       RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.426f,.473f,.510f);RenderSettings.fog=false;
       var q=new GameObject("One finite-state dial and cross-bank progress").AddComponent<ModelCityQ06>();q.player=cc;q.eyes=cam;q.daylight=light;
       q.console=new[]{left.reference,right.reference};q.lampSpindles=new[]{left.spindle,right.spindle,master};q.needles=new[]{left.needle,right.needle};q.lampGlow=new[]{left.glow,right.glow};
       q.nearRegister=near;q.farRegister=far;q.bridgeSurface=bridge.GetComponentsInChildren<Renderer>(true);
       q.bridgeCollision=new[]{usable.GetComponent<MeshCollider>()};q.engagedMark=marks.GetComponentsInChildren<Renderer>(true);
       q.highCast=high.GetComponentsInChildren<Renderer>(true);q.midCast=mid.GetComponentsInChildren<Renderer>(true);
       foreach(var rr in q.bridgeSurface.Concat(q.midCast).Concat(q.engagedMark))rr.enabled=false;
       q.bridgeCollision[0].enabled=false;
       cc.enabled=false;rig.position=P(109,3.55f,43.45f);cc.enabled=true;
       EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene,SceneFile),"scene saved");
       AssetDatabase.SaveAssets();return q;
    }
    public static void Prepare(){
       Directory.CreateDirectory(QA);
       try {var q=BuildScene();Proof(q,QA);EditorApplication.Exit(0);}
       catch(Exception e){File.AppendAllText(Path.Combine(QA,"result.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(34);}
    }
    public static void Pack(){
       try{
          Need(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone)=="com.nullspace.modelcity.q06study","distinct Mac bundle and save");
          var target=Path.Combine(Root,"Build");Directory.CreateDirectory(target);
          var opts=new BuildPlayerOptions{scenes=new[]{SceneFile},target=BuildTarget.StandaloneOSX,options=BuildOptions.None,
                   locationPathName=Path.Combine(target,"The Model City Q06 Study.app")};
          var result=BuildPipeline.BuildPlayer(opts);Need(result.summary.result==BuildResult.Succeeded,"Mac package");
          AssetDatabase.ExportPackage(new[]{Dir},Path.Combine(target,"ModelCityQ06Study_UnitySource.unitypackage"),ExportPackageOptions.Recurse|ExportPackageOptions.IncludeDependencies);
          Debug.Log("Q06_STUDY_MAC_PASS "+result.summary.totalSize+" bytes.");EditorApplication.Exit(0);
       }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(35);}
    }
}
