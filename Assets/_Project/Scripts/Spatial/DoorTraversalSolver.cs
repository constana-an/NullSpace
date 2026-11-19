using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>v1.1 §2.2: a door's category in the world, judged from its outward normal and the cell gravity.</summary>
    public enum DoorCategory
    {
        Wall,
        /// <summary>Opening in the floor: walk onto it and fall in.</summary>
        Floor,
        /// <summary>Opening in the ceiling: arrival only in the prototype.</summary>
        Ceiling
    }

    /// <summary>The four classes the puzzles talk about (§5.2): which doors you can leave through.</summary>
    public enum DoorClass
    {
        /// <summary>Wall door with its sill within reach (≤ 1.0 m). Departure and arrival.</summary>
        LowWall,
        /// <summary>Wall door with its sill out of reach. Arrival only (you walk out and drop).</summary>
        HighWall,
        /// <summary>Departure (fall in) and arrival (stand on it).</summary>
        FloorHatch,
        /// <summary>Arrival only (drop in from above).</summary>
        CeilingHatch
    }

    /// <summary>
    /// A door opening in world space at this moment (§2.1). Built from the socket transform, so after a ROTATE it
    /// reflects the new pose: category and threshold change with it.
    /// </summary>
    public readonly struct DoorFrame
    {
        /// <summary>Opening centre on the wall/slab centre plane (the trigger plane).</summary>
        public readonly Vector3 Center;
        /// <summary>forward = n (out of the room), up = u (sill → lintel).</summary>
        public readonly Quaternion Rotation;
        public readonly float Width;
        public readonly float Height;
        /// <summary>Wall/slab thickness: the inner face is Thickness/2 inside the centre plane.</summary>
        public readonly float Thickness;
        /// <summary>Cell gravity direction of the room the door belongs to (unit, world).</summary>
        public readonly Vector3 Gravity;
        /// <summary>Any point on the room's current floor plane (interior face, along gravity).</summary>
        public readonly Vector3 FloorPoint;

        public DoorFrame(Vector3 center, Quaternion rotation, float width, float height, float thickness,
            Vector3 gravity, Vector3 floorPoint)
        {
            Center = center;
            Rotation = rotation;
            Width = width;
            Height = height;
            Thickness = thickness;
            Gravity = gravity.normalized;
            FloorPoint = floorPoint;
        }

        public Vector3 Normal => Rotation * Vector3.forward;
        public Vector3 Up => Rotation * Vector3.up;
        public Vector3 Right => Rotation * Vector3.right;
        public Vector3 InnerCenter => Center - Normal * (Thickness * 0.5f);

        /// <summary>Half the opening's extent along gravity (1.1 m for a 2.2 m square in any 90° pose).</summary>
        public float VerticalHalfExtent =>
            Mathf.Abs(Vector3.Dot(Right, Gravity)) * Width * 0.5f + Mathf.Abs(Vector3.Dot(Up, Gravity)) * Height * 0.5f;

        /// <summary>The opening's lowest point along gravity.</summary>
        public Vector3 LowestPoint => Center + Gravity * VerticalHalfExtent;

        public DoorCategory Category => DoorTraversalSolver.Categorize(Normal, Gravity);

        /// <summary>§2.2: height of the opening's lowest edge above the room floor, along −gravity.</summary>
        public float Threshold => Vector3.Dot(LowestPoint - FloorPoint, -Gravity);

        public DoorClass Class
        {
            get
            {
                switch (Category)
                {
                    case DoorCategory.Floor: return DoorClass.FloorHatch;
                    case DoorCategory.Ceiling: return DoorClass.CeilingHatch;
                    default:
                        return Threshold <= DoorTraversalSolver.MaxReachableThreshold ? DoorClass.LowWall : DoorClass.HighWall;
                }
            }
        }
    }

    /// <summary>The player (or a movable object) at the moment it crosses a door.</summary>
    public struct TraversalBody
    {
        /// <summary>Capsule centre.</summary>
        public Vector3 Position;
        public Vector3 Up;
        /// <summary>Heading, perpendicular to <see cref="Up"/>.</summary>
        public Vector3 Forward;
        /// <summary>Camera pitch, positive = looking down (PlayerCamera convention).</summary>
        public float PitchDegrees;
        public Vector3 Velocity;
        public float Radius;
        public float Height;
    }

    public struct TraversalResult
    {
        public Vector3 Position;
        /// <summary>Always −g of the target cell.</summary>
        public Vector3 Up;
        public Vector3 Forward;
        public float PitchDegrees;
        public Vector3 Velocity;
        /// <summary>§2.4 step 2: the rigid mapping already agrees with the target gravity (seamless).</summary>
        public bool Compatible;
        public DoorCategory ExitCategory;
    }

    public enum TraversalRejection
    {
        None,
        /// <summary>§2.3: something fixed occupies the exit box inside the target door.</summary>
        ExitBlocked
    }

    /// <summary>
    /// GDD v1.1 §2 door traversal, pure maths (§2.6: no GameObjects, so it is unit-testable):
    ///  1. rigid map M = L_tgt · Flip(180° about u) · L_src⁻¹;
    ///  2. compatible if M carries the source gravity onto the target gravity → keep everything;
    ///  3. otherwise "gravity first": up = −g_tgt, yaw from the mapped view (fallbacks), pitch 0 (−35° look-down for
    ///     ceiling exits), position clamped into the opening and placed by exit category, speed redirected and capped.
    /// </summary>
    public static class DoorTraversalSolver
    {
        public const float MaxReachableThreshold = 1.0f;
        public const float CompatibleDot = 0.99f;
        public const float YawFallbackLength = 0.3f;
        public const float WallExitDepth = 0.15f;
        public const float CeilingExitGap = 0.15f;
        public const float CeilingExitPitch = 35f;
        /// <summary>SYS-25 / Levels_v0.2 §0.3 D4: only a long recursive fall reaches this cap (walk-in ≈ 4.5, jump-in ≈ 6.46).</summary>
        public const float WallExitMaxSpeed = 8f;
        public const float CeilingExitMaxSpeed = 20f;
        public const float ExitBoxDepth = 1.0f;
        const float Skin = 0.01f;

        static readonly Quaternion s_Flip = Quaternion.AngleAxis(180f, Vector3.up);

        public static DoorCategory Categorize(Vector3 normal, Vector3 gravity)
        {
            float d = Vector3.Dot(normal.normalized, gravity.normalized);
            if (d > 0.5f) return DoorCategory.Floor;
            if (d < -0.5f) return DoorCategory.Ceiling;
            return DoorCategory.Wall;
        }

        /// <summary>The rotation part of the rigid map (§2.4 step 1).</summary>
        public static Quaternion RigidRotation(in DoorFrame source, in DoorFrame target)
        {
            return target.Rotation * s_Flip * Quaternion.Inverse(source.Rotation);
        }

        public static Vector3 RigidPoint(in DoorFrame source, in DoorFrame target, Vector3 point)
        {
            return target.Center + RigidRotation(source, target) * (point - source.Center);
        }

        /// <summary>§2.4 step 2.</summary>
        public static bool IsCompatible(in DoorFrame source, in DoorFrame target)
        {
            return Vector3.Dot(RigidRotation(source, target) * source.Gravity, target.Gravity) > CompatibleDot;
        }

        /// <summary>
        /// §2.3 trigger: the body centre went from inside (behind the plane) to on/after it, through the opening shrunk
        /// by the radius, while moving outward.
        /// </summary>
        public static bool HasCrossed(in DoorFrame door, Vector3 previous, Vector3 current, Vector3 velocity, float radius)
            => HasCrossed(door, previous, current, velocity, radius, Vector3.zero);

        /// <summary>
        /// True when the door's plane is (near-)perpendicular to the body's up: a floor or ceiling hatch for this body.
        /// Issues #39: such crossings test the opening on the capsule axis without the radius margin.
        /// </summary>
        public static bool IsHatchFor(in DoorFrame door, Vector3 bodyUp) => Mathf.Abs(Vector3.Dot(door.Normal, bodyUp)) > 0.5f;

        /// <summary>
        /// Step 1 seamless trigger: the plane test on one body point (the eye: <paramref name="previous"/> →
        /// <paramref name="current"/>), the opening test on another (<paramref name="openingOffset"/> from it, e.g. the
        /// capsule centre). For a wall door the two points are at the same depth, so the crossing instant is the same;
        /// testing the opening on the centre keeps a jump through the door from being refused because the eye is high in
        /// the opening.
        /// </summary>
        public static bool HasCrossed(in DoorFrame door, Vector3 previous, Vector3 current, Vector3 velocity, float radius,
            Vector3 openingOffset)
        {
            Vector3 n = door.Normal;
            float before = Vector3.Dot(previous - door.Center, n);
            float after = Vector3.Dot(current - door.Center, n);
            if (!(before < 0f && after >= 0f)) return false;
            if (Vector3.Dot(velocity, n) <= 0f) return false;

            float t = before / (before - after);
            Vector3 hit = Vector3.Lerp(previous, current, t) + openingOffset - door.Center;
            float margin = Mathf.Max(0f, radius - OpeningTolerance);
            return Mathf.Abs(Vector3.Dot(hit, door.Right)) <= door.Width * 0.5f - margin
                   && Mathf.Abs(Vector3.Dot(hit, door.Up)) <= door.Height * 0.5f - margin;
        }

        /// <summary>
        /// The opening test is shrunk by the radius minus this. The motor casts a capsule half a skin (1 cm) thinner
        /// than its radius, so a body sliding along a jamb has its centre up to 1 cm closer to the frame than
        /// "half width − radius": crossing there used to be refused, and with a linked (collider-less) membrane the
        /// body walked on through the wall into the void (chapter 4 Q1, playtest 2026-11-19: centre at 0.76 m vs 0.75).
        /// 5 cm covers the skin with room to spare; a centre further out than that is inside the frame's collider.
        /// </summary>
        public const float OpeningTolerance = 0.05f;

        /// <summary>
        /// Shortest distance from the segment a–b (a capsule axis) to the opening rectangle, sampled. Used for
        /// re-arming: a body counts as "away from the door" once it is clear of the opening itself.
        /// </summary>
        public static float DistanceToOpening(in DoorFrame door, Vector3 a, Vector3 b)
        {
            const int Samples = 6;
            float best = float.PositiveInfinity;
            for (int i = 0; i <= Samples; i++)
            {
                Vector3 local = Vector3.Lerp(a, b, i / (float)Samples) - door.Center;
                float dx = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(local, door.Right)) - door.Width * 0.5f);
                float dy = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(local, door.Up)) - door.Height * 0.5f);
                float dz = Vector3.Dot(local, door.Normal);
                best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dy * dy + dz * dz));
            }
            return best;
        }

        /// <summary>§2.3 exit box: 2.2 × 2.2 × 1.0 m just inside the target door.</summary>
        public static void GetExitBox(in DoorFrame target, out Vector3 center, out Vector3 halfExtents, out Quaternion rotation)
        {
            center = target.InnerCenter - target.Normal * (ExitBoxDepth * 0.5f);
            halfExtents = new Vector3(target.Width * 0.5f, target.Height * 0.5f, ExitBoxDepth * 0.5f);
            rotation = target.Rotation;
        }

        /// <param name="isExitBlocked">Box test (centre, half extents, rotation) against the target room's fixtures;
        /// null = never blocked.</param>
        public static TraversalRejection TrySolve(in DoorFrame source, in DoorFrame target, in TraversalBody body,
            Func<Vector3, Vector3, Quaternion, bool> isExitBlocked, out TraversalResult result)
        {
            result = default;
            if (isExitBlocked != null)
            {
                GetExitBox(target, out Vector3 c, out Vector3 h, out Quaternion r);
                if (isExitBlocked(c, h, r)) return TraversalRejection.ExitBlocked;
            }
            result = Solve(source, target, body);
            return TraversalRejection.None;
        }

        public static TraversalResult Solve(in DoorFrame source, in DoorFrame target, in TraversalBody body)
        {
            Quaternion rigid = RigidRotation(source, target);
            Vector3 g = target.Gravity;
            Vector3 up = -g;
            Vector3 mappedPosition = target.Center + rigid * (body.Position - source.Center);
            Vector3 mappedLook = rigid * LookDirection(body.Up, body.Forward, body.PitchDegrees);
            var result = new TraversalResult { Up = up, ExitCategory = target.Category };
            Vector3 fallback = HorizontalFallback(target, up);

            if (IsCompatible(source, target))
            {
                result.Compatible = true;
                result.Position = mappedPosition;
                result.Velocity = rigid * body.Velocity;
                Decompose(mappedLook, up, fallback, out result.Forward, out result.PitchDegrees);
                return result;
            }

            // --- Gravity first (§2.4 step 3) ---
            Vector3 heading = Vector3.ProjectOnPlane(mappedLook, up);
            result.Forward = heading.magnitude >= YawFallbackLength ? heading.normalized : fallback;
            result.PitchDegrees = result.ExitCategory == DoorCategory.Ceiling ? CeilingExitPitch : 0f;

            // Lateral offset: the rigid result's component in the door plane, kept inside the opening.
            Vector3 offset = mappedPosition - target.Center;
            float lateralLimitR = Mathf.Max(0f, target.Width * 0.5f - body.Radius);
            float lateralLimitU = Mathf.Max(0f, target.Height * 0.5f - body.Radius);
            float a = Mathf.Clamp(Vector3.Dot(offset, target.Right), -lateralLimitR, lateralLimitR);
            float b = Mathf.Clamp(Vector3.Dot(offset, target.Up), -lateralLimitU, lateralLimitU);
            Vector3 inner = target.InnerCenter + target.Right * a + target.Up * b;
            Vector3 inward = -target.Normal;
            float halfHeight = body.Height * 0.5f;

            switch (result.ExitCategory)
            {
                case DoorCategory.Wall:
                {
                    Vector3 p = inner + inward * (body.Radius + WallExitDepth);
                    // Feet no lower than the sill; head inside the opening when there is room for it.
                    float height = Vector3.Dot(p - target.LowestPoint, up);
                    float min = halfHeight + Skin;
                    float max = Mathf.Max(min, 2f * target.VerticalHalfExtent - halfHeight);
                    p += up * (Mathf.Clamp(height, min, max) - height);
                    result.Position = p;
                    break;
                }
                case DoorCategory.Floor:
                    // Standing on the hatch (its membrane is solid while the socket is disarmed).
                    result.Position = inner + inward * (halfHeight + Skin);
                    break;
                default:
                    result.Position = inner + inward * (halfHeight + CeilingExitGap);
                    break;
            }

            float speed = Mathf.Max(0f, Vector3.Dot(body.Velocity, source.Normal));
            switch (result.ExitCategory)
            {
                case DoorCategory.Wall:
                    result.Velocity = Vector3.ProjectOnPlane(inward, g).normalized * Mathf.Min(speed, WallExitMaxSpeed);
                    break;
                case DoorCategory.Floor:
                    result.Velocity = Vector3.zero;
                    break;
                default:
                    result.Velocity = g * Mathf.Min(speed, CeilingExitMaxSpeed);
                    break;
            }
            return result;
        }

        /// <summary>World view direction from heading and pitch (positive pitch looks down).</summary>
        public static Vector3 LookDirection(Vector3 up, Vector3 forward, float pitchDegrees)
        {
            Vector3 right = Vector3.Cross(up, forward).normalized;
            return Quaternion.AngleAxis(pitchDegrees, right) * forward.normalized;
        }

        static void Decompose(Vector3 look, Vector3 up, Vector3 fallback, out Vector3 forward, out float pitch)
        {
            look.Normalize();
            Vector3 heading = Vector3.ProjectOnPlane(look, up);
            forward = heading.sqrMagnitude > 1e-6f ? heading.normalized : fallback;
            pitch = -Mathf.Asin(Mathf.Clamp(Vector3.Dot(look, up), -1f, 1f)) * Mathf.Rad2Deg;
        }

        /// <summary>§2.4: the target's u in the horizontal plane (hatches carry a heading in their data); for an
        /// upright wall door (u ∥ up) the direction into the room.</summary>
        static Vector3 HorizontalFallback(in DoorFrame target, Vector3 up)
        {
            foreach (Vector3 candidate in new[] { target.Up, -target.Normal, target.Right })
            {
                Vector3 h = Vector3.ProjectOnPlane(candidate, up);
                if (h.sqrMagnitude > 1e-4f) return h.normalized;
            }
            return Vector3.Cross(up, Vector3.right).normalized;
        }
    }

    /// <summary>
    /// §2.3 re-arming: the socket a body just came out of ignores it until the body is more than
    /// <see cref="RearmDistance"/> from the opening, so stepping out never bounces straight back in.
    /// </summary>
    public sealed class DoorArming
    {
        public const float RearmDistance = 1.0f;

        readonly HashSet<string> m_Disarmed = new HashSet<string>();
        readonly List<string> m_Scratch = new List<string>();

        public IReadOnlyCollection<string> Disarmed => m_Disarmed;

        public bool IsArmed(string socketId) => !m_Disarmed.Contains(socketId);

        public void Disarm(string socketId) => m_Disarmed.Add(socketId);

        public void Clear() => m_Disarmed.Clear();

        /// <summary>Re-arms every disarmed socket whose opening centre is farther than 1 m from the body.</summary>
        public void Update(Func<string, float> distanceToOpening)
        {
            m_Scratch.Clear();
            foreach (string id in m_Disarmed)
                if (distanceToOpening(id) > RearmDistance) m_Scratch.Add(id);
            foreach (string id in m_Scratch) m_Disarmed.Remove(id);
        }
    }
}
