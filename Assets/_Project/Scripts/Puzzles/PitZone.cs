using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §2.1.6 / §3.1.7 a pit (<c>pits</c>, world box): falling into it puts the player back where they last stood
    /// firmly — on a platform, away from the edge — instead of a Reset. "Firmly" means grounded with the feet and a ring
    /// of <see cref="EdgeMargin"/> around them off the chasm: over no chasm cell of the pit's shadow surfaces, or, for a
    /// pit without surfaces (anamorph bridges), outside the pit's footprint. Before the first such moment the pit's
    /// <c>returnTo</c> is used. Logs <c>[Playtest] shadow_fall</c> (or <c>pit_fall</c> without a surface).
    /// </summary>
    [DefaultExecutionOrder(40)]
    public class PitZone : MonoBehaviour
    {
        public const float EdgeMargin = 0.6f;

        [SerializeField] string pitId;
        [SerializeField] Vector3 center;
        [SerializeField] Vector3 size;
        [SerializeField] Vector3 returnTo;

        public string Id => pitId;
        public Bounds Box => new Bounds(center, size);
        public int FallCount { get; private set; }
        public Vector3 LastStableFeet => m_HasStable ? m_StableFeet : returnTo;

        readonly List<ShadowSurface> m_Surfaces = new List<ShadowSurface>();
        PlayerMotor m_Player;
        PuzzleDirector m_Puzzle;
        DoorTraversalController m_Traversal;
        bool m_HasStable;
        Vector3 m_StableFeet;
        Quaternion m_StableRotation = Quaternion.identity;
        string m_LevelId = "";

        public void Configure(string id, Vector3 boxCenter, Vector3 boxSize, Vector3 returnPoint)
        {
            pitId = id;
            center = boxCenter;
            size = boxSize;
            returnTo = returnPoint;
        }

        public void Bind(IEnumerable<ShadowSurface> surfaces, PlayerMotor player, string levelId)
        {
            m_Surfaces.Clear();
            if (surfaces != null) m_Surfaces.AddRange(surfaces);
            m_Player = player;
            m_LevelId = levelId ?? "";
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Traversal = FindAnyObjectByType<DoorTraversalController>();
            if (m_Puzzle != null) { m_Puzzle.PuzzleReset += Forget; m_Puzzle.ReturnedToExplore += OnReturned; }
        }

        void OnDestroy()
        {
            if (m_Puzzle != null) { m_Puzzle.PuzzleReset -= Forget; m_Puzzle.ReturnedToExplore -= OnReturned; }
        }

        void OnReturned(string _) => Forget(); // post-game: the last platform was in another wing

        /// <summary>Reset: the level start has no "last platform" yet.</summary>
        public void Forget() => m_HasStable = false;

        void Update()
        {
            if (m_Player == null || m_Player.InStasis) return;
            if (m_Puzzle != null && m_Puzzle.State != PuzzleState.Playing) return;
            if (m_Traversal != null && m_Traversal.IsTransitioning) return;
            Vector3 feet = m_Player.FeetPosition;
            if (Box.Contains(feet))
            {
                Fall(feet);
                return;
            }
            if (m_Player.IsGrounded && IsStable(feet))
            {
                m_HasStable = true;
                m_StableFeet = feet;
                m_StableRotation = m_Player.transform.rotation;
            }
        }

        /// <summary>Grounded spot that is safely off the chasm (see the class comment).</summary>
        public bool IsStable(Vector3 feet)
        {
            if (feet.y < center.y + size.y * 0.5f) return false;
            var ring = new[] { Vector3.zero, new Vector3(EdgeMargin, 0f, 0f), new Vector3(-EdgeMargin, 0f, 0f),
                new Vector3(0f, 0f, EdgeMargin), new Vector3(0f, 0f, -EdgeMargin) };
            if (m_Surfaces.Count > 0)
            {
                foreach (Vector3 o in ring)
                    foreach (ShadowSurface s in m_Surfaces)
                        if (s != null && s.Model != null && s.Model.IsOverChasm(feet + o)) return false;
                return true;
            }
            Bounds b = Box;
            foreach (Vector3 o in ring)
            {
                Vector3 p = feet + o;
                if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z) return false;
            }
            return true;
        }

        /// <summary>Two falls closer together than this (unscaled seconds) skip the remembered spot (Issue #79).</summary>
        public const float RefallSeconds = 0.5f;
        float m_LastFallAt = float.NegativeInfinity;

        /// <summary>
        /// Issue #79 (playtest 2026-12-02: ~300 falls in a row in H1): the remembered spot was firm under the shadows of
        /// the moment it was recorded; a mirror turn or the time of day can since have opened the chasm under it. Before
        /// putting the player back there, re-check it with today's shadows (and that it is not inside the pit box); if it
        /// fails, or the player fell again within <see cref="RefallSeconds"/>, forget it and use the authored
        /// <c>returnTo</c>.
        /// </summary>
        void ForgetUnsafeStable()
        {
            if (!m_HasStable) return;
            bool refall = Time.unscaledTime - m_LastFallAt < RefallSeconds;
            if (refall || Box.Contains(m_StableFeet) || !IsStable(m_StableFeet)) m_HasStable = false;
        }

        void Fall(Vector3 feet)
        {
            ForgetUnsafeStable();
            m_LastFallAt = Time.unscaledTime;
            FallCount++;
            string surface = m_Surfaces.Count > 0 && m_Surfaces[0] != null ? m_Surfaces[0].Id : null;
            string step = surface == null ? ""
                : $" surface={surface} yaw={m_Surfaces[0].Yaw.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}";
            PlaytestLog.Emit($"{PlaytestLog.Prefix} {(surface != null ? "shadow_fall" : "pit_fall")} level={m_LevelId} pit={pitId}{step} " +
                      $"at={MirrorController.Xz(feet)} back={MirrorController.Xz(LastStableFeet)}");
            Quaternion rotation = m_HasStable ? m_StableRotation : m_Player.transform.rotation;
            m_Player.Teleport(LastStableFeet, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            m_Player.ClearInput();
        }
    }
}
