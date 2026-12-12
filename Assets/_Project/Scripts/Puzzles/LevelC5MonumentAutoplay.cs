using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 5 "To Newton" (Level_C5_Monument_v0.2_Master.md): the main solution from the yard to the exit, driven
    /// through the same components a player uses. Route segments (the hub's one mirror decides which wing mouth has a
    /// shadow bridge, so the hub is visited between the wings):
    /// <c>S</c> yard + stair (two alignments) → <c>HW</c> one turn, west bridge → <c>W</c> library + reading cube (three
    /// bridges, the timed one, X−, the pose figure, down with the light, home by the shortcut) → <c>HE</c> one turn →
    /// <c>E</c> pavilions (ride up, enlarge, CONNECT, box through the small doors onto the plate) → <c>HD</c> → <c>D</c>
    /// crypt (light strip, the stone down the chute, push it aside, climb the well) → <c>HN</c> one turn → <c>N</c>
    /// locks, N4 ½ → ×2, the sphere (one turn into the north-east window, oblique light strip, star-hole door, shadow
    /// bridge) → exit.
    /// Moves (M4: rotate, connect, scale, mirror turn count; alignments do not): rotations 1, connects 1, scales 7,
    /// mirror turns 5 = 14. Mirrors turn continuously (Ch5_Mirror_Continuous_Amendment): every turn grabs the crank,
    /// holds the turn key until the middle of the window the solver reports (ch5_model.mirror_windows) and lets go.
    /// </summary>
    public class LevelC5MonumentAutoplay : NavAutoplay
    {
        public const string Id = "Level_C5_Monument";
        public override string LevelId => Id;
        public override float TimeoutSeconds => 1800f;

        /// <summary>"HS" (Ch5 night §6): out through the hall's south door and back after D; a no-op without a night.</summary>
        public static readonly string[] Segments = { "S", "HW", "W", "HE", "E", "HD", "D", "HS", "HN", "N" };

        /// <summary>Ends the run with a PASS after this segment (null = to the exit); "N5" = in the sphere, right after the
        /// star-hole door is revealed (zone-reset tests).</summary>
        public string StopAfter { get; set; }
        /// <summary>
        /// Start at this segment instead of the spawn: "W", "E" or "D" put the player on the zone's checkpoint and set
        /// the hub mirror to the hour the return needs (zone tests). Null = from the spawn.
        /// </summary>
        public string StartAt { get; set; }
        /// <summary>S3: first stand on the near landing's edge and look at the well (the bridge must not appear).</summary>
        public bool WrongStandInS3 { get; set; }
        /// <summary>E4 at ×½: try to walk through the 1.1 m door into the pyramid chamber (too small for the player).</summary>
        public bool TrySmallDoorInE4 { get; set; }
        /// <summary>Climb the crypt well's 20 slabs even when the shortcut (D1_LiftB → D1_LiftT) is open.</summary>
        public bool ClimbTheWell { get; set; }
        /// <summary>Playtest 2026-12-07: line the box up this far (×1 metres, north) off the east door's line in pavilion 3,
        /// so at ×½ it overlaps the 1.1 m door's post; the door funnel must steer it through.</summary>
        public float E4BoxOffLine { get; set; }
        /// <summary>
        /// E2 / N4 at ×½: jump onto the ledge straight in front of the small door (the natural spot), first try to scale
        /// from inside the opening (refused: doorway), then scale from 1 m in front of the wall (the doorway zone scales
        /// with the room since 2026-11-24). Off: beside the door, as the main run always did.
        /// </summary>
        public bool NaturalStance { get; set; }
        /// <summary>
        /// N5 the way the design teaches (Zone_N §1.4): one turn, the straight strip, up the cenotaph (no crank there, the
        /// shadow points into the void; the stuck hint must stay quiet), back over the strip, second turn, oblique strip.
        /// </summary>
        public bool TeachingLineInN { get; set; }
        /// <summary>Game seconds at the end of each finished segment.</summary>
        public readonly List<(string segment, float seconds)> SegmentTimes = new List<(string, float)>();

        // Window middles of the continuous mirrors (0.25° scan, Zone_H / Zone_D / Zone_N reviews).
        public const float HubWest = -101.5f, HubNorth = 3.75f, HubEast = 84.75f;
        public const float CryptSlit = 177.5f;
        /// <summary>Centre of the crypt's 0.8 m slit (world x; gen_c5_monument D_SLIT): the light strip runs along it.</summary>
        protected const float SlitX = -4.6f;
        public const float SphereNorth = -6.5f, SphereNorthEast = 51.75f;

        protected MirrorSystem Mirrors => MirrorSystem.Find();

        protected static bool AtYaw(MirrorController mirror, float yaw) => Mathf.Abs(mirror.CommittedYaw - yaw) < 0.01f;
        protected AnamorphSystem Figures => AnamorphSystem.Find();
        protected RoomScaleController ScaleCtl => RoomScaleController.Find();
        protected RoomGraph G => m_Graph.Graph;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            int first = 0;
            if (StartAt != null)
            {
                first = Array.IndexOf(Segments, StartAt);
                if (!Check(first >= 0, "known start segment " + StartAt)) yield break;
                yield return StartFromCheckpoint(StartAt);
                if (Passed == false) yield break;
            }
            NavFloorMargin = 0.3f; // bridges of light / shadow: keep the whole capsule over the floor
            var steps = new Dictionary<string, Func<IEnumerator>>
            {
                ["S"] = SegS, ["HW"] = SegHW, ["W"] = SegW, ["HE"] = SegHE, ["E"] = SegE,
                ["HD"] = SegHD, ["D"] = SegD, ["HS"] = SegHS, ["HN"] = SegHN, ["N"] = SegN,
            };
            for (int i = first; i < Segments.Length; i++)
            {
                string seg = Segments[i];
                Step("== segment " + seg);
                yield return steps[seg]();
                if (Passed.HasValue) yield break; // failed, or stopped early inside the segment (StopAfter "N5")
                SegmentTimes.Add((seg, RunSeconds));
                Step($"== segment {seg} done at {RunSeconds:F1}s (falls {Mirrors.FallCount}, moves {m_Puzzle.Moves})");
                if (StopAfter == seg) { Pass(); yield break; }
            }
            Pass();
        }

        // --------------------------------------------------------------------------------------------- start

        IEnumerator StartFromCheckpoint(string segment)
        {
            (Vector3 feet, float hubYaw, int kind) = segment switch
            {
                "W" => (new Vector3(-44f, 0f, 0f), HubWest, 0),
                "E" => (new Vector3(34f, 0f, 0f), HubEast, 0),
                "D" => (new Vector3(11f, -20f, -12f), HubEast, 0),
                "N" => (Vector3.zero, 0f, -2), // already on cp_n1 (after a zone reset): nothing to set up
                _ => (Vector3.zero, 0f, -1),
            };
            if (kind == -2)
            {
                Check(InRoom("Room_N1") && m_Motor.IsGrounded, $"standing in N1 (room {PlayerRoomId})");
                yield break;
            }
            if (!Check(kind >= 0, $"segment {segment} has a checkpoint start")) yield break;
            Mirrors.Mirror("M_H").SetYawImmediate(hubYaw);
            m_Motor.Teleport(feet, Quaternion.Euler(0f, segment == "D" ? -90f : segment == "W" ? -90f : 90f, 0f));
            yield return Wait(0.5f);
            Check(m_Motor.IsGrounded, $"standing on the {segment} checkpoint ({m_Motor.FeetPosition}, room {PlayerRoomId})");
        }

        // ------------------------------------------------------------------------------------------- S (entrance)

        protected IEnumerator SegS()
        {
            Check(InRoom("Room_S1"), "starts in the yard");
            Check(G.IsConcealed("Socket_S1_1"), "the first door is a wall");
            yield return Align("F_S1");
            if (Passed == false) yield break;
            Check(!G.IsConcealed("Socket_S1_1"), "F_S1 aligned: the door is real");
            // between the left pier (x ≤ −1.15) and the low stone (x ≥ 0.3), straight north into the door
            yield return RunPath(20f, new Vector3(-0.4f, -6f, -75f));
            if (Passed == false) yield break;
            yield return Through("Socket_S1_1", "Room_S2");
            if (Passed == false) yield break;
            yield return Go("Socket_S2_2", "Room_S3");
            if (Passed == false) yield break;
            if (WrongStandInS3)
            {
                // the near landing's edge, looking straight at the well: the lines are a jumble from here
                AnamorphFigure bridge = Figures.Figure("F_S2");
                yield return RunPath(15f, new Vector3(0f, -6f, -53f), new Vector3(0f, -3f, -44.9f));
                if (Passed == false) yield break;
                yield return Aim(bridge.LookPoint);
                yield return Wait(1.5f);
                if (!Check(!bridge.IsReal, $"from the landing's edge the bridge does not close (distance {bridge.LastDistance:0.00} m)")) yield break;
                m_Camera.SetPitch(0f);
            }
            yield return Align("F_S2");
            if (Passed == false) yield break;
            yield return RunPath(20f, new Vector3(0f, -3f, -45.1f), new Vector3(0f, -3f, -39.1f), new Vector3(0f, 0f, -31.4f));
            if (Passed == false) yield break;
            yield return Go("Socket_S3_2", "Room_S4");
            if (Passed == false) yield break;
            yield return Go("Socket_S4_2", "Room_H1");
            if (Passed == false) yield break;
            Check(Mirrors.FallCount == 0, "nobody fell in the stair well");
        }

        // ------------------------------------------------------------------------------------------------ hub

        protected static readonly Vector3 IslandCrankStand = new Vector3(2.5f, 0f, -4.3f);

        protected IEnumerator ToIsland()
        {
            if (m_Motor.FeetPosition.z < -10.5f) // south platform: over the fixed stone bridge
                yield return RunPath(20f, new Vector3(0f, 0f, -11.5f), new Vector3(0f, 0f, -5.5f));
            if (Passed == false) yield break;
            yield return Nav(IslandCrankStand);
        }

        protected IEnumerator SegHW()
        {
            yield return ToIsland();
            if (Passed == false) yield break;
            MirrorController hub = Mirrors.Mirror("M_H");
            Check(AtYaw(hub, hub.InitialYaw), "the hub mirror rests where it starts (light south: the shadow on the south bridge)");
            yield return TurnMirror("M_H", "Crank_H_Island", IslandCrankStand, HubWest);
            if (Passed == false) yield break;
            yield return OverBridge(new Vector3(-13.5f, 0f, -0.5f));
            if (Passed == false) yield break;
            yield return Go("Socket_H1_W", "Room_W1");
        }

        protected IEnumerator SegHE()
        {
            yield return TurnMirror("M_H", "Crank_H_Island", IslandCrankStand, HubEast);
            if (Passed == false) yield break;
            yield return OverBridge(new Vector3(13.5f, 0f, 0.5f));
            if (Passed == false) yield break;
            yield return Go("Socket_H1_E", "Room_E1");
        }

        protected IEnumerator SegHD()
        {
            yield return RunPath(20f, new Vector3(0f, 0f, -5.5f), new Vector3(0f, 0f, -11.5f), new Vector3(11f, 0f, -13.5f));
            if (Passed == false) yield break;
            yield return Go("Socket_H1_D", "Room_D1");
        }

        /// <summary>
        /// Ch5_Night_Amendment §1 / §6: D ends in the hall through the crypt door, so the hall is night; out through
        /// <c>Socket_H1_S</c> into S4 (still night: S4 is not the hall) and straight back in = day again. Only in a level
        /// with a night (P3 gives the monument one); counts no step, par unchanged.
        /// §10 rule C: the crypt door gives night only once every <c>timeSwitch.requires.latched</c> lock is latched. A run
        /// started at a later segment (StartAt "D" with W / E not done in this run) arrives in a day hall: then this
        /// segment only checks that and does nothing else (the full run and StartAt "W" latch all three before D).
        /// </summary>
        protected IEnumerator SegHS()
        {
            if (m_Graph.Layout == null || !m_Graph.Layout.HasNight) yield break;
            PowerLatch latch = m_Graph.Latch;
            bool locksLatched = m_Graph.Layout.timeSwitch.NightAllowed(latch != null ? latch.IsLatched : (Func<string, bool>)null);
            if (!locksLatched)
            {
                Check(LevelTime.LevelCurrent == TimeOfDay.Day, "back in the hall from the crypt before every lock latched: day (rule C)");
                yield break;
            }
            if (!Check(LevelTime.LevelCurrent == TimeOfDay.Night, "back in the hall from the crypt: night")) yield break;
            int moves = m_Puzzle.Moves;
            yield return RunPath(20f, new Vector3(0f, 0f, -13.5f));
            if (Passed == false) yield break;
            yield return Go("Socket_H1_S", "Room_S4");
            if (Passed == false) yield break;
            if (!Check(LevelTime.LevelCurrent == TimeOfDay.Night, "S4 is not the hall: still night")) yield break;
            yield return Go("Socket_S4_2", "Room_H1");
            if (Passed == false) yield break;
            if (!Check(LevelTime.LevelCurrent == TimeOfDay.Day, "back in through the south door: day")) yield break;
            Check(m_Puzzle.Moves == moves, "the detour counts no step");
        }

        protected IEnumerator SegHN()
        {
            yield return ToIsland();
            if (Passed == false) yield break;
            yield return TurnMirror("M_H", "Crank_H_Island", IslandCrankStand, HubNorth);
            if (Passed == false) yield break;
            yield return OverBridge(new Vector3(0f, 0f, 12.5f));
            if (Passed == false) yield break;
            yield return Go("Socket_H1_N", "Room_N1");
        }

        /// <summary>Walks over a shadow / light bridge (grid search over the real floor colliders); nobody falls.</summary>
        protected IEnumerator OverBridge(Vector3 target)
        {
            int falls = Mirrors.FallCount;
            yield return Nav(target, 0.25f);
            if (Passed == false) yield break;
            Check(Mirrors.FallCount == falls, $"crossed to {target} without falling (falls {Mirrors.FallCount - falls})");
        }

        /// <summary>
        /// Straight along the crypt's 0.8 m slit passage (0.05 m clearance each side of the capsule): the 0.2 m nav grid
        /// rarely has a cell centre on the passage axis, so walk the line itself, as a player would.
        /// </summary>
        protected IEnumerator StraightOverBridge(Vector3 target)
        {
            int falls = Mirrors.FallCount;
            Vector3 start = m_Motor.FeetPosition;
            yield return WalkTo(target, 0.25f, 12f);
            if (Passed == false) yield break;
            Vector3 miss = Vector3.ProjectOnPlane(target - m_Motor.FeetPosition, m_Motor.Up);
            Check(Mirrors.FallCount == falls && miss.magnitude < 0.45f,
                $"walked the slit from {start} to {target} without falling (at {m_Motor.FeetPosition}, falls {Mirrors.FallCount - falls})");
        }

        // ------------------------------------------------------------------------------------------- W (library)

        /// <summary>W1 / W2 (from W1 or the W2 checkpoint): the three permanent bridges, the timed one, into the reading cube W3.
        /// Alignments only, so the same by day and by night (Ch5 night §3.3).</summary>
        protected IEnumerator WUpToCube()
        {
            if (InRoom("Room_W1")) yield return Go("Socket_W1_W", "Room_W2");
            if (Passed == false) yield break;
            yield return Align("F_W1");
            if (Passed == false) yield break;
            yield return RunPath(20f, new Vector3(-52f, 0f, -2f), new Vector3(-62.3f, 3f, -8.2f), new Vector3(-63f, 3f, -10f));
            if (Passed == false) yield break;
            yield return Align("F_W2");
            if (Passed == false) yield break;
            yield return RunPath(20f, new Vector3(-76f, 3f, -8f), new Vector3(-84.2f, 6f, 8.4f), new Vector3(-84.5f, 6f, 10f));
            if (Passed == false) yield break;
            yield return Align("F_W3");
            if (Passed == false) yield break;
            yield return RunPath(20f, new Vector3(-90f, 6f, 8f), new Vector3(-98.2f, 9f, -8.4f), new Vector3(-98.5f, 9f, -10.5f),
                new Vector3(-110.5f, 9f, -10.5f));
            if (Passed == false) yield break;
            // the timed bridge: from the balcony emblem straight over the well (2.5 s after leaving the spot)
            yield return Align("F_W4");
            if (Passed == false) yield break;
            int falls = Mirrors.FallCount;
            yield return RunPath(6f, new Vector3(-111f, 9f, -1.2f), new Vector3(-111f, 12f, 4.4f), new Vector3(-111f, 12f, 6.5f));
            if (Passed == false) yield break;
            if (!Check(Mirrors.FallCount == falls && m_Motor.FeetPosition.y > 11.9f, $"over the timed bridge onto the 12 m terrace (feet {m_Motor.FeetPosition})")) yield break;
            yield return RunPath(15f, new Vector3(-116.5f, 12f, 6f), new Vector3(-118.5f, 12f, 0f));
            if (Passed == false) yield break;
            yield return Go("Socket_W2_W", "Room_W3");
            if (Passed == false) yield break;
        }

        protected IEnumerator SegW()
        {
            yield return WUpToCube();
            if (Passed == false) yield break;

            // the reading cube: the emblem is painted on the south wall -> make that wall the floor (X−, pose 11)
            RoomShell cube = m_Graph.PlayerRoom;
            Check(G.IsConcealed("Socket_W3_S"), "W3's south door is a wall");
            AnamorphFigure pose = Figures.Figure("F_W5");
            Check(cube.Pose.Index == 0 && !pose.IsReal, "start pose: the pose figure is not real");
            yield return RotateAbout(RotationAxis.X, -1, new Vector3(-125.5f, 12f, -0.5f));
            if (Passed == false) yield break;
            if (!Check(cube.Pose.Index == 11, $"W3 in pose 11 (south wall down), got {cube.Pose.Index}")) yield break;
            yield return Align("F_W5");
            if (Passed == false) yield break;
            yield return WaitForBeam("Sensor_W4", true);
            yield return WaitForPower("Socket_N1_N", true);
            yield return WaitForPower("Socket_W4_E", true);
            if (Passed == false) yield break;
            // round the lectern, then onto the hatch the light falls through
            yield return RunPath(10f, new Vector3(-126.5f, 12f, -1f));
            if (Passed == false) yield break;
            yield return Go("Socket_W3_S", "Room_W4", new Vector3(-126f, 12f, -8.5f));
            if (Passed == false) yield break;
            yield return Go("Socket_W4_E", "Room_W1");
            if (Passed == false) yield break;
            yield return Go("Socket_W1_E", "Room_H1");
            if (Passed == false) yield break;
            Check(AtYaw(Mirrors.Mirror("M_H"), HubWest), "the west bridge is still there");
            yield return OverBridge(new Vector3(-2.5f, 0f, -0.5f));
            if (Passed == false) yield break;
            yield return Nav(IslandCrankStand);
        }

        // ------------------------------------------------------------------------------------------- E (pavilions)

        protected IEnumerator SegE()
        {
            RoomShell e2 = Shell("Room_E2"), e3 = Shell("Room_E3"), e4 = Shell("Room_E4");
            MovableBody box = MovableBody.All.Single(b => b.Id == "Box_E");
            if (InRoom("Room_E1")) yield return Go("Socket_E1_E", "Room_E2");
            if (Passed == false) yield break;
            // first a look into pavilion 3 (its red door gets known), then back
            yield return Go("Socket_E2_S", "Room_E4");
            if (Passed == false) yield break;
            Check(G.Socket("Socket_E4_R").IsDiscovered, "inside pavilion 3 its red door is known");
            yield return Go("Socket_E4_N", "Room_E2");
            if (Passed == false) yield break;

            // pavilion 1: ×½, jump on the 0.95 m ledge, ×1 carries the player up to the 1.9 m door
            yield return WalkToChecked(new Vector3(56f, 0f, -1f));
            if (Passed == false) yield break;
            yield return ScaleTo(ScaleLevel.Half);
            if (Passed == false) yield break;
            // the main run stands beside the door (before 2026-11-24 the doorway zone did not scale and the whole ledge in
            // front of the ×½ door was "in the doorway"); NaturalStance takes the spot straight in front of it
            if (NaturalStance)
            {
                yield return JumpInFrontOfSmallDoor(56f, 2f);
                if (Passed == false) yield break;
                yield return ScaleInFrontOfSmallDoor(56f, 2f, ScaleLevel.One);
            }
            else
            {
                yield return JumpOnto(new Vector3(57.1f, 0f, 0.1f), new Vector3(57.1f, 0f, 1.4f), 0.95f);
                if (Passed == false) yield break;
                yield return ScaleTo(ScaleLevel.One);
            }
            if (Passed == false) yield break;
            if (!Check(Mathf.Abs(m_Motor.FeetPosition.y - 1.9f) < 0.06f, $"carried up to the 1.9 m ledge (feet {m_Motor.FeetPosition})")) yield break;
            yield return Go("Socket_E2_N", "Room_E3");
            if (Passed == false) yield break;

            // pavilion 2: off the landing, line the box up with the small red door, then ×2 and CONNECT
            yield return RunPath(10f, new Vector3(57f, 1.9f, 21.5f));
            if (Passed == false) yield break;
            yield return HoldToward(new Vector3(57f, 0f, 26f), 0.9f); // off the 1.9 m landing
            yield return Until(() => m_Motor.IsGrounded && m_Motor.FeetPosition.y < 0.1f, 2f);
            if (!Check(m_Motor.IsGrounded && m_Motor.FeetPosition.y < 0.1f, $"down on pavilion 2's floor (feet {m_Motor.FeetPosition})")) yield break;
            yield return Nav(new Vector3(box.transform.position.x - 0.8f, 0f, box.transform.position.z));
            if (Passed == false) yield break;
            yield return PushBoxTo(box, Vector3.right, new Vector3(56f, box.transform.position.y, box.transform.position.z));
            if (Passed == false) yield break;
            yield return Nav(new Vector3(54f, 0f, box.transform.position.z - 0.6f)); // clear of the box: ×2 doubles offsets
            if (Passed == false) yield break;
            yield return ScaleTo(ScaleLevel.Double);
            if (Passed == false) yield break;
            Check(Mathf.Abs(box.transform.position.x - 56f) < 0.15f, $"the box rode the floor to the door's axis (at {box.transform.position})");
            Debug.Log($"[MonumentTiming] E3 connect start frame={Time.frameCount}");
            yield return ConnectFromAim("Socket_E3_R", "Socket_E4_R");
            Debug.Log($"[MonumentTiming] E3 connect end frame={Time.frameCount}");
            if (Passed == false) yield break;
            if (!Check(m_Graph.IsTraversable("Socket_E3_R"), "×2: the small door is 2.2 m, like pavilion 3's red door")) yield break;
            yield return Nav(new Vector3(56f, 0f, box.transform.position.z - 0.75f));
            if (Passed == false) yield break;
            yield return PushUntil(box, Vector3.forward, () => box.Room == e4, 15f);
            if (Passed == false) yield break;
            Check(box.Room == e4, $"the box went through the red door into pavilion 3 (room {box.Room?.RoomId})");
            yield return Go("Socket_E3_R", "Room_E4");
            if (Passed == false) yield break;

            // pavilion 3: box on the east door's line, ×½ (only a box fits the 1.1 m door), push it onto the plate
            yield return Wait(0.5f);
            Step($"box in pavilion 3 at {box.transform.position} (nudges {box.NudgeCount})");
            yield return LineUpBox(box, new Vector3(56f, 0f, -25.5f + E4BoxOffLine));
            if (Passed == false) yield break;
            yield return Nav(new Vector3(56f - 2.2f, 0f, -25.5f));
            if (Passed == false) yield break;
            yield return ScaleTo(ScaleLevel.Half);
            if (Passed == false) yield break;
            if (!Check(m_Graph.IsTraversable("Socket_E4_E"), "×½: the east door is 1.1 m, like the chamber's")) yield break;
            if (TrySmallDoorInE4)
            {
                // the player does not fit the 1.1 m door: walking into it crosses nothing
                yield return Nav(new Vector3(56f + 1.2f, 0f, -24.3f));
                if (Passed == false) yield break;
                int crossed = m_Traversal.TraversalCount;
                yield return HoldToward(new Vector3(60f, 0f, -24.3f), 1.5f);
                if (!Check(m_Traversal.TraversalCount == crossed && InRoom("Room_E4"), "the player cannot squeeze through the 1.1 m door")) yield break;
            }
            yield return Nav(new Vector3(box.transform.position.x - 0.75f, 0f, box.transform.position.z));
            if (Passed == false) yield break;
            yield return PushUntil(box, Vector3.right, () => box.Room != null && box.Room.RoomId == "Room_E5", 15f);
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_N2_N", true);
            if (Passed == false) yield break;
            yield return Wait(0.5f);
            Check(m_Graph.Graph.IsPowered("Socket_N2_N") && box.Room.RoomId == "Room_E5", $"the box sits on the chamber's plate (at {box.transform.position})");
            // ×½ is a 4 m room: the doorway zone (0.8 m deep, not scaled) of E4_R reaches 1.2 m in, so stand mid-room,
            // ≥ 1.6 m from every wall (at x 55.1 the build's run was rejected InDoorway, the Editor's passed by millimetres)
            yield return Nav(new Vector3(56f, 0f, -23.6f));
            if (Passed == false) yield break;
            yield return ScaleTo(ScaleLevel.One);
            if (Passed == false) yield break;
            yield return Door("Socket_E4_N", "Room_E2");
            if (Passed == false) yield break;
            yield return Door("Socket_E2_W", "Room_E1");
            if (Passed == false) yield break;
            yield return Go("Socket_E1_W", "Room_H1");
            if (Passed == false) yield break;
            Check(e2.CurrentScale == ScaleLevel.One && e3.CurrentScale == ScaleLevel.Double && e4.CurrentScale == ScaleLevel.One,
                "pavilions end ×1 / ×2 / ×1");
            Check(AtYaw(Mirrors.Mirror("M_H"), HubEast), "the east bridge is still there");
            yield return OverBridge(new Vector3(2.5f, 0f, 0.5f));
        }

        /// <summary>Pushes the box (axis moves only) until it stands on <paramref name="target"/> within 0.15 m.</summary>
        protected IEnumerator LineUpBox(MovableBody box, Vector3 target)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                Vector3 d = target - box.transform.position;
                d.y = 0f;
                if (Mathf.Abs(d.z) > 0.12f)
                {
                    Vector3 axis = d.z > 0f ? Vector3.forward : Vector3.back;
                    yield return Nav(box.transform.position - axis * 0.75f);
                    if (Passed == false) yield break;
                    yield return PushBoxTo(box, axis, new Vector3(box.transform.position.x, box.transform.position.y, target.z));
                    if (Passed == false) yield break;
                    continue;
                }
                if (Mathf.Abs(d.x) > 0.12f)
                {
                    Vector3 axis = d.x > 0f ? Vector3.right : Vector3.left;
                    yield return Nav(box.transform.position - axis * 0.75f);
                    if (Passed == false) yield break;
                    yield return PushBoxTo(box, axis, new Vector3(target.x, box.transform.position.y, box.transform.position.z));
                    if (Passed == false) yield break;
                    continue;
                }
                break;
            }
            Vector3 miss = target - box.transform.position;
            miss.y = 0f;
            Check(miss.magnitude < 0.2f, $"box lined up on {target} (at {box.transform.position})");
        }

        // --------------------------------------------------------------------------------------------- D (crypt)

        static readonly (int x, int z)[] WellRing =
            { (-3, -3), (-1, -3), (1, -3), (3, -3), (3, -1), (3, 1), (3, 3), (1, 3), (-1, 3), (-3, 3), (-3, 1), (-3, -1) };

        /// <summary>D1 slab k: centre of its top (world). Slab k's top is k m above the well floor (y −20).</summary>
        protected static Vector3 Slab(int k) => new Vector3(11f + WellRing[k % 12].x, -20f + k, -24f + WellRing[k % 12].z);

        /// <summary>From the D1 arrival (or the D2 checkpoint): down the spiral, through the floor door, up the stair to
        /// the near bank at (−1.5, −16, −12.5). The same by day and by night.</summary>
        protected IEnumerator DDescend()
        {
            if (InRoom("Room_D1"))
            {
                // down the spiral: 1 m slab after slab, then the floor door
                for (int k = 19; k >= 1; k--)
                {
                    yield return DropTo(Slab(k));
                    if (Passed == false) yield break;
                }
                yield return RunPath(8f, new Vector3(13.6f, -20f, -21.6f));
                if (Passed == false) yield break;
                yield return Go("Socket_D1_C", "Room_D2");
                if (Passed == false) yield break;
            }
            // up the stair to the near bank, three hours: S lays a strip of light over the chasm
            yield return RunPath(20f, new Vector3(8.6f, -20f, -12.5f), new Vector3(-1.5f, -16f, -12.5f));
            if (Passed == false) yield break;
        }

        /// <summary>From the near bank's slit end: down the stair, into D1 and up to the hall (the shortcut once it is open,
        /// else the 20 slabs).</summary>
        protected IEnumerator DAscend()
        {
            yield return RunPath(20f, new Vector3(-1.5f, -16f, -12.5f), new Vector3(8.6f, -20f, -12.5f), new Vector3(11f, -20f, -13.6f));
            if (Passed == false) yield break;
            yield return Go("Socket_D2_S", "Room_D1");
            if (Passed == false) yield break;

            // Playtest 2026-12-07: with the stone out (D3_Sensor latched) the shortcut at the foot of the east wall comes
            // out on the ledge by the top door: no climb. ClimbTheWell keeps the 20 slabs (night line, regression).
            if (!ClimbTheWell && m_Graph.IsTraversable("Socket_D1_LiftB"))
            {
                yield return Go("Socket_D1_LiftB", "Room_D1");
                if (Passed == false) yield break;
                if (!Check(m_Motor.FeetPosition.y > -0.5f, $"the shortcut came out by the top door (feet {m_Motor.FeetPosition})")) yield break;
                yield return RunPath(8f, new Vector3(9.4f, 0f, -21.2f), Slab(20));
                if (Passed == false) yield break;
                yield return Go("Socket_D1_N", "Room_H1");
                yield break;
            }

            // up the spiral: a jump onto every 1 m slab (jump apex 1.1 m)
            yield return RunPath(8f, new Vector3(11.5f, -20f, -23.5f));
            if (Passed == false) yield break;
            for (int k = 1; k <= 20; k++)
            {
                yield return ClimbOnto(k == 1 ? (Vector3?)null : Slab(k - 1), Slab(k));
                if (Passed == false) yield break;
            }
            yield return Go("Socket_D1_N", "Room_H1");
        }

        protected IEnumerator SegD()
        {
            MovableBody stone = MovableBody.All.Single(b => b.Id == "Box_D");
            MirrorController mirror = Mirrors.Mirror("M_D");
            ShadowSurface strip = Mirrors.Surface("S_D");
            yield return DDescend();
            if (Passed == false) yield break;
            Vector3 crankStand = new Vector3(SlitX + 2.2f, -16f, -9.6f);
            Check(!strip.IsSolidAt(new Vector3(SlitX, -16f, 0f)), "no light over the chasm at the first hour");
            yield return TurnMirror("M_D", "Crank_D_Near", crankStand, CryptSlit);
            if (Passed == false) yield break;
            for (float z = -6.5f; z <= 6.5f; z += 1f)
                if (!Check(strip.IsSolidAt(new Vector3(SlitX, -16f, z)), $"the strip is lit at z {z:0.0}")) yield break;
            yield return Nav(new Vector3(SlitX, -16f, -8.6f));
            if (Passed == false) yield break;
            yield return StraightOverBridge(new Vector3(SlitX, -16f, 9.0f));
            if (Passed == false) yield break;
            yield return Go("Socket_D2_N", "Room_D3");
            if (Passed == false) yield break;

            // the stone only slides east, through the object chute; it falls on the head of the strip
            Check(!G.IsPowered("Socket_N3_N"), "the third lock is off while the stone covers the sensor");
            yield return Nav(new Vector3(stone.transform.position.x - 1.15f, stone.transform.position.y - 0.7f, stone.transform.position.z));
            if (Passed == false) yield break;
            yield return PushUntil(stone, Vector3.right, () => stone.Room != null && stone.Room.RoomId == "Room_D2", 15f);
            if (Passed == false) yield break;
            yield return WaitForBeam("D3_Sensor", true);
            yield return WaitForPower("Socket_N3_N", true);
            if (Passed == false) yield break;
            yield return Until(() => stone.IsGrounded, 4f);
            Step($"stone landed at {stone.transform.position}");
            if (!Check(stone.transform.position.y > -16f + 0.5f && stone.transform.position.z > 7f,
                    $"the stone landed on the far bank (at {stone.transform.position})")) yield break;
            yield return Wait(1f);
            Step($"stone at rest at {stone.transform.position}");
            // 1.4 m stone x 4.48: its shadow covers the strip from the slit back to z ≈ 0.8 (Zone_D §2)
            Check(strip.IsSolidAt(new Vector3(SlitX, -16f, -3f)) && !strip.IsSolidAt(new Vector3(SlitX, -16f, 3f))
                  && !strip.IsSolidAt(new Vector3(SlitX, -16f, 6f)), "the stone's shadow cuts the far end of the strip");

            yield return Go("Socket_D3_S", "Room_D2");
            if (Passed == false) yield break;
            // push it east, behind the piers: the strip comes back
            Vector3 s = stone.transform.position;
            yield return Nav(new Vector3(s.x - 1.15f, -16f, 9.5f));
            if (Passed == false) yield break;
            yield return Nav(new Vector3(s.x - 1.15f, -16f, s.z));
            if (Passed == false) yield break;
            yield return PushBoxTo(stone, Vector3.right, new Vector3(SlitX + 2.2f, s.y, s.z));
            if (Passed == false) yield break;
            yield return Wait(0.3f);
            for (float z = -6.5f; z <= 6.5f; z += 1f)
                if (!Check(strip.IsSolidAt(new Vector3(SlitX, -16f, z)), $"stone aside: the strip is lit again at z {z:0.0}")) yield break;
            yield return Nav(new Vector3(SlitX, -16f, 9.0f));
            if (Passed == false) yield break;
            yield return StraightOverBridge(new Vector3(SlitX, -16f, -8.6f));
            if (Passed == false) yield break;
            Check(AtYaw(mirror, CryptSlit), "the crypt mirror stays on the slit hour");
            yield return DAscend();
        }

        /// <summary>From the centre of the slab below (or the floor), a running jump onto the next slab's top.</summary>
        protected IEnumerator ClimbOnto(Vector3? from, Vector3 top)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                Vector3 dir = Vector3.ProjectOnPlane(top - (from ?? m_Motor.FeetPosition), Vector3.up).normalized;
                Vector3 runUp = (from ?? m_Motor.FeetPosition) - dir * 0.55f;
                if (from.HasValue) yield return RunPath(5f, runUp);
                else yield return WalkTo(top - dir * 2.3f, 0.15f, 8f);
                if (Passed == false) yield break;
                yield return JumpOnto(m_Motor.FeetPosition, top, top.y);
                if (Passed == false && attempt < 2 && m_Motor.FeetPosition.y < top.y - 0.5f)
                {
                    // fell back: try again from where we landed
                    Passed = null;
                    FailReason = null;
                    from = null;
                    continue;
                }
                yield break;
            }
        }

        // ---------------------------------------------------------------------------------------------- N (finale)

        /// <summary>N1 → N4 (×½ onto the ledge, straight to ×2) → through the small door onto the sphere's south landing
        /// (the same by day and at night).</summary>
        protected IEnumerator NToSphere()
        {
            foreach (string lockDoor in new[] { "Socket_N1_N", "Socket_N2_N", "Socket_N3_N" })
                if (!Check(G.IsPowered(lockDoor), lockDoor + " is open (its wing is done)")) yield break;
            yield return Go("Socket_N1_N", "Room_N2");
            if (Passed == false) yield break;
            yield return Go("Socket_N2_N", "Room_N3");
            if (Passed == false) yield break;
            yield return Go("Socket_N3_N", "Room_N4");
            if (Passed == false) yield break;

            // N4: the small door sits on the 1.9 m ledge; ×½, jump on, then straight to ×2
            RoomShell n4 = m_Graph.PlayerRoom;
            yield return WalkToChecked(new Vector3(0f, 0f, 60.5f));
            if (Passed == false) yield break;
            if (!Check(!m_Graph.IsTraversable("Socket_N4_N"), "×1: 1.1 m door against the sphere's 2.2 m")) yield break;
            yield return ScaleTo(ScaleLevel.Half);
            if (Passed == false) yield break;
            if (NaturalStance) yield return JumpInFrontOfSmallDoor(0f, 64f);
            else yield return JumpOnto(new Vector3(0.9f, 0f, 62.1f), new Vector3(0.9f, 0f, 63.4f), 0.95f); // beside the door, as E2
            if (Passed == false) yield break;
            float sillHalf = m_Graph.FrameOf("Socket_N4_N").LowestPoint.y;
            if (!Check(Mathf.Abs(sillHalf - m_Motor.FeetPosition.y) < 0.05f, $"×½: the small door's sill is level with the ledge (sill {sillHalf:0.00}, feet {m_Motor.FeetPosition.y:0.00})")) yield break;
            if (NaturalStance) yield return ScaleInFrontOfSmallDoor(0f, 64f, ScaleLevel.Double);
            else yield return ScaleTo(ScaleLevel.Double);
            if (Passed == false) yield break;
            DoorFrame small = m_Graph.FrameOf("Socket_N4_N");
            if (!Check(Mathf.Abs(m_Motor.FeetPosition.y - 3.8f) < 0.06f, $"×½ straight to ×2: carried up to 3.8 m (feet {m_Motor.FeetPosition})")) yield break;
            if (!Check(Mathf.Abs(small.LowestPoint.y - m_Motor.FeetPosition.y) < 0.05f,
                    $"×2: the 2.2 m door's sill is level with the ledge (sill {small.LowestPoint.y:0.000})")) yield break;
            if (!Check(m_Graph.IsTraversable("Socket_N4_N"), "×2: the small door is 2.2 m, the sphere's size")) yield break;
            yield return Go("Socket_N4_N", "Room_N5");
            if (Passed == false) yield break;
            Check(n4.CurrentScale == ScaleLevel.Double, "N4 stays ×2");
            Check(Mathf.Abs(m_Motor.FeetPosition.y) < 0.06f, $"on the sphere's south landing (feet {m_Motor.FeetPosition})");
        }

        protected IEnumerator SegN()
        {
            yield return NToSphere();
            if (Passed == false) yield break;

            MirrorController mirror = Mirrors.Mirror("M_N");
            ShadowSurface south = Mirrors.Surface("S_NL"), north = Mirrors.Surface("S_NN");
            Vector3 crankStand = new Vector3(3f, 0f, 81.8f);
            Vector3 slit = new Vector3(-4f, 0f, 85.6f);
            if (TeachingLineInN)
            {
                yield return TurnMirror("M_N", "Crank_N_S", crankStand, SphereNorth);
                if (Passed == false) yield break;
                yield return Nav(slit);
                if (Passed == false) yield break;
                yield return OverBridge(new Vector3(-4f, 0f, 93.0f));
                if (Passed == false) yield break;
                yield return RunPath(20f, new Vector3(0f, 0f, 92.3f), new Vector3(0f, 4f, 101.8f), new Vector3(1.5f, 4f, 106.5f));
                if (Passed == false) yield break;
                Check(!north.IsSolidAt(new Vector3(5f, 4f, 113.5f)), "first hour: the sarcophagus' shadow does not reach the gallery");
                // no crank up here; the strip behind is still there, so this is not a trap
                int episodes = StuckDetector.EpisodeCount;
                yield return Wait(5f);
                if (!Check(StuckDetector.EpisodeCount == episodes, "standing on the cenotaph at the first hour is not reported stuck")) yield break;
                yield return RunPath(20f, new Vector3(0f, 4f, 101.8f), new Vector3(0f, 0f, 92.3f), new Vector3(-4f, 0f, 93.0f));
                if (Passed == false) yield break;
                yield return OverBridge(slit);
                if (Passed == false) yield break;
                yield return TurnMirror("M_N", "Crank_N_S", crankStand, SphereNorthEast);
            }
            else yield return TurnMirror("M_N", "Crank_N_S", crankStand, SphereNorthEast);
            if (Passed == false) yield break;
            if (!Check(AtYaw(mirror, SphereNorthEast), "the sphere's mirror in the north-east window")) yield break;
            Check(!south.IsSolidAt(new Vector3(-4f, 0f, 90f)), "north-east: the strip is no longer the straight one");
            Check(north.IsSolidAt(new Vector3(5f, 4f, 113.5f)), "north-east: the shadow lands on the gallery");

            // the slanted strip from the slit to the base, then up the cenotaph
            yield return Nav(slit);
            if (Passed == false) yield break;
            yield return OverBridge(new Vector3(0.6f, 0f, 93.0f));
            if (Passed == false) yield break;
            yield return RunPath(20f, new Vector3(0f, 0f, 92.3f), new Vector3(0f, 4f, 101.8f));
            if (Passed == false) yield break;
            Check(G.IsConcealed("Socket_N5_N"), "the exit door is still a wall");
            yield return Align("F_N");
            if (Passed == false) yield break;
            Check(!G.IsConcealed("Socket_N5_N"), "the star holes close into the exit door");
            if (StopAfter == "N5") { Pass(); yield break; }
            yield return OverBridge(new Vector3(5.6f, 4f, 115.6f));
            if (Passed == false) yield break;
            yield return RunPath(30f, new Vector3(18.8f, 4f, 115.6f), new Vector3(18.8f, 4f, 118.5f), new Vector3(8.0f, 8f, 118.5f),
                new Vector3(6f, 8f, 118.4f));
            if (Passed == false) yield break;
            yield return Go("Socket_N5_N", "Room_N6");
            if (Passed == false) yield break;
            Check(Mirrors.FallCount == 0, $"nobody fell into a moat on the main line (falls {Mirrors.FallCount})");
            // from the spawn: 14 (continuous mirrors: one grab per turn; LevelPars.json); a checkpoint start skips the hub turns before it
            if (StartAt == null) Check(m_Puzzle.Moves == 14, $"14 counted moves (rotations {m_Puzzle.Rotations}, connects {m_Puzzle.Connects}, " +
                                        $"scales {m_Puzzle.Scales}, mirror turns {m_Puzzle.MirrorTurns}; total {m_Puzzle.Moves})");
            yield return CompleteOnGoal();
        }

        // ------------------------------------------------------------------------------------------- helpers

        protected RoomShell Shell(string roomId) => m_Graph.Rooms.Single(r => r.RoomId == roomId);

        protected IEnumerator WalkToChecked(Vector3 feet)
        {
            yield return WalkTo(feet, 0.12f, 15f);
            Check(Vector3.ProjectOnPlane(feet - m_Motor.FeetPosition, m_Motor.Up).magnitude < 0.3f,
                $"walked to {feet} (at {m_Motor.FeetPosition}, room {PlayerRoomId})");
        }

        /// <summary>Walks through the points without stopping in between (timed bridge, stairs).</summary>
        protected IEnumerator RunPath(float timeout, params Vector3[] points)
        {
            float end = Time.time + timeout;
            for (int i = 0; i < points.Length; i++)
            {
                bool last = i == points.Length - 1;
                float tolerance = last ? 0.2f : 0.45f;
                while (Time.time < end)
                {
                    Vector3 to = Vector3.ProjectOnPlane(points[i] - m_Motor.FeetPosition, m_Motor.Up);
                    if (to.magnitude < tolerance) break;
                    float angle = TurnToward(to);
                    m_Motor.MoveInput = Mathf.Abs(angle) < 45f
                        ? new Vector2(0f, last ? Mathf.Clamp(to.magnitude / 0.8f, 0.25f, 1f) : 1f) : Vector2.zero;
                    yield return null;
                }
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Motor.Velocity.magnitude < 0.05f && m_Motor.IsGrounded, 2f);
            Vector3 goal = points[points.Length - 1];
            Check(Vector3.ProjectOnPlane(goal - m_Motor.FeetPosition, m_Motor.Up).magnitude < 0.5f
                  && Mathf.Abs(Vector3.Dot(goal - m_Motor.FeetPosition, m_Motor.Up)) < 0.6f,
                $"ran to {goal} (at {m_Motor.FeetPosition}, room {PlayerRoomId})");
        }

        /// <summary>Steps off a ledge onto the lower <paramref name="spot"/> (landings overshoot), then settles on it.</summary>
        protected IEnumerator DropTo(Vector3 spot)
        {
            float end = Time.time + 4f;
            while (Time.time < end && Vector3.Dot(m_Motor.FeetPosition - spot, m_Motor.Up) > 0.3f)
            {
                Vector3 to = Vector3.ProjectOnPlane(spot - m_Motor.FeetPosition, m_Motor.Up);
                float angle = TurnToward(to);
                m_Motor.MoveInput = Mathf.Abs(angle) < 45f ? new Vector2(0f, Mathf.Clamp(to.magnitude / 0.8f, 0.5f, 1f)) : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Motor.IsGrounded, 2f);
            yield return WalkTo(spot, 0.2f, 3f);
            Check(Vector3.ProjectOnPlane(spot - m_Motor.FeetPosition, m_Motor.Up).magnitude < 0.5f
                  && Mathf.Abs(Vector3.Dot(spot - m_Motor.FeetPosition, m_Motor.Up)) < 0.3f,
                $"dropped to {spot} (at {m_Motor.FeetPosition}, room {PlayerRoomId})");
        }

        /// <summary>Holds forward toward a point for <paramref name="seconds"/>, then stops.</summary>
        protected IEnumerator HoldToward(Vector3 point, float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                float angle = TurnToward(Vector3.ProjectOnPlane(point - m_Motor.FeetPosition, m_Motor.Up));
                m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Wait(0.4f);
        }

        /// <summary>From <paramref name="from"/>, runs at <paramref name="onto"/> and jumps; lands on a top at <paramref name="topY"/>.</summary>
        protected IEnumerator JumpOnto(Vector3 from, Vector3 onto, float topY)
        {
            if (Vector3.ProjectOnPlane(from - m_Motor.FeetPosition, Vector3.up).magnitude > 0.2f)
            {
                yield return WalkTo(from, 0.1f, 8f);
            }
            float end = Time.time + 4f;
            bool jumped = false;
            while (Time.time < end)
            {
                Vector3 to = Vector3.ProjectOnPlane(onto - m_Motor.FeetPosition, Vector3.up);
                float angle = TurnToward(to);
                if (m_Motor.IsGrounded && m_Motor.FeetPosition.y > topY - 0.05f && to.magnitude < 0.35f) break;
                m_Motor.MoveInput = Mathf.Abs(angle) < 20f ? new Vector2(0f, Mathf.Clamp(to.magnitude / 0.5f, 0.3f, 1f)) : Vector2.zero;
                if (!jumped && Mathf.Abs(angle) < 10f && m_Motor.IsGrounded)
                {
                    m_Motor.RequestJump();
                    jumped = true;
                }
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Motor.IsGrounded && m_Motor.Velocity.magnitude < 0.05f, 2f);
            if (m_Motor.IsGrounded && Mathf.Abs(m_Motor.FeetPosition.y - topY) < 0.06f)
                yield return WalkTo(new Vector3(onto.x, topY, onto.z), 0.08f, 4f); // landings overshoot
            Check(m_Motor.IsGrounded && Mathf.Abs(m_Motor.FeetPosition.y - topY) < 0.06f,
                $"jumped onto the {topY:0.00} m top (feet {m_Motor.FeetPosition})");
        }

        /// <summary>Walks into the box along <paramref name="axis"/> until <paramref name="done"/> (it left the room).</summary>
        protected IEnumerator PushUntil(MovableBody box, Vector3 axis, Func<bool> done, float timeout)
        {
            float end = Time.time + timeout;
            m_Camera.SetPitch(0f);
            while (!done() && Time.time < end)
            {
                float angle = TurnToward(axis);
                m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Wait(0.4f);
            Check(done(), $"pushed {box.Id} along {axis} until it went through (at {box.transform.position}, room {box.Room?.RoomId})");
        }

        /// <summary>Walks to the figure's stand spot, looks along its view and waits for it to become real.</summary>
        protected IEnumerator Align(string id)
        {
            AnamorphFigure f = Figures.Figure(id);
            if (!Check(f != null, "figure " + id)) yield break;
            float eye = Vector3.Dot(m_Camera.transform.position - m_Motor.FeetPosition, m_Motor.Up);
            Vector3 ground = f.Eye - m_Motor.Up * eye;
            yield return WalkTo(ground, 0.08f, 25f);
            yield return Aim(f.LookPoint);
            yield return Until(() => f.IsReal, 2.5f);
            m_Camera.SetPitch(0f);
            Check(f.IsReal, $"{id} real (distance {f.LastDistance:0.00} m, angle {f.LastAngle:0.0}°, feet {m_Motor.FeetPosition})");
        }

        /// <summary>×½ E2 / N4: from the floor onto the 0.95 m ledge, 1 m in front of the wall at <paramref name="faceZ"/>, door axis x.</summary>
        IEnumerator JumpInFrontOfSmallDoor(float x, float faceZ)
        {
            yield return JumpOnto(new Vector3(x, 0f, faceZ - 1.9f), new Vector3(x, 0f, faceZ - 1.0f), 0.95f);
        }

        /// <summary>
        /// On the ledge straight in front of the ×½ small door: step into the opening and try to scale (refused, in the
        /// doorway), back to 1 m in front of the wall, scale there (accepted: the zone is 0.8 m × ½ deep).
        /// </summary>
        IEnumerator ScaleInFrontOfSmallDoor(float x, float faceZ, ScaleLevel level)
        {
            RoomScaleController scale = ScaleCtl;
            RoomShell room = m_Graph.PlayerRoom;
            yield return WalkTo(new Vector3(x, 0.95f, faceZ - 0.4f), 0.08f, 4f);
            m_Camera.SetPitch(0f);
            bool accepted = scale.ScaleNow(level);
            if (!Check(!accepted && scale.LastRejection == ScaleRejection.InDoorway,
                    $"{room.RoomId} ×½, in the small door's opening (feet {m_Motor.FeetPosition}): scaling refused, in the doorway (got {scale.LastRejection})")) yield break;
            yield return Wait(0.5f);
            yield return WalkTo(new Vector3(x, 0.95f, faceZ - 1.0f), 0.08f, 4f);
            if (!Check(Mathf.Abs(m_Motor.FeetPosition.x - x) < 0.15f && Mathf.Abs(m_Motor.FeetPosition.z - (faceZ - 1.0f)) < 0.15f,
                    $"straight in front of the small door, 1 m from the wall (feet {m_Motor.FeetPosition})")) yield break;
            yield return ScaleTo(level);
        }

        protected IEnumerator ScaleTo(ScaleLevel level)
        {
            RoomScaleController scale = ScaleCtl;
            RoomShell room = m_Graph.PlayerRoom;
            m_Camera.SetPitch(0f);
            if (!Check(scale != null && scale.ScaleNow(level), $"scale {room?.RoomId} to {level} accepted ({scale?.LastRejection})")) yield break;
            yield return Until(() => scale.Mode == RoomScaleMode.Idle, 5f);
            yield return Until(() => m_Motor.IsGrounded, 2f);
            yield return Wait(0.3f);
            Check(room.CurrentScale == level && m_Motor.IsGrounded, $"{room.RoomId} is ×{level} and the player stands (feet {m_Motor.FeetPosition})");
        }

        /// <summary>
        /// Amendment §1: aim at the crank, grab it (Interact), hold the turn key until <paramref name="yaw"/> (the last
        /// frame eases in so it lands on the value), let go (Interact). Movement is frozen meanwhile.
        /// </summary>
        protected IEnumerator TurnMirror(string mirrorId, string crankId, Vector3 stand, float yaw)
        {
            MirrorController mirror = Mirrors.Mirror(mirrorId);
            MirrorCrank crank = mirror.Cranks.FirstOrDefault(c => c.Id == crankId);
            if (!Check(crank != null, $"{mirrorId} has crank {crankId}")) yield break;
            if (!Check(yaw >= mirror.YawMin && yaw <= mirror.YawMax, $"{mirrorId}: {yaw} inside [{mirror.YawMin}, {mirror.YawMax}]")) yield break;
            yield return WalkToChecked(stand);
            if (Passed == false) yield break;
            var interaction = m_Motor.GetComponent<InteractionController>();
            float before = mirror.CommittedYaw;
            int turns = mirror.TurnCount;
            yield return Aim(crank.transform.position);
            interaction.RefreshTarget();
            if (!Check(ReferenceEquals(interaction.CurrentTarget, crank), $"crosshair on {crankId} (got {interaction.CurrentTarget})")) yield break;
            interaction.TryInteract();
            if (!Check(mirror.LastResult == MirrorTurnResult.Ok && crank.IsGrabbed, $"{crankId} grabbed ({mirror.LastResult})")) yield break;
            float limit = Time.time + Mathf.Abs(yaw - before) / Mathf.Max(1f, mirror.TurnSpeed) + 3f;
            while (Mathf.Abs(yaw - mirror.Yaw) > 1e-4f)
            {
                if (!Check(Time.time < limit, $"{mirrorId} reaches {yaw} (at {mirror.Yaw})")) yield break;
                float dt = Mathf.Max(Time.deltaTime, 1e-4f);
                float input = Mathf.Clamp((yaw - mirror.Yaw) / (mirror.TurnSpeed * dt), -1f, 1f);
                crank.Turn(input, dt);
                yield return null;
            }
            crank.Release();
            yield return Wait(0.2f);
            if (!Check(AtYaw(mirror, yaw) && mirror.TurnCount == turns + 1 && !mirror.IsCranking,
                    $"{mirrorId} yaw {before:0.00} -> {mirror.CommittedYaw:0.00} (wanted {yaw:0.00})")) yield break;
            m_Camera.SetPitch(0f);
        }

        /// <summary>
        /// Any connected door: hatches and doors at floor level by <see cref="C3FAutoplay.Cross"/>; a wall door raised on
        /// a ledge / landing (class HighWall: its sill is high above the room floor, but level with where the player
        /// stands) by walking up to it on the player's level and through.
        /// </summary>
        protected IEnumerator Go(string source, string room, Vector3? landFeet = null)
        {
            DoorFrame frame = m_Graph.FrameOf(source);
            if (frame.Class != DoorClass.HighWall)
            {
                yield return Cross(source, room, landFeet);
                yield break;
            }
            float sill = Vector3.Dot(frame.LowestPoint - m_Motor.FeetPosition, m_Motor.Up);
            if (!Check(Mathf.Abs(sill) < 0.35f, $"{source}: the raised sill is level with the player ({sill:0.00} m)")) yield break;
            Vector3 approach = frame.Center - frame.Normal * 1.5f;
            approach += m_Motor.Up * Vector3.Dot(m_Motor.FeetPosition - approach, m_Motor.Up);
            yield return WalkTo(approach, 0.1f, 12f);
            yield return Through(source, room);
        }

        /// <summary>Through a connected wall door from where the player stands (no approach walk).</summary>
        protected IEnumerator Through(string source, string room)
        {
            DoorFrame frame = m_Graph.FrameOf(source);
            if (!Check(m_Graph.IsTraversable(source), source + " is open")) yield break;
            int before = m_Traversal.TraversalCount;
            float end = Time.time + 10f;
            while (Time.time < end && !(m_Traversal.TraversalCount > before && InRoom(room) && !m_Traversal.IsTransitioning))
            {
                Vector3 heading = m_Traversal.TraversalCount == before
                    ? frame.Center + frame.Normal * 2f - m_Motor.FeetPosition : m_Camera.transform.forward;
                float angle = TurnToward(Vector3.ProjectOnPlane(heading, m_Motor.Up));
                m_Motor.MoveInput = Mathf.Abs(angle) > 30f ? Vector2.zero : Vector2.up;
                yield return null;
            }
            // At 4 m/s another half-second takes us exactly to the far edge of D1's 2 m landing.
            // Walk to its centre using the motor; only start the descent after we have solid footing.
            if (source == "Socket_H1_D" && InRoom("Room_D1"))
            {
                yield return WalkTo(Slab(20), 0.14f, 3f);
                yield return Until(() => m_Motor.IsGrounded, 1f);
                if (!Check(m_Motor.IsGrounded && Vector3.Distance(m_Motor.FeetPosition, Slab(20)) < 0.45f,
                    $"settled on D1 top slab (feet {m_Motor.FeetPosition})")) yield break;
            }
            else
            {
                float settle = Time.time + 0.5f;
                while (Time.time < settle) { m_Motor.MoveInput = Vector2.up; yield return null; }
                m_Motor.MoveInput = Vector2.zero;
                yield return Until(() => m_Motor.IsGrounded, 3f);
            }
            Check(m_Traversal.TraversalCount == before + 1 && InRoom(room), $"{source} into {room} (room {PlayerRoomId}, feet {m_Motor.FeetPosition})");
        }
    }
}
