using NullSpace.Player;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class ViewMotionMathTests
    {
        const float Eps = 1e-4f;

        [Test]
        public void Stride_LowestAtFootfallHighestMidStep()
        {
            Vector3 footfall = ViewMotionMath.Stride(0f, 0, 0.05f, 0.03f, 0.6f);
            Vector3 mid = ViewMotionMath.Stride(0.5f, 0, 0.05f, 0.03f, 0.6f);

            Assert.AreEqual(-0.05f, footfall.y, Eps);
            Assert.AreEqual(0f, mid.y, Eps);
            Assert.AreEqual(0f, footfall.x, Eps, "No sway at the footfall itself");
            Assert.AreEqual(0.03f, mid.x, Eps, "Full sway mid-step");
        }

        [Test]
        public void Stride_SwayAlternatesSidesEachStep()
        {
            Vector3 left = ViewMotionMath.Stride(0.5f, 0, 0.05f, 0.03f, 0.6f);
            Vector3 right = ViewMotionMath.Stride(0.5f, 1, 0.05f, 0.03f, 0.6f);

            Assert.AreEqual(-left.x, right.x, Eps);
            Assert.AreEqual(-left.z, right.z, Eps, "Roll follows the sway");
            Assert.AreEqual(left.y, right.y, Eps, "Vertical bob is the same on both feet");
        }

        [Test]
        public void Spring_KickReachesRequestedDepthThenSettles()
        {
            const float stiffness = 140f, damping = 19f, dt = 1f / 240f, depth = 0.1f;
            float x = 0f, v = -ViewMotionMath.KickForDepth(depth, stiffness);
            float lowest = 0f;
            for (float t = 0f; t < 1.5f; t += dt)
            {
                ViewMotionMath.SpringStep(ref x, ref v, stiffness, damping, dt);
                lowest = Mathf.Min(lowest, x);
            }

            Assert.AreEqual(-depth, lowest, depth * 0.25f, "Peak dip close to the requested depth");
            Assert.Less(Mathf.Abs(x), 0.001f, "Back at rest");
        }
    }
}
