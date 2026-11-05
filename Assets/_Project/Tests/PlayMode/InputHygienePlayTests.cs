using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// S6C stuck movement (Issues #24): hold S, go through every state in which input is not read, release S, come back,
    /// and the body must be at rest within 0.3 s. Played in Level_01_Entry (a 20 m corridor; the player is turned to
    /// face the south wall so S walks the long way, north).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class InputHygienePlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_01_Entry";

        const float RestWithin = 0.3f;

        static PlayerInputController Input => Motor.GetComponent<PlayerInputController>();

        IEnumerator LoadFacingSouth()
        {
            yield return LoadAndSettle();
            Camera.AddLookDegrees(new Vector2(180f, 0f));
            yield return null;
        }

        IEnumerator BackAway(float seconds)
        {
            Press(m_Keyboard.sKey);
            yield return WaitSeconds(seconds);
            Assert.Greater(Motor.HorizontalSpeed, 3f, "walking backwards before the transition");
        }

        /// <summary>From now on (no key held) the body must stop within <see cref="RestWithin"/> s and stay put.</summary>
        IEnumerator AssertComesToRest(string what)
        {
            float end = Time.time + RestWithin;
            while (Time.time < end && Motor.HorizontalSpeed > 0.01f) yield return null;
            Assert.Less(Motor.HorizontalSpeed, 0.01f, $"{what}: still moving {RestWithin} s after the key was released " +
                                                       $"(MoveInput {Motor.MoveInput}, blocked '{Input.BlockReason}')");
            Vector3 before = Motor.FeetPosition;
            yield return WaitSeconds(0.3f);
            Assert.Less(Vector3.Distance(before, Motor.FeetPosition), 0.01f, $"{what}: drifted after stopping");
            Assert.AreEqual(Vector2.zero, Motor.MoveInput, $"{what}: motor still has move input");
        }

        [UnityTest]
        public IEnumerator HoldS_PauseWithEsc_ReleaseWhilePaused_Resume_ComesToRest()
        {
            LogAssert.ignoreFailingMessages = true; // InputSystemProvider noise on Esc (CLAUDE.md pitfalls)
            yield return LoadFacingSouth();
            yield return BackAway(0.5f);

            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsTrue(GamePause.IsPaused);
            Assert.AreEqual(Vector2.zero, Motor.MoveInput, "no move input while paused");
            Release(m_Keyboard.sKey);
            yield return WaitSeconds(0.2f);
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsFalse(GamePause.IsPaused);
            yield return AssertComesToRest("pause");
        }

        [UnityTest]
        public IEnumerator HoldS_JumpBufferedThenPaused_NoJumpAfterResume()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return LoadAndSettle();
            Motor.RequestJump();
            GamePause.Pause();
            Assert.IsTrue(Motor.JumpBuffered);
            yield return null;
            Assert.IsFalse(Motor.JumpBuffered, "pause clears a buffered jump");
            GamePause.Resume();
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(Motor.IsGrounded, "no jump fired after resume");
        }

        [UnityTest]
        public IEnumerator HoldS_FocusLost_ReleasedInAnotherApp_FocusBack_ComesToRest()
        {
            yield return LoadFacingSouth();
            yield return BackAway(0.5f);

            // The app loses focus (Input System focus path + the player's OnApplicationFocus). The S release happens in
            // another app, so this app never gets the key-up event.
            ScheduleFocusChangedEvent(false);
            Input.NotifyFocusChanged(false);
            InputSystem.Update();
            yield return null;
            Assert.AreEqual(Vector2.zero, Motor.MoveInput, "no move input while unfocused");
            Assert.AreEqual("unfocused", Input.BlockReason);
            yield return WaitSeconds(0.2f);

            // Back in focus. A backend that cannot sync may hand back the stale "S held" from before focus loss:
            // simulate that worst case. Focus regained must forget it.
            ScheduleFocusChangedEvent(true);
            Input.NotifyFocusChanged(true);
            Press(m_Keyboard.sKey);
            yield return null;
            yield return AssertComesToRest("focus loss");
            Release(m_Keyboard.sKey);
        }

        [UnityTest]
        public IEnumerator HoldS_InputReaderDisabled_ComesToRest()
        {
            yield return LoadFacingSouth();
            yield return BackAway(0.5f);

            // Something stops reading input (here the reader itself is disabled, as the autoplay and scene teardown do)
            // while S is still physically held: the last value must not keep driving the body.
            Input.enabled = false;
            yield return null;
            Assert.AreEqual(Vector2.zero, Motor.MoveInput, "disabled reader leaves no move input behind");
            yield return AssertComesToRest("reader disabled");
            Release(m_Keyboard.sKey);
            Input.enabled = true;
            yield return AssertComesToRest("reader enabled again");
        }

        [UnityTest]
        public IEnumerator HoldS_ResetPuzzle_ReleaseDuringFade_ComesToRest()
        {
            yield return LoadFacingSouth();
            yield return BackAway(0.5f);
            yield return Tap(m_Keyboard.backspaceKey);
            Release(m_Keyboard.sKey);
            yield return WaitUntil(() => !Puzzle.BlocksInput, 3f);
            yield return AssertComesToRest("reset puzzle");
        }

        [UnityTest]
        public IEnumerator HoldS_LevelAdvance_ReleaseDuringLoad_ComesToRestInNextLevel()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return LoadFacingSouth();
            yield return BackAway(0.5f);
            LevelFlow.LoadLevel("Level_02_Rotation");
            yield return null;
            Release(m_Keyboard.sKey);
            yield return WaitUntil(() => ActiveScene == "Level_02_Rotation" && Motor != null, 5f);
            Assert.AreEqual("Level_02_Rotation", ActiveScene);
            yield return WaitSeconds(0.1f);
            yield return AssertComesToRest("level advance");
            Assert.AreEqual(Vector2.zero, Motor.MoveInput);
        }

        [UnityTest]
        public IEnumerator HoldS_SceneReload_KeyStillHeldThenReleased_ComesToRest()
        {
            yield return LoadFacingSouth();
            yield return BackAway(0.5f);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(SceneName);
            yield return WaitSeconds(0.2f);
            Release(m_Keyboard.sKey);
            yield return AssertComesToRest("scene reload");
        }

        [UnityTest]
        public IEnumerator ReleasingS_AtWalkingSpeed_StopsCrisply()
        {
            yield return LoadFacingSouth();
            yield return BackAway(0.6f);
            Vector3 releasedAt = Motor.FeetPosition;
            float speed = Motor.HorizontalSpeed;
            Release(m_Keyboard.sKey);
            float start = Time.time;
            yield return WaitUntil(() => Motor.HorizontalSpeed < 0.01f, 1f);
            float stopTime = Time.time - start;
            float slide = Vector3.Distance(releasedAt, Motor.FeetPosition);
            // decel 40 m/s²: 4 m/s -> 0 in 0.1 s over 0.2 m (one frame of slack each way).
            Assert.AreEqual(4f, speed, 0.1f);
            Assert.Less(stopTime, 0.16f, "stops in about 0.1 s");
            Assert.Less(slide, 0.3f, "slides about 0.2 m");
            Assert.Greater(slide, 0.1f, "not an instant stop: the body still decelerates");
        }
    }
}
