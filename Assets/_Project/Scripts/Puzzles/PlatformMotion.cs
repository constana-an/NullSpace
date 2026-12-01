using System;
using System.Collections.Generic;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §8.0.2 pure motion of one moving platform along its axis (no UnityEngine types): an offset between authored
    /// stops, a cruise speed eased in and out (<see cref="RampSeconds"/> to full speed, the same to a stop), and arrival
    /// that lands exactly on the stop with zero velocity (no overshoot, no jitter). A step is planned first
    /// (<see cref="Plan"/>), the caller checks it against the world (anti-crush), then commits it or blocks.
    /// </summary>
    public sealed class PlatformMotion
    {
        /// <summary>Time from rest to cruise speed (and from cruise speed to rest).</summary>
        public const float RampSeconds = 0.25f;
        const float ArriveEpsilon = 1e-5f;

        readonly float[] m_Stops;

        public PlatformMotion(IReadOnlyList<float> stops, int initialStop, float speed)
        {
            if (stops == null || stops.Count < 2) throw new ArgumentException("A platform needs at least 2 stops.", nameof(stops));
            m_Stops = new float[stops.Count];
            for (int i = 0; i < stops.Count; i++) m_Stops[i] = stops[i];
            if (initialStop < 0 || initialStop >= m_Stops.Length) throw new ArgumentOutOfRangeException(nameof(initialStop));
            if (!(speed > 0f)) throw new ArgumentOutOfRangeException(nameof(speed));
            Speed = speed;
            InitialStop = initialStop;
            Snap(initialStop);
        }

        public float Speed { get; }
        public float Acceleration => Speed / RampSeconds;
        public int InitialStop { get; }
        public int StopCount => m_Stops.Length;
        public float StopOffset(int stop) => m_Stops[stop];

        /// <summary>Current offset along the axis (m).</summary>
        public float Offset { get; private set; }
        /// <summary>Signed speed along the axis (m/s).</summary>
        public float Velocity { get; private set; }
        /// <summary>The stop it is heading for (or standing at).</summary>
        public int Target { get; private set; }
        /// <summary>Waiting because the last planned step was refused (<see cref="Block"/>), until a step commits.</summary>
        public bool IsBlocked { get; private set; }

        /// <summary>Standing exactly on its target stop.</summary>
        public bool AtTarget => Offset == m_Stops[Target] && Velocity == 0f;
        /// <summary>Not at its target (moving, or waiting halfway because something is in the way).</summary>
        public bool IsMoving => !AtTarget;
        /// <summary>The stop it stands on, or −1 between stops.</summary>
        public int StopIndex
        {
            get
            {
                if (Velocity != 0f) return -1;
                for (int i = 0; i < m_Stops.Length; i++) if (Offset == m_Stops[i]) return i;
                return -1;
            }
        }

        /// <summary>Heads for <paramref name="stop"/> (eases toward it from the current speed; may reverse).</summary>
        public void SetTarget(int stop)
        {
            if (stop < 0 || stop >= m_Stops.Length) throw new ArgumentOutOfRangeException(nameof(stop));
            Target = stop;
        }

        /// <summary>Puts it on <paramref name="stop"/> at rest, heading nowhere else (Reset, Undo, checkpoint load).</summary>
        public void Snap(int stop)
        {
            if (stop < 0 || stop >= m_Stops.Length) throw new ArgumentOutOfRangeException(nameof(stop));
            Target = stop;
            Offset = m_Stops[stop];
            Velocity = 0f;
            IsBlocked = false;
        }

        /// <summary>
        /// Puts it back at <paramref name="offset"/> (clamped to the stops' range) at rest, heading for
        /// <paramref name="target"/> (Undo of a point taken halfway, P2 §8.0.7): it eases off again from there.
        /// </summary>
        public void Restore(float offset, int target)
        {
            if (target < 0 || target >= m_Stops.Length) throw new ArgumentOutOfRangeException(nameof(target));
            if (float.IsNaN(offset)) throw new ArgumentOutOfRangeException(nameof(offset));
            float lo = Math.Min(m_Stops[0], m_Stops[m_Stops.Length - 1]), hi = Math.Max(m_Stops[0], m_Stops[m_Stops.Length - 1]);
            Target = target;
            Offset = Math.Max(lo, Math.Min(hi, offset));
            Velocity = 0f;
            IsBlocked = false;
        }

        /// <summary>
        /// The step it would take in <paramref name="dt"/>: the offset change (m, signed) and the velocity after it.
        /// Speed follows <c>min(cruise, sqrt(2·a·distance))</c> toward the target (so it eases into the stop), changing by at
        /// most <c>a·dt</c>; a step that would reach or pass the target lands exactly on it with zero velocity.
        /// </summary>
        public (float delta, float velocity) Plan(float dt)
        {
            if (dt <= 0f || float.IsNaN(dt)) return (0f, Velocity);
            float distance = m_Stops[Target] - Offset;
            if (Math.Abs(distance) <= ArriveEpsilon && Math.Abs(Velocity) <= Acceleration * dt) return (distance, 0f);
            float a = Acceleration;
            float desired = Math.Sign(distance) * Math.Min(Speed, (float)Math.Sqrt(2f * a * Math.Abs(distance)));
            float v = MoveTowards(Velocity, desired, a * dt);
            float delta = v * dt;
            // Reaching (or crossing) the target this step: land on it.
            if (distance != 0f && Math.Sign(delta) == Math.Sign(distance) && Math.Abs(delta) >= Math.Abs(distance))
                return (distance, 0f);
            return (delta, v);
        }

        /// <summary>Takes a planned step.</summary>
        public void Commit(float delta, float velocity)
        {
            Offset += delta;
            float target = m_Stops[Target];
            if (Math.Abs(Offset - target) <= ArriveEpsilon && velocity == 0f) Offset = target; // exact stop
            Velocity = velocity;
            IsBlocked = false;
        }

        /// <summary>The planned step was refused: wait where it is, at rest (it eases off again once clear).</summary>
        public void Block()
        {
            Velocity = 0f;
            IsBlocked = true;
        }

        static float MoveTowards(float current, float target, float maxDelta) =>
            Math.Abs(target - current) <= maxDelta ? target : current + Math.Sign(target - current) * maxDelta;
    }
}
