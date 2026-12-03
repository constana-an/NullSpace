using System.Collections.Generic;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Issue #78 (playtest 2026-12-02): <see cref="RoomGraph.ReachableRooms"/> and <see cref="RoomGraph.IsStrandedByScale"/>.
    /// The layout copies the two chapter-5 cases: H → C (fixed, like N3) → N (Half / One / Double, like N4) → P (fixed,
    /// like N5); and H → W (scalable, like E2) → D (scalable dead end, like E3).
    /// </summary>
    public class StrandedScaleTests
    {
        static LevelLayout Layout()
        {
            RoomLayout Room(string id) => new RoomLayout { roomId = id, size = new Vector3(8f, 6f, 8f) };
            DoorLayout Door(string id, float size = DoorLayout.StandardOpening) =>
                new DoorLayout { socketId = id, wall = "North", width = size, height = size, discovered = true };
            RoomScaleLayout Scale() => new RoomScaleLayout { levels = new List<string> { "Half", "One", "Double" }, initial = "One" };
            RoomLayout h = Room("Room_H"), c = Room("Room_C"), n = Room("Room_N"), p = Room("Room_P"),
                w = Room("Room_W"), d = Room("Room_D");
            n.scale = Scale();
            w.scale = Scale();
            d.scale = Scale();
            h.doors.Add(Door("H_C"));
            h.doors.Add(Door("H_W"));
            c.doors.Add(Door("C_S"));
            c.doors.Add(Door("C_N"));
            n.doors.Add(Door("N_S"));
            n.doors.Add(Door("N_N", 1.1f)); // ×2 → 2.2 m, matches P
            p.doors.Add(Door("P_S"));
            w.doors.Add(Door("W_S"));
            w.doors.Add(Door("W_N"));
            d.doors.Add(Door("D_S"));
            var level = new LevelLayout { levelId = "Stranded", rooms = new List<RoomLayout> { h, c, n, p, w, d } };
            level.connections.Add(new ConnectionLayout { a = "H_C", b = "C_S" });
            level.connections.Add(new ConnectionLayout { a = "C_N", b = "N_S" });
            level.connections.Add(new ConnectionLayout { a = "N_N", b = "P_S" });
            level.connections.Add(new ConnectionLayout { a = "H_W", b = "W_S" });
            level.connections.Add(new ConnectionLayout { a = "W_N", b = "D_S" });
            return level;
        }

        static readonly float One = RoomScaleMath.Factor(ScaleLevel.One);

        [Test]
        public void AtInitialScale_EverythingButTheBackRoomIsReachable_AndNothingIsStranded()
        {
            RoomGraph g = RoomGraph.FromLayout(Layout());
            HashSet<string> reach = g.ReachableRooms("Room_H");
            CollectionAssert.AreEquivalent(new[] { "Room_H", "Room_C", "Room_N", "Room_W", "Room_D" }, reach,
                "P is behind N's 1.1 m door at ×1");
            foreach (string room in new[] { "Room_N", "Room_W", "Room_D" })
                Assert.IsFalse(g.IsStrandedByScale(room, reach, One), room);
            Assert.IsEmpty(g.ReachableRooms("Room_Nowhere"));
        }

        [Test]
        public void FixedNeighbour_RoomLeftAtDouble_IsStranded_AndItsInitialSizeOpensIt()
        {
            RoomGraph g = RoomGraph.FromLayout(Layout());
            g.SetRoomScale("Room_N", ScaleLevel.Double); // the playtest: N4 left at ×2 after the ending
            HashSet<string> fromHall = g.ReachableRooms("Room_H");
            CollectionAssert.DoesNotContain(fromHall, "Room_N");
            CollectionAssert.DoesNotContain(fromHall, "Room_P");
            Assert.IsTrue(g.IsStrandedByScale("Room_N", fromHall, One), "only a fixed-size room leads in: stranded");

            // Seen from the far side (a checkpoint in P), N is reachable through its ×2 door: not stranded.
            HashSet<string> fromBack = g.ReachableRooms("Room_P");
            CollectionAssert.Contains(fromBack, "Room_N");
            Assert.IsFalse(g.IsStrandedByScale("Room_N", fromBack, One));

            g.SetRoomScale("Room_N", ScaleLevel.One);
            CollectionAssert.Contains(g.ReachableRooms("Room_H"), "Room_N", "back at ×1 the corridor leads in");
        }

        [Test]
        public void ScalableNeighbour_ThePlayerCanMatchIt_SoTheRoomKeepsItsLevel()
        {
            RoomGraph g = RoomGraph.FromLayout(Layout());
            g.SetRoomScale("Room_D", ScaleLevel.Double); // E3 at ×2 behind E2 at ×1 (the ch5 return cue wants this kept)
            HashSet<string> reach = g.ReachableRooms("Room_H");
            CollectionAssert.DoesNotContain(reach, "Room_D");
            Assert.IsFalse(g.IsStrandedByScale("Room_D", reach, One), "scaling W to ×2 opens it again");
        }

        [Test]
        public void ClosedForAnotherReason_OrAtInitial_OrUnreachableNeighbour_IsNotStranded()
        {
            RoomGraph g = RoomGraph.FromLayout(Layout());
            g.SetRoomScale("Room_N", ScaleLevel.Double);
            g.SetPowered("C_N", false); // a lock: the corridor would stay shut at ×1 too
            Assert.IsFalse(g.IsStrandedByScale("Room_N", g.ReachableRooms("Room_H"), One));
            g.SetPowered("C_N", true);
            Assert.IsFalse(g.IsStrandedByScale("Room_N", g.ReachableRooms("Room_H"), RoomScaleMath.Factor(ScaleLevel.Double)),
                "already at its initial factor");
            g.SetPowered("H_C", false); // C itself is out of reach: nothing to open from
            Assert.IsFalse(g.IsStrandedByScale("Room_N", g.ReachableRooms("Room_H"), One));
            Assert.IsFalse(g.IsStrandedByScale("Room_C", g.ReachableRooms("Room_H"), One), "fixed-size rooms never are");
            Assert.IsFalse(g.IsStrandedByScale("Room_N", null, One));
        }
    }
}
