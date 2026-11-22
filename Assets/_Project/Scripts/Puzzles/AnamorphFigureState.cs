using UnityEngine;
using NullSpace.Spatial;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §2.1 the state of one anamorph figure, pure (EditMode-testable; <see cref="AnamorphFigure"/> feeds it every
    /// frame). Not real → the view must stay aligned for <see cref="HoldSeconds"/> without a break → real. A permanent
    /// figure stays real until <see cref="Set"/> (Reset / zone reset / checkpoint). A timed figure (O3) stays real while
    /// aligned and for <see cref="Linger"/> seconds after the view leaves the tolerance (blinking for the last
    /// <see cref="Blink"/>); then it vanishes — but only on a step where the caller allows it (a timed door never closes
    /// on the player or while they are behind it). Re-aligning during the linger refills it.
    /// </summary>
    public sealed class AnamorphFigureState
    {
        public enum Change { None, BecameReal, Vanished }

        public float HoldSeconds { get; }
        public bool Timed { get; }
        public float Linger { get; }
        public float Blink { get; }

        public bool IsReal { get; private set; }
        public bool IsAligned { get; private set; }
        /// <summary>Seconds the current alignment has been held (0 while real or not aligned).</summary>
        public float HoldTime { get; private set; }
        public float HoldProgress => HoldSeconds <= 0f ? 1f : Mathf.Clamp01(HoldTime / HoldSeconds);
        /// <summary>Timed figures: seconds left before it may vanish (full while aligned).</summary>
        public float LingerLeft { get; private set; }
        /// <summary>A timed figure in the last <see cref="Blink"/> seconds of its linger (or held past it by a protection).</summary>
        public bool Blinking => IsReal && Timed && !IsAligned && LingerLeft <= Blink;
        /// <summary>A timed figure whose linger is over but a protection keeps it (the player is in the door / behind it).</summary>
        public bool HeldByProtection => IsReal && Timed && !IsAligned && LingerLeft <= 0f;

        public AnamorphFigureState(float holdSeconds, bool timed, float linger = AnamorphMath.TimedLinger,
            float blink = AnamorphMath.TimedBlink)
        {
            HoldSeconds = Mathf.Max(0f, holdSeconds);
            Timed = timed;
            Linger = Mathf.Max(0f, linger);
            Blink = Mathf.Clamp(blink, 0f, Linger);
            LingerLeft = Linger;
        }

        /// <summary>
        /// One frame: <paramref name="aligned"/> = inside both tolerances, in the right pose, while playing;
        /// <paramref name="mayVanish"/> = no protection holds a timed figure right now.
        /// </summary>
        public Change Step(float deltaTime, bool aligned, bool mayVanish)
        {
            IsAligned = aligned;
            float dt = Mathf.Max(0f, deltaTime);
            if (!IsReal)
            {
                HoldTime = aligned ? HoldTime + dt : 0f;
                if (!aligned || HoldTime < HoldSeconds) return Change.None;
                IsReal = true;
                HoldTime = 0f;
                LingerLeft = Linger;
                return Change.BecameReal;
            }
            if (!Timed) return Change.None;
            if (aligned)
            {
                LingerLeft = Linger;
                return Change.None;
            }
            LingerLeft = Mathf.Max(0f, LingerLeft - dt);
            if (LingerLeft > 0f || !mayVanish) return Change.None;
            IsReal = false;
            HoldTime = 0f;
            LingerLeft = Linger;
            return Change.Vanished;
        }

        /// <summary>Puts the figure in <paramref name="real"/> without a hold (Reset, zone reset, checkpoint load).</summary>
        public void Set(bool real)
        {
            IsReal = real;
            HoldTime = 0f;
            LingerLeft = Linger;
        }
    }
}
