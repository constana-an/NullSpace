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
    /// full, at the snow line 0.64 m above the bucket floor); the valve wheel turns on <c>_Wheel</c> about its hub and the
    /// inlet lever on <c>_Lever</c> about the pivot 0.10 m in front of the root, while both mounts stay put.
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

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SnowInnArtPartsWaterPlayTests : LevelRobotFixture
    {
        protected override string SceneName => SandboxSnowInnWaterAutoplay.Id;

        static Transform Named(string name)
        {
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == name) return t;
            return null;
        }

        [UnityTest]
        public IEnumerator ValveWheel_TurnsAboutItsHub_MountStays()
        {
            yield return LoadAndSettle();
            string valve = SandboxSnowInnWaterAutoplay.Valve;
            Transform root = Named("PoolValve_" + valve), wheelNode = Named($"PoolValve_{valve}_Wheel");
            Transform wheel = Named("PoolValveWheel"), mount = Named("PoolValveMount");
            Assert.IsNotNull(wheel); Assert.IsNotNull(mount);
            Assert.AreSame(wheelNode, wheel.parent, "wheel on _Wheel");
            Assert.That(mount.IsChildOf(root) && !mount.IsChildOf(wheelNode), "mount on the root, not the wheel");
            Assert.Less(wheel.localPosition.magnitude, 0.001f, "no extra offset on the wheel");
            Assert.IsFalse(Named($"PoolValve_{valve}_Spoke0").GetComponent<Renderer>().enabled);
            Vector3 hub = wheel.GetComponent<Renderer>().bounds.center;
            Vector3 mountAt = mount.position; Quaternion mountRot = mount.rotation;
            Quaternion before = wheel.rotation;

            Assert.IsTrue(WaterSystem.Find().Turn(valve));
            yield return WaitSeconds(1f);
            float angle = Quaternion.Angle(before, wheel.rotation);
            Assert.Greater(angle, 20f, "the wheel turns with the transfer");
            Assert.Less(Vector3.Angle(Vector3.forward, wheel.forward), 0.5f, "about local Z");
            Assert.Less(Vector3.Distance(hub, wheel.GetComponent<Renderer>().bounds.center), 0.01f, "about its hub");
            Assert.Less(Vector3.Distance(mountAt, mount.position), 1e-4f);
            Assert.Less(Quaternion.Angle(mountRot, mount.rotation), 0.01f, "the mount stays");
        }

        [UnityTest]
        [Exhaustive] // 129 s under load (2026-12-07 audit)
        public IEnumerator InletLever_Turns90_AboutThePivot_MountStays()
        {
            yield return LoadAndSettle();
            string inlet = SandboxSnowInnWaterAutoplay.Inlet;
            Transform root = Named("PoolInlet_" + inlet), leverNode = Named($"PoolInlet_{inlet}_Lever");
            Transform lever = Named("PoolInletLever"), mount = Named("PoolInletMount");
            Assert.IsNotNull(lever); Assert.IsNotNull(mount);
            Assert.AreSame(leverNode, lever.parent, "lever on _Lever");
            Assert.That(mount.IsChildOf(root) && !mount.IsChildOf(leverNode));
            Assert.Less(Vector3.Distance(root.TransformPoint(new Vector3(0f, 0f, -0.1f)), lever.position), 0.001f,
                "pivot 0.10 m in front of the root, applied once");
            Assert.AreEqual(Vector3.one.x, lever.lossyScale.x, 0.001f, "no greybox lever scale on the model");
            Assert.AreEqual(1f, lever.lossyScale.y, 0.001f);
            Vector3 mountAt = mount.position;

            var water = WaterSystem.Find();
            Assert.IsTrue(water.Rules.IsOpen(inlet), "open at the start");
            Vector3 openRight = lever.right;
            Assert.Greater(Mathf.Abs(openRight.y), 0.99f, "open = standing up");
            Assert.IsTrue(water.Toggle(inlet));
            yield return WaitSeconds(0.3f);
            Assert.Greater(Mathf.Abs(lever.right.x), 0.99f, "closed = across");
            Assert.AreEqual(90f, Vector3.Angle(openRight, lever.right), 0.5f);
            Assert.Less(Vector3.Distance(root.TransformPoint(new Vector3(0f, 0f, -0.1f)), lever.position), 0.001f, "turns about the pivot");
            Assert.Less(Vector3.Distance(mountAt, mount.position), 1e-4f, "the mount stays");
            Assert.IsTrue(water.Toggle(inlet));
            yield return WaitSeconds(0.3f);
            Assert.Greater(Mathf.Abs(lever.right.y), 0.99f, "open again");
        }
    }
}
