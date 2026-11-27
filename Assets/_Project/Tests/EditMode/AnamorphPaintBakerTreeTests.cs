using System.Collections.Generic;
using NUnit.Framework;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// <see cref="AnamorphPaintBaker.Cast"/> uses a triangle tree on big targets; it must return exactly what the plain
    /// loop returned (same target, point, normal, distance — bit for bit), including ties between coincident triangles,
    /// because paint quads and the accidental-alignment check feed the scene fingerprint.
    /// </summary>
    public class AnamorphPaintBakerTreeTests
    {
        static bool BruteCast(IReadOnlyList<AnamorphPaintBaker.Target> targets, Vector3 origin, Vector3 direction, float maxDistance, out AnamorphPaintBaker.Hit hit)
        {
            hit = default;
            Vector3 dir = direction.normalized;
            float best = maxDistance;
            bool found = false;
            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                if (!AnamorphPaintBaker.RayBounds(origin, dir, target.Bounds, best)) continue;
                Vector3[] v = target.Vertices;
                int[] tri = target.Triangles;
                for (int k = 0; k + 2 < tri.Length; k += 3)
                {
                    Vector3 a = v[tri[k]], b = v[tri[k + 1]], c = v[tri[k + 2]];
                    if (!AnamorphPaintBaker.RayTriangle(origin, dir, a, b, c, out float t) || t >= best) continue;
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    if (n.sqrMagnitude < 1e-12f) continue;
                    n.Normalize();
                    if (Vector3.Dot(n, dir) > 0f) n = -n;
                    best = t;
                    found = true;
                    hit = new AnamorphPaintBaker.Hit { Target = i, Point = origin + dir * t, Normal = n, Distance = t };
                }
            }
            return found;
        }

        /// <summary>A grid of quads (two triangles each) on a bumpy surface, plus random boxes; some triangles duplicated with flipped winding.</summary>
        static AnamorphPaintBaker.Target Soup(int id, System.Random rng, Vector3 offset, int grid)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int x = 0; x <= grid; x++)
                for (int z = 0; z <= grid; z++)
                    v.Add(offset + new Vector3(x * 0.5f, (float)rng.NextDouble() * 0.3f, z * 0.5f));
            for (int x = 0; x < grid; x++)
                for (int z = 0; z < grid; z++)
                {
                    int a = x * (grid + 1) + z, b = a + 1, c = a + grid + 1, d = c + 1;
                    t.AddRange(new[] { a, b, d, a, d, c });
                    if (rng.Next(5) == 0) t.AddRange(new[] { a, d, b }); // coincident duplicate: tie, lower index must win
                }
            for (int k = 0; k < 40; k++) // floating slivers and boxes above the surface
            {
                Vector3 p = offset + new Vector3((float)rng.NextDouble() * grid * 0.5f, 0.5f + (float)rng.NextDouble() * 3f, (float)rng.NextDouble() * grid * 0.5f);
                int b0 = v.Count;
                v.Add(p); v.Add(p + new Vector3(0.6f, 0f, 0f)); v.Add(p + new Vector3(0f, 0f, 0.6f)); v.Add(p + new Vector3(0.6f, 0f, 0.6f));
                t.AddRange(new[] { b0, b0 + 1, b0 + 3, b0, b0 + 3, b0 + 2 });
                if (k % 7 == 0) t.AddRange(new[] { b0, b0, b0 + 1 }); // degenerate
            }
            return new AnamorphPaintBaker.Target(id, v.ToArray(), t.ToArray());
        }

        [Test]
        public void TreeCastMatchesPlainLoopExactly()
        {
            var rng = new System.Random(12345);
            var targets = new List<AnamorphPaintBaker.Target>
            {
                Soup(0, rng, Vector3.zero, 30),
                Soup(1, rng, new Vector3(5f, 0f, 5f), 20), // overlaps the first: cross-target ties and ordering
                Soup(2, rng, new Vector3(-3f, 1f, 2f), 3)   // small: stays on the plain loop
            };
            Assert.That(targets[0].Triangles.Length / 3, Is.GreaterThan(AnamorphPaintBaker.TriangleTree.MinTriangles));
            int hits = 0;
            for (int i = 0; i < 4000; i++)
            {
                Vector3 o = new Vector3((float)rng.NextDouble() * 20f - 2f, 2f + (float)rng.NextDouble() * 6f, (float)rng.NextDouble() * 20f - 2f);
                Vector3 d = i % 3 == 0 ? Vector3.down
                    : new Vector3((float)rng.NextDouble() - 0.5f, -(float)rng.NextDouble(), (float)rng.NextDouble() - 0.5f);
                if (d.sqrMagnitude < 1e-4f) d = Vector3.down;
                float max = i % 5 == 0 ? 3f : 200f;
                bool a = BruteCast(targets, o, d, max, out var ha);
                bool b = AnamorphPaintBaker.Cast(targets, o, d, max, out var hb);
                Assert.AreEqual(a, b, $"ray {i}");
                if (!a) continue;
                hits++;
                Assert.AreEqual(ha.Target, hb.Target, $"ray {i} target");
                Assert.AreEqual(ha.Distance, hb.Distance, 0f, $"ray {i} distance");
                Assert.IsTrue(ha.Point.Equals(hb.Point), $"ray {i} point");
                Assert.IsTrue(ha.Normal.Equals(hb.Normal), $"ray {i} normal");
            }
            Assert.That(hits, Is.GreaterThan(1000)); // about 1600 with this seed
        }
    }
}
