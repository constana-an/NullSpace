using System.Collections.Generic;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>The optional backing stone of a chapter 5 mark: off by default (every mark keeps the wall's stone), and
    /// when set it changes the unlit stone only.</summary>
    public class MonumentGlyphBackingTests
    {
        GameObject m_Root;

        [SetUp]
        public void SetUp() => m_Root = new GameObject("GlyphBackingTests");

        [TearDown]
        public void TearDown()
        {
            foreach (MeshRenderer r in m_Root.GetComponentsInChildren<MeshRenderer>(true))
            {
                Object.DestroyImmediate(r.sharedMaterial);
                Object.DestroyImmediate(r.GetComponent<MeshFilter>().sharedMesh);
            }
            Object.DestroyImmediate(m_Root);
        }

        static Vector4 Wall => (Vector4)MonumentGlyphs.WallTint.linear;

        MeshRenderer Crescent(string name, MonumentGlyphs.StoneBacking backing) =>
            MonumentGlyphs.Crescent(m_Root.transform, name, 0.34f, Vector3.zero, Vector3.back, Vector3.up, null, backing);

        IEnumerable<MeshRenderer> MarksWithoutBacking()
        {
            Transform t = m_Root.transform;
            Vector3 n = Vector3.back, up = Vector3.up;
            Color glow = MonumentGlyphs.MoonGlow;
            yield return MonumentGlyphs.Inlay(t, "Inlay", 0.06f, 0.42f, Vector3.zero, n, up, null);
            yield return MonumentGlyphs.Crescent(t, "Crescent", 0.34f, Vector3.zero, n, up, null);
            yield return MonumentGlyphs.Groove(t, "Groove", 0.1f, 1f, Vector3.zero, n, up, null, glow);
            yield return MonumentGlyphs.Ring(t, "Ring", 0.3f, 0.05f, Vector3.zero, n, up, null, glow);
            yield return MonumentGlyphs.Star(t, "Star", 0.2f, Vector3.zero, n, up, null, glow);
            yield return MonumentGlyphs.Bracket(t, "Bracket", new Vector2(1f, 1f), 0f, 1f, 0.05f, Vector3.zero, n, up, null, glow);
        }

        [Test]
        public void WithoutABacking_EveryMark_KeepsTheWallStone_LitOrNot()
        {
            foreach (MeshRenderer r in MarksWithoutBacking())
            {
                Material m = r.sharedMaterial;
                Assert.IsNotNull(m, r.name);
                Assert.IsTrue(m.HasProperty("_StoneUnlit"), r.name);
                foreach (float glow in new[] { 0f, 0.5f, 1f })
                {
                    MonumentGlyphs.SetGlow(r, glow);
                    Assert.AreEqual(Wall, m.GetVector("_StoneTint"), $"{r.name} glow {glow}");
                    Assert.AreEqual(Wall, m.GetVector("_StoneUnlit"), $"{r.name} glow {glow}");
                }
            }
        }

        [Test]
        public void WithABacking_OnlyTheUnlitStoneChanges()
        {
            // a made-up slab, not the crypt door's
            var backing = new MonumentGlyphs.StoneBacking("test_slab", new Color(0.3f, 0.28f, 0.25f, 1f));
            Material plain = Crescent("Plain", null).sharedMaterial, slab = Crescent("Slab", backing).sharedMaterial;
            Assert.AreEqual((Vector4)backing.Tint.linear, slab.GetVector("_StoneUnlit"));
            foreach (string v in new[] { "_StoneTint", "_GlowColor", "_FillDay", "_FillNight", "_Tile" })
                Assert.AreEqual(plain.GetVector(v), slab.GetVector(v), v);
            foreach (string f in new[] { "_Glow", "_Exposure", "_TexMean", "_Depth" })
                Assert.AreEqual(plain.GetFloat(f), slab.GetFloat(f), f);
        }

        [Test]
        public void AProudSlab_LiftsTheMarkAboveIt_NoBackingKeepsTheOldLift()
        {
            var backing = new MonumentGlyphs.StoneBacking("test_slab", Color.gray, 0.004f);
            float plain = Crescent("Plain", null).transform.localPosition.z, slab = Crescent("Slab", backing).transform.localPosition.z;
            // normal = back (-z): the lift goes towards -z
            Assert.AreEqual(-MonumentGlyphs.RecessLift, plain, 1e-6f);
            Assert.AreEqual(-(MonumentGlyphs.RecessLift + 0.004f), slab, 1e-6f);
            Assert.AreEqual(MonumentGlyphs.RecessLift, MonumentGlyphs.LiftOf(null));
        }

        [Test]
        public void TheCryptCrescent_IsOnTheLoggiaSlab()
        {
            MonumentGlyphs.StoneBacking b = NightLockMarkers.MoonBacking;
            Assert.IsNotNull(b);
            Assert.AreEqual("loggia", b.Key);
            Assert.AreEqual((Color)new Color32(0x77, 0x73, 0x6C, 0xFF), b.Tint);
            Assert.AreEqual(0.004f, b.Proud, 1e-6f);
        }

        [Test]
        public void TheFillMeasure_DividesByTheStoneItSees()
        {
            Assert.AreEqual(MonumentGlyphs.WallTint, MonumentGlyphs.StoneTintOf(null));
            var backing = new MonumentGlyphs.StoneBacking("test_slab", new Color(0.3f, 0.28f, 0.25f, 1f));
            Assert.AreEqual(backing.Tint, MonumentGlyphs.StoneTintOf(backing));
        }
    }
}
