using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Chapter-3 teaching robots. All verbs go through their player-facing controllers.</summary>
    public abstract class C3TAutoplay : AutoplayRunner
    {
        protected FoldController Fold => FindAnyObjectByType<FoldController>();

        protected IEnumerator GoTo(Vector3 feet)
        {
            yield return WalkTo(feet, 0.08f, 12f);
            Check(Vector3.ProjectOnPlane(feet - m_Motor.FeetPosition, m_Motor.Up).magnitude < 0.25f,
                $"reached {feet} (at {m_Motor.FeetPosition})");
        }

        // Same visible-patch search as C1BAutoplay.DiscoverFrom: a real ray through glass, followed by gaze dwell.
        protected IEnumerator DiscoverFrom(Vector3 feet, string socket)
        {
            yield return GoTo(feet);
            if (Passed == false) yield break;
            yield return Wait(0.2f);
            var gaze = FindAnyObjectByType<SocketGazeDiscovery>();
            for (int attempt = 0; attempt < 3 && !m_Graph.Graph.Socket(socket).IsDiscovered; attempt++)
            {
                Vector3? point = GazePoint(gaze, m_Graph.FrameOf(socket), m_Camera.transform.position, socket);
                if (!Check(point.HasValue, $"{socket} has a gaze line from {feet} (eye {m_Camera.transform.position})")) yield break;
                yield return Aim(point.Value);
                yield return Until(() => m_Graph.Graph.Socket(socket).IsDiscovered, 1.5f);
            }
            m_Camera.SetPitch(0f);
            Check(m_Graph.Graph.Socket(socket).IsDiscovered, socket + " discovered through glass");
        }

        // Public so focused PlayMode sightline checks use exactly the robot's query without changing discovery.
        public static Vector3? GazePoint(SocketGazeDiscovery gaze, DoorFrame frame, Vector3 eye, string socket)
        {
            var visible = new bool[9, 9];
            var points = new Vector3[9, 9];
            for (int i = 0; i < 9; i++)
            for (int j = 0; j < 9; j++)
            {
                points[i, j] = frame.Center + frame.Right * ((i / 8f - 0.5f) * frame.Width * 0.9f)
                    + frame.Up * ((j / 8f - 0.5f) * frame.Height * 0.9f);
                visible[i, j] = gaze.FindGazedSocket(eye, (points[i, j] - eye).normalized) == socket;
            }
            Vector3? best = null;
            int score = -1;
            for (int i = 0; i < 9; i++)
            for (int j = 0; j < 9; j++)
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

        protected IEnumerator FoldFromAim(string source, string target)
        {
            yield return Aim(m_Graph.FrameOf(source).Center);
            if (!Check(Fold != null && Fold.Enter(), "entered FOLD")) yield break;
            if (!Check(Fold.AimedPanel == source, $"aiming at {source} (got {Fold.AimedPanel})")) yield break;
            Fold.Confirm();
            if (!Check(Fold.SelectTarget(target), target + " offered as a Fold target")) yield break;
            Fold.Confirm();
            if (!Check(Fold.LastResult != null && Fold.LastResult.Succeeded,
                    $"fold {source} -> {target} accepted ({Fold.LastResult?.Rejection})")) yield break;
            yield return Until(() => Fold.Mode == FoldMode.Idle, 2f);
            m_Camera.SetPitch(0f);
            Check(Fold.Mode == FoldMode.Idle && m_Graph.Graph.PartnerOf(source) == target
                && !m_Graph.IsHeldClosed(source) && !m_Graph.IsMembraneSolid(source), "fold animation finished and source opened");
        }

        protected IEnumerator CutFromAim(string socket)
        {
            var cut = m_Motor.GetComponent<CutInteraction>();
            if (!Check(cut != null && LevelInfo.IsAllowed(LevelInfo.Find(), PlayerVerb.Cut), "CUT available")) yield break;
            yield return Aim(m_Graph.FrameOf(socket).Center);
            float end = Time.time + CutInteraction.HoldSeconds + 1f;
            bool first = true;
            while (!m_Graph.Graph.IsCut(socket) && Time.time < end)
            {
                cut.RefreshAim(true);
                if (!Check(cut.AimedCut == socket, "holding on " + socket)) { cut.CancelHold(); yield break; }
                cut.Tick(first, true);
                first = false;
                yield return null;
            }
            cut.Tick(false, false);
            Check(m_Graph.Graph.IsCut(socket), socket + " cut after the full hold");
            yield return Wait(RoomGraphManager.CutAnimationSeconds);
        }

        protected IEnumerator RotateAbout(RotationAxis axis, int direction, Vector3 safeFeet)
        {
            yield return GoTo(safeFeet); // authored interior spot, away from every door trigger / hatch
            if (Passed == false) yield break;
            if (!Check(m_Rotation != null && m_Rotation.TryEnterPreview(), "entered ROTATE at safe spot")) yield break;
            if (m_Rotation.SelectedAxis != axis) m_Rotation.CycleAxis();
            if (!Check(m_Rotation.SelectedAxis == axis, axis + " selected")) yield break;
            m_Rotation.SelectDirection(direction);
            if (!Check(m_Rotation.Direction == direction && m_Rotation.Confirm(), "axis turn accepted")) yield break;
            yield return Until(() => m_Rotation.Mode == RotateMode.Idle, 5f);
            Check(m_Rotation.Mode == RotateMode.Idle, "axis turn committed");
        }

        protected IEnumerator WaitForPower(string socket, bool powered = true)
        {
            yield return Until(() => m_Graph.Graph.IsPowered(socket) == powered, 3f);
            Check(m_Graph.Graph.IsPowered(socket) == powered, $"{socket} powered={powered}");
        }

        protected IEnumerator WaitForBeam(string sensorId, bool lit = true)
        {
            var sensor = FindObjectsByType<LightSensor>(FindObjectsSortMode.None).SingleOrDefault(s => s.Id == sensorId);
            if (!Check(sensor != null, "beam sensor " + sensorId + " exists")) yield break;
            yield return Until(() => sensor.IsActive == lit, 3f);
            Check(sensor.IsActive == lit, $"{sensorId} lit={lit}");
        }

        /// <summary>Stop intent at the mapping, including a hatch arrival: never walk blindly off the ledge.</summary>
        protected IEnumerator Cross(string source, string room, bool jump = false)
        {
            DoorFrame frame = m_Graph.FrameOf(source);
            int before = m_Traversal.TraversalCount;
            m_Camera.SetPitch(0f);
            if (frame.Category == DoorCategory.Floor)
                yield return WalkTo(frame.Center, 0.08f, 8f,
                    () => m_Traversal.IsTransitioning || m_Traversal.TraversalCount > before);
            else
            {
                yield return GoTo(frame.Center - frame.Normal * 1.8f);
                if (Passed == false) yield break;
                float end = Time.time + 8f, nextJump = 0f;
                while (m_Traversal.TraversalCount == before && Time.time < end)
                {
                    if (m_Traversal.IsTransitioning) m_Motor.ClearInput();
                    else
                    {
                        float angle = TurnToward(frame.Normal);
                        m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                        if (jump && Mathf.Abs(angle) < 10f && m_Motor.IsGrounded && Time.time >= nextJump
                            && Vector3.Dot(frame.Center - m_Motor.FeetPosition, frame.Normal) < 1f)
                        { m_Motor.RequestJump(); nextJump = Time.time + 0.75f; }
                    }
                    yield return null;
                }
            }
            m_Motor.ClearInput();
            yield return Until(() => m_Traversal.TraversalCount > before && !m_Traversal.IsTransitioning && InRoom(room), 4f);
            if (!Check(m_Traversal.TraversalCount == before + 1 && InRoom(room),
                    $"{source} crossed once into {room} (count {m_Traversal.TraversalCount}, room {PlayerRoomId})")) yield break;
            yield return Until(() => m_Motor.IsGrounded, 4f);
            Check(m_Motor.IsGrounded, $"landed in {room} at {m_Motor.FeetPosition}");
        }

        protected IEnumerator PushKeyBox()
        {
            var box = MovableBody.All.SingleOrDefault(b => b.Id == "Box_K");
            if (!Check(box != null && box.Room.RoomId == "Room_K", "Box_K in the key room")) yield break;
            // Approach around the box, then push along +Z using the motor's normal collision hook.
            yield return GoTo(new Vector3(26f, 0f, -2.2f));
            if (Passed == false) yield break;
            yield return GoTo(new Vector3(22f, 0f, -2.2f));
            if (Passed == false) yield break;
            yield return GoTo(ObjectPushRobot.PushStance(m_Motor, box, Vector3.forward));
            if (Passed == false) yield break;
            float end = Time.time + 12f;
            while (box.transform.position.z < 1.92f && Time.time < end)
            {
                float angle = TurnToward(Vector3.forward);
                m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.ClearInput();
            yield return Wait(0.4f);
            if (!Check(box.IsGrounded && Vector3.Distance(box.transform.position, new Vector3(24f, 0.5f, 2f)) < 0.25f,
                    $"box crossed the 0.06 m rim and settled over Plate_K (at {box.transform.position})")) yield break;
            yield return GoTo(new Vector3(22f, 0f, 0f)); // player off the plate before checking sustained power
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_X_01");
        }
    }

    public class LevelC3T1Autoplay : C3TAutoplay
    {
        public const string Id = "Level_C3_T1_FirstCrease";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. H: discover P's high panel through the narrow window; Fold H -> P");
            yield return DiscoverFrom(new Vector3(-3.64f, 0f, -1.64f), "Socket_P_f1");
            if (Passed == false) yield break;
            yield return GoTo(new Vector3(-2f, 0f, 0f));
            if (Passed == false) yield break;
            yield return FoldFromAim("Socket_H_f1", "Socket_P_f1");
            if (Passed == false) yield break;
            yield return Cross("Socket_H_f1", "Room_P");
            if (Passed == false) yield break;

            Step("2. P: land, discover X, replace the first crease from the southwest observation spot");
            yield return DiscoverFrom(new Vector3(8.36f, 0f, -3.64f), "Socket_X_f1");
            if (Passed == false) yield break;
            yield return GoTo(new Vector3(8.75f, 0f, -3f));
            if (Passed == false) yield break;
            yield return FoldFromAim("Socket_P_f2", "Socket_X_f1");
            if (Passed == false) yield break;
            if (!Check(m_Graph.IsMembraneSolid("Socket_H_f1") && m_Graph.IsMembraneSolid("Socket_P_f1"), "old crease closed")) yield break;
            yield return Cross("Socket_P_f2", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    public class LevelC3T2Autoplay : C3TAutoplay
    {
        public const string Id = "Level_C3_T2_SelfFold";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. L: self-fold the floor hatch to the high east panel; fall into the elevator");
            yield return FoldFromAim("Socket_L_f1", "Socket_L_f2");
            if (Passed == false) yield break;
            yield return Cross("Socket_L_f1", "Room_L");
            if (Passed == false) yield break;
            if (!Check(Mathf.Abs(m_Motor.FeetPosition.y - 3.21f) < 0.08f && m_Motor.FeetPosition.x >= 0.5f,
                    $"self-fold landed on Ledge_L, x=[0.5,5], top=3.2 (at {m_Motor.FeetPosition})")) yield break;

            Step("2. L ledge: discover X at the high window, clear the exit, replace the elevator");
            yield return DiscoverFrom(new Vector3(2.5f, 3.2f, -4.4f), "Socket_X_f1");
            if (Passed == false) yield break;
            yield return GoTo(new Vector3(3.5f, 3.2f, -2f));
            if (Passed == false) yield break;
            yield return FoldFromAim("Socket_L_f2", "Socket_X_f1");
            if (Passed == false) yield break;
            if (!Check(m_Graph.IsMembraneSolid("Socket_L_f1"), "elevator floor closed")) yield break;
            Step("3. Jump over the 0.2 m sill from the ledge (panel remains HighWall); EXIT");
            yield return Cross("Socket_L_f2", "Room_X", jump: true);
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    public class LevelC3T3Autoplay : C3TAutoplay
    {
        public const string Id = "Level_C3_T3_TwoTickets";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. H: discover R and Fold into it");
            yield return DiscoverFrom(new Vector3(-3.64f, 0f, -1.64f), "Socket_R_f1");
            if (Passed == false) yield break;
            yield return FoldFromAim("Socket_H_f1", "Socket_R_f1");
            if (Passed == false) yield break;
            yield return Cross("Socket_H_f1", "Room_R");
            if (Passed == false) yield break;

            Step("2. R: discover the low red door and high decoy; CONNECT the persistent return route");
            yield return DiscoverFrom(new Vector3(8.36f, 0f, 1.86f), "Socket_K_01");
            if (Passed == false) yield break;
            yield return DiscoverFrom(new Vector3(8.36f, 0f, 1.86f), "Socket_K_f1");
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_R_01", "Socket_K_01");
            if (Passed == false) yield break;
            yield return Cross("Socket_R_01", "Room_K");
            if (Passed == false) yield break;

            Step("3. K: push Box_K onto Plate_K, discover V, return through the unchanged red connection");
            yield return PushKeyBox();
            if (Passed == false) yield break;
            yield return DiscoverFrom(new Vector3(21.36f, 0f, -3.64f), "Socket_V_f1");
            if (Passed == false) yield break;
            yield return GoTo(new Vector3(26f, 0f, -1f));
            if (Passed == false) yield break;
            yield return Cross("Socket_K_01", "Room_R");
            if (Passed == false) yield break;

            Step("4. R: replace H's crease with V; the red return connection survives; take the powered Fixed exit");
            yield return GoTo(new Vector3(12f, 0f, 0f));
            if (Passed == false) yield break;
            yield return FoldFromAim("Socket_R_f1", "Socket_V_f1");
            if (Passed == false) yield break;
            if (!Check(m_Graph.Graph.PartnerOf("Socket_R_01") == "Socket_K_01", "red route unchanged by Fold")) yield break;
            yield return Cross("Socket_R_f1", "Room_V");
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_X_01");
            if (Passed == false) yield break;
            yield return Cross("Socket_V_01", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }
}
