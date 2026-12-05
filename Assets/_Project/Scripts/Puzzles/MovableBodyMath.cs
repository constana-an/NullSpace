using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Pure math for movable objects (SYS-10/11, S7B contract). No GameObjects, EditMode-testable.
    /// </summary>
    public static class MovableBodyMath
    {
        public const float PushSpeed = 2f, FallAcceleration = 9.81f, TerminalSpeed = 20f;

        const float MinPlaneComponent = 1e-4f;
        const float TieTolerance = 1e-3f;

        /// <summary>
        /// The push axis for a move direction: <paramref name="moveDir"/> projected onto the plane perpendicular to
        /// <paramref name="gravity"/>, snapped to one of the four world axis directions in that plane (unit vector).
        /// Returns <see cref="Vector3.zero"/> when the plane component is under 1e-4, or when the two axis components
        /// are within 1e-3 of each other (a tie picks no direction).
        /// </summary>
        public static Vector3 PushAxis(Vector3 moveDir, Vector3 gravity)
        {
            Vector3 g = gravity.sqrMagnitude > 0f ? gravity.normalized : Vector3.down;
            Vector3 axis = Vector3.ProjectOnPlane(moveDir, g);
            if (axis.magnitude < MinPlaneComponent) return Vector3.zero;

            // The two world axis components spanning the plane (the gravity-aligned one is ~0 after the projection).
            Vector3 abs = new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z));
            if (Mathf.Abs(g.x) > 0.5f) abs.x = 0f;
            else if (Mathf.Abs(g.y) > 0.5f) abs.y = 0f;
            else abs.z = 0f;

            float c0, c1;
            Vector3 axis0, axis1;
            if (Mathf.Abs(g.x) > 0.5f)
            {
                c0 = abs.y; axis0 = Vector3.up; c1 = abs.z; axis1 = Vector3.forward;
            }
            else if (Mathf.Abs(g.y) > 0.5f)
            {
                c0 = abs.x; axis0 = Vector3.right; c1 = abs.z; axis1 = Vector3.forward;
            }
            else
            {
                c0 = abs.x; axis0 = Vector3.right; c1 = abs.y; axis1 = Vector3.up;
            }

            if (Mathf.Abs(c0 - c1) < TieTolerance) return Vector3.zero;
            if (c1 > c0) { (c0, c1) = (c1, c0); (axis0, axis1) = (axis1, axis0); }
            return Vector3.Dot(axis, axis0) >= 0f ? axis0 : -axis0;
        }

        /// <summary>One step of falling: accelerate toward the terminal speed (speed is along gravity, >= 0).</summary>
        public static float StepFallSpeed(float speed, float dt) =>
            Mathf.Min(speed + FallAcceleration * dt, TerminalSpeed);

        // ------------------------------------------------------------------ Issue #74: ice-loop detection (pure math)

        /// <summary>One door crossing of a sliding box: source and target socket, slide speed after the arrival.</summary>
        public readonly struct LoopCrossing
        {
            public readonly string Source;
            public readonly string Target;
            public readonly float Speed;

            public LoopCrossing(string source, string target, float speed)
            {
                Source = source;
                Target = target;
                Speed = speed;
            }
        }

        /// <summary>The two laps' speeds may differ by at most this (m/s) and still count as unchanged.</summary>
        public const float LoopSpeedTolerance = 0.01f;
        /// <summary>Laps with more door crossings than this are not recognised as a loop.</summary>
        public const int MaxLoopPeriod = 8;

        /// <summary>
        /// Issue #74: the smallest lap length p ≤ <paramref name="maxPeriod"/> such that <paramref name="history"/>
        /// ends with the same p crossings twice in a row — same source / target sequence, speed unchanged within
        /// <see cref="LoopSpeedTolerance"/>. Two identical laps mean the box is deterministically circling (same state,
        /// same graph → same future). 0 = no loop.
        /// </summary>
        public static int FindLoopPeriod(IReadOnlyList<LoopCrossing> history, int maxPeriod = MaxLoopPeriod)
        {
            if (history == null) return 0;
            for (int p = 1; p <= maxPeriod && 2 * p <= history.Count; p++)
            {
                bool match = true;
                for (int i = 0; i < p && match; i++)
                {
                    LoopCrossing a = history[history.Count - 2 * p + i];
                    LoopCrossing b = history[history.Count - p + i];
                    match = a.Source == b.Source && a.Target == b.Target
                            && Mathf.Abs(a.Speed - b.Speed) <= LoopSpeedTolerance;
                }
                if (match) return p;
            }
            return 0;
        }

        /// <summary>Issue #74: one lap as text — "source&gt;target,source&gt;target" (socket ids never contain '&gt;' or ',').</summary>
        public static string FormatLoopDoors(IReadOnlyList<LoopCrossing> lap)
        {
            var text = new StringBuilder();
            for (int i = 0; i < lap.Count; i++)
            {
                if (i > 0) text.Append(',');
                text.Append(lap[i].Source).Append('>').Append(lap[i].Target);
            }
            return text.ToString();
        }

        /// <summary>Issue #74: parses <see cref="FormatLoopDoors"/> (speeds are not stored; they are 0 here).</summary>
        public static bool TryParseLoopDoors(string text, out (string source, string target)[] pairs)
        {
            pairs = null;
            if (string.IsNullOrEmpty(text)) return false;
            string[] items = text.Split(',');
            var parsed = new (string, string)[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                int sep = items[i].IndexOf('>');
                if (sep <= 0 || sep == items[i].Length - 1 || items[i].IndexOf('>', sep + 1) >= 0) return false;
                parsed[i] = (items[i].Substring(0, sep), items[i].Substring(sep + 1));
            }
            pairs = parsed;
            return true;
        }
    }
}
