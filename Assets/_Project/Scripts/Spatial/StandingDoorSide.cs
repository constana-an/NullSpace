using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>Which face of a standing door a body is on (Ch6 §3.4).</summary>
    public enum StandingDoorFace
    {
        /// <summary>The side the front face looks at (+facing).</summary>
        Front,
        /// <summary>The side the back face looks at (−facing).</summary>
        Back
    }

    /// <summary>
    /// The geometry <see cref="StandingDoorSide"/> needs, in world space: the sill midpoint on the centre plane, the
    /// unit normal towards the front side (+facing), the door's up, and the clear opening.
    /// </summary>
    public readonly struct StandingDoorPlane
    {
        public readonly Vector3 Sill;
        public readonly Vector3 FrontNormal;
        public readonly Vector3 Up;
        public readonly float Width;
        public readonly float Height;

        public StandingDoorPlane(Vector3 sill, Vector3 frontNormal, Vector3 up, float width, float height)
        {
            Sill = sill;
            FrontNormal = frontNormal.normalized;
            Up = up.normalized;
            Width = width;
            Height = height;
        }

        /// <summary>Signed distance of <paramref name="point"/> from the centre plane (positive = front side).</summary>
        public float SignedDistance(Vector3 point) => Vector3.Dot(point - Sill, FrontNormal);

        /// <summary>
        /// The point is within the opening rectangle grown by <paramref name="radius"/> (across: |x| &lt; W/2 + r; along up:
        /// −r &lt; y &lt; H + r), ignoring the distance from the plane.
        /// </summary>
        public bool WithinOpening(Vector3 point, float radius)
        {
            Vector3 d = point - Sill;
            Vector3 right = Vector3.Cross(Up, FrontNormal);
            float across = Vector3.Dot(d, right), along = Vector3.Dot(d, Up);
            return Mathf.Abs(across) < Width * 0.5f + radius && along > -radius && along < Height + radius;
        }
    }

    /// <summary>
    /// Ch6 §3.4 side tracking for a standing door (pure; no GameObject). A body keeps its side while its centre passes
    /// the centre plane <b>through</b> the opening: that crossing is a traversal (the body leaves through the face of the
    /// side it came from, or is put back if the exit is blocked), never a change of side. It changes side when its centre
    /// crosses the plane <b>outside</b> the opening (walking round the door), with <see cref="Hysteresis"/> metres of
    /// dead band, or when it is found clearly on the other side (|distance| ≥ radius + <see cref="TeleportMargin"/>):
    /// only a teleport (reset, checkpoint, arrival elsewhere) gets a body there without crossing the plane, because a
    /// body moving through the opening is traversed the moment its centre crosses. Arrivals through a face set the side
    /// explicitly (<see cref="ArrivalSide"/>), since the rigid map puts the body right next to the plane.
    /// </summary>
    public static class StandingDoorSide
    {
        /// <summary>Dead band around the centre plane (metres): inside it the side never changes.</summary>
        public const float Hysteresis = 0.05f;

        /// <summary>Beyond radius + this from the plane, the body's side is simply where it is.</summary>
        public const float TeleportMargin = 0.25f;

        /// <summary>The side a body is on for <paramref name="distance"/> (positive = front), ignoring history.</summary>
        public static StandingDoorFace Of(float distance) => distance >= 0f ? StandingDoorFace.Front : StandingDoorFace.Back;

        public static StandingDoorFace Update(StandingDoorFace previous, Vector3 center, in StandingDoorPlane plane, float radius)
        {
            float distance = plane.SignedDistance(center);
            if (Mathf.Abs(distance) <= Hysteresis) return previous;
            StandingDoorFace now = Of(distance);
            if (now == previous) return previous;
            if (!plane.WithinOpening(center, radius)) return now;
            return Mathf.Abs(distance) >= radius + TeleportMargin ? now : previous;
        }

        /// <summary>
        /// The side a body arrives on when it comes out of <paramref name="face"/> (it walks out away from the face's
        /// forward): out of the front face = front side.
        /// </summary>
        public static StandingDoorFace ArrivalSide(StandingDoorFace face) => face;

        /// <summary>The other face.</summary>
        public static StandingDoorFace Other(StandingDoorFace face) =>
            face == StandingDoorFace.Front ? StandingDoorFace.Back : StandingDoorFace.Front;

        /// <summary>
        /// §3.4 collider rule: the far face's membrane collider is enabled only while the near face is solid as well
        /// (so an open near face lets the body through the plane until it is traversed). The near face's is always on.
        /// </summary>
        public static bool FarColliderEnabled(bool nearSolid) => nearSolid;
    }
}
