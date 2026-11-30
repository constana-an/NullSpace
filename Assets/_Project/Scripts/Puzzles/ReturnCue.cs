using System;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// The east wing's return cue (user 2026-11-29, study §7 plan A). Seen from E1's window north of its east door, the
    /// pavilion E3 shows its size against E2's; the one moment play reliably offers a different size there is on the way
    /// back from the wing, when E3 has been left at ×2, but the player walks west with their back to the window. So when
    /// the player comes back into E1 from E2 with the wing's lock latched and E3 <b>actually</b> at ×2 (read from the
    /// room, not from a route), the window glows softly and a quiet synthesised chime sounds from it: a reason to turn
    /// round. Presentation only: no camera control, no text, no puzzle state, no collider, nothing in JSON or compiled
    /// rooms (a runtime light + audio source under E1's shell). Once per run: a whole-level reset (or play from the
    /// start) arms it again; a zone reset or the return to the hall do not. A loaded checkpoint is a new scene: armed,
    /// and it still needs a real E2 → E1 crossing. Reduced motion: one slow swell instead of two pulses.
    /// </summary>
    public sealed class ReturnCue : MonoBehaviour
    {
        public sealed class Setup
        {
            public string WatchRoom, FromRoom, ScaledRoom, LatchId;
            public ScaleLevel Level;
            /// <summary>Room-local point just inside the window (×1 metres).</summary>
            public Vector3 Window;
            /// <summary>The window opening on the wall's centre plane: centre (room-local) and size (width along the wall, height).</summary>
            public Vector3 OpeningCentre;
            public Vector2 OpeningSize;
            /// <summary>Wall's inward normal (room-local).</summary>
            public Vector3 Inward;
        }

        /// <summary>
        /// Chapter 5: E1 is 20 × 7 × 9 m; its east wall (x = +10) has a window north of the door at offset z = +2.4,
        /// sill 1.4, 1.6 × 3 m: centre (10, 2.9, 2.4). The light sits 0.7 m inside it.
        /// </summary>
        public static readonly Setup Monument = new Setup
        {
            WatchRoom = "Room_E1", FromRoom = "Room_E2", ScaledRoom = "Room_E3", LatchId = "Plate_E5",
            Level = ScaleLevel.Double, Window = new Vector3(9.3f, 2.9f, 2.4f),
            OpeningCentre = new Vector3(10f, 2.9f, 2.4f), OpeningSize = new Vector2(1.6f, 3f), Inward = Vector3.left
        };

        public static Setup For(string levelId) => levelId == "Level_C5_Monument" ? Monument : null;

        public const float Seconds = 3.2f;
        /// <summary>
        /// The glow's reach (lead 2026-11-30): it must light only the window that sees E3, not the other east window
        /// 4.8 m along the wall or the north wall's window.
        /// </summary>
        public const float GlowRange = 2.2f;
        const float PeakIntensity = 6f, Rim = 0.12f;
        static readonly Color Warm = new Color(1f, 0.86f, 0.62f);
        /// <summary>The rim at rest (never shown) and lit: unlit, so it reads in E1's bright daylight too.</summary>
        static readonly Color RimDark = new Color(0.62f, 0.58f, 0.52f), RimLit = new Color(1.5f, 1.15f, 0.62f);

        public static event Action Cued;

        public int CueCount { get; private set; }
        public bool Spent { get; private set; }
        public bool Playing => m_Left > 0f;
        /// <summary>0..1 glow right now.</summary>
        public float Level { get; private set; }
        public Light Glow { get; private set; }
        public AudioSource Chime { get; private set; }
        /// <summary>The four strips round the window's inner edge, shown only during the cue.</summary>
        public MeshRenderer[] Frame { get; private set; }

        Setup m_Setup;
        RoomGraphManager m_Graph;
        PuzzleDirector m_Puzzle;
        RoomShell m_Scaled;
        string m_LastRoom;
        float m_Left;
        float m_ChimeFade;
        bool m_Reduced;
        AudioClip m_Clip;

        public static ReturnCue Attach(GameObject host, PuzzleDirector puzzle, RoomGraphManager graph)
        {
            Setup setup = graph != null && graph.Layout != null ? For(graph.Layout.levelId) : null;
            if (setup == null) return null;
            RoomShell watch = null, scaled = null;
            foreach (RoomShell r in graph.Rooms)
            {
                if (r == null) continue;
                if (r.RoomId == setup.WatchRoom) watch = r;
                if (r.RoomId == setup.ScaledRoom) scaled = r;
            }
            if (watch == null || scaled == null) return null;
            var cue = host.AddComponent<ReturnCue>();
            cue.Build(setup, puzzle, graph, watch, scaled);
            return cue;
        }

        void Build(Setup setup, PuzzleDirector puzzle, RoomGraphManager graph, RoomShell watch, RoomShell scaled)
        {
            m_Setup = setup;
            m_Puzzle = puzzle;
            m_Graph = graph;
            m_Scaled = scaled;
            var go = new GameObject("ReturnCue_Window");
            go.transform.SetParent(watch.transform, false);
            go.transform.localPosition = setup.Window;
            Glow = go.AddComponent<Light>();
            Glow.type = LightType.Point;
            Glow.color = Warm;
            Glow.range = GlowRange; // only this window's reveal and sill: E1's other windows stay as they are
            Glow.intensity = 0f;
            Glow.shadows = LightShadows.None;
            Glow.enabled = false;
            Frame = BuildFrame(watch, setup, graph.Layout.Room(setup.WatchRoom));
            Chime = go.AddComponent<AudioSource>();
            Chime.playOnAwake = false;
            Chime.loop = false;
            Chime.spatialBlend = 0.85f;
            Chime.rolloffMode = AudioRolloffMode.Linear;
            Chime.minDistance = 4f;
            Chime.maxDistance = 40f;
            AudioBus.Register(Chime, AudioBusId.Sfx, 0.55f);
            m_Clip = SynthChime(new System.Random(5301));
            if (puzzle != null)
            {
                puzzle.PuzzleReset += OnRunReset;
                puzzle.ZoneReset += OnJump;
                puzzle.ReturnedToExplore += OnJump;
            }
        }

        static MeshRenderer[] BuildFrame(RoomShell room, Setup setup, RoomLayout layout)
        {
            float wall = layout != null ? layout.wallThickness : 0.25f;
            Transform parent = room.transform.Find("Geometry") ?? room.transform;
            Vector3 face = setup.OpeningCentre + setup.Inward * (wall * 0.5f + MonumentGlyphs.Lift);
            Vector3 along = Vector3.Cross(Vector3.up, setup.Inward).normalized; // horizontal, in the wall
            float w = setup.OpeningSize.x, h = setup.OpeningSize.y;
            Material material = MonumentGlyphs.Unlit("MAT_ReturnCue_Rim", RimDark);
            var parts = new[]
            {
                (face + along * (w + Rim) * 0.5f, MonumentGlyphs.Bar(Rim, h + 2f * Rim)),
                (face - along * (w + Rim) * 0.5f, MonumentGlyphs.Bar(Rim, h + 2f * Rim)),
                (face + Vector3.up * (h + Rim) * 0.5f, MonumentGlyphs.Bar(w, Rim)),
                (face - Vector3.up * (h + Rim) * 0.5f, MonumentGlyphs.Bar(w, Rim)),
            };
            var frame = new MeshRenderer[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                Vector3 local = parent.InverseTransformPoint(room.transform.TransformPoint(parts[i].Item1));
                Vector3 normal = parent.InverseTransformDirection(room.transform.TransformDirection(setup.Inward));
                frame[i] = MonumentGlyphs.Place(parent, "ReturnCue_Rim_" + i, parts[i].Item2, material, local, normal,
                    parent.InverseTransformDirection(room.transform.up));
                frame[i].enabled = false;
            }
            return frame;
        }

        void SetFrame(float level)
        {
            if (Frame == null) return;
            foreach (MeshRenderer r in Frame) r.enabled = level > 0.01f;
            if (Frame.Length > 0) MonumentGlyphs.SetColor(Frame[0], Color.Lerp(RimDark, RimLit, level)); // one shared material
        }

        void OnDestroy()
        {
            if (m_Puzzle != null)
            {
                m_Puzzle.PuzzleReset -= OnRunReset;
                m_Puzzle.ZoneReset -= OnJump;
                m_Puzzle.ReturnedToExplore -= OnJump;
            }
            if (Chime != null) AudioBus.Unregister(Chime);
            if (m_Clip != null) Destroy(m_Clip);
            if (Frame != null && Frame.Length > 0 && Frame[0] != null) Destroy(Frame[0].sharedMaterial);
        }

        /// <summary>A new run: armed again.</summary>
        void OnRunReset()
        {
            Spent = false;
            OnJump(null);
        }

        /// <summary>The player was moved: forget where they came from, cut the cue short.</summary>
        void OnJump(string _)
        {
            m_LastRoom = null;
            Stop();
        }

        void Stop()
        {
            m_Left = 0f;
            Level = 0f;
            if (Glow != null) { Glow.intensity = 0f; Glow.enabled = false; }
            SetFrame(0f);
            if (Chime != null && Chime.isPlaying) m_ChimeFade = 0.2f;
        }

        /// <summary>True when the cue's conditions hold for a crossing <paramref name="from"/> → <paramref name="to"/>.</summary>
        public bool Wants(string from, string to) =>
            !Spent && from == m_Setup.FromRoom && to == m_Setup.WatchRoom
            && m_Graph != null && m_Graph.Latch != null && m_Graph.Latch.IsLatched(m_Setup.LatchId)
            && m_Scaled != null && !m_Scaled.IsBusy && m_Scaled.CurrentScale == m_Setup.Level;

        void Update()
        {
            if (m_ChimeFade > 0f && Chime != null)
            {
                m_ChimeFade = Mathf.Max(0f, m_ChimeFade - GameClock.UnscaledDeltaTime);
                AudioBus.Register(Chime, AudioBusId.Sfx, 0.55f * (m_ChimeFade / 0.2f));
                if (m_ChimeFade <= 0f) Chime.Stop();
            }
            string room = m_Graph != null && m_Graph.PlayerRoom != null ? m_Graph.PlayerRoom.RoomId : null;
            bool playing = m_Puzzle == null || (m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending);
            if (room != null && room != m_LastRoom)
            {
                if (playing && m_LastRoom != null && Wants(m_LastRoom, room)) Fire();
                m_LastRoom = room;
            }
            if (m_Left <= 0f) return;
            m_Left = Mathf.Max(0f, m_Left - Time.deltaTime);
            float x = 1f - m_Left / Seconds;
            Level = m_Reduced ? Mathf.Sin(x * Mathf.PI) : EclipseGlyphs.Pulse(x);
            Glow.intensity = PeakIntensity * Level;
            Glow.enabled = m_Left > 0f;
            SetFrame(m_Left > 0f ? Level : 0f);
        }

        void Fire()
        {
            Spent = true;
            CueCount++;
            m_Reduced = ComfortSettings.Rotation == RotationComfort.ReducedMotion;
            m_Left = Seconds;
            m_ChimeFade = 0f;
            Glow.enabled = true;
            AudioBus.Register(Chime, AudioBusId.Sfx, 0.55f);
            Chime.clip = m_Clip;
            Chime.Play();
            SoundPlayer.LogPlay(SoundId.MonumentStar, "synth", AudioBusId.Sfx);
            PlaytestLog.Emit($"{PlaytestLog.Prefix} return_cue level={(LevelInfo.Find() != null ? LevelInfo.Find().LevelId : "")} room={m_Setup.WatchRoom} scaled={m_Setup.ScaledRoom}:{m_Scaled.CurrentScale}");
            Cued?.Invoke();
        }

        /// <summary>Two soft bell tones a fifth apart (G4, D5), slow attack, long decay: quiet, not an alarm.</summary>
        static AudioClip SynthChime(System.Random random)
        {
            const int rate = 44100;
            float seconds = 3.4f;
            int count = Mathf.CeilToInt(seconds * rate);
            var data = new float[count];
            (float hz, float start)[] notes = { (392f, 0f), (587.33f, 0.45f) };
            float peak = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate, s = 0f;
                foreach ((float hz, float start) in notes)
                {
                    float u = t - start;
                    if (u < 0f) continue;
                    float env = Mathf.Clamp01(u / 0.04f) * Mathf.Exp(-u / 0.9f);
                    s += env * (Mathf.Sin(2f * Mathf.PI * hz * u) + 0.35f * Mathf.Sin(2f * Mathf.PI * hz * 2.76f * u) * Mathf.Exp(-u / 0.3f)
                                + 0.2f * Mathf.Sin(2f * Mathf.PI * hz * 5.4f * u) * Mathf.Exp(-u / 0.12f));
                }
                s += ((float)random.NextDouble() * 2f - 1f) * 0.002f * Mathf.Exp(-t / 0.05f);
                data[i] = s;
                peak = Mathf.Max(peak, Mathf.Abs(s));
            }
            float k = peak > 0f ? 0.6f / peak : 1f;
            for (int i = 0; i < count; i++) data[i] *= k;
            var clip = AudioClip.Create("ReturnCue_Chime", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cued = null;
    }
}
