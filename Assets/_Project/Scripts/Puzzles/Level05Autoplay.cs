using System.Collections;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Levels_v0.2 §5.6 main solution for Level_05_Recursion (SYS-20/21/25):
    ///   1. E → P through E_02 to see the launch hall (P_02 is discovered on entering P), back through P_01.
    ///   2. E → T through E_01, stand on the sealed floor hatch, CONNECT T_02 → T_03 (the membrane opens underfoot).
    ///   3. Fall: T_03 → T_02 is a SYS-21 self-loop — seamless, no fade, CONNECT would survive; loop until the fall is
    ///      at terminal speed, then mid-fall CONNECT T_02 → P_02 (replace: T_03 seals).
    ///   4. The next T_02 crossing is a real traversal (floor hatch → sideways wall door, incompatible, §2.4 step 3):
    ///      emerge from P_02 at 8 m/s (SYS-25 cap), fly 10 m down onto Ledge_P_01, walk to the EXIT pad.
    /// World: E 8×4×8 at the origin (E_01 north z=4, E_02 east x=4); T 6×14×6 at z=12 (hatch axis (0,·,12),
    /// floor plane y=−0.125, ceiling plane y=14); P 18×16×6 at x=14 (P_01 south (9,0,−3), P_02 west sill 13,
    /// ledge top y=3 for world x ≥ 15.8, goal (19,3,0)).
    /// </summary>
    public class Level05Autoplay : AutoplayRunner
    {
        public const string Id = "Level_05_Recursion";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            if (!Check(!m_Graph.Graph.Socket("Socket_T_02").IsDiscovered
                       && !m_Graph.Graph.Socket("Socket_T_03").IsDiscovered
                       && !m_Graph.Graph.Socket("Socket_P_02").IsDiscovered,
                    "red doors start sealed and undiscovered")) yield break;

            Step("1. E -> P through E_02: the launch hall");
            yield return WalkThrough(new Vector3(9f, 0f, 0f), 1, 12f);
            if (!Check(InRoom("Room_P"), $"arrived in Room_P (in {PlayerRoomId})")) yield break;
            if (!Check(m_Graph.Graph.Socket("Socket_P_02").IsDiscovered, "P_02 discovered on entering P")) yield break;
            if (!Check(m_Graph.FrameOf("Socket_P_02").Class == DoorClass.HighWall,
                    "P_02 is a high wall door (sill 13 m)")) yield break;

            Step("2. P -> E through P_01");
            yield return WalkThrough(new Vector3(9f, 0f, -5f), 2, 12f);
            if (!Check(InRoom("Room_E"), $"arrived back in Room_E (in {PlayerRoomId})")) yield break;

            Step("3. E -> T through E_01: the shaft");
            yield return WalkThrough(new Vector3(0f, 0f, 8f), 3, 12f);
            if (!Check(InRoom("Room_T"), $"arrived in Room_T (in {PlayerRoomId})")) yield break;
            if (!Check(m_Graph.Graph.Socket("Socket_T_02").IsDiscovered
                       && m_Graph.Graph.Socket("Socket_T_03").IsDiscovered,
                    "both hatches discovered on entering T")) yield break;

            Step("4. T: stand on the sealed T_02 membrane");
            yield return WalkTo(new Vector3(0f, 0f, 12f), 0.15f, 8f);
            if (!Check(m_Motor.IsGrounded, "standing on the sealed hatch")) yield break;

            Step("5. T: CONNECT T_02 -> T_03 (self-loop; the membrane opens underfoot)");
            yield return ConnectFromAim("Socket_T_02", "Socket_T_03");
            if (Passed == false) yield break;
            yield return Until(() => m_Traversal.SeamlessCount >= 1 || m_Motor.FeetPosition.y < -0.4f, 4f);
            if (!Check(m_Motor.FeetPosition.y < -0.4f && !m_Motor.IsGrounded, "fell through the open hatch")) yield break;

            Step("6. T: recursive fall — seamless loop, no fade, no stasis");
            float fastest = 0f;
            float loopEnd = Time.time + 25f;
            while (m_Traversal.SeamlessCount < 10 && Time.time < loopEnd)
            {
                if (m_Traversal.IsTransitioning)
                {
                    Fail("self-loop traversal entered Transitioning (fade) — SYS-21 seamless link missing");
                    yield break;
                }
                if (m_Motor.InStasis)
                {
                    Fail("self-loop traversal put the body in Stasis — SYS-21 seamless link missing");
                    yield break;
                }
                fastest = Mathf.Max(fastest, -m_Motor.Velocity.y);
                yield return null;
            }
            if (!Check(m_Traversal.SeamlessCount >= 10, $"looped (seamless crossings: {m_Traversal.SeamlessCount})")) yield break;
            if (!Check(fastest >= 15f, $"fall reached launch speed (fastest {fastest:F1} m/s)")) yield break;
            if (!Check(!m_Traversal.IsTransitioning && m_Traversal.FadeAlpha <= 0f, "no fade during the loop")) yield break;

            Step("7. Falling: CONNECT T_02 -> P_02 before the next crossing (T_03 seals)");
            int crossings = m_Traversal.TraversalCount;
            yield return ReconnectInFall();
            if (Passed == false) yield break;

            Step("8. T_02 -> P_02: launched east at the 8 m/s cap");
            yield return Until(() => m_Traversal.TraversalCount > crossings, 5f);
            if (!Check(m_Traversal.TraversalCount > crossings, "crossed T_02 after the relink")) yield break;
            if (!Check(!m_Traversal.LastResult.Compatible && m_Traversal.LastResult.ExitCategory == DoorCategory.Wall,
                    "floor hatch -> sideways wall: incompatible wall exit")) yield break;
            if (!Check(!m_Traversal.LastTraversalSeamless, "the P_02 exit is a real (fading) traversal")) yield break;
            Vector3 exitVelocity = m_Traversal.LastResult.Velocity;
            if (!Check(Mathf.Abs(exitVelocity.magnitude - 8f) < 0.01f && Vector3.Dot(exitVelocity, Vector3.right) > 7.99f,
                    $"launched east at the SYS-25 cap (velocity {exitVelocity})")) yield break;

            Step("9. Land on Ledge_P_01");
            yield return Until(() => m_Motor.IsGrounded, 5f);
            Vector3 feet = m_Motor.FeetPosition;
            if (!Check(InRoom("Room_P"), $"still in Room_P (in {PlayerRoomId})")) yield break;
            if (!Check(feet.x > 15.8f && Mathf.Abs(feet.y - 3f) < 0.3f,
                    $"landed on the platform (feet {feet})")) yield break;

            Step("10. Walk to the EXIT pad");
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }

        /// <summary>
        /// Waits for the lower half of the shaft (hatch within reliable crosshair aim of a straight-down view), then
        /// runs the CONNECT steps in a few frames. Retries on the next pass whenever the aim or the mode is wrong;
        /// a SYS-21 jump never cancels CONNECT, so an attempt that spans a crossing is still safe.
        /// </summary>
        IEnumerator ReconnectInFall()
        {
            m_Camera.SetPitch(85f);
            bool linked = false;
            float end = Time.time + 25f;
            while (!linked && Time.time < end)
            {
                yield return null;
                if (m_Motor.IsGrounded || m_Motor.Velocity.y > -15f) continue;  // fast fall only
                if (m_Motor.FeetPosition.y > 10f) continue;                      // hatch out of aim range higher up
                if (m_Connect.Mode != ConnectMode.Idle) m_Connect.Exit();
                if (!m_Connect.Enter()) continue;
                yield return null;                                               // AimedSocket refreshes in Update
                if (m_Connect.AimedSocket != "Socket_T_02")
                {
                    m_Connect.Exit();
                    continue;
                }
                m_Connect.Confirm();                                             // lock the source -> SelectTarget
                yield return null;
                if (m_Connect.Mode != ConnectMode.SelectTarget) { m_Connect.Exit(); continue; }
                if (!m_Connect.SelectTarget("Socket_P_02")) { m_Connect.Exit(); continue; }
                m_Connect.Confirm();                                             // applies the link
                linked = m_Graph.Graph.PartnerOf("Socket_T_02") == "Socket_P_02";
            }
            m_Camera.SetPitch(0f);
            Check(linked, "relinked T_02 -> P_02 mid-fall");
        }
    }
}
