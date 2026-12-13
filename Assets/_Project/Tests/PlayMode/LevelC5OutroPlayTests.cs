using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 5's own endings (expert review B1) and its HUD copy (I2, I3, I5, I8) on <c>Level_C5_Monument</c>. The
    /// endings are reached by teleporting onto the goals: how they are earned is the robots' job.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC5OutroPlayTests : LevelRobotFixture
    {
        protected override string SceneName => LevelC5MonumentAutoplay.Id;

        static readonly Vector3 DayGoal = new Vector3(0f, 8f, 126f), NightGoal = new Vector3(0f, 7.3f, 99.5f);

        UiLanguage m_Language;
        RotationComfort m_Comfort;

        public override void Setup()
        {
            base.Setup();
            m_Language = UiText.Language;
            m_Comfort = ComfortSettings.Rotation;
            UiText.Language = UiLanguage.English;
            ComfortSettings.Rotation = RotationComfort.Smooth;
        }

        public override void TearDown()
        {
            UiText.Language = m_Language;
            ComfortSettings.Rotation = m_Comfort;
            base.TearDown();
        }

        static ChapterOutroDirector Outro => Puzzle.Outro;

        /// <summary>The camera's final pose each frame: after the outro (200) and the room culling (1000). A coroutine
        /// resumes between Update and LateUpdate, and WaitForEndOfFrame never resumes in batch mode.</summary>
        [DefaultExecutionOrder(2000)]
        sealed class FinalPose : MonoBehaviour
        {
            public Camera Camera;
            public Vector3 Position;
            public Quaternion Rotation;
            public float FieldOfView, Seconds;

            void LateUpdate()
            {
                Position = Camera.transform.position;
                Rotation = Camera.transform.rotation;
                FieldOfView = Camera.fieldOfView;
                Seconds = Outro != null ? Outro.Seconds : 0f;
            }
        }

        static FinalPose Eye
        {
            get
            {
                var probe = Object.FindAnyObjectByType<FinalPose>();
                if (probe != null) return probe;
                probe = new GameObject("FinalPose").AddComponent<FinalPose>();
                probe.Camera = Camera.ViewCamera;
                return probe;
            }
        }

        IEnumerator Finish(bool night)
        {
            yield return LoadAndSettle();
            if (night) NightDirector.Active.SetTimeForTest(TimeOfDay.Night);
            Motor.Teleport(night ? NightGoal : DayGoal, Quaternion.identity);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Completing, 3f);
            Assert.AreEqual(PuzzleState.Completing, Puzzle.State);
            Assert.AreEqual(night, Puzzle.NightEnding);
        }

        [UnityTest, AllowStuck("teleported to the day goal")]
        [Exhaustive] // Loads both full chapters and plays the day ending.
        public IEnumerator ContinueFromDay_UsesTheInnAssetAndBindsItsSystems()
        {
            yield return Finish(false);
            yield return WaitUntil(() => Menu.ChapterCompleteVisible, 12f);
            var menu = Menu;
            Assert.IsTrue(menu.ChapterCompleteVisible);
            Assert.IsNotNull(menu.SnowInnLayout);
            string json = menu.SnowInnLayout.text;
            var priority = Application.backgroundLoadingPriority;
            menu.ChooseChapterContinue();
            menu.ChooseChapterContinue();
            yield return WaitUntil(() => ActiveScene == "Level_C6_SnowInn" && Puzzle != null, 15f);
            Assert.AreEqual("Level_C6_SnowInn", ActiveScene);
            yield return null;
            Assert.AreEqual(priority, Application.backgroundLoadingPriority);
            var owner = Graph;
            Assert.IsTrue(json == owner.LevelJson.text, "the chapter menu must carry the same JSON as the inn");
            var expected = RoomGraph.FromLayout(LevelLayout.FromJson(json));
            CollectionAssert.AreEquivalent(expected.Sockets.Select(s => s.SocketId), owner.Graph.Sockets.Select(s => s.SocketId));
            foreach (var socket in expected.Sockets)
                Assert.AreEqual(expected.PartnerOf(socket.SocketId), owner.Graph.PartnerOf(socket.SocketId), socket.SocketId);
            Assert.AreSame(owner, SteamSystem.Find().Graph);
            Assert.IsNotNull(SteamSystem.Find().Presenter);
            Assert.IsNotNull(NullSpace.Audio.SnowInnMusicDirector.Active);
            var blocks = SteamSystem.Find().Blocks.ToArray();
            Assert.IsNotEmpty(blocks);
            Assert.IsTrue(blocks.All(b => b.IsSolid));
            // Force an early melt before the staggered creation gets to the last block.
            var early = blocks.Last();
            early.SetProgress(.4f);
            Assert.IsNotNull(early.transform.Find("Drips"));
            early.Refreeze();
            yield return WaitUntil(() => blocks.All(b => b.transform.Find("Drips") != null), 3f);
            Texture2D atlas = null;
            foreach (var block in blocks)
            {
                Assert.IsTrue(block.IsSolid);
                Assert.AreEqual(1, block.GetComponentsInChildren<ParticleSystem>(true).Count(p => p.name == "Drips"));
                Assert.IsTrue(block.GetComponentsInChildren<LineRenderer>(true).Any());
                var material = block.transform.Find("Vapour").GetComponent<ParticleSystemRenderer>().sharedMaterial;
                var texture = material.GetTexture("_BaseMap") as Texture2D;
                Assert.IsNotNull(texture);
                if (atlas == null) atlas = texture;
                Assert.AreSame(atlas, texture);
            }
            Assert.IsTrue(atlas.GetPixels32().SequenceEqual(SteamLook.AtlasPixels()), "baked puffs must match the runtime generator");
        }

        IEnumerator PlaysItsShot(bool night, StagedOutroShot shot)
        {
            yield return Finish(night);
            if (night)
            {
                // the N5 night finale (BoulleeNightFinale) holds the night ending first; the staged shot starts after it
                Assert.IsTrue(Puzzle.FinaleWatch, "the night finale show holds the ending");
                yield return WaitUntil(() => !Puzzle.FinaleWatch, BoulleeNightFinale.Seconds + 1f);
                Assert.IsFalse(Puzzle.FinaleWatch, "the night finale show released the ending");
                Assert.IsTrue(BoulleeNightFinale.Active != null && BoulleeNightFinale.Active.HasPlayed);
            }
            Assert.AreSame(shot, Outro.Shot);
            var culling = Object.FindAnyObjectByType<RoomVisibility>();
            RoomShell RoomOf(StagedOutroShot s) => Graph.Rooms.First(r => r.RoomId == s.RoomId);
            FinalPose eye = Eye;
            yield return null;
            yield return null;
            Vector3 start = eye.Position;
            float darkest = 0f;
            while (Puzzle.State == PuzzleState.Completing)
            {
                yield return null;
                darkest = Mathf.Max(darkest, Puzzle.FadeAlpha);
                if (eye.Seconds < StagedOutroShot.CutSeconds)
                    Assert.Less(Vector3.Distance(start, eye.Position), 0.3f, "the player's own view until the cut");
                else Assert.IsTrue(RoomOf(shot.ShotAt(eye.Seconds)).Contains(eye.Position),
                    $"stays inside {shot.ShotAt(eye.Seconds).RoomId} at {eye.Seconds:F2} s, at {eye.Position}");
                Assert.IsTrue(culling.Enabled, "room culling stays on: no bare shells");
            }
            Assert.Greater(darkest, 0.9f, "the cut is hidden by black");
            Assert.AreEqual(PuzzleState.Complete, Puzzle.State);
            Assert.AreEqual(0f, Puzzle.FadeAlpha, 1e-3f, "the picture is up under the band");
            Assert.AreEqual(ChapterOutroDirector.MoveSeconds, Outro.Seconds, 0.1f);
            yield return WaitUntil(() => Menu.ChapterCompleteVisible, 2f);
            Assert.IsTrue(Menu.ChapterCompleteVisible);
            Assert.AreEqual(1f, Outro.Letterbox, 1e-3f);
            Assert.That(culling.VisibleIds, Does.Contain(shot.RoomId));
            Assert.Less(culling.VisibleIds.Count, Graph.Rooms.Count());
            if (shot.Coda != null)
            {
                // under the band, the main shot plays out; then black, and the coda in its own room
                float darkAgain = 0f;
                while (Outro.Seconds < shot.CodaCutAt + 0.2f)
                {
                    yield return null;
                    darkAgain = Mathf.Max(darkAgain, Puzzle.FadeAlpha);
                    Assert.IsTrue(Menu.ChapterCompleteVisible, "the band stays up through the coda");
                }
                Assert.Greater(darkAgain, 0.9f, "the cut to the coda is hidden by black");
                yield return null;
                Assert.IsTrue(RoomOf(shot.Coda).Contains(eye.Position), $"the coda is in {shot.Coda.RoomId} ({eye.Position})");
                Assert.That(culling.VisibleIds, Does.Contain(shot.Coda.RoomId));
            }
            // the framing is then held still
            yield return WaitUntil(() => Outro.Seconds > shot.EndSeconds + 0.1f, 12f);
            yield return null;
            Pose held = new Pose(eye.Position, eye.Rotation);
            Assert.Less(Vector3.Distance(shot.Last.EyeTo, held.position), 1e-2f);
            Assert.AreEqual(shot.Last.FieldOfView, eye.FieldOfView, 1e-2f);
            yield return WaitSeconds(0.5f);
            Assert.Less(Vector3.Distance(held.position, eye.Position), 1e-3f);
            Assert.Less(Quaternion.Angle(held.rotation, eye.Rotation), 0.05f);
        }

        [UnityTest, AllowStuck("teleported to the goal")]
        [Exhaustive] // 23 s (2026-12-03)
        public IEnumerator DayEnding_HoldsUnderTheDome_AndResetReturnsTheCamera()
        {
            yield return PlaysItsShot(false, StagedOutroShot.MonumentDay);
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing, 6f);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            Assert.IsFalse(Outro.IsPlaying);
            Assert.AreEqual(0f, Outro.FadeAlpha);
            yield return WaitSeconds(0.5f);
            Assert.Less(Vector3.Distance(Eye.Position, Motor.transform.position), 1.5f, "back on the player");
            Assert.AreEqual(Camera.FieldOfView, Eye.FieldOfView, 0.1f);
            Assert.AreEqual("Room_S1", RoomName);
        }

        [UnityTest, AllowStuck("teleported to the goal")]
        [Exhaustive] // 25 s (2026-12-03)
        public IEnumerator NightEnding_N5ThenTheHallCoda()
        {
            yield return PlaysItsShot(true, StagedOutroShot.MonumentNight);
        }

        /// <summary>
        /// c5-p0 P1-1: in the N5 shot the star disc and the sarcophagus are in frame and above the chapter 5 lower-third
        /// result bar (viewport y &gt; 0.3), the lit wall behind them; the camera keeps clear of the colliders.
        /// P1-2: the full night cadence starts once, when the finale's light reaches the sarcophagus; the fifth star's
        /// motif is the short one; a pause during the show does not start it twice; Reset and a second ending start it
        /// once more (one per show).
        /// </summary>
        [UnityTest, AllowStuck("teleported to the goal")]
        [Exhaustive] // 26 s (2026-12-03)
        public IEnumerator NightEnding_N5Frame_AboveTheBand_CadenceOncePerShow()
        {
            yield return Finish(true);
            var music = Object.FindAnyObjectByType<NullSpace.Audio.MonumentMusicDirector>();
            var finale = BoulleeNightFinale.Active;
            Assert.IsNotNull(finale);
            int cadences = music != null ? music.NightCadenceCount : 0;
            yield return WaitSeconds(0.5f);
            GamePause.Pause();   // the show runs on unscaled time; a pause must not re-cue the cadence
            yield return WaitSeconds(0.4f);
            GamePause.Resume();
            yield return WaitUntil(() => !Puzzle.FinaleWatch, BoulleeNightFinale.Seconds + 2f);
            Assert.AreEqual(1, finale.CadenceCues, "the cue once per show");
            if (music != null)
            {
                Assert.AreEqual(cadences + 1, music.NightCadenceCount, "the full cadence once");
                Assert.AreEqual("NightCadence", music.LastMotif);
            }
            StagedOutroShot shot = StagedOutroShot.MonumentNight;
            yield return WaitUntil(() => Outro.Seconds > StagedOutroShot.CutSeconds + shot.Glide - 0.2f, 12f);
            Camera cam = Outro.OutroCamera;
            Vector3 disc = cam.WorldToViewportPoint(NightGoal + Vector3.up * 0.1f);
            Vector3 coffin = cam.WorldToViewportPoint(new Vector3(-2f, 6.5f, 104.5f));
            foreach ((string what, Vector3 vp) in new[] { ("disc", disc), ("sarcophagus", coffin) })
            {
                Assert.Greater(vp.z, 0f, what);
                Assert.That(vp.x, Is.InRange(0.08f, 0.92f), $"{what} in frame ({vp})");
                Assert.That(vp.y, Is.InRange(0.3f, 0.92f), $"{what} above the result bar ({vp})");
            }
            // the ringed floor on the base under the disc (N5_Base top, world y 0, 14 x 16 round (0, 100)): every corner
            // in frame sits above the lower-third bar (top at about 0.15 of the height)
            foreach (Vector3 corner in new[] { new Vector3(-7f, 0f, 92f), new Vector3(7f, 0f, 92f), new Vector3(-7f, 0f, 108f), new Vector3(7f, 0f, 108f) })
            {
                Vector3 vp = cam.WorldToViewportPoint(corner);
                Assert.Greater(vp.z, 0f, $"ring floor corner {corner}");
                Assert.That(vp.x, Is.InRange(0f, 1f), $"ring floor corner {corner} in frame ({vp})");
                Assert.That(vp.y, Is.InRange(0.18f, 1f), $"ring floor corner {corner} above the result bar ({vp})");
            }
            Assert.IsTrue(Menu.ChapterCompleteVisible);

            // Reset, end again: one more cadence, not two
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing, 6f);
            Assert.IsFalse(Outro.IsPlaying);
            NightDirector.Active.SetTimeForTest(TimeOfDay.Night);
            Motor.Teleport(NightGoal, Quaternion.identity);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Completing, 3f);
            yield return WaitUntil(() => !Puzzle.FinaleWatch, BoulleeNightFinale.Seconds + 2f);
            if (music != null) Assert.AreEqual(cadences + 2, music.NightCadenceCount, "one per show");
        }

        /// <summary>A save that never saw the dome reveal still ends on the closed, lit dome, not the open sky.</summary>
        [UnityTest, AllowStuck("teleported to the goal")]
        [Exhaustive] // 26 s under load (2026-12-03)
        public IEnumerator DayEnding_DomeRevealNotPlayed_ShowsTheClosedDome()
        {
            yield return LoadAndSettle();
            var reveal = Object.FindAnyObjectByType<BoulleeDomeReveal>();
            Assert.IsNotNull(reveal, "Level_C5_Monument's hall has its dome reveal");
            reveal.Replay(); // folded, as before the player first enters the hall
            yield return null;
            Assert.AreNotEqual(BoulleeDomeReveal.Phase.Done, reveal.State);
            Motor.Teleport(DayGoal, Quaternion.identity);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Completing, 3f);
            Assert.AreSame(StagedOutroShot.MonumentDay, Outro.Shot);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State);
            yield return WaitUntil(() => Outro.Seconds > 2f, 4f);
            Assert.IsFalse(reveal.SkyShown, "no open sky in the ending");
        }

        [UnityTest, AllowStuck("teleported to the goal")]
        [Exhaustive] // 23 s under load (2026-12-03)
        public IEnumerator ReducedMotion_KeepsThePlainFade()
        {
            ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            yield return Finish(false);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Complete, 5f);
            Assert.IsFalse(Outro.IsPlaying);
            Assert.AreEqual(1f, Puzzle.FadeAlpha, 1e-3f);
        }

        /// <summary>Both camera paths keep half a metre clear of every collider.</summary>
        [UnityTest]
        [Exhaustive] // 21 s under load (2026-12-03)
        public IEnumerator ShotPaths_AreClearOfGeometry()
        {
            yield return LoadAndSettle();
            foreach (StagedOutroShot shot in new[] { StagedOutroShot.MonumentDay, StagedOutroShot.MonumentNight })
                for (float t = StagedOutroShot.CutSeconds; t <= shot.EndSeconds; t += 0.25f)
                {
                    Collider[] hits = Physics.OverlapSphere(shot.PoseAt(t).position, 0.5f, ~0, QueryTriggerInteraction.Ignore);
                    Assert.IsEmpty(hits.Select(h => h.name), $"{shot.Name} at {t:F2} s");
                }
        }

        // ------------------------------------------------------------------------------------ HUD copy

        [UnityTest]
        [Exhaustive] // 26 s under load (2026-12-03)
        public IEnumerator FigureHint_WaitsForTheCards()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(SceneName);
            bool sawCard = false;
            for (float end = RobotTime + 20f; RobotTime < end;)
            {
                yield return null;
                var chapter = Object.FindAnyObjectByType<ChapterView>();
                var card = Object.FindAnyObjectByType<LevelCardView>();
                bool showing = (chapter != null && chapter.IsShowing) || (card != null && card.IsShowing);
                sawCard |= showing;
                if (showing) Assert.AreEqual(0, Hud.HintShowCount("hint.figure"), "no hint over a card");
                else if (sawCard) break;
            }
            Assert.IsTrue(sawCard);
            Motor.Teleport(new Vector3(-4f, -6f, -88f), Quaternion.identity);
            yield return AimAt(new Vector3(0f, -4.9f, -69.9f));
            yield return WaitUntil(() => Hud.HintShowCount("hint.figure") == 1, 3f);
            Assert.AreEqual(1, Hud.HintShowCount("hint.figure"), "it comes once the cards are gone");
        }

        [UnityTest, AllowStuck("teleported into the pavilions")]
        [Exhaustive] // 23 s under load (2026-12-03)
        public IEnumerator Pavilions_ScaleHintEndsOutside_LinkSaysSizesDiffer()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(56f, 0f, 0f), Quaternion.identity);
            yield return WaitUntil(() => Hud.TutorialText == UiText.Get("hint.scale", "X"), 3f);
            Assert.AreEqual(UiText.Get("hint.scale", "X"), Hud.TutorialText);
            Assert.AreEqual(0, Hud.HintShowCount("hint.connect"), "no red door in E2");
            Motor.Teleport(new Vector3(28f, 0f, 0f), Quaternion.identity);
            yield return WaitUntil(() => Hud.TutorialText.Length == 0, 1f);
            Assert.AreEqual("", Hud.TutorialText, "E1 cannot be scaled");

            // The CONNECT hint comes from the level's RedDoorSpotted hint (red door seen through a window), not from
            // a scalable-room rule of the HUD's own.
            Motor.Teleport(new Vector3(56f, 0f, 24f), Quaternion.identity);
            yield return WaitSeconds(0.3f);
            yield return AimAt(Graph.FrameOf("Socket_E3_R").Center);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(0, Hud.HintShowCount("hint.connect"), "a red door of the room you stand in is not 'spotted'");

            Graph.Graph.Discover("Socket_E4_R");
            yield return ConnectByInput("Socket_E3_R", "Socket_E4_R");
            Assert.IsTrue(G.IsSizeLocked("Socket_E3_R"));
            StringAssert.Contains("THE TWO DOORS ARE DIFFERENT SIZES", Hud.ToastText);
            UiText.Language = UiLanguage.Chinese;
            StringAssert.Contains("两边门不一样大", Hud.ToastText);
        }

        [UnityTest]
        [Exhaustive] // 22 s under load (2026-12-03)
        public IEnumerator StarToast_NamesTheZoneAndTheOnesStillDark()
        {
            yield return LoadAndSettle();
            NightDirector.Active.LightStarForTest("Star_W");
            Assert.AreEqual("Night star 1 / 5: WEST LIBRARY · Still dark: SOUTH COURT — SUNDIAL, CENTRAL DOME HALL, EAST SCALE PAVILIONS, LOWER CRYPT", Hud.ToastText);
            foreach (string id in new[] { "Star_S", "Star_H", "Star_E", "Star_D" }) NightDirector.Active.LightStarForTest(id);
            Assert.AreEqual("Night star 5 / 5: LOWER CRYPT · All lit", Hud.ToastText);
        }
    }
}
