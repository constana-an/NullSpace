using System.Collections;
using System.Linq;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// c5-look2: the far silhouette over S1's facade is drawn for the player camera while the player is in S1, never
    /// with the player in H1 (whose open dome looks up towards the masses' sky), and is off between renders.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class BoulleeFarSilhouettePlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C5_Monument";

        static BoulleeFarSilhouette Far => Object.FindAnyObjectByType<BoulleeFarSilhouette>();

        static Renderer[] Masses() => Far.GetComponentsInChildren<Renderer>(true);

        /// <summary>One render of the player's own camera where it stands; true when the masses were drawn.</summary>
        static bool RenderPlayerCamera()
        {
            UnityEngine.Camera cam = Camera.GetComponent<UnityEngine.Camera>();
            RenderTexture target = cam.targetTexture;
            var rt = new RenderTexture(320, 180, 24);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
            }
            finally
            {
                cam.targetTexture = target;
                Object.Destroy(rt);
            }
            Assert.IsTrue(Masses().All(r => !r.enabled), "the masses are off outside the player camera's render");
            return Far.ShownLastFrame;
        }

        [UnityTest]
        [Exhaustive] // 23 s (2026-12-03)
        public IEnumerator DrawnWithThePlayerInS1_NotInH1()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(Far, "the style wires the far silhouette");
            Assert.AreEqual(3, Masses().Length);
            Assert.AreEqual("Room_S1", RoomName, "the level starts in S1");
            Assert.IsTrue(RenderPlayerCamera(), "player in S1: the masses are drawn");

            Motor.Teleport(new Vector3(0f, 0f, 3f), Quaternion.identity); // H1's island
            yield return WaitUntil(() => RoomName == "Room_H1", 5f);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual("Room_H1", RoomName);
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
            {
                Motor.Teleport(new Vector3(0f, 0f, 3f), Quaternion.Euler(0f, yaw, 0f));
                yield return null;
                Camera.SetPitch(-60f); // negative = up (PlayerCamera: mouse up lowers the pitch)
                Assert.AreEqual("Room_H1", RoomName);
                Assert.IsFalse(RenderPlayerCamera(), $"player in H1 (yaw {yaw}, looking up): the masses are not drawn");
            }
        }
    }
}
