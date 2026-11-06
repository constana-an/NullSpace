using NullSpace.Player;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>S9B SYS-20: air input changes components relative to wish, without braking launch speed.</summary>
    public class AirControlTests
    {
        const float WalkSpeed = 4.5f;
        const float Acceleration = 6f;
        const float Eps = 1e-3f;

        static void AssertVector(Vector3 expected, Vector3 actual) =>
            Assert.LessOrEqual(Vector3.Distance(expected, actual), Eps);

        [TestCase(0f, 0.25f, 1.5f)]
        [TestCase(2f, 0.25f, 3.5f)]
        [TestCase(-3f, 0.25f, -1.5f)]
        [TestCase(4.4f, 0.25f, 4.5f)]
        [TestCase(-3f, 10f, 4.5f)]
        public void BelowWalkSpeed_AcceleratesAlongWishWithoutOvershooting(float speed, float dt, float expected)
        {
            Vector3 result = AirControl.Step(Vector3.right * speed, Vector3.right, WalkSpeed, Acceleration, dt);
            AssertVector(Vector3.right * expected, result);
            Assert.LessOrEqual(Vector3.Dot(result, Vector3.right), WalkSpeed + Eps);
        }

        [TestCase(4.5f)]
        [TestCase(6.46f)]
        [TestCase(8f)]
        [TestCase(15f)]
        public void AtOrAboveWalkSpeed_AlongWishIsPreserved(float speed)
        {
            AssertVector(Vector3.right * speed,
                AirControl.Step(Vector3.right * speed, Vector3.right, WalkSpeed, Acceleration, 1f));
        }

        [TestCase(3f, 0.25f, 1.5f)]
        [TestCase(-3f, 0.25f, -1.5f)]
        [TestCase(0.2f, 0.25f, 0f)]
        [TestCase(-0.2f, 0.25f, 0f)]
        [TestCase(3f, 10f, 0f)]
        public void PerpendicularToWish_ConvergesToZeroWithoutCrossing(float sideways, float dt, float expected)
        {
            AssertVector(new Vector3(8f, 0f, expected), AirControl.Step(
                new Vector3(8f, 0f, sideways), Vector3.right, WalkSpeed, Acceleration, dt));
        }

        [Test]
        public void PerpendicularVector_ConvergesByMagnitudeInAnyGravityPlane()
        {
            // This horizontal plane has up = (0, 0.8, -0.6); the perpendicular vector has length 5.
            AssertVector(new Vector3(6f, 2.1f, 2.8f), AirControl.Step(
                new Vector3(6f, 3f, 4f), Vector3.right, WalkSpeed, Acceleration, 0.25f));
        }

        [Test]
        public void DiagonalWish_AcceleratesAndConvergesComponentsIndependently()
        {
            Vector3 wish = new Vector3(1f, 0f, 1f).normalized;
            Vector3 sideways = new Vector3(-1f, 0f, 1f).normalized;
            AssertVector(wish * 3.5f + sideways * 1.5f,
                AirControl.Step(wish * 2f + sideways * 3f, wish, WalkSpeed, Acceleration, 0.25f));
        }

        [TestCase(0f, 0f, 0f)]
        [TestCase(2f, 0f, -3f)]
        [TestCase(8f, 3f, 4f)]
        public void ZeroWish_ReturnsOriginalVelocity(float x, float y, float z)
        {
            var horizontal = new Vector3(x, y, z);
            Assert.AreEqual(horizontal, AirControl.Step(horizontal, Vector3.zero, WalkSpeed, Acceleration, 10f));
        }

        [TestCase(-3f)]
        [TestCase(2f)]
        [TestCase(8f)]
        public void ZeroDeltaTime_ReturnsOriginalVelocity(float along)
        {
            var horizontal = new Vector3(along, 0f, 3f);
            AssertVector(horizontal, AirControl.Step(horizontal, Vector3.right, WalkSpeed, Acceleration, 0f));
        }

        [Test]
        public void EightMetresPerSecond_HoldingSameDirectionForWholeFlightDoesNotBrake()
        {
            Vector3 wish = new Vector3(1f, 0f, 1f).normalized;
            Vector3 initial = wish * 8f;
            Vector3 horizontal = initial;
            for (int i = 0; i < 120; i++)
                horizontal = AirControl.Step(horizontal, wish, WalkSpeed, Acceleration, 1f / 60f);
            AssertVector(initial, horizontal);
        }
    }
}
