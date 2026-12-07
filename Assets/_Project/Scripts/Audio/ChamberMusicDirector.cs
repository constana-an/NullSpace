using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.UI;
using UnityEngine;

namespace NullSpace.Audio
{
    /// <summary>
    /// Chapters 1–3 data-driven chamber score (2026-12-02) on the <see cref="AudioBusId.Music"/> bus, played through
    /// the shared <see cref="ChamberEngine"/>. Everything musical comes from the level's <see cref="ChamberMusicSpec"/>
    /// in <c>Resources/LevelAudioMoods.json</c> (key, mode, tempo, instruments, density, level); the level itself
    /// drives the arc:
    /// <list type="bullet">
    /// <item><b>Progress</b> = share of the level's rooms the player has stood in: phrases get longer and the second /
    /// third listed instruments join as it grows (the first is always the lead);</item>
    /// <item><b>Room colour</b>: inside a rotatable room the melody turns suspended (root / 2nd / 4th / 5th) and the
    /// bed crossfades to a sus4 drone with a darker filter; the goal room opens the filter;</item>
    /// <item><b>Motifs</b>: a level opening (tonic arpeggio), a two-note lift on the first visit to each room, a
    /// resolve after a rotation, a rising fifth after a connection, and a cadence on first sight of the goal room;</item>
    /// <item>Ducks under the completion cue / chapter outro, stops cleanly on Reset; with no samples in the bank only
    /// the synth bed and synth motifs play (the S8C "CC0 first, synth fallback" rule).</item>
    /// </list>
    /// Created by <see cref="AmbientDirector"/> on each level load whose mood has a score (never in chapter 4 / 5,
    /// which keep their own directors).
    /// </summary>
    public sealed class ChamberMusicDirector : MonoBehaviour
    {
        enum BedId { Home, Suspended }

        public enum Motif { Opening, NewRoom, Rotated, Connected, GoalSighted }

        const int VoicePoolSize = 12;
        const float CrossfadeSeconds = 3.5f;
        const float MasterLevel = 0.42f;
        const float MotifCooldown = 3.5f;

        public static ChamberMusicDirector Active { get; private set; }

        public ChamberMusicSpec Spec { get; private set; }
        public string LevelId { get; private set; }
        public ChamberEngine Engine => m_Engine;
        /// <summary>0..1: share of the level's rooms visited.</summary>
        public float Progress { get; private set; }
        public string LastMotif { get; private set; } = "";
        public int MotifCount { get; private set; }
        public int PhraseCount { get; private set; }
        public int ChordStep => m_ChordStep;
        /// <summary>Melody instruments currently allowed to lead a phrase (grows with <see cref="Progress"/>).</summary>
        public int UnlockedVoices => UnlockedCount(Spec, Progress);

        ChamberEngine m_Engine;
        ChamberDecks m_Decks;
        AudioSource m_MotifSource;
        ChamberChord[] m_Chords;
        AsyncClipPool<BedId> m_BedPool = new AsyncClipPool<BedId>();
        readonly Dictionary<Motif, AudioClip> m_SynthMotifs = new Dictionary<Motif, AudioClip>();
        Func<AudioClip> m_PrimaryClip;
        BedId m_Bed = BedId.Home;
        float m_MotifFadeLeft, m_MotifFadeFrom;

        RoomGraphManager m_Graph;
        PuzzleDirector m_Puzzle;
        RoomRotationController m_Rotation;
        PlayerMotor m_Player;
        ChapterView m_ChapterCard;
        string m_GoalRoom;
        bool m_GoalLookedUp;

        readonly HashSet<string> m_Visited = new HashSet<string>();
        bool m_Paused;
        bool m_OpeningPlayed;
        bool m_GoalSeen;
        float m_OpeningDelay = 1.4f;
        float m_MotifCooldownLeft;
        float m_ChordTimer = 1.2f;
        int m_ChordStep;
        float m_PhraseTimer = 3f;
        int m_PhraseCounter;
        float m_FindCooldown;
        float m_OutroDuck = 1f;
        float m_StillSeconds;
        Vector3 m_LastPos;
        System.Random m_Random = new System.Random(1203);

