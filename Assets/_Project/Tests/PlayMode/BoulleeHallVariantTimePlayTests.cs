using System.Collections;
using NUnit.Framework;
using NullSpace.Core;
using NullSpace.Rendering;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch5_Night_Amendment §1.7: a Boullée hall with a night variant follows the level's time when one is installed
    /// (no door judgement), and keeps the door judgement in levels without a night. No scene: a bare hall object.
    /// </summary>
    public sealed class BoulleeHallVariantTimePlayTests
    {
        GameObject m_Root;
        LevelTime m_Time;

        [TearDown]
        public void TearDown()
        {
            if (m_Time != null) LevelTime.Uninstall(m_Time);
            m_Time = null;
            BoulleeHallVariant.ForceNightRoom = null;
            if (m_Root != null) Object.Destroy(m_Root);
        }

        BoulleeHallVariant MakeHall(out Renderer day, out Renderer night)
        {
            m_Root = new GameObject("HallVariantTest");
            m_Root.SetActive(false);
            day = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<Renderer>();
            night = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<Renderer>();
            Object.Destroy(day.GetComponent<Collider>());
            Object.Destroy(night.GetComponent<Collider>());
            day.transform.SetParent(m_Root.transform);
            night.transform.SetParent(m_Root.transform);
            BoulleeHallVariant v = m_Root.AddComponent<BoulleeHallVariant>();
            v.Configure(null, new Bounds(new Vector3(0f, 500f, 0f), Vector3.one * 10f), new[] { day }, new[] { night },
                null, null, Vector4.zero, new[] { new Vector3(0f, 500f, 5f) }, new[] { true });
            return v;
        }

        [UnityTest]
        public IEnumerator FollowsLevelTime()
        {
            m_Time = new LevelTime();
            LevelTime.Install(m_Time);
            BoulleeHallVariant v = MakeHall(out Renderer day, out Renderer night);
            m_Root.SetActive(true);
            yield return null;
            Assert.IsFalse(v.Night, "day level time -> day look");
            Assert.IsTrue(day.enabled);
            Assert.IsFalse(night.enabled);

            m_Time.Set(TimeOfDay.Night);
            Assert.IsTrue(v.Night, "LevelChanged switches at once");
            Assert.IsFalse(day.enabled);
            Assert.IsTrue(night.enabled);
            yield return null;
            Assert.IsTrue(v.Night, "camera elsewhere does not undo it");

            m_Time.ResetToDay();
            Assert.IsFalse(v.Night);
            Assert.IsTrue(day.enabled);
        }

        [UnityTest]
        public IEnumerator StartsAtNightWhenInstalledNight()
        {
            m_Time = new LevelTime();
            m_Time.Set(TimeOfDay.Night);
            LevelTime.Install(m_Time);
            BoulleeHallVariant v = MakeHall(out _, out Renderer night);
            m_Root.SetActive(true);
            yield return null;
            Assert.IsTrue(v.Night);
            Assert.IsTrue(night.enabled);
        }

        [UnityTest]
        public IEnumerator WithoutLevelTimeKeepsCurrentLook()
        {
            Assert.IsNull(LevelTime.Level);
            BoulleeHallVariant v = MakeHall(out _, out _);
            m_Root.SetActive(true);
            yield return null;
            yield return null;
            Assert.IsFalse(v.Night, "no door crossed -> stays day");
            Assert.AreEqual(true, v.NightDoorNear(new Vector3(0f, 500f, 5.5f)));
        }
    }
}
