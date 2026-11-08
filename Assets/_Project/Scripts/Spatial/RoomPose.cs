using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>
    /// The cube's 24 orientations. Stable numbering: identity first, then breadth-first discovery from identity,
    /// applying world +X, +Y, +Z in that order to each previously discovered orientation. Equality uses the index.
    /// </summary>
    public readonly struct RoomPose : IEquatable<RoomPose>
    {
        static readonly Quaternion[] s_Rotations;
        public static readonly RoomPose Identity = new RoomPose(0);
        public static IReadOnlyList<RoomPose> All24 { get; }
        public int Index { get; }
        public Quaternion Rotation => s_Rotations[Index];

        static RoomPose()
        {
            var rotations = new List<Quaternion> { Quaternion.identity };
            for (int i = 0; i < rotations.Count; i++)
                foreach (RotationAxis axis in new[] { RotationAxis.X, RotationAxis.Y, RotationAxis.Z })
                {
                    Quaternion q = RoomRotationMath.SnapToAxisAligned(RoomRotationMath.QuarterTurn(axis, 1) * rotations[i]);
                    if (Find(rotations, q) < 0) rotations.Add(q);
                }
            s_Rotations = rotations.ToArray();
            var poses = new RoomPose[s_Rotations.Length];
            for (int i = 0; i < poses.Length; i++) poses[i] = new RoomPose(i);
            All24 = Array.AsReadOnly(poses);
        }

        RoomPose(int index) => Index = index;

        public RoomPose Turn(RotationAxis axis, int direction) =>
            FromRotation(RoomRotationMath.QuarterTurn(axis, direction) * Rotation);

        public static RoomPose FromRotation(Quaternion q) =>
            new RoomPose(Find(s_Rotations, RoomRotationMath.SnapToAxisAligned(q)));

        public static RoomPose FromTurns(IEnumerable<(RotationAxis, int)> turns)
        {
            RoomPose pose = Identity;
            foreach (var (axis, direction) in turns) pose = pose.Turn(axis, direction);
            return pose;
        }

        static int Find(IReadOnlyList<Quaternion> rotations, Quaternion q)
        {
            for (int i = 0; i < rotations.Count; i++)
                if (Mathf.Abs(Quaternion.Dot(rotations[i], q)) > 0.9999f) return i;
            return -1;
        }

        public bool Equals(RoomPose other) => Index == other.Index;
        public override bool Equals(object obj) => obj is RoomPose other && Equals(other);
        public override int GetHashCode() => Index;
        public static bool operator ==(RoomPose a, RoomPose b) => a.Equals(b);
        public static bool operator !=(RoomPose a, RoomPose b) => !a.Equals(b);
    }
}
