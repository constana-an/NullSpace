using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using UnityEngine;

namespace NullSpace.Audio
{
    /// <summary>
    /// Chapter 6 「雪宿」 (<c>Level_C6_SnowInn</c> &amp; SnowInn sandboxes) chamber score and dynamic soundscape
    /// (<c>Documentation/GDD/c6/Ch6_Music_Plan_v0.1.md</c>):
    /// <list type="bullet">
    /// <item><b>Act I (dusk)</b>: ~60 BPM, D Major → D Lydian (after box ice slide), warm two-hand Piano + rolled Harp + Cello fifths over a chorus-detuned D-fifth bed (1800 Hz LPF); opens with only the 2-note Inn Theme hook.</item>
    /// <item><b>Act II (night)</b>: ~50 BPM, B Dorian, Harp broken dyads → hushed Clarinet sighs → quiet Organ over a velvety B drone (1200 Hz, 820 Hz in falling snow) + soft continuous snowfall.</item>
    /// <item><b>Act III (dawn)</b>: ~66 BPM, G Lydian → D Major on <c>Room_LEDGE</c> / <c>Room_DESCENT</c>, singing Flute + Piano + Pizzicato sparkle over an open G/D bed up to 3000 Hz + CC0 onsen water loop.</item>
    /// <item><b>Walk-down ending</b>: the only complete statement of the Inn Theme (D–F#–A–E–D with tender answering cadence), layered with 0–3 accompaniment parts (solo Flute / +Harp / +Pizzicato / +Glockenspiel) matching collected Ch6 eggs.</item>
    /// </list>
    /// </summary>
    public sealed class SnowInnMusicDirector : MonoBehaviour
    {
        public enum PaletteId
        {
            DuskMajor,
            DuskLydian,
            NightDorian,
            DawnLydian,
            DawnOutroD
        }

        public enum MotifKind
        {
            ChapterOpeningHook,
            StandingDoorBackEcho,
            NightfallTransition,
            NightOpening,
            DawnTransition,
            DawnOpening,
            SnowBucketFull,
            SnowBucketsBothFull,
            SnowPlatformTop,
            MeltEcho,
            SteamMeltRelease,
            ReflectionDoorFound,
            ShojiDoorFound,
            EggFound,
            WalkDownTheme
        }

        readonly struct NoteEvent
        {
            public readonly float Beats;
            public readonly ChamberInstrument Instrument;
            public readonly int DegreeOffset; // relative to chord degree or pool index
            public readonly float Gain;
            public readonly float Pan;
            public readonly float HoldBeats;

            public NoteEvent(float beats, ChamberInstrument instrument, int degreeOffset, float gain, float pan, float holdBeats)
            {
                Beats = beats;
                Instrument = instrument;
                DegreeOffset = degreeOffset;
                Gain = gain;
                Pan = pan;
                HoldBeats = holdBeats;
            }
        }

        const int SampleRate = 44100;
        const int Channels = 2;
        const float BedLoopSeconds = 16f;
        const float AmbLoopSeconds = 8f;
        const int CrossfadeFrames = SampleRate;
        const int AmbCrossfadeFrames = SampleRate / 2;
        const float CrossfadeSeconds = 4.0f;
        const float MasterMusicLevel = 0.42f;
        const int VoicePoolSize = 14;
        const float IceDuckSeconds = 2.0f;
        const float IceDuckGain = 0.501187f; // -6 dB
        const float SteamAirGainRatio = 0.125893f; // -18 dB relative to bed
        const float SnowOnsetHoldSeconds = 0.5f;

        // Static chord progressions generated once via ChamberScore (zero per-frame allocations).
        static readonly ChamberChord[] s_DuskMajor = ChamberScore.Progression(2, ChamberMode.Major);
        static readonly ChamberChord[] s_DuskLydian = ChamberScore.Progression(2, ChamberMode.Lydian);
        static readonly ChamberChord[] s_NightDorian = ChamberScore.Progression(11, ChamberMode.Dorian);
        static readonly ChamberChord[] s_DawnLydian = ChamberScore.Progression(7, ChamberMode.Lydian);
        static readonly ChamberChord[] s_DawnOutroD = ChamberScore.Progression(2, ChamberMode.Major);

        // Curated lyrical phrase shapes (time in beats, instrument role, pool index, relative gain, pan, hold in beats).
        // Index -1 selects the chord bass an octave up (warm left-hand piano support).
        static readonly NoteEvent[][] s_DuskPhrases =
        {
            new[] // Gentle piano call with warm left-hand fifth
            {
                new NoteEvent(0.00f, ChamberInstrument.Piano, -1, 0.72f, -0.18f, 2.8f),
                new NoteEvent(0.08f, ChamberInstrument.Piano,  0, 0.92f, -0.05f, 2.4f),
                new NoteEvent(0.95f, ChamberInstrument.Piano,  2, 0.96f,  0.12f, 2.2f),
                new NoteEvent(1.85f, ChamberInstrument.Piano,  4, 1.00f,  0.24f, 2.6f),
                new NoteEvent(3.10f, ChamberInstrument.Piano,  3, 0.84f,  0.08f, 3.2f),
            },
            new[] // Rolled harp bloom over quiet piano root
            {
                new NoteEvent(0.00f, ChamberInstrument.Piano, -1, 0.70f, -0.15f, 3.0f),
                new NoteEvent(0.15f, ChamberInstrument.Harp,   0, 0.82f, -0.22f, 2.6f),
                new NoteEvent(0.27f, ChamberInstrument.Harp,   2, 0.88f, -0.04f, 2.6f),
                new NoteEvent(0.40f, ChamberInstrument.Harp,   4, 0.96f,  0.18f, 3.0f),
                new NoteEvent(1.70f, ChamberInstrument.Piano,  1, 0.85f,  0.10f, 3.0f),
            },
            new[] // Descending piano sigh answered by single harp fifth
            {
                new NoteEvent(0.00f, ChamberInstrument.Piano,  4, 0.94f,  0.20f, 2.2f),
                new NoteEvent(0.85f, ChamberInstrument.Piano,  2, 0.88f,  0.04f, 2.2f),
                new NoteEvent(1.75f, ChamberInstrument.Piano,  1, 0.84f, -0.12f, 2.8f),
                new NoteEvent(2.85f, ChamberInstrument.Harp,   2, 0.86f, -0.22f, 3.2f),
            },
        };

        static readonly NoteEvent[][] s_NightPhrases =
        {
            new[] // Sparse crystalline harp roll in middle-upper sweet spot
            {
                new NoteEvent(0.00f, ChamberInstrument.Harp, 0, 0.85f, -0.20f, 2.8f),
                new NoteEvent(0.14f, ChamberInstrument.Harp, 2, 0.92f,  0.02f, 3.0f),
                new NoteEvent(1.30f, ChamberInstrument.Harp, 4, 0.88f,  0.22f, 3.4f),
            },
            new[] // Hushed clarinet breath over single harp bell
            {
                new NoteEvent(0.00f, ChamberInstrument.Harp,     1, 0.80f, -0.24f, 3.2f),
                new NoteEvent(0.45f, ChamberInstrument.Clarinet, 2, 0.92f,  0.06f, 2.6f),
                new NoteEvent(2.20f, ChamberInstrument.Clarinet, 0, 0.82f,  0.16f, 3.0f),
            },
            new[] // Quiet falling two-note harp reflection
            {
                new NoteEvent(0.00f, ChamberInstrument.Harp, 3, 0.88f,  0.18f, 3.0f),
                new NoteEvent(1.15f, ChamberInstrument.Harp, 1, 0.82f, -0.16f, 3.4f),
            },
        };

        static readonly NoteEvent[][] s_DawnPhrases =
        {
            new[] // Airy morning flute contour with soft piano response
            {
                new NoteEvent(0.00f, ChamberInstrument.Flute, 0, 0.90f, -0.10f, 1.9f),
                new NoteEvent(1.05f, ChamberInstrument.Flute, 2, 0.98f,  0.04f, 2.0f),
                new NoteEvent(2.15f, ChamberInstrument.Flute, 3, 0.94f,  0.14f, 2.4f),
                new NoteEvent(3.20f, ChamberInstrument.Piano, 1, 0.84f, -0.20f, 3.0f),
            },
            new[] // Piano warm broken fifth + pizzicato morning skips
            {
                new NoteEvent(0.00f, ChamberInstrument.Piano, -1, 0.72f, -0.18f, 2.8f),
                new NoteEvent(0.10f, ChamberInstrument.Piano,  2, 0.90f, -0.04f, 2.6f),
                new NoteEvent(0.95f, ChamberInstrument.Pizz,   0, 0.88f,  0.20f, 0.9f),
                new NoteEvent(1.55f, ChamberInstrument.Pizz,   2, 0.92f,  0.26f, 0.9f),
                new NoteEvent(2.25f, ChamberInstrument.Flute,  4, 0.94f,  0.00f, 2.6f),
            },
            new[] // Flute descending relief with harp shimmer
            {
                new NoteEvent(0.00f, ChamberInstrument.Flute, 4, 0.96f,  0.10f, 2.1f),
                new NoteEvent(1.15f, ChamberInstrument.Flute, 2, 0.88f, -0.05f, 2.4f),
                new NoteEvent(2.25f, ChamberInstrument.Harp,  0, 0.86f, -0.22f, 2.8f),
                new NoteEvent(2.38f, ChamberInstrument.Harp,  3, 0.90f,  0.20f, 3.0f),
            },
        };

