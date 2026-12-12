using System.Collections;
using System.Linq;
using NullSpace.Player;
using NullSpace.Rendering;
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
    /// door; tag 07 on its holder slides it up; the tag taken back closes it. Act 1 and the intermission (2026-12-09):
    /// the robot plays on through act 1 (the 「月」 page into its holder powers the work door) and the intermission to the
    /// fly stair; focused tests for the page holder, the pit lintel latch, the cube's rotate-to-hatch (P5) and the
    /// painting's hidden door (P6).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC7OperaPlayTests : LevelRobotFixture
    {
        protected override string SceneName => A.Id;

        [UnityTest]
        public IEnumerator MainSolution_OvertureAct1Intermission()
        {
            yield return LoadAndSettle();
            var run = (A)LevelAutoplays.Create(A.Id);
            run.Segment = "ThroughIntermission";
            Assert.IsNotNull(run);
            yield return WaitUntil(() => run.Passed.HasValue, 900f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
            Assert.AreEqual("act2", ActDirector.Active.CurrentId, "the robot ends by climbing the fly stair into act 2");
            Debug.Log($"[LevelC7OperaPlayTests] overture + act 1 + intermission robot {run.RunSeconds:0.0} s");
        }

        [UnityTest]
        public IEnumerator StageFinish_PleatsAndSpillNeverBlockTheAperture()
        {
            yield return LoadAndSettle();
            var lights = Object.FindAnyObjectByType<OperaDoorLight>();
            Assert.NotNull(lights);
            Assert.AreEqual(OperaDoorLight.Landing.Closed, lights.Destination);
            foreach (string name in new[] {"Light at 113", "Dust in the rake", "Velvet and woven borders"})
            {
                var part = lights.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name==name);
                Assert.IsNull(part.GetComponent<Collider>());
                Assert.IsNotNull(part.GetComponent<MeshFilter>().sharedMesh);
                Assert.IsFalse(part.sharedMaterial.shader.name.Contains("InternalError"));
                if (name.StartsWith("Velvet"))
                    Assert.AreEqual(2,part.GetComponent<MeshFilter>().sharedMesh.subMeshCount);
                else Assert.IsFalse(part.enabled, "no destination hint before GO");
            }
        }

        [UnityTest]
        public IEnumerator Visibility_AllActsKeepDoorDestinationsAndBoxViews()
        {
            yield return LoadAndSettle();
            var cull = Object.FindAnyObjectByType<RoomVisibility>();
            Assert.IsNotNull(cull);
            Assert.IsTrue(cull.Enabled);
            Assert.AreEqual(Graph.Rooms.Count, cull.Entries.Count);
            yield return WaitUntil(() => cull.HiddenRoomCount > 0, 3f);
            Assert.Greater(cull.HiddenRoomCount, 0, "the foyer must save real work");
            var layout = ActDirector.Active.Layout;
            var rooms = layout.rooms.SelectMany(r => r.doors.Select(d => (d.socketId, r.roomId)))
                .ToDictionary(p => p.socketId, p => p.roomId);
            foreach (var edge in layout.connections.Concat(layout.acts.SelectMany(a => a.connections)))
            {
                string a = rooms[edge.a], b = rooms[edge.b];
                CollectionAssert.Contains(cull.SetOf(a), b, edge.a);
                CollectionAssert.Contains(cull.SetOf(b), a, edge.b);
            }
            CollectionAssert.Contains(cull.SetOf("Room_STAGE"), "Room_STREET", "street cue");
            CollectionAssert.Contains(cull.SetOf("Room_STREET"), "Room_STAGE", "return sightline");
            for (int i = 1; i <= 13; i++)
                CollectionAssert.Contains(cull.SetOf($"Room_LOGE{i:00}"), i == 13 ? "Room_STAGE" : "Room_STALLS");
            yield return SwitchTo(A.Act1);
            Assert.IsTrue(cull.VisibleIds.Contains(RoomName));
            yield return SwitchTo(A.Intermission);
            Assert.IsTrue(cull.VisibleIds.Contains(RoomName));
            cull.Enabled = false;
            cull.Refresh();
            Assert.AreEqual(0, cull.HiddenRoomCount);
        }

        IEnumerator SwitchTo(string act)
        {
            var director = Object.FindAnyObjectByType<PuzzleDirector>();
            var acts = ActDirector.Active;
            int index = acts.Layout.acts.FindIndex(a => a.id == act);
            Assert.IsTrue(director.RequestActSwitch(index, acts.Layout.acts[index].startVia));
            yield return WaitUntil(() => acts.CurrentId == act && director.State == PuzzleState.Playing && director.FadeAlpha <= 0f, 10f);
        }

        /// <summary>Decision 1 (2026-12-09): the work door (110) has power only while the 「月」 page is in its holder; the
        /// holder takes the page back (no lock). The intermission's table pins the door on.</summary>
        [UnityTest]
        public IEnumerator Act1_MoonPageHolder_PowersTheWorkDoor()
        {
            yield return LoadAndSettle();
            yield return SwitchTo(A.Act1);
            var graph = Object.FindAnyObjectByType<NullSpace.Rooms.RoomGraphManager>().Graph;
            CarrySystem carry = CarrySystem.Find();
            Assert.IsFalse(graph.Socket(A.WorkDoor).IsPowered, "no page: no power");
            Assert.IsTrue(carry.Take(A.Page));
            Assert.IsTrue(carry.Place(A.MoonHolder), "the page into its holder");
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(graph.Socket(A.WorkDoor).IsPowered, "the page powers the work door");
            Assert.IsTrue(carry.Take(A.Page), "the holder gives the page back");
            yield return WaitSeconds(0.3f);
            Assert.IsFalse(graph.Socket(A.WorkDoor).IsPowered, "page taken: no power in act 1");
            yield return SwitchTo(A.Intermission);
            Assert.AreEqual(A.Page, carry.ItemIn(A.MoonHolder), "the intermission starts with the page in its holder");
            Assert.IsTrue(carry.Take(A.Page));
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(graph.Socket(A.WorkDoor).IsPowered, "pinned on in the intermission: the page can be taken on");
        }

        /// <summary>Decision 2 (2026-12-09): once the gallery spot has lit the pit lintel, the pit door keeps its power with
        /// the spot turned away (sensor latch without a night).</summary>
        [UnityTest]
        public IEnumerator Act1_PitDoor_LatchesOnceLit()
        {
            yield return LoadAndSettle();
            yield return SwitchTo(A.Act1);
            var manager = Object.FindAnyObjectByType<NullSpace.Rooms.RoomGraphManager>();
            FollowSpot spot = null;
            foreach (FollowSpot s in FollowSpot.All) if (s != null && s.Id == A.GallerySpot) spot = s;
            Assert.IsNotNull(spot);
            Assert.IsNotNull(manager.Latch, "the level latches");
            Assert.IsFalse(manager.Graph.Socket(A.PitDoor).IsPowered);
            spot.SetAim(A.GalleryLintel);
            yield return WaitUntil(() => manager.Graph.Socket(A.PitDoor).IsPowered, 3f);
            Assert.IsTrue(manager.Graph.Socket(A.PitDoor).IsPowered, "lit: powered");
            spot.SetAim(0);
            yield return WaitSeconds(1.0f);
            Assert.IsTrue(manager.Graph.Socket(A.PitDoor).IsPowered, "latched: still powered with the spot turned away");
        }

        /// <summary>P5: the cube's high north door (405) turns into a floor hatch after ROTATE +90° about X; dropping through
        /// it lands in the under-stage with the 「街」 page.</summary>
        [UnityTest]
        public IEnumerator Intermission_P5_CubeRotatesDoorIntoHatch()
        {
            yield return LoadAndSettle();
            var run = (A)LevelAutoplays.Create(A.Id);
            run.Segment = "P5";
            yield return WaitUntil(() => run.Passed.HasValue, 240f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
            Assert.AreEqual("Room_UNDER", Object.FindAnyObjectByType<NullSpace.Rooms.RoomGraphManager>().PlayerRoom.RoomId);
            Assert.AreEqual(A.Street, CarrySystem.Find().Held);
            Debug.Log($"[LevelC7OperaPlayTests] intermission P5 robot {run.RunSeconds:0.0} s");
        }

        /// <summary>P6: the programme in the painting's middle holder (◐★★) opens the hidden door; the outer holders do
        /// not.</summary>
        [UnityTest]
        public IEnumerator Intermission_P6_OnlyTheMatchingRowOpensTheHiddenDoor()
        {
            yield return LoadAndSettle();
            yield return SwitchTo(A.Intermission);
            var graph = Object.FindAnyObjectByType<NullSpace.Rooms.RoomGraphManager>().Graph;
            CarrySystem carry = CarrySystem.Find();
            Assert.IsTrue(carry.Take(A.Programme), "the programme from the foyer rack");
            foreach (string wrong in new[] { "Holder_1", "Holder_3" })
            {
                Assert.IsTrue(carry.Place(wrong), wrong);
                yield return WaitSeconds(0.3f);
                Assert.IsFalse(graph.Socket(A.HiddenDoor).IsPowered, $"{wrong}: the row does not match");
                Assert.IsTrue(carry.Take(A.Programme));
            }
            Assert.IsTrue(carry.Place(A.PaintingHolder));
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(graph.Socket(A.HiddenDoor).IsPowered, "the middle row matches: the hidden door has power");
        }

        /// <summary>Act 1 P3: the fire door never opens; box 03's red back door is reached by CONNECT through the boxes,
        /// its side door leads into LCORRX (box doors 13 / 14), door 13 into box 13 with the Moon page.</summary>
        [UnityTest]
        [Exhaustive] // 160+ s (2026-12-10)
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
