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
    /// <summary>
    /// ROTATE × doors: door classes are read live from the turned shell (v1.1 §4.5 table), and traversal through a
    /// turned door maps correctly. Sandbox_Connect_01's Room_B: 8 m cube at z = 24, B_01 in the south wall (sill on the
    /// floor), B_02 in the ceiling at z = +2.75 with u = South. Room_C: west wall door C_01 at x = 19.875.
    /// </summary>
    public class DoorClassRotationTests
    {
        const string ConnectJson = LevelSceneGenerator.LevelsFolder + "/Sandbox_Connect_01.json";
        const float Eps = 1e-3f;

        readonly List<GameObject> m_Created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in m_Created) Object.DestroyImmediate(go);
            m_Created.Clear();
        }

        RoomShell Build(string roomId)
        {
            RoomLayout layout = LevelLayout.FromJson(File.ReadAllText(ConnectJson)).rooms.Single(r => r.roomId == roomId);
            GameObject go = GreyboxRoomBuilder.Build(layout, default);
            m_Created.Add(go);
            return go.GetComponent<RoomShell>();
        }

        static void Turn(RoomShell room, int direction)
        {
            var tx = RoomRotationTransaction.Begin(room, RotationAxis.X, direction);
            Assert.AreEqual(RotationRejection.None, tx.Rejection);
            tx.Commit();
        }

        static void AssertDoor(RoomShell room, string socketId, DoorClass expected, float? threshold = null)
        {
            DoorFrame frame = room.GetDoorFrame(socketId);
            Assert.AreEqual(expected, frame.Class, $"{socketId} at {room.QuarterTurns * 90}°");
            if (threshold.HasValue)
                Assert.AreEqual(threshold.Value, frame.Threshold, Eps, $"{socketId} threshold at {room.QuarterTurns * 90}°");
        }

        [Test]
        public void DoorClasses_FollowEveryQuarterTurn()
        {
            RoomShell b = Build("Room_B");

            AssertDoor(b, "Socket_B_02", DoorClass.CeilingHatch);
            AssertDoor(b, "Socket_B_01", DoorClass.LowWall, 0f);

            Turn(b, +1); // +90: ceiling rolls north
            AssertDoor(b, "Socket_B_02", DoorClass.LowWall, 0.15f); // upright at the foot of the north wall (ring frame sill)
            AssertDoor(b, "Socket_B_01", DoorClass.CeilingHatch);

            Turn(b, +1); // 180
            AssertDoor(b, "Socket_B_02", DoorClass.FloorHatch);
            AssertDoor(b, "Socket_B_01", DoorClass.HighWall, 5.8f);

            Turn(b, +1); // 270 = −90: the trap pose
            AssertDoor(b, "Socket_B_02", DoorClass.HighWall, 5.65f);
            AssertDoor(b, "Socket_B_01", DoorClass.FloorHatch);
        }

        [Test]
        public void AfterPlusTurn_CeilingDoorLeadsUprightIntoC()
        {
            RoomShell b = Build("Room_B");
            RoomShell c = Build("Room_C");
            Turn(b, +1);
            DoorFrame source = b.GetDoorFrame("Socket_B_02");
            DoorFrame target = c.GetDoorFrame("Socket_C_01");

            // Walking north through B_02, standing on its 0.15 m ring-frame sill.
            Vector3 position = source.Center + new Vector3(0f, -0.2f, 0.01f);
            var body = new TraversalBody
            {
                Position = position, Up = Vector3.up, Forward = Vector3.forward, Velocity = new Vector3(0f, 0f, 4f),
                Radius = 0.35f, Height = 1.8f
            };
            Assert.IsTrue(DoorTraversalSolver.HasCrossed(source, position - Vector3.forward * 0.1f, position, body.Velocity, 0.35f));

            TraversalResult r = DoorTraversalSolver.Solve(source, target, body);

            Assert.IsTrue(r.Compatible, "upright wall door → upright wall door");
            Assert.Less((r.Velocity - new Vector3(4f, 0f, 0f)).magnitude, Eps, "walks east into C");
            Assert.Less((r.Forward - Vector3.right).magnitude, Eps);
            Assert.AreEqual(0.9f, r.Position.y, Eps, "feet on C's floor");
            Assert.True(c.Contains(r.Position + Vector3.right * 0.4f), "just inside C");

            // Unrotated, the same door is a ceiling hatch: walking into C from it would be a drop-in, incompatible.
            Turn(b, -1);
            Assert.IsFalse(DoorTraversalSolver.IsCompatible(b.GetDoorFrame("Socket_B_02"), target));
        }
    }
}
