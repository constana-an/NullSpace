using System;
using System.Collections;
using System.IO;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Stall-tolerant clock for robot timeouts: unscaled frame time (so it runs while paused), but each frame counts at
    /// most <see cref="Time.maximumDeltaTime"/>, like game time. A host stall (App Nap, sleep, a long hitch) is one huge
    /// frame in which the game itself advances at most that much; with realtimeSinceStartup such a stall used to expire a
    /// robot's timeout while the player had barely moved (S10B runs: 8 s / 0.5 m in H, 16 min / 1.4 s of push,
    /// 8.8 s / 8 m in Prototype_01). Read it at least once per frame inside a wait loop.
    /// Do not use wall-clock timeouts: machine sleep can make the clock jump and cause false failures.
    /// </summary>
    static class RobotClock
    {
        static float s_Now;
        static int s_Frame = -1;

        public static float Now
        {
            get
            {
                if (Time.frameCount != s_Frame)
                {
                    s_Frame = Time.frameCount;
                    // Fixed-step runs (TestRunClock): GameClock steps with the game, one fixed step per frame.
                    s_Now += Mathf.Min(GameClock.UnscaledDeltaTime, Time.maximumDeltaTime);
                }
                return s_Now;
            }
        }
    }

    /// <summary>
    /// Shared "robot player" for the Demo levels (S6B): keyboard through the Input System for every verb, steering by
    /// turning the camera like a mouse would (same approach as <see cref="PrototypePlayTests"/>). Progress is saved to a
    /// temporary file per test so the tests never touch a real save.
    /// Sequence levels move on to the next scene when completed, so error-route tests prove recovery by reaching the
    /// state that leads to the goal, then Reset Puzzle and check the start state.
    /// </summary>
    /// <summary>
    /// The test drives the player into a really dead state on purpose, so the stuck detector may report it
    /// (<see cref="LevelRobotFixture"/> fails every other test in which it fires). Give the reason.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class AllowStuckAttribute : NUnit.Framework.PropertyAttribute
    {
        public const string Key = "AllowStuck";
        public AllowStuckAttribute(string why) : base(Key, why) { }
    }

    public abstract class LevelRobotFixture : InputTestFixture
    {
        protected const float PosTolerance = 0.05f;

        protected Keyboard m_Keyboard;
        protected Mouse m_Mouse;
        RotationComfort m_SavedComfort;
        string m_ProgressPath;

        protected abstract string SceneName { get; }

        public override void Setup()
        {
            base.Setup();
            CancelPendingSceneChange(); // left behind by a fixture that is not a robot fixture
            TestRunClock.Restore(); // in case an earlier test left its own frame step behind
            m_Keyboard = InputSystem.AddDevice<Keyboard>();
            m_Mouse = InputSystem.AddDevice<Mouse>();
            // Player settings live in the Editor PlayerPrefs (S6C): run against the shipped defaults.
            GameSettings.ResetToDefaults(includeComfort: false);
            m_SavedComfort = ComfortSettings.Rotation;
            ComfortSettings.Rotation = RotationComfort.Fast;
            m_ProgressPath = Path.Combine(Path.GetTempPath(), $"nullspace-progress-{Guid.NewGuid():N}.json");
            GameProgress.FilePathOverride = m_ProgressPath;
            GameProgress.Reload();
            CheckpointStore.Clear(); // Ch4: the checkpoint path follows the per-test progress path; never inherit one
            StuckDetector.ResetRecord();
        }

        public override void TearDown()
        {
            CancelPendingSceneChange();
            // Issue #42: silence any live AutoplayRunners so destroying them or unloading
            // the scene cannot log a FAIL error that the test runner blames on the next test.
            foreach (AutoplayRunner runner in Object.FindObjectsByType<AutoplayRunner>(FindObjectsSortMode.None))
            {
                runner.Abandon();
                Object.DestroyImmediate(runner.gameObject);
            }

            GamePause.Resume();
            ComfortSettings.Rotation = m_SavedComfort;
            if (File.Exists(m_ProgressPath)) File.Delete(m_ProgressPath);
            // Ch4: no checkpoint may be written after the override is gone (the scene lives until the next load).
            foreach (CheckpointDirector d in Object.FindObjectsByType<CheckpointDirector>(FindObjectsSortMode.None)) d.enabled = false;
            CheckpointStore.Clear(); // still the per-test path here
            GameProgress.FilePathOverride = null;
            GameProgress.Reload();
            int episodes = StuckDetector.EpisodeCount;
            string last = StuckDetector.LastEpisode;
            base.TearDown();
            // Stuck-hint guard (2026-11-14): robots walk solvable states unless the test says otherwise.
            if (episodes > 0 && !TestContext.CurrentContext.Test.Properties.ContainsKey(AllowStuckAttribute.Key))
                Assert.Fail($"The stuck hint fired {episodes}x in a test that never traps the player: {last}");
        }

        /// <summary>
        /// Issue #59: a level completed by the last step of a test keeps running until the next test's scene load
        /// activates, and moves on to its next level 1.5 s (90 fixed steps) after completion. When that falls inside
        /// the load, Unity activates the requested scene and replaces it with the next level in the same frame.
        /// Stops everything that changes scenes by itself; the stopped objects go away with their scene. A LoadScene
        /// already requested cannot be recalled, but it is queued before any load the next test requests.
        /// </summary>
        protected static void CancelPendingSceneChange()
        {
            foreach (AutoplaySession s in Object.FindObjectsByType<AutoplaySession>(FindObjectsSortMode.None))
            {
                s.StopAllCoroutines(); // Destroy only takes effect at the end of the frame
                Object.Destroy(s.gameObject);
            }
            foreach (PuzzleDirector d in Object.FindObjectsByType<PuzzleDirector>(FindObjectsSortMode.None)) d.enabled = false;
            foreach (EndingDirector d in Object.FindObjectsByType<EndingDirector>(FindObjectsSortMode.None)) d.enabled = false;
        }

        protected static PlayerMotor Motor => Object.FindAnyObjectByType<PlayerMotor>();
        protected static PlayerCamera Camera => Motor.GetComponentInChildren<PlayerCamera>();
        protected static RoomGraphManager Graph => Object.FindAnyObjectByType<RoomGraphManager>();
        protected static RoomGraph G => Graph.Graph;
        protected static DoorTraversalController Traversal => Object.FindAnyObjectByType<DoorTraversalController>();
        protected static ConnectController Connect => Object.FindAnyObjectByType<ConnectController>();
        protected static RoomRotationController Rotation => Object.FindAnyObjectByType<RoomRotationController>();
        protected static PuzzleDirector Puzzle => Object.FindAnyObjectByType<PuzzleDirector>();
        protected static HUDController Hud => Object.FindAnyObjectByType<HUDController>();
        protected static ScannerView Scanner => Object.FindAnyObjectByType<ScannerView>();
        protected static PlaytestLog Log => Object.FindAnyObjectByType<PlaytestLog>();
        protected static GameMenuView Menu => Object.FindAnyObjectByType<GameMenuView>();
        protected static string ActiveScene => SceneManager.GetActiveScene().name;
        protected static string RoomName => Graph.PlayerRoom != null ? Graph.PlayerRoom.RoomId : "(none)";

        protected IEnumerator LoadAndSettle()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            AssertSceneLoaded("after the load");
            yield return WaitSeconds(0.3f);
            AssertSceneLoaded("after settling"); // a competing load takes over after the first check (Issue #59)
            Assert.IsTrue(Motor.IsGrounded, "Player should start grounded");
        }

        void AssertSceneLoaded(string when) => Assert.AreEqual(SceneName, ActiveScene,
            $"LoadAndSettle asked for {SceneName}, but {ActiveScene} is active {when}: another scene load won (Issue #59)");

        /// <summary>See <see cref="RobotClock"/>.</summary>
        protected static float RobotTime => RobotClock.Now;

        protected static IEnumerator WaitSeconds(float seconds)
        {
            float end = RobotTime + seconds;
            while (RobotTime < end) yield return null;
        }

        protected static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            float end = RobotTime + timeout;
            while (!condition() && RobotTime < end) yield return null;
        }

        protected IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        /// <summary>
        /// Holds the reset key (Backspace by default) until the reset is queued — it must be held
        /// <see cref="PlayerInputController.ResetHoldSeconds"/> — then lets go. Works paused (pause-menu reset) too.
        /// </summary>
        protected IEnumerator HoldReset(ButtonControl key = null)
        {
            key ??= m_Keyboard.backspaceKey;
            Press(key);
            float end = GameClock.UnscaledTime + PlayerInputController.ResetHoldSeconds + 1f;
            while (!Puzzle.ResetPending && Puzzle.State == PuzzleState.Playing && GameClock.UnscaledTime < end)
                yield return null;
            Release(key);
            yield return null;
        }

        protected static void FaceToward(Vector3 point)
        {
            PlayerMotor motor = Motor;
            Vector3 to = Vector3.ProjectOnPlane(point - motor.FeetPosition, motor.Up);
            if (to.sqrMagnitude < 1e-6f) return;
            Camera.AddLookDegrees(new Vector2(Vector3.SignedAngle(motor.transform.forward, to, motor.Up), 0f));
        }

        protected static IEnumerator AimAt(Vector3 point)
        {
            FaceToward(point);
            yield return null;
            PlayerCamera cam = Camera;
            Vector3 d = point - cam.transform.position;
            float horizontal = Vector3.ProjectOnPlane(d, Motor.Up).magnitude;
            cam.SetPitch(-Mathf.Atan2(Vector3.Dot(d, Motor.Up), horizontal) * Mathf.Rad2Deg);
            yield return null;
        }

        /// <summary>Crosshair on the door for longer than the gaze dwell; asserts it got discovered.</summary>
        protected IEnumerator Discover(string socketId)
        {
            yield return AimAt(Graph.FrameOf(socketId).Center);
            yield return WaitUntil(() => G.Socket(socketId).IsDiscovered, 2f);
            Assert.IsTrue(G.Socket(socketId).IsDiscovered, $"{socketId} discovered by looking at it");
            Camera.SetPitch(0f);
        }

        protected IEnumerator WalkTo(Vector3 target, float tolerance = 0.35f, float timeout = 8f)
        {
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            float end = RobotTime + timeout;
            while (RobotTime < end)
            {
                Vector3 to = Vector3.ProjectOnPlane(target - Motor.FeetPosition, Motor.Up);
                if (to.magnitude < tolerance) break;
                FaceToward(target);
                yield return null;
            }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.4f);
            Assert.Less(Vector3.ProjectOnPlane(target - Motor.FeetPosition, Motor.Up).magnitude, tolerance + 0.4f,
                $"reached {target} (at {Motor.FeetPosition})");
        }

        protected IEnumerator WalkThrough(Vector3 target, int count, float timeout = 8f)
        {
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            float end = RobotTime + timeout;
            while (Traversal.TraversalCount < count && RobotTime < end)
            {
                if (!Traversal.IsTransitioning) FaceToward(target);
                yield return null;
            }
            yield return WaitSeconds(0.3f);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(count, Traversal.TraversalCount, $"went through a door toward {target}");
        }

        /// <summary>Holds W into <paramref name="toward"/> (jumping), and asserts nothing was crossed.</summary>
        protected IEnumerator PushAgainst(Vector3 toward, float seconds, bool jump)
        {
            int traversals = Traversal.TraversalCount;
            Camera.SetPitch(0f);
            FaceToward(toward);
            Press(m_Keyboard.wKey);
            float end = RobotTime + seconds;
            while (RobotTime < end)
            {
                if (jump) yield return Tap(m_Keyboard.spaceKey);
                yield return WaitSeconds(0.45f);
            }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(traversals, Traversal.TraversalCount, "no door crossed");
        }

        protected IEnumerator ConnectByInput(string source, string target)
        {
            yield return AimAt(Graph.FrameOf(source).Center);
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode);
            Assert.AreEqual(source, Connect.AimedSocket, "crosshair on the source");
            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(ConnectMode.SelectTarget, Connect.Mode);
            for (int i = 0; i < Connect.Targets.Count && Connect.Target != target; i++) yield return Tap(m_Keyboard.dKey);
            Assert.AreEqual(target, Connect.Target);
            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            Assert.AreEqual(target, G.PartnerOf(source), $"{source} linked to {target}");
            Camera.SetPitch(0f);
        }

        protected IEnumerator RotateByInput(int direction)
        {
            Camera.SetPitch(0f);
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode, $"preview opened ({Rotation.LastRejection})");
            if (Rotation.Direction != direction) yield return Tap(m_Keyboard.dKey);
            Assert.AreEqual(direction, Rotation.Direction);
            int before = Rotation.CompletedRotations;
            yield return Tap(m_Keyboard.rKey);
            yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 4f);
            Assert.AreEqual(before + 1, Rotation.CompletedRotations, "rotation committed");
            yield return WaitSeconds(0.3f);
        }

        /// <summary>A verb the level disables: the key does nothing but show the lock icon (no text).</summary>
        protected IEnumerator AssertLocked(ButtonControl key, PlayerVerb verb)
        {
            yield return Tap(key);
            Assert.IsTrue(Hud.LockIconVisible, $"lock icon for {verb}");
            Assert.AreEqual(verb, Hud.LastLockedVerb);
            Assert.AreEqual("", Hud.ToastText, "lock feedback has no text");
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            if (Rotation != null) Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
        }

        /// <summary>Walks onto the EXIT pad until the puzzle registers completion.</summary>
        /// <param name="via">World points to walk through first (after any door), when the pad is not in a straight
        /// line (06: round the garden railing, <c>Level06Autoplay.YardRoute</c>).</param>
        protected IEnumerator WalkOntoGoal(params Vector3[] via)
        {
            // The goal may sit one fixed door beyond the player's room (06: the facade's top door opens into the roof
            // yard, Ch1_Wing_Impossible_Beats_v0.1 §3): walk through that door first.
            RoomShell goalRoom = Puzzle.Goals[0].GetComponentInParent<RoomShell>();
            string door = null;
            if (goalRoom != null && Graph.PlayerRoom != null && Graph.PlayerRoom != goalRoom)
                foreach (DoorConnection link in G.Connections)
                {
                    if (Graph.RoomOf(link.SourceSocketId) == Graph.PlayerRoom && Graph.RoomOf(link.TargetSocketId) == goalRoom) door = link.SourceSocketId;
                    if (Graph.RoomOf(link.TargetSocketId) == Graph.PlayerRoom && Graph.RoomOf(link.SourceSocketId) == goalRoom) door = link.TargetSocketId;
                    if (door != null) break;
                }
            if (door != null)
            {
                DoorFrame frame = Graph.FrameOf(door);
                yield return WalkTo(frame.Center - frame.Normal * 1.8f, 0.2f, 20f); // square on: a facade has no railing
                yield return WalkThrough(frame.Center + frame.Normal * 3f, Traversal.TraversalCount + 1, 20f);
            }
            foreach (Vector3 point in via ?? System.Array.Empty<Vector3>())
                yield return WalkTo(point, 0.4f, 20f);
            Vector3 goal = Puzzle.Goals[0].transform.position;
            PuzzleDirector puzzle = Puzzle;
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            float end = RobotTime + 8f;
            while (puzzle.State == PuzzleState.Playing && RobotTime < end)
            {
                FaceToward(goal);
                yield return null;
            }
            Release(m_Keyboard.wKey);
            Assert.AreNotEqual(PuzzleState.Playing, puzzle.State, "stepping on the EXIT pad completes the level");
        }

        /// <summary>Completion of a sequence level that has a successor: fade out, then the next level fades in.</summary>
        protected IEnumerator ExpectAdvanceTo(string nextLevel)
        {
            yield return WaitUntil(() => ActiveScene == nextLevel, 6f);
            Assert.AreEqual(nextLevel, ActiveScene, "the level flow moved on");
            yield return null;
            Assert.IsTrue(Puzzle.FadingIn || Puzzle.FadeAlpha > 0f, "next level fades in from black");
            yield return WaitUntil(() => !Puzzle.FadingIn, 2f);
            Assert.AreEqual(0f, Puzzle.FadeAlpha, 1e-3f);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
        }

        protected IEnumerator ResetByKey()
        {
            int before = Puzzle.ResetCount;
            yield return HoldReset();
            yield return WaitUntil(() => Puzzle.ResetCount > before && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            StringAssert.Contains("[Playtest] reset", Log.LastLine);
            yield return WaitSeconds(0.3f);
        }

        protected static void AssertAtSpawn(Vector3 feet, Vector3 forward)
        {
            PlayerMotor motor = Motor;
            Assert.AreEqual(feet.x, motor.FeetPosition.x, PosTolerance);
            Assert.AreEqual(feet.y, motor.FeetPosition.y, PosTolerance);
            Assert.AreEqual(feet.z, motor.FeetPosition.z, PosTolerance);
            Assert.Greater(Vector3.Dot(motor.transform.forward, forward), 0.999f, "facing the spawn direction");
            Assert.AreEqual(Vector3.down, motor.GetComponent<PlayerGravity>().Down);
            Assert.AreEqual(0f, Camera.Pitch, 0.01f);
            Assert.IsFalse(motor.InStasis);
            Assert.IsTrue(motor.IsGrounded);
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            if (Rotation != null) Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
        }

        protected IEnumerator AssertCanMove()
        {
            Camera.SetPitch(0f);
            Vector3 start = Motor.FeetPosition;
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(0.4f);
            Release(m_Keyboard.wKey);
            Assert.Greater((Motor.FeetPosition - start).magnitude, 0.3f, "player can still move");
            yield return WaitSeconds(0.3f);
        }
    }
}
