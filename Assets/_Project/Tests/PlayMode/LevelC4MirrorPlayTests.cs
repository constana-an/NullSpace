using System.Collections;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 4 T5 washroom mirror (Rendering/PlanarMirror, 2026-11-19): renders its reflection only while the player
    /// can see it, at half the view's resolution, and stops when the player turns away.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC4MirrorPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C4_School";

        [UnityTest, Timeout(300000), AllowStuck("teleported into the washroom behind its uncut door")]
        public IEnumerator Mirror_RendersWhileSeen_HalfResolution_StopsWhenTurnedAway()
        {
            yield return LoadAndSettle();
            var mirror = Object.FindAnyObjectByType<PlanarMirror>();
            Assert.IsNotNull(mirror, "T5 has a planar mirror");
            Assert.IsEmpty(mirror.GetComponentsInChildren<Collider>(true), "the mirror has no collider");

            // T5 is at (32, 16, 6), 4 × 3 m, the mirror on its south wall over the trough
            Motor.Teleport(new Vector3(32.2f, 16.02f, 6.9f), Quaternion.LookRotation(Vector3.back, Vector3.up));
            Camera.SetPitch(0f);
            yield return WaitSeconds(0.6f);
            int seen = mirror.RenderCount;
            Assert.Greater(seen, 0, "facing the mirror renders the reflection");
            UnityEngine.Camera cam = Camera.GetComponent<UnityEngine.Camera>();
            Assert.IsNotNull(mirror.Texture);
            Assert.AreEqual(Mathf.RoundToInt(cam.pixelWidth * 0.5f), mirror.Texture.width, "half resolution");
            Debug.Log($"[MirrorTest] reflection {mirror.Texture.width}x{mirror.Texture.height}, last render call {mirror.LastRenderMs:F2} ms CPU");

            var block = new MaterialPropertyBlock();
            var originalTexture = mirror.Texture;
            Assert.AreEqual(TextureWrapMode.Clamp, originalTexture.wrapMode);
            mirror.Pane.GetPropertyBlock(block);
            Assert.AreEqual(1f, block.GetFloat("_ReflectionOn"));
            mirror.Gate = _ => false;
            yield return WaitSeconds(.1f);
            Assert.AreEqual(seen, mirror.RenderCount);
            mirror.Pane.GetPropertyBlock(block);
            Assert.AreEqual(0f, block.GetFloat("_ReflectionOn"), "A gated surface must not sample stale screen UVs");
            mirror.Gate = null;
            yield return WaitSeconds(.15f);
            Assert.Greater(mirror.RenderCount, seen);
            mirror.Pane.GetPropertyBlock(block);
            Assert.AreEqual(1f, block.GetFloat("_ReflectionOn"));
            Assert.AreSame(originalTexture, mirror.Texture, "Changing visibility must not churn render targets");

            Motor.Teleport(new Vector3(32.2f, 16.02f, 6.9f), Quaternion.LookRotation(Vector3.forward, Vector3.up));
            yield return WaitSeconds(0.3f);
            int away = mirror.RenderCount;
            yield return WaitSeconds(0.6f);
            Assert.AreEqual(away, mirror.RenderCount, "facing away, nothing is rendered");
            mirror.Pane.GetPropertyBlock(block);
            Assert.AreEqual(0f, block.GetFloat("_ReflectionOn"));
        }
    }
}
