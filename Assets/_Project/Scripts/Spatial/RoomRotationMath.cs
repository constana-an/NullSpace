using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>World (cell) axis a room shell turns about.</summary>
    public enum RotationAxis
    {
        X,
        Y,
        Z
    }

    /// <summary>
    /// GDD v1.1 §1.6 ROTATE maths (scheme B). The shell turns about the cell centre; gravity, the player and loose
    /// objects keep their world pose. Stateless so it can be unit-tested; RoomRotationTransaction applies it.
    ///
    /// Direction +1 is a right-handed turn about the +axis as written in §4.5 (about +X: the ceiling rolls north,
    /// the north wall becomes the floor, y' = −z, z' = y). In Unity's left-handed space that is
    /// Quaternion.AngleAxis(+90°, axis).
    /// </summary>
    public static class RoomRotationMath
    {
        public const float QuarterTurnDegrees = 90f;
        /// <summary>§1.5.2: the eye may come no closer than this to the swept cube's inscribed cylinder.</summary>
        public const float DefaultSafetyMargin = 0.4f;
        /// <summary>The floor paint stays this far inside the true band so its edge never invites a rejection.</summary>
        public const float BandPaintInset = 0.1f;

        public static Vector3 AxisVector(RotationAxis axis)
        {
            switch (axis)
            {
                case RotationAxis.X: return Vector3.right;
                case RotationAxis.Y: return Vector3.up;
                default: return Vector3.forward;
            }
        }

        /// <summary>§1.3.1: turning about the gravity axis would be a no-op (yaw), so it is not allowed.</summary>
        public static bool IsPerpendicularToGravity(RotationAxis axis, Vector3 gravity)
        {
            return gravity.sqrMagnitude > 1e-8f && Mathf.Abs(Vector3.Dot(AxisVector(axis), gravity.normalized)) < 1e-3f;
        }

        /// <summary>One ±90° step. <paramref name="direction"/> must be +1 or −1.</summary>
        public static Quaternion QuarterTurn(RotationAxis axis, int direction)
        {
            return Quaternion.AngleAxis(QuarterTurnDegrees * Mathf.Sign(direction), AxisVector(axis));
        }

        /// <summary>A partial turn, <paramref name="t"/> in [0, 1] of one quarter turn.</summary>
        public static Quaternion PartialTurn(RotationAxis axis, int direction, float t)
        {
            return Quaternion.AngleAxis(QuarterTurnDegrees * Mathf.Sign(direction) * t, AxisVector(axis));
        }

        /// <summary>
        /// Snaps a rotation to the nearest of the 24 axis-aligned orientations so repeated turns never drift.
        /// </summary>
        public static Quaternion SnapToAxisAligned(Quaternion rotation)
        {
            Vector3 forward = GravityAxis.Snap(rotation * Vector3.forward);
            Vector3 up = GravityAxis.Snap(rotation * Vector3.up);
            if (Mathf.Abs(Vector3.Dot(forward, up)) > 0.5f)
                up = GravityAxis.Snap(Vector3.ProjectOnPlane(rotation * Vector3.up, forward));
            return Quaternion.LookRotation(forward, up);
        }

        /// <summary>
        /// Root pose that puts the room's <paramref name="localPivot"/> on <paramref name="pivotWorld"/> with the
        /// given orientation (P_root = P_pivot − Q·pivot_local). Computing it from the pivot, not incrementally,
        /// keeps the cell centre exact after any number of turns.
        /// </summary>
        public static Vector3 RootPositionFor(Vector3 pivotWorld, Vector3 localPivot, Quaternion rotation)
        {
            return pivotWorld - rotation * localPivot;
        }

        /// <summary>§1.6: P_new = P_pivot + Q_delta·(P_old − P_pivot); Q_new = Q_delta·Q_old.</summary>
        public static void RotateAboutPivot(Vector3 pivot, Quaternion delta, Vector3 position, Quaternion rotation,
            out Vector3 newPosition, out Quaternion newRotation)
        {
            newPosition = pivot + delta * (position - pivot);
            newRotation = delta * rotation;
        }

        /// <summary>The room-local "down" after the turn: d_local = Q_room⁻¹ · G_cell (normalised).</summary>
        public static Vector3 LocalDown(Quaternion roomRotation, Vector3 cellGravity)
        {
            return (Quaternion.Inverse(roomRotation) * cellGravity).normalized;
        }

        public static float DistanceToAxis(Vector3 point, Vector3 pivot, Vector3 axis)
        {
            return Vector3.ProjectOnPlane(point - pivot, axis.normalized).magnitude;
        }

        /// <summary>Largest allowed eye distance from the axis: s/2 − margin (3.6 m for an 8 m cube).</summary>
        public static float SafetyRadius(float edge, float margin) => edge * 0.5f - margin;

        public static bool IsInSafetyBand(Vector3 eye, Vector3 pivot, Vector3 axis, float edge, float margin)
        {
            return DistanceToAxis(eye, pivot, axis) <= SafetyRadius(edge, margin) + 1e-4f;
        }

        /// <summary>
        /// Half-width of the band on a face for someone standing on it: √(R² − (s/2 − eye)²), where R is the safety
        /// radius. 2.73 m for an 8 m cube with a 1.65 m eye. Returns 0 if even the face centre is outside.
        /// </summary>
        public static float BandHalfWidth(float edge, float margin, float eyeHeight)
        {
            float radius = SafetyRadius(edge, margin);
            float eyeToAxis = edge * 0.5f - eyeHeight;
            float squared = radius * radius - eyeToAxis * eyeToAxis;
            return squared > 0f ? Mathf.Sqrt(squared) : 0f;
        }

        /// <summary>Cubic ease-in-out on [0, 1] (zero velocity at both ends).</summary>
        public static float EaseInOut(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        public static int WrapQuarterTurns(int turns) => ((turns % 4) + 4) % 4;
    }
}
