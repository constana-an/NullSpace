using System.Collections;
using System.Linq;
using NUnit.Framework;
using NullSpace.Core;
using NullSpace.Rendering;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// C5M (Ch5_Night_Amendment §1.7): with a level time, BoulleeNightLight makes the whole level night while the time
    /// is Night: night ambient, the moon on the main light (direction too), the real-time rooms' lamps as warm lanterns
    /// and Day puts every value back. No scene: bare lights.
    /// </summary>
    public sealed class BoulleeNightLightTimePlayTests
    {
        GameObject m_Root;
        LevelTime m_Time;
        Color m_Sky;
        readonly System.Collections.Generic.List<Behaviour> m_Others = new System.Collections.Generic.List<Behaviour>();

        [SetUp]
        public void SetUp()
        {
            m_Sky = RenderSettings.ambientSkyColor;
            // the ambient is global: a night light in a scene an earlier test left loaded would write it too
            // (2026-12-09: so does chapter 6's act look - AudioP2SnowInnPlayTests leaves the snow inn loaded and its dawn
            // ambient, 1.0, landed in this test when the shard plan put the two back to back)
            foreach (Behaviour other in Object.FindObjectsByType<BoulleeNightLight>(FindObjectsSortMode.None).Cast<Behaviour>()
                         .Concat(Object.FindObjectsByType<SnowInnActLook>(FindObjectsSortMode.None)))
            {
                if (!other.enabled) continue;
                other.enabled = false;
                m_Others.Add(other);
            }
        }

        [TearDown]
        public void TearDown()
        {
            if (m_Time != null) LevelTime.Uninstall(m_Time);
            m_Time = null;
            if (m_Root != null) Object.Destroy(m_Root);
            RenderSettings.ambientSkyColor = m_Sky;
            foreach (Behaviour other in m_Others)
                if (other != null) other.enabled = true;
            m_Others.Clear();
        }

        [UnityTest]
        public IEnumerator LevelTimeSwitchesLampsAndMoon()
        {
            m_Time = new LevelTime();
            LevelTime.Install(m_Time);
            m_Root = new GameObject("NightLightTest");
            m_Root.SetActive(false);
            var main = new GameObject("Sun").AddComponent<Light>();
            main.type = LightType.Directional;
            main.transform.SetParent(m_Root.transform);
            main.transform.rotation = Quaternion.LookRotation(Vector3.down + Vector3.forward * 0.1f);
            main.intensity = 0.25f;
            Quaternion dayRotation = main.transform.rotation;
            var lamp = new GameObject("RoomLight").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.transform.SetParent(m_Root.transform);
            lamp.intensity = 1.5f;
            lamp.color = Color.white;
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(m_Root.transform);
            cam.tag = "MainCamera";
            // far from any night room a scene left loaded by an earlier test could have (its night light would
            // write its own ambient while the camera is inside)
            m_Root.transform.position = new Vector3(0f, -5000f, 0f);

            var night = m_Root.AddComponent<BoulleeNightLight>();
            night.Configure(main, new Bounds[0]);
            Vector3 moon = new Vector3(-0.457f, -0.407f, 0.791f);
            night.ConfigureLevelTime(moon, 0.15f, new[] { lamp });
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.34f, 0.31f);
            m_Root.SetActive(true);
            yield return null;
            Assert.IsFalse(night.Night, "day time -> day rig");
            Assert.AreEqual(1.5f, lamp.intensity, 1e-4f);

            m_Time.Set(TimeOfDay.Night);
            yield return null;
            Assert.IsTrue(night.Night);
            Assert.Less(RenderSettings.ambientSkyColor.maxColorComponent, 0.1f, "night ambient");
            Assert.AreEqual(0.15f, main.intensity, 1e-4f);
            Assert.Greater(Vector3.Dot(main.transform.forward, moon.normalized), 0.999f, "moon direction");
            Assert.Greater(lamp.intensity, 0f, "never fully dark: the lamp stays on");
            Assert.Less(lamp.color.b, lamp.color.r, "warm lantern");

            m_Time.ResetToDay();
            yield return null;
            Assert.IsFalse(night.Night);
            Assert.AreEqual(0.25f, main.intensity, 1e-4f);
            Assert.AreEqual(1.5f, lamp.intensity, 1e-4f);
            Assert.AreEqual(Color.white, lamp.color);
            Assert.Greater(Quaternion.Dot(main.transform.rotation, dayRotation), 0.9999f);
            // (the day ambient itself is not asserted: RenderSettings belongs to the active scene, which a scene an
            // earlier test is still unloading can change under this test)
        }
    }
}
