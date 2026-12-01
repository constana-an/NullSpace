using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>Ch6 P2 §9.5 pure mirror maths of a horizontal water surface (up = +Y in whatever space the caller uses).</summary>
    public static class WaterReflection
    {
        /// <summary>The eye mirrored in the surface: what is seen in the water lies on rays from here.</summary>
        public static Vector3 VirtualEye(Vector3 eye, float surfaceY) => new Vector3(eye.x, 2f * surfaceY - eye.y, eye.z);

        /// <summary>The direction after the bounce.</summary>
        public static Vector3 Reflect(Vector3 direction) => new Vector3(direction.x, -direction.y, direction.z);

        /// <summary>
        /// Where a ray from above meets the surface inside the rectangle (<paramref name="center"/>, half size
        /// <paramref name="halfX"/> × <paramref name="halfZ"/>). False from below / level, looking up, or outside it.
        /// </summary>
        public static bool TryHit(Vector3 eye, Vector3 direction, float surfaceY, Vector3 center, float halfX, float halfZ,
            out Vector3 point, out float distance)
        {
            point = default;
            distance = 0f;
            if (eye.y <= surfaceY || direction.y >= -1e-4f) return false;
            distance = (surfaceY - eye.y) / direction.y;
            point = eye + direction * distance;
            point.y = surfaceY;
            return Mathf.Abs(point.x - center.x) <= halfX && Mathf.Abs(point.z - center.z) <= halfZ;
        }
    }
}
