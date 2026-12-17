using System.Linq;
using NUnit.Framework;
using NullSpace.Rendering;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public sealed class SanctuaryCourtWallTests
    {
        // The approved mouldings stay on the street wall's court face, inside the budget, and carry no collision.
        [Test]
        public void CourtWall_MatchesApprovedPlacementAndBudget()
        {
            var model = Resources.Load<GameObject>(SanctuaryCourtWall.ModelPath);
            Assert.IsNotNull(model, SanctuaryCourtWall.ModelPath);
            Assert.IsEmpty(model.GetComponentsInChildren<Collider>(true));
            var filters = model.GetComponentsInChildren<MeshFilter>(true);
            Assert.That(filters, Is.Not.Empty);
            int tris = filters.Sum(f => f.sharedMesh.triangles.Length / 3);
            Assert.LessOrEqual(tris, 6000);
            var b = new Bounds();
            bool first = true;
            foreach (var f in filters)
            {
                var mb = f.sharedMesh.bounds;
                var w = new Bounds(f.transform.TransformPoint(mb.center), Vector3.zero);
                foreach (var c in new[] { mb.min, mb.max, new Vector3(mb.min.x, mb.max.y, mb.min.z), new Vector3(mb.max.x, mb.min.y, mb.max.z) })
                    w.Encapsulate(f.transform.TransformPoint(c));
                if (first) { b = w; first = false; } else b.Encapsulate(w);
            }
            Assert.Less(Vector3.Distance(b.min, SanctuaryCourtWall.Expected.min), .03f, b.ToString("F3"));
            Assert.Less(Vector3.Distance(b.max, SanctuaryCourtWall.Expected.max), .03f, b.ToString("F3"));
        }
    }
}
