using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

namespace NullSpace.Tests.EditMode
{
    public class LicenseRegisterTests
    {
        const string Register = "Documentation/ThirdPartyLicenses/README.md";
        // The approved selections, not every file potentially supplied by the upstream packs.
        static readonly string[][] Packs =
        {
            new[] { "KenneyInterfaceSounds", "Kenney Interface Sounds", "select_001|confirmation_001|error_001" },
            new[] { "KenneyImpactSounds", "Kenney Impact Sounds",
                "footstep_(concrete|carpet|grass|snow|wood)_00[0-4]|impactSoft_heavy_00[0-2]|impactPlate_(heavy|light)_00[0-2]|impactPlate_medium_00[01]|impactMetal_heavy_00[01]|impactBell_heavy_00[01]|impactMining_00[0-2]|impactGlass_light_00[0-2]|impactMetal_light_00[0-2]" },
            new[] { "KenneySciFiSounds", "Kenney Sci-fi Sounds",
                "forceField_00[0-4]|door(Close|Open)_00[0-2]|engineCircular_00[0-2]|spaceEngineLow_00[01]" },
            new[] { "KenneyUiAudio", "Kenney UI Audio", "click3|rollover[12]|switch1" },
            new[] { "KenneyRpgAudio", "Kenney RPG Audio", "creak_[1-3]|metal_click|metal_latch" },
            new[] { "Vsco2Ce", "VSCO-2 Community Edition",
                "vsco_(piano_A[34]|harp_(D|A)4|cello_(D|A)2|organ_(C|Fs)3|bell_G4|bowed_cymb|glock_(G5|C6)|marimba_(F4|C5)|flute_(A4|E5)|clarinet_(D4|As4)|pizz_(D4|C5))" },
            new[] { "OgaSteamHisses", "Steam release sounds", "steam_hiss_loop" },
            new[] { "OgaIceShatters", "Ice breaking/shattering", "ice_crash_[01]|ice_crackle_0" },
            new[] { "OgaWaterSplashes", "6 short water splashes", "footstep_water_[0-3]|ice_drip_0" },
            new[] { "OgaWoodMetalSfx", "100 CC0 metal and wood SFX", "footstep_metal_[0-3]|ice_creak_[01]" },
            new[] { "OgaWaterLoops", "40 CC0 water / splash / slime SFX", "onsen_water_loop" }
        };

        internal static void AssertRegisteredAudioPath(string path)
        {
            path = path.Replace('\\', '/');
            if (path == "Assets/_Project/Resources/C7_NightStreet.wav" ||
                Regex.IsMatch(path, @"\AAssets/ATTReview/P6/Sound/(Breeze|Drop|Horn|Latch|Linen|Quay|Spoon|Vault)\.wav\z"))
            {
                string entry = File.ReadLines(Register).Single(line => line.StartsWith("| " + path + " |", StringComparison.Ordinal));
                using var stream = File.OpenRead(path);
                using var hash = System.Security.Cryptography.SHA256.Create();
                string digest = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                StringAssert.Contains(digest, entry, "the registered original must match the shipped audio");
                return;
            }
            string[] pack = Packs.SingleOrDefault(p => path.StartsWith("Assets/ThirdParty/" + p[0] + "/", StringComparison.Ordinal));
            Assert.IsNotNull(pack, "audio outside the approved CC0 third-party directories: " + path);
            Assert.IsTrue(File.Exists(path), path);
            string row = File.ReadLines(Register).SingleOrDefault(line => line.StartsWith("| " + pack[1], StringComparison.Ordinal));
            Assert.IsNotNull(row, "missing license registration row for " + path);
            StringAssert.Contains("CC0", row);
            Assert.IsTrue(Regex.IsMatch(Path.GetFileNameWithoutExtension(path), "^(" + pack[2] + ")$"),
                "file outside the registered selection: " + path);
            // Check the row's selected-use column, including its abbreviated impactPlate family notation.
            string name = Path.GetFileNameWithoutExtension(path);
            string family = Regex.Replace(name, "_\\d+$", "");
            if (family.StartsWith("impactPlate_", StringComparison.Ordinal)) family = "impactPlate_heavy/light/medium";
            if (family.StartsWith("door", StringComparison.Ordinal)) family = "doorClose/doorOpen";
            Assert.IsTrue(row.Contains(name) || row.Contains(family), "no selected-use entry for " + path);
        }

        [Test]
        public void DistributionNotices_ContainEveryKenneyLicenseInFull()
        {
            string notices = Normalize(File.ReadAllText("Assets/StreamingAssets/ThirdPartyNotices.txt"));
            string[] directories = Directory.GetDirectories("Assets/ThirdParty")
                .Where(d => Packs.Any(p => string.Equals(Path.GetFileName(d), p[0], StringComparison.Ordinal)))
                .ToArray();
            Assert.IsNotEmpty(directories);
            foreach (string directory in directories)
            {
                string license = Path.Combine(directory, "License.txt");
                Assert.IsTrue(File.Exists(license), license);
                string original = Normalize(File.ReadAllText(license));
                Assert.IsNotEmpty(original, license);
                StringAssert.Contains(original, notices, "missing or altered license: " + license);
            }
        }

        [Test]
        public void Assets_ContainNoAudioOutsideRegisteredSelections()
        {
            string[] extensions = { ".ogg", ".wav", ".mp3", ".aif", ".aiff", ".flac", ".m4a", ".aac", ".wma", ".it", ".mod", ".s3m", ".xm" };
            string[] disk = Directory.GetFiles("Assets", "*", SearchOption.AllDirectories)
                .Where(path => extensions.Contains(Path.GetExtension(path).ToLowerInvariant())).ToArray();
            string[] imported = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();
            Assert.IsNotEmpty(disk, "audit must not silently pass an empty asset tree");
            foreach (string path in disk.Concat(imported).Distinct()) AssertRegisteredAudioPath(path);
        }

        static string Normalize(string text) => text.Replace("\r\n", "\n").Replace("\r", "\n").Trim();
    }
}
