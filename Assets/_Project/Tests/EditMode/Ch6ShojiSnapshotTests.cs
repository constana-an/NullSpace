using System;
using System.Collections.Generic;
using System.IO;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch6 P2 §7.4 the checkpoint side of shoji lanterns: <c>WorldSnapshot.lamps</c> (additive, still v4).</summary>
    public class Ch6ShojiSnapshotTests
    {
        const string SandboxPath = "Assets/_Project/Data/Levels/Sandbox_SnowInn_Shoji_01.json";

        static LevelLayout Sandbox() => LevelLayout.FromJson(File.ReadAllText(SandboxPath));

        static WorldSnapshot.LampData Lamp(string at, string socket = "", string room = "", string id = "Lamp_1") =>
            new WorldSnapshot.LampData { id = id, at = at, socket = socket, roomId = room, position = new Vector3(1f, 0f, 2f), yaw = 30f };

        [Test]
        public void RecordLamps_RoundTripsThroughJson_StillVersion4()
        {
            var snapshot = new WorldSnapshot { levelId = "Sandbox_SnowInn_Shoji_01" };
            snapshot.RecordLamps(new[] { Lamp("floor", room: "Room_A") });
            WorldSnapshot back = WorldSnapshot.FromJson(snapshot.ToJson());
            Assert.AreEqual(4, back.version);
            Assert.AreEqual(1, back.lamps.Count);
            Assert.AreEqual("floor", back.lamps[0].at);
            Assert.AreEqual(new Vector3(1f, 0f, 2f), back.lamps[0].position);
            Assert.AreEqual(30f, back.lamps[0].yaw);
        }

        [Test]
        public void OlderFile_LoadsWithNoLamps()
        {
            WorldSnapshot old = WorldSnapshot.FromJson("{\"version\":4,\"levelId\":\"Sandbox_SnowInn_Shoji_01\"}");
            Assert.IsNotNull(old.lamps);
            CollectionAssert.IsEmpty(old.lamps);
            StringAssert.DoesNotContain("lamp", old.StateText());
        }

        [Test]
        public void StateText_ListsLamps()
        {
            var snapshot = new WorldSnapshot();
            snapshot.Bind(Sandbox());
            snapshot.RecordLamps(new[] { Lamp("socket", "LS_A_E", "Room_A") });
            StringAssert.Contains("lamp Lamp_1 socket LS_A_E", snapshot.StateText());
            snapshot.RecordLamps(new[] { Lamp("hand") });
            StringAssert.Contains("lamp Lamp_1 hand", snapshot.StateText());
        }

        [Test]
        public void ValidateMechanics_ChecksIdPlaceStandRoom()
        {
            LevelLayout level = Sandbox();
            foreach (WorldSnapshot.LampData good in new[] { Lamp("hand"), Lamp("socket", "LS_R_1", "Room_R"), Lamp("floor", room: "Room_A") })
            {
                var ok = new WorldSnapshot();
                ok.RecordLamps(new[] { good });
                Assert.DoesNotThrow(() => ok.ValidateMechanics(level), good.at);
            }

            void Rejects(WorldSnapshot.LampData data, string part)
            {
                var s = new WorldSnapshot();
                s.RecordLamps(new[] { data });
                var e = Assert.Throws<FormatException>(() => s.ValidateMechanics(level));
                StringAssert.Contains(part, e.Message);
            }
            Rejects(Lamp("hand", id: "Lamp_9"), "unknown lamp 'Lamp_9'");
            Rejects(Lamp("pocket"), "is at 'pocket'");
            Rejects(Lamp("socket", "LS_X", "Room_A"), "unknown lamp socket 'LS_X'");
            Rejects(Lamp("socket", "LS_A_E", "Room_B"), "puts lamp socket 'LS_A_E' in room 'Room_B'");
            Rejects(Lamp("floor", room: "Room_R"), "which rotates or scales");
            Rejects(Lamp("floor", room: "Room_Q"), "unknown room 'Room_Q'");
            var twice = new WorldSnapshot { lamps = new List<WorldSnapshot.LampData> { Lamp("hand"), Lamp("hand") } };
            Assert.Throws<FormatException>(() => twice.ValidateMechanics(level));
        }
    }
}
