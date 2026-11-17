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
    /// Chapter 4 "the school" (Level_C4_School_v0.3 §1.3): the main solution zone by zone, A (fifth floor) → B (labs)
    /// → D (shaft) → E (third floor and north wing) → D → C (lecture cube) → L (lobby). The rooms are furnished, so
    /// walking inside a room goes through <see cref="Nav"/> (a grid search over the real colliders) instead of straight
    /// lines. <see cref="StopAfter"/> ends the run with a PASS after that zone (zone tests, captures).
    /// </summary>
    public class LevelC4SchoolAutoplay : C3FAutoplay
    {
        public const string Id = "Level_C4_School";
        public override string LevelId => Id;

        /// <summary>"A", "B", "D4", "E", "D2", "C" or null (= to the exit).</summary>
        public string StopAfter { get; set; }
        /// <summary>Zone A by the line the design teaches (Zone_A §3): fold the low pair to walk into 503, find the high
        /// panel cannot be aimed from there, cut the partition from 503's side, go back and fold the high pair.</summary>
        public bool TeachingLineInA { get; set; }
        /// <summary>Zone D's honest wrong first idea (Zone_D §4 W1): link the low door to the ceiling door, walk in, fall
        /// out of the ceiling; then the right link.</summary>
        public bool WrongFirstIdeaInShaft { get; set; }
        /// <summary>Zone C: also walk back out of the back door in the start pose, and in and out of the front door once
        /// the cube is upright (every cube door that can depart, both ways).</summary>
        public bool EveryCubeDoor { get; set; }
        /// <summary>On the playground, before the goal: run and jump into each of its four edges (hedge, perimeter wall)
        /// and check the body stays on the playground.</summary>
        public bool ProbeYardEdges { get; set; }
        /// <summary>Game seconds at the end of each finished zone (for the time budget).</summary>
        public readonly List<(string zone, float seconds)> ZoneTimes = new List<(string, float)>();

        protected override IEnumerator Run()
        {
            foreach ((string zone, Func<IEnumerator> steps) in new (string, Func<IEnumerator>)[]
                     { ("A", ZoneA), ("B", ZoneB), ("E", ZoneE), ("D", ZoneD), ("C", ZoneC), ("L", ZoneL) })
            {
                Step("== zone " + zone);
                yield return steps();
                if (Passed == false) yield break;
                ZoneTimes.Add((zone, RunSeconds));
                Step($"== zone {zone} done at {RunSeconds:F1}s");
                if (StopAfter == zone) { Pass(); yield break; }
            }
            Pass();
        }

        // ------------------------------------------------------------------------------------------------ zone A

        /// <summary>Solver-shortest line (9 steps): cut the partition, see 503, fold the high pair for the light,
        /// cut the floor, drop to 403.</summary>
        IEnumerator ZoneA()
        {
            Check(InRoom("Room_501"), "starts in 501");
            if (TeachingLineInA) { yield return ZoneATeachingLine(); yield break; }
            yield return Nav(At("Room_502", 2.2f, 1.5f));
            if (Passed == false) yield break;
            Check(!m_Graph.Graph.Socket("Socket_503_fH").IsDiscovered, "503's high fold panel is not known from 502");
            yield return CutFromAim("Socket_502_cE");
            if (Passed == false) yield break;
            yield return WalkThroughCut("Socket_502_cE", "Room_503");
            if (Passed == false) yield break;
            Check(m_Graph.Graph.Socket("Socket_503_fH").IsDiscovered, "inside 503 the high panel is discovered");
            yield return WalkThroughCut("Socket_503_cW", "Room_502");
            if (Passed == false) yield break;
            yield return Nav(At("Room_502", 1.0f, -2.25f));
            if (Passed == false) yield break;
            yield return FoldFromAim("Socket_502_fH", "Socket_503_fH");
            if (Passed == false) yield break;
            yield return Nav(At("Room_502", 2.2f, 1.5f));
            if (Passed == false) yield break;
            yield return WalkThroughCut("Socket_502_cE", "Room_503");
            if (Passed == false) yield break;
            yield return Nav(At("Room_503", -0.9f, -1.6f));
            if (Passed == false) yield break;
            yield return CutFromAim("Socket_503_cF");
            if (Passed == false) yield break;
            yield return DropThroughCut("Socket_503_cF", "Room_403");
            if (Passed == false) yield break;
            Check(m_Puzzle.Cuts == 2 && m_Puzzle.Folds == 1, $"zone A used 2 cuts and 1 fold (cuts {m_Puzzle.Cuts}, folds {m_Puzzle.Folds})");
        }

        IEnumerator ZoneATeachingLine()
        {
            // from the corridor, 503's low fold panel shows through its north window
            yield return Nav(At("Room_G5", 6.25f, 0.3f));
            if (Passed == false) yield break;
            yield return DiscoverFrom(m_Motor.FeetPosition, "Socket_503_fL");
            if (Passed == false) yield break;
            Check(!m_Graph.Graph.Socket("Socket_503_fH").IsDiscovered, "the high panel behind the board is not seen from the corridor");
            yield return Nav(At("Room_502", 2.0f, -1.8f));
            if (Passed == false) yield break;
            yield return FoldFromAim("Socket_502_fL", "Socket_503_fL");
            if (Passed == false) yield break;
            yield return Cross("Socket_502_fL", "Room_503");
            if (Passed == false) yield break;
            // in 503 the high panel is known now, but the board keeps the crosshair off it
            Check(m_Graph.Graph.Socket("Socket_503_fH").IsDiscovered, "inside 503 the high panel is discovered");
            yield return Aim(m_Graph.FrameOf("Socket_503_fH").Center);
            FoldController fold = Fold;
            if (!Check(fold.Enter(), "entered FOLD in 503")) yield break;
            yield return null;
            Check(fold.AimedPanel != "Socket_503_fH", $"from where the fold lands, the crosshair cannot rest on the high panel (aimed {fold.AimedPanel})");
            fold.Exit();
            m_Camera.SetPitch(0f);
            yield return Nav(At("Room_503", -2.3f, 1.5f));
            if (Passed == false) yield break;
            yield return CutFromAim("Socket_503_cW");
            if (Passed == false) yield break;
            yield return WalkThroughCut("Socket_503_cW", "Room_502");
            if (Passed == false) yield break;
            yield return Nav(At("Room_502", 1.0f, -2.25f));
            if (Passed == false) yield break;
            yield return FoldFromAim("Socket_502_fH", "Socket_503_fH");
            if (Passed == false) yield break;
            Check(m_Graph.Graph.PartnerOf("Socket_502_fL") == null, "the low fold is replaced (one fold per zone)");
            yield return Nav(At("Room_502", 2.2f, 1.5f));
            if (Passed == false) yield break;
            yield return WalkThroughCut("Socket_502_cE", "Room_503");
            if (Passed == false) yield break;
            yield return Nav(At("Room_503", -0.9f, -1.6f));
            if (Passed == false) yield break;
            yield return CutFromAim("Socket_503_cF");
            if (Passed == false) yield break;
            yield return DropThroughCut("Socket_503_cF", "Room_403");
            if (Passed == false) yield break;
            Check(m_Puzzle.Cuts == 2 && m_Puzzle.Folds == 2, $"teaching line: 2 cuts and 2 folds (cuts {m_Puzzle.Cuts}, folds {m_Puzzle.Folds})");
        }

        // ------------------------------------------------------------------------------------------------ zone B

        /// <summary>Zone_B §3: the light opens the doors through 402's sensor, the 401 box takes over on its plate,
        /// then the light goes on down through 404 and the corridor door stays open.</summary>
        IEnumerator ZoneB()
        {
            Check(!m_Graph.Graph.IsPowered("Socket_403_n"), "403's corridor door starts closed");
            yield return Nav(At("Room_404", -2.6f, 2.0f));
            if (Passed == false) yield break;
            Check(m_Graph.Graph.Socket("Socket_404_rC").IsDiscovered, "walking into 404 discovers its ceiling hatch");
            yield return Nav(At("Room_403", -2.7f, -1.2f));
            if (Passed == false) yield break;
            yield return DiscoverFrom(m_Motor.FeetPosition, "Socket_402_rC");
            if (Passed == false) yield break;
            yield return Nav(At("Room_403", -2.7f, 1.6f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_403_rF", "Socket_402_rC");
            if (Passed == false) yield break;
            yield return WaitForBeam("Sensor_402", true);
            yield return WaitForPower("Socket_403_n", true);
            yield return WaitForPower("Socket_401_e", true);
            if (Passed == false) yield break;
            yield return Door("Socket_403_n", "Room_G4");
            if (Passed == false) yield break;
            yield return Door("Socket_402_w", "Room_401");
            if (Passed == false) yield break;
            MovableBody box = MovableBody.All.Single(b => b.Id == "Box_B401");
            yield return Nav(At("Room_401", 0.0f, -1.5f));
            if (Passed == false) yield break;
            yield return PushBoxTo(box, Vector3.left, box.transform.position + Vector3.left * 1.65f);
            if (Passed == false) yield break;
            yield return Door("Socket_401_e", "Room_402");
            if (Passed == false) yield break;
            yield return Nav(At("Room_G4", 1.75f, 0f));
            if (Passed == false) yield break;
            yield return Door("Socket_G4_s3", "Room_403");
            if (Passed == false) yield break;
            yield return Nav(At("Room_403", -2.7f, 1.6f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_403_rF", "Socket_404_rC");
            if (Passed == false) yield break;
            yield return WaitForBeam("Sensor_402", false);
            yield return WaitForPower("Socket_403_n", true);
            if (Passed == false) yield break;
            yield return Door("Socket_403_n", "Room_G4");
            if (Passed == false) yield break;
            MovableBody other = MovableBody.All.Single(b => b.Id == "Box_B404");
            Check((other.transform.position - RoomPos("Room_404") - new Vector3(-1.6f, 0f, -1.85f)).magnitude < 1.0f, "the 404 box never moved");
            yield return Nav(At("Room_G4", -15.0f, 0f));
            if (Passed == false) yield break;
            yield return Door("Socket_G4_w", "Room_Q4");
        }

        // ------------------------------------------------------------------------------------------------ zone E

        /// <summary>Zone_E §3: through the shaft to the third floor, over the bridge to the north wing, spot 304's red
        /// door through four panes, give up the bridge to get in, push the box off the grille, link the bridge back.</summary>
        IEnumerator ZoneE()
        {
            yield return Door("Socket_Q4_s", "Room_SHAFT");
            if (Passed == false) yield break;
            Check(Vector3.Dot(m_Motor.Up, Vector3.right) > 0.9f, "in the shaft the player stands on the west wall (up = +X)");
            yield return Door("Socket_SHAFT_q3", "Room_Q3");
            if (Passed == false) yield break;
            Check(Vector3.Dot(m_Motor.Up, Vector3.up) > 0.9f, "upright again in the third-floor vestibule");
            yield return Door("Socket_Q3_e", "Room_G3");
            if (Passed == false) yield break;
            Check(!m_Graph.Graph.Socket("Socket_304_r").IsDiscovered, "304's red door is unknown on the south side");
            yield return Nav(At("Room_BR3", 0f, 2.5f));
            if (Passed == false) yield break;
            Check(!m_Graph.Graph.Socket("Socket_304_r").IsDiscovered, "walking G3 and the bridge does not reveal 304's red door");
            yield return Door("Socket_BR3_rN", "Room_N3G");
            if (Passed == false) yield break;
            yield return Nav(At("Room_N3G", 9.5f, 0f));
            if (Passed == false) yield break;
            yield return DiscoverFrom(m_Motor.FeetPosition, "Socket_304_r");
            if (Passed == false) yield break;
            yield return Nav(At("Room_N3G", -10.5f, 0.8f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_N3G_rS", "Socket_304_r");
            if (Passed == false) yield break;
            Check(m_Graph.Graph.PartnerOf("Socket_BR3_rN") == null, "the bridge door is sealed by the reconnect");
            yield return Cross("Socket_N3G_rS", "Room_304");
            if (Passed == false) yield break;
            // the door is 1 m up the wall: the arrival stands on its sill, step off into the room
            yield return WalkTo(m_Motor.FeetPosition + Vector3.forward * 1.2f, 0.15f, 4f);
            yield return Until(() => m_Motor.IsGrounded && m_Motor.FeetPosition.y < RoomPos("Room_304").y + 0.1f, 3f);
            if (!Check(m_Motor.FeetPosition.y < RoomPos("Room_304").y + 0.1f, $"dropped from the sill to 304's floor (feet {m_Motor.FeetPosition})")) yield break;
            Check(BeamLowestY() > RoomPos("Room_304").y + 0.5f, $"with the box on the grille the light stops in 304 (lowest {BeamLowestY():F2})");
            MovableBody box = MovableBody.All.Single(b => b.Id == "Box_E304");
            Vector3 boxFeet = At("Room_304", 2.4375f, 1.375f);
            // off the box's centre line: the 0.6 m grille under the box is a real hole, and a body walking straight
            // over it behind the box stops there
            yield return Nav(boxFeet + Vector3.back * 1.0f + Vector3.right * 0.38f, 0.08f);
            if (Passed == false) yield break;
            yield return PushBoxTo(box, Vector3.forward, box.transform.position + Vector3.forward * 1.2f);
            if (Passed == false) yield break;
            yield return Until(() => BeamLowestY() < RoomPos("Room_304").y - 0.05f, 3f);
            Check(BeamLowestY() < RoomPos("Room_304").y - 0.05f, $"box off the grille: the light goes on down through the floor (lowest {BeamLowestY():F2})");
            Vector3 under = m_Graph.FrameOf("Socket_304_r").Center + Vector3.forward * 1.8f;
            yield return Nav(new Vector3(under.x, RoomPos("Room_304").y, under.z));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_304_r", "Socket_BR3_rN");
            if (Passed == false) yield break;
            yield return JumpThrough("Socket_304_r", "Room_BR3");
            if (Passed == false) yield break;
            yield return Nav(At("Room_G3", -15.0f, 0f));
            if (Passed == false) yield break;
            yield return Door("Socket_G3_w", "Room_Q3");
        }

        /// <summary>Lowest world y any sun beam reaches right now.</summary>
        float BeamLowestY()
        {
            LightBeamSystem beams = LightBeams();
            float y = float.MaxValue;
            if (beams != null)
                foreach (BeamTrace trace in beams.Traces)
                    foreach (BeamSegment segment in trace.Segments) y = Mathf.Min(y, segment.From.y, segment.To.y);
            return y;
        }

        IEnumerator YardEdges()
        {
            RoomShell yard = m_Graph.Rooms.Single(r => r.RoomId == "Room_YARD");
            float floor = yard.transform.position.y;
            foreach ((string edge, Vector3 start, Vector3 outward) in new[]
                     {
                         ("front hedge", new Vector3(10f, floor, -11.5f), Vector3.forward),
                         ("south wall", new Vector3(10f, floor, -36.8f), Vector3.back),
                         ("west wall", new Vector3(-41.5f, floor, -20f), Vector3.left),
                         ("east wall", new Vector3(72f, floor, -26f), Vector3.right),
                     })
            {
                yield return Nav(start, 0.3f);
                if (Passed == false) yield break;
                float end = Time.time + 2.5f, nextJump = 0f, highest = m_Motor.FeetPosition.y;
                while (Time.time < end)
                {
                    float angle = TurnToward(outward);
                    m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    if (m_Motor.IsGrounded && Time.time >= nextJump) { m_Motor.RequestJump(); nextJump = Time.time + 0.6f; }
                    highest = Mathf.Max(highest, m_Motor.FeetPosition.y);
                    yield return null;
                }
                m_Motor.ClearInput();
                yield return Until(() => m_Motor.IsGrounded, 3f);
                Check(InRoom("Room_YARD") && yard.Contains(m_Motor.transform.position) && m_Motor.FeetPosition.y < floor + 0.05f,
                    $"{edge}: run and jump at it, still on the playground (room {PlayerRoomId}, feet {m_Motor.FeetPosition}, highest {highest - floor:F2} m)");
                if (Passed == false) yield break;
            }
        }

        bool ProgressReached(string zone)
        {
            var progress = FindAnyObjectByType<ZoneProgress>();
            return progress != null && progress.LightReached(zone);
        }

        /// <summary>A wall door with a sill up to 1 m: run at it and jump in.</summary>
        IEnumerator JumpThrough(string source, string room)
        {
            DoorFrame frame = m_Graph.FrameOf(source);
            if (!Check(frame.Class == DoorClass.LowWall && m_Graph.IsTraversable(source), $"{source} can depart ({frame.Class})")) yield break;
            int before = m_Traversal.TraversalCount;
            m_Camera.SetPitch(0f);
            float end = Time.time + 10f, nextJump = 0f;
            while (m_Traversal.TraversalCount == before && Time.time < end)
            {
                if (m_Traversal.IsTransitioning) m_Motor.ClearInput();
                else
                {
                    Vector3 to = Vector3.ProjectOnPlane(frame.Center + frame.Normal * 2f - m_Motor.FeetPosition, m_Motor.Up);
                    float angle = TurnToward(to);
                    m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    if (Mathf.Abs(angle) < 10f && m_Motor.IsGrounded && Time.time >= nextJump
                        && Vector3.Dot(frame.Center - m_Motor.FeetPosition, frame.Normal) < 1.0f)
                    { m_Motor.RequestJump(); nextJump = Time.time + 0.75f; }
                }
                yield return null;
            }
            m_Motor.ClearInput();
            yield return Until(() => m_Traversal.TraversalCount > before && !m_Traversal.IsTransitioning && InRoom(room) && m_Motor.IsGrounded, 5f);
            Check(m_Traversal.TraversalCount == before + 1 && InRoom(room) && m_Motor.IsGrounded,
                $"{source} jumped through once into {room} (count {m_Traversal.TraversalCount - before}, room {PlayerRoomId}, feet {m_Motor.FeetPosition})");
        }

        // ------------------------------------------------------------------------------------------------ zone D

        /// <summary>Zone_D §3: in the shaft, see the second-floor vestibule's red door through the glass and link the
        /// door at your feet to it (the ceiling door that led there goes grey).</summary>
        IEnumerator ZoneD()
        {
            yield return Door("Socket_Q3_s", "Room_SHAFT");
            if (Passed == false) yield break;
            Check(!m_Graph.Graph.Socket("Socket_Q2_r").IsDiscovered, "the second-floor vestibule's red door is not known yet");
            Check(m_Graph.Graph.PartnerOf("Socket_SHAFT_r2") == null, "the shaft's low red door starts sealed");
            Vector3 stand = new Vector3(RoomPos("Room_SHAFT").x - 2f, 5.25f, 2.2f);
            yield return Nav(stand);
            if (Passed == false) yield break;
            yield return DiscoverFrom(m_Motor.FeetPosition, "Socket_Q2_r");
            if (Passed == false) yield break;
            if (WrongFirstIdeaInShaft)
            {
                yield return ConnectFromAim("Socket_SHAFT_r2", "Socket_SHAFT_c2");
                if (Passed == false) yield break;
                Check(m_Graph.Graph.PartnerOf("Socket_Q2_r") == null, "W1: the vestibule's door went grey");
                yield return Cross("Socket_SHAFT_r2", "Room_SHAFT");
                if (Passed == false) yield break;
                Check(Vector3.Dot(m_Motor.Up, Vector3.right) > 0.9f && m_Motor.IsGrounded, "W1: fell out of the ceiling door back onto the shaft's floor");
                yield return Nav(stand);
                if (Passed == false) yield break;
            }
            yield return ConnectFromAim("Socket_SHAFT_r2", "Socket_Q2_r");
            if (Passed == false) yield break;
            Check(m_Graph.Graph.PartnerOf("Socket_SHAFT_c2") == null, "the ceiling door lost its link (replace semantics)");
            int seamless = m_Traversal.SeamlessPassCount;
            yield return Door("Socket_SHAFT_r2", "Room_Q2");
            if (Passed == false) yield break;
            Check(m_Traversal.SeamlessPassCount == seamless + 1, "shaft → vestibule through the red pair is seamless");
            yield return Door("Socket_Q2_e", "Room_G2");
        }

        // ------------------------------------------------------------------------------------------------ zone C

        /// <summary>Zone_C §3: in by the back door, Z− then X+ (the only two-turn order), out by the front door.</summary>
        IEnumerator ZoneC()
        {
            RoomShell cube = m_Graph.Rooms.Single(r => r.RoomId == "Room_LT");
            Check(cube.Pose != RoomPose.Identity, "the lecture cube starts turned");
            Check(!ProgressReached("L"), "no light in the lobby before the cube is turned");
            // 0.25 m behind G2's wall is the cube's shell: the body is stopped 1.5 cm past the door plane (walked at full speed)
            yield return Door("Socket_G2_lt", "Room_LT");
            if (Passed == false) yield break;
            if (EveryCubeDoor)
            {
                yield return Door("Socket_LT_u", "Room_G2");
                if (Passed == false) yield break;
                yield return Door("Socket_G2_lt", "Room_LT");
                if (Passed == false) yield break;
            }
            Vector3 safe = cube.PivotWorld + Vector3.down * (cube.PivotWorld.y - m_Motor.FeetPosition.y);
            yield return RotateAbout(RotationAxis.Z, -1, safe);
            if (Passed == false) yield break;
            Check(m_Graph.FrameOf("Socket_LT_u").Class != DoorClass.LowWall && m_Graph.FrameOf("Socket_LT_f").Class != DoorClass.LowWall,
                "after Z− neither door can be walked");
            yield return RotateAbout(RotationAxis.X, +1, safe);
            if (Passed == false) yield break;
            MovableBody above = MovableBody.All.Single(b => b.Id == "Box_E304");
            Check(above.Room != null && above.Room.RoomId == "Room_304" && above.transform.position.y > RoomPos("Room_304").y,
                $"the box in 304, right above the turning cube, stays in 304 (at {above.transform.position}, room {above.Room?.RoomId})");
            Check(cube.Pose == RoomPose.Identity, $"two turns bring the cube upright (pose {cube.Pose.Index})");
            yield return Until(() => ProgressReached("L"), 3f);
            Check(ProgressReached("L"), "upright: the light crosses the cube into the lobby (progress lamp L)");
            yield return WalkOut("Socket_LT_f", "Room_G1");
            if (Passed == false) yield break;
            if (EveryCubeDoor)
            {
                yield return WalkOut("Socket_G1_lt", "Room_LT");
                if (Passed == false) yield break;
                yield return WalkOut("Socket_LT_f", "Room_G1");
            }
        }

        // ------------------------------------------------------------------------------------------------ zone L

        IEnumerator ZoneL()
        {
            yield return Nav(At("Room_LOBBY", -4.0f, 5.0f));
            if (Passed == false) yield break;
            yield return WaitForBeam("Sensor_LOBBY", true);
            yield return WaitForPower("Socket_LOBBY_x", true);
            if (Passed == false) yield break;
            if (StopAfter == "L") yield break;
            yield return Door("Socket_LOBBY_x", "Room_GATE");
            if (Passed == false) yield break;
            if (StopBeforeExit) yield break;
            // out of the porch's south doorway (a real opening, 0.15 m step down) onto the playground; the goal is the
            // pitch's centre circle
            yield return Nav(At("Room_GATE", 0f, -3.5f));
            if (Passed == false) yield break;
            if (!Check(InRoom("Room_YARD"), $"out on the playground (in {PlayerRoomId}, feet {m_Motor.FeetPosition})")) yield break;
            if (ProbeYardEdges)
            {
                yield return YardEdges();
                if (Passed == false) yield break;
            }
            GoalZone goal = m_Puzzle.Goals.Count > 0 ? m_Puzzle.Goals[0] : null;
            if (!Check(goal != null, "level has a goal")) yield break;
            yield return Nav(goal.transform.position, 0.4f);
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
        }

        /// <summary>
        /// Through a connected wall door and on until the body is inside <paramref name="room"/>: the cube's front door
        /// lands in the 0.25 m of G1's wall, where stopping at once would leave the body between two rooms.
        /// </summary>
        IEnumerator WalkOut(string source, string room)
        {
            DoorFrame frame = m_Graph.FrameOf(source);
            if (!Check(frame.Class == DoorClass.LowWall && m_Graph.IsTraversable(source), $"{source} can depart ({frame.Class})")) yield break;
            Vector3 approach = frame.Center - frame.Normal * 1.5f;
            yield return Nav(approach - m_Motor.Up * Vector3.Dot(approach - m_Motor.FeetPosition, m_Motor.Up));
            if (Passed == false) yield break;
            int before = m_Traversal.TraversalCount;
            Vector3 heading = frame.Normal;
            float end = Time.time + 8f;
            while (Time.time < end && !(m_Traversal.TraversalCount > before && InRoom(room) && !m_Traversal.IsTransitioning))
            {
                if (m_Traversal.TraversalCount == before)
                    heading = Vector3.ProjectOnPlane(frame.Center + frame.Normal * 2f - m_Motor.FeetPosition, m_Motor.Up);
                else heading = m_Camera.transform.forward;
                float angle = TurnToward(Vector3.ProjectOnPlane(heading, m_Motor.Up));
                m_Motor.MoveInput = Mathf.Abs(angle) > 30f ? Vector2.zero : Vector2.up;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Motor.IsGrounded, 3f);
            Check(m_Traversal.TraversalCount == before + 1 && InRoom(room) && m_Motor.IsGrounded,
                $"{source} walked out into {room} (count {m_Traversal.TraversalCount - before}, room {PlayerRoomId}, feet {m_Motor.FeetPosition})");
        }

        /// <summary>Walks (around furniture) to the front of a connected door and through it.</summary>
        protected IEnumerator Door(string source, string room)
        {
            DoorFrame frame = m_Graph.FrameOf(source);
            if (frame.Class == DoorClass.LowWall)
            {
                Vector3 approach = frame.Center - frame.Normal * 1.5f;
                approach += m_Motor.Up * Vector3.Dot(frame.FloorPoint - approach, m_Motor.Up);
                yield return Nav(approach);
                if (Passed == false) yield break;
            }
            yield return Cross(source, room);
        }

        // ------------------------------------------------------------------------------------------- navigation

        const float Cell = 0.2f;
        static readonly Collider[] s_Hits = new Collider[16];

        /// <summary>
        /// Walks to <paramref name="feet"/> around furniture: A* over a 0.2 m grid in the plane across the player's up,
        /// a cell being free when the player's capsule fits there (real colliders, boxes included) and there is floor
        /// under it. Stays on the level the player stands on.
        /// </summary>
        protected IEnumerator Nav(Vector3 feet, float tolerance = 0.12f)
        {
            m_Camera.SetPitch(0f);
            List<Vector3> path = PlanPath(feet, out string problem);
            if (!Check(path != null, $"path from {m_Motor.FeetPosition} ({PlayerRoomId}) to {feet}: {problem}")) yield break;
            for (int i = 0; i < path.Count; i++)
            {
                bool last = i == path.Count - 1;
                float leg = Vector3.ProjectOnPlane(path[i] - m_Motor.FeetPosition, m_Motor.Up).magnitude;
                yield return WalkTo(path[i], last ? tolerance : 0.18f, Mathf.Max(10f, leg / 3f));   // 4 m/s walking
            }
            Vector3 miss = Vector3.ProjectOnPlane(path[path.Count - 1] - m_Motor.FeetPosition, m_Motor.Up);
            Check(miss.magnitude < tolerance + 0.2f, $"walked to {feet} (at {m_Motor.FeetPosition}, room {PlayerRoomId})");
        }

        List<Vector3> PlanPath(Vector3 target, out string problem)
        {
            problem = null;
            Vector3 up = m_Motor.Up, origin = m_Motor.FeetPosition;
            Vector3 a = Mathf.Abs(up.x) > 0.5f ? Vector3.forward : Vector3.right;
            Vector3 b = Vector3.Cross(up, a).normalized;
            var capsule = m_Motor.GetComponent<CapsuleCollider>();
            float r = capsule.radius, h = capsule.height;
            var free = new Dictionary<(int, int), bool>();
            Vector3 P((int i, int j) c) => origin + a * (c.Item1 * Cell) + b * (c.Item2 * Cell);
            bool Free((int, int) c)
            {
                if (free.TryGetValue(c, out bool f)) return f;
                Vector3 p = P(c);
                f = Physics.Raycast(p + up * 0.45f, -up, 1.0f, ~0, QueryTriggerInteraction.Ignore);
                if (f)
                {
                    int n = Physics.OverlapCapsuleNonAlloc(p + up * (r + 0.34f), p + up * (h - r - 0.02f), r + 0.03f, s_Hits, ~0,
                        QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n && f; k++)
                        if (s_Hits[k] != capsule && !s_Hits[k].transform.IsChildOf(m_Motor.transform)) f = false;
                }
                free[c] = f;
                return f;
            }
            Vector3 d = target - origin;
            var goal = (Mathf.RoundToInt(Vector3.Dot(d, a) / Cell), Mathf.RoundToInt(Vector3.Dot(d, b) / Cell));
            if (!Free(goal))
            {
                // nearest free cell within 1 m of the requested point
                (int, int)? best = null;
                float bestD = float.MaxValue;
                for (int di = -5; di <= 5; di++)
                    for (int dj = -5; dj <= 5; dj++)
                    {
                        var c = (goal.Item1 + di, goal.Item2 + dj);
                        float dd = di * di + dj * dj;
                        if (dd < bestD && Free(c)) { best = c; bestD = dd; }
                    }
                if (best == null) { problem = "no free cell near the target"; return null; }
                goal = best.Value;
            }
            var start = (0, 0);
            var open = new SortedSet<(float f, int i, int j)>();
            var g = new Dictionary<(int, int), float> { [start] = 0f };
            var from = new Dictionary<(int, int), (int, int)>();
            float H((int, int) c) => Mathf.Sqrt((c.Item1 - goal.Item1) * (c.Item1 - goal.Item1) + (c.Item2 - goal.Item2) * (c.Item2 - goal.Item2));
            open.Add((H(start), 0, 0));
            int expanded = 0;
            bool found = false;
            while (open.Count > 0 && expanded++ < 60000)
            {
                var top = open.Min;
                open.Remove(top);
                var c = (top.i, top.j);
                if (c == goal) { found = true; break; }
                float gc = g[c];
                for (int di = -1; di <= 1; di++)
                    for (int dj = -1; dj <= 1; dj++)
                    {
                        if (di == 0 && dj == 0) continue;
                        var nb = (c.Item1 + di, c.Item2 + dj);
                        if (!Free(nb)) continue;
                        if (di != 0 && dj != 0 && (!Free((c.Item1 + di, c.Item2)) || !Free((c.Item1, c.Item2 + dj)))) continue;
                        float ng = gc + (di != 0 && dj != 0 ? 1.4142f : 1f);
                        if (g.TryGetValue(nb, out float old) && old <= ng) continue;
                        g[nb] = ng;
                        from[nb] = c;
                        open.Add((ng + H(nb), nb.Item1, nb.Item2));
                    }
            }
            if (!found) { problem = $"no route ({expanded} cells searched)"; return null; }
            var cells = new List<(int, int)> { goal };
            while (cells[cells.Count - 1] != start) cells.Add(from[cells[cells.Count - 1]]);
            cells.Reverse();
            // string-pull: keep a waypoint only where the straight line from the last kept one is not free
            bool Clear((int, int) p, (int, int) q)
            {
                int steps = Mathf.Max(Mathf.Abs(q.Item1 - p.Item1), Mathf.Abs(q.Item2 - p.Item2)) * 2;
                for (int s = 1; s < steps; s++)
                {
                    float t = s / (float)steps;
                    float x = Mathf.Lerp(p.Item1, q.Item1, t), y = Mathf.Lerp(p.Item2, q.Item2, t);
                    if (!Free((Mathf.FloorToInt(x), Mathf.FloorToInt(y))) || !Free((Mathf.CeilToInt(x), Mathf.CeilToInt(y)))
                        || !Free((Mathf.FloorToInt(x), Mathf.CeilToInt(y))) || !Free((Mathf.CeilToInt(x), Mathf.FloorToInt(y)))) return false;
                }
                return true;
            }
            var path = new List<Vector3>();
            int anchor = 0;
            for (int i = 2; i < cells.Count; i++)
                if (!Clear(cells[anchor], cells[i])) { path.Add(P(cells[i - 1])); anchor = i - 1; }
            // end on the requested point when its own cell was free, else on the cell centre
            Vector3 end = P(goal);
            Vector3 exact = origin + Vector3.ProjectOnPlane(target - origin, up);
            path.Add((exact - end).magnitude < Cell ? exact : end);
            return path;
        }
    }
}
