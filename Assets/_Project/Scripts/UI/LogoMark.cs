using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// The NULL SPACE mark (global front, 2026-11-18): two square room outlines overlapping on the diagonal, the shared
    /// square between them filled Peach — two spaces joined through a doorway, the game's CONNECT idea. The first room
    /// is drawn in <see cref="Ink"/>, the second in <see cref="Accent"/> (Signal Red by default; the chapter card tints
    /// it per chapter). Pure vector (Painter2D), scales with the element's size; used by the main menu logo and the
    /// chapter card. <see cref="Reveal"/> (0..1) draws the strokes on, for the intro.
    /// </summary>
    [UxmlElement]
    public partial class LogoMark : VisualElement
    {
        public const string ClassName = "logo-mark";

        Color m_Ink = new Color(0.961f, 0.941f, 0.906f);          // Ivory
        Color m_Accent = new Color(0.890f, 0.306f, 0.357f);       // Signal Red
        Color m_Fill = new Color(0.914f, 0.627f, 0.557f);         // Peach
        float m_Reveal = 1f;

        public Color Ink { get => m_Ink; set { m_Ink = value; MarkDirtyRepaint(); } }
        public Color Accent { get => m_Accent; set { m_Accent = value; MarkDirtyRepaint(); } }
        public Color Fill { get => m_Fill; set { m_Fill = value; MarkDirtyRepaint(); } }

        /// <summary>0 = nothing drawn, 1 = the full mark (strokes draw on first, then the shared square fills).</summary>
        public float Reveal
        {
            get => m_Reveal;
            set { m_Reveal = Mathf.Clamp01(value); MarkDirtyRepaint(); }
        }

        public LogoMark()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
        }

        /// <summary>Square side as a fraction of the mark's size, and the diagonal offset of the second square.</summary>
        public const float Side = 0.66f, Offset = 0.34f;

        void Paint(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            float size = Mathf.Min(r.width, r.height);
            if (size <= 1f || m_Reveal <= 0f) return;
            Vector2 o = new Vector2(r.x + (r.width - size) / 2f, r.y + (r.height - size) / 2f);
            float side = size * Side, off = size * Offset, stroke = Mathf.Max(1.5f, size * 0.07f);
            var a = new Rect(o.x + stroke / 2f, o.y + stroke / 2f, side - stroke, side - stroke);
            var b = new Rect(o.x + off + stroke / 2f, o.y + off + stroke / 2f, side - stroke, side - stroke);

            Painter2D p = ctx.painter2D;
            // the shared square (the doorway) fills once both outlines are drawn
            float fill = Mathf.InverseLerp(0.7f, 1f, m_Reveal);
            if (fill > 0f)
            {
                var shared = Rect.MinMaxRect(b.xMin, b.yMin, a.xMax, a.yMax);
                p.fillColor = new Color(m_Fill.r, m_Fill.g, m_Fill.b, m_Fill.a * fill);
                p.BeginPath();
                p.MoveTo(new Vector2(shared.xMin, shared.yMin));
                p.LineTo(new Vector2(shared.xMax, shared.yMin));
                p.LineTo(new Vector2(shared.xMax, shared.yMax));
                p.LineTo(new Vector2(shared.xMin, shared.yMax));
                p.ClosePath();
                p.Fill();
            }
            p.lineWidth = stroke;
            p.lineJoin = LineJoin.Miter;
            p.lineCap = LineCap.Butt;
            Outline(p, b, m_Accent, Mathf.InverseLerp(0.2f, 0.75f, m_Reveal));
            Outline(p, a, m_Ink, Mathf.InverseLerp(0f, 0.55f, m_Reveal));
        }

        /// <summary>Strokes the first <paramref name="t"/> of the square's perimeter, clockwise from its top-left corner.</summary>
        static void Outline(Painter2D p, Rect r, Color colour, float t)
        {
            if (t <= 0f) return;
            Vector2[] c = { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax) };
            p.strokeColor = colour;
            p.BeginPath();
            p.MoveTo(c[0]);
            float left = t * 4f;
            for (int i = 0; i < 4 && left > 0f; i++)
            {
                Vector2 from = c[i], to = c[(i + 1) % 4];
                float seg = Mathf.Min(1f, left);
                p.LineTo(Vector2.Lerp(from, to, seg));
                left -= seg;
            }
            if (t >= 1f) p.ClosePath();
            p.Stroke();
        }
    }
}
