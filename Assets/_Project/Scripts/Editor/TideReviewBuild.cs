using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor.Rendering;
using UnityEngine.Rendering;
using System.Linq;
using NullSpace.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NullSpace.EditorTools
{
    // Only Garden uses Exp2 fog in the B15 scene list. It has no baked maps,
    // LOD blending, cookies or transparent Lit materials. Leave release alone.
    sealed class TideReviewVariants : IPreprocessShaders
    {
        internal static bool Active;
        public int callbackOrder => 10000;
        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (!Active) return;
            var fog = new ShaderKeyword("FOG_EXP2");
            if (shader.name == "NullSpace/SHD_C7_Prop" || shader.name == "NullSpace/Opera/CourtMasonry")
            {
                for (int i = data.Count-1; i >= 0; i--)
                    if (data[i].shaderKeywordSet.IsEnabled(fog)) data.RemoveAt(i);
                return;
            }
            if (shader.name != "Universal Render Pipeline/Lit" || snippet.passName != "ForwardLit") return;
            // PC_RPAsset is the only macOS quality level. Its four cascades use
            // _MAIN_LIGHT_SHADOWS_CASCADE instead of the single-map path.
            var unused = new[] { "LIGHTMAP_ON", "LOD_FADE_CROSSFADE", "_LIGHT_COOKIES", "_MAIN_LIGHT_SHADOWS" }
                .Select(name => new ShaderKeyword(name)).ToArray();
            var unusedLocal = new[] { "_SURFACE_TYPE_TRANSPARENT", "_SPECULARHIGHLIGHTS_OFF", "_ENVIRONMENTREFLECTIONS_OFF" }
                .Select(name => new ShaderKeyword(shader, name)).ToArray();
            int count = data.Count, retained = 0;
            for (int i = count-1; i >= 0; i--)
            {
                var set = data[i].shaderKeywordSet;
                if (!set.IsEnabled(fog)) continue;
                if (unused.Any(k => set.IsEnabled(k)) || unusedLocal.Any(k => set.IsEnabled(k))) data.RemoveAt(i);
                else retained++;
            }
            if (count > data.Count && retained == 0) throw new BuildFailedException("No Garden fog variants");
            Debug.Log($"ATT_P12_VARIANTS {snippet.shaderType} {count} -> {data.Count} exp2={retained}");
        }
    }

    public static class TideReviewBuild
    {
        // Run in a disposable build copy. The acceptance player gets a separate
        // preferences domain and an isolated QA entry compiled out of release.
        public static void Build()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Batch build only");
            ChaptersValidation.Validate();
            var scenes = BuildScript.PlayerScenes(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path), false);
            var ids = scenes.Select(Path.GetFileNameWithoutExtension).ToArray();
            if (!ids.Take(1 + LevelSequence.Levels.Count).SequenceEqual(new[] { LevelSequence.MainMenuScene }.Concat(LevelSequence.Levels))
                || scenes.Count(p => p == TideCampaign.ScenePath) != 1 || scenes.Any(p => !File.Exists(p)))
                throw new InvalidDataException("Main menu and chapter scene order");
            Directory.CreateDirectory("Builds");
            File.WriteAllLines("Builds/B15Scenes.txt", scenes);
            Debug.Log($"ATT_P12_SCENES {scenes.Length} levels={LevelSequence.Levels.Count} last={LevelSequence.Levels.Last()}");
            var name = PlayerSettings.productName;
            var target = NamedBuildTarget.Standalone;
            var id = PlayerSettings.GetApplicationIdentifier(target);
            var architecture = UnityEditor.OSXStandalone.UserBuildSettings.architecture;
            try
            {
                PlayerSettings.productName = "NULL SPACE B15";
                PlayerSettings.SetApplicationIdentifier(target, "com.nullspace.tidereview.b15");
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;
                TideReviewVariants.Active = true;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    target=BuildTarget.StandaloneOSX, scenes=scenes, locationPathName="Builds/NULL SPACE B15.app",
                    extraScriptingDefines = new[] { "ATT_P12_REVIEW" },
                    options = BuildOptions.CompressWithLz4
                });
                if (report.summary.result != BuildResult.Succeeded) throw new Exception("B15 build failed");
                Debug.Log("ATT_P12_BUILD "+report.summary.totalSize);
            }
            finally
            {
                TideReviewVariants.Active = false;
                PlayerSettings.productName = name;
                PlayerSettings.SetApplicationIdentifier(target,id);
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = architecture;
                AssetDatabase.SaveAssets();
            }
        }
    }
}
