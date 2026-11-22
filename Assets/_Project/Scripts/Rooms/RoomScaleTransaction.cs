using System;
using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>Why a room scale was refused (Ch5 §1.3). The HUD names the first rule broken, in this order.</summary>
    public enum ScaleRejection
    {
        None,
        /// <summary>The room does not scale (not a contract reason: a programming / input error).</summary>
        NotScalable,
        /// <summary>The target level is not one of the room's levels, or is the level it is at.</summary>
        LevelNotAllowed,
        /// <summary>The shell already has a scale or rotation transaction in flight.</summary>
        Locked,
        /// <summary>§1.1.1: the player must be inside the room they scale.</summary>
        NotInRoom,
        /// <summary>§1.1.1: only while standing (a jump would be carried through a floor of the new size).</summary>
        Airborne,
        /// <summary>§1.1.1: standing in a door's trigger zone (same rule and depths as ROTATE §1.5.1).</summary>
        InDoorway,
        /// <summary>§1.1.3: the room at the target size would overlap the player (§1.1.7: never pushed aside).</summary>
        PlayerBlocked,
        /// <summary>§1.1.3: the room at the target size would overlap a box (or two boxes each other).</summary>
        BoxBlocked,
        /// <summary>§1.1.3: the player and a box would overlap each other after the scale.</summary>
        BoxHitsPlayer
    }

    public enum ScaleTransactionState
    {
        Rejected,
        /// <summary>Validated: the shell is locked, the player and the boxes are in stasis, nothing has moved yet.</summary>
        Validated,
        Animating,
        Committed,
        RolledBack
    }

    /// <summary>
    /// One room scale change (Ch5 §1.1.3 / §1.3), validate-then-commit like <see cref="RoomRotationTransaction"/>:
    ///
    ///  1. <see cref="Begin"/> checks every rule against the current world; on rejection nothing changed and no lock
    ///     is held. On success the shell is locked (<see cref="RoomShell.ActiveScale"/>), the room's connections close
    ///     (<see cref="RoomShell.ScalingChanged"/>), and the player and the room's boxes enter stasis.
    ///  2. <see cref="SetProgress"/> shows the shell at a geometric interpolation of the factor about its floor centre
    ///     (the room root) and carries every body by its own base point (§1.1.2): a body on the floor keeps its
    ///     place relative to the room, a body standing on a box rides that box (§1.1.4) — chains of riders work.
    ///  3. <see cref="Commit"/> puts the shell at the exact level (<see cref="RoomShell.ApplyScale"/>, which reports to
    ///     the graph), places every body exactly, syncs physics and releases stasis (bodies re-probe their ground);
    ///     <see cref="Rollback"/> restores the exact start state.
    ///
    /// Target-size checks use the fact that a uniform scale preserves overlap: a body at its target place is mapped
    /// into the room <i>as it is now</i> (<see cref="RoomScaleMath.ToCurrentFrame"/>, lengths ÷ ratio) and tested
    /// against the shell's current colliders. Bodies never change size.
    /// </summary>
    public sealed class RoomScaleTransaction
    {
        /// <summary>Bodies are shrunk by this for target-size checks (a body resting on a surface is not overlapping it).</summary>
        public const float OverlapTolerance = 0.015f;
        /// <summary>How far below a body its support is looked for.</summary>
        public const float SupportProbe = 0.1f;

        static readonly Collider[] s_Overlaps = new Collider[64];
        static readonly List<IRotationPassenger> s_Passengers = new List<IRotationPassenger>();

        /// <summary>One carried body: the player (Passenger null) or a box.</summary>
        struct Carried
        {
            public IScalePassenger Passenger;
            public Vector3 Base0, Up;
            public float HalfHeight;
            /// <summary>Index of the body this one stands on, −1 = the room (floor or a fixture).</summary>
            public int Support;
            public Vector3 Target;
            public bool Held;
        }

        public RoomShell Room { get; }
        public ScaleLevel From { get; }
        public ScaleLevel To { get; }
        public float FromFactor => RoomScaleMath.Factor(From);
        public float ToFactor => RoomScaleMath.Factor(To);
        public float Ratio => ToFactor / FromFactor;
        public ScaleTransactionState State { get; private set; }
        public ScaleRejection Rejection { get; }
        /// <summary>The box behind <see cref="ScaleRejection.BoxBlocked"/> / <see cref="ScaleRejection.BoxHitsPlayer"/>, else null.</summary>
        public IScalePassenger BlockingPassenger { get; }
        public float Progress { get; private set; }
        /// <summary>The player stood on a box when the scale was validated (§1.1.4).</summary>
        public bool PlayerRides { get; private set; }
        /// <summary>Boxes carried by this transaction.</summary>
        public int CarriedBoxes => m_Bodies.Count - (m_Player != null ? 1 : 0);
        public bool IsOpen => State == ScaleTransactionState.Validated || State == ScaleTransactionState.Animating;

        readonly PlayerMotor m_Player;
        readonly List<Carried> m_Bodies;

        RoomScaleTransaction(RoomShell room, ScaleLevel to, PlayerMotor player, ScaleRejection rejection,
            IScalePassenger blocker, List<Carried> bodies)
        {
            Room = room;
            From = room != null ? room.CurrentScale : ScaleLevel.One;
            To = to;
            Rejection = rejection;
            BlockingPassenger = blocker;
            m_Player = player;
            m_Bodies = bodies ?? new List<Carried>();
            State = rejection == ScaleRejection.None ? ScaleTransactionState.Validated : ScaleTransactionState.Rejected;
        }

        /// <summary>Validates without starting anything (preview, HUD). Same rules and order as <see cref="Begin"/>.</summary>
        public static ScaleRejection Check(RoomShell room, ScaleLevel target, PlayerMotor player, out IScalePassenger blocker)
            => Plan(room, target, player, out blocker, out _);

        /// <summary>
        /// Validates and, if allowed, locks the shell and puts the bodies in stasis. Always returns a transaction; check
        /// <see cref="State"/> / <see cref="Rejection"/>. A rejected transaction changed nothing.
        /// </summary>
        public static RoomScaleTransaction Begin(RoomShell room, ScaleLevel target, PlayerMotor player)
        {
            if (room == null) throw new ArgumentNullException(nameof(room));
            ScaleRejection rejection = Plan(room, target, player, out IScalePassenger blocker, out List<Carried> bodies);
            var transaction = new RoomScaleTransaction(room, target, player, rejection, blocker, rejection == ScaleRejection.None ? bodies : null);
            if (transaction.State != ScaleTransactionState.Validated) return transaction;

            transaction.PlayerRides = player != null && bodies.Count > 0 && bodies[0].Passenger == null && bodies[0].Support >= 0;
            room.RaiseScaleStarting();
            room.ActiveScale = transaction;
            transaction.Hold();
            room.RaiseScalingChanged(true);
            return transaction;
        }

        /// <summary>Shows the room at <paramref name="t"/> (0..1, already eased) of the change. Visual only.</summary>
        public void SetProgress(float t)
        {
            RequireOpen(nameof(SetProgress));
            Progress = Mathf.Clamp01(t);
            float factor = RoomScaleMath.ScaleAt(FromFactor, ToFactor, Progress);
            Room.ShowScaleFactor(factor);
            PlaceBodies(factor / FromFactor);
            State = ScaleTransactionState.Animating;
        }

        public void Commit()
        {
            RequireOpen(nameof(Commit));
            try
            {
                Room.ApplyScale(To);
                PlaceBodies(Ratio);
                Physics.SyncTransforms();
            }
            catch
            {
                Restore();
                Close(ScaleTransactionState.RolledBack);
                throw;
            }
            Progress = 1f;
            Close(ScaleTransactionState.Committed);
            try { Room.RaiseScaleCommitted(); }
            catch (Exception e) { Debug.LogException(e); } // committed and consistent; a broken listener must not undo it
        }

        public void Rollback()
        {
            RequireOpen(nameof(Rollback));
            Restore();
            Progress = 0f;
            Close(ScaleTransactionState.RolledBack);
        }

        void Close(ScaleTransactionState state)
        {
            State = state;
            Room.ActiveScale = null;
            Release();
            try { Room.RaiseScalingChanged(false); }
            catch (Exception e) { Debug.LogException(e); }
        }

        void Restore()
        {
            Room.ShowScaleFactor(FromFactor);
            PlaceBodies(1f);
            Physics.SyncTransforms();
        }

        void RequireOpen(string operation)
        {
            if (!IsOpen) throw new InvalidOperationException($"Cannot {operation} a scale transaction in state {State}.");
        }

        void Hold()
        {
            for (int i = 0; i < m_Bodies.Count; i++)
            {
                Carried body = m_Bodies[i];
                try
                {
                    if (body.Passenger == null) { m_Player.EnterStasis(); body.Held = true; }
                    else if (!body.Passenger.InStasis) { body.Passenger.EnterStasis(); body.Held = true; }
                }
                catch (Exception e) { Debug.LogException(e); }
                m_Bodies[i] = body;
            }
        }

        void Release()
        {
            foreach (Carried body in m_Bodies)
            {
                if (!body.Held) continue;
                try
                {
                    if (body.Passenger == null) { if (m_Player != null) m_Player.ExitStasis(); }
                    else if (!(body.Passenger is UnityEngine.Object o && o == null)) body.Passenger.ExitStasis();
                }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        /// <summary>Puts every body at its base carried by <paramref name="ratio"/> (riders on their support's top).</summary>
        void PlaceBodies(float ratio)
        {
            Vector3 pivot = Room.transform.position;
            var bases = new Vector3[m_Bodies.Count];
            var done = new bool[m_Bodies.Count];
            for (int i = 0; i < m_Bodies.Count; i++) BaseAt(i, pivot, ratio, bases, done, 0);
            for (int i = 0; i < m_Bodies.Count; i++)
            {
                Carried body = m_Bodies[i];
                Vector3 center = bases[i] + body.Up * body.HalfHeight;
                if (body.Passenger == null)
                {
                    if (m_Player != null) m_Player.transform.position = center;
                }
                else if (!(body.Passenger is UnityEngine.Object o && o == null)) body.Passenger.PlaceCarried(center);
            }
        }

        Vector3 BaseAt(int i, Vector3 pivot, float ratio, Vector3[] bases, bool[] done, int depth)
        {
            if (done[i]) return bases[i];
            Carried body = m_Bodies[i];
            Vector3 result = body.Support < 0 || depth > m_Bodies.Count
                ? RoomScaleMath.Carry(pivot, body.Base0, ratio)
                : BaseAt(body.Support, pivot, ratio, bases, done, depth + 1) + (body.Base0 - m_Bodies[body.Support].Base0);
            bases[i] = result;
            done[i] = true;
            return result;
        }

        // ------------------------------------------------------------------ validation

        /// <summary>The rules in §1.1.3's order; on success <paramref name="bodies"/> holds the plan (player first).</summary>
        static ScaleRejection Plan(RoomShell room, ScaleLevel target, PlayerMotor player, out IScalePassenger blocker,
            out List<Carried> bodies)
        {
            blocker = null;
            bodies = null;
            if (room == null || !room.IsScalable) return ScaleRejection.NotScalable;
            if (room.IsBusy) return ScaleRejection.Locked;
            bool allowed = false;
            foreach (ScaleLevel level in room.ScaleLevels) allowed |= level == target;
            if (!allowed || target == room.CurrentScale) return ScaleRejection.LevelNotAllowed;

            Physics.SyncTransforms();
            float ratio = RoomScaleMath.Factor(target) / RoomScaleMath.Factor(room.CurrentScale);
            Vector3 pivot = room.transform.position;
            bodies = new List<Carried>();

            PlayerTuning tuning = player != null ? player.Tuning : null;
            if (player != null)
            {
                Vector3 center = player.transform.position;
                if (!room.Contains(center)) return ScaleRejection.NotInRoom;
                if (!player.IsGrounded) return ScaleRejection.Airborne;
                var occupant = new RotationOccupant(center, player.Up, tuning.height, tuning.radius, tuning.eyeHeight);
                if (RoomRotationTransaction.IsInDoorway(room, occupant)) return ScaleRejection.InDoorway;
                bodies.Add(new Carried
                {
                    Passenger = null, Up = player.Up, HalfHeight = tuning.height * 0.5f,
                    Base0 = center - player.Up * (tuning.height * 0.5f), Support = -1
                });
            }

            s_Passengers.Clear();
            RotationPassengers.CollectIn(room, s_Passengers);
            foreach (IRotationPassenger p in s_Passengers)
            {
                if (!(p is IScalePassenger box)) continue;
                Vector3 up = box.Orientation * Vector3.up;
                float half = box.HalfExtents.y; // half extent along the box's own up (boxes stand on a face)
                bodies.Add(new Carried { Passenger = box, Up = up, HalfHeight = half, Base0 = box.Center - up * half, Support = -1 });
            }
            s_Passengers.Clear();

            // §1.1.4: who stands on whom (player on a box, a box on a box).
            for (int i = 0; i < bodies.Count; i++)
            {
                Carried body = bodies[i];
                body.Support = FindSupport(bodies, i, player, tuning);
                bodies[i] = body;
            }
            var targets = new Vector3[bodies.Count];
            var done = new bool[bodies.Count];
            for (int i = 0; i < bodies.Count; i++)
            {
                Carried body = bodies[i];
                body.Target = TargetBase(bodies, i, pivot, ratio, done, targets, 0);
                bodies[i] = body;
            }

            int first = 0;
            if (player != null)
            {
                first = 1;
                Carried p = bodies[0];
                float r = tuning.radius, h = tuning.height;
                Vector3 bottom = p.Target + p.Up * (r + OverlapTolerance);
                Vector3 top = p.Target + p.Up * Mathf.Max(r + OverlapTolerance, h - r);
                float radius = Mathf.Max(0.01f, r - OverlapTolerance);
                if (CapsuleHitsRoom(room, pivot, ratio, bottom, top, radius)) return ScaleRejection.PlayerBlocked;
            }

            for (int i = first; i < bodies.Count; i++)
            {
                Carried b = bodies[i];
                Vector3 half = b.Passenger.HalfExtents;
                if (BoxHitsRoom(room, pivot, ratio, b.Target + b.Up * b.HalfHeight, b.Passenger.Orientation, half))
                {
                    blocker = b.Passenger;
                    return ScaleRejection.BoxBlocked;
                }
                for (int j = first; j < i; j++)
                {
                    Carried o = bodies[j];
                    if (b.Support == j || o.Support == i) continue;
                    if (BoxesOverlap(b.Target + b.Up * b.HalfHeight, b.Passenger.Orientation, half,
                            o.Target + o.Up * o.HalfHeight, o.Passenger.Orientation, o.Passenger.HalfExtents))
                    {
                        blocker = b.Passenger;
                        return ScaleRejection.BoxBlocked;
                    }
                }
            }

            if (player != null)
            {
                Carried p = bodies[0];
                float r = tuning.radius, h = tuning.height;
                Vector3 a = p.Target + p.Up * r, c = p.Target + p.Up * (h - r);
                for (int i = 1; i < bodies.Count; i++)
                {
                    Carried b = bodies[i];
                    if (p.Support == i) continue; // standing on it: resting, not overlapping
                    if (RoomScaleMath.SegmentToBoxDistance(a, c, b.Target + b.Up * b.HalfHeight, b.Passenger.Orientation,
                            b.Passenger.HalfExtents) < r - OverlapTolerance)
                    {
                        blocker = b.Passenger;
                        return ScaleRejection.BoxHitsPlayer;
                    }
                }
            }
            return ScaleRejection.None;
        }

        static Vector3 TargetBase(List<Carried> bodies, int i, Vector3 pivot, float ratio, bool[] done, Vector3[] targets, int depth)
        {
            if (done[i]) return targets[i];
            Carried body = bodies[i];
            Vector3 result = body.Support < 0 || depth > bodies.Count
                ? RoomScaleMath.Carry(pivot, body.Base0, ratio)
                : TargetBase(bodies, body.Support, pivot, ratio, done, targets, depth + 1) + (body.Base0 - bodies[body.Support].Base0);
            targets[i] = result;
            done[i] = true;
            return result;
        }

        /// <summary>
        /// §1.1.4: the body (index into <paramref name="bodies"/>) that <paramref name="i"/> stands on — the highest box
        /// of the room right under it within <see cref="SupportProbe"/> — or −1 for the room itself.
        /// </summary>
        static int FindSupport(List<Carried> bodies, int i, PlayerMotor player, PlayerTuning tuning)
        {
            Carried body = bodies[i];
            Vector3 down = -body.Up;
            RaycastHit[] hits;
            if (body.Passenger == null)
            {
                float r = Mathf.Max(0.02f, tuning.radius - 0.02f);
                Vector3 center = player.transform.position;
                float half = Mathf.Max(0f, tuning.height * 0.5f - tuning.radius);
                Vector3 lift = body.Up * SupportProbe * 0.5f;
                hits = Physics.CapsuleCastAll(center + body.Up * half + lift, center - body.Up * half + lift, r, down,
                    SupportProbe, ~0, QueryTriggerInteraction.Ignore);
            }
            else
            {
                Vector3 half = Vector3.Max(body.Passenger.HalfExtents - Vector3.one * 0.02f, Vector3.one * 0.01f);
                hits = Physics.BoxCastAll(body.Passenger.Center + body.Up * (SupportProbe * 0.5f), half, down,
                    body.Passenger.Orientation, SupportProbe, ~0, QueryTriggerInteraction.Ignore);
            }
            int best = -1;
            float bestHeight = float.NegativeInfinity;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;
                for (int j = 0; j < bodies.Count; j++)
                {
                    if (j == i || bodies[j].Passenger == null || !bodies[j].Passenger.OwnsCollider(hit.collider)) continue;
                    float top = Vector3.Dot(bodies[j].Base0, body.Up) + 2f * bodies[j].HalfHeight;
                    // Only a support whose top is at (or just under) this body's base: not a box beside it.
                    if (Mathf.Abs(top - Vector3.Dot(body.Base0, body.Up)) > SupportProbe) continue;
                    if (top > bestHeight) { bestHeight = top; best = j; }
                }
            }
            return best;
        }

        /// <summary>A capsule at its target place in the target room hits the room (tested in the current room).</summary>
        static bool CapsuleHitsRoom(RoomShell room, Vector3 pivot, float ratio, Vector3 bottom, Vector3 top, float radius)
        {
            Vector3 p1 = RoomScaleMath.ToCurrentFrame(pivot, bottom, ratio);
            Vector3 p2 = RoomScaleMath.ToCurrentFrame(pivot, top, ratio);
            int count = Physics.OverlapCapsuleNonAlloc(p1, p2, radius / ratio, s_Overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (room.OwnsCollider(s_Overlaps[i])) return true;
            return false;
        }

        static bool BoxHitsRoom(RoomShell room, Vector3 pivot, float ratio, Vector3 center, Quaternion orientation, Vector3 half)
        {
            Vector3 shrunk = Vector3.Max(half - Vector3.one * OverlapTolerance, Vector3.one * 0.005f);
            int count = Physics.OverlapBoxNonAlloc(RoomScaleMath.ToCurrentFrame(pivot, center, ratio), shrunk / ratio,
                s_Overlaps, orientation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (room.OwnsCollider(s_Overlaps[i])) return true;
            return false;
        }

        /// <summary>Two boxes overlap (separating axes of both boxes; tolerance-shrunk so touching is not overlapping).</summary>
        public static bool BoxesOverlap(Vector3 ca, Quaternion qa, Vector3 ha, Vector3 cb, Quaternion qb, Vector3 hb)
        {
            ha -= Vector3.one * OverlapTolerance;
            hb -= Vector3.one * OverlapTolerance;
            Vector3 d = cb - ca;
            Vector3[] axes =
            {
                qa * Vector3.right, qa * Vector3.up, qa * Vector3.forward,
                qb * Vector3.right, qb * Vector3.up, qb * Vector3.forward
            };
            foreach (Vector3 axis in axes)
            {
                float ra = Project(qa, ha, axis), rb = Project(qb, hb, axis);
                if (Mathf.Abs(Vector3.Dot(d, axis)) > ra + rb) return false;
            }
            return true;
        }

        static float Project(Quaternion q, Vector3 h, Vector3 axis) =>
            h.x * Mathf.Abs(Vector3.Dot(q * Vector3.right, axis)) + h.y * Mathf.Abs(Vector3.Dot(q * Vector3.up, axis))
            + h.z * Mathf.Abs(Vector3.Dot(q * Vector3.forward, axis));
    }
}
