using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>GDD v1.1 §1.6 unit tests: d_local, four turns = identity, invariant bounds, safety band limits.</summary>
    public class RoomRotationMathTests
    {
        const string RotationJson = LevelSceneGenerator.LevelsFolder + "/Sandbox_Rotation_01.json";
        const float Eps = 1e-4f;

        static void AssertVector(Vector3 expected, Vector3 actual, string message = null)
        {
            Assert.Less((expected - actual).magnitude, Eps, $"{message} expected {expected} got {actual}");
        }

        [Test]
        public void PlusQuarterTurnAboutX_RollsCeilingNorth()
        {
            // §4.5: y' = −z, z' = y — the ceiling goes north, the north wall comes down to be the floor.
            Quaternion q = RoomRotationMath.QuarterTurn(RotationAxis.X, +1);
            AssertVector(Vector3.forward, q * Vector3.up, "ceiling normal");
            AssertVector(Vector3.down, q * Vector3.forward, "north wall normal");
            AssertVector(new Vector3(0f, -3f, 2f), q * new Vector3(0f, 2f, 3f));
        }

        [TestCase(RotationAxis.X, 1)]
        [TestCase(RotationAxis.X, -1)]
        [TestCase(RotationAxis.Z, 1)]
        public void FourQuarterTurns_AreIdentity(RotationAxis axis, int direction)
        {
            Quaternion q = Quaternion.identity;
            for (int i = 0; i < 4; i++)
                q = RoomRotationMath.SnapToAxisAligned(RoomRotationMath.QuarterTurn(axis, direction) * q);
            Assert.Less(Quaternion.Angle(Quaternion.identity, q), 1e-3f);
        }

        [Test]
        public void LocalDown_FollowsTheTurnWhileGravityStays()
        {
            Vector3 g = Vector3.down;
            Quaternion plus = RoomRotationMath.QuarterTurn(RotationAxis.X, +1);
            Quaternion minus = RoomRotationMath.QuarterTurn(RotationAxis.X, -1);

            AssertVector(Vector3.down, RoomRotationMath.LocalDown(Quaternion.identity, g), "0°");
            AssertVector(Vector3.forward, RoomRotationMath.LocalDown(plus, g), "+90°: north wall is the floor");
            AssertVector(Vector3.back, RoomRotationMath.LocalDown(minus, g), "−90°: south wall is the floor");
            AssertVector(Vector3.up, RoomRotationMath.LocalDown(plus * plus, g), "180°: ceiling is the floor");
        }

        [Test]
        public void SnapToAxisAligned_RemovesDrift()
        {
            Quaternion drifted = Quaternion.Euler(90.3f, -0.2f, 0.1f);
            Quaternion snapped = RoomRotationMath.SnapToAxisAligned(drifted);
            Assert.Less(Quaternion.Angle(Quaternion.Euler(90f, 0f, 0f), snapped), 1e-3f);
        }

        [Test]
        public void RootPositionFor_KeepsPivotFixed()
        {
            var pivot = new Vector3(1f, 4f, 20f);
            var localPivot = new Vector3(0f, 4f, 0f);
            Quaternion q = RoomRotationMath.QuarterTurn(RotationAxis.X, +1);
            Vector3 root = RoomRotationMath.RootPositionFor(pivot, localPivot, q);
            AssertVector(pivot, root + q * localPivot);
            // Same as rotating the unrotated root about the pivot (§1.6 formula).
            RoomRotationMath.RotateAboutPivot(pivot, q, pivot - localPivot, Quaternion.identity, out Vector3 viaFormula, out _);
            AssertVector(viaFormula, root);
        }

        [Test]
        public void CubeShell_WorldBoundsUnchangedByAnyTurn()
        {
            RoomLayout room = LevelLayout.FromJson(File.ReadAllText(RotationJson)).rooms[0];
            var solid = GreyboxRoomSolver.SolveBoxes(room).Where(b => b.HasCollider).ToList();
            Vector3 pivot = room.CellCenter;

            Bounds WorldBounds(Quaternion q)
            {
                Vector3 root = RoomRotationMath.RootPositionFor(pivot, room.LocalPivot, q);
                var bounds = new Bounds(root + q * solid[0].Center, Vector3.zero);
                foreach (var box in solid)
                {
                    for (int corner = 0; corner < 8; corner++)
                    {
                        var sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                        bounds.Encapsulate(root + q * (box.Center + Vector3.Scale(sign, box.Size * 0.5f)));
                    }
                }
                return bounds;
            }

            Bounds initial = WorldBounds(Quaternion.identity);
            AssertVector(pivot, initial.center, "outer shell is centred on the pivot");
            Quaternion q = Quaternion.identity;
            for (int i = 1; i <= 3; i++)
            {
                q = RoomRotationMath.QuarterTurn(RotationAxis.X, +1) * q;
                Bounds turned = WorldBounds(q);
                AssertVector(initial.min, turned.min, $"{i * 90}° min");
                AssertVector(initial.max, turned.max, $"{i * 90}° max");
            }
        }

        [Test]
        public void SafetyBand_BoundaryValues()
        {
            // 8 m cube, 0.4 m margin: R = 3.6 m (§1.5.2).
            Assert.AreEqual(3.6f, RoomRotationMath.SafetyRadius(8f, 0.4f), Eps);
            Vector3 pivot = new Vector3(0f, 4f, 0f);
            Vector3 axis = Vector3.right;

            Assert.IsTrue(RoomRotationMath.IsInSafetyBand(pivot + new Vector3(3f, 0f, 3.6f), pivot, axis, 8f, 0.4f), "on the limit");
            Assert.IsFalse(RoomRotationMath.IsInSafetyBand(pivot + new Vector3(0f, 0f, 3.61f), pivot, axis, 8f, 0.4f), "just outside");
            Assert.IsTrue(RoomRotationMath.IsInSafetyBand(pivot + new Vector3(3.9f, 0f, 0f), pivot, axis, 8f, 0.4f),
                "distance along the axis does not count");

            // Standing on the floor with a 1.65 m eye: |z| ≤ √(3.6² − 2.35²) ≈ 2.727 m.
            float half = RoomRotationMath.BandHalfWidth(8f, 0.4f, 1.65f);
            Assert.AreEqual(Mathf.Sqrt(3.6f * 3.6f - 2.35f * 2.35f), half, Eps);
            Vector3 eyeOnEdge = new Vector3(0f, 1.65f, half);
            Assert.IsTrue(RoomRotationMath.IsInSafetyBand(eyeOnEdge, pivot, axis, 8f, 0.4f));
            Assert.IsFalse(RoomRotationMath.IsInSafetyBand(eyeOnEdge + Vector3.forward * 0.01f, pivot, axis, 8f, 0.4f));
        }

        [Test]
        public void AxisMustBePerpendicularToGravity()
        {
            Assert.IsTrue(RoomRotationMath.IsPerpendicularToGravity(RotationAxis.X, Vector3.down));
            Assert.IsTrue(RoomRotationMath.IsPerpendicularToGravity(RotationAxis.Z, Vector3.down));
            Assert.IsFalse(RoomRotationMath.IsPerpendicularToGravity(RotationAxis.Y, Vector3.down));
            Assert.IsFalse(RoomRotationMath.IsPerpendicularToGravity(RotationAxis.X, Vector3.left));
        }

        [Test]
        public void EaseInOut_StartsAndEndsAtRest()
        {
            Assert.AreEqual(0f, RoomRotationMath.EaseInOut(0f), Eps);
            Assert.AreEqual(0.5f, RoomRotationMath.EaseInOut(0.5f), Eps);
            Assert.AreEqual(1f, RoomRotationMath.EaseInOut(1f), Eps);
            Assert.Less(RoomRotationMath.EaseInOut(0.05f), 0.01f);
        }
    }
}
