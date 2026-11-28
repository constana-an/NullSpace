using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>
    /// Ch6 §2.4 box sliding on ice, pure maths (no GameObject; EditMode-testable). Works in a 2D slide plane ⟂ gravity
    /// with basis (u, w): the box footprint is an axis-aligned square there and every ice rectangle is axis-aligned too
    /// (rooms only ever sit at quarter turns, so a shell's rectangles project onto u / w exactly).
    ///
    /// Stop rule (§2.1.2): a sliding box keeps going while its footprint overlaps the union of the ice rectangles by a
    /// positive area; it stops the moment the whole footprint is off the ice, i.e. at "ice edge + one box length" from
    /// where the leading edge left. <see cref="DistanceOnIce"/> computes that distance exactly, so the stop point does not
    /// depend on the frame rate.
    /// </summary>
    public static class IceSlideMath
    {
        /// <summary>Minimum overlap (m, on both axes) that counts as "on the ice" (same as <c>IceRect.EdgeEpsilon</c>).</summary>
        public const float OverlapEpsilon = 1e-4f;

        /// <summary>An axis-aligned rectangle in the slide plane (centre, half extents along u / w).</summary>
        public readonly struct Rect2
        {
            public readonly Vector2 Center, Half;
            public Rect2(Vector2 center, Vector2 half)
            {
                Center = center;
                Half = half;
            }
        }

        /// <summary>The footprint (centre <paramref name="c"/>, half extents <paramref name="h"/>) overlaps
        /// <paramref name="r"/> by more than <see cref="OverlapEpsilon"/> on both axes (touching an edge does not count).</summary>
        public static bool FootprintOverlaps(Vector2 c, Vector2 h, in Rect2 r)
            => r.Half.x + h.x - Mathf.Abs(c.x - r.Center.x) > OverlapEpsilon
               && r.Half.y + h.y - Mathf.Abs(c.y - r.Center.y) > OverlapEpsilon;

        /// <summary>The footprint overlaps any of <paramref name="rects"/>.</summary>
        public static bool FootprintOnIce(Vector2 c, Vector2 h, IReadOnlyList<Rect2> rects)
        {
            if (rects == null) return false;
            for (int i = 0; i < rects.Count; i++)
                if (FootprintOverlaps(c, h, rects[i])) return true;
            return false;
        }

        /// <summary>
        /// How far (m) the footprint can travel along <paramref name="dir"/> (a unit slide-plane axis: ±u or ±w) and still
        /// overlap the union of <paramref name="rects"/>, capped at <paramref name="maxDistance"/>. Rectangles that touch
        /// or overlap along the way chain (a strip made of several pieces, or the ice continuing over a door threshold).
        /// 0 when the footprint is not on ice now.
        /// </summary>
        public static float DistanceOnIce(Vector2 c, Vector2 h, Vector2 dir, IReadOnlyList<Rect2> rects, float maxDistance = float.PositiveInfinity)
        {
            if (rects == null || rects.Count == 0) return 0f;
            int k = Mathf.Abs(dir.x) >= Mathf.Abs(dir.y) ? 0 : 1;
            float sign = Mathf.Sign(k == 0 ? dir.x : dir.y);
            float s = 0f;
            for (int guard = 0; guard <= rects.Count; guard++)
            {
                Vector2 at = c + dir * s;
                float reach = s;
                bool any = false;
                for (int i = 0; i < rects.Count; i++)
                {
                    Rect2 r = rects[i];
                    if (!FootprintOverlaps(at, h, r)) continue;
                    any = true;
                    // The trailing edge reaches the rectangle's far edge (overlap → 0) after this much travel.
                    float exit = sign * (r.Center[k] - at[k]) + r.Half[k] + h[k];
                    reach = Mathf.Max(reach, s + exit);
                }
                if (!any) return Mathf.Min(s, maxDistance);
                if (reach >= maxDistance) return maxDistance;
                if (reach <= s + OverlapEpsilon) return s;
                s = reach - OverlapEpsilon * 0.5f; // just before leaving: a chained rectangle still overlaps there
            }
            return Mathf.Min(s, maxDistance);
        }

        /// <summary>§2.6 / tests: where a box sliding with nothing in the way stops (distance from <paramref name="c"/>).</summary>
        public static float StopDistance(Vector2 c, Vector2 h, Vector2 dir, IReadOnlyList<Rect2> rects)
        {
            float d = DistanceOnIce(c, h, dir, rects);
            return float.IsPositiveInfinity(d) ? d : Mathf.Max(0f, d);
        }

        /// <summary>
        /// The slide direction for a world vector <paramref name="v"/>: its part ⟂ <paramref name="up"/>, snapped onto the
        /// dominant axis of the room (<paramref name="roomRotation"/>'s right / up / forward), unit length. Zero when
        /// <paramref name="v"/> has (almost) no part ⟂ up.
        /// </summary>
        public static Vector3 SnapAxis(Vector3 v, Quaternion roomRotation, Vector3 up)
        {
            Vector3 flat = Vector3.ProjectOnPlane(v, up.normalized);
            if (flat.sqrMagnitude < 1e-8f) return Vector3.zero;
            Vector3 best = Vector3.zero;
            float bestDot = 0f;
            Vector3[] axes = { roomRotation * Vector3.right, roomRotation * Vector3.up, roomRotation * Vector3.forward };
            foreach (Vector3 axis in axes)
            {
                if (Mathf.Abs(Vector3.Dot(axis, up.normalized)) > 0.5f) continue; // the gravity axis
                float d = Vector3.Dot(flat, axis);
                if (Mathf.Abs(d) > Mathf.Abs(bestDot))
                {
                    bestDot = d;
                    best = axis;
                }
            }
            return best == Vector3.zero ? Vector3.zero : (best * Mathf.Sign(bestDot)).normalized;
        }

        /// <summary>
        /// Projects a world rectangle (centre, rotation whose local up is its normal, half size along local x / z) onto
        /// the slide plane with origin <paramref name="origin"/> and basis <paramref name="u"/> / <paramref name="w"/>.
        /// </summary>
        public static Rect2 Project(Vector3 center, Quaternion rotation, Vector2 half, Vector3 origin, Vector3 u, Vector3 w)
        {
            Vector3 lx = rotation * Vector3.right, lz = rotation * Vector3.forward;
            Vector3 d = center - origin;
            return new Rect2(
                new Vector2(Vector3.Dot(d, u), Vector3.Dot(d, w)),
                new Vector2(Mathf.Abs(Vector3.Dot(lx, u)) * half.x + Mathf.Abs(Vector3.Dot(lz, u)) * half.y,
                            Mathf.Abs(Vector3.Dot(lx, w)) * half.x + Mathf.Abs(Vector3.Dot(lz, w)) * half.y));
        }
    }
}
