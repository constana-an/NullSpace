using System;
using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    public enum TraversalState
    {
        Idle,
        /// <summary>GDD 7.10: fading out through a door; movement and spatial operations frozen.</summary>
        Transitioning
    }

    /// <summary>
    /// Door traversal for the player (GDD 7.9 / v1.1 §2): watches the player cross the plane of a connected, armed
    /// socket; then fades out (0.15 s, 0.08 s when gravity-compatible) with the player in Stasis, applies the
    /// <see cref="DoorTraversalSolver"/> mapping on the black frame (gravity, pose, pitch, velocity together), and fades
    /// back in. No portal rendering. The exit socket is disarmed until the player is 1 m away; a floor hatch exit
    /// stays solid meanwhile. If the target's exit box is blocked, the crossing is refused and the player put back.
    /// SYS-21: a gravity-compatible link between two sockets of the same room with the same world up (a self-loop, e.g.
    /// a floor hatch linked to the ceiling hatch above it) is applied in the same frame with no Stasis, no fade and no
    /// Transitioning state, so an endless fall through it is continuous. Such links trigger on the eye point instead of
    /// the capsule centre, so the camera is inside the room on both sides of the jump.
    /// </summary>
    [DefaultExecutionOrder(50)] // after the motor has moved (0), before the view layer (100)
    public class DoorTraversalController : MonoBehaviour
    {
        const float ExitBoxShrink = 0.05f;
        const float TriggerRoomMargin = 0.6f;

        [SerializeField] RoomGraphManager graph;
        [SerializeField] PlayerMotor player;
        [SerializeField] PlayerCamera playerCamera;
        [SerializeField] PlayerGravity playerGravity;
        [SerializeField] RoomRotationController rotation;
        [SerializeField] SpatialFeedbackAudio feedbackAudio;
        [Tooltip("v1.1 §2.4 step 4.")]
        [SerializeField, Min(0.01f)] float fadeDuration = 0.15f;
        [SerializeField, Min(0.01f)] float compatibleFadeDuration = 0.08f;

        public RoomGraphManager Graph { get => graph; set => graph = value; }
        public SpatialFeedbackAudio FeedbackAudio { get => feedbackAudio; set => feedbackAudio = value; }

        public TraversalState State { get; private set; }
        public bool IsTransitioning => State == TraversalState.Transitioning;
        /// <summary>0 = clear, 1 = black. The HUD draws it.</summary>
        public float FadeAlpha { get; private set; }
        public int TraversalCount { get; private set; }
        public TraversalResult LastResult { get; private set; }
        /// <summary>SYS-21: the last traversal was a same-frame self-loop jump (no Transitioning, Stasis or fade).</summary>
        public bool LastTraversalSeamless { get; private set; }
        /// <summary>SYS-21: number of seamless traversals (also counted in <see cref="TraversalCount"/>).</summary>
        public int SeamlessCount { get; private set; }
        public DoorArming Arming { get; } = new DoorArming();

        /// <summary>(source socket, target socket, result) after the mapping is applied.</summary>
        public event Action<string, string, TraversalResult> Traversed;
        /// <summary>Raised with the target socket when its exit box is blocked.</summary>
        public event Action<string> Blocked;
        /// <summary>
        /// Ch2 §3: the player walked up to a connected, powered door whose pass rule stops players (an ObjectOnly end):
        /// (socket, why). Raised once per approach; again only after the player has been 1 m clear of the opening.
        /// </summary>
        public event Action<string, PassBlock> PassRefused;
        /// <summary>
        /// Ch2 auto-nudge: (target socket, bodies) when objects in the player's exit box were moved clear so the player
        /// could come through. Raised from the traversal's Begin (before the fade).
        /// </summary>
        public event Action<string, IReadOnlyList<MovableBody>> BodiesNudged;
        /// <summary>Ch2 auto-nudge: the bodies moved by the last nudge (empty if none yet).</summary>
        public IReadOnlyList<MovableBody> LastNudged => m_LastNudged;
        /// <summary>Ch2 §3: the socket of the last <see cref="PassRefused"/> (null if none yet).</summary>
        public string LastPassRefused { get; private set; }

        static readonly Collider[] s_Overlaps = new Collider[16];
        readonly List<string> m_WasDisarmed = new List<string>();
        readonly HashSet<string> m_Refused = new HashSet<string>();
        readonly List<MovableBody> m_Nudge = new List<MovableBody>();
        readonly List<Vector3> m_NudgeFrom = new List<Vector3>();
        readonly List<MovableBody> m_LastNudged = new List<MovableBody>();
        readonly List<string> m_RefusedScratch = new List<string>();
        Vector3 m_Last;
        bool m_HasLast;
        float m_Elapsed, m_Duration;
        bool m_Applied;
        string m_Source, m_Target;
        TraversalResult m_Pending;

        void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();
            if (playerCamera == null) playerCamera = player.GetComponentInChildren<PlayerCamera>();
            if (playerGravity == null) playerGravity = player.GetComponent<PlayerGravity>();
            if (rotation == null) rotation = FindAnyObjectByType<RoomRotationController>();
        }

        void OnDisable()
        {
            // Never leave the player frozen behind a black screen.
            if (State == TraversalState.Transitioning && !m_Applied) Apply();
            State = TraversalState.Idle;
            FadeAlpha = 0f;
        }

        /// <summary>
        /// Reset Puzzle: forget arming and the last position (the player is about to be teleported). A transition
        /// in progress is finished first so the player is never left in Stasis.
        /// </summary>
        public void ResetState()
        {
            if (State == TraversalState.Transitioning && !m_Applied) Apply();
            State = TraversalState.Idle;
            FadeAlpha = 0f;
            m_Duration = 0f;
            LastTraversalSeamless = false;
            Arming.Clear();
            m_Refused.Clear();
            m_HasLast = false;
        }

        void Update()
        {
            if (player == null || graph == null || graph.Graph == null) return;

            if (m_Duration > 0f && (State == TraversalState.Transitioning || FadeAlpha > 0f))
            {
                AdvanceFade();
                if (State == TraversalState.Transitioning) return;
            }

            Vector3 now = player.transform.position;
            UpdateArming(now);
            bool rotating = rotation != null && rotation.Mode == RotateMode.Rotating;
            // Segment test (previous → now) on the trigger plane: a body at 20 m/s (0.33 m per 60 fps frame, more on a
            // hitch) cannot skip it.
            if (m_HasLast && !player.InStasis && !rotating) TryTrigger(m_Last, now);
            if (!player.InStasis && State == TraversalState.Idle) CheckPassRefusals(player.transform.position);
            m_Last = player.transform.position;
            m_HasLast = true;
        }

        void TryTrigger(Vector3 previous, Vector3 now)
        {
            // The trigger plane is the wall's centre line, half a wall outside the interior: look rooms up with a margin.
            // Physically adjacent rooms can both match, so check every candidate.
            float radius = player.Tuning.radius;
            Vector3 eye = EyeOffset;
            foreach (RoomShell room in graph.Rooms)
            {
                if (room == null) continue;
                bool byBody = room.Contains(previous, TriggerRoomMargin) || room.Contains(now, TriggerRoomMargin);
                // SYS-21 links trigger on the eye, which can still be in the room after the body has left it.
                bool byEye = !byBody && (room.Contains(previous + eye, TriggerRoomMargin) || room.Contains(now + eye, TriggerRoomMargin));
                if (!byBody && !byEye) continue;
                if (TryTriggerRoom(room, previous, now, eye, radius, seamlessOnly: byEye)) return;
            }
        }

        /// <summary>Capsule centre → eye, along the body up (constant per tuning, so the trigger point never jitters
        /// with the view bob).</summary>
        Vector3 EyeOffset => player.Up * Mathf.Max(0f, player.Tuning.eyeHeight - player.Tuning.height * 0.5f);

        bool TryTriggerRoom(RoomShell room, Vector3 previous, Vector3 now, Vector3 eye, float radius, bool seamlessOnly)
        {
            foreach (DoorOpening door in room.Doors)
            {
                if (graph.Graph.IsPhysical(door.socketId)) continue;
                string partner = graph.Graph.PartnerOf(door.socketId);
                // SYS-14: a connected but unpowered socket is a solid offline film, never a doorway.
                if (partner == null || !graph.Graph.IsTraversable(door.socketId) || !Arming.IsArmed(door.socketId)) continue;
                // Ch2 §3: an ObjectOnly end is solid to the player (its film has a collider); never map through it.
                if (graph.PlayerPassBlock(door.socketId) != PassBlock.None) continue;
                DoorFrame frame = room.GetDoorFrame(door.socketId);
                bool seamless = graph.IsSeamlessLink(door.socketId, partner);
                if (seamlessOnly && !seamless) continue;
                // SYS-21: the jump is a pure rigid map inside one room, so any body point may trigger it. The eye is
                // used: when the centre crosses a floor hatch the eye is still in the room, but mapped to the ceiling
                // hatch it would be above the roof for a few frames. Triggering on the eye keeps the camera inside the
                // room on both sides (it lands just under the target plane, moving away from it).
                Vector3 a = seamless ? previous + eye : previous, b = seamless ? now + eye : now;
                if (!DoorTraversalSolver.HasCrossed(frame, a, b, player.Velocity, radius)) continue;
                Begin(door.socketId, partner, frame, previous, now, seamless);
                return true;
            }
            return false;
        }

        void Begin(string sourceId, string targetId, DoorFrame source, Vector3 previous, Vector3 now, bool seamless)
        {
            RoomShell targetRoom = graph.RoomOf(targetId);
            DoorFrame target = targetRoom.GetDoorFrame(targetId);
            PlayerTuning tuning = player.Tuning;
            var body = new TraversalBody
            {
                Position = now,
                Up = player.Up,
                Forward = player.transform.forward,
                PitchDegrees = playerCamera.Pitch,
                Velocity = player.Velocity,
                Radius = tuning.radius,
                Height = tuning.height,
            };

            TraversalRejection rejection = DoorTraversalSolver.TrySolve(source, target, body,
                (c, h, r) => IsExitBlocked(targetRoom, targetId, c, h, r), out TraversalResult result);
            if (rejection == TraversalRejection.ExitBlocked)
            {
                player.Place(previous, player.transform.rotation, Vector3.zero);
                m_Last = previous;
                if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Reject);
                Blocked?.Invoke(targetId);
                return;
            }

            m_Source = sourceId;
            m_Target = targetId;
            m_Pending = result;
            if (seamless && result.Compatible)
            {
                ApplySeamless();
                return;
            }
            m_Applied = false;
            m_Elapsed = 0f;
            m_Duration = result.Compatible ? compatibleFadeDuration : fadeDuration;
            player.EnterStasis();
            State = TraversalState.Transitioning;
            if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Traverse);
        }

        void AdvanceFade()
        {
            m_Elapsed += Time.deltaTime;
            if (!m_Applied)
            {
                FadeAlpha = Mathf.Clamp01(m_Elapsed / m_Duration);
                if (m_Elapsed >= m_Duration) Apply();
                return;
            }
            FadeAlpha = 1f - Mathf.Clamp01((m_Elapsed - m_Duration) / m_Duration);
        }

        /// <summary>On the black frame: gravity, pose, view and velocity as one update (GDD 7.8 / 7.9).</summary>
        void Apply()
        {
            TraversalResult r = m_Pending;
            playerGravity.SetDown(-r.Up);
            player.ExitStasis();
            player.Place(r.Position, Quaternion.LookRotation(r.Forward, r.Up), r.Velocity);
            playerCamera.SetPitch(r.PitchDegrees);
            LastTraversalSeamless = false;
            Finish(r);
            State = TraversalState.Idle; // fade-in is cosmetic: control returns now
            Traversed?.Invoke(m_Source, m_Target, r);
        }

        /// <summary>
        /// SYS-21: the self-loop jump, applied now (same frame, before the view layer and rendering). Gravity is
        /// unchanged (same room); position, heading, pitch and velocity go through the rigid map, so the fall continues
        /// at full speed. No Stasis, no fade, no Transitioning: CONNECT and every other mode carry on untouched.
        /// </summary>
        void ApplySeamless()
        {
            TraversalResult r = m_Pending;
            if (Vector3.Dot(playerGravity.Down, -r.Up) < 0.999f) playerGravity.SetDown(-r.Up);
            player.Place(r.Position, Quaternion.LookRotation(r.Forward, r.Up), r.Velocity);
            playerCamera.SetPitch(r.PitchDegrees);
            LastTraversalSeamless = true;
            SeamlessCount++;
            Finish(r);
            Traversed?.Invoke(m_Source, m_Target, r);
        }

        /// <summary>Shared by both paths: exit disarm (§2.3), floor-exit forced solid, discovery, stats.</summary>
        void Finish(TraversalResult r)
        {
            Arming.Disarm(m_Target);
            if (r.ExitCategory == DoorCategory.Floor) graph.SetForcedSolid(m_Target, true);
            RoomShell targetRoom = graph.RoomOf(m_Target);
            if (targetRoom != null) graph.Graph.DiscoverRoom(targetRoom.RoomId);

            m_Applied = true;
            m_Last = r.Position;
            LastResult = r;
            TraversalCount++;
        }

        /// <summary>
        /// SYS-23: forget the "just came out of it" state of <paramref name="socketIds"/> (called by
        /// <see cref="RoomGraphManager.TryConnect"/> for every socket a connect touched).
        /// </summary>
        public void Rearm(ICollection<string> socketIds)
        {
            if (socketIds == null || socketIds.Count == 0 || Arming.Disarmed.Count == 0) return;
            Arming.Update(id => socketIds.Contains(id) ? float.PositiveInfinity : 0f);
        }

        void UpdateArming(Vector3 position)
        {
            if (Arming.Disarmed.Count == 0) return;
            m_WasDisarmed.Clear();
            m_WasDisarmed.AddRange(Arming.Disarmed);
            // Distance from the opening to the body (not its centre): standing on a hatch puts the centre ~0.9 m above
            // it and the hatch is 2.2 m wide, so "1 m from the socket centre" would re-open it under your feet.
            Vector3 up = player.Up;
            float half = Mathf.Max(0f, player.Tuning.height * 0.5f - player.Tuning.radius);
            Vector3 top = position + up * half, bottom = position - up * half;
            Arming.Update(id => DoorTraversalSolver.DistanceToOpening(graph.FrameOf(id), bottom, top));
            foreach (string id in m_WasDisarmed)
                if (Arming.IsArmed(id)) graph.SetForcedSolid(id, false);
        }

        /// <summary>
        /// Ch2 §3: the player is at a door that refuses players (body within 0.15 m of the wall's inner face along the
        /// door normal, inside the opening rectangle) → <see cref="PassRefused"/> once; re-armed 1 m away.
        /// </summary>
        void CheckPassRefusals(Vector3 position)
        {
            const float Reach = 0.15f, Clear = 1f;
            PlayerTuning tuning = player.Tuning;
            if (m_Refused.Count > 0)
            {
                m_RefusedScratch.Clear();
                foreach (string id in m_Refused)
                    if (graph.RoomOf(id) == null || DistanceToFilm(graph.FrameOf(id), position, tuning) > Clear)
                        m_RefusedScratch.Add(id);
                foreach (string id in m_RefusedScratch) m_Refused.Remove(id);
            }
            RoomShell room = graph.PlayerRoom != null ? graph.PlayerRoom : graph.FindRoomContaining(position, TriggerRoomMargin);
            if (room == null) return;
            foreach (DoorOpening door in room.Doors)
            {
                if (m_Refused.Contains(door.socketId) || !graph.Graph.IsTraversable(door.socketId)) continue;
                PassBlock why = graph.PlayerPassBlock(door.socketId);
                if (why == PassBlock.None) continue;
                if (DistanceToFilm(room.GetDoorFrame(door.socketId), position, tuning) > Reach) continue;
                m_Refused.Add(door.socketId);
                LastPassRefused = door.socketId;
                PassRefused?.Invoke(door.socketId, why);
            }
        }

        /// <summary>Gap between the player's body and the inner face of the door's wall / slab (0 when at or past it);
        /// infinity outside the opening rectangle.</summary>
        float DistanceToFilm(in DoorFrame frame, Vector3 position, PlayerTuning tuning)
        {
            Vector3 d = position - frame.Center;
            if (Mathf.Abs(Vector3.Dot(d, frame.Right)) > frame.Width * 0.5f
                || Mathf.Abs(Vector3.Dot(d, frame.Up)) > frame.Height * 0.5f)
                return float.PositiveInfinity;
            float along = Mathf.Abs(Vector3.Dot(player.Up, frame.Normal));
            float extent = along * tuning.height * 0.5f + (1f - along) * tuning.radius;
            float gap = -Vector3.Dot(d, frame.Normal) - frame.Thickness * 0.5f - extent; // from the inner face
            return Mathf.Max(0f, gap);
        }

        /// <summary>
        /// Exit box test for the player. Room geometry and fixtures always block. A movable object blocks too, except in
        /// a level with <c>objectTraversal</c> (Ch2 auto-nudge): then every object in the exit box is moved clear
        /// (<see cref="MovableBody.TryPlanNudge"/>, all or nothing) and the player is admitted; if one cannot be moved,
        /// the exit is blocked as before and nothing moves.
        /// </summary>
        bool IsExitBlocked(RoomShell room, string targetId, Vector3 center, Vector3 halfExtents, Quaternion rotation)
        {
            // Shrunk so a box resting against the floor or the wall's inner face is not "blocked" by them.
            Vector3 half = Vector3.Max(halfExtents - Vector3.one * ExitBoxShrink, Vector3.one * 0.01f);
            int count = Physics.OverlapBoxNonAlloc(center, half, s_Overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
            bool nudge = graph.ObjectTraversalEnabled;
            m_Nudge.Clear();
            for (int i = 0; i < count; i++)
            {
                // SYS-15: a movable object sitting in the exit volume blocks the doorway just like room geometry.
                MovableBody body = s_Overlaps[i].GetComponent<MovableBody>();
                if (body != null)
                {
                    if (!nudge) return true;
                    if (!m_Nudge.Contains(body)) m_Nudge.Add(body);
                    continue;
                }
                if (room.OwnsCollider(s_Overlaps[i])) return true;
            }
            if (m_Nudge.Count == 0) return false;

            DoorFrame door = room.GetDoorFrame(targetId);
            m_NudgeFrom.Clear();
            foreach (MovableBody body in m_Nudge)
            {
                // Planned one at a time against the boxes already moved, so two boxes never pick the same spot.
                if (!body.TryPlanNudge(door, center, halfExtents, rotation, out Vector3 target))
                {
                    for (int i = m_NudgeFrom.Count - 1; i >= 0; i--) m_Nudge[i].UndoNudge(m_NudgeFrom[i]);
                    return true;
                }
                m_NudgeFrom.Add(body.transform.position);
                body.ApplyNudge(target);
            }
            m_LastNudged.Clear();
            m_LastNudged.AddRange(m_Nudge);
            BodiesNudged?.Invoke(targetId, m_LastNudged);
            return false;
        }
    }
}
