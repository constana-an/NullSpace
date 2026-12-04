using System;
using System.Collections.Generic;
using System.IO;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch6 phase 2 (<c>Ch6_Phase2_Systems_Contract.md</c>): acts, side quests and the walk outro as data.</summary>
    public class Ch6ActsTests
    {
        const string Path = "Assets/_Project/Data/Levels/Sandbox_SnowInn_Acts_01.json";

        static string Json => File.ReadAllText(Path);

        static string With(string json, string from, string to)
        {
            Assert.AreEqual(1, json.Split(new[] { from }, StringSplitOptions.None).Length - 1, $"fixture text '{from}' must occur once");
            return json.Replace(from, to);
        }

        static void AssertInvalid(string from, string to, string expected)
        {
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(With(Json, from, to)));
            StringAssert.Contains(expected, ex.Message);
            StringAssert.Contains("Sandbox_SnowInn_Acts_01", ex.Message, "errors name the level");
        }

        [Test]
        public void Sandbox_Parses_ActsSideQuestsAndOutro()
        {
            LevelLayout layout = LevelLayout.FromJson(Json);
            Assert.IsTrue(layout.HasActs);
            CollectionAssert.AreEqual(new[] { "dusk", "night", "dawn" }, layout.acts.ConvertAll(a => a.id));
            Assert.AreEqual(1, layout.ActIndex("night"));
            Assert.AreEqual(0, layout.ActIndex(""), "older saves = the first act");
            Assert.AreEqual(-1, layout.ActIndex("noon"));
            Assert.AreEqual("cp_night", layout.ActStartCheckpoint("night").id);
            Assert.AreEqual("cp_dusk", layout.FirstCheckpoint("MAIN", "dusk").id);
            Assert.AreEqual("cp_dawn", layout.FirstCheckpoint("MAIN", "dawn").id);
            Assert.IsNull(layout.FirstCheckpoint("SIDE", "night"), "the side zone has no checkpoint at night");
            Assert.IsTrue(layout.goal.IsWalkOutro);
            Assert.IsTrue(layout.HasSideQuests);
            Assert.AreEqual("SIDE", layout.SideQuest("c6.side.sandbox").zone);
        }

        [Test]
        public void ActSocketFlags_UnwrittenStayNull()
        {
            ActLayout night = LevelLayout.FromJson(Json).acts[1];
            ActSocketLayout sealedDoor = night.Socket("A_S");
            Assert.AreEqual(false, sealedDoor.enabled);
            Assert.IsNull(sealedDoor.powered);
            Assert.IsNull(sealedDoor.discovered);
            Assert.AreEqual(true, night.Socket("B_X").powered);
            Assert.IsNull(night.Socket("B_X").enabled);
            Assert.AreEqual(false, LevelLayout.FromJson(Json).acts[2].Socket("B_01").discovered);
        }

        [Test]
        public void ActConnections_ActTableOrTheLevels()
        {
            LevelLayout layout = LevelLayout.FromJson(Json);
            Assert.AreSame(layout.connections, layout.ActConnections(0));
            Assert.AreEqual(2, layout.ActConnections(1).Count, "night replaces the level's three links with its two");
            Assert.IsFalse(layout.ActConnections(1).Exists(c => c.a == "A_S" || c.b == "A_S"));
        }

        [Test]
        public void CheckpointInAct()
        {
            Assert.IsTrue(LevelLayout.CheckpointInAct(new CheckpointLayout { act = "" }, "night"), "no act = every act");
            Assert.IsTrue(LevelLayout.CheckpointInAct(new CheckpointLayout { act = "night" }, "night"));
            Assert.IsFalse(LevelLayout.CheckpointInAct(new CheckpointLayout { act = "dusk" }, "night"));
        }

        [Test]
        public void EggIds()
        {
            Assert.IsTrue(SideQuestLayout.IsEggId("c6.side.bell1"));
            Assert.IsTrue(SideQuestLayout.IsEggId("c6.side.footprints.a"));
            Assert.IsTrue(SideQuestLayout.IsEggId("c6.side.footprints.b"));
            Assert.IsFalse(SideQuestLayout.IsEggId("c6.egg.bell1"), "v0.1's c6.egg.* is not used");
            Assert.IsFalse(SideQuestLayout.IsEggId("c6.side.Bell"));
            Assert.IsFalse(SideQuestLayout.IsEggId("x6.side.bell"));
            Assert.IsFalse(SideQuestLayout.IsEggId("c.side.bell"));
            Assert.IsFalse(SideQuestLayout.IsEggId("c6.side."));
            Assert.IsFalse(SideQuestLayout.IsEggId("c6.side.footprints."));
            Assert.IsFalse(SideQuestLayout.IsEggId("c6.side.footprints..a"));
            Assert.IsFalse(SideQuestLayout.IsEggId("c6.side.footprints.A"));
        }

        // ---------------------------------------------------------------- validation (one case per rule)

        [Test] public void Invalid_FirstActWithStartVia() =>
            AssertInvalid("{\n      \"id\": \"dusk\",", "{\n      \"id\": \"dusk\", \"startVia\": \"A_X\",", "is the first act");

        [Test] public void Invalid_MissingStartVia() =>
            AssertInvalid("\"startVia\": \"C_01\",", "", "Act 'dawn' is missing 'startVia'");

        [Test] public void Invalid_UnknownStartVia() =>
            AssertInvalid("\"startVia\": \"C_01\"", "\"startVia\": \"C_09\"", "startVia names unknown socket 'C_09'");

        [Test] public void Invalid_DuplicateActId() =>
            AssertInvalid("\"id\": \"dawn\"", "\"id\": \"night\"", "Duplicate act id 'night'");

        [Test] public void Invalid_ActIdCase() =>
            AssertInvalid("\"id\": \"dawn\"", "\"id\": \"Dawn\"", "lowercase letters and digits");

        [Test] public void Invalid_ActWithoutStartCheckpoint() =>
            AssertInvalid("\"act\": \"dawn\",", "\"act\": \"night\",", "Act 'dawn' has no checkpoint");

        [Test] public void Invalid_StartCheckpointOutsideStartViaRoom() =>
            AssertInvalid("\"startVia\": \"C_01\"", "\"startVia\": \"A_S\"", "not in room 'Room_A' of startVia 'A_S'");

        [Test] public void Invalid_UnknownSocketOverride() =>
            AssertInvalid("{\n          \"id\": \"B_01\",", "{\n          \"id\": \"B_09\",", "sockets names unknown socket 'B_09'");

        [Test] public void Invalid_DiscoveredTrue() =>
            AssertInvalid("\"discovered\": false", "\"discovered\": true", "may only set discovered to false");

        [Test] public void Invalid_UnknownBody() =>
            AssertInvalid("\"id\": \"Box_1\",\n          \"roomId\": \"Room_B\"", "\"id\": \"Box_9\",\n          \"roomId\": \"Room_B\"", "bodies names unknown object 'Box_9'");

        [Test] public void Invalid_BodyOutsideRoom() =>
            AssertInvalid("\"x\": 6.5,\n            \"y\": 0.9,\n            \"z\": -2.5", "\"x\": 9.5,\n            \"y\": 0.9,\n            \"z\": -2.5", "must be entirely inside room 'Room_B'");

        [Test] public void Invalid_UnknownFrozenPool() =>
            AssertInvalid("\"Pool_P\"\n      ]", "\"Pool_Q\"\n      ]", "frozen names unknown pool 'Pool_Q'");

        [Test] public void Invalid_UnknownActKey() =>
            AssertInvalid("\"nameKey\": \"c6.act.dawn\",", "\"nameKey\": \"c6.act.dawn\", \"time\": 1,", "act 'dawn' has unknown key 'time'");

        [Test] public void Invalid_ActsWithoutZones()
        {
            LevelLayout layout = LevelLayout.FromJson(Json);
            layout.zones.Clear();
            layout.sideQuests.Clear();
            var ex = Assert.Throws<FormatException>(layout.Validate);
            StringAssert.Contains("acts need checkpoints", ex.Message);
        }

        [Test] public void Invalid_CheckpointUnknownAct() =>
            AssertInvalid("\"act\": \"dawn\",", "\"act\": \"noon\",", "names unknown act 'noon'");

        [Test] public void Invalid_UnknownOutro() =>
            AssertInvalid("\"outro\": \"walk\"", "\"outro\": \"fly\"", "unknown outro 'fly'");

        [Test] public void Invalid_EggId() =>
            AssertInvalid("\"id\": \"c6.side.sandbox\"", "\"id\": \"c6.egg.sandbox\"", "must look like 'c<chapter>.side.<name>'");

        [Test] public void Invalid_QuestUnknownAct() =>
            AssertInvalid("\"act\": \"dusk\",\n      \"zone\"", "\"act\": \"noon\",\n      \"zone\"", "names unknown act 'noon'");

        [Test] public void Invalid_QuestUnknownZone() =>
            AssertInvalid("\"zone\": \"SIDE\"", "\"zone\": \"NOPE\"", "names unknown zone 'NOPE'");

        [Test] public void Invalid_EggOutsideQuestZone() =>
            AssertInvalid("\"roomId\": \"Room_S\",\n        \"center\"", "\"roomId\": \"Room_A\",\n        \"center\"", "outside zone 'SIDE'");

        [Test] public void Invalid_UnknownQuestKey() =>
            AssertInvalid("\"zone\": \"SIDE\",", "\"zone\": \"SIDE\", \"reward\": 1,", "side quest 'c6.side.sandbox' has unknown key 'reward'");

        // ---------------------------------------------------------------- save data

        [Test]
        public void Eggs_SavedOnce_KeptOverClearSeen()
        {
            string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ns-eggs-" + Guid.NewGuid().ToString("N") + ".json");
            string old = GameProgress.FilePathOverride;
            try
            {
                GameProgress.FilePathOverride = file;
                GameProgress.Reload();
                Assert.IsFalse(GameProgress.Current.HasEgg("c6.side.bell1"));
                Assert.IsTrue(GameProgress.Current.AddEgg("c6.side.bell1"));
                Assert.IsFalse(GameProgress.Current.AddEgg("c6.side.bell1"), "found once");
                GameProgress.Current.ClearSeen();
                GameProgress.Reload();
                Assert.IsTrue(GameProgress.Current.HasEgg("c6.side.bell1"), "kept on disk and over a new game");
                CollectionAssert.AreEqual(new[] { "c6.side.bell1" }, new List<string>(GameProgress.Current.Eggs));
            }
            finally
            {
                GameProgress.FilePathOverride = old;
                GameProgress.Reload();
                if (File.Exists(file)) File.Delete(file);
            }
        }

        [Test]
        public void WaterRules_ActInitials()
        {
            var rules = new WaterRules(
                new[] { new PoolLayout { id = "A", fullLevel = 0.8f }, new PoolLayout { id = "B", fullLevel = 0.8f } },
                new[] { new PoolValveLayout { id = "V", pools = new List<string> { "A", "B" }, full = "A", seconds = 4f } },
                new[] { new PoolInletLayout { id = "N", pool = "A", open = true } });
            Assert.IsTrue(rules.SetInitialFull("V", "B"));
            Assert.IsTrue(rules.SetInitialOpen("N", false));
            rules.Reset();
            Assert.AreEqual("B", rules.FullPool("V"));
            Assert.IsFalse(rules.IsOpen("N"));
            Assert.IsTrue(rules.IsSettled("B"));
            rules.SetInitialFull("V", null);
            rules.SetInitialOpen("N", null);
            rules.Reset();
            Assert.AreEqual("A", rules.FullPool("V"), "null = as authored");
            Assert.IsTrue(rules.IsOpen("N"));
        }
    }
}
