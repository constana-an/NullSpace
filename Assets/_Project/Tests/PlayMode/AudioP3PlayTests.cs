using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    public class AudioP3AmbientPlayTests : AudioP2FixtureBase
    {
        protected override string SceneName => "Level_01_Entry";

        [UnityTest]
        public IEnumerator Pause_DucksAmbientToPointFour_NotZeroOrOne_AndResumeRestores()
        {
            yield return LoadAndSettle();
            AmbientDirector amb = AmbientDirector.Instance;
            Assert.IsNotNull(amb, "AmbientDirector.Instance");

            AudioSource[] sources = amb.GetComponentsInChildren<AudioSource>(true);
            AudioSource drone = sources.Single(s => s.clip != null && s.clip.name == "AmbientDrone");
            AudioSource wind = sources.Single(s => s.clip != null && s.clip.name == "AmbientWind");

            // Wait for Level_01_Entry fade-in to reach steady state.
            yield return WaitSeconds(2.6f);
            float droneBefore = drone.volume;
            float windUnscaledBefore = wind.volume / Mathf.Max(0.01f, amb.WindGustGain);
            Assert.Greater(droneBefore, 0.005f, "Drone audible before pause");
            Assert.Greater(windUnscaledBefore, 0.005f, "Wind audible before pause");
            Assert.AreEqual(1f, amb.PauseScale, 1e-3f);

            GamePause.Pause();
            yield return WaitSeconds(0.25f);

            Assert.AreEqual(0.4f, amb.PauseScale, 1e-3f, "Pause must duck ambient to x0.4");
            Assert.AreEqual(droneBefore * 0.4f, drone.volume, droneBefore * 0.04f, "Drone volume at x0.4 during pause");
            float windUnscaledPaused = wind.volume / Mathf.Max(0.01f, amb.WindGustGain);
            Assert.AreEqual(windUnscaledBefore * 0.4f, windUnscaledPaused, windUnscaledBefore * 0.04f,
                "Wind volume at x0.4 during pause");

            GamePause.Resume();
            yield return WaitSeconds(0.25f);
            Assert.AreEqual(1f, amb.PauseScale, 1e-3f, "Resume restores PauseScale to 1.0");
            Assert.AreEqual(droneBefore, drone.volume, droneBefore * 0.04f, "Drone restored after resume");
        }

        [UnityTest]
        public IEnumerator WindGust_RandomizesPeriodBetween5And11Seconds_AndModulatesLevel()
        {
            yield return LoadAndSettle();
            AmbientDirector amb = AmbientDirector.Instance;
            Assert.IsNotNull(amb);

            Assert.That(amb.WindGustDuration, Is.InRange(5f, 11f), "Initial wind gust period in [5, 11]s");

            MethodInfo pickNext = typeof(AmbientDirector).GetMethod("PickNextWindGust",
                BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo updateGust = typeof(AmbientDirector).GetMethod("UpdateWindGust",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(pickNext, "AmbientDirector.PickNextWindGust");
            Assert.IsNotNull(updateGust, "AmbientDirector.UpdateWindGust");

            var durations = new HashSet<float>();
            for (int i = 0; i < 8; i++)
            {
                pickNext.Invoke(amb, null);
                float dur = amb.WindGustDuration;
                Assert.That(dur, Is.InRange(5f, 11f), $"Gust duration #{i} out of range");
                durations.Add(Mathf.Round(dur * 100f));
            }
            Assert.Greater(durations.Count, 2, "Gust durations must vary randomly, not lock to a fixed period");

            // Stepping a full gust cycle changes WindGustGain away from a static constant.
            float gStart = amb.WindGustGain;
            for (int s = 0; s < 30; s++)
                updateGust.Invoke(amb, new object[] { 0.1f });
            Assert.Greater(Mathf.Abs(amb.WindGustGain - gStart), 0.005f, "Runtime gust modulation moves wind level");
        }
    }

    public class AudioP3PlatformHumPlayTests : AudioP2FixtureBase
    {
        protected override string SceneName => SandboxPlatformAutoplay.Id;

        [UnityTest]
        public IEnumerator PlatformHum_FollowsEffectsVolume_AndUsesDecorLoopPriority()
        {
            yield return LoadAndSettle();
            MovingPlatform lift = PlatformSystem.Find().Platform("Plat_P_1");
            Assert.IsNotNull(lift, "Plat_P_1");
            AudioSource hum = lift.GetComponent<AudioSource>();
            Assert.IsNotNull(hum, "Platform hum AudioSource");

            Assert.AreEqual(ChamberEngine.DecorLoopPriority, hum.priority, "Platform hum priority");

            GameSettings.SetEffectsVolume(1f);
            yield return null;
            Assert.AreEqual(0.22f * AudioBus.Effective(AudioBusId.Sfx), hum.volume, 1e-4f,
                "Platform hum tracks EffectsVolume=1");

            GameSettings.SetEffectsVolume(0f);
            yield return null;
            Assert.AreEqual(0f, hum.volume, 1e-5f, "Platform hum mutes when EffectsVolume=0");

            GameSettings.SetEffectsVolume(0.5f);
            yield return null;
            Assert.AreEqual(0.22f * AudioBus.Effective(AudioBusId.Sfx), hum.volume, 1e-4f,
                "Platform hum tracks EffectsVolume=0.5");
        }
    }
}
