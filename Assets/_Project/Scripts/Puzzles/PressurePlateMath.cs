using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Pure math for pressure plates (SYS-14, S7B contract). No GameObjects, EditMode-testable.
    /// </summary>
    public static class PressurePlateMath
    {
        public const float Debounce = 0.1f;

        /// <summary>The plate faces "up" (can be pressed) when its inward normal opposes the gravity direction.</summary>
        public static bool IsFloorFacing(Vector3 plateInwardNormal, Vector3 gravity) =>
            Vector3.Dot(plateInwardNormal, -gravity) > 0.99f;

        /// <summary>
        /// Debounce: <paramref name="raw"/> must stay different from <paramref name="current"/> for
        /// <see cref="Debounce"/> seconds before the state flips. Returns the new (state, timer).
        /// </summary>
        public static (bool state, float timer) Debounced(bool current, bool raw, float timer, float dt)
        {
            if (raw == current) return (current, 0f);
            timer += dt;
            return timer >= Debounce ? (raw, 0f) : (current, timer);
        }
    }
}
