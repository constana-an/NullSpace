using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class MovableBodyMathTests
    {
        const float Eps = 1e-5f;

        static readonly Vector3[] GravityDirections =
        {
            Vector3.right, Vector3.left, Vector3.up,
            Vector3.down, Vector3.forward, Vector3.back
        };

        [Test]
        public void Constants_MatchFrozenContract()
        {
            Assert.AreEqual(2f, MovableBodyMath.PushSpeed);
            Assert.AreEqual(9.81f, MovableBodyMath.FallAcceleration);
            Assert.AreEqual(20f, MovableBodyMath.TerminalSpeed);
        }

        [TestCaseSource(nameof(GravityDirections))]
        public void PushAxis_SnapsToDominantPlanarComponent(Vector3 gravity)
        {
            foreach (Vector3 expected in GravityDirections)
            {
                if (Vector3.Dot(expected, gravity) != 0f) continue;
                Vector3 minor = Vector3.Cross(gravity, expected);
                Vector3[] moves =
                {
                    expected,
                    expected * 2f + minor * 0.4f,
                    expected * 2f - minor * 0.4f + gravity * 100f,
                    expected * 0.02f + minor * 0.004f - gravity * 50f
                };
                foreach (Vector3 move in moves)
                {
                    Vector3 actual = MovableBodyMath.PushAxis(move, gravity);
                    string context = $"move={move}, gravity={gravity}";
                    Assert.AreEqual(expected, actual, context);
                    Assert.AreEqual(0f, Vector3.Dot(actual, gravity), Eps, context);
                    Assert.AreEqual(1f, actual.magnitude, Eps, context);
                    Assert.AreEqual(1f, Mathf.Abs(actual.x) + Mathf.Abs(actual.y) + Mathf.Abs(actual.z), Eps, context);
                }
            }
        }

        [TestCaseSource(nameof(GravityDirections))]
        public void PushAxis_ZeroOrNegligiblePlanarMovement_ReturnsZero(Vector3 gravity)
        {
            Vector3 planar = Vector3.Cross(gravity,
                Mathf.Abs(gravity.x) == 1f ? Vector3.up : Vector3.right);
            Vector3[] moves =
            {
                Vector3.zero, gravity * 10f, -gravity * 10f,
                planar * 0.00005f, gravity * 10f + planar * 0.00005f
            };
            foreach (Vector3 move in moves)
                Assert.AreEqual(Vector3.zero, MovableBodyMath.PushAxis(move, gravity), $"move={move}");
        }

        [TestCaseSource(nameof(GravityDirections))]
        public void PushAxis_TiesWithinToleranceReturnZero_OutsideToleranceSnaps(Vector3 gravity)
        {
            foreach (Vector3 axis in GravityDirections)
            {
                if (Vector3.Dot(axis, gravity) != 0f) continue;
                Vector3 other = Vector3.Cross(gravity, axis);
                foreach (float sign in new[] { -1f, 1f })
                {
                    Vector3 tied = axis + other * sign + gravity * 5f;
                    Vector3 nearTie = axis * 1.0009f + other * sign + gravity * 5f;
                    Vector3 dominant = axis * 1.0011f + other * sign + gravity * 5f;
                    Assert.AreEqual(Vector3.zero, MovableBodyMath.PushAxis(tied, gravity), $"tie={tied}");
                    Assert.AreEqual(Vector3.zero, MovableBodyMath.PushAxis(nearTie, gravity), $"near tie={nearTie}");
                    Assert.AreEqual(axis, MovableBodyMath.PushAxis(dominant, gravity), $"dominant={dominant}");
                }
            }
        }

        [TestCase(0f, 0.1f, 0.981f)]
        [TestCase(3f, 0.2f, 4.962f)]
        [TestCase(10f, 0.25f, 12.4525f)]
        public void StepFallSpeed_Accelerates(float speed, float dt, float expected)
        {
            Assert.AreEqual(expected, MovableBodyMath.StepFallSpeed(speed, dt), Eps);
        }

        [TestCase(19f, 1f)]
        [TestCase(0f, 3f)]
        [TestCase(20f, 0.1f)]
        public void StepFallSpeed_ClampsToTerminalSpeed(float speed, float dt)
        {
            Assert.AreEqual(20f, MovableBodyMath.StepFallSpeed(speed, dt), Eps);
        }

        [TestCase(0f)]
        [TestCase(7.5f)]
        [TestCase(20f)]
        public void StepFallSpeed_ZeroDtPreservesSpeed(float speed)
        {
            Assert.AreEqual(speed, MovableBodyMath.StepFallSpeed(speed, 0f), Eps);
        }
    }
}
