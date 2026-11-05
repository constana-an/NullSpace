using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Pure math for movable objects (SYS-10/11, S7B contract). No GameObjects, EditMode-testable.
    /// </summary>
    public static class MovableBodyMath
    {
        public const float PushSpeed = 2f, FallAcceleration = 9.81f, TerminalSpeed = 20f;

        const float MinPlaneComponent = 1e-4f;
        const float TieTolerance = 1e-3f;

        /// <summary>
        /// The push axis for a move direction: <paramref name="moveDir"/> projected onto the plane perpendicular to
        /// <paramref name="gravity"/>, snapped to one of the four world axis directions in that plane (unit vector).
        /// Returns <see cref="Vector3.zero"/> when the plane component is under 1e-4, or when the two axis components
        /// are within 1e-3 of each other (a tie picks no direction).
        /// </summary>
        public static Vector3 PushAxis(Vector3 moveDir, Vector3 gravity)
        {
            Vector3 g = gravity.sqrMagnitude > 0f ? gravity.normalized : Vector3.down;
            Vector3 axis = Vector3.ProjectOnPlane(moveDir, g);
            if (axis.magnitude < MinPlaneComponent) return Vector3.zero;

            // The two world axis components spanning the plane (the gravity-aligned one is ~0 after the projection).
            Vector3 abs = new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z));
            if (Mathf.Abs(g.x) > 0.5f) abs.x = 0f;
            else if (Mathf.Abs(g.y) > 0.5f) abs.y = 0f;
            else abs.z = 0f;

            float c0, c1;
            Vector3 axis0, axis1;
            if (Mathf.Abs(g.x) > 0.5f)
            {
                c0 = abs.y; axis0 = Vector3.up; c1 = abs.z; axis1 = Vector3.forward;
            }
            else if (Mathf.Abs(g.y) > 0.5f)
            {
                c0 = abs.x; axis0 = Vector3.right; c1 = abs.z; axis1 = Vector3.forward;
            }
            else
            {
                c0 = abs.x; axis0 = Vector3.right; c1 = abs.y; axis1 = Vector3.up;
            }

            if (Mathf.Abs(c0 - c1) < TieTolerance) return Vector3.zero;
            if (c1 > c0) { (c0, c1) = (c1, c0); (axis0, axis1) = (axis1, axis0); }
            return Vector3.Dot(axis, axis0) >= 0f ? axis0 : -axis0;
        }

        /// <summary>One step of falling: accelerate toward the terminal speed (speed is along gravity, >= 0).</summary>
        public static float StepFallSpeed(float speed, float dt) =>
            Mathf.Min(speed + FallAcceleration * dt, TerminalSpeed);
    }
}
