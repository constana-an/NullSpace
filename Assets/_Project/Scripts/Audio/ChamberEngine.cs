using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Audio
{
    /// <summary>One sounding voice's output (an <see cref="AudioSource"/> at runtime; a fake in the EditMode tests).</summary>
    public interface IChamberVoiceOutput
    {
        bool IsPlaying { get; }
        float Volume { get; set; }
        /// <summary>Stop whatever plays, then start <paramref name="clip"/> at volume 0.</summary>
        void Start(AudioClip clip, float pitch, float pan);
        void Stop();
        void Pause();
        void UnPause();
    }

    /// <summary>A note as the engine started it (tests and the trace event).</summary>
    public readonly struct ChamberNote
    {
        public readonly SoundId Instrument;
        public readonly float Pitch, Gain, Pan, Attack, Hold, Release;

        public ChamberNote(SoundId instrument, float pitch, float gain, float pan, float attack, float hold, float release)
        {
            Instrument = instrument;
            Pitch = pitch;
            Gain = gain;
            Pan = pan;
            Attack = attack;
            Hold = hold;
            Release = release;
        }
    }

    /// <summary>
    /// Shared chamber-music engine (2026-12-02 audio line): the sample-voice plumbing every score director uses —
    /// a fixed voice pool with click-free stealing (c5-p0 P1-3), a delayed-note queue, attack / hold / release envelopes
    /// on the Music bus, pause handling, and nearest-sample pitching. The directors keep the music itself (harmony,
    /// phrases, motifs, what drives them): <see cref="SchoolMusicDirector"/> (ch4), <see cref="MonumentMusicDirector"/>
    /// (ch5) and the data-driven <see cref="ChamberMusicDirector"/> (ch1–3). Extracted from the two hand-written
    /// directors without changing their arithmetic; <c>ChamberEngineEquivalenceTests</c> replays scripted note streams
    /// through this engine and through verbatim copies of the old code and requires identical voice volumes.
    /// </summary>
    public sealed class ChamberEngine
    {
        public enum EnvelopeShape
        {
            /// <summary>Linear attack / release (chapter 4's original law).</summary>
            Linear,
            /// <summary>Linear envelope through SmoothStep (chapter 5's original law).</summary>
            SmoothStep
        }

        public const float MinPitch = 0.55f, MaxPitch = 1.85f, MaxPan = 0.7f;
        public const float DefaultStealReleaseSeconds = 0.06f;
        public const float SoftStopReleaseSeconds = 0.15f;

        // Voice priority tiers (0 = highest, 256 = lowest, 128 = Unity default) so beds & melodies are never starved
        // by distant environmental loops when peak polyphony climbs.
        public const int BedPriority = 12;
        public const int MotifPriority = 64;
        public const int VoicePriority = 72;
        public const int SfxPriority = 128;
        public const int DecorLoopPriority = 168;

        struct ScheduledNote
        {
            public float Delay;
            public SoundId Instrument;
            public float Ratio;
            public float Gain, Pan, Attack, Hold, Release;
        }

        sealed class Voice
        {
            public IChamberVoiceOutput Output;
            public float Age, Attack, Hold, Release, PeakGain;
            public bool Active;
            public float StealLeft, StealFrom, StealDuration;
            public float TotalDuration => Attack + Hold + Release;
        }

        readonly List<Voice> m_Voices = new List<Voice>();
        readonly List<ScheduledNote> m_Queue = new List<ScheduledNote>(24);
        readonly Func<SoundId, AudioClip> m_Pick;
        bool[] m_SlotFree, m_SlotStealing;
        float[] m_SlotAge;

        public EnvelopeShape Shape { get; }
        public float StealReleaseSeconds { get; }
        /// <summary>Multiplies the pitch of every note started from now on (chapter 5's scale drift). 1 = none.</summary>
        public float PitchMod { get; set; } = 1f;
        /// <summary>Raised for every note that actually starts (after stealing / clip resolution).</summary>
        public event Action<ChamberNote> NoteStarted;

        public int VoiceCount => m_Voices.Count;
        public int QueuedNotes => m_Queue.Count;
        public int ActiveVoices
        {
            get
            {
                int n = 0;
                foreach (Voice v in m_Voices) if (v.Active) n++;
                return n;
            }
        }

        /// <param name="outputs">One output per voice (the pool size).</param>
        /// <param name="pick">Clip resolver; null = <see cref="SoundBank.Pick"/>.</param>
        public ChamberEngine(IEnumerable<IChamberVoiceOutput> outputs, EnvelopeShape shape,
            float stealReleaseSeconds = DefaultStealReleaseSeconds, Func<SoundId, AudioClip> pick = null)
        {
            foreach (IChamberVoiceOutput output in outputs) m_Voices.Add(new Voice { Output = output });
            Shape = shape;
            StealReleaseSeconds = stealReleaseSeconds;
            m_Pick = pick ?? SoundBank.Pick;
        }

        /// <summary>A pool of <paramref name="count"/> stereo 2D voices named <c>prefix00</c>… under <paramref name="parent"/>.</summary>
        public static ChamberEngine CreateWithSources(Transform parent, string prefix, int count, EnvelopeShape shape)
        {
            var outputs = new List<IChamberVoiceOutput>(count);
            for (int i = 0; i < count; i++)
                outputs.Add(new SourceOutput(CreateStereo(parent, $"{prefix}{i:D2}", false, 0f, out _, VoicePriority)));
            return new ChamberEngine(outputs, shape);
        }

        /// <summary>A silent, non-spatial stereo source on its own child; loops get a low-pass filter at <paramref name="cutoff"/>.</summary>
        public static AudioSource CreateStereo(Transform parent, string name, bool loop, float cutoff, out AudioLowPassFilter filter, int priority = -1)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.priority = priority >= 0 ? priority : (loop ? BedPriority : MotifPriority);
            filter = loop ? go.AddComponent<AudioLowPassFilter>() : null;
            if (filter != null) filter.cutoffFrequency = cutoff;
            return src;
        }

        /// <summary>
        /// Queue a note: <paramref name="targetHz"/> on a sample recorded at <paramref name="baseHz"/>. A
        /// <paramref name="baseHz"/> of 1 or less means <paramref name="targetHz"/> already is the pitch ratio (unpitched
        /// samples such as the bowed cymbal).
        /// </summary>
        public void Queue(float delay, SoundId instrument, float baseHz, float targetHz, float gain, float pan,
            float attack, float hold, float release)
        {
            m_Queue.Add(new ScheduledNote
            {
                Delay = Mathf.Max(0f, delay),
                Instrument = instrument,
                Ratio = baseHz <= 1.01f ? targetHz : targetHz / baseHz,
                Gain = gain, Pan = pan, Attack = attack, Hold = hold, Release = release,
            });
        }

        /// <summary>A note now, or (pool full) queued for when its stolen voice has faded.</summary>
        public void SpawnOrWait(SoundId id, float ratio, float gain, float pan, float attack, float hold, float release)
        {
            if (Spawn(id, ratio, gain, pan, attack, hold, release)) return;
            m_Queue.Add(new ScheduledNote
            {
                Delay = StealReleaseSeconds, Instrument = id, Ratio = ratio,
                Gain = gain, Pan = pan, Attack = attack, Hold = hold, Release = release,
            });
        }

        /// <summary>Counts queued delays down and starts the due notes (a note waiting for a stolen voice retries).</summary>
        public void TickQueue(float dt)
        {
            dt = AudioClock.Clamp(dt);
            for (int i = m_Queue.Count - 1; i >= 0; i--)
            {
                ScheduledNote n = m_Queue[i];
                n.Delay -= dt;
                if (n.Delay <= 0f)
                {
                    if (Spawn(n.Instrument, n.Ratio, n.Gain, n.Pan, n.Attack, n.Hold, n.Release))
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

        /// <summary>Ages the voices and sets their volumes (envelope × peak × <paramref name="bus"/>); ends finished ones.</summary>
        public void TickVoices(float dt, float bus)
        {
            dt = AudioClock.Clamp(dt);
            foreach (Voice v in m_Voices)
            {
                if (!v.Active || v.Output == null) continue;
                v.Age += dt;
                if (v.StealLeft > 0f)
                {
                    v.StealLeft -= dt;
                    if (v.StealLeft <= 0f) { v.StealLeft = 0f; Finish(v); }
                    else v.Output.Volume = v.StealFrom * (v.StealLeft / Mathf.Max(0.001f, v.StealDuration));
                    continue;
                }
                if (v.Age >= v.TotalDuration || !v.Output.IsPlaying) { Finish(v); continue; }
                v.Output.Volume = Envelope(Shape, v.Age, v.Attack, v.Hold, v.Release) * v.PeakGain * bus;
            }
        }

        static void Finish(Voice v)
        {
            v.Active = false;
            v.Output.Volume = 0f;
            if (v.Output.IsPlaying) v.Output.Stop();
        }

        /// <summary>
        /// The envelope level (0..1) at <paramref name="age"/>; pure. <see cref="EnvelopeShape.Linear"/> is chapter 4's
        /// original expression, <see cref="EnvelopeShape.SmoothStep"/> chapter 5's, both kept exactly.
        /// </summary>
        public static float Envelope(EnvelopeShape shape, float age, float attack, float hold, float release)
        {
            if (shape == EnvelopeShape.Linear)
                return age < attack ? (attack > 0.001f ? age / attack : 1f)
                    : age < attack + hold ? 1f
                    : 1f - Mathf.Clamp01((age - attack - hold) / Mathf.Max(0.001f, release));
            float env;
            if (age < attack) env = attack > 0.001f ? age / attack : 1f;
            else if (age < attack + hold) env = 1f;
            else env = release > 0.001f ? Mathf.Clamp01(1f - (age - attack - hold) / release) : 0f;
            return Mathf.SmoothStep(0f, 1f, env);
        }

        /// <summary>Drop every queued note and silence every voice (Reset Puzzle, a new cadence).</summary>
        public void ClearQueue() => m_Queue.Clear();

        public void StopAll()
        {
            m_Queue.Clear();
            foreach (Voice v in m_Voices)
            {
                v.Active = false;
                v.StealLeft = 0f;
                v.StealDuration = 0f;
                if (v.Output != null && v.Output.IsPlaying) v.Output.Stop();
            }
        }

        /// <summary>
        /// Clears any pending queued notes and fades every currently sounding voice linearly to silence over
        /// <paramref name="releaseSeconds"/> (0.15 s on puzzle reset / load, aligned with PuzzleDirector's fade-out).
        /// </summary>
        public void SoftStopAll(float releaseSeconds = SoftStopReleaseSeconds)
        {
            m_Queue.Clear();
            float dur = Mathf.Max(0.001f, releaseSeconds);
            foreach (Voice v in m_Voices)
            {
                if (!v.Active || v.Output == null || !v.Output.IsPlaying)
                {
                    v.Active = false;
                    v.StealLeft = 0f;
                    v.StealDuration = 0f;
                    continue;
                }
                v.StealFrom = v.Output.Volume;
                v.StealDuration = dur;
                v.StealLeft = dur;
            }
        }

        public void SetPaused(bool paused)
        {
            foreach (Voice v in m_Voices)
            {
                if (v.Output == null) continue;
                if (paused && v.Output.IsPlaying) v.Output.Pause();
                else if (!paused) v.Output.UnPause();
            }
        }

        /// <summary>Pause / resume one loose source the way the voices are (decks, motif players).</summary>
        public static void TogglePause(AudioSource src, bool paused)
        {
            if (src == null) return;
            if (paused && src.isPlaying) src.Pause();
            else if (!paused) src.UnPause();
        }

        public static void BeginSourceFade(AudioSource src, ref float fadeLeft, ref float fadeFrom, float releaseSeconds = SoftStopReleaseSeconds)
        {
            if (src == null || !src.isPlaying) { fadeLeft = 0f; fadeFrom = 0f; return; }
            AudioBus.Unregister(src);
            fadeFrom = src.volume;
            fadeLeft = Mathf.Max(0.001f, releaseSeconds);
        }

        public static void TickSourceFade(AudioSource src, ref float fadeLeft, float fadeFrom, float dt, float releaseSeconds = SoftStopReleaseSeconds)
        {
            if (fadeLeft <= 0f) return;
            fadeLeft -= AudioClock.Clamp(dt);
            if (src == null) { fadeLeft = 0f; return; }
            if (fadeLeft <= 0f) { fadeLeft = 0f; src.volume = 0f; src.Stop(); }
            else src.volume = fadeFrom * (fadeLeft / Mathf.Max(0.001f, releaseSeconds));
        }

        /// <summary>
        /// Starts the note in a free voice. With the pool full it starts a short release on the oldest sounding voice and
        /// returns false (the caller keeps the note and retries after <see cref="StealReleaseSeconds"/>). True when the
        /// note started or can never start (no clip).
        /// </summary>
        bool Spawn(SoundId id, float pitchRatio, float gain, float pan, float attack, float hold, float release)
        {
            AudioClip clip = m_Pick(id);
            if (clip == null) return true;
            Voice slot = AcquireSlot();
            if (slot == null) return false;
            if (slot.Output == null) return true;

            float pitch = Mathf.Clamp(pitchRatio * PitchMod, MinPitch, MaxPitch);
            float usable = clip.length / Mathf.Max(MinPitch, pitch);
            float scale = usable < attack + hold + release ? usable / Mathf.Max(0.5f, attack + hold + release) : 1f;

            slot.Age = 0f;
            slot.Attack = attack * scale;
            slot.Hold = hold * scale;
            slot.Release = release * scale;
            slot.PeakGain = gain;
            slot.Active = true;
            float clampedPan = Mathf.Clamp(pan, -MaxPan, MaxPan);
            slot.Output.Start(clip, pitch, clampedPan);
            NoteStarted?.Invoke(new ChamberNote(id, pitch, gain, clampedPan, slot.Attack, slot.Hold, slot.Release));
            return true;
        }

        Voice AcquireSlot()
        {
            int n = m_Voices.Count;
            if (m_SlotFree == null || m_SlotFree.Length != n) { m_SlotFree = new bool[n]; m_SlotAge = new float[n]; m_SlotStealing = new bool[n]; }
            for (int i = 0; i < n; i++)
            {
                Voice v = m_Voices[i];
                m_SlotFree[i] = !v.Active || (v.Output != null && !v.Output.IsPlaying && v.Age > 0.05f);
                m_SlotAge[i] = v.Age;
                m_SlotStealing[i] = v.StealLeft > 0f;
            }
            int pick = ChooseVoiceSlot(m_SlotFree, m_SlotAge, m_SlotStealing, out bool steal);
            if (pick < 0) return null;
            Voice slot = m_Voices[pick];
            if (!steal) { slot.StealLeft = 0f; return slot; }
            slot.StealFrom = slot.Output != null ? slot.Output.Volume : 0f;
            slot.StealDuration = StealReleaseSeconds;
            slot.StealLeft = StealReleaseSeconds;
            return null;
        }

        /// <summary>
        /// Pure slot choice (EditMode-tested): the first free slot (steal = false); otherwise the oldest slot that is not
        /// already being released (steal = true); −1 when every slot is already releasing.
        /// </summary>
        public static int ChooseVoiceSlot(bool[] free, float[] ages, bool[] stealing, out bool steal)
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

        /// <summary>The runtime voice output: one 2D stereo <see cref="AudioSource"/>.</summary>
        public sealed class SourceOutput : IChamberVoiceOutput
        {
            public AudioSource Source { get; }
            public SourceOutput(AudioSource source) => Source = source;
            public bool IsPlaying => Source != null && Source.isPlaying;
            public float Volume { get => Source != null ? Source.volume : 0f; set { if (Source != null) Source.volume = value; } }

            public void Start(AudioClip clip, float pitch, float pan)
            {
                if (Source == null) return;
                Source.Stop();
                Source.clip = clip;
                Source.pitch = pitch;
                Source.panStereo = pan;
                Source.volume = 0f;
                Source.Play();
            }

            public void Stop() { if (Source != null) Source.Stop(); }
            public void Pause() { if (Source != null) Source.Pause(); }
            public void UnPause() { if (Source != null) Source.UnPause(); }
        }
    }

    /// <summary>
    /// Two looping bed decks with an equal-power crossfade and a slewed low-pass (chapter 4's original deck law, also
    /// used by the ch1–3 director). <see cref="Tick"/> starts deck A with <c>initial()</c> on first use.
    /// </summary>
    public sealed class ChamberDecks
    {
        readonly AudioSource m_A, m_B;
        readonly AudioLowPassFilter m_FilterA, m_FilterB;
        bool m_AIsPrimary = true;
        float m_Blend = 1f;
        AudioClip m_PendingClip;

        public ChamberDecks(Transform parent, string prefix, float cutoff, int priority = ChamberEngine.BedPriority)
        {
            m_A = ChamberEngine.CreateStereo(parent, prefix + "A", true, cutoff, out m_FilterA, priority);
            m_B = ChamberEngine.CreateStereo(parent, prefix + "B", true, cutoff, out m_FilterB, priority);
        }

        public AudioSource A => m_A;
        public AudioSource B => m_B;
        public float Blend => m_Blend;
        public AudioSource Primary => m_AIsPrimary ? m_A : m_B;
        public AudioSource Secondary => m_AIsPrimary ? m_B : m_A;
        public bool HasPendingCrossfade => m_PendingClip != null;

        /// <summary>
        /// Crossfade cleanly to <paramref name="clip"/> without jumping either deck's volume:
        /// returning to the deck still fading out continues from <c>1 - m_Blend</c>; switching to a third
        /// clip while both decks are audible lets the quieter deck finish fading to 0 first before swapping.
        /// </summary>
        public void Crossfade(AudioClip clip)
        {
            if (clip == null) return;
            AudioSource primary = Primary;
            AudioSource idle = Secondary;

            if (primary.clip == null)
            {
                primary.clip = clip;
                primary.time = 0f;
                primary.Play();
                m_Blend = 1f;
                m_PendingClip = null;
                return;
            }
            if (primary.clip == clip)
            {
                m_PendingClip = null;
                if (!primary.isPlaying) primary.Play();
                return;
            }
            if (idle.clip == clip)
            {
                m_PendingClip = null;
                if (m_Blend >= 0.999f)
                {
                    idle.time = 0f;
                    if (!idle.isPlaying) idle.Play();
                    m_AIsPrimary = !m_AIsPrimary;
                    m_Blend = 0f;
                }
                else
                {
                    if (!idle.isPlaying) idle.Play();
                    m_AIsPrimary = !m_AIsPrimary;
                    m_Blend = 1f - m_Blend;
                }
                return;
            }

            // Switching to a third clip: if the idle deck is silent we can swap right away; otherwise fade the
            // quieter of the two decks smoothly down to 0 first so neither clip ever cuts or jumps in mid-air.
            if (m_Blend >= 0.999f)
            {
                m_PendingClip = null;
                idle.Stop();
                idle.clip = clip;
                idle.time = 0f;
                idle.Play();
                m_AIsPrimary = !m_AIsPrimary;
                m_Blend = 0f;
                return;
            }
            if (m_Blend < 0.5f)
            {
                m_AIsPrimary = !m_AIsPrimary;
                m_Blend = 1f - m_Blend;
            }
            m_PendingClip = clip;
        }

        public void Tick(float dt, float gain, float cutoff, float crossfadeSeconds, Func<AudioClip> initial,
            float cutoffSlew = 800f, float pitch = 1f)
        {
            dt = AudioClock.Clamp(dt);
            if (m_A.clip == null && initial != null)
            {
                AudioClip init = initial();
                if (init != null)
                {
                    m_A.clip = init;
                    m_A.Play();
                }
            }
            if (m_A.clip == null) return;

            m_Blend = Mathf.MoveTowards(m_Blend, 1f, dt / Mathf.Max(0.01f, crossfadeSeconds));
            if (m_Blend >= 0.999f)
            {
                AudioSource idle = Secondary;
                if (m_PendingClip != null)
                {
                    AudioClip next = m_PendingClip;
                    m_PendingClip = null;
                    idle.Stop();
                    idle.clip = next;
                    idle.time = 0f;
                    idle.Play();
                    m_AIsPrimary = !m_AIsPrimary;
                    m_Blend = 0f;
                }
                else if (idle.isPlaying)
                {
                    idle.Stop();
                }
            }

            float primaryW = Mathf.Sin(m_Blend * Mathf.PI * 0.5f);
            float secondaryW = Mathf.Cos(m_Blend * Mathf.PI * 0.5f);
            m_A.volume = (m_AIsPrimary ? primaryW : secondaryW) * gain;
            m_B.volume = (m_AIsPrimary ? secondaryW : primaryW) * gain;
            m_A.pitch = pitch;
            m_B.pitch = pitch;
            if (m_FilterA != null) m_FilterA.cutoffFrequency = Mathf.MoveTowards(m_FilterA.cutoffFrequency, cutoff, dt * cutoffSlew);
            if (m_FilterB != null) m_FilterB.cutoffFrequency = Mathf.MoveTowards(m_FilterB.cutoffFrequency, cutoff, dt * cutoffSlew);
        }

        public void SetPaused(bool paused)
        {
            ChamberEngine.TogglePause(m_A, paused);
            ChamberEngine.TogglePause(m_B, paused);
        }
    }
}
