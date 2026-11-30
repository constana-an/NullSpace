using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NullSpace.UI
{
    /// <summary>
    /// Chapter 5's scanner plan (user 2026-11-29), as pure data: the question it answers is "after going down the well,
    /// which level of the monument am I on?".
    ///  - <b>Three levels</b> instead of one storey per floor height (the level has eight: the halls' floors are pit
    ///    floors, not where one walks): <see cref="Crypt"/>, <see cref="Main"/> (the domed hall's doors) and
    ///    <see cref="Upper"/>. A room that joins two levels is drawn on both, and the player's feet decide between them.
    ///    <see cref="FloorPlanModel.Build"/> does the rest, on rooms whose floor is the level index × <see cref="Step"/>.
    ///  - <b>Section</b>: a true-height cut along the monument's north–south axis, looking west (south on the left),
    ///    through the rooms on the axis; the well drops from the hall to the crypt lying under it. Same discovery rule as
    ///    the plan (visited, or holding a discovered door). Doors linked between two drawn rooms are joined.
    ///  - <b>Round rooms</b>: the domed hall and the cenotaph are circles on the plan and vaults on the section.
    /// </summary>
    public static class MonumentPlan
    {
        public const string LevelId = "Level_C5_Monument";
        public const string Hall = "Room_H1", Cenotaph = "Room_N5";
        public const int Crypt = 0, Main = 1, Upper = 2, LevelCount = 3;
        /// <summary>Fake floor spacing handed to <see cref="FloorPlanModel"/> (beyond its storey tolerance).</summary>
        public const float Step = 10f;
        /// <summary>Rooms whose centre is at most this far east / west of the axis are cut by the section.</summary>
        public const float AxisReach = 12f;

        public static bool IsFor(string levelId) => levelId == LevelId;
        public static bool IsRound(string roomId) => roomId == Hall || roomId == Cenotaph;

        /// <summary>First and last level of a room; a room on two levels is split at the feet height <paramref name="split"/>.</summary>
        public static void LevelsOf(FloorPlanModel.RoomInput room, out int from, out int to, out float split)
        {
            split = 0f;
            switch (room.RoomId)
            {
                case "Room_D1": from = Crypt; to = Main; split = -6f; return;   // the well: its top landing is at the hall
                case "Room_W2": from = Main; to = Upper; split = 8f; return;    // the terraces climb 12 m
                case Cenotaph: from = Main; to = Upper; split = 6f; return;     // its north door is 8 m up
                default: from = to = room.FloorY < -15f ? Crypt : room.FloorY < 4f ? Main : Upper; return;
            }
        }

        /// <summary>The level of feet at <paramref name="feetY"/> in <paramref name="room"/>.</summary>
        public static int LevelAt(FloorPlanModel.RoomInput room, float feetY)
        {
            LevelsOf(room, out int from, out int to, out float split);
            return from == to || feetY < split ? from : to;
        }

        /// <summary>The rooms with their floors on the three levels, for <see cref="FloorPlanModel.Build"/>.</summary>
        public static List<FloorPlanModel.RoomInput> OnLevels(IEnumerable<FloorPlanModel.RoomInput> rooms)
        {
            var result = new List<FloorPlanModel.RoomInput>();
            foreach (FloorPlanModel.RoomInput room in rooms)
            {
                LevelsOf(room, out int from, out int to, out _);
                FloorPlanModel.RoomInput r = room;
                r.FloorY = from * Step;
                r.Height = (to - from + 1) * Step;
                result.Add(r);
            }
            return result;
        }

        public struct LinkInput
        {
            public string RoomA, RoomB;
            public Vector3 A, B;
        }

        public struct SectionRoom
        {
            public string RoomId, Label;
            /// <summary>x = world Z (south left, north right), y = −world Y (up on screen).</summary>
            public Rect Rect;
            public bool Visited, Current, Round;
        }

        public sealed class Section
        {
            public readonly List<SectionRoom> Rooms = new List<SectionRoom>();
            public readonly List<(string from, string to, Vector2 a, Vector2 b)> Links = new List<(string, string, Vector2, Vector2)>();
            public Rect Bounds;
            public Vector2 Player;
            public bool HasPlayer;

            /// <summary>Plain text mirror (tests, logs).</summary>
            public string Text
            {
                get
                {
                    var sb = new StringBuilder("section");
                    foreach (SectionRoom room in Rooms)
                        sb.Append('\n').Append("cut ").Append(room.Label).Append(room.Visited ? "" : " seen").Append(room.Current ? " current" : "");
                    foreach (var link in Links) sb.Append('\n').Append("joined ").Append(link.from).Append(" - ").Append(link.to);
                    return sb.ToString();
                }
            }
        }

        public static Vector2 ToSection(Vector3 world) => new Vector2(world.z, -world.y);

        /// <summary>
        /// The section through the drawn rooms on the axis. A player in a wing off the axis has no room in the cut, but
        /// keeps a marker at their own height, so the level still reads.
        /// </summary>
        public static Section BuildSection(IEnumerable<FloorPlanModel.RoomInput> rooms, ICollection<string> visited,
            ICollection<string> discoveredRooms, string currentRoomId, Vector3? playerFeet, IEnumerable<LinkInput> links)
        {
            var section = new Section();
            var drawn = new Dictionary<string, string>(StringComparer.Ordinal);
            bool any = false;
            foreach (FloorPlanModel.RoomInput room in rooms)
            {
                bool seen = visited != null && visited.Contains(room.RoomId);
                if (!seen && (discoveredRooms == null || !discoveredRooms.Contains(room.RoomId))) continue;
                if (Mathf.Abs((room.MinX + room.MaxX) * 0.5f) > AxisReach) continue;
                var rect = new Rect(room.MinZ, -(room.FloorY + room.Height), room.MaxZ - room.MinZ, room.Height);
                section.Rooms.Add(new SectionRoom
                {
                    RoomId = room.RoomId, Label = room.Label, Rect = rect, Visited = seen,
                    Current = room.RoomId == currentRoomId, Round = IsRound(room.RoomId)
                });
                drawn[room.RoomId] = room.Label;
                Grow(ref section.Bounds, rect, ref any);
            }
            if (links != null)
                foreach (LinkInput link in links)
                    if (link.RoomA != null && link.RoomB != null
                        && drawn.TryGetValue(link.RoomA, out string a) && drawn.TryGetValue(link.RoomB, out string b))
                        section.Links.Add((a, b, ToSection(link.A), ToSection(link.B)));
            if (playerFeet.HasValue)
            {
                section.HasPlayer = true;
                section.Player = ToSection(playerFeet.Value);
                Grow(ref section.Bounds, new Rect(section.Player.x - 0.5f, section.Player.y - 0.5f, 1f, 1f), ref any);
            }
            return section;
        }

        static void Grow(ref Rect bounds, Rect rect, ref bool any)
        {
            bounds = any
                ? Rect.MinMaxRect(Mathf.Min(bounds.xMin, rect.xMin), Mathf.Min(bounds.yMin, rect.yMin),
                    Mathf.Max(bounds.xMax, rect.xMax), Mathf.Max(bounds.yMax, rect.yMax))
                : rect;
            any = true;
        }
    }
}
