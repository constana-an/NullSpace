using System.Collections.Generic;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Ch4 §5.2: paints a <see cref="FloorPlanModel.Plan"/> into the scanner's <c>scanner-map</c> element with
    /// <see cref="Painter2D"/> (rooms as rectangles in their zone colour: filled when visited, outlined when only seen
    /// through a discovered door; the current room blinks; the current room's links as lines / stubs) and puts the
    /// short room ids on top as labels. When a <see cref="SchoolSectionPlan.Section"/> is supplied (chapter 4), also
    /// draws the east–west vertical building section beneath the plan with live sunlight segments, door marks and the
    /// player marker (matching chapter 5's <see cref="MonumentPlanView"/> standard). Holds no game state.
    /// </summary>
    public sealed class FloorPlanView
    {
        const float Padding = 14f;
        const float SectionShare = 0.30f;
        const string VisibleClass = "scanner-map--visible";
        const string SchoolClass = "scanner-map--school";
        static readonly Color PlayerColor = new Color(0.35f, 0.95f, 1f);
        static readonly Color SunBeamColor = new Color(1f, 0.84f, 0.35f, 0.92f);

        public struct DoorMark
        {
            public string SocketId;
            public Vector2 At;
            public bool Open;
        }

        readonly VisualElement m_Host;
        readonly List<Label> m_Labels = new List<Label>();
        FloorPlanModel.Plan m_Plan;
        SchoolSectionPlan.Section m_Section;
        Vector2? m_Player;
        IReadOnlyList<DoorMark> m_Doors;

        public FloorPlanView(VisualElement host)
        {
            m_Host = host;
            m_Host.generateVisualContent += Paint;
            // Labels follow the resolved layout (the first layout after showing has the real size).
            m_Host.RegisterCallback<GeometryChangedEvent>(_ => Layout());
        }

        public void SetVisible(bool visible) => m_Host.EnableInClassList(VisibleClass, visible);

        /// <summary>Per frame while shown: the current room blinks.</summary>
        public void Tick() => m_Host.MarkDirtyRepaint();

        public void Show(FloorPlanModel.Plan plan)
        {
            m_Plan = plan;
            m_Section = null;
            m_Player = null;
            m_Doors = null;
            m_Host.EnableInClassList(SchoolClass, false);
            Layout();
            m_Host.MarkDirtyRepaint();
        }

        public void Show(FloorPlanModel.Plan plan, SchoolSectionPlan.Section section, Vector2? player, IReadOnlyList<DoorMark> doors)
        {
            m_Plan = plan;
            m_Section = section;
            m_Player = player;
            m_Doors = doors;
            m_Host.EnableInClassList(SchoolClass, section != null);
            Layout();
            m_Host.MarkDirtyRepaint();
        }

        /// <summary>Zone colour by JSON index, from the palette; readable on the Navy scanner panel.</summary>
        public static Color ZoneColor(int index)
        {
            Color[] colors =
            {
                NullSpacePalette.Peach, NullSpacePalette.Ivory, NullSpacePalette.SignalRed, NullSpacePalette.Salmon,
                Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.SignalRed, 0.5f),
                Color.Lerp(NullSpacePalette.Ivory, NullSpacePalette.Navy, 0.35f),
                Color.Lerp(NullSpacePalette.SignalRed, NullSpacePalette.Navy, 0.3f),
                Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.6f),
            };
            return index < 0 ? NullSpacePalette.Ivory : colors[index % colors.Length];
        }

        bool Transform(out float scale, out Vector2 offset)
        {
            scale = 0f;
            offset = Vector2.zero;
            Rect area = m_Host.contentRect;
            if (m_Plan == null || m_Plan.Storey < 0 || float.IsNaN(area.width) || area.width <= 2 * Padding
                || area.height <= 2 * Padding) return false;
            float planHeight = m_Section != null ? area.height * (1f - SectionShare) : area.height;
            if (planHeight <= 2 * Padding) return false;
            Rect b = m_Plan.Bounds;
            float w = Mathf.Max(b.width, 1f), h = Mathf.Max(b.height, 1f);
            scale = Mathf.Min((area.width - 2 * Padding) / w, (planHeight - 2 * Padding) / h);
            offset = new Vector2(area.x + (area.width - w * scale) * 0.5f - b.xMin * scale,
                area.y + (planHeight - h * scale) * 0.5f - b.yMin * scale);
            return true;
        }

        bool SectionTransform(out float scale, out Vector2 offset)
        {
            scale = 0f;
            offset = Vector2.zero;
            Rect area = m_Host.contentRect;
            if (m_Section == null || m_Section.Rooms.Count == 0 || float.IsNaN(area.width)
                || area.width <= 2 * Padding || area.height <= 2 * Padding) return false;
            float top = area.y + area.height * (1f - SectionShare) + Padding * 0.6f;
            float secHeight = area.height * SectionShare - Padding * 1.1f;
            if (secHeight <= 8f) return false;
            Rect b = m_Section.Bounds;
            float w = Mathf.Max(b.width, 1f), h = Mathf.Max(b.height, 1f);
            scale = Mathf.Min((area.width - 2 * Padding) / w, secHeight / h);
            offset = new Vector2(area.x + (area.width - w * scale) * 0.5f - b.xMin * scale,
                top + (secHeight - h * scale) * 0.5f - b.yMin * scale);
            return true;
        }

        void Layout()
        {
            // Room labels first, then one label per stub ("?" or the partner door on another storey), then section labels.
            var texts = new List<(string text, Vector2 at, bool current, bool stub)>();
            bool placed = Transform(out float scale, out Vector2 offset);
            if (placed)
            {
                foreach (FloorPlanModel.MapRoom room in m_Plan.Rooms)
                    texts.Add((room.Label, room.Rect.center * scale + offset, room.Current, false));
                foreach (FloorPlanModel.MapLink link in m_Plan.Links)
                    if (link.Stub) texts.Add((link.To, link.B * scale + offset + (link.B - link.A).normalized * 10f, false, true));
            }
            if (SectionTransform(out float ss, out Vector2 so))
            {
                foreach (SchoolSectionPlan.SectionRoom room in m_Section.Rooms)
                {
                    Rect r = new Rect(room.Rect.position * ss + so, room.Rect.size * ss);
                    if (r.width >= 20f && r.height >= 12f)
                        texts.Add((room.Label, r.center, room.Current, false));
                }
            }
            while (m_Labels.Count < texts.Count)
            {
                var label = new Label { pickingMode = PickingMode.Ignore };
                label.AddToClassList("scanner-map-label");
                m_Host.Add(label);
                m_Labels.Add(label);
            }
            for (int i = 0; i < m_Labels.Count; i++)
            {
                Label label = m_Labels[i];
                bool show = i < texts.Count;
                label.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show) continue;
                label.text = texts[i].text;
                label.EnableInClassList("scanner-map-label--current", texts[i].current);
                label.EnableInClassList("scanner-map-label--stub", texts[i].stub);
                label.style.left = texts[i].at.x - 40f;
                label.style.top = texts[i].at.y - 9f;
            }
        }

        void Paint(MeshGenerationContext context)
        {
            if (!Transform(out float scale, out Vector2 offset)) return;
            Painter2D p = context.painter2D;
            float blink = 0.55f + 0.45f * Mathf.Sin(GameClock.UnscaledTime * 6f);
            foreach (FloorPlanModel.MapRoom room in m_Plan.Rooms)
            {
                Rect r = new Rect(room.Rect.position * scale + offset, room.Rect.size * scale);
                Color zone = ZoneColor(room.ZoneIndex);
                if (room.Visited)
                {
                    p.fillColor = new Color(zone.r, zone.g, zone.b, room.Current ? 0.35f + 0.3f * blink : 0.38f);
                    Path(p, r);
                    p.Fill();
                }
                p.strokeColor = room.Current ? new Color(1f, 1f, 1f, blink) : new Color(zone.r, zone.g, zone.b, 0.9f);
                p.lineWidth = room.Current ? 3f : 1.5f;
                Path(p, r);
                p.Stroke();
            }
            p.lineWidth = 2.5f;
            foreach (FloorPlanModel.MapLink link in m_Plan.Links)
            {
                Vector2 a = link.A * scale + offset, b = link.B * scale + offset;
                p.strokeColor = link.Stub ? NullSpacePalette.Peach : NullSpacePalette.Ivory;
                p.BeginPath();
                p.MoveTo(a);
                p.LineTo(b);
                p.Stroke();
                p.fillColor = NullSpacePalette.Ivory;
                p.BeginPath();
                p.Arc(a, 3.5f, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Fill();
                if (link.Stub)
                {
                    p.fillColor = NullSpacePalette.Peach;
                    p.BeginPath();
                    p.Arc(b, 3f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Fill();
                }
            }
            if (m_Doors != null)
            {
                foreach (DoorMark d in m_Doors)
                {
                    p.fillColor = d.Open ? SunBeamColor : NullSpacePalette.SignalRed;
                    p.BeginPath();
                    p.Arc(d.At * scale + offset, 3f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Fill();
                }
            }
            if (m_Player.HasValue) DrawPlayer(p, m_Player.Value * scale + offset, blink);

            if (!SectionTransform(out float ss, out Vector2 so)) return;
            Rect host = m_Host.contentRect;
            float ruleY = host.y + host.height * (1f - SectionShare);
            p.strokeColor = new Color(NullSpacePalette.Ivory.r, NullSpacePalette.Ivory.g, NullSpacePalette.Ivory.b, 0.3f);
            p.lineWidth = 1f;
            p.BeginPath();
            p.MoveTo(new Vector2(host.xMin + Padding, ruleY));
            p.LineTo(new Vector2(host.xMax - Padding, ruleY));
            p.Stroke();

            foreach (SchoolSectionPlan.SectionRoom room in m_Section.Rooms)
            {
                Rect r = new Rect(room.Rect.position * ss + so, room.Rect.size * ss);
                Color zone = ZoneColor(room.ZoneIndex);
                if (room.Visited)
                {
                    p.fillColor = new Color(zone.r, zone.g, zone.b, room.Current ? 0.32f + 0.28f * blink : 0.25f);
                    Path(p, r);
                    p.Fill();
                }
                p.strokeColor = room.Current ? new Color(1f, 1f, 1f, blink) : new Color(zone.r, zone.g, zone.b, 0.8f);
                p.lineWidth = room.Current ? 2f : 1f;
                Path(p, r);
                p.Stroke();
            }

            if (m_Section.Beams.Count > 0)
            {
                p.strokeColor = SunBeamColor;
                p.lineWidth = 2f;
                foreach (SchoolSectionPlan.BeamSegment2D seg in m_Section.Beams)
                {
                    p.BeginPath();
                    p.MoveTo(seg.A * ss + so);
                    p.LineTo(seg.B * ss + so);
                    p.Stroke();
                }
            }

            if (m_Section.HasPlayer)
            {
                Vector2 at = m_Section.Player * ss + so;
                p.strokeColor = new Color(PlayerColor.r, PlayerColor.g, PlayerColor.b, 0.45f);
                p.lineWidth = 1f;
                p.BeginPath();
                p.MoveTo(new Vector2(host.xMin + Padding, at.y));
                p.LineTo(new Vector2(host.xMax - Padding, at.y));
                p.Stroke();
                DrawPlayer(p, at, blink);
            }
        }

        static void DrawPlayer(Painter2D p, Vector2 at, float blink)
        {
            p.fillColor = PlayerColor;
            p.BeginPath();
            p.Arc(at, 4f, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Fill();
            p.strokeColor = new Color(PlayerColor.r, PlayerColor.g, PlayerColor.b, blink);
            p.lineWidth = 1.4f;
            p.BeginPath();
            p.Arc(at, 7f, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();
        }

        static void Path(Painter2D p, Rect r)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
        }
    }
}