        // Pentatonic pitch sequence for subtle footprint replay marimba punctuation.
        static readonly float[] s_FootprintMarimbaPool =
        {
            293.66f, // D4
            329.63f, // E4
            369.99f, // F#4
            440.00f, // A4
            493.88f, // B4
            587.33f, // D5
            659.25f, // E5
            739.99f  // F#5
        };

        static readonly ChamberInstrument[] s_RequiredBank =
        {
            ChamberInstrument.Piano,
            ChamberInstrument.Harp,
            ChamberInstrument.Cello
        };

        public static SnowInnMusicDirector Active { get; private set; }
        public ChamberEngine Engine => m_Engine;
        public PaletteId CurrentPalette => m_TargetPalette;
        public string LastMotif { get; private set; } = "";
        public int MotifCount { get; private set; }
        public float CrossfadeTimeSeconds => CrossfadeSeconds;
        public float DeckBlend => m_Decks != null ? m_Decks.Blend : 1f;
        public bool IsMirrorQuiet { get; private set; }

        ChamberEngine m_Engine;
        ChamberDecks m_Decks;
        Func<AudioClip> m_PrimaryClip;

        readonly AsyncClipPool<PaletteId> m_PalettePool = new AsyncClipPool<PaletteId>();
        readonly AsyncClipPool<int> m_AmbPool = new AsyncClipPool<int>();
        readonly Dictionary<MotifKind, AudioClip> m_SynthMotifs = new Dictionary<MotifKind, AudioClip>();
        const int AmbKeySteam = 1, AmbKeySnow = 2, AmbKeyOnsen = 3;
        float m_MotifFadeLeft, m_MotifFadeFrom;

        AudioSource m_MotifSource;
        AudioSource m_SteamAirSource;
        AudioSource m_SnowfallSource;
        AudioSource m_OnsenSource;

        PaletteId m_TargetPalette = PaletteId.DuskMajor;
        PaletteId m_PrimaryPalette = PaletteId.DuskMajor;

        RoomGraphManager m_Graph;
        PuzzleDirector m_Puzzle;
        PlayerMotor m_Player;
        ActDirector m_Acts;
        SnowSystem m_Snow;
        SteamSystem m_Steam;
        WaterSystem m_Water;
        FootprintSystem m_Footprints;
        DoorTraversalController m_Traversal;
        ChapterView m_ChapterCard;

        readonly List<MovableBody> m_Boxes = new List<MovableBody>();
        readonly List<MovingPlatform> m_SnowPlatforms = new List<MovingPlatform>();
        readonly HashSet<string> m_FullBuckets = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> m_KnownSnowExits = new HashSet<string>(StringComparer.Ordinal);
        readonly List<string> m_SnowPruneBuf = new List<string>();
        readonly HashSet<string> m_DiscoveredEggs = new HashSet<string>(StringComparer.Ordinal);

        bool m_HookedStatic;
        bool m_Paused;
        bool m_BaselineReady;
        bool m_OpeningPlayed;
        float m_OpeningDelay = 1.25f;
        bool m_BackFaceEchoed;
        bool m_DuskSlid;
        bool m_MeltEchoPlayed;
        bool m_WalkDownPlayed;
        bool m_WasPoolBMoving;
        string m_LastActId = "dusk";

        float m_ChordTimer = 0.8f;
        int m_ChordStep;
        float m_PhraseTimer = 2.2f;
        int m_PhraseCounter;
        float m_FindCooldown;

        float m_StillSeconds;
        Vector3 m_LastPos;
        float m_IceDuckLeft;
        float m_IceDuckGain = 1f;
        float m_SnowOnsetHoldLeft;
        float m_OutroDuck = 1f;
        float m_BedPresence = 1f;
        float m_SteamAirGain;
        float m_SnowfallGain;
        float m_OnsenGain;
        float m_MotifLevel;

        void Awake()
        {
            Active = this;
            m_Decks = new ChamberDecks(transform, "SnowInnMusic_", 1800f, ChamberEngine.BedPriority);
            m_MotifSource = ChamberEngine.CreateStereo(transform, "SnowInnMusic_Motif", false, 0f, out _, ChamberEngine.MotifPriority);
            m_SteamAirSource = ChamberEngine.CreateStereo(transform, "SnowInnMusic_SteamAir", true, 6500f, out _, 20);
            m_SnowfallSource = ChamberEngine.CreateStereo(transform, "SnowInnAmb_Snowfall", true, 1600f, out _, 22);
            m_OnsenSource = ChamberEngine.CreateStereo(transform, "SnowInnAmb_Onsen", true, 4200f, out _, 24);
            m_Engine = ChamberEngine.CreateWithSources(transform, "SnowInnChamber_", VoicePoolSize, ChamberEngine.EnvelopeShape.SmoothStep);
            m_PrimaryClip = () => GetPaletteClip(m_PrimaryPalette);
            foreach (PaletteId id in Enum.GetValues(typeof(PaletteId)))
                m_PalettePool.Enqueue(id, $"SnowInnPalette_{id}", Channels, SampleRate, () => SynthesizePaletteData(id));
            m_AmbPool.Enqueue(AmbKeySteam, "SnowInnSteamAir", Channels, SampleRate, SynthesizeWarmSteamAirData);
            m_AmbPool.Enqueue(AmbKeySnow, "SnowInnSnowfall", Channels, SampleRate, SynthesizeSnowfallLoopData);
            m_AmbPool.Enqueue(AmbKeyOnsen, "SnowInnOnsen_Synth", Channels, SampleRate, SynthesizeOnsenFallbackData);
        }

        void OnEnable() => HookStaticEvents(true);
        void OnDisable() => HookStaticEvents(false);

        void Start()
        {
            ResolveReferences(0f, force: true);
            if (m_Puzzle != null)
            {
                m_Puzzle.PuzzleReset += OnPuzzleReset;
                m_Puzzle.ZoneReset += OnZoneReset;
            }
        }

        void OnDestroy()
        {
            HookStaticEvents(false);
            UnhookInstanceEvents();
            if (m_Puzzle != null)
            {
                m_Puzzle.PuzzleReset -= OnPuzzleReset;
                m_Puzzle.ZoneReset -= OnZoneReset;
            }
            if (Active == this) Active = null;

            m_PalettePool.DisposeAll();
            m_AmbPool.DisposeAll();
            foreach (AudioClip c in m_SynthMotifs.Values) if (c != null) Destroy(c);
            m_SynthMotifs.Clear();
        }

        void HookStaticEvents(bool subscribe)
        {
            if (subscribe == m_HookedStatic) return;
            m_HookedStatic = subscribe;
            if (subscribe)
            {
                ActDirector.Changed += OnActChanged;
                SideQuestDirector.Found += OnEggFound;
                WaterSystem.DoorSpotted += OnWaterDoorSpotted;
                ShojiSystem.DoorSpotted += OnShojiDoorSpotted;
            }
            else
            {
                ActDirector.Changed -= OnActChanged;
                SideQuestDirector.Found -= OnEggFound;
                WaterSystem.DoorSpotted -= OnWaterDoorSpotted;
                ShojiSystem.DoorSpotted -= OnShojiDoorSpotted;
            }
        }

        void UnhookInstanceEvents()
        {
            if (m_Traversal != null) m_Traversal.Traversed -= OnTraversed;
            if (m_Snow != null) m_Snow.BucketFull -= OnBucketFull;
            if (m_Steam != null) m_Steam.IceMelted -= OnIceMelted;
            if (m_Footprints != null) m_Footprints.PrintSunk -= OnFootprintSunk;
            foreach (MovableBody b in m_Boxes)
                if (b != null) b.SlideStarted -= OnBoxSlideStarted;
            foreach (MovingPlatform p in m_SnowPlatforms)
                if (p != null) p.Arrived -= OnSnowPlatformArrived;
            m_Boxes.Clear();
            m_SnowPlatforms.Clear();
        }

        void OnPuzzleReset()
        {
            m_BaselineReady = false;
            m_OpeningPlayed = false;
            m_OpeningDelay = 1.25f;
            m_BackFaceEchoed = false;
            m_DuskSlid = false;
            m_MeltEchoPlayed = false;
            m_WalkDownPlayed = false;
            m_WasPoolBMoving = false;
            m_FullBuckets.Clear();
            m_KnownSnowExits.Clear();
            m_IceDuckLeft = 0f;
            m_SnowOnsetHoldLeft = 0f;
            m_ChordStep = 0;
            m_ChordTimer = 0.8f;
            m_PhraseTimer = 2.2f;
            IsMirrorQuiet = false;
            SoftStopVoices();
        }

        void OnZoneReset(string _)
        {
            m_ChordTimer = 0.8f;
            m_PhraseTimer = 2.2f;
            SoftStopVoices();
        }

        void SoftStopVoices()
        {
            ChamberEngine.BeginSourceFade(m_MotifSource, ref m_MotifFadeLeft, ref m_MotifFadeFrom);
            m_Engine.SoftStopAll(ChamberEngine.SoftStopReleaseSeconds);
        }

        // ------------------------------------------------------------------ event handlers

