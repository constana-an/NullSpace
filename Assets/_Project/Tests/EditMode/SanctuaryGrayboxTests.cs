using NUnit.Framework;
using NullSpace.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public sealed class SanctuaryGrayboxTests
    {
        const float WallZ = 11.38f;

        static SanctuaryGraybox.Data Load() =>
            JsonUtility.FromJson<SanctuaryGraybox.Data>(Resources.Load<TextAsset>(SanctuaryGraybox.DataPath).text);

        // Proxies sit on the court face of the street wall and never reach into the landing walkway
        // (y 1.5, z 9.8–11.2 for x ≥ -1) further than a moulding can without clipping the player camera.
        [Test]
        public void CourtGraybox_StaysOnTheWallAndOutOfTheWalkway()
        {
            var data = Load();
            Assert.That(data.boxes, Is.Not.Empty);
            foreach (var b in data.boxes)
            {
                StringAssert.StartsWith("SM_PS_V2Court_Proxy_", b.name);
                for (int i = 0; i < 3; i++) Assert.Less(b.min[i], b.max[i], b.name);
                Assert.GreaterOrEqual(b.max[2], WallZ, b.name + " must be anchored into the wall");
                Assert.LessOrEqual(WallZ - b.min[2], .6f, b.name + " projects too far");
                bool overWalkway = b.max[0] > -1f && b.min[1] < 3.6f && b.max[1] > 1.5f;
                if (overWalkway) Assert.LessOrEqual(WallZ - b.min[2], .161f, b.name + " intrudes into the landing");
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
