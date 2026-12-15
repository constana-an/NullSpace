using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using NullSpace.Player;
using Obj=UnityEngine.Object;

namespace ATT {
public static class ATTLockBuild {
    const string Root="Assets/ATTReview/", Scene=Root+"ATT_P2_Lock.unity";
    static ATTLock c;
    static Transform g;
    static Dictionary<string,Material> palette;
    static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
    static Transform Group(string id,Vector3 p,Transform parent=null) {
        var t=new GameObject(id).transform;t.SetParent(parent?parent:g,false);t.localPosition=p;return t;
    }
    static Transform Box(string id,Vector3 p,Vector3 size,string mat="",bool solid=false,Transform parent=null) {
        var a=mat==""?new GameObject():GameObject.CreatePrimitive(PrimitiveType.Cube);
        a.name=id;
        var t=a.transform;t.SetParent(parent?parent:g,false);t.localPosition=p;t.localScale=size;
        if(mat=="")a.AddComponent<BoxCollider>();
        else {
            a.GetComponent<Renderer>().sharedMaterial=palette[mat];
            if(!solid)Obj.DestroyImmediate(a.GetComponent<Collider>());
        }
        return t;
    }
    static Transform B(string id,float x,float y,float z,float w,float h,float d,string mat="",bool solid=false,Transform parent=null)
        =>Box(id,P(x,y,z),P(w,h,d),mat,solid,parent);
    static Transform Beam(string name,Vector3 a,Vector3 b,float r,string mat,Transform parent=null) {
        var tr=Box(name,(a+b)/2,P(r,r,(a-b).magnitude),mat,false,parent);
        tr.rotation=Quaternion.LookRotation((b-a).normalized,Mathf.Abs((b-a).normalized.y)>.99f?Vector3.forward:Vector3.up);return tr;
    }
    static void Arch(float x,float y,float z,float radius,float thickness,float depth,Transform par=null) {
        for(int i=0;i<19;i++) {
            float a=(i+.5f)*Mathf.PI/19;
            var t=B("Voussoir",x+radius*Mathf.Cos(a),y+radius*Mathf.Sin(a),z,
                thickness*(i==9?1.23f:1),(radius+thickness*.33f)*.165f,depth,i==9?"Dry":"Milk",false,par);
            t.localRotation=Quaternion.Euler(0,0,a*Mathf.Rad2Deg);
        }
    }
    static Transform Wheel(string id,float x,float y,float z,string mat) {
        var t=Group(id,P(x,y,z));
        B("Stem",x,y-.51f,z+.17f,.25f,1.27f,.27f,"Teal");
        B("Axle",0,0,0,.16f,.16f,.35f,"Bronze",false,t);
        for(int i=0;i<20;i++){
            var a=i*Mathf.PI/10;
            B("Rim",.36f*Mathf.Cos(a),.36f*Mathf.Sin(a),0,.078f,.12f,.078f,i==5?"Milk":mat,false,t).localRotation=Quaternion.Euler(0,0,18*i);
        }
        for(int i=0;i<4;i++)B("Spoke",0,0,0,.69f,.04f,.045f,mat,false,t).localRotation=Quaternion.Euler(0,0,45*i);
        B("Handle",0,.36f,-.09f,.09f,.09f,.22f,"Bronze",false,t);
        return t;
    }

