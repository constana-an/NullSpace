using System.Collections.Generic;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 §2.3 / §2.4 one ice rectangle in world space (pure geometry, no GameObject): a plane patch at
    /// <see cref="Center"/> whose local up (<see cref="Normal"/>, pointing into the room) is <see cref="Rotation"/>·up and
    /// whose half extents along its local x / z are <see cref="HalfSize"/>. Shared by box sliding (W2) and player
    /// sliding (W2p); frozen in P0.
    /// </summary>
    public readonly struct IceRect
    {
        /// <summary>How far (m) a point or a box bottom may sit from the plane and still be "on" it.</summary>
        public const float PlaneTolerance = 0.1f;
        /// <summary>Minimum normal · up for the patch to count as ground (same 0.7 as the motors' ground test).</summary>
        public const float MinGroundDot = 0.7f;
        /// <summary>Edge slack for points (m) and the minimum footprint overlap that counts as touching (m).</summary>
        public const float EdgeEpsilon = 1e-4f;

        public readonly Vector3 Center;
        public readonly Quaternion Rotation;
        public readonly Vector2 HalfSize;

        public IceRect(Vector3 center, Quaternion rotation, Vector2 halfSize)
        {
            Center = center;
            Rotation = rotation;
            HalfSize = halfSize;
        }

        /// <summary>The patch's surface normal (world, into the room).</summary>
        public Vector3 Normal => Rotation * Vector3.up;

        /// <summary>The patch is ground for a body whose up is <paramref name="up"/>.</summary>
        public bool FacesUp(Vector3 up) => Vector3.Dot(Normal, up.normalized) > MinGroundDot;

        /// <summary>
        /// <paramref name="point"/> (e.g. a ground-probe hit) lies on the patch: within <see cref="PlaneTolerance"/> of
        /// the plane, inside the rectangle (edges included), and the patch faces <paramref name="up"/>.
        /// </summary>
        public bool Contains(Vector3 point, Vector3 up)
        {
            if (!FacesUp(up)) return false;
            Vector3 local = Quaternion.Inverse(Rotation) * (point - Center);
            return Mathf.Abs(local.y) <= PlaneTolerance
                   && Mathf.Abs(local.x) <= HalfSize.x + EdgeEpsilon
                   && Mathf.Abs(local.z) <= HalfSize.y + EdgeEpsilon;
        }

        /// <summary>
        /// The bottom of a box (centre, half extents, orientation; world) rests on the patch and its footprint overlaps
        /// the rectangle by a positive area: the bottom face is within <see cref="PlaneTolerance"/> of the plane and the
        /// projected footprint overlaps by more than <see cref="EdgeEpsilon"/> on both in-plane axes (touching an edge
        /// does not count).
        /// </summary>
        public bool Overlaps(Vector3 boxCenter, Vector3 halfExtents, Quaternion boxRotation, Vector3 up)
        {
            if (!FacesUp(up)) return false;
            Quaternion inverse = Quaternion.Inverse(Rotation);
            Vector3 local = inverse * (boxCenter - Center);
            Vector3 ex = Extent(inverse * boxRotation, halfExtents);
            float bottom = local.y - ex.y;
            if (Mathf.Abs(bottom) > PlaneTolerance) return false;
            return HalfSize.x + ex.x - Mathf.Abs(local.x) > EdgeEpsilon
                   && HalfSize.y + ex.z - Mathf.Abs(local.z) > EdgeEpsilon;
        }

        /// <summary>Half extents, along the patch's local axes, of a box rotated by <paramref name="relative"/>.</summary>
        static Vector3 Extent(Quaternion relative, Vector3 half)
        {
            Vector3 ax = relative * Vector3.right, ay = relative * Vector3.up, az = relative * Vector3.forward;
            return new Vector3(
                Mathf.Abs(ax.x) * half.x + Mathf.Abs(ay.x) * half.y + Mathf.Abs(az.x) * half.z,
                Mathf.Abs(ax.y) * half.x + Mathf.Abs(ay.y) * half.y + Mathf.Abs(az.y) * half.z,
                Mathf.Abs(ax.z) * half.x + Mathf.Abs(ay.z) * half.y + Mathf.Abs(az.z) * half.z);
        }

        /// <summary>
        /// Room-local pose of an authored ice floor (§2.3): the centre snapped onto the inner surface of its face, the
        /// rotation taking up to the face's inward normal, and the rectangle's half size along that local x / z.
        /// </summary>
        public static IceRect LocalFor(RoomLayout room, IceFloorLayout floor)
        {
            WallSide side = floor.FaceSide;
            Vector3 outward = FaceGeometry.Normal(side);
            Vector3 inward = -outward;
            Vector3 plane = FaceGeometry.InnerCenter(room, side);
            Vector3 center = floor.center + outward * Vector3.Dot(plane - floor.center, outward);
            Quaternion rotation = side == WallSide.Ceiling
                ? Quaternion.AngleAxis(180f, Vector3.right) // FromToRotation(up, down) picks an arbitrary axis
                : Quaternion.FromToRotation(Vector3.up, inward);
            Vector3 lx = rotation * Vector3.right, lz = rotation * Vector3.forward;
            Vector2 half = new Vector2(Mathf.Abs(Vector3.Dot(lx, floor.size)), Mathf.Abs(Vector3.Dot(lz, floor.size))) * 0.5f;
            return new IceRect(center, rotation, half);
        }
    }

    /// <summary>
    /// Ch6 §2.4 one ice floor in the scene: lives on the room shell (<c>InteractionPoints/IceSurface_&lt;id&gt;</c>, posed so
    /// its local up is the face's inward normal), so it turns with ROTATE. No collider; the renderer is the separate
    /// <c>Geometry/IceFloor_&lt;id&gt;</c>. Registers itself with <see cref="IceSurfaces"/> while enabled.
    /// </summary>
    public sealed class IceSurface : MonoBehaviour
    {
        public const string ObjectPrefix = "IceSurface_";
        public const string RendererPrefix = "IceFloor_";

        [SerializeField] string id;
        [SerializeField] Vector2 size;

        public string Id => id;
        /// <summary>Rectangle size (m) along the object's local x / z.</summary>
        public Vector2 Size => size;

        /// <summary>Called by the level generator (edit mode) or tests.</summary>
        public void Configure(string surfaceId, Vector2 rectSize)
        {
            id = surfaceId;
            size = rectSize;
        }

        /// <summary>The rectangle in world space now (follows the shell's pose and scale).</summary>
        public IceRect WorldRect
        {
            get
            {
                Vector3 s = transform.lossyScale;
                return new IceRect(transform.position, transform.rotation,
                    new Vector2(Mathf.Abs(s.x) * size.x, Mathf.Abs(s.z) * size.y) * 0.5f);
            }
        }

        void OnEnable() => IceSurfaces.Register(this);
        void OnDisable() => IceSurfaces.Unregister(this);
    }

    /// <summary>
    /// Ch6 §2.4 registry of the live <see cref="IceSurface"/>s (signatures frozen in P0; W2 / W2p consume them).
    /// Levels without ice floors register nothing, so every query is false and nothing changes.
    /// </summary>
    public static class IceSurfaces
    {
        static readonly List<IceSurface> s_All = new List<IceSurface>();

        public static IReadOnlyList<IceSurface> All => s_All;

        /// <summary>Called by <see cref="IceSurface"/> on enable (public for edit-mode tests, where OnEnable does not run).</summary>
        public static void Register(IceSurface surface)
        {
            if (surface != null && !s_All.Contains(surface)) s_All.Add(surface);
        }

        public static void Unregister(IceSurface surface) => s_All.Remove(surface);

        /// <summary>
        /// <paramref name="point"/> (a ground hit, world) lies on an ice floor that is ground for a body whose up is
        /// <paramref name="up"/> (§2.4b: normal · up &gt; 0.7).
        /// </summary>
        public static bool IsIceAt(Vector3 point, Vector3 up)
        {
            foreach (IceSurface surface in s_All)
                if (surface != null && surface.WorldRect.Contains(point, up)) return true;
            return false;
        }

        /// <summary>
        /// The bottom of a box (world centre, half extents, orientation) rests on ice with a positive-area overlap
        /// (§2.1: "脚下的支撑面里还有冰").
        /// </summary>
        public static bool FootprintOnIce(Vector3 center, Vector3 halfExtents, Quaternion rotation, Vector3 up)
        {
            foreach (IceSurface surface in s_All)
                if (surface != null && surface.WorldRect.Overlaps(center, halfExtents, rotation, up)) return true;
            return false;
        }
    }
}
