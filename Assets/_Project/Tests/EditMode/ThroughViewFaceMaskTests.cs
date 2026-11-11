using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Step 2 through-view motion refresh: <see cref="MembraneThroughView.FaceMask"/> picks the cube faces a moving body's
    /// bounding sphere covers from the capture point. It may over-include near face edges, never miss a face.
    /// </summary>
    public class ThroughViewFaceMaskTests
    {
        const int PX = 1 << (int)CubemapFace.PositiveX, NX = 1 << (int)CubemapFace.NegativeX,
            PY = 1 << (int)CubemapFace.PositiveY, NY = 1 << (int)CubemapFace.NegativeY,
            PZ = 1 << (int)CubemapFace.PositiveZ, NZ = 1 << (int)CubemapFace.NegativeZ;

        [Test]
        public void SmallSphereOnAnAxis_IsOneFace()
        {
            Assert.AreEqual(PZ, MembraneThroughView.FaceMask(new Vector3(0f, 0f, 4f), 0.5f));
            Assert.AreEqual(NX, MembraneThroughView.FaceMask(new Vector3(-4f, 0.3f, 0.2f), 0.5f));
            Assert.AreEqual(NY, MembraneThroughView.FaceMask(new Vector3(0.1f, -3f, 0f), 0.5f));
        }

        [Test]
        public void SphereOnAnEdgeOrCorner_CoversEveryFaceItTouches()
        {
            Assert.AreEqual(PX | PZ, MembraneThroughView.FaceMask(new Vector3(3f, 0f, 3f), 0.3f));
            Assert.AreEqual(PX | PY | PZ, MembraneThroughView.FaceMask(new Vector3(3f, 3f, 3f), 0.3f));
            // Mostly in +Z, but within the radius of the +X face's edge.
            Assert.AreEqual(PX | PZ, MembraneThroughView.FaceMask(new Vector3(0.9f, 0f, 1f), 0.2f));
        }

        [Test]
        public void CapturePointInsideTheSphere_IsAllFaces()
        {
            Assert.AreEqual(63, MembraneThroughView.FaceMask(new Vector3(0.2f, 0f, 0.1f), 0.5f));
        }

        [Test]
        public void NoPointOfTheSphere_LiesOnAFaceOutsideTheMask()
        {
            var random = new System.Random(7);
            for (int n = 0; n < 400; n++)
            {
                var centre = new Vector3(R(random) * 6f, R(random) * 6f, R(random) * 6f);
                float radius = 0.1f + (float)random.NextDouble() * 0.9f;
                if (centre.magnitude <= radius) continue;
                int mask = MembraneThroughView.FaceMask(centre, radius);
                for (int k = 0; k < 64; k++)
                {
                    var dir = new Vector3(R(random), R(random), R(random));
                    if (dir.sqrMagnitude < 1e-4f) continue;
                    Vector3 p = centre + dir.normalized * radius * (float)random.NextDouble();
                    Assert.AreNotEqual(0, mask & FaceOf(p), $"point {p} of sphere {centre} r={radius} missed (mask {mask})");
                }
            }
        }

        static float R(System.Random random) => (float)random.NextDouble() * 2f - 1f;

        /// <summary>The cube face a direction samples (dominant axis).</summary>
        static int FaceOf(Vector3 d)
        {
            float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z);
            if (ax >= ay && ax >= az) return d.x >= 0f ? PX : NX;
            if (ay >= az) return d.y >= 0f ? PY : NY;
            return d.z >= 0f ? PZ : NZ;
        }
    }
}
