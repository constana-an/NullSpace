using System.Collections.Generic;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.EditorTools
{
    // One painted mesh per furnished classroom. Coordinates follow sfurniture.desk
    // and lt_rework/build_lt_final. Parenting under the shell keeps both LT axes free.
    static class SchoolStudy
    {
        static readonly Color Ink = new Color32(52, 62, 65, 255), Page = new Color32(240, 223, 185, 255);
        static readonly Color Red = new Color32(154, 65, 45, 255), Blue = new Color32(65, 101, 116, 255);
        static readonly Color Chalk = new Color32(213, 220, 188, 255), Gold = new Color32(228, 171, 87, 255);

        public static void Dress(LevelBuildContext ctx, List<string> compiled)
        {
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.fixtures == null || !compiled.Contains(room.roomId)) continue;
                var s = new PaintedSheet();
                int row = 0;
                foreach (FixtureLayout f in room.fixtures)
                {
                    if (!f.id.StartsWith("SchoolDesk_", System.StringComparison.Ordinal)) continue;
                    ++row;
                    if (row % 3 == 0) continue;
                    Vector3 face = SchoolDressing.Facing(f.id);
                    Vector3 right = Vector3.Cross(Vector3.up, face);
                    float depth = Mathf.Abs(Vector3.Dot(f.size, face));
                    Vector3 p = f.center + face * (depth * .5f - .22f) + Vector3.up * (.5f * f.size.y);
                    Book(s, p + right * (row % 2 == 0 ? -.27f : .27f), face, row);
                }
                if (room.roomId == "Room_LT")
                {
                    Lecture(s);
                    WindowLight(ctx.Rooms[room.roomId]);
                }
                s.Save(ctx.Rooms[room.roomId], room.roomId, group: "SchoolStudy");
            }
        }

        static void Book(PaintedSheet s, Vector3 p, Vector3 along, int n)
        {
            var f = Quaternion.AngleAxis((n * 13 % 19) - 9, Vector3.up) * along;
            s.Face(p, Vector3.Cross(Vector3.up, f), f);
            bool open = n % 4 == 1;
            float w = open ? .388f : .21f;
            Color cover = n % 2 == 1 ? Red : Blue;
            s.Panel(.008f, -.006f, w + .013f, .289f, .002f, new Color32(151, 121, 81, 255));
            s.Rail(0, 0, w, .276f, .005f, .004f, cover);
            s.Rail(0, 0, w - .009f, .268f, .024f, .019f, Page);
            if (open)
            {
                s.Panel(0, 0, .008f, .269f, .026f, new Color32(183, 154, 122, 255));
                for (int i = 0; i < 19; i++)
                    s.Panel(i < 11 ? -.093f : .093f, .106f - i % 11 * .019f, .133f - i % 4 * .01f, .003f, .026f, i % 11 == 0 ? Red : Blue);
                s.Line(.093f, -.042f, .081f, -.055f, .005f, .028f, Red);
                s.Line(.081f, -.055f, .127f, -.014f, .005f, .028f, Red);
            }
            else
            {
                s.Rail(0, 0, w, .276f, .027f, .003f, cover);
                s.Panel(-.084f, 0, .005f, .272f, .028f, Gold);
                s.Panel(.009f, .057f, .117f, .055f, .028f, Page);
                for (int i = 0; i < 2; i++) s.Panel(.009f, .066f - i * .017f, .088f, .003f, .029f, Ink);
            }
            s.Rail(w * .5f + .036f, -.021f, .012f, .164f, .012f, .011f, Ink);
            s.Panel(w * .5f + .036f, .031f, .013f, .012f, .013f, Gold);
        }

        // Keep the chalk construction readable. The same three panes rake the board and the lectern.
        static void WindowLight(Transform room)
        {
            var light = new PaintedSheet();
            var gold = new Color32(255, 204, 107, 114);
            var pale = new Color32(255, 233, 168, 28);
            var shade = new Color32(42, 43, 63, 106);
            for (int j = 0; j < 3; j++)
            {
                var a = new Vector3(1.1f, .016f, -2.42f + .64f*j);
                var b = a + Vector3.forward * .56f;
                var skew = new Vector3(2.72f, 0, .91f);
                light.Quad(a, b, b + skew, a + skew, pale, gold);
                a = new Vector3(3.791f, .82f, -1.26f + .64f*j);
                b = a + Vector3.forward * .56f;
                skew = new Vector3(0, 1.36f, .64f);
                light.Quad(a, b, b + skew, a + skew, new Color32(255, 214, 140, 9), new Color32(255, 225, 157, 54));
            }
            light.Face(new Vector3(2.739f, 0, -.85f), Vector3.back, Vector3.up);
            light.Quad(light.P(-.59f,.45f),light.P(.59f,.78f),light.P(.59f,1.045f),light.P(-.59f,1.045f),pale,gold);
            light.Panel(0, 1.034f, 1.19f, .026f, .003f, new Color32(255, 231, 157, 211));
            light.Face(new Vector3(2.75f, .021f, -.85f), Vector3.right, Vector3.forward);
            light.Quad(light.P(-.69f,-.91f),light.P(.02f,-.59f),light.P(.02f,.59f),light.P(-.69f,.27f), shade, shade);
            // Diffuse bounce below the board and on the wall above the desks.
            // All of these faces rotate with the shell, like the window light.
            Color cool = new Color32(44, 51, 67, 88), clear = new Color32(44, 51, 67, 0);
            light.Face(new Vector3(3.811f, 0, .1f), Vector3.back, Vector3.up);
            light.Quad(light.P(-2.38f,.11f), light.P(2.38f,.11f), light.P(2.38f,.55f), light.P(-2.38f,.55f),
                       cool, clear);
            light.Quad(light.P(-2.42f,2.29f), light.P(2.42f,2.29f),
                       light.P(2.53f,2.89f), light.P(-2.53f,2.89f), pale, new Color32(255,230,164,0));
            light.Face(new Vector3(0, 0, 3.828f), Vector3.right, Vector3.up);
            for (int i = 0; i < 3; i++)
            {
                float x = .37f - i*.85f, y = .45f * (i+1);
                light.Quad(light.P(x-.85f, y), light.P(x, y),
                           light.P(x, y+.98f), light.P(x-.85f, y+.98f), cool, clear);
            }
            SeatingShadows(light);
            RakedLight(light);
            light.Save(room, "Lectern", true, group: "SchoolStudy");
        }

        // SchoolStudy and the seating use the same room-local coordinates.
        // The desk dimensions follow build_lt_final.py. Keep the wash on the
        // wood, below the books, and off the rotation rails on the back wall.
        static void RakedLight(PaintedSheet light)
        {
            Color amber = new Color32(255, 192, 100, 103);
            Color pale = new Color32(255, 231, 163, 135);
            Color shade = new Color32(51, 36, 42, 142);
            Color clear = new Color32(51, 36, 42, 0);
            for (int row = 0; row < 3; ++row)
            {
                float x = .37f - .85f * row, h = .45f * (row + 1);
                float start = 2.31f + .17f * row;
                Vector3 Top(float u, float z) => new Vector3(x + u, h + .7765f, z);
                Vector3 Front(float v, float z) => new Vector3(x - .072f, h + v, z);
                // Two panes separated by a narrow mullion. Continue the same
                // edges over the lip and down the apron of each writing desk.
                foreach (float z in new[] { start, start + .48f })
                {
                    const float width = .37f;
                    light.Quad(Top(-.509f, z), Top(-.509f, z + width),
                        Top(-.069f, z + width + .15f), Top(-.069f, z + .15f), amber, pale);
                    light.Quad(Front(.73f, z + .15f), Front(.73f, z + width + .15f),
                        Front(.314f, z + width + .21f), Front(.314f, z + .21f),
                        new Color32(255, 199, 114, 92), new Color32(255, 186, 88, 17));
                }
                light.Quad(Front(.738f, 2.263f), Front(.738f, 3.737f),
                    Front(.664f, 3.737f), Front(.664f, 2.263f), shade, clear);

                // Warm reflected light behind the bench, occlusion towards
                // the riser. The highest patch ends below the LT-1 sign.
                Vector3 Wall(float u, float height) => new Vector3(x + u, h + height, 3.826f);
                light.Quad(Wall(-.85f, .28f), Wall(0, .28f), Wall(0, 1.24f), Wall(-.85f, 1.24f),
                    new Color32(212, 138, 67, 105), new Color32(240, 179, 112, 0));
                Vector3 Step(float u, float height) => new Vector3(x + u, height, 2.098f);
                light.Quad(Step(-.84f, .012f), Step(-.01f, .012f),
                    Step(-.01f, .31f), Step(-.84f, .31f), shade, clear);
            }
            // The rake casts a widening shadow from the first step to the rail.
            light.Quad(new Vector3(.37f,.011f,2.106f), new Vector3(-2.18f,.011f,2.106f),
                new Vector3(-2.66f,.011f,1.38f), new Vector3(.23f,.011f,1.90f), shade, clear);
        }

        // Ground the three stepped desks in the same local space as the lectern.
        // The shadow fades away from the join, including when a wall becomes the floor.
        static void SeatingShadows(PaintedSheet light)
        {
            Color dark = new Color32(45, 36, 42, 142), clear = new Color32(63, 53, 65, 0);
            void Contact(float x0, float x1, float z, float depth, float y)
            {
                light.Quad(new Vector3(x0,y,z), new Vector3(x1,y,z),
                    new Vector3(x1+.03f,y,z-depth), new Vector3(x0-.03f,y,z-depth), dark, clear);
            }
            Contact(-2.21f, .39f, 2.112f, .37f, .009f);
            light.Quad(new Vector3(.365f,.009f,2.1f), new Vector3(.365f,.009f,3.84f),
                new Vector3(.64f,.009f,3.84f), new Vector3(.64f,.009f,2.1f), dark, clear);
            for (int row = 0; row < 3; row++)
            {
                float x = .37f - row * .85f, y = .45f * (row + 1) + .004f;
                light.Quad(new Vector3(x-.81f,y,3.847f), new Vector3(x-.05f,y,3.847f),
                    new Vector3(x-.05f,y,3.56f), new Vector3(x-.81f,y,3.56f), dark, clear);
                for (int i = 0; i < 3; i++)
                {
                    float z = 2.29f + i * .71f;
                    Contact(x-.205f, x-.05f, z+.02f, .14f, y);
                    Contact(x-.64f, x-.55f, z+.02f, .10f, y);
                }
            }
            // A narrow shade under the chalk tray leaves the board and axis free.
            light.Quad(new Vector3(3.811f,.86f,-2.21f), new Vector3(3.811f,.86f,2.4f),
                new Vector3(3.811f,.69f,2.44f), new Vector3(3.811f,.69f,-2.17f), dark, clear);
        }

        static void Lecture(PaintedSheet s)
        {
            // Shallow oak panels, clipped to the width of the board so the
            // cube's coloured rotation rails remain visible on both sides.
            s.Face(new Vector3(3.84f, 0, .1f), Vector3.back, Vector3.up);
            Color walnut = new Color32(94, 66, 54, 255), oak = new Color32(172, 125, 80, 255);
            s.Panel(0, .463f, 4.72f, .79f, 0, walnut);
            for (int i = -3; i <= 3; i++)
            {
                float x = .664f * i;
                Color tone = Color.Lerp(oak, walnut, .1f + .07f * ((i+4)%3));
                s.Quad(s.P(x-.315f,.137f,.007f), s.P(x+.315f,.137f,.007f),
                       s.P(x+.315f,.835f,.007f), s.P(x-.315f,.835f,.007f), tone, Color.Lerp(tone,walnut,.56f));
            }
            s.Rail(0, .079f, 4.74f, .125f, .023f, .035f, Ink);
            s.Panel(0, .118f, 4.69f, .018f, .028f, oak);
            // A chalk construction of a sphere and its parallel projections.
            s.Face(new Vector3(3.814f, 1.52f, .1f), Vector3.back, Vector3.up);
            Color faint = new Color32(110, 138, 119, 255);
            const float r = .398f;
            foreach (int k in new[] { -1, 1 })
            {
                s.Line(-1.91f, k * r, 1.85f, k * r, .009f, 0, faint);
                s.Line(k * .66f, -.53f, k * .66f, .53f, .007f, 0, faint);
            }
            for (int j = -1; j <= 1; ++j)
            {
                float x = j * 1.36f;
                s.Arc(x, 0, r, r - .015f, 0, 360, .004f, Chalk);
                s.Line(x - .51f, 0, x + .51f, 0, .009f, .002f, faint);
                s.Line(x, -.46f, x, .46f, .009f, .002f, faint);
                for (int i = 0; i < 48; i++)
                {
                    if (i < 24 && i % 2 == 0) continue;
                    float a = i * Mathf.PI / 24, b = a + Mathf.PI / 24;
                    float Y(float t) => r * (.32f * Mathf.Sin(t) + j * .5f * Mathf.Cos(t));
                    float X(float t) => x + r * Mathf.Cos(t) * (j == 0 ? 1f : .84f);
                    s.Line(X(a), Y(a), X(b), Y(b), .015f, .007f, Gold);
                }
                s.Line(x + j * .21f, -.44f, x - j * .21f, .44f, .013f, .009f, Chalk);
                s.Arc(x, 0, .025f, 0, 0, 360, .011f, Gold);
            }
            // A brass reading rail, a small school seal and the three stepped desks.
            s.Rail(0, .73f, 4.84f, .068f, .104f, .14f, Ink);
            s.Panel(0, .715f, 4.67f, .021f, .107f, Page);
            Book(s, new Vector3(3.025f, 1.05f, -.88f), Vector3.left, 1);
            s.Face(new Vector3(2.76f, .55f, -.85f), Vector3.back, Vector3.up);
            s.Arc(0, 0, .172f, 0, 0, 360, .004f, Ink);
            s.Arc(0, 0, .155f, .145f, 0, 360, .007f, Gold);
            for (int k = -1; k <= 1; k += 2)
            {
                s.Line(0, -.052f, .096f*k, -.009f, .015f, .008f, Page);
                s.Line(0, -.012f, .096f*k, .031f, .015f, .008f, Gold);
            }
            for (int j = 0; j < 3; ++j)
            {
                float x = .37f - j * .85f, h = (j + 1) * .45f;
                Book(s, new Vector3(x - .29f, h + .775f, 2.65f), Vector3.right, j + 1);
                s.Face(new Vector3(x - .425f, h + .047f, 2.101f), Vector3.right, Vector3.up);
                s.Panel(0, -.037f, .83f, .066f, 0, Ink);
                s.Panel(0, -.025f, .75f, .016f, .003f, Gold);
                float length = h - .093f;
                for (int k = -2; k <= 2; k++)
                    s.Rail(k * .15f, -.08f - .5f * length, .021f, length, .009f, .012f, Ink);
                s.Rail(.27f, -.185f, .18f, .08f, .018f, .015f, Gold);
                for (int i = 0; i <= j; i++) s.Panel(.27f + .027f * (i - j * .5f), -.185f, .011f, .047f, .021f, Ink);
            }
        }
    }
}
