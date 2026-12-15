using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using static ATT.Route4;
using Obj=UnityEngine.Object;
namespace ATT {
public static class ATTP9Build {
    const string Root="Assets/ATTReview/",Path=Root+"ATT_P9_Tideglass.unity";
    static Material Mat(string name){
        var m=AssetDatabase.LoadAssetAtPath<Material>(Root+(name=="Glow"||name=="Cool"?"P3/":"Palette/")+name+".mat");
        if(!m)throw new Exception(name);return m;
    }
    static Transform G(Transform parent,string name,Vector3 pos){
        var g=new GameObject(name).transform;g.SetParent(parent,false);g.localPosition=pos;return g;
    }
    static Transform Box(Transform parent,string name,Vector3 pos,Vector3 size,string mat,bool solid=false){
        var t=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        t.name=name;t.SetParent(parent,false);t.localPosition=pos;t.localScale=size;
        if(!solid)Obj.DestroyImmediate(t.GetComponent<Collider>());
        if(mat!=null)t.GetComponent<Renderer>().sharedMaterial=Mat(mat);
        else t.GetComponent<Renderer>().enabled=false;
        return t;
    }
    static Transform Arc(Transform parent,Vector3 pos,float r,float w,string mat,int count=24,float arc=360){
        var g=G(parent,"Hoop",pos);
        for(int i=0;i<count;i++){
            float d=(i+.5f)*arc/count;
            var q=Quaternion.Euler(0,0,d);
            Box(g,"Rib",q*P(r,0,0),P(w,(r+w*.5f)*Mathf.Deg2Rad*arc/count,w*1.4f),mat).localRotation=q;
        }
        return g;
    }
    static void Gauge(Tideglass n){
        var p=n.plate=G(n.transform,"Port selector",Dock+P(5.35f,4.92f,1.7f));
        Box(p,"Enamel",P(0,0,.08f),P(1.43f,1.43f,.12f),"Teal");
        n.target=G(p,"Outlet",P(0,0,-.03f));
        n.reveal=G(n.target,"Balcony",Vector3.zero);
        n.needle=G(p,"Waterline",Vector3.zero);
        for(int i=-1;i<=1;i+=2){
            Box(p,"Trim",P(.69f*i,0,0),P(.065f,1.42f,.12f),"Bronze");
            Box(p,"Trim",P(0,.68f*i,0),P(1.43f,.066f,.12f),"Bronze");
            Box(n.reveal,"Shutter",P(.30f*i,.04f,-.048f),P(.17f,.44f,.045f),"Chalk");
            Box(p,"Datum",P(.56f*i,0,-.127f),P(.19f,.045f,.07f),"Red");
            for(int j=-4;j<=4;j++)Box(p,"Notch",P(.60f*i,j*.122f,-.083f),P(j%3==0?.11f:.056f,.014f,.023f),"Milk");
        }
        var quad=GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
        quad.SetParent(n.reveal,false);quad.name="Balcony view";
        quad.localPosition=P(0,0,-.094f);quad.localScale=P(.99f,.55f,1);
        Obj.DestroyImmediate(quad.GetComponent<Collider>());
        string path=Root+"P9/Balcony.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!material){
            material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(material,path);
        }
        n.window=quad.GetComponent<Renderer>();n.window.sharedMaterial=material;
        n.window.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        var line=G(n.transform,"The red hem",Balcony+P(.07f,3.97f,13.36f));
        Box(line,"Cord",Vector3.zero,P(6.46f,.029f,.029f),"Rope");
        for(int j=-8;j<=8;j++){
            float z=Mathf.Sin(j*1.4f)*.058f;
            float y=-.74f+.0031f*j*j;
            Box(line,"Fold",P(j*.12f,y,z),P(.123f,1.56f,.085f),j%4==0?"Chalk":"Milk");
            Box(line,"Red selvedge",P(j*.12f,y-.682f,z-.053f),P(.125f,.106f,.035f),"Red");
            if(j%4==0)Box(line,"Peg",P(j*.12f,.02f,z-.062f),P(.042f,.19f,.042f),"Pine");
        }
        Box(n.reveal,"Hem",P(0,-.153f,-.114f),P(.96f,.018f,.026f),"Red");
        Box(n.needle,"Float",P(0,0,-.18f),P(.91f,.026f,.034f),"Cool");
        Box(n.target,"Connected",P(0,0,.073f),P(1,.91f,.027f),"Chalk");
        Box(n.target,"Door",P(0,0,.10f),P(.56f,.85f,.034f),"Red");
        Box(n.target,"Water",P(0,0,.12f),P(.42f,.72f,.024f),"Teal");
    }
    static void Glass(Tideglass n,ATTP3 s){
        string path=Root+"P9/Signal.mat";
        var light=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!light){
            light=new Material(Shader.Find("ATT/Tideglass/Signal"));
            AssetDatabase.CreateAsset(light,path);
        }
        n.brass=Mat("Bronze");n.lit=Mat("Glow");n.dark=Mat("Slate");n.aqua=Mat("Cool");
        n.bell=Arc(s.ring,P(0,-1.18f,0),.301f,.033f,"Bronze",16);
        n.stripes=Enumerable.Range(0,16).Select(i=>n.bell.GetChild(i).GetComponent<Renderer>()).ToArray();
        n.panes=new Transform[2];n.wheels=new Transform[2];
        Box(n.transform,"Brass sight mark",Bay+P(0,.021f,-3.7f),P(.62f,.018f,.085f),"Bronze");
        for(int i=0;i<2;i++){
            int sign=i*2-1;
            var pane=n.panes[i]=G(s.under,"Signal",Vector3.zero);
            pane.position=Tideglass.Mark;
            for(int j=0;j<3;j++){
                float a=(j-1)*47;
                var q=Quaternion.Euler(0,0,a);
                Box(pane,"Petal",q*P(sign*.36f,0,0),P(.52f,.139f,.12f),j==1?"Cool":"Glow").localRotation=q;
            }
            foreach(var t in pane.GetComponentsInChildren<Transform>())t.gameObject.layer=17;
            foreach(var r in pane.GetComponentsInChildren<Renderer>()){
                r.sharedMaterial=light;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var w=n.wheels[i]=Arc(s.ring,P(sign*1.23f,-.82f,0),.22f,.039f,"Bronze",12);
            Box(w,"Index",Vector3.zero,P(.37f,.05f,.05f),"Red");
        }
    }
    static void Loop(Tideglass n,ATTP3 s){
        s.petal.gameObject.SetActive(false);
        foreach(var t in s.rooms[3].GetComponentsInChildren<Transform>(true))
            if(t.name=="Portal stop")t.GetComponent<Renderer>().enabled=false;
        var a=ATTP3.Bend9(4);var b=ATTP3.Bend9(0);
        var path=G(n.transform,"Return current",(a+b)*.5f);
        path.rotation=Quaternion.LookRotation(b-a);
        float d=(a-b).magnitude;
        Box(path,"Ribbon",P(0,-.13f,0),P(.72f,.12f,d+.08f),"Brine");
        foreach(int i in new[]{1,-1})Box(path,"Foam",P(i*.35f,-.056f,0),P(.032f,.018f,d),"Cool");
        var post=G(n.transform,"Split pier",Canal+P(1.41f,0,1.84f));
        Box(post,"Shaft",P(0,-1.49f,0),P(.43f,5.8f,.48f),"Chalk");
        Box(post,"Notch",P(0,1.57f,.072f),P(.43f,.32f,.336f),"Milk");
        Box(post,"Cap",P(0,1.84f,0),P(.63f,.23f,.65f),"Milk");
        foreach(float h in new[]{-2.76f,-2.56f,.84f,1.04f})
            Box(post,"Twin stripes",P(0,h,0),P(.47f,.104f,.52f),"Red");
        Arc(post,P(.24f,.22f,-.14f),.168f,.039f,"Bronze",14).localRotation=Quaternion.Euler(0,45,0);
        n.petals=new Transform[5];
        for(int j=0;j<5;j++){
            var p=n.petals[j]=G(n.transform,"Bougainvillea",ATTP3.Bend9(j));
            for(int i=0;i<5;i++){
                var q=Quaternion.Euler(0,i*72,0);
                Box(p,"Petal",q*P(.13f,0,0),P(.27f,.074f,.17f),"Red").localRotation=q*Quaternion.Euler(0,0,23);
            }
            Box(p,"Pollen",Vector3.zero,P(.15f,.15f,.15f),"Glow");
        }
    }

