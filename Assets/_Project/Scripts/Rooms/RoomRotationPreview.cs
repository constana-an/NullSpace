using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// ROTATE preview (GDD v1.1 §1.5 "wireframe preview of ±90°"): the axis line, and for each direction every door's
    /// outline in its predicted pose plus an arc arrow from where the door is now to where it will be. The selected
    /// direction is drawn bold in Signal Red, the other faint Ivory. Only lines: the cube's outer shell looks the same
    /// in every pose, so the doors (and where they end up) are what tells the two directions apart.
    /// </summary>
    public class RoomRotationPreview : MonoBehaviour
    {
        const int ArcSegments = 24;
        const float SurfaceInset = 0.06f;
        const float SelectedWidth = 0.06f;
        const float OtherWidth = 0.03f;
        const float ArrowLength = 0.45f;
        const float ArrowSpread = 0.25f;

        [SerializeField] Material lineMaterial;

        public Material LineMaterial { get => lineMaterial; set => lineMaterial = value; }
        public bool IsShowing => m_Used > 0;

        readonly List<LineRenderer> m_Pool = new List<LineRenderer>();
        int m_Used;

        static Color Selected => NullSpacePalette.SignalRed;
        static Color Other => new Color(NullSpacePalette.Ivory.r, NullSpacePalette.Ivory.g, NullSpacePalette.Ivory.b, 0.5f);
        static Color AxisColor => new Color(NullSpacePalette.SignalRed.r, NullSpacePalette.SignalRed.g, NullSpacePalette.SignalRed.b, 0.7f);

        /// <param name="allowedPlus">Draw the +90° preview (false when that target pose is blocked).</param>
        public void Show(RoomShell room, int selectedDirection, bool allowedPlus, bool allowedMinus)
        {
            Hide();
            Vector3 pivot = room.PivotWorld;
            Vector3 axis = room.AxisWorld;
            float half = room.Edge * 0.5f;
            Line(new[] { pivot - axis * half, pivot + axis * half }, AxisColor, OtherWidth);

            // Draw the unselected direction first so the selected one sits on top.
            foreach (int direction in new[] { -selectedDirection, selectedDirection })
            {
                if (direction > 0 ? !allowedPlus : !allowedMinus) continue;
                bool selected = direction == selectedDirection;
                Color color = selected ? Selected : Other;
                float width = selected ? SelectedWidth : OtherWidth;
                Quaternion delta = RoomRotationMath.QuarterTurn(room.Axis, direction);

                foreach (DoorOpening door in room.Doors)
                {
                    if (door.socket == null) continue;
                    Transform s = door.socket;
                    Vector3 center = door.Center - s.forward * (room.WallThickness * 0.5f + SurfaceInset);
                    Vector3 right = s.right * (door.width * 0.5f), up = s.up * (door.height * 0.5f);
                    var outline = new Vector3[5];
                    Vector3[] corners = { center - right - up, center + right - up, center + right + up, center - right + up };
                    for (int i = 0; i < 5; i++)
                        outline[i] = pivot + delta * (corners[i % 4] - pivot);
                    Line(outline, color, width);

                    // Arcs from the door's two side edges rather than its centre: seen from the middle of the band
                    // (on the plane through the axis and the door), a centre arc would be edge-on, a straight line.
                    foreach (float edge in new[] { -1f, 1f })
                    {
                        Vector3 start = center + right * edge;
                        var arc = new Vector3[ArcSegments + 1];
                        for (int i = 0; i <= ArcSegments; i++)
                            arc[i] = pivot + RoomRotationMath.PartialTurn(room.Axis, direction, i / (float)ArcSegments) * (start - pivot);
                        Line(arc, color, width);

                        Vector3 tip = arc[ArcSegments];
                        Vector3 tangent = (tip - arc[ArcSegments - 1]).normalized;
                        // Wings spread along the axis: perpendicular to the arc and flat on the face the door lands on.
                        Vector3 back = tip - tangent * ArrowLength;
                        Line(new[] { back + axis * ArrowSpread, tip, back - axis * ArrowSpread }, color, width);
                    }
                }
            }
        }

        public void Hide()
        {
            for (int i = 0; i < m_Used; i++) m_Pool[i].gameObject.SetActive(false);
            m_Used = 0;
        }

        void Line(Vector3[] points, Color color, float width)
        {
            if (m_Used == m_Pool.Count)
            {
                var go = new GameObject($"PreviewLine_{m_Pool.Count:00}");
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.sharedMaterial = lineMaterial;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.numCapVertices = 2;
                line.numCornerVertices = 2;
                m_Pool.Add(line);
            }
            LineRenderer r = m_Pool[m_Used++];
            r.gameObject.SetActive(true);
            r.positionCount = points.Length;
            r.SetPositions(points);
            r.startColor = r.endColor = color;
            r.startWidth = r.endWidth = width;
        }
    }
}
