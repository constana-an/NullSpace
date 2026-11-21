using System;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>
    /// Ch5 §1.3 room scale, pure maths (no GameObjects; EditMode-tested). Ported from the chapter 5 prototype
    /// (<c>Ch5_Proto_RoomScale.md</c>) with only the contract's anchor: a room scales about its <b>floor centre</b> (the
    /// room pivot) and every body's base point is carried along (§1.1.2, "around you"). The prototype's ROOM CENTRE
    /// anchor is not part of the game (§9).
    ///
    /// Everything that a <c>RoomShell</c> answers in shell space (interior containment, the floor point, wall thickness,
    /// door openings) scales uniformly with <see cref="Factor"/>; the helpers below take the authored values and the
    /// factor so the runtime and the validators share one formula.
    /// </summary>
    public static class RoomScaleMath
    {
        /// <summary>Two door openings are "the same size" (a connection between them may open) within this, in metres.</summary>
        public const float SizeTolerance = 0.05f;

        /// <summary>The multiplier of a level: ×½, ×1, ×2.</summary>
        public static float Factor(ScaleLevel level)
        {
            switch (level)
            {
                case ScaleLevel.Half: return 0.5f;
                case ScaleLevel.Double: return 2f;
                default: return 1f;
            }
        }

        /// <summary>Parses a JSON level name (<c>Half | One | Double</c>, case-insensitive). False for anything else.</summary>
        public static bool TryParse(string name, out ScaleLevel level)
        {
            level = ScaleLevel.One;
            if (string.IsNullOrEmpty(name)) return false;
            foreach (ScaleLevel value in (ScaleLevel[])Enum.GetValues(typeof(ScaleLevel)))
                if (string.Equals(name, value.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    level = value;
                    return true;
                }
            return false;
        }

        /// <summary>The level whose factor is nearest to <paramref name="factor"/> on a log scale.</summary>
        public static ScaleLevel Nearest(float factor)
        {
            ScaleLevel best = ScaleLevel.Half;
            foreach (ScaleLevel level in (ScaleLevel[])Enum.GetValues(typeof(ScaleLevel)))
                if (Mathf.Abs(Mathf.Log(Factor(level) / factor)) < Mathf.Abs(Mathf.Log(Factor(best) / factor))) best = level;
            return best;
        }

        /// <summary>A point carried by a uniform scale of <paramref name="ratio"/> about <paramref name="pivot"/>.</summary>
        public static Vector3 Carry(Vector3 pivot, Vector3 point, float ratio) => pivot + (point - pivot) * ratio;

        /// <summary>
        /// The inverse of <see cref="Carry"/>: where a point of the <i>target</i> room is in the room <i>as it is now</i>.
        /// Overlap is invariant under a uniform scale, so testing a body against the target room equals testing the
        /// body mapped by this (and its lengths divided by <paramref name="ratio"/>) against the current colliders.
        /// </summary>
        public static Vector3 ToCurrentFrame(Vector3 pivot, Vector3 targetPoint, float ratio) => pivot + (targetPoint - pivot) / ratio;

        /// <summary>Geometric interpolation of the factor: equal perceived speed whether growing or shrinking.</summary>
        public static float ScaleAt(float from, float to, float t)
        {
            t = Mathf.Clamp01(t);
            return from * Mathf.Pow(to / from, t);
        }

        /// <summary>The animation's smoothstep (§1.1.3).</summary>
        public static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        public static bool SizesMatch(float a, float b) => Mathf.Abs(a - b) <= SizeTolerance;

        /// <summary>§1.1.5 size lock: two openings (world width × height) match when both dimensions match.</summary>
        public static bool OpeningsMatch(Vector2 a, Vector2 b) => SizesMatch(a.x, b.x) && SizesMatch(a.y, b.y);

        /// <summary>The world size of an authored opening (width, height) at <paramref name="factor"/>.</summary>
        public static Vector2 WorldOpening(float width, float height, float factor) => new Vector2(width * factor, height * factor);

        /// <summary>
        /// Room-local interior containment at <paramref name="factor"/> (room-local = the unscaled shell frame, origin
        /// at the floor centre): the scaled interior box grown by <paramref name="margin"/> world metres.
        /// </summary>
        public static bool ContainsLocal(Vector3 localPoint, Vector3 authoredSize, float factor, float margin = 0f)
        {
            Vector3 size = authoredSize * factor;
            Vector3 p = localPoint - new Vector3(0f, size.y * 0.5f, 0f);
            Vector3 half = size * 0.5f + Vector3.one * margin;
            return Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.y) <= half.y && Mathf.Abs(p.z) <= half.z;
        }

        /// <summary>
        /// A world AABB scaled about <paramref name="pivot"/> (the room's floor centre). Used for the ×2 envelope (§1.2):
        /// <c>ScaleBounds(LevelLayout.OuterBounds(room), room.position, 2)</c> includes the scaled wall thickness.
        /// </summary>
        public static Bounds ScaleBounds(Bounds bounds, Vector3 pivot, float factor)
        {
            var scaled = new Bounds();
            scaled.SetMinMax(Carry(pivot, bounds.min, factor), Carry(pivot, bounds.max, factor));
            return scaled;
        }

        /// <summary>
        /// Closest distance from segment [a, b] to an oriented box (centre, rotation, half extents). Used for the
        /// player-vs-box check in the target pose, where neither collider exists yet.
        /// </summary>
        public static float SegmentToBoxDistance(Vector3 a, Vector3 b, Vector3 center, Quaternion rotation, Vector3 half)
        {
            Quaternion inv = Quaternion.Inverse(rotation);
            Vector3 la = inv * (a - center), lb = inv * (b - center);
            float best = float.PositiveInfinity;
            const int Samples = 16;
            for (int i = 0; i <= Samples; i++)
            {
                Vector3 p = Vector3.Lerp(la, lb, i / (float)Samples);
                Vector3 q = new Vector3(Mathf.Clamp(p.x, -half.x, half.x), Mathf.Clamp(p.y, -half.y, half.y), Mathf.Clamp(p.z, -half.z, half.z));
                best = Mathf.Min(best, (p - q).magnitude);
            }
            return best;
        }
    }
}
