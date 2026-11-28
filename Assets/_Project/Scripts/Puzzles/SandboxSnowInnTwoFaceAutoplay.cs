using System.Collections;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 §3.2 two-faced door sandbox main solution (<c>-level Sandbox_SnowInn_TwoFace_01 -autoplay</c>): through the
    /// front face into K (the sealed back face does not stop the body), back out onto the front side, round the door to
    /// the back side (no traversal), the sealed back face blocks, CONNECT the back face (crosshair only takes the face
    /// looking at the eye) to G_01, through the back face into G, then the goal.
    /// </summary>
    public class SandboxSnowInnTwoFaceAutoplay : AutoplayRunner
    {
        public const string Id = "Sandbox_SnowInn_TwoFace_01";
        public const string Front = "Socket_Y_01", Back = "Socket_Y_02";
        public override string LevelId => Id;

        StandingDoor Door => GameObject.Find("Room_Y/InteractionPoints/StandingDoor_TF_Y_1")?.GetComponent<StandingDoor>();

        protected override IEnumerator Run()
        {
            StandingDoor door = Door;
            if (!Check(door != null, "level has standing door TF_Y_1")) yield break;
            if (!Check(door.PlayerSide == StandingDoorFace.Front, $"spawn on the front side (got {door.PlayerSide})")) yield break;

            Step("1. Front face -> Room_K (back face sealed, its film must not stop the body)");
            int n = m_Traversal.TraversalCount;
            if (!Check(!door.FarColliderBlocks, "far (back) film collider is off while the front face is open")) yield break;
            yield return WalkThrough(new Vector3(0f, 0f, -3f), n + 1, 8f);
            if (!Check(InRoom("Room_K"), $"player in Room_K (in {PlayerRoomId})")) yield break;

            Step("2. K_01 back -> out of the front face, on the front side");
            yield return WalkThrough(new Vector3(30f, 0f, -6f), n + 2, 8f);
            if (!Check(InRoom("Room_Y") && m_Motor.FeetPosition.z > 0.3f && door.PlayerSide == StandingDoorFace.Front,
                    $"back on the front side (room {PlayerRoomId}, z {m_Motor.FeetPosition.z:F2}, side {door.PlayerSide})")) yield break;

            Step("3. Round the door to the back side: no traversal");
            yield return WalkTo(new Vector3(2.4f, 0f, 2f), 0.3f, 6f);
            yield return WalkTo(new Vector3(2.4f, 0f, -2f), 0.3f, 6f);
            yield return WalkTo(new Vector3(0f, 0f, -2.5f), 0.3f, 6f);
            if (!Check(m_Traversal.TraversalCount == n + 2 && door.PlayerSide == StandingDoorFace.Back,
                    $"on the back side without a traversal (count {m_Traversal.TraversalCount}, side {door.PlayerSide})")) yield break;

            Step("4. The sealed back face blocks");
            yield return WalkTo(new Vector3(0f, 0f, 1.5f), 0.2f, 2f);
            if (!Check(m_Traversal.TraversalCount == n + 2 && m_Motor.FeetPosition.z < -0.3f,
                    $"blocked by the sealed back face (z {m_Motor.FeetPosition.z:F2})")) yield break;
            yield return WalkTo(new Vector3(0f, 0f, -2.5f), 0.3f, 4f);

            Step("5. CONNECT the back face -> G_01");
            yield return ConnectFromAim(Back, "Socket_G_01");
            if (Passed == false) yield break;

            Step("6. Back face -> Room_G, then the goal");
            yield return WalkThrough(new Vector3(0f, 0f, 3f), n + 3, 8f);
            if (!Check(InRoom("Room_G"), $"player in Room_G (in {PlayerRoomId})")) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }
}
