using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>
    /// Ch5 §2.2 accidental-alignment check, pure. Run by the generator over the standable spots of a figure's stand room
    /// (eye height above every walkable surface, sampled on a grid); every spot outside the stand ring is reported when
    /// <list type="bullet">
    /// <item><b>gameplay</b>: its eye is within the figure's position tolerance (the view angle can always be matched, so
    /// the figure would become real there), or</item>
    /// <item><b>visual</b>: seen from there, the baked paint still assembles into the outline — at least
    /// <see cref="DefaultCoverage"/> of the paint (weighted by the stroke area it came from) projects back inside the
    /// strokes. That is what happens when most of the paint lies in the outline's own plane: the drawing is simply legible
    /// from everywhere, there is no "finding the spot".</item>
    /// </list>
    /// </summary>
    public static class AnamorphAlignmentCheck
    {
        /// <summary>Share of the paint that must line up (from another spot) to count as a visual accidental alignment.</summary>
        public const float DefaultCoverage = 0.8f;
        /// <summary>How far outside a stroke a projected paint point may land and still count as on it (m).</summary>
        public const float StrokeMargin = 0.06f;
        /// <summary>Grid step of the standable-spot sampling (m) and the cap on paint samples per figure.</summary>
        public const float GridStep = 0.25f;
        public const int MaxSamples = 600;

        public struct Finding
        {
            public Vector3 Eye;
            /// <summary>True: inside the gameplay tolerance; false: a visual alignment (see <see cref="Coverage"/>).</summary>
            public bool Gameplay;
            public float Coverage;
            public float Distance;
            public override string ToString() => Gameplay
                ? $"eye ({Eye.x:0.00}, {Eye.y:0.00}, {Eye.z:0.00}) within {Distance:0.00} m of the eye point"
                : $"eye ({Eye.x:0.00}, {Eye.y:0.00}, {Eye.z:0.00}) sees {Coverage:P0} of the paint aligned";
        }

        /// <summary>
        /// Weighted share of <paramref name="samples"/> (paint points with their source-cell area) that, seen from
        /// <paramref name="eye"/>, project into a stroke: the ray eye→point meets the stroke's plane inside its rectangle
        /// (± <paramref name="margin"/>). Strokes may lie in different planes; any one counts.
        /// </summary>
        public static float Coverage(Vector3 eye, IReadOnlyList<(Vector3 origin, Vector3 along, Vector3 across)> strokes,
            IReadOnlyList<(Vector3 point, float weight)> samples, float margin = StrokeMargin)
        {
            float total = 0f, inside = 0f;
            foreach (var (point, weight) in samples)
            {
                if (weight <= 0f) continue;
                total += weight;
                foreach (var stroke in strokes)
                    if (Projects(eye, point, stroke, margin)) { inside += weight; break; }
            }
            return total <= 0f ? 0f : inside / total;
        }

        /// <summary>
        /// The other direction (reported, not used to flag): the share of the outline's stroke area that the paint covers
        /// when seen from <paramref name="eye"/> — each stroke is sampled every <paramref name="step"/> m and a sample counts
        /// when a paint point projects within <paramref name="radius"/> of it. A drawing that collapses onto one bar from far
        /// away passes <see cref="Coverage"/> but covers little of the outline.
        /// </summary>
        public static float StrokeCoverage(Vector3 eye, IReadOnlyList<(Vector3 origin, Vector3 along, Vector3 across)> strokes,
            IReadOnlyList<(Vector3 point, float weight)> samples, float step = 0.1f, float radius = 0.15f)
        {
            int total = 0, covered = 0;
            foreach (var stroke in strokes)
            {
                float la = stroke.along.magnitude, lc = stroke.across.magnitude;
                if (la < 1e-6f || lc < 1e-6f) continue;
                Vector3 n = Vector3.Cross(stroke.along, stroke.across);
                var hits = new List<Vector2>();
                foreach (var (point, weight) in samples)
                {
                    if (weight <= 0f) continue;
                    Vector3 d = point - eye;
                    float denom = Vector3.Dot(d, n);
                    if (Mathf.Abs(denom) < 1e-9f) continue;
                    float t = Vector3.Dot(stroke.origin - eye, n) / denom;
                    if (t <= 0f) continue;
                    Vector3 rel = eye + d * t - stroke.origin;
                    hits.Add(new Vector2(Vector3.Dot(rel, stroke.along) / la, Vector3.Dot(rel, stroke.across) / lc));
                }
                int na = Mathf.Max(1, Mathf.CeilToInt(la / step)), nc = Mathf.Max(1, Mathf.CeilToInt(lc / step));
                for (int i = 0; i < na; i++)
                    for (int j = 0; j < nc; j++)
                    {
                        var c = new Vector2((i + 0.5f) * la / na, (j + 0.5f) * lc / nc);
                        total++;
                        foreach (Vector2 h in hits)
                            if ((h - c).sqrMagnitude <= radius * radius) { covered++; break; }
                    }
            }
            return total == 0 ? 0f : covered / (float)total;
        }

        static bool Projects(Vector3 eye, Vector3 point, (Vector3 origin, Vector3 along, Vector3 across) stroke, float margin)
        {
            Vector3 n = Vector3.Cross(stroke.along, stroke.across);
            if (n.sqrMagnitude < 1e-12f) return false;
            Vector3 d = point - eye;
            float denom = Vector3.Dot(d, n);
            if (Mathf.Abs(denom) < 1e-9f) return false;
            float t = Vector3.Dot(stroke.origin - eye, n) / denom;
            if (t <= 0f) return false;
            Vector3 rel = eye + d * t - stroke.origin;
            float la = stroke.along.magnitude, lc = stroke.across.magnitude;
            float s = Vector3.Dot(rel, stroke.along) / la, r = Vector3.Dot(rel, stroke.across) / lc;
            return s >= -margin && s <= la + margin && r >= -margin && r <= lc + margin;
        }

        /// <summary>
        /// The accidental alignments among <paramref name="standEyes"/> (eye positions of standable spots). Spots whose
        /// distance from <paramref name="standGround"/> across <paramref name="up"/> is within <paramref name="ringRadius"/>
        /// are the stand ring itself and skipped.
        /// </summary>
        public static List<Finding> Check(IEnumerable<Vector3> standEyes, Vector3 figureEye, Vector3 standGround, Vector3 up,
            float posTolerance, float ringRadius, IReadOnlyList<(Vector3 origin, Vector3 along, Vector3 across)> strokes,
            IReadOnlyList<(Vector3 point, float weight)> samples, float coverageThreshold = DefaultCoverage)
        {
            var findings = new List<Finding>();
            foreach (Vector3 eye in standEyes)
            {
                if (Vector3.ProjectOnPlane(eye - standGround, up).magnitude <= ringRadius) continue;
                float distance = Vector3.Distance(eye, figureEye);
                if (distance <= posTolerance)
                {
                    findings.Add(new Finding { Eye = eye, Gameplay = true, Distance = distance, Coverage = 1f });
                    continue;
                }
                float coverage = Coverage(eye, strokes, samples);
                if (coverage >= coverageThreshold)
                    findings.Add(new Finding { Eye = eye, Gameplay = false, Distance = distance, Coverage = coverage });
            }
            return findings;
        }

        /// <summary>At most <paramref name="max"/> samples, evenly strided (keeps the check fast for large figures).</summary>
        public static List<(Vector3 point, float weight)> Thin(IReadOnlyList<(Vector3 point, float weight)> samples, int max = MaxSamples)
        {
            var list = new List<(Vector3, float)>();
            if (samples.Count <= max) { list.AddRange(samples); return list; }
            float step = samples.Count / (float)max;
            for (float i = 0; i < samples.Count; i += step) list.Add(samples[(int)i]);
            return list;
        }
    }
}
