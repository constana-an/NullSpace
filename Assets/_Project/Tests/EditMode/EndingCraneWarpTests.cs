using NullSpace.Puzzles;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch1 playtest v2 F-2 (2026-12-10): after the roof-yard rise the crane lingers where the facade and the roof yard
    /// are both in the picture. <see cref="EndingDirector.CraneWarp"/> maps the longer crane clock to the plain one.
    /// </summary>
    public class EndingCraneWarpTests
    {
        const float L = EndingDirector.RiseLingerSeconds;
        const float Crane = EndingDirector.DetachSeconds + EndingDirector.PullBackSeconds;

        [Test]
        public void NoLinger_IsIdentity()
        {
            foreach (float t in new[] { 0f, 0.3f, 4f, Crane })
                Assert.AreEqual(t, EndingDirector.CraneWarp(t, 0f), 1e-6f);
        }

        [Test]
        public void Linger_StartsAtZero_EndsOnThePlainCraneEnd_AndNeverRunsBackwards()
        {
            Assert.AreEqual(0f, EndingDirector.CraneWarp(0f, L), 1e-6f);
            Assert.AreEqual(Crane, EndingDirector.CraneWarp(Crane + L, L), 1e-4f, "the crane still ends at its last pose");
            float previous = -1f;
            for (int i = 0; i <= 400; i++)
            {
                float t = (Crane + L) * i / 400f;
                float w = EndingDirector.CraneWarp(t, L);
                Assert.GreaterOrEqual(w, previous - 1e-6f, $"monotonic at {t}");
                previous = w;
            }
        }

        [Test]
        public void Linger_RestsHalfwayThroughTheSlowStretch()
        {
            float mid = L, h = 0.01f;
            float speed = (EndingDirector.CraneWarp(mid + h, L) - EndingDirector.CraneWarp(mid - h, L)) / (2f * h);
            Assert.Less(speed, 0.01f, "at rest halfway");
            float after = (EndingDirector.CraneWarp(2f * L + 1f + h, L) - EndingDirector.CraneWarp(2f * L + 1f - h, L)) / (2f * h);
            Assert.AreEqual(1f, after, 1e-3f, "full speed after the linger");
        }
    }
}
