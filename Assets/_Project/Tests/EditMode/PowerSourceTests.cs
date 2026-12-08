using System;
using System.Collections.Generic;
using System.Reflection;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    public class PowerSourceTests
    {
        static void SetPressed(PressurePlate plate, bool pressed) =>
            typeof(PressurePlate).GetProperty(nameof(PressurePlate.IsPressed)).SetValue(plate, pressed);

        [Test]
        public void PressurePlate_ExposesSameIdentityTargetsAndState_AndPreservesBothEvents()
        {
            var go = new GameObject("PowerSourcePlate");
            try
            {
                var plate = go.AddComponent<PressurePlate>();
                plate.Configure("Plate_A", new[] { "Door_A", "Door_B" }, 1.6f, null);
                IPowerSource source = plate;
                Assert.AreEqual("Plate_A", source.Id);
                Assert.AreSame(plate.Powers, source.Powers);
                Assert.IsFalse(source.IsActive);
                SetPressed(plate, true);
                Assert.IsTrue(source.IsActive);
                int legacy = 0, active = 0;
                plate.Changed += (p, state) => { Assert.AreSame(plate, p); Assert.IsFalse(state); legacy++; };
                source.ActiveChanged += (p, state) => { Assert.AreSame(source, p); Assert.IsFalse(state); active++; };
                // No room/player means raw=false; a completed debounce causes exactly one release event.
                typeof(PressurePlate).GetField("m_Timer", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(plate, PressurePlateMath.Debounce);
                MethodInfo update = typeof(PressurePlate).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                update.Invoke(plate, null);
                update.Invoke(plate, null);
                Assert.AreEqual(1, legacy);
                Assert.AreEqual(1, active);
                Assert.AreEqual(plate.IsPressed, source.IsActive);
            }
            finally { Object.DestroyImmediate(go); }
        }

        sealed class TestSource : IPowerSource
        {
            public string Id => "SensorLater";
            public IReadOnlyList<string> Powers { get; } = new[] { "Controlled" };
            public bool IsActive { get; set; }
            public event Action<IPowerSource, bool> ActiveChanged { add { } remove { } }
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void RecomputePowered_PreservesPlateOrLogicAndAuthoredUncontrolledValues(bool first, bool second)
        {
            var go = new GameObject("PowerSourceManager");
            go.SetActive(false); // Do not run the scene-wiring Awake in this EditMode unit test.
            try
            {
                var manager = go.AddComponent<RoomGraphManager>();
                var a = go.AddComponent<PressurePlate>();
                var b = go.AddComponent<PressurePlate>();
                a.Configure("Plate_A", new[] { "Controlled" }, 1.6f, null);
                b.Configure("Plate_B", new[] { "Controlled" }, 1.6f, null);
                SetPressed(a, first);
                SetPressed(b, second);
                var room = new RoomLayout { roomId = "Room" };
                room.doors.Add(new DoorLayout { socketId = "Controlled", powered = true });
                room.doors.Add(new DoorLayout { socketId = "UncontrolledOn", powered = true });
                room.doors.Add(new DoorLayout { socketId = "UncontrolledOff", powered = false });
                var graph = RoomGraph.FromLayout(new LevelLayout { rooms = new List<RoomLayout> { room } });
                typeof(RoomGraphManager).GetProperty(nameof(RoomGraphManager.Graph)).SetValue(manager, graph);
                var sources = (List<IPowerSource>)typeof(RoomGraphManager)
                    .GetField("m_PowerSources", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(manager);
                sources.Add(a);
                sources.Add(b);
                MethodInfo recompute = typeof(RoomGraphManager).GetMethod("RecomputePowered", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                recompute.Invoke(manager, null);
                Assert.AreEqual(first || second, graph.IsPowered("Controlled"));
                Assert.IsTrue(graph.IsPowered("UncontrolledOn"));
                Assert.IsFalse(graph.IsPowered("UncontrolledOff"));
                string expectFirst = !first && second ? "B" : "A";
                Assert.AreEqual(expectFirst, manager.PoweredBy("Controlled"), "legacy Plate_ display prefix preserved; an active source first");
                CollectionAssert.AreEqual(expectFirst == "A" ? new[] { "A", "B" } : new[] { "B", "A" }, manager.PowerSources("Controlled"),
                    "every source of an OR-powered door is listed (playtest 2026-12-07, 403 ← 401 / 404)");
                int changed = 0;
                graph.PoweredChanged += (_, __) => changed++;
                recompute.Invoke(manager, null);
                Assert.AreEqual(0, changed, "unchanged plate states do not emit extra power changes");
                sources.Clear();
                sources.Add(new TestSource { IsActive = true });
                recompute.Invoke(manager, null);
                Assert.IsTrue(graph.IsPowered("Controlled"), "the aggregator accepts any IPowerSource");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
