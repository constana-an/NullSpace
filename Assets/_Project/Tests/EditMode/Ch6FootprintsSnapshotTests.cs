using System;
using System.Collections.Generic;
using System.IO;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch6 P2 §6.4 the checkpoint side of footprints: <c>WorldSnapshot.footprints</c> (additive, still v4).</summary>
    public class Ch6FootprintsSnapshotTests
    {
        const string SandboxPath = "Assets/_Project/Data/Levels/Sandbox_SnowInn_Footprints_01.json";

        static LevelLayout Sandbox() => LevelLayout.FromJson(File.ReadAllText(SandboxPath));

        static WorldSnapshot.FootprintData Trail(string phase = "Held", string id = "FP_Y_1", string room = "Room_Y") =>
            new WorldSnapshot.FootprintData { id = id, roomId = room, phase = phase, points = new List<float> { -3.5f, -4f, -2.8f, -4f, 5f, 2.8f } };

        [Test]
        public void RecordFootprints_RoundTripsThroughJson_StillVersion4()
        {
            var snapshot = new WorldSnapshot { levelId = "Sandbox_SnowInn_Footprints_01" };
            snapshot.RecordFootprints(new[] { Trail() });
            WorldSnapshot back = WorldSnapshot.FromJson(snapshot.ToJson());
            Assert.AreEqual(4, back.version);
            Assert.AreEqual(1, back.footprints.Count);
            Assert.AreEqual("Held", back.footprints[0].phase);
            CollectionAssert.AreEqual(Trail().points, back.footprints[0].points);
        }

        [Test]
        public void OlderFile_LoadsWithNoFootprints()
        {
            WorldSnapshot old = WorldSnapshot.FromJson("{\"version\":4,\"levelId\":\"Sandbox_SnowInn_Footprints_01\"}");
            Assert.IsNotNull(old.footprints);
            CollectionAssert.IsEmpty(old.footprints);
            StringAssert.DoesNotContain("footprints", old.StateText());
        }

        [Test]
        public void StateText_ListsTrails()
        {
            var snapshot = new WorldSnapshot();
            snapshot.Bind(Sandbox());
            snapshot.RecordFootprints(new[] { Trail("Recorded") });
            StringAssert.Contains("footprints FP_Y_1 Recorded prints=3", snapshot.StateText());
        }

        [Test]
        public void ValidateMechanics_ChecksIdRoomPhasePoints()
        {
            LevelLayout level = Sandbox();
            var ok = new WorldSnapshot();
            ok.RecordFootprints(new[] { Trail() });
            Assert.DoesNotThrow(() => ok.ValidateMechanics(level));

            void Rejects(WorldSnapshot.FootprintData data, string part)
            {
                var s = new WorldSnapshot();
                s.RecordFootprints(new[] { data });
                var e = Assert.Throws<FormatException>(() => s.ValidateMechanics(level));
                StringAssert.Contains(part, e.Message);
            }
            Rejects(Trail(id: "FP_nope"), "unknown footprints 'FP_nope'");
            Rejects(Trail(room: "Room_E"), "puts footprints 'FP_Y_1' in room 'Room_E'");
            Rejects(Trail("Replaying"), "has phase 'Replaying'");
            var odd = Trail();
            odd.points.RemoveAt(0);
            Rejects(odd, "has 5 coordinates");

            var twice = new WorldSnapshot { footprints = new List<WorldSnapshot.FootprintData> { Trail(), Trail() } };
            Assert.Throws<FormatException>(() => twice.ValidateMechanics(level));
        }
    }
}