        /// <summary>Set the score before the first frame (AmbientDirector calls it right after AddComponent).</summary>
        public void Configure(string levelId, ChamberMusicSpec spec)
        {
            LevelId = levelId;
            Spec = spec;
            m_Chords = ChamberScore.Progression(spec.TonicPitchClass, spec.Mode);
            m_Random = new System.Random((levelId ?? "").GetHashCode() & 0x7fffffff);
            m_BedPool.DisposeAll();
            m_BedPool = new AsyncClipPool<BedId>();
            if (m_Chords != null && m_Chords.Length > 0)
            {
                EnqueueBed(BedId.Home);
                EnqueueBed(BedId.Suspended);
            }
        }

        void EnqueueBed(BedId id)
        {
            GetBedParams(id, out float root, out float partner, out float thirdVoice, out float air, out int seed);
            string name = $"ChamberBed_{LevelId}_{id}";
            m_BedPool.Enqueue(id, name, 2, 44100, () => ChamberBed.SynthesizeData(root, partner, thirdVoice, air, seed));
        }

        void Awake()
        {
            Active = this;
            m_Decks = new ChamberDecks(transform, "ChamberMusic_", 1500f);
            m_MotifSource = ChamberEngine.CreateStereo(transform, "ChamberMusic_Motif", false, 0f, out _);
            m_Engine = ChamberEngine.CreateWithSources(transform, "ChamberVoice_", VoicePoolSize, ChamberEngine.EnvelopeShape.SmoothStep);
            m_PrimaryClip = () => BedClip(m_Bed);
        }

        void OnDestroy()
        {
            Unhook();
            if (Active == this) Active = null;
            if (m_MotifSource != null) AudioBus.Unregister(m_MotifSource);
            m_BedPool.DisposeAll();
            foreach (AudioClip c in m_SynthMotifs.Values) if (c != null) Destroy(c);
        }

        void Unhook()
        {
            if (m_Puzzle != null) m_Puzzle.PuzzleReset -= OnReset;
            if (m_Graph != null) m_Graph.Connected -= OnConnected;
            if (m_Rotation != null) m_Rotation.RotationCompleted -= OnRotated;
        }

        void OnReset()
        {
            m_Visited.Clear();
            Progress = 0f;
            m_OpeningPlayed = false;
            m_OpeningDelay = 1.2f;
            m_GoalSeen = false;
            m_ChordStep = 0;
            m_ChordTimer = 1.2f;
            m_PhraseTimer = 3f;
            ChamberEngine.BeginSourceFade(m_MotifSource, ref m_MotifFadeLeft, ref m_MotifFadeFrom);
            m_Engine.SoftStopAll(ChamberEngine.SoftStopReleaseSeconds);
        }

        void OnConnected(ConnectResult result)
        {
            if (result != null && result.Succeeded) PlayMotif(Motif.Connected);
        }

        void OnRotated(RoomShell _) => PlayMotif(Motif.Rotated);

