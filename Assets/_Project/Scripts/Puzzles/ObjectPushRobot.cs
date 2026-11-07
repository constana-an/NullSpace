using System;
using System.Collections;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch2 robot helper: "push box X through door Y" by driving the real player (MoveInput + yaw), as a playtester
    /// would. Used by <see cref="SandboxObjectDoorsAutoplay"/>; PlayMode fixtures can call it the same way (input
    /// controller disabled, so the robot is the only source of intent).
    ///
    /// Assumes the box is grounded in the same room as the player and already lined up with the door on the push axis
    /// (the door's outward normal); it walks to the box's far side, faces the door and walks until the box went
    /// through, was refused, or the timeout ran out.
    /// </summary>
    public static class ObjectPushRobot
    {
        public enum Outcome
        {
            /// <summary>The box went through a door (<see cref="ObjectTraversal.TraversalCount"/> went up).</summary>
            Traversed,
            /// <summary>The box was refused (exit blocked, too large, type) — see <see cref="ObjectTraversal.LastRejection"/>.</summary>
            Refused,
            TimedOut
        }

        const float TurnSpeed = 360f;
        const float StandOff = 0.2f;

        /// <summary>Where the player's feet go to push <paramref name="box"/> along <paramref name="axis"/>.</summary>
        public static Vector3 PushStance(PlayerMotor motor, MovableBody box, Vector3 axis)
        {
            Vector3 up = motor.Up;
            Vector3 flatAxis = Vector3.ProjectOnPlane(axis, up).normalized;
            // Only the horizontal position matters (WalkTo projects onto the player's floor plane).
            return box.transform.position - flatAxis * (box.Size * 0.5f + motor.Tuning.radius + StandOff);
        }

        /// <summary>Push <paramref name="box"/> through <paramref name="socketId"/>; <paramref name="done"/> gets the outcome.</summary>
        public static IEnumerator PushThrough(PlayerMotor motor, PlayerCamera camera, RoomGraphManager graph, MovableBody box,
            string socketId, float timeout, Action<Outcome> done)
        {
            Vector3 axis = Vector3.ProjectOnPlane(graph.FrameOf(socketId).Normal, motor.Up).normalized;
            int traversals = box.Traversal.TraversalCount;
            int rejectionsBefore = s_Rejections;
            void OnRejected(MovableBody b, string s, string t, ObjectTraversalRejection r)
            {
                if (b == box) s_Rejections++;
            }
            ObjectTraversal.Rejected += OnRejected;
            try
            {
                float end = Time.time + timeout;
                // 1. Walk to the stance behind the box.
                yield return WalkTo(motor, camera, PushStance(motor, box, axis), 0.08f, end);
                // 2. Face the door and walk.
                while (Time.time < end)
                {
                    if (box.Traversal.TraversalCount > traversals) { Stop(motor); done?.Invoke(Outcome.Traversed); yield break; }
                    if (s_Rejections > rejectionsBefore) { Stop(motor); done?.Invoke(Outcome.Refused); yield break; }
                    float angle = TurnToward(motor, camera, axis);
                    motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
                Stop(motor);
                done?.Invoke(Outcome.TimedOut);
            }
            finally
            {
                ObjectTraversal.Rejected -= OnRejected;
                motor.MoveInput = Vector2.zero;
            }
        }

        static int s_Rejections;

        /// <summary>Turn toward the feet target and walk there (horizontal distance within <paramref name="tolerance"/>).</summary>
        public static IEnumerator WalkTo(PlayerMotor motor, PlayerCamera camera, Vector3 target, float tolerance, float endTime)
        {
            while (Time.time < endTime)
            {
                Vector3 to = Vector3.ProjectOnPlane(target - motor.FeetPosition, motor.Up);
                float distance = to.magnitude;
                if (distance < tolerance) break;
                float angle = TurnToward(motor, camera, to);
                motor.MoveInput = Mathf.Abs(angle) < 30f ? new Vector2(0f, Mathf.Clamp(distance / 0.8f, 0.25f, 1f)) : Vector2.zero;
                yield return null;
            }
            Stop(motor);
            float settle = Time.time + 1f;
            while (motor.Velocity.magnitude > 0.05f && Time.time < settle) yield return null;
        }

        /// <summary>Yaws toward a horizontal direction at a mouse-like rate; returns the remaining angle.</summary>
        public static float TurnToward(PlayerMotor motor, PlayerCamera camera, Vector3 direction)
        {
            direction = Vector3.ProjectOnPlane(direction, motor.Up);
            if (direction.sqrMagnitude < 1e-6f) return 0f;
            float angle = Vector3.SignedAngle(motor.transform.forward, direction, motor.Up);
            float step = Mathf.Clamp(angle, -TurnSpeed * Time.deltaTime, TurnSpeed * Time.deltaTime);
            camera.AddLookDegrees(new Vector2(step, 0f));
            return angle - step;
        }

        static void Stop(PlayerMotor motor) => motor.MoveInput = Vector2.zero;
    }
}
