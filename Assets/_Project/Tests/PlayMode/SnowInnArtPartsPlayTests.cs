using System.Collections;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 6 hand-made parts on moving mechanism nodes (Data/Styles/ArtParts.json <c>parent</c> / <c>attach</c>): the
    /// wooden snow bucket rides <c>_Body</c> and its full-line band is the first renderer under <c>_Mark</c> (recoloured when
    /// full, at the snow line 0.64 m above the bucket floor).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SnowInnArtPartsBucketPlayTests : LevelRobotFixture
    {
        protected override string SceneName => SandboxSnowInnSnowAutoplay.Id;

        const string Bucket = SandboxSnowInnSnowAutoplay.Bucket, P = "SnowBucket_" + SandboxSnowInnSnowAutoplay.Bucket;

        static Transform Named(string name)
        {
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == name) return t;
            return null;
        }

        [UnityTest]
        public IEnumerator Bucket_RidesTheBody_MarkAtTheSnowLine_RecolouredWhenFull()
        {
            yield return LoadAndSettle();
            Transform body = Named(P + "_Body"), mark = Named(P + "_Mark");
            Transform part = Named("ArtPart_SnowBucket_A_1"), band = Named("SnowBucketFullMark");
            Assert.IsNotNull(body); Assert.IsNotNull(mark); Assert.IsNotNull(part); Assert.IsNotNull(band);
            Assert.AreSame(body, part.parent, "the bucket model hangs on _Body");
            Assert.AreSame(mark, band.parent, "the band is under _Mark");
            Assert.AreEqual(0, band.GetSiblingIndex(), "first under _Mark (the presenter reads the idle colour from it)");
            Assert.IsFalse(Named(P + "_WallN").GetComponent<Renderer>().enabled, "greybox walls hidden");
            Assert.IsFalse(Named(P + "_MarkN").GetComponent<Renderer>().enabled, "greybox band hidden");
            Renderer bandRenderer = band.GetComponent<Renderer>();
            Assert.IsTrue(bandRenderer.enabled);
            Assert.AreEqual(0.64f, body.InverseTransformPoint(bandRenderer.bounds.center).y, 0.01f, "band centred 0.64 m above the bucket base");

            SnowSystem snow = SnowSystem.Find();
            var looks = snow.Presenter as GreyboxSnowPresenter;
            Assert.IsNotNull(looks);
            snow.enabled = false; // drive the presenter directly (the system would redraw the empty bucket every frame)
            var block = new MaterialPropertyBlock();
            bandRenderer.GetPropertyBlock(block);
            Color idle = block.isEmpty ? bandRenderer.sharedMaterial.GetColor("_BaseColor") : block.GetColor("_BaseColor");
            Vector3 bandAt = band.position;

            looks.SetBucket(Bucket, 1f, true, 1f);
            yield return null;
            bandRenderer.GetPropertyBlock(block);
            Color full = block.GetColor("_BaseColor");
            Assert.Greater(Mathf.Abs(full.r - idle.r) + Mathf.Abs(full.g - idle.g) + Mathf.Abs(full.b - idle.b), 0.3f, $"full colour {full} vs {idle}");
            Assert.AreEqual(-0.8f, band.position.y - bandAt.y, 0.01f, "the band sinks with the full bucket");
            Assert.AreEqual(0.64f, looks.SnowHeight(Bucket) + 0.06f, 0.01f, "full snow reaches the band");

            looks.SetBucket(Bucket, 0f, false, 0f);
            yield return null;
            bandRenderer.GetPropertyBlock(block);
            Color back = block.GetColor("_BaseColor");
            Assert.Less(Mathf.Abs(back.r - idle.r) + Mathf.Abs(back.g - idle.g) + Mathf.Abs(back.b - idle.b), 0.01f, $"back to the band's own colour when emptied ({back} vs {idle})");
        }
    }
}