        void Update()
        {
            if (!Spec.Enabled || m_Chords == null) return;
            float dt = AudioClock.Delta;
            bool paused = GamePause.IsPaused || Time.timeScale <= 0f;
            if (paused != m_Paused)
            {
                m_Paused = paused;
                m_Decks.SetPaused(paused);
                ChamberEngine.TogglePause(m_MotifSource, paused);
                m_Engine.SetPaused(paused);
            }
            if (paused) return;

            m_BedPool.PumpOne();
            ChamberEngine.TickSourceFade(m_MotifSource, ref m_MotifFadeLeft, m_MotifFadeFrom, dt);

            ResolveReferences(dt);
            UpdateStillness(dt);
            if (m_MotifCooldownLeft > 0f) m_MotifCooldownLeft -= dt;

            RoomShell room = m_Graph != null ? m_Graph.PlayerRoom : null;
            string roomId = room != null ? room.RoomId : null;
            bool playing = m_Puzzle == null || m_Puzzle.State == PuzzleState.Playing;
            bool finishing = m_Puzzle != null && m_Puzzle.State is PuzzleState.Completing or PuzzleState.Complete or PuzzleState.Ending;
            m_OutroDuck = Mathf.MoveTowards(m_OutroDuck, finishing ? 0.14f : 1f, dt * 1.4f);

            if (roomId != null && m_Visited.Add(roomId))
            {
                int total = m_Graph.Rooms.Count;
                Progress = ProgressOf(m_Visited.Count, total);
                if (m_Visited.Count > 1 && playing) PlayMotif(Motif.NewRoom);
            }

            if (!m_OpeningPlayed && playing && (m_ChapterCard == null || !m_ChapterCard.IsShowing))
            {
                m_OpeningDelay -= dt;
                if (m_OpeningDelay <= 0f)
                {
                    m_OpeningPlayed = true;
                    PlayMotif(Motif.Opening, force: true);
                }
            }

            bool inGoal = roomId != null && roomId == m_GoalRoom;
            if (inGoal && !m_GoalSeen && playing)
            {
                m_GoalSeen = true;
                PlayMotif(Motif.GoalSighted, force: true);
            }

            BedId desired = room != null && room.IsRotatable ? BedId.Suspended : BedId.Home;
            if (desired != m_Bed && m_BedPool.TryGetReadyOrCompleted(desired, out AudioClip desiredClip, GameClock.FixedStep))
            {
                m_Bed = desired;
                m_Decks.Crossfade(desiredClip);
            }

            bool hasBank = ChamberScore.HasSamples(Spec.Instruments);
            float bus = AudioBus.Effective(AudioBusId.Music) * MasterLevel * Spec.Gain * m_OutroDuck;
            float cutoff = BedCutoff(desired == BedId.Suspended, inGoal, Progress);
            m_Decks.Tick(dt, bus * (hasBank ? 0.36f : 1f), cutoff, CrossfadeSeconds, m_PrimaryClip);

            if (hasBank && playing && bus > 0.001f) UpdateScore(dt, desired == BedId.Suspended);
            m_Engine.TickQueue(dt);
            m_Engine.TickVoices(dt, bus);
        }

        /// <summary>Visited share, 0 before the first room and 1 once every room was entered (pure).</summary>
        public static float ProgressOf(int visited, int total) => total <= 1 ? 1f : Mathf.Clamp01((visited - 1) / (float)(total - 1));

        /// <summary>How many melody instruments may lead at <paramref name="progress"/>: the lead, a second at 1/3, a third at 2/3 (pure).</summary>
        public static int UnlockedCount(ChamberMusicSpec spec, float progress)
        {
            if (spec.Instruments == null) return 0;
            int melodic = 0;
            foreach (ChamberInstrument inst in spec.Instruments) if (!ChamberScore.IsBass(inst)) melodic++;
            int allowed = 1 + (progress >= 1f / 3f ? 1 : 0) + (progress >= 2f / 3f ? 1 : 0);
            return Mathf.Min(melodic, allowed);
        }

        /// <summary>Notes in one phrase (2–5) from density, progress and whether the player is standing still (pure).</summary>
        public static int PhraseLength(float density, float progress, bool still, double roll)
        {
            if (still) return 2;
            float mean = 2f + 2.2f * Mathf.Clamp01(0.55f * density + 0.45f * progress);
            int n = Mathf.FloorToInt(mean + (float)roll);
            return Mathf.Clamp(n, 2, 5);
        }

        /// <summary>Bed low-pass: darker in a turning room, opening with progress, brightest in the goal room (pure).</summary>
        public static float BedCutoff(bool suspended, bool goalRoom, float progress)
        {
            if (goalRoom) return 2800f;
            if (suspended) return 1250f;
            return Mathf.Lerp(1500f, 2300f, Mathf.Clamp01(progress));
        }

