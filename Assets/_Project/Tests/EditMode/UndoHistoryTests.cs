using System.Collections.Generic;
using System.Reflection;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class UndoHistoryTests
    {
        [Test]
        public void CapacityDropsOldest_AndPopsNewestFirst()
        {
            var history = new UndoHistory();
            for (int i = 0; i < 35; i++)
                history.Push(new UndoHistory.RestorePoint { Counters = new UndoHistory.ActionCounters(i, 0, 0, 0, 0) });
            Assert.AreEqual(32, history.Count);
            for (int i = 34; i >= 3; i--)
            {
                Assert.IsTrue(history.TryPop(out var point));
                Assert.AreEqual(i, point.Counters.Rotations);
            }
            Assert.IsFalse(history.TryPop(out var empty));
            Assert.IsNull(empty);
        }

        [Test]
        public void RequestResetDuringPlayKeepsHistory_ResetIsUndoable()
        {
            var go = new GameObject("UndoResetTest");
            try
            {
                var puzzle = go.AddComponent<PuzzleDirector>();
                var history = (UndoHistory)typeof(PuzzleDirector).GetField("m_Undo", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(puzzle);
                history.Push(new UndoHistory.RestorePoint());
                puzzle.RequestReset();
                Assert.AreEqual(1, puzzle.UndoDepth, "the history survives a Reset (the Reset itself is pushed on its black frame)");
                Assert.IsFalse(puzzle.CanUndo, "not while the reset is queued");
                Assert.IsTrue(puzzle.ResetPending);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void PoppedCountersRestoreEveryActionCount_WithoutRewindingTime()
        {
            var go = new GameObject("UndoCountersTest");
            try
            {
                var puzzle = go.AddComponent<PuzzleDirector>();
                var history = new UndoHistory();
                var restore = typeof(PuzzleDirector).GetMethod("RestoreCounters", BindingFlags.Instance | BindingFlags.NonPublic);
                history.Push(new UndoHistory.RestorePoint { Counters = new UndoHistory.ActionCounters(2, 3, 5, 7, 11) });
                restore.Invoke(puzzle, new object[] { new UndoHistory.ActionCounters(20, 30, 50, 70, 110) });
                typeof(PuzzleDirector).GetProperty("ElapsedSeconds").SetValue(puzzle, 42f);
                Assert.IsTrue(history.TryPop(out var point));
                restore.Invoke(puzzle, new object[] { point.Counters });
                Assert.AreEqual(2, puzzle.Rotations);
                Assert.AreEqual(3, puzzle.Connects);
                Assert.AreEqual(5, puzzle.Folds);
                Assert.AreEqual(7, puzzle.Cuts);
                Assert.AreEqual(11, puzzle.Traversals);
                Assert.AreEqual(42f, puzzle.ElapsedSeconds);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void GraphActionsCaptureBeforeMutation_AndSnapshotsRestoreFoldCutPowerDiscovery()
        {
            var room = new RoomLayout { roomId = "Room" };
            foreach (string id in new[] { "A", "B", "C", "D" })
                room.doors.Add(new DoorLayout { socketId = id, kind = DoorKinds.Fold, discovered = true });
            foreach (string id in new[] { "R1", "R2", "R3" })
                room.doors.Add(new DoorLayout { socketId = id, kind = DoorKinds.Reconfigurable, discovered = true });
            room.doors.Add(new DoorLayout { socketId = "CutA", kind = DoorKinds.Cut });
            room.doors.Add(new DoorLayout { socketId = "CutB", kind = DoorKinds.Cut });
            var layout = new LevelLayout { rooms = new List<RoomLayout> { room } };
            layout.cuts.Add(new ConnectionLayout { a = "CutA", b = "CutB" });
            RoomGraph graph = RoomGraph.FromLayout(layout);
            var history = new UndoHistory();
            graph.ActionApplying += kind => history.Push(new UndoHistory.RestorePoint { Kind = kind, Graph = graph.TakeSnapshot() });
            Assert.IsTrue(graph.Connect("R1", "R2").Succeeded);
            Assert.IsFalse(graph.Connect("R1", "R2").Succeeded);
            Assert.IsTrue(graph.Fold("A", "B").Succeeded);
            Assert.IsTrue(graph.Fold("C", "D").Succeeded); // evicts A-B
            Assert.AreEqual(CutRejection.None, graph.Cut("CutA"));
            Assert.AreEqual(CutRejection.AlreadyCut, graph.Cut("CutB"));
            Assert.AreEqual(4, history.Count, "rejections do not record an action");
            graph.SetPowered("R1", false);
            graph.Discover("CutA");
            Assert.IsTrue(history.TryPop(out var cut));
            Assert.AreEqual("cut", cut.Kind);
            graph.Restore(cut.Graph);
            Assert.IsFalse(graph.IsCut("CutA"));
            Assert.IsTrue(graph.IsSealed("CutB"));
            Assert.IsTrue(graph.IsPowered("R1"));
            Assert.IsFalse(graph.Socket("CutA").IsDiscovered);
            Assert.IsTrue(history.TryPop(out var fold));
            graph.Restore(fold.Graph);
            Assert.AreEqual("B", graph.PartnerOf("A"));
            Assert.IsTrue(graph.IsSealed("C"));
            Assert.AreEqual(1, graph.ActiveFolds.Count);
        }
    }
}
