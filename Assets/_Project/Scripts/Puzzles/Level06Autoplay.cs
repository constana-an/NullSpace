using System.Collections;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Levels_v0.2 §6.6 main solution for Level_06_Outside, then the SYS-33 ending:
    ///   1. H: V_01 is discovered through two panes; O_01 is not discoverable from H (§6.9 sight-line constraint).
    ///   2. H → Z (0°), CONNECT Z_03 → V_01, ROTATE +90 twice (180: Z_03 is the floor-centre hatch, the flat tray
    ///      lies on the floor under Z_04, now high on the north wall), drop through to V.
    ///   3. V (chapter 1 + 2 merge, 2026-12-02: the box beat): O_01 discovered through the north window, offline;
    ///      CONNECT V_01 → Z_04, push the box (it waits in V) north then east through V_01: it drops onto the tray,
    ///      Plate_Z_01 powers O_01 in view of the window.
    ///   4. CONNECT V_01 → O_01 and walk out: up = +X on the facade; walk to the ending trigger; the ending runs to Done.
    /// World: H 8×4×8 at the origin, V 6×4×6 at (9,0,0), Z 8 m cube at (−40,0,0) (pivot (−40,4,0)); the box holds its
    /// world pose while the shell turns, so every Z target below is world = Z-relative + (−40, 0, 0).
    /// The session then checks that the ending returns to the main menu with the game marked completed.
    /// </summary>
    public class Level06Autoplay : AutoplayRunner
    {
        public const string Id = "Level_06_Outside";
        public override string LevelId => Id;

        static readonly Vector3 ZOrigin = new Vector3(-40f, 0f, 0f);
        static Vector3 Z(float x, float y, float z) => ZOrigin + new Vector3(x, y, z);

        /// <summary>
        /// Ch1 playtest v2 F-1 (2026-12-10): the EXIT pad stands in front of the shed's south door (where 1-02 begins),
        /// not a few steps inside the garden. From the gate the way runs out of the garden's open south side and round
        /// the shed: this world point is the garden's south-west corner, past the railing's end (yard-local (6.6, -1.2)).
        /// Shared with the PlayMode robots (<c>LevelRobotFixture.WalkOntoGoal</c>).
        /// </summary>
        public static readonly Vector3[] YardRoute = { new Vector3(-5.4f, 22.3f, 10.8f) };
        /// <summary>F-1: seconds in the yard (gate crossing to the ending) the robot's route must take at least.</summary>
        public const float MinYardSeconds = 3f;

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

            Step("3. Z (0): CONNECT Z_03 (ceiling) -> V_01");
            yield return WalkTo(Z(0f, 0f, -2f), 0.15f, 8f);
            yield return ConnectFromAim("Socket_Z_03", "Socket_V_01");
            if (Passed == false) yield break;

            Step("4. Z: ROTATE +90 twice (180: Z_03 becomes the floor-centre hatch, the tray lies on the floor)");
            yield return Rotate(+1);
            if (Passed == false) yield break;
            yield return Rotate(+1);
            if (Passed == false) yield break;
            if (!Check(m_RoomZ.QuarterTurns == 2, "Z at the 180 pose")) yield break;
            if (!Check(!m_Plate.IsPressed && !m_Graph.Graph.IsPowered("Socket_O_01"), "the empty tray powers nothing")) yield break;

            Step("5. Drop through Z_03 -> V_01");
            yield return WalkThrough(Z(0f, 0f, 0f), 2, 12f);
            if (!Check(InRoom("Room_V"), $"arrived in Room_V (in {PlayerRoomId})")) yield break;

            Step("6. V: O_01 through the north window (indicator off)");
            yield return WalkTo(new Vector3(10f, 0f, 1.5f), 0.3f, 8f);
            yield return Discover("Socket_O_01");
            if (!Check(m_Graph.Graph.Socket("Socket_O_01").IsDiscovered, "O_01 discovered from V")) yield break;
            if (!Check(!m_Graph.Graph.IsPowered("Socket_O_01"), "O_01 still offline")) yield break;

            Step("7. V: CONNECT V_01 -> Z_04 (at 180 Z_04 is high on Z's north wall, right above the tray)");
            yield return ConnectFromAim("Socket_V_01", "Socket_Z_04");
            if (Passed == false) yield break;

            Step("8. V: push the box north onto the door's axis, then east through V_01: it drops onto the tray");
            yield return WalkTo(new Vector3(10f, 0f, -2.6f), 0.08f, 8f);
            yield return WalkTo(new Vector3(8f, 0f, -2.6f), 0.08f, 8f);
            yield return PushBox(Vector3.forward, new Vector3(8f, 0.5f, 0f));
            if (Passed == false) yield break;
            yield return WalkTo(new Vector3(6.85f, 0f, m_Motor.FeetPosition.z), 0.08f, 8f);
            yield return WalkTo(new Vector3(6.85f, 0f, 0f), 0.08f, 8f);
            ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(m_Motor, m_Camera, m_Graph, m_Box, "Socket_V_01", 15f, o => outcome = o);
            if (!Check(outcome == ObjectPushRobot.Outcome.Traversed && m_Box.Room == m_RoomZ && InRoom("Room_V"),
                    $"box alone through V_01 into Z ({outcome}, {m_Box.Traversal.LastRejection})")) yield break;
            yield return Until(() => m_Box.IsGrounded && m_Plate.IsPressed, 4f);
            if (!Check(m_Plate.IsPressed && m_Graph.Graph.IsPowered("Socket_O_01"),
                    $"box landed on the tray and O_01 came online (box {m_Box.transform.position})")) yield break;

            Step("9. V: CONNECT V_01 -> O_01 (the door the box just went through)");
            yield return WalkTo(new Vector3(10f, 0f, 0f), 0.15f, 8f);
            yield return ConnectFromAim("Socket_V_01", "Socket_O_01");
            if (Passed == false) yield break;
            if (!Check(m_Plate.IsPressed, "the box stays on the plate after the replacement")) yield break;

            Step("10. V -> O through V_01: onto the facade");
            m_Traversal.Blocked += OnBlocked;
            yield return WalkThrough(new Vector3(14f, 0f, 0f), 3, 12f);
            m_Traversal.Blocked -= OnBlocked;
            yield return Until(() => !m_Traversal.IsTransitioning, 3f);
            m_Motor.MoveInput = Vector2.up;
            yield return Wait(0.6f);
            m_Motor.MoveInput = Vector2.zero;
            yield return Wait(0.4f);
            Step($"   after: feet {m_Motor.FeetPosition} up {m_Motor.Up} count {m_Traversal.TraversalCount}");
            if (!Check(InRoom("Room_O"), $"arrived in Room_O (in {PlayerRoomId})")) yield break;
            if (!Check(Vector3.Dot(m_Motor.Up, Vector3.right) > 0.99f, $"player up = +X (up {m_Motor.Up})")) yield break;

            Step("14. Walk up the facade to its top door: it opens at 1-02's garden gate (a copy of the yard, on the roof), facing the shed; out of the garden and round to the EXIT pad at the shed's front door");
            GoalZone goal = m_Puzzle.Goals.Count > 0 ? m_Puzzle.Goals[0] : null;
            if (!Check(goal != null && goal.IsEnding, "level goal is the ending trigger")) yield break;
            DoorFrame topFrame = m_Graph.FrameOf("Socket_O_02");
            Vector3 topDoor = topFrame.Center, square = topDoor - topFrame.Normal * 1.8f; // in line first: no railing up here
            bool lined = false;
            float shedAngle = -1f, yardStart = -1f, doorAngle = 180f;
            int via = 0;
            DoorFrame shedDoor = m_Graph.FrameOf("Socket_FY_01");
            int beforeTop = m_Traversal.TraversalCount;
            Step($"   top door at {topDoor}, goal at {goal.transform.position} size {goal.Size}; feet {m_Motor.FeetPosition}");
            float walkEnd = Time.time + 25f, walkLog = 0f;
            while (m_Puzzle.State == PuzzleState.Playing && Time.time < walkEnd)
            {
                if (Time.time >= walkLog)
                {
                    walkLog = Time.time + 1f;
                    Step($"   feet {m_Motor.FeetPosition} grounded {m_Motor.IsGrounded} v {m_Motor.Velocity} room {PlayerRoomId}");
                }
                bool inYard = m_Traversal.TraversalCount > beforeTop;
                if (inYard && shedAngle < 0f && !m_Traversal.IsTransitioning && m_Graph.PlayerRoom == null)
                {
                    // The frame of the crossing can leave the player between rooms (no PlayerRoom yet): look next frame.
                    m_Motor.MoveInput = Vector2.zero; yield return null; continue;
                }
                if (inYard && shedAngle < 0f && !m_Traversal.IsTransitioning)
                {
                    // Playtest v2 #1: out of the gate the shed is in the picture (1-02's #18 frame), no turning round.
                    Vector3 shed = m_Graph.PlayerRoom.transform.position + Vector3.up * 1.5f;
                    shedAngle = Vector3.Angle(Vector3.ProjectOnPlane(m_Camera.transform.forward, Vector3.up),
                        Vector3.ProjectOnPlane(shed - m_Camera.transform.position, Vector3.up));
                    if (!Check(InRoom("Room_FY") && shedAngle < 40f, $"out of the gate, the shed is in view ({shedAngle:F0} deg off)")) yield break;
                    yardStart = Time.time;
                }
                if (inYard && shedAngle >= 0f)
                    doorAngle = Mathf.Min(doorAngle, Vector3.Angle(m_Camera.transform.forward, shedDoor.Center - m_Camera.transform.position));
                if (m_Traversal.IsTransitioning) { m_Motor.MoveInput = Vector2.zero; yield return null; continue; }
                lined |= Vector3.ProjectOnPlane(square - m_Motor.FeetPosition, m_Motor.Up).magnitude < 0.3f;
                if (inYard && via < YardRoute.Length && Vector3.ProjectOnPlane(YardRoute[via] - m_Motor.FeetPosition, Vector3.up).magnitude < 0.4f) via++;
                Vector3 aim = inYard ? (via < YardRoute.Length ? YardRoute[via] : goal.transform.position)
                    : lined ? topDoor - topFrame.Normal * -3f : square;
                Vector3 to = Vector3.ProjectOnPlane(aim - m_Motor.FeetPosition, m_Motor.Up);
                float angle = TurnToward(to);
                m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Puzzle.State != PuzzleState.Playing, 3f);
            if (!Check(m_Puzzle.IsEnding && InRoom("Room_FY") && Vector3.Dot(m_Motor.Up, Vector3.up) > 0.99f,
                    $"ending goal reached in the roof yard (puzzle {m_Puzzle.State}, room {PlayerRoomId}, up {m_Motor.Up})")) yield break;
            if (!Check(m_Ending.IsActive && m_Motor.InStasis, "ending started, body in Stasis")) yield break;
            // F-1: time in the yard to recognise 1-02's yard, and the shed's door swept by the view on the way.
            float yardSeconds = yardStart >= 0f ? Time.time - yardStart : -1f;
            if (!Check(yardSeconds >= MinYardSeconds, $"{yardSeconds:F1} s in the yard before the ending (>= {MinYardSeconds})")) yield break;
            if (!Check(doorAngle < 35f, $"the shed's south door came into view on the way ({doorAngle:F0} deg off the view at best)")) yield break;

            Step("15. The ending runs to Done (or to its next-chapter choice, which the session makes)");
            bool reduced = ComfortSettings.Rotation == RotationComfort.ReducedMotion;
            float farthest = 0f;
            float end = Time.time + m_Ending.CameraSeconds + EndingDirector.TitleSeconds + 5f;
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