        void UpdateScore(float dt, bool suspended)
        {
            float beat = Spec.BeatSeconds;
            ChamberChord chord = m_Chords[m_ChordStep % m_Chords.Length];

            m_ChordTimer -= dt;
            if (m_ChordTimer <= 0f)
            {
                m_ChordTimer = 8f * beat;
                m_ChordStep = (m_ChordStep + 1) % m_Chords.Length;
                chord = m_Chords[m_ChordStep];
                foreach (ChamberInstrument inst in Spec.Instruments)
                {
                    if (!ChamberScore.IsBass(inst)) continue;
                    float hz = inst == ChamberInstrument.Organ ? chord.BassHz * 2f : chord.BassHz;
                    ChamberScore.Sample s = ChamberScore.Resolve(inst, hz, out float ratio);
                    float presence = m_StillSeconds > 5f ? 0.7f : 1f;
                    m_Engine.SpawnOrWait(s.Id, ratio, (inst == ChamberInstrument.Organ ? 0.065f : 0.17f) * presence,
                        inst == ChamberInstrument.Organ ? 0.16f : -0.14f, 2.0f * Mathf.Min(1f, beat), 3.2f * beat, 2.0f);
                    break; // one bass voice per change
                }
            }

            m_PhraseTimer -= dt;
            if (m_PhraseTimer > 0f) return;
            SchedulePhrase(suspended ? chord.SuspendedPoolHz : chord.MelodyPoolHz, chord, beat);
            float rest = Mathf.Lerp(7.8f, 3.8f, Mathf.Clamp01(0.6f * Spec.Density + 0.4f * Progress)) * Mathf.Sqrt(beat);
            if (m_StillSeconds > 5f) rest *= 1.35f;
            m_PhraseTimer = rest + (float)m_Random.NextDouble() * 2.2f;
        }

        void SchedulePhrase(float[] pool, ChamberChord chord, float beat)
        {
            if (pool == null || pool.Length == 0) return;
            ChamberInstrument lead = PickLead(m_PhraseCounter);
            int count = PhraseLength(Spec.Density, Progress, m_StillSeconds > 5f, m_Random.NextDouble());
            bool up = m_PhraseCounter % 2 == 0;
            bool rollHarp = lead == ChamberInstrument.Harp && count >= 3 && m_PhraseCounter % 4 < 2;
            int idx = up ? 0 : pool.Length - 1;
            float step = (ChamberScore.IsPlucked(lead) ? 0.72f : 1.18f) * beat;
            float presence = m_StillSeconds > 5f ? 0.74f : 0.96f;
            float gain = GainOf(lead) * presence;

            if ((lead == ChamberInstrument.Piano || lead == ChamberInstrument.Harp) && chord.BassHz > 0f)
            {
                float rootHz = chord.BassHz * 2f;
                if (rootHz < 165f) rootHz *= 2f;
                QueueNote(0f, lead, rootHz, gain * 0.56f, -0.22f, 1.35f);
            }

            float cursor = 0f;
            for (int k = 0; k < count; k++)
            {
                float hz = NaturalHz(lead, pool[Mathf.Clamp(idx, 0, pool.Length - 1)]);
                float pan = count > 1 ? Mathf.Lerp(-0.30f, 0.30f, k / (float)(count - 1)) * (up ? 1f : -1f) : 0f;
                float contour = k == count - 1 ? 0.92f : (1f - k * 0.05f);
                float hold = k == count - 1 ? 1.35f : 1f;
                QueueNote(cursor, lead, hz, gain * contour, pan, hold);
                float gap = rollHarp && k == 0 ? 0.14f * beat : (k == count - 2 ? step * 1.12f : step);
                cursor += gap;
                int hop = k == 1 && pool.Length >= 3 ? 2 : 1;
                idx = (idx + (up ? hop : -hop) + pool.Length) % pool.Length;
            }
            // A glockenspiel / bell listed after the lead sparkles an octave over the phrase's last note.
            ChamberInstrument? sparkle = Sparkle();
            if (sparkle.HasValue && sparkle.Value != lead && Progress >= 0.45f && m_PhraseCounter % 3 == 1)
            {
                float sHz = NaturalHz(sparkle.Value, pool[pool.Length - 1] * 2f);
                QueueNote(cursor + 0.15f * beat, sparkle.Value, sHz, GainOf(sparkle.Value) * 0.68f, 0.25f, 1.2f);
            }
            m_PhraseCounter++;
            PhraseCount++;
        }

        static float NaturalHz(ChamberInstrument inst, float hz)
        {
            if (inst == ChamberInstrument.Harp && hz > 660f) return hz * 0.5f;
            if (inst == ChamberInstrument.Clarinet && hz > 590f) return hz * 0.5f;
            if (inst == ChamberInstrument.Pizz && hz < 260f) return hz * 2f;
            return hz;
        }

