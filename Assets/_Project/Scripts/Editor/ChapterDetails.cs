using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>Room-local inlays baked once per room. No lights, colliders or per-frame work.</summary>
    internal static class ChapterDetails
    {
        static readonly Color Ink = new Color32(42, 45, 68, 255), Brass = new Color32(205, 136, 73, 255),
            Page = new Color32(255, 239, 193, 255), Sea = new Color32(39, 104, 111, 255);

        public static void Dress(LevelBuildContext ctx, ILevelStyle style)
        {
            switch (ctx.Level.levelId)
            {
                case "Level_04_Gravity" when style is ArtLevelStyle:
                    Gravity(ctx.Rooms["Room_R"]);
                    break;
                case "Level_C1M_05_Parcel" when style is ArtLevelStyle:
                    Dispatch(ctx);
                    break;
                case "Level_C3_T3_TwoTickets" when style is ComicCompiledStyle || style is ComicLevelStyle:
                    Paper(ctx, true);
                    break;
                case "Level_C3_F2_LightCut" when style is ComicCompiledStyle || style is ComicLevelStyle:
                    Paper(ctx, false);
                    break;
            }
        }

        // The two axis discs share a graduated brass quadrant. Repeat its end stops around the tray.
        static void Gravity(Transform room)
        {
            var s = new PaintedSheet();
            for (int side = -1; side <= 1; side += 2)
            {
                s.Face(new Vector3(3.976f * side, 4, 0), Vector3.back * side, Vector3.up);
                float start = side > 0 ? 180 : 270;
                s.Arc(0, 0, 1.23f, 1.19f, 0, 360, 0, Ink);
                s.Arc(0, 0, 1.15f, 1.08f, start, start + 90, .002f, Brass);
                s.Arc(0, 0, 3.27f, 3.21f, start, start + 90, 0, Ink);
                s.Arc(0, 0, 3.15f, 3.12f, start, start + 90, 0, Brass);
                for (int i = 0; i <= 12; i++)
                {
                    float a = (start + i * 7.5f) * Mathf.Deg2Rad;
                    float x = Mathf.Cos(a), y = Mathf.Sin(a);
                    float length = i % 3 == 0 ? .38f : .15f;
                    s.Line(x * (3.08f - length), y * (3.08f - length), 3.08f*x, 3.08f*y,
                        i % 3 == 0 ? .066f : .032f, .003f, Ink);
                    if (i % 12 == 0) s.Arc(x * 3.24f, y * 3.24f, .12f, 0, 0, 360, .005f, Brass);
                }
            }
            s.Face(new Vector3(1.5f, 2, 3.974f), Vector3.right, Vector3.up);
            for (int i = 0; i < 4; i++)
            {
                s.Arc(0, 0, 1.59f, 1.54f, 28 + i*90, 62 + i*90, 0, Ink);
                s.Arc(0, 0, 1.68f, 1.62f, 36 + i*90, 54 + i*90, 0, Brass);
            }
            s.Save(room, "Quadrant", group: "Inlay");
        }

        // Match the loading bay, the warehouse sill and the delivery plate with a bound parcel.
        static void Stamp(PaintedSheet s, float x, float y)
        {
            s.Panel(x, y, .64f, .54f, .001f, Ink);
            s.Panel(x, y, .55f, .45f, .004f, Brass);
            s.Panel(x, y, .085f, .45f, .007f, Page);
            s.Panel(x, y + .062f, .55f, .056f, .009f, Page);
            for (int i = 0; i < 3; i++)
                s.Line(x - .68f, y + .12f - i*.12f, x - .37f, y + .12f - i*.12f, .038f, .001f, Ink);
        }

        static void Dispatch(LevelBuildContext ctx)
        {
            var lobby = new PaintedSheet();
            lobby.Face(new Vector3(0, 0, -3.974f), Vector3.left, Vector3.up);
            Stamp(lobby, -.93f, 2.84f);
            lobby.Save(ctx.Rooms["Room_H"], "Dispatch", group: "Inlay");

            var bay = new PaintedSheet();
            bay.Face(new Vector3(0, 0, -1.973f), Vector3.left, Vector3.up);
            Stamp(bay, 2.3f, 2.2f);
            for (int side = -1; side <= 1; side += 2)
            {
                float y = 2.2f + side * .78f;
                bay.Panel(.4f, y, 5.8f, .063f, 0, Sea);
                for (int i = 0; i < 5; i++)
                    bay.Line(2.96f - i*.24f, y + side*.06f, 3.09f - i*.24f, y + side*.26f, .105f, 0, Brass);
            }
            bay.Save(ctx.Rooms["Room_S"], "Warehouse", group: "Inlay");

            var floor = new PaintedSheet();
            floor.Face(new Vector3(0, .018f, .5f), Vector3.right, Vector3.forward);
            Stamp(floor, .08f, -1.55f);
            for (int i = 0; i < 4; i++)
            {
                int u = i < 2 ? 1 : -1, v = i % 2 == 0 ? 1 : -1;
                floor.Panel(u * .78f, v * 1.07f, .65f, .084f, 0, Sea);
                floor.Panel(u * 1.07f, v * .79f, .084f, .53f, 0, Sea);
                for (int j = 0; j < 3; j++)
                    floor.Line(u*(.65f + j*.18f), v*1.16f, u*(.77f + j*.18f), v*1.35f, .078f, 0, Brass);
            }
            floor.Save(ctx.Rooms["Room_K"], "Delivery", group: "Inlay");
        }

        static void Paper(LevelBuildContext ctx, bool tickets)
        {
            foreach (var layout in ctx.Level.rooms)
            {
                var room = ctx.Rooms[layout.roomId];
                var s = new PaintedSheet();
                foreach (var d in layout.doors)
                {
                    if (!(tickets ? d.IsFold : d.IsCut)) continue;
                    var socket = room.Find($"{GreyboxRoomBuilder.DoorSocketsName}/{d.socketId}");
                    Vector3 up = socket.localRotation * Vector3.up;
                    Vector3 normal = socket.localRotation * Vector3.forward;
                    // The socket is at the sill in the middle of the wall. Stay clear of the animated paper and label.
                    s.Face(socket.localPosition + up * (.5f * d.height) - normal * (layout.wallThickness * .5f + .026f),
                        socket.localRotation * Vector3.right, up);
                    float x = .5f * d.width, y = .5f * d.height;
                    if (tickets) Ticket(s, x, y, d.socketId switch
                    {
                        "Socket_H_f1" => 1, "Socket_R_f1" => 2, "Socket_K_f1" => 3, _ => 4
                    });
                    else Trim(s, x, y);
                }
                s.Save(room, (tickets ? "Ticket" : "Cut") + layout.roomId, group: "Inlay");
            }
        }

        static void Ticket(PaintedSheet s, float x, float y, int count)
        {
            Color face = count % 2 == 0 ? new Color32(255, 199, 88, 255) : new Color32(255, 234, 185, 255);
            for (int side = -1; side <= 1; side += 2)
            {
                float edge = side * (x + .067f);
                s.Panel(edge, .015f, .088f, y*2 + .03f, 0, Ink);
                s.Panel(edge, .015f, .036f, y*2 + .03f, .003f, Page);
                // A folded voucher with one to four punched holes, also legible without colour.
                float u = side * (x + .345f), v = side < 0 ? y - .43f : .43f - y;
                s.Panel(u, v, .49f, .72f, 0, Ink);
                s.Panel(u, v, .432f, .657f, .003f, face);
                for (int i = 0; i < count; i++)
                    s.Arc(u, v + (i - (count - 1) * .5f) * .125f, .049f, 0, 0, 360, .007f, Ink);
                float a = u + side*.214f, b = v - side*.327f;
                s.Quad(s.P(a,b,.008f), s.P(a-side*.205f,b,.008f), s.P(a,b+side*.205f,.008f), s.P(a,b,.008f), Sea, Sea);
                s.Line(a-side*.205f,b,a,b+side*.205f,.025f,.012f,Ink);
                for (int i = 0; i < 6; i++)
                    s.Panel(u-side*.135f, v-.27f+i*.1f, .018f, .06f, .006f, Ink);
            }
        }

        static void Trim(PaintedSheet s, float x, float y)
        {
            // The crop marks finish outside the cutting path, including on the narrow hatch margins.
            for (int k = -1; k <= 1; k += 2)
            {
                float u = k * (x + .14f);
                s.Panel(u, 0, .18f, 2*y, 0, Ink);
                s.Panel(u, 0, .13f, 2*y, .003f, Page);
                for (int i = 0; i < 13; i++)
                    s.Panel(u, (i - 6)*y*.15f, .071f, .076f, .008f, Ink);
                foreach (int end in new[] { -1, 1 })
                {
                    float v = end * (y - .045f);
                    s.Panel(u+k*.177f, v, .38f, .07f, .01f, Ink);
                    s.Line(u+k*.175f, v, u+k*.175f, v-end*.18f, .038f, .01f, Ink);
                }
            }
        }
    }
}
