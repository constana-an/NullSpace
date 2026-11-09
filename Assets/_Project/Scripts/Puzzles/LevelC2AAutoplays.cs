using System;
using System.Collections;
using System.Linq;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Chapter-2 sorting robots: real motor pushes and player-facing CONNECT, with no placed bodies.</summary>
    public abstract class C2AAutoplay : AutoplayRunner
    {
        protected static MovableBody Box(string id) => MovableBody.All.Single(b => b.Id == id);

        protected IEnumerator Move(Vector3 feet)
        {
            m_Camera.SetPitch(0f);
            yield return WalkTo(feet, 0.05f, 12f);
            Check(Vector3.ProjectOnPlane(feet - m_Motor.FeetPosition, m_Motor.Up).magnitude < 0.16f,
                $"walk to {feet}; actual {m_Motor.FeetPosition}");
        }

        protected IEnumerator See(Vector3 feet, string socket)
        {
            yield return Move(feet);
            if (Passed == false) yield break;
            yield return Wait(0.2f);
            var gaze = FindAnyObjectByType<SocketGazeDiscovery>();
            for (int i = 0; i < 3 && !m_Graph.Graph.Socket(socket).IsDiscovered; i++)
            {
                Vector3? point = C3TAutoplay.GazePoint(gaze, m_Graph.FrameOf(socket), m_Camera.transform.position, socket);
                if (!Check(point.HasValue, socket + " has a standing ray through glass")) yield break;
                yield return Aim(point.Value);
                yield return Until(() => m_Graph.Graph.Socket(socket).IsDiscovered, 1.5f);
            }
            m_Camera.SetPitch(0f);
            Check(m_Graph.Graph.Socket(socket).IsDiscovered, socket + " discovered by gaze dwell");
        }

        /// <summary>
        /// Walk around the current box before changing push faces. These levels have open floors; callers must keep
        /// the other box off this three-segment approach (the A2 main uses the authored turn/bypass separation).
        /// </summary>
        public static IEnumerator ApproachBox(PlayerMotor motor, PlayerCamera camera, MovableBody box, Vector3 axis,
            Action<bool, string> check)
        {
            camera.SetPitch(0f);
            Vector3 side = Vector3.Cross(motor.Up, axis).normalized;
            if (Vector3.Dot(motor.FeetPosition - box.transform.position, side) < 0f) side = -side;
            float clearance = box.Size * 0.5f + motor.Tuning.radius + 0.35f;
            Vector3 center = box.transform.position;
            Vector3[] route =
            {
                center + side * clearance + axis * Vector3.Dot(motor.FeetPosition - center, axis),
                center + side * clearance - axis * clearance,
                ObjectPushRobot.PushStance(motor, box, axis)
            };
            foreach (Vector3 point in route)
            {
                yield return ObjectPushRobot.WalkTo(motor, camera, point, 0.04f, Time.time + 12f);
                bool reached = Vector3.ProjectOnPlane(point - motor.FeetPosition, motor.Up).magnitude < 0.14f;
                check(reached, $"{box.Id} push approach {point}; actual {motor.FeetPosition}");
                if (!reached) yield break;
            }
        }

        /// <summary>One sidecar edge, including walking to its pushing face. Never asserts grounding mid-threshold.</summary>
        public static IEnumerator PushTo(PlayerMotor motor, PlayerCamera camera, MovableBody box, Vector3 axis,
            Vector3 target, Action<bool, string> check)
        {
            bool ready = true;
            yield return ApproachBox(motor, camera, box, axis, (ok, why) => { ready &= ok; check(ok, why); });
            if (!ready) yield break;
            bool pushed = false;
            float end = Time.time + 14f;
            Vector3 released;
            try
            {
                while (Vector3.Dot(target - box.transform.position, axis) > 0.045f && Time.time < end)
                {
                    float angle = ObjectPushRobot.TurnToward(motor, camera, axis);
                    float remaining = Vector3.Dot(target - box.transform.position, axis);
                    motor.MoveInput = Mathf.Abs(angle) < 5f
                        ? Vector2.up * Mathf.Clamp(remaining / 0.5f, 0.25f, 1f) : Vector2.zero;
                    pushed |= box.IsBeingPushed;
                    yield return null;
                }
                released = box.transform.position;
            }
            finally { motor.ClearInput(); }
            yield return Wait(0.4f);
            Vector3 delta = target - box.transform.position;
            check(pushed && box.IsGrounded && Mathf.Abs(Vector3.Dot(delta, axis)) < 0.13f
                && Vector3.ProjectOnPlane(delta, axis).magnitude < 0.13f
                && Vector3.Distance(released, box.transform.position) <= 0.061f,
                $"{box.Id} motor push to {target}; actual {box.transform.position}, grounded={box.IsGrounded}, "
                + $"release drift={Vector3.Distance(released, box.transform.position):F3}");
        }

        protected IEnumerator Push(MovableBody box, Vector3 axis, Vector3 target)
        {
            if (!Check(box.Room == m_Graph.PlayerRoom, box.Id + " is in the player's room")) yield break;
            yield return PushTo(m_Motor, m_Camera, box, axis, target, (ok, why) => Check(ok, why));
        }

        protected IEnumerator Send(MovableBody box, string socket, string room, Vector3 settledLocal)
        {
            if (!Check(box.Room == m_Graph.PlayerRoom, "push from " + box.Room.RoomId)) yield break;
            int before = box.Traversal.TraversalCount;
            string playerRoom = PlayerRoomId;
            yield return ApproachBox(m_Motor, m_Camera, box, m_Graph.FrameOf(socket).Normal, (ok, why) => Check(ok, why));
            if (Passed == false) yield break;
            ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(m_Motor, m_Camera, m_Graph, box, socket, 15f, o => outcome = o);
            if (!Check(outcome == ObjectPushRobot.Outcome.Traversed && box.Room.RoomId == room
                    && box.Traversal.TraversalCount == before + 1 && InRoom(playerRoom),
                    $"{box.Id} through {socket} without the player ({outcome}, {box.Traversal.LastRejection})")) yield break;
            yield return Until(() => box.IsGrounded, 5f);
            yield return Wait(0.4f);
            Vector3 local = box.Room.transform.InverseTransformPoint(box.transform.position);
            Check(box.IsGrounded && Vector3.ProjectOnPlane(local - settledLocal, Vector3.up).magnitude < 0.1f
                && Mathf.Abs(local.y - settledLocal.y) <= 0.011f,
                $"{box.Id} settled at {settledLocal}; actual local {box.Room.transform.InverseTransformPoint(box.transform.position)}");
        }

        protected IEnumerator Power(string plateId, params string[] sockets)
        {
            var plate = FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == plateId);
            yield return Until(() => plate.IsPressed && sockets.All(m_Graph.Graph.IsPowered), 3f);
            float end = Time.time + 1f;
            while (Time.time < end)
            {
                if (!plate.IsPressed || !sockets.All(m_Graph.Graph.IsPowered))
                { Fail(plateId + " lost sustained power"); yield break; }
                yield return null;
            }
            Check(true, plateId + " supplies sustained power");
        }

        protected IEnumerator Cross(string socket, string room)
        {
            var frame = m_Graph.FrameOf(socket);
            string target = m_Graph.Graph.PartnerOf(socket);
            yield return Move(frame.Center - frame.Normal * 1.8f);
            if (Passed == false) yield break;
            int before = m_Traversal.TraversalCount;
            float end = Time.time + 10f;
            try
            {
                while (m_Traversal.TraversalCount == before && Time.time < end)
                {
                    float angle = TurnToward(frame.Normal);
                    m_Motor.MoveInput = !m_Traversal.IsTransitioning && Mathf.Abs(angle) < 5f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
            }
            finally { m_Motor.ClearInput(); }
            yield return Until(() => !m_Traversal.IsTransitioning && InRoom(room), 4f);
            if (!Check(m_Traversal.TraversalCount == before + 1 && InRoom(room), socket + " crossed once into " + room)) yield break;
            // Move inward before another route, including when the arrival stopped on a raised sill.
            var arrival = m_Graph.FrameOf(target);
            yield return Move(arrival.Center - arrival.Normal * 1.8f);
            yield return Until(() => m_Motor.IsGrounded, 4f);
            Check(m_Motor.IsGrounded && Vector3.Dot(m_Motor.FeetPosition - arrival.FloorPoint, -arrival.Gravity) < 0.1f,
                "arrival on the actual floor at " + m_Motor.FeetPosition);
        }
    }

    public class LevelC2A1Autoplay : C2AAutoplay
    {
        public const string Id = "Level_C2_A1_BoxOnly";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. Compare both window deliveries; connect H_r to D1_r");
            yield return See(new Vector3(-4.64f, 0f, -2.64f), "Socket_D1_r");
            if (Passed == false) yield break;
            yield return See(new Vector3(-4.64f, 0f, -4.64f), "Socket_D2_r");
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_H_r", "Socket_D1_r");
            if (Passed == false) yield break;
            MovableBody box = Box("Box_A");
            Step("2. store -> turn -> launch; push through the ObjectOnly source");
            yield return Push(box, Vector3.right, new Vector3(0f, 0.5f, 0f));
            if (Passed == false) yield break;
            yield return Push(box, Vector3.forward, new Vector3(0f, 0.5f, 2f));
            if (Passed == false) yield break;
            yield return Send(box, "Socket_H_r", "Room_D1", new Vector3(-3.49f, 0.52f, 0f));
            if (Passed == false) yield break;
            yield return Power("Plate_D1", "Socket_H_exit", "Socket_X_entry");
            if (Passed == false) yield break;
            Step("3. Take the powered Fixed exit and walk onto EXIT");
            yield return Cross("Socket_H_exit", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    public class LevelC2A2Autoplay : C2AAutoplay
    {
        public const string Id = "Level_C2_A2_TwoSizes";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. Discover P1; use PLAYER ONLY maintenance to discover R_receive and P2");
            yield return See(new Vector3(-5.64f, 0f, 2.86f), "Socket_P1_receive");
            if (Passed == false) yield break;
            yield return Cross("Socket_H_walk", "Room_R");
            if (Passed == false) yield break;
            yield return See(new Vector3(-19.64f, 0f, -3.64f), "Socket_P2_receive");
            if (Passed == false) yield break;
            yield return Move(new Vector3(-16f, 0f, -2.5f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_R_receive", "Socket_H_far");
            if (Passed == false) yield break;
            yield return Cross("Socket_R_walk", "Room_H");
            if (Passed == false) yield break;
            MovableBody small = Box("Box_Small"), big = Box("Box_Big");
            Step("2. Reserve small at turn; big uses near -> bypass -> far -> R ceiling");
            yield return Push(small, Vector3.back, new Vector3(-2.5f, 0.25f, 0f));
            if (Passed == false) yield break;
            yield return Push(small, Vector3.back, new Vector3(-2.5f, 0.25f, -2.5f));
            if (Passed == false) yield break;
            yield return Push(big, Vector3.forward, new Vector3(3f, 0.5f, 3f));
            if (Passed == false) yield break;
            yield return Push(big, Vector3.left, new Vector3(-2.5f, 0.5f, 3f));
            if (Passed == false) yield break;
            yield return Send(big, "Socket_H_far", "Room_R", new Vector3(0f, 0.5f, -0.6f));
            if (Passed == false) yield break;
            Step("3. Small uses turn -> near -> P1; first gate stays powered");
            yield return Push(small, Vector3.right, new Vector3(3f, 0.25f, -2.5f));
            if (Passed == false) yield break;
            yield return Send(small, "Socket_H_near", "Room_P1", new Vector3(3.74f, 0.27f, -2.5f));
            if (Passed == false) yield break;
            yield return Power("Plate_P1", "Socket_H_gate", "Socket_G_entry");
            if (Passed == false) yield break;
            Step("4. Maintain the separate player route; push big R_drop -> R_turn -> R_launch -> P2");
            yield return Cross("Socket_H_walk", "Room_R");
            if (Passed == false) yield break;
            yield return Push(big, Vector3.forward, new Vector3(-16f, 0.5f, 1.5f));
            if (Passed == false) yield break;
            yield return Push(big, Vector3.right, new Vector3(-14f, 0.5f, 1.5f));
            if (Passed == false) yield break;
            yield return Send(big, "Socket_R_send", "Room_P2", new Vector3(0f, 0.52f, 3.49f));
            if (Passed == false) yield break;
            yield return Power("Plate_P2", "Socket_G_exit", "Socket_X_entry");
            if (Passed == false) yield break;
            Step("5. Return via MAN; pass both independently powered gates; EXIT");
            yield return Cross("Socket_R_walk", "Room_H");
            if (Passed == false) yield break;
            yield return Cross("Socket_H_gate", "Room_G");
            if (Passed == false) yield break;
            yield return Cross("Socket_G_exit", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }
}
