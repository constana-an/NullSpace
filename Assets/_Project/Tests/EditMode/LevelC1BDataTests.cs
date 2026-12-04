using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class LevelC1BDataTests
    {
        const string B1 = "Level_C1_B1_BurnTheBridge", B2 = "Level_C1_B2_TheRelay";
        static LevelLayout Load(string id) =>
            LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{id}.json"));

        [TestCase(B1)]
        [TestCase(B2)]
        public void Json_Validates_UsesOnlyScanConnect_AndOneExplicitConnectHint(string id)
        {
            LevelLayout level = null;
            Assert.DoesNotThrow(() => level = Load(id));
            Assert.DoesNotThrow(level.Validate);
            Assert.AreEqual(id, level.levelId);
            Assert.IsTrue(level.HasGoal);
            Assert.AreEqual("Room_X", level.goal.roomId);
            Assert.IsTrue(level.abilities.scan);
            Assert.IsTrue(level.abilities.connect);
            Assert.IsFalse(level.abilities.rotate);
            Assert.IsFalse(level.objectTraversal);
            Assert.IsEmpty(level.objects);
            Assert.AreEqual(6, level.rooms.Count);
            foreach (RoomLayout room in level.rooms)
            {
                Assert.IsFalse(room.IsRotatable, room.roomId);
                Assert.IsFalse(room.IsExterior, room.roomId);
                Assert.AreEqual(Vector3.down, room.gravity, room.roomId);
                Assert.AreEqual(4f, room.size.y, room.roomId);
            }
            Assert.AreEqual(1, level.hints.Count, "empty hints would enable prototype defaults");
            Assert.AreEqual(HintTrigger.RedDoorSpotted, level.hints[0].Trigger);
            Assert.AreEqual(HintVerb.Connect, level.hints[0].Verb);
        }

        static IEnumerable<(string id, WallSide side, float offset, float elevation, string kind)> Sockets(string id)
        {
            const string red = DoorKinds.Reconfigurable, navy = DoorKinds.Fixed;
            if (id == B1)
            {
                yield return ("H_01", WallSide.North, 0f, 0f, red);
                yield return ("A_01", WallSide.West, 0f, 1.6f, red);
                yield return ("A_02", WallSide.Ceiling, 0f, 0f, red);
                yield return ("D_01", WallSide.East, 0f, 0f, red);
                yield return ("B_01", WallSide.North, -2f, 1.6f, red);
                yield return ("B_02", WallSide.North, 2f, 0f, red);
                yield return ("K_01", WallSide.West, 0f, 0f, red);
                yield return ("X_01", WallSide.North, 0f, 0f, red);
            }
            else
            {
                yield return ("S_01", WallSide.South, 0f, 0f, red);
                yield return ("W_01", WallSide.East, 0f, 0f, red);
                yield return ("N_01", WallSide.West, 0f, 1.6f, red);
                yield return ("N_02", WallSide.North, 0f, 0f, red);
                yield return ("K_01", WallSide.North, -1.5f, 1.6f, red);
                yield return ("K_02", WallSide.North, 1.5f, 0f, navy);
                yield return ("E_01", WallSide.West, 0f, 0f, red);
                yield return ("E_02", WallSide.East, 0f, 1.6f, navy);
                yield return ("X_01", WallSide.East, 0f, 0f, red);
            }
        }

        [TestCase(B1, 8, 0)]
        [TestCase(B2, 7, 2)]
        public void SocketTable_MatchesDesign_IncludingKindsThresholdsHatchAndInitialLinks(string id, int red, int navy)
        {
            LevelLayout level = Load(id);
            var actual = level.rooms.SelectMany(r => r.doors).ToArray();
            var expected = Sockets(id).ToArray();
            CollectionAssert.AreEquivalent(expected.Select(e => "Socket_" + e.id), actual.Select(d => d.socketId));
            Assert.AreEqual(red, actual.Count(d => d.kind == DoorKinds.Reconfigurable));
            Assert.AreEqual(navy, actual.Count(d => d.kind == DoorKinds.Fixed));
            foreach (var e in expected)
            {
                RoomLayout room = level.rooms.Single(r => r.roomId == "Room_" + e.id.Split('_')[0]);
                DoorLayout door = room.doors.Single(d => d.socketId == "Socket_" + e.id);
                Assert.AreEqual(e.side, door.Side, e.id);
                Assert.AreEqual(e.offset, door.offset, 0.001f, e.id);
                Assert.AreEqual(e.elevation, door.elevation, 0.001f, e.id);
                Assert.AreEqual(e.kind, door.kind, e.id);
                Assert.AreEqual(2.2f, door.width, 0.001f, e.id);
                Assert.AreEqual(2.2f, door.height, 0.001f, e.id);
                Assert.AreEqual(0.15f, door.frameThickness, 0.001f, e.id);
                Assert.AreEqual("Standard", door.type, e.id);
                Assert.IsTrue(door.enabled && door.powered, e.id);
                Assert.IsFalse(door.discovered, e.id);
                if (door.IsHatch)
                {
                    Assert.AreEqual("A_02", e.id);
                    Assert.AreEqual(Vector3.back, door.LocalUp);
                    Assert.AreEqual(0f, door.offsetZ);
                }
                if (e.elevation > 0f)
                {
                    Assert.AreEqual(3.8f, door.elevation + door.height, 0.001f, e.id);
                    Assert.AreEqual(3.95f, door.elevation + door.height + door.frameThickness, 0.001f, e.id);
                    Assert.Less(door.elevation + door.height + door.frameThickness, room.size.y, e.id);
                }
            }
            RoomGraph graph = RoomGraph.FromLayout(level);
            var partners = id == B1
                ? new[] { ("B_02", "K_01") }
                : new[] { ("N_02", "K_01"), ("K_02", "E_02") };
            Assert.AreEqual(partners.Length, level.connections.Count);
            foreach (var pair in partners)
            {
                Assert.AreEqual("Socket_" + pair.Item2, graph.PartnerOf("Socket_" + pair.Item1));
                Assert.AreEqual("Socket_" + pair.Item1, graph.PartnerOf("Socket_" + pair.Item2));
            }
            foreach (DoorLayout door in actual.Where(d => !partners.Any(p => d.socketId == "Socket_" + p.Item1 || d.socketId == "Socket_" + p.Item2)))
                Assert.IsTrue(graph.IsSealed(door.socketId), door.socketId);
        }

        [Test]
        public void ShippedChapter_MergedWings_TeachingThenTwoOfThreeWingsThenFinale_InBothSequenceApis()
        {
            // 2026-12-02 (Ch1_Redo_Proposal §1.2): chapters 1 + 2 merged; BURN THE BRIDGE opens wing A, THE RELAY left the table.
            const string A2 = "Level_C1M_A2_BoxOnly";
            Chapters.OverrideForTests(null);
            try
            {
                ChapterInfo chapter = Chapters.ById("ch1");
                Assert.IsTrue(chapter.HasStructure);
                CollectionAssert.AreEqual(new[] { "Level_01_Entry", "Level_C1M_02_ShedHall", "Level_02_Rotation", "Level_03_Connection",
                    "Level_04_Gravity", "Level_C1M_05_Parcel", "Level_C1M_07_WayBack", "Level_05_Recursion",
                    "Level_C1M_09_Penrose" }, chapter.Teaching);
                CollectionAssert.AreEqual(new[] { "w_a", "w_b", "w_c" }, chapter.Wings.Select(w => w.Id));
                WingInfo wing = chapter.Wings.Single(w => w.Id == "w_a");
                Assert.AreEqual("A", wing.Letter);
                Assert.AreEqual("wing.ch1.a.title", wing.TitleKey);
                Assert.AreEqual("wing.ch1.a.subtitle", wing.SubtitleKey);
                CollectionAssert.AreEqual(new[] { B1, A2 }, wing.Levels);
                CollectionAssert.AreEqual(new[] { "Level_C1M_B1_Dump", "Level_C2_B2_TwoTurns" }, chapter.Wings[1].Levels);
                CollectionAssert.AreEqual(new[] { "Level_C1M_C1_Conveyor", "Level_C1M_C2_ThreeCorners" }, chapter.Wings[2].Levels);
                Assert.AreEqual(2, chapter.WingsRequired);
                Assert.AreEqual("Level_06_Outside", chapter.Finale);
                Assert.IsNull(Chapters.Of(B2), "THE RELAY left the chapter table (file kept)");
                var flattened = chapter.Teaching.Concat(chapter.Wings.SelectMany(w => w.Levels)).Concat(new[] { chapter.Finale }).ToArray();
                CollectionAssert.AreEqual(flattened, chapter.Levels);
                CollectionAssert.AreEqual(Chapters.All.Where(c => c.IsPlayable).SelectMany(c => c.Levels), LevelSequence.Levels);
                Assert.AreEqual(B1, LevelSequence.Next(chapter.Teaching.Last()));
                Assert.IsNull(Chapters.NextLevel(chapter.Teaching.Last()));
                Assert.IsTrue(Chapters.NeedsWingSelect(chapter.Teaching.Last()));
                Assert.AreEqual(A2, Chapters.NextLevel(B1));
                Assert.IsNull(Chapters.NextLevel(A2));
                Assert.IsTrue(Chapters.NeedsWingSelect(A2));
                Assert.AreEqual("1-02", LevelSequence.DisplayNumber("Level_C1M_02_ShedHall"));
                Assert.AreEqual("1-06", LevelSequence.DisplayNumber("Level_C1M_05_Parcel"));
                Assert.AreEqual("1-08", LevelSequence.DisplayNumber("Level_05_Recursion"));
                Assert.AreEqual("1-09", LevelSequence.DisplayNumber("Level_C1M_09_Penrose"));
                Assert.AreEqual("1-C2", LevelSequence.DisplayNumber("Level_C1M_C2_ThreeCorners"));
                Assert.AreEqual("1-A1", LevelSequence.DisplayNumber(B1));
                Assert.AreEqual("1-A2", LevelSequence.DisplayNumber(A2));
                Assert.AreEqual("1-C1", LevelSequence.DisplayNumber("Level_C1M_C1_Conveyor"));
                Assert.AreEqual("1-F", LevelSequence.DisplayNumber(chapter.Finale));
                foreach (string id in wing.Levels)
                {
                    Assert.AreSame(chapter, Chapters.Of(id));
                    Assert.AreSame(wing, Chapters.WingOf(id));
                    Assert.AreEqual(LevelRole.Wing, Chapters.RoleOf(id));
                }
            }
            finally { Chapters.OverrideForTests(null); }
        }

        [Serializable] class CopyEntry { public string key; public string en; public string zh; }
        [Serializable] class CopyTable { public List<CopyEntry> entries; }

        [Test]
        public void LevelAndWingCopy_HasEnglishAndChineseRows_WithoutFallback()
        {
            var copy = JsonUtility.FromJson<CopyTable>(File.ReadAllText(ChaptersValidation.UiStringsPath));
            foreach (string key in new[] { "level." + B1, "level." + B2, "level.Level_C1M_05_Parcel", "level.Level_C1M_A2_BoxOnly",
                         "level.Level_C1M_B1_Dump", "level.Level_C1M_C1_Conveyor",
                         "wing.ch1.a.title", "wing.ch1.a.subtitle", "wing.ch1.b.title", "wing.ch1.b.subtitle",
                         "wing.ch1.c.title", "wing.ch1.c.subtitle" })
            {
                CopyEntry[] rows = copy.entries.Where(e => e.key == key).ToArray();
                Assert.AreEqual(1, rows.Length, key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(rows[0].en), key + " en");
                Assert.IsFalse(string.IsNullOrWhiteSpace(rows[0].zh), key + " zh");
                Assert.AreEqual(rows[0].en, UiText.Get(UiLanguage.English, key));
                Assert.AreEqual(rows[0].zh, UiText.Get(UiLanguage.Chinese, key));
            }
        }
    }
}
