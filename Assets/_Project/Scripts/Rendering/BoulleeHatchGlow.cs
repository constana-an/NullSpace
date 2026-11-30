using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 look pass (W3, Ch5_Study_v1 §6): once the drawn hatch is real and lies in the floor, the sunlight that
    /// falls through it lights the hatch's far lip and the top of its far wall, so the lectern cannot hide where the
    /// beam goes. The glow quads are placed from the live door frame (the room turns). Reads state only; no collider.
    /// </summary>
    public sealed class BoulleeHatchGlow : MonoBehaviour
    {
        /// <summary>The lit throat reaches the slab's whole thickness (the film sits at its outer face) plus a little.</summary>
        public const float ExtraDepth = 0.02f;

        [SerializeField] AnamorphFigure figure;
        [SerializeField] RoomShell room;
        [SerializeField] Renderer wall;     // the far wall's lit band, bright at the lip
        [SerializeField] Renderer lip;      // a thin line on the floor along the far edge
        [SerializeField] Renderer side;     // r3: the throat wall the eye sees, a dimmer bounce off the far lip
        [SerializeField] Vector3 eye;       // the figure's eye point (picks which side wall faces the viewer)
        [SerializeField] Vector3 sunTravel = Vector3.forward;
        [SerializeField] float floorHalf = 0.125f;

        public void Configure(AnamorphFigure hatch, RoomShell shell, Renderer wallBand, Renderer lipLine, Vector3 sunDirection, float wallThickness,
            Renderer sideWall = null, Vector3 eyePoint = default)
        {
            side = sideWall;
            eye = eyePoint;
            figure = hatch;
            room = shell;
            wall = wallBand;
            lip = lipLine;
            sunTravel = sunDirection;
            floorHalf = wallThickness * 0.5f;
        }

        /// <summary>The hatch is real and its door faces down.</summary>
        public bool IsOn => figure != null && room != null && figure.IsSolid
            && room.GetDoorFrame(figure.SocketId).Category == DoorCategory.Floor;

        /// <summary>Of the frame's four edge directions, the one the light travels toward (its far side).</summary>
        public static Vector3 FarEdge(Vector3 right, Vector3 up, Vector3 travel)
        {
            Vector3 best = right;
            float d = float.NegativeInfinity;
            foreach (Vector3 e in new[] { right, -right, up, -up })
                if (Vector3.Dot(e, travel) > d) { d = Vector3.Dot(e, travel); best = e; }
            return best;
        }

        /// <summary>Of the two edge directions across <paramref name="far"/>, the one away from the eye: the throat wall
        /// there faces the viewer.</summary>
        public static Vector3 SideAwayFrom(Vector3 far, Vector3 right, Vector3 up, Vector3 centre, Vector3 eyePoint)
        {
            Vector3 a = Mathf.Abs(Vector3.Dot(far, up)) > 0.5f ? right : up;
            return Vector3.Dot(a, eyePoint - centre) > 0f ? -a : a;
        }

        /// <summary>r3: the lit share of the far lip, on the side wall's end: it meets the lit side wall and leaves the part
        /// of the lip next to the white lectern dark, so the two do not read as one white shape.</summary>
        public const float LitShare = 0.6f;

        void LateUpdate()
        {
            bool on = IsOn;
            if (wall != null && wall.enabled != on) wall.enabled = on;
            if (lip != null && lip.enabled != on) lip.enabled = on;
            if (side != null && side.enabled != on) side.enabled = on;
            if (!on) return;
            DoorFrame f = room.GetDoorFrame(figure.SocketId);
            Vector3 e = FarEdge(f.Right, f.Up, sunTravel);
            bool alongUp = Mathf.Abs(Vector3.Dot(e, f.Up)) > 0.5f;
            float half = alongUp ? f.Height * 0.5f : f.Width * 0.5f, across = alongUp ? f.Width : f.Height;
            Vector3 top = f.Center + e * half - f.Normal * floorHalf;       // the far lip, on the floor's top
            float depth = floorHalf * 2f + ExtraDepth;
            Vector3 sideDir = SideAwayFrom(e, f.Right, f.Up, f.Center, eye);
            float lit = across * LitShare;
            Vector3 litTop = top + sideDir * ((across - lit) * 0.5f);
            if (wall != null)
            {
                wall.transform.SetPositionAndRotation(litTop - e * 0.003f + f.Normal * (depth * 0.5f), Quaternion.LookRotation(e, f.Normal));
                wall.transform.localScale = new Vector3(lit, depth, 1f);
            }
            if (side != null)
            {
                Vector3 s = sideDir;
                float sideHalf = alongUp ? f.Width * 0.5f : f.Height * 0.5f;
                Vector3 sTop = f.Center + s * sideHalf - f.Normal * floorHalf;
                side.transform.SetPositionAndRotation(sTop - s * 0.003f + f.Normal * (depth * 0.5f), Quaternion.LookRotation(s, f.Normal));
                side.transform.localScale = new Vector3(half * 2f, depth, 1f);
            }
            if (lip != null)
            {
                lip.transform.SetPositionAndRotation(litTop + e * 0.09f - f.Normal * 0.004f, Quaternion.LookRotation(f.Normal, e));
                lip.transform.localScale = new Vector3(lit, 0.18f, 1f);
            }
        }
    }
}
