using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Chapter 5's scanner plan and section (user 2026-11-29), on the real level data.</summary>
    public class MonumentPlanTests
    {
        // Parsed once per run: Level() below asks for the rooms a dozen times and each parse of the chapter-5 JSON cost
        // seconds (the class took 38 s, 2026-12-03). The layout is only read; Rooms() still builds fresh inputs.
        static LevelLayout s_Level;

        static List<FloorPlanModel.RoomInput> Rooms()
        {
            LevelLayout level = s_Level ??= LevelLayout.FromJson(File.ReadAllText("Assets/_Project/Data/Levels/Level_C5_Monument.json"));
            Assert.IsTrue(MonumentPlan.IsFor(level.levelId));
            return level.rooms.Select(r => new FloorPlanModel.RoomInput
            {
                RoomId = r.roomId, Label = r.roomId.Substring(5), ZoneId = "Z",
                MinX = r.position.x - r.size.x * 0.5f, MaxX = r.position.x + r.size.x * 0.5f,
                MinZ = r.position.z - r.size.z * 0.5f, MaxZ = r.position.z + r.size.z * 0.5f,
                FloorY = r.position.y, Height = r.size.y
            }).ToList();
        }

        static int Level(string room, float feetY) => MonumentPlan.LevelAt(Rooms().Single(r => r.RoomId == "Room_" + room), feetY);

        [Test]
        public void OnlyChapter5()
        {
            Assert.IsFalse(MonumentPlan.IsFor("Level_C4_School"));
            Assert.IsFalse(MonumentPlan.IsFor(null));
        }

        [Test]
        public void Levels_TheWellDescendsFromTheHallToTheCrypt_AndTheClimbsReachTheUpperLevel()
        {
            Assert.AreEqual(MonumentPlan.Main, Level("H1", 0f));
            Assert.AreEqual(MonumentPlan.Main, Level("H1", -9f), "the hall's pit is still the hall");
            Assert.AreEqual(MonumentPlan.Main, Level("D1", 0f), "the well's landing, behind the crypt door");
            Assert.AreEqual(MonumentPlan.Crypt, Level("D1", -20f), "the well's floor");
            foreach (string id in new[] { "D2", "D3" }) Assert.AreEqual(MonumentPlan.Crypt, Level(id, -20f), id);
            Assert.AreEqual(MonumentPlan.Main, Level("S1", -6f));
            Assert.AreEqual(MonumentPlan.Main, Level("W2", 0f));
            Assert.AreEqual(MonumentPlan.Upper, Level("W2", 12f));
            foreach (string id in new[] { "W3", "W4", "N6" }) Assert.AreEqual(MonumentPlan.Upper, Level(id, 8f), id);
            Assert.AreEqual(MonumentPlan.Main, Level("N5", 0f));
            Assert.AreEqual(MonumentPlan.Upper, Level("N5", 8f));
        }

        [Test]
        public void Plan_HasThreeLevels_AndEveryRoomIsOnOne()
        {
            List<FloorPlanModel.RoomInput> rooms = Rooms();
            var all = new HashSet<string>(rooms.Select(r => r.RoomId));
            var shown = new HashSet<string>();
            for (int level = 0; level < MonumentPlan.LevelCount; level++)
            {
                FloorPlanModel.Plan plan = FloorPlanModel.Build(MonumentPlan.OnLevels(rooms), new[] { "Z" }, all, null,
                    "Room_D2", MonumentPlan.Crypt * MonumentPlan.Step, level, null);
                Assert.AreEqual(MonumentPlan.LevelCount, plan.Storeys.Count);
                Assert.AreEqual(MonumentPlan.Crypt, plan.PlayerStorey);
                Assert.AreEqual(level, plan.Storey);
                if (level == MonumentPlan.Crypt)
                    CollectionAssert.AreEquivalent(new[] { "D1", "D2", "D3" }, plan.Rooms.Select(r => r.Label));
                foreach (FloorPlanModel.MapRoom room in plan.Rooms) shown.Add(room.RoomId);
            }
            CollectionAssert.AreEquivalent(all, shown);
        }

        [Test]
        public void Section_PutsTheCryptUnderTheHall_AndJoinsThemThroughTheWell()
        {
            List<FloorPlanModel.RoomInput> rooms = Rooms();
            var visited = new HashSet<string> { "Room_S4", "Room_H1", "Room_D1", "Room_D2", "Room_E1" };
            var links = new[]
            {
                new MonumentPlan.LinkInput { RoomA = "Room_H1", RoomB = "Room_D1", A = new Vector3(11f, 1f, -16f), B = new Vector3(10f, 1f, -20f) },
                new MonumentPlan.LinkInput { RoomA = "Room_H1", RoomB = "Room_E1" },
                new MonumentPlan.LinkInput { RoomA = "Room_H1", RoomB = "Room_N1" },
            };
            MonumentPlan.Section s = MonumentPlan.BuildSection(rooms, visited, null, "Room_D2", new Vector3(11f, -20f, -12f), links);
            CollectionAssert.AreEquivalent(new[] { "S4", "H1", "D1", "D2" }, s.Rooms.Select(r => r.Label), "known rooms on the axis only");
            Rect hall = s.Rooms.Single(r => r.Label == "H1").Rect, crypt = s.Rooms.Single(r => r.Label == "D2").Rect;
            Assert.GreaterOrEqual(crypt.yMin, hall.yMax, "wholly below (y grows downwards)");
            Assert.Less(Mathf.Abs(crypt.center.x - hall.center.x), 0.1f, "right under it");
            Assert.IsTrue(s.Rooms.Single(r => r.Label == "H1").Round);
            Assert.IsTrue(s.Rooms.Single(r => r.Label == "D2").Current);
            Assert.AreEqual(1, s.Links.Count, "only doors between two drawn rooms: no undiscovered room is given away");
            Assert.AreEqual(new Vector2(-16f, -1f), s.Links[0].a);
            Assert.IsTrue(crypt.Contains(s.Player + Vector2.down * 0.5f), "the player stands in the crypt");
            Assert.IsTrue(s.Bounds.Contains(s.Player + Vector2.down * 0.5f));
        }

        [Test]
        public void Section_FromAWing_KeepsThePlayersHeight()
        {
            MonumentPlan.Section s = MonumentPlan.BuildSection(Rooms(), new HashSet<string> { "Room_H1", "Room_W3" }, null,
                "Room_W3", new Vector3(-126f, 12f, 0f), null);
            CollectionAssert.AreEqual(new[] { "H1" }, s.Rooms.Select(r => r.Label));
            Assert.IsTrue(s.HasPlayer);
            Assert.AreEqual(new Vector2(0f, -12f), s.Player);
        }
    }
}