    static void Flight(Tideglass n,bool sea){
        var a=sea?Coast(381.12f,-3):Coast(10.28f,23);
        var b=sea?Coast(374,-5.4f):Coast(16,25.4f);
        var frame=G(n.passage,sea?"Ebb":"Flood",a);
        frame.rotation=Quaternion.LookRotation(sea?-Axis:Axis);
        var ramp=G(frame,"Continuous collision",Vector3.zero);
        ramp.rotation=Quaternion.LookRotation(b-a);
        float d=(b-a).magnitude,f=Vector3.Distance(a,P(b.x,a.y,b.z)),h=b.y-a.y;
        Box(ramp,"Ramp",P(0,-.135f,d*.5f),P(2.52f,.27f,d+.08f),null,true);
        for(int i=0;i<16;i++){
            float y=h*(i+.5f)/16,z=f*(i+.5f)/16;
            Box(frame,"Tread",P(0,y-.17f,z),P(2.56f,.34f,f/16+.005f),i%2==0?"Chalk":"Milk");
            Box(frame,"Nosing",P(0,y+.005f,z-f/32+.032f),P(2.28f,.014f,.046f),"Bronze");
        }
        float length=sea?3.8f:2.29f;
        Box(frame,"Landing",P(0,h-.18f,f+length*.5f),P(2.6f,.36f,length+.03f),"Milk",true);
        for(int i=-1;i<=1;i+=2){
            float x=i*1.21f;
            Box(ramp,"Rail",P(x,1,d*.5f),P(.12f,.105f,d+.35f),"Teal",true);
            Box(ramp,"Guard",P(x,.53f,d*.5f),P(.094f,1,d+.45f),null,true);
            Box(frame,"Parapet",P(x,h+.47f,f+length*.5f),P(.15f,.96f,length),"Teal",true);
            for(int j=0;j<=16;j+=2)
                Box(frame,"Stanchion",P(x,h*j/16+.47f,f*j/16),P(.073f,1.10f,.073f),"Bronze");
        }
        foreach(float u in new[]{.19f,.77f}){
            var arch=G(frame,"Twin windows",P(0,h*u,f*u));
            Arc(arch,P(0,2.02f,0),1.24f,.19f,"Milk",16,180);
            for(int i=-1;i<=1;i+=2){
                Box(arch,"Pier",P(i*1.24f,1,0),P(.23f,2.08f,.31f),"Milk");
                Box(arch,"Band",P(i*1.24f,1.93f,0),P(.25f,.16f,.34f),"Red");
            }
        }
        Box(frame,"End",P(0,h+1.39f,f+length),P(2.6f,2.8f,.16f),sea?null:"Red",true);
        if(sea){
            n.markers=new Renderer[6];
            for(int j=0;j<6;j++){
                var origin=P((j%3-1)*.316f,h+2.55f-j/3*.258f,f+2.98f);
                Box(frame,"Tile",origin,P(.31f,.253f,.078f),j==1||j==4?"Red":"Teal");
                n.markers[j]=Box(frame,"Beacon",origin-P(0,0,.044f),P(.164f,.149f,.036f),"Bronze").GetComponent<Renderer>();
            }
            foreach(float x in new[]{-.408f,.408f})
                Box(frame,"Marker support",P(x,h+1.91f,f+3.09f),P(.055f,1.56f,.097f),"Bronze");
            var pivot=n.lens=G(frame,"Fresnel",P(0,h+1.37f,f+3.03f));
            Arc(pivot,Vector3.zero,.62f,.112f,"Bronze");
            for(int i=1;i<=5;i++)Arc(pivot,P(0,0,-.047f*i),.59f-.09f*i,.073f,i%2==0?"Cool":"Teal");
            Box(pivot,"Heart",P(0,0,-.25f),P(.24f,.24f,.19f),"Glow");
            Box(pivot,"Plinth",P(0,-1.03f,0),P(.34f,.72f,.24f),"Teal");
        }else {Box(frame,"Handle",P(.62f,h+1.04f,f+length-.19f),P(.074f,.32f,.16f),"Bronze");}
        if(!sea)for(int j=-3;j<=3;j++)
            Box(frame,"Board",P(j*.33f,h+1.33f,f+length-.11f),P(.318f,2.65f,.065f),"Red");
    }
    [MenuItem("ATT/P9/Generate Tideglass")]
    public static void Generate(){
        var scene=EditorSceneManager.OpenScene(Root+"ATT_P8_Harbour.unity");
        if(!EditorSceneManager.SaveScene(scene,Path))throw new Exception(Path);
        var c=Obj.FindFirstObjectByType<Harbour>().stage.coast.west.chapter;
        var n=c.nine=new GameObject("Tideglass").AddComponent<Tideglass>();
        var ui=Obj.FindFirstObjectByType<Harbour>().stage.coast.west;
        ui.face=AssetDatabase.LoadAssetAtPath<Font>(Root+"P9/TideglassSC-Regular.ttf");
        if(!ui.face)throw new Exception("P9 font missing");
        c.switchLamp.gameObject.SetActive(false);c.middle.gameObject.SetActive(false);
        Gauge(n);Glass(n,c.space);Loop(n,c.space);
        for(int i=-1;i<=1;i+=2){
            Box(n.plate,"Enamel inlay",P(.515f*i,0,-.017f),P(.014f,1.24f,.019f),"Bronze");
            for(int j=-1;j<=1;j+=2)Arc(n.plate,P(i*.635f,j*.616f,-.059f),.025f,.012f,"Bronze",8);
            Box(n.plate,"Foot",P(i*.52f,-1.13f,.03f),P(.08f,.93f,.11f),"Pine");
        }
        n.passage=G(n.transform,"Twin gallery",Vector3.zero);
        Flight(n,false);Flight(n,true);
        foreach(var t in c.space.rooms[4].GetComponentsInChildren<Transform>(true))
            if(t.parent&&t.parent.name=="Sea deck"&&(t.name=="Stand"||t.name=="Fresnel"))t.gameObject.SetActive(false);
        if(!EditorSceneManager.SaveScene(scene,Path))throw new Exception(Path);
    }
    public static void Release(){
        var old=EditorBuildSettings.scenes.Select(x=>x.path).ToArray();
        Generate();EditorSceneManager.OpenScene(Path);
        Obj.FindFirstObjectByType<Harbour>().stage.coast.west.chapter.Check4();
        Debug.Log("ATT_P9_GATES PASS");
        var r=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Path},target=BuildTarget.StandaloneOSX,locationPathName="Builds/ATTReview/ATT_P9_Tideglass.app"});
        if(r.summary.result!=BuildResult.Succeeded||!old.SequenceEqual(EditorBuildSettings.scenes.Select(x=>x.path)))throw new Exception("Build "+r.summary.result);
        Debug.Log("ATT_P9_BUILD "+r.summary.totalSize);
    }
}
}

