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
        public void NightFinale_SarcophagusFirst_ThenTheWall_LightStaysOn()
        {
            const float wall = 30f;
            Assert.That(BoulleeNightFinale.ReachAt(0f, wall), Is.EqualTo(0f));
            // the sarcophagus (5.6 m from the lamp) is reached before the reach runs on to the wall
            Assert.That(BoulleeNightFinale.ReachAt(BoulleeNightFinale.NearSeconds, wall), Is.EqualTo(BoulleeNightFinale.NearReach).Within(1e-4f));
            Assert.That(BoulleeNightFinale.NearReach, Is.GreaterThan(5.6f));
            Assert.That(BoulleeNightFinale.ReachAt(BoulleeNightFinale.NearSeconds + BoulleeNightFinale.HoldSeconds * 0.5f, wall),
                Is.EqualTo(BoulleeNightFinale.NearReach).Within(1e-4f));
            Assert.That(BoulleeNightFinale.ReachAt(BoulleeNightFinale.RevealSeconds, wall), Is.EqualTo(wall).Within(1e-4f));
            Assert.That(BoulleeNightFinale.ReachAt(BoulleeNightFinale.Seconds + 10f, wall), Is.EqualTo(wall).Within(1e-4f));
            // the arc's edge waits under the horizon for the sarcophagus, then climbs and stops below the crown
            Assert.That(BoulleeNightFinale.ArcAt(BoulleeNightFinale.NearSeconds), Is.EqualTo(BoulleeNightFinale.ArcFrom).Within(1e-4f));
            Assert.That(BoulleeNightFinale.ArcAt(BoulleeNightFinale.RevealSeconds), Is.EqualTo(BoulleeNightFinale.ArcTo).Within(1e-4f));
            Assert.That(BoulleeNightFinale.ArcTo + BoulleeNightFinale.ArcSoft, Is.LessThan(0.75f), "the crown stays dark");
            Assert.That(BoulleeNightFinale.LevelAt(0f), Is.EqualTo(0f));
            Assert.That(BoulleeNightFinale.LevelAt(BoulleeNightFinale.Seconds + 5f), Is.EqualTo(1f));
            Assert.That(BoulleeNightFinale.Seconds, Is.InRange(5f, 8f), "5-8 s (c5-flow's NightFinaleShow, max 15 s)");
            Assert.That(BoulleeNightFinale.LookSeconds, Is.InRange(2f, 3f), "2-3 s left for the player to look round");
        }

        [Test]
        public void HatchGlow_SideWall_IsTheOneFacingTheEye()
        {
            // W3 pose 11: far edge +Z; the F_W5 eye stands east (+X) of the hatch, so the lit side wall is the west one
            Vector3 r = Vector3.right, u = Vector3.forward, c = new Vector3(-126f, 12f, 2.9f);
            Assert.That(BoulleeHatchGlow.SideAwayFrom(u, r, u, c, new Vector3(-124.5f, 13.65f, -2f)), Is.EqualTo(-r));
            Assert.That(BoulleeHatchGlow.SideAwayFrom(r, r, u, c, new Vector3(-126f, 13.65f, 0f)), Is.EqualTo(u));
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
