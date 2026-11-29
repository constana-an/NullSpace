using System;
using System.IO;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch6_Mechanics_Contract §3 (W3) standing doors: side tracking (<see cref="StandingDoorSide"/>), face sockets and
    /// greybox parts, the crosshair facing rule, <see cref="ConnectRejection.SameStandingDoor"/> and the §3.3 validation.
    /// Mirrors Tools/LevelSolver/tests/test_ch6_check.py (standing-door rules).
    /// </summary>
    public class Ch6StandingDoorTests
    {
        const string Base = @"{
  ""levelId"": ""Ch6_SD"",
  ""playerSpawn"": { ""position"": { ""x"": 0, ""y"": 0, ""z"": 3 } },
  ""rooms"": [
    { ""roomId"": ""Room_A"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 10, ""y"": 4, ""z"": 10 }, ""ceiling"": true,
      ""doors"": [ { ""socketId"": ""A_1"", ""wall"": ""West"", ""offset"": 3, ""kind"": ""Reconfigurable"" } ],
      ""fixtures"": [ { ""id"": ""Crate_A"", ""type"": ""Block"", ""center"": { ""x"": 4, ""y"": 0.5, ""z"": 4 }, ""size"": { ""x"": 1, ""y"": 1, ""z"": 1 } } ],
      ""standingDoors"": [ { ""id"": ""TF_A_1"", ""center"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""facing"": ""North"",
                           ""front"": { ""socketId"": ""A_2"", ""kind"": ""Reconfigurable"" },
                           ""back"": { ""socketId"": ""A_3"", ""kind"": ""Reconfigurable"" } } ] },
    { ""roomId"": ""Room_B"", ""position"": { ""x"": 30, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 6, ""y"": 4, ""z"": 6 }, ""ceiling"": true,
      ""doors"": [ { ""socketId"": ""B_1"", ""wall"": ""South"", ""offset"": 0, ""kind"": ""Reconfigurable"" },
                 { ""socketId"": ""B_2"", ""wall"": ""North"", ""offset"": 0 } ] }
  ],
  ""connections"": [ { ""a"": ""A_2"", ""b"": ""B_1"" } ]
}";

        static RoomLayout Room(LevelLayout level, string id) => level.rooms.Find(r => r.roomId == id);

        static void AssertRejected(string find, string replace, params string[] parts)
        {
            Assert.That(Base.Contains(find), "test edit must apply: " + find);
            var e = Assert.Throws<FormatException>(() => LevelLayout.FromJson(Base.Replace(find, replace)));
            foreach (string part in parts) StringAssert.Contains(part, e.Message);
        }

        // ---------------------------------------------------------------- StandingDoorSide (pure)

        // Door at the origin, front normal +Z, 2.2 m opening; body radius 0.35.
        static readonly StandingDoorPlane Plane = new StandingDoorPlane(Vector3.zero, Vector3.forward, Vector3.up, 2.2f, 2.2f);
        const float R = 0.35f;
        static Vector3 Body(float x, float z) => new Vector3(x, 0.9f, z);

        [Test]
        public void Side_Of_FollowsTheSignedDistance()
        {
            Assert.AreEqual(StandingDoorFace.Front, StandingDoorSide.Of(Plane.SignedDistance(Body(0f, 0.5f))));
            Assert.AreEqual(StandingDoorFace.Back, StandingDoorSide.Of(Plane.SignedDistance(Body(0f, -0.5f))));
        }

        [Test]
        public void Side_CrossingThroughTheOpening_KeepsTheSide()
        {
            StandingDoorFace side = StandingDoorFace.Front;
            for (float z = 0.5f; z >= -0.5f; z -= 0.02f) side = StandingDoorSide.Update(side, Body(0.3f, z), Plane, R);
            Assert.AreEqual(StandingDoorFace.Front, side, "a body that crosses the plane inside the opening keeps its side");
        }

        [Test]
        public void Side_WalkingRoundThePost_ChangesSide()
        {
            StandingDoorFace side = StandingDoorFace.Front;
            for (float z = 1f; z >= -1f; z -= 0.02f) side = StandingDoorSide.Update(side, Body(1.7f, z), Plane, R);
            Assert.AreEqual(StandingDoorFace.Back, side);
            for (float z = -1f; z <= 1f; z += 0.02f) side = StandingDoorSide.Update(side, Body(-1.8f, z), Plane, R);
            Assert.AreEqual(StandingDoorFace.Front, side);
        }

        [Test]
        public void Side_Hysteresis_InsideTheDeadBandNeverChanges()
        {
            Assert.AreEqual(StandingDoorFace.Front, StandingDoorSide.Update(StandingDoorFace.Front, Body(3f, -0.04f), Plane, R));
            Assert.AreEqual(StandingDoorFace.Back, StandingDoorSide.Update(StandingDoorFace.Back, Body(3f, 0.04f), Plane, R));
            Assert.AreEqual(StandingDoorFace.Back, StandingDoorSide.Update(StandingDoorFace.Front, Body(3f, -0.06f), Plane, R));
        }

        [Test]
        public void Side_ClearlyOnTheOtherSide_IsATeleport()
        {
            // In front of the opening but far beyond any traversal step: a reset / checkpoint / arrival elsewhere.
            Assert.AreEqual(StandingDoorFace.Back, StandingDoorSide.Update(StandingDoorFace.Front, Body(0f, -0.61f), Plane, R));
            Assert.AreEqual(StandingDoorFace.Front, StandingDoorSide.Update(StandingDoorFace.Front, Body(0f, -0.59f), Plane, R));
            // Above the lintel (+ radius) counts as outside the opening.
            Assert.AreEqual(StandingDoorFace.Back,
                StandingDoorSide.Update(StandingDoorFace.Front, new Vector3(0f, 2.6f, -0.1f), Plane, R));
        }

        [Test]
        public void Side_FarColliderRule()
        {
            Assert.IsTrue(StandingDoorSide.FarColliderEnabled(nearSolid: true));
            Assert.IsFalse(StandingDoorSide.FarColliderEnabled(nearSolid: false));
            Assert.AreEqual(StandingDoorFace.Back, StandingDoorSide.Other(StandingDoorFace.Front));
            Assert.AreEqual(StandingDoorFace.Front, StandingDoorSide.ArrivalSide(StandingDoorFace.Front));
        }

        // ---------------------------------------------------------------- sockets and parts

        [Test]
        public void FaceSockets_SillMidpoint_OppositeForwards()
        {
            LevelLayout level = LevelLayout.FromJson(Base);
            RoomLayout a = Room(level, "Room_A");
            var sockets = GreyboxRoomSolver.SolveSockets(a);
            SocketSpec front = sockets.Single(s => s.SocketId == "A_2"), back = sockets.Single(s => s.SocketId == "A_3");
            Assert.AreEqual(Vector3.zero, front.Position);
            Assert.AreEqual(Vector3.zero, back.Position);
            Assert.That(Vector3.Distance(front.Rotation * Vector3.forward, Vector3.back), Is.LessThan(1e-5f), "front forward = −facing");
            Assert.That(Vector3.Distance(back.Rotation * Vector3.forward, Vector3.forward), Is.LessThan(1e-5f), "back forward = +facing");
            Assert.That(Vector3.Distance(front.Rotation * Vector3.up, Vector3.up), Is.LessThan(1e-5f));
            // Wall door unchanged and listed first.
            Assert.AreEqual("A_1", sockets[0].SocketId);
            Assert.That(Vector3.Distance(GreyboxRoomSolver.OutwardNormal(a.doors[0]), sockets[0].Rotation * Vector3.forward), Is.LessThan(1e-5f));
        }

        [Test]
        public void FaceParts_FrameHalvesAndBackToBackMembranes()
        {
            LevelLayout level = LevelLayout.FromJson(Base);
            var boxes = GreyboxRoomSolver.SolveBoxes(Room(level, "Room_A"));
            BoxSpec fm = boxes.Single(b => b.Name == "Membrane_A_2"), bm = boxes.Single(b => b.Name == "Membrane_A_3");
            Assert.AreEqual(0.01f, fm.Center.z, 1e-5f, "front film on the front (+Z) side");
            Assert.AreEqual(-0.01f, bm.Center.z, 1e-5f, "back film on the back side");
            Assert.AreEqual(1.1f, fm.Center.y, 1e-5f);
            Assert.AreEqual(new Vector3(2.2f, 2.2f, 0.02f), fm.Size);
            Assert.IsTrue(fm.HasCollider && bm.HasCollider);
            foreach (string face in new[] { "A_2", "A_3" })
                foreach (string part in new[] { "JambL", "JambR", "Head" })
                {
                    BoxSpec b = boxes.Single(x => x.Name == $"DoorFrame_{face}_{part}");
                    Assert.IsTrue(b.HasCollider, "frame halves are solid");
                    Assert.AreEqual(GreyboxPart.DoorFrame, b.Part, "red face = Signal Red frame");
                    Assert.AreEqual(face == "A_2" ? 0.05f : -0.05f, b.Center.z, 1e-5f);
                    // Nothing solid inside the clear opening.
                    Bounds opening = new Bounds(new Vector3(0f, 1.1f, 0f), new Vector3(2.2f - 1e-3f, 2.2f - 1e-3f, 0.2f));
                    Assert.IsFalse(opening.Intersects(new Bounds(b.Center, b.Size - Vector3.one * 2e-3f)), b.Name);
                }
            // Fixed faces use the Navy frame.
            LevelLayout fixedLevel = LevelLayout.FromJson(Base.Replace(@"""socketId"": ""A_3"", ""kind"": ""Reconfigurable""", @"""socketId"": ""A_3"", ""kind"": ""Fixed"""));
            Assert.AreEqual(GreyboxPart.DoorFrameFixed,
                GreyboxRoomSolver.SolveBoxes(Room(fixedLevel, "Room_A")).Single(b => b.Name == "DoorFrame_A_3_Head").Part);
        }

        [Test]
        public void Faces_AreOrdinarySocketsOfTheRoom()
        {
            LevelLayout level = LevelLayout.FromJson(Base);
            RoomGraph graph = RoomGraph.FromLayout(level);
            CollectionAssert.AreEquivalent(new[] { "A_1", "A_2", "A_3" }, graph.Room("Room_A").SocketIds);
            Assert.AreEqual("Room_A", graph.Socket("A_3").RoomId);
            Assert.AreEqual(SocketKind.Reconfigurable, graph.Socket("A_3").Kind);
            Assert.AreEqual("B_1", graph.PartnerOf("A_2"));
            Assert.AreEqual("TF_A_1", graph.StandingDoorOf("A_2"));
            Assert.AreEqual("TF_A_1", graph.StandingDoorOf("A_3"));
            Assert.IsNull(graph.StandingDoorOf("A_1"));
            var names = DoorLabels.DisplayNames(level);
            Assert.AreEqual("A-1", names["A_1"]);
            Assert.AreEqual("A-2", names["A_2"]);
            Assert.AreEqual("A-3", names["A_3"]);
            Assert.AreSame(level.StandingDoorOf("A_3"), Room(level, "Room_A").standingDoors[0]);
            Assert.IsTrue(Room(level, "Room_A").FindDoorOrFace("A_3").IsStandingBack);
        }

        [Test]
        public void Connect_FrontToBack_IsRejected_OtherFacesLinkNormally()
        {
            RoomGraph graph = RoomGraph.FromLayout(LevelLayout.FromJson(Base));
            foreach (string id in new[] { "A_1", "A_2", "A_3", "B_1" }) graph.Discover(id);
            Assert.AreEqual(ConnectRejection.SameStandingDoor, graph.CheckConnect("A_3", "A_2"));
            Assert.AreEqual(ConnectRejection.SameStandingDoor, graph.CheckConnect("A_2", "A_3"));
            ConnectResult refused = graph.Connect("A_3", "A_2");
            Assert.AreEqual(ConnectRejection.SameStandingDoor, refused.Rejection);
            Assert.AreEqual("B_1", graph.PartnerOf("A_2"), "graph unchanged");
            Assert.IsNull(graph.PartnerOf("A_3"));
            Assert.IsTrue(graph.Connect("A_3", "A_1").Succeeded, "a face links to a wall door of its own room");
            Assert.IsTrue(graph.Connect("A_3", "B_1").Succeeded, "replacement semantics as usual");
            Assert.IsNull(graph.PartnerOf("A_2"));
            Assert.AreEqual("connect.reject.sameStandingDoor", ConnectController.RejectionKey(ConnectRejection.SameStandingDoor));
        }

        // ---------------------------------------------------------------- crosshair facing rule

        [Test]
        public void Aim_OnlyAFaceLookingAtTheEye()
        {
            var front = new DoorFrame(new Vector3(0f, 1.1f, 0f), Quaternion.LookRotation(Vector3.back), 2.2f, 2.2f, 0.25f,
                Vector3.down, Vector3.zero);
            var back = new DoorFrame(new Vector3(0f, 1.1f, 0f), Quaternion.LookRotation(Vector3.forward), 2.2f, 2.2f, 0.25f,
                Vector3.down, Vector3.zero);
            Vector3 eye = new Vector3(0f, 1.6f, 3f), look = (new Vector3(0f, 1.1f, 0f) - eye).normalized;
            Assert.IsTrue(SocketAim.Intersects(eye, look, front, 20f, out _), "front face, seen from the front");
            Assert.IsFalse(SocketAim.Intersects(eye, look, back, 20f, out _), "back face, seen from the front");
            // Wall door seen from inside its room (looking out along its forward): unchanged.
            var wall = new DoorFrame(new Vector3(0f, 1.1f, 5f), Quaternion.LookRotation(Vector3.forward), 2.2f, 2.2f, 0.25f,
                Vector3.down, Vector3.zero);
            Assert.IsTrue(SocketAim.Intersects(Vector3.up * 1.6f, Vector3.forward, wall, 20f, out float d));
            Assert.AreEqual(5f, d, 1e-4f);
        }

        // ---------------------------------------------------------------- §3.3 validation

        [Test]
        public void Sandbox_Parses()
        {
            string path = Path.Combine(Application.dataPath, "_Project/Data/Levels/Sandbox_SnowInn_TwoFace_01.json");
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
            Assert.IsTrue(level.HasStandingDoors);
            RoomGraph graph = RoomGraph.FromLayout(level);
            Assert.AreEqual("Socket_K_01", graph.PartnerOf("Socket_Y_01"));
            Assert.IsNull(graph.PartnerOf("Socket_Y_02"));
            Assert.AreEqual(SocketKind.Fixed, graph.Socket("Socket_Y_01").Kind);
            Assert.AreEqual(SocketKind.Reconfigurable, graph.Socket("Socket_Y_02").Kind);
        }

        [Test]
        public void LevelsWithoutStandingDoors_AreUntouched()
        {
            LevelLayout level = LevelLayout.FromJson(Base.Replace(@"""standingDoors""", @"""standingDoorsX""")
                .Replace(@"""connections"": [ { ""a"": ""A_2"", ""b"": ""B_1"" } ]", @"""connections"": []"));
            Assert.IsFalse(level.HasStandingDoors);
            Assert.AreEqual(1, GreyboxRoomSolver.SolveSockets(Room(level, "Room_A")).Count);
        }

        [Test] public void MissingId_IsRejected() => AssertRejected(@"""id"": ""TF_A_1"", ", "", "standing door '#0'", "'id'");

        [Test] public void BadFacing_IsRejected() =>
            AssertRejected(@"""facing"": ""North""", @"""facing"": ""Up""", "Level 'Ch6_SD'", "standing door 'TF_A_1'", "facing 'Up'");

        [Test] public void SameSocketOnBothFaces_IsRejected() =>
            AssertRejected(@"""socketId"": ""A_3""", @"""socketId"": ""A_2""", "Room 'Room_A' standing door 'TF_A_1'", "different socket ids");

        [Test] public void FaceSocketClashingWithAWallDoor_IsRejected() =>
            AssertRejected(@"""socketId"": ""A_3""", @"""socketId"": ""A_1""", "standing door 'TF_A_1'", "duplicate socketId 'A_1'");

        [Test] public void FoldFace_IsRejected() =>
            AssertRejected(@"""socketId"": ""A_3"", ""kind"": ""Reconfigurable""", @"""socketId"": ""A_3"", ""kind"": ""Fold""",
                "standing door 'TF_A_1'", "Fixed or Reconfigurable");

        [Test] public void PassRuleWithoutObjectTraversal_IsRejected() =>
            AssertRejected(@"""socketId"": ""A_3"", ""kind"": ""Reconfigurable""",
                @"""socketId"": ""A_3"", ""kind"": ""Reconfigurable"", ""passes"": ""PlayerOnly""", "objectTraversal");

        [Test] public void RotatableRoom_IsRejected() =>
            AssertRejected(@"""size"": { ""x"": 10, ""y"": 4, ""z"": 10 }, ""ceiling"": true,",
                @"""size"": { ""x"": 10, ""y"": 10, ""z"": 10 }, ""ceiling"": true, ""rotation"": { ""allowedAxes"": [""X""] },",
                "standing door 'TF_A_1'", "rotatable");

        [Test] public void SidewaysGravity_IsRejected() =>
            AssertRejected(@"""size"": { ""x"": 10, ""y"": 4, ""z"": 10 }, ""ceiling"": true,",
                @"""size"": { ""x"": 10, ""y"": 4, ""z"": 10 }, ""ceiling"": true, ""gravity"": { ""x"": 1, ""y"": 0, ""z"": 0 },",
                "standing door 'TF_A_1'", "gravity -Y");

        [Test] public void RaisedSill_IsRejected() =>
            AssertRejected(@"""center"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""facing""", @"""center"": { ""x"": 0, ""y"": 0.5, ""z"": 0 }, ""facing""",
                "standing door 'TF_A_1'", "center.y");

        [Test] public void ClearSpaceOutsideTheRoom_IsRejected() =>
            AssertRejected(@"""center"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""facing""", @"""center"": { ""x"": 0, ""y"": 0, ""z"": 3.5 }, ""facing""",
                "standing door 'TF_A_1'", "clear space");

        [Test] public void ClearSpaceOverlappingAFixture_IsRejected() =>
            AssertRejected(@"""center"": { ""x"": 4, ""y"": 0.5, ""z"": 4 }", @"""center"": { ""x"": 1, ""y"": 0.5, ""z"": 1.2 }",
                "standing door 'TF_A_1'", "fixture 'Crate_A'");

        [Test] public void InitialLinkBetweenTheTwoFaces_IsRejected() =>
            AssertRejected(@"""connections"": [ { ""a"": ""A_2"", ""b"": ""B_1"" } ]", @"""connections"": [ { ""a"": ""A_2"", ""b"": ""A_3"" } ]",
                "front and back of standing door 'TF_A_1'");

        [Test] public void Sun_IsRejected() =>
            AssertRejected(@"""connections"":", @"""sun"": { ""direction"": { ""x"": 0, ""y"": -1, ""z"": 0 } }, ""connections"":", "'sun'", "P1");

        [Test] public void Aperture_IsRejected() =>
            AssertRejected(@"""doors"": [ { ""socketId"": ""B_1""",
                @"""apertures"": [ { ""id"": ""Ap_B"", ""wall"": ""Ceiling"", ""offset"": 0, ""offsetZ"": 0 } ], ""doors"": [ { ""socketId"": ""B_1""",
                "sun", "P1", "apertures");

        [Test] public void DuplicateStandingDoorId_IsRejected() =>
            AssertRejected(@"""doors"": [ { ""socketId"": ""B_1""",
                @"""standingDoors"": [ { ""id"": ""TF_A_1"", ""center"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""facing"": ""East"", ""front"": { ""socketId"": ""B_3"" }, ""back"": { ""socketId"": ""B_4"" } } ], ""doors"": [ { ""socketId"": ""B_1""",
                "Room 'Room_B' standing door 'TF_A_1'", "duplicate standing door id");
    }
}
