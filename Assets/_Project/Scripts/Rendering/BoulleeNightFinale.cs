using System;
using NullSpace.Core;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 look pass r3 (N5, the night ending): when the night goal is reached on the star disc, the star map stops
    /// being a small glow and becomes the sphere hall's lamp, as in Boullée's drawing of the cenotaph by night (one light
    /// inside, where by day the wall is full of star holes). The light first finds the sarcophagus beside the disc, then
    /// its reach runs out over the stone until a whole arc of the sphere wall stands lit, a bright front leading it.
    /// It plays where the player solved it; the camera stays the player's (look up). It holds the completion
    /// (NullSpace.Puzzles.NightFinaleShow.Hold, same frame as PuzzleDirector.Completed) for <see cref="Seconds"/>, then
    /// releases it: the chapter outro and the results come after.
    /// Drives four global shader vectors read by SHD_Boullee_Compiled; presentation only, no collider.
    /// </summary>
    public sealed class BoulleeNightFinale : MonoBehaviour
    {
        public const string ObjectName = "BoulleeNightFinale";

        /// <summary>The light comes up (s).</summary>
        public const float RiseSeconds = 0.6f;
        /// <summary>Its reach gets to the sarcophagus (s).</summary>
        public const float NearSeconds = 1.4f;
        /// <summary>A breath on the sarcophagus before the reach runs on (s).</summary>
        public const float HoldSeconds = 0.4f;
        /// <summary>The reach runs out to the sphere wall (s).</summary>
        public const float WallSeconds = 2.4f;
        /// <summary>The light's reveal (s): sarcophagus, breath, the wall.</summary>
        public const float RevealSeconds = NearSeconds + HoldSeconds + WallSeconds;
        /// <summary>After the reveal, time for the player to look round on their own (s).</summary>
        public const float LookSeconds = 2.5f;
        /// <summary>The whole show (s); the completion waits for it (NightFinaleShow hold), then the light stays as it is.</summary>
        public const float Seconds = RevealSeconds + LookSeconds;

        /// <summary>c5-night-polish (user 2026-12-02: the night ending read as warm beige, not night): 0.9 → 0.75.</summary>
        public const float NearReach = 6.5f, Soft = 2.2f, FrontGain = 0.9f, Falloff = 0.008f, Intensity = 0.75f;

        /// <summary>The lit arc's top edge (sine of the elevation from the lamp): starts under the horizon, stops below the
        /// crown; its softness; the light left above it. c5-night-polish: the arc stops lower (0.38 → 0.2), so more of the
        /// sphere wall stays night-dark round its star lamps.</summary>
        public const float ArcFrom = -0.25f, ArcTo = 0.2f, ArcSoft = 0.22f, ArcAbove = 0.1f;

        public static readonly int LightId = Shader.PropertyToID("_BoulleeFinale");
        public static readonly int ColourId = Shader.PropertyToID("_BoulleeFinaleColour");
        public static readonly int ReachId = Shader.PropertyToID("_BoulleeFinaleReach");

        public static readonly int ArcId = Shader.PropertyToID("_BoulleeFinaleArc");

        /// <summary>c5-night-polish (user 2026-12-02: "the sphere wall's star lamps should show more"): the night look's star
        /// holes (SHD_Boullee_Compiled mode 1, <c>_Emissive</c>) come up to this many times their glow with the lamp.</summary>
        public const float StarHoleBoost = 2.5f;
        public const string EmissiveName = "_Emissive";
        static readonly int EmissiveId = Shader.PropertyToID(EmissiveName);

        /// <summary>
        /// c5-p0 P1-2: raised once per show when the light's reach arrives at the sarcophagus (<see cref="NearSeconds"/>),
        /// just before it runs out to the sphere wall: the music's full night cadence starts here.
        /// </summary>
        public static event Action<BoulleeNightFinale> ReachedSarcophagus;
        /// <summary>Shows that raised <see cref="ReachedSarcophagus"/> since the scene loaded (tests).</summary>
        public int CadenceCues { get; private set; }
        bool m_CadenceCued;

        /// <summary>Raised once when the show has played out (<see cref="Seconds"/> after the night goal).</summary>
        public static event Action<BoulleeNightFinale> Finished;

        [SerializeField] Vector3 lamp;
        [SerializeField] float wallReach = 30f;
        [SerializeField] Renderer[] starHoles = Array.Empty<Renderer>();
        MaterialPropertyBlock m_Block;
        /// <summary>The lamp's colour. c5-night-polish (user 2026-12-02): moon-cool, not the warm lamp (1, 0.82, 0.58) that
        /// turned the night ending into a beige day.</summary>
        [SerializeField] Color colour = new Color(0.62f, 0.74f, 1f, 1f);

        PuzzleDirector m_Puzzle;
        float m_Time = -1f;
        bool m_Finished;

        public static BoulleeNightFinale Active { get; private set; }
        public bool IsPlaying => m_Time >= 0f && m_Time < Seconds;
        /// <summary>The completion is waiting on this show (it holds NightFinaleShow).</summary>
        public bool Holding => m_Held;
        public bool HasPlayed => m_Time >= Seconds;
        public float Elapsed => m_Time;
        public Vector3 Lamp => lamp;

        public void Configure(Vector3 lampWorld, float reachToTheWall, Renderer[] starHoleRenderers = null)
        {
            lamp = lampWorld;
            wallReach = reachToTheWall;
            starHoles = starHoleRenderers ?? Array.Empty<Renderer>();
        }

        /// <summary>The light's reach (m from the lamp) <paramref name="t"/> s into the show.</summary>
        public static float ReachAt(float t, float wall)
        {
            if (t <= 0f) return 0f;
            if (t < NearSeconds) return NearReach * Smooth(t / NearSeconds);
            if (t < NearSeconds + HoldSeconds) return NearReach;
            float u = Mathf.Clamp01((t - NearSeconds - HoldSeconds) / WallSeconds);
            return Mathf.Lerp(NearReach, wall, Smooth(u));
        }

        /// <summary>The lit arc's top edge <paramref name="t"/> s into the show (climbs while the reach runs to the wall).</summary>
        public static float ArcAt(float t) =>
            Mathf.Lerp(ArcFrom, ArcTo, Smooth(Mathf.Clamp01((t - NearSeconds - HoldSeconds) / WallSeconds)));

        /// <summary>The light's strength (0..1) <paramref name="t"/> s into the show.</summary>
        public static float LevelAt(float t) => t <= 0f ? 0f : Smooth(Mathf.Clamp01(t / RiseSeconds));

        static float Smooth(float x) => x * x * (3f - 2f * x);

        /// <summary>The star holes' glow multiplier now (1 = their material's own).</summary>
        public float StarHoleGain { get; private set; } = 1f;

        void SetStarHoles(float gain)
        {
            if (starHoles == null || starHoles.Length == 0 || Mathf.Approximately(gain, StarHoleGain)) return;
            StarHoleGain = gain;
            if (m_Block == null) m_Block = new MaterialPropertyBlock();
            foreach (Renderer r in starHoles)
            {
                if (r == null || r.sharedMaterial == null) continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetFloat(EmissiveId, r.sharedMaterial.GetFloat(EmissiveId) * gain);
                r.SetPropertyBlock(m_Block);
            }
        }

        /// <summary>Starts the show now (the night goal; also a presentation probe).</summary>
        public void Play()
        {
            m_Time = 0f;
            m_Finished = false;
            m_CadenceCued = false;
            NightFinaleShow.Hold(this);
            m_Held = true;
            Apply();
        }

        bool m_Held;

        void ReleaseHold()
        {
            if (!m_Held) return;
            m_Held = false;
            NightFinaleShow.Release(this);
        }

        /// <summary>Back to the plain night (Reset Puzzle / leaving the level).</summary>
        public void Clear()
        {
            ReleaseHold();
            m_Time = -1f;
            m_Finished = false;
            m_CadenceCued = false;
            Apply();
        }

        void OnEnable()
        {
            Active = this;
            Apply();
        }

        void OnDisable()
        {
            if (Active == this) Active = null;
            ReleaseHold();
            Shader.SetGlobalVector(LightId, Vector4.zero);
            SetStarHoles(1f);
            Unhook();
        }

        void Unhook()
        {
            if (m_Puzzle == null) return;
            m_Puzzle.Completed -= OnCompleted;
            m_Puzzle.PuzzleReset -= Clear;
            m_Puzzle = null;
        }

        void OnCompleted(GoalZone goal)
        {
            if (m_Puzzle != null && m_Puzzle.NightEnding) Play();
        }

        void Update()
        {
            if (m_Puzzle == null)
            {
                m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
                if (m_Puzzle != null)
                {
                    m_Puzzle.Completed += OnCompleted;
                    m_Puzzle.PuzzleReset += Clear;
                }
            }
            if (m_Time < 0f) return;
            m_Time += GameClock.UnscaledDeltaTime;   // the completion may pause time; the show still plays (GameClock: = unscaled in the game, the fixed step in a fixed-step test run)
            Apply();
            if (!m_CadenceCued && m_Time >= NearSeconds)
            {
                m_CadenceCued = true;
                CadenceCues++;
                ReachedSarcophagus?.Invoke(this);
            }
            if (!m_Finished && m_Time >= Seconds)
            {
                m_Finished = true;
                ReleaseHold();
                Finished?.Invoke(this);
            }
        }

        void Apply()
        {
            if (m_Time < 0f)
            {
                Shader.SetGlobalVector(LightId, Vector4.zero);
                SetStarHoles(1f);
                return;
            }
            SetStarHoles(1f + (StarHoleBoost - 1f) * LevelAt(m_Time));
            Shader.SetGlobalVector(LightId, new Vector4(lamp.x, lamp.y, lamp.z, Intensity * LevelAt(m_Time)));
            Shader.SetGlobalVector(ColourId, new Vector4(colour.r, colour.g, colour.b, 1f));
            // the bright front fades out once the reach has arrived (the wall stays lit, the leading edge goes)
            float front = FrontGain * (1f - Smooth(Mathf.Clamp01((m_Time - RevealSeconds) / 0.8f)));
            Shader.SetGlobalVector(ReachId, new Vector4(ReachAt(m_Time, wallReach), Soft, front, Falloff));
            Shader.SetGlobalVector(ArcId, new Vector4(ArcAt(m_Time), ArcSoft, ArcAbove, 0f));
        }
    }
}
