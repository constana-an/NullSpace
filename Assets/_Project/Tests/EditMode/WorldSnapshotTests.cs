using System;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using static NullSpace.Tests.EditMode.ZoneTestLevels;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch4 §1: WorldSnapshot serialization and state text, CheckpointStore file handling and fallbacks.</summary>
    public class WorldSnapshotTests
    {
        string m_Progress;

        [SetUp]
        public void SetUp()
        {
            m_Progress = Path.Combine(Path.GetTempPath(), $"nullspace-progress-{Guid.NewGuid():N}.json");
            GameProgress.FilePathOverride = m_Progress;
            CheckpointStore.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            CheckpointStore.Clear();
            GameProgress.FilePathOverride = null;
        }

        static WorldSnapshot Sample(RoomGraph graph)
        {
            return new WorldSnapshot
            {
                levelId = LevelId, layoutHash = WorldSnapshot.LayoutHash("{\"levelId\":\"Test_Zones\"}"),
                checkpointId = "cp_b", zoneId = "B", elapsedSeconds = 123.456789f,
                rotations = 3, connects = 2, folds = 1, cuts = 4, traversals = 17,
                graph = graph.Export(graph.TakeSnapshot()),
                rooms =
                {
                    new WorldSnapshot.RoomPoseData { roomId = "Room_A2", pose = 13, quarterTurns = -1 },
                    new WorldSnapshot.RoomPoseData { roomId = "Room_B2", pose = 0, quarterTurns = 3 }
                },
                boxes =
                {
                    new WorldSnapshot.BoxData { id = "Box_1", position = new Vector3(0.1f, -1.0000001f, 6.4999995f),
                        rotation = Quaternion.Euler(0f, 90f, 0f), roomId = "Room_B1" },
                    new WorldSnapshot.BoxData { id = "Box_2", position = new Vector3(1f / 3f, 0.5f, -2f / 7f),
                        rotation = Quaternion.identity, roomId = "" }
                }
            };
        }

        // ---- WorldSnapshot ----

        [Test]
        public void Json_RoundTrip_IsByteIdentical()
        {
            RoomGraph g = DiscoveredGraph();
            Assert.IsTrue(g.Fold("B1_F2", "B2_F2").Succeeded);
            Assert.AreEqual(CutRejection.None, g.Cut("A1_Cut"));
            string first = Sample(g).ToJson();
            WorldSnapshot parsed = WorldSnapshot.FromJson(first);
            string second = parsed.ToJson();
            Assert.AreEqual(first, second);
            Assert.AreEqual(first, WorldSnapshot.FromJson(second).ToJson());
            Assert.AreEqual("cp_b", parsed.checkpointId);
            Assert.AreEqual(17, parsed.traversals);
            Assert.AreEqual(Sample(g).StateText(), parsed.StateText());
        }

        [Test]
        public void FoldOrder_SurvivesJsonAndImport()
        {
            RoomGraph g = DiscoveredGraph();
            // Initial folds B1_F<->B2_F then A1_F<->A2_F (JSON order); zone B allows a second fold.
            Assert.IsTrue(g.Fold("B1_F2", "B2_F2").Succeeded);
            string[] order = g.ActiveFolds.Select(f => $"{f.SourceSocketId}|{f.TargetSocketId}").ToArray();
            CollectionAssert.AreEqual(new[] { "B1_F|B2_F", "A1_F|A2_F", "B1_F2|B2_F2" }, order);

            WorldSnapshot parsed = WorldSnapshot.FromJson(Sample(g).ToJson());
            CollectionAssert.AreEqual(order, parsed.graph.folds.Select(f => $"{f.a}|{f.b}").ToArray());

            RoomGraph fresh = RoomGraph.FromLayout(Level());
            fresh.Restore(fresh.Import(parsed.graph));
            CollectionAssert.AreEqual(order, fresh.ActiveFolds.Select(f => $"{f.SourceSocketId}|{f.TargetSocketId}").ToArray());
            StringAssert.Contains("fold 0 B1_F <-> B2_F\nfold 1 A1_F <-> A2_F\nfold 2 B1_F2 <-> B2_F2", parsed.StateText());
        }

        [Test]
        public void StateText_IsSortedStable_AndFiltersByZone()
        {
            LevelLayout level = Level();
            RoomGraph g = DiscoveredGraph(level);
            WorldSnapshot snapshot = Sample(g);
            string text = snapshot.StateText();
            string[] lines = text.Split('\n');
            CollectionAssert.AreEqual(lines.OrderBy(l => l, StringComparer.Ordinal).ToArray(), lines, "sorted");
            CollectionAssert.AllItemsAreUnique(lines);
            Assert.AreEqual(text, WorldSnapshot.FromJson(snapshot.ToJson()).StateText(), "deterministic");
            CollectionAssert.Contains(lines, "box Box_1 room=Room_B1 pos=0.100,-1.000,6.500 rot=0,90,0");
            CollectionAssert.Contains(lines, "box Box_2 room=- pos=0.333,0.500,-0.286 rot=0,0,0");
            CollectionAssert.Contains(lines, "room Room_A2 pose=13 turns=-1");

            Assert.Throws<InvalidOperationException>(() => snapshot.StateText("A"), "zone filter needs Bind");
            level.objects.Add(new ObjectLayout { id = "Box_1", type = ObjectLayout.BoxType, roomId = "Room_A1", size = 1f });
            snapshot.Bind(level);
            string a = snapshot.StateText("A"), b = snapshot.StateText("B");
            StringAssert.Contains("link A1_X <-> B1_X", a, "a cross-zone fixed link shows in both zones");
            StringAssert.Contains("link A1_X <-> B1_X", b);
            StringAssert.Contains("discovered B1_Cut", a, "the cut pair belongs to zone A");
            StringAssert.DoesNotContain("discovered B1_Cut", b);
            StringAssert.Contains("room Room_A2", a);
            StringAssert.DoesNotContain("room Room_A2", b);
            StringAssert.Contains("box Box_1 room=Room_B1", a, "a box is listed in its home zone wherever it is");
            StringAssert.DoesNotContain("box Box_1", b);
            StringAssert.Contains("fold 0 B1_F <-> B2_F", b, "fold indices count within the zone");
            StringAssert.Contains("fold 0 A1_F <-> A2_F", a);
        }

        [Test]
        public void FromJson_RejectsGarbage()
        {
            Assert.Throws<FormatException>(() => WorldSnapshot.FromJson(""));
            Assert.Throws<FormatException>(() => WorldSnapshot.FromJson("   "));
            Assert.Throws<FormatException>(() => WorldSnapshot.FromJson("{ not json"));
            Assert.Throws<FormatException>(() => WorldSnapshot.FromJson("{\"version\":1}"), "no level id");
            Assert.Throws<FormatException>(() => WorldSnapshot.FromJson("{\"version\":99,\"levelId\":\"X\"}"), "unknown version");
        }

        [Test]
        public void Import_OfInconsistentGraphData_Throws()
        {
            RoomGraph g = DiscoveredGraph();
            WorldSnapshot parsed = WorldSnapshot.FromJson(Sample(g).ToJson());
            parsed.graph.cut.Add("A1_Cut"); // without its pair partner
            Assert.Throws<FormatException>(() => g.Import(parsed.graph));
        }

        [Test]
        public void LayoutHash_IsStable_AndSensitive()
        {
            string a = WorldSnapshot.LayoutHash("{\"levelId\":\"X\"}");
            Assert.AreEqual(a, WorldSnapshot.LayoutHash("{\"levelId\":\"X\"}"));
            Assert.AreEqual(64, a.Length);
            Assert.AreNotEqual(a, WorldSnapshot.LayoutHash("{\"levelId\":\"Y\"}"));
        }

        // ---- CheckpointStore ----

        [Test]
        public void FilePath_FollowsTheProgressOverride()
        {
            string expected = Path.Combine(Path.GetDirectoryName(m_Progress),
                Path.GetFileNameWithoutExtension(m_Progress) + CheckpointStore.OverrideSuffix);
            Assert.AreEqual(expected, CheckpointStore.FilePath);
            Assert.AreNotEqual(m_Progress, CheckpointStore.FilePath);
            GameProgress.FilePathOverride = null;
            Assert.AreEqual(Path.Combine(Application.persistentDataPath, CheckpointStore.EditorFileName), CheckpointStore.FilePath);
        }

        [Test]
        public void SaveLoadClear_RoundTrip()
        {
            string json = Sample(DiscoveredGraph()).ToJson();
            string hash = WorldSnapshot.FromJson(json).layoutHash;
            Assert.IsFalse(CheckpointStore.TryLoad(LevelId, hash, out _), "no file yet");
            CheckpointStore.Save(json);
            Assert.IsTrue(File.Exists(CheckpointStore.FilePath));
            Assert.IsFalse(File.Exists(CheckpointStore.FilePath + ".tmp"), "atomic write leaves no temp file");
            Assert.IsTrue(CheckpointStore.TryLoad(LevelId, hash, out string loaded));
            Assert.AreEqual(json, loaded);
            CheckpointStore.Clear();
            Assert.IsFalse(File.Exists(CheckpointStore.FilePath));
            Assert.IsFalse(CheckpointStore.TryLoad(LevelId, hash, out _));
        }

        [Test]
        public void TryLoad_FallsBack_OnOtherLevelHashMismatchCorruptOrEmpty()
        {
            string json = Sample(DiscoveredGraph()).ToJson();
            string hash = WorldSnapshot.FromJson(json).layoutHash;
            CheckpointStore.Save(json);
            Assert.IsFalse(CheckpointStore.TryLoad("Some_Other_Level", hash, out string other));
            Assert.IsNull(other);
            Assert.IsFalse(CheckpointStore.TryLoad(LevelId, WorldSnapshot.LayoutHash("changed level data"), out _), "hash mismatch");

            File.WriteAllText(CheckpointStore.FilePath, "");
            Assert.IsFalse(CheckpointStore.TryLoad(LevelId, hash, out _), "empty file");
            File.WriteAllText(CheckpointStore.FilePath, "{ \"levelId\": \"Test_Zones\", \"layoutHash\": ");
            Assert.IsFalse(CheckpointStore.TryLoad(LevelId, hash, out _), "truncated file");
            File.WriteAllBytes(CheckpointStore.FilePath, new byte[] { 0xff, 0x00, 0x13, 0x37 });
            Assert.IsFalse(CheckpointStore.TryLoad(LevelId, hash, out _), "binary garbage");
            File.WriteAllText(CheckpointStore.FilePath, "{}");
            Assert.IsFalse(CheckpointStore.TryLoad(LevelId, hash, out _), "no header");
        }
    }
}