        void OnActChanged(string actId, string _, bool switched)
        {
            string act = string.IsNullOrEmpty(actId) ? "dusk" : actId;
            m_LastActId = act;
            m_FullBuckets.Clear();
            m_KnownSnowExits.Clear();
            m_IceDuckLeft = 0f;
            m_SnowOnsetHoldLeft = 0f;
            m_MeltEchoPlayed = false;
            m_WalkDownPlayed = false;
            m_WasPoolBMoving = false;
            m_ChordStep = 0;

            if (!switched)
            {
                SoftStopVoices();
                m_ChordTimer = 0.8f;
                m_PhraseTimer = 2.2f;
                return;
            }

            // §2.2: let sounding voices release naturally (ClearQueue, never StopAll).
            m_Engine.ClearQueue();
            m_ChordTimer = 3.0f;
            m_PhraseTimer = 4.6f;

            if (act == "night")
            {
                PlayMotif(MotifKind.NightfallTransition);
                QueueMotifDelayed(MotifKind.NightOpening, 1.5f);
            }
            else if (act == "dawn")
            {
                PlayMotif(MotifKind.DawnTransition);
                QueueMotifDelayed(MotifKind.DawnOpening, 1.5f);
            }
        }

        void OnTraversed(string source, string target, TraversalResult _)
        {
            if (m_BackFaceEchoed || m_LastActId != "dusk") return;
            // §3 ⑤: first time walking through the back of the standing door in the yard.
            if (source == "Socket_YARD_TFB")
            {
                m_BackFaceEchoed = true;
                PlayMotif(MotifKind.StandingDoorBackEcho);
            }
        }

        void OnBoxSlideStarted(MovableBody _)
        {
            if (m_LastActId == "dusk") m_DuskSlid = true;
        }

        void OnBucketFull(string bucketId)
        {
            if (!string.IsNullOrEmpty(bucketId)) m_FullBuckets.Add(bucketId);
            if (m_FullBuckets.Count >= 2) PlayMotif(MotifKind.SnowBucketsBothFull);
            else PlayMotif(MotifKind.SnowBucketFull);
        }

        void OnSnowPlatformArrived(MovingPlatform platform, int stop)
        {
            if (platform == null || stop != platform.StopCount - 1) return;
            PlayMotif(MotifKind.SnowPlatformTop);
        }

        void OnIceMelted(string _)
        {
            // §3 ①: music ducks -6 dB for 2 s, suppresses phrases, then plays an ascending pizzicato figure.
            m_IceDuckLeft = IceDuckSeconds;
            m_PhraseTimer = Mathf.Max(m_PhraseTimer, IceDuckSeconds + 0.6f);
            PlayMotif(MotifKind.SteamMeltRelease);
        }

        void OnWaterDoorSpotted(string _) => PlayMotif(MotifKind.ReflectionDoorFound);

        void OnShojiDoorSpotted(string _) => PlayMotif(MotifKind.ShojiDoorFound);

        void OnEggFound(string id, string _)
        {
            if (!string.IsNullOrEmpty(id)) m_DiscoveredEggs.Add(id);
            PlayMotif(MotifKind.EggFound);
        }

        void OnFootprintSunk(string trailId, int index, int total)
        {
            if (!HasChamberBank()) return;
            float bus = AudioBus.Effective(AudioBusId.Music) * MasterMusicLevel;
            if (bus <= 0.001f) return;
            // §3 ⑥ & §8 #3: very soft marimba punctuation ascending along the trail, never forming a full melody.
            float hz = MarimbaStepHz(index, total);
            ChamberScore.Sample sample = ChamberScore.Resolve(ChamberInstrument.Marimba, hz, out float ratio);
            m_Engine.Queue(0f, sample.Id, 1f, ratio, 0.075f, 0.08f, 0.01f, 0.32f, 0.45f);
        }

        // ------------------------------------------------------------------ frame update

        void Update()
        {
            float dt = AudioClock.Delta;
            bool paused = GamePause.IsPaused || Time.timeScale <= 0f;
            if (paused != m_Paused)
            {
                m_Paused = paused;
                SetPaused(paused);
            }
            if (paused) return;

            if (!m_PalettePool.PumpOne()) m_AmbPool.PumpOne();
            ChamberEngine.TickSourceFade(m_MotifSource, ref m_MotifFadeLeft, m_MotifFadeFrom, dt);

            ResolveReferences(dt);
            UpdateStillness(dt);

            string act = ActDirector.Active != null ? ActDirector.Active.CurrentId : "dusk";
            if (string.IsNullOrEmpty(act)) act = "dusk";
            m_LastActId = act;

            string roomId = m_Graph != null && m_Graph.PlayerRoom != null ? m_Graph.PlayerRoom.RoomId : null;
            bool playing = m_Puzzle == null || (m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending);
            bool finishing = m_Puzzle != null && m_Puzzle.State is PuzzleState.Completing or PuzzleState.Complete or PuzzleState.Ending;

            if (!m_BaselineReady && m_Graph != null && roomId != null)
            {
                m_BaselineReady = true;
                if (act != "dusk") m_OpeningPlayed = true;
                if (roomId != "Room_GATE" && act == "dusk" && m_Graph.Layout != null
                    && m_Graph.Layout.levelId == "Level_C6_SnowInn")
                    m_OpeningPlayed = true;
            }

            if (!m_OpeningPlayed && playing && !CardShowing() && act == "dusk")
            {
                m_OpeningDelay -= dt;
                if (m_OpeningDelay <= 0f)
                {
                    m_OpeningPlayed = true;
                    PlayMotif(MotifKind.ChapterOpeningHook);
                }
            }

            bool snowFalling = UpdateSnowState(dt);
            bool poolMoving = UpdateWaterState(act, roomId, playing);

            if (playing && !m_WalkDownPlayed && act == "dawn" && roomId == "Room_DESCENT")
            {
                m_WalkDownPlayed = true;
                m_Engine.ClearQueue();
                PlayMotif(MotifKind.WalkDownTheme);
            }

            bool mirrorQuiet = ComputeMirrorQuiet(act, roomId);
            IsMirrorQuiet = mirrorQuiet;

            m_OutroDuck = Mathf.MoveTowards(m_OutroDuck, finishing ? 0.14f : 1f, dt * 1.4f);
            if (m_IceDuckLeft > 0f) m_IceDuckLeft = Mathf.Max(0f, m_IceDuckLeft - dt);
            m_IceDuckGain = Mathf.MoveTowards(m_IceDuckGain, m_IceDuckLeft > 0f ? IceDuckGain : 1f,
                dt * (m_IceDuckLeft > 0f ? 6.0f : 0.85f));
            m_BedPresence = Mathf.MoveTowards(m_BedPresence, mirrorQuiet ? 0.04f : 1f, dt * (mirrorQuiet ? 0.65f : 0.45f));

            PaletteId desired = SelectPalette(act, m_DuskSlid, roomId);
            if (desired != m_TargetPalette && m_PalettePool.TryGetReadyOrCompleted(desired, out AudioClip paletteClip, GameClock.FixedStep))
            {
                m_TargetPalette = desired;
                m_Decks.Crossfade(paletteClip);
                m_PrimaryPalette = desired;
            }

            bool onIce = m_Player != null && m_Player.OnIce;
            bool inDescentOrLedge = roomId == "Room_LEDGE" || roomId == "Room_DESCENT";
            float cutoff = BedCutoffFor(act, snowFalling, onIce, inDescentOrLedge, mirrorQuiet);

            bool hasBank = HasChamberBank();
            float musicBus = AudioBus.Effective(AudioBusId.Music) * MasterMusicLevel * m_OutroDuck * m_IceDuckGain;
            // Keep the synth bed gentle under real VSCO-2-CE acoustic voices.
            float bedScale = hasBank ? 0.36f : 1f;
            float bedEnvelope = MasterMusicLevel * m_OutroDuck * m_IceDuckGain * bedScale * m_BedPresence;
            float bedGain = bedEnvelope * AudioBus.Effective(AudioBusId.Music);
            m_Decks.Tick(dt, bedGain, cutoff, CrossfadeSeconds, m_PrimaryClip);

            if (m_MotifFadeLeft <= 0f && m_MotifSource != null && m_MotifSource.isPlaying)
                m_MotifSource.volume = m_MotifLevel * AudioBus.Effective(AudioBusId.Music) * m_OutroDuck * m_IceDuckGain;

            UpdateSteamAir(dt, bedEnvelope);
            UpdateSnowfall(dt, act, snowFalling);
            UpdateOnsenWater(dt, act, roomId);

            if (hasBank && playing && !mirrorQuiet && musicBus > 0.001f)
                UpdateScore(dt, act, desired, roomId, snowFalling, onIce, poolMoving);

            m_Engine.TickQueue(dt);
            m_Engine.TickVoices(dt, musicBus);
        }

        bool UpdateSnowState(float dt)
        {
            if (m_SnowOnsetHoldLeft > 0f) m_SnowOnsetHoldLeft = Mathf.Max(0f, m_SnowOnsetHoldLeft - dt);
            HashSet<string> falling = m_Snow != null ? m_Snow.FallingExitsSet : null;
            if (falling == null) return false;

            bool any = falling.Count > 0;
            bool newOnset = false;
            foreach (string exit in falling)
            {
                if (m_KnownSnowExits.Add(exit)) newOnset = true;
            }
            m_SnowPruneBuf.Clear();
            foreach (string known in m_KnownSnowExits)
            {
                if (!falling.Contains(known)) m_SnowPruneBuf.Add(known);
            }
            for (int i = 0; i < m_SnowPruneBuf.Count; i++)
                m_KnownSnowExits.Remove(m_SnowPruneBuf[i]);

            if (newOnset) m_SnowOnsetHoldLeft = SnowOnsetHoldSeconds;
            return any;
        }