        ChamberInstrument PickLead(int phrase)
        {
            int unlocked = Mathf.Max(1, UnlockedVoices);
            int pick = phrase % unlocked, seen = 0;
            foreach (ChamberInstrument inst in Spec.Instruments)
            {
                if (ChamberScore.IsBass(inst)) continue;
                if (seen++ == pick) return inst;
            }
            return Spec.Instruments[0];
        }

        ChamberInstrument? Sparkle()
        {
            foreach (ChamberInstrument inst in Spec.Instruments)
                if (inst == ChamberInstrument.Glock || inst == ChamberInstrument.Bell) return inst;
            return null;
        }

        public static float GainOf(ChamberInstrument inst) => inst switch
        {
            ChamberInstrument.Clarinet => 0.095f,
            ChamberInstrument.Flute => 0.145f,
            ChamberInstrument.Bell => 0.145f,
            ChamberInstrument.Glock => 0.16f,
            ChamberInstrument.Marimba => 0.20f,
            ChamberInstrument.Piano => 0.22f,
            ChamberInstrument.Harp => 0.26f,
            ChamberInstrument.Pizz => 0.26f,
            _ => 0.20f,
        };

        void QueueNote(float delay, ChamberInstrument inst, float hz, float gain, float pan, float holdScale = 1f)
        {
            ChamberScore.Sample s = ChamberScore.Resolve(inst, hz, out float ratio);
            if (ChamberScore.IsPlucked(inst))
                m_Engine.Queue(delay, s.Id, 1f, ratio, gain, pan, 0.015f, (inst == ChamberInstrument.Pizz ? 0.5f : 2.8f) * holdScale, 1.1f);
            else
                m_Engine.Queue(delay, s.Id, 1f, ratio, gain, pan, 0.35f, (1.6f * Spec.BeatSeconds + 0.6f) * holdScale, 1.2f);
        }

        void PlayMotif(Motif motif, bool force = false)
        {
            if (!force && m_MotifCooldownLeft > 0f) return;
            m_MotifCooldownLeft = MotifCooldown;
            LastMotif = motif.ToString();
            MotifCount++;
            if (!ChamberScore.HasSamples(Spec.Instruments))
            {
                if (m_MotifSource == null) return;
                m_MotifFadeLeft = 0f;
                if (!m_SynthMotifs.TryGetValue(motif, out AudioClip clip) || clip == null)
                    m_SynthMotifs[motif] = clip = ChamberBed.SynthesizeMotif($"ChamberMotif_{motif}", MotifNotes(motif));
                AudioBus.Register(m_MotifSource, AudioBusId.Music, 0.24f * Spec.Gain * 2f);
                m_MotifSource.PlayOneShot(clip);
                return;
            }
            float[] notes = MotifNotes(motif);
            ChamberInstrument lead = Spec.Instruments[0];
            if (ChamberScore.IsBass(lead)) lead = PickLead(0);
            float gap = (motif == Motif.Opening || motif == Motif.GoalSighted ? 0.55f : 0.38f) * Mathf.Sqrt(Spec.BeatSeconds);
            for (int i = 0; i < notes.Length; i++)
            {
                ChamberInstrument noteInst = i == notes.Length - 1 && Sparkle().HasValue && motif == Motif.GoalSighted ? Sparkle().Value : lead;
                QueueNote(i * gap, noteInst, NaturalHz(noteInst, notes[i]), GainOf(noteInst) * 1.05f,
                    Mathf.Lerp(-0.2f, 0.2f, notes.Length > 1 ? i / (float)(notes.Length - 1) : 0.5f), i == notes.Length - 1 ? 1.25f : 1f);
            }
        }

