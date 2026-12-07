using System;
using System.Collections.Generic;
using System.Reflection;
using NullSpace.Audio;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    public class AudioP1Tests
    {
        sealed class TestVoiceOutput : IChamberVoiceOutput
        {
            public bool IsPlaying { get; private set; }
            public float Volume { get; set; }
            public void Start(AudioClip clip, float pitch, float pan) { Volume = 0f; IsPlaying = true; }
            public void Stop() { Volume = 0f; IsPlaying = false; }
            public void Pause() => IsPlaying = false;
            public void UnPause() => IsPlaying = true;
        }

        [Test]
        public void ChamberDecks_InterruptedCrossfade_ReturnAndThirdClip_NeverJump()
        {
            var host = new GameObject("DecksTest");
            AudioClip clip1 = AudioClip.Create("C1", 1024, 2, 44100, false);
            AudioClip clip2 = AudioClip.Create("C2", 1024, 2, 44100, false);
            AudioClip clip3 = AudioClip.Create("C3", 1024, 2, 44100, false);
            try
            {
                const float gain = 0.5f;
                const float xf = 4.0f;
                const float dt = 0.05f;
                float maxStep = gain * (Mathf.PI * 0.5f) * (dt / xf) + 1e-4f;

                var decks = new ChamberDecks(host.transform, "Test_", 1500f);
                decks.Tick(dt, gain, 1500f, xf, () => clip1);
                float prevA = decks.A.volume, prevB = decks.B.volume;

                // 1) Start crossfade to clip2, interrupt partway, return to clip1, then back to clip2.
                decks.Crossfade(clip2);
                for (int i = 0; i < 18; i++)
                {
                    decks.Tick(dt, gain, 1500f, xf, () => clip1);
                    Assert.LessOrEqual(Mathf.Abs(decks.A.volume - prevA), maxStep, $"A jump at step {i}");
                    Assert.LessOrEqual(Mathf.Abs(decks.B.volume - prevB), maxStep, $"B jump at step {i}");
                    prevA = decks.A.volume;
                    prevB = decks.B.volume;
                }
                decks.Crossfade(clip1);
                for (int i = 0; i < 35; i++)
                {
                    decks.Tick(dt, gain, 1500f, xf, () => clip1);
                    Assert.LessOrEqual(Mathf.Abs(decks.A.volume - prevA), maxStep, $"return A jump at step {i}");
                    Assert.LessOrEqual(Mathf.Abs(decks.B.volume - prevB), maxStep, $"return B jump at step {i}");
                    prevA = decks.A.volume;
                    prevB = decks.B.volume;
                }
                Assert.AreSame(clip1, decks.Primary.clip);

                // 2) Crossfade to clip2, then mid-fade switch to a third clip (clip3): zero single-tick jumps.
                decks.Crossfade(clip2);
                for (int i = 0; i < 14; i++)
                {
                    decks.Tick(dt, gain, 1500f, xf, () => clip1);
                    Assert.LessOrEqual(Mathf.Abs(decks.A.volume - prevA), maxStep);
                    Assert.LessOrEqual(Mathf.Abs(decks.B.volume - prevB), maxStep);
                    prevA = decks.A.volume;
                    prevB = decks.B.volume;
                }
                decks.Crossfade(clip3);
                for (int i = 0; i < 200; i++)
                {
                    decks.Tick(dt, gain, 1500f, xf, () => clip1);
                    Assert.LessOrEqual(Mathf.Abs(decks.A.volume - prevA), maxStep, $"third A jump at step {i}");
                    Assert.LessOrEqual(Mathf.Abs(decks.B.volume - prevB), maxStep, $"third B jump at step {i}");
                    prevA = decks.A.volume;
                    prevB = decks.B.volume;
                }
                Assert.AreSame(clip3, decks.Primary.clip);
                Assert.AreEqual(gain, decks.Primary.volume, 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(clip1);
                Object.DestroyImmediate(clip2);
                Object.DestroyImmediate(clip3);
            }
        }

        [Test]
        public void AudioClock_TwoSecondDelta_CapsAmbientFadeAndQueuedNotes()
        {
            Assert.AreEqual(0.1f, AudioClock.Clamp(2.0f), 1e-6f);
            float gainAfterSpike = AmbientDirector.AdvanceFade(0f, 2.0f, 2.0f);
            Assert.AreEqual(0.05f, gainAfterSpike, 1e-6f, "2 s dt only advances 0.1 s of fade");

            AudioClip clip = AudioClip.Create("Note", 44100, 2, 44100, false);
            try
            {
                var outputs = new List<IChamberVoiceOutput>
                {
                    new TestVoiceOutput(), new TestVoiceOutput(), new TestVoiceOutput(), new TestVoiceOutput()
                };
                var engine = new ChamberEngine(outputs, ChamberEngine.EnvelopeShape.Linear, pick: _ => clip);
                int started = 0;
                engine.NoteStarted += _ => started++;
                engine.Queue(0.00f, SoundId.MonumentPianoA3, 220f, 220f, 0.25f, 0f, 0.01f, 1f, 0.5f);
                engine.Queue(0.08f, SoundId.MonumentPianoA4, 440f, 440f, 0.25f, 0f, 0.01f, 1f, 0.5f);
                engine.Queue(0.50f, SoundId.MonumentHarpD4, 291.5f, 291.5f, 0.25f, 0f, 0.01f, 1f, 0.5f);
                engine.Queue(1.50f, SoundId.MonumentHarpA4, 437.5f, 437.5f, 0.25f, 0f, 0.01f, 1f, 0.5f);

                engine.TickQueue(2.0f);
                Assert.AreEqual(2, started, "2 s delta capped to 0.1 s fires only due <= 0.1 s notes");
                Assert.AreEqual(2, engine.QueuedNotes, "later notes stay queued instead of bursting together");
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void ChamberEngine_SoftStopAll_ReleasesLinearlyOver150ms_AndDropsQueuedNotes()
        {
            AudioClip clip = AudioClip.Create("Note", 88200, 2, 44100, false);
            try
            {
                var outs = new List<IChamberVoiceOutput> { new TestVoiceOutput(), new TestVoiceOutput() };
                var engine = new ChamberEngine(outs, ChamberEngine.EnvelopeShape.Linear, pick: _ => clip);
                int started = 0;
                engine.NoteStarted += _ => started++;

                engine.Queue(0f, SoundId.MonumentPianoA3, 220f, 220f, 0.30f, 0f, 0.01f, 3f, 1f);
                engine.Queue(0.15f, SoundId.MonumentPianoA4, 440f, 440f, 0.30f, 0f, 0.01f, 3f, 1f);
                engine.TickQueue(0.02f);
                engine.TickVoices(0.05f, 1f);
                Assert.AreEqual(1, started);
                Assert.Greater(outs[0].Volume, 0.25f);

                engine.SoftStopAll(ChamberEngine.SoftStopReleaseSeconds);
                Assert.AreEqual(0, engine.QueuedNotes, "queued future note cleared immediately on reset");

                engine.TickQueue(0.05f);
                engine.TickVoices(0.05f, 1f);
                Assert.IsTrue(outs[0].IsPlaying);
                Assert.Greater(outs[0].Volume, 0.05f, "0.05 s after reset voice is still linearly releasing");

                engine.TickQueue(0.08f);
                engine.TickVoices(0.08f, 1f);
                engine.TickQueue(0.07f);
                engine.TickVoices(0.07f, 1f);
                Assert.AreEqual(0f, outs[0].Volume, 1e-6f);
                Assert.IsFalse(outs[0].IsPlaying);
                Assert.AreEqual(0, engine.ActiveVoices);
                Assert.AreEqual(1, started, "reset never replays the dropped note");
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void AudioPriorityTiers_MatchHierarchy()
        {
            var host = new GameObject("PriorityTest");
            try
            {
                AudioSource bed = ChamberEngine.CreateStereo(host.transform, "Bed", true, 1500f, out _);
                AudioSource motif = ChamberEngine.CreateStereo(host.transform, "Motif", false, 0f, out _);
                ChamberEngine engine = ChamberEngine.CreateWithSources(host.transform, "V_", 2, ChamberEngine.EnvelopeShape.Linear);
                AudioSource voice = host.transform.Find("V_00").GetComponent<AudioSource>();

                Assert.LessOrEqual(bed.priority, 32);
                Assert.That(motif.priority, Is.InRange(64, 96));
                Assert.That(voice.priority, Is.InRange(64, 96));
                Assert.AreEqual(128, ChamberEngine.SfxPriority);
                Assert.GreaterOrEqual(ChamberEngine.DecorLoopPriority, 160);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ComicOutroPadAndChime_AreSeamlessAndFinite()
        {
            const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;
            MethodInfo padMethod = typeof(ChapterOutroDirector).GetMethod("SynthesizeComicOutroPad", StaticPrivate);
            MethodInfo chimeMethod = typeof(ChapterOutroDirector).GetMethod("SynthesizeComicOutroChime", StaticPrivate);
            Assert.IsNotNull(padMethod);
            Assert.IsNotNull(chimeMethod);

            AudioClip pad = null, chime = null;
            try
            {
                pad = (AudioClip)padMethod.Invoke(null, null);
                Assert.IsNotNull(pad);
                Assert.AreEqual(2, pad.channels);
                Assert.GreaterOrEqual(pad.length, 7.9f);
                var data = new float[pad.samples * 2];
                pad.GetData(data, 0);
                float maxStep = 0f;
                for (int i = 2; i < data.Length; i += 2)
                    maxStep = Mathf.Max(maxStep, Mathf.Abs(data[i] - data[i - 2]));
                Assert.LessOrEqual(Mathf.Abs(data[0] - data[data.Length - 2]), maxStep * 1.5f);

                chime = (AudioClip)chimeMethod.Invoke(null, null);
                Assert.IsNotNull(chime);
                Assert.AreEqual(2, chime.channels);
                Assert.GreaterOrEqual(chime.length, 7.5f);
            }
            finally
            {
                if (pad != null) Object.DestroyImmediate(pad);
                if (chime != null) Object.DestroyImmediate(chime);
            }
        }
    }
}
