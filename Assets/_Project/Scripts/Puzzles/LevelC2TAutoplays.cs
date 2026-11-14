using System.Collections;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Chapter 2 teaching routes: real motor pushes, gaze dwell and CONNECT controllers.</summary>
    public abstract class C2TAutoplay : AutoplayRunner
    {
        protected MovableBody Box => MovableBody.All.Single(b => b.Id == "Box_01");
        protected PressurePlate Plate => FindAnyObjectByType<PressurePlate>();

        protected IEnumerator Go(Vector3 feet)
        {
            if (Passed == false) yield break;
            m_Camera.SetPitch(0f);
            yield return WalkTo(feet, 0.08f, 12f);
            Check(Vector3.ProjectOnPlane(feet - m_Motor.FeetPosition, m_Motor.Up).magnitude < 0.22f,
                $"walk to {feet}; actual {m_Motor.FeetPosition}");
        }

        protected IEnumerator See(Vector3 feet, string socket)
        {
            yield return Go(feet);
            if (Passed == false) yield break;
            var gaze = FindAnyObjectByType<SocketGazeDiscovery>();
            // Issues #40: a narrow glazed patch (H -> X_r) can be missed after the turn while the view motion settles,
            // so re-aim from the current eye until the live crosshair ray really gazes the socket, then wait on the
            // dwell condition rather than a fixed time per attempt.
            bool LiveRayGazes() => gaze.FindGazedSocket(m_Camera.transform.position, m_Camera.transform.forward) == socket;
            for (int i = 0; i < 6 && !m_Graph.Graph.Socket(socket).IsDiscovered; i++)
            {
                Vector3? point = C3TAutoplay.GazePoint(gaze, m_Graph.FrameOf(socket), m_Camera.transform.position, socket);
                if (!Check(point.HasValue, socket + " has a standing ray through glass")) yield break;
                yield return Aim(point.Value);
                yield return Until(LiveRayGazes, 0.5f);
                if (!LiveRayGazes()) continue;
                yield return Until(() => m_Graph.Graph.Socket(socket).IsDiscovered || !LiveRayGazes(), gaze.DwellSeconds + 1.5f);
            }
            m_Camera.SetPitch(0f);
            Check(m_Graph.Graph.Socket(socket).IsDiscovered, socket + " discovered by dwell");
        }

        protected IEnumerator PushTo(Vector3 axis, Vector3 center)
        {
            yield return Go(ObjectPushRobot.PushStance(m_Motor, Box, axis));
            if (Passed == false) yield break;
            Vector3 start = Box.transform.position;
            float end = Time.time + 12f;
            bool pushed = false;
            try
            {
                while (Vector3.Dot(center - Box.transform.position, axis) > 0.065f && Time.time < end)
                {
                    float angle = TurnToward(axis);
                    m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    pushed |= Box.IsBeingPushed;
                    yield return null;
                }
            }
            finally { m_Motor.ClearInput(); }
            Vector3 released = Box.transform.position;
            yield return Wait(0.4f);
            Vector3 d = center - Box.transform.position;
            Check(pushed && Box.IsGrounded && Mathf.Abs(Vector3.Dot(d, axis)) < 0.15f
                && Vector3.ProjectOnPlane(Box.transform.position - start, m_Motor.Up).magnitude > 0.1f
                && Vector3.ProjectOnPlane(d, axis).magnitude < 0.08f
                && Vector3.Distance(released, Box.transform.position) <= 0.07f,
                $"axis push to {center}; actual {Box.transform.position}");
        }

        protected IEnumerator Send(string socket, string room)
        {
            if (Passed == false) yield break;
            string playerRoom = PlayerRoomId;
            int before = Box.Traversal.TraversalCount;
            ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(m_Motor, m_Camera, m_Graph, Box, socket, 15f, o => outcome = o);
            Check(outcome == ObjectPushRobot.Outcome.Traversed && Box.Traversal.TraversalCount == before + 1
                && Box.Traversal.LastSource == socket && Box.Room.RoomId == room && InRoom(playerRoom),
                $"box alone through {socket} into {room}: {outcome}, rejection={Box.Traversal.LastRejection}");
        }

        protected IEnumerator Cross(string socket, string room)
        {
            if (Passed == false) yield break;
            DoorFrame frame = m_Graph.FrameOf(socket);
            yield return Go(frame.Center - frame.Normal * 1.8f);
            if (Passed == false) yield break;
            int before = m_Traversal.TraversalCount;
            float end = Time.time + 8f;
            try
            {
                while (m_Traversal.TraversalCount == before && Time.time < end)
                {
                    float angle = TurnToward(frame.Normal);
                    m_Motor.MoveInput = !m_Traversal.IsTransitioning && Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
            }
            finally { m_Motor.ClearInput(); }
            yield return Until(() => !m_Traversal.IsTransitioning && InRoom(room) && m_Motor.IsGrounded, 4f);
            Check(m_Traversal.TraversalCount == before + 1 && InRoom(room) && m_Motor.IsGrounded,
                $"{socket} crossed once into {room}; actual {PlayerRoomId}, feet={m_Motor.FeetPosition}");
        }

        // A floor hatch cannot use PushThrough (its outward normal is vertical). Stop at the BOX mapping,
        // while the player is still behind the hole, then let gravity finish the delivery.
        protected IEnumerator DropBox(string socket, string room)
        {
            yield return Go(ObjectPushRobot.PushStance(m_Motor, Box, Vector3.forward));
            if (Passed == false) yield break;
            int before = Box.Traversal.TraversalCount;
            string playerRoom = PlayerRoomId;
            float end = Time.time + 12f;
            try
            {
                while (Box.Traversal.TraversalCount == before && Time.time < end)
                {
                    float angle = TurnToward(Vector3.forward);
                    m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
            }
            finally { m_Motor.ClearInput(); }
            yield return Until(() => Box.IsGrounded && Box.Room.RoomId == room, 5f);
            Check(Box.Traversal.TraversalCount == before + 1 && Box.Traversal.LastSource == socket
                && Box.Room.RoomId == room && Box.IsGrounded && InRoom(playerRoom),
                $"box fell through {socket} into {room} before player; actual {Box.transform.position}");
        }

        protected IEnumerator DropPlayer(string socket, string room)
        {
            DoorFrame frame = m_Graph.FrameOf(socket), exit = m_Graph.FrameOf(m_Graph.Graph.PartnerOf(socket));
            // Enter west-to-east north of the landed box (box north edge z=1.4; capsule radius 0.35).
            yield return Go(new Vector3(frame.Center.x - 1.8f, m_Motor.FeetPosition.y, m_Motor.FeetPosition.z));
            yield return Go(frame.Center + Vector3.forward * 0.5f - Vector3.right * 1.8f);
            if (Passed == false) yield break;
            // Half-speed entry keeps the capsule centre inside the hatch when it crosses the slab plane.
            int before = m_Traversal.TraversalCount;
            float end = Time.time + 8f;
            try
            {
                while (m_Traversal.TraversalCount == before && Time.time < end)
                {
                    float angle = TurnToward(Vector3.right);
                    m_Motor.MoveInput = !m_Traversal.IsTransitioning && Mathf.Abs(angle) < 10f ? Vector2.up * 0.5f : Vector2.zero;
                    yield return null;
                }
                m_Motor.ClearInput();
                // The traversal applies after RoomGraphManager.Update; the body can also still be above the ceiling.
                yield return Until(() => InRoom(room) && !m_Traversal.IsTransitioning, 4f);
                if (!Check(m_Traversal.TraversalCount == before + 1 && InRoom(room),
                        $"{socket} mapped into {room}; feet={m_Motor.FeetPosition}")) yield break;
                end = Time.time + 4f;
                // Grounded can mean the box top; reaching X while airborne must not end the floor approach.
                while (Time.time < end && (m_Motor.FeetPosition.x < exit.Center.x + 1.5f
                    || !m_Motor.IsGrounded || Mathf.Abs(m_Motor.FeetPosition.y - exit.FloorPoint.y - 0.01f) >= 0.05f))
                {
                    float angle = TurnToward(Vector3.right);
                    m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
            }
            finally { m_Motor.ClearInput(); }
            // Stop on the floor before WalkTo: zero input preserves airborne momentum.
            yield return Until(() => InRoom(room) && m_Motor.IsGrounded && m_Motor.Velocity.magnitude < 0.05f, 4f);
            if (!Check(m_Traversal.TraversalCount == before + 1 && InRoom(room) && m_Motor.IsGrounded
                    && Mathf.Abs(m_Motor.FeetPosition.y - exit.FloorPoint.y - 0.01f) < 0.05f
                    && m_Motor.Velocity.magnitude < 0.05f,
                    $"{socket} player stopped on {room} floor; feet={m_Motor.FeetPosition}")) yield break;
            yield return Go(new Vector3(exit.Center.x + 1.5f, exit.FloorPoint.y, exit.Center.z));
            Check(Mathf.Abs(m_Motor.FeetPosition.y - exit.FloorPoint.y - 0.01f) < 0.05f,
                $"player landed on lower floor beside the box; feet={m_Motor.FeetPosition}");
        }

        protected IEnumerator SustainedPower(params string[] sockets)
        {
            yield return Until(() => Plate.IsPressed && sockets.All(s => m_Graph.Graph.IsPowered(s)), 3f);
            float end = Time.time + 0.4f;
            while (Time.time < end)
            {
                if (!Plate.IsPressed || !sockets.All(s => m_Graph.Graph.IsPowered(s)))
                { Fail("box did not sustain plate power"); yield break; }
                yield return null;
            }
            Check(true, "box sustained plate power beyond debounce");
        }

        protected bool BoxOnPlate(Vector3 center) => Check(Box.IsGrounded
            && Mathf.Abs(Box.transform.position.y - center.y) < 0.03f
            && Mathf.Abs(Box.transform.position.x - center.x) + Box.Size * 0.5f <= 0.81f
            && Mathf.Abs(Box.transform.position.z - center.z) + Box.Size * 0.5f <= 0.81f,
            $"whole box inside the 1.6 m tray at {center}; actual {Box.transform.position}");
    }

    public class LevelC2T1Autoplay : C2TAutoplay
    {
        public const string Id = "Level_C2_T1_Parcel";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. H -> S; go around Box_01 to its north side");
            yield return Cross("Socket_H_store", "Room_S");
            yield return Go(new Vector3(1.5f, 0f, 12f));
            yield return Go(new Vector3(1.5f, 0f, 15.1f));
            yield return Go(new Vector3(0f, 0f, 15.1f));
            if (Passed == false) yield break;
            Step("2. Send box south into H, then follow and nudge it clear");
            yield return Send("Socket_S_store", "Room_H");
            if (Passed == false) yield break;
            int nudges = Box.NudgeCount;
            yield return Cross("Socket_S_store", "Room_H");
            if (Passed == false || !Check(Box.NudgeCount == nudges + 1, "player follow nudged the box")) yield break;
            yield return PushTo(Vector3.back, new Vector3(0f, 0.5f, 0f));
            yield return Go(new Vector3(-1.1f, 0f, 1.5f));
            yield return Go(new Vector3(-1.1f, 0f, 0f));
            yield return PushTo(Vector3.right, new Vector3(2f, 0.5f, 0f));
            if (Passed == false || !BoxOnPlate(new Vector3(2f, 0.5f, 0f))) yield break;
            yield return Go(new Vector3(0f, 0f, -2f));
            yield return SustainedPower("Socket_H_exit", "Socket_X_entry");
            if (Passed == false) yield break;
            Step("3. Powered exit H -> X; GoalZone");
            yield return Cross("Socket_H_exit", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    public class LevelC2T2Autoplay : C2TAutoplay
    {
        public const string Id = "Level_C2_T2_Chute";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. Inspect P's empty floor, then V's window onto Plate_L, and return to U");
            yield return Go(new Vector3(3.36f, 4f, 1.5f));
            if (Passed == false) yield break;
            yield return Aim(new Vector3(14f, 0.025f, 0.9f));
            yield return Wait(0.3f);
            yield return Cross("Socket_U_side", "Room_V");
            yield return Go(new Vector3(10.36f, 4f, 1.5f));
            if (Passed == false) yield break;
            yield return Aim(new Vector3(0f, 0.025f, 0.9f));
            yield return Wait(0.3f);
            yield return Cross("Socket_V_side", "Room_U");
            yield return Go(new Vector3(2f, 4f, -2.6f));
            yield return Go(new Vector3(0f, 4f, -2.6f));
            if (Passed == false) yield break;
            Step("2. Push +Z into U_h1; wait for the box to land and power L's exit");
            yield return DropBox("Socket_U_h1", "Room_L");
            if (Passed == false || !BoxOnPlate(new Vector3(0f, 0.5f, 0.9f))) yield break;
            yield return SustainedPower("Socket_L_exit", "Socket_X_entry");
            if (Passed == false) yield break;
            Step("3. Follow west-to-east through the hatch; walk around the tray to EXIT");
            yield return DropPlayer("Socket_U_h1", "Room_L");
            yield return Go(new Vector3(1.5f, 0f, 2.7f));
            yield return Go(new Vector3(-2f, 0f, 2.7f));
            yield return Cross("Socket_L_exit", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    public class LevelC2T3Autoplay : C2TAutoplay
    {
        public const string Id = "Level_C2_T3_Handoff";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. Discover K_r and X_r from H's two authored standing viewpoints");
            yield return See(new Vector3(-3.64f, 0f, -1.64f), "Socket_K_r");
            yield return See(new Vector3(-3.14f, 0f, -3.64f), "Socket_X_r");
            yield return Go(new Vector3(2f, 0f, 2f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_H_r", "Socket_K_r");
            if (Passed == false) yield break;
            Step("2. Send box north, follow into K, push south onto Plate_K");
            yield return Go(new Vector3(2f, 0f, 0f));
            yield return Go(new Vector3(0f, 0f, 0f));
            yield return Send("Socket_H_r", "Room_K");
            if (Passed == false) yield break;
            int nudges = Box.NudgeCount;
            yield return Cross("Socket_H_r", "Room_K");
            if (Passed == false || !Check(Box.NudgeCount == nudges + 1, "follow nudged box out of K_r")) yield break;
            yield return PushTo(Vector3.back, new Vector3(-12f, 0.5f, 0.5f));
            if (Passed == false || !BoxOnPlate(new Vector3(-12f, 0.5f, 0.5f))) yield break;
            yield return Go(new Vector3(-10f, 0f, 2f));
            yield return SustainedPower("Socket_X_r");
            if (Passed == false) yield break;
            Step("3. Return to H; replace H-K with H-X while the box remains in K");
            Vector3 boxPose = Box.transform.position;
            yield return Cross("Socket_K_r", "Room_H");
            yield return Go(new Vector3(0f, 0f, 2f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_H_r", "Socket_X_r");
            if (Passed == false) yield break;
            if (!Check(m_Graph.Graph.PartnerOf("Socket_K_r") == null && Box.Room.RoomId == "Room_K"
                    && Vector3.Distance(boxPose, Box.transform.position) < 0.02f, "replacement leaves box in sealed K")) yield break;
            yield return Go(new Vector3(-3.36f, 0f, 0.5f));
            if (Passed == false) yield break;
            yield return Aim(Box.transform.position);
            yield return SustainedPower("Socket_X_r");
            yield return Go(new Vector3(0f, 0f, 2f));
            yield return Cross("Socket_H_r", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }
}