        bool UpdateWaterState(string act, string roomId, bool playing)
        {
            if (m_Water == null || m_Water.Rules == null) return false;
            WaterRules rules = m_Water.Rules;
            bool moving = rules.AnyMoving;
            bool bRising = rules.IsFilling("Pool_B") && !rules.IsFull("Pool_B") && !m_Water.IsFrozen("Pool_B");
            if (playing && act == "dawn")
            {
                if (bRising && !m_WasPoolBMoving)
                {
                    m_MeltEchoPlayed = true;
                    PlayMotif(MotifKind.MeltEcho);
                }
                else if (!m_MeltEchoPlayed && roomId == "Room_POND" && rules.IsFull("Pool_B") && !m_Water.IsFrozen("Pool_B"))
                {
                    m_MeltEchoPlayed = true;
                    PlayMotif(MotifKind.MeltEcho);
                }
            }
            m_WasPoolBMoving = bRising;
            return moving;
        }

        bool ComputeMirrorQuiet(string act, string roomId)
        {
            if (act != "dawn" || roomId != "Room_POND" || m_Water == null || m_Water.Rules == null) return false;
            if (m_Water.IsFrozen("Pool_A")) return false;
            if (m_Water.Rules.IsFed("Pool_A")) return false;
            if (!m_Water.Rules.IsFilling("Pool_A") && !m_Water.Rules.IsFull("Pool_A")) return false;
            DoorSocketInfo ledge = m_Graph != null && m_Graph.Graph != null ? m_Graph.Graph.Socket("Socket_LEDGE_01") : null;
            return ledge == null || !ledge.IsDiscovered;
        }

        void UpdateScore(float dt, string act, PaletteId palette, string roomId, bool snowFalling, bool onIce, bool poolMoving)
        {
            float beat = BeatSecondsForAct(act);
            ChamberChord[] prog = GetProgression(palette);
            ChamberChord chord = prog[m_ChordStep % prog.Length];

            m_ChordTimer -= dt;
            if (m_ChordTimer <= 0f)
            {
                m_ChordTimer = 8f * beat;
                m_ChordStep = (m_ChordStep + 1) % prog.Length;
                chord = prog[m_ChordStep];

                float bassPresence = m_StillSeconds > 5f ? 0.72f : 1.0f;
                if (act == "night")
                {
                    // Quiet organ fifth pedal every second chord; very soft cello low anchor on alternating chords.
                    if (m_ChordStep % 2 == 0)
                        QueueInst(0f, ChamberInstrument.Organ, chord.BassHz * 2f, CalibratedGain(ChamberInstrument.Organ, 0.14f) * bassPresence,
                            0f, 2.2f, 3.0f, 2.4f);
                    else
                        QueueInst(0f, ChamberInstrument.Cello, chord.BassHz, CalibratedGain(ChamberInstrument.Cello, 0.11f) * bassPresence,
                            -0.12f, 2.2f, 2.8f, 2.4f);
                }
                else if (act == "dusk")
                {
                    // Warm overlapping cello root + soft upper fifth after leaving the gate steps.
                    if (m_DuskSlid || roomId != "Room_GATE")
                    {
                        QueueInst(0f, ChamberInstrument.Cello, chord.BassHz, CalibratedGain(ChamberInstrument.Cello, 0.15f) * bassPresence,
                            -0.14f, 2.0f, 3.2f, 2.2f);
                        if (m_ChordStep % 2 == 0)
                            QueueInst(0.45f, ChamberInstrument.Cello, chord.BassHz * 1.5f, CalibratedGain(ChamberInstrument.Cello, 0.10f) * bassPresence,
                                0.14f, 2.2f, 2.8f, 2.2f);
                    }
                }
                else if (act == "dawn" && roomId != "Room_DESCENT")
                {
                    QueueInst(0f, ChamberInstrument.Cello, chord.BassHz, CalibratedGain(ChamberInstrument.Cello, 0.13f) * bassPresence,
                        -0.12f, 1.9f, 2.8f, 2.0f);
                }
            }

            if (m_WalkDownPlayed && roomId == "Room_DESCENT") return;

            m_PhraseTimer -= dt;
            if (m_PhraseTimer <= 0f)
            {
                if (m_SnowOnsetHoldLeft > 0f)
                {
                    m_PhraseTimer = m_SnowOnsetHoldLeft + 0.1f;
                    return;
                }
                SchedulePhrase(act, chord, roomId, snowFalling, onIce, poolMoving);
                float baseRest = act == "night" ? 6.2f : (act == "dawn" ? 4.4f : 4.8f);
                if (m_StillSeconds > 5f) baseRest *= 1.35f;
                if (snowFalling) baseRest /= 0.6f; // §3 ④: density × 0.6
                m_PhraseTimer = UnityEngine.Random.Range(baseRest, baseRest + 2.2f);
            }
        }

        void SchedulePhrase(string act, ChamberChord chord, string roomId, bool snowFalling, bool onIce, bool poolMoving)
        {
            float[] pool = chord.MelodyPoolHz;
            if (pool == null || pool.Length == 0) return;

            NoteEvent[][] bank = act switch
            {
                "night" => s_NightPhrases,
                "dawn" => s_DawnPhrases,
                _ => s_DuskPhrases,
            };

            // Pick phrase pattern (early Room_GATE dusk sticks to intimate piano call).
            int patternIdx = (act == "dusk" && roomId == "Room_GATE" && !m_DuskSlid) ? 0 : m_PhraseCounter % bank.Length;
            NoteEvent[] pattern = bank[patternIdx];
            m_PhraseCounter++;

            float beat = BeatSecondsForAct(act);
            float holdScale = onIce ? 1.5f : 1.0f; // §3 ②: hold × 1.5 while sliding on ice
            float presence = (m_StillSeconds > 5f ? 0.72f : 0.95f) * (snowFalling ? 0.85f : 1.0f);
            int maxNotes = (snowFalling || m_StillSeconds > 5f) ? Mathf.Min(3, pattern.Length) : pattern.Length;
            int poolShift = poolMoving ? 1 : 0; // §3 ③: rising water shifts melody pool up a chord tone

            for (int i = 0; i < maxNotes; i++)
            {
                NoteEvent ev = pattern[i];
                ChamberInstrument inst = ev.Instrument;
                // Keep Room_GATE pre-slide purely Piano before Harp joins.
                if (act == "dusk" && roomId == "Room_GATE" && !m_DuskSlid && inst == ChamberInstrument.Harp)
                    inst = ChamberInstrument.Piano;

                float hz = ev.DegreeOffset < 0
                    ? chord.BassHz * 2f
                    : pool[(ev.DegreeOffset + poolShift) % pool.Length];

                // Keep Harp & Clarinet inside their cleanest acoustic pitch range.
                if (inst == ChamberInstrument.Harp && hz > 660f) hz *= 0.5f;
                if (inst == ChamberInstrument.Clarinet && hz > 590f) hz *= 0.5f;

                float baseGain = (act == "night" ? 0.16f : 0.19f) * ev.Gain * presence;
                float gain = CalibratedGain(inst, baseGain);

                bool bowedOrWind = !ChamberScore.IsPlucked(inst);
                float attack = bowedOrWind ? (inst == ChamberInstrument.Clarinet ? 0.42f : 0.22f) : 0.018f;
                float hold = (inst == ChamberInstrument.Pizz ? 0.55f : ev.HoldBeats * beat) * holdScale;
                float release = bowedOrWind ? 1.35f : (inst == ChamberInstrument.Pizz ? 0.45f : 1.15f);

                QueueInst(ev.Beats * beat, inst, hz, gain, ev.Pan, attack, hold, release);
            }
        }

        /// <summary>
        /// Per-instrument loudness trim derived from the measured 1.5 s RMS of the installed VSCO-2-CE clips
        /// (Clarinet/Organ sit ~12 dB hotter than Harp/Piano/Pizz), so chamber voices balance evenly.
        /// </summary>
        public static float CalibratedGain(ChamberInstrument inst, float baseGain)
        {
            float trim = inst switch
            {
                ChamberInstrument.Clarinet => 0.52f,
                ChamberInstrument.Organ => 0.48f,
                ChamberInstrument.Flute => 0.78f,
                ChamberInstrument.Cello => 0.88f,
                ChamberInstrument.Bell => 0.95f,
                ChamberInstrument.Piano => 1.05f,
                ChamberInstrument.Glock => 1.15f,
                ChamberInstrument.Pizz => 1.28f,
                ChamberInstrument.Harp => 1.35f,
                _ => 1.0f,
            };
            return Mathf.Clamp01(baseGain * trim);
        }

        // ------------------------------------------------------------------ motifs

        void QueueMotifDelayed(MotifKind kind, float delaySeconds)
        {
            if (HasChamberBank())
            {
                ScheduleChamberMotif(kind, delaySeconds);
                LastMotif = kind.ToString();
                MotifCount++;
                return;
            }
            PlayMotif(kind);
        }

        void PlayMotif(MotifKind kind)
        {
            LastMotif = kind.ToString();
            MotifCount++;
            if (HasChamberBank())
            {
                ScheduleChamberMotif(kind, 0f);
                SoundPlayer.LogPlay(SoundId.MonumentPianoA4, $"snowinn_motif_{kind}", AudioBusId.Music);
                return;
            }
            if (m_MotifSource == null) return;
            m_MotifFadeLeft = 0f;
            if (!m_SynthMotifs.TryGetValue(kind, out AudioClip clip) || clip == null)
                m_SynthMotifs[kind] = clip = SynthesizeMotif(kind);
            m_MotifLevel = 0.28f;
            m_MotifSource.clip = clip;
            m_MotifSource.volume = m_MotifLevel * AudioBus.Effective(AudioBusId.Music) * m_OutroDuck * m_IceDuckGain;
            m_MotifSource.Play();
            SoundPlayer.LogPlay(SoundId.AmbientDrone, $"snowinn_synth_{kind}", AudioBusId.Music);
        }

