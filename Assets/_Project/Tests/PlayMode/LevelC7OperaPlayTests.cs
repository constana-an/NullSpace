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
        public IEnumerator MainSolution_Overture()
        {
            yield return LoadAndSettle();
            AutoplayRunner run = LevelAutoplays.Create(A.Id);
            Assert.IsNotNull(run);
            yield return WaitUntil(() => run.Passed.HasValue, 240f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
            Debug.Log($"[LevelC7OperaPlayTests] overture robot {run.RunSeconds:0.0} s");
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

            Assert.IsTrue(carry.Take(A.Tag), "tag 07 taken back");
            yield return WaitUntil(() => platforms.Platform(A.LockerDoor).Motion.Target == 0 && !platforms.Platform(A.LockerDoor).IsMoving, 3f);
            Assert.AreEqual(A.Ticket, carry.ItemIn(A.Niche), "the ticket stays in the niche");
            Camera.SetPitch(0f);
        }
    }
}
