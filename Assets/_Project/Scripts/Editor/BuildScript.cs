using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// CLI: -executeMethod NullSpace.EditorTools.BuildScript.BuildMacOS [-developmentBuild] [-buildOutput &lt;path.app&gt;]
    ///      -executeMethod NullSpace.EditorTools.BuildScript.BuildWindows [-developmentBuild] [-buildOutput &lt;path.exe&gt;]
    ///      [-buildVersion &lt;v&gt;] (default: yyyy.MM.dd.HHmm-&lt;commit&gt;[-dirty], written to version.txt beside the player)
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
            string projectVersion = PlayerSettings.bundleVersion;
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

                // Every build carries its own version (UpdateCheck compares it with the one pushed to itch); the
                // project setting is put back afterwards so ProjectSettings.asset does not change with each build.
                int versionIndex = Array.IndexOf(args, "-buildVersion");
                string version = versionIndex >= 0 && versionIndex + 1 < args.Length ? args[versionIndex + 1]
                    : StampVersion(DateTime.UtcNow, GitCommit(), GitDirty());
                PlayerSettings.bundleVersion = version;

                // For paired release checks, both players must use the very same guarded scenes and version.
                int second = Array.IndexOf(args, "-alsoBuildWindows");
                if (second >= 0 && (windows || second + 1 >= args.Length ||
                    !args[second + 1].EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("BuildMacOS -alsoBuildWindows requires a separate .exe path.");
                exitCode = WritePlayer(options, development, version);
                if (exitCode == 0 && second >= 0)
                {
                    options.target = BuildTarget.StandaloneWindows64;
                    options.locationPathName = args[second + 1];
                    exitCode = WritePlayer(options, development, version);
                }
            }
            catch (Exception e)
            {
                exitCode = 1;
                Debug.LogException(e);
            }
            finally
            {
                PlayerSettings.bundleVersion = projectVersion;
            }

            if (exitOnFinish)
                EditorApplication.Exit(exitCode);
        }

        static int WritePlayer(BuildPlayerOptions options, bool development, string version)
        {
            Debug.Log($"[BuildScript] {options.target} {(development ? "Development" : "Release")}: {options.scenes.Length} scenes" +
                      (development ? "" : " (sandboxes left out)"));
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log($"[BuildScript] {summary.result}: {summary.outputPath} " +
                      $"({summary.totalSize / (1024f * 1024f):F1} MB, {summary.totalTime.TotalSeconds:F0}s, " +
                      $"{summary.totalErrors} errors, {summary.totalWarnings} warnings)");
            // A "Succeeded" build with errors in the report is not usable: a dirty Library once produced
            // thousands of TypeDB errors and a corrupt level0 that crashed on launch (CLAUDE.md, known pitfalls).
            int exitCode = summary.result == BuildResult.Succeeded && summary.totalErrors == 0 ? 0 : 1;
            if (exitCode == 0)
            {
                // Next to the player (not inside what gets pushed): Tools/publish_itch.sh hands it to butler.
                string versionFile = VersionFilePath(options.locationPathName, options.target == BuildTarget.StandaloneWindows64);
                File.WriteAllText(versionFile, version + "\n");
                Debug.Log($"[BuildScript] version {version} -> {versionFile}");
            }
            if (summary.result == BuildResult.Succeeded && summary.totalErrors > 0)
                Debug.LogError($"[BuildScript] Build reported {summary.totalErrors} errors; treating it as failed. " +
                               "If they are 'TypeDB ... already registered', reimport the Library.");
            return exitCode;
        }

        /// <summary>
        /// The build's version: <c>yyyy.MM.dd.HHmm-&lt;commit&gt;</c> (UTC), plus <c>-dirty</c> when tracked files had
        /// uncommitted changes. The fixed-width date part is what <see cref="NullSpace.Core.UpdateCheck.IsNewer"/> orders.
        /// </summary>
        public static string StampVersion(DateTime utc, string commit, bool dirty) =>
            utc.ToString("yyyy.MM.dd.HHmm", System.Globalization.CultureInfo.InvariantCulture)
            + "-" + (string.IsNullOrEmpty(commit) ? "nogit" : commit) + (dirty ? "-dirty" : "");

        /// <summary>Windows: <c>Builds/Windows/version.txt</c> (beside the NullSpace folder); macOS: beside the .app.</summary>
        public static string VersionFilePath(string output, bool windows)
        {
            string folder = Path.GetDirectoryName(output);
            if (windows) folder = Path.GetDirectoryName(folder);
            return Path.Combine(string.IsNullOrEmpty(folder) ? "." : folder, "version.txt");
        }

        static string GitCommit() => RunGit("rev-parse --short=8 HEAD");

        static bool GitDirty() => !string.IsNullOrEmpty(RunGit("status --porcelain --untracked-files=no"));

        static string RunGit(string arguments)
        {
            try
            {
                var info = new System.Diagnostics.ProcessStartInfo("git", arguments)
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Directory.GetCurrentDirectory(),
                };
                using var process = System.Diagnostics.Process.Start(info);
                string text = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit(10000);
                return process.ExitCode == 0 ? text : null;
            }
            catch (Exception)
            {
                return null;
            }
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
            buildSettingsScenes.Where(p => development || (!IsSandbox(p) && Published(p))).ToArray();

        // A limited playtest can omit either chapter. Keep the menu backdrops and test prototype.
        static bool Published(string path)
        {
            string id = Path.GetFileNameWithoutExtension(path);
            return id != OperaSanctuaryProgress.Opera && id != OperaSanctuaryProgress.Street
                && id != Playtests.C8Trial.LevelId && id != TideCampaign.LevelId || LevelSequence.Contains(id);
        }

        public static bool IsSandbox(string scenePath) =>
            Path.GetFileNameWithoutExtension(scenePath).StartsWith(SandboxPrefix, StringComparison.Ordinal);
    }
}
