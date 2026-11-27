using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch5_Night_Amendment P2 runtime on <c>Sandbox_Night_01</c>: a hall Room_H (time switch, night door Socket_H_D) whose
    /// south doors lead to Room_A (spawn, checkpoint cp_H). Socket_A_D → Socket_H_D = night, Socket_A_S → Socket_H_S = day.
    /// Mirror M_1 lights the day shadow surface S_Chasm and the night light surface S_Moonwalk; Star_H (trigger on the
    /// star platform) unlocks the night bridge figure F_Night_Bridge to Night_Landing, then Socket_H_N → Room_N (night goal).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxNightPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Night_01";

        UiLanguage m_Language;
        static readonly System.Collections.Generic.List<string> s_Lines = new System.Collections.Generic.List<string>();

        static void OnLog(string message, string stack, LogType type)
        {
            if (message != null && message.StartsWith(PlaytestLog.Prefix)) s_Lines.Add(message);
        }

        public override void Setup()
        {
            base.Setup();
            m_Language = UiText.Language;
            UiText.Language = UiLanguage.English;
            s_Lines.Clear();
            Application.logMessageReceived += OnLog;
        }

        public override void TearDown()
        {
            Application.logMessageReceived -= OnLog;
            UiText.Language = m_Language;
            base.TearDown();
        }

        static NightDirector Night => NightDirector.Active;
        static MirrorSystem Mirrors => MirrorSystem.Find();
        static MirrorController Mirror => Mirrors.Mirror("M_1");
        static ShadowSurface Chasm => Mirrors.Surface("S_Chasm");
        static ShadowSurface Moonwalk => Mirrors.Surface("S_Moonwalk");
        static AnamorphFigure Bridge => AnamorphSystem.Find().Figure("F_Night_Bridge");

        static readonly Vector3 SpawnDoorD = new Vector3(-3f, 0f, -37.5f);
        static readonly Vector3 SpawnDoorS = new Vector3(3f, 0f, -37.5f);
        static readonly Vector3 StepTop = new Vector3(8.9f, 13f, -7f);
        static readonly Vector3 StarSpot = new Vector3(8.75f, 13f, 1.5f);
        static readonly Vector3 OverBridge = new Vector3(8.75f, 13f, 6f);
        static readonly Vector3 OverMoonwalk = new Vector3(8.9f, 13f, -3f);
        const float NightRouteYaw = -5.5f;

        static bool HitsFloor(Vector3 top) =>
            Physics.Raycast(top + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 1.2f, ~0, QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<NullSpace.Player.PlayerMotor>() == null;

        /// <summary>From anywhere in Room_A: through Socket_A_D (night) or Socket_A_S (day) into the hall.</summary>
        IEnumerator EnterHall(bool nightDoor)
        {
            int n = Traversal.TraversalCount;
            Vector3 front = nightDoor ? SpawnDoorD : SpawnDoorS;
            yield return WalkTo(front);
            yield return WalkThrough(front + new Vector3(0f, 0f, 8f), n + 1);
            Assert.AreEqual("Room_H", RoomName, "arrived in the hall");
        }

        /// <summary>From the hall's south landing back through the door behind into Room_A.</summary>
        IEnumerator LeaveHall(bool nightDoor)
        {
            int n = Traversal.TraversalCount;
            float x = nightDoor ? -6f : 6f;
            yield return WalkTo(new Vector3(x, 12f, -14.5f));
            yield return WalkThrough(new Vector3(x, 12f, -24f), n + 1);
            Assert.AreEqual("Room_A", RoomName, "back in Room_A");
        }

        IEnumerator TurnMirror(float yaw)
        {
            Assert.AreEqual(MirrorTurnResult.Ok, Mirror.TryGrab("Crank_Near"));
            Mirror.TurnBy(yaw - Mirror.Yaw);
            Mirror.ReleaseCrank();
            yield return null;
            Assert.AreEqual(yaw, Mirror.CommittedYaw, 1e-3f);
        }

        [UnityTest]
        public IEnumerator DoorsSwitchTime_OnlyOnArrivalInTheHall_LogLines()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(Night, "a level with sun.night has a night director");
            Assert.AreSame(Night.Clock, LevelTime.Level, "the art API sees the level time");
            Assert.AreEqual(TimeOfDay.Day, LevelTime.LevelCurrent, "a level starts at Day");
            Assert.IsTrue(Chasm.IsPresent && !Moonwalk.IsPresent, "by day: the day surface exists, the night one does not");
            Assert.AreEqual(0, Moonwalk.ColliderCount);
            Assert.IsFalse(Moonwalk.SurfaceRenderer.enabled, "an absent surface is not drawn");
            int changes = 0;
            void Count(TimeOfDay _) => changes++;
            LevelTime.LevelChanged += Count;
            try
            {
                yield return EnterHall(nightDoor: true);
                Assert.AreEqual(TimeOfDay.Night, LevelTime.LevelCurrent, "the night door turns the level to night");
                Assert.AreEqual(1, changes, "LevelChanged raised once");
                Assert.AreEqual(1, Night.SwitchCount);
                Assert.AreEqual("Socket_H_D", Night.LastSwitchVia);
                StringAssert.Contains("time level=Sandbox_Night_01 to=night via=Socket_H_D", LogTail());
                Assert.IsFalse(Chasm.IsPresent, "the day surface is gone at night");
                Assert.AreEqual(0, Chasm.ColliderCount);
                Assert.IsTrue(Moonwalk.IsPresent && Moonwalk.SurfaceRenderer.enabled, "the night surface exists");
                Assert.AreEqual(Mirror.CurrentTime, TimeOfDay.Night);

                yield return LeaveHall(nightDoor: true);
                Assert.AreEqual(TimeOfDay.Night, LevelTime.LevelCurrent, "arriving anywhere but the hall changes nothing");
                Assert.AreEqual(1, Night.SwitchCount);

                yield return EnterHall(nightDoor: false);
                Assert.AreEqual(TimeOfDay.Day, LevelTime.LevelCurrent, "any other hall door is day");
                Assert.AreEqual(2, changes);
                StringAssert.Contains("time level=Sandbox_Night_01 to=day via=Socket_H_S", LogTail());
                Assert.IsTrue(Chasm.IsPresent && !Moonwalk.IsPresent);

                yield return LeaveHall(nightDoor: false);
                yield return EnterHall(nightDoor: false);
                Assert.AreEqual(2, Night.SwitchCount, "day → day through a day door is no switch");
                Assert.AreEqual(2, changes);
            }
            finally { LevelTime.LevelChanged -= Count; }
        }

        [UnityTest]
        public IEnumerator NightFallHint_OnTheFirstNightfallOnly()
        {
            yield return LoadAndSettle();
            Assert.AreEqual(0, Hud.HintShowCount("hint.night"), "no night hint by day");
            yield return EnterHall(nightDoor: true);
            Assert.AreEqual(1, Hud.HintShowCount("hint.night"), "the first nightfall shows the night hint");
            yield return null;
            if (Hud.HintShowCount("hint.mirrorCrank") == 0)
                Assert.AreEqual(UiText.Get("hint.night"), Hud.TutorialText, "and it is on screen");

            yield return LeaveHall(nightDoor: true);
            yield return EnterHall(nightDoor: false);
            Assert.AreEqual(TimeOfDay.Day, LevelTime.LevelCurrent);
            yield return LeaveHall(nightDoor: false);
            yield return EnterHall(nightDoor: true);
            Assert.AreEqual(TimeOfDay.Night, LevelTime.LevelCurrent);
            Assert.AreEqual(3, Night.SwitchCount, "night → day → night");
            Assert.AreEqual(1, Hud.HintShowCount("hint.night"), "the second nightfall shows no hint");
        }

        [UnityTest]
        public IEnumerator NoMoonlight_SurfaceIsFog_NoCollision()
        {
            yield return LoadAndSettle();
            yield return EnterHall(nightDoor: true);
            float dark = float.NaN;
            for (float yaw = Mirror.YawMin; yaw <= Mirror.YawMax; yaw += 0.25f)
                if (!Mirror.HasLightAt(yaw)) { dark = yaw; break; }
            Assert.IsFalse(float.IsNaN(dark), "some yaw of the range catches no moonlight");
            Assert.IsTrue(Mirror.HasLightAt(NightRouteYaw), "the night route's yaw catches moonlight");

            Mirror.SetYawImmediate(dark);
            yield return null;
            Assert.IsFalse(Mirror.HasLight);
            Assert.IsTrue(Moonwalk.IsFog, "no light: the whole light surface is fog");
            Assert.AreEqual(0, Moonwalk.ColliderCount, "fog has no collision");
            Assert.IsFalse(HitsFloor(OverMoonwalk), "nothing to stand on over the chasm");
            Assert.AreSame(ShadowSurface.FogMaterial(), Moonwalk.SurfaceRenderer.sharedMaterial, "greybox fog look");

            yield return TurnMirror(NightRouteYaw);
            Assert.IsTrue(Mirror.HasLight);
            Assert.IsFalse(Moonwalk.IsFog);
            Assert.Greater(Moonwalk.ColliderCount, 0);
            Assert.IsTrue(Moonwalk.IsSolidAt(OverMoonwalk), "moonlight lights the walk");
            Assert.IsTrue(HitsFloor(OverMoonwalk), "and it carries");
            Assert.AreNotSame(ShadowSurface.FogMaterial(), Moonwalk.SurfaceRenderer.sharedMaterial, "grid look back");
        }

        [UnityTest]
        public IEnumerator NightRoute_Star_Bridge_NightGoal_NightEnding()
        {
            yield return LoadAndSettle();
            Assert.IsFalse(GameProgress.Current.C5NightEnding);
            yield return EnterHall(nightDoor: true);
            yield return TurnMirror(NightRouteYaw);
            Assert.IsFalse(Bridge.RequiresMet, "Star_H not lit yet");
            Assert.IsFalse(Bridge.Judged);
            Assert.IsTrue(Bridge.Paint.Where(r => r != null).All(r => !r.enabled), "greybox: no pieces until the stars are lit");

            Motor.Teleport(StepTop, Quaternion.identity);
            yield return WaitSeconds(0.3f);
            yield return WalkTo(StarSpot, 0.3f);
            yield return WaitUntil(() => Night.Stars.Contains("Star_H"), 1f);
            Assert.IsTrue(Night.Stars.Contains("Star_H"), "standing on the platform at night lights the star");
            StringAssert.Contains("night_star level=Sandbox_Night_01 id=Star_H count=1", LogTail());
            Assert.AreEqual("Night star 1 / 1", Hud.ToastText);
            Assert.IsTrue(Bridge.Judged && Bridge.Paint.Where(r => r != null).All(r => r.enabled), "the figure shows");

            yield return AimAt(Bridge.LookPoint);
            yield return WaitUntil(() => Bridge.IsReal, 3f);
            Assert.IsTrue(Bridge.IsReal && Bridge.IsSolid, "the night bridge forms");
            Camera.SetPitch(0f);
            yield return WalkTo(OverBridge, 0.3f);
            yield return WalkTo(new Vector3(8.6f, 13f, 11f), 0.3f);
            int n = Traversal.TraversalCount;
            yield return WalkThrough(new Vector3(16f, 13f, 11f), n + 1);
            Assert.AreEqual("Room_N", RoomName);
            Assert.AreEqual(TimeOfDay.Night, LevelTime.LevelCurrent);

            yield return WalkTo(new Vector3(23f, 0f, 29f), 0.4f);
            yield return WaitUntil(() => Puzzle.IsComplete, 4f);
            Assert.IsTrue(Puzzle.NightEnding, "the night goal ends the level the night way");
            Assert.IsTrue(GameProgress.Current.C5NightEnding, "save flag c5NightEnding");
            StringAssert.Contains("ending=night stars=1", LogTail());
            Assert.AreEqual("SUN AT MIDNIGHT", Menu.CompleteTitle);
        }

        [UnityTest]
        public IEnumerator NightGoal_NotByDay()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(23f, 0f, 29f), Quaternion.identity);
            yield return WaitSeconds(0.6f);
            Assert.AreEqual("Room_N", RoomName);
            Assert.IsFalse(Puzzle.IsComplete, "the night goal does nothing by day");
        }

        [UnityTest]
        public IEnumerator RevealedNightBridge_AbsentByDay_BackAtNight()
        {
            yield return LoadAndSettle();
            yield return EnterHall(nightDoor: true);
            Night.LightStarForTest("Star_H");
            AnamorphSystem.Find().ApplyRealFigures(new[] { "F_Night_Bridge" });
            yield return null;
            Assert.IsTrue(Bridge.IsSolid && Bridge.Bridge.activeSelf);
            Assert.IsTrue(HitsFloor(OverBridge), "the bridge carries at night");

            yield return LeaveHall(nightDoor: true);
            yield return EnterHall(nightDoor: false);
            Assert.AreEqual(TimeOfDay.Day, LevelTime.LevelCurrent);
            Assert.IsTrue(Bridge.IsReal, "a revealed night figure stays revealed");
            Assert.IsFalse(Bridge.IsSolid, "but is not solid by day");
            Assert.IsFalse(Bridge.Bridge.activeSelf, "no plank by day");
            Assert.IsFalse(HitsFloor(OverBridge), "no shortcut for the day line");
            Assert.IsTrue(Bridge.Paint.Where(r => r != null).All(r => !r.enabled), "night pieces hidden by day");
            CollectionAssert.Contains(AnamorphSystem.Find().RevealedIds, "F_Night_Bridge");

            yield return LeaveHall(nightDoor: false);
            yield return EnterHall(nightDoor: true);
            Assert.IsTrue(Bridge.IsSolid && Bridge.Bridge.activeSelf, "back at night the plank is there again");
        }

        [UnityTest]
        public IEnumerator PitZoneResetCheckpointLoad_KeepTime_RestartIsDay()
        {
            yield return LoadAndSettle();
            yield return EnterHall(nightDoor: true);
            Night.LightStarForTest("Star_H");
            int switches = Night.SwitchCount, falls = Mirrors.FallCount;

            // Pit: the day surface is gone, so the chasm takes the player; the pit return is no switch.
            yield return WalkTo(new Vector3(0f, 12f, -7f));
            Motor.Teleport(new Vector3(0f, 12.2f, -2f), Quaternion.identity);
            yield return WaitUntil(() => Mirrors.FallCount > falls, 6f);
            yield return WaitSeconds(0.5f);
            Assert.Greater(Mirrors.FallCount, falls, "fell into the pit and was put back");
            Assert.AreEqual(TimeOfDay.Night, LevelTime.LevelCurrent, "a pit return keeps the time");
            Assert.AreEqual(switches, Night.SwitchCount);

            // Zone reset: keeps time and stars, lands on cp_H in Room_A.
            Puzzle.RequestZoneReset();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending && Puzzle.ZoneResetCount > 0, 3f);
            Assert.AreEqual(1, Puzzle.ZoneResetCount);
            Assert.AreEqual("Room_A", RoomName);
            Assert.AreEqual(TimeOfDay.Night, LevelTime.LevelCurrent, "a zone reset keeps the time");
            Assert.IsTrue(Night.Stars.Contains("Star_H"), "and the lit stars");
            Assert.AreEqual(switches, Night.SwitchCount);

            // The checkpoint the reset landed on saves the night state; a reload restores it without a switch.
            CheckpointDirector checkpoints = Object.FindAnyObjectByType<CheckpointDirector>();
            yield return WaitUntil(() => checkpoints.SaveCount > 0, 3f);
            Assert.Greater(checkpoints.SaveCount, 0, "cp_H saved");
            Assert.AreEqual("Night", checkpoints.LastSaved.time);
            CollectionAssert.AreEqual(new[] { "Star_H" }, checkpoints.LastSaved.nightStars);

            yield return LoadAndSettle();
            Assert.AreEqual("cp_H", Object.FindAnyObjectByType<CheckpointDirector>().LoadedCheckpoint, "the checkpoint was loaded");
            Assert.AreEqual(TimeOfDay.Night, LevelTime.LevelCurrent, "a load restores the saved night");
            Assert.AreEqual(0, Night.SwitchCount, "a restore is not a switch");
            Assert.IsTrue(Night.Stars.Contains("Star_H"));
            Assert.IsFalse(Chasm.IsPresent, "the gameplay followed the restored time");

            // The full restart: Day, no stars.
            Puzzle.RequestRestart();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending && Puzzle.ResetCount > 0, 3f);
            Assert.AreEqual(TimeOfDay.Day, LevelTime.LevelCurrent, "restart = Day");
            Assert.AreEqual(0, Night.Stars.Count, "restart clears the stars");
            Assert.IsTrue(Chasm.IsPresent);
        }

        static string LogTail() => string.Join("\n", s_Lines);
    }
}
