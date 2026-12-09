using System;
using System.Collections.Generic;
using System.IO;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch6 P2 §8 snow counterweights: the shared flow, the snow rules, data validation and the checkpoint side.</summary>
    public class Ch6SnowTests
    {
        const string SnowPath = "Assets/_Project/Data/Levels/Sandbox_SnowInn_Snow_01.json";
        const string PlatformPath = "Assets/_Project/Data/Levels/Sandbox_Platform_01.json";
        const string BucketPrefix = "Level 'Sandbox_SnowInn_Snow_01' room 'Room_A' snow bucket 'Bucket_A_1': ";

        static string Snow => File.ReadAllText(SnowPath);
        static string Platforms => File.ReadAllText(PlatformPath);

        static string With(string json, string from, string to)
        {
            Assert.AreEqual(1, json.Split(new[] { from }, StringSplitOptions.None).Length - 1, $"fixture text '{from}' must occur once");
            return json.Replace(from, to);
        }

        static void AssertInvalid(string json, string expected)
        {
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(json));
            StringAssert.Contains(expected, ex.Message);
        }

        // ---------------------------------------------------------------- flow

        [Test]
        public void ConnectionFlow_OneHop_FilteredByAdmits()
        {
            Func<string, string> links = s => s == "S1" ? "X1" : s == "S2" ? "X2" : s == "X1" ? "Y1" : null;
            CollectionAssert.AreEquivalent(new[] { "X1", "X2" }, ConnectionFlow.Exits(new[] { "S1", "S2", "S3" }, links));
            CollectionAssert.AreEquivalent(new[] { "X2" }, ConnectionFlow.Exits(new[] { "S1", "S2" }, links, (a, b) => a == "S2"));
            CollectionAssert.IsEmpty(ConnectionFlow.Exits(null, links));
        }

        [Test]
        public void SnowFalls_RuleTable()
        {
            Assert.IsTrue(ConnectionFlow.SnowFalls(DoorCategory.Wall, DoorCategory.Wall));
            Assert.IsTrue(ConnectionFlow.SnowFalls(DoorCategory.Floor, DoorCategory.Ceiling));
            Assert.IsFalse(ConnectionFlow.SnowFalls(DoorCategory.Floor, DoorCategory.Wall));
            Assert.IsFalse(ConnectionFlow.SnowFalls(DoorCategory.Wall, DoorCategory.Ceiling));
            Assert.IsFalse(ConnectionFlow.SnowFalls(DoorCategory.Ceiling, DoorCategory.Floor), "snow never rises");
            Assert.IsFalse(ConnectionFlow.SnowFalls(DoorCategory.Wall, DoorCategory.Floor));
            Assert.IsFalse(ConnectionFlow.SnowFalls(DoorCategory.Floor, DoorCategory.Floor));
        }

        // ---------------------------------------------------------------- rules

        static SnowRules MakeRules(float fill = 3f) => new SnowRules(
            new[] { "Socket_E_01" },
            new (string, IEnumerable<string>, float)[] { ("Bucket_A_1", new[] { "Socket_A_01" }, fill) });

        static string Linked(string s) => s == "Socket_E_01" ? "Socket_A_01" : null;
        static string Decoy(string s) => s == "Socket_E_01" ? "Socket_D_01" : null;

        [Test]
        public void Bucket_FillsAtConstantRate_AndLatchesFull()
        {
            SnowRules rules = MakeRules();
            Assert.IsTrue(rules.Refresh(Linked, (a, b) => true));
            Assert.IsTrue(rules.IsFed("Bucket_A_1"));
            CollectionAssert.IsEmpty(rules.Tick(1.5f));
            Assert.AreEqual(0.5f, rules.Fill("Bucket_A_1"), 1e-4f);
            Assert.IsFalse(rules.IsFull("Bucket_A_1"));
            CollectionAssert.AreEqual(new[] { "Bucket_A_1" }, rules.Tick(1.6f));
            Assert.IsTrue(rules.IsFull("Bucket_A_1"));
            Assert.AreEqual(1f, rules.Fill("Bucket_A_1"));
            Assert.IsFalse(rules.IsFed("Bucket_A_1"), "a full bucket takes no more");
            CollectionAssert.IsEmpty(rules.Tick(1f), "full is reported once");
        }

        [Test]
        public void SnowStops_FillStays()
        {
            SnowRules rules = MakeRules();
            rules.Refresh(Linked, (a, b) => true);
            rules.Tick(1.2f);
            Assert.IsTrue(rules.Refresh(s => null, (a, b) => true));
            CollectionAssert.IsEmpty(rules.FallingExits);
            rules.Tick(5f);
            Assert.AreEqual(0.4f, rules.Fill("Bucket_A_1"), 1e-4f, "no melting: the snow stays");
        }

        [Test]
        public void WrongLink_OrRefusedFall_FillsNothing()
        {
            SnowRules rules = MakeRules();
            rules.Refresh(Decoy, (a, b) => true);
            CollectionAssert.AreEqual(new[] { "Socket_D_01" }, rules.FallingExits);
            rules.Tick(10f);
            Assert.AreEqual(0f, rules.Fill("Bucket_A_1"));
            rules.Refresh(Linked, (a, b) => false); // e.g. the hatch pair no longer falls (a room turned)
            CollectionAssert.IsEmpty(rules.FallingExits);
            rules.Tick(10f);
            Assert.AreEqual(0f, rules.Fill("Bucket_A_1"));
        }

        [Test]
        public void Dump_Empties_AndOnlyWithSnow()
        {
            SnowRules rules = MakeRules();
            Assert.IsFalse(rules.Dump("Bucket_A_1"), "nothing to dump");
            rules.Refresh(Linked, (a, b) => true);
            rules.Tick(4f);
            Assert.IsTrue(rules.Dump("Bucket_A_1"));
            Assert.AreEqual(0f, rules.Fill("Bucket_A_1"));
            Assert.IsTrue(rules.IsFed("Bucket_A_1"), "snow still falls: it fills again");
        }

        [Test]
        public void SnapshotRestore_RoundTrips_AndClamps()
        {
            SnowRules rules = MakeRules();
            rules.Refresh(Linked, (a, b) => true);
            rules.Tick(1.5f);
            SnowRules.State state = rules.Snapshot();
            rules.Tick(5f);
            rules.Restore(state);
            Assert.AreEqual(0.5f, rules.Fill("Bucket_A_1"), 1e-4f);
            rules.Restore(new SnowRules.State(new Dictionary<string, float> { ["Bucket_A_1"] = 7f }));
            Assert.IsTrue(rules.IsFull("Bucket_A_1"));
            rules.Restore(null);
            Assert.AreEqual(0f, rules.Fill("Bucket_A_1"));
            rules.Tick(1.5f);
            rules.Empty(id => id == "Bucket_Nope");
            Assert.AreEqual(0.5f, rules.Fill("Bucket_A_1"), 1e-4f, "filter excludes it");
            rules.Empty();
            Assert.AreEqual(0f, rules.Fill("Bucket_A_1"));
        }

        [Test]
        public void Rules_RejectBadBuckets()
        {
            Assert.Throws<ArgumentException>(() => new SnowRules(null, new (string, IEnumerable<string>, float)[] { ("B", null, 0f) }));
            Assert.Throws<ArgumentException>(() => new SnowRules(null, new (string, IEnumerable<string>, float)[] { ("B", null, 1f), ("B", null, 1f) }));
        }

        // ---------------------------------------------------------------- data

        [Test]
        public void Sandboxes_ParseAndValidate()
        {
            LevelLayout snow = LevelLayout.FromJson(Snow);
            Assert.IsTrue(snow.HasSnow);
            Assert.IsTrue(snow.HasPlatforms);
            Assert.IsTrue(snow.HasCh6Data);
            (RoomLayout room, SnowBucketLayout bucket) = snow.FindSnowBucket("Bucket_A_1");
            Assert.AreEqual("Room_A", room.roomId);
            Assert.AreEqual("Plat_A_1", bucket.platform);
            Assert.AreEqual(3f, bucket.fillSeconds);
            (RoomLayout pRoom, PlatformLayout platform) = snow.FindPlatform("Plat_A_1");
            Assert.AreEqual("Room_A", pRoom.roomId);
            Assert.AreEqual(2.0f, platform.BoundsAt(1).max.y, 1e-5f, "top stop level with the 2.0 m ledge");

            LevelLayout plat = LevelLayout.FromJson(Platforms);
            Assert.IsTrue(plat.HasPlatforms);
            Assert.IsFalse(plat.HasSnow);
            Assert.AreEqual("Plate_P_1", plat.FindPlatform("Plat_P_1").platform.drivenBy);
        }

        [Test]
        public void EveryOtherLevel_HasNoPlatformsOrSnow()
        {
            foreach (string path in Directory.GetFiles("Assets/_Project/Data/Levels", "*.json"))
            {
                if (path.EndsWith("Sandbox_SnowInn_Snow_01.json", StringComparison.Ordinal)
                    || path.EndsWith("Sandbox_Platform_01.json", StringComparison.Ordinal) || Path.GetFileName(path).StartsWith("Level_C6_", StringComparison.Ordinal)
                    || Path.GetFileName(path).StartsWith("Sandbox_Opera_", StringComparison.Ordinal)
                    || Path.GetFileName(path).StartsWith("Level_C7_", StringComparison.Ordinal)) continue; // ch6 levels use it; ch7 fly bars, locker door
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                if (!level.HasWater) // Ch6 P2 §9: the water sandbox's float is a platform
                    Assert.IsFalse(level.HasPlatforms, path);
                Assert.IsFalse(level.HasSnow, path);
            }
        }

        [Test]
        public void UnknownKeys_NameTheLevel()
        {
            AssertInvalid(With(Snow, @"""fillSeconds"": 3,", @"""fillSeconds"": 3, ""colour"": 1,"), "Sandbox_SnowInn_Snow_01");
            AssertInvalid(With(Snow, @"""speed"": 1.0 }", @"""speed"": 1.0, ""height"": 2 }"), "Sandbox_SnowInn_Snow_01");
            AssertInvalid(With(Snow, @"""socket"": ""Socket_E_01"" }", @"""socket"": ""Socket_E_01"", ""rate"": 1 }"), "Sandbox_SnowInn_Snow_01");
        }

        [Test]
        public void SourceRules()
        {
            AssertInvalid(With(Snow, @"""socket"": ""Socket_E_01""", @"""socket"": ""Socket_Nope"""), "is not a door of room 'Room_E'");
            AssertInvalid(With(Snow, @"{ ""id"": ""Snow_E_1"", ""socket"": ""Socket_E_01"" }",
                @"{ ""id"": ""Snow_E_1"", ""socket"": ""Socket_E_01"" }, { ""id"": ""Snow_E_2"", ""socket"": ""Socket_E_01"" }"),
                "already has a snow source");
            AssertInvalid(With(Snow, @"""snowSources"": [", @"""gravity"": { ""x"": 1, ""y"": 0, ""z"": 0 }, ""snowSources"": ["),
                "need gravity -Y");
        }

        [Test]
        public void BucketRules()
        {
            AssertInvalid(With(Snow, @"""y"": 3.6, ""z"": -2.5 }", @"""y"": 2.5, ""z"": -2.5 }"), BucketPrefix + "a full bucket must hang");
            AssertInvalid(With(Snow, @"""fillSeconds"": 3,", @"""fillSeconds"": 0.1,"), BucketPrefix + "fillSeconds");
            AssertInvalid(With(Snow, @"""platform"": ""Plat_A_1""", @"""platform"": ""Plat_Nope"""), "is not a platform of room 'Room_A'");
            AssertInvalid(With(Snow, @"""from"": [ ""Socket_A_01"" ]", @"""from"": [ ""Socket_A_02"" ]"), "can never get snow");
            AssertInvalid(With(Snow, @"""from"": [ ""Socket_A_01"" ]", @"""from"": [ ""Socket_Nope"" ]"), "is not a door of room 'Room_A'");
            AssertInvalid(With(Snow, @"""lever"": { ""x"": -4.4, ""y"": 2.9, ""z"": 2.75 }", @"""lever"": { ""x"": -2.5, ""y"": 2.9, ""z"": 2.75 }"),
                "hangs over the path of platform 'Plat_A_1'");
            AssertInvalid(With(Snow, @"""lever"": { ""x"": -4.4, ""y"": 2.9, ""z"": 2.75 }", @"""lever"": { ""x"": -4.4, ""y"": 1.5, ""z"": 2.75 }"),
                "never a foothold");
        }

        [Test]
        public void PlatformRules()
        {
            AssertInvalid(With(Snow, @"""stops"": [ 0, 1.8 ], ""speed"": 1.0 }", @"""stops"": [ 0, 0.02 ], ""speed"": 1.0 }"), "stops must increase");
            AssertInvalid(With(Snow, @"""stops"": [ 0, 1.8 ], ""speed"": 1.0 }", @"""stops"": [ 0, 1.4, 2 ], ""speed"": 1.0 }"), "needs exactly 2 stops");
            AssertInvalid(With(Snow, @"""z"": 2.75 }, ""size"": { ""x"": 2.5", @"""z"": 3.5 }, ""size"": { ""x"": 2.5"), "its path overlaps fixture 'Ledge_A'");
            AssertInvalid(With(Snow, @"""speed"": 1.0 }", @"""speed"": 9 }"), "speed");
            AssertInvalid(With(Snow, @"""axis"": ""Y""", @"""axis"": ""W"""), "axis 'W'");
            AssertInvalid(With(Platforms, @"""position"": { ""x"": -3, ""y"": 0, ""z"": -3.5 }", @"""position"": { ""x"": 3, ""y"": 0.1, ""z"": 2 }"),
                "overlaps box 'Box_P_1'");
            AssertInvalid(With(Platforms, @"""drivenBy"": ""Plate_P_1""", @"""drivenBy"": ""Plate_Nope"""), "is not a plate, light sensor or item slot");
        }

        // ---------------------------------------------------------------- checkpoint

        [Test]
        public void Snapshot_RoundTrip_StillVersion4_AndOlderFilesLoad()
        {
            var snapshot = new WorldSnapshot { levelId = "Sandbox_SnowInn_Snow_01" };
            snapshot.RecordPlatforms(new[] { new WorldSnapshot.PlatformData { id = "Plat_A_1", roomId = "Room_A", stop = 1 } });
            snapshot.RecordSnowBuckets(new[] { new WorldSnapshot.SnowBucketData { id = "Bucket_A_1", roomId = "Room_A", fill = 0.5f } });
            WorldSnapshot back = WorldSnapshot.FromJson(snapshot.ToJson());
            Assert.AreEqual(4, back.version);
            Assert.AreEqual(1, back.platforms[0].stop);
            Assert.AreEqual(0.5f, back.snowBuckets[0].fill);
            Assert.DoesNotThrow(() => back.ValidateMechanics(LevelLayout.FromJson(Snow)));

            WorldSnapshot old = WorldSnapshot.FromJson("{\"version\":4,\"levelId\":\"Sandbox_SnowInn_Snow_01\"}");
            CollectionAssert.IsEmpty(old.platforms);
            CollectionAssert.IsEmpty(old.snowBuckets);
        }

        [Test]
        public void Snapshot_ValidateMechanics_Rejects()
        {
            LevelLayout level = LevelLayout.FromJson(Snow);
            void Rejects(Action<WorldSnapshot> fill, string part)
            {
                var s = new WorldSnapshot();
                fill(s);
                var e = Assert.Throws<FormatException>(() => s.ValidateMechanics(level));
                StringAssert.Contains(part, e.Message);
            }
            Rejects(s => s.RecordPlatforms(new[] { new WorldSnapshot.PlatformData { id = "Plat_Nope", roomId = "Room_A" } }), "unknown platform 'Plat_Nope'");
            Rejects(s => s.RecordPlatforms(new[] { new WorldSnapshot.PlatformData { id = "Plat_A_1", roomId = "Room_E" } }), "in room 'Room_E'");
            Rejects(s => s.RecordPlatforms(new[] { new WorldSnapshot.PlatformData { id = "Plat_A_1", roomId = "Room_A", stop = 2 } }), "on stop 2");
            Rejects(s => s.RecordSnowBuckets(new[] { new WorldSnapshot.SnowBucketData { id = "Bucket_Nope", roomId = "Room_A" } }), "unknown snow bucket");
            Rejects(s => s.RecordSnowBuckets(new[] { new WorldSnapshot.SnowBucketData { id = "Bucket_A_1", roomId = "Room_A", fill = 1.5f } }), "has fill");
        }
    }
}
