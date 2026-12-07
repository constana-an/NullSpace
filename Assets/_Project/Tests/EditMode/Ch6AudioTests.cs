using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NullSpace.Audio;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Chapter 6 「雪宿」 (<c>Ch6_Music_Plan_v0.1.md</c>): seamless beds &amp; atmospheric loops,
    /// act chord progressions &amp; ranges, tempo/cutoff/ducking rules, and fake-output engine playback.
    /// </summary>
    public class Ch6AudioTests
    {
        const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

        sealed class FakeOutput : IChamberVoiceOutput
        {
            public AudioClip Clip;
            public float Pitch = 1f, Pan, Position;
            bool m_Playing, m_Paused;
            public bool IsPlaying => m_Playing && !m_Paused;
            public float Volume { get; set; }

            public void Start(AudioClip clip, float pitch, float pan)
            {
                Stop();
                Clip = clip; Pitch = pitch; Pan = pan; Volume = 0f; Position = 0f; m_Playing = true;
            }

            public void Stop() { m_Playing = false; m_Paused = false; }
            public void Pause() => m_Paused = true;
            public void UnPause() => m_Paused = false;

            public void Advance(float dt)
            {
                if (!IsPlaying || Clip == null) return;
                Position += dt * Pitch;
                if (Position >= Clip.length) m_Playing = false;
            }
        }

        static void AssertFiniteNonSilentClip(AudioClip clip, float minSeconds = 0.05f, int expectedChannels = 2)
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

        static void AssertSeamlessLoop(AudioClip clip, int expectedChannels = 2)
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
                Assert.Less(Mathf.Abs(data[c] - data[(clip.samples - 1) * ch + c]), 3f * p99, "loop seam ch " + c);
        }

        [Test]
        public void SnowInnPalettesAndAtmosphereLoops_AreSeamlessStereoAndFinite()
        {
            MethodInfo synthPalette = typeof(SnowInnMusicDirector).GetMethod("SynthesizePalette", StaticPrivate);
            MethodInfo synthSteam = typeof(SnowInnMusicDirector).GetMethod("SynthesizeWarmSteamAir", StaticPrivate);
            MethodInfo synthSnow = typeof(SnowInnMusicDirector).GetMethod("SynthesizeSnowfallLoop", StaticPrivate);
            MethodInfo synthOnsen = typeof(SnowInnMusicDirector).GetMethod("SynthesizeOnsenFallback", StaticPrivate);
            MethodInfo synthMotif = typeof(SnowInnMusicDirector).GetMethod("SynthesizeMotif", StaticPrivate);
            Assert.IsNotNull(synthPalette);
            Assert.IsNotNull(synthSteam);
            Assert.IsNotNull(synthSnow);
            Assert.IsNotNull(synthOnsen);
            Assert.IsNotNull(synthMotif);

            foreach (SnowInnMusicDirector.PaletteId id in Enum.GetValues(typeof(SnowInnMusicDirector.PaletteId)))
            {
                AudioClip clip = null;
                try
                {
                    clip = (AudioClip)synthPalette.Invoke(null, new object[] { id });
                    AssertSeamlessLoop(clip);
                    Assert.GreaterOrEqual(clip.length, 15.9f);
                }
                finally { if (clip != null) Object.DestroyImmediate(clip); }
            }

            foreach (MethodInfo m in new[] { synthSteam, synthSnow, synthOnsen })
            {
                AudioClip clip = null;
                try
                {
                    clip = (AudioClip)m.Invoke(null, null);
                    AssertSeamlessLoop(clip);
                    Assert.GreaterOrEqual(clip.length, 7.9f);
                }
                finally { if (clip != null) Object.DestroyImmediate(clip); }
            }

            foreach (SnowInnMusicDirector.MotifKind kind in Enum.GetValues(typeof(SnowInnMusicDirector.MotifKind)))
            {
                AudioClip clip = null;
                try
                {
                    clip = (AudioClip)synthMotif.Invoke(null, new object[] { kind });
                    AssertFiniteNonSilentClip(clip, 1.8f);
                }
                finally { if (clip != null) Object.DestroyImmediate(clip); }
            }
        }

        [Test]
        public void ThreeActProgressions_StayInRange_AndSelectExpectedPalettes()
        {
            Assert.AreEqual(SnowInnMusicDirector.PaletteId.DuskMajor, SnowInnMusicDirector.SelectPalette("dusk", false, "Room_YARD"));
            Assert.AreEqual(SnowInnMusicDirector.PaletteId.DuskLydian, SnowInnMusicDirector.SelectPalette("dusk", true, "Room_HALL"));
            Assert.AreEqual(SnowInnMusicDirector.PaletteId.NightDorian, SnowInnMusicDirector.SelectPalette("night", true, "Room_COURT"));
            Assert.AreEqual(SnowInnMusicDirector.PaletteId.DawnLydian, SnowInnMusicDirector.SelectPalette("dawn", true, "Room_POND"));
            Assert.AreEqual(SnowInnMusicDirector.PaletteId.DawnOutroD, SnowInnMusicDirector.SelectPalette("dawn", true, "Room_LEDGE"));
            Assert.AreEqual(SnowInnMusicDirector.PaletteId.DawnOutroD, SnowInnMusicDirector.SelectPalette("dawn", true, "Room_DESCENT"));

            foreach (SnowInnMusicDirector.PaletteId p in Enum.GetValues(typeof(SnowInnMusicDirector.PaletteId)))
            {
                ChamberChord[] prog = SnowInnMusicDirector.GetProgression(p);
                Assert.AreEqual(4, prog.Length, p.ToString());
                foreach (ChamberChord chord in prog)
                {
                    Assert.That(chord.BassHz, Is.InRange(54f, 105f), p + " bass");
                    Assert.GreaterOrEqual(chord.MelodyPoolHz.Length, 4, p + " pool");
                    foreach (float hz in chord.MelodyPoolHz)
                        Assert.That(hz, Is.InRange(260f, 800f), p + " melody");
                }
            }
        }

        [Test]
        public void TemposCutoffsWalkDownLayersAndMarimbaAscent_MatchPlan()
        {
            Assert.AreEqual(1.0f, SnowInnMusicDirector.BeatSecondsForAct("dusk"), 1e-4f);
            Assert.AreEqual(1.2f, SnowInnMusicDirector.BeatSecondsForAct("night"), 1e-4f);
            Assert.AreEqual(60f / 66f, SnowInnMusicDirector.BeatSecondsForAct("dawn"), 1e-4f);

            float duskBase = SnowInnMusicDirector.BedCutoffFor("dusk", false, false, false, false);
            float duskIce = SnowInnMusicDirector.BedCutoffFor("dusk", false, true, false, false);
            Assert.AreEqual(1800f, duskBase, 1e-3f);
            Assert.AreEqual(1600f, duskIce, 1e-3f);

            float nightClear = SnowInnMusicDirector.BedCutoffFor("night", false, false, false, false);
            float nightSnow = SnowInnMusicDirector.BedCutoffFor("night", true, false, false, false);
            Assert.AreEqual(1200f, nightClear, 1e-3f);
            Assert.Less(nightSnow, nightClear);

            float dawnOutro = SnowInnMusicDirector.BedCutoffFor("dawn", false, false, true, false);
            Assert.AreEqual(3000f, dawnOutro, 1e-3f);

            Assert.AreEqual(0, SnowInnMusicDirector.WalkDownLayerCount(0));
            Assert.AreEqual(1, SnowInnMusicDirector.WalkDownLayerCount(1));
            Assert.AreEqual(2, SnowInnMusicDirector.WalkDownLayerCount(2));
            Assert.AreEqual(3, SnowInnMusicDirector.WalkDownLayerCount(3));
            Assert.AreEqual(3, SnowInnMusicDirector.WalkDownLayerCount(5));

            float prev = 0f;
            for (int i = 0; i < 8; i++)
            {
                float hz = SnowInnMusicDirector.MarimbaStepHz(i, 8);
                Assert.GreaterOrEqual(hz, prev);
                prev = hz;
            }

            Assert.Less(SnowInnMusicDirector.CalibratedGain(ChamberInstrument.Clarinet, 0.2f),
                SnowInnMusicDirector.CalibratedGain(ChamberInstrument.Harp, 0.2f));
            Assert.Less(SnowInnMusicDirector.CalibratedGain(ChamberInstrument.Organ, 0.2f),
                SnowInnMusicDirector.CalibratedGain(ChamberInstrument.Piano, 0.2f));
        }

        [Test]
        public void LevelC6SnowInn_HasMoodEntryWithoutChamberMusicScore_AndOnsenWaterInBank()
        {
            LevelAudioMood mood = LevelAudioMoods.For("Level_C6_SnowInn");
            Assert.AreEqual("Level_C6_SnowInn", mood.LevelId);
            Assert.IsFalse(mood.Music.Enabled, "Chapter 6 uses SnowInnMusicDirector instead of ChamberMusicDirector");
            Assert.IsTrue(SoundBank.HasClips(SoundId.OnsenWater));
            AudioClip onsen = SoundBank.Pick(SoundId.OnsenWater);
            Assert.IsNotNull(onsen);
            Assert.GreaterOrEqual(onsen.length, 4f);
        }

        [Test]
        public void SnowInnMotifs_PlayCleanlyThroughChamberEngineWithFakeOutputs()
        {
            var clips = new List<AudioClip>();
            AudioClip MakeClip(string name)
            {
                var c = AudioClip.Create(name, 6000, 1, 1000, false);
                clips.Add(c);
                return c;
            }
            var map = new Dictionary<SoundId, AudioClip>
            {
                { SoundId.MonumentPianoA3, MakeClip("p3") },
                { SoundId.MonumentPianoA4, MakeClip("p4") },
                { SoundId.MonumentHarpD4, MakeClip("h4") },
                { SoundId.MonumentHarpA4, MakeClip("h4hi") },
                { SoundId.ChamberFluteA4, MakeClip("f4") },
                { SoundId.ChamberFluteE5, MakeClip("f5") },
                { SoundId.ChamberPizzD4, MakeClip("pz4") },
                { SoundId.ChamberPizzC5, MakeClip("pz5") },
                { SoundId.ChamberGlockG5, MakeClip("g5") },
                { SoundId.ChamberGlockC6, MakeClip("g6") },
            };
            var outs = Enumerable.Range(0, 14).Select(_ => new FakeOutput()).ToList();
            var engine = new ChamberEngine(outs, ChamberEngine.EnvelopeShape.SmoothStep, pick: id => map.TryGetValue(id, out var c) ? c : null);
            int started = 0;
            engine.NoteStarted += _ => started++;

            try
            {
                // Simulate opening 2-note hook + delayed walk-down layers
                ChamberScore.Sample p1 = ChamberScore.Resolve(ChamberInstrument.Piano, 293.66f, out float r1);
                ChamberScore.Sample p2 = ChamberScore.Resolve(ChamberInstrument.Piano, 369.99f, out float r2);
                engine.Queue(0f, p1.Id, 1f, r1, 0.21f, -0.14f, 0.015f, 2.8f, 1.2f);
                engine.Queue(0.95f, p2.Id, 1f, r2, 0.22f, 0.14f, 0.015f, 3.4f, 1.4f);

                for (int frame = 0; frame < 180; frame++)
                {
                    engine.TickQueue(0.02f);
                    engine.TickVoices(0.02f, 0.4f);
                    foreach (FakeOutput o in outs) o.Advance(0.02f);
                }

                Assert.AreEqual(2, started, "both notes of the opening hook started cleanly");
                Assert.AreEqual(0, engine.QueuedNotes);
            }
            finally
            {
                foreach (AudioClip c in clips) if (c != null) Object.DestroyImmediate(c);
            }
        }
    }
}
