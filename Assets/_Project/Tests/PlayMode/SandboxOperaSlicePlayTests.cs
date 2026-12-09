using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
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
    /// moon (amber lights the badge instead), each of the spot's four aims lands where it should, Undo of a GO, Reset.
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
            yield return null;
            Assert.IsFalse(Object.FindObjectsByType<CueDoorHint>(FindObjectsSortMode.None).Single(h => h.SocketId == A.Painted).OutlineVisible,
                "batch 1: the real frame is there, the outline hides");
            Assert.AreEqual(CueGoRejection.NoChange, Q.Go("Go_Desk"));
            Assert.AreEqual(UiText.Get("toast.cueNoChange"), Hud.ToastText);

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
            Assert.AreEqual(4, spot.AimCount, "batch 2: rest, badge, floor, moon");
            spot.SetAim(A.AimMoon);
            LightBeamSystem beams = Object.FindAnyObjectByType<LightBeamSystem>();
            Assert.IsNotNull(beams, "a light system even without a sun");
            yield return WaitSeconds(0.4f);
            Assert.IsFalse(G.Socket(A.Painted).IsPowered, "white light: the moon wants moon blue");
            Assert.IsTrue(beams.WrongColour.Contains(A.Sensor), "the white beam hits the moon");

            Put(A.GelAmber, A.GelPort);
            yield return WaitSeconds(0.4f);
            Assert.IsFalse(G.Socket(A.Painted).IsPowered, "amber does not light it");
            Assert.IsTrue(beams.WrongColour.Contains(A.Sensor));
            Assert.IsTrue(SensorById(A.Sensor).WrongColourHit, "the moon flashes: wrong colour");

            // batch 2: amber is the badge's colour
            spot.SetAim(A.AimBadge);
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(SensorById(A.Badge).IsActive, "amber on the proscenium badge lights it");
            Assert.IsFalse(beams.WrongColour.Contains(A.Badge));
            Assert.IsFalse(SensorById(A.Sensor).WrongColourHit, "the moon no longer flashes");
            Assert.IsFalse(G.Socket(A.Painted).IsPowered, "the badge powers nothing in the slice");

            Assert.IsTrue(C.Take(A.GelAmber));
            Assert.IsTrue(C.Place(A.Rack2));
            Put(A.GelMoon, A.GelPort);
            yield return WaitSeconds(0.4f);
            Assert.IsFalse(SensorById(A.Badge).IsActive, "moon blue does not light the badge");
            Assert.IsTrue(SensorById(A.Badge).WrongColourHit, "the badge flashes: wrong colour");

            spot.SetAim(A.AimMoon);
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(G.Socket(A.Painted).IsPowered, "moon blue lights the moon: the painted door has power");
            Assert.IsFalse(beams.WrongColour.Contains(A.Sensor));
            Assert.IsFalse(SensorById(A.Badge).IsActive);
            yield return null;
            CueDoorHint hint = Object.FindObjectsByType<CueDoorHint>(FindObjectsSortMode.None).Single(h => h.SocketId == A.Painted);
            Assert.IsTrue(hint.Powered, "batch 1: the outline on the north wall lights with the power");
            Assert.IsTrue(hint.OutlineVisible, "still wall: the outline shows where the door will be");

            spot.SetAim(A.AimRest);
            yield return WaitSeconds(0.4f);
            Assert.IsFalse(G.Socket(A.Painted).IsPowered, "turned away: dark again");
        }

        /// <summary>
        /// Batch 2: each of the spot's four aims really goes out through the box window and the stage window (or onto
        /// the shelf; white light, no gel): rest ends on the Moon page's shelf in box 13; badge hits the badge sensor on the stage's south
        /// wall; floor ends on the stage floor and hits no sensor; moon hits the moon sensor.
        /// </summary>
        [UnityTest]
        public IEnumerator SpotAims_EachLandsOnItsMark()
        {
            yield return Begin();
            FollowSpot spot = A.FindSpot();
            LightBeamSystem beams = Object.FindAnyObjectByType<LightBeamSystem>();
            var expected = new (int aim, string sensor, Vector3 end, bool onStage, float tolerance)[]
            {
                (A.AimRest, null, A.RestPoint, false, 0.5f),
                (A.AimBadge, A.Badge, A.BadgePoint, true, 0.45f),
                (A.AimFloor, null, A.FloorPoint, true, 0.3f),
                (A.AimMoon, A.Sensor, A.MoonPoint, true, 0.45f),
            };
            foreach (var e in expected)
            {
                spot.SetAim(e.aim);
                yield return WaitSeconds(0.3f);
                beams.Recompute(true);
                BeamTrace trace = SpotTrace(beams, spot);
                Assert.IsNotNull(trace, $"aim {e.aim}: the spot has a beam");
                BeamSegment last = trace.Segments[trace.Segments.Count - 1];
                Assert.AreEqual(e.sensor, trace.LitSensor, $"aim {e.aim}: sensor hit (ends at {last.To} in {last.RoomId})");
                Assert.Less(Vector3.Distance(last.To, e.end), e.tolerance, $"aim {e.aim}: ends at {last.To}, expected near {e.end}");
                Assert.AreEqual(1, trace.Segments.Count, $"aim {e.aim}: straight through the windows, no door hops");
                // the box's west wall is at x 7.5 and the stage's east wall at x 7: past both windows = on the stage
                Assert.AreEqual(e.onStage, last.To.x < 7f, $"aim {e.aim}: {(e.onStage ? "out through both windows" : "stays in the box")} (ends at {last.To})");
            }
            Assert.IsFalse(G.Socket(A.Painted).IsPowered, "white light all the way round: the moon stays dark");
        }

        /// <summary>
        /// Slice fix 2026-12-08 (concept v0.2 §0 item 1): the lever stands in front of the wing's stage door, whose film
        /// shows the stage and is re-captured while the flats fly in; after the GO the painted door's film shows the foyer
        /// (its chandelier and checker floor are there), before it the door shows nothing.
        /// </summary>
        [UnityTest]
        public IEnumerator PaintedDoor_ShowsTheFoyerAfterGo_TheLeverSeesTheFlatsComeIn()
        {
            yield return Begin();
            MembraneThroughView view = Object.FindAnyObjectByType<MembraneThroughView>();
            Assert.IsNotNull(view, "the slice's films show their partner rooms (Data/Styles/GreyboxThroughView.json)");
            Transform foyer = Graph.RoomOf(A.Foyer).transform;
            Assert.IsNotNull(foyer.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "C7_Foyer_Chandelier"), "the foyer has its chandelier");
            Assert.IsNotNull(foyer.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "C7_Foyer_TilesDark"), "and its checker floor");
            Assert.IsTrue(foyer.GetComponentsInChildren<Collider>(true).All(c => !c.name.StartsWith("C7_")), "dressing only, no colliders");

            Put(A.GelMoon, A.GelPort);
            A.FindSpot().SetAim(A.AimMoon);
            yield return WaitSeconds(0.4f);
            Put(A.PageMoon, A.Cue1);
            Put(A.PageDoor, A.Cue2);

            Motor.Teleport(A.AtGo, Quaternion.Euler(0f, 45f, 0f));
            Vector3 doorCentre = Graph.FrameOf("Socket_WR_E").Center;
            Vector3 toLever = A.GoAim - A.AtGo, toDoor = doorCentre - A.AtGo;
            toLever.y = toDoor.y = 0f;
            Assert.Less(Vector3.Angle(toLever, toDoor), 30f, "facing the lever, the stage door is straight ahead");
            yield return WaitUntil(() => view.HasViewFor("Socket_WR_E"), 5f);
            Assert.IsTrue(view.HasViewFor("Socket_WR_E"), "from the lever the wing door shows the stage");
            Assert.IsFalse(view.HasViewFor(A.Painted), "before the GO the painted door shows nothing");

            int marks = view.PlatformStaleMarks, captures = view.CaptureCount;
            Assert.AreEqual(CueGoRejection.None, Q.Go("Go_Desk"));
            yield return WaitUntil(() => !Q.Busy, 15f);
            Assert.Greater(view.PlatformStaleMarks, marks + 10, "the flats keep the stage's view stale while they fly in");
            Assert.Greater(view.CaptureCount, captures + 6, "and it is re-captured during the move");
            Assert.AreEqual(A.Foyer, G.PartnerOf(A.Painted));

            Motor.Teleport(new Vector3(0f, 0f, 0f), Quaternion.identity); // 5 m in front of the painted door
            yield return WaitUntil(() => view.HasViewFor(A.Painted), 5f);
            Assert.IsTrue(view.HasViewFor(A.Painted), "after the GO the painted door shows the foyer");
        }

        /// <summary>
        /// Slice fix 2026-12-08 (concept v0.2 §0 item 2): the moon sensor is drawn as a large crescent; the spot's landing
        /// pool is large and in the gel's colour. Wrong gel on the moon: the crescent pulses (Wrong) with the amber pool
        /// inside it. Off-aim: the pool is somewhere else and the crescent stays Idle. Right gel and aim: Lit.
        /// </summary>
        [UnityTest]
        public IEnumerator MoonTarget_TellsWrongColourFromOffAim()
        {
            yield return Begin();
            SensorEmblem moon = SensorEmblem.All.SingleOrDefault(e => e.Sensor != null && e.Sensor.Id == A.Sensor);
            Assert.IsNotNull(moon, "the moon sensor is drawn as a crescent");
            Assert.IsTrue(moon.Outline.enabled && moon.Face.enabled);
            FollowSpot spot = A.FindSpot();
            LightBeamSystem beams = Object.FindAnyObjectByType<LightBeamSystem>();
            yield return null;
            Assert.AreEqual(SensorEmblem.EmblemState.Idle, moon.State);

            Put(A.GelAmber, A.GelPort);
            spot.SetAim(A.AimMoon);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(SensorEmblem.EmblemState.Wrong, moon.State, "amber on the moon: wrong colour");
            Transform pool = Pool(beams);
            Assert.IsNotNull(pool, "the beam lands in a pool of light");
            Assert.Less(Vector3.Distance(pool.position, A.MoonPoint), 0.3f, "on the moon");
            Assert.GreaterOrEqual(pool.localScale.x, 0.9f, "a pool, not a dot");
            AssertColour(LightBeamSystem.PoolColour("amber"), PoolColour(pool), "in the gel's colour");
            Vector3 local = moon.transform.InverseTransformPoint(pool.position);
            Assert.IsTrue(SensorEmblem.InCrescent(new Vector2(local.x, local.y), 1.0f, 0.75f, 1.0f), $"inside the crescent ({local})");

            Assert.IsTrue(C.Take(A.GelAmber));
            Assert.IsTrue(C.Place(A.Rack2));
            Put(A.GelMoon, A.GelPort);
            spot.SetAim(A.AimFloor);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(SensorEmblem.EmblemState.Idle, moon.State, "off aim: the crescent stays dark");
            pool = Pool(beams);
            Assert.IsNotNull(pool);
            Assert.Less(Vector3.Distance(pool.position, A.FloorPoint), 0.3f, "the pool is on the stage floor instead");
            AssertColour(LightBeamSystem.PoolColour("moonblue"), PoolColour(pool), "moon blue pool");

            spot.SetAim(A.AimMoon);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(SensorEmblem.EmblemState.Lit, moon.State, "moon blue on the moon: lit");
        }

        static Transform Pool(LightBeamSystem beams) =>
            beams.transform.Cast<Transform>().FirstOrDefault(t => t.name == $"LightBeam_{A.Spot}_Hit" && t.gameObject.activeSelf);

        static void AssertColour(Color expected, Color actual, string what)
        {
            Vector4 d = (Vector4)expected - (Vector4)actual;
            Assert.Less(d.magnitude, 0.01f, $"{what}: expected {expected}, was {actual}");
        }

        static Color PoolColour(Transform pool)
        {
            var block = new MaterialPropertyBlock();
            pool.GetComponent<Renderer>().GetPropertyBlock(block);
            return block.GetColor("_BaseColor");
        }

        static LightSensor SensorById(string id) =>
            Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None).Single(x => x.Id == id);

        static BeamTrace SpotTrace(LightBeamSystem beams, FollowSpot spot) =>
            beams.Traces.FirstOrDefault(t => t.Segments.Count > 0 && Vector3.Distance(t.Segments[0].From, spot.transform.position) < 0.6f);

        [UnityTest]
        public IEnumerator UndoGo_AndReset_RestoreTheStage()
        {
            yield return Begin();
            Put(A.GelMoon, A.GelPort);
            A.FindSpot().SetAim(A.AimMoon);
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

        /// <summary>
        /// Batch 1 (slice playtest 2026-12-08): an empty book's GO says so; an empty cue slot names itself and says what it
        /// takes; the Door page alone is refused because the painted door has not appeared; a full slot swaps (one Undo
        /// point); with a page in hand the GO lever offers "hands full" instead of a blank crosshair.
        /// </summary>
        [UnityTest]
        public IEnumerator Batch1_EmptyBook_EmptySlot_NotRevealed_Swap_HandsFull()
        {
            yield return Begin();
            Assert.AreEqual(CueGoRejection.Empty, Q.Go("Go_Desk"), "nothing in the book");
            Assert.AreEqual(UiText.Get("toast.cueEmpty"), Hud.ToastText);

            Motor.Teleport(A.AtCue1, Quaternion.Euler(0f, -90f, 0f));
            yield return WaitSeconds(0.4f);
            Assert.AreEqual("Room_WINGR", RoomName);
            yield return AimAt(A.Cue1Aim);
            var interaction = Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            Assert.IsInstanceOf<ItemSlot>(interaction.CurrentTarget, "empty-handed, the empty cue slot is offered");
            Assert.AreEqual(UiText.Get("verb.itemSlotEmpty", UiText.Get("c7.slot.cue1")), interaction.CurrentTarget.Verb);
            yield return Tap(m_Keyboard.eKey);
            yield return null;
            Assert.AreEqual(UiText.Get("toast.itemSlotWants", UiText.Get("item.kind.score")), Hud.ToastText, "says what it takes");
            Assert.IsNull(C.ItemIn(A.Cue1));
            Assert.IsFalse(C.Holding);

            Put(A.PageDoor, A.Cue1);
            Assert.AreEqual(CueGoRejection.Requires, Q.Go("Go_Desk"), "the Door page alone: the painted door is still wall");
            Assert.AreEqual(UiText.Get("toast.cueNotRevealed", UiText.Get("c7.thing.paintedDoor")), Hud.ToastText);

            Assert.IsTrue(C.Take(A.PageMoon));
            Assert.IsTrue(C.CanSwap(A.Cue1));
            Assert.AreEqual(UiText.Get("verb.itemSwap", UiText.Get("item.kind.score").ToUpperInvariant()), C.SlotView(A.Cue1).Verb);
            int depth = Puzzle.UndoDepth;
            Assert.IsTrue(C.Place(A.Cue1), "a full slot that takes the page swaps");
            Assert.AreEqual(A.PageMoon, C.ItemIn(A.Cue1));
            Assert.AreEqual(A.PageDoor, C.Held);
            Assert.AreEqual(depth + 1, Puzzle.UndoDepth);

            Motor.Teleport(A.AtGo, Quaternion.Euler(0f, 45f, 0f));
            yield return WaitSeconds(0.4f);
            yield return AimAt(A.GoAim);
            interaction.RefreshTarget();
            Assert.AreEqual(UiText.Get("verb.itemHandsFull"), interaction.CurrentTarget?.Verb, "hands full: the lever is not blank");
            int gos = Q.Gos;
            yield return Tap(m_Keyboard.eKey);
            yield return null;
            Assert.AreEqual(UiText.Get("toast.itemHandsFull"), Hud.ToastText);
            Assert.AreEqual(gos, Q.Gos, "no GO with a page in hand");
            Camera.SetPitch(0f);

            int undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(A.PageDoor, C.ItemIn(A.Cue1), "undo the swap");
            Assert.AreEqual(A.PageMoon, C.Held);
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
