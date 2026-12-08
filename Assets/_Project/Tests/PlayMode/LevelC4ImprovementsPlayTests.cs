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
            Assert.AreEqual(4, dusts.Length, "502, 304, LOBBY and the yard goal's dust shafts");
            Assert.IsTrue(dusts.Any(d => d.gameObject.name == "SunDust_YardGoal"), "yard goal dust shaft (review 2026-12-08)");
            var dust502 = dusts.First(d => d.gameObject.name == "SunDust_502");
            Assert.Greater(dust502.CurrentVisible, 0.9f, "502 skylight dust is visible at start");

            var wash = Object.FindObjectsByType<SchoolLightWash>(FindObjectsSortMode.None).First(w => w.gameObject.name == "LobbyLightWash");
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

            // 4. Extra Rotate hint fires on entering Room_LT + Lecture Cube optical cues (decoy X+ vs halfway Z- vs aligned X+)
            Motor.Teleport(new Vector3(25.75f, 0.1f, 0f), Quaternion.identity);
            yield return WaitUntil(() => Motor.IsGrounded && RoomName == "Room_LT", 3f);
            yield return WaitSeconds(0.25f);
            Assert.IsNotEmpty(Hud.TutorialText, "Rotate hint fires on entering Room_LT");

            var cubeCue = Object.FindAnyObjectByType<SchoolLectureCubeCue>();
            Assert.IsNotNull(cubeCue, "SchoolLectureCubeCue attached");
            var rot = Object.FindAnyObjectByType<NullSpace.Rooms.RoomRotationController>();
            Assert.IsNotNull(rot);
            Assert.IsTrue(rot.RotateNow(+1), "turn X+ into decoy Pose 17");
            yield return WaitUntil(() => rot.Mode == NullSpace.Rooms.RotateMode.Idle, 5f);
            Assert.AreEqual(LectureCubeAlignment.TopMisaligned, cubeCue.CurrentAlignment);
            Assert.IsTrue(rot.RotateNow(-1), "turn X- back to Pose 20");
            yield return WaitUntil(() => rot.Mode == NullSpace.Rooms.RotateMode.Idle, 5f);
            Assert.IsTrue(rot.TryEnterPreview());
            rot.CycleAxis();
            rot.SelectDirection(-1);
            Assert.IsTrue(rot.Confirm(), "turn Z- into Pose 11");
            yield return WaitUntil(() => rot.Mode == NullSpace.Rooms.RotateMode.Idle, 5f);
            Assert.AreEqual(LectureCubeAlignment.EastAligned, cubeCue.CurrentAlignment);
            Assert.IsTrue(rot.RotateNow(+1), "turn X+ into Pose 0 aligned");
            yield return WaitUntil(() => rot.Mode == NullSpace.Rooms.RotateMode.Idle, 5f);
            Assert.AreEqual(LectureCubeAlignment.Aligned, cubeCue.CurrentAlignment);

            // 5. Memory tracker registers prop interaction
            var tracker = Object.FindAnyObjectByType<SchoolMemoryTracker>();
            Assert.IsNotNull(tracker);
            var rec = SchoolProp.Find<SchoolTapeRecorder>("Room_504");
            Assert.IsNotNull(rec);
            rec.Interact();
            yield return WaitSeconds(0.35f);
            Assert.GreaterOrEqual(tracker.FoundCount, 1, "tape interaction counted as memory");

            // 6. Post-game return points to cp_l in Room_LOBBY
            Assert.AreEqual("cp_l", PostGameReturn.CheckpointFor("Level_C4_School"));

            // 7. Campus 5 Stars + 101 beam sweep + snapshot persistence + Lobby Bell FBX & hammer pivot
            var stars = Object.FindAnyObjectByType<SchoolCampusStarsDirector>();
            Assert.IsNotNull(stars, "SchoolCampusStarsDirector attached");
            var star101 = Object.FindObjectsByType<SchoolCampusStarInteractable>(FindObjectsSortMode.None)
                .FirstOrDefault(s => s.StarId == "star_101");
            Assert.IsNotNull(star101, "101 desk prism star puzzle created");
            float beamBefore = star101.LastBeamLength;
            star101.Interact();
            Assert.IsFalse(star101.IsSolved);
            star101.Interact();
            Assert.IsTrue(star101.IsSolved);
            Assert.Greater(star101.LastBeamLength, 6.0f, "aligned 101 beam reaches Shelf_101 across Room_101");
            Assert.Greater(Mathf.Abs(star101.LastBeamLength - beamBefore), 0.1f, "rotating prism sweeps beam across room");
            Assert.AreEqual(1, stars.EarnedCount);
            foreach (SchoolCampusStarRules.StarSpec spec in SchoolCampusStarRules.Specs)
                stars.EarnStar(spec.Id);
            Assert.IsTrue(stars.AllEarned, "all 5 campus stars earnable");

            // Snapshot persistence round-trip for stars & bell
            var snap = new WorldSnapshot { levelId = "Level_C4_School" };
            snap.RecordSchoolExtras(stars.CaptureEarned(), bellRung: true);
            stars.ApplySaved(null);
            Assert.AreEqual(0, stars.EarnedCount);
            stars.ApplySaved(WorldSnapshot.FromJson(snap.ToJson()).schoolStars);
            Assert.AreEqual(SchoolCampusStarRules.TotalStars, stars.EarnedCount);

            var bell = SchoolProp.Find<SchoolDismissalBell>("Room_LOBBY");
            Assert.IsNotNull(bell, "Lobby dismissal bell attached");
            Assert.IsNotNull(bell.transform.Find("BellHammerPivot"), "Blender FBX bell hammer pivot built by SchoolProps");
            Assert.IsFalse(bell.IsPowered, "bell starts unpowered before beam reaches LOBBY");
            bell.Interact();
            Assert.IsFalse(bell.HasRung, "bell refuses ring before power");

            // 8. Shaft Hub guidance fires on visiting Room_SHAFT
            var hub = Object.FindAnyObjectByType<SchoolShaftHubDirector>();
            Assert.IsNotNull(hub, "SchoolShaftHubDirector attached");
            Motor.Teleport(new Vector3(-6.5f, 12.0f, 2.0f), Quaternion.identity);
            yield return WaitUntil(() => RoomName == "Room_SHAFT", 3f);
            yield return WaitSeconds(0.25f);
            Assert.IsTrue(hub.ShaftHintShown, "Shaft parallel-branch guidance fires on visiting Room_SHAFT");
        }
    }
}
