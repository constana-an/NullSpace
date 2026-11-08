using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class RoomPoseTests
    {
        [Test]
        public void All24_AreDistinctAxisAlignedRotations_WithStableIdentityAndFirstSteps()
        {
            Assert.AreEqual(24, RoomPose.All24.Count);
            Assert.AreEqual(0, RoomPose.Identity.Index);
            Assert.AreEqual(RoomPose.Identity, default(RoomPose));
            Assert.AreEqual(Quaternion.identity, RoomPose.Identity.Rotation);
            CollectionAssert.AreEqual(Enumerable.Range(0, 24), RoomPose.All24.Select(p => p.Index));
            Assert.AreEqual(1, RoomPose.Identity.Turn(RotationAxis.X, 1).Index);
            Assert.AreEqual(2, RoomPose.Identity.Turn(RotationAxis.Y, 1).Index);
            Assert.AreEqual(3, RoomPose.Identity.Turn(RotationAxis.Z, 1).Index);
            var distinct = new HashSet<RoomPose>(RoomPose.All24);
            Assert.AreEqual(24, distinct.Count);
            foreach (RoomPose a in RoomPose.All24)
            {
                Assert.AreEqual(a, RoomPose.FromRotation(a.Rotation));
                Assert.Less(Quaternion.Angle(a.Rotation, RoomRotationMath.SnapToAxisAligned(a.Rotation)), 0.01f);
                foreach (RoomPose b in RoomPose.All24)
                    if (a != b) Assert.Less(Mathf.Abs(Quaternion.Dot(a.Rotation, b.Rotation)), 0.9999f);
            }
        }

        [TestCase(RotationAxis.X)]
        [TestCase(RotationAxis.Y)]
        [TestCase(RotationAxis.Z)]
        public void Turns_AreClosedInvertibleAndHavePeriodFour(RotationAxis axis)
        {
            foreach (RoomPose pose in RoomPose.All24)
                foreach (int direction in new[] { -1, 1 })
                {
                    RoomPose next = pose.Turn(axis, direction);
                    CollectionAssert.Contains(RoomPose.All24, next);
                    Assert.AreEqual(pose, next.Turn(axis, -direction));
                    RoomPose fourth = pose;
                    for (int i = 0; i < 4; i++) fourth = fourth.Turn(axis, direction);
                    Assert.AreEqual(pose, fourth);
                    Assert.AreEqual(RoomPose.FromRotation(RoomRotationMath.QuarterTurn(axis, direction) * pose.Rotation), next);
                }
        }

        [Test]
        public void FromRotation_SnapsNoisyQuaternions_AndIgnoresQuaternionSign()
        {
            foreach (RoomPose pose in RoomPose.All24)
            {
                Quaternion q = Quaternion.Euler(0.2f, -0.3f, 0.1f) * pose.Rotation;
                Assert.AreEqual(pose, RoomPose.FromRotation(q));
                Assert.AreEqual(pose, RoomPose.FromRotation(new Quaternion(-q.x, -q.y, -q.z, -q.w)));
            }
        }

        [Test]
        public void FromTurns_LeftMultipliesInEnumerationOrder()
        {
            var steps = new[] { (RotationAxis.X, 1), (RotationAxis.Z, -1), (RotationAxis.Y, 1) };
            Quaternion expected = RoomRotationMath.QuarterTurn(RotationAxis.Y, 1)
                * RoomRotationMath.QuarterTurn(RotationAxis.Z, -1) * RoomRotationMath.QuarterTurn(RotationAxis.X, 1);
            Assert.AreEqual(RoomPose.FromRotation(expected), RoomPose.FromTurns(steps));
            Assert.AreEqual(RoomPose.Identity, RoomPose.FromTurns(new (RotationAxis, int)[0]));
        }

        [TestCase(RotationAxis.X)]
        [TestCase(RotationAxis.Y)]
        [TestCase(RotationAxis.Z)]
        public void SingleAxisInitialPose_MatchesExistingRoomShellQuarterTurnPlacement(RotationAxis axis)
        {
            var go = new GameObject("RoomPoseLegacyTest");
            try
            {
                RoomShell shell = go.AddComponent<RoomShell>();
                for (int turns = -5; turns <= 5; turns++)
                {
                    var room = new RoomLayout
                    {
                        roomId = "Legacy", position = new Vector3(3f, 5f, 7f), size = Vector3.one * 8f, ceiling = true,
                        rotation = new RotationLayout { allowedAxes = new List<string> { axis.ToString() }, initialQuarterTurns = turns }
                    };
                    shell.Configure(room, room.CellCenter, null, new List<DoorOpening>());
                    RoomPose pose = room.rotation.InitialPose;
                    Assert.Less(Quaternion.Angle(shell.transform.rotation, pose.Rotation), 0.01f, $"{axis} {turns}");
                    Assert.Less((shell.transform.position - RoomRotationMath.RootPositionFor(room.CellCenter, room.LocalPivot, pose.Rotation)).magnitude, 1e-4f);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
