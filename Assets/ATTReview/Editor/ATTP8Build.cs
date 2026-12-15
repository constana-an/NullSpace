using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using Obj=UnityEngine.Object;
namespace ATT {
public static class ATTP8Build {
    const string Root="Assets/ATTReview/",Path=Root+"ATT_P8_Harbour.unity";
    static T Open<T>(string id) where T:Component{
        EditorSceneManager.OpenScene(Root+"ATT_"+id+".unity");
        return Obj.FindFirstObjectByType<T>();
    }
    [MenuItem("ATT/P8/Generate Harbour")]
    public static void Generate(){
        var s=Open<Afterlight>("P7_Afterlight");
        var scene=s.gameObject.scene;
        if(!EditorSceneManager.SaveScene(scene,Path))throw new Exception(Path);
        s.enabled=false;
        var h=s.gameObject.AddComponent<Harbour>();h.stage=s;
        h.city=s.boat.parent.gameObject;
        if(!h.city.name.Contains("Submerged avenue")||h.city.GetComponentsInChildren<Collider>(true).Length>0)
            throw new Exception("Cannot cull a gameplay object");
        var small=new[]{"Limpets","Amphora","Tangle","Fluted"};
        h.trim=h.city.GetComponentsInChildren<Renderer>(true).Where(r=>small.Contains(r.name)).ToArray();
        if(h.trim.Length==0)throw new Exception("Detail set");
        if(!EditorSceneManager.SaveScene(scene,Path))throw new Exception("Save failed");
        Debug.Log("ATT_P8_SCENE trim="+h.trim.Length+" root="+h.city.name);
    }
    public static void Gates(){
        Open<ATTCafe>("P1_Cafe").CheckRoom();
        Open<ATTCafe>("P1_Cafe").CheckApproach();
        Open<ATTLock>("P2_Lock").Check();
        Open<ATTP3>("P3_Spaces").Check();
        Open<ATTP4>("P8_Harbour").Check4();
        Debug.Log("ATT_P8_GATES PASS");
    }
    public static void Release(){
        var before=EditorBuildSettings.scenes.Select(x=>x.path).ToArray();
        Generate();Gates();
        var r=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Path},target=BuildTarget.StandaloneOSX,locationPathName="Builds/ATTReview/ATT_P8_Harbour.app"});
        if(r.summary.result!=BuildResult.Succeeded||!before.SequenceEqual(EditorBuildSettings.scenes.Select(x=>x.path)))throw new Exception("Build "+r.summary.result);
        Debug.Log("ATT_P8_BUILD "+r.summary.totalSize);
    }
}
}