        void QueueInst(float delay, ChamberInstrument inst, float hz, float gain, float pan, float attack, float hold, float release)
        {
            ChamberScore.Sample sample = ChamberScore.Resolve(inst, hz, out float ratio);
            m_Engine.Queue(delay, sample.Id, 1f, ratio, gain, pan, attack, hold, release);
        }

        void ScheduleChamberMotif(MotifKind kind, float d)
        {
            switch (kind)
            {
                case MotifKind.ChapterOpeningHook:
                    // §8 #2: only the first 2 notes of the Inn Theme (D4 -> F#4) on piano with soft left-hand D3.
                    QueueInst(d + 0.00f, ChamberInstrument.Piano, 146.83f, CalibratedGain(ChamberInstrument.Piano, 0.14f), -0.22f, 0.02f, 3.6f, 1.4f);
                    QueueInst(d + 0.08f, ChamberInstrument.Piano, 293.66f, CalibratedGain(ChamberInstrument.Piano, 0.21f), -0.06f, 0.015f, 2.8f, 1.2f);
                    QueueInst(d + 1.05f, ChamberInstrument.Piano, 369.99f, CalibratedGain(ChamberInstrument.Piano, 0.22f),  0.14f, 0.015f, 3.6f, 1.5f);
                    break;

                case MotifKind.StandingDoorBackEcho:
                    // §3 ⑤: same 2-note phrase heard from the other side of the door on warm harp.
                    QueueInst(d + 0.00f, ChamberInstrument.Harp, 220.00f, CalibratedGain(ChamberInstrument.Harp, 0.14f), -0.20f, 0.02f, 3.2f, 1.3f);
                    QueueInst(d + 0.10f, ChamberInstrument.Harp, 293.66f, CalibratedGain(ChamberInstrument.Harp, 0.20f),  0.08f, 0.02f, 3.0f, 1.2f);
                    QueueInst(d + 0.98f, ChamberInstrument.Harp, 369.99f, CalibratedGain(ChamberInstrument.Harp, 0.21f),  0.22f, 0.02f, 3.6f, 1.4f);
                    break;

                case MotifKind.NightfallTransition:
                    // §2.2: bowed cymbal marks dusk -> night.
                    m_Engine.Queue(d, SoundId.MonumentBowedCymbal, 1f, 0.92f, 0.20f, 0f, 0.9f, 2.2f, 2.2f);
                    break;

                case MotifKind.NightOpening:
                    QueueInst(d + 0.00f, ChamberInstrument.Harp, 493.88f, CalibratedGain(ChamberInstrument.Harp, 0.18f), -0.20f, 0.025f, 3.0f, 1.2f);
                    QueueInst(d + 0.95f, ChamberInstrument.Harp, 659.25f, CalibratedGain(ChamberInstrument.Harp, 0.17f),  0.16f, 0.025f, 3.2f, 1.3f);
                    QueueInst(d + 2.05f, ChamberInstrument.Harp, 587.33f, CalibratedGain(ChamberInstrument.Harp, 0.16f),  0.00f, 0.025f, 3.4f, 1.4f);
                    break;

                case MotifKind.DawnTransition:
                    // §2.2: high tubular bell marks night -> dawn.
                    QueueInst(d, ChamberInstrument.Bell, 587.33f, CalibratedGain(ChamberInstrument.Bell, 0.20f), 0f, 0.02f, 4.4f, 1.8f);
                    break;

                case MotifKind.DawnOpening:
                    QueueInst(d + 0.00f, ChamberInstrument.Flute, 392.00f, CalibratedGain(ChamberInstrument.Flute, 0.18f), -0.14f, 0.22f, 2.0f, 1.2f);
                    QueueInst(d + 0.95f, ChamberInstrument.Flute, 493.88f, CalibratedGain(ChamberInstrument.Flute, 0.19f),  0.08f, 0.20f, 2.2f, 1.2f);
                    QueueInst(d + 1.85f, ChamberInstrument.Piano, 587.33f, CalibratedGain(ChamberInstrument.Piano, 0.19f),  0.20f, 0.015f, 3.0f, 1.3f);
                    break;

                case MotifKind.SnowBucketFull:
                    // §2.1: 3-note descending harp figure when a snow bucket fills.
                    QueueInst(d + 0.00f, ChamberInstrument.Harp, 659.25f, CalibratedGain(ChamberInstrument.Harp, 0.19f), -0.20f, 0.02f, 2.4f, 1.1f);
                    QueueInst(d + 0.48f, ChamberInstrument.Harp, 587.33f, CalibratedGain(ChamberInstrument.Harp, 0.18f),  0.00f, 0.02f, 2.4f, 1.1f);
                    QueueInst(d + 0.96f, ChamberInstrument.Harp, 493.88f, CalibratedGain(ChamberInstrument.Harp, 0.18f),  0.20f, 0.02f, 3.0f, 1.2f);
                    break;

                case MotifKind.SnowBucketsBothFull:
                    QueueInst(d + 0.00f, ChamberInstrument.Organ, 123.47f, CalibratedGain(ChamberInstrument.Organ, 0.16f), 0f, 1.0f, 2.6f, 1.6f);
                    QueueInst(d + 0.10f, ChamberInstrument.Harp,  659.25f, CalibratedGain(ChamberInstrument.Harp,  0.20f), -0.20f, 0.02f, 2.4f, 1.1f);
                    QueueInst(d + 0.58f, ChamberInstrument.Harp,  587.33f, CalibratedGain(ChamberInstrument.Harp,  0.19f),  0.00f, 0.02f, 2.4f, 1.1f);
                    QueueInst(d + 1.06f, ChamberInstrument.Harp,  493.88f, CalibratedGain(ChamberInstrument.Harp,  0.20f),  0.20f, 0.02f, 3.2f, 1.3f);
                    break;

                case MotifKind.SnowPlatformTop:
                    QueueInst(d + 0.00f, ChamberInstrument.Harp,  587.33f, CalibratedGain(ChamberInstrument.Harp,  0.17f), -0.14f, 0.02f, 2.2f, 1.0f);
                    QueueInst(d + 0.55f, ChamberInstrument.Piano, 493.88f, CalibratedGain(ChamberInstrument.Piano, 0.17f),  0.14f, 0.015f, 2.6f, 1.1f);
                    break;

                case MotifKind.MeltEcho:
                    // §2.1: Act 2 bucket motif inverted (ascending) on pizzicato when snow melts into Pool B in Act 3.
                    QueueInst(d + 0.00f, ChamberInstrument.Pizz, 493.88f, CalibratedGain(ChamberInstrument.Pizz, 0.18f), -0.18f, 0.01f, 0.55f, 0.45f);
                    QueueInst(d + 0.44f, ChamberInstrument.Pizz, 587.33f, CalibratedGain(ChamberInstrument.Pizz, 0.19f),  0.00f, 0.01f, 0.55f, 0.45f);
                    QueueInst(d + 0.88f, ChamberInstrument.Pizz, 659.25f, CalibratedGain(ChamberInstrument.Pizz, 0.20f),  0.18f, 0.01f, 0.60f, 0.50f);
                    break;

                case MotifKind.SteamMeltRelease:
                    // §3 ①: after the 2 s duck, an ascending pizzicato release.
                    QueueInst(d + 2.00f, ChamberInstrument.Pizz, 392.00f, CalibratedGain(ChamberInstrument.Pizz, 0.18f), -0.15f, 0.01f, 0.50f, 0.45f);
                    QueueInst(d + 2.38f, ChamberInstrument.Pizz, 493.88f, CalibratedGain(ChamberInstrument.Pizz, 0.19f),  0.00f, 0.01f, 0.55f, 0.45f);
                    QueueInst(d + 2.76f, ChamberInstrument.Pizz, 587.33f, CalibratedGain(ChamberInstrument.Pizz, 0.20f),  0.15f, 0.01f, 0.60f, 0.50f);
                    break;

                case MotifKind.ReflectionDoorFound:
                    QueueInst(d, ChamberInstrument.Glock, 1174.66f, CalibratedGain(ChamberInstrument.Glock, 0.16f), 0f, 0.01f, 2.8f, 1.2f);
                    break;

                case MotifKind.ShojiDoorFound:
                    QueueInst(d, ChamberInstrument.Harp, 587.33f, CalibratedGain(ChamberInstrument.Harp, 0.17f), 0f, 0.025f, 3.0f, 1.2f);
                    break;

                case MotifKind.EggFound:
                    QueueInst(d + 0.00f, ChamberInstrument.Glock,  880.00f, CalibratedGain(ChamberInstrument.Glock, 0.16f), -0.14f, 0.01f, 2.0f, 1.0f);
                    QueueInst(d + 0.36f, ChamberInstrument.Glock, 1174.66f, CalibratedGain(ChamberInstrument.Glock, 0.17f),  0.14f, 0.01f, 2.6f, 1.2f);
                    break;

                case MotifKind.WalkDownTheme:
                    ScheduleWalkDownTheme(d);
                    break;
            }
        }

