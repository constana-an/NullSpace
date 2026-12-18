using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
public static class ModelCityChapterStitchBuild
{
    public static void Mac()
    {
        try {
            const string name="The Model City P2 One Room R09";
            if(PlayerSettings.productName!=name || PlayerSettings.usePlayerLog ||
               PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone)!=ModelCityChapterStitch.Identifier)
                throw new Exception("Unsafe build identifier or logs enabled");
            string root=Directory.GetParent(Application.dataPath).FullName;
            string dir=Path.Combine(root,"Build");
            Directory.CreateDirectory(dir);
            var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{"Assets/ModelCityP0/ModelCity_P0.unity","Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity"},
                locationPathName=Path.Combine(dir,name+".app"),target=BuildTarget.StandaloneOSX
            });
            if(result.summary.result!=BuildResult.Succeeded)throw new Exception(result.summary.result.ToString());
            AssetDatabase.ExportPackage(new[]{"Assets/ModelCityP0","Assets/ModelCityQ05","Assets/ModelCityQ06",
                                               "Assets/ModelCityQ056","Assets/ModelCityStitch","Assets/ModelCityQ07","Assets/ModelCityQ08","Assets/ModelCityQ09","Assets/ModelCityQ10","Assets/ModelCityBeyond"},
                                        Path.Combine(dir,"ModelCityChapterStitch.unitypackage"),ExportPackageOptions.Recurse);
            EditorApplication.Exit(0);
        } catch(Exception e) {Debug.LogException(e);EditorApplication.Exit(71);}
    }
}
