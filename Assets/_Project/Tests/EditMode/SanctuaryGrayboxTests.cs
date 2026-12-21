using NUnit.Framework;
using NullSpace.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public sealed class SanctuaryGrayboxTests
    {
        static SanctuaryGraybox.Data Load() =>
            JsonUtility.FromJson<SanctuaryGraybox.Data>(Resources.Load<TextAsset>(SanctuaryGraybox.DataPath).text);

        static Bounds Box(SanctuaryGraybox.Box b)
        {
            var r = new Bounds();
            r.SetMinMax(new Vector3(b.min[0], b.min[1], b.min[2]), new Vector3(b.max[0], b.max[1], b.max[2]));
            return r;
        }

        // Walkable volumes in the water court the proxies must stay out of: the court floor (y -4.5) and the
        // west and east terraces (y 1.5), each to head height.
        static readonly Bounds[] Walk =
        {
            Range(new Vector3(-19f, -4.5f, -13f), new Vector3(18f, -2.4f, 12f)),
            Range(new Vector3(-19f, 1.47f, -13f), new Vector3(-13.4f, 3.6f, 4f)),
            Range(new Vector3(9.02f, 1.47f, -13f), new Vector3(17.8f, 3.6f, 9.8f)),
            // nave: the strip in front of the upright old floor, floor y 7.1, to head height
            Range(new Vector3(-76f, 7.1f, -38f), new Vector3(-69.75f, 9.3f, -20f)),
            // north gallery bridge deck between the two rails (posts at z -35.5 / -31.9), to head height
            Range(new Vector3(-69f, 10.5f, -35.35f), new Vector3(-13f, 12.4f, -32.05f)),
            // tower west door: the bridge end through the portal to the first flight, to head height
            Range(new Vector3(-13.7f, 10.5f, -35.4f), new Vector3(-11.9f, 13.4f, -32f)),
            // tower first landing in front of the machinery-room front (face x -6.89), to head height
            Range(new Vector3(-11.4f, 13.53f, -47f), new Vector3(-7.08f, 15.25f, -44.2f)),
            // tower ground floor along the north inner wall (face z -28), to head height
            Range(new Vector3(-11f, 10.53f, -30f), new Vector3(8f, 12.4f, -28.25f)),
        };

        static Bounds Range(Vector3 min, Vector3 max) { var b = new Bounds(); b.SetMinMax(min, max); return b; }

        [Test]
        public void CourtGraybox_IsWellFormedAndOutOfWalkways()
        {
            var data = Load();
            Assert.That(data.boxes, Is.Not.Empty);
            foreach (var b in data.boxes)
            {
                StringAssert.Contains("_Proxy_", b.name);
                for (int i = 0; i < 3; i++) Assert.Less(b.min[i], b.max[i], b.name);
                var box = Box(b);
                foreach (var w in Walk) Assert.IsFalse(box.Intersects(w), $"{b.name} enters walkable volume {w}");
            }
        }

        [Test]
        public void CourtGraybox_IsRenderOnly()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = SanctuaryGraybox.Build(scene, Load(), "test");
                Assert.AreEqual(Load().boxes.Length, root.GetComponentsInChildren<MeshRenderer>().Length);
                Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
