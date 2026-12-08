using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using A = NullSpace.Puzzles.SandboxOperaSliceAutoplay;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch7 vertical slice <c>Sandbox_Opera_Slice_01</c> (stage machinery contract §7): the robot main solution, and the
    /// prompt book's rules driven through the systems directly: GO refused while a page's precondition fails (nothing
    /// changes), pulling a page and GO restores its part, CONNECT refuses Stage doors, the wrong gel does not light the
    /// moon, Undo of a GO, Reset.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxOperaSlicePlayTests : LevelRobotFixture
    {
        protected override string SceneName => A.Id;

        static CarrySystem C => CarrySystem.Find();
        static CueSystem Q => CueSystem.Find();
        static PlatformSystem P => PlatformSystem.Find();

        IEnumerator Begin()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(C);
            Assert.IsNotNull(Q);
            Assert.IsTrue(G.IsConcealed(A.Painted), "the painted door reads as wall");
            Assert.IsFalse(G.Socket(A.Painted).IsPowered, "the moon is dark");
            Assert.AreEqual(1, P.Platform(A.FlyL).Motion.Target, "the moon flats start up");
        }

        /// <summary>Moves an item straight into a slot (setup through the system's own rules: take, then place).</summary>
        static void Put(string item, string slot)
        {
            Assert.IsTrue(C.Take(item), $"take {item}");
            Assert.IsTrue(C.Place(slot), $"place {item} in {slot}");
        }

        [UnityTest]
        public IEnumerator GoRefused_WhileThePaintedDoorHasNoPower_NothingChanges()
        {
            yield return Begin();
            Put(A.PageDoor, A.Cue1);
            Assert.AreEqual(CuePageState.Blocked, Q.SlotState(A.Cue1));
            Assert.AreEqual(CueGoRejection.Requires, Q.Go("Go_Desk"));
            Assert.IsNull(G.PartnerOf(A.Painted));
            Assert.AreEqual(1, Q.Refusals);
            StringAssert.Contains(UiText.Get("c7.thing.paintedDoor"), Hud.ToastText, "the toast says what is missing");

            Put(A.PageMoon, A.Cue2);
            Assert.AreEqual(CueGoRejection.Requires, Q.Go("Go_Desk"), "atomic: the moon page does not run alone either");
            Assert.AreEqual(1, P.Platform(A.FlyL).Motion.Target, "nothing moved");
            Assert.IsTrue(G.IsConcealed(A.Painted));
        }

        [UnityTest]
        public IEnumerator MoonPage_Go_LowersTheFlats_PullIt_Go_RaisesThem()
        {
            yield return Begin();
            Put(A.PageMoon, A.Cue1);
            Assert.AreEqual(CuePageState.Active, Q.SlotState(A.Cue1));
            Assert.AreEqual(CueGoRejection.None, Q.Go("Go_Desk"));
            Assert.IsTrue(Q.Busy);
            Assert.AreEqual(CueGoRejection.Busy, Q.Go("Go_Desk"), "GO while the stage moves is refused");
            yield return WaitUntil(() => !Q.Busy, 15f);
            Assert.AreEqual(0, P.Platform(A.FlyL).Motion.Target);
            Assert.AreEqual(0, P.Platform(A.FlyR).Motion.Target);
            Assert.IsFalse(G.IsConcealed(A.Painted), "the painted door appears");
            Assert.AreEqual(CueGoRejection.NoChange, Q.Go("Go_Desk"));

            Assert.IsTrue(C.Take(A.PageMoon));
            Assert.AreEqual(CueGoRejection.None, Q.Go("Go_Desk"), "no page: back to the defaults");
            yield return WaitUntil(() => !Q.Busy, 15f);
            Assert.AreEqual(1, P.Platform(A.FlyL).Motion.Target);
            Assert.IsTrue(G.IsConcealed(A.Painted));
        }

        [UnityTest]
        public IEnumerator WrongGel_DoesNotLightTheMoon_MoonBlueDoes()
        {
            yield return Begin();
            FollowSpot spot = A.FindSpot();
            Assert.IsNotNull(spot);
            spot.SetAim(1);
            LightBeamSystem beams = Object.FindAnyObjectByType<LightBeamSystem>();
            Assert.IsNotNull(beams, "a light system even without a sun");
            yield return WaitSeconds(0.4f);
            Assert.IsFalse(G.Socket(A.Painted).IsPowered, "white light: the moon wants moon blue");
            Assert.IsTrue(beams.WrongColour.Contains(A.Sensor), "the white beam hits the moon");

            Put(A.GelAmber, A.GelPort);
            yield return WaitSeconds(0.4f);
            Assert.IsFalse(G.Socket(A.Painted).IsPowered, "amber does not light it");
            Assert.IsTrue(beams.WrongColour.Contains(A.Sensor));
            Assert.IsTrue(Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None).Single(x => x.Id == A.Sensor).WrongColourHit, "the moon flashes: wrong colour");

            Assert.IsTrue(C.Take(A.GelAmber));
            Assert.IsTrue(C.Place(A.Rack2));
            Put(A.GelMoon, A.GelPort);
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(G.Socket(A.Painted).IsPowered, "moon blue lights the moon: the painted door has power");
            Assert.IsFalse(beams.WrongColour.Contains(A.Sensor));

            spot.SetAim(0);
            yield return WaitSeconds(0.4f);
            Assert.IsFalse(G.Socket(A.Painted).IsPowered, "turned away: dark again");
        }

        [UnityTest]
        public IEnumerator UndoGo_AndReset_RestoreTheStage()
        {
            yield return Begin();
            Put(A.GelMoon, A.GelPort);
            A.FindSpot().SetAim(1);
            yield return WaitSeconds(0.4f);
            Put(A.PageMoon, A.Cue1);
            Put(A.PageDoor, A.Cue2);
            Assert.AreEqual(CueGoRejection.None, Q.Go("Go_Desk"));
            Assert.AreEqual(A.Foyer, G.PartnerOf(A.Painted));
            yield return WaitUntil(() => !Q.Busy, 15f);

            int undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 5f);
            Assert.IsNull(G.PartnerOf(A.Painted), "undo the GO: unlinked");
            Assert.IsTrue(G.IsConcealed(A.Painted));
            Assert.AreEqual(A.PageDoor, C.ItemIn(A.Cue2), "the pages stay where they were before the GO");

            yield return ResetByKey();
            Assert.AreEqual(A.PageMoon, C.ItemIn(A.Seat13));
            Assert.AreEqual(A.PageDoor, C.ItemIn(A.Clip));
            Assert.AreEqual(A.GelMoon, C.ItemIn(A.Rack1));
            Assert.AreEqual(0, A.FindSpot().Aim, "Reset: spot at its initial aim");
            Assert.AreEqual(1, P.Platform(A.FlyL).Motion.Target);
            Assert.IsTrue(G.IsConcealed(A.Painted));
        }

        [UnityTest]
        public IEnumerator Connect_RefusesTheStageDoor()
        {
            yield return Begin();
            Assert.AreEqual(ConnectRejection.StageOnly, G.CheckConnect(A.Painted, A.Foyer));
            Assert.AreEqual(ConnectRejection.StageOnly, Graph.TryConnect(A.StageRed, A.Foyer).Rejection);
        }

        [UnityTest]
        public IEnumerator Autoplay_MainSolution_Passes()
        {
            yield return LoadAndSettle();
            AutoplayRunner run = LevelAutoplays.Create(A.Id);
            Assert.IsNotNull(run);
            yield return WaitUntil(() => run.Passed.HasValue, 240f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
        }
    }
}