        void ScheduleWalkDownTheme(float d)
        {
            int eggs = CountCollectedCh6Eggs();
            int layers = WalkDownLayerCount(eggs);

            // Warm Cello D2+A2 foundation anchors the full closing melody even at 0 eggs.
            QueueInst(d + 0.00f, ChamberInstrument.Cello,  73.42f, CalibratedGain(ChamberInstrument.Cello, 0.15f), -0.16f, 1.6f, 4.0f, 2.0f);
            QueueInst(d + 6.40f, ChamberInstrument.Cello, 110.00f, CalibratedGain(ChamberInstrument.Cello, 0.14f),  0.16f, 1.5f, 3.6f, 2.0f);
            QueueInst(d + 9.60f, ChamberInstrument.Cello,  73.42f, CalibratedGain(ChamberInstrument.Cello, 0.15f), -0.10f, 1.6f, 4.2f, 2.2f);

            // Solo Flute carries the full 4-note Inn Theme (D5 - F#5 - A5 - E5) + tender answering resolution (F#5 - E5 - D5).
            QueueInst(d + 0.20f, ChamberInstrument.Flute, 587.33f, CalibratedGain(ChamberInstrument.Flute, 0.21f), 0f, 0.22f, 1.8f, 1.0f);
            QueueInst(d + 1.35f, ChamberInstrument.Flute, 739.99f, CalibratedGain(ChamberInstrument.Flute, 0.22f), 0f, 0.20f, 1.9f, 1.0f);
            QueueInst(d + 2.55f, ChamberInstrument.Flute, 880.00f, CalibratedGain(ChamberInstrument.Flute, 0.23f), 0f, 0.20f, 2.3f, 1.1f);
            QueueInst(d + 4.10f, ChamberInstrument.Flute, 659.25f, CalibratedGain(ChamberInstrument.Flute, 0.21f), 0f, 0.20f, 2.4f, 1.2f);

            QueueInst(d + 6.80f, ChamberInstrument.Flute, 739.99f, CalibratedGain(ChamberInstrument.Flute, 0.20f), 0f, 0.20f, 1.7f, 1.0f);
            QueueInst(d + 8.00f, ChamberInstrument.Flute, 659.25f, CalibratedGain(ChamberInstrument.Flute, 0.19f), 0f, 0.20f, 1.7f, 1.0f);
            QueueInst(d + 9.30f, ChamberInstrument.Flute, 587.33f, CalibratedGain(ChamberInstrument.Flute, 0.21f), 0f, 0.22f, 3.6f, 1.6f);

            if (layers >= 1)
            {
                // Layer 1: Harp warm D-major arpeggio support.
                QueueInst(d + 0.15f, ChamberInstrument.Harp, 293.66f, CalibratedGain(ChamberInstrument.Harp, 0.18f), -0.26f, 0.02f, 3.0f, 1.1f);
                QueueInst(d + 1.40f, ChamberInstrument.Harp, 440.00f, CalibratedGain(ChamberInstrument.Harp, 0.17f),  0.24f, 0.02f, 3.0f, 1.1f);
                QueueInst(d + 2.65f, ChamberInstrument.Harp, 369.99f, CalibratedGain(ChamberInstrument.Harp, 0.17f), -0.20f, 0.02f, 3.0f, 1.1f);
                QueueInst(d + 4.20f, ChamberInstrument.Harp, 440.00f, CalibratedGain(ChamberInstrument.Harp, 0.17f),  0.22f, 0.02f, 3.0f, 1.2f);
                QueueInst(d + 6.85f, ChamberInstrument.Harp, 369.99f, CalibratedGain(ChamberInstrument.Harp, 0.17f), -0.18f, 0.02f, 3.0f, 1.1f);
                QueueInst(d + 9.40f, ChamberInstrument.Harp, 293.66f, CalibratedGain(ChamberInstrument.Harp, 0.18f),  0.00f, 0.02f, 4.0f, 1.5f);
            }
            if (layers >= 2)
            {
                // Layer 2: Pizzicato gentle harmonic pulse.
                QueueInst(d + 0.75f, ChamberInstrument.Pizz, 293.66f, CalibratedGain(ChamberInstrument.Pizz, 0.15f),  0.22f, 0.01f, 0.55f, 0.45f);
                QueueInst(d + 1.95f, ChamberInstrument.Pizz, 369.99f, CalibratedGain(ChamberInstrument.Pizz, 0.15f), -0.22f, 0.01f, 0.55f, 0.45f);
                QueueInst(d + 3.25f, ChamberInstrument.Pizz, 440.00f, CalibratedGain(ChamberInstrument.Pizz, 0.15f),  0.18f, 0.01f, 0.55f, 0.45f);
                QueueInst(d + 4.85f, ChamberInstrument.Pizz, 329.63f, CalibratedGain(ChamberInstrument.Pizz, 0.14f), -0.18f, 0.01f, 0.55f, 0.45f);
                QueueInst(d + 7.45f, ChamberInstrument.Pizz, 369.99f, CalibratedGain(ChamberInstrument.Pizz, 0.14f),  0.16f, 0.01f, 0.55f, 0.45f);
                QueueInst(d + 9.85f, ChamberInstrument.Pizz, 293.66f, CalibratedGain(ChamberInstrument.Pizz, 0.15f),  0.00f, 0.01f, 0.65f, 0.55f);
            }
            if (layers >= 3)
            {
                // Layer 3: Glockenspiel high starlight shimmer.
                QueueInst(d + 2.65f, ChamberInstrument.Glock, 1174.66f, CalibratedGain(ChamberInstrument.Glock, 0.13f), -0.24f, 0.01f, 2.8f, 1.2f);
                QueueInst(d + 4.20f, ChamberInstrument.Glock,  880.00f, CalibratedGain(ChamberInstrument.Glock, 0.12f),  0.24f, 0.01f, 2.8f, 1.2f);
                QueueInst(d + 9.45f, ChamberInstrument.Glock, 1174.66f, CalibratedGain(ChamberInstrument.Glock, 0.14f),  0.00f, 0.01f, 3.6f, 1.5f);
            }
        }

        int CountCollectedCh6Eggs()
        {
            int count = 0;
            if (m_Graph != null && m_Graph.Layout != null && m_Graph.Layout.HasSideQuests)
            {
                foreach (SideQuestLayout q in m_Graph.Layout.sideQuests)
                    if (GameProgress.Current.HasEgg(q.id)) count++;
                return count;
            }
            return m_DiscoveredEggs.Count;
        }

        // ------------------------------------------------------------------ atmospheric beds

        void UpdateSteamAir(float dt, float bedEnvelope)
        {
            if (m_SteamAirSource == null) return;
            bool flowing = m_Steam != null && m_Steam.FlowingExits != null && m_Steam.FlowingExits.Count > 0;
            float rawTarget = flowing ? bedEnvelope * SteamAirGainRatio : 0f;
            m_SteamAirGain = Mathf.MoveTowards(m_SteamAirGain, rawTarget, dt * 0.15f);
            float effective = m_SteamAirGain * AudioBus.Effective(AudioBusId.Music);
            if (m_SteamAirGain > 0.0005f)
            {
                if (m_SteamAirSource.clip == null)
                    m_SteamAirSource.clip = m_AmbPool.TryGetReadyOrCompleted(AmbKeySteam, out AudioClip ready) ? ready : null;
                if (m_SteamAirSource.clip != null && !m_SteamAirSource.isPlaying) m_SteamAirSource.Play();
                m_SteamAirSource.volume = effective;
            }
            else if (m_SteamAirSource.isPlaying)
            {
                m_SteamAirSource.volume = 0f;
                m_SteamAirSource.Stop();
            }
        }

        void UpdateSnowfall(float dt, string act, bool snowFalling)
        {
            if (m_SnowfallSource == null) return;
            float rawTarget = ((act == "night" ? 0.065f : 0f) + (snowFalling ? 0.035f : 0f)) * m_OutroDuck;
            m_SnowfallGain = Mathf.MoveTowards(m_SnowfallGain, rawTarget, dt * 0.04f);
            float effective = m_SnowfallGain * AudioBus.Effective(AudioBusId.Ambient);
            if (m_SnowfallGain > 0.0005f)
            {
                if (m_SnowfallSource.clip == null)
                    m_SnowfallSource.clip = m_AmbPool.TryGetReadyOrCompleted(AmbKeySnow, out AudioClip ready) ? ready : null;
                if (m_SnowfallSource.clip != null && !m_SnowfallSource.isPlaying) m_SnowfallSource.Play();
                m_SnowfallSource.volume = effective;
            }
            else if (m_SnowfallSource.isPlaying)
            {
                m_SnowfallSource.volume = 0f;
                m_SnowfallSource.Stop();
            }
        }

