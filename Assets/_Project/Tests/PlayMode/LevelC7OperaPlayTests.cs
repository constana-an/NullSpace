using System.Collections;
using NullSpace.Player;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using A = NullSpace.Puzzles.LevelC7OperaAutoplay;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch7 big level <c>Level_C7_Opera</c> (P2b, generator <c>Tools/LevelSolver/gen_c7_opera.py</c>), act 0 序曲: the
    /// robot's main solution (P1 tag 07 -> locker 07 -> ticket -> gate -> stalls; P2 mezzanine red door -> box-level
    /// corridor), and the cloakroom's "open a box, get an item": the ticket cannot be picked through locker 07's closed
    /// door; tag 07 on its holder slides it up; the tag taken back closes it.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC7OperaPlayTests : LevelRobotFixture
    {
        protected override string SceneName => A.Id;

        [UnityTest]
        public IEnumerator MainSolution_OvertureAndAct1()
        {
            yield return LoadAndSettle();
            AutoplayRunner run = LevelAutoplays.Create(A.Id);
            Assert.IsNotNull(run);
            yield return WaitUntil(() => run.Passed.HasValue, 600f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
            Debug.Log($"[LevelC7OperaPlayTests] overture + act 1 robot {run.RunSeconds:0.0} s");
        }

        /// <summary>Act 1 P3: the fire door never opens; box 03's red back door is reached by CONNECT through the boxes,
        /// its side door leads into LCORRX (box doors 13 / 14), door 13 into box 13 with the Moon page.</summary>
        [UnityTest]
        public IEnumerator Act1_FireDoorBypass_ThroughBox03IntoLcorrX()
        {
            yield return LoadAndSettle();
            var graph = Object.FindAnyObjectByType<NullSpace.Rooms.RoomGraphManager>();
            var run = (A)LevelAutoplays.Create(A.Id);
            run.Segment = "P3";
            yield return WaitUntil(() => run.Passed.HasValue, 240f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
            Assert.IsFalse(graph.Graph.IsTraversable(A.FireDoor), "the fire door stays shut");
            Assert.AreEqual(A.Box03Back, graph.Graph.PartnerOf(A.Box02Door), "corridor door 02 leads into box 03");
            Assert.AreEqual("Room_LOGE13", graph.PlayerRoom.RoomId);
            Assert.AreEqual(A.Page, CarrySystem.Find().Held, "the Moon page in hand");
            var names = NullSpace.Rooms.DoorLabels.DisplayNames(graph.Layout);
            Assert.AreEqual("13", names["Socket_LX_13"]);
            Assert.AreEqual("\u00d7", names["Socket_LX_S"], "LCORRX's south door is the fire door's back");
            Debug.Log($"[LevelC7OperaPlayTests] act 1 P3 robot {run.RunSeconds:0.0} s");
        }

        /// <summary>Act 1 P4, lift only: the baton in the podium rest raises the pit lift, rider and all, to stage level
        /// (0.85); door 108 is then a step ahead; the rest is latched (the baton stays).</summary>
        [UnityTest]
        public IEnumerator Act1_PitLift_RisesToStageLevel()
        {
            yield return LoadAndSettle();
            var director = Object.FindAnyObjectByType<PuzzleDirector>();
            var acts = ActDirector.Active;
            int index = acts.Layout.acts.FindIndex(a => a.id == A.Act1);
            Assert.IsTrue(director.RequestActSwitch(index, acts.Layout.acts[index].startVia));
            yield return WaitUntil(() => acts.CurrentId == A.Act1 && director.State == PuzzleState.Playing && director.FadeAlpha <= 0f, 10f);
            CarrySystem carry = CarrySystem.Find();
            PlatformSystem platforms = PlatformSystem.Find();
            Motor.Teleport(A.OnLift, Quaternion.identity);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual("Room_PIT", Object.FindAnyObjectByType<NullSpace.Rooms.RoomGraphManager>().PlayerRoom.RoomId);
            Assert.AreEqual(0, platforms.Platform(A.Lift).Motion.Target, "the lift starts down");
            Assert.IsTrue(carry.Take(A.Baton), "take the baton");
            Assert.IsTrue(carry.Place(A.Podium), "baton in the podium rest");
            yield return WaitUntil(() => platforms.Platform(A.Lift).Motion.Target == 1 && !platforms.Platform(A.Lift).IsMoving, 8f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(0.85f, Motor.FeetPosition.y, 0.1f, "rode the lift to stage level");
            Assert.IsFalse(carry.Take(A.Baton), "the podium rest keeps the baton (latched)");
        }

        [UnityTest]
        public IEnumerator LockerDoor_HidesTheTicket_UntilTag07IsOnItsHolder()
        {
            yield return LoadAndSettle();
            CarrySystem carry = CarrySystem.Find();
            PlatformSystem platforms = PlatformSystem.Find();
            Assert.IsNotNull(carry);
            Assert.IsNotNull(platforms);
            // stand in front of locker 07 and look into its niche: the closed door takes the ray
            Motor.Teleport(A.AtLocker, Quaternion.identity);   // facing north, the lockers
            yield return WaitSeconds(0.3f);
            var interaction = Motor.GetComponent<InteractionController>();
            yield return AimAt(A.NicheAim);
            yield return null;
            interaction.RefreshTarget();
            Assert.IsFalse(interaction.CurrentTarget is ItemSlot s0 && s0.Id == A.Niche, "the niche is behind the closed door");
            Assert.IsFalse(interaction.CurrentTarget is CarryItem i0 && i0.Id == A.Ticket, "the ticket is behind the closed door");

            Assert.IsTrue(carry.Take(A.Tag), "take tag 07");
            Assert.IsTrue(carry.Place(A.Locker), "tag 07 on locker 07's holder");
            yield return WaitUntil(() => platforms.Platform(A.LockerDoor).Motion.Target == 1 && !platforms.Platform(A.LockerDoor).IsMoving, 3f);
            yield return AimAt(A.NicheAim);
            yield return null;
            interaction.RefreshTarget();
            Assert.IsTrue(interaction.CurrentTarget is ItemSlot s1 && s1.Id == A.Niche || interaction.CurrentTarget is CarryItem i1 && i1.Id == A.Ticket,
                $"the door is up: the ticket is offered (got {interaction.CurrentTarget?.Verb})");

            // the holder keeps the tag (lock, 2026-12-09): the compartment stays open
            Assert.IsFalse(carry.Take(A.Tag), "tag 07 stays on its holder");
            Assert.AreEqual(1, platforms.Platform(A.LockerDoor).Motion.Target, "the door stays up");
            Camera.SetPitch(0f);
        }
    }
}
