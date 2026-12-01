using System.Collections;
using System.Linq;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Props;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// End-to-end PlayMode verification of the Chapter 4 upgrades (C5 quality bar):
    /// localized zone/room names in HUD &amp; Scanner, vertical section map, SchoolMusicDirector, reverb zones,
    /// URP Volume, SunDust, LightWash, BridgeCue, MemoryTracker, and extra Rotate/Connect hints.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC4ImprovementsPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C4_School";

        [UnityTest]
        public IEnumerator SchoolSystems_AudioVisualUiAndCues_AreActiveAndResponsive()
        {
            yield return LoadAndSettle();

            // 1. Audio mood + SchoolMusicDirector + reverb zones
            Assert.IsNotNull(SchoolMusicDirector.Active, "SchoolMusicDirector attached");
            Assert.AreEqual("Level_C4_School", AmbientDirector.Instance.CurrentMoodLevelId);
            var shaft = GameObject.Find("Room_SHAFT");
            Assert.IsNotNull(shaft);
            Assert.IsNotNull(shaft.GetComponent<AudioReverbZone>(), "SHAFT has reverb zone");
            var lobby = GameObject.Find("Room_LOBBY");
            Assert.IsNotNull(lobby);
            Assert.IsNotNull(lobby.GetComponent<AudioReverbZone>(), "LOBBY has reverb zone");

            // 2. URP Volume + SunDust + LightWash
            var volGo = GameObject.Find("SchoolVolume");
            Assert.IsNotNull(volGo, "SchoolVolume created");
            var vol = volGo.GetComponent("Volume");
            Assert.IsNotNull(vol, "SchoolVolume has URP Volume component");

            var dusts = Object.FindObjectsByType<SchoolSunDust>(FindObjectsSortMode.None);
            Assert.AreEqual(3, dusts.Length, "502, 304, and LOBBY dust shafts");
            var dust502 = dusts.First(d => d.gameObject.name == "SunDust_502");
            Assert.Greater(dust502.CurrentVisible, 0.9f, "502 skylight dust is visible at start");

            var wash = Object.FindAnyObjectByType<SchoolLightWash>();
            Assert.IsNotNull(wash, "Lobby LightWash present");
            Assert.AreEqual(0f, wash.Wash, 0.01f, "Lobby wash starts off before light arrives");

            // 3. Localized zone & room names + Scanner section map
            var scanner = Object.FindAnyObjectByType<ScannerView>();
            Assert.IsNotNull(scanner);
            StringAssert.Contains(UiText.Get("zone.Level_C4_School.A"), scanner.LocationText());
            scanner.Open = true;
            scanner.Page = ScannerPage.Map;
            yield return WaitSeconds(0.25f);
            Assert.IsTrue(scanner.ShowingMap);
            StringAssert.Contains("section rooms=", scanner.MapText);

            // 4. Extra Rotate hint fires on entering Room_LT
            Motor.Teleport(new Vector3(25.75f, 0.1f, 0f), Quaternion.identity);
            yield return WaitUntil(() => Motor.IsGrounded && RoomName == "Room_LT", 3f);
            yield return WaitSeconds(0.25f);
            Assert.IsNotEmpty(Hud.TutorialText, "Rotate hint fires on entering Room_LT");

            // 5. Memory tracker registers prop interaction
            var tracker = Object.FindAnyObjectByType<SchoolMemoryTracker>();
            Assert.IsNotNull(tracker);
            var rec = SchoolProp.Find<SchoolTapeRecorder>("Room_504");
            Assert.IsNotNull(rec);
            rec.Interact();
            yield return WaitSeconds(0.35f);
            Assert.GreaterOrEqual(tracker.FoundCount, 1, "tape interaction counted as memory");
        }
    }
}