        /// <summary>The motif's pitches, built on the level's tonic chord (pure apart from the progression).</summary>
        public float[] MotifNotes(Motif motif)
        {
            float[] tonic = m_Chords[0].MelodyPoolHz;
            float[] now = m_Chords[m_ChordStep % m_Chords.Length].MelodyPoolHz;
            switch (motif)
            {
                case Motif.Opening: return new[] { tonic[0], tonic[1], tonic[2], tonic[tonic.Length - 1] };
                case Motif.NewRoom: return new[] { now[1], now[2] };
                case Motif.Rotated: return new[] { m_Chords[0].SuspendedPoolHz[2], tonic[1] };   // 4th → 3rd: the turn resolves
                case Motif.Connected: return new[] { tonic[0], tonic[2] };                        // a rising fifth
                default: return new[] { tonic[0], tonic[2], tonic[tonic.Length - 1], tonic[tonic.Length - 1] * 1.5f };
            }
        }

        void GetBedParams(BedId id, out float root, out float partner, out float thirdVoice, out float air, out int seed)
        {
            root = m_Chords[0].BassHz;
            partner = root * 1.5f;
            float third = m_Chords[0].MelodyPoolHz[1] / 2f;
            float fourth = m_Chords[0].SuspendedPoolHz[2] / 2f;
            thirdVoice = id == BedId.Suspended ? fourth : third;
            air = id == BedId.Suspended ? 0.03f : 0.02f;
            seed = 5150 + (int)id * 31;
        }

        AudioClip BedClip(BedId id)
        {
            if (m_BedPool.TryGetReadyOrCompleted(id, out AudioClip ready, GameClock.FixedStep)) return ready;
            EnqueueBed(id);
            return m_BedPool.TryGetReadyOrCompleted(id, out AudioClip done, GameClock.FixedStep) ? done : null;
        }

        void ResolveReferences(float dt)
        {
            m_FindCooldown -= dt;
            if (m_FindCooldown > 0f && m_Graph != null) return;
            m_FindCooldown = 0.5f;
            if (m_Graph == null)
            {
                m_Graph = FindAnyObjectByType<RoomGraphManager>();
                if (m_Graph != null) m_Graph.Connected += OnConnected;
            }
            if (m_Puzzle == null)
            {
                m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
                if (m_Puzzle != null) m_Puzzle.PuzzleReset += OnReset;
            }
            if (m_Rotation == null)
            {
                m_Rotation = FindAnyObjectByType<RoomRotationController>();
                if (m_Rotation != null) m_Rotation.RotationCompleted += OnRotated;
            }
            if (m_Player == null) m_Player = FindAnyObjectByType<PlayerMotor>();
            if (m_ChapterCard == null) m_ChapterCard = FindAnyObjectByType<ChapterView>();
            if (!m_GoalLookedUp)
            {
                GoalZone goal = FindAnyObjectByType<GoalZone>();
                if (goal != null)
                {
                    m_GoalLookedUp = true;
                    RoomShell shell = goal.GetComponentInParent<RoomShell>();
                    m_GoalRoom = shell != null ? shell.RoomId : null;
                }
            }
        }

        void UpdateStillness(float dt)
        {
            if (m_Player == null) return;
            Vector3 p = m_Player.transform.position;
            if ((p - m_LastPos).sqrMagnitude > 0.01f) m_StillSeconds = 0f;
            else m_StillSeconds += dt;
            m_LastPos = p;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = null;
    }

    /// <summary>Generic synthesised beds and motifs for the chamber scores (seamless stereo loops; the no-sample fallback).</summary>
    public static class ChamberBed
    {
        const int SampleRate = 44100;
        const int Channels = 2;
        const float LoopSeconds = 16f;
        const int CrossfadeFrames = SampleRate;

        /// <summary>
        /// A 16 s stereo bed: three slowly breathing partials (<paramref name="f1"/> bass, <paramref name="f2"/>,
        /// <paramref name="f3"/>) with low-passed air, made seamless by <see cref="SynthLoop.Trim"/>. Chapter 4's bed
        /// recipe, parameterised.
        /// </summary>
        public static AudioClip Synthesize(string name, float f1, float f2, float f3, float air, int seed)
        {
            float[] trimmed = SynthesizeData(f1, f2, f3, air, seed);
            var clip = AudioClip.Create(name, trimmed.Length / Channels, Channels, SampleRate, false);
            clip.SetData(trimmed, 0);
            return clip;
        }

