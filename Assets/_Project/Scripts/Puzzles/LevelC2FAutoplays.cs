using System.Collections;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Chapter-2 finale robots: real motor pushes, door crossings and player verb controllers.</summary>
    public abstract class C2FAutoplay : AutoplayRunner
    {
        protected MovableBody Box(string id) => MovableBody.All.SingleOrDefault(b => b.Id == id);
        protected string PlayerState => $"position={m_Motor.transform.position:F3}, feet={m_Motor.FeetPosition:F3}, "
            + $"PlayerRoom={PlayerRoomId}, TraversalCount={m_Traversal.TraversalCount}, IsTransitioning={m_Traversal.IsTransitioning}, "
            + $"grounded={m_Motor.IsGrounded}, speed={m_Motor.HorizontalSpeed:F3}, fade={m_Traversal.FadeAlpha:F3}";

        protected IEnumerator Go(Vector3 feet, float tolerance = 0.06f)
        {
            m_Camera.SetPitch(0f);
            yield return WalkTo(feet, tolerance, 12f);
            Check(Vector3.ProjectOnPlane(feet - m_Motor.FeetPosition, m_Motor.Up).magnitude < tolerance + 0.1f,
                $"reached {feet}; {PlayerState}");
        }

        protected IEnumerator Cross(string source, string room, Vector3 safeFeet)
        {
            DoorFrame frame = m_Graph.FrameOf(source);
            string target = m_Graph.Graph.PartnerOf(source);
            int before = m_Traversal.TraversalCount;
            m_Camera.SetPitch(0f);
            if (frame.Category != DoorCategory.Floor)
            {
                yield return Go(frame.Center - frame.Normal * 1.8f);
                if (Passed == false) yield break;
            }
            float end = Time.time + 10f;
            while (m_Traversal.TraversalCount == before && !m_Traversal.IsTransitioning && Time.time < end)
            {
                Vector3 direction = frame.Category == DoorCategory.Floor
                    ? Vector3.ProjectOnPlane(frame.Center - m_Motor.FeetPosition, m_Motor.Up) : frame.Normal;
                float angle = TurnToward(direction);
                m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up * (frame.Category == DoorCategory.Floor ? 0.25f : 1f)
                    : Vector2.zero;
                yield return null;
            }
            m_Motor.ClearInput();
            yield return Until(() => m_Traversal.TraversalCount == before + 1 && !m_Traversal.IsTransitioning, 5f);
            if (!Check(m_Traversal.TraversalCount == before + 1 && !m_Traversal.IsTransitioning,
                    $"{source} crossed exactly once, expected count={before + 1}, room={room}; {PlayerState}")) yield break;
            DoorFrame exit = m_Graph.FrameOf(target);
            // Compatible wall exits keep the rigid pose in the wall tunnel; PlayerRoom can still be null.
            // Walk inward at low sills too, before checking room membership or waiting to leave a high sill.
            // Stop short of L_recv's parcel (L_man faces it), then take the safe waypoint around it.
            if (exit.Category == DoorCategory.Wall)
            {
                yield return Go(exit.Center - exit.Normal * 0.8f);
                if (Passed == false) yield break;
            }
            yield return Until(() => m_Motor.IsGrounded, 5f);
            if (!Check(m_Motor.IsGrounded, $"landed after {source}; {PlayerState}")) yield break;
            yield return Go(safeFeet);
            if (Passed == false) yield break;
            float stable = 0f;
            end = Time.time + 4f;
            while (stable < 0.2f && Time.time < end)
            {
                yield return null;
                stable = InRoom(room) && m_Motor.IsGrounded && m_Motor.HorizontalSpeed < 0.05f && !m_Traversal.IsTransitioning
                    ? stable + Time.deltaTime : 0f;
            }
            float height = Vector3.Dot(m_Motor.FeetPosition - m_Graph.RoomOf(target).FloorPoint, m_Motor.Up);
            Check(stable >= 0.2f && m_Traversal.TraversalCount == before + 1 && Mathf.Abs(height - 0.01f) < 0.06f,
                $"safe floor after {source}, expected room={room}, count={before + 1}, floor height={height}, stable={stable:F3}s; {PlayerState}");
        }

        protected IEnumerator PushTo(MovableBody box, Vector3 axis, Vector3 center)
        {
            yield return Go(ObjectPushRobot.PushStance(m_Motor, box, axis), 0.04f);
            if (Passed == false) yield break;
            m_Camera.SetPitch(0f);
            float end = Time.time + 12f;
            while (Vector3.Dot(center - box.transform.position, axis) > 0.065f && Time.time < end)
            {
                float angle = TurnToward(axis);
                m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.ClearInput();
            yield return Wait(0.35f);
            Check(box.IsGrounded && Vector3.Distance(center, box.transform.position) < 0.15f,
                $"{box.Id} pushed along {axis} to {center}, actual {box.transform.position}");
        }

        protected IEnumerator Send(MovableBody box, string socket, string room, Vector3 landing)
        {
            ObjectPushRobot.Outcome result = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(m_Motor, m_Camera, m_Graph, box, socket, 15f, o => result = o);
            if (!Check(result == ObjectPushRobot.Outcome.Traversed, $"{box.Id} through {socket}: {result}, {box.Traversal.LastRejection}")) yield break;
            yield return Land(box, room, landing);
        }

        protected IEnumerator Land(MovableBody box, string room, Vector3 center)
        {
            yield return Until(() => box.Room?.RoomId == room && box.IsGrounded, 8f);
            yield return Wait(0.35f); // let the contact and pressure-plate debounce settle
            Check(box.Room?.RoomId == room && box.IsGrounded && Vector3.Distance(center, box.transform.position) < 0.16f,
                $"{box.Id} landed in {room} at {center}, actual {box.transform.position}");
        }

        protected IEnumerator Power(string plateId)
        {
            PressurePlate plate = FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == plateId);
            yield return Until(() => plate.IsPressed && plate.Powers.All(m_Graph.Graph.IsPowered), 3f);
            float end = Time.time + 0.5f;
            while (Time.time < end)
            {
                if (!plate.IsPressed || !plate.Powers.All(m_Graph.Graph.IsPowered))
                { Fail(plateId + " lost sustained power with player away"); yield break; }
                yield return null;
            }
            Check(plate.IsPressed && plate.Powers.All(m_Graph.Graph.IsPowered), plateId + " sustains power with player away");
        }

        protected IEnumerator SeeExit(Vector3 feet)
        {
            yield return Go(feet);
            if (Passed == false) yield break;
            if (m_Graph.Graph.Socket("Socket_X_in").IsDiscovered) yield break;
            var gaze = FindAnyObjectByType<SocketGazeDiscovery>();
            Vector3? point = C3TAutoplay.GazePoint(gaze, m_Graph.FrameOf("Socket_X_in"), m_Camera.transform.position, "Socket_X_in");
            if (!Check(point.HasValue, "X_in has a real ray through the north window")) yield break;
            yield return Aim(point.Value);
            yield return Until(() => m_Graph.Graph.Socket("Socket_X_in").IsDiscovered, 3f);
            m_Camera.SetPitch(0f);
            Check(m_Graph.Graph.Socket("Socket_X_in").IsDiscovered, "X_in discovered by gaze dwell");
        }
    }

    public class LevelC2F1Autoplay : C2FAutoplay
    {
        public const string Id = "Level_C2_F1_Tipping";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            MovableBody intro = Box("Box_Intro"), parcel = Box("Box_Parcel");
            if (!Check(intro != null && parcel != null, "both finale boxes exist")) yield break;
            Step("1. A: push Intro through BOX gate into PA; its plate powers A_next");
            yield return Send(intro, "Socket_A_box", "Room_PA", new Vector3(12f, 0.505f, -0.6f));
            if (Passed == false) yield break;
            yield return Power("Plate_A");
            if (Passed == false) yield break;
            yield return Cross("Socket_A_next", "Room_B", new Vector3(1.5f, 0f, 10.5f));
            if (Passed == false) yield break;

            Step("2. B: rotate the pre-aligned box down to R, then follow the floor hatch");
            yield return Rotate(+1);
            if (Passed == false) yield break;
            yield return Land(parcel, "Room_R", new Vector3(10f, 0.505f, 12.8f));
            if (Passed == false) yield break;
            yield return Cross("Socket_B_drop", "Room_R", new Vector3(13.5f, 0f, 10.5f));
            if (Passed == false) yield break;

            Step("3. R: push east 2 m, change sides, push south 0.8 m; connect the high BOX panel");
            yield return Go(new Vector3(8.95f, 0f, 10.5f));
            if (Passed == false) yield break;
            yield return PushTo(parcel, Vector3.right, new Vector3(12f, 0.505f, 12.8f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(10.8f, 0f, 14.3f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(12f, 0f, 14.3f));
            if (Passed == false) yield break;
            yield return PushTo(parcel, Vector3.back, new Vector3(12f, 0.505f, 12f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(13.5f, 0f, 13.1f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(13.5f, 0f, 10.5f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_R_box", "Socket_P_in");
            if (Passed == false) yield break;

            Step("4. R: tip into P, wait for plate power, restore the low west exit");
            yield return Rotate(+1);
            if (Passed == false) yield break;
            yield return Land(parcel, "Room_P", new Vector3(24f, 0.505f, 12f));
            if (Passed == false) yield break;
            yield return Power("Plate_P");
            if (Passed == false) yield break;
            yield return Rotate(-1);
            if (Passed == false) yield break;
            yield return Cross("Socket_R_exit", "Room_X", new Vector3(13.5f, 0f, 22.5f));
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    public class LevelC2F2Autoplay : C2FAutoplay
    {
        public const string Id = "Level_C2_F2_SortingOffice";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            MovableBody intro = Box("Box_Intro"), parcel = Box("Box_Parcel");
            if (!Check(intro != null && parcel != null, "both finale boxes exist")) yield break;
            Step("1. I: fixed east-to-west BOX loop, shallow tray powers the main route");
            yield return Go(new Vector3(1f, 0f, -1.5f));
            if (Passed == false) yield break;
            yield return Send(intro, "Socket_I_E", "Room_I", new Vector3(-3.49f, 0.525f, 0f));
            if (Passed == false) yield break;
            yield return Power("Plate_I");
            if (Passed == false) yield break;
            yield return Cross("Socket_I_next", "Room_E", new Vector3(1.5f, 0f, 10.5f));
            if (Passed == false) yield break;
            yield return Cross("Socket_E_R", "Room_R", new Vector3(1.5f, 0f, 22.5f));
            if (Passed == false) yield break;

            Step("2. R: align west 2 m, tip the parcel into S, restore R and take the service route");
            yield return Go(new Vector3(3.15f, 0f, 22.5f));
            if (Passed == false) yield break;
            yield return PushTo(parcel, Vector3.left, new Vector3(0f, 0.505f, 24f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(1.5f, 0f, 22.5f));
            if (Passed == false) yield break;
            yield return Rotate(+1);
            if (Passed == false) yield break;
            yield return Land(parcel, "Room_S", new Vector3(12f, 0.505f, 25.5f));
            if (Passed == false) yield break;
            yield return Rotate(-1);
            if (Passed == false) yield break;
            yield return Cross("Socket_R_in", "Room_E", new Vector3(1.5f, 0f, 10.5f));
            if (Passed == false) yield break;
            yield return Cross("Socket_E_V", "Room_V", new Vector3(13.5f, 0f, 10.5f));
            if (Passed == false) yield break;
            yield return Cross("Socket_V_S", "Room_S", new Vector3(13.5f, 0f, 22f));
            if (Passed == false) yield break;

            Step("3. S: align south 1.5 m and send through BOX; player returns via MAN doors");
            yield return Go(new Vector3(14f, 0f, 26.6f));
            if (Passed == false) yield break;
            yield return PushTo(parcel, Vector3.back, new Vector3(12f, 0.505f, 24f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(10.5f, 0f, 25.5f));
            if (Passed == false) yield break;
            yield return Send(parcel, "Socket_S_box", "Room_L", new Vector3(26f, 0.505f, 10.2f));
            if (Passed == false) yield break;
            Vector3 parked = parcel.transform.position;
            yield return Cross("Socket_S_man", "Room_V", new Vector3(13.5f, 0f, 10.5f));
            if (Passed == false) yield break;
            yield return Cross("Socket_V_L", "Room_L", new Vector3(25f, 0f, 9.25f));
            if (Passed == false) yield break;
            if (!Check(Vector3.Distance(parked, parcel.transform.position) <= 0.06f,
                    $"MAN arrival leaves parcel at {parked:F3}, actual={parcel.transform.position:F3}; {PlayerState}")) yield break;

            Step("4. L: discover X through the north window, connect E-W, align north 1.8 m and loop");
            yield return SeeExit(new Vector3(25.5f, 0f, 8.7f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_L_E", "Socket_L_W");
            if (Passed == false) yield break;
            yield return Go(new Vector3(26f, 0f, 8.8f));
            if (Passed == false) yield break;
            yield return PushTo(parcel, Vector3.forward, new Vector3(26f, 0.505f, 12f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(25f, 0f, 10.5f));
            if (Passed == false) yield break;
            yield return Send(parcel, "Socket_L_E", "Room_L", new Vector3(20.51f, 0.525f, 12f));
            if (Passed == false) yield break;
            yield return Power("Plate_L");
            if (Passed == false) yield break;

            Step("5. L: replace E-W with E-X; the parcel stays on the west plate; EXIT");
            yield return Go(new Vector3(25.5f, 0f, 10f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_L_E", "Socket_X_in");
            if (Passed == false) yield break;
            if (!Check(m_Graph.Graph.PartnerOf("Socket_L_W") == null && parcel.Room.RoomId == "Room_L",
                    "replaced loop leaves parcel in L")) yield break;
            yield return Power("Plate_L");
            if (Passed == false) yield break;
            yield return Cross("Socket_L_E", "Room_X", new Vector3(25.5f, 0f, 22.5f));
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }
}
