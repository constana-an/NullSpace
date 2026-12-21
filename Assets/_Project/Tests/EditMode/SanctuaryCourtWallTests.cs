using System.Linq;
using NUnit.Framework;
using NullSpace.Rendering;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public sealed class SanctuaryCourtWallTests
    {
        // The rain streaks must sit under the scuppers the Blender build actually placed.
        [Test]
        public void Scuppers_MatchBlenderBuild()
        {
            var info = System.IO.File.ReadAllText("Tools/Blender/ch7/SanctuaryV2Court/build_info.json");
            var data = JsonUtility.FromJson<Info>(info);
            Assert.AreEqual(2, data.scuppers.Length);
            Assert.AreEqual(data.scuppers[0], SanctuaryCourtWall.Scuppers.x, .002f);
            Assert.AreEqual(data.scuppers[1], SanctuaryCourtWall.Scuppers.y, .002f);
        }

        [System.Serializable] sealed class Info { public float[] scuppers; }

        // The approved mouldings stay on the street wall's court face, inside the budget, and carry no collision.
        static readonly int[] Budget = { 6000, 4000, 8000, 25000, 6000, 6000 };   // street wall, arcade terraces, nave old floor, north balustrade, tower facade, tower interior

        [Test]
        public void CourtPieces_MatchApprovedPlacementAndBudget([Values(0, 1, 2, 3, 4, 5)] int piece)
        {
            var (path, expected) = SanctuaryCourtWall.Pieces[piece];
            var model = Resources.Load<GameObject>(path);
            Assert.IsNotNull(model, path);
            Assert.IsEmpty(model.GetComponentsInChildren<Collider>(true));
            var filters = model.GetComponentsInChildren<MeshFilter>(true);
            Assert.That(filters, Is.Not.Empty);
            int tris = filters.Sum(f => f.sharedMesh.triangles.Length / 3);
            Assert.LessOrEqual(tris, Budget[piece]);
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
            Assert.Less(Vector3.Distance(b.min, expected.min), .03f, b.ToString("F3"));
            Assert.Less(Vector3.Distance(b.max, expected.max), .03f, b.ToString("F3"));
        }
    }
}
