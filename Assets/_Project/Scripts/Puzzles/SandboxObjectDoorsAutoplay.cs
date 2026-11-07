using System.Collections;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch2 sandbox main solution (<c>-level Sandbox_ObjectDoors_01 -autoplay</c>): a box dropped through a wall door that
    /// a ROTATE turned into a floor hatch, small box through the 0.5 m door,
    /// large box refused by a blocked exit, a box through the ObjectOnly gate (the player is refused there), a box
    /// through a plain wall door with the player following through the same door (the box is auto-nudged), the player
    /// through the PlayerOnly door, a box around the wall self-loop (exactly one
    /// traversal), then the goal.
    /// </summary>
    public class SandboxObjectDoorsAutoplay : AutoplayRunner
    {
        public const string Id = "Sandbox_ObjectDoors_01";
        public override string LevelId => Id;

        MovableBody Box(string id) => GameObject.Find("Objects/" + id)?.GetComponent<MovableBody>();

        IEnumerator Push(string boxId, string socketId, ObjectPushRobot.Outcome expected)
        {
            MovableBody box = Box(boxId);
            if (!Check(box != null, $"level has {boxId}")) yield break;
            ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(m_Motor, m_Camera, m_Graph, box, socketId, 15f, o => outcome = o);
            Check(outcome == expected, $"{boxId} at {socketId}: {outcome} (expected {expected}, last rejection " +
                                       $"{box.Traversal.LastRejection})");
            yield return Wait(0.5f);
        }

        protected override IEnumerator Run()
        {
            Step("0. Into Room_R; ROTATE +90 turns the north door R_02 into a floor hatch under Box_Rot -> it drops to Room_C");
            int start = m_Traversal.TraversalCount;
            yield return WalkThrough(new Vector3(0f, 0f, -7f), start + 1, 8f);
            if (!Check(InRoom("Room_R"), $"player in Room_R (in {PlayerRoomId})")) yield break;
            yield return ObjectPushRobot.WalkTo(m_Motor, m_Camera, new Vector3(0f, 0f, -19.5f), 0.15f, Time.time + 8f);
            MovableBody rot = Box("Box_Rot");
            if (!Check(rot != null && rot.Traversal.TraversalCount == 0, "Box_Rot waits in Room_R")) yield break;
            yield return Rotate(+1);
            if (Passed == false) yield break;
            yield return Until(() => rot.Traversal.TraversalCount > 0, 4f);
            if (!Check(rot.Traversal.TraversalCount == 1 && rot.Traversal.LastSource == "Socket_R_02"
                       && rot.Room.RoomId == "Room_C", $"Box_Rot fell through R_02 into Room_C (room {rot.Room.RoomId})")) yield break;
            yield return Until(() => rot.IsGrounded, 3f);
            yield return Rotate(-1);
            if (Passed == false) yield break;
            yield return WalkThrough(new Vector3(-6f, 0f, -18f), start + 2, 10f);
            if (!Check(InRoom("Room_A"), $"back in Room_A (in {PlayerRoomId})")) yield break;

            Step("1. Small box (0.5 m) through the MAX 0.5 m door A_02 -> Room_C");
            yield return Push("Box_Small", "Socket_A_02", ObjectPushRobot.Outcome.Traversed);
            if (Passed == false) yield break;
            if (!Check(Box("Box_Small").Room != null && Box("Box_Small").Room.RoomId == "Room_C", "small box is in Room_C"))
                yield break;

            Step("2. Large box into A_06: exit in Room_C is plugged by Box_Plug -> refused, stays in Room_A");
            yield return Push("Box_Large", "Socket_A_06", ObjectPushRobot.Outcome.Refused);
            if (Passed == false) yield break;
            MovableBody large = Box("Box_Large");
            if (!Check(large.Traversal.LastRejection == ObjectTraversalRejection.ExitBlocked, "refusal reason is ExitBlocked")
                || !Check(large.Room.RoomId == "Room_A", "large box stayed in Room_A")) yield break;
            m_Motor.MoveInput = Vector2.zero;
            yield return Wait(0.5f);

            Step("3. Gate box through the ObjectOnly door A_03 -> Room_D; the player is refused there");
            yield return Push("Box_Gate", "Socket_A_03", ObjectPushRobot.Outcome.Traversed);
            if (Passed == false) yield break;
            if (!Check(Box("Box_Gate").Room.RoomId == "Room_D", "gate box is in Room_D")) yield break;
            int before = m_Traversal.TraversalCount;
            yield return ObjectPushRobot.WalkTo(m_Motor, m_Camera, new Vector3(-5.5f, 0f, 0f), 0.1f, Time.time + 3f);
            if (!Check(m_Traversal.TraversalCount == before && InRoom("Room_A"), "player cannot pass the ObjectOnly gate")
                || !Check(m_Traversal.LastPassRefused == "Socket_A_03", $"PassRefused raised for A_03 (got {m_Traversal.LastPassRefused})"))
                yield break;

            Step("4. Big box through the plain wall door A_01 -> Room_B");
            yield return Push("Box_Big", "Socket_A_01", ObjectPushRobot.Outcome.Traversed);
            if (Passed == false) yield break;
            if (!Check(Box("Box_Big").Room.RoomId == "Room_B", "big box is in Room_B")) yield break;

            Step("5. Player follows the big box through the SAME door A_01 (the box is nudged out of the exit), then PlayerOnly B_02 -> Room_E");
            int count = m_Traversal.TraversalCount;
            MovableBody big = Box("Box_Big");
            int nudges = big.NudgeCount;
            yield return WalkThrough(new Vector3(-2.5f, 0f, 7f), count + 1, 8f);
            if (!Check(InRoom("Room_B"), $"player followed into Room_B (in {PlayerRoomId})")
                || !Check(big.NudgeCount == nudges + 1 && big.Room.RoomId == "Room_B" && big.transform.position.z > 17.2f,
                    $"Box_Big was nudged clear of B_01's exit (nudges {big.NudgeCount}, at {big.transform.position})"))
                yield break;
            // Sidestep east along the south wall (the nudged box is just north of the arrival point), then north.
            yield return ObjectPushRobot.WalkTo(m_Motor, m_Camera, new Vector3(-0.5f, 0f, m_Motor.FeetPosition.z), 0.15f, Time.time + 6f);
            yield return WalkThrough(new Vector3(0f, 0f, 26f), count + 2, 10f);
            if (!Check(InRoom("Room_E"), $"player in Room_E (in {PlayerRoomId})")) yield break;

            Step("6. Loop box through the self-loop E_02 -> E_03: one seamless pass, no endless loop");
            yield return Push("Box_Loop", "Socket_E_02", ObjectPushRobot.Outcome.Traversed);
            if (Passed == false) yield break;
            MovableBody loop = Box("Box_Loop");
            yield return Wait(2f);
            if (!Check(loop.Traversal.TraversalCount == 1, $"self-loop box traversed once (got {loop.Traversal.TraversalCount})")
                || !Check(loop.transform.position.x < -2.5f && loop.Room.RoomId == "Room_E" && loop.IsGrounded,
                    $"box came out of E_03 on the west side (at {loop.transform.position})")) yield break;

            Step("7. Goal");
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }
}
