using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using A = NullSpace.Puzzles.SandboxOperaCarryAutoplay;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch7 carry on <c>Sandbox_Opera_Carry_01</c> (<c>Ch7_Carry_Contract.md</c> §7 / §8): the main solution by keys, the
    /// wrong locker refused, taking the tag back cuts the power, no pushing with an item in hand, carrying through a
    /// seamless door, swapping with a full slot (batch 1), ROTATE with an item in hand and a slot turning with its shell, Reset, Undo, checkpoint data, the
    /// ticket gate's lock, and inspect. World: see <see cref="SandboxOperaCarryAutoplay"/>.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxOperaCarryPlayTests : LevelRobotFixture
    {
        protected override string SceneName => A.Id;

        static CarrySystem S => CarrySystem.Find();

        IEnumerator Begin()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(S, "Carry system in the scene");
            Assert.IsFalse(S.Holding);
            Assert.AreEqual(A.Tag, S.ItemIn(A.Counter));
            Assert.AreEqual(A.Ticket, S.ItemIn(A.Shelf));
            Assert.IsFalse(G.Socket(A.PoweredDoor).IsPowered, "A_02 starts without power");
            Assert.IsTrue(PlayerHands.Free);
        }

        /// <summary>Walk to <paramref name="from"/>, crosshair on <paramref name="aim"/>, press E.</summary>
        IEnumerator UseByKey(Vector3 from, Vector3 aim)
        {
            yield return WalkTo(from, 0.25f, 10f);
            yield return AimAt(aim);
            yield return Tap(m_Keyboard.eKey);
            yield return null;
            Camera.SetPitch(0f);
        }

        IEnumerator TakeTag()
        {
            yield return UseByKey(A.AtCounter, A.CounterTop);
            Assert.AreEqual(A.Tag, S.Held, "E on the tag takes it");
            Assert.AreEqual(Camera.transform, S.ItemView(A.Tag).transform.parent, "held in front of the camera");
            Assert.IsFalse(S.ItemView(A.Tag).GetComponent<Collider>().enabled, "no collider while held");
            Assert.IsTrue(MovableBody.PlayerPushBlocked);
            Assert.IsFalse(PlayerHands.Free);
        }

        IEnumerator ToLockers()
        {
            yield return WalkTo(A.EastAisle, 0.3f);
            yield return WalkTo(A.BehindCounterEast, 0.3f);
        }

        [UnityTest]
        public IEnumerator MainSolution_ByKeys_TagIntoLocker03_DoorPowered_Exit()
        {
            yield return Begin();
            yield return TakeTag();
            yield return ToLockers();
            yield return UseByKey(A.AtLocker03, A.Locker03);
            Assert.AreEqual(A.Tag, S.ItemIn(A.Locker), "E on locker 03 places the tag");
            Assert.IsFalse(S.Holding);
            Assert.IsFalse(MovableBody.PlayerPushBlocked);
            Assert.IsTrue(S.IsSlotActive(A.Locker));
            Assert.IsTrue(G.Socket(A.PoweredDoor).IsPowered, "locker 03 powers A_02");
            Assert.AreEqual(1, S.Takes);
            Assert.AreEqual(1, S.Places);

            yield return WalkTo(A.BehindCounterEast, 0.3f);
            yield return WalkTo(A.EastAisle, 0.3f);
            yield return WalkTo(A.BeforeA02, 0.3f);
            yield return WalkThrough(A.BeyondA02, Traversal.TraversalCount + 1, 10f);
            Assert.AreEqual("Room_B", RoomName);
            yield return WalkOntoGoal();
        }

        [UnityTest]
        public IEnumerator WrongLocker_Refused_WithReason_ThenBackToTheCounter_PowerOff()
        {
            yield return Begin();
            yield return TakeTag();
            yield return ToLockers();
            yield return WalkTo(A.AtLocker03, 0.3f);
            yield return UseByKey(A.AtLocker01, A.Locker01);
            Assert.AreEqual(A.Tag, S.Held, "locker 01 does not take tag 03");
            Assert.AreEqual(ItemPlaceRejection.WrongCode, S.LastRejection);
            Assert.AreEqual(1, S.Rejections);
            StringAssert.Contains("01", Hud.ToastText, "the toast says which code the locker wants");
            Assert.AreEqual(UiText.Get("verb.itemNoFit", UiText.Get("c7.slot.locker")), S.SlotView(A.WrongLocker).Verb);

            // into 03, then take it back out: the door loses power again
            yield return UseByKey(A.AtLocker03, A.Locker03);
            Assert.IsTrue(G.Socket(A.PoweredDoor).IsPowered);
            yield return UseByKey(A.AtLocker03, A.Locker03 + Vector3.down * 0.15f);
            Assert.AreEqual(A.Tag, S.Held, "empty-handed, E on the tag in the locker takes it back");
            Assert.IsFalse(G.Socket(A.PoweredDoor).IsPowered, "taking it out cuts the power");
            yield return WalkTo(A.BehindCounterEast, 0.3f);
            yield return WalkTo(A.EastAisle, 0.3f);
            yield return UseByKey(A.AtCounter, A.CounterTop);
            Assert.AreEqual(A.Tag, S.ItemIn(A.Counter), "the counter takes any tag back");
        }

        [UnityTest]
        public IEnumerator HandsFull_NoPush_NoOtherInteraction()
        {
            yield return Begin();
            yield return TakeTag();
            MovableBody box = null;
            foreach (MovableBody b in MovableBody.All) if (b.Id == A.BoxHere) box = b;
            Vector3 before = box.transform.position;
            yield return WalkTo(new Vector3(2.2f, 0f, 0.2f), 0.3f);
            yield return PushAgainst(box.transform.position, 1.5f, jump: false);
            Assert.Greater(S.PushRefusals, 0);
            Assert.Less((box.transform.position - before).magnitude, 0.01f, "the box did not move");
            Assert.AreEqual(UiText.Get("toast.itemNoPush"), Hud.ToastText);

            // with the tag in hand the crosshair on the other item offers nothing (one hand)
            yield return WalkTo(A.AtGate, 0.3f);
            yield return AimAt(A.GateAim);
            var interaction = Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            Assert.IsInstanceOf<ItemSlot>(interaction.CurrentTarget, "only slots while holding");
            Camera.SetPitch(0f);
        }

        [UnityTest]
        public IEnumerator CarryThroughDoor_AndRotate_SlotTurnsWithItsShell()
        {
            yield return Begin();
            yield return TakeTag();
            yield return WalkTo(A.BeforeA01, 0.3f);
            yield return WalkThrough(A.BeyondA01, Traversal.TraversalCount + 1, 10f);
            Assert.AreEqual("Room_R", RoomName);
            Assert.AreEqual(A.Tag, S.Held, "still in hand after the door");
            Assert.AreEqual(Camera.transform, S.ItemView(A.Tag).transform.parent);

            // batch 1: the shelf already holds the ticket and takes anything: E swaps (tag in, ticket to hand), one Undo point
            int depth = Puzzle.UndoDepth;
            yield return WalkTo(A.AtShelf, 0.25f, 10f);
            yield return AimAt(A.ShelfAim);
            var interaction = Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            Assert.AreEqual(UiText.Get("verb.itemSwap", UiText.Get("item.kind.ticket").ToUpperInvariant()), interaction.CurrentTarget?.Verb);
            yield return Tap(m_Keyboard.eKey);
            yield return null;
            Assert.AreEqual(A.Ticket, S.Held, "swapped: the ticket comes to hand");
            Assert.AreEqual(A.Tag, S.ItemIn(A.Shelf), "and the tag goes onto the shelf");
            Assert.AreEqual(1, S.Swaps);
            Assert.AreEqual(depth + 1, Puzzle.UndoDepth, "one Undo point for the swap");
            Assert.AreEqual(Camera.transform, S.ItemView(A.Ticket).transform.parent);
            Assert.IsFalse(S.ItemView(A.Ticket).GetComponent<Collider>().enabled);
            Assert.IsTrue(S.ItemView(A.Tag).GetComponent<Collider>().enabled);
            // and back: the tag in hand again for the rest of the test
            yield return AimAt(A.ShelfAim);
            yield return Tap(m_Keyboard.eKey);
            yield return null;
            Camera.SetPitch(0f);
            Assert.AreEqual(A.Tag, S.Held);
            Assert.AreEqual(A.Ticket, S.ItemIn(A.Shelf));
            Assert.AreEqual(2, S.Swaps);

            Vector3 ticketBefore = S.ItemView(A.Ticket).transform.position;
            yield return WalkTo(A.InR, 0.3f);
            yield return RotateByInput(1);
            Assert.AreEqual(A.Tag, S.Held, "still in hand after ROTATE");
            Vector3 ticketAfter = S.ItemView(A.Ticket).transform.position;
            Vector3 pivot = new Vector3(-20f, 4f, 0f);
            Vector3 expected = pivot + Quaternion.AngleAxis(90f, Vector3.right) * (ticketBefore - pivot);
            Assert.Less((ticketAfter - expected).magnitude, 0.05f, $"the ticket turned with R (at {ticketAfter}, expected {expected})");
            Assert.AreEqual(A.Ticket, S.ItemIn(A.Shelf));
        }

        [UnityTest]
        public IEnumerator TicketGate_Locks_UntilReset()
        {
            yield return Begin();
            // fetch the ticket from R (hands free)
            yield return WalkTo(A.BeforeA01, 0.3f);
            yield return WalkThrough(A.BeyondA01, Traversal.TraversalCount + 1, 10f);
            yield return UseByKey(A.AtShelf, A.ShelfAim + Vector3.up * 0.05f);
            Assert.AreEqual(A.Ticket, S.Held);
            yield return WalkTo(A.InR, 0.3f);
            yield return WalkThrough(new Vector3(-10f, 0f, 0f), Traversal.TraversalCount + 1, 10f);
            Assert.AreEqual("Room_A", RoomName);
            yield return UseByKey(A.AtGate, A.GateAim);
            Assert.AreEqual(A.Ticket, S.ItemIn(A.Gate));
            Assert.IsTrue(S.IsLocked(A.Gate));
            Assert.IsFalse(S.CanTake(A.Ticket), "a locked-in ticket cannot be taken back");
            yield return AimAt(A.GateAim);
            var interaction = Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            Assert.IsNull(interaction.CurrentTarget, "nothing offered on the locked gate");
            Camera.SetPitch(0f);

            yield return ResetByKey();
            Assert.AreEqual(A.Ticket, S.ItemIn(A.Shelf), "Reset sends the ticket home");
            Assert.IsFalse(S.IsLocked(A.Gate));
            Assert.AreEqual(A.Tag, S.ItemIn(A.Counter));
        }

        [UnityTest]
        public IEnumerator Reset_FromHand_AndUndo_TakeAndPlace()
        {
            yield return Begin();
            yield return TakeTag();
            Assert.AreEqual(1, Puzzle.UndoDepth);
            yield return ToLockers();
            yield return UseByKey(A.AtLocker03, A.Locker03);
            Assert.AreEqual(2, Puzzle.UndoDepth);
            Assert.AreEqual(0, Puzzle.Moves, "not counted moves");

            int undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(A.Tag, S.Held, "undo the place: back in hand");
            Assert.IsFalse(G.Socket(A.PoweredDoor).IsPowered);

            undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(A.Tag, S.ItemIn(A.Counter), "undo the take: back on the counter");
            Assert.IsTrue(PlayerHands.Free);

            yield return TakeTag();
            yield return ResetByKey();
            Assert.IsFalse(S.Holding, "Reset empties the hand");
            Assert.AreEqual(A.Tag, S.ItemIn(A.Counter));
            Assert.IsFalse(MovableBody.PlayerPushBlocked);
        }

        [UnityTest]
        public IEnumerator CheckpointData_RoundTrip_InHandAndInSlot()
        {
            yield return Begin();
            yield return TakeTag();
            var snap = new WorldSnapshot();
            snap.RecordItems(S.CaptureSaved());
            string json = JsonUtility.ToJson(snap);
            S.ResetAll();
            Assert.IsFalse(S.Holding);
            S.ApplySaved(JsonUtility.FromJson<WorldSnapshot>(json).items);
            Assert.AreEqual(A.Tag, S.Held, "restored into the hand");

            snap.RecordItems(new[] { new WorldSnapshot.ItemData { id = A.Tag, at = "slot", slot = A.Locker, roomId = "Room_A" } });
            S.ApplySaved(snap.items);
            Assert.AreEqual(A.Tag, S.ItemIn(A.Locker));
            Assert.IsTrue(G.Socket(A.PoweredDoor).IsPowered, "a restored slot powers its door");
            S.ApplySaved(null);
            Assert.AreEqual(A.Tag, S.ItemIn(A.Counter), "older files: level start");
            Assert.AreEqual(A.Ticket, S.ItemIn(A.Shelf));
        }

        [UnityTest]
        public IEnumerator Inspect_HoldRightMouse_ShowsTheItemUpClose()
        {
            yield return Begin();
            yield return TakeTag();
            Transform tag = S.ItemView(A.Tag).transform;
            Assert.AreEqual(CarrySystem.HeldOffset, tag.localPosition);
            Press(m_Mouse.rightButton);
            yield return null;
            yield return null;
            Assert.IsTrue(S.Inspecting);
            Assert.AreEqual(CarrySystem.InspectOffset, tag.localPosition);
            Assert.AreEqual(Vector3.one * CarrySystem.InspectScale, tag.localScale);
            Release(m_Mouse.rightButton);
            yield return null;
            yield return null;
            Assert.IsFalse(S.Inspecting);
            Assert.AreEqual(CarrySystem.HeldOffset, tag.localPosition);
        }

        /// <summary>Review 2026-12-21: a held tag showed only its edge (its code lay flat on the top face). Held and
        /// inspected, the code faces the eye, upright.</summary>
        [UnityTest]
        public IEnumerator HeldTag_ShowsItsCodeUprightToTheEye()
        {
            yield return Begin();
            yield return TakeTag();
            Transform tag = S.ItemView(A.Tag).transform;
            Transform label = tag.GetComponentInChildren<TextMesh>(true).transform;
            Transform eye = Camera.transform;
            void Readable(string pose)
            {
                Vector3 look = (label.position - eye.position).normalized;
                Assert.Greater(Vector3.Dot(label.forward, look), .9f, pose + ": the code faces the eye");
                Assert.Greater(Vector3.Dot(label.up, eye.up), .8f, pose + ": the code stands upright");
            }
            Readable("held");
            Press(m_Mouse.rightButton);
            yield return null;
            yield return null;
            Assert.IsTrue(S.Inspecting);
            Readable("inspected");
            Release(m_Mouse.rightButton);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Autoplay_MainSolution_Passes()
        {
            yield return LoadAndSettle();
            AutoplayRunner run = LevelAutoplays.Create(A.Id);
            Assert.IsNotNull(run);
            yield return WaitUntil(() => run.Passed.HasValue, 90f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
        }
    }
}
