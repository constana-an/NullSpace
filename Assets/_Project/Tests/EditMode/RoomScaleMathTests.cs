using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch5 §1.3 room scale, pure maths (ported from the prototype, plus the contract's level / shell helpers).</summary>
    public class RoomScaleMathTests
    {
        const float Eps = 1e-4f;

        [Test]
        public void CarryAndCurrentFrameAreInverse()
        {
            var pivot = new Vector3(0f, 0f, 30f);
            var p = new Vector3(1.5f, 1f, 31.4f);
            Vector3 carried = RoomScaleMath.Carry(pivot, p, 2f);
            Assert.That(Vector3.Distance(carried, new Vector3(3f, 2f, 32.8f)), Is.LessThan(Eps));
            Assert.That(Vector3.Distance(RoomScaleMath.ToCurrentFrame(pivot, carried, 2f), p), Is.LessThan(Eps));
        }

        [Test]
        public void LedgeTopIsCarriedToLedgeTop()
        {
            // ×½ ledge top (1 m) at room-local z 1.4 → ×1: 2 m, z 2.8 — still on the ledge (z ∈ [1.5, 4]).
            Vector3 feet = RoomScaleMath.Carry(Vector3.zero, new Vector3(0f, 1f, 1.4f), 2f);
            Assert.AreEqual(2f, feet.y, Eps);
            Assert.AreEqual(2.8f, feet.z, Eps);
        }

        [Test]
        public void ScaleInterpolationIsGeometricAndHitsEnds()
        {
            Assert.AreEqual(1f, RoomScaleMath.ScaleAt(1f, 2f, 0f), Eps);
            Assert.AreEqual(2f, RoomScaleMath.ScaleAt(1f, 2f, 1f), Eps);
            Assert.AreEqual(Mathf.Sqrt(2f), RoomScaleMath.ScaleAt(1f, 2f, 0.5f), Eps);
            // Shrinking at the same perceived rate: the halfway point of 2 → 1 is √2 as well.
            Assert.AreEqual(Mathf.Sqrt(2f), RoomScaleMath.ScaleAt(2f, 1f, 0.5f), Eps);
            Assert.AreEqual(0f, RoomScaleMath.Ease(0f), Eps);
            Assert.AreEqual(0.5f, RoomScaleMath.Ease(0.5f), Eps);
            Assert.AreEqual(1f, RoomScaleMath.Ease(2f), Eps);
        }

        [Test]
        public void SizesMatch_LevelsAndNames()
        {
            Assert.IsTrue(RoomScaleMath.SizesMatch(2.2f, 1.1f * 2f));
            Assert.IsFalse(RoomScaleMath.SizesMatch(2.2f, 4.4f));
            Assert.IsTrue(RoomScaleMath.OpeningsMatch(new Vector2(2.2f, 2.2f), RoomScaleMath.WorldOpening(1.1f, 1.1f, 2f)));
            Assert.IsFalse(RoomScaleMath.OpeningsMatch(new Vector2(2.2f, 2.2f), new Vector2(2.2f, 1.1f)), "both dimensions count");
            Assert.AreEqual(0.5f, RoomScaleMath.Factor(ScaleLevel.Half));
            Assert.AreEqual(1f, RoomScaleMath.Factor(ScaleLevel.One));
            Assert.AreEqual(2f, RoomScaleMath.Factor(ScaleLevel.Double));
            Assert.AreEqual(ScaleLevel.Half, RoomScaleMath.Nearest(0.5f));
            Assert.AreEqual(ScaleLevel.One, RoomScaleMath.Nearest(0.9f));
            Assert.AreEqual(ScaleLevel.Double, RoomScaleMath.Nearest(1.8f));
            Assert.IsTrue(RoomScaleMath.TryParse("double", out ScaleLevel level));
            Assert.AreEqual(ScaleLevel.Double, level);
            Assert.IsFalse(RoomScaleMath.TryParse("Triple", out _));
            Assert.IsFalse(RoomScaleMath.TryParse(null, out _));
            Assert.IsFalse(RoomScaleMath.TryParse("2", out _), "numbers are not level names");
        }

        [Test]
        public void ContainsLocalAndScaleBounds_ScaleAboutTheFloorCentre()
        {
            var size = new Vector3(8f, 4f, 8f);
            Assert.IsTrue(RoomScaleMath.ContainsLocal(new Vector3(3.9f, 3.9f, 0f), size, 1f));
            Assert.IsFalse(RoomScaleMath.ContainsLocal(new Vector3(3.9f, 3.9f, 0f), size, 0.5f));
            Assert.IsTrue(RoomScaleMath.ContainsLocal(new Vector3(7.9f, 7.9f, 0f), size, 2f));
            Assert.IsTrue(RoomScaleMath.ContainsLocal(new Vector3(2.05f, 1f, 0f), size, 0.5f, margin: 0.1f));
            var b = new Bounds(new Vector3(10f, 2f, 0f), new Vector3(8.5f, 4.5f, 8.5f));
            Bounds s = RoomScaleMath.ScaleBounds(b, new Vector3(10f, 0f, 0f), 2f);
            Assert.AreEqual(new Vector3(10f, 4f, 0f), s.center);
            Assert.AreEqual(new Vector3(17f, 9f, 17f), s.size);
        }

        [Test]
        public void SegmentToBoxDistance()
        {
            float d = RoomScaleMath.SegmentToBoxDistance(new Vector3(2f, 0.35f, 0f), new Vector3(2f, 1.45f, 0f),
                new Vector3(0f, 0.4f, 0f), Quaternion.identity, Vector3.one * 0.4f);
            Assert.AreEqual(1.6f, d, 1e-3f);
            float inside = RoomScaleMath.SegmentToBoxDistance(new Vector3(0.2f, 0.35f, 0f), new Vector3(0.2f, 1.45f, 0f),
                new Vector3(0f, 0.4f, 0f), Quaternion.identity, Vector3.one * 0.4f);
            Assert.AreEqual(0f, inside, 1e-4f);
        }
    }
}
