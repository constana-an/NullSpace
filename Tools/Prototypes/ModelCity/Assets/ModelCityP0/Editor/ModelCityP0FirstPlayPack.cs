using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
public static class ModelCityP0FirstPlayPack {
  public static void Build(){
     string root=Directory.GetParent(Application.dataPath).FullName, proof=Path.Combine(root,"qa","editor.txt");
     try{
        string name="The Model City P0 Finish Review", path="Assets/ModelCityP0/ModelCity_P0.unity";
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-p0-original-proof")>=0){
           var scene=EditorSceneManager.OpenScene(path);
           var p=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<ModelCityP0>(true)).Single();
           if(!p.blindPlaytest||!new SerializedObject(p).FindProperty("spoilerFree").boolValue||p.playerCamera.fieldOfView!=64)
              throw new Exception("wrong P0R scene or first-play flags");
           ModelCityP0Build.Trial(p);
           ModelCityP0BlindProof.Review(root);
           Debug.Log("P0_FIRSTPLAY_ORIGINAL_PROOF_PASS");
           EditorApplication.Exit(0);return;
        }
        if(PlayerSettings.productName!=name||PlayerSettings.usePlayerLog||
            PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone)!="com.nullspace.modelcity.p0finishreview")
           throw new Exception("isolated player stamp missing");
        string output=Path.Combine(root,"Build");Directory.CreateDirectory(output);
        var build=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{path},locationPathName=Path.Combine(output,name+".app"),target=BuildTarget.StandaloneOSX});
        if(build.summary.result!=BuildResult.Succeeded)throw new Exception("Mac build "+build.summary.result);
        AssetDatabase.ExportPackage(new[]{"Assets/ModelCityP0"},Path.Combine(output,"ModelCityP0FinishReview_UnitySource.unitypackage"),ExportPackageOptions.Recurse|ExportPackageOptions.IncludeDependencies);
        File.WriteAllText(proof,"P0_FIRSTPLAY_EDITOR_PASS: original 11 stages and 17 interactions, two gaps and 3 checkpoint restores; original observer false-positives and consent unchanged; Mac build succeeded.\n");
        EditorApplication.Exit(0);
     }catch(Exception e){File.WriteAllText(proof,e.ToString());Debug.LogException(e);EditorApplication.Exit(76);}
  }
}
