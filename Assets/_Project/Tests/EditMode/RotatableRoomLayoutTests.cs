using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Room JSON: CellGravity, rotation / allowedAxes, ceiling hatches, membranes, §1.3 constraints.</summary>
    public class RotatableRoomLayoutTests
    {
        const string RotationJson = LevelSceneGenerator.LevelsFolder + "/Sandbox_Rotation_01.json";
        const string GreyboxJson = LevelSceneGenerator.LevelsFolder + "/Sandbox_Greybox_01.json";
        const float Eps = 1e-4f;

        static RoomLayout RotationRoom() => LevelLayout.FromJson(File.ReadAllText(RotationJson)).rooms[0];

        [Test]
        public void RotationSandbox_ParsesCubeWithCeilingDoor()
        {
            RoomLayout room = RotationRoom();

            Assert.IsTrue(room.IsRotatable);
            Assert.AreEqual(RotationAxis.X, room.rotation.Axis);
            Assert.AreEqual(Vector3.down, room.gravity);
            Assert.AreEqual(new Vector3(8f, 8f, 8f), room.size);
            Assert.AreEqual(new Vector3(0f, 4f, 0f), room.CellCenter);
            DoorLayout door = room.doors.Single();
            Assert.AreEqual(WallSide.Ceiling, door.Side);
            Assert.IsTrue(door.IsReconfigurable);
            Assert.AreEqual(Vector3.back, door.LocalUp);
        }

        [Test]
        public void OmittedFields_DefaultToDownGravityAndNotRotatable()
        {
            RoomLayout room = LevelLayout.FromJson(File.ReadAllText(GreyboxJson)).rooms[0];
            Assert.AreEqual(Vector3.down, room.gravity);
            Assert.IsFalse(room.IsRotatable);
            DoorLayout door = room.doors[0];
            Assert.IsFalse(door.IsReconfigurable, "kind defaults to Fixed");
            Assert.IsTrue(door.enabled);
            Assert.IsFalse(door.discovered);
            Assert.AreEqual("Standard", door.type);
        }

        [Test]
        public void Rotatable_RejectsNonCube()
        {
            RoomLayout room = RotationRoom();
            room.size = new Vector3(8f, 4f, 8f);
            room.doors.Clear();
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void Rotatable_RejectsAxisAlongGravity()
        {
            RoomLayout room = RotationRoom();
            room.rotation.allowedAxes = new List<string> { "Y" };
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void Rotatable_AcceptsTwoAxes_RejectsMoreThanTwo()
        {
            RoomLayout room = RotationRoom();
            room.rotation.allowedAxes = new List<string> { "X", "Z" };
            Assert.DoesNotThrow(() => room.Validate());
            room.rotation.allowedAxes.Add("Y");
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void Rotatable_RequiresCeiling()
        {
            RoomLayout room = RotationRoom();
            room.ceiling = false;
            room.doors.Clear();
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void Layout_RejectsDiagonalGravity()
        {
            RoomLayout room = RotationRoom();
            room.gravity = new Vector3(0f, -1f, 1f);
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void Hatch_RejectsMissingUpAndOverhang()
        {
            RoomLayout room = RotationRoom();
            room.doors[0].up = null;
            Assert.Throws<FormatException>(() => room.Validate());

            room = RotationRoom();
            room.doors[0].offsetZ = 3f; // frame would reach into the north wall
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void CeilingHatch_CutsHoleWithSealedMembraneAndRingFrame()
        {
            RoomLayout room = RotationRoom();
            var boxes = GreyboxRoomSolver.SolveBoxes(room);
            var slab = boxes.Where(b => b.Part == GreyboxPart.Ceiling).ToList();
            float y = room.size.y + room.wallThickness * 0.5f;

            Assert.AreEqual(4, slab.Count, "ceiling split around one hole");
            Assert.IsFalse(slab.Any(b => b.Bounds.Contains(new Vector3(0f, y, 2.75f))), "hole at the hatch");
            Assert.IsTrue(slab.Any(b => b.Bounds.Contains(new Vector3(0f, y, 0f))), "closed at the centre");
            Assert.IsTrue(slab.Any(b => b.Bounds.Contains(new Vector3(2f, y, 2.75f))), "closed beside the hatch");

            Assert.AreEqual(4, boxes.Count(b => b.Part == GreyboxPart.DoorFrame), "ring frame");
            var frames = boxes.Where(b => b.Part == GreyboxPart.DoorFrame);
            Assert.IsTrue(frames.All(b => b.Bounds.min.y >= room.size.y - Eps), "frame never sticks into the room");

            BoxSpec membrane = boxes.Single(b => b.Part == GreyboxPart.Membrane);
            Assert.IsTrue(membrane.HasCollider);
            Assert.IsTrue(membrane.Bounds.Contains(new Vector3(0f, y, 2.75f)));
        }

        [Test]
        public void CeilingHatch_SocketFacesOutWithUpTowardRoomCentre()
        {
            RoomLayout room = RotationRoom();
            SocketSpec socket = GreyboxRoomSolver.SolveSockets(room).Single();
            DoorLayout door = room.doors[0];

            Assert.Greater(Vector3.Dot(socket.Rotation * Vector3.forward, Vector3.up), 0.999f, "forward out of the room");
            Assert.Greater(Vector3.Dot(socket.Rotation * Vector3.up, Vector3.back), 0.999f, "door up");
            Vector3 openingCenter = socket.Position + socket.Rotation * Vector3.up * (door.height * 0.5f);
            Assert.Less((openingCenter - new Vector3(0f, room.size.y + room.wallThickness * 0.5f, 2.75f)).magnitude, Eps);
        }

        [Test]
        public void RotatableRoom_HasBandOnFourFacesAroundAxisAndDiscsOnAxis()
        {
            RoomLayout room = RotationRoom();
            var boxes = GreyboxRoomSolver.SolveBoxes(room);

            foreach (string face in new[] { "Floor", "Ceiling", "North", "South" })
                Assert.IsTrue(boxes.Any(b => b.Part == GreyboxPart.SafetyBand && b.Name.StartsWith($"Band_{face}")), face);
            foreach (string face in new[] { "East", "West" })
                Assert.IsFalse(boxes.Any(b => b.Name.StartsWith($"Band_{face}")), face);

            Assert.AreEqual(2, boxes.Count(b => b.Part == GreyboxPart.AxisDisc));
            Assert.AreEqual(1, boxes.Count(b => b.Part == GreyboxPart.Lamp));
            Assert.IsFalse(boxes.Any(b => b.Part >= GreyboxPart.SafetyBand && b.HasCollider), "paint has no collision");

            // Floor band: |z| ≤ band half-width − inset, full length along the axis.
            float expectedHalf = RoomRotationMath.BandHalfWidth(8f, 0.4f, GreyboxRoomSolver.DefaultBandEyeHeight)
                                 - RoomRotationMath.BandPaintInset;
            BoxSpec floorBand = boxes.Single(b => b.Name == "Band_Floor");
            Assert.AreEqual(2f * expectedHalf, floorBand.Size.z, Eps);
            Assert.AreEqual(8f, floorBand.Size.x, Eps);

            // Ceiling band is clipped around the hatch opening.
            var hatchPoint = new Vector3(0f, room.size.y - 0.005f, 2f);
            Assert.IsFalse(boxes.Any(b => (b.Part == GreyboxPart.SafetyBand || b.Part == GreyboxPart.BandLine)
                                          && b.Bounds.Contains(hatchPoint)), "no paint over the hatch");
        }
    }
}
