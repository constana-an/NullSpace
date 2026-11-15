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
    /// short room ids on top as labels. Holds no game state.
    /// </summary>
    public sealed class FloorPlanView
    {
        const float Padding = 14f;
        const string VisibleClass = "scanner-map--visible";

        readonly VisualElement m_Host;
        readonly List<Label> m_Labels = new List<Label>();
        FloorPlanModel.Plan m_Plan;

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
            Rect b = m_Plan.Bounds;
            float w = Mathf.Max(b.width, 1f), h = Mathf.Max(b.height, 1f);
            scale = Mathf.Min((area.width - 2 * Padding) / w, (area.height - 2 * Padding) / h);
            offset = new Vector2(area.x + (area.width - w * scale) * 0.5f - b.xMin * scale,
                area.y + (area.height - h * scale) * 0.5f - b.yMin * scale);
            return true;
        }

        void Layout()
        {
            // Room labels first, then one label per stub ("?" or the partner door on another storey).
            var texts = new List<(string text, Vector2 at, bool current, bool stub)>();
            bool placed = Transform(out float scale, out Vector2 offset);
            if (placed)
            {
                foreach (FloorPlanModel.MapRoom room in m_Plan.Rooms)
                    texts.Add((room.Label, room.Rect.center * scale + offset, room.Current, false));
                foreach (FloorPlanModel.MapLink link in m_Plan.Links)
                    if (link.Stub) texts.Add((link.To, link.B * scale + offset + (link.B - link.A).normalized * 10f, false, true));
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
