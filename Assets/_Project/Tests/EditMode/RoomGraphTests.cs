using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// RoomGraph (GDD 7.6) with v1.1 replace semantics. Sandbox_Connect_01: A_01↔C_01, A_02↔D_02, A_03↔B_01 (Fixed);
    /// B_02, C_02, D_01, D_03 sealed. A_03 and B_01 are Fixed, everything else Reconfigurable.
    /// </summary>
    public class RoomGraphTests
    {
        const string ConnectJson = LevelSceneGenerator.LevelsFolder + "/Sandbox_Connect_01.json";

        static LevelLayout Level() => LevelLayout.FromJson(File.ReadAllText(ConnectJson));

        static RoomGraph DiscoveredGraph(LevelLayout level = null)
        {
            RoomGraph graph = RoomGraph.FromLayout(level ?? Level());
            foreach (RoomNode room in graph.Rooms) graph.DiscoverRoom(room.RoomId);
            return graph;
        }

        static string[] Edges(RoomGraph graph) =>
            graph.Connections.Select(c => string.CompareOrdinal(c.SourceSocketId, c.TargetSocketId) < 0
                ? $"{c.SourceSocketId}|{c.TargetSocketId}" : $"{c.TargetSocketId}|{c.SourceSocketId}").OrderBy(e => e).ToArray();

        [Test]
        public void FromLayout_BuildsNodesSocketsAndInitialEdges()
        {
            RoomGraph graph = RoomGraph.FromLayout(Level());

            Assert.AreEqual(4, graph.Rooms.Count);
            Assert.AreEqual(10, graph.Sockets.Count);
            CollectionAssert.AreEquivalent(new[] { "Socket_B_01", "Socket_B_02" }, graph.Room("Room_B").SocketIds);
            Assert.AreEqual("Socket_C_01", graph.PartnerOf("Socket_A_01"));
            Assert.AreEqual("Socket_A_01", graph.PartnerOf("Socket_C_01"), "edges are bidirectional");
            Assert.IsTrue(graph.IsSealed("Socket_B_02"));
            Assert.IsFalse(graph.Socket("Socket_A_03").IsReconfigurable);
            Assert.AreEqual("Room_D", graph.Socket("Socket_D_01").RoomId);
            Assert.AreEqual(3, graph.Connections.Count());
        }

        [Test]
        public void Connect_ReplacesSourceEdge_OldPartnerIsSealed()
        {
            RoomGraph graph = DiscoveredGraph();
            ConnectResult changed = null;
            graph.ConnectionsChanged += r => changed = r;

            ConnectResult result = graph.Connect("Socket_A_01", "Socket_D_01");

            Assert.IsTrue(result.Succeeded);
            Assert.AreSame(result, changed);
            Assert.AreEqual("Socket_D_01", graph.PartnerOf("Socket_A_01"));
            Assert.AreEqual("Socket_A_01", graph.PartnerOf("Socket_D_01"));
            Assert.IsTrue(graph.IsSealed("Socket_C_01"), "old partner sealed (replace, not swap)");
            CollectionAssert.AreEqual(new[] { "Socket_C_01" }, result.NewlySealed);
            Assert.AreEqual(1, result.Removed.Count);
            Assert.AreEqual(new DoorConnection("Socket_C_01", "Socket_A_01"), result.Removed[0]);
        }

        [Test]
        public void Connect_BothEndsBusy_BothOldPartnersSealed()
        {
            RoomGraph graph = DiscoveredGraph();

            // Two doors of the same room may be connected to each other.
            ConnectResult result = graph.Connect("Socket_A_01", "Socket_A_02");

            Assert.IsTrue(result.Succeeded);
            CollectionAssert.AreEquivalent(new[] { "Socket_C_01", "Socket_D_02" }, result.NewlySealed);
            Assert.AreEqual(2, result.Removed.Count);
            CollectionAssert.AreEquivalent(new[] { "Socket_A_01|Socket_A_02", "Socket_A_03|Socket_B_01" }, Edges(graph));
        }

        [Test]
        public void Connect_ToOwnPartnersPartner_LeavesNoDanglingEdge()
        {
            RoomGraph graph = DiscoveredGraph();
            // C_01's partner is A_01; connecting C_01 to D_02 (partner A_02) seals A_01 and A_02.
            ConnectResult result = graph.Connect("Socket_C_01", "Socket_D_02");

            Assert.IsTrue(result.Succeeded);
            Assert.IsTrue(graph.IsSealed("Socket_A_01"));
            Assert.IsTrue(graph.IsSealed("Socket_A_02"));
            foreach (DoorConnection c in graph.Connections)
            {
                Assert.AreEqual(c.TargetSocketId, graph.PartnerOf(c.SourceSocketId), $"{c} consistent");
                Assert.AreEqual(c.SourceSocketId, graph.PartnerOf(c.TargetSocketId), $"{c} consistent");
            }
        }

        static IEnumerable<TestCaseData> IllegalConnections()
        {
            yield return new TestCaseData("Socket_A_03", "Socket_B_02", ConnectRejection.NotReconfigurable).SetName("FixedSource");
            yield return new TestCaseData("Socket_B_02", "Socket_B_01", ConnectRejection.NotReconfigurable).SetName("FixedTarget");
            yield return new TestCaseData("Socket_B_02", "Socket_B_02", ConnectRejection.SameSocket).SetName("Self");
            yield return new TestCaseData("Socket_B_02", "Socket_Z_99", ConnectRejection.UnknownSocket).SetName("Unknown");
            yield return new TestCaseData("Socket_A_01", "Socket_C_01", ConnectRejection.AlreadyConnected).SetName("AlreadyConnected");
        }

        [TestCaseSource(nameof(IllegalConnections))]
        public void IllegalConnect_IsRejectedAndChangesNothing(string source, string target, ConnectRejection expected)
        {
            RoomGraph graph = DiscoveredGraph();
            string[] before = Edges(graph);
            bool raised = false;
            graph.ConnectionsChanged += _ => raised = true;

            ConnectResult result = graph.Connect(source, target);

            Assert.AreEqual(expected, result.Rejection);
            Assert.IsFalse(result.Succeeded);
            CollectionAssert.AreEqual(before, Edges(graph));
            Assert.IsFalse(raised);
        }

        [Test]
        public void UndiscoveredTarget_IsRejected()
        {
            RoomGraph graph = RoomGraph.FromLayout(Level());
            graph.DiscoverRoom("Room_A");

            Assert.AreEqual(ConnectRejection.NotDiscovered, graph.Connect("Socket_A_01", "Socket_D_01").Rejection);
            Assert.AreEqual("Socket_C_01", graph.PartnerOf("Socket_A_01"));

            Assert.IsTrue(graph.Discover("Socket_D_01"));
            Assert.IsFalse(graph.Discover("Socket_D_01"), "already discovered");
            Assert.IsTrue(graph.Connect("Socket_A_01", "Socket_D_01").Succeeded);
        }

        [Test]
        public void DisabledOrIncompatibleType_IsRejected()
        {
            LevelLayout level = Level();
            level.rooms.Single(r => r.roomId == "Room_D").doors.Single(d => d.socketId == "Socket_D_03").enabled = false;
            level.rooms.Single(r => r.roomId == "Room_C").doors.Single(d => d.socketId == "Socket_C_02").type = "Hatch";
            RoomGraph graph = DiscoveredGraph(level);

            Assert.AreEqual(ConnectRejection.Disabled, graph.Connect("Socket_B_02", "Socket_D_03").Rejection);
            Assert.AreEqual(ConnectRejection.IncompatibleType, graph.Connect("Socket_B_02", "Socket_C_02").Rejection);
            Assert.IsTrue(graph.IsSealed("Socket_B_02"));
        }

        [Test]
        public void CuttingAFixedPartner_IsRejected()
        {
            LevelLayout level = Level();
            // Make B_01 reconfigurable but leave A_03 Fixed: B_01's edge may not be cut, since A_03's must never change.
            level.rooms.Single(r => r.roomId == "Room_B").doors.Single(d => d.socketId == "Socket_B_01").kind = DoorKinds.Reconfigurable;
            RoomGraph graph = DiscoveredGraph(level);

            Assert.AreEqual(ConnectRejection.PartnerFixed, graph.Connect("Socket_B_01", "Socket_C_02").Rejection);
            Assert.AreEqual("Socket_A_03", graph.PartnerOf("Socket_B_01"));
            Assert.IsTrue(graph.IsSealed("Socket_C_02"));
        }

        [Test]
        public void SnapshotRestore_ReturnsToCheckpoint()
        {
            RoomGraph graph = DiscoveredGraph();
            string[] before = Edges(graph);
            RoomGraph.Snapshot snapshot = graph.TakeSnapshot();

            graph.Connect("Socket_A_01", "Socket_B_02");
            graph.Connect("Socket_D_01", "Socket_D_02");
            graph.Restore(snapshot);

            CollectionAssert.AreEqual(before, Edges(graph));
        }

        [Test]
        public void Layout_RejectsBadConnections()
        {
            LevelLayout level = Level();
            level.connections.Add(new ConnectionLayout { a = "Socket_B_02", b = "Socket_Q_01" });
            Assert.Throws<FormatException>(() => level.Validate(), "unknown socket");

            level = Level();
            level.connections.Add(new ConnectionLayout { a = "Socket_A_01", b = "Socket_B_02" });
            Assert.Throws<FormatException>(() => level.Validate(), "socket used twice");

            level = Level();
            level.connections.Add(new ConnectionLayout { a = "Socket_B_02", b = "Socket_B_02" });
            Assert.Throws<FormatException>(() => level.Validate(), "self");

            level = Level();
            level.rooms[0].doors[0].kind = "Swinging";
            Assert.Throws<FormatException>(() => level.Validate(), "unknown kind");
        }
    }
}
