using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Step 2C: the city round the exterior building of the ending level, what the EndingDirector pull-back looks back
    /// at. Only built for a level with an exterior building plan (Level_06_Outside), so no other level's vista changes.
    /// Adds to <see cref="ArtVista"/>: a floor of plots (low roofs between streets and avenues, the odd small square), a
    /// paved square round the building and an approach along the pull-back line, a skyline of setback towers out to the
    /// haze, and flat projected sun shadows of every block on the ground. Distance haze is in the materials
    /// (SHD_Stylized_Flat _DISTANCE_HAZE), towards the sky's horizon colour, so the ground has no visible end.
    /// Renderers only, no colliders; deterministic (fixed seed); the camera path is not touched.
    /// </summary>
    public static class ArtEndingCity
    {
        public const string RootName = "EndingCity";
        /// <summary>Half-extent of the plotted floor round the building (m); the haze is complete before it ends.</summary>
        public const float Radius = 1150f;
        public const float HazeStart = 380f, HazeEnd = 1500f;
        const float Pitch = 44f, Street = 12f;
        const float PlazaHalf = 104f, ApproachHalf = 5f, ApproachLength = 430f;

        public struct Materials
        {
            /// <summary>Lit (banded by the sun): low roofs, paving, towers. Flat: tower slab lines, paving lines, shadows, ground.</summary>
            public Material Low, Plaza, Tower, TowerBand, Line, Shadow, Ground;
        }

        public static GameObject Build(LevelLayout level, Transform parent, Materials m, Vector3 towardSun, List<(Rect rect, float top)> vistaBlocks)
        {
            if (!ArtExteriorBuilding.TryPlan(level, out ArtExteriorBuilding.Plan plan)) return null;
            float y0 = ArtVista.GroundHeight(level);
            var c = new Vector2(plan.Cube.center.x, plan.Cube.center.z);
            var rng = new System.Random(20261111);
            float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            ArtVista.Avenue? avenue = ArtVista.EndingAvenue(level);
            // The pull-back line on the ground, snapped to its dominant axis (the exterior cell's Up is axis-aligned).
            Vector2 line = avenue != null ? (avenue.Value.B - avenue.Value.A).normalized : Vector2.up;
            line = Mathf.Abs(line.x) > Mathf.Abs(line.y) ? new Vector2(Mathf.Sign(line.x), 0f) : new Vector2(0f, Mathf.Sign(line.y));
            var across = new Vector2(-line.y, line.x);

            var root = new GameObject(RootName);
            root.transform.SetParent(parent, false);
            var low = new PartMeshBuilder();
            var paving = new PartMeshBuilder();
            var towers = new PartMeshBuilder();
            var lines = new PartMeshBuilder();
            var shadows = new PartMeshBuilder();
            var casters = new List<(Rect rect, float top)>(vistaBlocks) { (RectOf(c, ArtExteriorBuilding.Edge, ArtExteriorBuilding.Edge), plan.Cube.max.y) };
            var occupied = vistaBlocks.Select(b => b.rect).ToList();

            bool InPlaza(Rect r) => r.Overlaps(RectOf(c, PlazaHalf * 2f, PlazaHalf * 2f));
            Rect approach = SpanRect(c + line * 20f, c + line * ApproachLength, across, ApproachHalf + 9f);
            bool Free(Rect r, float margin)
            {
                var grown = new Rect(r.x - margin, r.y - margin, r.width + 2f * margin, r.height + 2f * margin);
                return !occupied.Any(o => o.Overlaps(grown));
            }

            // Skyline: setback towers from just outside the old vista rings out into the haze.
            for (int i = 0; i < 64; i++)
            {
                float angle = (i + F(-0.4f, 0.4f)) / 64f * Mathf.PI * 2f;
                float dist = F(230f, 980f);
                float w = F(34f, 62f), d = F(34f, 62f), h = F(70f, 150f) + dist * 0.05f;
                var p = new Vector2(c.x + Mathf.Cos(angle) * dist, c.y + Mathf.Sin(angle) * dist);
                Rect rect = RectOf(p, w, d);
                if (!Free(rect, 10f) || InPlaza(rect) || approach.Overlaps(rect) || (avenue != null && avenue.Value.Overlaps(rect))) continue;
                occupied.Add(rect);
                float top = Tower(towers, p, w, d, y0, h, rng);
                casters.Add((rect, top));
                paving.Box(new Vector3(p.x, y0 + 0.2f, p.y), new Vector3(w + 22f, 0.4f, d + 22f), 0, Vector3.down);
            }

            // The square: paving round the building's foot with two rings of lines, and the approach with its sleepers.
            paving.Box(new Vector3(c.x, y0 + 0.1f, c.y), new Vector3(PlazaHalf * 2f, 0.2f, PlazaHalf * 2f), 0, Vector3.down);
            foreach (float ring in new[] { 46f, 78f })
            foreach (float sg in new[] { -1f, 1f })
            {
                lines.Box(new Vector3(c.x, y0 + 0.4f, c.y + sg * ring), new Vector3(ring * 2f + 0.9f, 0.1f, 0.9f), 0, Vector3.down);
                lines.Box(new Vector3(c.x + sg * ring, y0 + 0.4f, c.y), new Vector3(0.9f, 0.1f, ring * 2f + 0.9f), 0, Vector3.down);
            }
            {
                Vector2 a = c + line * (ArtExteriorBuilding.Edge * 0.5f + 6f), b = c + line * ApproachLength;
                Rect strip = SpanRect(a, b, across, ApproachHalf);
                lines.Box(new Vector3(strip.center.x, y0 + 0.45f, strip.center.y), new Vector3(strip.width, 0.1f, strip.height), 1, Vector3.down);
                for (float t = ArtExteriorBuilding.Edge * 0.5f + 22f; t < ApproachLength; t += 22f)
                {
                    Rect tie = SpanRect(c + line * (t - 0.6f), c + line * (t + 0.6f), across, ApproachHalf + 4f);
                    lines.Box(new Vector3(tie.center.x, y0 + 0.5f, tie.center.y), new Vector3(tie.width, 0.1f, tie.height), 1, Vector3.down);
                }
            }

            // Plots: low roofs between streets; every 6th column / 7th row is an avenue, some plots are small squares.
            int n = Mathf.CeilToInt(Radius / Pitch);
            float plot = Pitch - Street;
            for (int ix = -n; ix <= n; ix++)
            for (int iz = -n; iz <= n; iz++)
            {
                // Draw every random number of the plot first, so one skipped plot does not reshuffle the rest.
                int parts = new[] { 1, 2, 2, 4 }[rng.Next(4)];
                bool square = rng.NextDouble() < 0.1;
                float split = F(0.36f, 0.64f);
                float[] hs = { F(5f, 15f), F(4f, 11f), F(4f, 17f), F(4f, 13f) };
                if (ix % 6 == 0 || iz % 7 == 0) continue;
                var p = new Vector2(c.x + ix * Pitch, c.y + iz * Pitch);
                Rect rect = RectOf(p, plot, plot);
                if (InPlaza(rect) || approach.Overlaps(rect) || !Free(rect, 6f)) continue;
                if (square)
                {
                    paving.Box(new Vector3(p.x, y0 + 0.15f, p.y), new Vector3(plot, 0.3f, plot), 0, Vector3.down);
                    continue;
                }
                var boxes = new List<(Vector2 p, float w, float d, float h)>();
                if (parts == 1) boxes.Add((p, plot, plot, hs[0]));
                else if (parts == 2)
                {
                    float wa = plot * split - 1f, wb = plot * (1f - split) - 1f;
                    boxes.Add((p + new Vector2(-plot * 0.5f + wa * 0.5f, 0f), wa, plot, hs[0]));
                    boxes.Add((p + new Vector2(plot * 0.5f - wb * 0.5f, 0f), wb, plot, hs[1]));
                }
                else
                {
                    int k = 0;
                    foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                        boxes.Add((p + new Vector2(sx, sz) * plot * 0.25f, plot * 0.5f - 1.5f, plot * 0.5f - 1.5f, hs[k++]));
                }
                foreach (var (bp, w, d, h) in boxes)
                {
                    low.Box(new Vector3(bp.x, y0 + h * 0.5f, bp.y), new Vector3(w, h, d), 0, Vector3.down);
                    casters.Add((RectOf(bp, w, d), y0 + h));
                }
            }

            // Sun shadows, flat on the ground: each footprint swept away from the sun by height / tan(elevation).
            var sunFlat = new Vector2(towardSun.x, towardSun.z);
            if (towardSun.y > 0.05f && sunFlat.sqrMagnitude > 1e-4f)
            {
                Vector2 perMetre = -sunFlat / towardSun.y;
                float y = y0 + 0.3f;
                Vector3 P(Vector2 q) => new Vector3(q.x, y, q.y);
                foreach (var (rect, top) in casters)
                {
                    Vector2 o = perMetre * Mathf.Max(0f, top - y0);
                    Vector2[] k = { new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMax, rect.yMin), new Vector2(rect.xMax, rect.yMax), new Vector2(rect.xMin, rect.yMax) };
                    shadows.Quad(P(k[0] + o), P(k[1] + o), P(k[2] + o), P(k[3] + o), Vector3.up);
                    for (int e = 0; e < 4; e++)
                    {
                        Vector2 a = k[e], b = k[(e + 1) % 4];
                        Vector2 outward = new Vector2(b.y - a.y, a.x - b.x);
                        if (Vector2.Dot(outward, o) <= 0f) continue;   // only the edges facing away from the sun sweep new ground
                        shadows.Quad(P(a), P(b), P(b + o), P(a + o), Vector3.up);
                    }
                }
            }

            Emit(root, "EndingCity_Ground", GroundQuad(c, y0), new[] { m.Ground });
            Emit(root, "EndingCity_Paving", paving, new[] { m.Plaza });
            Emit(root, "EndingCity_Shadows", shadows, new[] { m.Shadow });
            Emit(root, "EndingCity_Lines", lines, new[] { m.TowerBand, m.Line });
            Emit(root, "EndingCity_Low", low, new[] { m.Low });
            Emit(root, "EndingCity_Towers", towers, new[] { m.Tower, m.TowerBand });
            return root;
        }

        /// <summary>Three tiers, a slab line every second storey group, a parapet per tier and a crown. Returns the top (world y).</summary>
        static float Tower(PartMeshBuilder b, Vector2 p, float w, float d, float y0, float h, System.Random rng)
        {
            float[] share = { 0.56f, 0.29f, 0.15f };
            float y = y0, sw = w, sd = d;
            for (int t = 0; t < 3; t++)
            {
                float th = h * share[t];
                b.Box(new Vector3(p.x, y + th * 0.5f, p.y), new Vector3(sw, th, sd), 0, Vector3.down);
                float step = 9f + rng.Next(3) * 2f;
                for (float s = step; s < th - 3f; s += step)
                    b.Box(new Vector3(p.x, y + s, p.y), new Vector3(sw + 1.6f, 0.8f, sd + 1.6f), 1);
                y += th;
                b.Box(new Vector3(p.x, y - 0.2f, p.y), new Vector3(sw + 2.2f, 1.1f, sd + 2.2f), 1);
                sw *= 0.78f;
                sd *= 0.78f;
            }
            b.Box(new Vector3(p.x, y + 4f, p.y), new Vector3(sw * 0.45f, 8f, sd * 0.45f), 0, Vector3.down);
            return y + 8f;
        }

        static PartMeshBuilder GroundQuad(Vector2 c, float y0)
        {
            var g = new PartMeshBuilder();
            float r = Radius + 1400f;   // past the far clip plane in every direction: the haze, not an edge, ends the ground
            g.Quad(new Vector3(c.x - r, y0 + 0.05f, c.y - r), new Vector3(c.x + r, y0 + 0.05f, c.y - r),
                new Vector3(c.x + r, y0 + 0.05f, c.y + r), new Vector3(c.x - r, y0 + 0.05f, c.y + r), Vector3.up);
            return g;
        }

        static Rect RectOf(Vector2 centre, float w, float d) => new Rect(centre.x - w * 0.5f, centre.y - d * 0.5f, w, d);

        /// <summary>Axis-aligned rect round the segment a–b (axis-aligned itself), <paramref name="half"/> to each side.</summary>
        static Rect SpanRect(Vector2 a, Vector2 b, Vector2 across, float half)
        {
            Vector2 lo = Vector2.Min(a, b) - new Vector2(Mathf.Abs(across.x), Mathf.Abs(across.y)) * half;
            Vector2 hi = Vector2.Max(a, b) + new Vector2(Mathf.Abs(across.x), Mathf.Abs(across.y)) * half;
            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }

        static void Emit(GameObject root, string name, PartMeshBuilder b, Material[] mats)
        {
            if (b.Triangles == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Bake(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
