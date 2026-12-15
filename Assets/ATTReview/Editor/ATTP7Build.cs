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
public static class ATTP7Build {
    const string Root="Assets/ATTReview/",Dir=Root+"P7/",Path=Root+"ATT_P7_Afterlight.unity";
    static T Asset<T>(string path) where T:Obj=>AssetDatabase.LoadAssetAtPath<T>(Root+path);
    static Material[] mats;
    static Dictionary<string,Mesh> kit;
    static Transform quay;
    static int count;
    static Quaternion face;
    static Material Surface(string id,int kind){
        var path=Dir+id+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Asset<Shader>("P7/Afterlight.shader"));AssetDatabase.CreateAsset(m,path);}
        m.SetFloat("_Kind",kind);m.SetTexture("_Grain",Asset<Texture2D>("P5/Grain.asset"));
        EditorUtility.SetDirty(m);return m;
    }
    static Transform Put(string model,float d,float h,float x,float yaw=0,int mode=0,Vector3? size=null){
        var t=new GameObject(model,typeof(MeshRenderer),typeof(MeshFilter)).transform;
        t.SetParent(quay,false);
        t.SetPositionAndRotation(Coast(d,h,x),face*Quaternion.Euler(0,yaw,0));
        t.localScale=size??Vector3.one;
        t.GetComponent<MeshFilter>().sharedMesh=kit[model];
        t.GetComponent<Renderer>().sharedMaterial=mats[mode];
        t.gameObject.layer=18;count++;return t;
    }
    static Transform Plate(string id,float d,float h,float x,float width,float depth,int mode){
        var o=GameObject.CreatePrimitive(PrimitiveType.Quad);o.name=id;
        Obj.DestroyImmediate(o.GetComponent<Collider>());
        var t=o.transform;t.SetParent(quay,false);t.SetPositionAndRotation(Coast(d,h,x),face*Quaternion.Euler(90,0,0));
        t.localScale=P(width,depth,1);o.GetComponent<Renderer>().sharedMaterial=mats[mode];return t;
    }
    static void Hide(Transform t){
        if(!t)throw new Exception("Missing graybox");
        foreach(var r in t.GetComponentsInChildren<Renderer>(true))r.enabled=false;
    }
    [MenuItem("ATT/P7/Generate Afterlight")]
    public static void Generate(){
        var scene=EditorSceneManager.OpenScene(Root+"ATT_P6_Archipelago.unity");
        if(!EditorSceneManager.SaveScene(scene,Path))throw new Exception(Path);
        var a=Obj.FindFirstObjectByType<Archipelago>();a.enabled=false;
        var p=a.gameObject.AddComponent<Afterlight>();p.coast=a;
        var c=a.west.chapter;var s=c.space;
        kit=new Dictionary<string,Mesh>();face=Quaternion.LookRotation(Axis);
        foreach(string file in new[]{"P5/Meridian","P6/Archipelago","P7/Afterlight"})
            foreach(var f in Asset<GameObject>(file+".fbx").GetComponentsInChildren<MeshFilter>())kit[f.name]=f.sharedMesh;
        count=0;quay=new GameObject("B10 | Submerged avenue").transform;
        mats=new[]{"Shell","Cobbles","Sound","Vespers","Daylight","Wick","Cotton","Vermilion","Shade"}.Select((id,i)=>Surface(id,i)).ToArray();
        p.dusk=mats[3];p.water=mats[2];
        p.sea=s.sea.GetComponentsInChildren<Renderer>(true);
        p.solar=s.sky.GetComponent<Renderer>();
        foreach(string id in new[]{"OldTown","DoorB","Fleet"})Hide(s.rooms[4].Find(id));
        Hide(s.skiff);Hide(s.ropes);Hide(s.sluice);
        var rng=new System.Random(712);
        float R(float min,float max)=>min+(float)rng.NextDouble()*(max-min);
        foreach(int sign in new[]{-1,1}){
            for(int j=0;j<26;j++){
                float d=96.7f+j*10.42f;
                float x=sign*(j>20?8.2f:j==6||j==13?8.7f:7.14f);
                int yaw=sign*90;
                Put("Quay"+((j+(sign+1))%4),d,-29,x,yaw);
                if(j%3==0||j==1)Put("Bougainvillea",d+sign*2.46f,-10.65f,x-sign*1.25f,yaw);
                if(j%3!=1)Put("Bougainvillea",d-sign*2.32f,-6.71f,x-sign*.51f,yaw);
                if(j%2==0)Put("Bougainvillea",d+2.3f,-18.73f,x-sign*1.24f,yaw,8);
                if(j%3==0||j==1)Put("Amphora",d+2,-29,x-sign*2.13f,yaw);
                if(j%2==1)Put("Limpets",d+sign*.493f,-28.16f,x-sign*.669f,yaw);
                if(j%3!=0)Put("Fluted",d+R(-2,2),-29,sign*5.07f,R(33,137));
                for(int k=0;k<2;k++)Put("Tangle",d+k*4.9f,-28.974f,sign*R(3.98f,5.75f),R(0,179));
                if(j%4==1&&!(j==1&&sign<0))Put("Chipped",d+sign*2.45f,-26.9f,x-sign*.51f,yaw);
                if(j%2==0){
                    Put("Quay"+((j+1)%4),d+R(-.61f,.48f),-29,sign*R(18.3f,20.9f),yaw,0,P(R(1.73f,1.92f),R(.83f,1.04f),1));
                    if(j<16||j%6!=0)Put("Quay"+(j%4),d-4.7f,-29,sign*R(31,36),yaw,0,P(1.91f,R(.74f,1.08f),1));
                    if(sign<0&&j%4==0)Put("Quay"+(j%3),d+R(-8,1),-29,sign*R(46,57),yaw,0,P(1.83f,R(.73f,1.01f),1));
                }
            }
        }
        Put("Chipped",0,0,0,0).SetPositionAndRotation(P(-213.66f,36.44f,154.14f),Quaternion.Euler(0,-90,0));
        foreach(float d in new[]{144,218,299,346}){
            Put("Via",d,-29,0);
            Put("Bougainvillea",d-1.32f,-13.73f,-4.39f);
            Put("Bougainvillea",d+1.29f,-13.77f,4.01f,180);
            Put("MissingSquare",d-.61f,-10.72f,.216f,0,6);
            Put("Hawser",d-.61f,-10.57f,-7.21f,90,0,P(1,1,14.42f));
        }
        Plate("Limestone causeway",228,-28.986f,0,35,284,1);
        var ramp=Plate("Wet ramp",377.5f,-29.48f,0,18,15.06f,1);
        ramp.rotation=face*Quaternion.Euler(93.814f,0,0);
        Plate("Doorstep",387.5f,-29.978f,0,19,5.06f,1);
        for(int j=0;j<41;j++){
            int sign=j%2==0?-1:1;
            Put("Tangle",R(363,388),-29.65f,sign*R(3.9f,8.9f),R(0,180),0,P(1.45f,2,1.45f));
        }
        Put("Chipped",104.67f,-26.9f,-6.47f,-90);
        p.boat=Put("Gozzo",117.54f,-7,-5.32f,0,0,P(1.89f,1.92f,2.21f));
        Put("Scuff",117.54f,-7,-5.32f).SetParent(p.boat,true);
        p.boat.Find("Scuff").localScale=P(1.05f,1,1);
        var scar=Put("Scuff",0,0,0);scar.SetParent(c.ship.skin,false);
        scar.localPosition=Vector3.zero;scar.localRotation=Quaternion.identity;
        var rail=Put("Gunwale",0,0,0);
        rail.SetParent(p.boat,false);rail.localPosition=Vector3.zero;rail.localRotation=Quaternion.identity;
        p.cables=new Transform[2];
        for(int i=0;i<2;i++)p.cables[i]=Put("Hawser",0,0,0);
        p.glow=Put("LampHouse",391.21f,-2.94f,0,0,5,P(1.04f,1,1.04f));
        foreach(var t in a.models)if(t.name=="Faros"&&t.transform.position.y<0){
            t.layer=18;t.GetComponent<Renderer>().sharedMaterial=mats[7];
        }
        var door=P(1.32f,.814f,1);
        Put("Portale",386.1f,-30,0,0,0,door);
        p.left=Put("Battente",385.51f,-30,-2.017f,0,7,door);
        p.right=Put("Battente",385.51f,-30,2.017f,0,7,P(-door.x,door.y,door.z));
        foreach(var leaf in new[]{p.left,p.right}){
            var panel=Put("Panels",0,0,0,0,7);
            panel.SetParent(leaf,false);panel.localPosition=Vector3.zero;panel.localRotation=Quaternion.identity;
        }
        p.noon=Plate("Coffee",385.82f,-28.397f,0,4.061f,3.239f,4);p.noon.rotation=face;
        foreach(int sign in new[]{-1,1}){
            Put("Limpets",385.55f,-29.25f,sign*2.84f);
            Put("Bougainvillea",385.48f,-26.109f,sign*2.79f);
            Put("Tangle",385.35f,-29.97f,sign*2.87f);
            Put("Amphora",383.46f,-29.91f,sign*3.54f,32);
        }
        if(quay.GetComponentsInChildren<Collider>().Length!=0||p.sea.Length==0)throw new Exception("Dressing");
        Debug.Log("ATT_P7_SCENE instances="+count+" sea="+p.sea.Length+" hull="+p.boat.GetComponent<Renderer>().bounds);
        foreach(var r in p.sea)Debug.Log("ATT_P7_OCEAN "+r.name+" "+r.bounds+" "+r.sharedMaterials.Length);
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,Path))throw new Exception("Save failed");
    }
    public static void Release(){
        Generate();EditorSceneManager.OpenScene(Path);
        Obj.FindFirstObjectByType<ATTP4>().Check4();
        var b=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Path},target=BuildTarget.StandaloneOSX,locationPathName="Builds/ATTReview/ATT_P7_Afterlight.app"});
        if(b.summary.result!=BuildResult.Succeeded)throw new Exception("Build "+b.summary.result);
        Debug.Log("ATT_P7_BUILD "+b.summary.totalSize);
    }
}
}
