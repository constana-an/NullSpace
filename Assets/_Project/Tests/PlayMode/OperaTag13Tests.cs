using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Side quest N1 (<c>C7_SideQuests_Plan</c>) in the opera: box 13's wall case opens with the prompt book's 「13」, its
    /// tag travels by hand from door 14 through the pit and the foyer to the cloakroom, opens the unnumbered
    /// compartment there and gives ticket 13. The tag is never lost over an act change or a reset.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class OperaTag13Tests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C7_Opera";
        const string Tag = "Tag_13", Ticket = "Ticket_13", Case = "Case_13", Holder = "Locker_13", Tray = "Counter_13";
        const string Niche = "Locker13_Niche", Egg = "c7.side.ticket13";
        static CarrySystem Carry => CarrySystem.Find();
        static MovingPlatform Leaf(string id) => PlatformSystem.Find().Platform(id);

        static void Put(string item, string slot)
        {
            Assert.IsTrue(Carry.Take(item), "take " + item);
            Assert.IsTrue(Carry.Place(slot), "place in " + slot);
        }

        IEnumerator Act(string id)
        {
            var acts = ActDirector.Active;
            int index = acts.Layout.acts.FindIndex(a => a.id == id);
            Assert.IsTrue(Puzzle.RequestActSwitch(index, acts.Layout.acts[index].startVia));
            yield return WaitUntil(() => acts.CurrentId == id && Puzzle.State == PuzzleState.Playing && Puzzle.FadeAlpha <= 0f, 12f);
            Assert.AreEqual(id, acts.CurrentId);
        }

        /// <summary>Through a door on foot, from 1.4 m in front of it, with whatever is in hand.</summary>
        IEnumerator Cross(string socket, string room)
        {
            var frame = Graph.FrameOf(socket);
            var sill = frame.Center + Vector3.Project(frame.FloorPoint - frame.Center, Vector3.up);
            Motor.Teleport(sill - frame.Normal * 1.4f + Vector3.up * .02f, Quaternion.LookRotation(frame.Normal));
            yield return WaitSeconds(.3f);
            yield return WalkThrough(frame.Center + frame.Normal * 1.5f, Traversal.TraversalCount + 1);
            Assert.AreEqual(room, RoomName, socket);
        }

        /// <summary>Stand, aim and press interact: through the player's own ray.</summary>
        IEnumerator Use(string room, Vector3 stand, string slot)
        {
            Motor.Teleport(GameObject.Find(room).transform.TransformPoint(stand) + Vector3.up * .02f, Quaternion.identity);
            yield return WaitSeconds(.3f);
            yield return AimAt(Carry.SlotView(slot).transform.position + Vector3.up * .05f);
            Motor.GetComponent<InteractionController>().RefreshTarget();
            yield return Tap(m_Keyboard.eKey);
            yield return null;
        }

        IEnumerator OpenTheCase()
        {
            Put("Page_13", "Clip_13");
            Put("Gel_Moon", "GelPort_13");
            FollowSpot.All.Single(s => s.Id == "Spot_13").SetAim(3);
            yield return WaitUntil(() => G.IsPowered("Socket_STAGE_Paint"), 5f);
            Put("Page_Moon", "CueSlot_1");
            Put("Page_13", "CueSlot_2");
            Assert.AreEqual(CueGoRejection.None, CueSystem.Find().Go("Go_Desk"));
            yield return WaitUntil(() => !CueSystem.Find().Busy && !Leaf("Case13_Door").IsMoving, 12f);
            Assert.AreEqual(1, Leaf("Case13_Door").Motion.Target);
        }

        static readonly Vector3 AtCase = new Vector3(.85f, 0, .1f), AtHolder = new Vector3(1.85f, 0, .85f); // behind the counter, in front of the row's last cell

        [UnityTest]
        public IEnumerator Tag_FromBox13_OpensTheHiddenCompartment()
        {
            yield return LoadAndSettle();
            yield return Act("act2");
            yield return Use("Room_LOGE13", AtCase, Case);
            Assert.IsNull(Carry.Held, "the case is shut until 「13」 runs");
            yield return OpenTheCase();
            yield return Cross("Socket_STAGE_Paint", "Room_LCORRX");
            yield return Cross("Socket_LX_13", "Room_LOGE13");
            yield return Use("Room_LOGE13", AtCase, Case);
            Assert.AreEqual(Tag, Carry.Held, "over the chair, through the open case");
            foreach (var (door, room) in new[] { ("Socket_L13_S", "Room_LCORRX"), ("Socket_LX_14", "Room_STAGE"),
                         ("Socket_STAGE_S", "Room_PIT") })
                yield return Cross(door, room);
            // on foot over the raised lift and one step down to door 107's landing, which is only 1 m deep
            yield return WalkTo(new Vector3(2.4f, Motor.FeetPosition.y, 41.4f), .2f);
            yield return WalkTo(new Vector3(-.3f, 0f, 41.4f), .2f); // a run off the lift carries the body this far
            Assert.AreEqual(0f, Motor.FeetPosition.y, .1f, "on the landing, not down in the pit");
            yield return WalkThrough(new Vector3(0f, 0f, 39.3f), Traversal.TraversalCount + 1);
            Assert.AreEqual("Room_STALLS", RoomName);
            foreach (var (door, room) in new[] { ("Socket_STALLS_S", "Room_FOYER"),
                         ("Socket_FOY_W", "Room_WCORR"), ("Socket_WC_N", "Room_CLOAK") })
                yield return Cross(door, room);
            Assert.AreEqual("act2", ActDirector.Active.CurrentId, "the whole way without an act change");
            Assert.AreEqual(Tag, Carry.Held);
            yield return Use("Room_CLOAK", AtHolder, Holder);
            Assert.AreEqual(Tag, Carry.ItemIn(Holder));
            yield return WaitUntil(() => Leaf("Locker13_Door").Motion.Target == 1 && !Leaf("Locker13_Door").IsMoving, 4f);
            Assert.IsFalse(GameProgress.Current.HasEgg(Egg));
            yield return Use("Room_CLOAK", AtHolder, Niche);
            Assert.AreEqual(Ticket, Carry.Held);
            yield return WaitUntil(() => GameProgress.Current.HasEgg(Egg), 1f);
            Assert.IsTrue(GameProgress.Current.HasEgg(Egg));
        }

        [UnityTest]
        public IEnumerator Tag_WaitsOnTheCounterAfterAnActChange_AndResetKeepsItThere()
        {
            yield return LoadAndSettle();
            yield return Act("act2");
            yield return OpenTheCase();
            Assert.IsTrue(Carry.Take(Tag));
            yield return Act("finale");
            Assert.AreEqual(Tag, Carry.ItemIn(Tray), "in hand over the painted door: the attendant has it");
            Assert.IsTrue(Carry.Take(Tag));
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f && Carry.Held == null, 6f);
            Assert.AreEqual(Tag, Carry.ItemIn(Tray));
            Put(Tag, Holder);
            yield return WaitUntil(() => Leaf("Locker13_Door").Motion.Target == 1 && !Leaf("Locker13_Door").IsMoving, 4f);
            yield return Use("Room_CLOAK", AtHolder, Niche);
            Assert.AreEqual(Ticket, Carry.Held);
        }
    }
}
