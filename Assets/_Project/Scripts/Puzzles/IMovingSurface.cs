using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §8.0.4 ground that moves on its own (a <see cref="MovingPlatform"/>). Whatever stands on it — the player
    /// (<see cref="NullSpace.Player.PlayerMotor"/>) and boxes (<see cref="MovableBody"/>) — rides along: before its own
    /// step a rider moves by <c>Travel − (Travel when it last looked)</c>. Translation only (no rotation is carried).
    /// </summary>
    public interface IMovingSurface
    {
        /// <summary>
        /// World displacement accumulated by the surface's own motion since it was created (monotone in time, never
        /// reset; snaps — Reset, Undo, checkpoint load — and the room shell turning do not add to it).
        /// </summary>
        Vector3 Travel { get; }

        /// <summary>World velocity of the surface right now (m/s; zero when it stands or waits).</summary>
        Vector3 Velocity { get; }
    }

    /// <summary>
    /// Registry of live moving surfaces. The motor and boxes only look for an <see cref="IMovingSurface"/> on their ground
    /// collider when <see cref="Count"/> &gt; 0, so levels without platforms run exactly the code paths they did before.
    /// </summary>
    public static class MovingSurfaces
    {
        static readonly List<IMovingSurface> s_All = new List<IMovingSurface>();

        public static int Count => s_All.Count;
        public static IReadOnlyList<IMovingSurface> All => s_All;

        public static void Register(IMovingSurface surface)
        {
            if (surface != null && !s_All.Contains(surface)) s_All.Add(surface);
        }

        public static void Unregister(IMovingSurface surface) => s_All.Remove(surface);

        /// <summary>The moving surface owning <paramref name="ground"/> (on the collider's own GameObject), or null.</summary>
        public static IMovingSurface Of(Collider ground)
        {
            if (s_All.Count == 0 || ground == null) return null;
            return ground.TryGetComponent(out IMovingSurface surface) ? surface : null;
        }
    }
}
