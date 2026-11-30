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
        /// <summary>How deep (m below the floor's top) the lit band of the far wall reaches.</summary>
        public const float Depth = 0.7f;

        [SerializeField] AnamorphFigure figure;
        [SerializeField] RoomShell room;
        [SerializeField] Renderer wall;     // the far wall's lit band, bright at the lip
        [SerializeField] Renderer lip;      // a thin line on the floor along the far edge
        [SerializeField] Vector3 sunTravel = Vector3.forward;
        [SerializeField] float floorHalf = 0.125f;

        public void Configure(AnamorphFigure hatch, RoomShell shell, Renderer wallBand, Renderer lipLine, Vector3 sunDirection, float wallThickness)
        {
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

        void LateUpdate()
        {
            bool on = IsOn;
            if (wall != null && wall.enabled != on) wall.enabled = on;
            if (lip != null && lip.enabled != on) lip.enabled = on;
            if (!on) return;
            DoorFrame f = room.GetDoorFrame(figure.SocketId);
            Vector3 e = FarEdge(f.Right, f.Up, sunTravel);
            bool alongUp = Mathf.Abs(Vector3.Dot(e, f.Up)) > 0.5f;
            float half = alongUp ? f.Height * 0.5f : f.Width * 0.5f, across = alongUp ? f.Width : f.Height;
            Vector3 top = f.Center + e * half - f.Normal * floorHalf;       // the far lip, on the floor's top
            if (wall != null)
            {
                wall.transform.SetPositionAndRotation(top + f.Normal * (Depth * 0.5f), Quaternion.LookRotation(e, f.Normal));
                wall.transform.localScale = new Vector3(across, Depth, 1f);
            }
            if (lip != null)
            {
                lip.transform.SetPositionAndRotation(top + e * 0.09f - f.Normal * 0.004f, Quaternion.LookRotation(f.Normal, e));
                lip.transform.localScale = new Vector3(across, 0.18f, 1f);
            }
        }
    }
}