        void UpdateOnsenWater(float dt, string act, string roomId)
        {
            if (m_OnsenSource == null) return;
            float rawTarget = 0f;
            if (roomId == "Room_BATH") rawTarget = act == "dawn" ? 0.20f : 0.12f;
            else if (roomId == "Room_BATHG") rawTarget = act == "dawn" ? 0.10f : 0.05f;
            else if (roomId == "Room_POND")
            {
                bool anyUnfrozenWater = m_Water != null && m_Water.Rules != null
                    && ((!m_Water.IsFrozen("Pool_A") && m_Water.Rules.Level("Pool_A") > 0.05f)
                        || (!m_Water.IsFrozen("Pool_B") && m_Water.Rules.Level("Pool_B") > 0.05f));
                if (anyUnfrozenWater) rawTarget = act == "dawn" ? 0.16f : 0.10f;
            }
            rawTarget *= m_OutroDuck;
            m_OnsenGain = Mathf.MoveTowards(m_OnsenGain, rawTarget, dt * 0.12f);
            float effective = m_OnsenGain * AudioBus.Effective(AudioBusId.Ambient);
            if (m_OnsenGain > 0.0005f)
            {
                if (m_OnsenSource.clip == null)
                {
                    AudioClip bankClip = SoundBank.Pick(SoundId.OnsenWater);
                    m_OnsenSource.clip = bankClip != null ? bankClip
                        : (m_AmbPool.TryGetReadyOrCompleted(AmbKeyOnsen, out AudioClip ready) ? ready : null);
                }
                if (m_OnsenSource.clip != null && !m_OnsenSource.isPlaying) m_OnsenSource.Play();
                m_OnsenSource.volume = effective;
            }
            else if (m_OnsenSource.isPlaying)
            {
                m_OnsenSource.volume = 0f;
                m_OnsenSource.Stop();
            }
        }

        // ------------------------------------------------------------------ pure rules (EditMode-tested)

        public static PaletteId SelectPalette(string act, bool duskSlid, string roomId)
        {
            switch (act)
            {
                case "night": return PaletteId.NightDorian;
                case "dawn":
                    return roomId == "Room_LEDGE" || roomId == "Room_DESCENT"
                        ? PaletteId.DawnOutroD
                        : PaletteId.DawnLydian;
                default:
                    return duskSlid ? PaletteId.DuskLydian : PaletteId.DuskMajor;
            }
        }

        public static ChamberChord[] GetProgression(PaletteId palette) => palette switch
        {
            PaletteId.DuskLydian => s_DuskLydian,
            PaletteId.NightDorian => s_NightDorian,
            PaletteId.DawnLydian => s_DawnLydian,
            PaletteId.DawnOutroD => s_DawnOutroD,
            _ => s_DuskMajor,
        };

        public static float BeatSecondsForAct(string act) => act switch
        {
            "night" => 60f / 50f,
            "dawn" => 60f / 66f,
            _ => 60f / 60f,
        };

        public static float BedCutoffFor(string act, bool snowFalling, bool playerOnIce, bool inDescentOrLedge, bool mirrorQuiet)
        {
            float cutoff = act switch
            {
                "night" => snowFalling ? 820f : 1200f,
                "dawn" => inDescentOrLedge ? 3000f : 2400f,
                _ => 1800f,
            };
            if (playerOnIce) cutoff -= 200f;
            if (mirrorQuiet) cutoff = Mathf.Min(cutoff, 900f);
            return Mathf.Max(550f, cutoff);
        }

        public static int WalkDownLayerCount(int eggCount) => Mathf.Clamp(eggCount, 0, 3);

        public static float MarimbaStepHz(int index, int total)
        {
            if (total <= 1) return s_FootprintMarimbaPool[0];
            float t = Mathf.Clamp01(index / (float)(total - 1));
            int slot = Mathf.Clamp(Mathf.RoundToInt(t * (s_FootprintMarimbaPool.Length - 1)), 0, s_FootprintMarimbaPool.Length - 1);
            return s_FootprintMarimbaPool[slot];
        }

        // ------------------------------------------------------------------ synthesis (chorus-warm beds & fallbacks)

        AudioClip GetPaletteClip(PaletteId id)
        {
            if (m_PalettePool.TryGetReadyOrCompleted(id, out AudioClip clip, GameClock.FixedStep)) return clip;
            m_PalettePool.Enqueue(id, $"SnowInnPalette_{id}", Channels, SampleRate, () => SynthesizePaletteData(id));
            return m_PalettePool.TryGetReadyOrCompleted(id, out AudioClip done, GameClock.FixedStep) ? done : null;
        }

        static AudioClip SynthesizePalette(PaletteId id) =>
            AsyncClipPool<PaletteId>.BuildClip($"SnowInnPalette_{id}", Channels, SampleRate, SynthesizePaletteData(id));

        static float[] SynthesizePaletteData(PaletteId id)
        {
            int frames = (int)Math.Ceiling(BedLoopSeconds * SampleRate) + CrossfadeFrames;
            var raw = new float[frames * Channels];
            float f1, f2, f3, f4, air;
            switch (id)
            {
                case PaletteId.DuskLydian:
                    f1 = 73.42f; f2 = 110.00f; f3 = 146.83f; f4 = 207.65f; air = 0.016f; break;
                case PaletteId.NightDorian:
                    f1 = 61.74f; f2 = 92.50f; f3 = 123.47f; f4 = 146.83f; air = 0.020f; break;
                case PaletteId.DawnLydian:
                    f1 = 98.00f; f2 = 146.83f; f3 = 220.00f; f4 = 246.94f; air = 0.020f; break;
                case PaletteId.DawnOutroD:
                    f1 = 73.42f; f2 = 110.00f; f3 = 164.81f; f4 = 185.00f; air = 0.020f; break;
                default: // DuskMajor
                    f1 = 73.42f; f2 = 110.00f; f3 = 146.83f; f4 = 185.00f; air = 0.016f; break;
            }
            var rng = new System.Random(6060 + (int)id * 41);
            float brownL = 0f, brownR = 0f, airL = 0f, airR = 0f;
            float alpha = 1f - MathF.Exp(-2f * MathF.PI * 280f / SampleRate);
            float detune = 1f / BedLoopSeconds; // exact 1 cycle / 16 s for zero-seam loop
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)SampleRate;
                // Staggered whole-cycle breathing LFOs over 16 s.
                float b1 = 0.72f + 0.18f * MathF.Sin(2f * MathF.PI * 0.0625f * t)
                         + 0.10f * MathF.Sin(2f * MathF.PI * 0.1875f * t + 0.7f);
                float b2 = 0.66f + 0.22f * MathF.Sin(2f * MathF.PI * 0.125f * t + 1.2f)
                         + 0.12f * MathF.Sin(2f * MathF.PI * 0.25f * t + 2.1f);

                float l = 0.42f * PadVoice(f1, detune, t, 0.0f)
                        + 0.28f * b1 * PadVoice(f2, detune, t, 0.4f)
                        + 0.16f * b2 * PadVoice(f3, detune, t, 1.1f)
                        + 0.09f * b2 * PadVoice(f4, detune, t, 1.9f);
                float r = 0.42f * PadVoice(f1, detune, t, 0.5f)
                        + 0.28f * b2 * PadVoice(f2 + detune, detune, t, 1.2f)
                        + 0.16f * b1 * PadVoice(f3 - detune, detune, t, 2.0f)
                        + 0.09f * b1 * PadVoice(f4 + detune, detune, t, 0.6f);

                brownL += 0.02f * (((float)rng.NextDouble() * 2f - 1f) - brownL);
                brownR += 0.02f * (((float)rng.NextDouble() * 2f - 1f) - brownR);
                airL += alpha * (brownL - airL);
                airR += alpha * (brownR - airR);

