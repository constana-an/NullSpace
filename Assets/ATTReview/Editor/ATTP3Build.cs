using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using NullSpace.Player;
using Obj=UnityEngine.Object;
namespace ATT {
public static class ATTP3Build {
    const string Root="Assets/ATTReview/",Scene=Root+"ATT_P3_Spaces.unity";
    static ATTP3 c;
    static Transform g;
    static Dictionary<string,Material> mats;
    static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
    static Transform Group(string name,Vector3 pos,Transform parent=null) {
        var t=new GameObject(name).transform;t.SetParent(parent?parent:g,false);t.localPosition=pos;return t;
    }
    static Transform B(string id,float x,float y,float z,float w,float h,float d,string mat="",bool solid=false,Transform parent=null){
        var go=mat==""?new GameObject():GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name=id;
        var t=go.transform;t.SetParent(parent?parent:g,false);t.localPosition=P(x,y,z);t.localScale=P(w,h,d);
        if(mat=="")go.AddComponent<BoxCollider>();
        else {
            go.GetComponent<Renderer>().sharedMaterial=mats[mat];
            if(!solid)Obj.DestroyImmediate(go.GetComponent<Collider>());
        }
        return t;
    }
    static Transform Line(string id,Vector3 a,Vector3 b,float w,string mat,Transform parent=null) {
        var mid=(a+b)/2;
        var t=B(id,mid.x,mid.y,mid.z,w,w,(b-a).magnitude,mat,false,parent);
        t.localRotation=Quaternion.LookRotation(b-a,Mathf.Abs((b-a).normalized.y)>.99f?Vector3.forward:Vector3.up);return t;
    }
    static Transform Ring(string name,Vector3 p,float r,float w,string mat,Transform parent=null,float start=0,float arc=360,int n=32,float depth=0) {
        var wheel=Group(name,p,parent);
        for(int i=0;i<n;i++){
            float angle=start+arc*(i+.5f)/n;
            float t=angle*Mathf.Deg2Rad;
            B("Rim",r*Mathf.Cos(t),r*Mathf.Sin(t),0,w,(r+w*.3f)*Mathf.Abs(arc)*Mathf.Deg2Rad/n,depth>0?depth:w,mat,false,wheel).localRotation=Quaternion.Euler(0,0,angle);
        }
        return wheel;
    }
    static void Arch(float x,float y,float z,float r,float height,Transform parent=null,string mat="Milk"){
        Ring("Arch",P(x,y+height,z),r,r*.225f,mat,parent,0,180,17,.66f);
        for(int s=-1;s<=1;s+=2){
            B("Springer",x+s*r,y+height*.5f,z,.24f*r,height,.64f,mat,false,parent);
            B("Capital",x+s*r,y+height,z,.43f*r,.19f,.78f,"Dry",false,parent);
        }
    }
    static void Frame(float x,float y,float z,Transform parent=null){
        for(int i=-1;i<=1;i+=2)B("Red post",x+i*1.24f,y+1.52f,z,.17f,3.04f,.23f,"Red",false,parent);
        B("Red lintel",x,y+3,z,2.67f,.18f,.23f,"Red",false,parent);
        B("Lamp",x,y+2.8f,z-.18f,.56f,.12f,.12f,"Glow",false,parent);
    }
    static void House(Transform parent,float x,float y,float z,float w,int floors,bool lit=false) {
        float h=floors*2.85f;
        B("Limewash",x,y+h/2,z,w,h,4.5f,"Chalk",false,parent);
        B("Coping",x,y+h,z,w+.22f,.25f,4.71f,"Milk",false,parent);
        B("Roof",x+.64f,y+h+.48f,z,.49f,.96f,.49f,"Dry",false,parent);
        for(int j=0;j<floors;j++){
            for(int i=-1;i<=1;i+=2) {
                float u=x+w*i*.227f;
                B("Light",u,y+j*2.85f+1.46f,z-2.29f,.88f,1.46f,.10f,lit?"Glow":"Teal",false,parent);
                B("Sill",u,y+j*2.85f+.69f,z-2.37f,1.21f,.13f,.28f,"Milk",false,parent);
                if(lit)B("Mullion",u,y+j*2.85f+1.46f,z-2.36f,.067f,1.46f,.074f,"Teal",false,parent);
            }
        }
    }
    static void Town(float z){
        for(int i=-6;i<=6;i++)House(g,i*5.48f,-5,z+Mathf.Abs(i)*.72f,5.47f,3+Math.Abs(i*7)%4);
        for(int i=0;i<9;i++)House(g,(i-4)*7,4,z+11+i*.37f,6.98f,2+i%4);
    }
    static void Wheel(float x,float y,float z){
        var w=Ring("Winch",P(x,y,z),.44f,.083f,"Bronze");
        for(int i=0;i<3;i++)B("Spoke",0,0,0,.86f,.043f,.055f,"Bronze",false,w).localRotation=Quaternion.Euler(0,0,60*i);
        B("Hub",x,y,z,.17f,.17f,.22f,"Red");
        B("Post",x,y-.59f,z+.22f,.19f,1.34f,.22f,"Teal");
    }
    static ATTLockSurface Deck(string name,float x,float y,float z,float w,float h,float d,string mat="Dry") {
        var t=B(name,x,y,z,w,h,d,mat,true);
        var surf=t.gameObject.AddComponent<ATTLockSurface>();
        for(int i=0;i<9;i++)B("Joint",0,.502f,-.46f+.115f*i,.98f,.022f,.004f,"Rope",false,t);
        for(int i=-1;i<=1;i+=2)B("Edge",i*.464f,.51f,0,.033f,.023f,1,"Bronze",false,t);
        return surf;
    }
    static void Pools(){
        Town(27);
        B("Sea",0,-3.25f,3,380,.4f,400,"Sea");
        B("Dock",0,-.46f,-2.5f,7,.92f,5,"Milk",true);
        B("Back",0,.68f,-5,7,1.36f,.21f,"Teal",true);
        Wheel(-1.27f,1.23f,-.68f);
        c.channel=Group("Moored skiff",P(-2.9f,0,2.1f));
        B("Keel",0,-.33f,0,1.32f,.42f,3.28f,"Teal",false,c.channel);
        B("Deck",0,-.08f,0,1.38f,.14f,3.51f,"Milk",false,c.channel);
        for(int s=-1;s<=1;s+=2)B("Gunwale",.64f*s,.055f,0,.12f,.19f,3.52f,"Red",false,c.channel);
        c.tether=Line("Mooring",P(-1.32f,.84f,-.6f),P(-2.6f,.11f,.48f),.067f,"Rope");
        for(int j=0;j<3;j++){
            float z=j*6+3;
            c.pools[j]=B("Reservoir "+(j+1),0,0,z,9.95f,1,5.96f,"LockWater");
            for(int s=-1;s<=1;s+=2) {
                B("Side",s*5.36f,.01f,z,.72f,7,5.97f,"Chalk");
                Arch(s*7.1f,2.8f,z,2.37f,3.15f);
                B("Stripe",s*4.91f,3.66f,z,.17f,.51f,.17f,"Teal");
            }
        }
        for(int s=-1;s<=1;s+=2)B("Guide",s*1.26f,2,7,.1f,9,24);
        c.a=Deck("A",0,-.12f,3,2.4f,.24f,6);
        c.b=Deck("B",0,1.38f,9,2.4f,.24f,6);
        c.crate=Deck("Return box",3,1.18f,13,2,.64f,2,"Teal");
        B("C",0,2.87f,16.8f,2.4f,.26f,5.6f,"Milk",true);
        B("Wall",0,4.3f,19.62f,4,2.8f,.3f,"Chalk",true);
        Frame(0,3,18.58f);
        Wheel(1.69f,2.73f,9.85f);
        c.feed=B("Fill",-3,2,5,.52f,4,.51f,"Basin");
        c.flow=B("Return",3.5f,1.45f,6.55f,.48f,4,.4f,"Basin");
        c.abGate=B("Seam",0,2.4f,6,2.45f,6,.08f);
        c.stairGate=B("Start gate",0,1.55f,0,2.44f,4,.095f);
        c.boxGate=B("Box latch",0,2.5f,12,2.47f,5.7f,.11f);
        c.blocker=B("QA roof",0,2.77f,3,2.45f,.22f,5.8f,"Red",true);c.blocker.gameObject.layer=2;
        for(int i=0;i<4;i++){
            B("Gauge",3.63f,1.1f+i*.76f,5.61f,.39f,.065f,.12f,"Bronze");
            B("Valve",3.6f,3.89f,5.34f+i*.29f,.24f,.24f,.34f,"Teal");
        }
        B("Pipe",3.62f,1.23f,5.51f,.25f,5.36f,.29f,"Teal");
        B("Intake",-3,4.01f,5.17f,.89f,.2f,1,"Teal");
        B("Intake extension",-4.45f,4.04f,5.33f,2.69f,.29f,.66f,"Teal");
    }
    static void Dock(){
        B("Chamber floor",0,-3.6f,0,40,1,40,"Slate");
        B("Overhead ocean",0,8.19f,1,26,.41f,26,"LockWater");
        B("Side gallery",-5.64f,-.32f,0,2.8f,.64f,16,"Dry",true);
        B("Winch apron",-1.13f,-.32f,-6.22f,7,.64f,3.55f,"Dry",true);
        B("Wall",0,2.9f,-8,25,7,.22f,"Dust",true);
        B("Corner",2.2f,1.45f,-6,.12f,3,4);
        B("Back rail",-6.96f,.7f,0,.21f,1.46f,16,"Milk",true);
        B("Edge",-1.13f,.64f,-4.48f,7,1.28f,.14f,"Teal",true);
        B("Edge",-4.27f,.64f,.22f,.13f,1.28f,9.55f,"Teal",true);
        B("Side barrier",-5.59f,1.25f,7.51f,3.28f,2.5f,.19f,"Milk",true);
        for(int s=-1;s<=1;s+=2){
            for(int i=0;i<4;i++)Arch(i*6.3f-9.45f,-2,11*s,3.13f,6.4f);
            B("Vault wall",s*11,2,0,.38f,13,24,"Dust");
            for(int j=0;j<6;j++) B("Shaft",s*9.42f,3.6f,j*3.8f-9,.73f,9,.73f,"Chalk");
            var suspended=Group("Ceiling tender",P(s*6.97f,7.94f,2.72f));
            suspended.localRotation=Quaternion.Euler(0,27*s,180);
            B("Hull",0,.08f,0,1.42f,.44f,3.36f,"Teal",false,suspended);
            B("Bench",0,.34f,0,1.6f,.14f,3.6f,"Dry",false,suspended);
            B("Keel",0,.61f,0,.24f,.58f,3.1f,"Rope",false,suspended);
        }
        Wheel(-1.24f,1.22f,-4.83f);
        c.drum=Group("J05 | rotating dock",P(0,3.8f,0));
        Ring("Copper bearing",Vector3.zero,4.16f,.21f,"Bronze",c.drum,0,360,48,.34f);
        for(int i=-1;i<=1;i+=2)B("Lift rail",i*2.68f,0,0,.12f,6.42f,.28f,"Teal",false,c.drum);
        B("Gravity index",0,-3.98f,-.23f,.84f,.37f,.25f,"Red",false,c.drum);
        c.portGate=B("Closed sidemouth",0,1.64f,3.05f,3.25f,3.76f,.13f,"Teal",true);
        c.wrong=Ring("Selector",P(3.95f,3.85f,-.52f),.77f,.1f,"Bronze");
        B("Index",0,.46f,0,.16f,1.11f,.14f,"Red",false,c.wrong);
        c.lowerWater=B("Lift pool",0,-.44f,4,8.34f,.33f,10.66f,"LockWater");
        c.launch=Deck("J05 | tender",0,-.115f,0,2.54f,.23f,3.72f);
        var hull=c.launch.transform;
        B("Keel",0,-.94f,0,.73f,.92f,.9f,"Teal",false,hull);
        B("Bow",0,.91f,.468f,.82f,.84f,.063f,"Red",false,hull);
        B("Bow eye",0,1.58f,.46f,.17f,.65f,.062f,"Bronze",false,hull);
        B("Stern",0,.85f,-.47f,.94f,.69f,.06f,"Teal",false,hull);
        c.dockBridge=B("Entry bridge",-2.76f,-.12f,6,3,.24f,1.98f,"Milk",true);
        c.dockExit=B("Exit bridge",2.71f,2.88f,6,2.93f,.24f,2,"Milk",true);
        B("High gallery",6.42f,2.78f,6,4.62f,.44f,3.36f,"Dry",true);
        var exit=Group("Door",P(7.86f,3,6));exit.localRotation=Quaternion.Euler(0,-90,0);Frame(0,0,0,exit);
        c.boatStop=B("Offside lock",-3.96f,1.47f,6,.1f,4.4f,2.73f);
        c.pierStop=B("Exit lock",1.3f,2.5f,6,.08f,6,2.76f);
        B("Rider guard",-1.48f,3.93f,6,.09f,1.84f,2.9f);
        B("End",8.45f,4.4f,6,.21f,3,3.5f,"Chalk",true);
        for(int i=-1;i<=1;i+=2)B("Railing",2.08f,2.7f,6+1.1f*i,12.49f,6.5f,.13f);
    }
    static void Bay(){
        B("West apron",0,-.41f,-4.02f,12,.82f,8.04f,"Dry",true);
        B("East apron",0,-.41f,24,13,.82f,8,"Milk",true);
        for(int j=-1;j<=1;j+=2){
            B("First rail",j*1.62f,.85f,10,.12f,2.8f,36);
            for(int i=0;i<2;i++){
                float z=i==0?1.43f:18.57f;
                B("Broken bridge",0,-.16f,z,3.24f,.32f,2.94f,"Chalk",true);
                B("Abutment",j*1.48f,-.21f,z,.29f,2.47f,.29f,"Milk");
                B("Light",j*1.48f,1.13f,z,.22f,.27f,.22f,"Glow");
            }
        }
        B("West wall",0,.72f,-7.9f,10,1.6f,.21f,"Teal",true);
        B("East wall",0,1.61f,27,8,3.5f,.26f,"Milk",true);
        Frame(0,0,25.25f);
        c.westStop=B("Gap safety W",0,.99f,2.84f,3.18f,2.41f,.09f);
        c.eastStop=B("Gap safety E",0,.99f,17.16f,3.18f,2.41f,.09f);
        c.bridge=B("Locked bridge",0,-.13f,10,3.21f,.26f,14.28f,"Dry",true);
        c.lamps=Group("Paired rims",Vector3.zero);
        for(int j=-1;j<=1;j+=2){
            B("Bright path",j*1.48f,.017f,10,.085f,.034f,14.26f,"Glow",false,c.lamps);
            for(int i=0;i<6;i++)B("Marker",j*1.48f,.25f,3.5f+2.59f*i,.11f,.51f,.11f,"Bronze",false,c.lamps);
        }
        c.real=Group("Silent town",Vector3.zero);
        House(c.real,-7,0,25,6,3);House(c.real,8,0,26,6,2);
        Arch(-10,-.15f,15,3,2.62f,c.real);Arch(10,-.15f,15,3,2.62f,c.real);
        c.city=Group("Mirror town",Vector3.zero);
        for(int i=-7;i<=7;i++){
            House(c.city,i*5.47f,.03f,31+Math.Abs(i)*.5f,5.42f,3+Math.Abs(i*7)%4,true);
            Arch(i*3.7f,-.47f,27,1.84f,2.5f,c.city);
        }
        for(int j=-1;j<=1;j+=2){
            for(int i=0;i<4;i++){
                float x=j*(9+3*i),z=8+4.76f*i;
                House(c.city,x,.06f,z,5.41f,i+2,true);
                Arch(j*5.36f,-.28f,z,2.45f,2.98f,c.city);
            }
        }
        B("Bell tower",0,10.5f,34,4.6f,21f,4.6f,"Milk",false,c.city);
        B("Bell room",0,21.77f,34,3,2.4f,3,"Glow",false,c.city);
        B("Bell cap",0,23.06f,34,4,.34f,4,"Teal",false,c.city);
        c.under=Obj.Instantiate(c.city,g,false);c.under.name="Virtual shore | reflection";
        c.under.localScale=P(1,-1,1);
        B("Inverted span",0,.024f,10,3.2f,.28f,14.4f,"Milk",false,c.under);
        for(int j=-1;j<=1;j+=2)B("Inverted lamp",j*1.47f,.4f,10,.11f,.13f,14.4f,"Glow",false,c.under);
        foreach(var t in c.under.GetComponentsInChildren<Transform>())t.gameObject.layer=17;
        c.left=Ring("Left arch",P(0,.36f,6.6f),3.25f,.48f,"Chalk",null,90,90,11,.67f);
        c.right=Ring("Right arch",P(0,.36f,6.6f),3.25f,.48f,"Milk",null,0,90,11,.67f);
        c.ring=Ring("Copper alignment",P(0,1.76f,1.88f),1.5f,.09f,"Bronze");
        c.mirrorWater=B("Mirror",0,-.83f,12,380,.012f,380,"Mirror");
        c.lake=c.mirrorWater.GetComponent<Renderer>();
        c.lake.shadowCastingMode=ShadowCastingMode.Off;
        for(int j=-1;j<=1;j+=2)Wheel(j*1.96f,1.14f,-1.36f);
        for(int i=0;i<3;i++)B("Gauge",-.69f+i*.69f,.009f,-.84f,.13f,.02f,.4f,i==1?"Bronze":"Teal");
    }
    static Transform Geo(string id){
        var t=Obj.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Geo/"+id+".fbx"),g,false).transform;
        t.name=id;t.position=t.localPosition;
        foreach(var r in t.GetComponentsInChildren<MeshRenderer>())
            r.sharedMaterials=r.sharedMaterials.Select(m=>mats[m.name]).ToArray();
        return t;
    }
    static void Background(){
        foreach(var name in new[]{"Houses","Cliffs","Grove","Bell","Towers","Distance","OldTown"})Geo(name);
    }
    static void Canal(){
        Background();Geo("Tide").position=P(0,-7.12f,0);
        for(int i=0;i<4;i++){
            Vector3 u=ATTP3.Corner(i),v=ATTP3.Corner(i+1);
            float d=(v-u).magnitude;
            var span=Group("Gradient "+i,u);
            span.localRotation=Quaternion.LookRotation(v-u);
            B("Towpath",0,-.16f,d/2,3.4f,.32f,d+.1f,"Milk",true,span);
            B("Channel",.92f,.036f,d/2,.81f,.072f,d,"LockWater",false,span);
            B("Channel edge",.49f,.063f,d/2,.07f,.12f,d,"Teal",false,span);
            for(int j=-1;j<=1;j+=2){
                B("Parapet",1.59f*j,.34f,d/2,.22f,.67f,d-3.6f,"Chalk",true,span);
                B("Rail",1.59f*j,.72f,d/2,.26f,.09f,d-3.55f,"Bronze",false,span);
            }
            for(int j=0;j<6;j++){
                var vault=Group("Arcade",P(0,-23,(j+.5f)*d/6),span);
                vault.localRotation=Quaternion.Euler(0,90,0);
                Arch(0,0,0,d/12,17.52f,vault);
                B("Masonry",0,22.43f,0,d/6,.38f,3.41f,"Dry",false,vault);
                B("Water arrow",.91f,.098f,(j+.5f)*d/6,.21f,.03f,.63f,"Milk",false,span);
            }
            B("Turn",u.x,u.y-.16f,u.z,3.42f,.32f,3.42f,"Dry",true);
            if(i==0)continue;
            B("Pressure plate",u.x,u.y+.025f,u.z,2.1f,.05f,2.1f,"Bronze");
            c.tabs[i-1]=B("Latch",u.x,u.y+.068f,u.z,1.53f,.052f,1.53f,"Glow");
        }
        B("Start line",0,.087f,0,3.44f,.05f,.27f,"Milk");
        B("Head stop",0,.48f,-1.62f,3.54f,.96f,.15f,"Teal",true);
        c.petal=B("Petal",.92f,.16f,0,.35f,.09f,.54f,"Red");
        var gate=Group("Fourth turn",P(3.9f,-4,0));gate.localRotation=Quaternion.Euler(0,90,0);
        Frame(0,0,0,gate);
        B("Portal stop",3.53f,-2.59f,0,.22f,3,3.44f,"Teal",true);
        c.weight=B("Counterweight",4.3f,-3.4f,-1.49f,.5f,.88f,.47f,"Bronze");
        c.branch=B("Tower connection",4.09f,-2.55f,0,.09f,2.64f,2.28f,"Glow");
    }
    static void Towers(){
        Background();Geo("Loop");Geo("Courses");Geo("DoorB");
        c.sluice=Geo("DoorA");c.sea=Geo("Tide");c.fleet=Geo("Fleet");
        c.skiff=Geo("Boat");c.ropes=Geo("Ropes");c.boatAnchor=P(53.129f,-19.67f,-46.137f);c.skiff.rotation=Quaternion.identity;
        for(int i=0;i<2;i++){
            var p=i==0?ATTP3.Coast(4.48f,36):ATTP3.Coast(383,-3);
            var floor=Group(i==0?"Cliff deck":"Sea deck",p);
            floor.rotation=Quaternion.LookRotation(ATTP3.Coast(i==0?5:-5,0)-ATTP3.Coast(0,0));
            B("Balcony",0,-.19f,0,6,.38f,4,"Dry",true,floor);
            for(int j=-1;j<=1;j+=2)B("Baluster",j*2,.48f,1.7f,.24f,1,.24f,"Milk",false,floor);
            B("Stand",2.54f,.92f,1.22f,.26f,1.84f,.29f,"Teal",false,floor);
            Ring("Fresnel",P(2.54f,2.28f,1.22f),.43f,.14f,"Bronze",floor,0,360,24,.36f);
            c.beams[i]=B("Optical path",0,0,0,1,1,1,i==0?"Glow":"Cool");
            c.beams[i].GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
        }
        for(int i=0;i<3;i++){
            var f=c.floats[i]=Group("Target "+i,Vector3.zero);
            B("Float",0,.39f,0,5,2.5f,5,"Red",false,f);
            B("Mast",0,3,0,1.43f,6,1.43f,"Milk",false,f);
            B("Beacon",0,6,0,2,2,2,i==1?"Glow":"Teal",false,f);
        }
        c.halo=Ring("Intersection",Vector3.zero,9,1.25f,"Glow");c.halo.rotation=Quaternion.Euler(90,0,0);
        var rot=Quaternion.LookRotation(ATTP3.Coast(1,0)-ATTP3.Coast(0,0));
        c.streetFloor=Group("Dry street",ATTP3.Coast(231,-29));c.streetFloor.rotation=rot;
        B("Street",0,-.15f,-.5f,7.9f,.3f,279,"",true,c.streetFloor);
        var ramp=B("Last step",0,-.65f,146.5f,7.9f,.3f,15.12f,"",true,c.streetFloor);
        ramp.localRotation=Quaternion.Euler(Mathf.Atan2(1,15)*Mathf.Rad2Deg,0,0);
        B("Door threshold",0,-1.15f,154.51f,7.9f,.3f,1.06f,"",true,c.streetFloor);
        for(int j=-1;j<=1;j+=2){
            B("Quay",j*3.88f,.47f,7.5f,.12f,4,295,"",true,c.streetFloor);
            B("Boundary",0,.47f,7.5f+147.2f*j,8,4,.14f,"",true,c.streetFloor);
        }
        c.exitSeal=B("Flood barrier",0,0,0,7,6,.31f,"Red",true);
        c.exitSeal.SetPositionAndRotation(ATTP3.Coast(91,-28),rot);
    }
    static Material Mat(string name,string shader){
        string path=Root+"P3/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find(shader));AssetDatabase.CreateAsset(m,path);}
        mats[name]=m;EditorUtility.SetDirty(m);return m;
    }
    [MenuItem("ATT/P3/Generate")]
    public static void Generate(){
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        mats=new Dictionary<string,Material>();
        foreach(string id in AssetDatabase.FindAssets("t:Material",new[]{Root+"Palette"})){
            var mat=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id));mats[mat.name]=mat;
        }
        var root=new GameObject("After the Tide | P3");
        c=root.AddComponent<ATTP3>();g=root.transform;
        c.tuning=AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/_Project/ScriptableObjects/SO_Player_Default.asset");
        Mat("Cool","Universal Render Pipeline/Unlit").SetColor("_BaseColor",new Color(.47f,.95f,1));
        Mat("Glow","Universal Render Pipeline/Unlit").SetColor("_BaseColor",new Color(1,.74f,.31f));
        c.glass=Mat("Mirror","ATT/MirrorBay");c.flatMirror=Mat("Simple","ATT/MirrorBay");
        c.flatMirror.SetFloat("_Simple",1);Mat("Sky","ATT/Dusk");
        c.sky=B("Day to dusk",0,0,0,1500,1500,1500,"Sky").GetComponent<Renderer>();
        c.sky.shadowCastingMode=ShadowCastingMode.Off;
        c.eye=Group("Player eye",Vector3.zero).gameObject.AddComponent<Camera>();c.eye.tag="MainCamera";
        c.eye.nearClipPlane=.045f;c.eye.farClipPlane=2100;c.eye.fieldOfView=66;c.eye.clearFlags=CameraClearFlags.SolidColor;
        c.eye.gameObject.AddComponent<AudioListener>();
        c.horn=root.AddComponent<AudioSource>();c.horn.playOnAwake=false;
        c.sun=Group("Sun",Vector3.zero).gameObject.AddComponent<Light>();
        c.sun.type=LightType.Directional;c.sun.shadows=LightShadows.Soft;
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogStartDistance=110;RenderSettings.fogEndDistance=890;
        Action[] parts={Pools,Dock,Bay,Canal,Towers};
        for(int i=0;i<5;i++){
            g=c.rooms[i]=Group((i+3)+" | "+parts[i].Method.Name,i==3?P(180,24,77):Vector3.zero,root.transform);
            parts[i]();
        }
        c.Preview();
        if(!EditorSceneManager.SaveScene(scene,Scene))throw new Exception("P3 scene");
        AssetDatabase.SaveAssets();
        Debug.Log("ATT_P3_GENERATED "+root.GetComponentsInChildren<Transform>(true).Length);
    }
    const string Cafe=Root+"ATT_P1_Cafe.unity",Lock=Root+"ATT_P2_Lock.unity";
    public static void Verify(){
        Generate();int count=c.GetComponentsInChildren<Transform>(true).Length;
        Generate();if(count!=c.GetComponentsInChildren<Transform>(true).Length)throw new Exception("Generation drift");
        EditorSceneManager.OpenScene(Scene);
        Obj.FindFirstObjectByType<ATTP3>().Check();
        EditorSceneManager.OpenScene(Cafe);Obj.FindFirstObjectByType<ATTCafe>().CheckRoom();
        EditorSceneManager.OpenScene(Cafe);Obj.FindFirstObjectByType<ATTCafe>().CheckApproach();
        EditorSceneManager.OpenScene(Lock);Obj.FindFirstObjectByType<ATTLock>().Check();
        Debug.Log("ATT_P3_REVIEW 7/7");
    }
    public static void Build(){
        var r=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Scene,Cafe,Lock},target=BuildTarget.StandaloneOSX,locationPathName="Builds/ATTReview/ATT_P3_Spaces.app"});
        if(r.summary.result!=BuildResult.Succeeded)throw new Exception(r.summary.result.ToString());
        Debug.Log("ATT_P3_BUILD "+r.summary.totalSize);
    }
}
}
