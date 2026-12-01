using System.Collections.Generic;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch6 P2 §7.1 pure rules: outline projection / depth / clipping, door outline aiming, floor drop point, lamp locations.</summary>
    public class ShojiRulesTests
    {
        // A 3 × 2.6 paper on an east wall at x = 4 (normal +X, right = −Z seen from inside), centre at y 1.3.
        static readonly ShojiPanelFrame East = new ShojiPanelFrame(new Vector3(4f, 1.3f, 0f), Vector3.right,
            Vector3.Cross(Vector3.up, Vector3.right), Vector3.up, 3f, 2.6f, 4f);

        static Vector3[] WallDoor(float x, float z, float w = 2.2f) =>
            ShojiOutlineMath.DoorCorners(new Vector3(x, 1.1f, z), Vector3.forward, Vector3.up, w, 2.2f);

        [Test]
        public void DoorFaceOn_ProjectsToItsRectangle_WithDistance()
        {
            Rect? r = ShojiOutlineMath.Project(East, WallDoor(5.25f, 0f), out float d);
            Assert.IsTrue(r.HasValue);
            Assert.AreEqual(2.2f, r.Value.width, 1e-4f);
            Assert.AreEqual(2.2f, r.Value.height, 1e-4f);
            Assert.AreEqual(-0.2f, r.Value.center.y, 1e-4f, "sill on the floor: 1.3 − 1.1 below the paper centre");
            Assert.AreEqual(1.25f, d, 1e-4f);
        }

        [Test]
        public void RightAxis_IsTheViewersRight()
        {
            // looking east from inside, +Z is on the left: a door at z = +1 lands on the paper's negative x
            Rect? r = ShojiOutlineMath.Project(East, WallDoor(5.25f, 1f, 0.5f), out _);
            Assert.Less(r.Value.center.x, 0f);
        }

        [Test]
        public void Depth_LimitsWhatShows()
        {
            Assert.IsTrue(ShojiOutlineMath.Project(East, WallDoor(7.99f, 0f), out _).HasValue, "just inside 4 m");
            Assert.IsFalse(ShojiOutlineMath.Project(East, WallDoor(8.1f, 0f), out _).HasValue, "beyond 4 m");
        }

        [Test]
        public void ThingsOnTheRoomsSide_DoNotShow()
        {
            Assert.IsFalse(ShojiOutlineMath.Project(East, WallDoor(3f, 0f), out _).HasValue);
            Assert.IsFalse(ShojiOutlineMath.Project(East, WallDoor(4.005f, 0f), out _).HasValue, "within the epsilon of the paper");
        }

        [Test]
        public void EdgeOnDoor_GetsMinimumThickness()
        {
            // a door in a wall perpendicular to the paper (normal ±Z): all its corners share one z, so it is a line on the paper
            Vector3[] edgeOn = ShojiOutlineMath.DoorCorners(new Vector3(6f, 1.1f, 0.5f), Vector3.right, Vector3.up, 2.2f, 2.2f);
            Rect? r = ShojiOutlineMath.Project(East, edgeOn, out float d);
            Assert.IsTrue(r.HasValue);
            Assert.AreEqual(ShojiOutlineMath.MinThickness, r.Value.width, 1e-4f);
            Assert.AreEqual(0.9f, d, 1e-4f, "nearest point 4.9 − 4");
        }

        [Test]
        public void Clipped_ToThePaper_AndMissesOutside()
        {
            Rect? r = ShojiOutlineMath.Project(East, WallDoor(5f, -2f), out _);
            Assert.IsTrue(r.HasValue);
            Assert.AreEqual(1.5f, r.Value.xMax, 1e-4f, "clipped at the paper's right edge");
            Assert.IsFalse(ShojiOutlineMath.Project(East, WallDoor(5f, 4f), out _).HasValue, "beside the paper");
        }

        [Test]
        public void Box_ProjectsItsSilhouette()
        {
            Vector3[] box = ShojiOutlineMath.BoxCorners(new Vector3(6f, 0.5f, 0f), Quaternion.identity, Vector3.one);
            Rect? r = ShojiOutlineMath.Project(East, box, out float d);
            Assert.AreEqual(1f, r.Value.width, 1e-4f);
            Assert.AreEqual(1f, r.Value.height, 1e-4f);
            Assert.AreEqual(1.5f, d, 1e-4f);
        }

        [Test]
        public void FindDoorAt_UsesMargin_SkipsBoxesAndIneligible_SmallestWins()
        {
            var outlines = new List<ShojiOutline>
            {
                new ShojiOutline(ShojiOutlineKind.Box, "Box", Rect.MinMaxRect(-1f, -1f, 1f, 1f), 1f),
                new ShojiOutline(ShojiOutlineKind.Door, "Big", Rect.MinMaxRect(-1f, -1f, 1f, 1f), 2f),
                new ShojiOutline(ShojiOutlineKind.Door, "Small", Rect.MinMaxRect(0f, 0f, 0.5f, 0.5f), 1f),
            };
            Assert.AreEqual("Small", ShojiOutlineMath.FindDoorAt(outlines, new Vector2(0.2f, 0.2f)));
            Assert.AreEqual("Big", ShojiOutlineMath.FindDoorAt(outlines, new Vector2(-0.5f, -0.5f)));
            Assert.AreEqual("Big", ShojiOutlineMath.FindDoorAt(outlines, new Vector2(1.1f, 0f)), "inside the 0.15 m margin");
            Assert.IsNull(ShojiOutlineMath.FindDoorAt(outlines, new Vector2(1.2f, 0f)));
            Assert.AreEqual("Big", ShojiOutlineMath.FindDoorAt(outlines, new Vector2(0.2f, 0.2f), id => id != "Small"));
        }

        [Test]
        public void SameOutlines_ToleratesJitter()
        {
            var a = new List<ShojiOutline> { new ShojiOutline(ShojiOutlineKind.Door, "D", Rect.MinMaxRect(0f, 0f, 1f, 1f), 1f) };
            var b = new List<ShojiOutline> { new ShojiOutline(ShojiOutlineKind.Door, "D", Rect.MinMaxRect(0.001f, 0f, 1f, 1f), 1f) };
            var c = new List<ShojiOutline> { new ShojiOutline(ShojiOutlineKind.Door, "D", Rect.MinMaxRect(0.1f, 0f, 1f, 1f), 1f) };
            Assert.IsTrue(ShojiOutlineMath.SameOutlines(a, b));
            Assert.IsFalse(ShojiOutlineMath.SameOutlines(a, c));
            Assert.IsFalse(ShojiOutlineMath.SameOutlines(a, new List<ShojiOutline>()));
        }

        [Test]
        public void Standable_Within30Degrees()
        {
            Assert.IsTrue(LampPlacementMath.IsStandable(Vector3.up, Vector3.up));
            Assert.IsTrue(LampPlacementMath.IsStandable(Quaternion.Euler(29f, 0f, 0f) * Vector3.up, Vector3.up));
            Assert.IsFalse(LampPlacementMath.IsStandable(Quaternion.Euler(31f, 0f, 0f) * Vector3.up, Vector3.up));
            Assert.IsFalse(LampPlacementMath.IsStandable(Vector3.forward, Vector3.up), "a wall");
        }

        [Test]
        public void DropPoint_HitFarEnough_StaysPut_TooClose_PushedTo06AlongView()
        {
            Vector3 far = LampPlacementMath.DropPoint(Vector3.zero, Vector3.up, Vector3.forward, new Vector3(0.3f, 0f, 1.2f), out bool pushed);
            Assert.IsFalse(pushed);
            Assert.AreEqual(new Vector3(0.3f, 0f, 1.2f), far);
            Vector3 near = LampPlacementMath.DropPoint(Vector3.zero, Vector3.up, new Vector3(0f, -0.9f, 0.4f), new Vector3(0f, 0.1f, 0.2f), out pushed);
            Assert.IsTrue(pushed);
            Assert.AreEqual(0.6f, near.z, 1e-4f);
            Assert.AreEqual(0.1f, near.y, 1e-4f, "keeps the hit's height");
        }

        [Test]
        public void LampLocation_EqualityAndLogForm()
        {
            Assert.AreEqual(LampLocation.Hand, LampLocation.Hand);
            Assert.AreEqual(LampLocation.OnSocket("LS"), LampLocation.OnSocket("LS"));
            Assert.AreNotEqual(LampLocation.OnSocket("LS"), LampLocation.OnSocket("LT"));
            Assert.AreEqual(LampLocation.OnFloor("R", Vector3.one, 10f), LampLocation.OnFloor("R", Vector3.one, 10f));
            Assert.AreNotEqual(LampLocation.OnFloor("R", Vector3.one, 10f), LampLocation.OnFloor("R", Vector3.zero, 10f));
            Assert.AreEqual("hand", LampLocation.Hand.ToString());
            Assert.AreEqual("socket:LS", LampLocation.OnSocket("LS").ToString());
            Assert.AreEqual("floor:R", LampLocation.OnFloor("R", Vector3.zero, 0f).ToString());
        }
    }
}
