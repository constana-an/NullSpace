using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 6 「雪宿」 (<c>Level_C6_SnowInn</c>, Documentation/GDD/c6/zones/Act{1,2,3}_*.md): the main line through the
    /// three acts, driven through the same components a player uses (no side quests: they are proved by their own tests).
    /// <list type="bullet">
    /// <item><c>A1</c> dusk (Act1 §3): steps → gate → yard → standing door front → hall; CONNECT HALL_02 → YARD_W; push the
    /// box onto the ice: it slides out of YARD_W, through the standing door's back into the lane and onto Plate_LANE (the
    /// exit's power); out through the front, north to the pond, valve (B fills), deck → float → gallery → POND_UP → night.</item>
    /// <item><c>A2</c> night (Act2 §3.1, the solver's direct send, no ice loop): over the frozen pool B to the bath gate
    /// (BATHG_01 discovered), back to the lane, box east through the delivery hatch LANE_02 into the flip room; up to the
    /// courtyard, CONNECT the second standing door's front → COURT_N (the same courtyard beyond the snow wall), through it,
    /// into the flip room; box to the middle, ROTATE +90 (the iced north wall is the floor), push it north out of FLIP_H onto
    /// the courtyard lane, ROTATE back, out, through COURT_N to the front side; CONNECT the front → BATHG_01, push the box
    /// east: it slides into the bath gate's tray (the exit's power); through the plate-powered staff passage COURT_STAFF → BATHG_STAFF to the bath gate → BATHG_X → dawn.</item>
    /// <item><c>A3</c> dawn (Act3 §3.1): bath → service corridor → the pond (B full, A empty, inlet open); float → gallery,
    /// close the inlet; valve (A fills); the calm A shows the gate's back (LEDGE_01) in its reflection; CONNECT the drowned
    /// hatch POND_H → LEDGE_01; valve again (A drains); down the hatch, out of the gate's back onto the ledge, down the
    /// back-mountain stairs to the walk-out goal.</item>
    /// </list>
    /// </summary>
    public partial class LevelC6SnowInnAutoplay : NavAutoplay
    {
        public const string Id = "Level_C6_SnowInn";
        public override string LevelId => Id;
        public override float TimeoutSeconds => 900f;

        public static readonly string[] Segments = { "A1", "A2", "A3" };

        /// <summary>Start at this act (its start checkpoint, through the act switch) instead of the spawn. Null = from dusk.</summary>
        public string StartAt { get; set; }
        /// <summary>Ends the run with a PASS after this segment (null = to the goal).</summary>
        public string StopAfter { get; set; }
        /// <summary>Game seconds at the end of each finished segment.</summary>
        public readonly List<(string segment, float seconds)> SegmentTimes = new List<(string, float)>();

        public const string Box = "Box_1", PoolA = "Pool_A", PoolB = "Pool_B", Valve = "Valve_POND", Inlet = "Inlet_A";

        protected RoomGraph G => m_Graph.Graph;
        protected static MovableBody BoxBody => MovableBody.All.FirstOrDefault(b => b != null && b.Id == Box);
        ActDirector Acts => ActDirector.Active;

        /// <summary>World point from a room-local point (room origin = floor top centre; the rooms used here never turn
        /// except Room_FLIP, whose shell keeps its origin).</summary>
        /// <summary>Room-local point in the room's initial pose (layout position: FLIP's root moves when it turns).</summary>
        protected Vector3 W(string roomId, float x, float y, float z) => m_Graph.Layout.Room(roomId).position + new Vector3(x, y, z);

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            if (!Check(Acts != null, "level has the act director")) yield break;
            if (Side != null)
            {
                yield return RunSide();
                if (!Passed.HasValue) Pass();
                yield break;
            }
            int first = 0;
            if (StartAt != null)
            {
                first = Array.IndexOf(Segments, StartAt);
                if (!Check(first >= 0, "known start segment " + StartAt)) yield break;
                if (first > 0)
                {
                    yield return SwitchTo(first);
                    if (Passed == false) yield break;
                }
            }
            var steps = new Dictionary<string, Func<IEnumerator>> { ["A1"] = SegA1, ["A2"] = SegA2, ["A3"] = SegA3 };
            for (int i = first; i < Segments.Length; i++)
            {
                string seg = Segments[i];
                Step("== segment " + seg);
                yield return steps[seg]();
                if (Passed.HasValue) yield break;
                SegmentTimes.Add((seg, RunSeconds));
                Step($"== segment {seg} done at {RunSeconds:F1}s (moves {m_Puzzle.Moves})");
                if (StopAfter == seg) { Pass(); yield break; }
            }
            Pass();
        }

        /// <summary>Test aid: jump to act <paramref name="index"/>'s start through the same switch a door would queue.</summary>
        protected IEnumerator SwitchTo(int index)
        {
            string via = Acts.Layout.acts[index].startVia;
            if (!Check(m_Puzzle.RequestActSwitch(index, via), $"act switch to {index} accepted")) yield break;
            yield return WaitActStart(Acts.Layout.acts[index].id);
        }

        IEnumerator WaitActStart(string act)
        {
            yield return Until(() => Acts.CurrentId == act && m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending
                                     && m_Puzzle.FadeAlpha <= 0f, 8f);
            if (!Check(Acts.CurrentId == act, $"act {act} started (act {Acts.CurrentId})")) yield break;
            yield return Until(() => m_Motor.IsGrounded, 2f);
            yield return Wait(0.3f);
        }

        // ------------------------------------------------------------------------------------------------- act 1

        IEnumerator SegA1()
        {
            MovableBody box = BoxBody;
            WaterRules water = WaterSystem.Find()?.Rules;
            if (!Check(box != null && water != null, "box and water in the level")) yield break;
            if (!Check(Acts.CurrentId == "dusk" && InRoom("Room_GATE"), $"dusk, on the stone steps (act {Acts.CurrentId}, room {PlayerRoomId})")) yield break;

            Step("1. Through the gate front into the yard");
            yield return Cross("Socket_GATE_01", "Room_YARD");
            if (Passed == false) yield break;

            Step("2. Round to the standing door's front (east side) and into the hall");
            // South of the ice lane, then onto it between the door and the east kerbs (x 0.1 … 1.6).
            yield return Nav(W("Room_YARD", 3.5f, 0f, 0.3f), 0.3f);
            if (Passed == false) yield break;
            yield return IceWalk(W("Room_YARD", 1.0f, 0f, 2f), 0.15f);
            yield return Through(W("Room_YARD", -3f, 0f, 2f), "Room_HALL");
            if (Passed == false) yield break;

            Step("3. CONNECT HALL_02 -> YARD_W (the yard's west door)");
            yield return Nav(W("Room_HALL", -1f, 0f, 1.5f), 0.2f);
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_HALL_02", "Socket_YARD_W");
            if (Passed == false) yield break;

            Step("4. Push the box east onto the ice: out of YARD_W, through the back face, onto Plate_LANE");
            yield return Nav(W("Room_HALL", -4.0f, 0f, -2f), 0.08f);
            if (Passed == false) yield break;
            yield return PushUntilSliding(box, Vector3.right, 5f);
            if (Passed == false) yield break;
            yield return Until(() => box.Room != null && box.Room.RoomId == "Room_LANE" && !box.IsSliding && box.IsGrounded, 20f);
            if (!Check(box.Room != null && box.Room.RoomId == "Room_LANE" && !box.IsSliding,
                    $"box at rest in the lane (room {box.Room?.RoomId}, at {box.transform.position})")) yield break;
            yield return WaitForPower("Socket_POND_UP", true);
            if (Passed == false) yield break;

            Step("5. Back into the yard through the front face");
            yield return Cross("Socket_HALL_01", "Room_YARD");
            if (Passed == false) yield break;
            yield return IceStop();

            Step("6. North to the pond, turn the valve: B fills, the float rises");
            yield return Nav(W("Room_YARD", 6f, 0f, 7.5f), 0.3f);
            if (Passed == false) yield break;
            yield return Cross("Socket_YARD_N", "Room_POND");
            if (Passed == false) yield break;
            yield return TurnValve(PoolB);
            if (Passed == false) yield break;

            Step("7. Deck → float → gallery → POND_UP (night)");
            yield return UpToGallery();
            if (Passed == false) yield break;
            yield return WalkTo(W("Room_POND", 5.5f, 2.5f, 5.6f), 0.15f, 6f);
            yield return Through(W("Room_POND", 5.5f, 2.5f, 9f), "Room_UP");
            if (Passed == false) yield break;
            yield return WaitActStart("night");
        }

        // ------------------------------------------------------------------------------------------------- act 2

        IEnumerator SegA2()
        {
            MovableBody box = BoxBody;
            WaterSystem water = WaterSystem.Find();
            if (!Check(InRoom("Room_UP") && Acts.CurrentId == "night", $"night, in the upper corridor (room {PlayerRoomId})")) yield break;
            if (!Check(water.IsFrozen(PoolB), "pool B is frozen")) yield break;
            if (!Check(box.Room != null && box.Room.RoomId == "Room_LANE", $"the box waits in the lane ({box.Room?.RoomId})")) yield break;

            yield return A2BoxToCourtyard();
            if (Passed == false) yield break;

            Step("9. CONNECT the front -> BATHG_01, push the box east into the bath gate's tray");
            yield return Nav(W("Room_COURT", -2f, 0f, -7.5f), 0.2f);
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_COURT_TFF", "Socket_BATHG_01");
            if (Passed == false) yield break;
            Vector3 boxAt = box.transform.position;
            yield return Nav(new Vector3(boxAt.x - 0.95f, 0f, boxAt.z), 0.4f); // ice spur under the feet: close enough
            if (Passed == false) yield break;
            yield return PushUntilSliding(box, Vector3.right, 5f);
            if (Passed == false) yield break;
            yield return IceStop();
            yield return Until(() => box.Room != null && box.Room.RoomId == "Room_BATHG" && !box.IsSliding && box.IsGrounded, 15f);
            if (!Check(box.Room != null && box.Room.RoomId == "Room_BATHG" && !box.IsSliding,
                    $"box at rest in the bath gate (room {box.Room?.RoomId}, at {box.transform.position})")) yield break;
            yield return WaitForPower("Socket_BATHG_X", true);
            if (Passed == false) yield break;

            // Playtest 2026-12-07: the plate now also opens the staff passage COURT_STAFF → BATHG_STAFF (night only),
            // so the walk back is a few steps instead of the courtyard → corridor → pond → pool loop.
            Step("10. Staff passage COURT_STAFF → bath gate → BATHG_X (dawn)");
            yield return WaitForPower("Socket_COURT_STAFF", true);
            if (Passed == false) yield break;
            yield return Nav(W("Room_COURT", 4f, 0f, -8.5f), 0.3f);
            if (Passed == false) yield break;
            yield return Nav(W("Room_COURT", 8.5f, 0f, -7.5f), 0.3f);
            if (Passed == false) yield break;
            yield return Through(W("Room_COURT", 12f, 0f, -7.5f), "Room_BATHG");
            if (Passed == false) yield break;
            yield return Nav(W("Room_BATHG", 3.0f, 0f, 2f), 0.3f);
            if (Passed == false) yield break;
            // Arriving through BATH_01 starts dawn: the act switch fades out and puts the player on cp_a3 (in the bath).
            yield return Through(W("Room_BATHG", 8f, 0f, 2f), "Room_BATH", () => Acts.CurrentId == "dawn");
            if (Passed == false) yield break;
            yield return WaitActStart("dawn");
        }

        /// <summary>
        /// Act 2 §3.1 steps 1-8: discover the bath gate, send the box through the flip room onto the courtyard's ice
        /// lane, and come back through COURT_N to the front side (the box at rest on the lane, its loop entry). The
        /// ice-loop line (Issue #74, Act2 §3.2) branches off from this state; the main line delivers directly (step 9).
        /// </summary>
        protected IEnumerator A2BoxToCourtyard()
        {
            MovableBody box = BoxBody;

            Step("1. Over the frozen pool to the bath gate (BATHG_01 discovered), and back");
            yield return Cross("Socket_UP_01", "Room_POND");
            if (Passed == false) yield break;
            yield return DownToIce();
            if (Passed == false) yield break;
            yield return Through(W("Room_POND", 10f, 0.9f, 2.5f), "Room_BATHG");
            if (Passed == false) yield break;
            if (!Check(G.Socket("Socket_BATHG_01").IsDiscovered, "BATHG_01 discovered")) yield break;
            yield return Cross("Socket_BATHG_02", "Room_POND");
            if (Passed == false) yield break;
            yield return IceStop();

            Step("2. Pond → yard → back face → lane");
            yield return IceWalk(W("Room_POND", 6.5f, 0.9f, -1.2f), 0.3f);   // east deck
            yield return Nav(W("Room_POND", -6f, 0.9f, -5.5f), 0.3f);
            if (Passed == false) yield break;
            yield return Cross("Socket_POND_S", "Room_YARD");
            if (Passed == false) yield break;
            // From the north, west of the standing door and clear of its plane (x = 0, z 0.9..3.1): a path that crosses
            // the front face goes to the hall instead. The kerb gap for the ice lane is |x| < 1.6.
            yield return Nav(W("Room_YARD", -1.0f, 0f, 4.4f), 0.2f);
            if (Passed == false) yield break;
            yield return IceWalk(W("Room_YARD", -1.0f, 0f, 2f), 0.15f);
            yield return Through(W("Room_YARD", 3f, 0f, 2f), "Room_LANE");
            if (Passed == false) yield break;
            yield return IceStop();

            Step("3. Push the box east off the plate and through the delivery hatch LANE_02 into the flip room");
            yield return Nav(W("Room_LANE", 2.6f, 0f, 0f), 1.0f); // ice to x 3.5: the stop slides into the box (east is the push anyway)
            if (Passed == false) yield break;
            yield return PushInto(box, Vector3.right, "Room_FLIP", 15f);
            if (Passed == false) yield break;

            Step("4. Lane → yard → pond → gallery → upper corridor → courtyard");
            // The lane is ice up to its west door: walk at it and through (out of the back face, onto the yard's ice lane).
            yield return Through(W("Room_LANE", -9f, 0f, 0f), "Room_YARD");
            if (Passed == false) yield break;
            yield return Nav(W("Room_YARD", -1.0f, 0f, 4.4f), 0.3f); // off the ice lane north, clear of the door plane
            if (Passed == false) yield break;
            yield return Nav(W("Room_YARD", 6f, 0f, 7.5f), 0.3f);
            if (Passed == false) yield break;
            yield return Cross("Socket_YARD_N", "Room_POND");
            if (Passed == false) yield break;
            yield return UpToGallery();
            if (Passed == false) yield break;
            yield return WalkTo(W("Room_POND", 5.5f, 2.5f, 5.6f), 0.15f, 6f);
            yield return Through(W("Room_POND", 5.5f, 2.5f, 9f), "Room_UP");
            if (Passed == false) yield break;
            yield return Cross("Socket_UP_02", "Room_COURT");
            if (Passed == false) yield break;

            Step("5. CONNECT the standing door's front -> COURT_N, through it beyond the snow wall, into the flip room");
            yield return Nav(W("Room_COURT", 0f, 0f, -7.5f), 0.2f);
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_COURT_TFF", "Socket_COURT_N");
            if (Passed == false) yield break;
            yield return IceWalk(W("Room_COURT", 2.4f, 0f, -5f), 0.15f);
            yield return Through(W("Room_COURT", 7f, 0f, -5f), "Room_COURT", () => m_Motor.FeetPosition.z > RoomPos("Room_COURT").z + 1f);
            if (Passed == false) yield break;
            yield return Nav(W("Room_COURT", 0f, 0f, 8f), 0.3f);
            if (Passed == false) yield break;
            yield return Cross("Socket_COURT_FL", "Room_FLIP");
            if (Passed == false) yield break;

            Step("6. Box to the middle (under the iced north wall), ROTATE +90");
            if (!Check(box.Room != null && box.Room.RoomId == "Room_FLIP", $"box in the flip room ({box.Room?.RoomId})")) yield break;
            // The floor strip from FLIP_01 slid the delivered box to the middle (trailing edge at the strip's end, x = -0.5).
            yield return Until(() => box.IsGrounded && !box.IsSliding, 3f);
            Vector3 boxAt = box.transform.position;
            if (!Check(Vector3.Distance(boxAt, W("Room_FLIP", 0f, 0.5f, 0f)) < 0.15f,
                    $"box stopped in the middle, under the iced north wall (at {boxAt})")) yield break;
            yield return RotateAbout(RotationAxis.X, +1, W("Room_FLIP", 2.2f, 0f, -2.2f));
            if (Passed == false) yield break;

            Step("7. Push the box north along the ice: out of FLIP_H onto the courtyard lane");
            boxAt = box.transform.position;
            // (the room root moved with the turn: floor height from the player's feet)
            yield return IceWalk(new Vector3(boxAt.x, m_Motor.FeetPosition.y, boxAt.z - 2.2f), 0.3f); // south of it, onto the strip (Nav keeps off ice)
            yield return IceWalk(new Vector3(boxAt.x, m_Motor.FeetPosition.y, boxAt.z - 1.3f), 0.25f);
            if (Passed == false) yield break;
            yield return PushUntilSliding(box, Vector3.forward, 5f);
            if (Passed == false) yield break;
            yield return IceStop();
            yield return Until(() => box.Room != null && box.Room.RoomId == "Room_COURT" && !box.IsSliding && box.IsGrounded, 15f);
            if (!Check(box.Room != null && box.Room.RoomId == "Room_COURT" && !box.IsSliding,
                    $"box at rest in the courtyard (room {box.Room?.RoomId}, at {box.transform.position})")) yield break;

            Step("8. ROTATE back, out through FLIP_02, through COURT_N to the front side");
            yield return RotateAbout(RotationAxis.X, -1, W("Room_FLIP", 2.2f, 0f, -2.2f));
            if (Passed == false) yield break;
            yield return Cross("Socket_FLIP_02", "Room_COURT");
            if (Passed == false) yield break;
            yield return Nav(W("Room_COURT", -7.5f, 0f, 5f), 0.3f);
            if (Passed == false) yield break;
            yield return Through(W("Room_COURT", -13f, 0f, 5f), "Room_COURT", () => m_Motor.FeetPosition.z < RoomPos("Room_COURT").z - 1f);
            if (Passed == false) yield break;
            yield return IceStop();
        }

        // ------------------------------------------------------------------------------------------------- act 3

        IEnumerator SegA3()
        {
            WaterSystem water = WaterSystem.Find();
            WaterRules rules = water.Rules;
            if (!Check(InRoom("Room_BATH") && Acts.CurrentId == "dawn", $"dawn, in the bath (room {PlayerRoomId})")) yield break;
            if (!Check(!water.IsFrozen(PoolB) && rules.IsFull(PoolB) && rules.IsOpen(Inlet), "B thawed and full, inlet open")) yield break;
            if (!Check(!G.Socket("Socket_LEDGE_01").IsDiscovered, "the gate's back is not discovered")) yield break;

            Step("1. Bath → service corridor → pond (south deck)");
            yield return Cross("Socket_BATH_02", "Room_SVC");
            if (Passed == false) yield break;
            yield return Nav(W("Room_SVC", 0f, 0f, 5.5f), 0.3f);
            if (Passed == false) yield break;
            yield return Cross("Socket_SVC_02", "Room_POND");
            if (Passed == false) yield break;

            Step("2. Deck → float → gallery, close the inlet");
            yield return UpToGallery();
            if (Passed == false) yield break;
            yield return WalkTo(W("Room_POND", 4.5f, 2.5f, 6.25f), 0.25f, 5f);
            yield return WalkTo(W("Room_POND", 6.4f, 2.5f, 6.25f), 0.2f, 5f);
            yield return Use(W("Room_POND", 7.4f, 3.8f, 6.6f), "inlet");
            if (Passed == false) yield break;
            if (!Check(!rules.IsOpen(Inlet), "inlet closed")) yield break;

            Step("3. Down again, valve: A fills");
            yield return WalkTo(W("Room_POND", 4.5f, 2.5f, 6.25f), 0.25f, 5f);
            yield return WalkTo(W("Room_POND", 1.8f, 0.9f, 6.2f), 0.3f, 8f);
            yield return TurnValve(PoolA);
            if (Passed == false) yield break;

            Step("4. Calm water: the gate's back (LEDGE_01) in A's reflection");
            yield return WalkTo(W("Room_POND", -2.5f, 0.9f, 0.5f), 0.15f, 10f);
            yield return Until(() => rules.IsCalm(PoolA), 3f);
            yield return Aim(W("Room_POND", -7.05f, 0.8f, 0.5f));
            yield return Until(() => G.Socket("Socket_LEDGE_01").IsDiscovered, 2f);
            if (!Check(m_Graph.SourceOf("Socket_LEDGE_01") == DiscoverySource.Reflection,
                    $"LEDGE_01 discovered by reflection ({m_Graph.SourceOf("Socket_LEDGE_01")})")) yield break;
            m_Camera.SetPitch(0f);

            Step("5. CONNECT the drowned hatch POND_H -> LEDGE_01, then drain A");
            yield return ConnectFromAim("Socket_POND_H", "Socket_LEDGE_01");
            if (Passed == false) yield break;
            if (!Check(!m_Graph.IsTraversable("Socket_POND_H"), "linked but drowned: shut")) yield break;
            yield return TurnValve(PoolB);
            if (Passed == false) yield break;
            if (!Check(m_Graph.IsTraversable("Socket_POND_H"), "A dry: the hatch is open")) yield break;

            Step("6. Down the hatch, out of the gate's back onto the ledge");
            yield return WalkTo(W("Room_POND", -2.5f, 0.9f, 0.5f), 0.3f, 10f);
            yield return WalkTo(W("Room_POND", -5.5f, 0f, 0.5f), 0.2f, 6f, () => m_Traversal.IsTransitioning || InRoom("Room_LEDGE"));
            yield return Until(() => InRoom("Room_LEDGE") && !m_Traversal.IsTransitioning && m_Motor.IsGrounded, 4f);
            if (!Check(InRoom("Room_LEDGE"), $"on the ledge ({PlayerRoomId})")) yield break;
            yield return Wait(0.4f);

            Step("7. Down the back-mountain stairs: the walk-out goal");
            yield return Nav(W("Room_LEDGE", -0.5f, 0f, -2.5f), 0.3f);
            if (Passed == false) yield break;
            yield return Cross("Socket_LEDGE_02", "Room_DESCENT");
            if (Passed == false) yield break;
            GoalZone goal = m_Puzzle.Goals.Count > 0 ? m_Puzzle.Goals[0] : null;
            if (!Check(goal != null, "level has a goal")) yield break;
            yield return WalkTo(goal.transform.position, 0.4f, 25f, () => m_Puzzle.State != PuzzleState.Playing);
            yield return Until(() => m_Puzzle.State != PuzzleState.Playing, 3f);
            if (!Check(m_Puzzle.State == PuzzleState.Completing || m_Puzzle.IsComplete, "goal reached: level complete")) yield break;
            Check(m_Puzzle.WalkOutro, "walk-down outro");
        }

        // ------------------------------------------------------------------------------------------------- helpers

        /// <summary>Pond: deck → float (B full, or frozen at its high stop) → gallery (Act1 §2.3).</summary>
        IEnumerator UpToGallery()
        {
            // A run-up of about 1 m to the float's edge (x 3.2); a second try if the first jump meets its side.
            for (int attempt = 0; attempt < 2 && m_Motor.FeetPosition.y < 1.5f; attempt++)
            {
                yield return WalkTo(W("Room_POND", 1.9f, 0.9f, 3.1f), 0.2f, 12f);
                yield return Hop(W("Room_POND", 4.5f, 1.7f, 3.1f));
            }
            if (!Check(m_Motor.FeetPosition.y > 1.5f, $"on the float (feet {m_Motor.FeetPosition})")) yield break;
            yield return IceStop();
            yield return WalkTo(W("Room_POND", 4.5f, 1.7f, 3.8f), 0.2f, 5f);
            yield return Hop(W("Room_POND", 4.5f, 2.5f, 5.3f));
            Check(m_Motor.FeetPosition.y > 2.4f, $"on the gallery (feet {m_Motor.FeetPosition})");
        }

        /// <summary>Night pond: from the gallery down onto the frozen float and the ice by POND_E.</summary>
        IEnumerator DownToIce()
        {
            yield return WalkTo(W("Room_POND", 4.5f, 2.5f, 5.0f), 0.2f, 6f);
            yield return WalkTo(W("Room_POND", 4.5f, 1.7f, 3.2f), 0.25f, 6f);
            yield return IceWalk(W("Room_POND", 6.6f, 0.8f, 2.5f), 0.2f);
            Check(m_Motor.FeetPosition.y < 1.0f, $"on the frozen pool (feet {m_Motor.FeetPosition})");
        }

        IEnumerator TurnValve(string fills)
        {
            WaterRules rules = WaterSystem.Find().Rules;
            yield return WalkTo(W("Room_POND", 0f, 0.9f, -5.4f), 0.25f, 12f);
            yield return Use(W("Room_POND", 0f, 1.8f, -6.6f), "valve");
            if (Passed == false) yield break;
            if (!Check(rules.IsFilling(fills), $"water heads for {fills}")) yield break;
            yield return Until(() => rules.IsFull(fills) && !PlatformSystem.AnyMoving, 8f);
            Check(rules.IsFull(fills) && !PlatformSystem.AnyMoving, $"{fills} full, float at rest");
        }

        IEnumerator Use(Vector3 aim, string what)
        {
            yield return Aim(aim);
            yield return null;
            var interaction = m_Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            if (!Check(interaction.CurrentTarget != null, $"{what} in reach from {m_Motor.FeetPosition}")) yield break;
            interaction.TryInteract();
            m_Camera.SetPitch(0f);
        }

        /// <summary>A standing jump toward <paramref name="target"/>, forward held until over it and landed.</summary>
        IEnumerator Hop(Vector3 target)
        {
            float end = Time.time + 2.5f;
            bool jumped = false;
            while (Time.time < end)
            {
                Vector3 to = Vector3.ProjectOnPlane(target - m_Motor.FeetPosition, m_Motor.Up);
                float angle = TurnToward(to);
                if (jumped && to.magnitude < 0.3f) break;
                if (Mathf.Abs(angle) < 5f)
                {
                    if (!jumped) m_Motor.RequestJump();
                    jumped = true;
                    m_Motor.MoveInput = Vector2.up;
                }
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Motor.IsGrounded && m_Motor.Velocity.magnitude < 0.05f, 1.5f);
        }

        /// <summary>Walks toward a point beyond a door until the player is in <paramref name="room"/> (and
        /// <paramref name="arrived"/> holds, for a door into the same room), then stops.</summary>
        protected IEnumerator Through(Vector3 beyond, string room, Func<bool> arrived = null)
        {
            int before = m_Traversal.TraversalCount;
            float end = Time.time + 12f;
            m_Camera.SetPitch(0f);
            while (Time.time < end && !(m_Traversal.TraversalCount > before && InRoom(room) && (arrived == null || arrived())))
            {
                if (!m_Traversal.IsTransitioning && m_Traversal.TraversalCount == before)
                {
                    float angle = TurnToward(Vector3.ProjectOnPlane(beyond - m_Motor.FeetPosition, m_Motor.Up));
                    m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
                }
                else m_Motor.MoveInput = Vector2.up;
                yield return null;
            }
            float settle = Time.time + 0.5f;
            while (Time.time < settle) { m_Motor.MoveInput = Vector2.up; yield return null; }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => !m_Traversal.IsTransitioning && m_Motor.IsGrounded, 3f);
            Check(m_Traversal.TraversalCount > before && InRoom(room), $"through into {room} (in {PlayerRoomId}, feet {m_Motor.FeetPosition})");
            yield return IceStop();
        }

        /// <summary>Walks to a point on ice: target speed falls off over 2.5 m, then brakes (input held, ice accel) to rest.</summary>
        protected IEnumerator IceWalk(Vector3 target, float tolerance, float timeout = 12f)
        {
            float end = Time.time + timeout;
            m_Camera.SetPitch(0f);
            while (Time.time < end)
            {
                Vector3 to = Vector3.ProjectOnPlane(target - m_Motor.FeetPosition, m_Motor.Up);
                if (to.magnitude < tolerance) break;
                // world-space wish velocity (fraction of walking speed), fed as body-local input so no turn is needed
                Vector3 wish = to.normalized * Mathf.Clamp(to.magnitude / 2.5f, 0.15f, 1f);
                Vector3 local = m_Motor.transform.InverseTransformDirection(wish);
                m_Motor.MoveInput = new Vector2(local.x, local.z);
                TurnToward(to);
                yield return null;
            }
            yield return IceStop();
        }

        /// <summary>Brakes to rest (a tiny input keeps the ice's braking acceleration instead of its slow coast).</summary>
        IEnumerator IceStop()
        {
            float end = Time.time + 4f;
            while (Time.time < end && m_Motor.Velocity.magnitude > 0.05f)
            {
                m_Motor.MoveInput = m_Motor.OnIce ? new Vector2(0f, 0.001f) : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
        }

        /// <summary>Pushes along <paramref name="axis"/> until the box slides on its own, then lets go and brakes.</summary>
        protected IEnumerator PushUntilSliding(MovableBody box, Vector3 axis, float timeout)
        {
            float end = Time.time + timeout;
            m_Camera.SetPitch(0f);
            while (!box.IsSliding && Time.time < end)
            {
                float angle = TurnToward(axis);
                m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return IceStop();
            Check(box.IsSliding || box.Room != m_Graph.PlayerRoom, $"{box.Id} slides once on the ice (at {box.transform.position})");
        }

        /// <summary>Pushes along <paramref name="axis"/> until the box has gone through a door into <paramref name="room"/>.</summary>
        IEnumerator PushInto(MovableBody box, Vector3 axis, string room, float timeout)
        {
            float end = Time.time + timeout;
            m_Camera.SetPitch(0f);
            while ((box.Room == null || box.Room.RoomId != room) && Time.time < end)
            {
                float angle = TurnToward(axis);
                m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return IceStop();
            yield return Until(() => box.IsGrounded && !box.IsSliding, 3f);
            Check(box.Room != null && box.Room.RoomId == room, $"{box.Id} pushed into {room} (room {box.Room?.RoomId}, at {box.transform.position})");
        }
    }
}
