using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ATT {
public static class ATTCafeBuild {
    const string Root="Assets/ATTReview/", Scene=Root+"ATT_P1_Cafe.unity";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);

    static Transform Group(Transform parent,string name,Vector3 p) {
        var tr=new GameObject(name).transform;
        tr.SetParent(parent,false); tr.localPosition=p;
        return tr;
    }
    static Transform Box(Transform parent,string name,Vector3 p,Vector3 size,Material mat=null,bool solid=false) {
        var go=mat ? GameObject.CreatePrimitive(PrimitiveType.Cube) : new GameObject();
        go.name=name;
        var tr=go.transform;
        tr.SetParent(parent,false); tr.localPosition=p; tr.localScale=size;
        if(mat) {
            go.GetComponent<MeshRenderer>().sharedMaterial=mat;
            if(!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        } else go.AddComponent<BoxCollider>();
        return tr;
    }
    static Material Mat(string id)=>AssetDatabase.LoadAssetAtPath<Material>(Root+"Palette/"+id+".mat");

    [MenuItem("Tools/After the Tide/Generate P1 Cafe")]
    public static void Generate() {
        if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        var scene=EditorSceneManager.OpenScene(Root+"ATT_P0_Walk.unity");
        if(!EditorSceneManager.SaveScene(scene,Scene))throw new Exception("P1 copy failed");
        var walk=Object.FindFirstObjectByType<ATTWalk>();
        var c=walk.gameObject.AddComponent<ATTCafe>();
        c.name="ATT_P1_Cafe";
        c.eye=walk.eye; c.tuning=walk.tuning;
        var site=JsonUtility.FromJson<Survey>(walk.map.text).views[1];
        c.startEye=site.p; c.startView=Quaternion.LookRotation(site.dir);
        c.eye.transform.SetPositionAndRotation(c.startEye,c.startView);
        c.eye.fieldOfView=c.tuning.fieldOfView;
        var terrain=walk.geography;
        for(int i=terrain.childCount-1;i>=0;i--) {
            var item=terrain.GetChild(i);
            if(!new[]{"Cafe","Tide","Towers","Houses","Grove","Bell","Cliffs","Distance","Courses","Loop","Lock","Basins","Dock","Mirror"}.Contains(item.name))
                Object.DestroyImmediate(item.gameObject);
            else if(item.name!="Cafe")
                foreach(var col in item.GetComponentsInChildren<Collider>())Object.DestroyImmediate(col);
        }
        terrain.Find("Tide").position=Vector3.down*.12f;
        c.room=terrain.Find("Cafe"); c.beacon=terrain.Find("Towers");
        Object.DestroyImmediate(walk);
        var frame=c.frame=Group(c.transform,"J01 | fixed sill",V(-198,3.3f,4));
        var bronze=Mat("Bronze"); var milk=Mat("Milk"); var red=Mat("Red");
        var dark=Mat("Teal"); var chalk=Mat("Chalk"); var wood=Mat("Dry");
        string path=Root+"Palette/CafeWater.mat";
        var water=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!water) {
            water=new Material(AssetDatabase.LoadAssetAtPath<Shader>(Root+"ATTWater.shader"));
            AssetDatabase.CreateAsset(water,path);
        }
        Box(frame,"West door",V(-7.91f,1.6f,-2.3f),V(.22f,3.2f,2.7f),dark,true);
        Box(frame,"Floor",V(-4,-.1f,1.25f),V(8,.2f,10));
        Box(frame,"Sill",V(.12f,-.08f,0),V(.24f,.16f,2.2f),bronze,true);
        for(int j=-3;j<=3;j++)Box(frame,"Tile joint",V(-4,.002f,j*.94f),V(8,.003f,.012f),wood);
        for(int j=1;j<=8;j++)Box(frame,"Tile joint",V(-j*.94f,.003f,1.25f),V(.012f,.003f,9.7f),wood);
        c.stop=Box(frame,"Interlock",V(-.025f,1.25f,0),V(.1f,2.5f,2.24f)).GetComponent<BoxCollider>();
        Box(frame,"Dry line",V(-.65f,.006f,0),V(.052f,.008f,2.21f),bronze);
        var wheel=c.wheel=Group(frame,"J01 | handwheel",V(-.43f,1.27f,-1.54f));
        Box(wheel,"Hub",Vector3.zero,V(.25f,.14f,.14f),red);
        for(int i=0;i<24;i++) {
            float r=i*15*Mathf.Deg2Rad;
            Box(wheel,"Rim",V(0,.28f*Mathf.Cos(r),.28f*Mathf.Sin(r)),V(.08f,.062f,.078f),i==0?red:bronze)
              .localRotation=Quaternion.Euler(i*15,0,0);
        }
        for(int i=0;i<3;i++)Box(wheel,"Spoke",Vector3.zero,V(.05f,.52f,.033f),bronze).localRotation=Quaternion.Euler(60*i,0,0);
        Box(wheel,"Grip",V(-.095f,.28f,0),V(.21f,.075f,.075f),red);
        Box(frame,"Drive",V(-.35f,1.27f,-1.34f),V(.09f,.085f,.4f),bronze);
        var cell=c.cell=Group(frame,"J01 | rotating chamber",Vector3.zero);
        c.water=Box(cell,"Sea",V(0,-3.005f,0),V(6,.01f,2.8f),water).GetComponent<Renderer>();
        for(int i=0;i<24;i++)
            Box(cell,"Plank "+(i+1),V(-2.875f+i*.25f,-2.865f,0),V(.243f,.11f,1.6f),i%6==0?milk:wood);
        for(int s=-1;s<=1;s+=2) {
            Box(cell,"Stringer",V(0,-2.91f,s*.71f),V(6,.13f,.12f),dark);
            Box(cell,"Guide stripe",V(0,-2.807f,s*.721f),V(6,.009f,.036f),bronze);
            Box(cell,"Side rail",V(0,-2.62f,s*1.34f),V(6,.12f,.09f),bronze);
            Box(cell,"Rotating rib",V(s*2.95f,-2.9f,0),V(.08f,.105f,2.7f),red);
            Box(frame,"Side guard",V(4.68f,1.3f,s*.94f),V(9.1f,2.6f,.17f));
            Box(frame,"Arch spring",V(7.82f,1.03f,s*1.16f),V(.8f,2.06f,.42f),chalk,true);
            Box(frame,"Capital",V(7.82f,2.02f,s*1.16f),V(.94f,.17f,.6f),milk);
            Box(frame,"Skirting",V(7.82f,.25f,s*1.16f),V(.98f,.5f,.6f),wood);
            for(int j=0;j<=4;j++) {
                Box(frame,"Mooring",V(.34f+j*1.43f,.25f,s*1.02f),V(.12f,.64f,.12f),dark);
                Box(frame,"Cap",V(.34f+j*1.43f,.58f,s*1.02f),V(.15f,.06f,.15f),bronze);
            }
        }
        c.deck=Box(frame,"Bridge support",V(3.22f,-.08f,0),V(6,.16f,1.6f)).GetComponent<BoxCollider>();
        Box(frame,"Far landing",V(7.75f,-.31f,0),V(3.1f,.62f,2.86f),milk,true);
        Box(frame,"Apron",V(7.82f,.007f,0),V(.47f,.014f,1.74f),dark);
        c.seal=Box(frame,"Keystone indicator",V(7.41f,2.01f,.87f),V(.07f,.24f,.14f),red).GetComponent<Renderer>();
        c.ready=bronze;
        Box(frame,"Lookout",V(9.17f,.46f,0),V(.23f,.92f,2.86f),chalk,true);
        for(int i=0;i<21;i++) {
            float t=(i+.5f)*Mathf.PI/21;
            Box(frame,"Voussoir",V(7.82f,2.07f+1.16f*Mathf.Sin(t),1.16f*Mathf.Cos(t)),
                V(i==10?.96f:.8f,.182f,i==10?.54f:.42f),i==10?bronze:chalk).localRotation=Quaternion.Euler(-t*Mathf.Rad2Deg,0,0);
        }
        c.SetPose(0);
        var light=Object.FindFirstObjectByType<Light>();
        light.transform.rotation=Quaternion.Euler(24,-76,0);
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene))throw new Exception("Cannot save cafe");
        AssetDatabase.SaveAssets();
    }

    public static void Verify() {
        int count=-1;
        var before=EditorBuildSettings.scenes.Select(s=>s.path).ToArray();
        for(int i=0;i<2;i++) {
            Generate();
            var c=Object.FindFirstObjectByType<ATTCafe>();
            int n=c.GetComponentsInChildren<Transform>(true).Length;
            if(i>0 && n!=count || Object.FindObjectsByType<ATTCafe>(FindObjectsSortMode.None).Length!=1 ||
                Object.FindFirstObjectByType<ATTWalk>() || !before.SequenceEqual(EditorBuildSettings.scenes.Select(s=>s.path)))
                throw new Exception("Regeneration mismatch");
            count=n;
            Debug.Log("ATT_CAFE generation="+(i+1)+" transforms="+n);
        }
        EditorSceneManager.OpenScene(Scene);
        Object.FindFirstObjectByType<ATTCafe>().CheckRoom();
        EditorSceneManager.OpenScene(Scene);
        Object.FindFirstObjectByType<ATTCafe>().CheckApproach();
        EditorSceneManager.OpenScene(Scene);
        Debug.Log("ATT_CAFE_VERIFIED");
    }
    public static void Build() {
        Verify();
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Scene},locationPathName="Builds/ATTReview/ATT_P1_Cafe.app",target=BuildTarget.StandaloneOSX});
        Debug.Log("ATT_CAFE_BUILD "+result.summary.result+" "+result.summary.totalErrors);
        if(result.summary.result!=BuildResult.Succeeded)throw new Exception("P1 build failed");
    }
}
}
