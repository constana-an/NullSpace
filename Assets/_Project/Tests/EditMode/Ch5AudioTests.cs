using System;
using System.Linq;
using System.Reflection;
using NullSpace.Audio;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    public class Ch5AudioTests
    {
        const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

        static void AssertFiniteNonSilentClip(AudioClip clip, float minSeconds = 0.05f, int expectedChannels = 1)
        {
            Assert.IsNotNull(clip);
            Assert.AreEqual(44100, clip.frequency);
            Assert.AreEqual(expectedChannels, clip.channels);
            Assert.GreaterOrEqual(clip.length, minSeconds);
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0));
            Assert.IsTrue(data.All(x => !float.IsNaN(x) && !float.IsInfinity(x)));
            float peak = data.Max(Mathf.Abs);
            Assert.Greater(peak, 0.05f);
            Assert.LessOrEqual(peak, 1f);
        }

        static void AssertSeamlessLoop(AudioClip clip, int expectedChannels = 1)
        {
            AssertFiniteNonSilentClip(clip, 1f, expectedChannels);
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0));
            int ch = clip.channels;
            var diffs = new float[clip.samples - 1];
            for (int i = 1; i < clip.samples; i++) diffs[i - 1] = Mathf.Abs(data[i * ch] - data[(i - 1) * ch]);
            Array.Sort(diffs);
            float p99 = diffs[(int)((diffs.Length - 1) * 0.99f)];
            Assert.Greater(p99, 0f);
            for (int c = 0; c < ch; c++)
                Assert.Less(Mathf.Abs(data[c] - data[(clip.samples - 1) * ch + c]), 3f * p99, "loop boundary seam ch " + c);
        }

        [Test]
        public void DomeReveal_DayNightAndReducedClips_CoverTimelines()
        {
            MethodInfo grind = typeof(BoulleeDomeReveal).GetMethod("GrindClip", StaticPrivate);
            MethodInfo night = typeof(BoulleeDomeReveal).GetMethod("NightChimeClip", StaticPrivate);
            MethodInfo reduced = typeof(BoulleeDomeReveal).GetMethod("ReducedCueClip", StaticPrivate);
            Assert.IsNotNull(grind);
            Assert.IsNotNull(night);
            Assert.IsNotNull(reduced);

            BoulleeDomeTimeline dayTl = BoulleeDomeTimeline.Day(10);
            BoulleeDomeTimeline nightTl = BoulleeDomeTimeline.NightShort(10);
            AudioClip a = null, b = null, c = null;
            try
            {
                a = (AudioClip)grind.Invoke(null, new object[] { dayTl, 44100 });
                b = (AudioClip)night.Invoke(null, new object[] { nightTl, 44100 });
                c = (AudioClip)reduced.Invoke(null, new object[] { 44100 });
                AssertFiniteNonSilentClip(a, dayTl.Duration);
                AssertFiniteNonSilentClip(b, nightTl.Duration);
                AssertFiniteNonSilentClip(c, 2f);
            }
            finally
            {
                if (a != null) Object.DestroyImmediate(a);
                if (b != null) Object.DestroyImmediate(b);
                if (c != null) Object.DestroyImmediate(c);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MonumentOutroPad_IsSeamlessEightSecondStereoLoop(bool night)
        {
            MethodInfo pad = typeof(ChapterOutroDirector).GetMethod("MonumentPadData", StaticPrivate);
            Assert.IsNotNull(pad);
            AudioClip clip = null;
            try
            {
                var pcm = (float[])pad.Invoke(null, new object[] { night });
                clip = AudioClip.Create("test-pad", pcm.Length / 2, 2, 44100, false);
                Assert.IsTrue(clip.SetData(pcm, 0));
                AssertSeamlessLoop(clip, expectedChannels: 2);
                Assert.GreaterOrEqual(clip.length, 8f);
            }
            finally { if (clip != null) Object.DestroyImmediate(clip); }
        }

        [Test]
        public void MonumentMusicPalettesAndBlooms_AreSeamlessStereoAndFinite()
        {
            Type paletteType = typeof(MonumentMusicDirector).GetNestedType("PaletteId", BindingFlags.NonPublic);
            MethodInfo synthPalette = typeof(MonumentMusicDirector).GetMethod("SynthesizePalette", StaticPrivate);
            MethodInfo synthBloom = typeof(MonumentMusicDirector).GetMethod("SynthesizeBloom", StaticPrivate);
            Assert.IsNotNull(paletteType);
            Assert.IsNotNull(synthPalette);
            Assert.IsNotNull(synthBloom);

            foreach (object id in Enum.GetValues(paletteType))
            {
                AudioClip clip = null;
                try
                {
                    clip = (AudioClip)synthPalette.Invoke(null, new[] { id });
                    AssertSeamlessLoop(clip, expectedChannels: 2);
                    Assert.GreaterOrEqual(clip.length, 15.9f);
                }
                finally { if (clip != null) Object.DestroyImmediate(clip); }
            }

            AudioClip bloom = null;
            try
            {
                bloom = (AudioClip)synthBloom.Invoke(null, new object[] { "TestBloom", 293.66f });
                AssertFiniteNonSilentClip(bloom, 4f, expectedChannels: 2);
            }
            finally { if (bloom != null) Object.DestroyImmediate(bloom); }

            Type motifType = typeof(MonumentMusicDirector).GetNestedType("MotifKind", BindingFlags.NonPublic);
            MethodInfo synthMotif = typeof(MonumentMusicDirector).GetMethod("SynthesizeMotif", StaticPrivate);
            Assert.IsNotNull(motifType);
            Assert.IsNotNull(synthMotif);
            foreach (object motif in Enum.GetValues(motifType))
            {
                AudioClip clip = null;
                try
                {
                    clip = (AudioClip)synthMotif.Invoke(null, new[] { motif });
                    AssertFiniteNonSilentClip(clip, 3.5f, expectedChannels: 2);
                }
                finally { if (clip != null) Object.DestroyImmediate(clip); }
            }
        }

        [Test]
        public void AnamorphAndMonumentCues_SynthesizeCleanly()
        {
            MethodInfo alignHum = typeof(AnamorphFigure).GetMethod("BuildAlignHum", StaticPrivate);
            MethodInfo warmSweep = typeof(AnamorphFigure).GetMethod("WarmSweep", StaticPrivate);
            MethodInfo archPass = typeof(SpatialFeedbackAudio).GetMethod("MonumentArchPass", StaticPrivate);
            MethodInfo liftSlide = typeof(D1ReturnLift).GetMethod("SynthesizeLiftSlide", StaticPrivate);
            MethodInfo lightCatch = typeof(MirrorCrankAudio).GetMethod("SynthLightCatch", StaticPrivate);
            Assert.IsNotNull(alignHum);
            Assert.IsNotNull(warmSweep);
            Assert.IsNotNull(archPass);
            Assert.IsNotNull(liftSlide);
            Assert.IsNotNull(lightCatch);

            AudioClip[] clips = null;
            try
            {
                clips = new[]
                {
                    (AudioClip)alignHum.Invoke(null, null),
                    (AudioClip)warmSweep.Invoke(null, new object[] { "TestSweep", 293.66f, 440f, 0.52f }),
                    (AudioClip)archPass.Invoke(null, null),
                    (AudioClip)liftSlide.Invoke(null, null),
                    (AudioClip)lightCatch.Invoke(null, null)
                };
                AssertSeamlessLoop(clips[0]);
                for (int i = 1; i < clips.Length; i++) AssertFiniteNonSilentClip(clips[i]);
            }
            finally
            {
                if (clips != null)
                    foreach (AudioClip clip in clips) if (clip != null) Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void Vsco2CeChamberInstruments_AreLoadedAndProgressionsInRange()
        {
            SoundId[] vscoIds =
            {
                SoundId.MonumentPianoA3,
                SoundId.MonumentPianoA4,
                SoundId.MonumentHarpD4,
                SoundId.MonumentHarpA4,
                SoundId.MonumentCelloD2,
                SoundId.MonumentCelloA2,
                SoundId.MonumentOrganC3,
                SoundId.MonumentOrganFs3,
                SoundId.MonumentTubularBell,
                SoundId.MonumentBowedCymbal,
            };
            foreach (SoundId id in vscoIds)
            {
                Assert.IsTrue(SoundBank.HasClips(id), "missing clips for " + id);
                AudioClip clip = SoundBank.Pick(id);
                Assert.IsNotNull(clip, "SoundBank.Pick returned null for " + id);
                Assert.GreaterOrEqual(clip.length, 4.5f, "short sample for " + id);
            }

            Type paletteType = typeof(MonumentMusicDirector).GetNestedType("PaletteId", BindingFlags.NonPublic);
            MethodInfo getProg = typeof(MonumentMusicDirector).GetMethod("GetProgression", StaticPrivate);
            Assert.IsNotNull(paletteType);
            Assert.IsNotNull(getProg);
            FieldInfo bassField = null, upperField = null, poolField = null;

            foreach (object p in Enum.GetValues(paletteType))
            {
                Array prog = (Array)getProg.Invoke(null, new[] { p, "H", 1, false });
                Assert.AreEqual(4, prog.Length, "4-chord progression expected for " + p);
                foreach (object chord in prog)
                {
                    Type ct = chord.GetType();
                    bassField ??= ct.GetField("BassHz");
                    upperField ??= ct.GetField("UpperHz");
                    poolField ??= ct.GetField("MelodyPoolHz");
                    float bass = (float)bassField.GetValue(chord);
                    float upper = (float)upperField.GetValue(chord);
                    float[] pool = (float[])poolField.GetValue(chord);
                    Assert.That(bass, Is.InRange(50f, 140f), "Cello bass out of range in " + p);
                    Assert.That(upper, Is.InRange(115f, 240f), "Organ upper out of range in " + p);
                    Assert.GreaterOrEqual(pool.Length, 4);
                }
            }
        }

        /// <summary>c5-p0 P1-3: a full music pool releases its oldest voice briefly instead of cutting it, and never steals
        /// a voice that is already being released.</summary>
        [Test]
        public void MusicVoicePool_FreeFirst_ThenOldestNotAlreadyReleasing()
        {
            int i = MonumentMusicDirector.ChooseVoiceSlot(new[] { false, true, true }, new[] { 5f, 1f, 9f }, new bool[3], out bool steal);
            Assert.AreEqual(1, i);
            Assert.IsFalse(steal, "a free slot is used as is");

            i = MonumentMusicDirector.ChooseVoiceSlot(new bool[3], new[] { 5f, 1f, 9f }, new bool[3], out steal);
            Assert.AreEqual(2, i, "full: the oldest");
            Assert.IsTrue(steal, "full: released first, not cut");

            i = MonumentMusicDirector.ChooseVoiceSlot(new bool[3], new[] { 5f, 1f, 9f }, new[] { false, false, true }, out steal);
            Assert.AreEqual(0, i, "the oldest is already releasing: the next oldest");
            Assert.IsTrue(steal);

            i = MonumentMusicDirector.ChooseVoiceSlot(new bool[2], new[] { 5f, 1f }, new[] { true, true }, out steal);
            Assert.AreEqual(-1, i, "everything releasing: wait");
            Assert.IsFalse(steal);
            Assert.Greater(MonumentMusicDirector.StealReleaseSeconds, 0.02f, "long enough not to click");
            Assert.Less(MonumentMusicDirector.StealReleaseSeconds, 0.15f, "short enough not to blur the rhythm");
        }
    }
}
