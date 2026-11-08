using System.Collections;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Shared helpers of the chapter-1 wing-B robot runs (Levels_C1B_v0.1 §3): gaze discovery from a standing
    /// position, searching the target opening for a line the real <see cref="SocketGazeDiscovery"/> accepts.
    /// </summary>
    public abstract class C1BAutoplay : AutoplayRunner
    {
        SocketGazeDiscovery m_Gaze;

        /// <summary>
        /// Walks to <paramref name="feet"/>, then looks for a point of <paramref name="socketId"/>'s opening that
        /// <see cref="SocketGazeDiscovery.FindGazedSocket"/> reports from the camera, aims at it and waits for the
        /// dwell to discover it. Fails the run if no such line exists from there.
        /// </summary>
        protected IEnumerator DiscoverFrom(Vector3 feet, string socketId)
        {
            if (m_Gaze == null) m_Gaze = FindAnyObjectByType<SocketGazeDiscovery>();
            yield return WalkTo(feet, 0.15f, 10f);
            yield return Wait(0.2f);
            for (int attempt = 0; attempt < 3 && !m_Graph.Graph.Socket(socketId).IsDiscovered; attempt++)
            {
                Vector3 eye = m_Camera.transform.position;
                Vector3? aim = BestGazePoint(eye, socketId);
                if (!Check(aim.HasValue, $"{socketId} has a gaze line from {feet} (eye {eye})")) yield break;
                yield return Aim(aim.Value);
                yield return Until(() => m_Graph.Graph.Socket(socketId).IsDiscovered, 1.5f);
            }
            m_Camera.SetPitch(0f);
            Check(m_Graph.Graph.Socket(socketId).IsDiscovered, $"{socketId} discovered by gaze");
        }

        /// <summary>
        /// The point of <paramref name="socketId"/>'s opening (9 × 9 grid) that the real gaze test accepts from
        /// <paramref name="eye"/> with the most accepted neighbours, i.e. the middle of the visible patch, so a
        /// slightly different eye after turning still sees it. Null if no point is visible.
        /// </summary>
        Vector3? BestGazePoint(Vector3 eye, string socketId)
        {
            DoorFrame frame = m_Graph.FrameOf(socketId);
            const int n = 9;
            var ok = new bool[n, n];
            var points = new Vector3[n, n];
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                float u = (i / (n - 1f) - 0.5f) * frame.Width * 0.9f;
                float v = (j / (n - 1f) - 0.5f) * frame.Height * 0.9f;
                points[i, j] = frame.Center + frame.Right * u + frame.Up * v;
                ok[i, j] = m_Gaze.FindGazedSocket(eye, (points[i, j] - eye).normalized) == socketId;
            }
            int best = -1;
            Vector3? result = null;
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (!ok[i, j]) continue;
                int score = 0;
                for (int di = -1; di <= 1; di++)
                for (int dj = -1; dj <= 1; dj++)
                {
                    int a = i + di, b = j + dj;
                    if (a >= 0 && a < n && b >= 0 && b < n && ok[a, b]) score++;
                }
                if (score > best) { best = score; result = points[i, j]; }
            }
            return result;
        }

        protected bool CheckClass(string socketId, DoorClass expected) =>
            Check(m_Graph.FrameOf(socketId).Class == expected,
                $"{socketId} is {expected} (got {m_Graph.FrameOf(socketId).Class})");
    }

    /// <summary>
    /// Levels_C1B_v0.1 §1.6 (BURN THE BRIDGE): H spots D_01, CONNECT H_01 → D_01, go; D spots B_01 / B_02, CONNECT
    /// D_01 → B_01 (the high door, keeps the lit bridge B_02 ↔ K_01), go and drop into B; walk the bridge B_02 → K_01
    /// unchanged; K spots X_01, CONNECT K_01 → X_01, go; EXIT pad. 7 actions, 3 connects.
    /// H 8×4×8 at the origin, D 6×4×6 at (8,0,0), B 8×4×8 at (8,0,12), K 6×4×6 at (−4,0,12), X 8×4×8 at (−4,0,24).
    /// </summary>
    public class LevelC1B1Autoplay : C1BAutoplay
    {
        public const string Id = "Level_C1_B1_BurnTheBridge";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            if (!Check(m_Graph.Graph.PartnerOf("Socket_B_02") == "Socket_K_01", "bridge B_02 <-> K_01 linked at the start")) yield break;
            if (!Check(!m_Graph.Graph.Socket("Socket_K_01").IsDiscovered, "K_01 unknown at the start")) yield break;
            if (!CheckClass("Socket_A_01", DoorClass.HighWall)) yield break;
            if (!CheckClass("Socket_B_01", DoorClass.HighWall)) yield break;
            if (!CheckClass("Socket_B_02", DoorClass.LowWall)) yield break;

            Step("1. H: look east through two panes at D_01");
            yield return DiscoverFrom(new Vector3(-1f, 0f, 0f), "Socket_D_01");
            if (Passed == false) yield break;

            Step("2. H: CONNECT H_01 -> D_01, go");
            yield return WalkTo(new Vector3(0f, 0f, 2f), 0.3f, 8f);
            yield return ConnectFromAim("Socket_H_01", "Socket_D_01");
            if (Passed == false) yield break;
            yield return WalkThrough(new Vector3(0f, 0f, 7f), 1, 12f);
            if (!Check(InRoom("Room_D"), $"arrived in Room_D (in {PlayerRoomId})")) yield break;

            Step("3. D: look north through two panes at B_01 (high) and B_02 (lit)");
            yield return DiscoverFrom(new Vector3(7f, 0f, -1f), "Socket_B_01");
            if (Passed == false) yield break;

            Step("4. D: CONNECT D_01 -> B_01 (high door; the bridge stays), go and drop into B");
            yield return WalkTo(new Vector3(8.5f, 0f, 0f), 0.3f, 8f);
            yield return ConnectFromAim("Socket_D_01", "Socket_B_01");
            if (Passed == false) yield break;
            if (!Check(m_Graph.Graph.PartnerOf("Socket_B_02") == "Socket_K_01", "bridge still linked")) yield break;
            yield return WalkTo(new Vector3(9.5f, 0f, 0f), 0.2f, 8f);
            yield return WalkThrough(new Vector3(14f, 0f, 0f), 2, 12f);
            if (!Check(InRoom("Room_B"), $"arrived in Room_B (in {PlayerRoomId})")) yield break;
            yield return Until(() => m_Motor.IsGrounded, 3f);

            Step("5. B: walk the lit bridge B_02 -> K_01 unchanged");
            yield return WalkTo(new Vector3(10f, 0f, 13.5f), 0.2f, 8f);
            yield return WalkThrough(new Vector3(10f, 0f, 19f), 3, 12f);
            if (!Check(InRoom("Room_K"), $"arrived in Room_K (in {PlayerRoomId})")) yield break;

            Step("6. K: look north through two panes at X_01");
            yield return DiscoverFrom(new Vector3(-4f, 0f, 11f), "Socket_X_01");
            if (Passed == false) yield break;

            Step("7. K: CONNECT K_01 -> X_01 (the bridge is spent), go");
            yield return WalkTo(new Vector3(-4f, 0f, 12f), 0.3f, 8f);
            yield return ConnectFromAim("Socket_K_01", "Socket_X_01");
            if (Passed == false) yield break;
            if (!Check(m_Graph.Graph.IsSealed("Socket_B_02"), "B_02 sealed by the replacement")) yield break;
            yield return WalkTo(new Vector3(-5.5f, 0f, 12f), 0.2f, 8f);
            yield return WalkThrough(new Vector3(-10f, 0f, 12f), 4, 12f);
            if (!Check(InRoom("Room_X"), $"arrived in Room_X (in {PlayerRoomId})")) yield break;

            Step("8. X: walk to the EXIT pad");
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }
    }

    /// <summary>
    /// Levels_C1B_v0.1 §2.6 (THE RELAY): S spots W_01 through the atrium window, CONNECT S_01 → W_01, go; W spots
    /// N_01, CONNECT W_01 → N_01, go and drop into N; walk the lit baton N_02 → K_01 unchanged (drop into K); K spots
    /// X_01; take the Navy chute K_02 → E_02 (drop into E); CONNECT E_01 → X_01, go; EXIT pad. 8 actions, 3 connects.
    /// S 8×4×6 at the origin, W (−9,0,9), N (0,0,18), K (9,0,18), E (9,0,9) all 6×4×6, X 8×4×8 at (20,0,18).
    /// </summary>
    public class LevelC1B2Autoplay : C1BAutoplay
    {
        public const string Id = "Level_C1_B2_TheRelay";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            if (!Check(m_Graph.Graph.PartnerOf("Socket_N_02") == "Socket_K_01", "baton N_02 <-> K_01 linked at the start")) yield break;
            if (!Check(m_Graph.Graph.PartnerOf("Socket_K_02") == "Socket_E_02", "Navy chute K_02 <-> E_02 linked at the start")) yield break;
            if (!CheckClass("Socket_N_01", DoorClass.HighWall)) yield break;
            if (!CheckClass("Socket_K_01", DoorClass.HighWall)) yield break;
            if (!CheckClass("Socket_E_02", DoorClass.HighWall)) yield break;

            Step("1. S: look through the atrium window at W_01's outer face");
            yield return DiscoverFrom(new Vector3(1.5f, 0f, -2f), "Socket_W_01");
            if (Passed == false) yield break;

            Step("2. S: CONNECT S_01 -> W_01, go");
            yield return WalkTo(new Vector3(0f, 0f, -1f), 0.3f, 8f);
            yield return ConnectFromAim("Socket_S_01", "Socket_W_01");
            if (Passed == false) yield break;
            yield return WalkThrough(new Vector3(0f, 0f, -6f), 1, 12f);
            if (!Check(InRoom("Room_W"), $"arrived in Room_W (in {PlayerRoomId})")) yield break;

            Step("3. W: look north through the window at N_01 (high, on N's west wall)");
            yield return DiscoverFrom(new Vector3(-11.4f, 0f, 9f), "Socket_N_01");
            if (Passed == false) yield break;

            Step("4. W: CONNECT W_01 -> N_01, go and drop into N");
            yield return WalkTo(new Vector3(-9f, 0f, 9f), 0.3f, 8f);
            yield return ConnectFromAim("Socket_W_01", "Socket_N_01");
            if (Passed == false) yield break;
            yield return WalkTo(new Vector3(-7.5f, 0f, 9f), 0.2f, 8f);
            yield return WalkThrough(new Vector3(-3f, 0f, 9f), 2, 12f);
            if (!Check(InRoom("Room_N"), $"arrived in Room_N (in {PlayerRoomId})")) yield break;
            yield return Until(() => m_Motor.IsGrounded, 3f);

            Step("5. N: walk the lit baton N_02 -> K_01 unchanged, drop into K");
            if (!Check(m_Graph.Graph.PartnerOf("Socket_N_02") == "Socket_K_01", "baton still linked")) yield break;
            yield return WalkTo(new Vector3(0f, 0f, 19.5f), 0.2f, 8f);
            yield return WalkThrough(new Vector3(0f, 0f, 24f), 3, 12f);
            if (!Check(InRoom("Room_K"), $"arrived in Room_K (in {PlayerRoomId})")) yield break;
            yield return Until(() => m_Motor.IsGrounded, 3f);

            Step("6. K: look east through two panes at X_01");
            yield return DiscoverFrom(new Vector3(8f, 0f, 18f), "Socket_X_01");
            if (Passed == false) yield break;

            Step("7. K: take the Navy chute K_02 -> E_02, drop into E");
            yield return WalkTo(new Vector3(10.5f, 0f, 19.5f), 0.2f, 8f);
            yield return WalkThrough(new Vector3(10.5f, 0f, 24f), 4, 12f);
            if (!Check(InRoom("Room_E"), $"arrived in Room_E (in {PlayerRoomId})")) yield break;
            yield return Until(() => m_Motor.IsGrounded, 3f);

            Step("8. E: CONNECT E_01 -> X_01, go");
            yield return WalkTo(new Vector3(9f, 0f, 9f), 0.3f, 8f);
            yield return ConnectFromAim("Socket_E_01", "Socket_X_01");
            if (Passed == false) yield break;
            yield return WalkTo(new Vector3(7.5f, 0f, 9f), 0.2f, 8f);
            yield return WalkThrough(new Vector3(3f, 0f, 9f), 5, 12f);
            if (!Check(InRoom("Room_X"), $"arrived in Room_X (in {PlayerRoomId})")) yield break;

            Step("9. X: walk to the EXIT pad");
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }
    }
}
