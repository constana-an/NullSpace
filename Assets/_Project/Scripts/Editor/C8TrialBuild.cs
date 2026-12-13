using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NullSpace.EditorTools
{
    public static class C8TrialBuild
    {
        [MenuItem("NULL SPACE/Levels/C8 P0c/Build Mac")]
        public static void BuildMac() => Build(false);
        public static void BuildCapture() => Build(true);

        static void Build(bool capture)
        {
            C8P0aBuilder.GenerateTrial();
            var target = NamedBuildTarget.Standalone;
            string product = PlayerSettings.productName;
            string identifier = PlayerSettings.GetApplicationIdentifier(target);
            var arch = UnityEditor.OSXStandalone.UserBuildSettings.architecture;
            var backend = PlayerSettings.GetScriptingBackend(target);
            var folder = capture ? "Builds/C8P0c/QA" : "Builds/C8P0c/Mac";
            Directory.CreateDirectory(folder);
            try
            {
                PlayerSettings.productName = capture ? "C8 Trial Capture" : "Borrowed Scenery";
                PlayerSettings.SetApplicationIdentifier(target, capture ? "com.nullspace.c8capture" : "com.nullspace.c8p0c");
                PlayerSettings.SetScriptingBackend(target,ScriptingImplementation.Mono2x);
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { C8P0aBuilder.TrialScenePath },
                    locationPathName = $"{folder}/{PlayerSettings.productName}.app",
                    target = BuildTarget.StandaloneOSX,
                    options = BuildOptions.CompressWithLz4,
                    extraScriptingDefines = capture ? new[] { "C8_TRIAL_CAPTURE" } : Array.Empty<string>()
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException(report.summary.result.ToString());
                Debug.Log($"[C8 trial] built {report.summary.outputPath}");
            }
            finally
            {
                PlayerSettings.productName = product;
                PlayerSettings.SetApplicationIdentifier(target,identifier);
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = arch;
                PlayerSettings.SetScriptingBackend(target,backend);
            }
        }
    }
}
