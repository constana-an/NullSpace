using System.Collections;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Levels_v0.2 §6.6 main solution for Level_06_Outside, then the SYS-33 ending:
    ///   1. H: V_01 is discovered through two panes; O_01 is not discoverable from H (§6.9 sight-line constraint).
    ///   2. H → Z (0°), CONNECT Z_02 → V_01, ROTATE +90 (Z_02 becomes the floor-centre hatch), drop through to V.
    ///   3. V: O_01 discovered through the north window, still offline; back through V_01 onto the Z_02 hatch.
    ///   4. Z (+90): CONNECT Z_03 → O_01 (Z_03 is high on the north wall), push the box west to x = −2.5 then south
    ///      to z = −2 (Z-relative), keeping clear of the open Z_02 hatch.
    ///   5. ROTATE +90 to 180: the tray drops onto the box, Plate_Z_01 powers O_01, Z_03 is the floor-centre hatch.
    ///   6. Drop through Z_03 → O_01: up = +X on the facade; walk to the ending trigger; the ending runs to Done.
    /// World: H 8×4×8 at the origin, V 6×4×6 at (9,0,0), Z 8 m cube at (−40,0,0) (pivot (−40,4,0)); the box holds its
    /// world pose while the shell turns, so every Z target below is world = Z-relative + (−40, 0, 0).
    /// The session then checks that the ending returns to the main menu with the game marked completed.
    /// </summary>
    public class Level06Autoplay : AutoplayRunner
    {
        public const string Id = "Level_06_Outside";
        public override string LevelId => Id;

        static readonly Vector3 ZOrigin = new Vector3(-40f, 0f, 0f);
        /// <summary>Tray inner centre once it has dropped at 180° (Z-relative (−2.5, −2)).</summary>
        static readonly Vector3 TrayTarget = Z(-2.5f, 0.5f, -2f);

        static Vector3 Z(float x, float y, float z) => ZOrigin + new Vector3(x, y, z);

        MovableBody m_Box;
        RoomShell m_RoomZ;
        PressurePlate m_Plate;
        EndingDirector m_Ending;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            m_Box = GameObject.Find("Objects/Box_01")?.GetComponent<MovableBody>();
            m_RoomZ = m_Graph.RoomOf("Socket_Z_02");
            m_Plate = m_RoomZ != null ? m_RoomZ.transform.Find("InteractionPoints/Plate_Z_01")?.GetComponent<PressurePlate>() : null;
            m_Ending = FindAnyObjectByType<EndingDirector>();
            if (!Check(m_Box != null && m_Plate != null && m_Ending != null,
                    "level has Box_01, Plate_Z_01 and the EndingDirector")) yield break;
            if (!Check(!m_Graph.Graph.IsPowered("Socket_O_01"), "O_01 starts offline")) yield break;
            if (!Check(m_Ending.State == EndingState.Idle, "ending idle at the start")) yield break;

            Step("1. H: V_01 through two panes; O_01 not visible from H");
            yield return WalkTo(new Vector3(2f, 0f, 0f), 0.3f, 8f);
            yield return Aim(m_Graph.FrameOf("Socket_O_01").Center);
            yield return Wait(1f);
            if (!Check(!m_Graph.Graph.Socket("Socket_O_01").IsDiscovered, "O_01 not discoverable from H")) yield break;
            yield return Discover("Socket_V_01");
            if (!Check(m_Graph.Graph.Socket("Socket_V_01").IsDiscovered, "V_01 discovered from H")) yield break;

            Step("2. H -> Z through H_01");
            yield return WalkThrough(new Vector3(0f, 0f, 6f), 1, 12f);
            if (!Check(InRoom("Room_Z"), $"arrived in Room_Z (in {PlayerRoomId})")) yield break;

            Step("3. Z (0): CONNECT Z_02 -> V_01");
            yield return WalkTo(Z(0f, 0f, -2f), 0.15f, 8f);
            yield return ConnectFromAim("Socket_Z_02", "Socket_V_01");
            if (Passed == false) yield break;

            Step("4. Z: ROTATE +90 (Z_02 becomes the floor-centre hatch)");
            yield return Rotate(+1);
            if (Passed == false) yield break;
            if (!Check(m_RoomZ.QuarterTurns == 1, "Z at the +90 pose")) yield break;

            Step("5. Drop through Z_02 -> V_01");
            yield return WalkThrough(Z(0f, 0f, 0f), 2, 12f);
            if (!Check(InRoom("Room_V"), $"arrived in Room_V (in {PlayerRoomId})")) yield break;

            Step("6. V: O_01 through the north window (indicator off)");
            yield return WalkTo(new Vector3(9f, 0f, 1.5f), 0.3f, 8f);
            yield return Discover("Socket_O_01");
            if (!Check(m_Graph.Graph.Socket("Socket_O_01").IsDiscovered, "O_01 discovered from V")) yield break;
            if (!Check(!m_Graph.Graph.IsPowered("Socket_O_01"), "O_01 still offline")) yield break;

            Step("7. V -> Z through V_01 (onto the Z_02 hatch, still +90)");
            yield return WalkThrough(new Vector3(14f, 0f, 0f), 3, 12f);
            if (!Check(InRoom("Room_Z"), $"back in Room_Z (in {PlayerRoomId})")) yield break;
            if (!Check(m_RoomZ.QuarterTurns == 1, "Z still at +90")) yield break;
            Step($"   arrived at feet {m_Motor.FeetPosition} up {m_Motor.Up} v {m_Motor.Velocity}");
            // Off the hatch to the west first, then south, then east: a diagonal would clip the corner of Z_02, which
            // re-arms (and opens) once the body is 1 m clear of its rectangle.
            yield return WalkTo(Z(-2.3f, 0f, m_Motor.FeetPosition.z), 0.15f, 8f);
            yield return WalkTo(Z(-2.3f, 0f, -2.3f), 0.15f, 8f);
            yield return WalkTo(Z(0f, 0f, -2.3f), 0.15f, 8f);
            Step($"   at feet {m_Motor.FeetPosition} room {PlayerRoomId} grounded {m_Motor.IsGrounded} connect {m_Connect.Mode}");

            Step("8. Z (+90): CONNECT Z_03 -> O_01");
            yield return ConnectFromAim("Socket_Z_03", "Socket_O_01");
            if (Passed == false) yield break;

            Step("9. Push the box west to x = -2.5 (z = 2, north of the open Z_02 hatch)");
            yield return WalkTo(Z(3.45f, 0f, -2.3f), 0.08f, 8f);
            yield return WalkTo(Z(3.45f, 0f, m_Box.transform.position.z), 0.08f, 8f);
            yield return PushBox(Vector3.left, Z(-2.5f, 0.5f, 2f));
            if (Passed == false) yield break;

            Step("10. Push the box south to z = -2");
            float boxX = m_Box.transform.position.x;
            yield return WalkTo(new Vector3(boxX + 1f, 0f, Z(0f, 0f, 2.95f).z), 0.08f, 8f);
            yield return WalkTo(new Vector3(boxX, 0f, Z(0f, 0f, 2.95f).z), 0.08f, 8f);
            yield return PushBox(Vector3.back, TrayTarget);
            if (Passed == false) yield break;

            Step("11. Around the box (west side) to the band, clear of both hatches and the tray's landing");
            boxX = m_Box.transform.position.x;
            yield return WalkTo(new Vector3(boxX - 1f, 0f, m_Motor.FeetPosition.z), 0.1f, 8f);
            yield return WalkTo(new Vector3(boxX - 1f, 0f, Z(0f, 0f, -3.3f).z), 0.1f, 8f);
            yield return WalkTo(Z(1.5f, 0f, -3.3f), 0.1f, 8f);
            yield return WalkTo(Z(1.5f, 0f, -2.4f), 0.1f, 8f);

            Step("12. ROTATE +90 to 180: the tray drops onto the box and powers O_01");
            yield return Rotate(+1);
            if (Passed == false) yield break;
            if (!Check(m_RoomZ.QuarterTurns == 2, "Z at the 180 pose")) yield break;
            yield return Until(() => m_Box.IsGrounded && m_Plate.IsPressed, 3f);
            if (!Check(m_Plate.IsPressed, "plate pressed under the boxed tray")) yield break;
            if (!Check(m_Graph.Graph.IsPowered("Socket_O_01") && m_Graph.Graph.IsTraversable("Socket_Z_03"),
                    "O_01 powered, Z_03 traversable")) yield break;

            Step("13. Drop through Z_03 -> O_01: onto the facade");
            // SYS-35: O_01 was powered remotely (Plate_Z_01); Z_03's own membrane must open with it.
            yield return Until(() => !m_Graph.IsMembraneSolid("Socket_Z_03"), 1f);
            if (!Check(!m_Graph.IsMembraneSolid("Socket_Z_03"),
                    "Z_03 membrane open once its partner O_01 is powered")) yield break;
            m_Traversal.Blocked += OnBlocked;
            float nextLog = 0f;
            float stop = Time.time + 12f;
            while (m_Traversal.TraversalCount < 4 && Time.time < stop)
            {
                if (Time.time >= nextLog)
                {
                    nextLog = Time.time + 1f;
                    Step($"   feet {m_Motor.FeetPosition} grounded {m_Motor.IsGrounded} v {m_Motor.Velocity} " +
                         $"Z_03 solid {m_Graph.IsMembraneSolid("Socket_Z_03")} traversable {m_Graph.Graph.IsTraversable("Socket_Z_03")} " +
                         $"frame {m_Graph.FrameOf("Socket_Z_03").Class} centre {m_Graph.FrameOf("Socket_Z_03").Center}");
                }
                yield return null;
                if (m_Traversal.IsTransitioning) continue;
                Vector3 to = Vector3.ProjectOnPlane(Z(0f, 0f, 0f) - m_Motor.FeetPosition, m_Motor.Up);
                float angle = TurnToward(to);
                m_Motor.MoveInput = to.magnitude > 0.2f && Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
            }
            m_Traversal.Blocked -= OnBlocked;
            m_Motor.MoveInput = Vector2.up;
            yield return Wait(0.6f);
            m_Motor.MoveInput = Vector2.zero;
            yield return Wait(0.4f);
            Step($"   after: feet {m_Motor.FeetPosition} up {m_Motor.Up} count {m_Traversal.TraversalCount}");
            if (!Check(InRoom("Room_O"), $"arrived in Room_O (in {PlayerRoomId})")) yield break;
            if (!Check(Vector3.Dot(m_Motor.Up, Vector3.right) > 0.99f, $"player up = +X (up {m_Motor.Up})")) yield break;

            Step("14. Walk up the facade to the ending trigger");
            GoalZone goal = m_Puzzle.Goals.Count > 0 ? m_Puzzle.Goals[0] : null;
            if (!Check(goal != null && goal.IsEnding, "level goal is the ending trigger")) yield break;
            Step($"   goal at {goal.transform.position} size {goal.Size}; feet {m_Motor.FeetPosition}");
            float walkEnd = Time.time + 20f, walkLog = 0f;
            while (m_Puzzle.State == PuzzleState.Playing && Time.time < walkEnd)
            {
                if (Time.time >= walkLog)
                {
                    walkLog = Time.time + 1f;
                    Step($"   feet {m_Motor.FeetPosition} grounded {m_Motor.IsGrounded} v {m_Motor.Velocity} room {PlayerRoomId}");
                }
                Vector3 to = Vector3.ProjectOnPlane(goal.transform.position - m_Motor.FeetPosition, m_Motor.Up);
                float angle = TurnToward(to);
                m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Puzzle.State != PuzzleState.Playing, 3f);
            if (!Check(m_Puzzle.IsEnding, $"ending goal reached (puzzle {m_Puzzle.State})")) yield break;
            if (!Check(m_Ending.IsActive && m_Motor.InStasis, "ending started, body in Stasis")) yield break;

            Step("15. The ending runs to Done (or to its next-chapter choice, which the session makes)");
            bool reduced = ComfortSettings.Rotation == RotationComfort.ReducedMotion;
            float farthest = 0f;
            float end = Time.time + EndingDirector.DetachSeconds + EndingDirector.PullBackSeconds
                        + EndingDirector.TitleSeconds + 5f;
            bool Settled() => m_Ending.State == EndingState.Done || (m_Ending.OffersNextChapter && m_Ending.AcceptsChoice);
            while (!Settled() && Time.time < end)
            {
                farthest = Mathf.Max(farthest, m_Ending.PullDistance);
                yield return null;
            }
            if (!Check(Settled(), $"ending reached Done or its choice (state {m_Ending.State})")) yield break;
            if (!Check(m_Ending.UsedReducedMotionPath == reduced, $"comfort path matches the setting (reduced = {reduced})")) yield break;
            if (!Check(Mathf.Approximately(m_Ending.Progress, 1f), "ending progress 1")) yield break;
            if (!Check(farthest > 0.95f * EndingDirector.PullBackDistance, $"camera pulled back {farthest:F0} m")) yield break;
            Pass();
        }

        void OnBlocked(string socketId) => Step($"   traversal BLOCKED at exit {socketId}");

        /// <summary>As in <see cref="Level04Autoplay"/>: face <paramref name="axis"/> and walk the box to <paramref name="target"/>.</summary>
        IEnumerator PushBox(Vector3 axis, Vector3 target)
        {
            float end = Time.time + 12f;
            while (Vector3.Dot(target - m_Box.transform.position, axis) > 0.09f && Time.time < end)
            {
                if (!m_Box.IsGrounded)
                {
                    Fail("box lost grounding while pushing");
                    yield break;
                }
                float angle = TurnToward(axis);
                m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Motor.Velocity.magnitude < 0.05f, 1f);
            yield return Wait(0.3f);
            float along = Vector3.Dot(target - m_Box.transform.position, axis);
            Vector3 lateral = Vector3.ProjectOnPlane(m_Box.transform.position - target, axis);
            if (!Check(Mathf.Abs(along) < 0.2f,
                    $"box reached {target} along the push axis (box at {m_Box.transform.position})")) yield break;
            Check(lateral.magnitude < 0.15f, $"push stayed near a single room axis (lateral {lateral.magnitude:F3} m)");
        }
    }
}
