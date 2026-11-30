using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch5 look pass (2026-11-29): the pure parts of the run-time looks (star map, plate light, hatch glow, box
    /// passage).</summary>
    public class BoulleeLookPassTests
    {
        [Test]
        public void StarMap_FiveStarsLightInTurn_WithinTwoSeconds()
        {
            Assert.That(BoulleeStarChart.TotalSeconds(5), Is.LessThanOrEqualTo(2f));
            Assert.That(BoulleeStarChart.LevelAt(0, -0.1f), Is.EqualTo(0f));
            Assert.That(BoulleeStarChart.LevelAt(1, BoulleeStarChart.StepSeconds * 0.5f), Is.EqualTo(0f));
            Assert.That(BoulleeStarChart.LevelAt(0, BoulleeStarChart.FadeSeconds), Is.EqualTo(1f).Within(1e-5f));
            for (int i = 0; i < 5; i++)
                Assert.That(BoulleeStarChart.LevelAt(i, BoulleeStarChart.TotalSeconds(5)), Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void StarMap_ArmsOnlyOnTheBridgeNearTheDisc()
        {
            var disc = new Vector3(0f, 7.3f, 99.5f);
            Assert.That(BoulleeStarChart.Arm(new Vector3(2f, 5f, 103f), disc, 4f, 7.5f), Is.True);
            Assert.That(BoulleeStarChart.Arm(new Vector3(2f, 4f, 103f), disc, 4f, 7.5f), Is.False, "at the bridge's foot");
            Assert.That(BoulleeStarChart.Arm(new Vector3(2f, 5f, 112f), disc, 4f, 7.5f), Is.False, "too far");
        }

        [Test]
        public void PlateLight_FlaresOnce_ThenSettles()
        {
            Assert.That(BoulleePlateGlow.PulseAt(-1f), Is.EqualTo(1f));
            Assert.That(BoulleePlateGlow.PulseAt(0f), Is.EqualTo(1f + BoulleePlateGlow.PulseGain).Within(1e-5f));
            Assert.That(BoulleePlateGlow.PulseAt(BoulleePlateGlow.PulseSeconds), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(BoulleePlateGlow.PulseAt(0.3f), Is.GreaterThan(BoulleePlateGlow.PulseAt(0.6f)));
        }

        [Test]
        public void HatchGlow_LightsTheEdgeTheSunTravelsToward()
        {
            Vector3 r = Vector3.right, u = Vector3.forward;
            Assert.That(BoulleeHatchGlow.FarEdge(r, u, new Vector3(-0.05f, 0f, 0.18f).normalized), Is.EqualTo(u));
            Assert.That(BoulleeHatchGlow.FarEdge(r, u, Vector3.left), Is.EqualTo(-r));
        }

        [Test]
        public void BoxPassage_OnlyWhileTheBoxStraddlesThePlane()
        {
            Assert.That(BoulleeBoxPassage.Straddles(-0.2f, 0.5f), Is.True);
            Assert.That(BoulleeBoxPassage.Straddles(-0.6f, 0.5f), Is.False);
            Assert.That(BoulleeBoxPassage.Straddles(0.1f, 0.5f), Is.False);
        }
    }
}
