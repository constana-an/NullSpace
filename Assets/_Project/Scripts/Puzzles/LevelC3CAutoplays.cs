using System.Collections;
using System.Linq;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Wing-C robots use the same verb controllers, motor and box pushes as the player.</summary>
    public abstract class C3CAutoplay : AutoplayRunner
    {
        protected MovableBody Box(string id) => MovableBody.All.SingleOrDefault(b => b.Id == id);

        protected IEnumerator MoveTo(Vector3 feet, float tolerance = 0.12f)
        {
            m_Camera.SetPitch(0f);
            yield return WalkTo(feet, tolerance, 12f);
            Check(Vector3.ProjectOnPlane(feet - m_Motor.FeetPosition, m_Motor.Up).magnitude < tolerance + 0.12f,
                $"walked to {feet} (at {m_Motor.FeetPosition})");
        }

        // Same visible-patch search as C1BAutoplay.DiscoverFrom; no discovery is arranged in the graph.
        public static Vector3? BestGazePoint(SocketGazeDiscovery gaze, DoorFrame frame, Vector3 eye, string socket)
        {
            const int n = 9;
            var visible = new bool[n, n];
            var points = new Vector3[n, n];
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                points[i, j] = frame.Center + frame.Right * ((i / 8f - 0.5f) * frame.Width * 0.9f)
                    + frame.Up * ((j / 8f - 0.5f) * frame.Height * 0.9f);
                visible[i, j] = gaze.FindGazedSocket(eye, (points[i, j] - eye).normalized) == socket;
            }
            Vector3? best = null;
            int score = -1;
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (!visible[i, j]) continue;
                int neighbours = 0;
                for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(8, i + 1); a++)
                for (int b = Mathf.Max(0, j - 1); b <= Mathf.Min(8, j + 1); b++)
                    if (visible[a, b]) neighbours++;
                if (neighbours <= score) continue;
                score = neighbours;
                best = points[i, j];
            }
            return best;
        }

        protected IEnumerator DiscoverFrom(Vector3 feet, string socket)
        {
            yield return MoveTo(feet, 0.08f);
            if (Passed == false) yield break;
            var gaze = FindAnyObjectByType<SocketGazeDiscovery>();
            for (int attempt = 0; attempt < 3 && !m_Graph.Graph.Socket(socket).IsDiscovered; attempt++)
            {
                Vector3? aim = BestGazePoint(gaze, m_Graph.FrameOf(socket), m_Camera.transform.position, socket);
                if (!Check(aim.HasValue, $"{socket} has a real gaze line from {m_Camera.transform.position}")) yield break;
                yield return Aim(aim.Value);
                yield return Until(() => m_Graph.Graph.Socket(socket).IsDiscovered, 1.5f);
            }
            m_Camera.SetPitch(0f);
            Check(m_Graph.Graph.Socket(socket).IsDiscovered, socket + " discovered through glass");
        }

        protected IEnumerator FoldPanels(string source, string target)
        {
            var fold = FindAnyObjectByType<FoldController>();
            yield return Aim(m_Graph.FrameOf(source).Center);
            if (!Check(fold != null && fold.Enter(), "entered FOLD")) yield break;
            fold.Confirm();
            if (!Check(fold.Source == source && fold.SelectTarget(target), $"FOLD {source} -> {target} offered")) yield break;
            fold.Confirm();
            if (!Check(fold.LastResult != null && fold.LastResult.Succeeded,
                    $"FOLD accepted ({fold.LastResult?.Rejection})")) yield break;
            yield return Until(() => fold.Mode == FoldMode.Idle, FoldController.FoldSeconds + 2f);
            m_Camera.SetPitch(0f);
            Check(fold.Mode == FoldMode.Idle && m_Graph.Graph.PartnerOf(source) == target
                && !m_Graph.IsHeldClosed(source) && !m_Graph.IsHeldClosed(target), "fold animation released both panels");
        }

        protected IEnumerator CutPanel(string socket, Vector3 aim)
        {
            yield return Aim(aim);
            var cut = m_Motor.GetComponent<CutInteraction>();
            if (!Check(cut != null, "player has CutInteraction")) yield break;
            m_Motor.ClearInput();
            float end = Time.time + CutInteraction.HoldSeconds + 2f;
            bool first = true;
            try
            {
                while (!m_Graph.Graph.IsCut(socket) && Time.time < end)
                {
                    cut.RefreshAim(true);
                    if (cut.AimedCut != socket)
                    {
                        Fail($"cut aim is {socket} (got {cut.AimedCut})");
                        yield break;
                    }
                    cut.Tick(first, true);
                    first = false;
                    yield return null;
                }
            }
            finally { cut.CancelHold(); }
            if (!Check(m_Graph.Graph.IsCut(socket), socket + " opened by a full interact hold")) yield break;
            yield return Wait(RoomGraphManager.CutAnimationSeconds + 0.1f);
            m_Camera.SetPitch(0f);
        }

        // Kept here for chapter-3 scenarios; these two levels deliberately enable neither rotation nor light beams.
        protected IEnumerator RotateOnAxis(Vector3 safeFeet, RotationAxis axis, int direction)
        {
            yield return MoveTo(safeFeet);
            if (Passed == false) yield break;
            if (!Check(m_Rotation != null && m_Rotation.TryEnterPreview(), "rotation preview at safe interior spot")) yield break;
            if (m_Rotation.SelectedAxis != axis) m_Rotation.CycleAxis();
            if (!Check(m_Rotation.SelectedAxis == axis, "rotation axis " + axis)) yield break;
            m_Rotation.SelectDirection(direction);
            int before = m_Rotation.CompletedRotations;
            if (!Check(m_Rotation.Confirm(), $"rotation accepted ({m_Rotation.LastRejection})")) yield break;
            yield return Until(() => m_Rotation.Mode == RotateMode.Idle, 5f);
            Check(m_Rotation.CompletedRotations == before + 1, "rotation committed");
        }

        protected IEnumerator WaitForPower(string socket, bool powered = true)
        {
            yield return Until(() => m_Graph.Graph.IsPowered(socket) == powered, 4f);
            yield return Wait(0.2f); // beyond the plate / sensor debounce, after the robot has stopped pushing
            Check(m_Graph.Graph.IsPowered(socket) == powered, $"{socket} power remains {powered}");
        }

        protected IEnumerator Cross(string socket, string room)
        {
            DoorFrame frame = m_Graph.FrameOf(socket);
            int count = m_Traversal.TraversalCount;
            m_Camera.SetPitch(0f);
            yield return WalkThrough(frame.Center + frame.Normal * 3f, count + 1, 12f);
            Check(InRoom(room) && m_Traversal.TraversalCount == count + 1,
                $"crossed {socket} into {room} (in {PlayerRoomId})");
        }

        // Unlike WalkTo, reaching the hole's x/z in mid-air does not finish the drop.
        public static IEnumerator WalkIntoCut(PlayerMotor motor, PlayerCamera camera, RoomGraphManager graph,
            string socket, string room)
        {
            DoorFrame hole = graph.FrameOf(socket);
            Vector3 up = motor.Up;
            float end = Time.time + 12f;
            camera.SetPitch(0f);
            try
            {
                while (Time.time < end && graph.PlayerRoom?.RoomId != room
                    && Vector3.Dot(motor.FeetPosition - hole.FloorPoint, up) >= -1f)
                {
                    float angle = ObjectPushRobot.TurnToward(motor, camera, hole.Center - motor.FeetPosition);
                    // Approach slowly: releasing input cannot brake the motor's airborne momentum.
                    motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up * 0.25f : Vector2.zero;
                    yield return null;
                }
            }
            finally { motor.ClearInput(); }
        }

        protected IEnumerator DropThrough(string socket, string room, float floorY)
        {
            int count = m_Traversal.TraversalCount;
            yield return WalkIntoCut(m_Motor, m_Camera, m_Graph, socket, room);
            yield return Until(() => InRoom(room) && m_Motor.IsGrounded && m_Motor.HorizontalSpeed < 0.05f, 5f);
            Check(InRoom(room) && m_Motor.IsGrounded && m_Motor.FeetPosition.y >= floorY - 0.05f
                && m_Motor.FeetPosition.y < floorY + 1.15f && m_Motor.HorizontalSpeed < 0.05f,
                $"{socket}: expected grounded in {room}, floor/box-top y={floorY:F2}..{floorY + 1.15f:F2}; "
                + $"actual room={PlayerRoomId}, feet={m_Motor.FeetPosition}, grounded={m_Motor.IsGrounded}, velocity={m_Motor.Velocity}");
            Check(count == m_Traversal.TraversalCount && !m_Traversal.IsTransitioning && m_Traversal.FadeAlpha == 0f,
                "cut fall is physical, with no traversal or fade");
        }

        protected IEnumerator PushBoxTo(MovableBody box, Vector3 axis, Vector3 target)
        {
            float end = Time.time + 12f;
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
            Check(Mathf.Abs(Vector3.Dot(delta, axis)) < 0.22f
                && Vector3.ProjectOnPlane(delta, axis).magnitude < 0.16f,
                $"box reached {target} along {axis} (at {box.transform.position})");
        }

        protected IEnumerator SendBoxThroughFold(MovableBody box, string socket, string room)
        {
            ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(m_Motor, m_Camera, m_Graph, box, socket, 15f, o => outcome = o);
            if (!Check(outcome == ObjectPushRobot.Outcome.Traversed && box.Room.RoomId == room,
                    $"box crossed {socket} into {room} ({outcome}, rejection {box.Traversal.LastRejection})")) yield break;
            yield return Cross(socket, room);
            if (Passed == false) yield break;
            yield return Until(() => box.IsGrounded, 3f);
            Check(box.IsGrounded, "box grounded after Fold arrival / player exit nudge");
        }
    }

    /// <summary>Levels_C3_C_v0.2 §1.6: upper plate first, physical floor cut, wall cut, powered Fixed exit.</summary>
    public class LevelC3C1Autoplay : C3CAutoplay
    {
        public const string Id = "Level_C3_C1_MeasureTwice";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            MovableBody box = Box("Box_U");
            if (!Check(box != null, "Box_U exists")) yield break;
            Step("1. H: discover U_f through glass; fold H_f -> U_f; enter U");
            yield return DiscoverFrom(new Vector3(-3.64f, 4f, -3.64f), "Socket_U_f");
            if (Passed == false) yield break;
            yield return FoldPanels("Socket_H_f", "Socket_U_f");
            if (Passed == false) yield break;
            yield return MoveTo(new Vector3(0f, 4f, 2f));
            if (Passed == false) yield break;
            yield return Cross("Socket_H_f", "Room_U");
            if (Passed == false) yield break;

            Step("2. U: go around the box to its west side; push east onto Plate_U");
            yield return MoveTo(new Vector3(8.5f, 4f, 2.9f));
            if (Passed == false) yield break;
            yield return MoveTo(new Vector3(5.45f, 4f, 2.9f));
            if (Passed == false) yield break;
            yield return MoveTo(new Vector3(5.45f, 4f, 1.5f), 0.06f);
            if (Passed == false) yield break;
            yield return PushBoxTo(box, Vector3.right, new Vector3(10.5f, 4.51f, 1.5f));
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_T_exit");
            if (Passed == false) yield break;
            if (!Check(m_Graph.Graph.IsPowered("Socket_X_entry"), "both Fixed exit ends powered")) yield break;

            Step("3. U: step over the ridge; cut U_c from its rim; fall into L");
            yield return MoveTo(new Vector3(8.5f, 4f, 1.5f));
            if (Passed == false) yield break;
            yield return MoveTo(new Vector3(8.5f, 4f, -0.5f));
            if (Passed == false) yield break;
            yield return MoveTo(new Vector3(10.5f, 4f, -3f));
            if (Passed == false) yield break;
            yield return CutPanel("Socket_U_c", new Vector3(9.35f, 3.875f, -2.85f));
            if (Passed == false) yield break;
            yield return DropThrough("Socket_U_c", "Room_L", 0f);
            if (Passed == false) yield break;

            Step("4. L: cut the north wall and walk physically into T");
            yield return MoveTo(new Vector3(8.5f, 0f, 2.2f));
            if (Passed == false) yield break;
            yield return CutPanel("Socket_L_wall", m_Graph.FrameOf("Socket_L_wall").Center);
            if (Passed == false) yield break;
            int before = m_Traversal.TraversalCount;
            yield return MoveTo(new Vector3(8.5f, 0f, 8.5f));
            if (Passed == false) yield break;
            if (!Check(InRoom("Room_T") && before == m_Traversal.TraversalCount, "wall cut has no teleport")) yield break;

            Step("5. T: take the powered Fixed exit to X and reach EXIT");
            yield return WaitForPower("Socket_T_exit");
            if (Passed == false) yield break;
            yield return MoveTo(new Vector3(10.5f, 0f, 8.5f));
            if (Passed == false) yield break;
            yield return Cross("Socket_T_exit", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    /// <summary>Levels_C3_C_v0.2 §2.6: send box through Fold, cut under it, wait for the plate, then follow.</summary>
    public class LevelC3C2Autoplay : C3CAutoplay
    {
        public const string Id = "Level_C3_C2_PaperWeight";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            MovableBody box = Box("Box_A");
            if (!Check(box != null, "Box_A exists")) yield break;
            Step("1. A: inspect P below; discover B_f through glass; fold A_f -> B_f");
            yield return MoveTo(new Vector3(3.36f, 4f, 0f));
            if (Passed == false) yield break;
            yield return Aim(new Vector3(14f, 0.025f, 0f));
            yield return Wait(0.3f);
            yield return DiscoverFrom(new Vector3(-1.14f, 4f, -3.64f), "Socket_B_f");
            if (Passed == false) yield break;
            yield return FoldPanels("Socket_A_f", "Socket_B_f");
            if (Passed == false) yield break;

            Step("2. A: push north through A_f, follow into B, then push south to B_good");
            yield return SendBoxThroughFold(box, "Socket_A_f", "Room_B");
            if (Passed == false) yield break;
            yield return PushBoxTo(box, Vector3.back, new Vector3(14f, 4.51f, 0f));
            if (Passed == false) yield break;

            Step("3. B: inspect the empty store below A through the west window");
            yield return MoveTo(new Vector3(11.8f, 4f, 2f));
            if (Passed == false) yield break;
            yield return MoveTo(new Vector3(10.36f, 4f, 0f));
            if (Passed == false) yield break;
            yield return Aim(new Vector3(0f, 0.025f, 0f));
            yield return Wait(0.3f);

            Step("4. B: cut the exposed corner beside the box; let the box fall before the player");
            yield return MoveTo(new Vector3(11.8f, 4f, -2f));
            if (Passed == false) yield break;
            yield return MoveTo(new Vector3(16f, 4f, -2f));
            if (Passed == false) yield break;
            int boxTraversals = box.Traversal.TraversalCount;
            yield return CutPanel("Socket_B_good", new Vector3(14.85f, 3.875f, -0.85f));
            if (Passed == false) yield break;
            yield return Until(() => box.Room.RoomId == "Room_P" && box.IsGrounded, 5f);
            if (!Check(box.Room.RoomId == "Room_P" && box.IsGrounded && InRoom("Room_B")
                    && Vector3.ProjectOnPlane(box.transform.position - new Vector3(14f, 0.51f, 0f), Vector3.up).magnitude < 0.35f
                    && Mathf.Abs(box.transform.position.y - 0.51f) < 0.05f
                    && box.Traversal.TraversalCount == boxTraversals,
                    $"box fell physically onto Plate_P first (at {box.transform.position}, room {box.Room.RoomId})")) yield break;
            yield return WaitForPower("Socket_P_exit");
            if (Passed == false) yield break;
            if (!Check(m_Graph.Graph.IsPowered("Socket_X_entry"), "both Fixed exit ends powered")) yield break;

            Step("5. B: fall through the same hole, walk off the box, then take P_exit -> X");
            yield return DropThrough("Socket_B_good", "Room_P", 0f);
            if (Passed == false) yield break;
            // Beyond the box-top step-off's airborne drift, so WalkTo finishes on the lower floor.
            yield return MoveTo(new Vector3(17f, 0f, 0f));
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_P_exit");
            if (Passed == false) yield break;
            yield return Cross("Socket_P_exit", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }
}
