using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.EditorTools;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Chapter 6 art r7 (ArtBible/Chapter6_SnowInn_Direction.md §17): hot-spring water, reflecting ice floors, steam
    /// that shows where it goes. Contract side: the shaders exist with the properties the presenters write, the water
    /// sandbox uses SnowInn_v1 with fresh compiled rooms, the water presenter's drawn calm follows the rules' calm and
    /// never adds a collider, the mirror's knobs are clamped.
    /// </summary>
    public class Ch6ArtR7Tests
    {
        const string WaterLevel = "Sandbox_SnowInn_Water_01";

        GameObject m_Root;

        [TearDown]
        public void TearDown()
        {
            if (m_Root != null) Object.DestroyImmediate(m_Root);
        }

        [Test]
        public void Shaders_Exist_WithThePropertiesThePresentersWrite()
        {
            Shader shell = Shader.Find(SnowInnLevelStyle.ShellShader);
            Assert.IsNotNull(shell);
            var material = new Material(shell);
            try
            {
                Assert.IsTrue(material.HasProperty("_BathOrigin"));
                Assert.IsTrue(material.HasProperty("_BathHalfSize"));
                Assert.AreEqual(0f, material.GetVector("_BathOrigin").w);
            }
            finally { Object.DestroyImmediate(material); }
            Shader water = Shader.Find(SnowInnLevelStyle.WaterShader);
            Assert.IsNotNull(water, "water shader");
            foreach (string p in new[] { "_ReflectionTex", "_ReflectionOn", "_Disturb", "_Level", "_Inlet" })
                Assert.GreaterOrEqual(water.FindPropertyIndex(p), 0, $"water {p}");
            Shader trail = Shader.Find(SnowInnLevelStyle.SteamTrailShader);
            Assert.IsNotNull(trail, "steam trail shader");
            foreach (string p in new[] { "_Length", "_Reveal", "_Wet" })
                Assert.GreaterOrEqual(trail.FindPropertyIndex(p), 0, $"trail {p}");
            Shader ice = Shader.Find(SnowInnLevelStyle.IceShader);
            foreach (string p in new[] { "_ReflectionTex", "_ReflectionOn", "_HeatDir", "_ReflectStrength", "_BaseColor", "_Smoothness" })
                Assert.GreaterOrEqual(ice.FindPropertyIndex(p), 0, $"ice {p}");
        }

        [Test]
        public void WaterSandbox_IsSnowInn_AndEveryRoomHasAFreshCompiledShell()
        {
            string styles = File.ReadAllText("Assets/_Project/Data/Styles/LevelStyles.json");
            StringAssert.Contains($"\"levelId\": \"{WaterLevel}\", \"style\": \"{SnowInnLevelStyle.StyleName}\"", styles);
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"Assets/_Project/Data/Levels/{WaterLevel}.json"));
            foreach (RoomLayout room in level.rooms.Where(r => !r.IsExterior))
            {
                bool ok = SnowInnCompiledRoom.TryLoad(WaterLevel, room.roomId, out _, out string why);
                Assert.IsTrue(ok, $"{room.roomId}: {why}");
            }
        }

        /// <summary>A pool root with the generator's part names (a flattened cube pane carrying a PlanarMirror).</summary>
        SnowInnWaterPresenter MakePool(out Transform pane)
        {
            m_Root = new GameObject("R7Test");
            var pool = new GameObject("Pool_R7");
            pool.transform.SetParent(m_Root.transform, false);
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(p.GetComponent<Collider>());
            p.name = "Pool_R7_Mirror";
            p.transform.SetParent(pool.transform, false);
            p.transform.localScale = new Vector3(4f, 0.002f, 6f);
            p.AddComponent<PlanarMirror>().Configure(p.GetComponent<Renderer>(), Vector3.up, Vector3.zero);
            p.SetActive(false);
            var surface = new GameObject("Pool_R7_Surface");
            surface.transform.SetParent(pool.transform, false);
            pane = p.transform;
            return m_Root.AddComponent<SnowInnWaterPresenter>();
        }

        [Test]
        public void WaterPresenter_DrawnCalm_FollowsTheRules_NoCollider()
        {
            SnowInnWaterPresenter looks = MakePool(out Transform pane);
            const float dt = 1f / 60f;
            looks.Advance("R7", 0.8f, true, false, dt);
            Assert.IsTrue(pane.gameObject.activeSelf, "wet: the surface shows");
            Assert.AreEqual(0.804f, pane.localPosition.y, 1e-4f, "the drawn surface sits at the rules' level");
            Assert.IsFalse(looks.ReflectionReadable("R7"));
            Assert.IsTrue(looks.RipplesOn("R7"));
            // inlet shut: the ripples die down for the whole calm wait, but the reflection stays broken until calm
            for (float t = 0f; t < WaterRules.CalmSeconds * 1.5f; t += dt)
            {
                looks.Advance("R7", 0.8f, false, false, dt);
                Assert.IsFalse(looks.ReflectionReadable("R7"), $"not calm yet at {t:F2} s");
                Assert.GreaterOrEqual(looks.Disturbance("R7"), SnowInnWaterPresenter.SettledDisturbance - 1e-4f);
            }
            float sharp = -1f;
            for (float t = 0f; t < 0.5f; t += dt)
            {
                looks.Advance("R7", 0.8f, false, true, dt);
                if (sharp < 0f && looks.ReflectionReadable("R7")) sharp = t;
            }
            Assert.GreaterOrEqual(sharp, 0f, "calm: the reflection sharpens");
            Assert.Less(sharp, 0.3f, "sharp before the 0.3 s reflection gaze (SocketGazeDiscovery dwell) can discover anything");
            Assert.IsTrue(looks.MirrorOn("R7"));
            // the water starts moving: broken again within a quarter second
            for (float t = 0f; t < SnowInnWaterPresenter.BreakSeconds + dt; t += dt) looks.Advance("R7", 0.8f, true, false, dt);
            Assert.IsFalse(looks.ReflectionReadable("R7"));
            looks.Advance("R7", 0f, false, false, dt);
            Assert.IsFalse(pane.gameObject.activeSelf, "dry: no surface");
            Assert.AreEqual(-1f, looks.SurfaceHeight("R7"));
            Assert.IsFalse(m_Root.transform.Find("Pool_R7/Pool_R7_Surface").gameObject.activeSelf, "the greybox sheet stays hidden");
            Assert.AreEqual(0, m_Root.GetComponentsInChildren<Collider>(true).Length, "presentation only: no collider");
        }

        [Test]
        public void Detail_ScalesDecorativeTargets_WithoutChangingTheAuthoredScale()
        {
            m_Root = new GameObject("Decorative mirror");
            var mirror = m_Root.AddComponent<PlanarMirror>();
            mirror.ResolutionScale = .5f;
            Assert.AreEqual(new Vector2Int(720, 405), mirror.TextureSize(1920, 1080, DisplaySettings.DetailMode.Performance));
            Assert.AreEqual(new Vector2Int(1200, 675), mirror.TextureSize(1920, 1080, DisplaySettings.DetailMode.High));
            Assert.AreEqual(new Vector2Int(960, 540), mirror.TextureSize(1920, 1080, DisplaySettings.DetailMode.Default));
            Assert.AreEqual(.5f, mirror.ResolutionScale);
            mirror.MaxTextureHeight = 486;
            Assert.AreEqual(486, mirror.TextureSize(3840, 2160, DisplaySettings.DetailMode.High).y);
            Assert.That(mirror.TextureSize(3840, 2160, DisplaySettings.DetailMode.Performance).y, Is.InRange(364, 365));
            Assert.AreEqual(486, mirror.MaxTextureHeight);
        }

        [Test]
        public void Detail_ProtectsStillWaterBeforeTheClueIsReadable_AndReleasesItAfterwards()
        {
            var water = MakePool(out Transform pane);
            var mirror = pane.GetComponent<PlanarMirror>();
            const float dt = 1f / 60f;
            water.Advance("R7", .8f, true, false, dt);
            Assert.AreEqual(408, mirror.TextureSize(1600, 900, DisplaySettings.DetailMode.Performance).x);
            for (int frame = 0; frame < 30; ++frame)
            {
                water.Advance("R7", .8f, false, true, dt);
                if (water.ReflectionReadable("R7")) Assert.IsTrue(mirror.PreserveClarity);
            }
            Assert.IsTrue(water.ReflectionReadable("R7"));
            foreach (DisplaySettings.DetailMode mode in System.Enum.GetValues(typeof(DisplaySettings.DetailMode)))
                Assert.AreEqual(new Vector2Int(1200, 675), mirror.TextureSize(1600, 900, mode));
            for (int frame = 0; frame < 30; ++frame) water.Advance("R7", .8f, true, false, dt);
            Assert.IsFalse(mirror.PreserveClarity);
            Assert.AreEqual(680, mirror.TextureSize(1600, 900, DisplaySettings.DetailMode.High).x);
        }

        [Test]
        public void Detail_SceneryWeatherUsesTheAuthoredRateAsItsBaseline()
        {
            Assert.AreEqual(180f, 300f * SnowInnActLook.WeatherDensity(DisplaySettings.DetailMode.Performance), 1e-4f);
            Assert.AreEqual(300f, 300f * SnowInnActLook.WeatherDensity(DisplaySettings.DetailMode.Default), 1e-4f);
            Assert.AreEqual(375f, 300f * SnowInnActLook.WeatherDensity(DisplaySettings.DetailMode.High), 1e-4f);
        }

        [Test]
        public void PlanarMirror_Knobs_AreClamped()
        {
            var go = new GameObject("R7Mirror");
            m_Root = go;
            var mirror = go.AddComponent<PlanarMirror>();
            mirror.ResolutionScale = 0.05f;
            Assert.AreEqual(0.25f, mirror.ResolutionScale);
            mirror.ResolutionScale = 3f;
            Assert.AreEqual(1f, mirror.ResolutionScale);
            Assert.IsFalse(mirror.Hdr, "LDR unless asked (chapter 4's mirror keeps its target)");
            Assert.That(SnowInnLevelStyle.IceReflectionResolution, Is.InRange(0.25f, 0.5f));
            Assert.That(SnowInnWaterPresenter.BrokenResolution, Is.InRange(0.25f, SnowInnWaterPresenter.SharpResolution));
        }

        [Test]
        public void SteamMeltRules_MeltSources_IsReadOnlyView()
        {
            var rules = new SteamMeltRules(new[] { "S" }, new[] { ("Ice_1", (System.Collections.Generic.IEnumerable<string>)new[] { "X_01", "X_02" }) }, 4f);
            CollectionAssert.AreEquivalent(new[] { "X_01", "X_02" }, rules.MeltSources("Ice_1"));
            CollectionAssert.IsEmpty(rules.MeltSources("nope"));
            CollectionAssert.IsEmpty(rules.MeltSources(null));
        }
    }
}
