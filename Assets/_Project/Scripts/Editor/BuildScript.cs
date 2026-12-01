using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// CLI: -executeMethod NullSpace.EditorTools.BuildScript.BuildMacOS [-developmentBuild] [-buildOutput &lt;path.app&gt;]
    ///      -executeMethod NullSpace.EditorTools.BuildScript.BuildWindows [-developmentBuild] [-buildOutput &lt;path.exe&gt;]
    /// Regenerates level scenes from JSON first so the build always reflects the data.
    /// Stops before building (exit code 1) when <see cref="BuildSceneGuard"/> finds a problem in those scenes.
    /// </summary>
    public static class BuildScript
    {
        public const string MacOutputPath = "Builds/macOS/NullSpace.app";
        public const string DevelopmentOutputPath = "Builds/macOS-dev/NullSpace.app";
        public const string WindowsOutputPath = "Builds/Windows/NullSpace/NullSpace.exe";
        public const string WindowsDevelopmentOutputPath = "Builds/Windows-dev/NullSpace/NullSpace.exe";

        [MenuItem("NULL SPACE/Build macOS")]
        public static void BuildMacOSMenu() => BuildMacOS(exitOnFinish: false);

        public static void BuildMacOS() => BuildMacOS(exitOnFinish: Application.isBatchMode);

        static void BuildMacOS(bool exitOnFinish) => Build(BuildTarget.StandaloneOSX, exitOnFinish);

        [MenuItem("NULL SPACE/Build Windows")]
        public static void BuildWindowsMenu() => Build(BuildTarget.StandaloneWindows64, exitOnFinish: false);

        /// <summary>Windows x64 player, cross-built on the Mac (Mono; Issue #9: not yet tested on a Windows machine).</summary>
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, exitOnFinish: Application.isBatchMode);

        static void Build(BuildTarget target, bool exitOnFinish)
        {
            int exitCode = 1;
            try
            {
                BuildSceneGuard.GenerateAndCheck(); // throws, so a scene with a lost reference is never built

                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                if (target == BuildTarget.StandaloneOSX)
                    UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;
                bool windows = target == BuildTarget.StandaloneWindows64;

                // -developmentBuild (opt-in, profiling / probes): Development player next to the release one, so a
                // profiling build never replaces the build being play-tested.
                string[] args = Environment.GetCommandLineArgs();
                bool development = args.Contains("-developmentBuild");
                // -buildOutput: build somewhere else (e.g. a size comparison), so a play-test running from
                // Builds/macOS is not replaced underneath.
                int outIndex = Array.IndexOf(args, "-buildOutput");
                string output = outIndex >= 0 && outIndex + 1 < args.Length ? args[outIndex + 1]
                    : windows ? (development ? WindowsDevelopmentOutputPath : WindowsOutputPath)
                    : development ? DevelopmentOutputPath : MacOutputPath;
                var options = new BuildPlayerOptions
                {
                    scenes = PlayerScenes(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path), development),
                    locationPathName = output,
                    target = target,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = PlayerOptions(development),
                };
                if (options.scenes.Length == 0)
                    throw new InvalidOperationException("No scenes in build settings.");

                Debug.Log($"[BuildScript] {target} {(development ? "Development" : "Release")}: {options.scenes.Length} scenes" +
                          (development ? "" : " (sandboxes left out)"));
                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;
                Debug.Log($"[BuildScript] {summary.result}: {summary.outputPath} " +
                          $"({summary.totalSize / (1024f * 1024f):F1} MB, {summary.totalTime.TotalSeconds:F0}s, " +
                          $"{summary.totalErrors} errors, {summary.totalWarnings} warnings)");
                // A "Succeeded" build with errors in the report is not usable: a dirty Library once produced
                // thousands of TypeDB errors and a corrupt level0 that crashed on launch (CLAUDE.md, known pitfalls).
                exitCode = summary.result == BuildResult.Succeeded && summary.totalErrors == 0 ? 0 : 1;
                if (summary.result == BuildResult.Succeeded && summary.totalErrors > 0)
                    Debug.LogError($"[BuildScript] Build reported {summary.totalErrors} errors; treating it as failed. " +
                                   "If they are 'TypeDB ... already registered', reimport the Library.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }

            if (exitOnFinish)
                EditorApplication.Exit(exitCode);
        }

        /// <summary>
        /// Release players are LZ4HC-compressed: the data is mostly flat BC blocks and scene data (300.9 → 165.4 MB,
        /// level loads unchanged at about 0.1 s). Development builds stay uncompressed so profiling / probe builds are
        /// as fast to produce as possible.
        /// </summary>
        public static BuildOptions PlayerOptions(bool development) =>
            development ? BuildOptions.Development : BuildOptions.CompressWithLz4HC;

        /// <summary>Scenes whose name starts with this are mechanism sandboxes: Editor, tests and Development builds only.</summary>
        public const string SandboxPrefix = "Sandbox_";

        /// <summary>
        /// The scenes a player build contains, in Build Settings order. Release leaves out the sandboxes (and so every
        /// asset only they use, e.g. Art/Compiled/Sandbox_Paper_01); MainMenu, the chapter levels and Prototype_01 (the
        /// last run of the chained <c>-autoplay</c> acceptance) stay. Development builds keep everything, so
        /// <c>-level Sandbox_X</c> still works there.
        /// </summary>
        public static string[] PlayerScenes(IEnumerable<string> buildSettingsScenes, bool development) =>
            buildSettingsScenes.Where(p => development || !IsSandbox(p)).ToArray();

        public static bool IsSandbox(string scenePath) =>
            Path.GetFileNameWithoutExtension(scenePath).StartsWith(SandboxPrefix, StringComparison.Ordinal);
    }
}
