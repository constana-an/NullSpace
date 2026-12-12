using System;
using System.Collections.Generic;
using System.IO;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch6 P2 §9 water: the transfer state machine, reflections, drowned hatches, data validation, checkpoints.</summary>
    public class Ch6WaterTests
    {
        const string WaterPath = "Assets/_Project/Data/Levels/Sandbox_SnowInn_Water_01.json";
        const string A = "Pool_A", B = "Pool_B", V = "Valve_H", N = "Inlet_A";
        const string Room = "Level 'Sandbox_SnowInn_Water_01' room 'Room_H' ";

        static string Water => File.ReadAllText(WaterPath);

        static string With(string json, string from, string to)
        {
            Assert.AreEqual(1, json.Split(new[] { from }, StringSplitOptions.None).Length - 1, $"fixture text '{from}' must occur once");
            return json.Replace(from, to);
        }

        static void AssertInvalid(string from, string to, string expected)
        {
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(With(Water, from, to)));
            StringAssert.Contains(expected, ex.Message);
        }

        static WaterRules Make(bool inletOpen = false) => new WaterRules(
            new[] { new PoolLayout { id = A, fullLevel = 0.8f }, new PoolLayout { id = B, fullLevel = 1.2f }, new PoolLayout { id = "Still", fullLevel = 0.7f } },
            new[] { new PoolValveLayout { id = V, pools = new List<string> { A, B }, full = A, seconds = 4f } },
            new[] { new PoolInletLayout { id = N, pool = A, open = inletOpen } });

        static void Run(WaterRules rules, float seconds, Func<string, float, string> blocked = null)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds / 0.05f); i++) rules.Tick(0.05f, blocked);
        }

        // ---------------------------------------------------------------- transfer

        [Test]
        public void BothPoolsHoldAcrossShortFramesUntilContactClears()
        {
            WaterRules rules = Make();
            rules.Turn(V);
            rules.Tick(1.99f, null);
            float a = rules.Level(A), b = rules.Level(B);
            string Obstacle(string pool, float depth) => pool == B && depth >= .6f ? "player" : null;
            rules.Tick(.02f, Obstacle);
            rules.Tick(.004f, Obstacle);
            Assert.AreEqual("player", rules.BlockedBy(V));
            Assert.AreEqual(a, rules.Level(A));
            Assert.AreEqual(b, rules.Level(B));
            rules.Tick(.004f, (pool, depth) => null);
            Assert.IsNull(rules.BlockedBy(V));
            Assert.AreEqual(b + .0012f, rules.Level(B), 1e-6f);
        }

        [Test]
        public void Transfer_ConstantSpeed_BothLevels_AndRefusedWhileMoving()
        {
            WaterRules rules = Make();
            Assert.AreEqual(0.8f, rules.Level(A));
            Assert.AreEqual(0f, rules.Level(B));
            Assert.AreEqual(WaterRules.TurnResult.Turned, rules.Turn(V));
            Assert.IsTrue(rules.IsMoving(V) && rules.AnyMoving);
            Assert.IsTrue(rules.IsFilling(B), "floats follow the target at once");
            Run(rules, 1f);
            Assert.AreEqual(0.6f, rules.Level(A), 1e-3f);
            Assert.AreEqual(0.3f, rules.Level(B), 1e-3f);
            Assert.AreEqual(WaterRules.TurnResult.Refused, rules.Turn(V));
            Assert.AreEqual(B, rules.FullPool(V), "a refused turn changes nothing");
            Run(rules, 2.9f);
            Assert.IsTrue(rules.IsMoving(V));
            Run(rules, 0.2f);
            Assert.IsFalse(rules.AnyMoving);
            Assert.AreEqual(0f, rules.Level(A));
            Assert.AreEqual(1.2f, rules.Level(B));
            Assert.AreEqual(WaterRules.TurnResult.Turned, rules.Turn(V), "and back");
            Assert.AreEqual(WaterRules.TurnResult.Unknown, rules.Turn("Nope"));
        }

        [Test]
        public void Transfer_Waits_ThenResumes_OrTurnsBack()
        {
            WaterRules rules = Make();
            rules.Turn(V);
            string In(string pool, float level) => pool == B && level > 0.6f ? "player" : null;
            Run(rules, 4f, In);
            Assert.AreEqual("player", rules.BlockedBy(V));
            Assert.That(rules.Level(B), Is.InRange(0.55f, 0.6f), "never past the depth it was refused at");
            float a = rules.Level(A);
            Run(rules, 1f, In);
            Assert.AreEqual(a, rules.Level(A), "the other pool waits too");
            Assert.IsTrue(rules.CanTurn(V), "a waiting transfer can be sent back");
            Run(rules, 3f);
            Assert.IsNull(rules.BlockedBy(V));
            Assert.IsTrue(rules.IsFull(B), "resumes once clear");

            rules = Make();
            rules.Turn(V);
            Run(rules, 3f, In);
            Assert.AreEqual(WaterRules.TurnResult.Turned, rules.Turn(V));
            Run(rules, 4f, In);
            Assert.IsTrue(rules.IsFull(A), "turned back");
        }

        [Test]
        public void Depths_SubmergedAndDeep()
        {
            Assert.IsFalse(WaterRules.Submerges(0f));
            Assert.IsFalse(WaterRules.Submerges(LevelLayout.SubmergedDepth));
            Assert.IsTrue(WaterRules.Submerges(0.06f));
            Assert.IsFalse(WaterRules.IsDeep(LevelLayout.DeepWaterDepth));
            Assert.IsTrue(WaterRules.IsDeep(0.61f));
            Assert.AreEqual(0f, WaterSystem.SolidHeight(0.6f));
            Assert.AreEqual(0.75f, WaterSystem.SolidHeight(0.8f), 1e-5f);
        }

        [Test]
        public void Calm_NeedsFullStillWater_AndAClosedInletFor1500ms()
        {
            WaterRules rules = Make(inletOpen: true);
            Assert.IsTrue(rules.IsCalm("Still"), "a pool without a valve is full and calm from the start");
            Assert.IsFalse(rules.IsCalm(A), "rippling");
            Assert.IsTrue(rules.Toggle(N));
            Run(rules, 1.4f);
            Assert.IsFalse(rules.IsCalm(A), "ripples dying down");
            Run(rules, 0.2f);
            Assert.IsTrue(rules.IsCalm(A));
            rules.Toggle(N);
            Assert.IsFalse(rules.IsCalm(A), "ripples at once");
            rules.Toggle(N);
            Run(rules, 1.6f);
            rules.Turn(V);
            Assert.IsFalse(rules.IsCalm(A));
            Run(rules, 4.1f);
            Assert.IsFalse(rules.IsCalm(A), "empty");
            Assert.IsFalse(rules.IsCalm(B), "just filled");
            Run(rules, 1.6f);
            Assert.IsTrue(rules.IsCalm(B));
        }

        [Test]
        public void Snapshot_RoundTrips_MidTransfer_AndNullIsLevelStart()
        {
            WaterRules rules = Make(inletOpen: true);
            rules.Turn(V);
            rules.Toggle(N);
            Run(rules, 1f);
            WaterRules.State state = rules.Snapshot();
            Run(rules, 4f);
            rules.Toggle(N);
            rules.Restore(state);
            Assert.AreEqual(0.3f, rules.Level(B), 1e-3f, "the real progress, not a snap to the target");
            Assert.IsTrue(rules.IsMoving(V));
            Assert.IsFalse(rules.IsOpen(N));
            Run(rules, 3.1f);
            Assert.IsTrue(rules.IsFull(B), "the transfer goes on");
            rules.Restore(null);
            Assert.IsTrue(rules.IsFull(A) && rules.IsOpen(N), "level start");
            rules.Toggle(N);
            rules.Turn(V);
            rules.Reset(id => false);
            Assert.IsTrue(rules.IsMoving(V) && rules.IsOpen(N), "filtered reset: only the inlets");
        }

        // ---------------------------------------------------------------- reflection maths

        [Test]
        public void Reflection_VirtualEye_LiesOnTheReflectedRay()
        {
            var eye = new Vector3(1f, 2.5f, -2f);
            Vector3 direction = new Vector3(-3f, -1.2f, 0.7f).normalized;
            Assert.IsTrue(WaterReflection.TryHit(eye, direction, 0.8f, new Vector3(-3f, 0f, 0f), 2.5f, 3f, out Vector3 point, out float distance));
            Assert.AreEqual(0.8f, point.y, 1e-5f);
            Vector3 reflected = WaterReflection.Reflect(direction);
            Vector3 straight = WaterReflection.VirtualEye(eye, 0.8f) + reflected * distance;
            Assert.Less((straight - point).magnitude, 1e-4f, "eye → water → door is the straight line from the mirrored eye");
            Assert.Greater(reflected.y, 0f);
        }

        [Test]
        public void Reflection_Misses()
        {
            var down = new Vector3(0f, -1f, 0f);
            bool Hit(Vector3 eye, Vector3 dir) => WaterReflection.TryHit(eye, dir, 0.8f, Vector3.zero, 1f, 1f, out _, out _);
            Assert.IsTrue(Hit(new Vector3(0.9f, 2f, 0.9f), down));
            Assert.IsFalse(Hit(new Vector3(1.1f, 2f, 0f), down), "outside the pool");
            Assert.IsFalse(Hit(new Vector3(0f, 0.5f, 0f), down), "from under the surface");
            Assert.IsFalse(Hit(new Vector3(0f, 2f, 0f), Vector3.forward), "level");
            Assert.IsFalse(Hit(new Vector3(0f, 2f, 0f), Vector3.up), "looking up");
        }

        // ---------------------------------------------------------------- data

        [Test]
        public void Sandbox_Parses_AndOtherLevelsHaveNoWater()
        {
            LevelLayout level = LevelLayout.FromJson(Water);
            (RoomLayout room, PoolLayout pool) = level.FindPool(A);
            CollectionAssert.AreEqual(new[] { "Socket_H_01" }, LevelLayout.PoolHatches(room, pool));
            CollectionAssert.IsEmpty(LevelLayout.PoolHatches(room, level.FindPool(B).pool));
            Assert.AreEqual(A, level.FindPoolValve(V).valve.full);
            Assert.IsTrue(level.FindPoolInlet(N).inlet.open);
            foreach (string path in Directory.GetFiles("Assets/_Project/Data/Levels", "*.json"))
                if (!path.EndsWith("Sandbox_SnowInn_Water_01.json", StringComparison.Ordinal)
                    && !path.EndsWith("Sandbox_SnowInn_Acts_01.json", StringComparison.Ordinal) // Ch6 phase 2 §2: the frozen pool
                    && !Path.GetFileName(path).StartsWith("Level_C6_", StringComparison.Ordinal)) // ch6 levels
                    Assert.IsFalse(LevelLayout.FromJson(File.ReadAllText(path)).HasWater, path);
        }

        [Test]
        public void UnknownKeys_NameTheLevel()
        {
            AssertInvalid("\"fullLevel\": 0.8, \"floats\"", "\"depth\": 1, \"fullLevel\": 0.8, \"floats\"", "Level 'Sandbox_SnowInn_Water_01'");
            AssertInvalid("\"fullLevel\": 0.8, \"floats\"", "\"depth\": 1, \"fullLevel\": 0.8, \"floats\"", "pool 'Pool_B' has unknown key 'depth'");
            AssertInvalid("\"seconds\": 4", "\"time\": 4", "pool valve 'Valve_H' has unknown key 'time'");
            AssertInvalid("\"open\": true", "\"on\": true", "pool inlet 'Inlet_A' has unknown key 'on'");
        }

        [Test]
        public void Validation_NamesTheEntry()
        {
            AssertInvalid("\"fullLevel\": 0.8 },", "\"fullLevel\": 0.6 },", Room + "pool 'Pool_A': fullLevel 0.6 must be deeper than 0.6 m");
            AssertInvalid("\"id\": \"Inlet_A\"", "\"id\": \"Pool_A\"", "duplicate water id 'Pool_A'");
            AssertInvalid("\"center\": { \"x\": -5.5, \"y\": 0, \"z\": 0.5 }", "\"center\": { \"x\": -5.2, \"y\": 0, \"z\": 0.5 }", "pool 'Pool_A': overlaps fixture");
            AssertInvalid("\"size\": { \"x\": 5, \"y\": 0.9, \"z\": 7 }", "\"size\": { \"x\": 5, \"y\": 0.9, \"z\": 2 }", "hatch 'Socket_H_01' must lie completely inside the pool");
            AssertInvalid("\"seconds\": 4", "\"seconds\": 0.5", Room + "pool valve 'Valve_H': seconds 0.5 must be in [1, 30]");
            AssertInvalid("\"seconds\": 4", "\"seconds\": 2", "float 'Float_B' must be at least as fast as the water");
            AssertInvalid("\"full\": \"Pool_A\"", "\"full\": \"Pool_C\"", "full 'Pool_C' must be one of its two pools");
            AssertInvalid("\"full\": \"Pool_A\"", "\"full\": \"Pool_B\"", "float 'Float_B' must start at stop 1");
            AssertInvalid("\"pools\": [ \"Pool_A\", \"Pool_B\" ]", "\"pools\": [ \"Pool_A\", \"Pool_A\" ]", "exactly 2 different pools");
            AssertInvalid("\"y\": 0.9, \"z\": 2.5", "\"y\": 0.8, \"z\": 2.5", "must stay at least 0.1 m above the full surface");
            AssertInvalid("\"floats\": [ \"Float_B\" ]", "\"floats\": [ \"Float_C\" ]", "float 'Float_C' is not a platform");
            AssertInvalid("\"pool\": \"Pool_A\"", "\"pool\": \"Pool_C\"", Room + "pool inlet 'Inlet_A': pool 'Pool_C' is not a pool");
            AssertInvalid("\"x\": -3.6, \"y\": 1.3", "\"x\": -2.6, \"y\": 1.3", "must be over pool 'Pool_A'");
            AssertInvalid("\"z\": -6.6", "\"z\": -6.9", "must lie inside room 'Room_H'");
        }

        // ---------------------------------------------------------------- checkpoint

        static WorldSnapshot.PoolValveData Valve(string full = B, float progress = 1f, bool moving = false, string id = V, string room = "Room_H") =>
            new WorldSnapshot.PoolValveData { id = id, roomId = room, full = full, progress = progress, moving = moving };

        [Test]
        public void WorldSnapshot_RoundTrip_StillVersion4_AndOlderFilesLoad()
        {
            var snapshot = new WorldSnapshot { levelId = "Sandbox_SnowInn_Water_01" };
            snapshot.RecordWater(new[] { Valve(B, 0.25f, true) },
                new[] { new WorldSnapshot.PoolInletData { id = N, roomId = "Room_H", open = false } });
            WorldSnapshot back = WorldSnapshot.FromJson(snapshot.ToJson());
            Assert.AreEqual(4, back.version);
            Assert.AreEqual(B, back.poolValves[0].full);
            Assert.AreEqual(0.25f, back.poolValves[0].progress);
            Assert.IsTrue(back.poolValves[0].moving);
            Assert.IsFalse(back.poolInlets[0].open);
            Assert.DoesNotThrow(() => back.ValidateMechanics(LevelLayout.FromJson(Water)));
            WorldSnapshot old = WorldSnapshot.FromJson("{\"version\":4,\"levelId\":\"Sandbox_SnowInn_Water_01\"}");
            CollectionAssert.IsEmpty(old.poolValves);
            CollectionAssert.IsEmpty(old.poolInlets);
        }

        [Test]
        public void WorldSnapshot_ValidateMechanics_Rejects()
        {
            LevelLayout level = LevelLayout.FromJson(Water);
            void Rejects(WorldSnapshot.PoolValveData[] valves, string part)
            {
                var s = new WorldSnapshot();
                s.RecordWater(valves, null);
                StringAssert.Contains(part, Assert.Throws<FormatException>(() => s.ValidateMechanics(level)).Message);
            }
            Rejects(new[] { Valve(id: "Valve_Nope") }, "unknown pool valve 'Valve_Nope'");
            Rejects(new[] { Valve(room: "Room_U") }, "in room 'Room_U'");
            Rejects(new[] { Valve("Pool_C") }, "'Pool_C', which is not a pool of valve");
            Rejects(new[] { Valve(progress: 0.5f) }, "has progress");
            Rejects(new[] { Valve(progress: 1.5f, moving: true) }, "has progress");
            Rejects(new[] { Valve(), Valve() }, "twice");
            var inlets = new WorldSnapshot();
            inlets.RecordWater(null, new[] { new WorldSnapshot.PoolInletData { id = "Inlet_Nope", roomId = "Room_H" } });
            StringAssert.Contains("unknown pool inlet", Assert.Throws<FormatException>(() => inlets.ValidateMechanics(level)).Message);
        }
    }
}
