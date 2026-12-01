using System;
using NullSpace.Puzzles;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch6 P2 §8.0.2 the platform's pure state machine: eased travel, exact arrival, reversal, blocking, snap.</summary>
    public class PlatformMotionTests
    {
        static PlatformMotion Make(float speed = 1f) => new PlatformMotion(new[] { 0f, 1.4f }, 0, speed);

        /// <summary>Runs fixed steps until arrival (or the cap); returns the elapsed time.</summary>
        static float RunToTarget(PlatformMotion m, float dt = 1f / 60f, float cap = 10f)
        {
            float t = 0f;
            while (!m.AtTarget && t < cap)
            {
                (float d, float v) = m.Plan(dt);
                m.Commit(d, v);
                t += dt;
            }
            return t;
        }

        [Test]
        public void StartsAtRest_OnInitialStop()
        {
            var m = new PlatformMotion(new[] { 0f, 1f, 2.5f }, 1, 1f);
            Assert.AreEqual(1f, m.Offset);
            Assert.AreEqual(1, m.StopIndex);
            Assert.IsFalse(m.IsMoving);
            Assert.AreEqual((0f, 0f), m.Plan(0.1f));
        }

        [Test]
        public void TravelsAtCruise_EasesIn_AndLandsExactly()
        {
            var m = Make();
            m.SetTarget(1);
            Assert.IsTrue(m.IsMoving);
            float t = RunToTarget(m);
            Assert.AreEqual(1.4f, m.Offset, "exact stop, no float drift");
            Assert.AreEqual(0f, m.Velocity);
            Assert.AreEqual(1, m.StopIndex);
            // 1.4 m at 1 m/s with 0.25 s ramps each end ≈ 1.65 s
            Assert.That(t, Is.InRange(1.55f, 1.75f));
        }

        [Test]
        public void SpeedNeverExceedsCruise_AndChangesByAtMostAccelDt()
        {
            var m = Make(2f);
            m.SetTarget(1);
            const float dt = 1f / 60f;
            float last = 0f;
            for (int i = 0; i < 600 && !m.AtTarget; i++)
            {
                (float d, float v) = m.Plan(dt);
                Assert.LessOrEqual(Math.Abs(v), 2f + 1e-4f);
                if (v != 0f) Assert.LessOrEqual(Math.Abs(v - last), m.Acceleration * dt + 1e-4f);
                m.Commit(d, v);
                last = v;
            }
            Assert.IsTrue(m.AtTarget);
        }

        [Test]
        public void ArrivingDoesNotOvershootOrJitter()
        {
            var m = Make();
            m.SetTarget(1);
            RunToTarget(m, 0.1f);
            for (int i = 0; i < 30; i++)
            {
                (float d, float v) = m.Plan(0.1f);
                Assert.AreEqual(0f, d, "at rest on the stop: no steps");
                Assert.AreEqual(0f, v);
                m.Commit(d, v);
            }
            Assert.AreEqual(1.4f, m.Offset);
        }

        [Test]
        public void LargeStep_LandsOnTarget()
        {
            var m = Make(4f);
            m.SetTarget(1);
            for (int i = 0; i < 20 && !m.AtTarget; i++) { (float d, float v) = m.Plan(0.5f); m.Commit(d, v); }
            Assert.AreEqual(1.4f, m.Offset);
            Assert.IsTrue(m.AtTarget);
        }

        [Test]
        public void ReversesMidway()
        {
            var m = Make();
            m.SetTarget(1);
            for (int i = 0; i < 40; i++) { (float d, float v) = m.Plan(1f / 60f); m.Commit(d, v); }
            Assert.Greater(m.Offset, 0.2f);
            Assert.AreEqual(-1, m.StopIndex);
            m.SetTarget(0);
            RunToTarget(m);
            Assert.AreEqual(0f, m.Offset);
        }

        [Test]
        public void Block_WaitsAtRest_ThenResumes()
        {
            var m = Make();
            m.SetTarget(1);
            for (int i = 0; i < 30; i++) { (float d, float v) = m.Plan(1f / 60f); m.Commit(d, v); }
            float where = m.Offset;
            m.Block();
            Assert.IsTrue(m.IsBlocked);
            Assert.AreEqual(0f, m.Velocity);
            Assert.AreEqual(where, m.Offset);
            Assert.IsTrue(m.IsMoving, "still heading for its target");
            RunToTarget(m);
            Assert.IsFalse(m.IsBlocked);
            Assert.AreEqual(1.4f, m.Offset);
        }

        [Test]
        public void Snap_IsInstant_AndValidated()
        {
            var m = Make();
            m.SetTarget(1);
            m.Plan(0.1f);
            m.Snap(1);
            Assert.AreEqual(1.4f, m.Offset);
            Assert.IsFalse(m.IsMoving);
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Snap(2));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.SetTarget(-1));
        }
    }
}
