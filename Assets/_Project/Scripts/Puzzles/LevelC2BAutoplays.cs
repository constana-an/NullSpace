using System.Collections;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Chapter 2 wing B: real motor pushes, world-stationary cargo and shell-controlled delivery.</summary>
    public abstract class C2BAutoplay : AutoplayRunner
    {
        public static readonly Vector3 Work = new Vector3(-2.8f, 0f, -1.8f);
        protected MovableBody Box => MovableBody.All.SingleOrDefault(b => b.Id == "Box_R");
        protected PressurePlate Plate => FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == "Plate_P");

        // DoorFrame.FloorPoint follows the actual shell pose; the shell's transform.position is not its floor.
        public static Vector3 OnFloor(DoorFrame frame, Vector3 point)
            => point + frame.Gravity * Vector3.Dot(point - frame.FloorPoint, -frame.Gravity);

        protected IEnumerator Move(Vector3 feet, float tolerance = 0.08f)
        {
            m_Camera.SetPitch(0f);
            yield return WalkTo(feet, tolerance, 12f);
            Check(Vector3.ProjectOnPlane(feet - m_Motor.FeetPosition, m_Motor.Up).magnitude < tolerance + 0.12f,
                $"walk to {feet}; actual {m_Motor.FeetPosition}");
        }

        protected IEnumerator SeeExit()
        {
            yield return Move(new Vector3(4.86f, 0f, -12.14f), 0.04f);
            if (Passed == false) yield break;
            var gaze = FindAnyObjectByType<SocketGazeDiscovery>();
            for (int attempt = 0; attempt < 3 && !m_Graph.Graph.Socket("Socket_X_01").IsDiscovered; attempt++)
            {
                Vector3? aim = C3TAutoplay.GazePoint(gaze, m_Graph.FrameOf("Socket_X_01"), m_Camera.transform.position, "Socket_X_01");
                if (!Check(aim.HasValue, $"standing gaze to X through E's east window; eye={m_Camera.transform.position}")) yield break;
                yield return Aim(aim.Value);
                yield return Until(() => m_Graph.Graph.Socket("Socket_X_01").IsDiscovered, 1.5f);
            }
            m_Camera.SetPitch(0f);
            Check(m_Graph.Graph.Socket("Socket_X_01").IsDiscovered, "X_01 discovered by real gaze dwell");
        }

        protected IEnumerator Cross(string source, string room)
        {
            DoorFrame frame = m_Graph.FrameOf(source);
            string target = m_Graph.Graph.PartnerOf(source);
            float speed = m_Graph.FrameOf(target).Class == DoorClass.HighWall ? 0.25f : 1f;
            int count = m_Traversal.TraversalCount;
            yield return Move(OnFloor(frame, frame.Center - frame.Normal * 1.8f));
            if (Passed == false) yield break;
            float end = Time.time + 10f;
            while (m_Traversal.TraversalCount == count && Time.time < end)
            {
                if (m_Traversal.IsTransitioning) m_Motor.ClearInput();
                else
                {
                    float angle = TurnToward(frame.Normal);
                    m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up * speed : Vector2.zero;
                }
                yield return null;
            }
            m_Motor.ClearInput();
            yield return Until(() => m_Traversal.TraversalCount == count + 1 && !m_Traversal.IsTransitioning && InRoom(room), 4f);
            if (!Check(m_Traversal.TraversalCount == count + 1 && InRoom(room), $"{source} -> {room}; actual {PlayerRoomId}")) yield break;
            DoorFrame exit = m_Graph.FrameOf(target);
            // A high arrival can be grounded on its sill. Walk inward before asking for a floor landing.
            if (exit.Class == DoorClass.HighWall)
            {
                float landing = Time.time + 5f;
                while ((!m_Motor.IsGrounded || Vector3.Dot(m_Motor.FeetPosition - exit.FloorPoint, -exit.Gravity) > 0.05f)
                    && Time.time < landing)
                {
                    float angle = TurnToward(-exit.Normal);
                    m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up * 0.25f : Vector2.zero;
                    yield return null;
                }
                m_Motor.ClearInput();
                yield return Until(() => m_Motor.HorizontalSpeed < 0.05f, 1f);
            }
            float inward = exit.Class == DoorClass.HighWall ? 1.8f : 0.65f;
            yield return Move(OnFloor(exit, exit.Center - exit.Normal * inward), 0.04f);
            if (Passed == false) yield break;
            yield return Until(() => m_Motor.IsGrounded, 4f);
            Check(m_Motor.IsGrounded && Mathf.Abs(Vector3.Dot(m_Motor.FeetPosition - exit.FloorPoint, -exit.Gravity)) < 0.06f,
                $"landed on {room}'s actual floor; feet={m_Motor.FeetPosition}, velocity={m_Motor.Velocity}");
        }

        protected IEnumerator PrepareBox()
        {
            // R_entry -> R_work, then around the west face. Keep clear of store while crossing z=0.
            DoorFrame frame = m_Graph.FrameOf("Socket_R_01");
            yield return Move(OnFloor(frame, new Vector3(-3.15f, 0f, m_Motor.FeetPosition.z)));
            if (Passed == false) yield break;
            yield return Move(OnFloor(frame, new Vector3(-3.15f, 0f, Work.z)));
            if (Passed == false) yield break;
            yield return Move(OnFloor(frame, Work));
            if (Passed == false) yield break;
            yield return Move(OnFloor(frame, new Vector3(-3.1f, 0f, Work.z)));
            if (Passed == false) yield break;
            yield return Move(OnFloor(frame, ObjectPushRobot.PushStance(m_Motor, Box, Vector3.right)), 0.04f);
            if (Passed == false) yield break;
            float end = Time.time + 12f;
            while (Box.transform.position.x < -0.065f && Time.time < end)
            {
                float angle = TurnToward(Vector3.right);
                m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.ClearInput();
            yield return Wait(0.3f);
            if (!Check(Box.Room.RoomId == "Room_R" && Box.IsGrounded
                && Vector3.Distance(Box.transform.position, new Vector3(0f, 0.5f, 0f)) < 0.12f,
                $"Box_R pushed along X from store to aim; actual {Box.transform.position}")) yield break;
            yield return Move(OnFloor(frame, new Vector3(m_Motor.FeetPosition.x, 0f, Work.z)));
            if (Passed == false) yield break;
            yield return Move(OnFloor(frame, Work));
        }

        protected IEnumerator Delivered()
        {
            yield return Until(() => Box.Room.RoomId == "Room_P" && Box.IsGrounded && Plate.IsPressed, 6f);
            if (!Check(Box.Room.RoomId == "Room_P" && Box.IsGrounded && Plate.IsPressed
                && Box.Traversal.TraversalCount == 1 && Box.Traversal.LastSource == "Socket_R_02"
                && Box.Traversal.LastTarget == "Socket_P_01", $"one delivery into P; box={Box.transform.position}")) yield break;
            if (!Check(Mathf.Abs(Box.transform.position.x - 8.5f) + Box.Size * 0.5f <= 0.81f
                && Mathf.Abs(Box.transform.position.z) + Box.Size * 0.5f <= 0.81f
                && Mathf.Abs(Box.transform.position.y - 0.5f) < 0.04f, "box settled completely inside Tray_P")) yield break;
            yield return Wait(0.3f);
            Check(Plate.IsPressed && m_Graph.Graph.IsPowered("Socket_X_01"), "P sustains exit power while player stays in R");
        }

        protected IEnumerator Main(bool twoTurns)
        {
            yield return Wait(0.5f);
            if (!Check(Box != null, "Box_R exists")) yield break;
            if (twoTurns)
            {
                Step("1. E: discover X_01 through the east window before entering R");
                yield return SeeExit();
                if (Passed == false) yield break;
            }
            Step("2. Enter R; push store -> aim along X; retreat to R_work");
            yield return Cross("Socket_E_01", "Room_R");
            if (Passed == false) yield break;
            yield return PrepareBox();
            if (Passed == false) yield break;
            Step("3. ROTATE X+; only after commit does R_02 deliver Box_R onto Plate_P");
            yield return Rotate(+1);
            if (Passed == false) yield break;
            yield return Delivered();
            if (Passed == false) yield break;
            if (twoTurns)
            {
                if (!Check(Mathf.Abs(m_Graph.FrameOf("Socket_R_01").Threshold - 2.9f) < 0.01f, "delivery pose leaves the player exit at 2.9 m")) yield break;
                Vector3 position = Box.transform.position;
                Step("4. ROTATE X- for the player; keep the delivered box on P, then CONNECT R_01 -> X_01");
                yield return Rotate(-1);
                if (Passed == false) yield break;
                if (!Check(Box.Room.RoomId == "Room_P" && Vector3.Distance(position, Box.transform.position) < 0.02f
                    && Plate.IsPressed && m_Graph.Graph.IsPowered("Socket_X_01"), "turning R back preserves P and power")) yield break;
                yield return ConnectFromAim("Socket_R_01", "Socket_X_01");
                if (Passed == false) yield break;
                if (!Check(m_Graph.Graph.PartnerOf("Socket_E_01") == null && m_Graph.IsMembraneSolid("Socket_E_01"), "replacement seals E_01")) yield break;
                yield return Cross("Socket_R_01", "Room_X");
            }
            else
            {
                if (!Check(Mathf.Abs(m_Graph.FrameOf("Socket_R_01").Threshold - 0.2f) < 0.01f, "pose1 return sill is 0.2 m")) yield break;
                Step("4. Step over R_01's 0.2 m sill; gravity-first arrival in E; powered E_02 -> X");
                yield return Cross("Socket_R_01", "Room_E");
                if (Passed == false) yield break;
                if (!Check(!m_Traversal.LastResult.Compatible && m_Graph.Graph.IsPowered("Socket_E_02"), "gravity-first return with powered exit")) yield break;
                yield return Cross("Socket_E_02", "Room_X");
            }
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    public class LevelC2B1Autoplay : C2BAutoplay
    {
        public const string Id = "Level_C2_B1_Dump";
        public override string LevelId => Id;
        protected override IEnumerator Run() { yield return Main(false); }
    }

    public class LevelC2B2Autoplay : C2BAutoplay
    {
        public const string Id = "Level_C2_B2_TwoTurns";
        public override string LevelId => Id;
        protected override IEnumerator Run() { yield return Main(true); }
    }
}
