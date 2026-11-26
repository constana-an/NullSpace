using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    public enum TraversalState
    {
        Idle,
        /// <summary>GDD 7.10: an incompatible (re-orienting) crossing in progress; movement and spatial operations
        /// frozen. Compatible crossings never enter it (step 1: they are applied in the frame they happen).</summary>
        Transitioning
    }

    /// <summary>
    /// Door traversal for the player (GDD 7.9 / v1.1 §2): watches the player cross the plane of a connected, armed
    /// socket and applies the <see cref="DoorTraversalSolver"/> mapping (gravity, pose, pitch, velocity together). No
    /// portal rendering. A hatch exit socket is disarmed until the player is 1 m away (a floor hatch exit stays solid
    /// meanwhile); a wall exit stays armed, so turning straight round walks back through it (see <c>Finish</c>). If the
    /// target's exit box is blocked, the crossing is refused and the player put back.
    /// <para>Seamless (step 1, generalising SYS-21): a gravity-compatible crossing (the rigid door-to-door map already
    /// keeps the player's up) is applied in the same frame, before the view layer and rendering: no Stasis, no
    /// Transitioning state, no veil; velocity, heading, pitch and input carry straight through, and every mode (CONNECT
    /// included) carries on. It triggers on the eye: for a wall door the eye and the capsule centre are at the same
    /// depth, but through a hatch the eye trails the centre by ~0.75 m, and mapped from the centre it would sit above the
    /// target ceiling for a few frames. Triggering on the eye keeps the camera inside a room on both sides of the jump
    /// (it lands on the target's centre plane, moving away from it). The opening test still uses the capsule centre, so a
    /// jump through a wall door is not refused because the eye is high in the opening.</para>
    /// <para>Incompatible crossings (gravity / up change) keep a short Transitioning with the player in Stasis, hidden by
    /// a veil in the open membrane's colour (<see cref="VeilAlpha"/>: 0.15 s in, swap at full cover, 0.15 s out) — it
    /// reads as passing through the film rather than a black blink. <see cref="FadeAlpha"/> (the HUD's black) stays 0.</para>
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
        [Tooltip("v1.1 §2.4 step 4: veil in / out for an incompatible crossing.")]
        [SerializeField, Min(0.01f)] float fadeDuration = 0.15f;

        public RoomGraphManager Graph { get => graph; set => graph = value; }
        public SpatialFeedbackAudio FeedbackAudio { get => feedbackAudio; set => feedbackAudio = value; }

        public TraversalState State { get; private set; }
        public bool IsTransitioning => State == TraversalState.Transitioning;
        /// <summary>0 = clear, 1 = black. The HUD draws it. Door crossings no longer go black (step 1): always 0, kept for
        /// the HUD and existing readers.</summary>
        public float FadeAlpha { get; private set; }
        /// <summary>Incompatible crossing cover in the open membrane's colour: 0 = clear, 1 = full (the swap frame).</summary>
        public float VeilAlpha { get; private set; }
        public int TraversalCount { get; private set; }
        public TraversalResult LastResult { get; private set; }
        /// <summary>The last traversal was applied in the same frame (gravity-compatible: no Transitioning, Stasis, fade
        /// or veil). Includes SYS-21 self-loops.</summary>
        public bool LastTraversalSeamless { get; private set; }
        /// <summary>SYS-21: number of seamless self-loop jumps (both ends in one room; also counted in
        /// <see cref="TraversalCount"/>). Kept to its original meaning: robots read it as "the endless fall looped".</summary>
        public int SeamlessCount { get; private set; }
        /// <summary>Step 1: number of seamless (same-frame) traversals of any kind, self-loops included.</summary>
        public int SeamlessPassCount { get; private set; }
        public DoorArming Arming { get; } = new DoorArming();

        /// <summary>(source socket, target socket, result) after the mapping is applied.</summary>
        public event Action<string, string, TraversalResult> Traversed;
        /// <summary>
        /// The player has just been placed in the target room (both paths, on the frame of the crossing, before
        /// <see cref="Traversed"/>): (arrival room id, arrival = exit socket id). Ch5 night §1.2: the only time switch.
        /// </summary>
        public event Action<string, string> Arriving;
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
        TraversalVeil m_Veil;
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
            // Never leave the player frozen behind a veil. On a scene unload the player may already be destroyed (the
            // unload order is arbitrary): then there is nobody to release.
            if (State == TraversalState.Transitioning && !m_Applied && player != null && playerGravity != null && playerCamera != null
                && graph != null)
                Apply();
            State = TraversalState.Idle;
            FadeAlpha = 0f;
            SetVeil(0f);
        }

        void OnDestroy()
        {
            if (m_Veil != null) m_Veil.Dispose();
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
            SetVeil(0f);
            m_Duration = 0f;
            LastTraversalSeamless = false;
            Arming.Clear();
            m_Refused.Clear();
            m_HasLast = false;
        }

        void Update()
        {
            if (player == null || graph == null || graph.Graph == null) return;

            if (m_Duration > 0f && (State == TraversalState.Transitioning || VeilAlpha > 0f))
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
            m_LastVelocity = player.Velocity;
            m_HasLast = true;
        }

        /// <summary>The body's velocity at the end of the previous frame (= at the start of this frame's step).</summary>
        Vector3 m_LastVelocity;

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
                // Seamless crossings trigger on the eye, which can still be in the room after the body has left it.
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
                if (partner == null || !graph.IsTraversable(door.socketId) || !Arming.IsArmed(door.socketId)) continue;
                // Ch2 §3: an ObjectOnly end is solid to the player (its film has a collider); never map through it.
                if (graph.PlayerPassBlock(door.socketId) != PassBlock.None) continue;
                RoomShell partnerRoom = graph.RoomOf(partner);
                if (partnerRoom == null) continue;
                DoorFrame frame = room.GetDoorFrame(door.socketId);
                bool seamless = DoorTraversalSolver.IsCompatible(frame, partnerRoom.GetDoorFrame(partner));
                if (seamlessOnly && !seamless) continue;
                // Seamless: the map is rigid for every body point, so the eye may trigger it (see the class remarks);
                // the opening test stays on the capsule centre (offset −eye from the trigger point).
                // Issues #39: through a hatch (door normal along the body's up) the body drops with its rounded end
                // first and keeps any run-in speed, so its axis can legitimately be beyond W/2 − radius when the trigger
                // point crosses the slab plane (the hemisphere slides under the far edge). Only the axis has to be
                // inside the clear opening there: a body whose axis is outside it cannot have passed the solid slab.
                // Wall doors keep the radius margin (their jambs hold the centre inside it anyway).
                float openingRadius = DoorTraversalSolver.IsHatchFor(frame, player.Up) ? 0f : radius;
                // The body can be stopped in the very step that carries it over the plane (another room's shell 0.25 m
                // behind the wall leaves the capsule 1.5 cm past it: Level_C4_School, G2 → the lecture cube). Its
                // velocity is then already zero along the normal: the velocity it began the step with counts. (Not the
                // displacement alone: a teleport from rest across a door plane is not a crossing.)
                Vector3 outward = player.Velocity;
                if (Vector3.Dot(outward, frame.Normal) <= 0f && Vector3.Dot(m_LastVelocity, frame.Normal) > 0f) outward = m_LastVelocity;
                bool crossed = seamless
                    ? DoorTraversalSolver.HasCrossed(frame, previous + eye, now + eye, outward, openingRadius, -eye)
                    : DoorTraversalSolver.HasCrossed(frame, previous, now, outward, openingRadius);
                if (!crossed) continue;
                Begin(door.socketId, partner, frame, previous, now);
                return true;
            }
            return false;
        }

        void Begin(string sourceId, string targetId, DoorFrame source, Vector3 previous, Vector3 now)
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
            if (result.Compatible)
            {
                ApplySeamless();
                return;
            }
            m_Applied = false;
            m_Elapsed = 0f;
            m_Duration = fadeDuration;
            // Freeze on the door plane, not up to a frame's travel past it: the camera stays in the doorway, in front of
            // the film (drawn on the wall's outer face), instead of out in the gap between rooms under the veil.
            float before = Vector3.Dot(previous - source.Center, source.Normal), after = Vector3.Dot(now - source.Center, source.Normal);
            if (before < 0f && after > 0f)
                player.Place(Vector3.Lerp(previous, now, before / (before - after)), player.transform.rotation, player.Velocity);
            player.EnterStasis();
            State = TraversalState.Transitioning;
            if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Traverse);
        }

        void AdvanceFade()
        {
            m_Elapsed += Time.deltaTime;
            if (!m_Applied)
            {
                SetVeil(TraversalVeil.CoverIn(m_Elapsed / m_Duration));
                if (m_Elapsed >= m_Duration) Apply();
                return;
            }
            SetVeil(TraversalVeil.CoverOut((m_Elapsed - m_Duration) / m_Duration));
        }

        void SetVeil(float alpha)
        {
            VeilAlpha = alpha;
            if (alpha <= 0f && m_Veil == null) return;
            if (m_Veil == null)
            {
                Camera cam = playerCamera != null ? playerCamera.GetComponent<Camera>() : null;
                if (cam == null) return;
                m_Veil = new TraversalVeil(cam, graph != null ? graph.MembraneOpen : null);
            }
            m_Veil.Set(alpha);
        }

        /// <summary>On the fully veiled frame: gravity, pose, view and velocity as one update (GDD 7.8 / 7.9).</summary>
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
        /// A compatible crossing (SYS-21 self-loops included), applied now: same frame, before the view layer and
        /// rendering. Gravity only changes if the player's own was off the source cell's; position, heading, pitch and
        /// velocity go through the rigid map, so a walk keeps its stride and a fall keeps its speed. No Stasis, no
        /// veil, no Transitioning: input, CONNECT and every other mode carry on untouched. One soft cue (the bank's
        /// traverse pass) replaces the three-phase transition sound — not for self-loops, which repeat every second
        /// in an endless fall.
        /// </summary>
        void ApplySeamless()
        {
            TraversalResult r = m_Pending;
            bool selfLoop = graph.RoomOf(m_Source) == graph.RoomOf(m_Target);
            if (Vector3.Dot(playerGravity.Down, -r.Up) < 0.999f) playerGravity.SetDown(-r.Up);
            player.Place(r.Position, Quaternion.LookRotation(r.Forward, r.Up), r.Velocity);
            playerCamera.SetPitch(r.PitchDegrees);
            LastTraversalSeamless = true;
            SeamlessPassCount++;
            if (selfLoop) SeamlessCount++;
            Finish(r);
            if (!selfLoop && feedbackAudio != null) feedbackAudio.PlaySeamlessPass();
            Traversed?.Invoke(m_Source, m_Target, r);
        }

        /// <summary>Shared by both paths: exit disarm (§2.3, hatches only), floor-exit forced solid, discovery, stats.</summary>
        void Finish(TraversalResult r)
        {
            // §2.3 re-arm, wall exits excepted: a wall exit's film has no collider, so a disarmed one let a player who
            // turned straight round walk out through the opening into the gap between rooms and fall out of the world.
            // A wall exit can stay armed: the body arrives on the room side of the plane (seamless: the trigger point is
            // mapped onto the plane, at or behind it; veiled: radius + 0.15 m inside) moving inward, and the trigger
            // needs a crossing of the plane while moving outward, so only actually walking back takes it back — no
            // ping-pong. Hatch exits keep the 1 m rule: a floor exit stands the player on its film (forced solid until
            // re-armed), a ceiling exit drops them away from it.
            if (r.ExitCategory != DoorCategory.Wall) Arming.Disarm(m_Target);
            if (r.ExitCategory == DoorCategory.Floor) graph.SetForcedSolid(m_Target, true);
            RoomShell targetRoom = graph.RoomOf(m_Target);
            if (targetRoom != null) graph.Graph.DiscoverRoom(targetRoom.RoomId);
            if (targetRoom != null) Arriving?.Invoke(targetRoom.RoomId, m_Target);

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
                if (m_Refused.Contains(door.socketId) || !graph.IsTraversable(door.socketId)) continue;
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

        /// <summary>The last blocked exit was blocked by a movable box (not by walls / fixtures): the HUD names it.</summary>
        public bool LastBlockedByBox { get; private set; }

        /// <summary>
        /// Exit box test for the player. Room geometry and fixtures always block. A movable object blocks too, except in
        /// a level with <c>objectTraversal</c> (Ch2 auto-nudge): then every object in the exit box is moved clear
        /// (<see cref="MovableBody.TryPlanNudge"/>, all or nothing) and the player is admitted; if one cannot be moved,
        /// the exit is blocked as before and nothing moves.
        /// </summary>
        bool IsExitBlocked(RoomShell room, string targetId, Vector3 center, Vector3 halfExtents, Quaternion rotation)
        {
            LastBlockedByBox = false;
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
                    if (!nudge) return LastBlockedByBox = true;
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
                    return LastBlockedByBox = true;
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

    /// <summary>
    /// Step 1: the cover of an incompatible crossing — a camera-facing quad just past the near plane in the open
    /// membrane's colour, closing from the screen edges in (a soft iris, no camera motion, so it also suits reduced
    /// motion). Shader <c>Resources/SHD_TraversalVeil</c> (Resources so builds include it without a scene reference).
    /// Created on first use, hidden at 0.
    /// </summary>
    sealed class TraversalVeil
    {
        public const string ShaderResource = "SHD_TraversalVeil";
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Cover = Shader.PropertyToID("_Cover");

        readonly Camera m_Camera;
        readonly GameObject m_Go;
        readonly Material m_Material;
        readonly MeshRenderer m_Renderer;

        /// <summary>Ease in (accelerating): the edges close first, the centre last.</summary>
        public static float CoverIn(float t) { t = Mathf.Clamp01(t); return t * t; }
        /// <summary>Ease out from full cover: the room shows almost at once, the edges clear last.</summary>
        public static float CoverOut(float t) { t = 1f - Mathf.Clamp01(t); return t * t; }

        public TraversalVeil(Camera camera, Material membrane)
        {
            m_Camera = camera;
            Shader shader = Resources.Load<Shader>(ShaderResource);
            if (shader == null) return;
            m_Material = new Material(shader) { name = "TraversalVeil", hideFlags = HideFlags.DontSave };
            Color color = membrane != null && membrane.HasProperty("_BaseColor") ? membrane.GetColor("_BaseColor")
                : Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.4f);
            color.a = 1f;
            m_Material.SetColor(BaseColor, color);
            m_Go = new GameObject("TraversalVeil") { hideFlags = HideFlags.DontSave, layer = camera.gameObject.layer };
            m_Go.transform.SetParent(camera.transform, false);
            var mesh = new Mesh { name = "TraversalVeil", hideFlags = HideFlags.DontSave };
            mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            m_Go.AddComponent<MeshFilter>().sharedMesh = mesh;
            m_Renderer = m_Go.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = m_Material;
            m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            m_Renderer.renderingLayerMask |= 1u << 1; // OutlineRendererFeature.ExcludeRenderingLayer (no outline on it)
            m_Renderer.enabled = false;
        }

        public void Set(float alpha)
        {
            if (m_Renderer == null) return;
            bool on = alpha > 0f;
            m_Renderer.enabled = on;
            if (!on) return;
            m_Material.SetFloat(Cover, alpha);
            // Just past the near plane, oversized so view roll and bob never show its edge.
            float z = m_Camera.nearClipPlane * 1.5f;
            float h = 2.5f * z * Mathf.Tan(m_Camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            m_Go.transform.localPosition = new Vector3(0f, 0f, z);
            m_Go.transform.localRotation = Quaternion.identity;
            m_Go.transform.localScale = new Vector3(h * Mathf.Max(1f, m_Camera.aspect), h, 1f);
        }

        public void Dispose()
        {
            if (m_Go != null)
            {
                Mesh mesh = m_Go.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.Destroy(m_Go);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
            }
            if (m_Material != null) UnityEngine.Object.Destroy(m_Material);
        }
    }
}
