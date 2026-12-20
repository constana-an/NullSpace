using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Side quest N2 (<c>C7_SideQuests_Plan</c>) in the opera: the 「13」 page on the cube's ceiling is out of reach until
    /// the cube is upside down; with 「月」 it sends the painted door to corridor door 14, beside box 13, and back; the
    /// foyer landing still works afterwards; a page clipped in the intermission is still clipped in act 2.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class OperaPage13Tests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C7_Opera";
        const string Page = "Page_13", Ceiling = "Ceil_13", Clip = "Clip_13", Egg = "c7.side.page13";
        const string Paint = "Socket_STAGE_Paint", Door14 = "Socket_LX_14";
        static CarrySystem Carry => CarrySystem.Find();
        static CueSystem Desk => CueSystem.Find();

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

        IEnumerator Go()
        {
            Assert.AreEqual(CueGoRejection.None, Desk.Go("Go_Desk"));
            yield return WaitUntil(() => !Desk.Busy, 12f);
            Assert.IsFalse(Desk.Busy);
        }

        /// <summary>On foot through a door from 1.4 m in front of it.</summary>
        IEnumerator Cross(string socket, string room)
        {
            var frame = Graph.FrameOf(socket);
            var sill = frame.Center + Vector3.Project(frame.FloorPoint - frame.Center, Vector3.up);
            yield return WalkTo(sill - frame.Normal * 1.4f, .15f);
            yield return WalkThrough(frame.Center + frame.Normal * 1.5f, Traversal.TraversalCount + 1);
            Assert.AreEqual(room, RoomName);
        }

        static bool Targets(Transform page)
        {
            var interaction = Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            return interaction.CurrentTarget is MonoBehaviour target
                && (target.name == "Item_" + Page || target.name == "ItemSlot_" + Ceiling);
        }

        [UnityTest]
        public IEnumerator Page_ReadsFromTheFloor_AndComesToHandOnlyWithTheCubeUpsideDown()
        {
            yield return LoadAndSettle();
            yield return Act("intermission");
            var cube = GameObject.Find("Room_CUBE").GetComponent<RoomShell>();
            var page = GameObject.Find("Item_" + Page).transform;
            Vector3 floor = cube.PivotWorld + Vector3.down * 4f;
            Motor.Teleport(floor + new Vector3(1.6f, .03f, -1.2f), Quaternion.identity);
            yield return WaitSeconds(.3f);
            for (int quarter = 0; quarter < 3; quarter++)
            {
                if (quarter > 0)
                {
                    Assert.IsTrue(Rotation.RotateNow(1), Rotation.LastRejection.ToString());
                    yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 6f);
                    yield return WaitSeconds(.3f);
                }
                if (quarter == 2)
                    yield return WalkTo(new Vector3(page.position.x - .9f, Motor.FeetPosition.y, page.position.z - .9f), .2f);
                yield return AimAt(page.position);
                Vector3 eye = Camera.ViewCamera.transform.position;
                Assert.AreEqual(quarter == 2, Targets(page), "quarter " + quarter);
                if (quarter == 0)
                {
                    // legible, not only in sight: the number on the mount stands upright and tall enough on screen
                    var number = GameObject.Find("Page number").GetComponent<MeshRenderer>();
                    Assert.AreEqual("13", number.GetComponent<TextMesh>().text);
                    Assert.Greater(Vector3.Dot(number.transform.up, Camera.ViewCamera.transform.up), .3f, "upright");
                    Vector3 low = Camera.ViewCamera.WorldToViewportPoint(number.bounds.center - number.transform.up * .2f);
                    Vector3 high = Camera.ViewCamera.WorldToViewportPoint(number.bounds.center + number.transform.up * .2f);
                    Assert.Greater(high.y - low.y, .025f, "at least 27 px of a 1080 px screen");
                }
                if (quarter == 1) continue;
                // the printed face (the page's up) looks into the room, toward the player, with nothing in between
                Assert.Greater(Vector3.Dot(page.up, (eye - page.position).normalized), .5f, "face, quarter " + quarter);
                bool hit = Physics.Linecast(eye, page.position + page.up * .02f, out RaycastHit block, ~0, QueryTriggerInteraction.Ignore);
                Assert.IsTrue(!hit || block.collider.transform.IsChildOf(page) || block.collider.name == "ItemSlot_" + Ceiling,
                    hit ? block.collider.name : "");
            }
            Assert.IsFalse(GameProgress.Current.HasEgg(Egg));
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(Page, Carry.Held);
            yield return WaitUntil(() => GameProgress.Current.HasEgg(Egg), 1f);
            Assert.IsTrue(GameProgress.Current.HasEgg(Egg));
            for (int i = 0; i < 2; i++)
            {
                Assert.IsTrue(Rotation.RotateNow(1), "the cube turns with the page in hand: " + Rotation.LastRejection);
                yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 6f);
            }
            Assert.AreEqual(Page, Carry.Held);
            Assert.IsTrue(G.IsTraversable("Socket_CUBE_S"));
            yield return Cross("Socket_CUBE_S", "Room_STORE");
        }

        [UnityTest]
        public IEnumerator PaintedDoor_LandsAtDoor14_ComesBack_AndTheFoyerStillWorks()
        {
            yield return LoadAndSettle();
            yield return Act("intermission");
            Put(Page, Clip);
            Assert.IsFalse(Graph.IsTraversable(Door14), "14 is sealed until the page runs");
            yield return Act("act2");
            Assert.AreEqual(Page, Carry.ItemIn(Clip), "clipped in the intermission, still clipped in act 2");
            Put("Gel_Moon", "GelPort_13");
            FollowSpot.All.Single(s => s.Id == "Spot_13").SetAim(3);
            yield return WaitUntil(() => G.IsPowered(Paint), 5f);
            Put("Page_Moon", "CueSlot_1");
            Put(Page, "CueSlot_2");
            yield return Go();
            Assert.AreEqual(Door14, G.PartnerOf(Paint));
            Assert.IsTrue(Graph.IsTraversable(Paint));

            Motor.Teleport(new Vector3(0f, .87f, 51f), Quaternion.identity);
            yield return WaitSeconds(.5f);
            var light = Object.FindAnyObjectByType<OperaDoorLight>();
            Assert.AreEqual(OperaDoorLight.Landing.Box, light.Destination, "an open door is lit");
            var film = new MaterialPropertyBlock();
            light.transform.Find("Geometry/Membrane_" + Paint).GetComponent<MeshRenderer>().GetPropertyBlock(film);
            Assert.AreEqual(1f, film.GetFloat("_HasView"), "the corridor shows through the painted door");
            Assert.AreEqual(0f, film.GetFloat("_StreetLanding"));
            yield return Cross(Paint, "Room_LCORRX");
            Assert.AreEqual("act2", ActDirector.Active.CurrentId, "a side trip never starts the finale");
            yield return Cross("Socket_LX_13", "Room_LOGE13");
            yield return Cross("Socket_L13_S", "Room_LCORRX");
            yield return Cross(Door14, "Room_STAGE");

            Put(Page, Clip);
            Put("Page_Door", "CueSlot_2");
            yield return Go();
            Assert.AreEqual("Socket_FOY_Main", G.PartnerOf(Paint));
            Assert.IsTrue(Graph.IsTraversable(Paint));
            Assert.IsFalse(Graph.IsTraversable(Door14), "14 is sealed again");
        }
    }
}
