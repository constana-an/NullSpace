using System;
using System.IO;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch7 stage machinery: Stage doors, cueDesk / cues, follow spots, sensor colours on the slice sandbox.</summary>
    public class Ch7StageValidationTests
    {
        const string Path = "Assets/_Project/Data/Levels/Sandbox_Opera_Slice_01.json";
        const string L = "Level 'Sandbox_Opera_Slice_01'";

        static string Slice => File.ReadAllText(Path);

        static string With(string from, string to)
        {
            string json = Slice;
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

        [Test]
        public void Slice_ParsesAndValidates()
        {
            LevelLayout level = LevelLayout.FromJson(Slice);
            Assert.IsTrue(level.HasCues);
            Assert.IsTrue(level.HasFollowSpots);
            Assert.IsTrue(level.HasCarry);
            CollectionAssert.AreEqual(new[] { "CueSlot_1", "CueSlot_2" }, level.cueDesk.slots);
            Assert.IsNotNull(level.Cue("moon"));
            Assert.IsNull(level.Cue("rain"));
            CollectionAssert.AreEquivalent(new[] { "Fly_MoonL", "Fly_MoonR" }, level.CuePlatformIds());
            (RoomLayout _, FollowSpotLayout spot) = level.FindFollowSpot("Spot_13");
            CollectionAssert.AreEqual(new[] { "rest", "badge", "floor", "moon" }, spot.aims.ConvertAll(a => a.id), "batch 2: four aims, the moon last");
            Assert.AreEqual("moonblue", level.Room("Room_STAGE").fixtures.Find(f => f.id == "Sensor_Moon").color);
            FixtureLayout badge = level.Room("Room_STAGE").fixtures.Find(f => f.id == "Sensor_Badge");
            Assert.AreEqual("amber", badge.color, "batch 2: the proscenium badge only takes amber");
            Assert.AreEqual(0, badge.powers.Count, "batch 2: in the slice the badge powers nothing (M13 later)");
            RoomLayout box = level.Room("Room_LOGE13");
            CollectionAssert.IsSubsetOf(new[] { "Seat_13", "GelPort_13", "GelRack_1", "GelRack_2" }, box.itemSlots.ConvertAll(x => x.id),
                "batch 2: page, gel rack and the spot's port are all in box 13");
            Assert.IsNull(level.Room("Room_WINGR").itemSlots.Find(x => x.accepts?.kind == "gel"), "batch 2: no gel rack in the wing");
            Assert.IsTrue(level.Room("Room_FOYER").doors[0].IsStage);
        }

        [Test]
        public void EveryOtherLevel_HasNoStageMachinery()
        {
            foreach (string path in Directory.GetFiles("Assets/_Project/Data/Levels", "*.json"))
            {
                string name = System.IO.Path.GetFileName(path);
                if (name.StartsWith("Sandbox_Opera_", StringComparison.Ordinal) || name.StartsWith("Level_C7_", StringComparison.Ordinal)) continue;
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                Assert.IsFalse(level.HasCues || level.HasFollowSpots, path);
            }
        }

        [Test]
        public void StageDoors_OnlyLinkToStageDoors()
        {
            AssertInvalid(With(@"{ ""a"": ""Socket_STAGE_W"", ""b"": ""Socket_WR_E"" }", @"{ ""a"": ""Socket_STAGE_W"", ""b"": ""Socket_WR_E"" }, { ""a"": ""Socket_FOY_Main"", ""b"": ""Socket_LC_11"" }"),
                "Stage sockets can only connect to Stage sockets");
            Assert.DoesNotThrow(() => LevelLayout.FromJson(With(@"{ ""a"": ""Socket_STAGE_W"", ""b"": ""Socket_WR_E"" }",
                @"{ ""a"": ""Socket_STAGE_W"", ""b"": ""Socket_WR_E"" }, { ""a"": ""Socket_FOY_Main"", ""b"": ""Socket_STAGE_Paint"" }")));
        }

        [Test]
        public void CueDesk_AndCues_EachRule()
        {
            AssertInvalid(With(@"""slots"": [ ""CueSlot_1"", ""CueSlot_2"" ]", @"""slots"": [ ""CueSlot_1"", ""CueSlot_1"" ]"), L + " cueDesk slot 'CueSlot_1': listed twice");
            AssertInvalid(With(@"""slots"": [ ""CueSlot_1"", ""CueSlot_2"" ]", @"""slots"": [ ""CueSlot_1"", ""GelRack_1"" ]"), L + " cueDesk slot 'GelRack_1': a cue slot must accept kind 'score'");
            AssertInvalid(With(@"""slots"": [ ""CueSlot_1"", ""CueSlot_2"" ]", @"""slots"": [ ""CueSlot_1"", ""Nope"" ]"), L + " cueDesk slot 'Nope': is not an item slot");
            AssertInvalid(With(@"""roomId"": ""Room_WINGR"", ""position"": { ""x"": -1.2", @"""roomId"": ""Room_NOPE"", ""position"": { ""x"": -1.2"), L + " cueDesk go 'Go_Desk': room 'Room_NOPE'");
            AssertInvalid(With(@"{ ""platform"": ""Fly_MoonL"", ""stop"": 0 }", @"{ ""platform"": ""Fly_MoonL"", ""stop"": 5 }"), L + " cue 'moon' effect #0: stop 5");
            AssertInvalid(With(@"{ ""platform"": ""Fly_MoonL"", ""stop"": 0 }", @"{ ""platform"": ""Fly_Nope"", ""stop"": 0 }"), L + " cue 'moon' effect #0: platform 'Fly_Nope'");
            AssertInvalid(With(@"{ ""reveal"": ""Socket_STAGE_Paint"" }", @"{ ""reveal"": ""Socket_STAGE_Paint"", ""seal"": ""Socket_STAGE_Paint"" }"), L + " cue 'moon' effect #2: needs exactly one of");
            AssertInvalid(With(@"{ ""reveal"": ""Socket_STAGE_Paint"" }", @"{ ""reveal"": ""Socket_STAGE_Paint"" }, { ""conceal"": ""Socket_STAGE_R"" }"), L + " cue 'moon' effect #3: socket 'Socket_STAGE_R' must set \"concealed\": true");
            AssertInvalid(With(@"{ ""reveal"": ""Socket_STAGE_Paint"" }", @"{ ""enable"": ""Socket_STAGE_Paint"" }"), "concealed socket 'Socket_STAGE_Paint' (room 'Room_STAGE') has no door figure");
            AssertInvalid(With(@"""connect"": [ ""Socket_STAGE_Paint"", ""Socket_FOY_Main"" ]", @"""connect"": [ ""Socket_STAGE_Paint"", ""Socket_STAGE_R"" ]"), L + " cue 'door' effect #0: socket 'Socket_STAGE_R' is not a Stage door");
            AssertInvalid(With(@"{ ""powered"": ""Socket_STAGE_Paint"", ""nameKey"": ""c7.thing.paintedDoor"" }", @"{ ""active"": ""Nothing"" }"), L + " cue 'door' requires #1: 'Nothing' is not a plate, light sensor or item slot");
            // batch 1: revealed
            Assert.AreEqual("Socket_STAGE_Paint", LevelLayout.FromJson(Slice).Cue("door").requires[0].revealed);
            AssertInvalid(With(@"{ ""revealed"": ""Socket_STAGE_Paint"", ""nameKey"": ""c7.thing.paintedDoor"" }", @"{ ""revealed"": ""Socket_STAGE_R"" }"),
                L + " cue 'door' requires #0: socket 'Socket_STAGE_R' must set \"concealed\": true");
            AssertInvalid(With(@"{ ""revealed"": ""Socket_STAGE_Paint"", ""nameKey"": ""c7.thing.paintedDoor"" }", @"{ ""revealed"": ""Socket_Nope"" }"),
                L + " cue 'door' requires #0: socket 'Socket_Nope' is not a door of this level");
            AssertInvalid(With(@"{ ""revealed"": ""Socket_STAGE_Paint"", ""nameKey"": ""c7.thing.paintedDoor"" }", @"{ ""revealed"": ""Socket_STAGE_Paint"", ""powered"": ""Socket_STAGE_Paint"" }"),
                L + " cue 'door' requires #0: needs exactly one of powered, active, revealed");
            AssertInvalid(With(@"{ ""code"": ""door""", @"{ ""code"": ""moon"""), L + " cue 'moon': duplicate code");
            AssertInvalid(With(@"""go"": [ { ""id"": ""Go_Desk""", @"""lamp"": 1, ""go"": [ { ""id"": ""Go_Desk"""), L + ": cueDesk has unknown key 'lamp'");
        }

        [Test]
        public void FollowSpots_AndSensorColour_EachRule()
        {
            AssertInvalid(With(@"""initialAim"": 0, ""gelSlot"": ""GelPort_13""", @"""initialAim"": 4, ""gelSlot"": ""GelPort_13"""), "follow spot 'Spot_13': initialAim 4");
            AssertInvalid(With(@"""gelSlot"": ""GelPort_13""", @"""gelSlot"": ""Seat_13"""), "follow spot 'Spot_13': gelSlot 'Seat_13' must accept kind 'gel'");
            AssertInvalid(With(@"""gelSlot"": ""GelPort_13""", @"""gelSlot"": ""CueSlot_1"""), "follow spot 'Spot_13': gelSlot 'CueSlot_1' must be in room 'Room_LOGE13'");
            // batch 2: the port sits right under the lamp's body but must not share its box
            AssertInvalid(With(@"""x"": -0.8, ""y"": 1.45, ""z"": 0.6 }", @"""x"": -0.8, ""y"": 1.8, ""z"": 0.6 }"), "follow spot 'Spot_13': its body overlaps item slot 'GelPort_13'");
            AssertInvalid(With(@"""color"": ""moonblue""", @"""color"": ""red"""), "Sensor fixture 'Sensor_Moon' in room 'Room_STAGE' has color 'red'");
            AssertInvalid(With(@"{ ""id"": ""moon"", ""yaw"": -62.45, ""pitch"": -7.68 }", @"{ ""id"": ""moon"", ""yaw"": -62.45, ""pitch"": -7.68, ""roll"": 1 }"),
                "follow spot 'Spot_13' aim #3 has unknown key 'roll'");
        }
    }
}
