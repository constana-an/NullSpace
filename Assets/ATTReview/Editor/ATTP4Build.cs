using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using Obj=UnityEngine.Object;
using static ATT.Route4;

namespace ATT {
public static class ATTP4Build {
    const string Root="Assets/ATTReview/",ScenePath=Root+"ATT_P4_Chapter.unity";
    static Transform group;
    static ATTP4 c;
    static ATTP3 r;
    static Dictionary<string,Material> palette;
    static Transform Box(string name,Vector3 p,Vector3 size,string mat="Milk",bool solid=false,Transform parent=null){
        var go=mat==null?new GameObject():GameObject.CreatePrimitive(PrimitiveType.Cube);
        var t=go.transform;t.SetParent(parent?parent:group,false);t.name=name;t.localPosition=p;t.localScale=size;
        if(mat==null)go.AddComponent<BoxCollider>();
        else {
            go.GetComponent<Renderer>().sharedMaterial=palette[mat];
            if(!solid)Obj.DestroyImmediate(go.GetComponent<Collider>());
        }
        return t;
    }
    static Transform Group(string name,Vector3 p){
        var t=new GameObject(name).transform;t.SetParent(group,false);t.position=p;return t;
    }
    static void Remove(Transform zone,params string[] names){
        foreach(Transform t in zone.Cast<Transform>().Where(x=>names.Contains(x.name)).ToList())Obj.DestroyImmediate(t.gameObject);
    }
    static void Pad(Vector3 p,float width=3.1f,string mat="Dry"){
        Box("Landing",p-Vector3.up*.152f,P(width,.30f,width),mat,true);
    }
    static void Segment(Vector3 a,Vector3 b,float w,bool edges=true,bool steps=false){
        var d=b-a;float length=d.magnitude;
        var root=Group("Walk",a);root.rotation=Quaternion.LookRotation(d);
        Box("Paving",P(0,-.15f,length*.5f),P(w,.3f,length+.04f),"Chalk",true,root);
        if(steps)for(float q=.25f;q<length;q+=.48f)
            Box("Tread",P(0,.009f,q),P(w-.22f,.026f,.07f),"Dry",false,root);
        for(int i=-1;i<=1;i+=2){
            float x=i*(w/2-.075f);
            Box("Inlay",P(x,.011f,length/2),P(.1f,.028f,length),"Bronze",false,root);
            if(!edges||length<3.4f)continue;
            float len=length-2.97f;
            Box("Parapet",P(x,.41f,length/2),P(.17f,.83f,len),"Milk",true,root);
            Box("Glaze",P(x,.86f,length/2),P(.21f,.09f,len),"Teal",false,root);
            for(float z=1.6f;z<length-1.6f;z+=5)
                Box("Pier",P(x,.49f,z),P(.24f,1,.24f),"Milk",false,root);
        }
    }
    static void Road(params Vector3[] path){
        for(int i=1;i<path.Length;i++){
            var a=path[i-1];var b=path[i];
            Segment(a,b,3.05f,true,Mathf.Abs(a.y-b.y)>.25f);
            if(i+1<path.Length&&Mathf.Abs(Vector3.Dot((b-a).normalized,(path[i+1]-b).normalized))<.8f)Pad(b);
        }
    }
    static void Arch(Vector3 p,float yaw=0,string mat="Red"){
        var frame=Group("Passage",p);frame.rotation=Quaternion.Euler(0,yaw,0);
        foreach(int i in new[]{-1,1}){
            Box("Post",P(1.24f*i,1.26f,0),P(.23f,2.54f,.32f),mat,false,frame);
            Box("Base",P(1.24f*i,.26f,0),P(.34f,.52f,.44f),"Dry",false,frame);
        }
        for(int j=0;j<16;j++){
            float a=Mathf.PI*(j+.5f)/16;
            Box("Stone",P(1.24f*Mathf.Cos(a),2.51f+1.24f*Mathf.Sin(a),0),P(.24f,.26f,.32f),mat,false,frame).localRotation=Quaternion.Euler(0,0,a*Mathf.Rad2Deg);
        }
    }
    static void HomeAndLock(){
        Road(Promenade());Pad(Home,3.9f);
        for(int j=-1;j<=1;j+=2){
            Box("Window",Home+P(j*2,1.17f,.1f),P(.38f,3.5f,3.72f),"Milk",true);
            Box("Shutter",Home+P(j*1.73f,1.44f,-1),P(.09f,1.91f,.94f),"Teal");
        }
        Box("Ceiling",Home+P(0,3.08f,.12f),P(4.6f,.33f,4.29f),"Chalk");
        Box("Line",P(-212,36.6f,150),P(6,.035f,.04f),"Rope");
        Box("Linen",P(-213.33f,35.8f,150),P(1.72f,1.65f,.04f),"Milk");
        Box("Home stop",P(-212,36,157),P(5,2,.3f),"Chalk",true);
        Box("West threshold",P(-205.91f,3.18f,2),P(.58f,.24f,2.51f),"Dry",true);
        Remove(c.cafe.frame,"West door","Lookout");
        Road(P(-188.92f,3.3f,4),P(-128,3.3f,4),P(-128,1.8f,37.1f));
        for(int k=0;k<5;k++)Arch(P(-180+k*10,3.3f,4),90,"Milk");
        var l=c.ship;
        Remove(l.transform,"South parapet","Open sea","P0 | skyline");
        foreach(int i in new[]{-1,1})Box("South rail",P(-128+i*4.83f,2.35f,37),P(6.49f,1.1f,.24f),"Chalk",true);
        l.high.position=Balcony;
        for(int i=0;i<2;i++){
            var t=i==0?Balcony:Wrong;
            Box("Jetty",t+P(0,.1f,14),P(3.34f,.4f,4.52f),"Milk",true);
            Arch(t+P(0,.3f,15.75f),0,i==0?"Red":"Teal");
        }
        c.deadEnd=Box("Blind alley",Wrong+P(0,2,16.27f),P(10,5,.44f),"Dry",true);
        for(int j=-1;j<=1;j+=2)
            Box("Store",Wrong+P(3.98f*j,2,9),P(4,9,16),"Chalk");
        c.switchLamp=Box("Warehouse dial",Dock+P(4.86f,4.84f,.95f),P(.23f,.76f,.25f),"Red");
        Road(P(-80,12.3f,78),P(-80,12.3f,83.22f));
    }
    static void LiftPath(){
        Remove(r.rooms[0],"Sea","Back","Wall","Limewash","Roof","Coping","Light","Sill");
        foreach(Transform tr in r.rooms[0])if(tr.name=="Guide"){
            tr.localPosition=P(tr.localPosition.x,2,6.2f);tr.localScale=P(.1f,9,22.4f);
        }
        Road(P(-80,15.3f,107),P(-68,15.3f,107),P(-44,3.3f,107),P(-40,3.3f,107),P(-40,3.3f,110));
        Road(P(-68,15.3f,107),P(-68,15.3f,99),P(-41.42f,15.3f,99));
        Road(P(-40,3.3f,107),P(-40,3.3f,100.42f));
        Pad(P(-40,3.3f,107));Pad(P(-68,15.3f,107));Pad(P(-80,15.3f,107));
        for(int j=-1;j<=1;j+=2)for(int k=-1;k<=1;k+=2)
            Box("Hoist rail",Lift+P(j*1.63f,7,k*1.63f),P(.24f,17,.24f),"Teal");
        Box("Clock room",Lift+P(0,16,0),P(4.4f,1.4f,4.4f),"Milk");
        c.cabin=Box("Bell lift",Lift-P(0,.15f,0),P(3,.3f,3),"Dry",true).gameObject.AddComponent<ATTLockSurface>();
        c.upperGuard=Box("Top lock",Lift+P(-1.57f,13,0),P(.18f,2,3),"Teal",true);
        c.lowerGuard=Box("Base lock",Lift+P(0,1,1.57f),P(3,2,.18f),"Teal",true);
        Box("Bell cord",Lift+P(1,7,1),P(.045f,16,.045f),"Rope");
        Remove(r.rooms[1],"Wall","End");
        var rail=r.rooms[1].Find("Back rail");rail.localPosition=P(-6.96f,.7f,1.1f);rail.localScale=P(.21f,1.46f,13.8f);
        foreach(Transform t in r.rooms[1])if((t.name=="Shaft"||t.name=="Vault wall")&&t.localPosition.x>0&&t.localPosition.z<8)t.gameObject.SetActive(false);
        foreach(Transform t in r.rooms[1])if(t.name=="Vault wall"&&t.localPosition.x<0){
            t.localPosition=P(-11,2,2.65f);t.localScale=P(.38f,13,18.7f);
        }
        Box("Front wall",Port+P(4.4f,2.9f,-8),P(10.6f,7,.22f),"Dust",true);
        Arch(P(-40,3.3f,107));
        Road(P(-29.12f,6.3f,121),P(0,6.3f,121),P(0,6.3f,122.24f));
        Pad(P(0,6.3f,121));
    }
    static void Church(){
        Remove(r.rooms[2],"West wall","East wall");
        foreach(Transform tr in r.city)if(tr.localPosition.z>28)tr.localPosition+=P(0,0,10);
        r.mirrorWater.localScale=P(67,.012f,53);
        Road(P(0,6.3f,157),P(0,6.3f,164),P(30,6.3f,164),P(30,6.3f,84),P(95,6.3f,84),P(148,24,84),P(179.4f,24,84));
        Road(P(0,6.3f,164),P(-14,6.3f,164));
        for(int i=0;i<5;i++)Arch(P(30,6.3f,147-i*8),0,"Milk");
        Arch(P(164,24,84),90);
        Pad(P(-14,6.3f,164),6);
        Box("Laundry ceiling",P(-14,9.92f,164),P(6,.22f,6),"Milk");
        Box("Rear",P(-14,7.86f,166.91f),P(6,3.4f,.18f),"Chalk",true);
        Box("Wall",P(-16.92f,7.86f,164),P(.19f,3.4f,6),"Chalk",true);
        Box("Sill",P(-14,6.78f,161.12f),P(6,1,.2f),"Chalk",true);
        for(int k=-1;k<=1;k+=2){
            Box("Sheet",P(-14+k*1.75f,8.24f,161.28f),P(2.41f,2.76f,.08f),"Milk");
            Box("Hem",P(-14,8.09f+k*1.06f,161.28f),P(1.12f,1.03f,.08f),"Milk");
        }
        c.shutter=Box("Shutter",P(-14,8.04f,161.49f),P(1.22f,1.24f,.12f),"Teal");
        c.lens=Box("Sight line",P(-14,8.04f,161.15f),P(1.31f,1.2f,.04f),"LockView").GetComponent<Renderer>();
        c.lens.shadowCastingMode=ShadowCastingMode.Off;
        Remove(r.rooms[3],"Houses","Cliffs","Grove","Bell","Towers","Distance","OldTown","Tide");
        Remove(r.rooms[4],"Loop","Courses");
    }
    // Shift only the scenery islands which intersect the new playable districts.
    // Work on Unity mesh copies. The source prefabs and the west approach stay unchanged.
    static void ClearSight(){
        foreach(string id in new[]{"Cliffs","Houses","Bell","Grove"}){
            var filter=r.rooms[4].Find(id).GetComponentInChildren<MeshFilter>();
            var src=filter.sharedMesh;
            var pos=src.vertices;
            var links=Enumerable.Range(0,pos.Length).ToArray();
            int Find(int i){while(links[i]!=i){links[i]=links[links[i]];i=links[i];}return i;}
            void Merge(int i,int j){links[Find(i)]=Find(j);}
            var seam=new Dictionary<Vector3Int,int>();
            for(int i=0;i<pos.Length;i++){
                var key=Vector3Int.RoundToInt(filter.transform.TransformPoint(pos[i])*500);
                if(seam.TryGetValue(key,out int other))Merge(i,other);else seam[key]=i;
            }
            int[] triangles=src.triangles;
            for(int j=0;j<triangles.Length;j+=3){
                Merge(triangles[j],triangles[j+1]);Merge(triangles[j],triangles[j+2]);
            }
            int count=0;
            foreach(var island in Enumerable.Range(0,pos.Length).GroupBy(Find)){
                Bounds b=new Bounds(filter.transform.TransformPoint(pos[island.First()]),Vector3.zero);
                foreach(int i in island)b.Encapsulate(filter.transform.TransformPoint(pos[i]));
                if(b.max.y<.18f||b.max.x< -179||b.min.x>81||b.max.z<31||b.min.z>175)continue;
                var delta=filter.transform.InverseTransformVector(P(0,0,152));
                foreach(int i in island)pos[i]+=delta;
                count++;
            }
            var mesh=Obj.Instantiate(src);mesh.vertices=pos;mesh.RecalculateBounds();
            string path=Root+"P4/Backdrop"+id+".asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(saved){EditorUtility.CopySerialized(mesh,saved);Obj.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);}
            else {saved=mesh;AssetDatabase.CreateAsset(saved,path);}
            filter.sharedMesh=saved;
            Debug.Log("ATT_P4_BACKGROUND "+id+" shifted="+count);
        }
        AssetDatabase.SaveAssets();
    }
    static void Block(float x,float z,float h,float facing){
        var t=Group("White street",P(x,0,z));t.rotation=Quaternion.Euler(0,facing,0);
        Box("Lime",P(0,h*.5f-2,0),P(6.3f,h+4,6.1f),"Chalk",false,t);
        Box("Coping",P(0,h+.1f,0),P(6.59f,.25f,6.35f),"Milk",false,t);
        Box("Chimney",P(1.3f,h+.6f,.5f),P(.6f,1.2f,.55f),"Dry",false,t);
        for(float y=h-1.69f;y>1;y-=3.26f)foreach(int k in new[]{-1,1}){
            Box("Shutters",P(k*1.5f,y,-3.09f),P(1.14f,1.59f,.1f),"Teal",false,t);
            Box("Sill",P(k*1.5f,y-.82f,-3.18f),P(1.46f,.13f,.37f),"Milk",false,t);
        }
    }
    static void Streets(){
        for(int k=0;k<6;k++){
            for(int j=-1;j<=1;j+=2)Block(-80+j*9.5f,61+k*7,13+(k%3)*2.7f,j*90);
            Block(37,92+k*10,11+k%3*2,90);
            Block(22,94+k*10,13+k%2*2,-90);
        }
        for(int j=0;j<4;j++){
            Block(-63+j*6.9f,92,15.5f+j%3*2,180);
            Block(-24+j*6.4f,114,10+j%2*3,180);
        }
        for(int k=0;k<3;k++)Block(-145,k*7+68,8+k*1.7f,90);
        foreach(int sign in new[]{-1,1}){
            Block(-163+sign*6,68,11,sign*90);
            Block(-163+sign*6,76,13,sign*90);
        }
    }
    static void Tower(){
        float look=Quaternion.LookRotation(Axis).eulerAngles.y;
        r.rooms[4].Find("Cliff deck/Balcony").localScale=P(4.7f,.38f,2.2f);
        Segment(Landing,Turn(0),.97f,false);
        for(int i=0;i<Count;i++){
            Vector3 a=Turn(i),b=Turn(i+1);
            var basis=Group("Fixed stairs",a);basis.rotation=Quaternion.LookRotation(b-a);
            float len=(b-a).magnitude;
            Box("Stone",P(0,-.12f,len/2),P(2,.24f,len+.24f),"Milk",true,basis);
            Box("Joint",P(0,.011f,len/2),P(1.8f,.015f,.07f),"Dry",false,basis);
            foreach(int j in new[]{-1,1}){
                if((i<3||i>Count-4||Mathf.Abs(i-Count/2)<3))continue;
                Box("Rail",P(j*.93f,.85f,len/2),P(.12f,.12f,len+.21f),"Teal",true,basis);
                Box("Guard",P(j*.93f,.43f,len/2),P(.08f,.81f,len+.21f),null,true,basis);
                Box("Post",P(j*.93f,.44f,len/2),P(.065f,.87f,.065f),"Bronze",false,basis);
            }
        }
        var mid=Turn(Count/2);
        Segment(mid,Coast(8.1f,23),.97f,false);Segment(Coast(8.1f,23),Coast(10.4f,23),2.35f,false);
        Arch(Coast(9.5f,23),look);
        c.middle=Box("Mid landing",Coast(9.64f,24.31f),P(2.21f,2.64f,.14f),"Teal",true);c.middle.rotation=Quaternion.Euler(0,look,0);
        Arch(Coast(384.62f,-3),look);
        c.returnDoor=Box("Sea landing",Coast(384.76f,-1.68f),P(2.21f,2.64f,.14f),"Teal",true);
        c.returnDoor.rotation=c.middle.rotation;
        Segment(Turn(Count),Coast(8.1f,10),.97f,false);Segment(Coast(8.1f,10),Coast(12,10),2.4f);
        c.flood=Box("Tide lock",Coast(10,11.35f),P(3.15f,2.7f,.26f),"Red",true);c.flood.rotation=c.middle.rotation;
        for(int i=0;i<5;i++){
            float y=10-i*7.8f;
            Segment(Coast(12+i*15,y),Coast(25+i*15,y-7.8f),3.6f,true,true);
            Segment(Coast(25+i*15,y-7.8f),Coast(27+i*15,y-7.8f),3.6f,false);
        }
        foreach(Transform t in r.streetFloor)if(t.name=="Boundary"&&t.localPosition.z<0)t.gameObject.SetActive(false);
        Segment(Coast(87,-29),Coast(92,-29),4.3f,false);
    }
    static T Import<T>(string scene,Scene main) where T:MonoBehaviour{
        var src=EditorSceneManager.OpenScene(Root+scene+".unity",OpenSceneMode.Additive);
        T t=src.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<T>(true)).Single();
        SceneManager.MergeScenes(src,main);
        t.enabled=false;return t;
    }
    [MenuItem("ATT/P4/Generate chapter")]
    public static void Generate(){
        var scene=EditorSceneManager.OpenScene(Root+"ATT_P3_Spaces.unity");
        if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new Exception("Save copy");
        r=Obj.FindFirstObjectByType<ATTP3>();r.enabled=false;
        c=r.gameObject.AddComponent<ATTP4>();c.space=r;
        palette=new Dictionary<string,Material>();
        foreach(string guid in AssetDatabase.FindAssets("t:Material",new[]{Root+"Palette",Root+"P3"})){
            var mat=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));palette[mat.name]=mat;
        }
        group=new GameObject("B07 | chapter routes").transform;
        c.ship=Import<ATTLock>("ATT_P2_Lock",scene);
        var keep=scene.GetRootGameObjects();
        c.cafe=Import<ATTCafe>("ATT_P1_Cafe",scene);
        var a=c.cafe;
        a.frame.SetParent(group,true);a.room.SetParent(group,true);
        var cafeRoot=a.transform.root.gameObject;
        foreach(var o in scene.GetRootGameObjects())if(!keep.Contains(o)&&o!=cafeRoot)Obj.DestroyImmediate(o);
        foreach(var x in a.transform.Cast<Transform>().ToList())Obj.DestroyImmediate(x.gameObject);
        foreach(var cam in Obj.FindObjectsByType<Camera>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(cam!=r.eye)Obj.DestroyImmediate(cam.gameObject);
        foreach(var light in Obj.FindObjectsByType<Light>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(light!=r.sun)Obj.DestroyImmediate(light.gameObject);
        a.eye=c.ship.eye=r.eye;
        var origins=new[]{Pool,Port,Bay,Canal,Vector3.zero};
        for(int i=0;i<5;i++){r.rooms[i].position=origins[i];r.rooms[i].gameObject.SetActive(true);}
        HomeAndLock();LiftPath();Church();Tower();ClearSight();Streets();
        r.eye.transform.SetPositionAndRotation(Home+Vector3.up*1.65f,Quaternion.Euler(12,180,0));
        if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new Exception("Save chapter");
        Debug.Log("ATT_P4_BUILD_SCENE "+scene.rootCount+" roots, "+scene.GetRootGameObjects().Sum(x=>x.GetComponentsInChildren<Transform>(true).Length)+" nodes");
    }
    public static void Verify(){
        Generate();
        EditorSceneManager.OpenScene(ScenePath);
        Obj.FindFirstObjectByType<ATTP4>().Check4();
    }
    public static void Release(){Verify();Build();}
    public static void Build(){
        var r=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},target=BuildTarget.StandaloneOSX,locationPathName="Builds/ATTReview/ATT_P4_Chapter.app"});
        if(r.summary.result!=BuildResult.Succeeded)throw new Exception("Build "+r.summary.result);
        Debug.Log("ATT_P4_BUILD "+r.summary.totalSize);
    }
}
}
