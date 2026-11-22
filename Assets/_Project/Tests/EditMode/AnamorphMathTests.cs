using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch5 §2.3 anamorph, pure maths (ported from the prototype, plus pose carrying and the wrong-pose cap).</summary>
    public class AnamorphMathTests
    {
        [Test]
        public void RayBox_HitsNearFaceWithOutwardNormal()
        {
            Assert.IsTrue(AnamorphMath.RayBox(new Vector3(-5, 0, 0), Vector3.right, Vector3.zero, Vector3.one * 2f, out float t, out Vector3 n));
            Assert.AreEqual(4f, t, 1e-4f);
            Assert.AreEqual(Vector3.left, n);
            Assert.IsTrue(AnamorphMath.RayBox(new Vector3(0, 5, 0), Vector3.down, Vector3.zero, Vector3.one * 2f, out t, out n));
            Assert.AreEqual(Vector3.up, n);
            Assert.IsFalse(AnamorphMath.RayBox(new Vector3(-5, 3, 0), Vector3.right, Vector3.zero, Vector3.one * 2f, out _, out _), "miss");
            Assert.IsFalse(AnamorphMath.RayBox(Vector3.zero, Vector3.right, Vector3.zero, Vector3.one * 2f, out _, out _), "inside");
            Assert.IsFalse(AnamorphMath.RayBox(new Vector3(5, 0, 0), Vector3.right, Vector3.zero, Vector3.one * 2f, out _, out _), "behind");
        }

        [Test]
        public void Alignment_ToleranceAndCloseness()
        {
            AnamorphMath.ViewError(new Vector3(0.2f, 1.65f, 0f), Quaternion.Euler(0, 8, 0) * Vector3.forward,
                new Vector3(0, 1.65f, 0), Vector3.forward, out float d, out float a);
            Assert.AreEqual(0.2f, d, 1e-4f);
            Assert.AreEqual(8f, a, 1e-3f);
            Assert.IsTrue(AnamorphMath.IsAligned(d, a, 0.35f, 12f));
            Assert.IsFalse(AnamorphMath.IsAligned(0.5f, a, 0.35f, 12f));
            Assert.IsFalse(AnamorphMath.IsAligned(d, 13f, 0.35f, 12f));
            Assert.AreEqual(1f, AnamorphMath.Closeness(d, a, 0.35f, 12f), 1e-4f);
            Assert.AreEqual(0f, AnamorphMath.Closeness(3.5f, 0f, 0.35f, 12f), 1e-4f);
            Assert.AreEqual(0f, AnamorphMath.Closeness(0f, 45f, 0.35f, 12f), 1e-4f, "40° out: cold");
            float mid = AnamorphMath.Closeness(1.5f, 20f, 0.35f, 12f);
            Assert.That(mid, Is.GreaterThan(0f).And.LessThan(1f));
        }

        [Test]
        public void Brightness_WrongPoseIsCappedAtAQuarter()
        {
            Assert.AreEqual(1f, AnamorphMath.Brightness(1f, poseMatches: true), 1e-6f);
            Assert.AreEqual(0.25f, AnamorphMath.Brightness(1f, poseMatches: false), 1e-6f);
            Assert.AreEqual(0.1f, AnamorphMath.Brightness(0.1f, poseMatches: false), 1e-6f);
            Assert.AreEqual(1f, AnamorphMath.Brightness(3f, poseMatches: true), 1e-6f);
        }

        [Test]
        public void CarryPose_MovesAuthoredPointsWithTheShell()
        {
            var pivot = new Vector3(0f, 4f, 20f);
            Quaternion authored = Quaternion.AngleAxis(90f, Vector3.right);
            Vector3 p = pivot + new Vector3(1f, 0f, 3f);
            // In the authored pose the point is where it was authored.
            Assert.That(Vector3.Distance(AnamorphMath.CarryPose(pivot, authored, authored, p), p), Is.LessThan(1e-4f));
            // Turned back to identity: undo the authored +90° about X.
            Vector3 q = AnamorphMath.CarryPose(pivot, authored, Quaternion.identity, p);
            Vector3 expected = pivot + Quaternion.Inverse(authored) * new Vector3(1f, 0f, 3f);
            Assert.That(Vector3.Distance(q, expected), Is.LessThan(1e-4f));
            Assert.AreEqual(Vector3.Distance(p, pivot), Vector3.Distance(q, pivot), 1e-4f, "a rotation about the cell centre");
            Vector3 dir = AnamorphMath.CarryPoseDirection(authored, Quaternion.identity, Vector3.up);
            Assert.That(Vector3.Distance(dir, Quaternion.Inverse(authored) * Vector3.up), Is.LessThan(1e-4f));
        }

        [Test]
        public void DoorFrameStrokes_SurroundTheOpening()
        {
            var strokes = AnamorphMath.DoorFrameStrokes(Vector3.zero, Vector3.right, Vector3.up, 2.2f, 0.28f);
            Assert.AreEqual(4, strokes.Length);
            foreach (var s in strokes)
            {
                Vector3 c = s.origin + (s.along + s.across) * 0.5f;
                Assert.IsFalse(Mathf.Abs(c.x) < 1.0f && c.y > 0.2f && c.y < 2.0f, $"stroke centre {c} inside the opening");
            }
        }

        [Test]
        public void BridgeStrokes_HaveTwoEdgesAndPlanks()
        {
            var strokes = AnamorphMath.BridgeStrokes(Vector3.zero, new Vector3(0f, 0f, 4f), Vector3.up, 1.6f, 0.1f, 1f);
            Assert.AreEqual(2 + 5, strokes.Length, "two long edges and a plank every metre, both ends included");
        }
    }
}
