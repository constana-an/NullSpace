using System.Linq;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class GravityAxisTests
    {
        const float AngleEps = 0.01f;

        [Test]
        public void Snap_PicksDominantAxis()
        {
            Assert.AreEqual(Vector3.down, GravityAxis.Snap(new Vector3(0.2f, -0.9f, 0.1f)));
            Assert.AreEqual(Vector3.right, GravityAxis.Snap(new Vector3(0.7f, 0.1f, -0.6f)));
            Assert.AreEqual(Vector3.back, GravityAxis.Snap(new Vector3(0.1f, 0.2f, -3f)));
            Assert.AreEqual(Vector3.down, GravityAxis.Snap(Vector3.zero));
        }

        [Test]
        public void Next_CyclesThroughAllSixAxes()
        {
            Vector3 current = Vector3.down;
            var seen = new System.Collections.Generic.HashSet<Vector3>();
            for (int i = 0; i < 6; i++)
            {
                seen.Add(current);
                current = GravityAxis.Next(current);
            }
            Assert.AreEqual(6, seen.Count);
            Assert.AreEqual(Vector3.down, current);
        }

        [Test]
        public void RotateUpTowards_Instant_ReachesEveryAxisWithMinimalRotation()
        {
            Quaternion start = Quaternion.Euler(0f, 37f, 0f);
            foreach (Vector3 target in GravityAxis.All.Select(d => -d))
            {
                Quaternion result = GravityAxis.RotateUpTowards(start, target, 0f);
                Assert.Less(Vector3.Angle(result * Vector3.up, target), AngleEps, $"up -> {target}");
                // Minimal rotation: the total rotation equals the angle between the two ups.
                Assert.AreEqual(Vector3.Angle(Vector3.up, target), Quaternion.Angle(start, result), 0.05f, $"minimal -> {target}");
            }
        }

        [Test]
        public void RotateUpTowards_SideAxis_PreservesHeadingAlongTheWall()
        {
            // Falling onto the +X wall (up becomes -X) while facing +Z: still facing +Z afterwards.
            Quaternion result = GravityAxis.RotateUpTowards(Quaternion.identity, Vector3.left, 0f);
            Assert.Less(Vector3.Angle(result * Vector3.forward, Vector3.forward), AngleEps);
        }

        [Test]
        public void RotateUpTowards_Flip_PitchesOverRightAxis()
        {
            Quaternion result = GravityAxis.RotateUpTowards(Quaternion.identity, Vector3.down, 0f);
            Assert.Less(Vector3.Angle(result * Vector3.up, Vector3.down), AngleEps);
            Assert.Less(Vector3.Angle(result * Vector3.right, Vector3.right), AngleEps, "right axis is the pivot");
        }

        [Test]
        public void RotateUpTowards_RespectsStepLimit()
        {
            Quaternion result = GravityAxis.RotateUpTowards(Quaternion.identity, Vector3.left, 30f);
            Assert.AreEqual(30f, Vector3.Angle(result * Vector3.up, Vector3.up), 0.01f);
        }
    }
}
