using System.Collections;
using System.Linq;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class AmbientPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_06_Outside";
        static MovableBody Box => GameObject.Find("Objects/Box_01").GetComponent<MovableBody>();
        static EndingDirector Ending => Object.FindAnyObjectByType<EndingDirector>();
        static Vector3 Z(float x, float y, float z) => new Vector3(-40f + x, y, z);
        const string Z02 = "Socket_Z_02", Z03 = "Socket_Z_03", Z04 = "Socket_Z_04", V01 = "Socket_V_01", O01 = "Socket_O_01";

        public override void Setup()
        {
            base.Setup();
            AudioBus.ResetDucks();
        }

        public override void TearDown()
        {
            try { base.TearDown(); }
            finally
            {
                GameSettings.ResetToDefaults(includeComfort: false);
                AudioBus.ResetDucks();
                // A stopped persistent director must not determine the next test's initial state.
                foreach (AmbientDirector director in Object.FindObjectsByType<AmbientDirector>(FindObjectsSortMode.None))
                    Object.DestroyImmediate(director.gameObject);
            }
        }

        static AudioSource[] AssertLayers(AmbientDirector director)
        {
            Assert.IsNotNull(director);
            Assert.AreEqual(1, Object.FindObjectsByType<AmbientDirector>(FindObjectsSortMode.None).Length,
                "one director across scene loads and resets");
            AudioSource[] sources = director.GetComponentsInChildren<AudioSource>();
            Assert.AreEqual(2, sources.Length, "one drone and one wind bed");
            CollectionAssert.AreEquivalent(new[] { "AmbientDrone", "AmbientWind" },
                sources.Select(s => s.clip != null ? s.clip.name : "missing").ToArray());
            foreach (AudioSource source in sources)
            {
                Assert.IsTrue(source.enabled && source.gameObject.activeInHierarchy);
                Assert.IsTrue(source.loop);
                Assert.GreaterOrEqual(source.clip.length, 8f);
                Assert.Greater(source.volume, 0f, "configured audible level, independent of the audio device");
            }
            // Native isPlaying may stay false with -noaudio/no device. The public flag currently depends on it.
            // Check its truthful state plus the actual configured layers; do not require a physical device.
            bool nativePlaying = sources.All(s => s.isPlaying);
            Assert.AreEqual(nativePlaying, director.IsPlaying);
            Assert.AreEqual(nativePlaying, director.MusicLayerActive, "music is enabled at level/menu start");
            if (!nativePlaying)
                TestContext.WriteLine("Native audio inactive: verified configured layers; MusicLayerActive has no device-independent intent flag.");
            return sources;
        }

        [UnityTest]
        public IEnumerator LevelStart_ConfiguresMusicAndAmbientLayers_AndPublishesActiveState()
        {
            yield return LoadAndSettle();
            AssertLayers(Object.FindAnyObjectByType<AmbientDirector>());
            Assert.AreEqual(0.6f, AudioBus.Effective(AudioBusId.Music), 1e-5f);
            Assert.AreEqual(0.6f, AudioBus.Effective(AudioBusId.Ambient), 1e-5f);
        }

        [UnityTest]
        public IEnumerator ResetAndResume_DoNotStackDirectorsOrLayerSources()
        {
            yield return LoadAndSettle();
            AmbientDirector director = Object.FindAnyObjectByType<AmbientDirector>();
            AudioSource[] original = AssertLayers(director);
            for (int i = 0; i < 2; i++)
            {
                yield return ResetByKey();
                director.Resume();
                director.Resume();
                Assert.AreSame(director, Object.FindAnyObjectByType<AmbientDirector>());
                CollectionAssert.AreEquivalent(original, AssertLayers(director));
            }
        }

        [UnityTest]
        public IEnumerator MainMenu_HasAmbientLayers_AndClearsPreviousSceneDucks()
        {
            yield return LoadAndSettle();
            AmbientDirector director = Object.FindAnyObjectByType<AmbientDirector>();
            Assert.IsNotNull(director);
            director.StopMusicLayer(0.1f);
            yield return WaitSeconds(0.2f);
            Assert.IsFalse(director.MusicLayerActive);
            AudioBus.SetDuck(AudioBusId.Music, 0f);
            AudioBus.SetDuck(AudioBusId.Ambient, 0f);
            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return WaitSeconds(0.2f);
            AssertLayers(Object.FindAnyObjectByType<AmbientDirector>());
            Assert.AreEqual(0.6f, AudioBus.Effective(AudioBusId.Music), 1e-5f);
            Assert.AreEqual(0.6f, AudioBus.Effective(AudioBusId.Ambient), 1e-5f);
        }

        [UnityTest]
        public IEnumerator Level06_RealRobotEnding_DucksBedsWithinTwoAndAHalfSeconds_KeepsEndingWind()
        {
            yield return EndingAudio(reduced: false);
        }

        [UnityTest]
        public IEnumerator Level06_ReducedMotionEnding_AlsoDucksBedsAndKeepsWind()
        {
            yield return EndingAudio(reduced: true);
        }

        IEnumerator EndingAudio(bool reduced)
        {
            yield return RouteToOutside();
            EndingDirector ending = Ending;
            ending.LoadMainMenuWhenDone = false;
            ComfortSettings.Rotation = reduced ? RotationComfort.ReducedMotion : RotationComfort.Fast;
            AmbientDirector ambient = Object.FindAnyObjectByType<AmbientDirector>();
            AssertLayers(ambient);
            float detaching = -1f;
            void Changed(EndingState state)
            {
                if (state == EndingState.Detaching) detaching = RobotClock.Now;
            }
            ending.StateChanged += Changed;
            try
            {
                yield return WalkOntoGoal(Level06Autoplay.YardRoute);
                Assert.AreEqual(PuzzleState.Ending, Puzzle.State);
                Assert.GreaterOrEqual(detaching, 0f, "observed the real Detaching transition");
                Assert.AreEqual(reduced, ending.UsedReducedMotionPath);
                float deadline = detaching + 2.5f;
                while (RobotClock.Now < deadline &&
                    (AudioBus.Effective(AudioBusId.Music) > 0.001f ||
                     AudioBus.Effective(AudioBusId.Ambient) > 0.001f || ending.WindVolume <= 0f))
                    yield return null;
                Assert.LessOrEqual(RobotClock.Now - detaching, 2.5f + Time.maximumDeltaTime,
                    "deadline measured in game-frame time, allowing the final sampled frame");
                Assert.AreEqual(0f, AudioBus.Effective(AudioBusId.Music), 0.001f);
                Assert.AreEqual(0f, AudioBus.Effective(AudioBusId.Ambient), 0.001f);
                Assert.IsFalse(ambient.MusicLayerActive);
                Assert.Greater(ending.WindVolume, 0f);
                AudioSource wind = ending.GetComponents<AudioSource>().Single(s => s.clip != null && s.clip.name == "EndingWind");
                Assert.Greater(wind.volume, 0f, "actual ending wind source survives bus ducks");
                // The independent ending wind follows the ambience slider even while the bus is ducked.
                Assert.AreEqual(ending.WindVolume * GameSettings.MasterVolume * GameSettings.AmbientVolume,
                    wind.volume, 1e-5f);
                GameSettings.SetAmbientVolume(0f);
                yield return null;
                Assert.AreEqual(0f, wind.volume, 1e-6f);
                GameSettings.SetAmbientVolume(0.4f);
                GameSettings.SetMusicVolume(0f);
                yield return null;
                Assert.AreEqual(ending.WindVolume * GameSettings.MasterVolume * 0.4f, wind.volume, 1e-5f);
                GameSettings.SetAmbientLinked(true);
                GameSettings.SetMasterVolume(0f);
                yield return null;
                Assert.Greater(ending.WindVolume, 0f, "ending wind fade remains active while master is muted");
                Assert.AreEqual(0f, wind.volume, 1e-6f, "master mute also applies to the independent ending wind");
                GameSettings.SetMasterVolume(0.5f);
                GameSettings.SetMusicVolume(0.25f);
                yield return null;
                Assert.AreEqual(ending.WindVolume * 0.5f * 0.25f, wind.volume, 1e-5f,
                    "both settings apply even while Music/Ambient buses are ducked to zero");
            }
            finally { ending.StateChanged -= Changed; }
        }

        // Same real-input route as Level06PlayTests. Its route helpers are private, so keep the audio route here
        // without changing the existing fixture or bypassing the goal/ending with EndingDirector.Begin().
        /// <summary>
        /// 06's main route since the chapter 1 + 2 merge (2026-12-02, same as Level06PlayTests.MainRouteToOutside): H -> Z,
        /// CONNECT Z_03 -> V_01, ROTATE to 180, drop into V; the box (in V) goes through V_01 onto Z's tray, which powers
        /// O_01; CONNECT V_01 -> O_01 and walk out.
        /// </summary>
        IEnumerator RouteToOutside()
        {
            yield return LoadAndSettle();
            yield return WalkTo(new Vector3(2f, 0f, 0f), 0.3f);
            yield return Discover(V01);
            yield return WalkThrough(new Vector3(0f, 0f, 6f), 1, 12f);
            yield return WalkTo(Z(0f, 0f, -2f), 0.15f);
            yield return ConnectByInput(Z03, V01);
            yield return RotateByInput(+1);
            yield return RotateByInput(+1);
            yield return WalkThrough(Z(0f, 0f, 0f), Traversal.TraversalCount + 1, 12f);
            Assert.AreEqual("Room_V", RoomName);
            yield return WalkTo(new Vector3(10f, 0f, 1.5f), 0.3f);
            yield return Discover(O01);
            yield return ConnectByInput(V01, Z04);
            yield return WalkTo(new Vector3(10f, 0f, -2.6f), 0.08f);
            yield return WalkTo(new Vector3(8f, 0f, -2.6f), 0.08f);
            yield return PushBox(Vector3.forward, new Vector3(8f, 0.5f, 0f));
            yield return WalkTo(new Vector3(6.85f, 0f, Motor.FeetPosition.z), 0.08f);
            yield return WalkTo(new Vector3(6.85f, 0f, 0f), 0.08f);
            ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
            var input = Motor.GetComponent<NullSpace.Player.PlayerInputController>();
            input.enabled = false;
            try { yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, Box, V01, 15f, o => outcome = o); }
            finally { Motor.ClearInput(); input.enabled = true; }
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, "box through V_01");
            var plate = Graph.RoomOf(Z02).GetComponentsInChildren<PressurePlate>().Single();
            yield return WaitUntil(() => Box.IsGrounded && plate.IsPressed, 4f);
            yield return WaitSeconds(0.15f);
            Assert.IsTrue(plate.IsPressed, "box on Z's tray powers O_01");
            yield return WalkTo(new Vector3(10f, 0f, 0f), 0.15f);
            yield return ConnectByInput(V01, O01);
            yield return WalkThrough(new Vector3(14f, 0f, 0f), Traversal.TraversalCount + 1, 12f);
            yield return WaitUntil(() => !Traversal.IsTransitioning && Motor.IsGrounded, 3f);
            Assert.AreEqual("Room_O", RoomName);
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.right), 0.999f);
        }

        IEnumerator PushBox(Vector3 axis, Vector3 target)
        {
            Camera.SetPitch(0f);
            FaceToward(Motor.FeetPosition + axis);
            Press(m_Keyboard.wKey);
            try
            {
                float end = RobotClock.Now + 12f;
                while (Vector3.Dot(target - Box.transform.position, axis) > 0.065f && RobotClock.Now < end)
                {
                    Assert.IsTrue(Box.IsGrounded);
                    yield return null;
                }
            }
            finally { Release(m_Keyboard.wKey); }
            yield return WaitSeconds(0.4f);
            Assert.Less(Mathf.Abs(Vector3.Dot(target - Box.transform.position, axis)), 0.12f,
                $"push reached {target}; box={Box.transform.position}");
        }
    }
}
