using System.Collections.Generic;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Paints chapter 5's plan and section (<see cref="MonumentPlan"/>) into the scanner's <c>scanner-map</c> element,
    /// like an architect's sheet: walls as two thin ivory lines, the domed hall and the cenotaph round, the plan on top
    /// and the north–south section under it. Only what is live is bright: the current room, the player (both drawings),
    /// the current room's doors (open = gold, sealed = Signal Red). Holds no game state.
    /// </summary>
    public sealed class MonumentPlanView
    {
        const string HostClass = "scanner-map--monument";
        const float Padding = 16f, WallGap = 3f;
        /// <summary>Share of the sheet's height the section takes.</summary>
        const float SectionShare = 0.28f;
        static readonly Color Open = new Color(1f, 0.78f, 0.30f), Marker = new Color(0.35f, 0.95f, 1f);

        public struct Door
        {
            public Vector2 At;
            public bool Open;
        }

        readonly VisualElement m_Host;
        readonly List<Label> m_Labels = new List<Label>();
        FloorPlanModel.Plan m_Plan;
        MonumentPlan.Section m_Section;
        Vector2? m_Player;
        IReadOnlyList<Door> m_Doors;

        public MonumentPlanView(VisualElement host)
        {
            m_Host = host;
            m_Host.AddToClassList(HostClass);
            m_Host.generateVisualContent += Paint;
            m_Host.RegisterCallback<GeometryChangedEvent>(_ => Layout());
        }

        /// <param name="player">Player on the plan; null when another level than the player's is shown.</param>
        public void Show(FloorPlanModel.Plan plan, MonumentPlan.Section section, Vector2? player, IReadOnlyList<Door> doors)
        {
            m_Plan = plan;
            m_Section = section;
            m_Player = player;
            m_Doors = doors;
            Layout();
            m_Host.MarkDirtyRepaint();
        }

        static bool Fit(Rect bounds, Rect area, out float scale, out Vector2 offset)
        {
            scale = 0f;
            offset = Vector2.zero;
            if (float.IsNaN(area.width) || area.width <= 0f || area.height <= 0f) return false;
            float w = Mathf.Max(bounds.width, 1f), h = Mathf.Max(bounds.height, 1f);
            scale = Mathf.Min(area.width / w, area.height / h);
            offset = area.center - bounds.center * scale;
            return true;
        }

        bool PlanFit(out float scale, out Vector2 offset)
        {
            Rect r = m_Host.contentRect;
            scale = 0f;
            offset = Vector2.zero;
            if (m_Plan == null || m_Plan.Rooms.Count == 0) return false;
            // The shown level fills the sheet (the whole monument is over 200 m; a 6 m room would be a dot).
            Rect b = m_Plan.Rooms[0].Rect;
            foreach (FloorPlanModel.MapRoom room in m_Plan.Rooms)
                b = Rect.MinMaxRect(Mathf.Min(b.xMin, room.Rect.xMin), Mathf.Min(b.yMin, room.Rect.yMin),
                    Mathf.Max(b.xMax, room.Rect.xMax), Mathf.Max(b.yMax, room.Rect.yMax));
            return Fit(b, new Rect(r.x + Padding, r.y + Padding, r.width - 2f * Padding,
                r.height * (1f - SectionShare) - 2f * Padding), out scale, out offset);
        }

        bool SectionFit(out float scale, out Vector2 offset)
        {
            Rect r = m_Host.contentRect;
            scale = 0f;
            offset = Vector2.zero;
            return m_Section != null && m_Section.Rooms.Count > 0
                   && Fit(m_Section.Bounds, new Rect(r.x + Padding, r.y + r.height * (1f - SectionShare) + Padding * 0.5f,
                       r.width - 2f * Padding, r.height * SectionShare - Padding), out scale, out offset);
        }

        void Layout()
        {
            var texts = new List<(string text, Vector2 at, bool current)>();
            if (PlanFit(out float scale, out Vector2 offset))
                foreach (FloorPlanModel.MapRoom room in m_Plan.Rooms)
                {
                    Rect r = Map(room.Rect, scale, offset);
                    // A room too small for its name carries it beside itself.
                    bool inside = r.width >= 26f && r.height >= 16f;
                    texts.Add((room.Label, inside ? r.center : new Vector2(r.xMax + 13f, r.center.y), room.Current));
                }
            if (SectionFit(out float s, out Vector2 o))
                foreach (MonumentPlan.SectionRoom room in m_Section.Rooms)
                {
                    Rect r = Map(room.Rect, s, o);
                    if (r.width >= 18f || room.Current) texts.Add((room.Label, r.center, room.Current));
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
                bool show = i < texts.Count;
                m_Labels[i].style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show) continue;
                m_Labels[i].text = texts[i].text;
                m_Labels[i].EnableInClassList("scanner-map-label--current", texts[i].current);
                m_Labels[i].style.left = texts[i].at.x - 40f;
                m_Labels[i].style.top = texts[i].at.y - 9f;
            }
        }

        static Rect Map(Rect r, float scale, Vector2 offset) => new Rect(r.position * scale + offset, r.size * scale);

        void Paint(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            float blink = 0.55f + 0.45f * Mathf.Sin(GameClock.UnscaledTime * 6f);
            if (PlanFit(out float scale, out Vector2 offset))
            {
                foreach (FloorPlanModel.MapRoom room in m_Plan.Rooms)
                    Walls(p, Map(room.Rect, scale, offset), MonumentPlan.IsRound(room.RoomId), false, room.Visited, room.Current, blink);
                p.lineWidth = 2f;
                foreach (FloorPlanModel.MapLink link in m_Plan.Links)
                    Line(p, link.A * scale + offset, link.B * scale + offset, Open);
                if (m_Doors != null && m_Player.HasValue)
                    foreach (Door door in m_Doors)
                        Dot(p, door.At * scale + offset, 3.5f, door.Open ? Open : NullSpacePalette.SignalRed);
                if (m_Player.HasValue) Player(p, m_Player.Value * scale + offset, blink);
            }
            if (!SectionFit(out float s, out Vector2 o)) return;
            Rect host = m_Host.contentRect;
            float rule = host.y + host.height * (1f - SectionShare);
            p.lineWidth = 1f;
            Line(p, new Vector2(host.xMin + Padding, rule), new Vector2(host.xMax - Padding, rule), Faded(0.3f));
            foreach (MonumentPlan.SectionRoom room in m_Section.Rooms)
                Walls(p, Map(room.Rect, s, o), room.Round, true, room.Visited, room.Current, blink);
            p.lineWidth = 1.5f;
            foreach (var link in m_Section.Links) Line(p, link.a * s + o, link.b * s + o, Faded(0.9f));
            if (!m_Section.HasPlayer) return;
            Vector2 at = m_Section.Player * s + o;
            p.lineWidth = 1f;
            Line(p, new Vector2(host.xMin + Padding, at.y), new Vector2(host.xMax - Padding, at.y),
                new Color(Marker.r, Marker.g, Marker.b, 0.45f)); // the player's height, across the whole monument
            Player(p, at, blink);
        }

        static Color Faded(float alpha) =>
            new Color(NullSpacePalette.Ivory.r, NullSpacePalette.Ivory.g, NullSpacePalette.Ivory.b, alpha);

        /// <summary>A thick wall: two thin lines, the outer on the room's edge (seen but not visited: one faint line).</summary>
        static void Walls(Painter2D p, Rect r, bool round, bool section, bool visited, bool current, float blink)
        {
            Outline(p, r, round, section);
            if (visited)
            {
                p.fillColor = current ? new Color(Marker.r, Marker.g, Marker.b, 0.12f + 0.14f * blink) : Faded(0.06f);
                p.Fill();
            }
            p.strokeColor = current ? Marker : Faded(visited ? 0.85f : 0.4f);
            p.lineWidth = current ? 1.8f : 1f;
            p.Stroke();
            if (!visited || Mathf.Min(r.width, r.height) < 4f * WallGap) return;
            Outline(p, new Rect(r.x + WallGap, r.y + WallGap, r.width - 2f * WallGap, r.height - 2f * WallGap), round, section);
            p.lineWidth = 1f;
            p.Stroke();
        }

        static void Outline(Painter2D p, Rect r, bool round, bool section)
        {
            p.BeginPath();
            if (round && !section)
                p.Arc(r.center, Mathf.Min(r.width, r.height) * 0.5f, Angle.Degrees(0f), Angle.Degrees(360f));
            else if (round)
            {
                // A half-round vault over straight walls (as much of the half circle as the height allows).
                float rise = Mathf.Min(r.width * 0.5f, r.height), side = r.yMin + rise;
                p.MoveTo(new Vector2(r.xMin, r.yMax));
                p.LineTo(new Vector2(r.xMin, side));
                for (int i = 1; i <= 24; i++)
                {
                    float a = Mathf.PI * (1f - i / 24f);
                    p.LineTo(new Vector2(r.center.x + Mathf.Cos(a) * r.width * 0.5f, side - Mathf.Sin(a) * rise));
                }
                p.LineTo(new Vector2(r.xMax, r.yMax));
            }
            else
            {
                p.MoveTo(new Vector2(r.xMin, r.yMin));
                p.LineTo(new Vector2(r.xMax, r.yMin));
                p.LineTo(new Vector2(r.xMax, r.yMax));
                p.LineTo(new Vector2(r.xMin, r.yMax));
            }
            p.ClosePath();
        }

        static void Line(Painter2D p, Vector2 a, Vector2 b, Color color)
        {
            p.strokeColor = color;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        static void Dot(Painter2D p, Vector2 at, float radius, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(at, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Fill();
        }

        static void Player(Painter2D p, Vector2 at, float blink)
        {
            Dot(p, at, 4.5f, Marker);
            p.strokeColor = new Color(Marker.r, Marker.g, Marker.b, blink);
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.Arc(at, 8f, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();
        }
    }
}
