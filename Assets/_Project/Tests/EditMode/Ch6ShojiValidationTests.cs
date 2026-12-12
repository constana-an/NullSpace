using System;
using System.IO;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch6 P2 §7.3 lamps / lamp sockets / shoji data: the sandbox parses; each rule has a failing example naming level + room + item.</summary>
    public class Ch6ShojiValidationTests
    {
        const string Path = "Assets/_Project/Data/Levels/Sandbox_SnowInn_Shoji_01.json";
        const string Level = "Level 'Sandbox_SnowInn_Shoji_01' room 'Room_A' ";

        static string Sandbox => File.ReadAllText(Path);

        static string With(string from, string to)
        {
            string json = Sandbox;
            int first = json.IndexOf(from, StringComparison.Ordinal);
            Assert.GreaterOrEqual(first, 0, $"fixture text '{from}'");
            Assert.AreEqual(-1, json.IndexOf(from, first + 1, StringComparison.Ordinal), $"fixture text '{from}' must occur once");
            return json.Replace(from, to);
        }

        static void AssertInvalid(string json, string expected)
        {
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(json));
            StringAssert.Contains(expected, ex.Message);
        }

        const string LampLine = @"{ ""id"": ""Lamp_1"", ""position"": { ""x"": -1.5, ""y"": 0, ""z"": -2 }, ""yaw"": 0 }";
        const string StandE = @"{ ""id"": ""LS_A_E"", ""position"": { ""x"": 2.9, ""y"": 0, ""z"": -2.4 }, ""shoji"": [ ""Shoji_A_E"" ] }";
        const string ShojiE = @"{ ""id"": ""Shoji_A_E"", ""wall"": ""East"", ""offset"": 0, ""elevation"": 0, ""width"": 3, ""height"": 2.6, ""depth"": 4, ""behind"": ""Room_B"" }";

        [Test]
        public void Sandbox_ParsesAndValidates()
        {
            LevelLayout level = LevelLayout.FromJson(Sandbox);
            Assert.IsTrue(level.HasShoji);
            Assert.IsTrue(level.HasCh6Data);
            (RoomLayout room, LampLayout lamp) = level.FindLamp("Lamp_1");
            Assert.AreEqual("Room_A", room.roomId);
            Assert.IsTrue(lamp.HasPosition);
            Assert.IsTrue(string.IsNullOrEmpty(lamp.socket));
            (RoomLayout standRoom, LampSocketLayout stand) = level.FindLampSocket("LS_R_1");
            Assert.AreEqual("Room_R", standRoom.roomId);
            CollectionAssert.IsEmpty(stand.shoji);
            (RoomLayout shojiRoom, ShojiLayout shoji) = level.FindShoji("Shoji_A_E");
            Assert.AreEqual(LevelLayout.DefaultShojiDepth, shoji.depth);
            shoji.LocalFrame(shojiRoom, out Vector3 c, out Vector3 n, out Vector3 r, out Vector3 u);
            Assert.AreEqual(new Vector3(4f, 1.3f, 0f), c);
            Assert.AreEqual(Vector3.right, n);
            Assert.AreEqual(Vector3.back, r, "looking east from inside, the right hand points −Z");
        }

        [Test]
        public void ReenteringLevel_DoesNotReuseLampStateOrWrittenFlags()
        {
            string json = Sandbox;
            LevelLayout first = LevelLayout.FromJson(json);
            var authored = first.FindLamp("Lamp_1").lamp;
            authored.yaw = 90;
            LevelLayout slotted = LevelLayout.FromJson(With(LampLine, @"{ ""id"": ""Lamp_1"", ""socket"": ""LS_R_1"" }"));
            Assert.IsFalse(slotted.FindLamp("Lamp_1").lamp.HasPosition);
            var restored = LevelLayout.FromJson(json).FindLamp("Lamp_1").lamp;
            Assert.AreNotSame(authored, restored);
            Assert.IsTrue(restored.HasPosition);
            Assert.AreEqual(0f, restored.yaw);
        }

        [Test]
        public void DefaultsWhenNotWritten()
        {
            LevelLayout level = LevelLayout.FromJson(With(ShojiE,
                @"{ ""id"": ""Shoji_A_E"", ""wall"": ""East"", ""behind"": ""Room_B"" }"));
            ShojiLayout s = level.FindShoji("Shoji_A_E").shoji;
            Assert.AreEqual(3f, s.width);
            Assert.AreEqual(2.6f, s.height);
            Assert.AreEqual(4f, s.depth);
            Assert.AreEqual(0f, s.elevation);
        }

        [Test]
        public void EveryOtherLevel_HasNoShoji()
        {
            foreach (string path in Directory.GetFiles("Assets/_Project/Data/Levels", "*.json"))
            {
                if (path.EndsWith("Sandbox_SnowInn_Shoji_01.json", StringComparison.Ordinal) || System.IO.Path.GetFileName(path).StartsWith("Level_C6_", StringComparison.Ordinal)) continue; // ch6 levels use it
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                Assert.IsFalse(level.HasShoji, path);
            }
        }

        [Test]
        public void UnknownKeys_NameLevelRoomAndItem()
        {
            AssertInvalid(With(LampLine, LampLine.Replace(@"""yaw"": 0", @"""yaw"": 0, ""colour"": 1")),
                "Level 'Sandbox_SnowInn_Shoji_01': room 'Room_A' lamp 'Lamp_1' has unknown key 'colour'");
            AssertInvalid(With(StandE, StandE.Replace(@"""shoji""", @"""panels""")),
                "Level 'Sandbox_SnowInn_Shoji_01': room 'Room_A' lamp socket 'LS_A_E' has unknown key 'panels'");
            AssertInvalid(With(ShojiE, ShojiE.Replace(@"""depth""", @"""reach""")),
                "Level 'Sandbox_SnowInn_Shoji_01': room 'Room_A' shoji 'Shoji_A_E' has unknown key 'reach'");
        }

        // ---- shoji

        [Test] public void Shoji_MissingId() => AssertInvalid(With(@"""id"": ""Shoji_A_E"", ", ""), Level + "shoji '#0': is missing 'id'");
        [Test] public void Shoji_BadWall() => AssertInvalid(With(ShojiE, ShojiE.Replace(@"""wall"": ""East""", @"""wall"": ""Floor""")),
            Level + "shoji 'Shoji_A_E': wall 'Floor' must be North, South, East or West");
        [Test] public void Shoji_TooSmall() => AssertInvalid(With(ShojiE, ShojiE.Replace(@"""width"": 3", @"""width"": 0.3")),
            Level + "shoji 'Shoji_A_E': width and height must be at least 0.5 m");
        [Test] public void Shoji_OutsideWall() => AssertInvalid(With(ShojiE, ShojiE.Replace(@"""offset"": 0", @"""offset"": 3")),
            Level + "shoji 'Shoji_A_E': the paper must lie inside the East wall");
        [Test] public void Shoji_TooTall() => AssertInvalid(With(ShojiE, ShojiE.Replace(@"""elevation"": 0", @"""elevation"": 1.5")),
            Level + "shoji 'Shoji_A_E': the paper must lie inside the East wall");
        [Test] public void Shoji_DepthRange() => AssertInvalid(With(ShojiE, ShojiE.Replace(@"""depth"": 4", @"""depth"": 20")),
            Level + "shoji 'Shoji_A_E': depth 20 must be in [0.5, 12]");
        [Test] public void Shoji_OverDoor() => AssertInvalid(With(ShojiE, ShojiE.Replace(@"""wall"": ""East""", @"""wall"": ""South""")),
            Level + "shoji 'Shoji_A_E': overlaps door 'Socket_A_01' on the South wall");
        [Test] public void Shoji_OverOtherShoji() => AssertInvalid(
            With(@"""wall"": ""North"", ""offset"": 1", @"""wall"": ""East"", ""offset"": 1"),
            "overlaps shoji 'Shoji_A_");
        [Test] public void Shoji_MissingBehind() => AssertInvalid(With(@", ""behind"": ""Room_B""", ""),
            Level + "shoji 'Shoji_A_E': is missing 'behind'");
        [Test] public void Shoji_UnknownBehind() => AssertInvalid(With(@"""behind"": ""Room_B""", @"""behind"": ""Room_Q"""),
            Level + "shoji 'Shoji_A_E': behind 'Room_Q' is not a room of this level");
        [Test] public void Shoji_BehindItself() => AssertInvalid(With(@"""behind"": ""Room_B""", @"""behind"": ""Room_A"""),
            Level + "shoji 'Shoji_A_E': behind must be another room");
        [Test] public void Shoji_BehindOutOfReach() => AssertInvalid(With(@"""behind"": ""Room_B""", @"""behind"": ""Room_R"""),
            Level + "shoji 'Shoji_A_E': behind room 'Room_R' is not within the lit depth");
        [Test] public void Shoji_DepthTooShortForBehind() => AssertInvalid(With(ShojiE, ShojiE.Replace(@"""depth"": 4", @"""depth"": 0.5")),
            Level + "shoji 'Shoji_A_E': behind room 'Room_B' is not within the lit depth");

        [Test]
        public void Shoji_NotInRotatableRoom()
        {
            string json = With(@"""lampSockets"": [
        { ""id"": ""LS_R_1""", @"""shoji"": [ { ""id"": ""Shoji_R"", ""wall"": ""North"", ""behind"": ""Room_A"" } ],
      ""lampSockets"": [
        { ""id"": ""LS_R_1""");
            AssertInvalid(json, "Level 'Sandbox_SnowInn_Shoji_01' room 'Room_R' shoji 'Shoji_R': shoji need a room that cannot rotate");
        }

        // ---- lamp sockets

        [Test] public void Stand_NotOnFloor() => AssertInvalid(With(StandE, StandE.Replace(@"""y"": 0", @"""y"": 1")),
            Level + "lamp socket 'LS_A_E': position must be on the floor");
        [Test] public void Stand_AgainstWall() => AssertInvalid(With(StandE, StandE.Replace(@"""x"": 2.9", @"""x"": 3.8")),
            Level + "lamp socket 'LS_A_E': at");
        [Test] public void Stand_InDoorZone() => AssertInvalid(With(StandE, StandE.Replace(@"""x"": 2.9, ""y"": 0, ""z"": -2.4", @"""x"": 0, ""y"": 0, ""z"": -3.5")),
            Level + "lamp socket 'LS_A_E': overlaps door 'Socket_A_01' or its trigger zone");
        [Test] public void Stand_OnBoxFixture() => AssertInvalid(
            With(@"""ceiling"": true,
      ""doors"": [
        { ""socketId"": ""Socket_A_01""", @"""ceiling"": true,
      ""fixtures"": [ { ""id"": ""Blk"", ""type"": ""Block"", ""center"": { ""x"": 2.9, ""y"": 0.25, ""z"": -2.4 }, ""size"": { ""x"": 1, ""y"": 0.5, ""z"": 1 } } ],
      ""doors"": [
        { ""socketId"": ""Socket_A_01"""),
            Level + "lamp socket 'LS_A_E': overlaps fixture 'Blk'");
        [Test] public void Stand_UnknownShoji() => AssertInvalid(With(@"""shoji"": [ ""Shoji_A_E"" ]", @"""shoji"": [ ""Shoji_X"" ]"),
            Level + "lamp socket 'LS_A_E': shoji 'Shoji_X' is not a shoji of room 'Room_A'");
        [Test] public void Stand_ShojiTwice() => AssertInvalid(With(@"""shoji"": [ ""Shoji_A_E"" ]", @"""shoji"": [ ""Shoji_A_E"", ""Shoji_A_E"" ]"),
            Level + "lamp socket 'LS_A_E': lists shoji 'Shoji_A_E' twice");
        [Test] public void Stand_ShojiOfOtherRoom() => AssertInvalid(With(@"""shoji"": [] }", @"""shoji"": [ ""Shoji_A_E"" ] }"),
            "Level 'Sandbox_SnowInn_Shoji_01' room 'Room_R' lamp socket 'LS_R_1': shoji 'Shoji_A_E' is not a shoji of room 'Room_R'");
        [Test] public void Stand_Overlap() => AssertInvalid(With(@"""x"": -1.6, ""y"": 0, ""z"": 2.9", @"""x"": 2.9, ""y"": 0, ""z"": -2.2"),
            Level + "lamp socket 'LS_A_N': overlaps lamp socket 'LS_A_E'");
        [Test] public void Ids_ShareOneNamespace() => AssertInvalid(With(@"""id"": ""LS_A_N""", @"""id"": ""Shoji_A_N"""),
            Level + "lamp socket 'Shoji_A_N': duplicate id 'Shoji_A_N'");

        // ---- lamps

        [Test] public void Lamp_NeedsOnePlace_Neither() => AssertInvalid(With(LampLine, @"{ ""id"": ""Lamp_1"" }"),
            Level + "lamp 'Lamp_1': needs exactly one of 'socket' or 'position'");
        [Test] public void Lamp_NeedsOnePlace_Both() => AssertInvalid(With(LampLine, LampLine.Replace(@"""yaw"": 0", @"""socket"": ""LS_A_E""")),
            Level + "lamp 'Lamp_1': needs exactly one of 'socket' or 'position'");
        [Test] public void Lamp_UnknownSocket() => AssertInvalid(With(LampLine, @"{ ""id"": ""Lamp_1"", ""socket"": ""LS_X"" }"),
            Level + "lamp 'Lamp_1': socket 'LS_X' is not a lamp socket of this level");
        [Test] public void Lamp_OnFloorOfRotatableRoom_Refused()
        {
            string json = With(@"""lampSockets"": [
        { ""id"": ""LS_R_1""", @"""lamps"": [ { ""id"": ""Lamp_R"", ""position"": { ""x"": 1, ""y"": 0, ""z"": 1 } } ],
      ""lampSockets"": [
        { ""id"": ""LS_R_1""");
            AssertInvalid(json, "Level 'Sandbox_SnowInn_Shoji_01' room 'Room_R' lamp 'Lamp_R': a lamp on the floor needs a room that cannot rotate");
        }
        [Test] public void Lamp_OnStandOfRotatableRoom_Allowed() =>
            Assert.DoesNotThrow(() => LevelLayout.FromJson(With(LampLine, @"{ ""id"": ""Lamp_1"", ""socket"": ""LS_R_1"" }")));
        [Test] public void Lamp_NotOnFloor() => AssertInvalid(With(LampLine, LampLine.Replace(@"""y"": 0", @"""y"": 0.5")),
            Level + "lamp 'Lamp_1': position must be on the floor");
        [Test] public void Lamp_AgainstWall() => AssertInvalid(With(LampLine, LampLine.Replace(@"""x"": -1.5", @"""x"": -3.9")),
            Level + "lamp 'Lamp_1': at");
        [Test] public void Lamp_OnStand_Overlap() => AssertInvalid(With(LampLine, LampLine.Replace(@"""x"": -1.5, ""y"": 0, ""z"": -2", @"""x"": 2.9, ""y"": 0, ""z"": -2.2")),
            Level + "lamp 'Lamp_1': overlaps lamp socket 'LS_A_E'");
        [Test] public void Lamp_TwoOnOneStand()
        {
            string json = With(LampLine, @"{ ""id"": ""Lamp_1"", ""socket"": ""LS_A_E"" }, { ""id"": ""Lamp_2"", ""socket"": ""LS_A_E"" }");
            AssertInvalid(json, Level + "lamp 'Lamp_2': socket 'LS_A_E' already holds lamp 'Lamp_1'");
        }
    }
}
