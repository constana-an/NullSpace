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
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            if (context.BuildPlayerOptions.extraScriptingDefines?.Contains("NULLSPACE_OPERA_REVIEW") == true)
                context.AddAdditionalPathToStreamingAssets("Assets/_Project/Art/ParadoxSanctuary/V10_3/UnityRoute.json", "OperaReviewRoute.json");
        }

        // -executeMethod NullSpace.EditorTools.OperaChapterReviewBuild.Build -operaBuild <path.app>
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
                scenes = scenes.Distinct().ToArray(), target = BuildTarget.StandaloneOSX,
                locationPathName = args[index + 1], options = BuildOptions.CompressWithLz4,
                extraScriptingDefines = new[] { "NULLSPACE_OPERA_REVIEW" }
            }).summary;
            if (result.result != BuildResult.Succeeded || result.totalErrors != 0)
                throw new InvalidOperationException($"Opera chapter build {result.result}, errors={result.totalErrors}");
            UnityEngine.Debug.Log($"OPERA_REVIEW_BUILD first={opera} bytes={result.totalSize}");
        }
    }
}
