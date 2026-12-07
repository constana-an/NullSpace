using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Audio;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// S8C: builds <see cref="AssetPath"/> from the frozen §2 mapping of Documentation/Architecture/S8C_Audio_Design.md,
    /// using only files that exist under Assets/ThirdParty/Kenney*. Synthetic ids appear as rows with empty lists so
    /// the bank documents intent for the SoundBankTests audit. Called from
    /// <see cref="LevelSceneGenerator.GenerateAll"/> (a clean clone must survive generate → test → build) and
    /// standalone: -executeMethod NullSpace.EditorTools.SoundBankBuilder.BuildBatch.
    /// </summary>
    public static class SoundBankBuilder
    {
        public const string AssetPath = "Assets/_Project/Resources/SO_SoundBank.asset";
        const string Impact = "Assets/ThirdParty/KenneyImpactSounds";
        const string SciFi = "Assets/ThirdParty/KenneySciFiSounds";
        const string Interface = "Assets/ThirdParty/KenneyInterfaceSounds";
        const string UiAudio = "Assets/ThirdParty/KenneyUiAudio";
        const string RpgAudio = "Assets/ThirdParty/KenneyRpgAudio";
        const string VscoAudio = "Assets/ThirdParty/Vsco2Ce";
        const string Steam = "Assets/ThirdParty/OgaSteamHisses";
        const string Ice = "Assets/ThirdParty/OgaIceShatters";
        const string Water = "Assets/ThirdParty/OgaWaterSplashes";
        const string WaterLoops = "Assets/ThirdParty/OgaWaterLoops";
        const string WoodMetal = "Assets/ThirdParty/OgaWoodMetalSfx";

        [MenuItem("NULL SPACE/Build Sound Bank")]
        public static void BuildMenu()
        {
            Build();
            Debug.Log($"[SoundBankBuilder] built {AssetPath}");
        }

        /// <summary>Standalone batch entry point; exits with code 1 on failure.</summary>
        public static void BuildBatch()
        {
            try
            {
                Build();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static SO_SoundBank Build()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SO_SoundBank>(AssetPath);
            if (bank == null)
            {
                bank = ScriptableObject.CreateInstance<SO_SoundBank>();
                AssetDatabase.CreateAsset(bank, AssetPath);
            }
            bank.entries.Clear();
            foreach ((SoundId id, string[] paths) in Mapping())
            {
                var entry = new SoundBankEntry { id = id };
                foreach (string path in paths)
                {
                    if (!File.Exists(path))
                        throw new FileNotFoundException($"[SoundBankBuilder] mapped clip is missing: {path}", path);
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (clip == null)
                        throw new InvalidDataException($"[SoundBankBuilder] mapped asset is not an AudioClip: {path}");
                    entry.paths.Add(path);
                    entry.clips.Add(clip);
                }
                bank.entries.Add(entry);
            }
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
            return bank;
        }

        static IEnumerable<(SoundId id, string[] paths)> Mapping()
        {
            // Contract §2 table. "另一个序号" picks a different fixed variant than the sibling id uses.
            yield return (SoundId.FootstepConcrete, Range(Impact, "footstep_concrete_", 0, 4));
            yield return (SoundId.LandSoft, Range(Impact, "impactSoft_heavy_", 0, 2));
            yield return (SoundId.RotateStart, Range(Impact, "impactMetal_heavy_", 0, 1));
            yield return (SoundId.RotateSettle, Range(Impact, "impactPlate_heavy_", 0, 2));
            yield return (SoundId.RotateLoop, Range(SciFi, "engineCircular_", 0, 2)); // loop boundary is not seamless: SoundPlayer crossfades
            yield return (SoundId.ConnectSelect, Files(Interface, "select_001"));
            yield return (SoundId.ConnectCommit, Range(SciFi, "forceField_", 0, 4));
            yield return (SoundId.ConnectSeal, Range(SciFi, "doorClose_", 0, 2));
            yield return (SoundId.Reject, Files(Interface, "error_001"));
            yield return (SoundId.TraverseStart, Range(SciFi, "doorOpen_", 0, 2));
            yield return (SoundId.TraversePass, Files(SciFi, "forceField_004")); // another index than the commit resonance
            yield return (SoundId.TraverseArrive, Files(Impact, "impactPlate_medium_000"));
            yield return (SoundId.BoxContact, Range(Impact, "impactPlate_light_", 0, 2));
            yield return (SoundId.BoxScrape, Array.Empty<string>());            // synthesised band-passed noise
            yield return (SoundId.BoxLand, Range(Impact, "impactSoft_heavy_", 0, 2));
            yield return (SoundId.PlatePress, Files(Impact, "impactPlate_light_002")); // another index than BoxContact's rotation
            yield return (SoundId.PlateRelease, Files(Impact, "impactPlate_medium_001"));
            yield return (SoundId.UiHover, Files(Interface, "select_001"));
            yield return (SoundId.UiConfirm, Files(Interface, "confirmation_001"));
            yield return (SoundId.UiTick, Files(UiAudio, "click3"));
            yield return (SoundId.FallWind, Array.Empty<string>());             // existing FallFeedback synthesis
            yield return (SoundId.AmbientDrone, Array.Empty<string>());         // synthesised drone (no melody)
            yield return (SoundId.AmbientWind, Array.Empty<string>());          // synthesised wind bed
            yield return (SoundId.MonumentBell, Range(Impact, "impactBell_heavy_", 0, 1));
            yield return (SoundId.MonumentStone, Range(Impact, "impactMining_", 0, 2));
            yield return (SoundId.MonumentStar, Range(Impact, "impactGlass_light_", 0, 2));
            yield return (SoundId.MonumentBrass, Range(Impact, "impactMetal_light_", 0, 2));
            yield return (SoundId.MonumentLatch, Files(RpgAudio, "metal_click", "metal_latch"));
            yield return (SoundId.MonumentCreak, Files(RpgAudio, "creak_1", "creak_2", "creak_3"));
            yield return (SoundId.MonumentPianoA3, Wav(VscoAudio, "vsco_piano_A3"));
            yield return (SoundId.MonumentPianoA4, Wav(VscoAudio, "vsco_piano_A4"));
            yield return (SoundId.MonumentHarpD4, Wav(VscoAudio, "vsco_harp_D4"));
            yield return (SoundId.MonumentHarpA4, Wav(VscoAudio, "vsco_harp_A4"));
            yield return (SoundId.MonumentCelloD2, Wav(VscoAudio, "vsco_cello_D2"));
            yield return (SoundId.MonumentCelloA2, Wav(VscoAudio, "vsco_cello_A2"));
            yield return (SoundId.MonumentOrganC3, Wav(VscoAudio, "vsco_organ_C3"));
            yield return (SoundId.MonumentOrganFs3, Wav(VscoAudio, "vsco_organ_Fs3"));
            yield return (SoundId.MonumentTubularBell, Wav(VscoAudio, "vsco_bell_G4"));
            yield return (SoundId.MonumentBowedCymbal, Wav(VscoAudio, "vsco_bowed_cymb"));
            // 2026-12-02 audio line: surface footsteps, ch6 steam / ice, ch1–3 chamber instruments.
            yield return (SoundId.FootstepCarpet, Range(Impact, "footstep_carpet_", 0, 4));
            yield return (SoundId.FootstepWood, Range(Impact, "footstep_wood_", 0, 4));
            yield return (SoundId.FootstepMetal, Wavs(WoodMetal, "footstep_metal_", 0, 3));
            yield return (SoundId.FootstepSnow, Range(Impact, "footstep_snow_", 0, 4));
            yield return (SoundId.FootstepWater, Wavs(Water, "footstep_water_", 0, 3));
            yield return (SoundId.FootstepGrass, Range(Impact, "footstep_grass_", 0, 4));
            yield return (SoundId.FootstepStone, Range(Impact, "footstep_concrete_", 0, 4)); // pitched down at play time
            yield return (SoundId.FootstepIce, Range(Impact, "footstep_concrete_", 0, 4));   // pitched up, quieter
            yield return (SoundId.SteamHiss, Wav(Steam, "steam_hiss_loop"));
            yield return (SoundId.IceCreak, Wavs(WoodMetal, "ice_creak_", 0, 1));
            yield return (SoundId.IceDrip, Wav(Water, "ice_drip_0"));
            yield return (SoundId.IceCrash, Wavs(Ice, "ice_crash_", 0, 1));
            yield return (SoundId.IceCrackle, Wav(Ice, "ice_crackle_0"));
            yield return (SoundId.ChamberGlockG5, Wav(VscoAudio, "vsco_glock_G5"));
            yield return (SoundId.ChamberGlockC6, Wav(VscoAudio, "vsco_glock_C6"));
            yield return (SoundId.ChamberMarimbaF4, Wav(VscoAudio, "vsco_marimba_F4"));
            yield return (SoundId.ChamberMarimbaC5, Wav(VscoAudio, "vsco_marimba_C5"));
            yield return (SoundId.ChamberFluteA4, Wav(VscoAudio, "vsco_flute_A4"));
            yield return (SoundId.ChamberFluteE5, Wav(VscoAudio, "vsco_flute_E5"));
            yield return (SoundId.ChamberClarinetD4, Wav(VscoAudio, "vsco_clarinet_D4"));
            yield return (SoundId.ChamberClarinetAs4, Wav(VscoAudio, "vsco_clarinet_As4"));
            yield return (SoundId.ChamberPizzD4, Wav(VscoAudio, "vsco_pizz_D4"));
            yield return (SoundId.ChamberPizzC5, Wav(VscoAudio, "vsco_pizz_C5"));
            yield return (SoundId.OnsenWater, Wav(WaterLoops, "onsen_water_loop"));
        }

        static string[] Range(string directory, string prefix, int first, int last) =>
            Enumerable.Range(first, last - first + 1)
                      .Select(i => $"{directory}/{prefix}{i:D3}.ogg")
                      .ToArray();

        static string[] Files(string directory, params string[] names) =>
            names.Select(n => $"{directory}/{n}.ogg").ToArray();

        static string[] Wav(string directory, string name) =>
            new[] { $"{directory}/{name}.wav" };

        static string[] Wavs(string directory, string prefix, int first, int last) =>
            Enumerable.Range(first, last - first + 1).Select(i => $"{directory}/{prefix}{i}.wav").ToArray();

        // --- Development build (S8C acceptance: the [Audio] play log lines are Development-builds-only) -------------

        public const string MacDevOutputPath = "Builds/macOS-Dev/NullSpace.app";

        /// <summary>Batch entry: same macOS build as <see cref="BuildScript.BuildMacOS"/> but Development (Debug).</summary>
        public static void BuildDevelopmentMacOSBatch()
        {
            int exitCode = 1;
            try
            {
                LevelSceneGenerator.GenerateAll(force: true); // builds always generate
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;
                var options = new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = MacDevOutputPath,
                    target = BuildTarget.StandaloneOSX,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.Development,
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;
                Debug.Log($"[SoundBankBuilder] Dev build {summary.result}: {summary.outputPath} " +
                          $"({summary.totalErrors} errors, {summary.totalWarnings} warnings)");
                exitCode = summary.result == BuildResult.Succeeded && summary.totalErrors == 0 ? 0 : 1;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            EditorApplication.Exit(exitCode);
        }
    }
}
