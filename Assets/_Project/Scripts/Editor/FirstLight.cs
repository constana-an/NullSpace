using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.EditorTools
{
    // All measurements are room-local. Only the air moves. The opaque trim shares one material.
    static class FirstLight
    {
        static readonly Color Ink = C(0x28273e), Deep = C(0x35384f), Verdigris = C(0x527978), Mint = C(0x94b0a0);
        static readonly Color Brass = C(0xde955c), Honey = C(0xffcc78), Sun = C(0xffefd0), Rose = C(0xbb6754);
        static readonly Color Glass = C(0x83a7aa), Cloud = C(0xffdeb3), Leaf = C(0x61816c);

        static Color C(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
        static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, a);

        // A seven-pane sunrise transom. The small panes, the hub and the stepped
        // brass sill repeat at different scales on the shed, the clerestory and the turntable.
        static void Fan(PaintedSheet s, float x, float y, float r, float z)
        {
            s.Arc(x, y, r, 0, 0, 180, z, Ink);
            s.Arc(x, y, r * .95f, r * .91f, 0, 180, z + .004f, Brass);
            for (int i = 0; i < 7; ++i)
            {
                float a = i * (180f / 7);
                Color glass = i == 3 ? Sun : i == 1 || i == 5 ? Glass : Honey;
                s.Arc(x, y, r * .86f, r * .33f, a + 2, a + 180f / 7 - 2, z + .009f, glass);
                s.Arc(x, y, r * .86f, r * .78f, a + 2, a + 180f / 7 - 2, z + .013f, Color.Lerp(glass, Rose, .5f));
            }
            s.Arc(x, y, r * .265f, 0, 0, 180, z + .012f, Sun);
            s.Rail(x, y, 2.15f * r, .09f * r, z + .035f, .06f, Ink);
            s.Panel(x, y, 1.95f * r, .028f * r, z + .039f, Brass);
        }

        // The vine always grows from one end of the sash, never across its centre.
        static void Sprig(PaintedSheet s, float x, float y, float side, float length, float z, int count)
        {
            float X(float t) => x + side * (.18f * t + .07f * Mathf.Sin(t * 7));
            for (int i = 0; i < count; ++i)
            {
                float a = (float)i / count, b = (i + 1f) / count;
                float h = y - length * a, p = X(a), dir = (i%2 == 0 ? 1 : -1) * side;
                s.Line(p, h, X(b), y - length * b, .021f, z, Deep);
                float w = dir * (.12f + .07f * Mathf.Cos(i * 4.1f)) * (1 - .32f * a);
                float d = .13f + .055f * Mathf.Sin(i * 3.7f);
                Color tint = i%5 == 2 ? Brass : i%3 == 1 ? Mint : Leaf;
                float k = z + .005f + i * .001f;
                s.Quad(s.P(p, h, k), s.P(p + .75f * w, h - .11f * d, k + .01f), s.P(p + w, h - d, k + .04f),
                       s.P(p + .28f * w, h - .83f * d, k + .02f), tint, Color.Lerp(tint, Deep, .34f));
                s.Line(p, h, p + .68f * w, h - .57f * d, .009f, k + .032f, Deep);
            }
        }

        static void Dust(PaintedSheet air, Vector3 center, Vector3 size, int count, float radius = .014f)
        {
            var random = new System.Random(113 + count);
            float U() => (float)random.NextDouble();
            for (int i = 0; i < count; ++i)
            {
                var p = center + Vector3.Scale(size, new Vector3(U() - .5f, U() - .5f, U() - .5f));
                var c = Fade(Sun, .32f + U() * .54f);
                air.Quad(p, p, p, p, c, c, new Vector2(radius * (.36f + U()), U()));
            }
        }

        static void Corridor(LevelBuildContext ctx)
        {
            // The trailing vines mark the same pair of windows when viewed
            // from A at spawn and again on the left in B after the crossing.
            foreach (bool east in new[] { true, false })
            {
                Transform room = ctx.Rooms[east ? "Room_A" : "Room_B"];
                var s = new PaintedSheet();
                var air = new PaintedSheet();
                float sign = east ? 1 : -1;
                foreach (float at in new[] { -8f, -3f, 2f, 7f })
                {
                    s.Face(new Vector3(1.94f * sign, 0, at), Vector3.back * sign, Vector3.up);
                    s.Rail(0, .785f, 3.20f, .084f, .105f, .16f, Deep);
                    s.Panel(0, .8f, 3.10f, .024f, .107f, Brass);
                    // Top lights leave a clear view at both standing and crouched eye heights.
                    s.Rail(0, 2.48f, 2.99f, .054f, .048f, .055f, Ink);
                    for (int i = -1; i <= 1; ++i)
                    {
                        float u = i * .972f;
                        s.Panel(u, 2.635f, .93f, .258f, .005f, i == 0 ? Honey : Glass);
                        s.Panel(u, 2.66f, .90f, .155f, .012f, i == 0 ? Sun : Mint);
                        s.Line(u - .31f, 2.51f, u - .14f, 2.76f, .024f, .022f, Ink);
                        s.Line(u + .31f, 2.51f, u + .14f, 2.76f, .024f, .022f, Ink);
                    }
                    if (at == -8 || at == 2)
                    {
                        float side = at == -8 ? 1 : -1;
                        Sprig(s, side * sign * 1.25f, 2.89f, -side * sign, at == -8 ? 1.34f : .72f, .13f, at == -8 ? 12 : 7);
                    }
                }

                s.Face(new Vector3(0, 0, east ? 9.96f : -9.96f), Vector3.right * sign, Vector3.up);
                // Side panels mark the two ends of the same passage without
                // overlaying the door film, the link readout or the floor.
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * 1.59f;
                    s.Rail(x, 1.48f, .18f, 2.78f, .082f, .13f, Deep);
                    s.Panel(x, 1.55f, .112f, 2.53f, .087f, Verdigris);
                    s.Panel(x, 1.63f, .02f, 2.12f, .093f, Honey);
                    s.Rail(x, 2.55f, .25f, .064f, .116f, .08f, Brass);
                    Fan(s, x, 2.9f, .21f, .105f);
                }

                // The lattice of the existing skylight already casts real shadows.
                // Add only soft glints and leaf silhouettes within the lit strip.
                float lane = -.68f;
                for (int i = 0; i < 3; i++)
                {
                    float z = -6.45f + 6f * i;
                    Dust(air, new Vector3(lane, 1.84f, z), new Vector3(1.54f, 3.27f, 3.6f), 35 + i);
                    for (int j = 0; j < 13; ++j)
                    {
                        float a = j * .56f + i * 2;
                        Vector3 start = new Vector3(lane + .57f * Mathf.Sin(a), .013f, z + .43f * Mathf.Cos(a * 2) + .57f * j / 13);
                        var d = new Vector3(-.21f + .041f * Mathf.Sin(a), 0, .15f * Mathf.Cos(2 * a));
                        Vector3 e = new Vector3(d.z, 0, -d.x) * .23f;
                        air.Quad(start, start + d * .4f + e, start + d, start + d * .65f - e, Fade(Deep, .24f), Fade(Deep, .08f), new Vector2(-1, a));
                    }
                }
                string key = east?"GalleryA":"GalleryB";
                s.Save(room, key);
                air.Save(room, key, true);
            }
        }

        static void Sash(PaintedSheet s, float x, float y, float k, float z)
        {
            s.Rail(x, y, 2.13f * k, 1.37f * k, z, .095f, Ink);
            s.Panel(x, y, 1.99f * k, 1.25f * k, z + .007f, Brass);
            s.Panel(x, y, 1.94f * k, 1.20f * k, z + .012f, Deep);
            for (int i = -1; i <= 1; ++i)
            {
                float p = x + i * .62f * k;
                s.Panel(p, y - .135f * k, .573f * k, .81f * k, z + .019f, i == 0 ? Cloud : Glass);
                s.Panel(p, y + .43f * k, .573f * k, .22f * k, z + .02f, i == 0 ? Sun : Honey);
                s.Panel(p, y + .165f * k, .57f * k, .15f * k, z + .024f, i == 0 ? Honey : Verdigris);
                s.Line(p - .27f * k, y - .27f * k, p + .15f * k, y + .145f * k, .042f * k, z + .032f, Sun);
                s.Line(p - .15f * k, y - .265f * k, p + .25f * k, y + .13f * k, .016f * k, z + .033f, Sun);
            }
            s.Rail(x, y - .68f * k, 2.36f * k, .09f * k, z + .085f, .20f, Deep);
            s.Panel(x, y - .67f * k, 2.28f * k, .025f * k, z + .09f, Honey);
            Fan(s, x, y + .63f * k, .63f * k, z + .056f);
        }

        // The two bronze witness marks sit at y = 1.71. Keep the lamp above them
        // and the enamel kick panel below, leaving the jamb and the glass clear.
        static void Porch(PaintedSheet s, PaintedSheet air, float x)
        {
            s.Rail(x, .49f, .292f, .91f, -.018f, .075f, Deep);
            s.Quad(s.P(x-.117f,.15f,-.011f), s.P(x+.117f,.15f,-.011f),
                   s.P(x+.117f,.90f,-.011f), s.P(x-.117f,.90f,-.011f), Verdigris, Mint);
            s.Rail(x, .952f, .319f, .056f, .023f, .11f, Brass);
            for (int i = -1; i <= 1; ++i)
                s.Panel(x + i*.066f, .49f, .033f, i == 0 ? .54f : .37f, -.004f, Verdigris);

            s.Rail(x, 2.08f, .216f, .43f, .047f, .14f, Deep);
            s.Quad(s.P(x-.079f,1.9f,.054f), s.P(x+.079f,1.9f,.054f),
                   s.P(x+.079f,2.26f,.054f), s.P(x-.079f,2.26f,.054f), Honey, Sun);
            s.Panel(x, 2.175f, .176f, .026f, .062f, Brass);
            s.Rail(x, 2.304f, .275f, .049f, .074f, .164f, Verdigris);
            s.Rail(x, 1.864f, .241f, .048f, .065f, .15f, Brass);
            air.Quad(s.P(x-.094f,1.844f,-.058f), s.P(x+.094f,1.844f,-.058f),
                     s.P(x+.155f,1.36f,-.058f), s.P(x-.155f,1.36f,-.058f), Fade(Honey,.66f), Fade(Honey,0));
        }

        // A folded copper window box. The leaves share a single batch with the
        // sash and stay below its glass. Stagger their tips on the two elevations.
        static void WindowBox(PaintedSheet s, PaintedSheet air, int side)
        {
            s.Rail(0, .534f, 1.83f, .245f, .158f, .232f, Deep);
            s.Quad(s.P(-.862f,.455f,.165f), s.P(.862f,.455f,.165f),
                   s.P(.862f,.644f,.165f), s.P(-.862f,.644f,.165f), C(0x8f5046), Brass);
            s.Rail(0, .658f, 1.91f, .047f, .187f, .24f, Verdigris);
            for (int i = -9; i <= 9; ++i)
            {
                float x = i * .088f, z = .071f + .065f * Mathf.Cos(i * 1.4f);
                float w = .149f * Mathf.Sin(4.2f*i + side), h = .173f + .082f * Mathf.Cos(i*3.7f - side);
                Color tip = i % 5 == 0 ? C(0xed9866) : i % 3 == 0 ? Mint : C(0x9caa70);
                s.Quad(s.P(x,.665f,z), s.P(x+.47f*w-.06f,.75f,z+.014f),
                       s.P(x+w,.69f+h,z+.052f), s.P(x+.47f*w+.06f,.75f,z+.02f), Verdigris, tip);
            }
            air.Quad(s.P(-.93f,.42f,-.032f), s.P(.93f,.42f,-.032f),
                     s.P(1.02f,.285f,-.032f), s.P(-.87f,.285f,-.032f), Fade(Ink,.53f), Fade(Ink,0));
        }

        // The half sun outside the portal opens into a full rosette in the hall.
        // Leave a gap around the centre joint, keeping the baked paving visible.
        static void SunInlay(PaintedSheet s, float r, Color edge, Color stone)
        {
            s.Arc(0, 0, r, .938f*r, 2, 178, 0, edge);
            s.Arc(0, 0, .878f*r, .846f*r, 2, 178, 0, stone);
            s.Arc(0, 0, .285f*r, .195f*r, 7, 173, 0, edge);
            for (int j = 0; j < 7; j++)
            {
                float start = j * 180f / 7, end = (j+1) * 180f / 7;
                Vector3 Ray(float angle, float length)
                {
                    float t = angle * Mathf.Deg2Rad;
                    return s.P(Mathf.Cos(t)*length*r, Mathf.Sin(t)*length*r);
                }
                s.Quad(Ray(start+5,.35f), Ray(end-5,.35f), Ray(end-2,.79f), Ray(start+2,.79f),
                       edge, j == 3 ? edge : stone);
            }
        }

        // Each mass has a sun face, a cooler return and a little reflected pink
        // at street level. No real windows or emissive dots in the distant city.
        static void StreetBlock(PaintedSheet s, Vector3 centre, Vector3 size, Color sun, Color shade)
        {
            foreach (var n in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
            {
                float w = .5f * (n.x == 0 ? size.x : size.z), h = size.y*.5f;
                s.Face(centre + Vector3.Scale(size, n)*.5f, Vector3.Cross(n,Vector3.up), Vector3.up);
                Color high = n.x > 0 || n.z < 0 ? sun : shade;
                s.Quad(s.P(-w,-h),s.P(w,-h),s.P(w,h),s.P(-w,h),Color.Lerp(high,C(0xac8188),.42f),high);
            }
            s.Face(centre, Vector3.right, Vector3.forward);
            s.Panel(0, 0, size.x, size.z, size.y*.5f, sun);
            s.Panel(0, 0, size.x, size.z, -size.y*.5f, shade);
        }

        public static void StreetBridge(PaintedSheet s, Vector3 centre, Vector3 size)
        {
            StreetBlock(s, centre, size, C(0xc49788), C(0x8f6f78));
            StreetBlock(s, centre + Vector3.up*1.37f, size + new Vector3(.46f,-1.54f,.46f),
                        C(0xb78469), C(0x735865));
        }

        // V12-05. The transom sun (ArtVista.ShedTransomSun) stays the focal point: the tower
        // behind it from the spawn is painted calm. The landmark stands at ArtVista.ShedLandmarkBearing.
        enum Roof { Terraces, Calm, Staggered, Flat }

        static float Bearing(Vector2 v) => Mathf.Repeat(Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg, 360f);

        // The near ring of the shed's street. No random numbers: footprints come from ArtVista's
        // stream, every variation here is keyed by the tower's index.
        public static void StreetSkyline(PaintedSheet s, LevelLayout level, System.Collections.Generic.List<(Vector2 c, float w, float d, float h)> blocks,
                                         float ground, Rect keep, ArtVista.ShedSkyline scheme)
        {
            if (blocks.Count == 0) return;
            RoomLayout room = level.rooms.Find(r => r.roomId == "Room_Y");
            Vector3 yardAt = room != null ? room.position : Vector3.zero;
            Vector2 yard = new Vector2(yardAt.x, yardAt.z);
            Vector3 sun3 = yardAt + ArtVista.ShedTransomSun;
            Vector2 eye = new Vector2(level.playerSpawn.position.x, level.playerSpawn.position.z);
            float sunBearing = Bearing(new Vector2(sun3.x, sun3.z) - eye);

            // Behind the transom sun from the spawn: the tower's angular half-width plus a margin.
            bool Backdrop(int i)
            {
                var b = blocks[i];
                Vector2 v = b.c - eye;
                float half = Mathf.Atan2(.5f * new Vector2(b.w, b.d).magnitude, v.magnitude) * Mathf.Rad2Deg;
                return Mathf.Abs(Mathf.DeltaAngle(Bearing(v), sunBearing)) < half + 3f;
            }

            int landmark = -1;
            float best = float.MaxValue, maxH = 0;
            for (int i = 0; i < blocks.Count; ++i)
            {
                maxH = Mathf.Max(maxH, blocks[i].h);
                if (Backdrop(i)) continue;
                float off = Mathf.Abs(Mathf.DeltaAngle(Bearing(blocks[i].c - yard), ArtVista.ShedLandmarkBearing));
                if (off < best) { best = off; landmark = i; }
            }

            Roof Plain() => scheme == ArtVista.ShedSkyline.Spire ? Roof.Calm
                          : scheme == ArtVista.ShedSkyline.Cornices ? Roof.Staggered : Roof.Terraces;
            for (int i = 0; i < blocks.Count; ++i)
            {
                var b = blocks[i];
                bool quiet = Backdrop(i);
                Roof roof = quiet ? Roof.Flat : i == landmark && scheme == ArtVista.ShedSkyline.Cornices ? Roof.Flat : Plain();
                StreetTower(s, i, b.c, b.w, b.d, b.h, ground, roof, quiet, keep);
            }
            if (landmark < 0) return;

            var m = blocks[landmark];
            Vector2 toYard = (yard - m.c).normalized;
            if (scheme == ArtVista.ShedSkyline.Cornices)
                Ziggurat(s, m.c, m.w, m.d, m.h, maxH, toYard);
            else if (scheme != ArtVista.ShedSkyline.Bridge || !Gallery(s, blocks, landmark, keep, toYard))
                Spire(s, m.c, m.w, m.d, m.h, maxH, toYard);   // Bridge falls back to the spire when no neighbour fits
        }

        // A half sun of seven rays, the shed's transom motif at street scale.
        // r <= 3 keeps PaintedSheet.Arc at 7.5 degree steps.
        static void Crown(PaintedSheet s, Vector2 at, float y, float r, Vector2 facing)
        {
            Vector3 n = new Vector3(facing.x, 0, facing.y);
            s.Face(new Vector3(at.x, 0, at.y), Vector3.Cross(n, Vector3.up), Vector3.up);
            Color ring = C(0xc98a5e), ray = C(0xf3d2a8), tip = Color.Lerp(Honey, Cloud, .5f);
            s.Arc(0, y, r, .88f*r, 0, 180, 0, ring);
            for (int j = 0; j < 7; j++)
            {
                float start = j * 180f / 7, end = (j+1) * 180f / 7;
                Vector3 Ray(float angle, float length)
                {
                    float t = angle * Mathf.Deg2Rad;
                    return s.P(Mathf.Cos(t)*length*r, y + Mathf.Sin(t)*length*r);
                }
                s.Quad(Ray(start+3,.36f), Ray(end-3,.36f), Ray(end-1.5f,.82f), Ray(start+1.5f,.82f),
                       ray, j == 3 ? Sun : tip);
            }
            s.Arc(0, y, .28f*r, 0, 0, 180, 0, Honey);
            s.Panel(0, y - .14f, 2.1f*r, .28f, 0, ring);
        }

        // Spire: a 3.2 m shaft on the landmark's roof, nudged towards the yard,
        // collared in bronze, a pale lantern and the half-sun crown on top.
        static void Spire(PaintedSheet s, Vector2 p, float w, float d, float h, float maxH, Vector2 toYard)
        {
            Vector2 q = p + toYard * (Mathf.Min(w, d) * .2f);
            Vector3 At(float y) => new Vector3(q.x, y, q.y);
            Color bronze = C(0xaa7360), umber = C(0x685364);
            const float sw = 3.2f;
            float y0 = h + .70f, top = Mathf.Max(maxH + 3.5f, y0 + 16f), rise = top - y0;
            StreetBlock(s, At(y0 + rise*.5f), new Vector3(sw, rise, sw), C(0xefcdb3), C(0x9a7681));
            StreetBlock(s, At(y0 + rise*.42f), new Vector3(sw+.5f, .7f, sw+.5f), bronze, umber);
            StreetBlock(s, At(top - .30f), new Vector3(sw+.7f, .7f, sw+.7f), bronze, umber);
            // Lantern floor at top+.03: inside the collar, never on the shaft's top face.
            StreetBlock(s, At(top + 1.33f), new Vector3(2.4f, 2.6f, 2.4f), C(0xf6dcc0), C(0xa98590));
            StreetBlock(s, At(top + 2.75f), new Vector3(3f, .5f, 3f), bronze, umber);
            Crown(s, q, top + 3.05f, 3f, toYard);
        }

        // Cornices: the landmark climbs in four corner-pushed steps, each stepping towards the yard.
        static void Ziggurat(PaintedSheet s, Vector2 p, float w, float d, float h, float maxH, Vector2 toYard)
        {
            // The tower itself was painted with a flat roof; its parapet is already there.
            Color stucco = C(0xf0c6ab), dusk = C(0x9a7681), bronze = C(0xaa7360), umber = C(0x685364);
            // Tops out 10 m over the tallest roof line, clear of every staggered roof (at most +7 m).
            float y = h + .70f, rise = Mathf.Max(4f, (maxH + 10f - y) / 4f);
            for (int i = 0; i < 4; ++i)
            {
                float k = .72f - .13f*i;
                Vector2 o = toYard * (.5f * (1-k) * Mathf.Min(w, d) * .55f);
                Vector3 at = new Vector3(p.x + o.x, 0, p.y + o.y);
                StreetBlock(s, at + Vector3.up*(y + rise*.5f), new Vector3(w*k, rise, d*k), stucco, dusk);
                StreetBlock(s, at + Vector3.up*(y + rise - .36f), new Vector3(w*k+.9f, .8f, d*k+.9f), bronze, umber);
                y += rise;
            }
        }

        // Bridge: a glazed gallery between the landmark and the neighbour it can reach,
        // with a lantern and a small half sun at mid-span. The gallery runs along the
        // dominant axis inside the strip both footprints share across it, so both ends
        // bury in walls. False when no neighbour shares a wide enough strip.
        static bool Gallery(PaintedSheet s, System.Collections.Generic.List<(Vector2 c, float w, float d, float h)> blocks,
                            int landmark, Rect keep, Vector2 toYard)
        {
            var a = blocks[landmark];
            foreach (int j in new[] { landmark - 1, landmark + 1 })
            {
                if (j < 0 || j >= blocks.Count) continue;
                var b = blocks[j];
                Vector2 dir = b.c - a.c;
                if (dir.magnitude > 60f) continue;
                bool alongX = Mathf.Abs(dir.x) > Mathf.Abs(dir.y);
                float ac = alongX ? a.c.y : a.c.x, ah = (alongX ? a.d : a.w) * .5f;
                float bc = alongX ? b.c.y : b.c.x, bh = (alongX ? b.d : b.w) * .5f;
                float lo = Mathf.Max(ac - ah, bc - bh) + .3f, hi = Mathf.Min(ac + ah, bc + bh) - .3f;
                if (hi - lo < 4.9f) continue;   // the widest member (the cornice) is 4.9 m
                float shared = (lo + hi) * .5f;
                Vector2 mid = alongX ? new Vector2((a.c.x + b.c.x) * .5f, shared)
                                     : new Vector2(shared, (a.c.y + b.c.y) * .5f);
                float length = alongX ? Mathf.Abs(dir.x) : Mathf.Abs(dir.y);
                Vector3 Size(float l, float t, float c) => alongX ? new Vector3(l, t, c) : new Vector3(c, t, l);
                var rect = alongX ? new Rect(mid.x - length*.5f, mid.y - 2.5f, length, 5f)
                                  : new Rect(mid.x - 2.5f, mid.y - length*.5f, 5f, length);
                if (rect.Overlaps(keep)) continue;
                float y = Mathf.Min(a.h, b.h) - 5f;
                Vector3 At(float h) => new Vector3(mid.x, h, mid.y);
                StreetBlock(s, At(y), Size(length, .9f, 4.6f), C(0xc49788), C(0x8f6f78));
                StreetBlock(s, At(y + 1.95f), Size(length, 3f, 4f), C(0x9d8790), C(0x6c6178));
                StreetBlock(s, At(y + 3.75f), Size(length, .7f, 4.9f), C(0xaa7360), C(0x685364));
                StreetBlock(s, At(y + 5.75f), new Vector3(3.4f, 3.4f, 3.4f), C(0xf6dcc0), C(0xa98590));
                Crown(s, mid, y + 7.6f, 1.9f, toYard);
                return true;
            }
            return false;
        }

        // Keep the old tower footprints. The lit inward elevations keep their glazed
        // ribbons or bays between proud piers; the shaded ones read as mass, carried by
        // one stair core. The tower behind the transom sun gets tall quiet bays only.
        static void StreetTower(PaintedSheet s, int index, Vector2 p, float w, float d, float h, float ground,
                                Roof roof, bool quiet, Rect keep)
        {
            int style = index % 3;
            Color stucco = style == 0 ? C(0xf0d2b7) : style == 1 ? C(0xe3ad94) : C(0xf1c3aa);
            Color dusk = style == 1 ? C(0x956d78) : C(0xa37f86);
            Color bronze = C(0xaa7360), umber = C(0x685364);
            Vector3 At(float y) => new Vector3(p.x,y,p.y);
            StreetBlock(s, At((ground+h)*.5f), new Vector3(w,h-ground,d), stucco, dusk);

            // Only the two inward elevations are seen from the yard. Window
            // reveals are broad colour facets, without subpixel mullions.
            foreach (var n in new[] { Vector3.left * Mathf.Sign(p.x), Vector3.back * Mathf.Sign(p.y) })
            {
                float span = n.x == 0 ? w : d, depth = n.x == 0 ? d : w;
                Vector3 across = Vector3.Cross(n,Vector3.up), plane = At(0) + n*(depth*.5f);
                s.Face(plane, across, Vector3.up);
                bool lit = n.x > 0 || n.z < 0;
                Color stone = lit ? stucco : dusk;
                Color frame = lit ? C(0x966b65) : umber;
                Color glass = lit ? C(0x90858b) : C(0x70657b);
                Color sky = lit ? C(0xe8c9af) : C(0xc4928e);
                int rows = Mathf.Max(2, Mathf.RoundToInt((h-4)/5.1f));
                int bays = style == 0 ? 2 : style == 1 ? 3 : 4;
                float pitch = (h-4)/rows, bay = (span-2.4f)/bays;
                if (quiet)
                    for (int j = 0; j < bays; ++j)
                    {
                        float x = bay * (j-(bays-1)*.5f), a = x - bay*.36f, b = x + bay*.36f;
                        s.Quad(s.P(a,3.4f,.16f),s.P(b,3.4f,.16f),s.P(b,h-3f,.16f),s.P(a,h-3f,.16f),
                               Color.Lerp(glass,sky,.18f), glass);
                    }
                else if (lit)
                    for (int j = 0; j < bays; ++j)
                    {
                        float x = bay * (j-(bays-1)*.5f);
                        float a = x - bay*.39f, b = x + bay*.39f;
                        if (style == 2)
                            s.Panel(x,(h+2)*.5f,bay*.91f,h-4,.08f,Color.Lerp(stone,frame,.42f));
                        for (int i = 0; i < rows; ++i)
                        {
                            float bottom = 3.4f + i*pitch, top = bottom + pitch*(style == 0 ? .45f : .63f);
                            Color reflection = (index+3*j+i)%7 == 0 ? sky : Color.Lerp(glass, sky, .32f);
                            s.Quad(s.P(a,bottom,.16f),s.P(b,bottom,.16f),s.P(b,top,.16f),s.P(a,top,.16f),
                                   reflection, glass);
                            s.Panel(x,top+.16f,b-a,.32f,.16f,frame);
                            if (style == 0)
                                s.Panel(x+bay*.13f,(top+bottom)*.5f,.43f,top-bottom,.24f,stone);
                        }
                    }
                // Piers between the bays stand proud of glass and ribbons, so the
                // sunlit face reads as wall between windows, not a sheet of panes.
                if (lit || quiet)
                    for (int j = 1; j < bays; ++j)
                        s.Rail(bay*(j-bays*.5f), (h+1f)*.5f, bay*.2f, h-3.4f, .46f, .46f, stone);
                foreach (int sign in new[] { -1, 1 })
                {
                    float x = sign*(span*.5f-.77f);
                    s.Panel(x,h*.5f,.66f,h-.8f,.11f,Color.Lerp(stone,frame,.58f));
                    s.Panel(x,h-2.48f,.39f,2.52f,.19f,lit ? C(0xf6ce90) : C(0xc18a77));
                }
                if (style != 2 && !quiet)
                    for (int i = 1; i < rows; i+=2)
                        s.Panel(0, 2.64f+i*pitch,span,.43f,.31f,frame);

                if (lit || quiet) continue;
                // A stair core stands out of the shaded face and rises past the parapet.
                // It never reaches into the yard's clearance.
                float cw = Mathf.Max(2.6f, span*.2f), xc = (index%2 == 0 ? -1 : 1) * span*.22f;
                foreach (float proj in new[] { 2.4f, 1.6f })
                {
                    Vector3 front = plane + across*xc + n*proj;
                    Vector3 half = across*(cw*.5f);
                    Vector3 c0 = plane + across*xc - half, c1 = front + half;
                    var rect = Rect.MinMaxRect(Mathf.Min(c0.x,c1.x), Mathf.Min(c0.z,c1.z), Mathf.Max(c0.x,c1.x), Mathf.Max(c0.z,c1.z));
                    if (rect.Overlaps(keep)) continue;
                    float hc = h + 1.6f - ground;
                    Vector3 centre = plane + across*xc + n*((proj-.3f)*.5f) + Vector3.up*(ground + hc*.5f);
                    float deep = proj + .3f;
                    StreetBlock(s, centre, n.x == 0 ? new Vector3(cw, hc, deep) : new Vector3(deep, hc, cw), stucco, dusk);
                    s.Face(front + n*.02f, across, Vector3.up);
                    s.Quad(s.P(-.28f,3.4f),s.P(.28f,3.4f),s.P(.28f,h-2f),s.P(-.28f,h-2f), glass, sky);
                    break;
                }
            }

            StreetBlock(s, At(h+.32f), new Vector3(w+.74f,.88f,d+.74f), bronze, umber);
            float y = h+.70f;
            if (roof == Roof.Terraces)
            {
                for (int i = 0; i <= style; ++i)
                {
                    float k = .74f - .195f*i, rise = style == 0 ? 2.3f : 3.08f-i*.56f;
                    StreetBlock(s,At(y+rise*.5f),new Vector3(w*k,rise,d*k),stucco,dusk);
                    StreetBlock(s,At(y+rise-.31f),new Vector3(w*k+.51f,.66f,d*k+.51f),bronze,umber);
                    y += rise;
                }
                if (style == 1)
                {
                    StreetBlock(s, At(y+1.73f), new Vector3(3,3.55f,3), C(0xd4a685), dusk);
                    StreetBlock(s, At(y+4.52f), new Vector3(.91f,2.2f,.91f), bronze, umber);
                }
            }
            else if (roof == Roof.Calm && style != 1)
            {
                // One plant room, pushed to the corner away from the yard.
                float kw = style == 0 ? .42f : .3f, kd = style == 0 ? .3f : .44f, rise = style == 0 ? 2.6f : 3.9f;
                Vector3 c = At(y+rise*.5f) + new Vector3(Mathf.Sign(p.x)*w*(1-kw)*.38f, 0, Mathf.Sign(p.y)*d*(1-kd)*.38f);
                StreetBlock(s, c, new Vector3(w*kw, rise, d*kd), stucco, dusk);
                StreetBlock(s, c + Vector3.up*(rise*.5f-.31f), new Vector3(w*kw+.51f,.66f,d*kd+.51f), bronze, umber);
            }
            else if (roof == Roof.Staggered)
            {
                // Steps pushed into one corner, alternating corners and heights along the ring.
                float sx = (index & 1) == 0 ? 1 : -1, sz = (index & 2) == 0 ? 1 : -1;
                for (int i = 0, steps = 1 + index%2; i < steps; ++i)
                {
                    float k = .66f - .2f*i, rise = 2.4f + 1.5f*((index+i)%2);
                    Vector3 o = new Vector3(sx*w*(1-k)*.4f, 0, sz*d*(1-k)*.4f);
                    StreetBlock(s, At(y+rise*.5f)+o, new Vector3(w*k,rise,d*k), stucco, dusk);
                    StreetBlock(s, At(y+rise-.31f)+o, new Vector3(w*k+.51f,.66f,d*k+.51f), bronze, umber);
                    y += rise;
                }
            }
        }

        // Low garden walls are part of the navigable yard. Keep the crown below
        // the gate plates, with the vines and metalwork tight to the solid walls.
        static void Courtyard(PaintedSheet s, PaintedSheet air)
        {
            foreach (var n in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                s.Face(-n*9.645f, Vector3.Cross(n,Vector3.up), Vector3.up);
                Color stone = n.x > 0 || n.z < 0 ? C(0xe7c7a9) : C(0xb08f93);
                // Butt the corner returns against each other without overlapping caps.
                float span = n.x == 0 ? 19.26f : 19.12f;
                s.Rail(0, 2.15f, span, .106f, .082f, .17f, Deep);
                s.Panel(0, 2.126f, span-.05f, .038f, .093f, Brass);
                s.Rail(0, .164f, span, .29f, .045f, .14f, Verdigris);
                s.Panel(0, .283f, span-.08f, .04f, .052f, Mint);
                for (int i = -2; i <= 2; i++)
                {
                    float x = i*3.83f;
                    s.Quad(s.P(x-1.86f,.32f), s.P(x+1.86f,.32f), s.P(x+1.86f,.92f), s.P(x-1.86f,.92f),
                           Color.Lerp(stone,Deep,.24f),stone);
                    s.Panel(x,.878f,3.68f,.057f,.012f,C(0xaf8166));
                }
                air.Quad(s.P(-9.6f,2.10f,.016f),s.P(9.6f,2.10f,.016f),
                         s.P(9.6f,1.78f,.016f),s.P(-9.6f,1.62f,.016f), Fade(Deep,.36f),Fade(Deep,0));
                air.Quad(s.P(-9.6f,.016f,.05f),s.P(9.6f,.016f,.05f),
                         s.P(9.6f,.016f,.68f),s.P(-9.6f,.016f,.68f), Fade(Ink,.4f),Fade(Ink,0));
                foreach (int sign in new[] { -1, 1 })
                {
                    // Keep the return by the garden gate bare. Stagger the other
                    // baskets so the two views through the shed read differently.
                    if (n.x < 0 && sign < 0) continue;
                    float x = sign*(5.28f + .96f*sign*n.x + 1.59f*n.z);
                    s.Rail(x, 2.18f, 2.41f, .195f, .136f, .23f, Verdigris);
                    s.Panel(x, 2.19f, 2.28f, .044f, .145f, Honey);
                    Sprig(s,x-.91f,2.11f,1,.68f+.21f*sign,.099f,6);
                    Sprig(s,x+.18f,2.11f,-1,.96f-.18f*sign,.105f,8);
                    if (sign*n.z <= 0) Sprig(s,x+.94f,2.11f,-1,.48f,.11f,4);
                }
            }
        }

        static void Yard(LevelBuildContext ctx)
        {
            var s = new PaintedSheet();
            var air = new PaintedSheet();
            Transform room = ctx.Rooms["Room_Y"];
            HallFoot(air, 0, 0, 1.814f, 1.814f, .78f);
            Courtyard(s, air);
            foreach (int sign in new[] { -1, 1 })
            {
                // Keep the small house's scale obvious even when the front
                // opening fills the view. The side glass is opaque back-painted enamel.
                s.Face(new Vector3(sign * 1.87f, 0, 0), Vector3.forward * sign, Vector3.up);
                WindowBox(s, air, sign);
                Sash(s, 0, 1.54f, .92f, .065f);
                s.Rail(0, 2.94f, 3.84f, .11f, .095f, .18f, Ink);
                s.Rail(0, 2.89f, 3.72f, .036f, .10f, .11f, Brass);
                s.Rail(0, .20f, 3.66f, .19f, .045f, .13f, Verdigris);
                foreach (int j in new[] { -1, 1 })
                {
                    s.Rail(j * 1.62f, 1.54f, .12f, 2.72f, .064f, .12f, Deep);
                    s.Panel(j * 1.62f, 1.54f, .038f, 2.51f, .069f, Brass);
                    for (int k = 0; k < 3; k++)
                        s.Rail(j * 1.43f, 2.83f - k * .079f, .32f - k * .068f, .085f, .19f - k * .047f, .15f, Verdigris);
                }
                Sprig(s, -1.41f, 2.87f, 1, 1.21f, .20f, 11);
                Sprig(s, -1.17f, 2.91f, 1, .65f, .205f, 7);

                s.Face(new Vector3(0, 0, sign * 1.89f), Vector3.left * sign, Vector3.up);
                s.Rail(0, 2.985f, 3.88f, .083f, .12f, .23f, Ink);
                s.Panel(0, 2.982f, 3.74f, .024f, .127f, Honey);
                foreach (int j in new[] { -1, 1 })
                {
                    Porch(s, air, j * 1.427f);
                    s.Rail(j * 1.67f, 1.54f, .128f, 2.72f, .038f, .14f, Deep);
                    s.Panel(j * 1.67f, 1.54f, .032f, 2.51f, .047f, Brass);
                    s.Rail(j * 1.67f, .20f, .22f, .27f, .08f, .17f, Verdigris);
                    s.Rail(j * 1.67f, 2.84f, .28f, .17f, .10f, .18f, Verdigris);
                    s.Panel(j * .94f, 2.68f, .83f, .055f, .063f, Brass);
                }
                air.Quad(s.P(-1.8f,2.96f,-.045f), s.P(1.8f,2.96f,-.045f),
                         s.P(1.8f,2.51f,-.045f), s.P(-1.8f,2.32f,-.045f), Fade(Deep,.49f), Fade(Deep,0));
                Fan(s, 0, 3.025f, .57f, .16f);
                Sprig(s, -1.64f, 2.93f, 1, .69f, .145f, 7);

                s.Face(new Vector3(0, .023f, sign * 1.97f), Vector3.right * sign, Vector3.forward * sign);
                SunInlay(s, 1.055f, Verdigris, C(0xbb8861));
            }
            s.Save(room,"Gatehouse");
            air.Save(room,"Gatehouse", true);
        }

        // Four tapered strips, packed into the existing transparent sheet. The outer
        // corners meet along the diagonals, so contact colour is never applied twice.
        static void HallFoot(PaintedSheet air, float x, float z, float w, float d, float reach, bool againstWall = false)
        {
            Vector3 centre = new Vector3(x, .008f, z);
            foreach (var normal in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                if (againstWall && normal.z < 0) continue;
                Vector3 along = Vector3.Cross(Vector3.up, normal);
                float halfSpan = normal.x == 0 ? w : d;
                Vector3 mid = centre + normal * (normal.x == 0 ? d : w);
                Vector3 a = mid - along * halfSpan, b = mid + along * halfSpan;
                Vector3 c = b + reach * (normal + along), e = a + reach * (normal - along);
                if (againstWall) { c.z = Mathf.Max(c.z, -16f); e.z = Mathf.Max(e.z, -16f); }
                air.Quad(a, b, c, e, Fade(Ink, .56f), Fade(Ink, 0));
            }
        }

        static void HallGallery(PaintedSheet s, PaintedSheet air)
        {
            // Fanlight ribs and the soft pool below each sill. Keep the opening
            // clear so the glass and the baked sun patch still agree.
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 right = Vector3.back * side;
                // A deep dado returns into the divider. The east and west faces
                // pick up different colours from the sunlit and shaded walls.
                s.Face(new Vector3(side*11.875f, 0, -6.2f), right, Vector3.up);
                Color wood = side > 0 ? C(0x4b4b60) : C(0x9f7870);
                s.Quad(s.P(-9.75f,.33f), s.P(9.75f,.33f), s.P(9.75f,1.46f), s.P(-9.75f,1.46f),
                       Color.Lerp(wood,Ink,.64f), wood);
                s.Rail(0, 1.435f, 19.5f, .123f, .101f, .15f, Deep);
                s.Panel(0, 1.46f, 19.48f, .045f, .11f, Brass);
                for (int i = -2; i <= 2; i++)
                {
                    float x = i * 4;
                    s.Panel(x, .846f, 3.34f, .81f, .009f, Color.Lerp(wood, Ink, .39f));
                    s.Panel(x, .837f, 3.18f, .68f, .017f, Color.Lerp(wood, Ink, .19f));
                }
                air.Quad(s.P(-9.75f,.012f,.08f), s.P(9.75f,.012f,.08f),
                         s.P(9.75f,.012f,1.34f), s.P(-9.75f,.012f,1.34f), Fade(Ink,.56f), Fade(Ink,0));
                foreach (float z in new[] { -13.5f, -9.25f, -5f, -.75f })
                {
                    s.Face(new Vector3(side * 11.86f, 0, z), right, Vector3.up);
                    s.Rail(0, 5.19f, 3.03f, .16f, .24f, .30f, Deep);
                    s.Panel(0, 5.22f, 2.91f, .042f, .25f, Brass);
                    foreach (float sign in new[] { -1f, 1f })
                    {
                        s.Rail(sign * 1.31f, 6.49f, .14f, 2.52f, .083f, .17f, Verdigris);
                        s.Rail(sign * 1.07f, 4.9f, .20f, .48f, .16f, .23f, Deep);
                        s.Panel(sign * 1.07f, 4.94f, .066f, .23f, .17f, Brass);
                    }
                    s.Rail(0, 7.81f, 2.97f, .14f, .13f, .20f, Deep);
                    s.Rail(0, 7.96f, 2.41f, .16f, .09f, .14f, Verdigris);
                    s.Panel(0, 7.97f, 1.28f, .06f, .10f, Honey);
                    air.Quad(s.P(-1.62f, 2.32f), s.P(1.62f, 2.32f), s.P(1.18f, 5.12f), s.P(-1.18f, 5.12f),
                        Fade(Honey, 0), Fade(Honey, side > 0 ? .09f : .15f));
                }

                // Low skirting continues around the dividing wall. The ornament
                // sits above the floor and never crosses the moving door faces.
                s.Face(new Vector3(0, 0, 4 + side * .36f), Vector3.left * side, Vector3.up);
                s.Rail(0, .17f, 23.57f, .32f, .10f, .16f, Deep);
                s.Panel(0, .27f, 23.51f, .053f, .11f, Brass);
                for (int j = -2; j <= 2; ++j)
                {
                    float x = 4 * j;
                    s.Rail(x, 1.59f, .29f, 2.66f, .088f, .15f, Verdigris);
                    s.Panel(x, 1.58f, .118f, 2.36f, .10f, Deep);
                    s.Panel(x, 2.55f, .126f, .30f, .11f, Brass);
                }
            }
            foreach (int side in new[] { -1, 1 })
            {
                s.Face(new Vector3(0,.011f,-6f), Vector3.forward*side, Vector3.right*side);
                SunInlay(s, 2.52f, C(0xb08a69), C(0x64545d));
            }
            // Flush brass joint between the two rows of terrazzo under the
            // three panes. The projected window light passes over the joint.
            s.Face(new Vector3(0, .006f, -5.15f), Vector3.right, Vector3.forward);
            s.Panel(0, 0, .082f, 17.74f, 0, C(0x856357));
            for (int i = -2; i <= 1; ++i)
            {
                float z = 4 * i + 3.15f;
                s.Panel(0, z, .24f, .24f, .002f, Deep);
                s.Panel(0, z, .14f, .14f, .004f, Brass);
            }
        }

        // The east windows project across the two piers. Parameterise each fan
        // by its intercept at x=8, so the centre pane stops at the plinth.
        static void HallWindow(PaintedSheet air, float pierZ, float windowZ)
        {
            float slope = (windowZ - pierZ) / (11.86f - 8f);
            Vector3 Floor(float x, float offset) => new Vector3(x, .016f, pierZ + offset + slope * (x - 8));
            void Pane(float lo, float hi, float start, float end, Color a, Color b)
            {
                air.Quad(Floor(start, lo), Floor(start, hi), Floor(end, hi), Floor(end, lo), a, b);
            }

            // The flanking panes clear the silhouette of the square foot even
            // at the more oblique second window. Fade short of the centre inlay.
            Color edge = Fade(Honey, .075f), light = Fade(Cloud, .40f);
            Pane(-.58f, .58f, 10.42f, 8.57f, edge, light);
            foreach (int side in new[] { -1, 1 })
            {
                float inner = side * .78f, outer = side * 1.67f;
                Pane(inner, outer, 10.42f, 8.57f, edge, light);
                Pane(inner, outer, 8.57f, 5.46f, light, Fade(Honey, .29f));
                Pane(inner, outer, 5.46f, 2.82f, Fade(Honey, .29f), Fade(Honey, 0));
            }
            Pane(-.69f, .69f, 7.44f, 3.38f, Fade(Ink, .60f), Fade(Ink, 0));

            // Raking light on the window-facing stone, with a softer return
            // along the north edge. Stay below the bronze collar at 1.95 m.
            Vector3 Stone(float z, float h) => new Vector3(8.481f, h, pierZ + z);
            air.Quad(Stone(-.45f, .55f), Stone(.45f, .55f), Stone(.45f, 1.39f), Stone(-.45f, 1.89f),
                Fade(Honey, .29f), Fade(Sun, .19f));
            Vector3 Rim(float x, float h) => new Vector3(x, h, pierZ + .481f);
            air.Quad(Rim(8.46f, .55f), Rim(8.46f, 1.39f), Rim(7.59f, .84f), Rim(7.59f, .55f),
                Fade(Cloud, .35f), Fade(Honey, .025f));
        }

        static void Hall(LevelBuildContext ctx)
        {
            var s = new PaintedSheet();
            var air = new PaintedSheet();
            var room = ctx.Rooms["Room_HALL"];
            HallGallery(s, air);
            HallWindow(air, -10f, -9.25f);
            HallWindow(air, -2f, -.75f);
            HallFoot(air, 0, -15, 1.99f, 1, .68f, againstWall: true);
            // Three panes of the shed fanlight, over the dais lip and onto the gallery floor.
            for (int j = -1; j <= 1; j++)
            {
                Vector3 a = new Vector3(.47f*j - .77f, .512f, -15.93f);
                Vector3 b = a + Vector3.right * .395f;
                Vector3 sill = new Vector3(.82f, 0, 1.915f);
                var start = Fade(Honey, .21f);
                var bright = Fade(Cloud, .49f);
                air.Quad(a, b, b + sill, a + sill, start, bright);
                var step = new Vector3(.19f, -.494f, .032f);
                a += sill + step;
                b += sill + step;
                var end = new Vector3(1.32f, 0, 2.81f);
                air.Quad(a, b, b + end, a + end, bright, Fade(Honey, .035f));
            }
            // Repeat the shed's three panes at hall scale high above the gallery.
            foreach (int sign in new[] { -1, 1 })
            {
                s.Face(new Vector3(0, 0, 15.78f * sign), Vector3.right * sign, Vector3.up);
                Sash(s, 0, 6.38f, 2.01f, .13f);
                for (int i = 1; i <= 3; ++i)
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * (2.92f + i * .58f);
                    s.Rail(x, 6.44f, .22f, 4.12f - i * .62f, .075f, .16f, Deep);
                    s.Panel(x, 6.44f, .091f, 3.95f - i * .62f, .082f, i == 2 ? Glass : Honey);
                }
                // Keep the cap on the dividing wall continuous.
                s.Face(new Vector3(0, 0, 4 + sign * .39f), Vector3.left * sign, Vector3.up);
                s.Rail(0, 3.35f, 23.85f, .19f, .041f, .11f, Deep);
                s.Panel(0, 3.37f, 23.76f, .037f, .05f, Brass);
                for (int j = -5; j <= 5; ++j)
                {
                    float x = j * 2f;
                    s.Rail(x, 2.98f, .22f, .68f, .09f, .18f, Verdigris);
                    s.Panel(x, 3.04f, .048f, .41f, .098f, Honey);
                }
            }
            // Diffuse pools from the upper row. No real-time lights or additional shadow maps.
            foreach (float z in new[] { -10f, -2f, 10f })
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * 8f;
                    HallFoot(air, x, z, .51f, .51f, .84f);
                    // Carry the oxidised metal and brass down from the high sconces.
                    foreach (var tangent in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                    {
                        s.Face(new Vector3(x, 0, z), tangent, Vector3.up);
                        s.Rail(0, .148f, 1.16f, .292f, .58f, .10f, Deep);
                        s.Rail(0, .363f, 1.12f, .138f, .56f, .08f, Verdigris);
                        s.Panel(0, .394f, 1.09f, .034f, .565f, Brass);
                    }
                    s.Face(new Vector3(x - side * .66f, 0, z), Vector3.back * side, Vector3.up);
                    s.Rail(0, 5.79f, .66f, 1.87f, .06f, .19f, Ink);
                    s.Panel(0, 5.84f, .5f, 1.43f, .08f, Cloud);
                    s.Panel(0, 5.84f, .045f, 1.44f, .09f, Deep);
                    s.Panel(0, 6.26f, .52f, .052f, .10f, Deep);
                    s.Rail(0, 5f, .83f, .14f, .23f, .26f, Brass);
                }
                for (int i = -1; i <= 1; ++i)
                {
                    Vector3 offset = new Vector3(i * .91f, .018f, z);
                    var a = offset + new Vector3(-.37f, 0, -.65f);
                    var b = offset + new Vector3(.36f, 0, -.65f);
                    var skew = new Vector3(-.53f, 0, 2.48f);
                    air.Quad(a, b, b + skew, a + skew, Fade(Honey, .035f), Fade(Cloud, .245f));
                }
                Dust(air, new Vector3(0, 2.85f, z), new Vector3(4, 5.2f, 4.1f), 63, .021f);
            }
            s.Face(new Vector3(5.61f, 0, 13), Vector3.back, Vector3.up);
            Fan(s, 0, 3.81f, 1.2f, .04f);
            for (int j = -1; j <= 1; j += 2)
            {
                s.Rail(1.41f * j, 1.97f, .084f, 3.68f, .001f, .31f, Verdigris);
                s.Panel(1.41f * j, 2.13f, .028f, 2.67f, .008f, Honey);
            }
            s.Save(room,"Hall");
            air.Save(room,"Hall", true);
        }

        static void Plate(Transform room, string socket, Vector3 position, float size)
        {
            var plate = room.Find($"{GreyboxRoomBuilder.DoorSocketsName}/{socket}/{GreyboxRoomBuilder.NameplateName}");
            if (!plate) return;
            plate.localPosition = position;
            plate.localScale = Vector3.one * size;
            if (socket == "Socket_HALL_03")
            {
                var label = plate.Find(GreyboxRoomBuilder.NameplateNameLine);
                if (label) label.localScale *= .82f;
            }
        }

        // Print the upper quadrant on the turning shell itself. The north panel
        // becomes the floor so this must be flush, with no projecting sill.
        static void Rotation(Transform room)
        {
            var s = new PaintedSheet();
            s.Face(new Vector3(0, 0, 3.987f), Vector3.right, Vector3.up);
            s.Arc(0, 2.65f, 2.72f, 2.49f, 0, 180, 0, Ink);
            s.Arc(0, 2.65f, 2.665f, 2.54f, 0, 180, .004f, Verdigris);
            s.Arc(0, 2.65f, 2.455f, 2.42f, 0, 180, .003f, Brass);
            for (int i = 0; i <= 24; i++)
            {
                float angle = i * Mathf.PI / 24f;
                float x = Mathf.Cos(angle), y = Mathf.Sin(angle);
                bool hour = i % 3 == 0;
                float end = hour ? 2.13f : 2.29f;
                s.Line(x * end, 2.65f + y * end, x * 2.41f, 2.65f + y * 2.41f,
                    hour ? .078f : .034f, .006f, hour ? Deep : Brass);
            }
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 2.605f;
                s.Panel(x, 1.5f, .23f, 2.3f, 0, Ink);
                s.Panel(x, 1.5f, .125f, 2.3f, .004f, Verdigris);
                s.Panel(x, 1.5f, .026f, 2.2f, .008f, Honey);
                s.Arc(x, 2.65f, .226f, 0, 0, 360, .012f, Ink);
                s.Arc(x, 2.65f, .149f, 0, 0, 360, .016f, Honey);
                s.Arc(x, 2.65f, .083f, 0, 0, 360, .019f, Rose);
            }
            Fan(s, 0, 5.32f, .65f, .013f);
            s.Face(new Vector3(0, 7.98f, 4), Vector3.right, Vector3.back);
            for (int side = -1; side <= 1; side += 2)
            {
                s.Rail(side * 1.36f, 1.34f, .13f, 2.6f, .043f, .07f, Deep);
                s.Panel(side * 1.36f, 1.4f, .038f, 2.4f, .047f, Honey);
                Fan(s, side * 1.36f, 2.55f, .225f, .055f);
            }
            // The ceiling light used to obscure the live code after the turn.
            Plate(room, "Socket_R_02", new Vector3(2.12f, 2.71f, -.18f), .87f);
            s.Save(room, "Dial");
        }

        static void Window(PaintedSheet s, Vector3 wall, Vector3 right, Color trim, int bars)
        {
            s.Face(wall, right, Vector3.up);
            // All panes remain clear. Vary the number of notches as well as hue
            // so the two sightlines stay distinct in monochrome.
            s.Rail(0, .94f, 3.45f, .11f, .14f, .22f, Deep);
            s.Panel(0, .957f, 3.34f, .032f, .147f, Honey);
            s.Rail(0, 2.716f, 3.48f, .162f, .13f, .18f, Ink);
            s.Panel(0, 2.72f, 3.31f, .09f, .134f, trim);
            foreach (int side in new[] { -1, 1 })
            {
                s.Rail(1.585f * side, 1.81f, .105f, 1.65f, .07f, .12f, Deep);
                s.Panel(1.585f * side, 1.81f, .04f, 1.58f, .076f, trim);
            }
            for (int i = 0; i < bars; i++)
            {
                float x = (i - (bars - 1) * .5f) * .4f;
                s.Rail(x, 2.76f, .24f, .4f, .15f, .18f, Ink);
                s.Panel(x, 2.77f, .155f, .28f, .155f, Honey);
            }
        }

        static void Connection(LevelBuildContext ctx)
        {
            var start = new PaintedSheet();
            Window(start, Vector3.right * 3.96f, Vector3.back, Mint, 1);
            Window(start, Vector3.left * 3.96f, Vector3.forward, Brass, 2);
            start.Save(ctx.Rooms["Room_H"], "Hub");
            var link = new PaintedSheet();
            Window(link, Vector3.left * 2.96f, Vector3.forward, Mint, 1);
            Window(link, Vector3.forward * 2.96f, Vector3.right, Glass, 3);
            link.Save(ctx.Rooms["Room_L"], "Link");
            var other = new PaintedSheet();
            Window(other, Vector3.right * 2.96f, Vector3.back, Brass, 2);
            other.Save(ctx.Rooms["Room_D"], "Return");
            var exit = new PaintedSheet();
            Window(exit, Vector3.back * 3.96f, Vector3.left, Glass, 3);
            exit.Save(ctx.Rooms["Room_X"], "Exit");
        }

        public static void Dress(LevelBuildContext ctx)
        {
            switch (ctx.Level.levelId)
            {
                case "Level_01_Entry":
                    Corridor(ctx);
                    break;
                case "Level_C1M_02_ShedHall":
                    Yard(ctx);
                    Hall(ctx);
                    // Mount the plates on the two fascia boards and clear the pillar.
                    foreach (string id in new[] { "Socket_Y_01", "Socket_Y_03" })
                        Plate(ctx.Rooms["Room_Y"], id, new Vector3(0, 2.43f, -.29f), .62f);
                    Plate(ctx.Rooms["Room_HALL"], "Socket_HALL_03", new Vector3(0, 2.61f, -.48f), 1f);
                    break;
                case "Level_02_Rotation":
                    Rotation(ctx.Rooms["Room_R"]);
                    break;
                case "Level_03_Connection":
                    Connection(ctx);
                    break;
            }
        }
    }
}
