using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// SYS-12: something inside a rotatable room that keeps its world pose while the shell turns (a movable box).
    /// The rotation transaction checks it against the shell's collision in the target pose, holds it in phase
    /// stasis while the shell turns, and releases it afterwards. Rooms code only sees this interface, so it does not
    /// depend on NullSpace.Puzzles (MovableBody implements it and registers itself in <see cref="RotationPassengers"/>).
    /// </summary>
    public interface IRotationPassenger
    {
        /// <summary>The room the passenger is in now; only that room's rotations involve it.</summary>
        RoomShell Room { get; }
        /// <summary>World centre of the passenger's box.</summary>
        Vector3 Center { get; }
        Quaternion Orientation { get; }
        /// <summary>World half extents of the box (along <see cref="Orientation"/>).</summary>
        Vector3 HalfExtents { get; }
        bool InStasis { get; }
        /// <summary>No gravity, no collision steps, world pose unchanged.</summary>
        void EnterStasis();
        /// <summary>Gravity resumes; the ground is re-probed on the next step.</summary>
        void ExitStasis();
        /// <summary>Rejection feedback: this passenger blocked the turn (flashes Signal Red).</summary>
        void ShowRotationBlocked();
    }

    /// <summary>
    /// Ch5 §1.1.6: a passenger that a room scale carries by its base point (its size never changes). The scale
    /// transaction holds it in stasis, places it each animation frame and releases it on commit / rollback.
    /// </summary>
    public interface IScalePassenger : IRotationPassenger
    {
        /// <summary>Puts the box centre at <paramref name="center"/> (in stasis, no collision; the caller syncs physics).</summary>
        void PlaceCarried(Vector3 center);
        /// <summary>True if <paramref name="collider"/> is this passenger's own collider.</summary>
        bool OwnsCollider(Collider collider);
        /// <summary>Rejection feedback: this passenger blocked the scale (flashes Signal Red).</summary>
        void ShowScaleBlocked();
    }

    /// <summary>Registry of live <see cref="IRotationPassenger"/>s (passengers add themselves while enabled).</summary>
    public static class RotationPassengers
    {
        static readonly List<IRotationPassenger> s_All = new List<IRotationPassenger>();

        public static IReadOnlyList<IRotationPassenger> All => s_All;

        public static void Register(IRotationPassenger passenger)
        {
            if (passenger != null && !s_All.Contains(passenger)) s_All.Add(passenger);
        }

        public static void Unregister(IRotationPassenger passenger) => s_All.Remove(passenger);

        /// <summary>Appends every live passenger whose <see cref="IRotationPassenger.Room"/> is <paramref name="room"/>.</summary>
        public static void CollectIn(RoomShell room, List<IRotationPassenger> into)
        {
            foreach (IRotationPassenger p in s_All)
            {
                if (p is Object unityObject && unityObject == null) continue; // destroyed
                if (p != null && p.Room == room) into.Add(p);
            }
        }
    }
}
