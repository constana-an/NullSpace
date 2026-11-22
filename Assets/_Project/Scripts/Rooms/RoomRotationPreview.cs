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
    ///
    /// SYS-12: each fixture (block, tray bars) is also drawn as the outline of its collision boxes in the predicted
    /// pose, so the player can see where a tray or ridge will land relative to a box that stays in place.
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
        /// <summary>Optional per-axis colours (index = <see cref="RotationAxis"/>; alpha ignored), set by a level style
        /// whose rotatable room paints its axes apart (chapter 4's lecture theatre). Empty = Signal Red for every axis.</summary>
        [SerializeField] Color[] axisColours = System.Array.Empty<Color>();

        public Material LineMaterial { get => lineMaterial; set => lineMaterial = value; }
        public bool IsShowing => m_Used > 0;

        static readonly string[] TrayBars = { "Top", "Bottom", "Left", "Right" };

        readonly List<LineRenderer> m_Pool = new List<LineRenderer>();
        readonly List<BoxCollider> m_FixtureBoxes = new List<BoxCollider>();
        int m_Used;
        IReadOnlyList<RotationAxis> m_Axes;
        RotationAxis m_SelectedAxis;

        public void SetAxisColours(Color x, Color y, Color z) => axisColours = new[] { x, y, z };

        RoomGraphManager m_Graph;

        bool IsConcealed(string socketId)
        {
            if (m_Graph == null) m_Graph = FindAnyObjectByType<RoomGraphManager>();
            return m_Graph != null && m_Graph.Graph != null && m_Graph.Graph.IsConcealed(socketId);
        }

        /// <summary>The colour the preview (and the HUD's axis hint) uses for <paramref name="axis"/>; false = no per-axis
        /// colours (Signal Red).</summary>
        public bool TryGetAxisColour(RotationAxis axis, out Color colour)
        {
            int i = (int)axis;
            colour = axisColours != null && i < axisColours.Length ? axisColours[i] : default;
            if (axisColours == null || i >= axisColours.Length) return false;
            colour.a = 1f;
            return true;
        }

        public void SetAxes(IReadOnlyList<RotationAxis> axes, RotationAxis selected)
        {
            m_Axes = axes;
            m_SelectedAxis = selected;
        }

        /// <summary>Fixture outlines drawn by the last <see cref="Show"/> (one per collision box per direction).</summary>
        public int FixtureOutlineCount { get; private set; }

        static Color Selected => NullSpacePalette.SignalRed;
        static Color Other => new Color(NullSpacePalette.Ivory.r, NullSpacePalette.Ivory.g, NullSpacePalette.Ivory.b, 0.5f);
        static Color AxisColor => new Color(NullSpacePalette.SignalRed.r, NullSpacePalette.SignalRed.g, NullSpacePalette.SignalRed.b, 0.7f);

        /// <param name="allowedPlus">Draw the +90° preview (false when that target pose is blocked).</param>
        public void Show(RoomShell room, int selectedDirection, bool allowedPlus, bool allowedMinus)
        {
            Hide();
            CollectFixtureBoxes(room, m_FixtureBoxes);
            Vector3 pivot = room.PivotWorld;
            IReadOnlyList<RotationAxis> axes = m_Axes ?? room.Axes;
            RotationAxis selectedAxis = m_Axes == null ? room.Axis : m_SelectedAxis;
            Vector3 axis = RoomRotationMath.AxisVector(selectedAxis);
            float half = room.Edge * 0.5f;
            foreach (RotationAxis candidate in axes)
            {
                Vector3 lineAxis = RoomRotationMath.AxisVector(candidate);
                bool selected = candidate == selectedAxis;
                Color color = TryGetAxisColour(candidate, out Color own) ? new Color(own.r, own.g, own.b, 0.85f) : AxisColor;
                if (!selected) color.a = 0.2f;
                Line(new[] { pivot - lineAxis * half, pivot + lineAxis * half }, color,
                    selected && axes.Count > 1 ? SelectedWidth : OtherWidth);
            }

            // Draw the unselected direction first so the selected one sits on top.
            foreach (int direction in new[] { -selectedDirection, selectedDirection })
            {
                if (direction > 0 ? !allowedPlus : !allowedMinus) continue;
                bool selected = direction == selectedDirection;
                Color color = selected ? (TryGetAxisColour(selectedAxis, out Color own) ? own : Selected) : Other;
                float width = selected ? SelectedWidth : OtherWidth;
                Quaternion delta = RoomRotationMath.QuarterTurn(selectedAxis, direction);

                foreach (BoxCollider box in m_FixtureBoxes)
                {
                    Line(BoxOutline(box, pivot, delta), color, width);
                    FixtureOutlineCount++;
                }

                foreach (DoorOpening door in room.Doors)
                {
                    if (door.socket == null) continue;
                    if (IsConcealed(door.socketId)) continue; // Ch5 §2.3: a concealed doorway is wall — no landing outline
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
                            arc[i] = pivot + RoomRotationMath.PartialTurn(selectedAxis, direction, i / (float)ArcSegments) * (start - pivot);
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
            FixtureOutlineCount = 0;
        }

        /// <summary>The collision boxes of every fixture on the shell (a block's box; a tray's four bars).</summary>
        public static void CollectFixtureBoxes(RoomShell room, List<BoxCollider> into)
        {
            into.Clear();
            foreach (RoomFixture fixture in room.Fixtures)
            {
                if (fixture.Transform == null) continue;
                if (!fixture.IsTray)
                {
                    if (fixture.Transform.TryGetComponent(out BoxCollider block)) into.Add(block);
                    continue;
                }
                Transform parent = fixture.Transform.parent;
                foreach (string bar in TrayBars)
                {
                    Transform t = parent != null ? parent.Find($"Fixture_{fixture.Id}_{bar}") : null;
                    if (t != null && t.TryGetComponent(out BoxCollider c)) into.Add(c);
                }
            }
        }

        /// <summary>
        /// The 12 edges of <paramref name="box"/> turned by <paramref name="delta"/> about <paramref name="pivot"/>,
        /// as one strip (a few vertical edges are traced twice).
        /// </summary>
        static Vector3[] BoxOutline(BoxCollider box, Vector3 pivot, Quaternion delta)
        {
            Transform t = box.transform;
            Vector3 c = box.center, h = box.size * 0.5f;
            Vector3 P(float x, float y, float z) => pivot + delta * (t.TransformPoint(c + Vector3.Scale(h, new Vector3(x, y, z))) - pivot);
            Vector3 b0 = P(-1, -1, -1), b1 = P(1, -1, -1), b2 = P(1, -1, 1), b3 = P(-1, -1, 1);
            Vector3 t0 = P(-1, 1, -1), t1 = P(1, 1, -1), t2 = P(1, 1, 1), t3 = P(-1, 1, 1);
            return new[] { b0, b1, b2, b3, b0, t0, t1, b1, t1, t2, b2, t2, t3, b3, t3, t0 };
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
