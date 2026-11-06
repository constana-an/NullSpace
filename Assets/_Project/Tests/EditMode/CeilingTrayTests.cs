using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>S10B Ceiling/Floor tray contract and Levels_v0.2 §6.3, without scene construction.</summary>
    public class CeilingTrayTests
    {
        const float Eps = 1e-4f;

        static RoomLayout Room(string face) => new RoomLayout
        {
            roomId = "Room_Z", size = Vector3.one * 8f, ceiling = true,
            rotation = new RotationLayout { allowedAxes = new List<string> { "X" } },
            doors = new List<DoorLayout>
            {
                new DoorLayout { socketId = "Socket_Z_03", wall = "Ceiling", up = "South",
                    kind = DoorKinds.Reconfigurable }
            },
            fixtures = new List<FixtureLayout>
            {
                new FixtureLayout { id = "Tray_Z_01", type = "Tray", face = face,
                    center = new Vector3(-2.5f, 99f, 2f), inner = 1.6f, rim = 0.2f, depth = 0.6f,
                    plate = new PlateLayout { id = "Plate_Z_01" } }
            }
        };

        static void AssertVector(Vector3 expected, Vector3 actual, string message) =>
            Assert.LessOrEqual(Vector3.Distance(expected, actual), Eps, message);

        [TestCase("Ceiling", WallSide.Ceiling, 8f, -1f)]
        [TestCase("Floor", WallSide.Floor, 0f, 1f)]
        public void Geometry_UsesXZInnerCentreAndBuildsFourInwardRims(string face, WallSide side, float y, float inwardY)
        {
            RoomLayout room = Room(face);
            FixtureLayout tray = room.fixtures.Single();
            Assert.AreEqual(side, tray.FaceSide);
            Assert.DoesNotThrow(() => room.Validate(), "centre.y is ignored for a horizontal tray");
            var g = GreyboxRoomSolver.GetTrayGeometry(room, tray);
            Assert.AreEqual(side, g.Face);
            AssertVector(new Vector3(-2.5f, y, 2f), g.InnerCenter, "centre on the mounting surface");
            AssertVector(Vector3.up * inwardY, g.InwardNormal, "depth points into the room");
            AssertVector(Vector3.right, g.Tangent, "left/right along X");
            float barY = y + inwardY * 0.3f;
            var bars = GreyboxRoomSolver.SolveBoxes(room).Where(b => b.Part == GreyboxPart.Fixture).ToArray();
            Assert.AreEqual(4, bars.Length);
            var expected = new[]
            {
                new BoxSpec("Fixture_Tray_Z_01_Top", GreyboxPart.Fixture,
                    new Vector3(-2.5f, barY, 2.9f), new Vector3(2f, 0.6f, 0.2f)),
                new BoxSpec("Fixture_Tray_Z_01_Bottom", GreyboxPart.Fixture,
                    new Vector3(-2.5f, barY, 1.1f), new Vector3(2f, 0.6f, 0.2f)),
                new BoxSpec("Fixture_Tray_Z_01_Left", GreyboxPart.Fixture,
                    new Vector3(-3.4f, barY, 2f), new Vector3(0.2f, 0.6f, 1.6f)),
                new BoxSpec("Fixture_Tray_Z_01_Right", GreyboxPart.Fixture,
                    new Vector3(-1.6f, barY, 2f), new Vector3(0.2f, 0.6f, 1.6f))
            };
            foreach (BoxSpec e in expected)
            {
                BoxSpec actual = bars.Single(b => b.Name == e.Name);
                AssertVector(e.Center, actual.Center, e.Name + " centre");
                AssertVector(e.Size, actual.Size, e.Name + " dimensions");
                Assert.LessOrEqual(Quaternion.Angle(Quaternion.identity, actual.Rotation), Eps);
                Assert.IsTrue(actual.HasCollider, e.Name);
            }
            AssertVector(new Vector3(-2.5f, barY, 2f), g.TrayBounds.center, "whole tray bounds centre");
            AssertVector(new Vector3(2f, 0.6f, 2f), g.TrayBounds.size, "whole tray bounds size");
            BoxSpec plate = GreyboxRoomSolver.SolveBoxes(room).Single(b => b.Part == GreyboxPart.PlateSurface);
            AssertVector(new Vector3(1.6f, 0.02f, 1.6f), plate.Size, "plate lies in XZ");
            AssertVector(g.PlateCenter, plate.Center, "plate anchor");
            Assert.AreEqual(-2.5f, plate.Center.x, Eps);
            Assert.AreEqual(2f, plate.Center.z, Eps);
            Assert.AreEqual(0.01f, Mathf.Abs(plate.Center.y - y), Eps, "flush plate skin");
            Assert.IsFalse(plate.HasCollider);
            tray.center.y = -123f;
            AssertVector(g.InnerCenter, GreyboxRoomSolver.GetTrayGeometry(room, tray).InnerCenter,
                "changing ignored y cannot move a horizontal tray");
        }

        [Test]
        public void Validation_AllowsDesignedCeilingTrayClearOfCeilingHatchAndApproach()
        {
            RoomLayout room = Room("Ceiling");
            Bounds tray = room.fixtures.Single().GetBounds(room);
            Bounds approach = GreyboxRoomSolver.DoorTriggerZone(room, room.doors.Single());
            Assert.Less(tray.max.x, approach.min.x, "tray and hatch have a positive X gap");
            Assert.DoesNotThrow(() => room.Validate());
        }

        [TestCase("Ceiling")]
        [TestCase("Floor")]
        public void Validation_RejectsHorizontalTrayOverlappingAHatch(string face)
        {
            RoomLayout room = Room(face);
            room.doors.Single().wall = face;
            room.fixtures.Single().center = Vector3.zero;
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [TestCase("Ceiling", -3.1f, 2f)]
        [TestCase("Ceiling", -2.5f, 3.1f)]
        [TestCase("Floor", -3.1f, 2f)]
        [TestCase("Floor", -2.5f, 3.1f)]
        public void Validation_RejectsRimsOutsideTheMountingFace(string face, float x, float z)
        {
            RoomLayout room = Room(face);
            room.fixtures.Single().center = new Vector3(x, 0f, z);
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void HalfTurn_LandsInnerCentreAndRimsOnTheSpecifiedWorldFloor()
        {
            RoomLayout room = Room("Ceiling");
            room.position = new Vector3(-40f, 0f, 17f); // Nonzero Z makes the relative-origin requirement explicit.
            Quaternion pose = RoomRotationMath.QuarterTurn(RotationAxis.X, 1);
            pose = RoomRotationMath.SnapToAxisAligned(pose * pose);
            Vector3 root = RoomRotationMath.RootPositionFor(room.CellCenter, room.LocalPivot, pose);
            var g = GreyboxRoomSolver.GetTrayGeometry(room, room.fixtures.Single());
            AssertVector(new Vector3(-2.5f, 0f, -2f), root + pose * g.InnerCenter - room.position,
                "180 degree landing relative to the unrotated room origin");
            AssertVector(Vector3.up, pose * g.InwardNormal, "tray opens upward after the half turn");
            foreach (BoxSpec bar in GreyboxRoomSolver.SolveBoxes(room).Where(b => b.Part == GreyboxPart.Fixture))
            {
                Vector3 centre = root + pose * bar.Center - room.position;
                Assert.AreEqual(0f, centre.y - bar.Size.y * 0.5f, Eps, "rim rests on the floor");
                Assert.AreEqual(0.6f, centre.y + bar.Size.y * 0.5f, Eps, "rim height after rotation");
            }
        }
    }
}
