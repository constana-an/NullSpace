using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace NullSpace.EditorTools
{
    public sealed class OperaChapterReviewBuild : BuildPlayerProcessor
    {
        internal static bool IsFirstPlayBuild
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                return args.Contains("-operaBuild") && !args.Contains("-operaBackstage");
            }
        }

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            if (context.BuildPlayerOptions.extraScriptingDefines?.Contains("NULLSPACE_OPERA_REVIEW") == true)
                context.AddAdditionalPathToStreamingAssets("Assets/_Project/Art/ParadoxSanctuary/V10_3/UnityRoute.json", "OperaReviewRoute.json");
        }

        // Two campaign scenes, standard player code. Use -tour shots with a separate tour save.
        public static void BuildLightingProbe()
        {
            var args = Environment.GetCommandLineArgs();
            var folder = args.Contains("-operaP19") ? "Builds/OperaP19" : args.Contains("-operaP18") ? "Builds/OperaP18" : args.Contains("-operaP16") ? "Builds/OperaP16" : args.Contains("-operaP14") ? "Builds/OperaP14" : args.Contains("-operaP13") ? "Builds/OperaP13" : args.Contains("-operaP12") ? "Builds/OperaP12" :
                args.Contains("-operaP11R") ? "Builds/OperaP11R" : "Builds/OperaP11";
            string scene = LevelSceneGenerator.GenerateOne("Level_C7_Opera");
            LevelSceneFingerprint.DumpScenes(new[] { scene }, folder);
            var overlaps = CoplanarFaceCheck.Find(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            if (overlaps.Count > 0) throw new InvalidOperationException(string.Join("\n", overlaps));
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { scene, ParadoxCampaignScene.Path },
                target = BuildTarget.StandaloneOSX,
                locationPathName = folder + "/Probe.app",
                options = BuildOptions.CompressWithLz4
            }).summary;
            if (result.result != BuildResult.Succeeded || result.totalErrors != 0)
                throw new InvalidOperationException($"Opera probe {result.result}, errors={result.totalErrors}");
        }

        // Add -operaBackstage for the optional scenery and its separate save.
        // -executeMethod NullSpace.EditorTools.OperaChapterReviewBuild.Build -operaBuild <path.app | path.exe>
        public static void Build()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-operaBuild");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Expected -operaBuild <path.app>");
            string opera = LevelSceneGenerator.GenerateOne("Level_C7_Opera");
            ParadoxArcadeLamp.UpdateCampaign();
            var scenes = new List<string> { opera, ParadoxCampaignScene.Path, LevelSceneGenerator.MainMenuScenePath };
            scenes.AddRange(MenuBackdropScenes.ScenePaths());
            foreach (string path in scenes)
                if (!File.Exists(path)) throw new FileNotFoundException(path);
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = scenes.Distinct().ToArray(),
                // a path ending in .exe builds the same review player for Windows (local test copies)
                target = args[index + 1].EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    ? BuildTarget.StandaloneWindows64 : BuildTarget.StandaloneOSX,
                locationPathName = args[index + 1], options = BuildOptions.CompressWithLz4,
                extraScriptingDefines = args.Contains("-operaBackstage")
                    ? new[] { "NULLSPACE_OPERA_REVIEW", "NULLSPACE_OPERA_BACKSTAGE" }
                    : new[] { "NULLSPACE_OPERA_REVIEW" }
            }).summary;
            if (result.result != BuildResult.Succeeded || result.totalErrors != 0)
                throw new InvalidOperationException($"Opera chapter build {result.result}, errors={result.totalErrors}");
            UnityEngine.Debug.Log($"OPERA_REVIEW_BUILD first={opera} bytes={result.totalSize}");
        }
    }
}
