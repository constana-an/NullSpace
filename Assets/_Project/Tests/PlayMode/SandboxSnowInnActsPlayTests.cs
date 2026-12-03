using System.Collections;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch6 phase 2 (<c>Ch6_Phase2_Systems_Contract.md</c>) on <c>Sandbox_SnowInn_Acts_01</c>: the autoplay; the switch into
    /// night (doors, power pins, box, frozen pool, card, immediate checkpoint); the frozen pool is ground; a reload continues
    /// in the saved act; zone reset and restart go back to the act start; dawn thaws and forgets; the egg; the exit hint;
    /// the walk-out goal. World: A at the origin, S at x −12, B at z 20 (decks top 0.9, pool x −3…3), C at z 40.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxSnowInnActsPlayTests : LevelRobotFixture
    {
        protected override string SceneName => SandboxSnowInnActsAutoplay.Id;

        const string Pool = SandboxSnowInnActsAutoplay.Pool, Egg = SandboxSnowInnActsAutoplay.Egg;
        static readonly Vector3 NightSpawn = new Vector3(-5.5f, 0.9f, 17.5f), DawnSpawn = new Vector3(0f, 0f, 35.5f);
        static readonly Vector3 NightBox = new Vector3(6.5f, 1.4f, 17.5f), DuskBox = new Vector3(2.5f, 0.5f, 1.5f);

        static ActDirector Acts => ActDirector.Active;
        static WaterSystem Water => WaterSystem.Find();
        static MovableBody Box => MovableBody.All.First(b => b != null && b.Id == "Box_1");

        static void Place(Vector3 feet, float yaw = 0f) => Motor.Teleport(feet, Quaternion.Euler(0f, yaw, 0f));

        IEnumerator Begin()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(Acts, "acts director");
            Assert.AreEqual("dusk", Acts.CurrentId);
        }

        /// <summary>From anywhere in A: north through A_X, then wait for the night's black frame and fade-in.</summary>
        IEnumerator IntoNight()
        {
            Place(new Vector3(0f, 0f, 2.5f));
            yield return WaitSeconds(0.2f);
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => Puzzle.ActSwitchCount > 0, 4f);
            Release(m_Keyboard.wKey);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 4f);
            Assert.AreEqual("night", Acts.CurrentId, "arriving through B_01 starts the night");
            yield return WaitSeconds(0.3f);
        }

        static void AssertNightWorld(string when)
        {
            Assert.AreEqual("night", Acts.CurrentId, when);
            Assert.IsNull(G.PartnerOf("A_S"), $"{when}: the side door's link is not in the night table");
            Assert.IsFalse(G.Socket("A_S").IsEnabled, $"{when}: the side door is snowed in");
            Assert.AreEqual(true, Graph.PinnedPower("B_X"), $"{when}: B_X pinned on");
            Assert.IsTrue(G.IsPowered("B_X"), when);
            Assert.AreEqual("C_01", G.PartnerOf("B_X"), when);
            Assert.IsTrue(Water.IsFrozen(Pool), $"{when}: the pool is frozen");
        }

        [UnityTest]
        public IEnumerator Autoplay_MainSolution()
        {
            yield return LoadAndSettle();
            AutoplayRunner runner = new GameObject("Autoplay").AddComponent<SandboxSnowInnActsAutoplay>();
            yield return WaitUntil(() => runner.Passed.HasValue, 90f);
            Assert.AreEqual(true, runner.Passed, runner.FailReason);
        }

        [UnityTest]
        public IEnumerator Dusk_IsTheLevelItself()
        {
            yield return Begin();
            Assert.AreEqual("S_01", G.PartnerOf("A_S"));
            Assert.IsTrue(G.Socket("A_S").IsEnabled);
            Assert.IsFalse(G.IsPowered("B_X"), "B_X is authored unpowered");
            Assert.IsNull(Graph.PinnedPower("B_X"));
            Assert.IsFalse(Water.IsFrozen(Pool));
            Assert.Less(Vector3.Distance(DuskBox, Box.transform.position), PosTolerance);
            Assert.IsFalse(File.Exists(CheckpointStore.FilePath), "standing on the dusk start writes nothing");
        }

        [UnityTest]
        public IEnumerator Night_Switch_AppliesTheTable_ShowsTheCard_SavesAtOnce()
        {
            yield return Begin();
            LevelCardView card = Object.FindAnyObjectByType<LevelCardView>();
            int cards = card != null ? card.ActCardCount : 0;
            yield return IntoNight();
            AssertNightWorld("after the switch");
            Assert.AreEqual(1, Acts.SwitchCount);
            Assert.AreEqual("Room_B", RoomName);
            Assert.Less(Vector3.Distance(NightSpawn, Motor.FeetPosition), 0.3f, "on the night's start checkpoint");
            Assert.Less(Vector3.Distance(NightBox, Box.transform.position), PosTolerance, "the box waits in B's corner");
            Assert.AreEqual(0, Puzzle.UndoDepth, "the act switch clears the history");
            Assert.IsTrue(File.Exists(CheckpointStore.FilePath), "the act start is saved at once");
            Assert.AreEqual("night", WorldSnapshot.FromJson(File.ReadAllText(CheckpointStore.FilePath)).act);
            if (card != null)
            {
                Assert.AreEqual(cards + 1, card.ActCardCount, "the act card");
                StringAssert.Contains(UiText.Get("c6.act.night"), card.CardText);
            }
            // Back through B_01 to A and in again: no second switch.
            Place(new Vector3(-5.5f, 0.9f, 18f), 180f);
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => RoomName == "Room_A", 4f);
            Release(m_Keyboard.wKey);
            Assert.AreEqual("Room_A", RoomName);
            yield return IntoNightAgain();
            Assert.AreEqual(1, Acts.SwitchCount, "only forward, once");
        }

        IEnumerator IntoNightAgain()
        {
            Place(new Vector3(0f, 0f, 2.5f));
            yield return WaitSeconds(0.2f);
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => RoomName == "Room_B", 4f);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual("night", Acts.CurrentId);
        }

        [UnityTest]
        public IEnumerator Night_FrozenPool_IsIceToStandAndSlideOn()
        {
            yield return Begin();
            Place(new Vector3(0f, 1.2f, 20f + 0f)); // over the pool at dusk: deep water puts the player back
            yield return WaitUntil(() => Water.ReturnCount > 0, 2f);
            Assert.AreEqual(1, Water.ReturnCount, "dusk: the pool is deep water");
            yield return WaitSeconds(0.6f);
            yield return IntoNight();
            int returns = Water.ReturnCount;
            Place(new Vector3(0f, 0.85f, 20f));
            yield return WaitSeconds(0.5f);
            Assert.IsTrue(Motor.IsGrounded, "stands on the frozen pool");
            Assert.AreEqual(0.8f, Motor.FeetPosition.y, 0.03f, "on the ice at the water level");
            Assert.IsTrue(Motor.OnIce, "the frozen pool is registered ice");
            Assert.AreEqual(returns, Water.ReturnCount, "nobody is put back from ice");
            Assert.IsFalse(Water.Turn("none"));
        }

        [UnityTest]
        public IEnumerator Night_Reload_ContinuesInTheNight()
        {
            yield return Begin();
            yield return IntoNight();
            yield return LoadAndSettle();
            Assert.AreEqual("night", Acts.CurrentId, "the save's act");
            AssertNightWorld("after the reload");
            Assert.Less(Vector3.Distance(NightSpawn, Motor.FeetPosition), 0.3f);
            Assert.Less(Vector3.Distance(NightBox, Box.transform.position), PosTolerance);
            Assert.AreEqual(0, Acts.SwitchCount, "a load is not a door switch");
        }

        [UnityTest]
        public IEnumerator Night_ZoneReset_AndRestart_GoBackToTheNightStart()
        {
            yield return Begin();
            yield return IntoNight();
            Place(new Vector3(5.5f, 0.9f, 22f));
            Box.transform.position = new Vector3(5.5f, 1.4f, 20f);
            Physics.SyncTransforms();
            yield return WaitSeconds(0.4f);
            yield return HoldReset();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 3f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual("MAIN", Puzzle.LastZoneReset);
            AssertNightWorld("after the zone reset");
            Assert.Less(Vector3.Distance(NightSpawn, Motor.FeetPosition), 0.3f, "landed on the night checkpoint, not at dusk");
            Assert.Less(Vector3.Distance(NightBox, Box.transform.position), PosTolerance, "the box back to its night start");

            Place(new Vector3(5.5f, 0.9f, 22f));
            yield return WaitSeconds(0.3f);
            Puzzle.RequestRestart();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 3f);
            yield return WaitSeconds(0.3f);
            AssertNightWorld("after the restart");
            Assert.Less(Vector3.Distance(NightSpawn, Motor.FeetPosition), 0.3f, "restart = this act's start");
            Assert.IsTrue(File.Exists(CheckpointStore.FilePath), "Continue comes back to the night");
            Assert.AreEqual("night", WorldSnapshot.FromJson(File.ReadAllText(CheckpointStore.FilePath)).act);
        }

        [UnityTest]
        public IEnumerator Dawn_Thaws_Forgets_AndTheGoalWalksOut()
        {
            yield return Begin();
            yield return IntoNight();
            Assert.IsTrue(G.Socket("B_01").IsDiscovered);
            Place(new Vector3(5.5f, 0.9f, 22f));
            yield return WaitSeconds(0.2f);
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => Puzzle.ActSwitchCount > 1, 4f);
            Release(m_Keyboard.wKey);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 4f);
            Assert.AreEqual("dawn", Acts.CurrentId);
            Assert.IsFalse(Water.IsFrozen(Pool), "the pool thawed");
            Assert.IsFalse(G.Socket("B_01").IsDiscovered, "dawn forgets B_01");
            Assert.Less(Vector3.Distance(DuskBox, Box.transform.position), PosTolerance, "not in the dawn table: back where the level puts it");
            Assert.Less(Vector3.Distance(DawnSpawn, Motor.FeetPosition), 0.3f);
            yield return WaitSeconds(0.3f);
            yield return WalkOntoGoal();
            Assert.IsTrue(Puzzle.WalkOutro, "the walk-out goal");
            ChapterOutroDirector outro = Object.FindAnyObjectByType<ChapterOutroDirector>();
            Assert.IsTrue(outro == null || !outro.IsPlaying, "no overview camera");
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Complete, PuzzleDirector.WalkOutroFadeSeconds + 1f);
            Assert.AreEqual(PuzzleState.Complete, Puzzle.State);
        }

        [UnityTest]
        public IEnumerator ExitHint_OncePerAct_OnlyWithADiscoveredUnfinishedQuest()
        {
            yield return Begin();
            Place(new Vector3(0f, 0f, 2f));
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(0, Acts.ExitHintCount, "the side room is not discovered yet");
            Place(new Vector3(-12f, 0f, 1.5f), -90f);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual("Room_S", RoomName);
            Place(new Vector3(0f, 0f, 2f));
            yield return WaitUntil(() => Acts.ExitHintCount > 0, 1f);
            Assert.AreEqual(1, Acts.ExitHintCount);
            Assert.AreEqual(UiText.Get("hud.side.unfinished"), Hud.ToastText);
            Place(new Vector3(0f, 0f, -2f));
            yield return WaitSeconds(0.3f);
            Place(new Vector3(0f, 0f, 2f));
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(1, Acts.ExitHintCount, "once per act");
        }

        [UnityTest]
        public IEnumerator Egg_FoundOnce_Global_NotInStats_NoHint_ShownAtTheEnd()
        {
            yield return Begin();
            int moves = Puzzle.Moves;
            Place(new Vector3(-12f, 0f, 0f), -90f);
            yield return WaitSeconds(0.3f);
            yield return WalkTo(SandboxSnowInnActsAutoplay.EggFeet, 0.3f);
            yield return WaitUntil(() => GameProgress.Current.HasEgg(Egg), 1f);
            Assert.IsTrue(GameProgress.Current.HasEgg(Egg));
            Assert.AreEqual(1, SideQuestDirector.Active.FoundCount);
            Assert.AreEqual(UiText.Get("hud.egg.found", UiText.Get("c6.side.sandbox")), Hud.ToastText);
            Assert.IsFalse(GameObject.Find("Egg_" + Egg) != null, "the egg is gone once found");
            Assert.AreEqual(moves, Puzzle.Moves, "not a counted move");
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.HasEgg(Egg), "saved at once");
            Place(new Vector3(0f, 0f, 2f));
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(0, Acts.ExitHintCount, "a found egg leaves nothing unfinished");
            yield return IntoNight();
            Assert.IsNotNull(GameObject.Find("EggDisplay_" + Egg), "shown at the end once found");
            yield return LoadAndSettle();
            Assert.IsNull(GameObject.Find("Egg_" + Egg), "a found egg never comes back");
        }
    }
}
