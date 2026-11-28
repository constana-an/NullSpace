using System;
using System.Collections.Generic;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch5 §1.3 / §2.3 / §3.3: checkpoint format v2 (scales, mirrors, real figures, revealed sockets) and v3
    /// (mirrors by yaw, Ch5_Mirror_Continuous_Amendment §2); v1 and v2 still load.</summary>
    public class WorldSnapshotV2Tests
    {
        const string V1 = "{\"version\":1,\"levelId\":\"Ch5_T\",\"layoutHash\":\"h\",\"checkpointId\":\"cp\",\"zoneId\":\"\"," +
                          "\"elapsedSeconds\":3.5,\"graph\":{\"links\":[{\"a\":\"H_1\",\"b\":\"S_1\"}],\"folds\":[],\"cut\":[]," +
                          "\"discovered\":[\"S_1\"],\"powered\":[]},\"rooms\":[],\"boxes\":[],\"visited\":[\"Room_S\"]}";

        static WorldSnapshot Sample()
        {
            var snapshot = new WorldSnapshot { levelId = "Ch5_T", layoutHash = "h" };
            snapshot.graph.revealed.Add("H_2");
            snapshot.RecordMechanics(new[] { ("Room_S", ScaleLevel.Half) }, new[] { ("M_1", 12.5f) }, new[] { "F_2", "F_1" });
            return snapshot;
        }

        [Test]
        public void Version1_StillLoads_WithNoChapter5State()
        {
            WorldSnapshot snapshot = WorldSnapshot.FromJson(V1);
            Assert.AreEqual(WorldSnapshot.CurrentVersion, snapshot.version, "upgraded in memory");
            Assert.AreEqual(4, WorldSnapshot.CurrentVersion, "Ch6 P0: v4 adds melted");
            CollectionAssert.IsEmpty(snapshot.scales, "every room at its initial scale");
            CollectionAssert.IsEmpty(snapshot.mirrors, "mirrors at their initial step");
            CollectionAssert.IsEmpty(snapshot.figures, "nothing revealed");
            CollectionAssert.IsEmpty(snapshot.graph.revealed);
            CollectionAssert.AreEqual(new[] { "S_1" }, snapshot.graph.discovered);
            Assert.AreEqual("discovered S_1\nlink H_1 <-> S_1", snapshot.StateText(), "no chapter 5 lines for chapter 5-free state");
        }

        [Test]
        public void Version3_RoundTripsTheNewLists()
        {
            WorldSnapshot snapshot = Sample();
            Assert.AreEqual(WorldSnapshot.CurrentVersion, snapshot.version);
            string json = snapshot.ToJson();
            WorldSnapshot back = WorldSnapshot.FromJson(json);
            Assert.AreEqual(json, back.ToJson());
            Assert.AreEqual("Room_S", back.scales[0].roomId);
            Assert.AreEqual("Half", back.scales[0].level);
            Assert.AreEqual("M_1", back.mirrors[0].id);
            Assert.AreEqual(12.5f, back.mirrors[0].yaw);
            Assert.AreEqual(-1, back.mirrors[0].step);
            CollectionAssert.AreEqual(new[] { "F_1", "F_2" }, back.figures, "sorted");
            CollectionAssert.AreEqual(new[] { "H_2" }, back.graph.revealed);
            Assert.AreEqual(
                "figure F_1\nfigure F_2\nmirror M_1 yaw=12.5\nrevealed H_2\nscale Room_S level=Half",
                back.StateText());
        }

        [Test]
        public void Version2_MirrorStepsResetToInitialYaw_WithWarning()
        {
            const string v2 = "{\"version\":2,\"levelId\":\"Ch5_T\",\"layoutHash\":\"h\",\"graph\":{\"links\":[],\"folds\":[],\"cut\":[]," +
                              "\"discovered\":[],\"powered\":[],\"revealed\":[]},\"mirrors\":[{\"id\":\"M_1\",\"step\":2}]}";
            LevelLayout layout = LevelLayout.FromJson(Ch5TestLevels.Base);
            WorldSnapshot snapshot = WorldSnapshot.FromJson(v2);
            Assert.AreEqual(WorldSnapshot.CurrentVersion, snapshot.version, "upgraded in memory");
            Assert.DoesNotThrow(() => snapshot.ValidateMechanics(layout));
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning,
                new System.Text.RegularExpressions.Regex("M_1"));
            Assert.AreEqual(-37.5f, snapshot.MirrorYaws(layout)["M_1"], "v2 step resets to initialYaw");
            Assert.AreEqual("mirror M_1 step=2", snapshot.StateText());
            snapshot.RecordMirrorYaws(new Dictionary<string, float> { ["M_1"] = -37.5f });
            Assert.AreEqual("mirror M_1 yaw=-37.5", snapshot.StateText(), "re-recorded: yaws from now on");
        }

        [Test]
        public void UnknownVersions_AreRejected()
        {
            Assert.Throws<FormatException>(() => WorldSnapshot.FromJson("{\"version\":5,\"levelId\":\"X\"}"));
            Assert.Throws<FormatException>(() => WorldSnapshot.FromJson("{\"version\":0,\"levelId\":\"X\"}"));
        }

        [Test]
        public void StateText_FiltersTheNewFactsByZone()
        {
            string json = Ch5TestLevels.Base.Replace("\"connections\"",
                "\"zones\": [ { \"id\": \"Z1\", \"rooms\": [\"Room_S\"], \"checkpoints\": [ { \"id\": \"cp1\", \"roomId\": \"Room_S\", " +
                "\"center\": {\"x\":0,\"y\":0,\"z\":0}, \"size\": {\"x\":1,\"y\":1,\"z\":1}, \"spawn\": {\"x\":0,\"y\":0,\"z\":0} } ] }, " +
                "{ \"id\": \"Z2\", \"rooms\": [\"Room_H\"], \"checkpoints\": [ { \"id\": \"cp2\", \"roomId\": \"Room_H\", " +
                "\"center\": {\"x\":0,\"y\":0,\"z\":0}, \"size\": {\"x\":1,\"y\":1,\"z\":1}, \"spawn\": {\"x\":0,\"y\":0,\"z\":0} } ] } ], " +
                "\"connections\"").Replace("\"connections\": [ { \"a\": \"S_1\", \"b\": \"H_1\" } ]", "\"connections\": []");
            LevelLayout layout = LevelLayout.FromJson(json);
            WorldSnapshot snapshot = Sample();
            snapshot.Bind(layout);
            Assert.AreEqual("scale Room_S level=Half", snapshot.StateText("Z1"));
            Assert.AreEqual("figure F_1\nfigure F_2\nmirror M_1 yaw=12.5\nrevealed H_2", snapshot.StateText("Z2"));
        }

        [Test]
        public void ValidateMechanics_ChecksEveryIdAgainstTheLevel()
        {
            LevelLayout layout = LevelLayout.FromJson(Ch5TestLevels.Base);
            Assert.DoesNotThrow(() => Sample().ValidateMechanics(layout));

            void Bad(Action<WorldSnapshot> change, string expected)
            {
                WorldSnapshot snapshot = Sample();
                change(snapshot);
                var e = Assert.Throws<FormatException>(() => snapshot.ValidateMechanics(layout));
                StringAssert.Contains(expected, e.Message);
            }
            Bad(s => s.scales[0].roomId = "Room_H", "fixed-size room 'Room_H'");
            Bad(s => s.scales[0].roomId = "Room_Q", "unknown room 'Room_Q'");
            Bad(s => s.scales[0].level = "Triple", "level 'Triple'");
            Bad(s => s.scales.Add(new WorldSnapshot.RoomScaleData { roomId = "Room_S", level = "One" }), "twice");
            Bad(s => s.mirrors[0].yaw = 50f, "outside its yawRange");
            Bad(s => s.mirrors[0].id = "M_9", "unknown mirror 'M_9'");
            Bad(s => s.figures.Add("F_9"), "unknown figure 'F_9'");
            Bad(s => s.figures.Add("F_1"), "twice");

            layout.Room("Room_S").scale.levels = new List<string> { "One", "Double" };
            Bad(_ => { }, "level 'Half'");
        }

        [Test]
        public void RecordMechanics_NullMeansNone()
        {
            WorldSnapshot snapshot = Sample();
            snapshot.RecordMechanics(null, null, null);
            CollectionAssert.IsEmpty(snapshot.scales);
            CollectionAssert.IsEmpty(snapshot.mirrors);
            CollectionAssert.IsEmpty(snapshot.figures);
        }
    }
}
