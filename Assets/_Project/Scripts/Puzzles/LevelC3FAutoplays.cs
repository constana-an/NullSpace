using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter-3 finale drivers (Levels_C3_F_v0.2). Every verb goes through the player-facing controllers.
    /// Each runner has a <see cref="Route"/>: <c>Main</c> is the documented main solution (used by -autoplay);
    /// the other routes walk one documented fatal family into its dead state, verify it, and pass there
    /// (PlayMode robots then Reset and check the initial state).
    /// </summary>
    public abstract class C3FAutoplay : AutoplayRunner
    {
        /// <summary>"Main" or a level-specific fatal route name.</summary>
        public string Route { get; set; } = "Main";
        /// <summary>Set when a fatal route reaches and verifies its dead state.</summary>
        public bool ReachedDeadState { get; private set; }

        protected FoldController Fold => FindAnyObjectByType<FoldController>();
        protected LightBeamSystem LightBeams() => FindAnyObjectByType<LightBeamSystem>();
        protected Vector3 RoomPos(string roomId) => m_Graph.Rooms.Single(r => r.RoomId == roomId).transform.position;
        /// <summary>Room-local floor point (room origin = floor top centre; shells here keep their initial origin).</summary>
        protected Vector3 At(string roomId, float x, float z) => RoomPos(roomId) + new Vector3(x, 0f, z);

        protected IEnumerator StandAt(Vector3 feet, float tolerance = 0.1f)
        {
            m_Camera.SetPitch(0f);
            yield return WalkTo(feet, tolerance, 12f);
            Check(Vector3.ProjectOnPlane(feet - m_Motor.FeetPosition, m_Motor.Up).magnitude < tolerance + 0.15f,
                $"walked to {feet} (at {m_Motor.FeetPosition}, room {PlayerRoomId})");
        }

        protected IEnumerator DiscoverFrom(Vector3 feet, string socket)
        {
            if (m_Graph.Graph.Socket(socket).IsDiscovered) yield break;
            yield return StandAt(feet, 0.08f);
            if (Passed == false) yield break;
            yield return Wait(0.2f);
            var gaze = FindAnyObjectByType<SocketGazeDiscovery>();
            if (!Check(gaze != null, "level has gaze discovery")) yield break;
            for (int attempt = 0; attempt < 3 && !m_Graph.Graph.Socket(socket).IsDiscovered; attempt++)
            {
                Vector3? point = C3BAutoplay.GazePoint(m_Graph, gaze, m_Camera.transform.position, socket);
                if (!Check(point.HasValue, $"{socket} has a real gaze line from {feet}")) yield break;
                yield return Aim(point.Value);
                yield return Until(() => m_Graph.Graph.Socket(socket).IsDiscovered, 1.5f);
            }
            m_Camera.SetPitch(0f);
            Check(m_Graph.Graph.Socket(socket).IsDiscovered, socket + " discovered by dwell through glass");
        }

        protected IEnumerator FoldFromAim(string source, string target)
        {
            FoldController fold = Fold;
            if (!Check(fold != null, "level has FOLD")) yield break;
            yield return Aim(m_Graph.FrameOf(source).Center);
            if (!Check(fold.Enter(), "entered FOLD")) yield break;
            if (!Check(fold.AimedPanel == source, $"aiming at {source} (got {fold.AimedPanel})")) yield break;
            fold.Confirm();
            if (!Check(fold.SelectTarget(target), target + " offered as a fold target")) yield break;
            fold.Confirm();
            if (!Check(fold.LastResult != null && fold.LastResult.Succeeded,
                    $"fold {source} -> {target} accepted ({fold.LastResult?.Rejection})")) yield break;
            yield return Until(() => fold.Mode == FoldMode.Idle, FoldController.FoldSeconds + 2f);
            m_Camera.SetPitch(0f);
            Check(fold.Mode == FoldMode.Idle && m_Graph.Graph.PartnerOf(source) == target
                && !m_Graph.IsHeldClosed(source) && !m_Graph.IsHeldClosed(target), "fold animation released both panels");
        }

        protected IEnumerator CutFromAim(string socket)
        {
            var cut = m_Motor.GetComponent<CutInteraction>();
            if (!Check(cut != null, "player has CUT")) yield break;
            yield return Aim(m_Graph.FrameOf(socket).Center);
            m_Motor.ClearInput();
            float end = Time.time + CutInteraction.HoldSeconds + 2f;
            bool pressed = true;
            try
            {
                while (!m_Graph.Graph.IsCut(socket) && Time.time < end)
                {
                    cut.RefreshAim(true);
                    if (!Check(cut.AimedCut == socket, $"crosshair remains on {socket} (got {cut.AimedCut})")) yield break;
                    cut.Tick(pressed, true);
                    pressed = false;
                    yield return null;
                }
            }
            finally { cut.CancelHold(); }
            if (!Check(m_Graph.Graph.IsCut(socket), socket + " cut after the full hold")) yield break;
            yield return Wait(RoomGraphManager.CutAnimationSeconds + 0.1f);
            m_Camera.SetPitch(0f);
        }

        protected IEnumerator RotateAbout(RotationAxis axis, int direction, Vector3 safeFeet)
        {
            yield return StandAt(safeFeet, 0.08f);
            if (Passed == false) yield break;
            m_Camera.SetPitch(0f);
            RoomShell room = m_Graph.PlayerRoom;
            RoomPose expected = room.Pose.Turn(axis, direction);
            if (!Check(m_Rotation != null && m_Rotation.TryEnterPreview(),
                    $"rotation preview at {safeFeet} accepted ({m_Rotation?.LastRejection})")) yield break;
            if (m_Rotation.SelectedAxis != axis) m_Rotation.CycleAxis();
            m_Rotation.SelectDirection(direction);
            if (!Check(m_Rotation.SelectedAxis == axis && m_Rotation.Direction == direction && m_Rotation.Confirm(),
                    $"world {axis}{(direction > 0 ? "+" : "-")} accepted ({m_Rotation.LastRejection})")) yield break;
            yield return Until(() => m_Rotation.Mode == RotateMode.Idle, 5f);
            yield return Wait(0.3f);
            Check(m_Rotation.Mode == RotateMode.Idle && room.Pose == expected && m_Motor.IsGrounded,
                $"rotation committed pose {expected.Index} (got {room.Pose.Index}); player remains grounded");
        }

        protected IEnumerator WaitForPower(string socket, bool powered)
        {
            yield return Until(() => m_Graph.Graph.IsPowered(socket) == powered, 3f);
            yield return Wait(0.2f);
            Check(m_Graph.Graph.IsPowered(socket) == powered, $"{socket} powered={powered}");
        }

        protected IEnumerator WaitForBeam(string sensorId, bool lit)
        {
            LightSensor sensor = FindObjectsByType<LightSensor>(FindObjectsSortMode.None).FirstOrDefault(s => s.Id == sensorId);
            if (!Check(sensor != null, "level has light sensor " + sensorId)) yield break;
            yield return Wait(0.2f);
            yield return Until(() => sensor.IsActive == lit, 3f);
            yield return Wait(0.15f);
            Check(sensor.IsActive == lit, $"{sensorId} lit={lit}");
        }

        /// <summary>
        /// Walks into a departable wall door or stops over a floor hatch and falls in. Gravity-first arrivals are
        /// steered toward <paramref name="landFeet"/> while airborne so the body cannot drift back into the opening.
        /// </summary>
        /// <summary>Capture / probe aid: pass right before the last door into the goal room (solved state, beams on).</summary>
        public bool StopBeforeExit { get; set; }

        /// <summary>
        /// When true (default), floor-hatch crossings creep in at a quarter speed. A full-speed run into a floor fold
        /// hatch of a rotated cube can fall past the traversal trigger at some frame timings (Issues #39), so the
        /// drivers step in the way a careful player would.
        /// </summary>
        public bool SlowHatchApproach { get; set; } = true;

        protected IEnumerator Cross(string source, string destinationRoom, Vector3? landFeet = null)
        {
            DoorFrame frame = m_Graph.FrameOf(source);
            if (!Check(frame.Class == DoorClass.LowWall || frame.Class == DoorClass.FloorHatch,
                    $"{source} can depart (got {frame.Class})")
                || !Check(m_Graph.IsTraversable(source), $"{source} is open and powered")) yield break;
            bool hatch = frame.Class == DoorClass.FloorHatch;
            if (!hatch)
            {
                Vector3 approach = frame.Center - frame.Normal * 1.5f;
                approach += m_Motor.Up * Vector3.Dot(frame.FloorPoint - approach, m_Motor.Up);
                yield return WalkTo(approach, 0.1f, 12f);
            }
            Vector3 target = hatch ? frame.Center : frame.Center + frame.Normal * 2f;
            int before = m_Traversal.TraversalCount;
            m_Camera.SetPitch(0f);
            float end = Time.time + 12f;
            while (m_Traversal.TraversalCount == before && Time.time < end)
            {
                if (!m_Traversal.IsTransitioning)
                {
                    Vector3 to = Vector3.ProjectOnPlane(target - m_Motor.FeetPosition, m_Motor.Up);
                    float angle = TurnToward(to);
                    m_Motor.MoveInput = (hatch && to.magnitude < 0.08f) || Mathf.Abs(angle) > 30f
                        ? Vector2.zero : new Vector2(0f, hatch ? (SlowHatchApproach ? 0.25f : Mathf.Clamp(to.magnitude / 0.8f, 0.25f, 1f)) : 1f);
                }
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => InRoom(destinationRoom), 0.6f);
            if (!Check(m_Traversal.TraversalCount == before + 1 && InRoom(destinationRoom),
                    $"{source} reached {destinationRoom} (in {PlayerRoomId}, feet {m_Motor.FeetPosition})")) yield break;
            yield return Until(() => !m_Traversal.IsTransitioning, 2f);
            if (landFeet.HasValue)
            {
                float landBy = Time.time + 5f;
                while (!m_Motor.IsGrounded && m_Traversal.TraversalCount == before + 1 && Time.time < landBy)
                {
                    float angle = TurnToward(Vector3.ProjectOnPlane(landFeet.Value - m_Motor.FeetPosition, m_Motor.Up));
                    m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
                m_Motor.MoveInput = Vector2.zero;
            }
            yield return Until(() => m_Motor.IsGrounded && !m_Traversal.IsTransitioning, 5f);
            if (!Check(m_Motor.IsGrounded && InRoom(destinationRoom) && m_Traversal.TraversalCount == before + 1,
                    $"landed inside {destinationRoom} (in {PlayerRoomId}, feet {m_Motor.FeetPosition})")) yield break;
            if (landFeet.HasValue) yield return StandAt(landFeet.Value, 0.2f);
        }

        /// <summary>Walks through an opened wall cut (a real opening, no traversal) and lands in the next room.</summary>
        protected IEnumerator WalkThroughCut(string socket, string room)
        {
            if (!Check(m_Graph.Graph.IsCut(socket), socket + " is open")) yield break;
            DoorFrame f = m_Graph.FrameOf(socket);
            int count = m_Traversal.TraversalCount;
            Vector3 approach = f.Center - f.Normal * 1.5f;
            approach += m_Motor.Up * Vector3.Dot(f.FloorPoint - approach, m_Motor.Up);
            yield return WalkTo(approach, 0.1f, 12f);
            Vector3 beyond = f.Center + f.Normal * 2.5f;
            float end = Time.time + 10f;
            while (!InRoom(room) && Time.time < end)
            {
                float angle = TurnToward(Vector3.ProjectOnPlane(beyond - m_Motor.FeetPosition, m_Motor.Up));
                m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            // One more metre clears the opening (and walks off a ledge if the far floor is lower).
            float settle = Time.time + 0.4f;
            while (Time.time < settle) { m_Motor.MoveInput = Vector2.up; yield return null; }
            m_Motor.ClearInput();
            yield return Until(() => m_Motor.IsGrounded && m_Motor.HorizontalSpeed < 0.1f, 6f);
            Check(InRoom(room) && m_Motor.IsGrounded && m_Traversal.TraversalCount == count && !m_Traversal.IsTransitioning,
                $"walked through cut {socket} into {room} (in {PlayerRoomId}, feet {m_Motor.FeetPosition}); no traversal");
        }

        /// <summary>Walks onto an opened floor cut and falls into the room below (physical, no traversal).</summary>
        protected IEnumerator DropThroughCut(string socket, string room)
        {
            if (!Check(m_Graph.Graph.IsCut(socket), socket + " is open")) yield break;
            int count = m_Traversal.TraversalCount;
            yield return C3CAutoplay.WalkIntoCut(m_Motor, m_Camera, m_Graph, socket, room);
            yield return Until(() => InRoom(room) && m_Motor.IsGrounded && m_Motor.HorizontalSpeed < 0.05f, 6f);
            Check(InRoom(room) && m_Motor.IsGrounded && m_Traversal.TraversalCount == count && !m_Traversal.IsTransitioning,
                $"fell through {socket} into {room} (in {PlayerRoomId}, feet {m_Motor.FeetPosition}); no traversal");
        }

        protected IEnumerator PushBoxTo(MovableBody box, Vector3 axis, Vector3 target)
        {
            float end = Time.time + 15f;
            m_Camera.SetPitch(0f);
            while (Vector3.Dot(target - box.transform.position, axis) > 0.08f && Time.time < end)
            {
                if (!box.IsGrounded) { Fail("box lost grounding during push"); yield break; }
                float angle = TurnToward(axis);
                m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Wait(0.3f);
            Vector3 delta = target - box.transform.position;
            Check(Mathf.Abs(Vector3.Dot(delta, axis)) < 0.25f && Vector3.ProjectOnPlane(delta, axis).magnitude < 0.2f,
                $"box reached {target} along {axis} (at {box.transform.position})");
        }

        /// <summary>
        /// Verifies a dead state: the player is inside <paramref name="deadRooms"/>; every door of the current room
        /// that the player could depart through (now, or after a CONNECT / FOLD / cut) only leads further into
        /// <paramref name="deadRooms"/>, and none of the dead rooms has a departable red door or fold panel.
        /// </summary>
        protected void VerifyDeadState(string why, params string[] deadRooms)
        {
            var dead = new HashSet<string>(deadRooms);
            if (!Check(dead.Contains(PlayerRoomId), $"{why}: player inside the dead region (in {PlayerRoomId})")) return;
            RoomGraph g = m_Graph.Graph;
            foreach (DoorSocketInfo s in g.Sockets.Where(s => dead.Contains(s.RoomId)))
            {
                DoorFrame f = m_Graph.FrameOf(s.SocketId);
                bool departable = f.Class == DoorClass.LowWall || f.Class == DoorClass.FloorHatch;
                if (!departable) continue;
                if (s.Kind == SocketKind.Reconfigurable || s.Kind == SocketKind.Fold)
                {
                    Fail($"{why}: {s.SocketId} is a departable {s.Kind} door inside the dead region");
                    return;
                }
                string partner = s.Kind == SocketKind.Cut ? g.CutPartnerOf(s.SocketId) : g.PartnerOf(s.SocketId);
                if (partner == null) continue;
                string to = m_Graph.RoomOf(partner).RoomId;
                bool usable = s.Kind == SocketKind.Cut || m_Graph.IsTraversable(s.SocketId);
                if (usable && !dead.Contains(to))
                {
                    Fail($"{why}: {s.SocketId} still leads out of the dead region to {to}");
                    return;
                }
            }
            ReachedDeadState = true;
            Step($"DEAD STATE verified ({why}): {string.Join(", ", deadRooms)}");
        }
    }

    /// <summary>Levels_C3_F_v0.2 §1.4: IA Z-, IB X-, T Z- X-, CONNECT T_red -> D_red. No fatal routes (§1.5).</summary>
    public class LevelC3F1Autoplay : C3FAutoplay
    {
        public const string Id = "Level_C3_F1_SunTumbler";
        public override string LevelId => Id;
        /// <summary>Clear of every hatch the turns bring under the cube floor, inside both safety bands.</summary>
        public static readonly Vector3 CubeSafe = new Vector3(1.9f, 0f, 1.9f);

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. H -> IA; world Z- drops IA_02 (centred on the east wall) to the floor");
            yield return Cross("Socket_H_01", "Room_IA");
            if (Passed == false) yield break;
            yield return RotateAbout(RotationAxis.Z, -1, RoomPos("Room_IA") + CubeSafe);
            if (Passed == false) yield break;
            if (!Check(m_Graph.FrameOf("Socket_IA_02").Class == DoorClass.FloorHatch, "IA_02 is a floor hatch")) yield break;
            yield return Cross("Socket_IA_02", "Room_IB", RoomPos("Room_IB"));
            if (Passed == false) yield break;

            Step("2. IB: X- turns the north skylight overhead; its light falls through IB_02 onto D's west flower");
            yield return WaitForPower("Socket_D_02", false);
            if (Passed == false) yield break;
            yield return RotateAbout(RotationAxis.X, -1, RoomPos("Room_IB"));
            if (Passed == false) yield break;
            yield return WaitForBeam("Sensor_D_W", true);
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_D_02", true);
            if (Passed == false) yield break;
            yield return Cross("Socket_IB_02", "Room_D", At("Room_D", -1.5f, -1.5f));
            if (Passed == false) yield break;

            Step("3. D -> T; Z- then X- (pose 21): sunlight on T_red, T_01 under the feet");
            yield return Cross("Socket_D_02", "Room_T");
            if (Passed == false) yield break;
            Vector3 safe = RoomPos("Room_T") + CubeSafe;
            if (Route == "TemptPose1")
            {
                Step("TEMPT: X+ alone puts the south skylight's shaft on T_red, but T_01 goes to the ceiling");
                yield return RotateAbout(RotationAxis.X, 1, safe);
                if (Passed == false) yield break;
                yield return ConnectFromAim("Socket_T_red", "Socket_D_red");
                if (Passed == false) yield break;
                yield return WaitForBeam("Sensor_D_E", false);
                if (Passed == false) yield break;
                if (!Check(m_Graph.FrameOf("Socket_T_01").Class == DoorClass.CeilingHatch
                        && m_Graph.FrameOf("Socket_T_red").Class == DoorClass.HighWall, "pose 1 strands the player in T")) yield break;
                if (!Check(LightBeams() != null && LightBeams().Traces.Any(t => t.Segments.Count >= 2),
                        "the shaft does reach T_red and hops into D (it lands on D's ceiling)")) yield break;
                Pass();
                yield break;
            }
            yield return RotateAbout(RotationAxis.Z, -1, safe);
            if (Passed == false) yield break;
            yield return RotateAbout(RotationAxis.X, -1, safe);
            if (Passed == false) yield break;
            if (!Check(m_Graph.PlayerRoom.Pose.Index == 21 && m_Graph.FrameOf("Socket_T_01").Class == DoorClass.FloorHatch,
                    $"T at pose 21 with T_01 on the floor (pose {m_Graph.PlayerRoom.Pose.Index})")) yield break;

            Step("4. CONNECT T_red -> D_red; the beam lights D's east flower and D_03");
            yield return ConnectFromAim("Socket_T_red", "Socket_D_red");
            if (Passed == false) yield break;
            yield return WaitForBeam("Sensor_D_E", true);
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_D_03", true);
            if (Passed == false) yield break;
            yield return Cross("Socket_T_01", "Room_D", At("Room_D", -1.5f, -1.5f));
            if (Passed == false) yield break;

            if (StopBeforeExit) { Pass(); yield break; }
            Step("5. D_03 -> X, onto EXIT");
            yield return Cross("Socket_D_03", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    /// <summary>
    /// Levels_C3_F_v0.2 §2.4. Routes: "Main"; "FatalPit" (fold the light into A, cut A_c, jump into A2);
    /// "FatalEarlyDrop" (cut B_c and jump into B2 before the light is folded in).
    /// </summary>
    public class LevelC3F2Autoplay : C3FAutoplay
    {
        public const string Id = "Level_C3_F2_LightCut";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. H: cut the only exit and walk into the sun hall G");
            yield return StandAt(At("Room_H", 2.4f, 0f));
            if (Passed == false) yield break;
            yield return CutFromAim("Socket_H_c");
            if (Passed == false) yield break;
            yield return WalkThroughCut("Socket_H_c", "Room_G");
            if (Passed == false) yield break;

            Step("2. G: push the box off the flower; the red door G_r wakes up");
            yield return WaitForPower("Socket_G_r", false);
            if (Passed == false) yield break;
            MovableBody box = MovableBody.All.FirstOrDefault(b => b.Id == "Box_G");
            if (!Check(box != null, "level has Box_G")) yield break;
            yield return StandAt(At("Room_G", 1f, 2.3f));
            if (Passed == false) yield break;
            yield return PushBoxTo(box, Vector3.back, At("Room_G", 1f, -1f) + Vector3.up * 0.5f);
            if (Passed == false) yield break;
            yield return StandAt(At("Room_G", 2.6f, 1.6f));
            if (Passed == false) yield break;
            yield return WaitForBeam("Sensor_G", true);
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_G_r", true);
            if (Passed == false) yield break;

            Step("3. G: discover A_r through the north window; CONNECT G_r -> A_r; go to A");
            yield return DiscoverFrom(At("Room_G", 1.5f, 2.6f), "Socket_A_r");
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_G_r", "Socket_A_r");
            if (Passed == false) yield break;
            yield return Cross("Socket_G_r", "Room_A");
            if (Passed == false) yield break;

            if (Route == "FatalPit")
            {
                Step("FATAL: fold the light into A, cut A_c, jump into the empty pit A2");
                yield return StandAt(At("Room_A", -1f, 0f));
                if (Passed == false) yield break;
                yield return FoldFromAim("Socket_A_f", "Socket_G_f");
                if (Passed == false) yield break;
                yield return StandAt(At("Room_A", 0.35f, 0.9f));
                if (Passed == false) yield break;
                yield return CutFromAim("Socket_A_c");
                if (Passed == false) yield break;
                yield return DropThroughCut("Socket_A_c", "Room_A2");
                if (Passed == false) yield break;
                yield return WaitForBeam("Sensor_B2", false);
                if (Passed == false) yield break;
                VerifyDeadState("pit A2", "Room_A2");
                if (Passed != false) Pass();
                yield break;
            }

            Step("4. A: cut the shared wall into B (B looks exactly like A)");
            yield return StandAt(At("Room_A", 2.4f, -2f));
            if (Passed == false) yield break;
            yield return CutFromAim("Socket_A_w");
            if (Passed == false) yield break;
            yield return WalkThroughCut("Socket_A_w", "Room_B");
            if (Passed == false) yield break;

            if (Route == "FatalEarlyDrop")
            {
                Step("FATAL: cut B_c and jump into B2 before the light is folded in");
                yield return StandAt(At("Room_B", 0.35f, 0.9f));
                if (Passed == false) yield break;
                yield return CutFromAim("Socket_B_c");
                if (Passed == false) yield break;
                yield return DropThroughCut("Socket_B_c", "Room_B2");
                if (Passed == false) yield break;
                yield return WaitForBeam("Sensor_B2", false);
                if (Passed == false) yield break;
                yield return WaitForPower("Socket_B2_x", false);
                if (Passed == false) yield break;
                VerifyDeadState("dark B2", "Room_B2");
                if (Passed != false) Pass();
                yield break;
            }

            Step("5. B: FOLD B_f -> G_f; the shaft lands on B_c. Cut it, check the lit flower below, jump");
            yield return StandAt(At("Room_B", -1f, 0f));
            if (Passed == false) yield break;
            yield return FoldFromAim("Socket_B_f", "Socket_G_f");
            if (Passed == false) yield break;
            yield return StandAt(At("Room_B", 0.35f, 0.9f));
            if (Passed == false) yield break;
            yield return CutFromAim("Socket_B_c");
            if (Passed == false) yield break;
            yield return WaitForBeam("Sensor_B2", true);
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_B2_x", true);
            if (Passed == false) yield break;
            yield return DropThroughCut("Socket_B_c", "Room_B2");
            if (Passed == false) yield break;

            if (StopBeforeExit) { Pass(); yield break; }
            Step("6. B2_x -> X, onto EXIT");
            yield return Cross("Socket_B2_x", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    /// <summary>
    /// Levels_C3_F_v0.2 §3.5. Routes: "Main"; "FatalEarlyQ" (connect E_r -> Q_r from the overlook and walk in);
    /// "FatalDarkDrop" (fold T_f -> R_f in the dark pose 10, drop to R, connect to Q, drop, then cut and jump into
    /// the dark hall X); "FatalPit" (main up to Q, then cut the floor decoy Q_k and drop into K).
    /// </summary>
    public class LevelC3F3Autoplay : C3FAutoplay
    {
        public const string Id = "Level_C3_F3_Origami";
        public override string LevelId => Id;
        public static readonly Vector3 CubeSafe = new Vector3(1.9f, 0f, 1.9f);
        /// <summary>
        /// The dark pose used by the documented "FatalDarkDrop" route: Z+ Z+ (pose 10). Pose 4 (X+ X+) also leaves T_f
        /// dark underfoot, but a full-speed run into the hatch there falls past the traversal trigger (reported).
        /// </summary>
        public const int DarkPose = 10;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. E (overlook): find T_f, Q_r and S_r on the roofs below");
            // Witness spots from physical_model.py's CLAIM gaze table (Levels_C3_F_v0.2 §3.4).
            var spots = new (string socket, float x, float z)[]
                { ("Socket_T_f", -0.14f, -3.64f), ("Socket_Q_r", -0.14f, -3.14f), ("Socket_S_r", 1.86f, -0.64f) };
            foreach (var (socket, x, z) in spots)
            {
                yield return DiscoverFrom(At("Room_E", x, z), socket);
                if (Passed == false) yield break;
            }

            if (Route == "FatalEarlyQ")
            {
                Step("FATAL: CONNECT E_r -> Q_r and walk straight in");
                yield return ConnectFromAim("Socket_E_r", "Socket_Q_r");
                if (Passed == false) yield break;
                yield return Cross("Socket_E_r", "Room_Q", At("Room_Q", -1f, 2f));
                if (Passed == false) yield break;
                yield return WaitForBeam("Sensor_X", false);
                if (Passed == false) yield break;
                VerifyDeadState("entered Q with no light chain", "Room_Q", "Room_X", "Room_K");
                if (Passed != false) Pass();
                yield break;
            }

            Step("2. Scout: CONNECT E_r -> S_r, look at R's roof from S, come back");
            yield return ConnectFromAim("Socket_E_r", "Socket_S_r");
            if (Passed == false) yield break;
            yield return Cross("Socket_E_r", "Room_S");
            if (Passed == false) yield break;
            yield return DiscoverFrom(At("Room_S", 2.36f, -3.64f), "Socket_R_f");
            if (Passed == false) yield break;
            yield return Cross("Socket_S_r", "Room_E");
            if (Passed == false) yield break;

            Step("3. FOLD E_f -> T_f and drop into the cube from its top panel");
            yield return StandAt(At("Room_E", -1.5f, 0f));
            if (Passed == false) yield break;
            yield return FoldFromAim("Socket_E_f", "Socket_T_f");
            if (Passed == false) yield break;
            Vector3 safe = RoomPos("Room_T") + CubeSafe;
            yield return Cross("Socket_E_f", "Room_T", safe);
            if (Passed == false) yield break;

            // FatalDarkDrop[N]: a pose N with T_f underfoot but no light on it (4 = X+ X+, 10 = Z+ Z+, 15 = X+ Z+ X+).
            bool dark = Route.StartsWith("FatalDarkDrop");
            int darkPose = !dark ? 12 : Route == "FatalDarkDrop" ? DarkPose : int.Parse(Route.Substring("FatalDarkDrop".Length));
            var turns = darkPose == 4 ? new[] { (RotationAxis.X, 1), (RotationAxis.X, 1) }
                : darkPose == 10 ? new[] { (RotationAxis.Z, 1), (RotationAxis.Z, 1) }
                : darkPose == 15 ? new[] { (RotationAxis.X, 1), (RotationAxis.Z, 1), (RotationAxis.X, 1) }
                : new[] { (RotationAxis.X, 1), (RotationAxis.Z, -1), (RotationAxis.X, 1) };
            Step(dark ? $"4. T: dark pose {darkPose}: T_f is underfoot but no light lands on it"
                      : "4. T: X+ Z- X+ (pose 12): the north skylight's shaft lands on T_f, now underfoot");
            foreach (var (axis, direction) in turns)
            {
                yield return RotateAbout(axis, direction, safe);
                if (Passed == false) yield break;
            }
            int pose = m_Graph.PlayerRoom.Pose.Index;
            if (!Check(pose == darkPose && m_Graph.FrameOf("Socket_T_f").Class == DoorClass.FloorHatch,
                    $"T_f on the floor at pose {pose}")) yield break;

            Step("5. FOLD T_f -> R_f (closes the way back to E), drop into R with the light");
            yield return FoldFromAim("Socket_T_f", "Socket_R_f");
            if (Passed == false) yield break;
            yield return Cross("Socket_T_f", "Room_R", At("Room_R", -1.5f, 2f));
            if (Passed == false) yield break;

            Step("6. R: CONNECT R_r -> Q_r (the red hatch the shaft falls on); drop into Q");
            yield return StandAt(At("Room_R", -1.5f, 2f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_R_r", "Socket_Q_r");
            if (Passed == false) yield break;
            yield return Cross("Socket_R_r", "Room_Q", At("Room_Q", 0f, 0.5f));
            if (Passed == false) yield break;

            if (Route == "FatalPit")
            {
                Step("FATAL: cut the floor decoy Q_k and drop into the pit K");
                yield return StandAt(At("Room_Q", -1.5f, 0.6f));
                if (Passed == false) yield break;
                yield return CutFromAim("Socket_Q_k");
                if (Passed == false) yield break;
                yield return DropThroughCut("Socket_Q_k", "Room_K");
                if (Passed == false) yield break;
                VerifyDeadState("pit K", "Room_K");
                if (Passed != false) Pass();
                yield break;
            }

            Step("7. Q: the shaft hits the east-wall cut; cut it, the light falls into the hall X");
            yield return StandAt(At("Room_Q", 2.0f, 0.5f));
            if (Passed == false) yield break;
            yield return WaitForBeam("Sensor_X", false);
            if (Passed == false) yield break;
            yield return CutFromAim("Socket_Q_c");
            if (Passed == false) yield break;
            yield return WaitForBeam("Sensor_X", !dark);
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_X_g", !dark);
            if (Passed == false) yield break;

            Step("8. Jump from the cut into the hall (4 m)");
            yield return WalkThroughCut("Socket_Q_c", "Room_X");
            if (Passed == false) yield break;
            if (dark)
            {
                VerifyDeadState("dark hall X", "Room_X");
                if (Passed != false) Pass();
                yield break;
            }

            if (StopBeforeExit) { Pass(); yield break; }
            Step("9. X_g -> Z, onto EXIT");
            yield return Cross("Socket_X_g", "Room_Z");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }
}
