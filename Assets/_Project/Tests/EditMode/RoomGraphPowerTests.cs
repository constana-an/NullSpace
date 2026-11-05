using System;
using System.Collections.Generic;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    public class RoomGraphPowerTests
    {
        const string PowerJson = @"{
          ""levelId"":""PowerContract"",
          ""rooms"":[{
            ""roomId"":""Room_A"",""size"":{""x"":8,""y"":4,""z"":8},
            ""doors"":[
              {""socketId"":""Socket_A_01"",""wall"":""North"",""kind"":""Reconfigurable"",""powered"":true,""discovered"":true},
              {""socketId"":""Socket_A_02"",""wall"":""South"",""kind"":""Reconfigurable"",""powered"":false,""discovered"":true},
              {""socketId"":""Socket_A_03"",""wall"":""East"",""kind"":""Reconfigurable"",""discovered"":true}
            ]
          },{
            ""roomId"":""Room_B"",""size"":{""x"":8,""y"":4,""z"":8},
            ""position"":{""x"":12},
            ""doors"":[
              {""socketId"":""Socket_B_01"",""wall"":""North"",""kind"":""Reconfigurable"",""powered"":false,""discovered"":true},
              {""socketId"":""Socket_B_02"",""wall"":""South"",""kind"":""Reconfigurable"",""powered"":true,""discovered"":true}
            ]
          }],
          ""connections"":[{""a"":""Socket_A_01"",""b"":""Socket_B_01""}]
        }";

        static RoomGraph Graph() => RoomGraph.FromLayout(LevelLayout.FromJson(PowerJson));

        [TestCase("Socket_A_01", true)]
        [TestCase("Socket_A_02", false)]
        [TestCase("Socket_A_03", true)]
        [TestCase("Socket_B_01", false)]
        [TestCase("Socket_B_02", true)]
        public void FromLayout_InitialPowerComesFromJson(string socketId, bool expected)
        {
            RoomGraph graph = Graph();
            Assert.AreEqual(expected, graph.IsPowered(socketId));
            Assert.AreEqual(expected, graph.Socket(socketId).IsPowered);
        }

        [TestCase("Socket_A_01", true)]
        [TestCase("Socket_A_02", false)]
        public void SetPowered_ReturnsTrueAndRaisesEventOnlyOnChange(string socketId, bool initial)
        {
            RoomGraph graph = Graph();
            var events = new List<(string socketId, bool powered)>();
            graph.PoweredChanged += (id, powered) => events.Add((id, powered));

            Assert.IsFalse(graph.SetPowered(socketId, initial));
            Assert.IsEmpty(events);

            Assert.IsTrue(graph.SetPowered(socketId, !initial));
            Assert.AreEqual(!initial, graph.IsPowered(socketId));
            Assert.AreEqual(!initial, graph.Socket(socketId).IsPowered);
            CollectionAssert.AreEqual(new[] { (socketId, !initial) }, events);

            Assert.IsFalse(graph.SetPowered(socketId, !initial));
            Assert.AreEqual(1, events.Count);

            Assert.IsTrue(graph.SetPowered(socketId, initial));
            Assert.AreEqual(initial, graph.IsPowered(socketId));
            Assert.AreEqual(initial, graph.Socket(socketId).IsPowered);
            CollectionAssert.AreEqual(new[] { (socketId, !initial), (socketId, initial) }, events);
        }

        [Test]
        public void UnknownSocket_IsNotPoweredAndCannotBeSet()
        {
            RoomGraph graph = Graph();
            int events = 0;
            graph.PoweredChanged += (_, __) => events++;

            Assert.IsFalse(graph.IsPowered("Socket_Missing"));
            Assert.Throws<ArgumentException>(() => graph.SetPowered("Socket_Missing", true));
            Assert.Throws<ArgumentException>(() => graph.SetPowered("Socket_Missing", false));
            Assert.IsFalse(graph.IsPowered("Socket_Missing"));
            Assert.AreEqual(0, events);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void IsTraversable_ConnectedPairRequiresBothEndsPowered(bool source, bool target)
        {
            RoomGraph graph = Graph();
            graph.SetPowered("Socket_A_01", source);
            graph.SetPowered("Socket_B_01", target);

            Assert.AreEqual(source && target, graph.IsTraversable("Socket_A_01"));
            Assert.AreEqual(source && target, graph.IsTraversable("Socket_B_01"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IsTraversable_UnconnectedSocketIsFalseRegardlessOfPower(bool powered)
        {
            RoomGraph graph = Graph();
            graph.SetPowered("Socket_A_02", powered);
            Assert.IsTrue(graph.IsSealed("Socket_A_02"));
            Assert.IsFalse(graph.IsTraversable("Socket_A_02"));
        }

        [Test]
        public void SetPowered_LeavesConnectionsUnchanged()
        {
            RoomGraph graph = Graph();
            var before = new List<DoorConnection>(graph.Connections);
            int connectionEvents = 0;
            graph.ConnectionsChanged += _ => connectionEvents++;

            graph.SetPowered("Socket_A_01", false);
            graph.SetPowered("Socket_B_01", true);
            graph.SetPowered("Socket_A_02", true);

            CollectionAssert.AreEquivalent(before, graph.Connections);
            Assert.AreEqual("Socket_B_01", graph.PartnerOf("Socket_A_01"));
            Assert.AreEqual("Socket_A_01", graph.PartnerOf("Socket_B_01"));
            Assert.IsTrue(graph.IsSealed("Socket_A_02"));
            Assert.AreEqual(0, connectionEvents);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void Power_DoesNotAffectCheckConnectOrConnect(bool source, bool target)
        {
            RoomGraph graph = Graph();
            Assert.AreEqual(ConnectRejection.None, graph.CheckConnect("Socket_A_01", "Socket_B_02"));
            graph.SetPowered("Socket_A_01", source);
            graph.SetPowered("Socket_B_02", target);
            int powerEvents = 0;
            graph.PoweredChanged += (_, __) => powerEvents++;

            Assert.AreEqual(ConnectRejection.None, graph.CheckConnect("Socket_A_01", "Socket_B_02"));
            Assert.AreEqual(ConnectRejection.AlreadyConnected, graph.CheckConnect("Socket_A_01", "Socket_B_01"));
            ConnectResult result = graph.Connect("Socket_A_01", "Socket_B_02");

            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual("Socket_B_02", graph.PartnerOf("Socket_A_01"));
            Assert.AreEqual("Socket_A_01", graph.PartnerOf("Socket_B_02"));
            Assert.IsTrue(graph.IsSealed("Socket_B_01"));
            Assert.AreEqual(source, graph.IsPowered("Socket_A_01"));
            Assert.AreEqual(target, graph.IsPowered("Socket_B_02"));
            Assert.IsFalse(graph.IsPowered("Socket_B_01"), "the replaced partner retains its power");
            Assert.AreEqual(source && target, graph.IsTraversable("Socket_A_01"));
            Assert.AreEqual(0, powerEvents);
        }

        [Test]
        public void SnapshotRestore_RestoresCheckpointPowerAndRaisesOnlyChangedSockets()
        {
            RoomGraph graph = Graph();
            graph.SetPowered("Socket_A_02", true);
            graph.SetPowered("Socket_A_03", false);
            graph.SetPowered("Socket_B_01", true);
            RoomGraph.Snapshot snapshot = graph.TakeSnapshot();

            graph.SetPowered("Socket_A_01", false);
            graph.SetPowered("Socket_A_02", false);
            graph.SetPowered("Socket_A_03", true);
            graph.SetPowered("Socket_B_01", false);
            graph.SetPowered("Socket_B_02", false);
            graph.SetPowered("Socket_B_02", true);
            Assert.IsTrue(graph.Connect("Socket_A_01", "Socket_B_02").Succeeded);
            var events = new List<(string socketId, bool powered)>();
            graph.PoweredChanged += (id, powered) => events.Add((id, powered));

            graph.Restore(snapshot);

            CollectionAssert.AreEquivalent(new[]
            {
                ("Socket_A_01", true), ("Socket_A_02", true),
                ("Socket_A_03", false), ("Socket_B_01", true)
            }, events);
            foreach (var expected in new[]
            {
                ("Socket_A_01", true), ("Socket_A_02", true), ("Socket_A_03", false),
                ("Socket_B_01", true), ("Socket_B_02", true)
            })
            {
                Assert.AreEqual(expected.Item2, graph.IsPowered(expected.Item1), expected.Item1);
                Assert.AreEqual(expected.Item2, graph.Socket(expected.Item1).IsPowered, expected.Item1);
            }
            Assert.AreEqual("Socket_B_01", graph.PartnerOf("Socket_A_01"));
            Assert.AreEqual("Socket_A_01", graph.PartnerOf("Socket_B_01"));
            Assert.IsTrue(graph.IsSealed("Socket_B_02"));
            Assert.IsTrue(graph.IsTraversable("Socket_A_01"));
            Assert.IsTrue(graph.IsTraversable("Socket_B_01"));

            events.Clear();
            graph.Restore(snapshot);
            Assert.IsEmpty(events, "restoring an unchanged checkpoint raises no power events");
        }
    }
}
