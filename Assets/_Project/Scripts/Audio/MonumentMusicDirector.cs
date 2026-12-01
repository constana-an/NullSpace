using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Audio
{
    /// <summary>
    /// Chapter 5 (<c>Level_C5_Monument</c>) whole-chapter chamber score engine on the <see cref="AudioBusId.Music"/> bus.
    /// Orchestrates real CC0 VSCO-2-CE chamber instruments (Upright Piano, Concert Harp, Cello Section, Pipe Organ,
    /// Tubular Bell, Bowed Cymbal) over seamless 16 s stereo harmonic synth foundations (which also serve as full fallback
    /// when no <see cref="SO_SoundBank"/> clips are loaded):
    /// <list type="bullet">
    /// <item><b>Prelude (S1–S4)</b>: sparse Cello fifths and quiet Piano two-note breaths with an opening chapter toll;</item>
    /// <item><b>Act I (H1 dome reveal &amp; 3 Wings)</b>: Pipe Organ and Harp voices unlock progressively as Wings 1–3
    /// latch, each triggering an orchestrated cadence (Cello + Organ + Piano + Tubular Bell);</item>
    /// <item><b>Act II (N1–N5 Pilgrimage)</b>: ascending lock-corridor tension resolving into a D Lydian chamber swell
    /// inside the 40 m Newton sphere (<c>Room_N5</c>);</item>
    /// <item><b>Act III (Nightfall &amp; 5 Night Stars)</b>: Bowed Cymbal breath &amp; nocturnal A-minor/Lydian shift on
    /// <see cref="NightDirector.NightFell"/>, staggered Harp/Piano star-sympathy echoes on each star, and a 5/5 finale choir.</item>
    /// </list>
    /// </summary>
    public sealed class MonumentMusicDirector : MonoBehaviour
    {
        enum PaletteId
        {
            DayCourtyard,
            DayHall,
            DayLibrary,
            DayPavilion,
            DayCrypt,
            DayCenotaph,
            NightOuter,
            NightCrypt,
            NightCenotaph
        }

        enum MotifKind
        {
            ChapterOpening,
            Wing1,
            Wing2,
            Wing3,
            CenotaphArrival,
            NightfallPrelude,
            /// <summary>c5-p0 P1-2: the fifth night star, a short gathering figure (no longer the full cadence).</summary>
            AllStarsConverged,
            /// <summary>c5-p0 P1-2: the full night cadence, when the N5 finale's light reaches the sarcophagus and runs to the wall.</summary>
            NightCadence
        }

        /// <summary>Full night cadences started since the scene loaded (tests: one per finale show, never stacked).</summary>
        public int NightCadenceCount { get; private set; }
        /// <summary>The last motif started (tests / logs).</summary>
        public string LastMotif { get; private set; } = "";

        readonly struct ChordSpec
        {
            public readonly float BassHz;
            public readonly float UpperHz;
            public readonly float[] MelodyPoolHz;

            public ChordSpec(float bassHz, float upperHz, params float[] melodyPoolHz)
            {
                BassHz = bassHz;
                UpperHz = upperHz;
                MelodyPoolHz = melodyPoolHz;
            }
        }

        struct ScheduledNote
        {
            public float Delay;
            public SoundId Instrument;
            public float BaseHz;
            public float TargetHz;
            public float Gain;
            public float Pan;
            public float Attack;
            public float Hold;
            public float Release;
        }

        sealed class ChamberVoice
        {
            public AudioSource Source;
            public float Age;
            public float Attack;
            public float Hold;
            public float Release;
            public float PeakGain;
            public bool Active;
            /// <summary>Being stolen: fading from <see cref="StealFrom"/> to silence over the seconds left (P1-3).</summary>
            public float StealLeft;
            public float StealFrom;

            public float TotalDuration => Attack + Hold + Release;
        }

        const int SampleRate = 44100;
        const int Channels = 2;
        const float LoopSeconds = 16f;
        const int CrossfadeFrames = SampleRate;
        const float CrossfadeSeconds = 4.5f;
        const float MasterMusicLevel = 0.42f;
        const float ChordIntervalSeconds = 7.6f;
        const float BeatSeconds = 1.15f; // ~52 BPM calm architectural breath
        const int VoicePoolSize = 14;
        /// <summary>
        /// c5-p0 P1-3: a full pool no longer cuts its oldest voice dead (Stop() under a sounding note = a click). The oldest
        /// sounding voice gets this short release instead, and the new note waits that long in the queue for the slot.
        /// </summary>
        public const float StealReleaseSeconds = 0.06f;

        // Measured fundamental frequencies of the installed VSCO-2-CE clips
        const float PianoA3Hz = 220.00f;
        const float PianoA4Hz = 440.00f;
        const float HarpD4Hz = 291.50f;
        const float HarpA4Hz = 437.50f;
        const float CelloD2Hz = 73.42f;
        const float CelloA2Hz = 110.00f;
        const float OrganC3Hz = 130.81f;
        const float OrganFs3Hz = 185.00f;
        const float BellG4Hz = 392.00f;

        public static MonumentMusicDirector Active { get; private set; }

        readonly Dictionary<PaletteId, AudioClip> m_Palettes = new Dictionary<PaletteId, AudioClip>();
        readonly Dictionary<MotifKind, AudioClip> m_Motifs = new Dictionary<MotifKind, AudioClip>();
        readonly List<AudioClip> m_BloomClips = new List<AudioClip>();
        readonly List<ChamberVoice> m_Voices = new List<ChamberVoice>(VoicePoolSize);
        bool[] m_SlotFree, m_SlotStealing;   // AcquireVoiceSlot scratch (no allocation per note)
        float[] m_SlotAge;
        readonly List<ScheduledNote> m_NoteQueue = new List<ScheduledNote>(16);

        AudioSource m_DeckA, m_DeckB, m_BloomSource, m_MotifSource;
        AudioLowPassFilter m_FilterA, m_FilterB;
        bool m_ActiveIsA = true;
        PaletteId m_CurrentPalette;
        bool m_HasPalette;
        float m_Blend = 1f;
        float m_DeckLevel;
        float m_Cutoff = 1800f;
        float m_PitchMod = 1f;
        float m_MotifLevel;

        // Harmony & minimalist chamber phrase timers
        float m_ChordTimer = 0.6f;
        int m_ChordStep;
        float m_PhraseTimer = 3.2f;
        int m_PhraseCounter;
        float m_BloomTimer = 6f;
        float m_StillSeconds;
        Vector3 m_LastPlayerPos;
        bool m_HasPlayerPos;
        bool m_Paused;
        float m_FindCooldown;

        // Chapter macro-progression state
        bool m_BaselineReady;
        int m_LastLatchCount;
        bool m_CenotaphEntered;
        bool m_OpeningPlayed;
        float m_OpeningDelay = 1.15f;
        float m_NightfallBreath;
        bool m_StarSympathyPending;
        float m_StarSympathyDelay;

        RoomGraphManager m_Graph;
        PlayerMotor m_Player;
        PuzzleDirector m_Puzzle;
        BoulleeDomeReveal m_Dome;

        void Awake()
        {
            Active = this;
            m_DeckA = CreateStereoSource("MonumentMusic_A", loop: true, out m_FilterA);
            m_DeckB = CreateStereoSource("MonumentMusic_B", loop: true, out m_FilterB);
            m_BloomSource = CreateStereoSource("MonumentMusic_Bloom", loop: false, out _);
            m_MotifSource = CreateStereoSource("MonumentMusic_Motif", loop: false, out _);
            for (int i = 0; i < VoicePoolSize; i++)
            {
                AudioSource v = CreateStereoSource($"MonumentChamber_{i:D2}", loop: false, out _);
                m_Voices.Add(new ChamberVoice { Source = v });
            }
            NightDirector.StarLit += OnStarLit;
            NightDirector.NightFell += OnNightFell;
            BoulleeNightFinale.ReachedSarcophagus += OnFinaleReachedSarcophagus;
        }

        /// <summary>c5-p0 P1-2: the N5 finale's light arrives at the sarcophagus: the full cadence (once per show; the show
        /// raises it once, and a pause does not re-raise it).</summary>
        void OnFinaleReachedSarcophagus(BoulleeNightFinale _)
        {
            NightCadenceCount++;
            m_NoteQueue.Clear(); // the cadence is the music now: no leftover phrase notes under it
            PlayMotif(MotifKind.NightCadence, 0.38f);
        }

        void Start()
        {
            m_Puzzle = FindPuzzle();
            if (m_Puzzle != null) m_Puzzle.PuzzleReset += OnPuzzleReset;
        }

        AudioSource CreateStereoSource(string goName, bool loop, out AudioLowPassFilter filter)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.volume = 0f;
            filter = loop ? go.AddComponent<AudioLowPassFilter>() : null;
            if (filter != null) filter.cutoffFrequency = 1800f;
            return src;
        }

        void OnDestroy()
        {
            NightDirector.StarLit -= OnStarLit;
            NightDirector.NightFell -= OnNightFell;
            BoulleeNightFinale.ReachedSarcophagus -= OnFinaleReachedSarcophagus;
            if (m_Puzzle != null) m_Puzzle.PuzzleReset -= OnPuzzleReset;
            if (Active == this) Active = null;
            foreach (AudioClip c in m_Palettes.Values) if (c != null) Destroy(c);
            foreach (AudioClip c in m_Motifs.Values) if (c != null) Destroy(c);
            foreach (AudioClip c in m_BloomClips) if (c != null) Destroy(c);
            m_Palettes.Clear();
            m_Motifs.Clear();
            m_BloomClips.Clear();
        }

        void OnPuzzleReset()
        {
            m_BaselineReady = false;
            m_LastLatchCount = 0;
            m_CenotaphEntered = false;
            m_OpeningPlayed = false;
            m_OpeningDelay = 1.15f;
            m_NightfallBreath = 0f;
            m_StarSympathyPending = false;
            m_ChordStep = 0;
            m_ChordTimer = 0.6f;
            m_PhraseTimer = 3.2f;
            m_NoteQueue.Clear();
            if (m_MotifSource != null && m_MotifSource.isPlaying) m_MotifSource.Stop();
            if (m_BloomSource != null && m_BloomSource.isPlaying) m_BloomSource.Stop();
            foreach (ChamberVoice v in m_Voices)
            {
                v.Active = false;
                v.StealLeft = 0f;
                if (v.Source != null && v.Source.isPlaying) v.Source.Stop();
            }
        }

        void OnStarLit(string _, int count, int total)
        {
            if (total > 0 && count >= total)
            {
                m_StarSympathyPending = false;
                PlayMotif(MotifKind.AllStarsConverged, 0.36f);
                return;
            }
            m_StarSympathyPending = true;
            m_StarSympathyDelay = 1.15f;
        }

        void OnNightFell()
        {
            m_NightfallBreath = 3.5f;
            m_ChordStep = 0;
            m_ChordTimer = 1.4f;
            m_NoteQueue.Clear();
            PlayMotif(MotifKind.NightfallPrelude, 0.34f);
        }

        void Update()
        {
            float dt = GameClock.UnscaledDeltaTime;
            bool paused = GamePause.IsPaused || Time.timeScale <= 0f;
            HandlePause(paused);
            if (paused) return;

            ResolveReferences();
            UpdateStillness(dt);

            bool night = LevelTime.LevelCurrent == TimeOfDay.Night;
            string roomId = m_Graph != null && m_Graph.PlayerRoom != null ? m_Graph.PlayerRoom.RoomId : null;
            string zone = roomId != null ? m_Graph.ZoneOfRoom(roomId) : "S";
            int latched = m_Graph != null && m_Graph.Latch != null ? m_Graph.Latch.LatchedCount : 0;

            UpdateChapterArc(dt, roomId, latched, night);

            PaletteId desired = SelectPalette(zone, roomId, night);
            if (!m_HasPalette)
            {
                m_HasPalette = true;
                m_CurrentPalette = desired;
                m_DeckA.clip = GetPaletteClip(desired);
                m_DeckA.Play();
                m_Blend = 1f;
                m_ActiveIsA = true;
                SoundPlayer.LogPlay(SoundId.AmbientDrone, $"monument_{desired}", AudioBusId.Music);
            }
            else if (desired != m_CurrentPalette)
            {
                m_CurrentPalette = desired;
                m_ChordStep = 0;
                m_ChordTimer = Mathf.Min(m_ChordTimer, 1.4f);
                AudioSource incoming = m_ActiveIsA ? m_DeckB : m_DeckA;
                incoming.clip = GetPaletteClip(desired);
                incoming.time = 0f;
                incoming.Play();
                m_ActiveIsA = !m_ActiveIsA;
                m_Blend = 1f - m_Blend;
                SoundPlayer.LogPlay(SoundId.AmbientDrone, $"monument_{desired}", AudioBusId.Music);
            }

            m_Blend = Mathf.MoveTowards(m_Blend, 1f, dt / CrossfadeSeconds);

            float targetLevel = ComputeTargetPresence(zone, roomId, latched, night);
            m_DeckLevel = Mathf.MoveTowards(m_DeckLevel, targetLevel, dt * (m_NightfallBreath > 0f ? 0.9f : 0.42f));

            float targetCutoff = ComputeTargetCutoff(zone, roomId, latched, night);
            m_Cutoff = Mathf.MoveTowards(m_Cutoff, targetCutoff, dt * 500f);

            float targetPitch = ComputeScalePitch(m_Graph != null ? m_Graph.PlayerRoom : null, night);
            m_PitchMod = Mathf.MoveTowards(m_PitchMod, targetPitch, dt * 0.08f);

            float bus = AudioBus.Effective(AudioBusId.Music);
            // Synth bed softly recedes beneath real chamber voices when CC0 instruments are available
            bool hasChamber = HasChamberBank();
            float synthScale = hasChamber ? 0.56f : 1f;
            float volActive = MasterMusicLevel * synthScale * m_DeckLevel * m_Blend * bus;
            float volOld = MasterMusicLevel * synthScale * m_DeckLevel * (1f - m_Blend) * bus;

            AudioSource active = m_ActiveIsA ? m_DeckA : m_DeckB;
            AudioSource old = m_ActiveIsA ? m_DeckB : m_DeckA;
            active.volume = volActive;
            active.pitch = m_PitchMod;
            old.volume = volOld;
            old.pitch = m_PitchMod;
            if (m_Blend >= 0.999f && old.isPlaying) old.Stop();

            if (m_FilterA != null) m_FilterA.cutoffFrequency = m_Cutoff;
            if (m_FilterB != null) m_FilterB.cutoffFrequency = m_Cutoff;
            if (m_MotifSource != null && m_MotifSource.isPlaying)
                m_MotifSource.volume = m_MotifLevel * bus;

            UpdateScheduledNotes(dt, bus);
            UpdateChamberVoices(dt, bus, m_PitchMod);
            UpdateChamberHarmonyAndPhrases(dt, desired, zone, roomId, latched, night, bus, hasChamber);
            UpdateBlooms(dt, zone, latched, night, bus, hasChamber);
        }

        static bool HasChamberBank() =>
            SoundBank.HasClips(SoundId.MonumentPianoA3) && SoundBank.HasClips(SoundId.MonumentCelloD2);

        void UpdateChapterArc(float dt, string roomId, int latched, bool night)
        {
            if (m_NightfallBreath > 0f) m_NightfallBreath = Mathf.Max(0f, m_NightfallBreath - dt);

            bool playing = m_Puzzle == null || (m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending);
            if (!m_BaselineReady)
            {
                if (m_Graph != null && roomId != null)
                {
                    m_BaselineReady = true;
                    m_LastLatchCount = latched;
                    m_CenotaphEntered = roomId == "Room_N5";
                    if (latched > 0 || roomId != "Room_S1" || night) m_OpeningPlayed = true;
                }
                return;
            }

            if (!playing) return;

            if (!m_OpeningPlayed && roomId == "Room_S1" && !night && latched == 0)
            {
                m_OpeningDelay -= dt;
                if (m_OpeningDelay <= 0f)
                {
                    m_OpeningPlayed = true;
                    PlayMotif(MotifKind.ChapterOpening, 0.30f);
                }
            }

            if (latched > m_LastLatchCount)
            {
                m_LastLatchCount = latched;
                MotifKind wingMotif = latched switch
                {
                    1 => MotifKind.Wing1,
                    2 => MotifKind.Wing2,
                    _ => MotifKind.Wing3,
                };
                PlayMotif(wingMotif, 0.36f);
            }
            else if (latched < m_LastLatchCount)
            {
                m_LastLatchCount = latched;
            }

            if (!m_CenotaphEntered && roomId == "Room_N5")
            {
                m_CenotaphEntered = true;
                PlayMotif(MotifKind.CenotaphArrival, 0.34f);
            }
        }

        void PlayMotif(MotifKind kind, float level)
        {
            LastMotif = kind.ToString();
            if (HasChamberBank())
            {
                ScheduleChamberMotif(kind, level);
                SoundPlayer.LogPlay(SoundId.MonumentBell, $"monument_chamber_motif_{kind}", AudioBusId.Music);
                return;
            }
            if (m_MotifSource == null) return;
            float bus = AudioBus.Effective(AudioBusId.Music);
            if (!m_Motifs.TryGetValue(kind, out AudioClip clip) || clip == null)
                m_Motifs[kind] = clip = SynthesizeMotif(kind);
            m_MotifLevel = level;
            m_MotifSource.clip = clip;
            m_MotifSource.volume = level * bus;
            m_MotifSource.Play();
            SoundPlayer.LogPlay(SoundId.AmbientDrone, $"monument_motif_{kind}", AudioBusId.Music);
        }

        void ScheduleChamberMotif(MotifKind kind, float level)
        {
            float gain = level * 0.85f;
            switch (kind)
            {
                case MotifKind.ChapterOpening:
                    QueueVoice(0.0f, SoundId.MonumentCelloD2, CelloD2Hz, 73.42f, gain * 0.85f, 0f, 1.4f, 2.8f, 1.8f);
                    QueueVoice(0.2f, SoundId.MonumentPianoA3, PianoA3Hz, 293.66f, gain * 0.72f, -0.22f, 0.02f, 3.6f, 1.2f);
                    QueueVoice(1.0f, SoundId.MonumentPianoA4, PianoA4Hz, 440.00f, gain * 0.78f, 0.24f, 0.02f, 3.8f, 1.2f);
                    QueueVoice(1.8f, SoundId.MonumentTubularBell, BellG4Hz, 293.66f, gain * 0.36f, 0f, 0.02f, 4.5f, 1.8f);
                    break;

                case MotifKind.Wing1:
                    QueueVoice(0.0f, SoundId.MonumentCelloD2, CelloD2Hz, 73.42f, gain * 0.90f, -0.15f, 1.2f, 2.8f, 1.8f);
                    QueueVoice(0.15f, SoundId.MonumentOrganC3, OrganC3Hz, 146.83f, gain * 0.45f, 0.10f, 1.4f, 2.6f, 1.8f);
                    QueueVoice(0.25f, SoundId.MonumentPianoA3, PianoA3Hz, 220.00f, gain * 0.78f, -0.26f, 0.02f, 3.6f, 1.2f);
                    QueueVoice(0.95f, SoundId.MonumentPianoA4, PianoA4Hz, 329.63f, gain * 0.82f, 0.22f, 0.02f, 3.8f, 1.2f);
                    QueueVoice(1.30f, SoundId.MonumentTubularBell, BellG4Hz, 293.66f, gain * 0.42f, 0f, 0.02f, 4.8f, 1.8f);
                    break;

                case MotifKind.Wing2:
                    QueueVoice(0.0f, SoundId.MonumentCelloA2, CelloA2Hz, 110.00f, gain * 0.92f, 0f, 1.1f, 3.0f, 1.8f);
                    QueueVoice(0.15f, SoundId.MonumentOrganFs3, OrganFs3Hz, 220.00f, gain * 0.48f, -0.12f, 1.3f, 2.8f, 1.8f);
                    QueueVoice(0.20f, SoundId.MonumentPianoA3, PianoA3Hz, 220.00f, gain * 0.74f, -0.28f, 0.02f, 3.4f, 1.2f);
                    QueueVoice(0.75f, SoundId.MonumentHarpD4, HarpD4Hz, 329.63f, gain * 0.70f, 0.25f, 0.02f, 3.4f, 1.0f);
                    QueueVoice(1.30f, SoundId.MonumentPianoA4, PianoA4Hz, 440.00f, gain * 0.82f, -0.12f, 0.02f, 3.8f, 1.2f);
                    QueueVoice(1.85f, SoundId.MonumentTubularBell, BellG4Hz, 440.00f, gain * 0.44f, 0.18f, 0.02f, 4.8f, 1.8f);
                    break;

                case MotifKind.Wing3:
                    QueueVoice(0.0f, SoundId.MonumentCelloD2, CelloD2Hz, 73.42f, gain * 0.96f, 0f, 1.0f, 3.4f, 1.8f);
                    QueueVoice(0.10f, SoundId.MonumentOrganFs3, OrganFs3Hz, 185.00f, gain * 0.56f, 0f, 1.2f, 3.2f, 1.8f);
                    QueueVoice(0.20f, SoundId.MonumentBowedCymbal, 1f, 0.96f, gain * 0.34f, 0f, 1.2f, 2.4f, 2.0f);
                    QueueVoice(0.30f, SoundId.MonumentPianoA3, PianoA3Hz, 220.00f, gain * 0.78f, -0.32f, 0.02f, 3.6f, 1.2f);
                    QueueVoice(0.80f, SoundId.MonumentHarpD4, HarpD4Hz, 293.66f, gain * 0.76f, 0.30f, 0.02f, 3.4f, 1.0f);
                    QueueVoice(1.30f, SoundId.MonumentPianoA4, PianoA4Hz, 369.99f, gain * 0.84f, -0.10f, 0.02f, 4.0f, 1.2f);
                    QueueVoice(1.85f, SoundId.MonumentHarpA4, HarpA4Hz, 587.33f, gain * 0.78f, 0.18f, 0.02f, 3.6f, 1.0f);
                    QueueVoice(2.15f, SoundId.MonumentTubularBell, BellG4Hz, 587.33f, gain * 0.48f, 0f, 0.02f, 5.2f, 1.8f);
                    break;

                case MotifKind.CenotaphArrival:
                    QueueVoice(0.0f, SoundId.MonumentCelloD2, CelloD2Hz, 73.42f, gain * 0.95f, -0.10f, 1.4f, 3.4f, 1.6f);
                    QueueVoice(0.20f, SoundId.MonumentOrganFs3, OrganFs3Hz, 185.00f, gain * 0.54f, 0.14f, 1.5f, 3.2f, 1.8f);
                    QueueVoice(0.45f, SoundId.MonumentBowedCymbal, 1f, 1.00f, gain * 0.30f, 0f, 1.4f, 2.4f, 2.0f);
                    QueueVoice(0.65f, SoundId.MonumentHarpD4, HarpD4Hz, 293.66f, gain * 0.76f, -0.26f, 0.02f, 3.6f, 1.0f);
                    QueueVoice(1.25f, SoundId.MonumentPianoA4, PianoA4Hz, 369.99f, gain * 0.80f, 0.22f, 0.02f, 3.8f, 1.2f);
                    QueueVoice(1.90f, SoundId.MonumentHarpA4, HarpA4Hz, 440.00f, gain * 0.78f, 0f, 0.02f, 3.8f, 1.0f);
                    break;

                case MotifKind.NightfallPrelude:
                    QueueVoice(0.0f, SoundId.MonumentBowedCymbal, 1f, 0.90f, gain * 0.38f, 0f, 1.2f, 2.6f, 2.2f);
                    QueueVoice(0.35f, SoundId.MonumentTubularBell, BellG4Hz, 220.00f, gain * 0.44f, 0f, 0.02f, 5.4f, 1.8f);
                    QueueVoice(0.85f, SoundId.MonumentCelloA2, CelloA2Hz, 110.00f, gain * 0.85f, 0f, 1.6f, 2.8f, 1.8f);
                    QueueVoice(1.20f, SoundId.MonumentPianoA3, PianoA3Hz, 220.00f, gain * 0.74f, -0.25f, 0.02f, 3.8f, 1.2f);
                    QueueVoice(2.05f, SoundId.MonumentHarpA4, HarpA4Hz, 329.63f, gain * 0.72f, 0.26f, 0.02f, 3.6f, 1.0f);
                    QueueVoice(2.85f, SoundId.MonumentPianoA4, PianoA4Hz, 493.88f, gain * 0.76f, -0.08f, 0.02f, 3.8f, 1.2f);
                    break;

                case MotifKind.AllStarsConverged:
                    // c5-p0 P1-2: the fifth star only gathers (a rising figure that stays open); the cadence is N5's
                    QueueVoice(0.0f, SoundId.MonumentCelloD2, CelloD2Hz, 55.00f, gain * 0.80f, 0f, 1.0f, 1.8f, 1.4f);
                    QueueVoice(0.30f, SoundId.MonumentHarpD4, HarpD4Hz, 329.63f, gain * 0.74f, -0.24f, 0.02f, 2.4f, 1.0f);
                    QueueVoice(0.70f, SoundId.MonumentPianoA4, PianoA4Hz, 440.00f, gain * 0.76f, 0.20f, 0.02f, 2.6f, 1.1f);
                    QueueVoice(1.10f, SoundId.MonumentHarpA4, HarpA4Hz, 493.88f, gain * 0.70f, 0f, 0.02f, 2.6f, 1.0f);
                    break;

                default: // NightCadence: the full cadence (formerly the fifth star's)
                    QueueVoice(0.0f, SoundId.MonumentCelloD2, CelloD2Hz, 55.00f, gain * 0.98f, 0f, 1.4f, 3.4f, 1.8f);
                    QueueVoice(0.15f, SoundId.MonumentOrganFs3, OrganFs3Hz, 164.81f, gain * 0.56f, -0.14f, 1.5f, 3.4f, 1.8f);
                    QueueVoice(0.25f, SoundId.MonumentBowedCymbal, 1f, 1.02f, gain * 0.38f, 0f, 1.4f, 2.8f, 2.0f);
                    QueueVoice(0.35f, SoundId.MonumentPianoA3, PianoA3Hz, 220.00f, gain * 0.76f, -0.32f, 0.02f, 3.8f, 1.2f);
                    QueueVoice(0.85f, SoundId.MonumentHarpD4, HarpD4Hz, 329.63f, gain * 0.78f, 0.30f, 0.02f, 3.8f, 1.0f);
                    QueueVoice(1.35f, SoundId.MonumentPianoA4, PianoA4Hz, 440.00f, gain * 0.82f, -0.14f, 0.02f, 4.0f, 1.2f);
                    QueueVoice(1.85f, SoundId.MonumentHarpA4, HarpA4Hz, 554.37f, gain * 0.80f, 0.16f, 0.02f, 3.8f, 1.0f);
                    QueueVoice(2.25f, SoundId.MonumentTubularBell, BellG4Hz, 440.00f, gain * 0.50f, 0f, 0.02f, 5.4f, 1.8f);
                    break;
            }
        }

        void UpdateChamberHarmonyAndPhrases(
            float dt,
            PaletteId palette,
            string zone,
            string roomId,
            int latched,
            bool night,
            float bus,
            bool hasChamber)
        {
            if (!hasChamber || bus <= 0.001f) return;
            bool suppressed = (m_Puzzle != null && (m_Puzzle.Outro != null && m_Puzzle.Outro.IsPlaying || m_Puzzle.State != PuzzleState.Playing))
                              || (m_Dome != null && m_Dome.State == BoulleeDomeReveal.Phase.Playing)
                              || m_NightfallBreath > 0.6f;
            if (suppressed) return;

            ChordSpec[] prog = GetProgression(palette, zone, latched, night);
            ChordSpec chord = prog[m_ChordStep % prog.Length];

            // 1) Slow 4-chord architectural progression (~7.6s per chord): Cello foundation + progressive Pipe Organ
            m_ChordTimer -= dt;
            if (m_ChordTimer <= 0f)
            {
                m_ChordTimer = ChordIntervalSeconds;
                m_ChordStep = (m_ChordStep + 1) % prog.Length;
                chord = prog[m_ChordStep];

                float presence = Mathf.Clamp(m_DeckLevel, 0.55f, 1.15f);
                TriggerNearestCello(chord.BassHz, 0.25f * presence, -0.14f);
                // Unlock Pipe Organ body once Hall dome has closed / first wing latched / deep zones / Night
                bool domeClosed = m_Dome == null || m_Dome.State == BoulleeDomeReveal.Phase.Done;
                bool unlockOrgan = night || latched >= 1 || domeClosed || zone == "D" || zone == "N";
                if (unlockOrgan && zone != "S")
                    TriggerNearestOrgan(chord.UpperHz, (zone == "N" || night ? 0.14f : 0.11f) * presence, 0.16f);
            }

            // 2) Sparse minimalist chamber phrase (~52 BPM breathing clock, 2-4 chord/scale tones, never dense)
            m_PhraseTimer -= dt;
            if (m_PhraseTimer <= 0f)
            {
                ScheduleMinimalistPhrase(chord, zone, roomId, latched, night);
                bool prelude = !night && zone == "S" && latched == 0 && (m_Dome != null && m_Dome.State == BoulleeDomeReveal.Phase.Waiting);
                float baseRest = prelude ? 10.5f : (m_StillSeconds > 4f ? 11.0f : 7.6f);
                if (zone == "N" || (night && NightDirector.Active != null && NightDirector.Active.Stars.Count >= 3))
                    baseRest *= 0.84f;
                m_PhraseTimer = UnityEngine.Random.Range(baseRest, baseRest + 4.4f);
            }
        }

        void ScheduleMinimalistPhrase(ChordSpec chord, string zone, string roomId, int latched, bool night)
        {
            float[] pool = chord.MelodyPoolHz;
            if (pool == null || pool.Length == 0) return;

            int stars = night && NightDirector.Active != null ? NightDirector.Active.Stars.Count : 0;
            bool prelude = !night && zone == "S" && latched == 0 && (m_Dome != null && m_Dome.State == BoulleeDomeReveal.Phase.Waiting);
            int noteCount = prelude ? 2 : (m_StillSeconds > 4f ? 2 : (latched >= 2 || stars >= 2 || zone == "N" ? UnityEngine.Random.Range(3, 5) : UnityEngine.Random.Range(2, 4)));
            bool useHarp = (night && (m_PhraseCounter % 2 == 1 || stars >= 1))
                           || zone == "E"
                           || (zone == "N" && m_PhraseCounter % 2 == 1)
                           || (latched >= 2 && m_PhraseCounter % 3 == 2);
            m_PhraseCounter++;

            float presence = m_StillSeconds > 4f ? 0.72f : 0.92f;
            float baseGain = (useHarp ? 0.19f : 0.21f) * presence;
            float stepBeats = prelude ? 1.25f : (night ? 0.95f : 0.85f);
            float dir = (m_PhraseCounter % 2 == 0) ? 1f : -1f;
            int idx = dir > 0 ? 0 : pool.Length - 1;

            for (int k = 0; k < noteCount; k++)
            {
                float hz = pool[Mathf.Clamp(idx, 0, pool.Length - 1)];
                float pan = noteCount > 1 ? Mathf.Lerp(-0.34f, 0.34f, k / (float)(noteCount - 1)) : 0f;
                if (dir < 0) pan = -pan;

                if (useHarp)
                {
                    SoundId inst = hz < 365f ? SoundId.MonumentHarpD4 : SoundId.MonumentHarpA4;
                    float refHz = inst == SoundId.MonumentHarpD4 ? HarpD4Hz : HarpA4Hz;
                    QueueVoice(k * stepBeats * BeatSeconds, inst, refHz, hz, baseGain * (1f - k * 0.08f), pan, 0.02f, 3.6f, 1.1f);
                }
                else
                {
                    SoundId inst = hz < 315f ? SoundId.MonumentPianoA3 : SoundId.MonumentPianoA4;
                    float refHz = inst == SoundId.MonumentPianoA3 ? PianoA3Hz : PianoA4Hz;
                    QueueVoice(k * stepBeats * BeatSeconds, inst, refHz, hz, baseGain * (1f - k * 0.06f), pan, 0.015f, 3.8f, 1.2f);
                }

                // Gentle step or open 5th leap inside the chord scale
                int hop = (k == 1 && pool.Length >= 3) ? 2 : 1;
                idx = (idx + (dir > 0 ? hop : -hop) + pool.Length) % pool.Length;
            }
        }

        void TriggerNearestCello(float targetHz, float gain, float pan)
        {
            SoundId id = targetHz < 91f ? SoundId.MonumentCelloD2 : SoundId.MonumentCelloA2;
            float refHz = id == SoundId.MonumentCelloD2 ? CelloD2Hz : CelloA2Hz;
            SpawnOrWait(id, targetHz / refHz, gain, pan, attack: 2.1f, hold: 2.3f, release: 2.0f);
        }

        void TriggerNearestOrgan(float targetHz, float gain, float pan)
        {
            SoundId id = targetHz < 156f ? SoundId.MonumentOrganC3 : SoundId.MonumentOrganFs3;
            float refHz = id == SoundId.MonumentOrganC3 ? OrganC3Hz : OrganFs3Hz;
            SpawnOrWait(id, targetHz / refHz, gain, pan, attack: 2.2f, hold: 2.4f, release: 2.2f);
        }

        void QueueVoice(float delay, SoundId instrument, float baseHz, float targetHz, float gain, float pan, float attack, float hold, float release)
        {
            float ratio = baseHz <= 1.01f ? targetHz : targetHz / baseHz;
            m_NoteQueue.Add(new ScheduledNote
            {
                Delay = Mathf.Max(0f, delay),
                Instrument = instrument,
                BaseHz = baseHz,
                TargetHz = ratio,
                Gain = gain,
                Pan = pan,
                Attack = attack,
                Hold = hold,
                Release = release,
            });
        }

        void UpdateScheduledNotes(float dt, float bus)
        {
            for (int i = m_NoteQueue.Count - 1; i >= 0; i--)
            {
                ScheduledNote n = m_NoteQueue[i];
                n.Delay -= dt;
                if (n.Delay <= 0f)
                {
                    if (SpawnChamberVoice(n.Instrument, n.TargetHz, n.Gain, n.Pan, n.Attack, n.Hold, n.Release, bus))
                        m_NoteQueue.RemoveAt(i);
                    else
                    {
                        n.Delay = StealReleaseSeconds; // a voice is being released for it: try again then
                        m_NoteQueue[i] = n;
                    }
                }
                else
                {
                    m_NoteQueue[i] = n;
                }
            }
        }

        /// <summary>
        /// Starts the note in a free voice. With the pool full it starts a short release on the oldest sounding voice
        /// and returns false: the caller keeps the note and tries again after <see cref="StealReleaseSeconds"/> (direct
        /// calls queue it themselves). True when the note started or can never start (no clip).
        /// </summary>
        bool SpawnChamberVoice(SoundId id, float pitchRatio, float gain, float pan, float attack, float hold, float release, float bus = -1f)
        {
            AudioClip clip = SoundBank.Pick(id);
            if (clip == null) return true;
            ChamberVoice slot = AcquireVoiceSlot();
            if (slot == null) return false;
            if (slot.Source == null) return true;

            float pitch = Mathf.Clamp(pitchRatio * m_PitchMod, 0.55f, 1.85f);
            float usableClipSec = clip.length / Mathf.Max(0.55f, pitch);
            float scale = usableClipSec < attack + hold + release ? usableClipSec / Mathf.Max(0.5f, attack + hold + release) : 1f;

            slot.Age = 0f;
            slot.Attack = attack * scale;
            slot.Hold = hold * scale;
            slot.Release = release * scale;
            slot.PeakGain = gain;
            slot.Active = true;

            slot.Source.Stop();
            slot.Source.clip = clip;
            slot.Source.pitch = pitch;
            slot.Source.panStereo = Mathf.Clamp(pan, -0.7f, 0.7f);
            slot.Source.volume = 0f;
            slot.Source.Play();
            return true;
        }

        /// <summary>A direct (unqueued) note: started now, or queued for when its stolen voice has faded.</summary>
        void SpawnOrWait(SoundId id, float pitchRatio, float gain, float pan, float attack, float hold, float release)
        {
            if (SpawnChamberVoice(id, pitchRatio, gain, pan, attack, hold, release)) return;
            m_NoteQueue.Add(new ScheduledNote
            {
                Delay = StealReleaseSeconds, Instrument = id, BaseHz = 1f, TargetHz = pitchRatio,
                Gain = gain, Pan = pan, Attack = attack, Hold = hold, Release = release,
            });
        }

        /// <summary>
        /// The slot a new note may use now: a free one, or null after starting a short release on the oldest sounding
        /// voice that is not already releasing (the note waits for it).
        /// </summary>
        ChamberVoice AcquireVoiceSlot()
        {
            int n = m_Voices.Count;
            if (m_SlotFree == null || m_SlotFree.Length != n) { m_SlotFree = new bool[n]; m_SlotAge = new float[n]; m_SlotStealing = new bool[n]; }
            bool[] free = m_SlotFree, stealing = m_SlotStealing;
            float[] ages = m_SlotAge;
            for (int i = 0; i < n; i++)
            {
                ChamberVoice v = m_Voices[i];
                free[i] = !v.Active || (v.Source != null && !v.Source.isPlaying && v.Age > 0.05f);
                ages[i] = v.Age;
                stealing[i] = v.StealLeft > 0f;
            }
            int pick = ChooseVoiceSlot(free, ages, stealing, out bool steal);
            if (pick < 0) return null;
            ChamberVoice slot = m_Voices[pick];
            if (!steal) { slot.StealLeft = 0f; return slot; }
            slot.StealFrom = slot.Source != null ? slot.Source.volume : 0f;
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

        void UpdateChamberVoices(float dt, float bus, float pitchMod)
        {
            foreach (ChamberVoice v in m_Voices)
            {
                if (!v.Active || v.Source == null) continue;
                v.Age += dt;
                if (v.StealLeft > 0f)
                {
                    v.StealLeft -= dt;
                    if (v.StealLeft <= 0f)
                    {
                        v.StealLeft = 0f;
                        v.Active = false;
                        v.Source.volume = 0f;
                        if (v.Source.isPlaying) v.Source.Stop();
                    }
                    else v.Source.volume = v.StealFrom * (v.StealLeft / StealReleaseSeconds);
                    continue;
                }
                float total = v.TotalDuration;
                if (v.Age >= total || !v.Source.isPlaying)
                {
                    v.Active = false;
                    v.Source.volume = 0f;
                    if (v.Source.isPlaying) v.Source.Stop();
                    continue;
                }
                float env;
                if (v.Age < v.Attack)
                    env = v.Attack > 0.001f ? v.Age / v.Attack : 1f;
                else if (v.Age < v.Attack + v.Hold)
                    env = 1f;
                else
                    env = v.Release > 0.001f ? Mathf.Clamp01(1f - (v.Age - v.Attack - v.Hold) / v.Release) : 0f;

                v.Source.volume = v.PeakGain * Mathf.SmoothStep(0f, 1f, env) * bus;
            }
        }

        // Chord tables are static: GetProgression runs every frame and must not allocate (2026-11-30 audio review).
        static readonly ChordSpec[] s_Prelude =
        {
            new ChordSpec(73.42f, 146.83f, 220.00f, 293.66f, 329.63f, 440.00f), // Dsus2
            new ChordSpec(61.74f, 146.83f, 220.00f, 293.66f, 369.99f, 440.00f), // B1 bass under D/A colour
            new ChordSpec(65.41f, 130.81f, 196.00f, 293.66f, 329.63f, 440.00f), // G/C gentle suspension
            new ChordSpec(55.00f, 164.81f, 220.00f, 293.66f, 329.63f, 440.00f), // Asus4
        };

        static readonly ChordSpec[] s_DayHall =
        {
            new ChordSpec(73.42f, 146.83f, 220.00f, 293.66f, 369.99f, 440.00f), // D
            new ChordSpec(98.00f, 146.83f, 246.94f, 293.66f, 392.00f, 493.88f), // Gmaj7
            new ChordSpec(82.41f, 164.81f, 246.94f, 329.63f, 415.30f, 493.88f), // E (Lydian IV->II)
            new ChordSpec(55.00f, 164.81f, 220.00f, 277.18f, 329.63f, 440.00f), // A
        };

        static readonly ChordSpec[] s_DayLibrary =
        {
            new ChordSpec(65.41f, 130.81f, 196.00f, 261.63f, 311.13f, 392.00f), // Cm
            new ChordSpec(58.27f, 146.83f, 233.08f, 293.66f, 349.23f, 466.16f), // Bb
            new ChordSpec(65.41f, 155.56f, 207.65f, 261.63f, 311.13f, 415.30f), // Ab/C
            new ChordSpec(98.00f, 146.83f, 196.00f, 261.63f, 293.66f, 392.00f), // Gsus4
        };

        static readonly ChordSpec[] s_DayPavilion =
        {
            new ChordSpec(87.31f, 174.61f, 261.63f, 329.63f, 392.00f, 523.25f), // Fmaj9
            new ChordSpec(98.00f, 196.00f, 246.94f, 293.66f, 392.00f, 493.88f), // G6
            new ChordSpec(65.41f, 164.81f, 246.94f, 329.63f, 392.00f, 523.25f), // Cmaj7
            new ChordSpec(73.42f, 185.00f, 220.00f, 293.66f, 369.99f, 440.00f), // D
        };

        static readonly ChordSpec[] s_DayCrypt =
        {
            new ChordSpec(55.00f, 130.81f, 196.00f, 220.00f, 261.63f, 329.63f), // Am7
            new ChordSpec(87.31f, 130.81f, 174.61f, 220.00f, 261.63f, 329.63f), // Fmaj7
            new ChordSpec(98.00f, 146.83f, 196.00f, 233.08f, 293.66f, 349.23f), // Gm
            new ChordSpec(82.41f, 123.47f, 164.81f, 220.00f, 246.94f, 329.63f), // Em
        };

        static readonly ChordSpec[] s_DayCenotaph =
        {
            new ChordSpec(73.42f, 185.00f, 220.00f, 293.66f, 369.99f, 554.37f), // Dmaj7
            new ChordSpec(82.41f, 164.81f, 246.94f, 329.63f, 415.30f, 587.33f), // E/D Lydian sheen
            new ChordSpec(92.50f, 138.59f, 220.00f, 277.18f, 369.99f, 493.88f), // F#m11
            new ChordSpec(55.00f, 164.81f, 220.00f, 293.66f, 369.99f, 440.00f), // A13sus4
        };

        static readonly ChordSpec[] s_NightCrypt =
        {
            new ChordSpec(92.50f, 138.59f, 220.00f, 277.18f, 329.63f, 440.00f), // F#m7
            new ChordSpec(73.42f, 138.59f, 220.00f, 277.18f, 369.99f, 440.00f), // Dmaj7
            new ChordSpec(61.74f, 146.83f, 220.00f, 293.66f, 369.99f, 440.00f), // Bm7
            new ChordSpec(69.30f, 164.81f, 207.65f, 277.18f, 329.63f, 415.30f), // C#m7
        };

        static readonly ChordSpec[] s_NightCenotaph =
        {
            new ChordSpec(55.00f, 164.81f, 220.00f, 329.63f, 415.30f, 554.37f), // Amaj9
            new ChordSpec(82.41f, 164.81f, 246.94f, 329.63f, 415.30f, 554.37f), // E6
            new ChordSpec(92.50f, 138.59f, 220.00f, 277.18f, 369.99f, 493.88f), // F#m11
            new ChordSpec(73.42f, 164.81f, 220.00f, 293.66f, 369.99f, 493.88f), // Dmaj9
        };

        static readonly ChordSpec[] s_Courtyard = // DayCourtyard / NightOuter
        {
            new ChordSpec(73.42f, 146.83f, 220.00f, 293.66f, 329.63f, 440.00f),
            new ChordSpec(82.41f, 164.81f, 220.00f, 329.63f, 392.00f, 493.88f),
            new ChordSpec(92.50f, 164.81f, 220.00f, 293.66f, 369.99f, 440.00f),
            new ChordSpec(55.00f, 164.81f, 220.00f, 329.63f, 392.00f, 493.88f),
        };

        static ChordSpec[] GetProgression(PaletteId palette, string zone, int latched, bool night)
        {
            if (!night && zone == "S" && latched == 0) return s_Prelude;
            return palette switch
            {
                PaletteId.DayHall => s_DayHall,
                PaletteId.DayLibrary => s_DayLibrary,
                PaletteId.DayPavilion => s_DayPavilion,
                PaletteId.DayCrypt => s_DayCrypt,
                PaletteId.DayCenotaph => s_DayCenotaph,
                PaletteId.NightCrypt => s_NightCrypt,
                PaletteId.NightCenotaph => s_NightCenotaph,
                _ => s_Courtyard, // DayCourtyard / NightOuter
            };
        }

        void HandlePause(bool paused)
        {
            if (paused == m_Paused) return;
            m_Paused = paused;
            TogglePause(m_DeckA, paused);
            TogglePause(m_DeckB, paused);
            TogglePause(m_BloomSource, paused);
            TogglePause(m_MotifSource, paused);
            foreach (ChamberVoice v in m_Voices) TogglePause(v.Source, paused);
        }

        static void TogglePause(AudioSource src, bool paused)
        {
            if (src == null) return;
            if (paused && src.isPlaying) src.Pause();
            else if (!paused) src.UnPause();
        }

        // Not `??`: a missing component can be Unity's fake-null object in the Editor, which `??` does not treat as null.
        PuzzleDirector FindPuzzle()
        {
            PuzzleDirector own = GetComponent<PuzzleDirector>();
            return own != null ? own : FindAnyObjectByType<PuzzleDirector>();
        }

        void ResolveReferences()
        {
            // FindAnyObjectByType is a scene sweep: retry missing references at most twice a second (a level without
            // a dome or player would otherwise sweep every frame).
            if (m_Graph != null && m_Player != null && m_Puzzle != null && m_Dome != null) return;
            m_FindCooldown -= GameClock.UnscaledDeltaTime;
            if (m_FindCooldown > 0f) return;
            m_FindCooldown = 0.5f;
            if (m_Graph == null) m_Graph = FindAnyObjectByType<RoomGraphManager>();
            if (m_Player == null) m_Player = FindAnyObjectByType<PlayerMotor>();
            if (m_Puzzle == null) m_Puzzle = FindPuzzle();
            if (m_Dome == null) m_Dome = FindAnyObjectByType<BoulleeDomeReveal>();
        }

        void UpdateStillness(float dt)
        {
            if (m_Player == null) return;
            Vector3 p = m_Player.FeetPosition;
            if (!m_HasPlayerPos) { m_LastPlayerPos = p; m_HasPlayerPos = true; return; }
            if ((p - m_LastPlayerPos).sqrMagnitude < 0.0004f) m_StillSeconds += dt;
            else m_StillSeconds = 0f;
            m_LastPlayerPos = p;
        }

        static PaletteId SelectPalette(string zone, string roomId, bool night)
        {
            if (night)
            {
                if (zone == "D") return PaletteId.NightCrypt;
                if (zone == "N" || roomId == "Room_N5") return PaletteId.NightCenotaph;
                return PaletteId.NightOuter;
            }
            return zone switch
            {
                "H" => PaletteId.DayHall,
                "W" => PaletteId.DayLibrary,
                "E" => PaletteId.DayPavilion,
                "D" => PaletteId.DayCrypt,
                "N" => PaletteId.DayCenotaph,
                _ => PaletteId.DayCourtyard,
            };
        }

        float ComputeTargetPresence(string zone, string roomId, int latched, bool night)
        {
            if (m_Puzzle != null && m_Puzzle.Outro != null && m_Puzzle.Outro.IsPlaying) return 0f;
            if (m_Puzzle != null && (m_Puzzle.State == PuzzleState.Complete || m_Puzzle.State == PuzzleState.Completing))
                return 0.14f;
            if (m_NightfallBreath > 0.8f) return 0.18f;
            if (m_Dome != null && m_Dome.State == BoulleeDomeReveal.Phase.Playing)
            {
                float starClock = m_Dome.Timeline.StarClock(m_Dome.Elapsed);
                return starClock >= 0f ? 0.68f : 0.14f;
            }

            bool domePending = m_Dome != null && m_Dome.State == BoulleeDomeReveal.Phase.Waiting;
            if (!night && zone == "S" && latched == 0 && domePending) return 0.60f;

            if (night && NightDirector.Active != null)
            {
                float starBoost = NightDirector.Active.StarTotal > 0
                    ? NightDirector.Active.Stars.Count / (float)NightDirector.Active.StarTotal
                    : 0f;
                return Mathf.Lerp(0.80f, 1.12f, starBoost);
            }

            float lockLift = Mathf.Lerp(0.92f, 1.08f, Mathf.Clamp01(latched / 3f));
            if (zone == "N")
            {
                return roomId switch
                {
                    "Room_N1" => 0.94f,
                    "Room_N2" => 1.00f,
                    "Room_N3" => 1.06f,
                    "Room_N4" => 1.04f,
                    "Room_N5" => 1.14f,
                    _ => 1.08f,
                };
            }
            return zone == "H" ? lockLift : 1f;
        }

        float ComputeTargetCutoff(string zone, string roomId, int latched, bool night)
        {
            float c = zone switch
            {
                "S" => roomId == "Room_S1" ? 1950f : 1450f,
                "H" => Mathf.Lerp(1500f, 2200f, Mathf.Clamp01(latched / 3f)),
                "W" => 1150f,
                "E" => 2100f,
                "D" => 680f,
                "N" => roomId switch
                {
                    "Room_N1" => 1450f,
                    "Room_N2" => 1700f,
                    "Room_N3" => 1950f,
                    "Room_N4" => 1850f,
                    _ => 2450f,
                },
                _ => 1600f,
            };
            if (m_Graph != null && m_Graph.PlayerRoom != null && m_Graph.PlayerRoom.IsScalable)
            {
                float s = m_Graph.PlayerRoom.ScaleFactor;
                if (s > 1.2f) c *= 0.78f;
                else if (s < 0.8f) c *= 1.28f;
            }
            if (night && NightDirector.Active != null && NightDirector.Active.StarTotal > 0)
            {
                float t = NightDirector.Active.Stars.Count / (float)NightDirector.Active.StarTotal;
                c *= Mathf.Lerp(0.75f, 1.28f, t);
            }
            return Mathf.Clamp(c, 450f, 3800f);
        }

        static float ComputeScalePitch(RoomShell room, bool night)
        {
            float p = 1f;
            if (room != null && room.IsScalable)
            {
                float s = room.ScaleFactor;
                if (s > 1.2f) p = 0.972f;
                else if (s < 0.8f) p = 1.030f;
            }
            if (night && NightDirector.Active != null && NightDirector.Active.StarTotal > 0)
            {
                float t = NightDirector.Active.Stars.Count / (float)NightDirector.Active.StarTotal;
                p *= Mathf.Lerp(0.992f, 1.005f, t);
            }
            return p;
        }

        void UpdateBlooms(float dt, string zone, int latched, bool night, float bus, bool hasChamber)
        {
            if (bus <= 0.001f) return;
            bool suppressed = (m_Puzzle != null && (m_Puzzle.Outro != null && m_Puzzle.Outro.IsPlaying || m_Puzzle.State != PuzzleState.Playing))
                              || (m_Dome != null && m_Dome.State == BoulleeDomeReveal.Phase.Playing)
                              || m_NightfallBreath > 0f;
            if (suppressed)
            {
                if (m_BloomSource != null && m_BloomSource.isPlaying)
                    m_BloomSource.volume = Mathf.MoveTowards(m_BloomSource.volume, 0f, dt * 0.5f);
                return;
            }

            if (m_StarSympathyPending)
            {
                m_StarSympathyDelay -= dt;
                if (m_StarSympathyDelay <= 0f)
                {
                    m_StarSympathyPending = false;
                    if (hasChamber) TriggerStarSympathyChamber();
                    else TriggerBloom(zone, latched, night: true, bus, sympathy: true);
                    m_BloomTimer = UnityEngine.Random.Range(8.5f, 13.5f);
                    return;
                }
            }

            // When real Piano/Harp phrases handle blooms, keep synth blooms silent to avoid clutter
            if (hasChamber || m_BloomSource == null) return;

            m_BloomTimer -= dt;
            if (m_BloomTimer <= 0f && !m_BloomSource.isPlaying)
            {
                TriggerBloom(zone, latched, night, bus, sympathy: false);
                float baseMin = m_StillSeconds > 4f ? 9.5f : 6.8f;
                float baseMax = m_StillSeconds > 4f ? 15.0f : 11.5f;
                m_BloomTimer = UnityEngine.Random.Range(baseMin, baseMax);
            }
        }

        void TriggerStarSympathyChamber()
        {
            int stars = NightDirector.Active != null ? NightDirector.Active.Stars.Count : 1;
            float[] starNotes = { 220.00f, 329.63f, 392.00f, 440.00f, 493.88f, 659.25f };
            float hz = starNotes[Mathf.Clamp(stars, 0, starNotes.Length - 1)];
            float pan = UnityEngine.Random.Range(-0.35f, 0.35f);
            SoundId harpId = hz < 365f ? SoundId.MonumentHarpD4 : SoundId.MonumentHarpA4;
            float harpRef = harpId == SoundId.MonumentHarpD4 ? HarpD4Hz : HarpA4Hz;
            QueueVoice(0f, harpId, harpRef, hz, 0.24f, pan, 0.02f, 3.8f, 1.1f);
            QueueVoice(0.55f, SoundId.MonumentPianoA4, PianoA4Hz, hz, 0.18f, -pan * 0.6f, 0.02f, 3.8f, 1.2f);
        }

        void TriggerBloom(string zone, int latched, bool night, float bus, bool sympathy)
        {
            float hz = PickBloomFrequency(zone, latched, night, sympathy);
            AudioClip clip = GetBloomClip(hz);
            m_BloomSource.clip = clip;
            m_BloomSource.panStereo = UnityEngine.Random.Range(-0.42f, 0.42f);
            float level = sympathy ? 0.24f : (m_StillSeconds > 4f ? 0.14f : 0.18f);
            m_BloomSource.volume = level * bus;
            m_BloomSource.Play();
        }

        static float PickBloomFrequency(string zone, int latched, bool night, bool sympathy)
        {
            if (night)
            {
                int stars = NightDirector.Active != null ? NightDirector.Active.Stars.Count : 0;
                float[] pool = { 220.00f, 329.63f, 392.00f, 440.00f, 493.88f, 659.25f };
                int unlocked = Mathf.Clamp(2 + stars, 2, pool.Length);
                if (sympathy) return pool[Mathf.Clamp(stars, 0, pool.Length - 1)];
                return pool[UnityEngine.Random.Range(0, unlocked)];
            }
            if (zone == "H" && latched >= 2)
            {
                float[] hPool = { 220.00f, 293.66f, 329.63f, 440.00f, 587.33f };
                return hPool[UnityEngine.Random.Range(0, hPool.Length)];
            }
            float[] dayPool = zone switch
            {
                "W" => new[] { 196.00f, 261.63f, 293.66f, 392.00f },
                "E" => new[] { 261.63f, 329.63f, 392.00f, 493.88f },
                "D" => new[] { 164.81f, 220.00f, 261.63f, 329.63f },
                "N" => new[] { 220.00f, 293.66f, 369.99f, 440.00f, 587.33f },
                _ => new[] { 220.00f, 293.66f, 329.63f, 440.00f },
            };
            return dayPool[UnityEngine.Random.Range(0, dayPool.Length)];
        }

        AudioClip GetPaletteClip(PaletteId id)
        {
            if (!m_Palettes.TryGetValue(id, out AudioClip clip) || clip == null)
                m_Palettes[id] = clip = SynthesizePalette(id);
            return clip;
        }

        AudioClip GetBloomClip(float hz)
        {
            int key = Mathf.RoundToInt(hz * 10f);
            string name = "Bloom_" + key;
            foreach (AudioClip existing in m_BloomClips)
                if (existing != null && existing.name == name) return existing;
            AudioClip clip = SynthesizeBloom(name, hz);
            m_BloomClips.Add(clip);
            return clip;
        }

        static float Whole(float hz) => Mathf.Round(hz * LoopSeconds) / LoopSeconds;

        static AudioClip SynthesizePalette(PaletteId id)
        {
            (float f1, float f2, float f3, float f4, float w3, float w4, int seed) p = id switch
            {
                PaletteId.DayCourtyard => (73.42f, 110.00f, 146.83f, 164.81f, 0.24f, 0.14f, 6501),
                PaletteId.DayHall      => (73.42f, 110.00f, 164.81f, 220.00f, 0.26f, 0.16f, 6502),
                PaletteId.DayLibrary   => (65.41f,  98.00f, 146.83f, 196.00f, 0.22f, 0.12f, 6503),
                PaletteId.DayPavilion  => (87.31f, 130.81f, 196.00f, 246.94f, 0.22f, 0.13f, 6504),
                PaletteId.DayCrypt     => (55.00f,  82.41f, 130.81f, 164.81f, 0.16f, 0.10f, 6505),
                PaletteId.DayCenotaph  => (73.42f, 110.00f, 185.00f, 220.00f, 0.24f, 0.18f, 6506),
                PaletteId.NightOuter   => (55.00f,  82.41f, 123.47f, 196.00f, 0.22f, 0.14f, 6507),
                PaletteId.NightCrypt   => (46.25f,  69.30f, 110.00f, 138.59f, 0.15f, 0.08f, 6508),
                _                      => (55.00f,  82.41f, 164.81f, 277.18f, 0.24f, 0.15f, 6509),
            };

            float f1 = Whole(p.f1), f2 = Whole(p.f2), f3 = Whole(p.f3), f4 = Whole(p.f4);
            float detune = 1f / LoopSeconds;
            float detune2 = 2f / LoopSeconds;
            int totalFrames = Mathf.CeilToInt(LoopSeconds * SampleRate) + CrossfadeFrames;
            var raw = new float[totalFrames * Channels];
            var rng = new System.Random(p.seed);
            float airL = 0f, airR = 0f;
            float airAlpha = 1f - Mathf.Exp(-2f * Mathf.PI * 320f / SampleRate);

            for (int i = 0; i < totalFrames; i++)
            {
                float t = i / (float)SampleRate;
                float bA = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * (1f / LoopSeconds) * t);
                float bB = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * (2f / LoopSeconds) * t + 1.57f);
                float bC = 0.50f + 0.50f * Mathf.Sin(2f * Mathf.PI * (1f / LoopSeconds) * t + 3.14f);

                float sub = 0.40f * Ensemble(f1, detune, t, 0f) + 0.06f * Mathf.Sin(2f * Mathf.PI * (2f * f1) * t);
                float fifthL = 0.28f * bA * Ensemble(f2, detune2, t, 0.2f);
                float fifthR = 0.28f * bB * Ensemble(f2 + detune, detune2, t, 0.9f);
                float v3L = p.w3 * bB * Ensemble(f3 - detune, detune, t, 1.1f);
                float v3R = p.w3 * bA * Ensemble(f3, detune, t, 1.9f);
                float v4L = p.w4 * bC * Ensemble(f4, detune2, t, 0.5f);
                float v4R = p.w4 * (1f - bC * 0.5f) * Ensemble(f4 + detune, detune2, t, 2.3f);

                airL += airAlpha * (((float)rng.NextDouble() * 2f - 1f) - airL);
                airR += airAlpha * (((float)rng.NextDouble() * 2f - 1f) - airR);

                raw[i * 2] = sub + fifthL + v3L + v4L + airL * 0.14f;
                raw[i * 2 + 1] = sub + fifthR + v3R + v4R + airR * 0.14f;
            }

            float[] data = SynthLoop.Trim(raw, CrossfadeFrames * Channels);
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float norm = peak > 0f ? 0.78f / peak : 1f;
            for (int i = 0; i < data.Length; i++) data[i] *= norm;

            var clip = AudioClip.Create($"MonumentMusic_{id}", data.Length / Channels, Channels, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Ensemble(float f, float detune, float t, float phase)
        {
            float baseTone = 0.56f * Mathf.Sin(2f * Mathf.PI * f * t + phase)
                           + 0.22f * Mathf.Sin(2f * Mathf.PI * (f - detune) * t + phase + 0.7f)
                           + 0.22f * Mathf.Sin(2f * Mathf.PI * (f + detune) * t + phase + 1.3f);
            float overtone = 0.12f * Mathf.Sin(2f * Mathf.PI * (2f * f) * t + phase)
                           + 0.04f * Mathf.Sin(2f * Mathf.PI * (3f * f) * t + phase * 0.5f);
            return baseTone + overtone;
        }

        static AudioClip SynthesizeBloom(string name, float hz)
        {
            const float seconds = 5.8f;
            int frames = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[frames * Channels];
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t / 1.1f) * Mathf.Exp(-Mathf.Max(0f, t - 0.8f) / 1.45f) * Mathf.Clamp01((seconds - t) / 0.45f);
                float l = env * (0.62f * Mathf.Sin(2f * Mathf.PI * hz * t)
                    + 0.24f * Mathf.Sin(2f * Mathf.PI * (hz * 2f) * t + 0.3f) * Mathf.Exp(-t / 2.0f)
                    + 0.10f * Mathf.Sin(2f * Mathf.PI * (hz * 3f) * t));
                float r = env * (0.62f * Mathf.Sin(2f * Mathf.PI * (hz + 0.35f) * t + 0.4f)
                    + 0.24f * Mathf.Sin(2f * Mathf.PI * (hz * 2f - 0.4f) * t + 0.9f) * Mathf.Exp(-t / 2.0f)
                    + 0.10f * Mathf.Sin(2f * Mathf.PI * (hz * 3f) * t + 0.5f));
                data[i * 2] = l;
                data[i * 2 + 1] = r;
            }
            DiffuseStereo(data, frames);
            var clip = AudioClip.Create(name, frames, Channels, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip SynthesizeMotif(MotifKind kind)
        {
            (float[] notes, float stagger, float dur) spec = kind switch
            {
                MotifKind.ChapterOpening    => (new[] { 293.66f, 440.00f }, 0.55f, 4.4f),
                MotifKind.Wing1             => (new[] { 146.83f, 220.00f, 329.63f }, 0.42f, 4.4f),
                MotifKind.Wing2             => (new[] { 220.00f, 329.63f, 440.00f, 587.33f }, 0.38f, 4.8f),
                MotifKind.Wing3             => (new[] { 146.83f, 220.00f, 293.66f, 369.99f, 587.33f }, 0.34f, 5.4f),
                MotifKind.CenotaphArrival   => (new[] { 146.83f, 220.00f, 369.99f, 440.00f }, 0.48f, 5.2f),
                MotifKind.NightfallPrelude  => (new[] { 110.00f, 164.81f, 246.94f }, 0.60f, 4.8f),
                MotifKind.AllStarsConverged => (new[] { 110.00f, 220.00f, 329.63f }, 0.38f, 3.6f),   // P1-2: short, open (the full cadence is 5.6 s)
                _                           => (new[] { 110.00f, 164.81f, 220.00f, 277.18f, 329.63f }, 0.40f, 5.6f),
            };
            int frames = Mathf.CeilToInt(spec.dur * SampleRate);
            var data = new float[frames * Channels];
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)SampleRate;
                float sumL = 0f, sumR = 0f;
                for (int k = 0; k < spec.notes.Length; k++)
                {
                    float local = t - k * spec.stagger;
                    if (local < 0f) continue;
                    float env = Mathf.Clamp01(local / 0.35f) * Mathf.Exp(-local / 1.45f) * Mathf.Clamp01((spec.dur - t) / 0.5f);
                    float f = spec.notes[k];
                    float pan = spec.notes.Length > 1 ? Mathf.Lerp(-0.35f, 0.35f, k / (float)(spec.notes.Length - 1)) : 0f;
                    float toneL = env * (0.65f * Mathf.Sin(2f * Mathf.PI * f * local) + 0.25f * Mathf.Sin(2f * Mathf.PI * (f * 2f) * local));
                    float toneR = env * (0.65f * Mathf.Sin(2f * Mathf.PI * (f + 0.3f) * local + 0.4f) + 0.25f * Mathf.Sin(2f * Mathf.PI * (f * 2f - 0.3f) * local));
                    sumL += toneL * (1f - Mathf.Max(0f, pan) * 0.4f);
                    sumR += toneR * (1f - Mathf.Max(0f, -pan) * 0.4f);
                }
                data[i * 2] = sumL;
                data[i * 2 + 1] = sumR;
            }
            DiffuseStereo(data, frames);
            var clip = AudioClip.Create($"MonumentMotif_{kind}", frames, Channels, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Cross-channel 17 ms / 41 ms early reflections so harmonics bloom inside a stone chamber.</summary>
        static void DiffuseStereo(float[] data, int frames)
        {
            int d1 = Mathf.RoundToInt(0.017f * SampleRate);
            int d2 = Mathf.RoundToInt(0.041f * SampleRate);
            var dry = (float[])data.Clone();
            float peak = 0f;
            for (int i = 0; i < frames; i++)
            {
                float l = dry[i * 2];
                float r = dry[i * 2 + 1];
                if (i >= d1)
                {
                    l += 0.22f * dry[(i - d1) * 2 + 1];
                    r += 0.22f * dry[(i - d1) * 2];
                }
                if (i >= d2)
                {
                    l += 0.14f * dry[(i - d2) * 2];
                    r += 0.14f * dry[(i - d2) * 2 + 1];
                }
                data[i * 2] = l;
                data[i * 2 + 1] = r;
                peak = Mathf.Max(peak, Mathf.Max(Mathf.Abs(l), Mathf.Abs(r)));
            }
            float norm = peak > 0f ? 0.76f / peak : 1f;
            for (int i = 0; i < data.Length; i++) data[i] *= norm;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = null;
    }
}
