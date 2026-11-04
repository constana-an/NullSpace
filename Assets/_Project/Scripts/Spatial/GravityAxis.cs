using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>
    /// Pure helpers for the axial gravity frames used in the prototype (GDD 3.5: six axis directions only).
    /// Everything here is stateless so it can be unit-tested and reused by RoomRotationController later.
    /// </summary>
    public static class GravityAxis
    {
        public static readonly Vector3[] All =
        {
            Vector3.down, Vector3.up, Vector3.left, Vector3.right, Vector3.back, Vector3.forward
        };

        /// <summary>Returns the world axis (±X, ±Y, ±Z) closest to <paramref name="direction"/>. Zero input maps to down.</summary>
        public static Vector3 Snap(Vector3 direction)
        {
            if (direction.sqrMagnitude < 1e-8f) return Vector3.down;

            float ax = Mathf.Abs(direction.x), ay = Mathf.Abs(direction.y), az = Mathf.Abs(direction.z);
            if (ay >= ax && ay >= az) return direction.y > 0f ? Vector3.up : Vector3.down;
            if (ax >= az) return direction.x > 0f ? Vector3.right : Vector3.left;
            return direction.z > 0f ? Vector3.forward : Vector3.back;
        }

        /// <summary>Next axis in <see cref="All"/> after the one closest to <paramref name="current"/>.</summary>
        public static Vector3 Next(Vector3 current)
        {
            Vector3 snapped = Snap(current);
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i] == snapped) return All[(i + 1) % All.Length];
            }
            return Vector3.down;
        }

        /// <summary>
        /// Rotates <paramref name="rotation"/> by at most <paramref name="maxDegrees"/> so that its up axis moves toward
        /// <paramref name="targetUp"/>, using the minimal rotation (heading is preserved as far as possible).
        /// For a 180° flip the body pitches over its own right axis. maxDegrees &lt;= 0 means "snap instantly".
        /// </summary>
        public static Quaternion RotateUpTowards(Quaternion rotation, Vector3 targetUp, float maxDegrees)
        {
            Vector3 currentUp = rotation * Vector3.up;
            float angle = Vector3.Angle(currentUp, targetUp);
            if (angle < 1e-3f) return rotation;

            Vector3 axis = Vector3.Cross(currentUp, targetUp);
            if (axis.sqrMagnitude < 1e-8f) axis = rotation * Vector3.right; // anti-parallel: pitch over
            axis.Normalize();

            float step = maxDegrees <= 0f ? angle : Mathf.Min(angle, maxDegrees);
            return Quaternion.AngleAxis(step, axis) * rotation;
        }
    }
}
