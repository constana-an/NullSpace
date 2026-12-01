using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NullSpace.UI
{
    /// <summary>
    /// Chapter 4's scanner vertical cross-section (matching chapter 5's <see cref="MonumentPlan"/> standard): an
    /// east–west slice through the south teaching block, the 20.5 m west gravity shaft, the double-height lecture
    /// theatre cube and the 1F–2F lobby, plus live sunlight beam segments so vertical light progress across the five
    /// storeys is legible at a glance. Pure data, no GameObject dependencies.
    /// </summary>
    public static class SchoolSectionPlan
    {
        public const string LevelId = "Level_C4_School";

        public static bool IsFor(string levelId) => levelId == LevelId;

        static readonly HashSet<string> SectionRooms = new HashSet<string>(StringComparer.Ordinal)
        {
            "Room_SHAFT",
            "Room_101", "Room_102", "Room_103",
            "Room_201", "Room_202", "Room_203",
            "Room_301", "Room_302", "Room_303", "Room_304",
            "Room_401", "Room_402", "Room_403", "Room_404",
            "Room_501", "Room_502", "Room_503", "Room_504",
            "Room_LT", "Room_LOBBY"
        };

        public static bool InSection(string roomId) => roomId != null && SectionRooms.Contains(roomId);

        public struct SectionRoom
        {
            public string RoomId, Label;
            public int ZoneIndex;
            /// <summary>x = world X (west left, east right), y = -world Y (up on screen).</summary>
            public Rect Rect;
            public bool Visited, Current;
        }

        public struct BeamSegment2D
        {
            public Vector2 A, B;
        }

        public sealed class Section
        {
            public readonly List<SectionRoom> Rooms = new List<SectionRoom>();
            public readonly List<BeamSegment2D> Beams = new List<BeamSegment2D>();
            public Rect Bounds;
            public Vector2 Player;
            public bool HasPlayer;

            public string Text
            {
                get
                {
                    var sb = new StringBuilder();
                    sb.AppendLine($"section rooms={Rooms.Count} beams={Beams.Count}");
                    foreach (SectionRoom r in Rooms)
                        sb.AppendLine($"  {r.Label} [{r.Rect.xMin:F1},{r.Rect.xMax:F1}] y=[{-r.Rect.yMax:F1},{-r.Rect.yMin:F1}]" +
                                      (r.Current ? " *" : r.Visited ? "" : " (seen)"));
                    return sb.ToString().TrimEnd();
                }
            }
        }

        public static Vector2 ToSection(Vector3 world) => new Vector2(world.x, -world.y);

        public static Section Build(IReadOnlyList<FloorPlanModel.RoomInput> rooms, IReadOnlyList<string> zones,
            ICollection<string> visited, ICollection<string> discoveredRooms, string currentRoomId, Vector3? playerFeet,
            IReadOnlyList<(Vector3 from, Vector3 to)> beams = null)
        {
            var section = new Section();
            bool any = false;
            Rect bounds = default;
            if (rooms != null)
            {
                foreach (FloorPlanModel.RoomInput r in rooms)
                {
                    if (!InSection(r.RoomId)) continue;
                    bool isVisited = visited != null && visited.Contains(r.RoomId);
                    if (!isVisited && (discoveredRooms == null || !discoveredRooms.Contains(r.RoomId))) continue;
                    var rect = new Rect(r.MinX, -(r.FloorY + r.Height), r.MaxX - r.MinX, r.Height);
                    bounds = any ? Union(bounds, rect) : rect;
                    any = true;
                    int zoneIndex = -1;
                    if (zones != null)
                        for (int z = 0; z < zones.Count; z++) if (zones[z] == r.ZoneId) zoneIndex = z;
                    section.Rooms.Add(new SectionRoom
                    {
                        RoomId = r.RoomId,
                        Label = r.Label,
                        ZoneIndex = zoneIndex,
                        Rect = rect,
                        Visited = isVisited,
                        Current = r.RoomId == currentRoomId
                    });
                }
            }

            if (beams != null)
            {
                foreach ((Vector3 from, Vector3 to) in beams)
                {
                    Vector2 a = ToSection(from), b = ToSection(to);
                    section.Beams.Add(new BeamSegment2D { A = a, B = b });
                }
            }

            if (playerFeet.HasValue)
            {
                section.HasPlayer = true;
                section.Player = ToSection(playerFeet.Value);
            }
            section.Bounds = bounds;
            return section;
        }

        static Rect Union(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
            Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
    }
}
