using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Validate-then-commit ROTATE on a real built shell (no player: occupants are plain capsules).
    /// Room: Sandbox_Rotation_01's 8 m cube at the origin, pivot (0, 4, 0), axis X, ceiling hatch at z = 2.75.
    /// </summary>
    public class RoomRotationTransactionTests
    {
        const string RotationJson = LevelSceneGenerator.LevelsFolder + "/Sandbox_Rotation_01.json";
        const float Eps = 1e-4f;

        readonly List<GameObject> m_Created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in m_Created)
                if (go != null) Object.DestroyImmediate(go);
            m_Created.Clear();
        }

        static RoomLayout RotationRoom() => LevelLayout.FromJson(File.ReadAllText(RotationJson)).rooms[0];

        RoomShell Build(RoomLayout layout = null)
        {
            GameObject go = GreyboxRoomBuilder.Build(layout ?? RotationRoom(), default);
            m_Created.Add(go);
            Physics.SyncTransforms();
            return go.GetComponent<RoomShell>();
        }

        /// <summary>A 1.8 m player capsule standing on the floor (half a skin up), feet at (x, 0, z).</summary>
        static RotationOccupant Standing(float x, float z, float feetY = 0.01f)
        {
            return new RotationOccupant(new Vector3(x, feetY + 0.9f, z), Vector3.up, 1.8f, 0.35f, 1.65f);
        }

        static void AssertPose(RoomShell room, Vector3 position, Quaternion rotation, string message)
        {
            Assert.Less((room.transform.position - position).magnitude, Eps, $"{message}: position");
            Assert.Less(Quaternion.Angle(room.transform.rotation, rotation), 1e-3f, $"{message}: rotation");
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void FourCommittedTurns_ReturnToInitialPose(int direction)
        {
            RoomShell room = Build();
            Vector3 startPosition = room.transform.position;
            Quaternion startRotation = room.transform.rotation;
            var occupants = new[] { Standing(0f, 0f) };

            for (int i = 1; i <= 4; i++)
            {
                var tx = RoomRotationTransaction.Begin(room, RotationAxis.X, direction, occupants);
                Assert.AreEqual(RotationRejection.None, tx.Rejection, $"turn {i}");
                tx.SetProgress(0.5f);
                tx.Commit();
                Assert.AreEqual(RotationTransactionState.Committed, tx.State);
                Assert.IsNull(room.ActiveTransaction, "lock released");
                Assert.AreEqual(RoomRotationMath.WrapQuarterTurns(i * direction), room.QuarterTurns);
                Assert.Less((room.transform.TransformPoint(room.LocalPivot) - room.PivotWorld).magnitude, Eps, "pivot fixed");
            }

            AssertPose(room, startPosition, startRotation, "after four turns");
            Assert.AreEqual(0, room.QuarterTurns);
            Assert.Less((room.LocalDown - Vector3.down).magnitude, Eps);
        }

        [Test]
        public void PlusTurn_BringsCeilingDoorToFootOfNorthWall()
        {
            RoomShell room = Build();
            RoomRotationTransaction.Begin(room, RotationAxis.X, +1).Commit();

            DoorOpening door = room.Doors[0];
            Assert.Less((room.LocalDown - Vector3.forward).magnitude, Eps, "north wall is the floor");
            Assert.Greater(Vector3.Dot(door.socket.forward, Vector3.forward), 0.999f, "door faces north");
            Assert.Greater(Vector3.Dot(door.socket.up, Vector3.up), 0.999f, "door stands upright");
            // Sill 0.15 m above the floor (the ring frame), on the north wall's centre plane.
            Assert.AreEqual(0.15f, door.socket.position.y, Eps);
            Assert.AreEqual(4.125f, door.socket.position.z, Eps);
        }

        [Test]
        public void OutsideSafetyBand_IsRejectedAndChangesNothing()
        {
            RoomShell room = Build();
            Vector3 position = room.transform.position;
            Quaternion rotation = room.transform.rotation;

            var tx = RoomRotationTransaction.Begin(room, RotationAxis.X, +1, new[] { Standing(0f, 3.2f) });

            Assert.AreEqual(RotationTransactionState.Rejected, tx.State);
            Assert.AreEqual(RotationRejection.OutsideSafetyBand, tx.Rejection);
            Assert.IsNull(room.ActiveTransaction);
            Assert.AreEqual(0, room.QuarterTurns);
            AssertPose(room, position, rotation, "rejected");
            Assert.Throws<InvalidOperationException>(() => tx.Commit());
        }

        [Test]
        public void InsideBandNearItsEdge_IsAccepted()
        {
            RoomShell room = Build();
            float half = RoomRotationMath.BandHalfWidth(8f, 0.4f, 1.65f);
            Assert.AreEqual(RotationRejection.None,
                RoomRotationTransaction.Check(room, RotationAxis.X, +1, new[] { Standing(3.5f, half - 0.05f) }));
            Assert.AreEqual(RotationRejection.OutsideSafetyBand,
                RoomRotationTransaction.Check(room, RotationAxis.X, +1, new[] { Standing(0f, half + 0.05f) }));
        }

        [Test]
        public void OccupantOutsideRoom_IsRejected()
        {
            RoomShell room = Build();
            var tx = RoomRotationTransaction.Begin(room, RotationAxis.X, +1, new[] { Standing(0f, 6f) });
            Assert.AreEqual(RotationRejection.OccupantOutsideRoom, tx.Rejection);
        }

        [Test]
        public void StandingOnHatch_IsRejectedAsDoorway()
        {
            RoomLayout layout = RotationRoom();
            DoorLayout hatch = layout.doors[0];
            hatch.wall = "Floor";
            hatch.offsetZ = 0f;
            RoomShell room = Build(layout);

            var tx = RoomRotationTransaction.Begin(room, RotationAxis.X, +1, new[] { Standing(0f, 0f) });
            Assert.AreEqual(RotationRejection.InDoorway, tx.Rejection);
            Assert.AreEqual(RotationRejection.None,
                RoomRotationTransaction.Check(room, RotationAxis.X, +1, new[] { Standing(0f, -2.2f) }), "beside the hatch");
        }

        [Test]
        public void FixtureLandingOnOccupant_BlocksOnlyThatDirection()
        {
            RoomShell room = Build();
            // A 1 m block on the south wall at pivot height. −90° brings the south wall down: the block lands on the
            // floor centre. +90° sends it to the ceiling.
            var block = new GameObject("Fixture");
            block.transform.SetParent(room.CollisionRoot, false);
            block.transform.localPosition = room.LocalPivot + new Vector3(0f, 0f, -3.5f);
            block.AddComponent<BoxCollider>();
            Physics.SyncTransforms();
            var occupants = new[] { Standing(0f, 0f) };

            var minus = RoomRotationTransaction.Begin(room, RotationAxis.X, -1, occupants);
            Assert.AreEqual(RotationRejection.TargetPoseBlocked, minus.Rejection);
            Assert.IsNull(room.ActiveTransaction);

            var plus = RoomRotationTransaction.Begin(room, RotationAxis.X, +1, occupants);
            Assert.AreEqual(RotationRejection.None, plus.Rejection);
            plus.Rollback();
        }

        [Test]
        public void SecondTransaction_IsBusyUntilFirstEnds()
        {
            RoomShell room = Build();
            var first = RoomRotationTransaction.Begin(room, RotationAxis.X, +1);
            var second = RoomRotationTransaction.Begin(room, RotationAxis.X, -1);

            Assert.AreEqual(RotationRejection.Busy, second.Rejection);
            Assert.AreSame(first, room.ActiveTransaction);
            first.Commit();
            Assert.AreEqual(RotationRejection.None, RoomRotationTransaction.Check(room, RotationAxis.X, -1, null));
        }

        [Test]
        public void WrongAxisOrDirection_IsRejected()
        {
            RoomShell room = Build();
            Assert.AreEqual(RotationRejection.AxisNotAllowed, RoomRotationTransaction.Begin(room, RotationAxis.Z, 1).Rejection);
            Assert.AreEqual(RotationRejection.InvalidDirection, RoomRotationTransaction.Begin(room, RotationAxis.X, 2).Rejection);
        }

        [Test]
        public void RollbackMidAnimation_RestoresExactPose()
        {
            RoomShell room = Build();
            Vector3 position = room.transform.position;
            Quaternion rotation = room.transform.rotation;

            var tx = RoomRotationTransaction.Begin(room, RotationAxis.X, +1);
            tx.SetProgress(0.4f);
            Assert.AreEqual(RotationTransactionState.Animating, tx.State);
            Assert.Greater(Quaternion.Angle(rotation, room.transform.rotation), 30f, "visibly turned");
            Assert.Less((room.transform.TransformPoint(room.LocalPivot) - room.PivotWorld).magnitude, Eps, "turns about the pivot");

            tx.Rollback();
            Assert.AreEqual(RotationTransactionState.RolledBack, tx.State);
            AssertPose(room, position, rotation, "rolled back");
            Assert.AreEqual(0, room.QuarterTurns);
            Assert.IsNull(room.ActiveTransaction);
            Assert.Throws<InvalidOperationException>(() => tx.Commit());
        }

        [Test]
        public void ThrowingListener_DoesNotUndoCommittedTurn()
        {
            RoomShell room = Build();
            room.Rotated += _ => throw new InvalidOperationException("listener failure");
            LogAssert.Expect(LogType.Exception, new Regex("listener failure"));

            var tx = RoomRotationTransaction.Begin(room, RotationAxis.X, +1);
            tx.Commit();

            Assert.AreEqual(RotationTransactionState.Committed, tx.State);
            Assert.AreEqual(1, room.QuarterTurns);
            AssertPose(room, tx.TargetPosition, tx.TargetRotation, "committed");
        }

        [Test]
        public void InitialQuarterTurns_StartsShellTurned()
        {
            RoomLayout layout = RotationRoom();
            layout.rotation.initialQuarterTurns = -1;
            RoomShell room = Build(layout);

            Assert.AreEqual(3, room.QuarterTurns);
            Assert.Less((room.LocalDown - Vector3.back).magnitude, Eps, "south wall is the floor");
            Assert.Less((room.transform.TransformPoint(room.LocalPivot) - room.PivotWorld).magnitude, Eps);
        }
    }
}
