using System;
using System.IO;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch6 §1.4 (W1): the checkpoint side of steam melt — <c>WorldSnapshot.melted</c> (v4).</summary>
    public class Ch6SteamSnapshotTests
    {
        const string SandboxPath = "Assets/_Project/Data/Levels/Sandbox_SnowInn_Melt_01.json";

        static LevelLayout Sandbox() => LevelLayout.FromJson(File.ReadAllText(SandboxPath));

        [Test]
        public void RecordMelted_SortsAndDedupes_RoundTripsThroughJson()
        {
            var snapshot = new WorldSnapshot { levelId = "Sandbox_SnowInn_Melt_01" };
            snapshot.RecordMelted(new[] { "Ice_R_2", "Ice_R_1", "Ice_R_2", "" });
            CollectionAssert.AreEqual(new[] { "Ice_R_1", "Ice_R_2" }, snapshot.melted);
            WorldSnapshot back = WorldSnapshot.FromJson(snapshot.ToJson());
            CollectionAssert.AreEqual(new[] { "Ice_R_1", "Ice_R_2" }, back.melted);
            snapshot.RecordMelted(null);
            CollectionAssert.IsEmpty(snapshot.melted);
        }

        [Test]
        public void StateText_ListsMeltedIce()
        {
            var snapshot = new WorldSnapshot();
            snapshot.Bind(Sandbox());
            snapshot.RecordMelted(new[] { "Ice_R_1" });
            StringAssert.Contains("melted Ice_R_1", snapshot.StateText());
            snapshot.RecordMelted(null);
            StringAssert.DoesNotContain("melted", snapshot.StateText());
        }

        [Test]
        public void ValidateMechanics_RejectsUnknownOrRepeatedIce()
        {
            LevelLayout level = Sandbox();
            var ok = new WorldSnapshot();
            ok.RecordMelted(new[] { "Ice_R_1", "Ice_R_2" });
            Assert.DoesNotThrow(() => ok.ValidateMechanics(level));

            var unknown = new WorldSnapshot();
            unknown.RecordMelted(new[] { "Ice_Nope" });
            var e = Assert.Throws<FormatException>(() => unknown.ValidateMechanics(level));
            StringAssert.Contains("Ice_Nope", e.Message);

            var twice = WorldSnapshot.FromJson("{\"version\":4,\"levelId\":\"Sandbox_SnowInn_Melt_01\",\"melted\":[\"Ice_R_1\",\"Ice_R_1\"]}");
            Assert.Throws<FormatException>(() => twice.ValidateMechanics(level));
        }
    }
}