        /// <summary>Thread-safe PCM synthesis for <see cref="AsyncClipPool{TKey}"/> (no Unity API calls).</summary>
        internal static float[] SynthesizeData(float f1, float f2, float f3, float air, int seed)
        {
            int frames = (int)Math.Ceiling(LoopSeconds * SampleRate) + CrossfadeFrames;
            var raw = new float[frames * Channels];
            var rng = new System.Random(seed);
            float lpL = 0f, lpR = 0f;
            float alpha = 1f - MathF.Exp(-2f * MathF.PI * 340f / SampleRate);
            const float df = 0.0625f; // 1/16 Hz: exact whole cycle over 16s LoopSeconds for clean SynthLoop seam
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)SampleRate;
                float driftA = 0.72f + 0.18f * MathF.Sin(2f * MathF.PI * 0.125f * t) + 0.10f * MathF.Sin(2f * MathF.PI * 0.25f * t + 0.9f);
                float driftB = 0.70f + 0.20f * MathF.Sin(2f * MathF.PI * 0.0625f * t + 1.4f) + 0.10f * MathF.Sin(2f * MathF.PI * 0.1875f * t + 2.2f);
                float l = 0.44f * PadVoice(f1, df, t, 0f) + 0.30f * PadVoice(f2, df, t, 0.35f) + 0.17f * PadVoice(f3, df, t, 0.85f);
                float r = 0.44f * PadVoice(f1, df, t, 0.22f) + 0.30f * PadVoice(f2, df, t, 0.65f) + 0.17f * PadVoice(f3, df, t, 1.20f);
                lpL += alpha * (((float)rng.NextDouble() * 2f - 1f) - lpL);
                lpR += alpha * (((float)rng.NextDouble() * 2f - 1f) - lpR);
                raw[i * 2] = driftA * (l + air * lpL);
                raw[i * 2 + 1] = driftB * (r + air * lpR);
            }
            float[] trimmed = SynthLoop.Trim(raw, CrossfadeFrames * Channels);
            AsyncClipPool<int>.NormalizePeak(trimmed, 0.78f);
            return trimmed;
        }

        static float PadVoice(float hz, float df, float t, float ph)
        {
            float c = MathF.Sin(2f * MathF.PI * hz * t + ph);
            float m = MathF.Sin(2f * MathF.PI * (hz - df) * t + ph + 0.4f);
            float p = MathF.Sin(2f * MathF.PI * (hz + df) * t + ph + 1.1f);
            float h2 = MathF.Sin(2f * MathF.PI * (hz * 2f) * t + ph * 1.3f);
            return 0.44f * c + 0.24f * m + 0.24f * p + 0.08f * h2;
        }

        /// <summary>A soft sine-and-octave arpeggio of <paramref name="notes"/> (stereo spread), the motif fallback.</summary>
        public static AudioClip SynthesizeMotif(string name, float[] notes)
        {
            const float gap = 0.42f;
            float dur = notes.Length * gap + 1.8f;
            int frames = Mathf.CeilToInt(dur * SampleRate);
            var data = new float[frames * Channels];
            for (int n = 0; n < notes.Length; n++)
            {
                int start = Mathf.RoundToInt(n * gap * SampleRate);
                float pan = notes.Length > 1 ? Mathf.Lerp(-0.22f, 0.22f, n / (float)(notes.Length - 1)) : 0f;
                float gL = Mathf.Cos((pan + 1f) * Mathf.PI * 0.25f), gR = Mathf.Sin((pan + 1f) * Mathf.PI * 0.25f);
                for (int i = start; i < frames; i++)
                {
                    float lt = (i - start) / (float)SampleRate;
                    float env = Mathf.Clamp01(lt / 0.014f) * Mathf.Exp(-lt / 0.72f);
                    float s = (0.72f * Mathf.Sin(2f * Mathf.PI * notes[n] * lt) + 0.28f * Mathf.Sin(2f * Mathf.PI * notes[n] * 2f * lt)) * env;
                    data[i * 2] += s * gL;
                    data[i * 2 + 1] += s * gR;
                }
            }
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float norm = peak > 0f ? 0.76f / peak : 1f;
            for (int i = 0; i < data.Length; i++) data[i] *= norm;
            var clip = AudioClip.Create(name, frames, Channels, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
