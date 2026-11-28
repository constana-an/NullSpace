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
}
