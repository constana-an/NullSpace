using System.Collections.Generic;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch5 B2 fix: the analytic night edge (Spatial/ShadowEdgeField) never claims ground the cells (= the
    /// colliders) do not have, and runs within one cell diagonal of the cells' staircase.</summary>
    public class ShadowEdgeFieldTests
    {
        static readonly Vector3[] Lights =
        {
            new Vector3(0.62f, -0.55f, 0.56f), new Vector3(-0.3f, -0.8f, 0.52f), new Vector3(0.05f, -0.4f, -0.91f),
            new Vector3(-0.71f, -0.3f, -0.63f),
        };

        static List<Vector2[]> Shadows(Vector3 light, float planeY)
        {
            var list = new List<Vector2[]>();
            // an obelisk (H1) and two piers, plus one caster above the plane's reach
            list.Add(ShadowBridgeMath.ShadowPolygon(new Vector2(0f, 0f), new Vector2(0.9f, 0.9f), 0f, 10f, light.normalized, planeY));
            list.Add(ShadowBridgeMath.ShadowPolygon(new Vector2(-3f, 2f), new Vector2(1.05f, 0.5f), 0f, 4.5f, light.normalized, planeY));
            list.Add(ShadowBridgeMath.ShadowPolygon(new Vector2(3f, -2f), new Vector2(0.4f, 1.2f), 0.5f, 3f, light.normalized, planeY));
            return list;
        }

        [Test]
        public void Margin_Positive_OnlyOnSolidCells_BothRules_AndHugsTheStaircase()
        {
            var grid = new ShadowGrid(-12f, -12f, 12f, 12f);
            var rng = new System.Random(7);
            foreach (Vector3 light in Lights)
            foreach (bool lightRule in new[] { false, true })
            {
                List<Vector2[]> polys = Shadows(light, 0f);
                bool[] solid = ShadowMask.SolidCells(grid, polys, lightRule);
                Color[] tex = ShadowEdgeField.NewTexels();
                int n = ShadowEdgeField.Pack(polys, grid.Cell, tex);
                Assert.AreEqual(3, n);
                int inside = 0, solidSamples = 0, far = 0;
                for (int s = 0; s < 60000; s++)
                {
                    var q = new Vector2((float)(rng.NextDouble() * 23.8 - 11.9), (float)(rng.NextDouble() * 23.8 - 11.9));
                    Vector2Int c = grid.CellOf(q);
                    bool cellSolid = solid[c.x + c.y * grid.Nx];
                    float m = ShadowEdgeField.Margin(tex, n, q, lightRule);
                    if (m > 0f)
                    {
                        inside++;
                        Assert.IsTrue(cellSolid, $"margin {m:F4} at {q} but the cell is not solid (light {light}, lightRule {lightRule})");
                    }
                    if (cellSolid)
                    {
                        solidSamples++;
                        // a solid cell's point is never more than a cell diagonal (+ the cell's own width) outside the line
                        if (m < -grid.Cell * 2.9f) far++;
                    }
                }
                Assert.Greater(inside, 0);
                Assert.Less(far, solidSamples * 0.005f + 1, "the outline hugs the cells' staircase (within about three cells; overlapping shadows aside)");
                Assert.Greater(inside, solidSamples * 0.8f, "most of the walkable ground is inside the outline");
            }
        }

        [Test]
        public void Pack_Overflow_FallsBackToTheMaskEdge()
        {
            var many = new List<Vector2[]>();
            for (int i = 0; i <= ShadowEdgeField.MaxPolygons; i++)
                many.Add(new[] { new Vector2(i, 0), new Vector2(i + 0.5f, 0), new Vector2(i + 0.5f, 0.5f) });
            Assert.AreEqual(0, ShadowEdgeField.Pack(many, 0.0625f, ShadowEdgeField.NewTexels()));
            Assert.AreEqual(0, ShadowEdgeField.Pack(null, 0.0625f, ShadowEdgeField.NewTexels()));
        }
    }
}
