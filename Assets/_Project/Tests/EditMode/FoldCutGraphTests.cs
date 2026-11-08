using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class FoldCutGraphTests
    {
        // Graph tests bypass geometry validation; layout validation has its own physically adjacent pairs.
        static RoomGraph Graph(int limit = 1, params string[] initial)
        {
            var room = new RoomLayout { roomId = "Room", size = new Vector3(24f, 8f, 24f) };
            foreach (string id in new[] { "A", "B", "C", "D", "E", "F", "G", "H" })
                room.doors.Add(new DoorLayout { socketId = id, wall = "North", kind = DoorKinds.Fold, discovered = true });
            room.doors.Add(new DoorLayout { socketId = "Red1", wall = "South", kind = DoorKinds.Reconfigurable, discovered = true });
            room.doors.Add(new DoorLayout { socketId = "Red2", wall = "South", kind = DoorKinds.Reconfigurable, discovered = true });
            room.doors.Add(new DoorLayout { socketId = "Fixed", wall = "South" });
            room.doors.Add(new DoorLayout { socketId = "Cut1", wall = "East", kind = DoorKinds.Cut });
            room.doors.Add(new DoorLayout { socketId = "Cut2", wall = "West", kind = DoorKinds.Cut });
            var level = new LevelLayout { maxActiveFolds = limit, rooms = new List<RoomLayout> { room } };
            for (int i = 0; i < initial.Length; i += 2)
                level.connections.Add(new ConnectionLayout { a = initial[i], b = initial[i + 1] });
            level.cuts.Add(new ConnectionLayout { a = "Cut1", b = "Cut2" });
            return RoomGraph.FromLayout(level);
        }

        static DoorConnection Edge(string a, string b) => new DoorConnection(a, b);
        static DoorConnection[] Edges(RoomGraph g) => g.Connections.ToArray();

        [Test]
        public void InitialFolds_PreserveJsonOrder_AndSocketKinds()
        {
            RoomGraph g = Graph(2, "C", "D", "A", "B");
            Assert.AreEqual(2, g.MaxActiveFolds);
            CollectionAssert.AreEqual(new[] { Edge("C", "D"), Edge("A", "B") }, g.ActiveFolds);
            Assert.AreEqual(SocketKind.Fold, g.Socket("A").Kind);
            Assert.AreEqual(SocketKind.Cut, g.Socket("Cut1").Kind);
            Assert.AreEqual(SocketKind.Fixed, g.Socket("Fixed").Kind);
            Assert.AreEqual(SocketKind.Reconfigurable, g.Socket("Red1").Kind);
            Assert.IsTrue(g.Socket("Red1").IsReconfigurable);
            Assert.IsFalse(g.Socket("A").IsReconfigurable);
        }

        [TestCase("A", "A", FoldRejection.SameSocket)]
        [TestCase("Missing", "A", FoldRejection.UnknownSocket)]
        [TestCase(null, "A", FoldRejection.UnknownSocket)]
        [TestCase("Red1", "A", FoldRejection.NotFoldPanel)]
        [TestCase("A", "Fixed", FoldRejection.NotFoldPanel)]
        [TestCase("A", "Cut1", FoldRejection.NotFoldPanel)]
        [TestCase("A", "B", FoldRejection.AlreadyFolded)]
        public void InvalidFold_IsAtomicAndSilent(string a, string b, FoldRejection rejection)
        {
            RoomGraph g = Graph(1, "A", "B");
            DoorConnection[] before = Edges(g);
            int events = 0;
            g.FoldsChanged += _ => events++;
            g.ConnectionsChanged += _ => events++;
            Assert.AreEqual(rejection, g.CheckFold(a, b, null));
            FoldResult result = g.Fold(a, b, null);
            Assert.AreEqual(rejection, result.Rejection);
            Assert.IsFalse(result.Succeeded);
            CollectionAssert.AreEquivalent(before, Edges(g));
            CollectionAssert.AreEqual(new[] { Edge("A", "B") }, g.ActiveFolds);
            Assert.AreEqual(0, events);
        }

        [Test]
        public void Fold_RequiresBothDiscovered_IgnoresSocketType()
        {
            // Build one undiscovered end; folding ignores the SocketType used by CONNECT.
            var room = new RoomLayout { roomId = "R" };
            room.doors.Add(new DoorLayout { socketId = "A", kind = DoorKinds.Fold, discovered = true, type = "One" });
            room.doors.Add(new DoorLayout { socketId = "B", kind = DoorKinds.Fold, type = "Two" });
            RoomGraph g = RoomGraph.FromLayout(new LevelLayout { rooms = new List<RoomLayout> { room } });
            Assert.AreEqual(FoldRejection.NotDiscovered, g.Fold("A", "B").Rejection);
            Assert.AreEqual(FoldRejection.NotDiscovered, g.Fold("B", "A").Rejection);
            g.Discover("B");
            Assert.IsTrue(g.Fold("A", "B").Succeeded, "same-room folds and different SocketTypes are allowed");
            Assert.IsTrue(g.IsTraversable("A"));
        }

        [Test]
        public void Fold_ReplacesBothEnds_BeforeConsideringLimit_AndRaisesBothEvents()
        {
            RoomGraph g = Graph(2, "A", "B", "C", "D");
            FoldResult observed = null;
            ConnectResult connection = null;
            int folds = 0, connections = 0;
            g.FoldsChanged += r => { observed = r; folds++; Assert.AreEqual("C", g.PartnerOf("A")); };
            g.ConnectionsChanged += r => { connection = r; connections++; };
            var plan = g.PlanFold("A", "C");
            CollectionAssert.AreEqual(new[] { Edge("A", "B"), Edge("C", "D") }, plan);
            Assert.AreEqual("B", g.PartnerOf("A"), "planning is read-only");
            var checkedSockets = new List<string>();
            FoldResult result = g.Fold("A", "C", id => { checkedSockets.Add(id); return false; });
            Assert.IsTrue(result.Succeeded);
            Assert.AreSame(result, observed);
            Assert.AreEqual(1, folds);
            Assert.AreEqual(1, connections);
            CollectionAssert.AreEqual(plan, result.Unfolded);
            CollectionAssert.AreEquivalent(new[] { "B", "D" }, checkedSockets);
            CollectionAssert.AreEquivalent(new[] { "B", "D" }, connection.NewlySealed);
            CollectionAssert.AreEqual(plan, connection.Removed);
            Assert.AreEqual(result.Added, connection.Added);
            CollectionAssert.AreEqual(new[] { Edge("A", "C") }, g.ActiveFolds);
            Assert.IsTrue(g.IsSealed("B"));
            Assert.IsTrue(g.IsSealed("D"));
        }

        [TestCase(1)]
        [TestCase(2)]
        public void Fold_AtLimit_UnfoldsOldest(int limit)
        {
            RoomGraph g = Graph(limit, "A", "B");
            if (limit == 2) g.Fold("C", "D");
            var result = g.Fold("E", "F");
            CollectionAssert.AreEqual(new[] { Edge("A", "B") }, result.Unfolded);
            Assert.IsTrue(g.IsSealed("A"));
            Assert.IsTrue(g.IsSealed("B"));
            Assert.AreEqual(limit, g.ActiveFolds.Count);
            Assert.AreEqual(Edge("E", "F"), g.ActiveFolds[limit - 1]);
            if (limit == 2) Assert.AreEqual(Edge("C", "D"), g.ActiveFolds[0]);
        }

        [Test]
        public void ReplacingNewerFold_DoesNotEvictUnrelatedOldestFold()
        {
            RoomGraph g = Graph(2, "A", "B", "C", "D");
            Assert.IsTrue(g.Fold("C", "E", id => id == "A" || id == "B" || id == "C").Succeeded);
            CollectionAssert.AreEqual(new[] { Edge("A", "B"), Edge("C", "E") }, g.ActiveFolds);
        }

        [TestCase("A", "E", "F")]
        [TestCase("B", "E", "F")]
        [TestCase("B", "A", "E")]
        [TestCase("D", "A", "C")]
        public void OccupiedSocketToBeSealed_RejectsWithoutMutation(string occupied, string a, string b)
        {
            RoomGraph g = Graph(2, "A", "B", "C", "D");
            DoorConnection[] before = Edges(g), order = g.ActiveFolds.ToArray();
            int events = 0;
            g.FoldsChanged += _ => events++;
            g.ConnectionsChanged += _ => events++;
            Assert.AreEqual(FoldRejection.Occupied, g.CheckFold(a, b, id => id == occupied));
            Assert.AreEqual(FoldRejection.Occupied, g.Fold(a, b, id => id == occupied).Rejection);
            CollectionAssert.AreEquivalent(before, Edges(g));
            CollectionAssert.AreEqual(order, g.ActiveFolds);
            Assert.AreEqual(0, events);
        }

        [TestCase("A", "Red1")]
        [TestCase("Red1", "A")]
        [TestCase("Cut1", "Red1")]
        [TestCase("Red1", "Cut1")]
        public void Connect_RejectsFoldAndCutEnds_WithoutChangingTheirEdges(string a, string b)
        {
            RoomGraph g = Graph(1, "A", "B");
            g.DiscoverRoom("Room");
            g.Cut("Cut1");
            var before = Edges(g);
            Assert.AreEqual(ConnectRejection.NotReconfigurable, g.CheckConnect(a, b));
            Assert.IsFalse(g.Connect(a, b).Succeeded);
            CollectionAssert.AreEquivalent(before, Edges(g));
        }

        [TestCase("Missing", CutRejection.UnknownSocket)]
        [TestCase("A", CutRejection.NotCutPanel)]
        [TestCase("Red1", CutRejection.NotCutPanel)]
        public void Cut_RejectsUnknownAndNonCutSockets(string id, CutRejection expected)
        {
            RoomGraph g = Graph();
            int events = 0;
            g.CutsChanged += (_, __) => events++;
            Assert.AreEqual(expected, g.Cut(id));
            Assert.IsEmpty(Edges(g));
            Assert.AreEqual(0, events);
        }

        [TestCase("A")]
        [TestCase("Cut1")]
        public void Connect_CannotBreakAFoldOrCutPartner_EvenInAnUnvalidatedGraph(string partner)
        {
            RoomGraph g = Graph(1, "Red1", partner);
            DoorConnection[] before = Edges(g);
            Assert.AreEqual(ConnectRejection.PartnerFixed, g.CheckConnect("Red1", "Red2"));
            Assert.AreEqual(ConnectRejection.PartnerFixed, g.Connect("Red1", "Red2").Rejection);
            CollectionAssert.AreEquivalent(before, Edges(g));
        }

        [Test]
        public void Cut_OpensBothEnds_AsPhysicalEdge_AndOnlyEmitsOnce()
        {
            RoomGraph g = Graph();
            Assert.AreEqual("Cut2", g.CutPartnerOf("Cut1"));
            Assert.AreEqual("Cut1", g.CutPartnerOf("Cut2"));
            Assert.IsNull(g.CutPartnerOf("A"));
            Assert.IsNull(g.CutPartnerOf(null));
            Assert.IsNull(g.PartnerOf("Cut1"));
            Assert.IsFalse(g.IsCut("Cut1"));
            Assert.IsFalse(g.IsPhysical("Cut2"));
            int events = 0;
            g.CutsChanged += (a, b) => { events++; Assert.AreEqual("Cut2", a); Assert.AreEqual("Cut1", b); };
            Assert.AreEqual(CutRejection.None, g.Cut("Cut2"));
            Assert.IsTrue(g.IsCut("Cut1"));
            Assert.IsTrue(g.IsCut("Cut2"));
            Assert.IsTrue(g.IsPhysical("Cut1"));
            Assert.IsTrue(g.IsPhysical("Cut2"));
            Assert.IsTrue(g.IsTraversable("Cut1"));
            Assert.AreEqual("Cut2", g.PartnerOf("Cut1"));
            Assert.AreEqual("Cut1", g.PartnerOf("Cut2"));
            Assert.AreEqual(CutRejection.AlreadyCut, g.Cut("Cut1"));
            Assert.AreEqual(CutRejection.AlreadyCut, g.Cut("Cut2"));
            Assert.AreEqual(1, events);
            Assert.IsFalse(g.IsPhysical("A"));
            Assert.IsFalse(g.IsPhysical(null));
        }

        [Test]
        public void SnapshotRestore_CapturesFoldOrderCutSetDiscoveryAndPower_WithoutAliasing()
        {
            RoomGraph g = Graph(2, "C", "D", "A", "B");
            RoomGraph.Snapshot sealedSnapshot = g.TakeSnapshot();
            g.Cut("Cut1");
            g.Discover("Cut1");
            g.SetPowered("Red1", false);
            RoomGraph.Snapshot openSnapshot = g.TakeSnapshot();
            g.Fold("E", "F");
            g.Restore(sealedSnapshot);
            Assert.IsFalse(g.IsCut("Cut1"));
            Assert.IsFalse(g.IsPhysical("Cut2"));
            Assert.IsNull(g.PartnerOf("Cut1"));
            Assert.IsFalse(g.Socket("Cut1").IsDiscovered);
            Assert.IsTrue(g.IsPowered("Red1"));
            CollectionAssert.AreEqual(new[] { Edge("C", "D"), Edge("A", "B") }, g.ActiveFolds);
            g.Fold("G", "H");
            Assert.IsTrue(g.IsSealed("C"), "restored creation order controls the next eviction");
            g.Restore(openSnapshot);
            Assert.IsTrue(g.IsPhysical("Cut1"));
            Assert.AreEqual("Cut1", g.PartnerOf("Cut2"));
            Assert.IsTrue(g.Socket("Cut1").IsDiscovered);
            Assert.IsFalse(g.IsPowered("Red1"));
            CollectionAssert.AreEqual(new[] { Edge("C", "D"), Edge("A", "B") }, g.ActiveFolds);
            g.Restore(sealedSnapshot);
            Assert.IsFalse(g.IsCut("Cut2"));
        }
    }
}
