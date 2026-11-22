using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>
    /// Ch5 §2.3 anamorph (perspective alignment), pure maths, no GameObjects. Ported from the chapter 5 prototype
    /// (<c>Ch5_Proto_Anamorph.md</c>). Alignment is judged on the eye (camera) position and the view direction; the paint
    /// is laid by casting rays from the authored eye point through the figure's outline onto what they hit
    /// (<see cref="RayBox"/>). A figure bound to a room pose is authored in that pose; <see cref="CarryPose"/> moves its
    /// points with the shell.
    /// </summary>
    public static class AnamorphMath
    {
        /// <summary>Default and allowed range of the eye-position tolerance (m), §2.1.1 / §2.2.</summary>
        public const float DefaultPosTolerance = 0.35f, MinPosTolerance = 0.15f, MaxPosTolerance = 0.6f;
        /// <summary>Default and allowed range of the view-angle tolerance (degrees).</summary>
        public const float DefaultAngleTolerance = 12f, MinAngleTolerance = 4f, MaxAngleTolerance = 20f;
        /// <summary>Seconds the view must stay inside the tolerance before the figure becomes real.</summary>
        public const float DefaultHold = 0.5f;
        /// <summary>Where the paint starts to warm up (§2.1.2): 3 m / 40°.</summary>
        public const float GlowRadius = 3f, GlowAngle = 40f;
        /// <summary>§2.1.5: brightness cap of a pose-bound figure while its room is in another pose.</summary>
        public const float WrongPoseBrightnessCap = 0.25f;
        /// <summary>§2.1.3 "timed" material: seconds a figure stays real after the view leaves the tolerance, and the final blink.</summary>
        public const float TimedLinger = 2.5f, TimedBlink = 1.2f;

        /// <summary>Distance (m) and angle (deg) between the current view and the authored one.</summary>
        public static void ViewError(Vector3 eye, Vector3 forward, Vector3 targetEye, Vector3 targetForward,
            out float distance, out float angle)
        {
            distance = Vector3.Distance(eye, targetEye);
            angle = Vector3.Angle(forward, targetForward);
        }

        public static bool IsAligned(float distance, float angle, float posTolerance, float angleTolerance) =>
            distance <= posTolerance && angle <= angleTolerance;

        /// <summary>
        /// 0..1 "warmth" of the paint: 1 inside the tolerance, falling to 0 at <paramref name="glowRadius"/> metres or
        /// <paramref name="glowAngle"/> degrees. Both factors multiply, so it only gets warm when both are close.
        /// </summary>
        public static float Closeness(float distance, float angle, float posTolerance, float angleTolerance,
            float glowRadius = GlowRadius, float glowAngle = GlowAngle)
        {
            float d = Mathf.InverseLerp(glowRadius, posTolerance, distance);
            float a = Mathf.InverseLerp(glowAngle, angleTolerance, angle);
            return Mathf.Clamp01(d) * Mathf.Clamp01(a);
        }

        /// <summary>§2.1.5: the paint's brightness; a pose-bound figure in the wrong pose never exceeds the cap.</summary>
        public static float Brightness(float closeness, bool poseMatches) =>
            poseMatches ? Mathf.Clamp01(closeness) : Mathf.Min(Mathf.Clamp01(closeness), WrongPoseBrightnessCap);

        /// <summary>
        /// Where a point authored with the shell in <paramref name="authoredPose"/> is while the shell is in
        /// <paramref name="currentPose"/>; both rotations are about the cell centre <paramref name="pivot"/> (world).
        /// </summary>
        public static Vector3 CarryPose(Vector3 pivot, Quaternion authoredPose, Quaternion currentPose, Vector3 authoredPoint) =>
            pivot + currentPose * (Quaternion.Inverse(authoredPose) * (authoredPoint - pivot));

        /// <summary>A direction authored in <paramref name="authoredPose"/>, seen with the shell in <paramref name="currentPose"/>.</summary>
        public static Vector3 CarryPoseDirection(Quaternion authoredPose, Quaternion currentPose, Vector3 authoredDirection) =>
            currentPose * (Quaternion.Inverse(authoredPose) * authoredDirection);

        /// <summary>
        /// Ray against an oriented box given in the box's local space (<paramref name="center"/>, <paramref name="size"/>).
        /// <paramref name="localOrigin"/> / <paramref name="localDir"/> are in that same space. Returns the entry
        /// parameter t (> 0) and the local outward normal of the face hit. A ray starting inside reports no hit.
        /// </summary>
        public static bool RayBox(Vector3 localOrigin, Vector3 localDir, Vector3 center, Vector3 size, out float t,
            out Vector3 localNormal)
        {
            t = 0f;
            localNormal = Vector3.zero;
            Vector3 min = center - size * 0.5f, max = center + size * 0.5f;
            float tNear = float.NegativeInfinity, tFar = float.PositiveInfinity;
            int axisNear = -1;
            float signNear = 0f;
            for (int i = 0; i < 3; i++)
            {
                float o = localOrigin[i], d = localDir[i];
                if (Mathf.Abs(d) < 1e-9f)
                {
                    if (o < min[i] || o > max[i]) return false;
                    continue;
                }
                float t1 = (min[i] - o) / d, t2 = (max[i] - o) / d;
                float sign = -1f;
                if (t1 > t2)
                {
                    (t1, t2) = (t2, t1);
                    sign = 1f;
                }
                if (t1 > tNear)
                {
                    tNear = t1;
                    axisNear = i;
                    signNear = sign;
                }
                if (t2 < tFar) tFar = t2;
                if (tNear > tFar) return false;
            }
            if (axisNear < 0 || tNear <= 1e-5f) return false; // inside, or behind the origin
            t = tNear;
            localNormal[axisNear] = signNear;
            return true;
        }

        /// <summary>
        /// The outline of a square door frame as stroke rectangles (origin, along, across), in the plane spanned by
        /// <paramref name="right"/> and <paramref name="up"/> with the opening's sill centre at <paramref name="sill"/>.
        /// Bars sit just outside the opening: two jambs, a lintel and a thin threshold.
        /// </summary>
        public static (Vector3 origin, Vector3 along, Vector3 across)[] DoorFrameStrokes(Vector3 sill, Vector3 right,
            Vector3 up, float opening, float bar)
        {
            float h = opening * 0.5f;
            return new[]
            {
                (sill - right * (h + bar), up * (opening + bar), right * bar),               // left jamb
                (sill + right * h, up * (opening + bar), right * bar),                       // right jamb
                (sill - right * h + up * opening, right * opening, up * bar),                // lintel
                (sill - right * (h + bar), right * (opening + 2f * bar), up * (bar * 0.4f)), // threshold
            };
        }

        /// <summary>
        /// A plank bridge between <paramref name="from"/> and <paramref name="to"/> (top centre line) as strokes in its top
        /// plane: the two long edges and a cross plank every <paramref name="plankStep"/> metres.
        /// </summary>
        public static (Vector3 origin, Vector3 along, Vector3 across)[] BridgeStrokes(Vector3 from, Vector3 to,
            Vector3 up, float width, float bar, float plankStep)
        {
            Vector3 along = to - from;
            Vector3 side = Vector3.Cross(up, along).normalized;
            float half = width * 0.5f;
            var strokes = new List<(Vector3, Vector3, Vector3)>
            {
                (from - side * half, along, side * bar),
                (from + side * (half - bar), along, side * bar),
            };
            int planks = Mathf.Max(1, Mathf.RoundToInt(along.magnitude / plankStep));
            for (int i = 0; i <= planks; i++)
            {
                Vector3 c = from + along * ((float)i / planks) - along.normalized * (bar * 0.5f * (i == planks ? 2f : i == 0 ? 0f : 1f));
                strokes.Add((c - side * half, side * width, along.normalized * bar));
            }
            return strokes.ToArray();
        }
    }
}
