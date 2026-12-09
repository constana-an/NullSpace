using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch5 §1.3 size lock (derived state) and §2.3 concealed sockets in <see cref="RoomGraph"/> (P1).</summary>
    public class Ch5GraphTests
    {
        /// <summary>
        /// Room_S (scalable Half / One) with red S_1 and S_2; Room_A with red A_1, a concealed fixed A_2 and a concealed
        /// red A_3; Room_B with fixed B_1 and red B_2. Links: S_1 ↔ A_1, A_2 ↔ B_1. Geometry is not validated here.
        /// </summary>
        static LevelLayout Layout(string initial = "One")
        {
            RoomLayout Room(string id) => new RoomLayout { roomId = id, size = new Vector3(8f, 4f, 8f) };
            DoorLayout Door(string id, string kind = DoorKinds.Reconfigurable, bool concealed = false) =>
                new DoorLayout { socketId = id, wall = "North", kind = kind, discovered = !concealed, concealed = concealed };
            RoomLayout s = Room("Room_S"), a = Room("Room_A"), b = Room("Room_B");
            s.scale = new RoomScaleLayout { levels = new List<string> { "Half", "One" }, initial = initial };
            s.doors.Add(Door("S_1"));
            s.doors.Add(Door("S_2"));
            a.doors.Add(Door("A_1"));
            a.doors.Add(Door("A_2", DoorKinds.Fixed, concealed: true));
            a.doors.Add(Door("A_3", concealed: true));
            b.doors.Add(Door("B_1", DoorKinds.Fixed));
            b.doors.Add(Door("B_2"));
            var level = new LevelLayout { levelId = "G", rooms = new List<RoomLayout> { s, a, b } };
            level.connections.Add(new ConnectionLayout { a = "S_1", b = "A_1" });
            level.connections.Add(new ConnectionLayout { a = "A_2", b = "B_1" });
            return level;
        }

        [Test]
        public void WithoutChapter5Data_NothingIsLockedOrConcealed()
        {
            LevelLayout level = Layout();
            level.Room("Room_S").scale = new RoomScaleLayout();
            foreach (RoomLayout room in level.rooms) foreach (DoorLayout door in room.doors) door.concealed = false;
            // Different authored openings between two fixed-size rooms are not a size lock (old behaviour kept).
            level.Room("Room_A").doors[0].width = 1.1f;
            RoomGraph g = RoomGraph.FromLayout(level);
            foreach (DoorSocketInfo info in g.Sockets)
            {
                Assert.IsFalse(g.IsSizeLocked(info.SocketId), info.SocketId);
                Assert.IsFalse(g.IsConcealed(info.SocketId), info.SocketId);
                Assert.IsFalse(g.BlocksLight(info.SocketId), info.SocketId);
                Assert.AreEqual(g.PartnerOf(info.SocketId) != null, g.IsTraversable(info.SocketId), info.SocketId);
            }
            Assert.IsFalse(g.IsScalable("Room_S"));
            Assert.AreEqual(1f, g.ScaleFactorOf("Room_S"));
            Assert.Throws<ArgumentException>(() => g.SetRoomScale("Room_S", ScaleLevel.Half));
        }

        [Test]
        public void SizeLock_ClosesTheLinkWithoutCuttingIt()
        {
            RoomGraph g = RoomGraph.FromLayout(Layout());
            Assert.IsTrue(g.IsScalable("Room_S"));
            Assert.IsFalse(g.IsScalable("Room_A"));
            var link = new DoorConnection("S_1", "A_1");
            Assert.IsTrue(g.IsOpen(link));
            Assert.IsTrue(g.IsTraversable("S_1"));
            Assert.AreEqual(new Vector2(2.2f, 2.2f), g.WorldOpeningSize("S_1"));

            var changed = new List<string>();
            int connectionEvents = 0;
            g.SizeLocksChanged += changed.Add;
            g.ConnectionsChanged += _ => connectionEvents++;
            Assert.IsTrue(g.SetRoomScale("Room_S", ScaleLevel.Half));
            Assert.IsFalse(g.SetRoomScale("Room_S", ScaleLevel.Half), "no change, no event");
            CollectionAssert.AreEqual(new[] { "Room_S" }, changed);
            Assert.AreEqual(0, connectionEvents, "connections are not touched");
            Assert.AreEqual(0.5f, g.ScaleFactorOf("Room_S"));
            Assert.AreEqual(new Vector2(1.1f, 1.1f), g.WorldOpeningSize("S_1"));
            Assert.AreEqual("A_1", g.PartnerOf("S_1"), "the link stays");
            Assert.IsTrue(g.IsSizeLocked("S_1"));
            Assert.IsTrue(g.IsSizeLocked("A_1"), "both ends are locked");
            Assert.IsFalse(g.IsTraversable("S_1"));
            Assert.IsFalse(g.IsTraversable("A_1"));
            Assert.IsFalse(g.IsOpen(link));
            Assert.IsTrue(g.BlocksLight("S_1"));

            g.SetRoomScale("Room_S", ScaleLevel.One);
            Assert.IsTrue(g.IsOpen(link), "back to the right size: open again");
            Assert.IsFalse(g.IsSizeLocked("S_2"), "a sealed socket is never locked");
        }

        [Test]
        public void SizeLock_ClosesWhileScaling_AndMatchesTwoScaledEnds()
        {
            RoomGraph g = RoomGraph.FromLayout(Layout());
            Assert.IsTrue(g.SetScaling("Room_S", true));
            Assert.IsFalse(g.SetScaling("Room_S", true));
            Assert.IsTrue(g.IsScaling("Room_S"));
            Assert.IsTrue(g.IsSizeLocked("A_1"), "mid-scale every link of the room is closed");
            Assert.IsTrue(g.SetScaling("Room_S", false));
            Assert.IsFalse(g.IsSizeLocked("A_1"));
            Assert.Throws<ArgumentException>(() => g.SetScaling("Room_A", true));

            // Two doors of the same scalable room linked together always match.
            Assert.AreEqual(ConnectRejection.None, g.Connect("S_1", "S_2").Rejection);
            g.SetRoomScale("Room_S", ScaleLevel.Half);
            Assert.IsFalse(g.IsSizeLocked("S_1"));
            Assert.IsTrue(g.IsTraversable("S_1"));
        }

        [Test]
        public void InitialScale_ComesFromTheLayout()
        {
            RoomGraph g = RoomGraph.FromLayout(Layout(initial: "Half"));
            Assert.AreEqual(0.5f, g.ScaleFactorOf("Room_S"));
            Assert.IsTrue(g.IsSizeLocked("S_1"));
        }

        [Test]
        public void IsOpen_AlsoNeedsEnabledAndPoweredEnds()
        {
            LevelLayout level = Layout();
            level.Room("Room_A").doors[0].enabled = false;
            RoomGraph g = RoomGraph.FromLayout(level);
            Assert.IsFalse(g.IsOpen(new DoorConnection("S_1", "A_1")));
            Assert.IsFalse(g.IsTraversable("S_1"), "a disabled end seals the doorway (Ch7 2026-12-08; it used to gate CONNECT only)");
            Assert.IsFalse(g.IsOpen(new DoorConnection("S_1", "B_2")), "not a current link");
            g = RoomGraph.FromLayout(Layout());
            g.SetPowered("A_1", false);
            Assert.IsFalse(g.IsOpen(new DoorConnection("A_1", "S_1")));
        }

        [Test]
        public void Concealed_IsNotTraversableDiscoverableOrConnectable()
        {
            RoomGraph g = RoomGraph.FromLayout(Layout());
            Assert.IsTrue(g.IsConcealed("A_2"));
            Assert.AreEqual("B_1", g.PartnerOf("A_2"), "an authored link may wait behind a concealed socket");
            Assert.IsFalse(g.IsTraversable("A_2"));
            Assert.IsFalse(g.IsTraversable("B_1"), "the far end of a concealed link is closed too");
            Assert.IsTrue(g.BlocksLight("B_1"));
            Assert.IsFalse(g.Discover("A_2"));
            g.DiscoverRoom("Room_A");
            Assert.IsFalse(g.Socket("A_2").IsDiscovered);
            Assert.IsFalse(g.Socket("A_3").IsDiscovered);
            Assert.AreEqual(ConnectRejection.Concealed, g.CheckConnect("A_3", "B_2"));
            Assert.AreEqual(ConnectRejection.Concealed, g.Connect("B_2", "A_3").Rejection);
            CollectionAssert.AreEqual(new[] { "A_2", "A_3" }, g.ConcealableSockets);

            var events = new List<(string, bool)>();
            var discovered = new List<string>();
            g.ConcealedChanged += (id, c) => events.Add((id, c));
            g.SocketDiscovered += info => discovered.Add(info.SocketId);
            Assert.IsTrue(g.Reveal("A_2"));
            Assert.IsFalse(g.Reveal("A_2"));
            Assert.IsFalse(g.Reveal("Nope"));
            CollectionAssert.AreEqual(new[] { ("A_2", false) }, events);
            CollectionAssert.AreEqual(new[] { "A_2" }, discovered, "revealed while looking at it: discovered");
            Assert.IsTrue(g.IsTraversable("A_2"));
            Assert.IsTrue(g.IsTraversable("B_1"));

            g.Reveal("A_3");
            Assert.AreEqual(ConnectRejection.None, g.CheckConnect("A_3", "B_2"), "a revealed red door connects");
        }

        [Test]
        public void Concealment_RoundTripsThroughSnapshots()
        {
            RoomGraph g = RoomGraph.FromLayout(Layout());
            RoomGraph.Snapshot initial = g.TakeSnapshot();
            CollectionAssert.IsEmpty(g.Export(initial).revealed);

            g.Reveal("A_2");
            RoomGraph.SnapshotData data = g.Export(g.TakeSnapshot());
            CollectionAssert.AreEqual(new[] { "A_2" }, data.revealed);
            string json = JsonUtility.ToJson(data);
            RoomGraph.SnapshotData back = JsonUtility.FromJson<RoomGraph.SnapshotData>(json);
            CollectionAssert.AreEqual(new[] { "A_2" }, back.revealed);

            var events = new List<(string, bool)>();
            g.ConcealedChanged += (id, c) => events.Add((id, c));
            g.Restore(initial);
            Assert.IsTrue(g.IsConcealed("A_2"), "Reset conceals it again");
            Assert.IsFalse(g.Socket("A_2").IsDiscovered);
            CollectionAssert.AreEqual(new[] { ("A_2", true) }, events);

            g.Restore(g.Import(back));
            Assert.IsFalse(g.IsConcealed("A_2"));
            Assert.IsTrue(g.IsConcealed("A_3"));
        }

        [Test]
        public void Import_ChecksRevealedIds_AndOldDataRevealsNothing()
        {
            RoomGraph g = RoomGraph.FromLayout(Layout());
            g.Reveal("A_2");
            g.Reveal("A_3");
            var old = new RoomGraph.SnapshotData { revealed = null };
            g.Restore(g.Import(old));
            Assert.IsTrue(g.IsConcealed("A_2"));
            Assert.IsTrue(g.IsConcealed("A_3"));

            Assert.Throws<FormatException>(() => g.Import(new RoomGraph.SnapshotData { revealed = new List<string> { "Nope" } }));
            var e = Assert.Throws<FormatException>(() => g.Import(new RoomGraph.SnapshotData { revealed = new List<string> { "B_2" } }));
            StringAssert.Contains("B_2", e.Message);
            Assert.Throws<FormatException>(() => g.Import(new RoomGraph.SnapshotData { discovered = new List<string> { "A_2" } }),
                "a concealed socket cannot be discovered");
        }

        [Test]
        public void ResetSockets_RestoresConcealmentOfTheSetOnly()
        {
            RoomGraph g = RoomGraph.FromLayout(Layout());
            RoomGraph.Snapshot initial = g.TakeSnapshot();
            g.Reveal("A_2");
            g.Reveal("A_3");
            g.ResetSockets(new[] { "A_2" }, initial);
            Assert.IsTrue(g.IsConcealed("A_2"));
            Assert.IsFalse(g.IsConcealed("A_3"));
        }

        [Test]
        public void SocketInfo_KeepsTheAuthoredOpening()
        {
            LevelLayout level = Layout();
            level.Room("Room_B").doors[1].width = 1.1f;
            level.Room("Room_B").doors[1].height = 2f;
            RoomGraph g = RoomGraph.FromLayout(level);
            Assert.AreEqual(new Vector2(1.1f, 2f), g.Socket("B_2").OpeningSize);
            Assert.AreEqual(new Vector2(2.2f, 2.2f), new DoorSocketInfo("X", "R", false, "Standard", true, false).OpeningSize);
            Assert.IsFalse(new DoorSocketInfo("X", "R", false, "Standard", true, false).IsConcealed);
            Assert.IsTrue(g.Sockets.All(s => s.IsConcealed == (s.SocketId == "A_2" || s.SocketId == "A_3")));
        }
    }
}
