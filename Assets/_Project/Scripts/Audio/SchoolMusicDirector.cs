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
    /// Chapter 4 (<c>Level_C4_School</c>) afternoon chamber score engine on the <see cref="AudioBusId.Music"/> bus.
    /// Mirrors chapter 5's <see cref="MonumentMusicDirector"/> standard using CC0 VSCO-2-CE chamber samples
    /// (Piano, Harp, Cello, Tubular Bell, Bowed Cymbal) over seamless 16 s stereo harmonic synth beds:
    /// <list type="bullet">
    /// <item><b>Upper Classrooms &amp; Labs (A, B, E)</b>: warm, nostalgic Fmaj9 / Dm9 sparse piano &amp; soft cello;</item>
    /// <item><b>West Gravity Shaft (D)</b>: suspended fifths and gentle bowed-cymbal air;</item>
    /// <item><b>Lecture Cube (C)</b>: measured piano/cello interplay;</item>
    /// <item><b>1F Lobby &amp; Playground (L)</b>: blooms as sunlight reaches the lobby, opening into airy harp &amp; piano outside.</item>
    /// </list>
    /// </summary>
    public sealed class SchoolMusicDirector : MonoBehaviour
    {
        enum PaletteId
        {
            AfternoonClassrooms,
            LabsAndBridge,
            WestShaft,
            LectureCube,
            LobbySunlight,
            PlaygroundBreeze
        }

        enum MotifKind
        {
            ChapterOpening,
            SunlightMilestone,
            LobbyLit,
            YardArrival
        }

        readonly struct ChordSpec
        {
            public readonly float BassHz;
            public readonly float[] MelodyPoolHz;

            public ChordSpec(float bassHz, params float[] melodyPoolHz)
            {
                BassHz = bassHz;
                MelodyPoolHz = melodyPoolHz;
            }
        }

        struct ScheduledNote
        {
            public float Delay;
            public SoundId Instrument;
            public float BaseHz;
            public float Ratio;
            public float Gain;
            public float Pan;
            public float Attack;
            public float Hold;
            public float Release;
        }

        sealed class Voice
        {
            public AudioSource Source;
            public float Age;
            public float Attack;
            public float Hold;
            public float Release;
            public float PeakGain;
            public bool Active;
            public float StealLeft;
            public float StealFrom;
            public float TotalDuration => Attack + Hold + Release;
        }

        const int SampleRate = 44100;
        const int Channels = 2;
        const float LoopSeconds = 16f;
        const int CrossfadeFrames = SampleRate;
        const float CrossfadeSeconds = 4.0f;
        const float MasterLevel = 0.38f;
        const float ChordInterval = 8.0f;
        const float BeatSeconds = 1.05f;
        const int VoicePoolSize = 12;
        const float StealReleaseSeconds = 0.06f;

        const float PianoA3Hz = 220.00f, PianoA4Hz = 440.00f;
        const float HarpD4Hz = 291.50f, HarpA4Hz = 437.50f;
        const float CelloD2Hz = 73.42f, CelloA2Hz = 110.00f;
        const float BellG4Hz = 392.00f;

        // F major / D minor nostalgic afternoon harmonies
        static readonly ChordSpec[] ClassChords =
        {
            new ChordSpec(87.31f, 261.63f, 329.63f, 349.23f, 440.00f, 523.25f), // Fmaj7
            new ChordSpec(73.42f, 261.63f, 329.63f, 440.00f, 523.25f, 587.33f), // Dm9
            new ChordSpec(116.54f, 293.66f, 349.23f, 440.00f, 523.25f, 659.25f), // Bbmaj7#11
            new ChordSpec(98.00f, 261.63f, 293.66f, 349.23f, 440.00f, 523.25f),  // C9sus4/G
        };

        static readonly ChordSpec[] ShaftChords =
        {
            new ChordSpec(73.42f, 220.00f, 293.66f, 329.63f, 440.00f),          // D5add9
            new ChordSpec(65.41f, 261.63f, 329.63f, 392.00f, 440.00f),          // C6
            new ChordSpec(82.41f, 246.94f, 329.63f, 392.00f, 493.88f),          // Em7
            new ChordSpec(110.00f, 220.00f, 293.66f, 349.23f, 440.00f),         // Asus4
        };

        static readonly ChordSpec[] LobbyYardChords =
        {
            new ChordSpec(87.31f, 261.63f, 349.23f, 440.00f, 523.25f, 659.25f), // Fmaj7
            new ChordSpec(65.41f, 261.63f, 329.63f, 392.00f, 523.25f, 587.33f), // Cmaj9
            new ChordSpec(116.54f, 293.66f, 349.23f, 440.00f, 587.33f, 698.46f), // Bbmaj7
            new ChordSpec(87.31f, 329.63f, 392.00f, 440.00f, 523.25f, 659.25f), // Fmaj9
        };

        public static SchoolMusicDirector Active { get; private set; }
        public string LastMotif { get; private set; } = "";

        RoomGraphManager m_Graph;
        ZoneProgress m_Progress;
        PuzzleDirector m_Puzzle;
        PlayerMotor m_Player;
        ChapterView m_ChapterCard;

        AudioSource m_DeckA, m_DeckB;
        AudioLowPassFilter m_FilterA, m_FilterB;
        bool m_DeckAIsPrimary = true;
        float m_Blend = 1f;
        PaletteId m_TargetPalette = PaletteId.AfternoonClassrooms;
        PaletteId m_PrimaryPalette = PaletteId.AfternoonClassrooms;

        readonly Dictionary<PaletteId, AudioClip> m_Palettes = new Dictionary<PaletteId, AudioClip>();
        readonly Dictionary<MotifKind, AudioClip> m_Motifs = new Dictionary<MotifKind, AudioClip>();
        readonly List<Voice> m_Voices = new List<Voice>(VoicePoolSize);
        readonly List<ScheduledNote> m_Queue = new List<ScheduledNote>(24);
        AudioSource m_MotifSource;

        bool[] m_SlotFree;
        float[] m_SlotAge;
        bool[] m_SlotStealing;

        bool m_Paused;
        bool m_BaselineReady;
        bool m_OpeningPlayed;
        float m_OpeningDelay = 1.25f;
        int m_LastReachedCount;
        bool m_LobbyLitSeen;
        bool m_YardEntered;

        float m_ChordTimer = 1.6f;
        int m_ChordStep;
        float m_PhraseTimer = 2.8f;
        int m_PhraseCounter;
        Vector3 m_LastPos;
        float m_StillSeconds;
        float m_FindCooldown;
        float m_CurrentGain;
        float m_OutroDuck = 1f;
        float m_BellDuckLeft;
        float m_BellGain = 1f;

        /// <summary>Leaves sonic headroom around the Lobby dismissal bell when the player rings it.</summary>
        public void NotifyBellRung() => m_BellDuckLeft = 2.6f;

        void Awake()
        {
            Active = this;
            m_DeckA = CreateStereo("SchoolMusic_A", true, out m_FilterA);
            m_DeckB = CreateStereo("SchoolMusic_B", true, out m_FilterB);
            m_MotifSource = CreateStereo("SchoolMusic_Motif", false, out _);
            for (int i = 0; i < VoicePoolSize; i++)
                m_Voices.Add(new Voice { Source = CreateStereo($"SchoolChamber_{i:D2}", false, out _) });
        }

        void Start()
        {
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (m_Puzzle != null) m_Puzzle.PuzzleReset += OnReset;
        }

        void OnDestroy()
        {
            if (m_Puzzle != null) m_Puzzle.PuzzleReset -= OnReset;
            if (Active == this) Active = null;
            if (m_MotifSource != null) AudioBus.Unregister(m_MotifSource);
            foreach (AudioClip c in m_Palettes.Values) if (c != null) Destroy(c);
            foreach (AudioClip c in m_Motifs.Values) if (c != null) Destroy(c);
            m_Palettes.Clear();
            m_Motifs.Clear();
        }

        void OnReset()
        {
            m_BaselineReady = false;
            m_OpeningPlayed = false;
            m_OpeningDelay = 1.25f;
            m_LobbyLitSeen = false;
            m_YardEntered = false;
            m_ChordStep = 0;
            m_ChordTimer = 1.4f;
            m_PhraseTimer = 2.8f;
            m_Queue.Clear();
            if (m_MotifSource != null) m_MotifSource.Stop();
            foreach (Voice v in m_Voices)
            {
                v.Active = false;
                v.StealLeft = 0f;
                if (v.Source != null) v.Source.Stop();
            }
        }

        AudioSource CreateStereo(string goName, bool loop, out AudioLowPassFilter filter)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.volume = 0f;
            filter = loop ? go.AddComponent<AudioLowPassFilter>() : null;
            if (filter != null) filter.cutoffFrequency = 1900f;
            return src;
        }

        void Update()
        {
            float dt = GameClock.UnscaledDeltaTime;
            bool paused = GamePause.IsPaused || Time.timeScale <= 0f;
            if (paused != m_Paused)
            {
                m_Paused = paused;
                SetPaused(paused);
            }
            if (paused) return;

            ResolveReferences(dt);
            UpdateStillness(dt);

            string roomId = m_Graph != null && m_Graph.PlayerRoom != null ? m_Graph.PlayerRoom.RoomId : null;
            string zone = roomId != null ? m_Graph.ZoneOfRoom(roomId) : "A";
            int reached = 0;
            if (m_Progress != null)
            {
                IReadOnlyList<string> zones = m_Progress.Zones;
                for (int i = 0; i < zones.Count; i++)
                    if (m_Progress.LightReached(zones[i])) reached++;
            }
            bool lobbyLit = m_Progress != null && m_Progress.LightReached("L");
            bool inYard = roomId == "Room_YARD" || roomId == "Room_GATE";

            bool finishing = m_Puzzle != null && m_Puzzle.State is PuzzleState.Completing or PuzzleState.Complete or PuzzleState.Ending;
            m_OutroDuck = Mathf.MoveTowards(m_OutroDuck, finishing ? 0.14f : 1f, dt * 1.4f);
            if (m_BellDuckLeft > 0f) m_BellDuckLeft = Mathf.Max(0f, m_BellDuckLeft - dt);
            m_BellGain = Mathf.MoveTowards(m_BellGain, m_BellDuckLeft > 0f ? 0.36f : 1f, dt * (m_BellDuckLeft > 0f ? 4.5f : 0.75f));

            if (!m_BaselineReady)
            {
                m_BaselineReady = true;
                m_LastReachedCount = reached;
                m_LobbyLitSeen = lobbyLit;
                m_YardEntered = inYard;
                if (roomId != null && roomId != "Room_501") m_OpeningPlayed = true;
            }

            if (!m_OpeningPlayed && !finishing && !CardShowing())
            {
                m_OpeningDelay -= dt;
                if (m_OpeningDelay <= 0f)
                {
                    m_OpeningPlayed = true;
                    PlayMotif(MotifKind.ChapterOpening, 0.28f);
                }
            }

            if (!finishing)
            {
                if (lobbyLit && !m_LobbyLitSeen)
                {
                    m_LobbyLitSeen = true;
                    m_LastReachedCount = reached;
                    // Give the dismissal bell room: warm breath + space instead of colliding tubular bells.
                    m_BellDuckLeft = 3.2f;
                    m_PhraseTimer = Mathf.Max(m_PhraseTimer, 4.5f);
                    PlayMotif(MotifKind.LobbyLit, 0.28f);
                }
                else if (reached > m_LastReachedCount)
                {
                    m_LastReachedCount = reached;
                    PlayMotif(MotifKind.SunlightMilestone, 0.25f);
                }
                if (roomId == "Room_YARD" && !m_YardEntered)
                {
                    m_YardEntered = true;
                    PlayMotif(MotifKind.YardArrival, 0.30f);
                }
            }

            PaletteId desired = SelectPalette(zone, roomId, lobbyLit, inYard);
            if (desired != m_TargetPalette)
            {
                m_TargetPalette = desired;
                StartCrossfade(desired);
            }

            float bus = AudioBus.Effective(AudioBusId.Music) * MasterLevel * m_OutroDuck * m_BellGain;
            m_CurrentGain = Mathf.MoveTowards(m_CurrentGain, HasChamberBank() ? 0.62f : 1f, dt * 0.45f);
            UpdateDecks(dt, bus * m_CurrentGain, zone, inYard);
            UpdateChamber(dt, bus, finishing, zone, lobbyLit, inYard);
            UpdateQueue(dt);
            UpdateVoices(dt, bus);
        }

        void ResolveReferences(float dt)
        {
            m_FindCooldown -= dt;
            if (m_FindCooldown > 0f) return;
            m_FindCooldown = 0.5f;
            if (m_Graph == null) m_Graph = FindAnyObjectByType<RoomGraphManager>();
            if (m_Progress == null) m_Progress = FindAnyObjectByType<ZoneProgress>();
            if (m_Player == null) m_Player = FindAnyObjectByType<PlayerMotor>();
            if (m_ChapterCard == null) m_ChapterCard = FindAnyObjectByType<ChapterView>();
        }

        bool CardShowing() => m_ChapterCard != null && m_ChapterCard.IsShowing;

        void UpdateStillness(float dt)
        {
            if (m_Player == null) return;
            Vector3 p = m_Player.transform.position;
            if ((p - m_LastPos).sqrMagnitude > 0.01f) m_StillSeconds = 0f;
            else m_StillSeconds += dt;
            m_LastPos = p;
        }

        void SetPaused(bool paused)
        {
            TogglePause(m_DeckA, paused);
            TogglePause(m_DeckB, paused);
            TogglePause(m_MotifSource, paused);
            foreach (Voice v in m_Voices) TogglePause(v.Source, paused);
        }

        static void TogglePause(AudioSource src, bool paused)
        {
            if (src == null) return;
            if (paused && src.isPlaying) src.Pause();
            else if (!paused) src.UnPause();
        }

        static PaletteId SelectPalette(string zone, string roomId, bool lobbyLit, bool inYard)
        {
            if (inYard) return PaletteId.PlaygroundBreeze;
            if (zone == "L" && lobbyLit) return PaletteId.LobbySunlight;
            if (zone == "D") return PaletteId.WestShaft;
            if (zone == "C") return PaletteId.LectureCube;
            if (zone == "B" || zone == "E") return PaletteId.LabsAndBridge;
            return PaletteId.AfternoonClassrooms;
        }

        void StartCrossfade(PaletteId target)
        {
            AudioSource incoming = m_DeckAIsPrimary ? m_DeckB : m_DeckA;
            AudioClip clip = GetPaletteClip(target);
            if (incoming.clip != clip) incoming.clip = clip;
            if (!incoming.isPlaying) incoming.Play();
            m_DeckAIsPrimary = !m_DeckAIsPrimary;
            m_PrimaryPalette = target;
            m_Blend = 0f;
        }

        void UpdateDecks(float dt, float targetBedBus, string zone, bool inYard)
        {
            if (m_DeckA.clip == null)
            {
                m_DeckA.clip = GetPaletteClip(m_PrimaryPalette);
                m_DeckA.Play();
            }
            m_Blend = Mathf.MoveTowards(m_Blend, 1f, dt / CrossfadeSeconds);
            float primaryW = Mathf.Sin(m_Blend * Mathf.PI * 0.5f);
            float secondaryW = Mathf.Cos(m_Blend * Mathf.PI * 0.5f);
            m_DeckA.volume = (m_DeckAIsPrimary ? primaryW : secondaryW) * targetBedBus;
            m_DeckB.volume = (m_DeckAIsPrimary ? secondaryW : primaryW) * targetBedBus;
            float cutoff = inYard ? 3200f : (zone == "D" ? 1150f : 1950f);
            if (m_FilterA != null) m_FilterA.cutoffFrequency = Mathf.MoveTowards(m_FilterA.cutoffFrequency, cutoff, dt * 800f);
            if (m_FilterB != null) m_FilterB.cutoffFrequency = Mathf.MoveTowards(m_FilterB.cutoffFrequency, cutoff, dt * 800f);
        }

        static bool HasChamberBank() =>
            SoundBank.HasClips(SoundId.MonumentPianoA3) && SoundBank.HasClips(SoundId.MonumentHarpA4);

        void UpdateChamber(float dt, float bus, bool finishing, string zone, bool lobbyLit, bool inYard)
        {
            if (finishing || bus <= 0.001f || !HasChamberBank()) return;

            ChordSpec[] prog = zone == "D" ? ShaftChords : (lobbyLit || inYard ? LobbyYardChords : ClassChords);
            ChordSpec chord = prog[m_ChordStep % prog.Length];

            m_ChordTimer -= dt;
            if (m_ChordTimer <= 0f)
            {
                m_ChordTimer = ChordInterval;
                m_ChordStep = (m_ChordStep + 1) % prog.Length;
                float presence = m_StillSeconds > 5f ? 0.65f : 1f;
                // Gentle cello warmth in shaft, cube, lobby or later zones
                if (zone == "D" || zone == "C" || lobbyLit || m_LastReachedCount >= 2)
                {
                    SoundId cello = chord.BassHz < 91f ? SoundId.MonumentCelloD2 : SoundId.MonumentCelloA2;
                    float refHz = cello == SoundId.MonumentCelloD2 ? CelloD2Hz : CelloA2Hz;
                    SpawnOrWait(cello, chord.BassHz / refHz, 0.14f * presence, -0.14f, 1.9f, 2.2f, 2.0f);
                }
            }

            m_PhraseTimer -= dt;
            if (m_PhraseTimer <= 0f)
            {
                SchedulePhrase(chord, zone, lobbyLit, inYard);
                float baseRest = m_StillSeconds > 5f ? 9.5f : 6.4f;
                m_PhraseTimer = UnityEngine.Random.Range(baseRest, baseRest + 3.6f);
            }
        }

        void SchedulePhrase(ChordSpec chord, string zone, bool lobbyLit, bool inYard)
        {
            float[] pool = chord.MelodyPoolHz;
            if (pool == null || pool.Length == 0) return;
            int count = m_StillSeconds > 5f ? 2 : UnityEngine.Random.Range(2, 5);
            bool useHarp = inYard || lobbyLit || (zone == "D" && m_PhraseCounter % 2 == 0) || (m_PhraseCounter % 3 == 2);
            m_PhraseCounter++;

            float presence = m_StillSeconds > 5f ? 0.72f : 0.94f;
            float gain = (useHarp ? 0.18f : 0.21f) * presence;
            float stepBeats = inYard ? 0.85f : 0.95f;
            int idx = (m_PhraseCounter % 2 == 0) ? 0 : pool.Length - 1;
            int dir = (m_PhraseCounter % 2 == 0) ? 1 : -1;

            for (int k = 0; k < count; k++)
            {
                float hz = pool[Mathf.Clamp(idx, 0, pool.Length - 1)];
                float pan = count > 1 ? Mathf.Lerp(-0.30f, 0.30f, k / (float)(count - 1)) : 0f;
                if (useHarp)
                {
                    SoundId inst = hz < 365f ? SoundId.MonumentHarpD4 : SoundId.MonumentHarpA4;
                    float refHz = inst == SoundId.MonumentHarpD4 ? HarpD4Hz : HarpA4Hz;
                    QueueVoice(k * stepBeats * BeatSeconds, inst, refHz, hz, gain * (1f - k * 0.08f), pan, 0.02f, 3.2f, 1.1f);
                }
                else
                {
                    SoundId inst = hz < 315f ? SoundId.MonumentPianoA3 : SoundId.MonumentPianoA4;
                    float refHz = inst == SoundId.MonumentPianoA3 ? PianoA3Hz : PianoA4Hz;
                    QueueVoice(k * stepBeats * BeatSeconds, inst, refHz, hz, gain * (1f - k * 0.06f), pan, 0.015f, 3.4f, 1.2f);
                }
                idx = (idx + dir + pool.Length) % pool.Length;
            }
        }

        void PlayMotif(MotifKind kind, float gain)
        {
            LastMotif = kind.ToString();
            if (HasChamberBank())
            {
                switch (kind)
                {
                    case MotifKind.ChapterOpening:
                        // Distant afternoon school bell chime (F4 -> A4 -> C5 -> F4)
                        QueueVoice(0.00f, SoundId.MonumentPianoA4, PianoA4Hz, 349.23f, 0.24f, -0.15f, 0.01f, 2.2f, 1.0f);
                        QueueVoice(0.55f, SoundId.MonumentPianoA4, PianoA4Hz, 440.00f, 0.25f, 0.05f, 0.01f, 2.2f, 1.0f);
                        QueueVoice(1.10f, SoundId.MonumentHarpA4, HarpA4Hz, 523.25f, 0.22f, 0.18f, 0.02f, 2.6f, 1.2f);
                        QueueVoice(1.75f, SoundId.MonumentPianoA3, PianoA3Hz, 261.63f, 0.20f, -0.10f, 0.02f, 3.0f, 1.2f);
                        return;
                    case MotifKind.SunlightMilestone:
                        QueueVoice(0.00f, SoundId.MonumentHarpD4, HarpD4Hz, 349.23f, 0.23f, -0.16f, 0.02f, 2.6f, 1.1f);
                        QueueVoice(0.35f, SoundId.MonumentHarpA4, HarpA4Hz, 523.25f, 0.24f, 0.16f, 0.02f, 3.0f, 1.2f);
                        return;
                    case MotifKind.LobbyLit:
                        // Warm low cello swell + single quiet harp fifth, holding back bell overtones for the player's dismissal bell.
                        QueueVoice(0.00f, SoundId.MonumentCelloD2, CelloD2Hz, 87.31f, 0.24f, -0.1f, 1.2f, 2.6f, 2.0f);
                        QueueVoice(0.55f, SoundId.MonumentHarpA4, HarpA4Hz, 523.25f, 0.20f, 0.16f, 0.02f, 3.0f, 1.4f);
                        return;
                    case MotifKind.YardArrival:
                        QueueVoice(0.00f, SoundId.MonumentHarpA4, HarpA4Hz, 440.00f, 0.24f, -0.22f, 0.02f, 2.8f, 1.2f);
                        QueueVoice(0.35f, SoundId.MonumentHarpA4, HarpA4Hz, 523.25f, 0.26f, 0.0f, 0.02f, 3.0f, 1.2f);
                        QueueVoice(0.75f, SoundId.MonumentPianoA4, PianoA4Hz, 659.25f, 0.25f, 0.22f, 0.02f, 3.4f, 1.4f);
                        return;
                }
            }
            if (m_MotifSource == null) return;
            AudioClip clip = GetMotifClip(kind);
            AudioBus.Register(m_MotifSource, AudioBusId.Music, gain);
            m_MotifSource.PlayOneShot(clip);
        }

        void QueueVoice(float delay, SoundId instrument, float baseHz, float targetHz, float gain, float pan, float attack, float hold, float release)
        {
            m_Queue.Add(new ScheduledNote
            {
                Delay = Mathf.Max(0f, delay),
                Instrument = instrument,
                BaseHz = baseHz,
                Ratio = baseHz <= 1.01f ? targetHz : targetHz / baseHz,
                Gain = gain,
                Pan = pan,
                Attack = attack,
                Hold = hold,
                Release = release,
            });
        }

        void UpdateQueue(float dt)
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

        void SpawnOrWait(SoundId id, float ratio, float gain, float pan, float attack, float hold, float release)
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
            AudioClip clip = SoundBank.Pick(id);
            if (clip == null) return true;
            Voice slot = AcquireSlot();
            if (slot == null) return false;
            if (slot.Source == null) return true;

            float pitch = Mathf.Clamp(pitchRatio, 0.55f, 1.85f);
            float usable = clip.length / Mathf.Max(0.55f, pitch);
            float scale = usable < attack + hold + release ? usable / Mathf.Max(0.5f, attack + hold + release) : 1f;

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

        Voice AcquireSlot()
        {
            int n = m_Voices.Count;
            if (m_SlotFree == null || m_SlotFree.Length != n) { m_SlotFree = new bool[n]; m_SlotAge = new float[n]; m_SlotStealing = new bool[n]; }
            for (int i = 0; i < n; i++)
            {
                Voice v = m_Voices[i];
                m_SlotFree[i] = !v.Active || (v.Source != null && !v.Source.isPlaying && v.Age > 0.05f);
                m_SlotAge[i] = v.Age;
                m_SlotStealing[i] = v.StealLeft > 0f;
            }
            int pick = MonumentMusicDirector.ChooseVoiceSlot(m_SlotFree, m_SlotAge, m_SlotStealing, out bool steal);
            if (pick < 0) return null;
            Voice slot = m_Voices[pick];
            if (!steal) { slot.StealLeft = 0f; return slot; }
            slot.StealFrom = slot.Source != null ? slot.Source.volume : 0f;
            slot.StealLeft = StealReleaseSeconds;
            return null;
        }

        void UpdateVoices(float dt, float bus)
        {
            foreach (Voice v in m_Voices)
            {
                if (!v.Active || v.Source == null) continue;
                v.Age += dt;
                if (v.StealLeft > 0f)
                {
                    v.StealLeft -= dt;
                    if (v.StealLeft <= 0f) { v.StealLeft = 0f; v.Active = false; v.Source.volume = 0f; v.Source.Stop(); }
                    else v.Source.volume = v.StealFrom * (v.StealLeft / StealReleaseSeconds);
                    continue;
                }
                float total = v.TotalDuration;
                if (v.Age >= total || !v.Source.isPlaying) { v.Active = false; v.Source.volume = 0f; v.Source.Stop(); continue; }
                float env = v.Age < v.Attack ? (v.Attack > 0.001f ? v.Age / v.Attack : 1f)
                    : v.Age < v.Attack + v.Hold ? 1f
                    : 1f - Mathf.Clamp01((v.Age - v.Attack - v.Hold) / Mathf.Max(0.001f, v.Release));
                v.Source.volume = env * v.PeakGain * bus;
            }
        }

        AudioClip GetPaletteClip(PaletteId id)
        {
            if (!m_Palettes.TryGetValue(id, out AudioClip clip) || clip == null)
                m_Palettes[id] = clip = SynthesizePalette(id);
            return clip;
        }

        AudioClip GetMotifClip(MotifKind kind)
        {
            if (!m_Motifs.TryGetValue(kind, out AudioClip clip) || clip == null)
                m_Motifs[kind] = clip = SynthesizeMotif(kind);
            return clip;
        }

        static AudioClip SynthesizePalette(PaletteId id)
        {
            int frames = Mathf.CeilToInt(LoopSeconds * SampleRate) + CrossfadeFrames;
            var raw = new float[frames * Channels];
            float f1, f2, f3, air;
            switch (id)
            {
                case PaletteId.WestShaft:
                    f1 = 73.42f; f2 = 110.00f; f3 = 164.81f; air = 0.030f; break;
                case PaletteId.LectureCube:
                    f1 = 87.31f; f2 = 130.81f; f3 = 196.00f; air = 0.022f; break;
                case PaletteId.LobbySunlight:
                    f1 = 87.31f; f2 = 130.81f; f3 = 220.00f; air = 0.020f; break;
                case PaletteId.PlaygroundBreeze:
                    f1 = 87.31f; f2 = 130.81f; f3 = 261.63f; air = 0.036f; break;
                default:
                    f1 = 87.31f; f2 = 130.81f; f3 = 174.61f; air = 0.020f; break;
            }
            var rng = new System.Random(4040 + (int)id * 37);
            float lpL = 0f, lpR = 0f;
            float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * 380f / SampleRate);
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)SampleRate;
                float drift = 0.72f + 0.18f * Mathf.Sin(2f * Mathf.PI * 0.125f * t) + 0.10f * Mathf.Sin(2f * Mathf.PI * 0.25f * t + 0.9f);
                float l = 0.44f * Mathf.Sin(2f * Mathf.PI * f1 * t) + 0.30f * Mathf.Sin(2f * Mathf.PI * f2 * t + 0.3f)
                        + 0.16f * Mathf.Sin(2f * Mathf.PI * f3 * t + 0.7f);
                float r = 0.44f * Mathf.Sin(2f * Mathf.PI * f1 * t + 0.15f) + 0.30f * Mathf.Sin(2f * Mathf.PI * (f2 + 0.125f) * t)
                        + 0.16f * Mathf.Sin(2f * Mathf.PI * (f3 - 0.125f) * t + 1.1f);
                lpL += alpha * (((float)rng.NextDouble() * 2f - 1f) - lpL);
                lpR += alpha * (((float)rng.NextDouble() * 2f - 1f) - lpR);
                raw[i * 2] = drift * (l + air * lpL);
                raw[i * 2 + 1] = drift * (r + air * lpR);
            }
            float[] trimmed = SynthLoop.Trim(raw, CrossfadeFrames * Channels);
            float peak = 0f;
            for (int i = 0; i < trimmed.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(trimmed[i]));
            float norm = peak > 0f ? 0.78f / peak : 1f;
            for (int i = 0; i < trimmed.Length; i++) trimmed[i] *= norm;
            var clip = AudioClip.Create($"SchoolPalette_{id}", trimmed.Length / Channels, Channels, SampleRate, false);
            clip.SetData(trimmed, 0);
            return clip;
        }

        static AudioClip SynthesizeMotif(MotifKind kind)
        {
            float[] notes = kind == MotifKind.LobbyLit
                ? new[] { 349.23f, 440.00f, 523.25f, 659.25f }
                : kind == MotifKind.YardArrival
                    ? new[] { 440.00f, 523.25f, 659.25f }
                    : new[] { 349.23f, 440.00f, 523.25f };
            float gap = 0.42f;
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
            var clip = AudioClip.Create($"SchoolMotif_{kind}", frames, Channels, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
