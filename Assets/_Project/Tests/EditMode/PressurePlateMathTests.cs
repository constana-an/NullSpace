using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class PressurePlateMathTests
    {
        const float Eps = 1e-6f;

        static readonly Vector3[] GravityDirections =
        {
            Vector3.right, Vector3.left, Vector3.up,
            Vector3.down, Vector3.forward, Vector3.back
        };

        [Test]
        public void Debounce_MatchesFrozenContract()
        {
            Assert.AreEqual(0.1f, PressurePlateMath.Debounce);
        }

        [TestCaseSource(nameof(GravityDirections))]
        public void IsFloorFacing_OnlyOppositeGravityIsFloor(Vector3 gravity)
        {
            foreach (Vector3 normal in GravityDirections)
                Assert.AreEqual(normal == -gravity, PressurePlateMath.IsFloorFacing(normal, gravity),
                    $"normal={normal}, gravity={gravity}");
        }

        [TestCaseSource(nameof(GravityDirections))]
        public void IsFloorFacing_RequiresDotStrictlyAbovePoint99(Vector3 gravity)
        {
            Vector3 tangent = Vector3.Cross(gravity,
                Mathf.Abs(gravity.x) == 1f ? Vector3.up : Vector3.right);
            foreach (float dot in new[] { 0.9899f, 0.99f, 0.9901f })
            {
                Vector3 normal = -gravity * dot + tangent * Mathf.Sqrt(1f - dot * dot);
                Assert.AreEqual(dot > 0.99f, PressurePlateMath.IsFloorFacing(normal, gravity),
                    $"dot={dot}, gravity={gravity}");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Debounced_BelowThresholdKeepsStateAndAccumulatesTimer(bool current)
        {
            var first = PressurePlateMath.Debounced(current, !current, 0f, 0.04f);
            Assert.AreEqual(current, first.state);
            Assert.AreEqual(0.04f, first.timer, Eps);

            var second = PressurePlateMath.Debounced(first.state, !current, first.timer, 0.05f);
            Assert.AreEqual(current, second.state);
            Assert.AreEqual(0.09f, second.timer, Eps);
        }

        [TestCase(false, 0.1f)]
        [TestCase(true, 0.1f)]
        [TestCase(false, 0.12f)]
        [TestCase(true, 0.12f)]
        public void Debounced_AtOrBeyondThresholdChangesState(bool current, float dt)
        {
            var result = PressurePlateMath.Debounced(current, !current, 0f, dt);
            Assert.AreEqual(!current, result.state);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Debounced_ReturnToCurrentResetsTimerAndRestartsFullInterval(bool current)
        {
            var pending = PressurePlateMath.Debounced(current, !current, 0f, 0.06f);
            Assert.AreEqual(current, pending.state);
            Assert.AreEqual(0.06f, pending.timer, Eps);

            var cancelled = PressurePlateMath.Debounced(pending.state, current, pending.timer, 0.02f);
            Assert.AreEqual(current, cancelled.state);
            Assert.AreEqual(0f, cancelled.timer, Eps);

            var restarted = PressurePlateMath.Debounced(cancelled.state, !current, cancelled.timer, 0.06f);
            Assert.AreEqual(current, restarted.state, "the cancelled interval must not contribute");
            Assert.AreEqual(0.06f, restarted.timer, Eps);

            var completed = PressurePlateMath.Debounced(restarted.state, !current, restarted.timer, 0.05f);
            Assert.AreEqual(!current, completed.state);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Debounced_UnequalDtSequenceAccumulatesUntilThreshold(bool current)
        {
            bool state = current;
            float timer = 0f;
            float elapsed = 0f;
            float[] steps = { 0.02f, 0.03f, 0.04f, 0.02f };
            foreach (float dt in steps)
            {
                elapsed += dt;
                var result = PressurePlateMath.Debounced(state, !current, timer, dt);
                Assert.AreEqual(elapsed >= 0.1f ? !current : current, result.state, $"elapsed={elapsed}");
                if (elapsed < 0.1f) Assert.AreEqual(elapsed, result.timer, Eps);
                state = result.state;
                timer = result.timer;
            }
        }
    }
}