    static void Town() {
        // Keep the original lighthouse silhouette, cliffs and white houses outside the playable pool.
        var back=Group("P0 | skyline",Vector3.zero);
        foreach(var id in new[]{"Houses","Cliffs","Towers","Bell","Grove","Distance","Loop"}) {
            var src=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Geo/"+id+".fbx");
            var copy=Obj.Instantiate(src,back,false);
            copy.name=id;copy.transform.position=Vector3.zero;
            foreach(var r in copy.GetComponentsInChildren<MeshRenderer>())
                r.sharedMaterials=r.sharedMaterials.Select(m=>palette[m.name]).ToArray();
        }
        B("Open sea",0,-.46f,0,1800,.25f,1800,"Sea");
        for(int s=-1;s<=1;s+=2)for(int j=0;j<7;j++){
            float x=s*(12+j%3*2),z=j*5-4,h=5+(j*7+(s+1))%5;
            B("Terrace",x,h*.5f-.4f,z,6,h+1,4.91f,"Chalk");
            B("Coping",x,h+.2f,z,6.2f,.26f,5.12f,"Milk");
            for(int k=0;k<3;k++){
                B("Shutter",x-3.04f*s,h-1.5f,z-1.46f+1.46f*k,.1f,1.55f,.83f,"Teal");
                B("Sill",x-3.1f*s,h-2.32f,z-1.46f+1.46f*k,.32f,.1f,1.06f,"Dry");
            }
            if(j%2==0)B("Flue",x,h+.86f,z,.62f,1.42f,.62f,"Milk");
        }
    }
    static void Pool() {
        B("Lock floor",0,-.23f,0,8,.4f,12,"Dry",true);
        c.water=B("8 × 12 | local water",0,1.47f,0,8,.06f,12,"LockWater");
        B("Quay",0,.70f,-8.5f,16,2.2f,5,"Dry",true);
        B("Quay coping",0,1.74f,-6.22f,16,.13f,.43f,"Milk");
        for(int j=0;j<13;j++)B("Joint",j*1.2f-7.2f,1.801f,-8.5f,.015f,.004f,5,"Dust");
        B("South parapet",0,2.34f,-11,16,1.1f,.32f,"Chalk",true);
        for(int s=-1;s<=1;s+=2)B("End wall",7.93f*s,2.9f,-8.5f,.25f,2.6f,5,"Milk",true);
        B("West quay",-5.95f,1.14f,0,3.9f,4.32f,12,"Chalk",true);
        B("Warehouse base",6,1.14f,1,4,4.32f,10,"Dry",true);
        B("East gate",6,1.14f,-5,4,4.32f,2,"Chalk",true);
        B("Ladder gap",5.65f,3.87f,-5.94f,4.67f,1.12f,.11f);
        B("Quay rail west",-5.96f,2.25f,-6.12f,4.1f,.94f,.18f,"Teal",true);
        B("Pool fence",-.70f,2.83f,-6,3.04f,2.15f,.09f);
        B("Channel fence",3.64f,2.85f,-6,1.02f,2.1f,.09f);
        B("Channel fence",1.14f,2.85f,-6,.92f,2.1f,.09f);
        c.stairStop=B("Flood lock",-3.08f,2.8f,-6,1.86f,2.2f,.12f,"Teal",true);
        c.entryStop=B("Pontoon chain",2.34f,2.32f,-6,1.58f,1.05f,.09f);
        c.entryBar=B("Chain",2.34f,2.71f,-6,1.58f,.044f,.06f,"Rope");
        for(int j=0;j<10;j++) {
            float h=1.8f-.177f*(j+1);
            B("Low tide stair",-3.1f,h-.12f,-5.76f+j*.48f,1.8f,.24f,.485f,j%2==0?"Milk":"Dry",true);
        }
        B("Dry path",-3.10f,-.06f,.4f,1.8f,.18f,3.2f,"Dry",true);
        B("Apron",-1.47f,-.06f,4,5.06f,.18f,4,"Dry",true);
        B("Stair rail",-2.19f,1.4f,-2,.09f,3.2f,8);
        B("Apron rail",-.56f,.84f,2,3.24f,1.7f,.08f);
        B("North divider",1.04f,1.44f,4,.12f,3.1f,4);
        Beam("Handrail",P(-2.18f,2.66f,-6),P(-2.18f,.9f,-1.2f),.07f,"Teal");
        B("Rail",-2.18f,.9f,.4f,.06f,.06f,3.2f,"Teal");
        for(int i=0;i<=5;i++)B("Baluster",-2.18f,1.25f-i*.17f,-5.9f+i*.94f,.072f,2.82f-i*.35f,.072f,"Teal");
        B("Sluice frame",-1,2.04f,-5.82f,2.06f,.23f,.33f,"Teal");
        c.dial=Wheel("G | selector",-1.04f,2.94f,-6.34f,"Bronze");
        c.winch=Wheel("Haul",1.06f,2.94f,-6.34f,"Red");
        c.sluice=B("G | gate",-1,1.06f,-5.81f,1.85f,2.04f,.13f,"Teal");
        c.pipe=Beam("Diversion",P(-1,2.94f,-6.4f),P(-1,3.17f,-6.4f),.075f,"Red");
        for(int i=-1;i<=1;i+=2) {
            var color=i<0?"Teal":"Bronze";
            B(i<0?"L | well":"H | cistern",-1+i*.63f,3.08f,-6.21f,.26f,.46f,.14f,color);
            Beam("Pipe",P(-1+i*.63f,3.08f,-6.14f),P(-1+i*.63f,1.97f,-6.14f),.105f,color);
        }
        B("Tide gauge",-.04f,1.97f,-5.55f,.21f,4.3f,.15f,"Teal");
        for(int k=0;k<16;k++)B("Gauge tick",-.04f,.3f+.2f*k,-5.65f,.15f,.023f,.04f,"Milk");
        for(int k=0;k<3;k++)B("Stop",-.04f,.3f+1.5f*k,-5.65f,.35f,.055f,.04f,"Bronze");
        c.floatMark=B("Pointer",-.04f,1.8f,-5.71f,.37f,.092f,.08f,"Red");
        c.headStream=B("H | spill",-.33f,1.67f,-5.74f,.32f,3.2f,.11f,"Basin");
        c.drain=B("L | eddy",-.92f,1.52f,-5.42f,.78f,.025f,.5f,"Basin");
    }
    static void Vault() {
        B("Vault floor",-1,-.11f,10,4.3f,.28f,8,"Milk",true);
        for(int s=-1;s<=1;s+=2) {
            B("Arch pier",-1+s*1.73f,1.67f,6.37f,1.25f,3.34f,.74f,"Chalk",true);
            B("Salt wall",-1+s*2.08f,1.62f,10,.2f,3.3f,8,"Dust",true);
            B("Rear wall",-1+s*1.45f,1.6f,14,1.4f,3.2f,.27f,"Chalk",true);
        }
        B("Arch lintel",-1,2.92f,6.37f,2.29f,1.04f,.74f,"Milk",true);
        Arch(-1,1.23f,5.96f,1.38f,.42f,.19f);
        B("Salt ceiling",-1,3.42f,9.9f,4.6f,.27f,7.8f,"Dry",true);
        B("Attic",-1,4.55f,9.1f,4.19f,2.1f,6.2f,"Chalk");
        B("Coping",-1,5.63f,9.1f,4.45f,.23f,6.4f,"Milk");
        for(int j=-1;j<=1;j++)B("Shutters",-1+j*1.34f,4.55f,5.97f,.75f,1.42f,.09f,"Teal");
        c.cleat=B("Release pin",-1.95f,.57f,7.72f,.31f,1.08f,.32f,"Teal",true);
        B("Bollard",-1.95f,1.14f,7.72f,.55f,.11f,.48f,"Bronze");
        c.rope=B("Short line",0,0,0,.046f,.046f,1,"Rope");
        c.coil=Group("Loose coil",P(-1.95f,.6f,7.72f));
        for(int i=0;i<5;i++)B("Turn",0,.095f*i,0,.43f,.061f,.42f,"Rope",false,c.coil);
        B("Table",.27f,.44f,10.75f,1.04f,.88f,2.4f,"Teal",true);
        for(int j=0;j<3;j++){
            B("Dish",.23f,.902f,10+j*.74f,.46f,.04f,.46f,"Milk");
            if(j!=1)B("Cup",.23f,1.023f,10+j*.74f,.18f,.21f,.18f,"Dry");
        }
        c.bolt=B("S1 | bolt",-1,1.24f,13.73f,.78f,.11f,.09f,"Bronze");
        c.door=B("Garden door",-1,1.41f,14,1.57f,2.88f,.24f,"Teal",true);
        B("Garden",-1,-.13f,16.1f,4.2f,.32f,4.5f,"Dry",true);
        for(int i=-1;i<=1;i+=2)B("Garden wall",-1+i*2.06f,1,16,.14f,2.25f,4.5f,"Milk",true);
        B("Garden wall",-1,1,18.2f,4.2f,2.25f,.14f,"Milk",true);
        B("Lemon tree",-2.25f,1.4f,17,.21f,2.8f,.21f,"Rope",true);
        B("Canopy",-2.25f,2.8f,17,1.56f,1.24f,1.73f,"Leaf");
    }
    const float X=LockState.Track, Z=LockState.Berth;
    static void Vessel() {
        var root=c.boat=Group("Tug | one hull",P(0,1.8f,Z));
        var boat=c.skin=Group("Projected hull",Vector3.zero,root);
        c.hull=B("Deck",0,-.1f,0,1.35f,.2f,3.6f,"",true,root).gameObject.AddComponent<ATTLockSurface>();
        B("Deck finish",0,-.10f,0,1.35f,.20f,3.6f,"Dry",false,boat);
        B("Keel",0,-.45f,0,1.08f,.53f,3.4f,"Teal",false,boat);
        for(int i=0;i<12;i++)B("Plank",0,.003f,-1.65f+i*.30f,1.27f,.01f,.287f,i%5==0?"Dust":"Dry",false,boat);
        for(int i=-1;i<=1;i+=2) {
            B("Gunwale",.643f*i,.035f,0,.064f,.17f,3.59f,"Red",false,boat);
            B("White strake",.645f*i,-.145f,0,.052f,.136f,3.59f,"Milk",false,boat);
        }
        B("Prow",0,.055f,1.74f,1.35f,.21f,.1f,"Teal",false,boat);
        c.helmPin=B("Tiller",0,.24f,1.39f,.11f,.48f,.11f,"Teal",false,boat);
        B("Tiller grip",0,.49f,1.39f,.64f,.091f,.12f,"Bronze",false,boat);
        c.raft=B("Pontoon",0,1.7f,-4.55f,1.53f,.2f,2.9f,"Dry",true).gameObject.AddComponent<ATTLockSurface>();
        for(int k=0;k<10;k++)B("Slat",0,.51f,k*.1f-.45f,.987f,.09f,.097f,k%3==0?"Milk":"Dry",false,c.raft.transform);
        c.deckStop=B("Offshore rail",X+.68f,3,Z,.12f,6,3.66f);
        B("Port rail",X-.69f,3,Z,.12f,6,3.66f);
        B("Forward rail",X,3,Z+1.79f,1.4f,6,.08f);
        for(int s=-1;s<=1;s+=2) {
            B("Float rail",X+s*.75f,2,-4.55f,.11f,4,2.94f);
            B("Ramp rail",3.5f,4,Z+s*.73f,1.28f,2,.09f);
            for(int j=0;j<23;j++) {
                var r=B("Chain",X+s*.73f,1.13f+j*.204f,Z,.048f,.16f,.048f,"Rope");
                if(j%3==0)r.localScale=P(.09f,.17f,.09f);
            }
        }
        B("Crane",3.8f,5.78f,Z,5,.2f,.22f,"Teal");
        c.awning=B("QA | overhead",X,4.69f,Z,1.65f,.24f,3.4f,"Red",true);
        c.awning.gameObject.layer=2;
        c.plank=B("Drawbridge",3.5f,3.22f,Z,1.06f,.16f,1.4f,"Dry",true);
        c.backStop=B("Stern rail",X,3,-3.1f,1.4f,6,.08f);
        c.storeStop=B("Quay interlock",4,4.4f,Z,.08f,2.2f,1.5f);
    }
    static void Store() {
        for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
            B("Pillar",6+i*1.77f,5.18f,1+j*4.83f,.34f,3.76f,.34f,"Milk",true);
            B("Plinth",6+i*1.77f,3.59f,1+j*4.83f,.49f,.58f,.49f,"Chalk");
        }
        B("Eaves",6,7,1,4.77f,.28f,10.64f,"Milk",true);
        for(int i=-1;i<=1;i+=2)B("Roof",6+i*1.14f,7.57f,1,2.62f,.24f,10.38f,"Dust").localRotation=Quaternion.Euler(0,0,-i*24);
        B("Back wall",7.92f,4.82f,1,.16f,3.2f,10,"Chalk",true);
        B("End rail",6,3.96f,5.89f,4,1.32f,.14f,"Milk",true);
        B("South rail",6,3.87f,-3.92f,4,1.14f,.13f,"Teal",true);
        B("West rail",4.04f,3.98f,2.65f,.11f,1.36f,6.4f,"Teal",true);
        B("West rail",4.04f,3.98f,-3,.11f,1.36f,1.85f,"Teal",true);
        B("West gap",4,4.31f,-4.92f,.1f,2.02f,2.2f);
        B("East gap",8,4.31f,-4.92f,.1f,2.02f,2.2f);
        c.latch=B("Ladder latch",5.67f,4.54f,-3.81f,.35f,.26f,.21f,"Bronze");
        c.ladder=Group("K1 | ladder",P(5.67f,1.8f,-6.15f));
        for(int s=-1;s<=1;s+=2)B("Post",s*.51f,1,0,.09f,2.19f,.1f,"Teal",false,c.ladder);
        for(int i=0;i<6;i++)B("Rung",0,.13f+.27f*i,0,1,.075f,.14f,"Bronze",false,c.ladder);
        c.lever=Wheel("Side gate",4.61f,4.41f,1.12f,"Bronze");
        for(int j=0;j<4;j++)B("Cargo",7.08f,3.81f,j*1.17f-.7f,1.15f,1.02f,1.08f,j==0?"Dry":"Dust",true);
        c.gate=B("Side gate",X,4.15f,6,2.31f,2.82f,.22f,"Teal",true);
        for(int s=-1;s<=1;s+=2)B("Gate jamb",X+s*1.29f,3.48f,6,.3f,5.65f,.39f,"Milk");
        B("Lintel",X,6.34f,6,3.11f,.34f,.5f,"Chalk");
    }
    static void Canal() {
        // The approach and exit are physical at +3 m / +12 m. Only scenery is echoed beyond the portal.
        for(int i=0;i<2;i++){
            float y=3+i*9;
            var mouth=Group("J03 | "+(i==0?"living room":"balcony"),P(X,y,14));
            if(i==0)c.low=mouth;else c.high=mouth;
            B("Waterline",0,-.03f,4,2.61f,.06f,24,"LockWater",false,mouth);
            for(int s=-1;s<=1;s+=2){
                B("Coping",s*1.44f,.04f,4,.33f,.34f,24,"Milk",false,mouth);
                B("Red jamb",s*1.19f,.5f,0,.18f,2.56f,.26f,"Red",true,mouth);
                B("Room",s*1.61f,1,-1.97f,.38f,3.1f,4.6f,"Chalk",false,mouth);
                for(int j=-3;j<5;j++){
                    B("Pier",s*1.59f,1.41f,j*2.75f+1,.29f,3.32f,.34f,"Milk",false,mouth);
                    if(j<0)B("Shutters",s*1.39f,1.2f,j*2.75f+1.81f,.07f,1.5f,1,"Teal",false,mouth);
                    else B("Rail",s*1.54f,.68f,j*2.75f+1,.09f,.09f,2.8f,"Teal",false,mouth);
                }
                B("Balcony fascia",s*1.47f,-1.37f,7,.29f,2.72f,14,"Chalk",false,mouth);
            }
            B("Upper casing",0,2.27f,0,3.5f,.98f,.32f,"Milk",false,mouth);
            B("Red lintel",0,1.69f,0,2.56f,.18f,.29f,"Red",true,mouth);
            B("Sill",0,-.69f,0,2.56f,.18f,.29f,"Red",true,mouth);
            B("Ceiling",0,2.8f,-2,3.53f,.23f,4.51f,"Dry",false,mouth);
            B("Mooring",0,.21f,12.16f,3.12f,.46f,.32f,"Teal",false,mouth);
            var block=B("QA | obstruction",0,.6f,i==1?1.45f:-1.45f,1.8f,1.2f,1.6f,"Red",true,mouth);
            block.gameObject.layer=2;
            if(i==1)c.blockHigh=block;else c.blockLow=block;
            foreach(var r in mouth.GetComponentsInChildren<Renderer>())r.gameObject.layer=i==0?ATTLock.Interior:ATTLock.Balcony;
        }
        c.film=B("J03 | through view",X,3.5f,14,2.205f,2.205f,.002f,"LockView").GetComponent<Renderer>();
        c.film.gameObject.layer=ATTLock.Portal;c.film.enabled=false;
    }
    static void Details(){
        // Painted rails, contrasting landing nosings and the rigging are route cues.
        for(int i=0;i<10;i++){
            B("Nosing",-3.1f,1.804f-.177f*(i+1),-5.54f+i*.48f,1.8f,.009f,.047f,"Teal");
            B("Quay tile",-3.68f+i*.49f,.037f,3.53f,.014f,.01f,2.84f,"Dust");
        }
        for(int i=0;i<6;i++){
            B("Coping",-3.88f,.15f,1.53f+i*.79f,.23f,.3f,.14f,"Milk");
            B("West shutters",-3.96f,1.87f,-3+i*1.48f,.12f,1.48f,.82f,"Teal");
        }
        for(int j=0;j<4;j++){
            B("Warehouse stripe",7.13f,3.98f,j*1.17f-.7f,1.31f,.09f,1.11f,"Rope");
            B("Warehouse strap",7.13f,3.8f,j*1.17f-.7f,1.31f,1.08f,.12f,"Rope");
        }
        for(int s=-1;s<=1;s+=2){
            B("Mooring",X+s*.78f,2.1f,-6.05f,.12f,.83f,.12f,"Teal");
            B("Mooring cap",X+s*.78f,2.55f,-6.05f,.16f,.09f,.16f,"Bronze");
            B("Hinge",5.65f+s*.46f,4.37f,-3.83f,.09f,.84f,.13f,"Bronze");
            for(int i=0;i<5;i++){
                B("Runner",5.63f+s*.5f,3.31f,-2.8f+i*.34f,.045f,.02f,.26f,"Bronze");
            }
            if(s==1)for(int k=0;k<7;k++){
                B("Plank seam",3.06f+k*.148f,3.303f,Z,.014f,.007f,1.37f,"Rope",false).SetParent(c.plank,true);
            }
            Beam("Chain link",P(X+s*.73f,1.09f,Z),P(X+s*.73f,5.72f,Z),.021f,"Bronze");
        }
        B("Long chain",X-.73f,3.07f,Z,.156f,.29f,.145f,"Bronze");
        B("Short chain",X+.73f,4.47f,Z,.156f,.29f,.145f,"Red");
        Beam("Clothesline",P(-6,6.54f,5.21f),P(4.15f,6.86f,5.5f),.032f,"Rope");
        for(int j=0;j<5;j++){
            float x=-4.58f+j*1.26f;
            var cloth=B("Linen",x,5.68f+j*.09f,5.24f+j*.03f,1.17f,1.77f-j*.09f,.035f,j==3?"Teal":"Milk");
            cloth.localRotation=Quaternion.Euler(3+j,0,2);
            B("Hem",x,4.86f+j*.135f,5.14f+j*.015f,1.16f,.039f,.052f,j==3?"Milk":"Teal");
        }
        // The arched aqueduct and cypress stand above the roof line at the far mooring.
        for(int j=0;j<5;j++){
            B("Aqueduct pier",-9+j*5,7.25f,32,.79f,14.5f,1.77f,"Chalk");
            if(j<4)Arch(-6.5f+j*5,13.74f,32,2.41f,.63f,1.78f);
        }
        B("Aqueduct coping",1,16.56f,32,21,.83f,1.84f,"Milk");
        for(int j=0;j<3;j++){
            B("High cypress",6.1f+j*1.2f,13.25f+j*.25f,27,.72f,5+j*.5f,.79f,"Leaf");
            B("Cypress crown",6.1f+j*1.2f,15.86f+j*.5f,27,.46f,.94f,.55f,"Leaf");
        }
        for(int i=0;i<8;i++)B("Strap",-1.95f,1.095f,7.72f,.428f,.028f,.428f,"Rope").localRotation=Quaternion.Euler(0,11*i,0);
    }
    [MenuItem("Tools/After the Tide/Generate P2 Lock")]
    public static void Generate() {
        if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        palette=new Dictionary<string,Material>();
        var view=Root+"Palette/LockView.mat";
        if(!AssetDatabase.LoadAssetAtPath<Material>(view))
            AssetDatabase.CreateAsset(new Material(AssetDatabase.LoadAssetAtPath<Shader>(Root+"ATTLockView.shader")),view);
        var water=Root+"Palette/LockWater.mat";
        if(!AssetDatabase.LoadAssetAtPath<Material>(water))
            AssetDatabase.CreateAsset(new Material(AssetDatabase.LoadAssetAtPath<Shader>(Root+"ATTLockWater.shader")),water);
        foreach(string id in AssetDatabase.FindAssets("t:Material",new[]{Root+"Palette"})) {
            var mat=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id));palette[mat.name]=mat;
        }
        var root=new GameObject("ATT_P2_Lock");g=root.transform;g.position=P(-128,0,48);
        c=root.AddComponent<ATTLock>();c.tuning=AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/_Project/ScriptableObjects/SO_Player_Default.asset");
        c.eye=Group("Player view",P(-.33f,3.45f,-9.36f)).gameObject.AddComponent<Camera>();
        c.eye.tag="MainCamera";c.eye.fieldOfView=c.tuning.fieldOfView;c.eye.nearClipPlane=.012f;c.eye.farClipPlane=1600;
        c.eye.clearFlags=CameraClearFlags.SolidColor;c.eye.backgroundColor=new Color(.64f,.84f,.92f);
        c.eye.transform.rotation=Quaternion.Euler(11,0,0);
        var sun=Group("Late noon",Vector3.zero).gameObject.AddComponent<Light>();
        sun.type=LightType.Directional;sun.intensity=1.47f;sun.color=new Color(1,.94f,.81f);
        sun.transform.rotation=Quaternion.Euler(42,48,0);sun.shadows=LightShadows.Soft;
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.66f,.74f,.82f);
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogStartDistance=52;RenderSettings.fogEndDistance=960;RenderSettings.fogColor=c.eye.backgroundColor;
        Town(); Pool(); Vault(); Vessel(); Store(); Canal();Details();
        c.Preview();
        if(!EditorSceneManager.SaveScene(scene,Scene))throw new Exception("Cannot save P2");
        AssetDatabase.SaveAssets();
    }
    public static void Verify() {
        int count=-1;var scenes=EditorBuildSettings.scenes.Select(s=>s.path).ToArray();
        for(int i=1;i<=2;i++){
            Generate();
            int n=c.GetComponentsInChildren<Transform>(true).Length;
            if((count!=-1 && count!=n)|| !scenes.SequenceEqual(EditorBuildSettings.scenes.Select(s=>s.path)) ||
               Obj.FindObjectsByType<ATTLock>(FindObjectsSortMode.None).Length!=1)throw new Exception("Duplicate");
            count=n;Debug.Log("ATT_LOCK generation="+i+" nodes="+count);
        }
        EditorSceneManager.OpenScene(Scene);
        Obj.FindFirstObjectByType<ATTLock>().Check();
        EditorSceneManager.OpenScene(Scene);
        Debug.Log("ATT_LOCK_VERIFIED");
    }
    public static void Build() {
        Verify();
        var r=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Scene},target=BuildTarget.StandaloneOSX,locationPathName="Builds/ATTReview/ATT_P2_Lock.app"});
        Debug.Log("ATT_LOCK_BUILD "+r.summary.result+" "+r.summary.totalErrors);
        if(r.summary.result!=BuildResult.Succeeded)throw new Exception("P2 Build");
    }
}
}
