using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

using UnityEngine.SceneManagement;

public static partial class ModelCityQ05Build
{
    const string Parent="Assets/ModelCityQ05";
    const string Source="Assets/ModelCityP0/ModelCity_P0.unity";
    const string ScenePath=Parent+"/Q05_SectionStudy.unity";
    static readonly string Root=Directory.GetParent(Application.dataPath).FullName;
    static readonly string QA=Path.Combine(Root,"qa");
    static Material chalk,cut,beam,floor,voidWall,iron,glass,edge,brass,red,slate,bright,white;
    static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
    static void Require(bool ok,string reason){if(!ok)throw new Exception("Q05: "+reason);}
    static Material Paint(string n,string s,float smooth=.18f,float metal=0,bool transparent=false){
        var path=Parent+"/"+n+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,path);}
        Require(ColorUtility.TryParseHtmlString("#"+s,out var c),"material colour "+s);
        m.name=n;m.color=c;m.SetFloat("_Glossiness",smooth);m.SetFloat("_Metallic",metal);
        if(transparent){
            m.SetFloat("_Mode",3f); m.SetOverrideTag("RenderType","Transparent");
            m.SetInt("_SrcBlend",(int)BlendMode.One);m.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite",0);m.DisableKeyword("_ALPHATEST_ON");m.DisableKeyword("_ALPHABLEND_ON");m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue=3000;
        }
        EditorUtility.SetDirty(m);return m;
    }
    static GameObject Box(string name,Transform parent,Vector3 pos,Vector3 dimensions,Material m,bool solid=true){
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;
        g.transform.SetParent(parent,false);g.transform.position=pos;g.transform.localScale=dimensions;
        var r=g.GetComponent<Renderer>();r.sharedMaterial=m;
        if(!solid)UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
        if(m==glass)r.shadowCastingMode=ShadowCastingMode.Off;
        return g;
    }
    static Transform Group(string n,Transform parent=null){
        var g=new GameObject(n);if(parent)g.transform.SetParent(parent);return g.transform;
    }
    static GameObject Between(string n,Transform g,Vector3 a,Vector3 b,float width,float depth,Material m,bool solid=true){
        var o=Box(n,g,(a+b)*.5f,P(width,(b-a).magnitude,depth),m,solid);
        o.transform.rotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);
        return o;
    }
    static GameObject Cylinder(string name,Transform parent,Vector3 center,Vector3 dimensions,Material m){
        var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder);g.name=name;g.transform.SetParent(parent);
        g.transform.position=center;g.transform.localScale=dimensions;g.GetComponent<Renderer>().sharedMaterial=m;
        UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());return g;
    }
    static TextMesh Legend(Transform g,string msg,Vector3 at,Vector3 facing,float size,Color color){
       var t=new GameObject(msg.Replace("\n"," · "));t.transform.SetParent(g);t.transform.position=at;
       t.transform.rotation=Quaternion.LookRotation(-facing,Vector3.up);
       var mesh=t.AddComponent<TextMesh>();mesh.text=msg;mesh.characterSize=size;mesh.fontSize=58;mesh.anchor=TextAnchor.MiddleCenter;
       mesh.alignment=TextAlignment.Center;mesh.color=color;return mesh;
    }
    struct ExistingPart {
        public string name; public Vector3 center,scale; public Quaternion rotation; public Mesh render,physical;
    }
    static ExistingPart[] GetOriginals(){
        EditorSceneManager.OpenScene(Source,OpenSceneMode.Single);
        var city=SceneManager.GetActiveScene().GetRootGameObjects().Single(t=>t.name=="L1 1 to 50 Model City");
        var all=city.GetComponentsInChildren<MeshRenderer>(true);
        var src=all.Where(r=>r.name.Contains("_Q05_SectionA_Installed_")||r.name.EndsWith("_Q05_HighExit",StringComparison.Ordinal)).ToArray();
        Require(src.Length==32,"expected 31 original northern stair pieces + far deck, actual "+src.Length);
        var a=src.Select(r=>new ExistingPart{name=r.name,center=r.transform.position,rotation=r.transform.rotation,
               scale=r.transform.lossyScale,render=r.GetComponent<MeshFilter>().sharedMesh,physical=r.GetComponent<MeshCollider>().sharedMesh}).ToArray();
        Require(a.Count(x=>x.name.Contains("_T")&&x.name.Contains("SectionA"))==19,"expected 19 native treads");
        return a;
    }
    static GameObject Copy(ExistingPart s,Transform g,Material paint){
        var o=new GameObject(s.name);o.transform.SetParent(g);o.transform.SetPositionAndRotation(s.center,s.rotation);o.transform.localScale=s.scale;
        o.AddComponent<MeshFilter>().sharedMesh=s.render;o.AddComponent<MeshRenderer>().sharedMaterial=paint;
        o.AddComponent<MeshCollider>().sharedMesh=s.physical;
        return o;
    }
    static ModelCityQ05.Seat Slot(Transform g,ModelCityQ05.Plate p,int side,Bounds pressure){
        return new ModelCityQ05.Seat {plate=p,slot=side,visibleParts=g.GetComponentsInChildren<Renderer>(true),
            physicalParts=g.GetComponentsInChildren<Collider>(true),supportedFeet=pressure};
    }
    static void Rim(Transform g,float x0,float x1,float y,float z0,float z1){
        foreach(float z in new[]{z0,z1}) {
            Box("Exposed cut sheet band",g,P((x0+x1)*.5f,y-.10f,z),P(x1-x0,.178f,.074f),edge,false);
            Box("Actual upper rail",g,P((x0+x1)*.5f,y+.90f,z),P(x1-x0,.088f,.075f),iron,true);
            foreach(float x in new[]{x0+.08f,(x0+x1)*.5f,x1-.08f})
                Box("Physical rail post",g,P(x,y+.434f,z),P(.060f,.883f,.073f),iron,true);
            Box("Clear fitted side below hand rail",g,P((x0+x1)*.5f,y+.422f,z),P(x1-x0-.12f,.74f,.042f),glass,true);
        }
    }
    static Transform[] FitBench(Transform root,bool upper){
        float baseY=upper?3.2f:0f;
        var g=Group(upper?"Upper service pair":"Section selection and paired sockets",root);
        string where=upper?"RETURN SERVICE":"SECTION RACK";
        float z=upper?38.77f:32.04f;
        float x=upper?108.66f:93.51f;
        float deck=baseY+.94f;
        var pair=new Transform[2];
        if(upper){
           Box("Upper wall mounted shallow console, leaves passage clear",g,P(110.39f,deck-.07f,38.70f),P(.75f,.14f,2.11f),cut);
           Box("Under-console case at the outside edge",g,P(110.48f,baseY+.404f,38.70f),P(.50f,.78f,1.79f),iron);
           for(int i=0;i<2;i++){
              var h=Group(i==0?"Upper left reset lug":"Upper right reset lug",g);
              h.position=P(110.15f,deck,38.70f+(i==0?-.58f:.58f));pair[i]=h;
              Box("Service seat in copper",h,h.position+P(0,.027f,0),P(.28f,.053f,.41f),brass,false);
              Legend(h,i==0?"LEFT":"RIGHT",h.position+P(-.145f,-.12f,0),Vector3.left,.035f,Color.white);
           }
           return pair;
        }
        Box(where+" opaque work deck",g,P(x,deck-.075f,z-.14f),P(2.33f,.15f,.88f),cut);
        foreach(float dx in new[]{-.92f,.92f})
          Box("Table foot",g,P(x+dx,baseY+.405f,z-.14f),P(.16f,.81f,.66f),iron);
        for(int i=0;i<2;i++){
            float dx=i==0?.63f:-.63f;
            var h=Group(i==0?"Left socket":"Right socket",g);h.position=P(x+dx,deck,z+.15f);pair[i]=h;
            Box("Copper socket lip",h,h.position+P(0,.025f,0),P(.47f,.05f,.24f),brass,false);
            Box("Notch which takes a slice",h,h.position+P(0,.055f,0),P(.32f,.03f,.081f),iron,false);
            Legend(h,i==0?"LEFT":"RIGHT",h.position+P(0,-.13f,.298f),Vector3.forward,.048f,new Color(.93f,.85f,.73f));
        }
        return pair;
    }
    static Transform Rack(Transform parent,out Renderer[] chips)
    {
        var g=Group("Three dissimilar sample cross sections",parent);
        chips=new Renderer[3];
        var x0=94.47f; float top=.94f,z=31.91f;
        // Each small model forms a different silhouette rather than relying on a tint alone.
        for(int k=0;k<3;k++){
          float x=x0-k*.93f;
          var block=Group("Candidate slide "+k,g);
          if(k==0){
             for(int i=0;i<4;i++)Box("readable sample step",block,P(x-.24f+i*.115f,top+.145f+i*.070f,z),P(.116f,.062f,.28f),edge,false);
             Between("sample stair cut edge",block,P(x-.31f,top+.10f,z-.16f),P(x+.21f,top+.36f,z-.16f),.040f,.047f,brass,false);
          }else if(k==1){
             Box("flat sample spanning piece",block,P(x-.06f,top+.22f,z),P(.58f,.060f,.31f),edge,false);
             foreach(float dx in new[]{-.245f,.125f})Box("integral bench foot",block,P(x+dx,top+.11f,z),P(.045f,.24f,.22f),iron,false);
          }else{
             Box("tall guarded discontinuity",block,P(x-.10f,top+.25f,z),P(.081f,.41f,.38f),edge,false);
             Box("offset neighboring zone",block,P(x+.11f,top+.337f,z),P(.29f,.06f,.33f),edge,false);
          }
          Box("semitransparent outline held upright",block,P(x-.06f,top+.29f,z-.19f),P(.58f,.43f,.034f),glass,false);
          var chip=Box("sample pressure plate indicator "+k,g,P(x-.06f,top+.014f,z+.035f),P(.62f,.028f,.36f),slate,false);chips[k]=chip.GetComponent<Renderer>();
          Box("Sample cut list plate",block,P(x-.06f,top+.065f,z+.225f),P(.426f,.103f,.038f),iron,false);
          Legend(block,k==0?"1  /  A":k==1?"2  /  B":"3  /  C",P(x-.06f,top+.066f,z+.245f),Vector3.forward,.036f,Color.white);
        }
        return g;
    }
    static ModelCityQ05 BuildScene(){
        var originals=GetOriginals();
        var sc=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        chalk=Paint("Mat_ChalkPaper","c1b6a1",.14f);
        cut=Paint("Mat_ExposedVeneer","9f7b59",.21f);
        beam=Paint("Mat_LocalCoolClay","586c73",.16f);
        floor=Paint("Mat_FrostedPaving","899596",.24f);
        voidWall=Paint("Mat_CanyonInterior","343e46",.10f);
        iron=Paint("Mat_BurnishedIron","414d51",.31f,.12f);
        glass=Paint("Mat_AcrylicInSection","9fb7c23c",.16f,0,true);
        edge=Paint("Mat_AcrylicVisibleCuts","86a2a4",.15f);
        brass=Paint("Mat_UnpolishedHardware","a57d51",.30f,.20f);
        red=Paint("Mat_OnlyExitOxide","a14438",.20f);
        slate=Paint("Mat_WorkshopPad","546c70",.21f);
        bright=Paint("Mat_SelectedStudy","779687",.17f);
        white=Paint("Mat_PaintedJoint","c4c1aa",.19f);

        var art=Group("Q05 S14 / independent section room");
        var west=Group("Near bank physically ends before the rack",art);
        Box("Near bank; actual P0Q stair toe line",west,P(93.085f,-.16f,34.35f),P(5.11f,.32f,6.30f),floor); // east x95.640
        Box("Cut panel on the near bank",west,P(95.575f,-.602f,34.35f),P(.076f,.72f,6.24f),cut);
        Box("Dark layers below the physical laminate",west,P(95.583f,-.94f,34.35f),P(.095f,.093f,6.22f),iron);
        for(int i=0;i<6;i++){
          var zz=32.14f+i*.74f;Box("Fitted paper-grid joint",west,P(92.85f,.003f,zz),P(4.54f,.005f,.018f),beam,false);
        }
        var frame=Group("Section apertures and deep north background",art);
        Box("South plaster face at the entrance",frame,P(91.08f,1.54f,31.35f),P(.32f,3.08f,1.66f),chalk);
        Box("Outer border along studio side",frame,P(91.16f,.57f,36.78f),P(.20f,1.15f,1.76f),beam);
        Box("Section-view shoulder, leaves door visible",frame,P(95.40f,1.56f,32.26f),P(.25f,3.10f,.33f),chalk);
        Box("Section-view sill away from stair toe",frame,P(95.40f,.20f,33.04f),P(.27f,.37f,1.28f),cut);
        Box("Acrylic sheet beside the cut, never a floor",frame,P(95.52f,2.14f,32.61f),P(.085f,1.70f,.31f),glass);
        Box("Opaque edge of the acrylic at the cut",frame,P(95.52f,2.14f,32.45f),P(.112f,1.81f,.043f),edge);
        Box("Back edge above the recessed void",frame,P(100.60f,-1.45f,38.38f),P(10.65f,1.5f,.38f),voidWall);
        Box("South side dark separator behind the span",frame,P(100.80f,-1.26f,31.05f),P(12.70f,1.49f,.36f),voidWall);
        Box("Recessed paper floor far below the bridge",frame,P(100.53f,-2.34f,35.27f),P(11.20f,.20f,8.70f),voidWall);
        Box("Far tall workshop return",frame,P(110.97f,2.50f,36.13f),P(.28f,8.40f,14.81f),chalk);
        // Make the far landing a building section, not a deck floating against the viewport.
        foreach(float z in new[]{33.43f,37.25f,40.79f}){
           Box("Physical far-deck pier rests on the study subfloor",frame,P(108.89f,.40f,z),P(.66f,5.28f,.78f),beam);
           Box("Ash cut section pier cap",frame,P(108.89f,2.99f,z),P(.93f,.24f,1.10f),cut);
           Box("Concrete footing rises from the same paper floor",frame,P(108.89f,-2.18f,z),P(.92f,.24f,1.02f),voidWall);
        }
        Box("Real far foot tie gives mass to the recessed section",frame,P(109.69f,-1.89f,36.78f),P(2.51f,.29f,8.29f),beam);
        Box("A bank-side cut facing the entering eye",frame,P(106.753f,2.14f,37.73f),P(.31f,1.59f,5.28f),beam);
        Box("Exposed far plate fascia, thin chalk over deep timber",frame,P(106.57f,2.88f,37.73f),P(.07f,.205f,5.31f),cut,false);
        Box("Deep underside casting shadow beneath the north section",frame,P(107.03f,2.77f,37.21f),P(.66f,.23f,8.82f),iron,false);
        Box("Section frame eave at the observer's right",frame,P(95.48f,3.48f,32.19f),P(.32f,.23f,1.53f),cut);
        Box("West vertical cut from lower slab to retained eave",frame,P(95.46f,1.71f,31.54f),P(.276f,3.41f,.38f),chalk);
        Box("Thin sash sets the actual acrylic in its track",frame,P(95.49f,2.24f,32.35f),P(.104f,1.90f,.072f),iron);
        Box("Far continuous back plane instead of unbounded void",frame,P(104.74f,.65f,43.15f),P(12.40f,6.21f,.28f),beam);
        Box("Light grey face set inside the door's real reveal",frame,P(108.76f,4.55f,42.93f),P(2.11f,2.67f,.18f),chalk);
        Box("Low observation slit behind north door proper sill",frame,P(108.76f,3.70f,42.74f),P(1.81f,.18f,.38f),cut,false);
        Box("North shade over the real exit",frame,P(108.99f,6.97f,40.95f),P(4.18f,.24f,2.02f),iron);
        Box("Ply return behind the door, foot corridor open",frame,P(108.70f,5.66f,42.06f),P(4.13f,2.03f,.24f),beam);
        foreach(float z in new[]{32.40f,37.04f,40.76f})
          Box("Far jamb joins whole panel",frame,P(110.77f,3.62f,z),P(.245f,5.51f,.168f),cut);
        var deck=Group("Far raised north deck (copied physical mesh)",art);
        Copy(originals.Single(p=>p.name.EndsWith("_Q05_HighExit",StringComparison.Ordinal)),deck,floor);
        Box("Entire north deck's visible paper edge",deck,P(106.825f,3.00f,36.935f),P(.056f,.21f,9.85f),cut,false);
        Box("Real threshold balcony beyond the red frame",deck,P(108.70f,3.08f,42.02f),P(3.78f,.24f,.50f),cut);
        var door=Group("Q05 north red frame",deck);
        door.position=P(108.76f,3.2f,40.93f);
        foreach(float x in new[]{107.69f,109.82f})
           Box("Oxide door leg",door,P(x,4.492f,40.93f),P(.18f,2.584f,.29f),red);
        Box("North frame top",door,P(108.76f,5.85f,40.93f),P(2.32f,.22f,.32f),red);
        Box("Sneak of light below the north frame trim",door,P(108.76f,5.743f,40.764f),P(2.06f,.032f,.042f),brass,false);
        Box("North frame says not a glowing mid-air passage",door,P(108.76f,3.211f,40.935f),P(2.32f,.022f,.35f),brass,false);
        Legend(door,"NORTH",P(108.78f,5.850f,40.763f),Vector3.back,.082f,Color.white);
        Box("Far edge rail after the playable door line",deck,P(108.67f,3.755f,42.27f),P(3.75f,1.07f,.09f),iron);
        Box("Far west deck railing (outside bridge-to-door sweep)",deck,P(106.84f,3.653f,38.06f),P(.094f,.89f,6.73f),glass);
        var elbow=Group("Original P0Q L receiver at north stair head",art);
        Box("P0Q elbow landing",elbow,P(102.344f,3.093f,34.85f),P(1.435f,.214f,3.490f),floor);
        Box("P0Q outer edge handrail",elbow,P(103.066f,3.708f,35.428f),P(.115f,1.016f,2.35f),iron);
        Box("P0Q north steering edge within the real shape",elbow,P(102.334f,3.715f,36.598f),P(1.43f,1.020f,.115f),iron);
        Box("Tight underside gives the landing depth",elbow,P(102.344f,3.002f,34.85f),P(1.466f,.104f,3.530f),cut,false);

        var a=Group("A left (19 real treads throughout the +3.2 m rise)",art);
        foreach(var s in originals.Where(p=>p.name.Contains("_Q05_SectionA_Installed_")))
          Copy(s,a,s.name.Contains("_T")?edge:iron);
        Between("Layered plank spine visible from the side hole (not extra support)",a,P(95.68f,-.042f,34.62f),P(101.65f,3.002f,34.62f),.165f,.137f,cut,false);
        Between("North side stringer in charcoal",a,P(95.69f,-.044f,36.22f),P(101.66f,2.998f,36.22f),.169f,.139f,beam,false);
        var b=Group("B right (flat bridge spans real daylight gap)",art);
        float xmin=102.90f,xmax=107.10f,zmin=32.63f,zmax=34.65f;
        Box("Flat bridge walkable top is matte, does not disappear in light",b,P((xmin+xmax)*.5f,3.09f,(zmin+zmax)*.5f),P(xmax-xmin,.22f,zmax-zmin),floor);
        Rim(b,xmin,xmax,3.2f,zmin,zmax);
        foreach(float x in new[]{103.04f,106.95f})
           Box("Paint at the real bearing end, not a projected line",b,P(x,3.203f,33.64f),P(.14f,.006f,1.70f),white,false);
        var bWrong=Group("B left (raised lip reads as impossible)",art);
        Box("Misplaced flat slab is visibly too high from the toe",bWrong,P(96.98f,.387f,35.4f),P(2.69f,.73f,1.65f),edge);
        Box("Matching short rail keeps wrong outer edge unwalkable",bWrong,P(98.29f,1.158f,35.4f),P(.095f,.92f,1.65f),iron);
        var aWrong=Group("A right (upper stair terminates in a built end stop)",art);
        for(int i=0;i<3;i++)
           Box("Visible incompatible short upper steps",aWrong,P(103.16f+i*.315f,3.24f+i*.15f,33.64f),P(.318f,.35f,1.79f),edge);
        Box("Solid terminating cap on uphill dead end",aWrong,P(103.94f,4.146f,33.64f),P(.12f,1.13f,1.78f),iron);
        var cL=Group("C left (offset cut has a real vertical guard)",art);
        var cR=Group("C right (wrong ply layers end at the section wall)",art);
        foreach(var s in new[]{(g:cL,x:96.06f,y:0f,z:35.42f),(g:cR,x:103.34f,y:3.2f,z:33.64f)}){
           Box("Wide visible lower sill; wrong deck cannot join",s.g,P(s.x,s.y+.11f,s.z),P(.86f,.22f,1.80f),cut);
           Box("Real transparent wall keeps feet from crossing the mismatched cut",s.g,P(s.x+.325f,s.y+.99f,s.z),P(.138f,1.84f,1.78f),glass);
           foreach(float z in new[]{s.z-.88f,s.z+.88f})Box("Visible bronze upright meets cut",s.g,P(s.x+.324f,s.y+.98f,z),P(.173f,1.93f,.090f),brass);
           Box("Solid header on top of full offset sheet",s.g,P(s.x+.323f,s.y+1.92f,s.z),P(.183f,.086f,1.85f),iron);
        }
        var controlsWest=FitBench(art,false);
        var controlsNorth=FitBench(art,true);
        Rack(art,out var chips);

        var rig=new GameObject("P0 preserved upright controller");
        var cc=rig.AddComponent<CharacterController>();cc.height=1.78f;cc.center=P(0,.89f,0);cc.radius=.27f;cc.stepOffset=.31f;cc.skinWidth=.032f;cc.slopeLimit=50;cc.minMoveDistance=0;
        var eye=Group("P0 original player eye",rig.transform);eye.localPosition=P(0,1.65f,0);
        var cam=eye.gameObject.AddComponent<Camera>();cam.fieldOfView=64;cam.nearClipPlane=.045f;cam.farClipPlane=200;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.60f,.65f,.65f);
        eye.gameObject.tag="MainCamera";eye.gameObject.AddComponent<AudioListener>();
        var key=new GameObject("One white-day exterior key");var light=key.AddComponent<Light>();light.type=LightType.Directional;light.color=new Color(1,.91f,.78f);light.intensity=1.06f;
        light.shadows=LightShadows.Soft;light.shadowBias=.035f;light.shadowNormalBias=.17f;
        key.transform.rotation=Quaternion.Euler(49,-36,0);
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.423f,.477f,.504f);
        RenderSettings.fog=false;
        var run=new GameObject("Only Q05 run state").AddComponent<ModelCityQ05>();run.eyes=cam;run.player=cc;run.sun=light;
        run.handlesWest=controlsWest;run.handlesNorth=controlsNorth;run.samples=chips;run.sampleDefault=slate;run.sampleSelected=bright;run.northDoor=door;
        run.seats=new[]{
           Slot(a,ModelCityQ05.Plate.Stair,0,new Bounds(P(98.66f,1.60f,35.43f),P(6.65f,3.80f,1.88f))),
           Slot(b,ModelCityQ05.Plate.Span,1,new Bounds(P(104.98f,3.26f,33.64f),P(4.65f,.46f,2.30f))),
           Slot(bWrong,ModelCityQ05.Plate.Span,0,new Bounds(P(96.98f,.74f,35.40f),P(3.17f,.44f,1.95f))),
           Slot(aWrong,ModelCityQ05.Plate.Stair,1,new Bounds(P(103.55f,3.49f,33.64f),P(1.60f,.92f,1.96f))),
           Slot(cL,ModelCityQ05.Plate.Offset,0,new Bounds(P(96.04f,.220f,35.42f),P(1.13f,.19f,1.89f))),
           Slot(cR,ModelCityQ05.Plate.Offset,1,new Bounds(P(103.34f,3.42f,33.64f),P(1.13f,.22f,1.89f)))
        };
        foreach(var s in run.seats)s.Apply(false);
        cc.enabled=false;rig.transform.position=ModelCityQ05.West;rig.transform.rotation=Quaternion.Euler(0,70,0);cc.enabled=true;
        EditorSceneManager.MarkSceneDirty(sc);Require(EditorSceneManager.SaveScene(sc,ScenePath),"study scene save");
        AssetDatabase.SaveAssets();return run;
    }
    public static void Pack(){
        try {
            // Separate editor process: allow import and script compilation from scene generation to end first.
            Require(!EditorApplication.isCompiling,"wait for compile");
            Require(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone)=="com.nullspace.modelcity.q05study","standalone identifier from serialized settings must match");
            var target=Path.Combine(Root,"Build");Directory.CreateDirectory(target);
                PlayerSettings.companyName="Null Space Prototypes";PlayerSettings.productName="The Model City Q05 Study";PlayerSettings.bundleVersion="0.21.0";
                if(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone)!="com.nullspace.modelcity.q05study")PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone,"com.nullspace.modelcity.q05study");
                PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=800;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
                PlayerSettings.runInBackground=true;PlayerSettings.usePlayerLog=true;QualitySettings.antiAliasing=4;
                var opts=new BuildPlayerOptions{scenes=new[]{ScenePath},target=BuildTarget.StandaloneOSX,options=BuildOptions.None,
                    locationPathName=Path.Combine(target,"The Model City Q05 Study.app")};
                var report=BuildPipeline.BuildPlayer(opts);
                Require(report.summary.result==BuildResult.Succeeded,"finished standalone build");
                AssetDatabase.ExportPackage(new[]{Parent},Path.Combine(target,"ModelCityQ05Study_UnitySource.unitypackage"),ExportPackageOptions.Recurse|ExportPackageOptions.IncludeDependencies);
                Debug.Log("Q05_STUDY_MAC_PASS "+report.summary.totalSize+" bytes.");
            EditorApplication.Exit(0);
        }catch(Exception e){File.AppendAllText(Path.Combine(QA,"pack-error.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(36);}
    }
    public static void Run(){
        try {
            Directory.CreateDirectory(QA);var r=BuildScene();
            Proof(r,QA);
            EditorApplication.Exit(0);
        } catch(Exception e){File.AppendAllText(Path.Combine(QA,"result.txt"),"FAIL: "+e.ToString()+"\n");Debug.LogException(e);EditorApplication.Exit(34);}
    }
}
