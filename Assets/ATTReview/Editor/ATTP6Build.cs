using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using Obj=UnityEngine.Object;
using static ATT.Route4;
namespace ATT {
public static class ATTP6Build {
    const string Root="Assets/ATTReview/",Dir=Root+"P6/",Path=Root+"ATT_P6_Archipelago.unity";
    static T Asset<T>(string path) where T:Obj=>AssetDatabase.LoadAssetAtPath<T>(Root+path);
    static Material Paint(string id,int kind,bool water=false,Color? tint=null){
        string path=Dir+id+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat){mat=new Material(Asset<Shader>(water?"P6/Water.shader":"P6/Coast.shader"));AssetDatabase.CreateAsset(mat,path);}
        if(water)mat.SetFloat("_Mode",kind);
        else{
            mat.SetFloat("_Kind",kind);mat.SetTexture("_Grain",Asset<Texture2D>("P5/Grain.asset"));
            if(tint.HasValue)mat.SetColor("_Pigment",tint.Value);
        }
        EditorUtility.SetDirty(mat);return mat;
    }
    static Dictionary<string,Mesh> kit;
    static Material[] paint;
    static Transform art;
    static Archipelago p;
    static List<GameObject> models;
    static List<Renderer> hidden;
    static Transform Put(string id,Transform parent,Vector3 at,float yaw=0,int kind=0,Vector3? size=null,int layer=0){
        var t=new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer)).transform;
        t.SetParent(parent,false);t.localPosition=at;t.localRotation=Quaternion.Euler(0,yaw,0);
        t.localScale=size??Vector3.one;t.gameObject.layer=layer;
        t.GetComponent<MeshFilter>().sharedMesh=kit[id];
        t.GetComponent<Renderer>().sharedMaterial=paint[kind];
        models.Add(t.gameObject);return t;
    }
    static void Hide(Transform root,params string[] names){
        if(!root)return;
        foreach(var r in root.GetComponentsInChildren<Renderer>(true))
          if(r.enabled&&(names.Length==0||names.Contains(r.name))){r.enabled=false;hidden.Add(r);}
    }
    static void Town(string id,Vector3 at,float yaw=0,int type=0)=>Put(id,art,at,yaw,type);
    static void Bell(Vector3 pos,float yaw=0){
        Town("Clock",pos,yaw);Town("Campanile",pos+Vector3.up*12.45f,yaw);
    }
    static void Roof(ATTP4 c){
        var l=c.ship;
        for(int i=0;i<4;i++)foreach(int s in new[]{-1,1}){
            Town((i+s+1)%2==0?"Terrace":"Citron",Balcony+P(s*(3.32f+i*.12f),-2.83f,1+i*6.09f),s*90,5);
        }
        Put("Scirocco",art,Balcony+P(-1.81f,3.89f,6),0,1,P(.54f,1,1));
        Put("Scirocco",art,Balcony+P(1.84f,4.03f,14),0,1,P(.55f,1,1));
        Bell(Balcony+P(-3.56f,-4.86f,22));
        Put("Eyes",art,Balcony+P(0,0,12.04f));
        p.ropeL=Put("Hawser",art,Vector3.zero);p.ropeR=Put("Hawser",art,Vector3.zero);
        p.ropeL.gameObject.SetActive(false);p.ropeR.gameObject.SetActive(false);
        foreach(var r in l.high.GetComponentsInChildren<Renderer>(true))if(r.name=="Waterline")r.sharedMaterial=Paint("CanalWater",0,true);
        for(int i=0;i<4;i++)foreach(int s in new[]{-1,1})
            Town(i%2==0?"Citron":"Terrace",P(-212+s*5.58f,21-5.69f*i,140-i*13),90*s);
        for(int i=0;i<5;i++){
            Town("Terrace",P(-180+i*10,-.18f,-1.81f),180);
            Town("Citron",P(-122,0,11+i*6.22f),90);
        }
        for(int i=0;i<4;i++)Town(i%2==1?"Terrace":"Citron",P(-70+i*6,7,112),0);
        for(int i=0;i<5;i++)Town("Terrace",P(37,4,110+i*10),90);
        for(int i=0;i<6;i++){
            Town(i%2==0?"Terrace":"Citron",P(39+i*11,1.4f,89));
            Town("Terrace",P(39+i*11,-.8f,79),180);
        }
        var cabin=c.cabin.transform;
        Hide(cabin);
        Put("Hoist",cabin,P(0,.5f,0),0,0,P(1/3f,3.333333f,1/3f));
        Town("Campanile",Lift+P(0,16.73f,0));
    }
    static void Station(ATTP3 a){
        Transform t=a.rooms[0];
        var water=Paint("Reservoir",1,true);
        Hide(t,"Side","Rim","Arch","Springer","Capital","Stripe");
        Hide(a.channel);Put("Gozzo",a.channel,Vector3.zero);
        p.schools=new Transform[4];
        for(int i=0;i<3;i++){
            var tank=a.pools[i];
            tank.GetComponent<Renderer>().sharedMaterial=water;
            float z=3+i*6;
            foreach(int s in new[]{-1,1}){
                Put("Cistern",t,P(5.39f*s,.27f,z),-90*s,4,P(.63f,1,1));
                Put(i%2==0?"Terrace":"Citron",t,P(9.58f*s,-1.23f,z),90*s);
                Put("Campanile",t,P(7.24f*s,-.7f,z),0,0,P(.84f,1.091f,.84f));
            }
            Put("Cistern",t,P(0,-.495f+i*.67f,z+2.74f),0,4);
            p.schools[i]=Put("Shoal",t,P(0,-1,z),0,4);
        }
        Bell(Pool+P(-6,3,21));
        var d=a.rooms[1];
        Hide(d,"Arch","Springer","Capital","Shaft","Vault wall");
        Hide(a.drum);Put("GravityWheel",a.drum,Vector3.zero);
        var deck=a.launch.transform;Hide(deck);
        Put("Gozzo",deck,P(0,.5f,0),0,0,P(.698f,3.16f,1/3.6f));
        foreach(Transform child in d)if(child.name=="Ceiling tender"){
            Hide(child);Put("Gozzo",child,Vector3.zero);
            Put("MooringChain",d,P(child.localPosition.x,.33f,child.localPosition.z+1.27f),0,0,P(1,.69f,1));
        }
        d.Find("Overhead ocean").GetComponent<Renderer>().sharedMaterial=Paint("Zenith",4,true);
        a.lowerWater.GetComponent<Renderer>().sharedMaterial=water;
        for(int i=0;i<5;i++){
            Put("Campanile",d,P((i-2)*5,0,10.55f),0,4,P(1.14f,1.47f,1.14f));
            if(i>0)Put("Campanile",d,P(-10,0,(i-2)*4.33f),90,4,P(1,1.31f,1));
        }
        p.schools[3]=Put("Shoal",d,P(0,7.69f,1.19f),0,4);
        for(int j=0;j<3;j++)Put("Cistern",d,P(0,-.34f,2+j*3.22f),0,4,P(.89f,.66f,.75f));
    }
    static void BayKit(ATTP4 c){
        var a=c.space;var room=a.rooms[2];
        Hide(a.real);Hide(a.under);Hide(a.city);Hide(a.left);Hide(a.right);Hide(a.ring);
        Put("Sighting",a.ring,Vector3.zero);
        Put("WestRim",a.left,Vector3.zero);Put("EastRim",a.right,Vector3.zero);
        foreach(var s in new[]{-1,1}){
            Put("Terrace",a.real,P(9*s,-.9f,25.82f));
            Put("Cistern",a.real,P(8.9f*s,.24f,18.4f),0,0,P(.86f,1.21f,1));
        }
        Put("Basilica",a.real,P(0,0,40));
        foreach(var root in new[]{a.city,a.under}){
            bool upside=root==a.under;int layer=upside?17:0;
            Put("Basilica",root,P(0,0,40),0,3,null,layer);
            foreach(int s in new[]{-1,1}){
                for(int i=0;i<4;i++){
                    Put(i%2==1?"Amalfi":"Vespers",root,P(s*(8.3f+i*1.48f),-.6f,6+i*6.24f),s*90,3,null,layer);
                    Put("Campanile",root,P(6.14f*s,.04f,6+i*6.26f),0,3,P(1,.911f,1),layer);
                    Put(i%2==1?"Vespers":"Amalfi",root,P((8.8f+i*6.38f)*s,0,40.7f),0,3,null,layer);
                }
                Put("Clock",root,P(s*6.47f,0,38),0,3,null,layer);
                Put("Campanile",root,P(s*6.47f,12.48f,38),0,3,null,layer);
            }
        }
        Put("Crossing",a.under,P(0,0,10),0,3,null,17);
        Put("Crossing",a.lamps,P(0,.013f,10),0,3);
        p.mirror=Paint("Still",2,true);a.flatMirror=a.glass=p.mirror;
        a.lake.sharedMaterial=p.mirror;
        Hide(c.shutter);
        Put("Venetian",c.shutter,Vector3.zero,180,0,P(.87f,.93f,2.15f));
        Hide(c.shutter.parent,"Sheet","Hem");
        Town("MissingSquare",P(-14,9.78f,161.22f),180,1);
        Town("Inspection",P(-14,8.04f,161.432f),180);
        Town("Terrace",P(-14,6.2f,167.1f));
    }
    static void North(ATTP4 c){
        var a=c.space;
        for(int j=0;j<8;j++){
            Town(j%2==0?"Citron":"Terrace",P(184+j*7.1f,5.6f+1.3f*(j%3),151.4f));
            Town(j%2==1?"Citron":"Terrace",P(171.3f,3.2f+1.654f*(j%4),89+j*7.1f),-90);
        }
        Town("Basilica",P(211,9.8f,154));
        Bell(P(231.4f,5,153.2f));
        for(int i=0;i<4;i++){
            var t=a.rooms[3].Find("Gradient "+i);
            var v=ATTP3.Corner(i+1)-ATTP3.Corner(i);
            Hide(t,"Towpath","Rail","Parapet","Rim","Springer","Capital","Masonry","Water arrow");
            t.Find("Channel").GetComponent<Renderer>().sharedMaterial=Paint("Runoff",3,true);
            for(int j=0;j<6;j++){
                Put("Aqueduct",t,P(0,0,v.magnitude*j/6),0,0,P(1,1,v.magnitude/60));
            }
            for(int j=0;j<5;j++)Put("Petals",t,P(.92f,.089f,(j+.5f)*v.magnitude/5));
        }
        Hide(a.petal);
        Put("Petals",a.petal,Vector3.zero,0,0,P(1/a.petal.localScale.x,1/a.petal.localScale.y,1/a.petal.localScale.z));
        Hide(a.rooms[4].Find("Towers"));
        foreach(int j in new[]{0,1}){
            var deck=a.rooms[4].Find(j==0?"Cliff deck":"Sea deck");
            Hide(deck,"Rim","Stand");
            Put("Fresnel",deck,P(2.54f,2.28f,1.22f));
            var pos=j==0?P(240,36,70):P(-95,-3,-132);
            float yaw=Quaternion.LookRotation(Axis).eulerAngles.y;
            Put("Faros",art,pos,yaw,0).GetComponent<Renderer>().sharedMaterial=Paint("Landmark",7);
            Town("Spiral",pos,yaw);
            if(j==1)Town("Barnacles",pos,yaw,4);
        }
        foreach(Transform t in c.shutter.parent)if(t.name=="Fixed stairs")Hide(t,"Stone","Joint");
    }
    static void Stone(){
        var colors=new Dictionary<string,Material>();
        foreach(var name in new[]{"Chalk","Milk","Dry","Dust","Teal","Bronze","Rope","Red","Cap","Slate","Wood","Leaf","Roof","Rock","Bed","Basin"}){
            var old=Asset<Material>("Palette/"+name+".mat");
            if(old)colors[name]=Paint("Salt"+name,2,false,old.GetColor("_BaseColor"));
        }
        var sea=Paint("OpenWater",5,true);
        foreach(var r in Obj.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
            if(!r.enabled||r.transform.IsChildOf(p.west.chapter.cafe.frame))continue;
            var arr=r.sharedMaterials;
            bool changed=false;
            for(int i=0;i<arr.Length;i++)if(arr[i]){
                if(colors.TryGetValue(arr[i].name,out var m)){arr[i]=m;changed=true;}
                else if(arr[i].name=="Sea"){arr[i]=sea;changed=true;}
            }
            if(changed)r.sharedMaterials=arr;
        }
    }
    [MenuItem("ATT/P6/Generate Archipelago")]
    public static void Generate(){
        var scene=EditorSceneManager.OpenScene(Root+"ATT_P5_Meridian.unity");
        if(!EditorSceneManager.SaveScene(scene,Path))throw new Exception(Path);
        var original=Obj.FindFirstObjectByType<Meridian>();
        original.enabled=false;
        original.face=Asset<Font>("P6/ArchipelagoSC-Regular.ttf");
        if(!original.face)throw new Exception("Missing chapter font");
        p=original.gameObject.AddComponent<Archipelago>();p.west=original;
        p.survey=Asset<TextAsset>("Map.json");
        p.sky=Asset<Material>("P6/Sunset.mat");
        if(!p.sky){p.sky=new Material(Asset<Shader>("P6/Sunset.shader"));AssetDatabase.CreateAsset(p.sky,Dir+"Sunset.mat");}
        p.waves=new[]{"Breeze","Linen","Vault","Quay","Drop","Spoon","Latch","Horn"}.Select(id=>Asset<AudioClip>("P6/Sound/"+id+".wav")).ToArray();
        if(p.waves.Any(a=>!a))throw new Exception("Audio import");
        models=new List<GameObject>();hidden=new List<Renderer>();
        art=new GameObject("B09 | North shore").transform;
        kit=new Dictionary<string,Mesh>();
        foreach(var path in new[]{"P5/Meridian.fbx","P6/Archipelago.fbx"})
            foreach(var f in Asset<GameObject>(path).GetComponentsInChildren<MeshFilter>())kit[f.name]=f.sharedMesh;
        paint=new[]{"Plaster","Linen","Reserve","Twilight","Underwater","Salt","Lamp"}.Select((n,i)=>Paint(n,i)).ToArray();
        var c=original.chapter;
        c.space.sky.sharedMaterial=p.sky;
        Roof(c);Station(c.space);BayKit(c);North(c);Stone();
        p.models=models.ToArray();
        if(models.Any(g=>g.GetComponent<Collider>()))throw new Exception("Unexpected collision");
        c.space.eye.fieldOfView=66;
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,Path))throw new Exception("Save failed");
        Debug.Log("ATT_P6_SCENE added "+models.Count+" instances, replaced "+hidden.Count+" renderers, no art colliders");
    }
    public static void Release(){
        Generate();EditorSceneManager.OpenScene(Path);
        var c=Obj.FindFirstObjectByType<ATTP4>();
        c.Check4();Build();
    }
    public static void Build(){
        var r=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Path},target=BuildTarget.StandaloneOSX,locationPathName="Builds/ATTReview/ATT_P6_Archipelago.app"});
        if(r.summary.result!=BuildResult.Succeeded)throw new Exception("Build "+r.summary.result);
        Debug.Log("ATT_P6_BUILD "+r.summary.totalSize);
    }
}
}
