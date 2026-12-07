using System;
using System.Linq;
using NullSpace.Audio;
using NullSpace.Player;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    /// <summary>2026-12-02: material footsteps (pure rules), the new bank rows, and steam / ice through the SoundBank.</summary>
    public class FootstepSurfaceTests
    {
        static FootstepSurface Classify(string name, string style = "Art_v2", string room = "Room_A", bool ice = false,
            bool water = false, bool snowRoom = false, FootstepSurface? tag = null) =>
            FootstepSurfaces.Classify(new FootstepSurfaces.Query(name, style, room, ice, water, snowRoom, tag));

        [TestCase("Floor", "Art_v2", FootstepSurface.Concrete)]
        [TestCase("Floor", "Comic_v2", FootstepSurface.Wood)]
        [TestCase("Floor", "Boullee_v1", FootstepSurface.Stone)]
        [TestCase("Floor", "SnowInn_v1", FootstepSurface.Wood)]
        [TestCase("Floor", "School_v1", FootstepSurface.Concrete)]
        [TestCase("Floor", null, FootstepSurface.Concrete)]
        [TestCase("Floor", "Greybox", FootstepSurface.Concrete)]
        public void StyleDefault_ForPlainFloors(string name, string style, FootstepSurface expected) =>
            Assert.AreEqual(expected, Classify(name, style));

        [Test]
        public void SchoolPlayground_IsGrass() => Assert.AreEqual(FootstepSurface.Grass, Classify("Floor", "School_v1", "Room_YARD"));

        [TestCase("Box_Big", FootstepSurface.Wood)]
        [TestCase("Box_Parcel_2", FootstepSurface.Wood)]
        [TestCase("Bridge_03", FootstepSurface.Wood)]
        [TestCase("PlatformSystem_Lift_1", FootstepSurface.Metal)]
        [TestCase("FloorHatch_B_02", FootstepSurface.Metal)]
        [TestCase("IceBlock_R_1", FootstepSurface.Ice)]
        [TestCase("Ice_R_3", FootstepSurface.Ice)]
        [TestCase("SnowBucket_2", FootstepSurface.Snow)]
        [TestCase("Tatami_04", FootstepSurface.Carpet)]
        [TestCase("WaterSolid_P1", FootstepSurface.Water)]
        [TestCase("MarbleStep", FootstepSurface.Stone)]
        public void ColliderNameKeyword_WinsOverStyle(string name, FootstepSurface expected) =>
            Assert.AreEqual(expected, Classify(name, "Comic_v2"));

        [TestCase("Device_Base")]
        [TestCase("Office_Floor")]
        [TestCase("Wall_North_0")]
        [TestCase("Membrane_A_01")]
        public void KeywordsOnlyAtWordStart_NoFalseHits(string name) =>
            Assert.IsNull(FootstepSurfaces.FromName(name), name);

        [Test]
        public void Priority_TagThenWaterThenIceThenSnowRoomThenName()
        {
            Assert.AreEqual(FootstepSurface.Carpet, Classify("IceBlock", water: true, ice: true, tag: FootstepSurface.Carpet), "tag wins");
            Assert.AreEqual(FootstepSurface.Water, Classify("Box_A", water: true, ice: true), "deep water");
            Assert.AreEqual(FootstepSurface.Ice, Classify("Floor", ice: true, snowRoom: true), "ice floor");
            Assert.AreEqual(FootstepSurface.Snow, Classify("Floor", "SnowInn_v1", snowRoom: true), "snow room floor");
            Assert.AreEqual(FootstepSurface.Wood, Classify("Box_A", "SnowInn_v1", snowRoom: true), "a box in a snow room is still a box");
            Assert.AreEqual(FootstepSurface.Snow, Classify(null, "SnowInn_v1", snowRoom: true), "unnamed ground in a snow room");
        }

        [Test]
        public void StyleOfLevel_ChapterFirst_ThenSandboxName()
        {
            Assert.AreEqual("Art_v2", FootstepSurfaces.StyleOfLevel("Level_01_Entry", "Art_v2"));
            Assert.AreEqual("SnowInn_v1", FootstepSurfaces.StyleOfLevel("Sandbox_SnowInn_Ice_01", null));
            Assert.AreEqual("Boullee_v1", FootstepSurfaces.StyleOfLevel("Sandbox_Boullee_02", null));
            Assert.IsNull(FootstepSurfaces.StyleOfLevel("Sandbox_Objects_01", null));
        }

        [Test]
        public void EverySurface_MapsToAnIdWithBankClips_AndASaneProfile()
        {
            foreach (FootstepSurface s in Enum.GetValues(typeof(FootstepSurface)))
            {
                SoundId id = FootstepSurfaces.SoundOf(s);
                Assert.IsTrue(id.ToString().StartsWith("Footstep"), s.ToString());
                Assert.IsTrue(SoundBank.HasClips(id), $"{s} → {id} has no bank clips (build the sound bank)");
                FootstepSurfaces.Profile(s, out float pitch, out float gain);
                Assert.That(pitch, Is.InRange(0.8f, 1.25f), s.ToString());
                Assert.That(gain, Is.InRange(0.6f, 1.1f), s.ToString());
            }
            Assert.AreEqual(Enum.GetValues(typeof(FootstepSurface)).Length,
                Enum.GetValues(typeof(FootstepSurface)).Cast<FootstepSurface>().Select(FootstepSurfaces.SoundOf).Distinct().Count(),
                "one id per surface");
        }

        [Test]
        public void TagOnAncestor_IsFound()
        {
            var root = new GameObject("Rug");
            var child = new GameObject("Collider");
            try
            {
                child.transform.SetParent(root.transform);
                root.AddComponent<FootstepSurfaceTag>().surface = FootstepSurface.Carpet;
                BoxCollider box = child.AddComponent<BoxCollider>();
                Assert.AreEqual(FootstepSurface.Carpet, FootstepSurfaces.TagOf(box));
                Assert.IsNull(FootstepSurfaces.TagOf(null));
            }
            finally { Object.DestroyImmediate(root); }
        }

        // --- the new bank rows ----------------------------------------------------------------------------------

        [TestCase(SoundId.FootstepCarpet, 5)]
        [TestCase(SoundId.FootstepWood, 5)]
        [TestCase(SoundId.FootstepMetal, 4)]
        [TestCase(SoundId.FootstepSnow, 5)]
        [TestCase(SoundId.FootstepWater, 4)]
        [TestCase(SoundId.FootstepGrass, 5)]
        [TestCase(SoundId.FootstepStone, 5)]
        [TestCase(SoundId.FootstepIce, 5)]
        [TestCase(SoundId.SteamHiss, 1)]
        [TestCase(SoundId.IceCreak, 2)]
        [TestCase(SoundId.IceDrip, 1)]
        [TestCase(SoundId.IceCrash, 2)]
        [TestCase(SoundId.IceCrackle, 1)]
        [TestCase(SoundId.ChamberGlockG5, 1)]
        [TestCase(SoundId.ChamberGlockC6, 1)]
        [TestCase(SoundId.ChamberMarimbaF4, 1)]
        [TestCase(SoundId.ChamberMarimbaC5, 1)]
        [TestCase(SoundId.ChamberFluteA4, 1)]
        [TestCase(SoundId.ChamberFluteE5, 1)]
        [TestCase(SoundId.ChamberClarinetD4, 1)]
        [TestCase(SoundId.ChamberClarinetAs4, 1)]
        [TestCase(SoundId.ChamberPizzD4, 1)]
        [TestCase(SoundId.ChamberPizzC5, 1)]
        [TestCase(SoundId.OnsenWater, 1)]
        public void NewBankRow_HasRegisteredCc0Clips(SoundId id, int count)
        {
            SO_SoundBank bank = AssetDatabase.LoadAssetAtPath<SO_SoundBank>("Assets/_Project/Resources/SO_SoundBank.asset");
            SoundBankEntry entry = bank.Find(id);
            Assert.IsNotNull(entry, id.ToString());
            Assert.AreEqual(count, entry.clips.Count(c => c != null), id.ToString());
            foreach (string path in entry.paths) LicenseRegisterTests.AssertRegisteredAudioPath(path);
        }

        [Test]
        public void ImportSettings_ShortSfxMonoDecompressed_InstrumentsStereo()
        {
            foreach (string dir in new[] { "OgaSteamHisses", "OgaIceShatters", "OgaWaterSplashes", "OgaWoodMetalSfx", "OgaWaterLoops" })
                foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/ThirdParty/" + dir }))
                {
                    var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                    Assert.IsTrue(importer.forceToMono, importer.assetPath);
                    Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, importer.defaultSampleSettings.loadType, importer.assetPath);
                }
            foreach (string guid in AssetDatabase.FindAssets("vsco_ t:AudioClip", new[] { "Assets/ThirdParty/Vsco2Ce" }))
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.AreEqual(2, clip.channels, clip.name);
                Assert.AreEqual(44100, clip.frequency, clip.name);
            }
        }

        [Test]
        public void SteamMelt_PrefersBankClips_KeepsSynthFallback()
        {
            Assert.IsTrue(SoundBank.HasClips(SoundId.SteamHiss));
            Assert.AreEqual("steam_hiss_loop", SteamMeltAudio.Hiss.name);
            StringAssert.StartsWith("ice_creak_", SteamMeltAudio.Creak.name);
            Assert.AreEqual("ice_drip_0", SteamMeltAudio.Drip.name);
            StringAssert.StartsWith("ice_crash_", SteamMeltAudio.Crash.name);
            Assert.AreEqual("ice_crackle_0", SteamMeltAudio.Crackle.name);
            foreach (AudioClip synth in new[] { SteamMeltAudio.SynthHissClip, SteamMeltAudio.SynthCreakClip, SteamMeltAudio.SynthDripClip,
                         SteamMeltAudio.SynthCrashClip, SteamMeltAudio.SynthCrackleClip })
            {
                Assert.IsNotNull(synth);
                StringAssert.EndsWith("_Synth", synth.name);
                Assert.Greater(synth.samples, 0);
            }
            Assert.GreaterOrEqual(SteamMeltAudio.Hiss.length, 2.5f, "the hiss loop is long enough not to read as a stutter");
        }
    }
}