                raw[i * 2] = l + air * airL * 4f;
                raw[i * 2 + 1] = r + air * airR * 4f;
            }
            float[] trimmed = SynthLoop.Trim(raw, CrossfadeFrames * Channels);
            AsyncClipPool<PaletteId>.NormalizePeak(trimmed, 0.74f);
            return trimmed;
        }

        static float PadVoice(float f, float detune, float t, float phase) =>
            0.56f * MathF.Sin(2f * MathF.PI * f * t + phase)
            + 0.20f * MathF.Sin(2f * MathF.PI * (f - detune) * t + phase + 0.6f)
            + 0.20f * MathF.Sin(2f * MathF.PI * (f + detune) * t + phase + 1.3f)
            + 0.07f * MathF.Sin(2f * MathF.PI * (2f * f) * t + phase + 0.2f);

        static AudioClip SynthesizeWarmSteamAir() =>
            AsyncClipPool<int>.BuildClip("SnowInnSteamAir", Channels, SampleRate, SynthesizeWarmSteamAirData());

        static float[] SynthesizeWarmSteamAirData()
        {
            int frames = (int)Math.Ceiling(AmbLoopSeconds * SampleRate) + AmbCrossfadeFrames;
            var raw = new float[frames * Channels];
            var rng = new System.Random(6101);
            float lpL = 0f, hpL = 0f, lpR = 0f, hpR = 0f;
            float lpA = 1f - MathF.Exp(-2f * MathF.PI * 5200f / SampleRate);
            float hpA = 1f - MathF.Exp(-2f * MathF.PI * 2000f / SampleRate);
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)SampleRate;
                float breath = 0.74f + 0.18f * MathF.Sin(2f * MathF.PI * 0.125f * t)
                             + 0.08f * MathF.Sin(2f * MathF.PI * 0.25f * t + 0.9f);
                float nL = (float)(rng.NextDouble() * 2.0 - 1.0);
                float nR = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpL += lpA * (nL - lpL); hpL += hpA * (lpL - hpL);
                lpR += lpA * (nR - lpR); hpR += hpA * (lpR - hpR);
                raw[i * 2] = (lpL - hpL) * breath;
                raw[i * 2 + 1] = (lpR - hpR) * breath;
            }
            float[] trimmed = SynthLoop.Trim(raw, AmbCrossfadeFrames * Channels);
            AsyncClipPool<int>.NormalizePeak(trimmed, 0.72f);
            return trimmed;
        }

        static AudioClip SynthesizeSnowfallLoop() =>
            AsyncClipPool<int>.BuildClip("SnowInnSnowfall", Channels, SampleRate, SynthesizeSnowfallLoopData());

        static float[] SynthesizeSnowfallLoopData()
        {
            int frames = (int)Math.Ceiling(AmbLoopSeconds * SampleRate) + AmbCrossfadeFrames;
            var raw = new float[frames * Channels];
            var rng = new System.Random(6202);
            float b0L = 0f, b1L = 0f, b2L = 0f;
            float b0R = 0f, b1R = 0f, b2R = 0f;
            float lpL = 0f, lpR = 0f;
            float lpA = 1f - MathF.Exp(-2f * MathF.PI * 1400f / SampleRate);
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)SampleRate;
                float swell = 0.68f + 0.22f * MathF.Sin(2f * MathF.PI * 0.125f * t)
                            + 0.10f * MathF.Sin(2f * MathF.PI * 0.25f * t + 1.4f);
                float wL = (float)(rng.NextDouble() * 2.0 - 1.0);
                float wR = (float)(rng.NextDouble() * 2.0 - 1.0);
                b0L = 0.997f * b0L + wL * 0.029f; b1L = 0.985f * b1L + wL * 0.032f; b2L = 0.950f * b2L + wL * 0.048f;
                b0R = 0.997f * b0R + wR * 0.029f; b1R = 0.985f * b1R + wR * 0.032f; b2R = 0.950f * b2R + wR * 0.048f;
                lpL += lpA * ((b0L + b1L + b2L + wL * 0.05f) - lpL);
                lpR += lpA * ((b0R + b1R + b2R + wR * 0.05f) - lpR);
                raw[i * 2] = lpL * swell;
                raw[i * 2 + 1] = lpR * swell;
            }
            float[] trimmed = SynthLoop.Trim(raw, AmbCrossfadeFrames * Channels);
            AsyncClipPool<int>.NormalizePeak(trimmed, 0.72f);
            return trimmed;
        }

        static AudioClip SynthesizeOnsenFallback() =>
            AsyncClipPool<int>.BuildClip("SnowInnOnsen_Synth", Channels, SampleRate, SynthesizeOnsenFallbackData());

        static float[] SynthesizeOnsenFallbackData()
        {
            int frames = (int)Math.Ceiling(AmbLoopSeconds * SampleRate) + AmbCrossfadeFrames;
            var raw = new float[frames * Channels];
            var rng = new System.Random(6303);
            float lpL = 0f, lpR = 0f, subL = 0f, subR = 0f;
            float lpA = 1f - MathF.Exp(-2f * MathF.PI * 1900f / SampleRate);
            float subA = 1f - MathF.Exp(-2f * MathF.PI * 220f / SampleRate);
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)SampleRate;
                float ripple = 0.72f + 0.18f * MathF.Sin(2f * MathF.PI * 0.25f * t)
                             + 0.10f * MathF.Sin(2f * MathF.PI * 0.5f * t + 0.7f);
                float wL = (float)(rng.NextDouble() * 2.0 - 1.0);
                float wR = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpL += lpA * (wL - lpL); subL += subA * (lpL - subL);
                lpR += lpA * (wR - lpR); subR += subA * (lpR - subR);
                raw[i * 2] = (lpL - subL * 0.7f) * ripple;
                raw[i * 2 + 1] = (lpR - subR * 0.7f) * ripple;
            }
            float[] trimmed = SynthLoop.Trim(raw, AmbCrossfadeFrames * Channels);
            AsyncClipPool<int>.NormalizePeak(trimmed, 0.65f);
            return trimmed;
        }

        static AudioClip SynthesizeMotif(MotifKind kind)
        {
            float[] notes = kind switch
            {
                MotifKind.ChapterOpeningHook or MotifKind.StandingDoorBackEcho => new[] { 293.66f, 369.99f },
                MotifKind.WalkDownTheme => new[] { 587.33f, 739.99f, 880.00f, 659.25f, 739.99f, 659.25f, 587.33f },
                MotifKind.SnowBucketFull or MotifKind.SnowBucketsBothFull => new[] { 659.25f, 587.33f, 493.88f },
                MotifKind.MeltEcho => new[] { 493.88f, 587.33f, 659.25f },
                MotifKind.SteamMeltRelease => new[] { 392.00f, 493.88f, 587.33f },
                MotifKind.EggFound => new[] { 880.00f, 1174.66f },
                MotifKind.ReflectionDoorFound => new[] { 1174.66f },
                MotifKind.ShojiDoorFound => new[] { 587.33f },
                MotifKind.DawnTransition or MotifKind.DawnOpening => new[] { 392.00f, 493.88f, 587.33f },
                _ => new[] { 493.88f, 587.33f },
            };
            float gap = kind == MotifKind.WalkDownTheme ? 0.95f : 0.45f;
            float dur = Mathf.Max(2.0f, notes.Length * gap + 1.8f);
            int frames = Mathf.CeilToInt(dur * SampleRate);
            var data = new float[frames * Channels];
            for (int n = 0; n < notes.Length; n++)
            {
                int start = Mathf.RoundToInt(n * gap * SampleRate);
                float pan = notes.Length > 1 ? Mathf.Lerp(-0.2f, 0.2f, n / (float)(notes.Length - 1)) : 0f;
                float gL = Mathf.Cos((pan + 1f) * Mathf.PI * 0.25f);
                float gR = Mathf.Sin((pan + 1f) * Mathf.PI * 0.25f);
                for (int i = start; i < frames; i++)
                {
                    float lt = (i - start) / (float)SampleRate;
                    float env = Mathf.Clamp01(lt / 0.015f) * Mathf.Exp(-lt / 0.75f);
                    float s = (0.72f * Mathf.Sin(2f * Mathf.PI * notes[n] * lt)
                             + 0.24f * Mathf.Sin(2f * Mathf.PI * notes[n] * 2f * lt)) * env;
                    data[i * 2] += s * gL;
                    data[i * 2 + 1] += s * gR;
                }
            }
            NormalizePeak(data, 0.76f);
            var clip = AudioClip.Create($"SnowInnMotif_{kind}", frames, Channels, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static void NormalizePeak(float[] data, float targetPeak)
        {
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float norm = peak > 0f ? targetPeak / peak : 1f;
            for (int i = 0; i < data.Length; i++) data[i] *= norm;
        }

        // ------------------------------------------------------------------ helpers

        static bool HasChamberBank() => ChamberScore.HasSamples(s_RequiredBank);

        bool CardShowing() => m_ChapterCard != null && m_ChapterCard.IsShowing;

        void SetPaused(bool paused)
        {
            m_Decks.SetPaused(paused);
            ChamberEngine.TogglePause(m_MotifSource, paused);
            ChamberEngine.TogglePause(m_SteamAirSource, paused);
            ChamberEngine.TogglePause(m_SnowfallSource, paused);
            ChamberEngine.TogglePause(m_OnsenSource, paused);
            m_Engine.SetPaused(paused);
        }

        void UpdateStillness(float dt)
        {
            if (m_Player == null) return;
            Vector3 p = m_Player.transform.position;
            if ((p - m_LastPos).sqrMagnitude > 0.01f) m_StillSeconds = 0f;
            else m_StillSeconds += dt;
            m_LastPos = p;
        }

        void ResolveReferences(float dt, bool force = false)
        {
            if (!force)
            {
                m_FindCooldown -= dt;
                if (m_FindCooldown > 0f) return;
            }
            m_FindCooldown = 0.5f;

            if (m_Graph == null) m_Graph = FindAnyObjectByType<RoomGraphManager>();
            if (m_Puzzle == null) m_Puzzle = GetComponent<PuzzleDirector>() ?? FindAnyObjectByType<PuzzleDirector>();
            if (m_Player == null) m_Player = FindAnyObjectByType<PlayerMotor>();
            if (m_Acts == null) m_Acts = ActDirector.Active ?? FindAnyObjectByType<ActDirector>();
            if (m_ChapterCard == null) m_ChapterCard = FindAnyObjectByType<ChapterView>();

            if (m_Traversal == null)
            {
                m_Traversal = FindAnyObjectByType<DoorTraversalController>();
                if (m_Traversal != null) m_Traversal.Traversed += OnTraversed;
            }
            if (m_Snow == null)
            {
                m_Snow = SnowSystem.Find();
                if (m_Snow != null)
                {
                    m_Snow.BucketFull += OnBucketFull;
                    foreach (string id in m_Snow.BucketIds)
                    {
                        MovingPlatform p = m_Snow.PlatformOf(id);
                        if (p != null && !m_SnowPlatforms.Contains(p))
                        {
                            p.Arrived += OnSnowPlatformArrived;
                            m_SnowPlatforms.Add(p);
                        }
                    }
                }
            }
            if (m_Steam == null)
            {
                m_Steam = SteamSystem.Find();
                if (m_Steam != null) m_Steam.IceMelted += OnIceMelted;
            }
            if (m_Water == null) m_Water = WaterSystem.Find();
            if (m_Footprints == null)
            {
                m_Footprints = FootprintSystem.Find();
                if (m_Footprints != null) m_Footprints.PrintSunk += OnFootprintSunk;
            }
            if (m_Boxes.Count == 0 && MovableBody.All.Count > 0)
            {
                foreach (MovableBody b in MovableBody.All)
                    if (b != null)
                    {
                        b.SlideStarted += OnBoxSlideStarted;
                        m_Boxes.Add(b);
                    }
            }
        }
    }
}
