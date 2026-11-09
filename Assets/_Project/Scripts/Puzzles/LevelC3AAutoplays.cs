using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Chapter-3 wing-A robots. All verbs go through the player-facing controllers.</summary>
    public abstract class C3AAutoplay : AutoplayRunner
    {
        public static readonly Vector3 SafeFeet = new Vector3(1.9f, 0f, 1.9f);
        public static readonly Vector3 EntryLookFeet = new Vector3(-17.14f, 10f, -3.64f);
        public static readonly Vector3 ObservatoryLookFeet = new Vector3(-11.2f, 0f, 0f);

        protected FoldController Fold => FindAnyObjectByType<FoldController>();

        protected IEnumerator FoldFromAim(string source, string target)
        {
            yield return Aim(m_Graph.FrameOf(source).Center);
            if (!Check(Fold != null && Fold.Enter(), "entered FOLD")) yield break;
            if (!Check(Fold.AimedPanel == source, $"aiming at {source} (got {Fold.AimedPanel})")) yield break;
            Fold.Confirm();
            if (!Check(Fold.Mode == FoldMode.SelectTarget && Fold.SelectTarget(target), $"{target} offered as a fold target")) yield break;
            Fold.Confirm();
            if (!Check(Fold.LastResult != null && Fold.LastResult.Succeeded,
                    $"FOLD {source} -> {target} accepted ({Fold.LastResult?.Rejection})")) yield break;
            yield return Until(() => Fold.Mode == FoldMode.Idle, 3f);
            Check(Fold.Mode == FoldMode.Idle && m_Graph.Graph.PartnerOf(source) == target
                && !m_Graph.IsHeldClosed(source) && !m_Graph.IsHeldClosed(target), "fold animation finished and holds released");
            m_Camera.SetPitch(0f);
        }

        protected IEnumerator HoldCut(string socketId)
        {
            var cut = m_Motor.GetComponent<CutInteraction>();
            if (!Check(cut != null && LevelInfo.IsAllowed(LevelInfo.Find(), PlayerVerb.Cut), "CUT is available")) yield break;
            yield return Aim(m_Graph.FrameOf(socketId).Center);
            cut.RefreshAim(true);
            if (!Check(cut.AimedCut == socketId, $"aiming within cut range at {socketId}")) yield break;
            float end = Time.time + CutInteraction.HoldSeconds + 2f;
            bool pressed = true;
            try
            {
                while (!m_Graph.Graph.IsCut(socketId) && Time.time < end)
                {
                    cut.RefreshAim(true);
                    cut.Tick(pressed, true);
                    pressed = false;
                    yield return null;
                }
            }
            finally { cut.CancelHold(); }
            Check(m_Graph.Graph.IsCut(socketId), $"{socketId} cut after a continuous hold");
            m_Camera.SetPitch(0f);
        }

        protected IEnumerator RotateAbout(RotationAxis axis, int direction)
        {
            // The world-space spot clears the centre hatch by > 1 m and lies in both safety bands.
            yield return WalkTo(SafeFeet, 0.08f, 10f);
            if (!Check(InRoom("Room_T") && m_Motor.IsGrounded
                    && Vector3.ProjectOnPlane(m_Motor.FeetPosition - SafeFeet, m_Motor.Up).magnitude < 0.2f,
                    "standing at the safe rotation spot inside T")) yield break;
            m_Camera.SetPitch(0f);
            RoomShell room = m_Graph.PlayerRoom;
            RoomPose expected = room.Pose.Turn(axis, direction);
            if (!Check(m_Rotation.TryEnterPreview(), $"rotation preview accepted ({m_Rotation.LastRejection})")) yield break;
            if (m_Rotation.SelectedAxis != axis) m_Rotation.CycleAxis();
            m_Rotation.SelectDirection(direction);
            if (!Check(m_Rotation.SelectedAxis == axis && m_Rotation.Direction == direction && m_Rotation.Confirm(),
                    $"world {axis}{(direction > 0 ? "+" : "-")} accepted ({m_Rotation.LastRejection})")) yield break;
            yield return Until(() => m_Rotation.Mode == RotateMode.Idle, 5f);
            yield return Wait(0.3f);
            Check(m_Rotation.Mode == RotateMode.Idle && room.Pose == expected && m_Motor.IsGrounded,
                $"rotation committed pose {expected.Index}; player remains grounded");
        }

        /// <summary>Walk into a wall door, or stop over a hatch and fall in; steer high T arrivals clear of its open floor hatch.</summary>
        protected IEnumerator Cross(string source, string destinationRoom)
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
                yield return WalkTo(approach, 0.1f, 10f);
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
                        ? Vector2.zero : new Vector2(0f, hatch ? Mathf.Clamp(to.magnitude / 0.8f, 0.25f, 1f) : 1f);
                }
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => InRoom(destinationRoom), 0.5f);
            if (!Check(m_Traversal.TraversalCount == before + 1 && InRoom(destinationRoom),
                    $"{source} reached {destinationRoom} (in {PlayerRoomId}, feet {m_Motor.FeetPosition})")) yield break;
            string arrival = m_Graph.Graph.PartnerOf(source);
            if (destinationRoom == "Room_T" && m_Graph.FrameOf(arrival).Class == DoorClass.HighWall)
            {
                // No-input air control preserves the incoming speed: drifting straight inward can hit T_02 again.
                float landBy = Time.time + 5f;
                while (!m_Motor.IsGrounded && m_Traversal.TraversalCount == before + 1 && Time.time < landBy)
                {
                    float angle = TurnToward(Vector3.ProjectOnPlane(SafeFeet - m_Motor.FeetPosition, m_Motor.Up));
                    m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
                m_Motor.MoveInput = Vector2.zero;
            }
            yield return Until(() => m_Motor.IsGrounded && !m_Traversal.IsTransitioning, 5f);
            Check(m_Motor.IsGrounded && InRoom(destinationRoom) && m_Traversal.TraversalCount == before + 1,
                $"landed inside {destinationRoom} without re-entering an open hatch");
        }

        protected IEnumerator WaitForPower(string socketId, bool powered)
        {
            // Pressure plates and light sensors both debounce; a frame count is not a duration in batch mode.
            yield return Until(() => m_Graph.Graph.IsPowered(socketId) == powered, 2f);
            yield return Wait(0.15f);
            Check(m_Graph.Graph.IsPowered(socketId) == powered, $"{socketId} powered={powered}");
        }

        protected IEnumerator WaitForBeam(string sensorId, bool lit)
        {
            LightSensor sensor = FindObjectsByType<LightSensor>(FindObjectsSortMode.None).FirstOrDefault(s => s.Id == sensorId);
            if (!Check(sensor != null, $"level has light sensor {sensorId}")) yield break;
            yield return Until(() => sensor.IsActive == lit, 2f);
            yield return Wait(0.15f);
            Check(sensor.IsActive == lit, $"{sensorId} lit={lit}");
        }

        protected IEnumerator DiscoverFrom(Vector3 feet, string socketId)
        {
            var gaze = FindAnyObjectByType<SocketGazeDiscovery>();
            yield return WalkTo(feet, 0.08f, 10f);
            yield return Wait(0.2f);
            for (int attempt = 0; attempt < 3 && !m_Graph.Graph.Socket(socketId).IsDiscovered; attempt++)
            {
                Vector3 eye = m_Camera.transform.position;
                Vector3? aim = FindGazePoint(gaze, m_Graph, eye, socketId);
                if (!Check(aim.HasValue, $"{socketId} has a real gaze line from {feet} (eye {eye})")) yield break;
                yield return Aim(aim.Value);
                yield return Until(() => m_Graph.Graph.Socket(socketId).IsDiscovered, 1.5f);
            }
            m_Camera.SetPitch(0f);
            Check(m_Graph.Graph.Socket(socketId).IsDiscovered, $"{socketId} discovered by gaze dwell");
        }

        /// <summary>C1B's discovery search: choose the interior of the largest accepted patch of the real opening.</summary>
        public static Vector3? FindGazePoint(SocketGazeDiscovery gaze, RoomGraphManager graph, Vector3 eye, string socketId)
        {
            DoorFrame frame = graph.FrameOf(socketId);
            var ok = new bool[9, 9];
            var points = new Vector3[9, 9];
            for (int i = 0; i < 9; i++)
            for (int j = 0; j < 9; j++)
            {
                points[i, j] = frame.Center + frame.Right * ((i / 8f - 0.5f) * frame.Width * 0.9f)
                    + frame.Up * ((j / 8f - 0.5f) * frame.Height * 0.9f);
                ok[i, j] = gaze.FindGazedSocket(eye, (points[i, j] - eye).normalized) == socketId;
            }
            int best = -1;
            Vector3? result = null;
            for (int i = 0; i < 9; i++)
            for (int j = 0; j < 9; j++)
            {
                if (!ok[i, j]) continue;
                int score = 0;
                for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(8, i + 1); a++)
                for (int b = Mathf.Max(0, j - 1); b <= Mathf.Min(8, j + 1); b++)
                    if (ok[a, b]) score++;
                if (score > best) { best = score; result = points[i, j]; }
            }
            return result;
        }
    }

    /// <summary>Levels_C3_A_v0.2 §1.6: Z- to the box room, power both ends, fold back, X+ to the exit.</summary>
    public class LevelC3A1Autoplay : C3AAutoplay
    {
        public const string Id = "Level_C3_A1_Crosswise";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. E -> T; world Z- puts T_02 on the floor");
            yield return Cross("Socket_E_01", "Room_T");
            if (Passed == false) yield break;
            yield return RotateAbout(RotationAxis.Z, -1);
            if (Passed == false) yield break;
            Step("2. T_02 -> P_01; drop below the 1.6 m return sill");
            yield return Cross("Socket_T_02", "Room_P");
            if (Passed == false) yield break;

            Step("3. Push Box_P along +X two metres onto Plate_P");
            MovableBody box = MovableBody.All.FirstOrDefault(b => b.Id == "Box_P");
            if (!Check(box != null, "level has Box_P")) yield break;
            yield return WalkTo(new Vector3(11.8f, 0f, 1f), 0.08f, 10f);
            float end = Time.time + 12f;
            while (box.transform.position.x < 14.91f && Time.time < end)
            {
                if (!box.IsGrounded) { Fail("Box_P lost grounding while pushing across the tray lip"); yield break; }
                float angle = TurnToward(Vector3.right);
                m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return WalkTo(new Vector3(11.8f, 0f, -2f), 0.1f, 10f);
            yield return WaitForPower("Socket_T_03", true);
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_X_01", true);
            if (Passed == false) yield break;
            if (!Check(box.Room != null && box.Room.RoomId == "Room_P" && box.IsGrounded
                    && Vector3.Distance(box.transform.position, new Vector3(15f, 0.4f, 1f)) < 0.2f,
                    $"Box_P settled on the tray in P (at {box.transform.position})")) yield break;

            Step("4. FOLD P_f1 -> high T_f1, return and clear the panel");
            yield return FoldFromAim("Socket_P_f1", "Socket_T_f1");
            if (Passed == false) yield break;
            yield return Cross("Socket_P_f1", "Room_T");
            if (Passed == false) yield break;
            Step("5. World X+ puts powered T_03 on the floor");
            yield return RotateAbout(RotationAxis.X, 1);
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_T_03", true);
            if (Passed == false) yield break;
            yield return Cross("Socket_T_03", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    /// <summary>Levels_C3_A_v0.2 §2.6: gaze, ceiling arrival, X+ Z-, O's two-hole sightline, X+, refold to X.</summary>
    public class LevelC3A2Autoplay : C3AAutoplay
    {
        public const string Id = "Level_C3_A2_Gimbal";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. E: discover T_f1 through glass; FOLD E_f1 -> T_f1");
            yield return DiscoverFrom(EntryLookFeet, "Socket_T_f1");
            if (Passed == false) yield break;
            yield return FoldFromAim("Socket_E_f1", "Socket_T_f1");
            if (Passed == false) yield break;
            yield return Cross("Socket_E_f1", "Room_T");
            if (Passed == false) yield break;
            Step("2. T: world X+ then Z- aligns the floor door and both sight holes");
            yield return RotateAbout(RotationAxis.X, 1);
            if (Passed == false) yield break;
            yield return RotateAbout(RotationAxis.Z, -1);
            if (Passed == false) yield break;
            Step("3. T_02 -> O; discover X_f1 through glass and both holes");
            yield return Cross("Socket_T_02", "Room_O");
            if (Passed == false) yield break;
            yield return DiscoverFrom(ObservatoryLookFeet, "Socket_X_f1");
            if (Passed == false) yield break;
            Step("4. O -> T's floor hatch; walk clear, then world X+");
            yield return Cross("Socket_O_01", "Room_T");
            if (Passed == false) yield break;
            yield return RotateAbout(RotationAxis.X, 1);
            if (Passed == false) yield break;
            Step("5. FOLD floor T_f1 -> X_f1 replaces the entrance fold");
            yield return FoldFromAim("Socket_T_f1", "Socket_X_f1");
            if (Passed == false) yield break;
            if (!Check(m_Graph.Graph.IsSealed("Socket_E_f1") && m_Graph.Graph.ActiveFolds.Count == 1,
                    "entrance fold unfolded; only the exit fold remains")) yield break;
            yield return Cross("Socket_T_f1", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }
}
