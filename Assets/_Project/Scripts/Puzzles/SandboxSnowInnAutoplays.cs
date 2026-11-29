using System.Collections;
using System.Linq;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 §1.2 sandbox main solution (<c>-level Sandbox_SnowInn_Melt_01 -autoplay</c>, Development builds: Release has
    /// no sandboxes): through the Fixed door P_02 into the guest room R, CONNECT the red door R_01 to the steam door P_01,
    /// wait for the steam to melt the hatch seal Ice_R_1 (and the pedestal Ice_R_2: Box_R drops to the floor), step onto
    /// the hatch R_02, fall into the stairwell L and walk onto the EXIT.
    /// </summary>
    public class SandboxSnowInnMeltAutoplay : AutoplayRunner
    {
        public const string Id = "Sandbox_SnowInn_Melt_01";
        public override string LevelId => Id;

        /// <summary>World points of the sandbox (rooms: P at the origin, R at z 9, L under R).</summary>
        public static readonly Vector3 BeyondP02 = new Vector3(-1.6f, 0f, 7.5f), HatchR02 = new Vector3(0f, 0f, 10f);

        protected override IEnumerator Run()
        {
            SteamSystem steam = SteamSystem.Find();
            if (!Check(steam != null, "level has the Steam system")) yield break;
            if (!Check(!steam.IsMelted("Ice_R_1") && steam.Block("Ice_R_1").IsSolid, "hatch seal Ice_R_1 solid at the start")) yield break;

            Step("1. Through the Fixed door P_02 into the guest room R");
            yield return WalkThrough(BeyondP02, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_R"), $"player in Room_R (in {PlayerRoomId})")) yield break;

            Step("2. CONNECT R_01 -> P_01 (the steam door): steam comes out of R_01");
            yield return ConnectFromAim("Socket_R_01", "Socket_P_01");
            if (Passed == false) yield break;
            if (!Check(steam.FlowingExits.Contains("Socket_R_01"), "steam flows out of R_01")) yield break;

            Step("3. Wait for the steam: Ice_R_1 (hatch seal) and Ice_R_2 (pedestal) melt; Box_R drops");
            yield return Until(() => steam.IsMelted("Ice_R_1") && !steam.Block("Ice_R_1").IsSolid, 4f);
            if (!Check(steam.IsMelted("Ice_R_1") && !steam.Block("Ice_R_1").IsSolid, "Ice_R_1 melted")) yield break;
            if (!Check(steam.IsMelted("Ice_R_2"), "Ice_R_2 melted")) yield break;
            MovableBody box = GameObject.Find("Objects/Box_R")?.GetComponent<MovableBody>();
            if (box != null)
            {
                yield return Until(() => box.IsGrounded && box.transform.position.y < 0.6f, 3f);
                Check(box.transform.position.y < 0.6f, $"Box_R dropped to the floor (centre y {box.transform.position.y:F2})");
            }

            Step("4. Onto the open hatch R_02: fall into the stairwell L");
            yield return WalkThrough(HatchR02, m_Traversal.TraversalCount + 1, 10f);
            yield return Until(() => m_Motor.IsGrounded && !m_Traversal.IsTransitioning, 4f);
            if (!Check(InRoom("Room_L"), $"player in Room_L (in {PlayerRoomId})")) yield break;

            Step("5. EXIT");
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }
    }

    /// <summary>
    /// Ch6 §2.2 sandbox main solution (<c>-level Sandbox_SnowInn_Ice_01 -autoplay</c>, Development builds): CONNECT the
    /// red door A_01 to the store room's B_01, push Box_A east onto the ice strip, let it slide through A_01 into B and on
    /// along B's ice onto Plate_B (which powers A_02 / E_01), then walk west through A_02 to the EXIT in E.
    /// </summary>
    public class SandboxSnowInnIceAutoplay : AutoplayRunner
    {
        public const string Id = "Sandbox_SnowInn_Ice_01";
        public override string LevelId => Id;

        /// <summary>World points of the sandbox (rooms: A at the origin, B at x 24, C at (24, 0, 14), E at x −16).</summary>
        public static readonly Vector3 BehindBox = new Vector3(-3.8f, 0f, 2.5f), BeyondA02 = new Vector3(-8f, 0f, 0f);
        /// <summary>Box_A's stop on Plate_B: B's ice ends at local x 1 → centre at x 1.5 (ice edge + half a box), world 25.5.</summary>
        public const float PlateStopX = 25.5f;

        public static MovableBody BoxA => GameObject.Find("Objects/Box_A")?.GetComponent<MovableBody>();

        protected override IEnumerator Run()
        {
            MovableBody box = BoxA;
            if (!Check(box != null, "Box_A in the scene")) yield break;

            Step("1. CONNECT A_01 -> B_01 (the red door at the end of the ice strip)");
            yield return ConnectFromAim("Socket_A_01", "Socket_B_01");
            if (Passed == false) yield break;

            Step("2. Behind Box_A, push it east onto the ice");
            yield return WalkTo(BehindBox, 0.12f, 8f);
            float end = Time.time + 5f;
            while (!box.IsSliding && Time.time < end)
            {
                float angle = TurnToward(Vector3.right);
                m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            if (!Check(box.IsSliding, "Box_A slides once it is on the ice")) yield break;

            Step("3. Box_A slides through A_01 into B and on to Plate_B");
            yield return Until(() => box.Room != null && box.Room.RoomId == "Room_B" && !box.IsSliding && box.IsGrounded, 8f);
            if (!Check(box.Room != null && box.Room.RoomId == "Room_B" && !box.IsSliding,
                    $"Box_A at rest in Room_B (room {box.Room?.RoomId}, sliding {box.IsSliding})")) yield break;
            if (!Check(Mathf.Abs(box.transform.position.x - PlateStopX) < 0.05f,
                    $"Box_A stopped one box length past the ice (x {box.transform.position.x:F3}, expected {PlateStopX})")) yield break;
            yield return Until(() => m_Graph.Graph.IsPowered("Socket_A_02"), 2f);
            if (!Check(m_Graph.Graph.IsPowered("Socket_A_02"), "Plate_B powers A_02")) yield break;

            Step("4. West through A_02 to the exit room E");
            yield return WalkThrough(BeyondA02, m_Traversal.TraversalCount + 1, 12f);
            if (!Check(InRoom("Room_E"), $"player in Room_E (in {PlayerRoomId})")) yield break;

            Step("5. EXIT");
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }
    }
}
