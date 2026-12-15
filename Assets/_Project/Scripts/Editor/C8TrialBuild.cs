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

        [MenuItem("NULL SPACE/Levels/C8 P1/Build Mac")]
        public static void BuildMountain() => Build(false,true);
        public static void BuildMountainCapture() => Build(true,true);

        [MenuItem("NULL SPACE/Levels/C8 P2/Build Mac")]
        public static void BuildLake() => Build(false,true,true);
        public static void BuildLakeCapture() => Build(true,true,true);

        public static void BuildSpanCapture() => Build(true,true,true,true);

        [MenuItem("NULL SPACE/Levels/C8 P3/Build Mac")]
        public static void BuildGarden() => Build(false,garden:true);
        public static void BuildGardenCapture() => Build(true,garden:true);

        [MenuItem("NULL SPACE/Levels/C8 P4/Build Mac")]
        public static void BuildFirstPlay() => Build(false,firstPlay:true);
        public static void BuildFirstPlayCapture() => Build(true,firstPlay:true);

        [MenuItem("NULL SPACE/Levels/C8 P20b/Build Mac")]
        public static void BuildArtTrial() => Build(false,artTrial:true);

        // Same campaign scene and save handling, with capture hooks only in the probe player.
        public static void BuildCampaignCapture()
        {
            var timing = PlayerSettings.enableFrameTimingStats;
            try
            {
                PlayerSettings.enableFrameTimingStats = true;
                BuildTimedProbe();
            }
            finally { PlayerSettings.enableFrameTimingStats = timing; }
        }

        static void BuildTimedProbe()
        {
            var scene = LevelSceneGenerator.GenerateOne(NullSpace.Playtests.C8Trial.LevelId);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { scene, LevelSceneGenerator.MainMenuScenePath },
                locationPathName = "Builds/C8P5Art/Probe.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.CompressWithLz4,
                extraScriptingDefines = new[] { "C8_TRIAL_CAPTURE" }
            });
            if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0)
                throw new InvalidOperationException(report.summary.result.ToString());
        }

        static void Build(bool capture, bool mountain = false, bool lake = false, bool probe = false,
            bool garden = false, bool firstPlay = false, bool artTrial = false)
        {
            if (artTrial) C8P0aBuilder.GenerateArtTrial();
            else if (firstPlay) C8P0aBuilder.GenerateFirstPlay();
            else if (garden) C8P0aBuilder.GenerateGarden();
            else if (probe) C8P0aBuilder.GenerateSpan();
            else if (lake) C8P0aBuilder.GenerateLake();
            else if (mountain) C8P0aBuilder.GenerateMountain();
            else C8P0aBuilder.GenerateTrial();
            var target = NamedBuildTarget.Standalone;
            string product = PlayerSettings.productName;
            string identifier = PlayerSettings.GetApplicationIdentifier(target);
            var arch = UnityEditor.OSXStandalone.UserBuildSettings.architecture;
            var backend = PlayerSettings.GetScriptingBackend(target);
            var folder = (artTrial ? "Builds/C8P20b/" : firstPlay ? "Builds/C8P4/" : garden ? "Builds/C8P3/" : lake ? "Builds/C8P2/" : mountain ? "Builds/C8P1/" : "Builds/C8P0c/") + (capture ? "QA" : "Mac");
            Directory.CreateDirectory(folder);
            try
            {
                PlayerSettings.productName = artTrial ? "Borrowed Garden P20b" : capture ? "C8 Trial Capture" : firstPlay ? "Borrowed Garden P4" : garden ? "Borrowed Garden" : lake ? "Borrowed Lake" : mountain ? "Borrowed Mountain" : "Borrowed Scenery";
                PlayerSettings.SetApplicationIdentifier(target, artTrial ? "com.nullspace.c8p51" : capture ? "com.nullspace.c8capture" : firstPlay ? "com.nullspace.c8p4" : garden ? "com.nullspace.c8p3" : lake ? "com.nullspace.c8p2" : mountain ? "com.nullspace.c8p1" : "com.nullspace.c8p0c");
                PlayerSettings.SetScriptingBackend(target,ScriptingImplementation.Mono2x);
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { artTrial ? C8P0aBuilder.ArtTrialPath : firstPlay ? C8P0aBuilder.FirstPlayScenePath : garden ? C8P0aBuilder.GardenScenePath : probe ? C8P0aBuilder.SpanScenePath : lake ? C8P0aBuilder.LakeScenePath : mountain ? C8P0aBuilder.MountainScenePath : C8P0aBuilder.TrialScenePath },
                    locationPathName = $"{folder}/{PlayerSettings.productName}.app",
                    target = BuildTarget.StandaloneOSX,
                    options = BuildOptions.CompressWithLz4,
                    extraScriptingDefines = artTrial ? new[] { "C8_PUBLIC_TRIAL" } : capture ? new[] { "C8_TRIAL_CAPTURE" } : Array.Empty<string>()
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
