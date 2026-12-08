using System.Collections;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch7 stage machinery §5 (act table extension) on <c>Sandbox_Opera_Acts_01</c>: act <c>two</c> starts with the gel on
    /// the other shelf, the lift up, the spot at <c>up</c> and the painted door revealed; a held item is put into its act
    /// slot on the switch; zone reset, restart, Undo and a reload inside the act come back to that start; an empty book in
    /// the act is "empty" (the act start is the default stage). World: A at the origin, B at z 20 (lift at B (2.5, 1.5)).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxOperaActsPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Opera_Acts_01";

        const string Gel = "Gel_Amber", Shelf1 = "Shelf_1", Shelf2 = "Shelf_2", Lift = "Lift_B", Spot = "Spot_A", Painted = "B_Paint";

        static ActDirector Acts => ActDirector.Active;
        static CarrySystem C => CarrySystem.Find();
        static PlatformSystem P => PlatformSystem.Find();
        static CueSystem Q => CueSystem.Find();
        static FollowSpot S => FollowSpot.All.First(s => s != null && s.Id == Spot);

        static void Place(Vector3 feet, float yaw = 0f) => Motor.Teleport(feet, Quaternion.Euler(0f, yaw, 0f));

        IEnumerator Begin()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(Acts, "acts director");
            Assert.AreEqual("one", Acts.CurrentId);
            AssertActOne("level start");
        }

        static void AssertActOne(string when)
        {
            Assert.AreEqual(ItemLocation.InSlot(Shelf1), C.Location(Gel), when);
            Assert.AreEqual(0, P.Platform(Lift).Motion.Target, when);
            Assert.AreEqual(0, S.Aim, when);
            Assert.IsTrue(G.IsConcealed(Painted), $"{when}: the painted door reads as wall");
        }

        static void AssertActTwo(string when)
        {
            Assert.AreEqual("two", Acts.CurrentId, when);
            Assert.IsNull(C.Held, $"{when}: nothing in hand");
            Assert.AreEqual(ItemLocation.InSlot(Shelf2), C.Location(Gel), $"{when}: the gel on its act shelf");
            Assert.AreEqual(ItemLocation.InSlot(Shelf2), C.InitialLocation(Gel), when);
            MovingPlatform lift = P.Platform(Lift);
            Assert.AreEqual(1, lift.InitialStop, when);
            Assert.AreEqual(1, lift.Motion.Target, $"{when}: the lift starts up");
            Assert.IsFalse(lift.IsMoving, $"{when}: snapped, not travelling");
            Assert.AreEqual(1f, lift.Motion.Offset, 1e-3f, when);
            Assert.AreEqual(1, S.Aim, $"{when}: the spot at 'up'");
            Assert.AreEqual(1, S.InitialAim, when);
            Assert.IsFalse(G.IsConcealed(Painted), $"{when}: the painted door is revealed");
        }

        /// <summary>From A, north through A_X into B, then wait for the act's black frame and fade-in.</summary>
        IEnumerator IntoActTwo()
        {
            Place(new Vector3(0f, 0f, 2.5f));
            yield return WaitSeconds(0.2f);
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => Puzzle.ActSwitchCount > 0, 4f);
            Release(m_Keyboard.wKey);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 4f);
            yield return WaitSeconds(0.2f);
        }

        /// <summary>Undo the act start by hand: the gel back to shelf 1 (in hand if asked), lift down, spot at rest, door hidden.</summary>
        static void Disturb(bool holdGel)
        {
            Assert.IsTrue(C.Take(Gel), "take the gel");
            if (!holdGel) Assert.IsTrue(C.Place(Shelf1), "gel onto shelf 1");
            P.Platform(Lift).Snap(0);
            S.SetAim(0);
            Assert.IsTrue(G.Conceal(Painted), "hide the painted door");
        }

        IEnumerator Settled()
        {
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 3f);
            yield return WaitSeconds(0.2f);
        }

        [UnityTest]
        public IEnumerator ActSwitch_AppliesItemsPlatformsSpotsRevealed_AndPlacesTheHeldItem()
        {
            yield return Begin();
            Assert.IsTrue(C.Take(Gel), "walk into the act with the gel in hand");
            Assert.AreEqual(Gel, C.Held);
            yield return IntoActTwo();
            AssertActTwo("after the switch");
            Assert.AreEqual(1, Acts.SwitchCount);
            Assert.AreEqual(0, Puzzle.UndoDepth, "the act switch clears the history");
            Assert.IsTrue(File.Exists(CheckpointStore.FilePath), "the act start is saved at once");
            Assert.AreEqual(CueGoRejection.Empty, Q.Go("Go_A"), "an empty book in act two: the stage already is the act's default");
            AssertActTwo("after the empty GO");
        }

        [UnityTest]
        public IEnumerator InsideTheAct_ZoneReset_Restart_Undo_ComeBackToTheActStart()
        {
            yield return Begin();
            yield return IntoActTwo();
            Disturb(holdGel: true);
            yield return HoldReset();
            yield return Settled();
            Assert.AreEqual("MAIN", Puzzle.LastZoneReset);
            AssertActTwo("after the zone reset (gel was in hand)");

            Disturb(holdGel: false);
            Puzzle.RequestRestart();
            yield return Settled();
            AssertActTwo("after the restart");

            Assert.IsTrue(C.Take(Gel));
            Assert.IsTrue(C.Place(Shelf1));
            Assert.AreEqual(ItemLocation.InSlot(Shelf1), C.Location(Gel));
            for (int i = 0; i < 2; i++) // the place, then the take
            {
                Assert.IsTrue(Puzzle.CanUndo, $"undo #{i + 1}");
                Puzzle.RequestUndo();
                yield return Settled();
            }
            Assert.AreEqual(ItemLocation.InSlot(Shelf2), C.Location(Gel), "Undo puts the gel back on its act shelf");
            Assert.IsFalse(G.IsConcealed(Painted));
        }

        [UnityTest]
        public IEnumerator InsideTheAct_Reload_StartsFromTheAct()
        {
            yield return Begin();
            yield return IntoActTwo();
            Assert.AreEqual("two", WorldSnapshot.FromJson(File.ReadAllText(CheckpointStore.FilePath)).act);
            yield return LoadAndSettle();
            AssertActTwo("after the reload");
            Assert.AreEqual(0, Acts.SwitchCount, "a load is not a door switch");
        }
    }
}
