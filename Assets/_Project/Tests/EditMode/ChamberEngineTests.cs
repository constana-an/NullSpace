using System;
using System.Collections.Generic;
using NullSpace.Audio;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// 2026-12-02 shared chamber engine. The chapter 4 / 5 directors' voice plumbing moved into <see cref="ChamberEngine"/>;
    /// these tests replay scripted note streams through the engine and through <see cref="Legacy"/>, a verbatim copy of
    /// the pre-refactor plumbing (SchoolMusicDirector / MonumentMusicDirector at 365f4074: QueueVoice, UpdateQueue,
    /// SpawnOrWait, SpawnVoice / SpawnChamberVoice, AcquireSlot, UpdateVoices), with the AudioSource swapped for the same
    /// fake output, and require identical voice volumes, pitches and pans on every frame — the "Ch4 / Ch5 sound the same"
    /// proof for the refactor.
    /// </summary>
    public class ChamberEngineTests
    {
        /// <summary>An AudioSource stand-in: plays its clip at <c>pitch</c> × real time, stops at the end.</summary>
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

        // ---------------------------------------------------------------------------------------------------------
        // Verbatim pre-refactor plumbing (AudioSource → FakeOutput; isPlaying → IsPlaying; everything else unchanged).
        // ---------------------------------------------------------------------------------------------------------
        sealed class Legacy
        {
            struct ScheduledNote
            {
                public float Delay; public SoundId Instrument; public float BaseHz; public float Ratio;
                public float Gain; public float Pan; public float Attack; public float Hold; public float Release;
            }

            sealed class Voice
            {
                public FakeOutput Source; public float Age; public float Attack; public float Hold; public float Release;
                public float PeakGain; public bool Active; public float StealLeft; public float StealFrom;
                public float TotalDuration => Attack + Hold + Release;
            }

            const float StealReleaseSeconds = 0.06f;
            readonly bool m_Monument;
            readonly Func<SoundId, AudioClip> m_Pick;
            readonly List<Voice> m_Voices = new List<Voice>();
            readonly List<ScheduledNote> m_Queue = new List<ScheduledNote>();
            bool[] m_SlotFree; float[] m_SlotAge; bool[] m_SlotStealing;
            public float PitchMod = 1f; // Monument only

            public Legacy(IEnumerable<FakeOutput> outputs, bool monument, Func<SoundId, AudioClip> pick)
            {
                foreach (FakeOutput o in outputs) m_Voices.Add(new Voice { Source = o });
                m_Monument = monument;
                m_Pick = pick;
            }

            public void QueueVoice(float delay, SoundId instrument, float baseHz, float targetHz, float gain, float pan, float attack, float hold, float release)
            {
                m_Queue.Add(new ScheduledNote
                {
                    Delay = Mathf.Max(0f, delay), Instrument = instrument, BaseHz = baseHz,
                    Ratio = baseHz <= 1.01f ? targetHz : targetHz / baseHz,
                    Gain = gain, Pan = pan, Attack = attack, Hold = hold, Release = release,
                });
            }

            public void UpdateQueue(float dt)
            {
                for (int i = m_Queue.Count - 1; i >= 0; i--)
                {
                    ScheduledNote n = m_Queue[i];
                    n.Delay -= dt;
                    if (n.Delay <= 0f)
                    {
                        if (SpawnVoice(n.Instrument, n.Ratio, n.Gain, n.Pan, n.Attack, n.Hold, n.Release))
                            m_Queue.RemoveAt(i);
                        else
                        {
                            n.Delay = StealReleaseSeconds;
                            m_Queue[i] = n;
                        }
                    }
                    else m_Queue[i] = n;
                }
            }

            public void SpawnOrWait(SoundId id, float ratio, float gain, float pan, float attack, float hold, float release)
            {
                if (SpawnVoice(id, ratio, gain, pan, attack, hold, release)) return;
                m_Queue.Add(new ScheduledNote
                {
                    Delay = StealReleaseSeconds, Instrument = id, BaseHz = 1f, Ratio = ratio,
                    Gain = gain, Pan = pan, Attack = attack, Hold = hold, Release = release,
                });
            }

            bool SpawnVoice(SoundId id, float pitchRatio, float gain, float pan, float attack, float hold, float release)
            {
                AudioClip clip = m_Pick(id);
                if (clip == null) return true;
                Voice slot = AcquireSlot();
                if (slot == null) return false;
                if (slot.Source == null) return true;

                float pitch = m_Monument ? Mathf.Clamp(pitchRatio * PitchMod, 0.55f, 1.85f) : Mathf.Clamp(pitchRatio, 0.55f, 1.85f);
                float usable = clip.length / Mathf.Max(0.55f, pitch);
                float scale = usable < attack + hold + release ? usable / Mathf.Max(0.5f, attack + hold + release) : 1f;

                slot.Age = 0f;
                slot.Attack = attack * scale;
                slot.Hold = hold * scale;
                slot.Release = release * scale;
                slot.PeakGain = gain;
                slot.Active = true;
                slot.Source.Stop();
                slot.Source.Clip = clip;
                slot.Source.Pitch = pitch;
                slot.Source.Pan = Mathf.Clamp(pan, -0.7f, 0.7f);
                slot.Source.Volume = 0f;
                slot.Source.Start(clip, pitch, Mathf.Clamp(pan, -0.7f, 0.7f));
                return true;
            }

            Voice AcquireSlot()
            {
                int n = m_Voices.Count;
                if (m_SlotFree == null || m_SlotFree.Length != n) { m_SlotFree = new bool[n]; m_SlotAge = new float[n]; m_SlotStealing = new bool[n]; }
                for (int i = 0; i < n; i++)
                {
                    Voice v = m_Voices[i];
                    m_SlotFree[i] = !v.Active || (v.Source != null && !v.Source.IsPlaying && v.Age > 0.05f);
                    m_SlotAge[i] = v.Age;
                    m_SlotStealing[i] = v.StealLeft > 0f;
                }
                int pick = ChooseVoiceSlot(m_SlotFree, m_SlotAge, m_SlotStealing, out bool steal);
                if (pick < 0) return null;
                Voice slot = m_Voices[pick];
                if (!steal) { slot.StealLeft = 0f; return slot; }
                slot.StealFrom = slot.Source != null ? slot.Source.Volume : 0f;
                slot.StealLeft = StealReleaseSeconds;
                return null;
            }

            static int ChooseVoiceSlot(bool[] free, float[] ages, bool[] stealing, out bool steal)
            {
                steal = false;
                for (int i = 0; i < free.Length; i++) if (free[i]) return i;
                int oldest = -1;
                float maxAge = -1f;
                for (int i = 0; i < free.Length; i++)
                    if (!stealing[i] && ages[i] > maxAge) { maxAge = ages[i]; oldest = i; }
                steal = oldest >= 0;
                return oldest;
            }

            public void UpdateVoices(float dt, float bus)
            {
                foreach (Voice v in m_Voices)
                {
                    if (!v.Active || v.Source == null) continue;
                    v.Age += dt;
                    if (v.StealLeft > 0f)
                    {
                        v.StealLeft -= dt;
                        if (v.StealLeft <= 0f) { v.StealLeft = 0f; v.Active = false; v.Source.Volume = 0f; v.Source.Stop(); }
                        else v.Source.Volume = v.StealFrom * (v.StealLeft / StealReleaseSeconds);
                        continue;
                    }
                    float total = v.TotalDuration;
                    if (v.Age >= total || !v.Source.IsPlaying) { v.Active = false; v.Source.Volume = 0f; v.Source.Stop(); continue; }
                    if (!m_Monument)
                    {
                        // SchoolMusicDirector.UpdateVoices
                        float env = v.Age < v.Attack ? (v.Attack > 0.001f ? v.Age / v.Attack : 1f)
                            : v.Age < v.Attack + v.Hold ? 1f
                            : 1f - Mathf.Clamp01((v.Age - v.Attack - v.Hold) / Mathf.Max(0.001f, v.Release));
                        v.Source.Volume = env * v.PeakGain * bus;
                    }
                    else
                    {
                        // MonumentMusicDirector.UpdateChamberVoices
                        float env;
                        if (v.Age < v.Attack)
                            env = v.Attack > 0.001f ? v.Age / v.Attack : 1f;
                        else if (v.Age < v.Attack + v.Hold)
                            env = 1f;
                        else
                            env = v.Release > 0.001f ? Mathf.Clamp01(1f - (v.Age - v.Attack - v.Hold) / v.Release) : 0f;
                        v.Source.Volume = v.PeakGain * Mathf.SmoothStep(0f, 1f, env) * bus;
                    }
                }
            }
        }

        // ---------------------------------------------------------------------------------------------------------

        readonly List<AudioClip> m_Clips = new List<AudioClip>();

        [TearDown]
        public void TearDown()
        {
            foreach (AudioClip c in m_Clips) if (c != null) Object.DestroyImmediate(c);
            m_Clips.Clear();
        }

        Func<SoundId, AudioClip> FakeBank()
        {
            // Long sustained samples, one short pizzicato-like clip (forces the envelope scaling path), one missing id.
            var map = new Dictionary<SoundId, AudioClip>
            {
                { SoundId.MonumentPianoA3, Clip("piano", 6f) },
                { SoundId.MonumentPianoA4, Clip("pianoHi", 6f) },
                { SoundId.MonumentHarpD4, Clip("harp", 5f) },
                { SoundId.MonumentCelloD2, Clip("cello", 7f) },
                { SoundId.ChamberPizzD4, Clip("pizz", 0.9f) },
            };
            return id => map.TryGetValue(id, out AudioClip c) ? c : null;
        }

        AudioClip Clip(string name, float seconds)
        {
            AudioClip clip = AudioClip.Create(name, Mathf.RoundToInt(seconds * 1000), 1, 1000, false);
            m_Clips.Add(clip);
            return clip;
        }

        static List<FakeOutput> Outputs(int n)
        {
            var list = new List<FakeOutput>();
            for (int i = 0; i < n; i++) list.Add(new FakeOutput());
            return list;
        }

        /// <summary>The scripted stream: phrases, a chord change by SpawnOrWait, a burst that overflows the pool, a missing id.</summary>
        static void Script(int frame, float time, Action<float, SoundId, float, float, float, float, float, float, float> queue,
            Action<SoundId, float, float, float, float, float, float> direct)
        {
            if (frame == 2)
            {
                queue(0.00f, SoundId.MonumentPianoA4, 440f, 349.23f, 0.24f, -0.15f, 0.01f, 2.2f, 1.0f);
                queue(0.55f, SoundId.MonumentPianoA4, 440f, 440.00f, 0.25f, 0.05f, 0.01f, 2.2f, 1.0f);
                queue(1.10f, SoundId.MonumentHarpD4, 291.5f, 523.25f, 0.22f, 0.18f, 0.02f, 2.6f, 1.2f);
                queue(1.75f, SoundId.MonumentPianoA3, 220f, 261.63f, 0.20f, -0.95f, 0.02f, 3.0f, 1.2f);
                queue(0.20f, SoundId.MonumentBowedCymbal, 1f, 0.96f, 0.3f, 0f, 1.2f, 2.4f, 2.0f); // no clip in the fake bank
            }
            if (frame == 40) direct(SoundId.MonumentCelloD2, 87.31f / 73.42f, 0.14f, -0.14f, 1.9f, 2.2f, 2.0f);
            if (frame == 90)
                for (int k = 0; k < 6; k++) // more notes than voices: steals and waits
                    queue(k * 0.05f, k % 2 == 0 ? SoundId.ChamberPizzD4 : SoundId.MonumentHarpD4, 1f, 0.8f + 0.1f * k,
                        0.2f, k * 0.2f - 0.5f, 0.015f, 0.5f, 1.1f);
            if (frame == 160) direct(SoundId.MonumentCelloD2, 1.2f, 0.25f, 0f, 2.1f, 2.3f, 2.0f);
        }

        [TestCase(false, TestName = "Engine_MatchesLegacySchoolPlumbing_FrameByFrame")]
        [TestCase(true, TestName = "Engine_MatchesLegacyMonumentPlumbing_FrameByFrame")]
        public void Engine_MatchesLegacyPlumbing(bool monument)
        {
            Func<SoundId, AudioClip> bank = FakeBank();
            List<FakeOutput> oldOut = Outputs(4), newOut = Outputs(4);
            var legacy = new Legacy(oldOut, monument, bank);
            var engine = new ChamberEngine(newOut, monument ? ChamberEngine.EnvelopeShape.SmoothStep : ChamberEngine.EnvelopeShape.Linear, pick: bank);
            float[] steps = { 0.016f, 0.017f, 0.033f, 0.008f, 0.05f };
            float time = 0f;
            int compared = 0, sounding = 0;
            for (int frame = 0; frame < 900; frame++)
            {
                float dt = steps[frame % steps.Length];
                float bus = 0.4f + 0.1f * Mathf.Sin(frame * 0.05f);
                if (monument)
                {
                    legacy.PitchMod = 1f - 0.03f * Mathf.Clamp01(frame / 300f);
                    engine.PitchMod = legacy.PitchMod;
                }
                Script(frame, time, legacy.QueueVoice, legacy.SpawnOrWait);
                Script(frame, time, engine.Queue, engine.SpawnOrWait);
                legacy.UpdateQueue(dt); legacy.UpdateVoices(dt, bus);
                engine.TickQueue(dt); engine.TickVoices(dt, bus);
                for (int i = 0; i < oldOut.Count; i++)
                {
                    FakeOutput a = oldOut[i], b = newOut[i];
                    Assert.AreEqual(a.IsPlaying, b.IsPlaying, $"frame {frame} voice {i} playing");
                    Assert.AreEqual(a.Volume, b.Volume, 1e-7f, $"frame {frame} voice {i} volume");
                    Assert.AreEqual(a.Pitch, b.Pitch, 1e-7f, $"frame {frame} voice {i} pitch");
                    Assert.AreEqual(a.Pan, b.Pan, 1e-7f, $"frame {frame} voice {i} pan");
                    Assert.AreSame(a.Clip, b.Clip, $"frame {frame} voice {i} clip");
                    compared++;
                    if (b.Volume > 0.001f) sounding++;
                    a.Advance(dt); b.Advance(dt);
                }
                time += dt;
            }
            Assert.Greater(sounding, 500, "the script actually sounds (not a vacuous comparison)");
            Assert.AreEqual(900 * 4, compared);
        }

        [Test]
        public void Envelope_EqualsBothOriginalExpressions_OnAGrid()
        {
            foreach (float a in new[] { 0f, 0.0005f, 0.015f, 1.2f })
            foreach (float h in new[] { 0f, 0.5f, 3.4f })
            foreach (float r in new[] { 0f, 0.0005f, 1.1f, 2.2f })
                for (float age = 0f; age < a + h + r + 0.2f; age += 0.013f)
                {
                    float school = age < a ? (a > 0.001f ? age / a : 1f) : age < a + h ? 1f : 1f - Mathf.Clamp01((age - a - h) / Mathf.Max(0.001f, r));
                    float env = age < a ? (a > 0.001f ? age / a : 1f) : age < a + h ? 1f : (r > 0.001f ? Mathf.Clamp01(1f - (age - a - h) / r) : 0f);
                    Assert.AreEqual(school, ChamberEngine.Envelope(ChamberEngine.EnvelopeShape.Linear, age, a, h, r), 1e-6f, "float rounding only");
                    Assert.AreEqual(Mathf.SmoothStep(0f, 1f, env), ChamberEngine.Envelope(ChamberEngine.EnvelopeShape.SmoothStep, age, a, h, r), 1e-6f, "float rounding only");
                }
        }

        [Test]
        public void Directors_KeepTheirPoolSizeEnvelopeAndStealTime()
        {
            Assert.AreEqual(ChamberEngine.DefaultStealReleaseSeconds, MonumentMusicDirector.StealReleaseSeconds);
            var host = new GameObject("ChamberEngineTests_Host");
            try
            {
                ChamberEngine e = ChamberEngine.CreateWithSources(host.transform, "T_", 3, ChamberEngine.EnvelopeShape.Linear);
                Assert.AreEqual(3, e.VoiceCount);
                Assert.AreEqual(3, host.transform.childCount);
                Assert.AreEqual("T_00", host.transform.GetChild(0).name);
                AudioSource src = host.transform.GetChild(0).GetComponent<AudioSource>();
                Assert.AreEqual(0f, src.spatialBlend);
                Assert.IsFalse(src.loop);
                Assert.IsFalse(src.playOnAwake);
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void StopAll_SilencesAndClearsQueue_PauseHoldsVoices()
        {
            Func<SoundId, AudioClip> bank = FakeBank();
            List<FakeOutput> outs = Outputs(2);
            var engine = new ChamberEngine(outs, ChamberEngine.EnvelopeShape.Linear, pick: bank);
            int started = 0;
            engine.NoteStarted += _ => started++;
            engine.Queue(0f, SoundId.MonumentPianoA3, 220f, 220f, 0.3f, 0f, 0.01f, 2f, 1f);
            engine.Queue(5f, SoundId.MonumentPianoA3, 220f, 220f, 0.3f, 0f, 0.01f, 2f, 1f);
            engine.TickQueue(0.02f);
            engine.TickVoices(0.02f, 1f);
            Assert.AreEqual(1, started);
            Assert.AreEqual(1, engine.ActiveVoices);
            engine.SetPaused(true);
            Assert.IsFalse(outs[0].IsPlaying);
            engine.SetPaused(false);
            Assert.IsTrue(outs[0].IsPlaying);
            engine.StopAll();
            Assert.AreEqual(0, engine.QueuedNotes);
            Assert.AreEqual(0, engine.ActiveVoices);
            Assert.IsFalse(outs[0].IsPlaying);
        }
    }
}
