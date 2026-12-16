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
        public IEnumerator ReconnectableFrames_OnlyLacquerPulses_AndClearsOnLookAway()
        {
            yield return LoadAndSettle();
            var connect = Object.FindAnyObjectByType<NullSpace.Rooms.ConnectController>();
            Assert.IsNotNull(connect.FrameAccent);
            Motor.Teleport(new Vector3(-9.5f, 3.23f, 11.23f), Quaternion.identity);
            Camera.SetPitch(0f);
            yield return WaitSeconds(.4f);
            Assert.AreEqual(A.MezzRed, connect.IdleHintSocket);
            var frame = Graph.FrameRenderers(A.MezzRed);
            Assert.AreEqual(3, frame.Length);
            var block = new MaterialPropertyBlock();
            foreach (Renderer part in frame)
            {
                Assert.AreEqual(connect.FrameAccent, part.sharedMaterial);
                Assert.AreEqual(3, part.sharedMaterials.Length);
                part.GetPropertyBlock(block, 0);
                Assert.IsFalse(block.isEmpty);
                part.GetPropertyBlock(block, 1);
                Assert.IsTrue(block.isEmpty);
                part.GetPropertyBlock(block, 2);
                Assert.IsTrue(block.isEmpty);
            }
            Motor.Teleport(Motor.transform.position, Quaternion.Euler(0, 90, 0));
            yield return WaitSeconds(.2f);
            foreach (Renderer part in frame)
            {
                part.GetPropertyBlock(block, 0);
                Assert.IsTrue(block.isEmpty);
            }
        }

        [UnityTest]
        public IEnumerator SolidLeavesAndFollowSpot_KeepSeparateStateAndOptics()
        {
            yield return LoadAndSettle();
            Assert.AreNotSame(Graph.MembraneOffline, Graph.MembraneSealed);
            Assert.AreEqual("NullSpace/SHD_OperaLeaf", Graph.MembraneOffline.shader.name);
            Assert.AreEqual("NullSpace/SHD_OperaLeaf", Graph.MembraneSealed.shader.name);
            Assert.AreEqual(1f, Graph.MembraneOffline.GetFloat("_Offline"));
            Assert.AreEqual(0f, Graph.MembraneSealed.GetFloat("_Offline"));
            Assert.AreEqual("NullSpace/SHD_MembraneView", Graph.MembraneOpen.shader.name);
            var spot = Object.FindObjectsByType<FollowSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(s => s.Id == A.GallerySpot);
            Assert.IsNotNull(spot.transform.Find("Crosshead"));
            Assert.AreEqual(1, spot.GetComponentsInChildren<Collider>(true).Length);
            var beams = Object.FindAnyObjectByType<LightBeamSystem>();
            Assert.AreEqual("NullSpace/SHD_OperaBeam", beams.BeamMaterial.shader.name);
            var lamp = spot.GetComponentInChildren<Light>(true);
            Assert.IsNotNull(lamp);
            foreach (int aim in new[] { 0, 1, 2, 0 })
            {
                spot.SetAim(aim);
                beams.Recompute(true);
                Assert.AreEqual(aim == 0, lamp.enabled, $"Sill light at aim {aim}");
                Assert.IsTrue(spot.TryGetBeam(out var origin, out var direction, out _));
                Assert.Less((origin - spot.transform.position - direction * .45f).magnitude, .001f);
                var trace = beams.Traces.Single(t => t.Segments.Count > 0 &&
                    Vector3.Distance(t.Segments[0].From, origin) < .001f);
                var prism = beams.transform.Find($"LightBeam_{spot.Id}_0");
                Assert.IsNotNull(prism);
                Assert.Less(Vector3.Distance(prism.TransformPoint(Vector3.back * .5f), lamp.transform.position), .001f);
                Assert.Less(Vector3.Distance(prism.TransformPoint(Vector3.forward * .5f), trace.Segments[0].To), .001f);
            }
        }

        [UnityTest]
        public IEnumerator Stalls_OneBackPerSeatWithTheTreadIntact()
        {
            yield return LoadAndSettle();
            var room = Graph.Rooms.Single(r => r.RoomId == "Room_STALLS");
            var boxes = room.GetComponentsInChildren<BoxCollider>(true);
            var rows = boxes.Where(b => b.name.StartsWith("Fixture_Row")).ToArray();
            var backs = boxes.Where(b => b.name.StartsWith("SeatBack_")).ToArray();
            Assert.AreEqual(20, rows.Length);
            Assert.AreEqual(200, backs.Length);
            foreach (var row in rows)
            {
                var near = backs.Where(b => row.bounds.Contains(new Vector3(
                    b.bounds.center.x, row.bounds.center.y, b.bounds.center.z))).OrderBy(b => b.bounds.center.x).ToArray();
                Assert.AreEqual(10, near.Length, row.name);
                for (int i = 0; i < near.Length; i++)
                {
                    var back = near[i].bounds;
                    Assert.AreEqual(row.bounds.max.y, back.min.y, .002f);
                    Assert.AreEqual(.394f, back.size.y, .005f);
                    if (i > 0) Assert.Less(near[i-1].bounds.max.x, back.min.x);
                }
            }
        }

        [UnityTest]
        public IEnumerator Box13_LightsTheScoreWithoutMovingTheHitOrSwitchingOffTheGallery()
        {
            yield return LoadAndSettle();
            var spots = Object.FindObjectsByType<FollowSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var gallery = spots.Single(s => s.Id == A.GallerySpot);
            var box = spots.Single(s => s.Id == "Spot_13");
            var desk = box.GetComponentInChildren<Light>(true);
            var sill = gallery.GetComponentInChildren<Light>(true);
            var beams = Object.FindAnyObjectByType<LightBeamSystem>();
            var slot = Object.FindObjectsByType<ItemSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(s => s.name == "ItemSlot_Seat_13");
            gallery.SetAim(0);
            foreach (int aim in new[] { 0, 1, 2, 3, 0 })
            {
                box.SetAim(aim);
                beams.Recompute(true);
                Assert.IsTrue(sill.enabled);
                Assert.AreEqual(aim == 0, desk.enabled, $"Desk light at aim {aim}");
                if (aim != 0) continue;
                Assert.IsTrue(box.TryGetBeam(out var origin, out _, out _));
                var trace = beams.Traces.Single(t => t.Segments.Count > 0 &&
                    Vector3.Distance(t.Segments[0].From, origin) < .001f);
                Assert.AreEqual(slot.GetComponent<Collider>().bounds.max.y, trace.Segments[0].To.y, .001f);
                var shaft = beams.transform.Find($"LightBeam_{box.Id}_0");
                Assert.AreEqual(slot.transform.position.y, shaft.TransformPoint(Vector3.forward * .5f).y, .001f);
            }
        }

        [UnityTest]
        public IEnumerator Box02_SeesTheConnectedDoorAcrossThePartition()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(-9.62f, 3.23f, 24.95f), Quaternion.identity);
            Camera.SetPitch(0);
            var views = Object.FindAnyObjectByType<MembraneThroughView>();
            yield return WaitUntil(() => views.HasViewFor("Socket_L03_N"), 10f);
            Assert.IsTrue(views.HasViewFor("Socket_L03_N"));
            Assert.AreEqual("Room_LOGE02", Graph.PlayerRoom.RoomId);
        }

        [UnityTest]
        public IEnumerator OperaSillsAndVanity_UseTheOpeningAndPaneBounds()
        {
            yield return LoadAndSettle();
            var corridor = Graph.Rooms.Single(r => r.RoomId == "Room_LCORR1");
            foreach (var door in corridor.Doors)
            {
                var sill = door.socket.Find("OperaThreshold");
                Assert.IsNotNull(sill, door.socketId);
                Assert.IsNull(sill.GetComponent<Collider>());
                Assert.AreEqual(door.width, sill.localScale.x, .001f);
                Assert.AreEqual(corridor.WallThickness, sill.localScale.z, .001f);
            }
            var green = Graph.Rooms.Single(r => r.RoomId == "Room_GREEN");
            var mirror = green.GetComponentInChildren<PlanarMirror>(true);
            Assert.IsNotNull(mirror);
            var point = green.transform.InverseTransformPoint(mirror.PlanePoint);
            Assert.Less((point - new Vector3(-.89f, 1.485f, 2.398f)).magnitude, .005f);
            Assert.Greater(Vector3.Dot(mirror.PlaneNormal, -green.transform.forward), .999f);
            Assert.Less((mirror.Pane.bounds.size - new Vector3(.91f, 1.079f, 0)).magnitude, .005f);
            Assert.IsNull(mirror.GetComponent<Collider>());
        }

        [UnityTest]
        public IEnumerator FixedDoorTrim_SharesOneFinish_WithoutChangingStageOrReconnectableDoors()
        {
            yield return LoadAndSettle();
            var graph = Graph;
            var finish = graph.FrameRenderers(A.StallsDoor).First().sharedMaterials;
            Assert.AreEqual(3, finish.Length);
            Assert.AreNotEqual(graph.FrameRenderers(A.MezzRed).First().sharedMaterial, finish[0]);
            foreach (var door in graph.Layout.rooms.SelectMany(r => r.doors))
            {
                var frame = graph.FrameRenderers(door.socketId);
                if (!door.IsFixed)
                {
                    Assert.IsFalse(frame.Any(r => r.sharedMaterial == finish[0]), door.socketId);
                    continue;
                }
                Assert.AreEqual(door.IsHatch ? 4 : 3, frame.Length, door.socketId);
                foreach (Renderer part in frame)
                {
                    CollectionAssert.AreEqual(finish, part.sharedMaterials, part.name);
                    var bounds = part.GetComponent<MeshFilter>().sharedMesh.bounds;
                    Assert.Less(bounds.center.magnitude, .0001f, part.name);
                    Assert.Less((bounds.size - Vector3.one).magnitude, .0001f, part.name);
                    Assert.IsNull(part.GetComponent<Collider>(), part.name);
                }
            }
        }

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
            for (int west = 1; west <= 6; west++)
                for (int east = 7; east <= 12; east++)
                {
                    CollectionAssert.Contains(cull.SetOf($"Room_LOGE{west:00}"), $"Room_LOGE{east:00}");
                    CollectionAssert.Contains(cull.SetOf($"Room_LOGE{east:00}"), $"Room_LOGE{west:00}");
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
