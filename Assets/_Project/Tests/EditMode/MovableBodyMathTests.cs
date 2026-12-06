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

        // ------------------------------------------------------------------ Issue #74: ice-loop detection

        static System.Collections.Generic.List<MovableBodyMath.LoopCrossing> Crossings(
            params (string source, string target)[] doors)
        {
            var list = new System.Collections.Generic.List<MovableBodyMath.LoopCrossing>();
            foreach ((string source, string target) in doors)
                list.Add(new MovableBodyMath.LoopCrossing(source, target, 3f));
            return list;
        }

        [Test]
        public void FindLoopPeriod_TwoIdenticalLaps_IsOnLoop()
        {
            // The atrium loop (Act2 §3.2): the same door pair twice = two laps.
            Assert.AreEqual(1, MovableBodyMath.FindLoopPeriod(Crossings(
                ("Socket_COURT_TFF", "Socket_COURT_W"), ("Socket_COURT_TFF", "Socket_COURT_W"))));
            // A two-door lap, twice.
            Assert.AreEqual(2, MovableBodyMath.FindLoopPeriod(Crossings(
                ("A", "B"), ("C", "D"), ("A", "B"), ("C", "D"))));
            // An entry crossing before the loop does not hide it.
            Assert.AreEqual(1, MovableBodyMath.FindLoopPeriod(Crossings(
                ("X", "Y"), ("A", "B"), ("A", "B"))));
        }

        [Test]
        public void FindLoopPeriod_OneLapOnly_IsNotOnLoop()
        {
            Assert.AreEqual(0, MovableBodyMath.FindLoopPeriod(Crossings(("A", "B"))));
            Assert.AreEqual(0, MovableBodyMath.FindLoopPeriod(Crossings(("A", "B"), ("C", "D"))));
            Assert.AreEqual(0, MovableBodyMath.FindLoopPeriod(null));
        }

        [Test]
        public void FindLoopPeriod_ChangedDoorsOrSpeed_IsNotOnLoop()
        {
            // The second passage took another door (re-routed): no loop.
            Assert.AreEqual(0, MovableBodyMath.FindLoopPeriod(Crossings(("A", "B"), ("A", "C"))));
            // The speed changed between the laps: not the same state.
            var history = Crossings(("A", "B"), ("A", "B"));
            history[1] = new MovableBodyMath.LoopCrossing("A", "B", 2.5f);
            Assert.AreEqual(0, MovableBodyMath.FindLoopPeriod(history));
            // A tiny float wobble still counts as unchanged.
            history[1] = new MovableBodyMath.LoopCrossing("A", "B", 3f + 0.005f);
            Assert.AreEqual(1, MovableBodyMath.FindLoopPeriod(history));
        }

        [Test]
        public void FindLoopPeriod_LongerThanMax_IsNotOnLoop()
        {
            var history = new System.Collections.Generic.List<MovableBodyMath.LoopCrossing>();
            for (int lap = 0; lap < 2; lap++)
                for (int i = 0; i <= MovableBodyMath.MaxLoopPeriod; i++)
                    history.Add(new MovableBodyMath.LoopCrossing("S" + i, "T" + i, 3f));
            Assert.AreEqual(0, MovableBodyMath.FindLoopPeriod(history),
                "a lap of MaxLoopPeriod + 1 doors is not recognised (conservative: stays Busy)");
        }

        [Test]
        public void LoopDoors_FormatParse_RoundTrip()
        {
            var lap = new[] { new MovableBodyMath.LoopCrossing("A", "B", 3f), new MovableBodyMath.LoopCrossing("C", "D", 3f) };
            string text = MovableBodyMath.FormatLoopDoors(lap);
            Assert.AreEqual("A>B,C>D", text);
            Assert.IsTrue(MovableBodyMath.TryParseLoopDoors(text, out (string source, string target)[] pairs));
            Assert.AreEqual(new[] { ("A", "B"), ("C", "D") }, pairs);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("A")]
        [TestCase("A>")]
        [TestCase(">B")]
        [TestCase("A>B>C")]
        [TestCase("A>B,")]
        public void LoopDoors_TryParse_Malformed(string text)
        {
            Assert.IsFalse(MovableBodyMath.TryParseLoopDoors(text, out _));
        }
    }
}
