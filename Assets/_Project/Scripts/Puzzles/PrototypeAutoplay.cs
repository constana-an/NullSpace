using System;
using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Build verification for Prototype_01 (GDD 9.5): <c>-autoplay</c> on the command line plays the main solution
    /// (v1.1 §4.7) in the running player — look at C_01 through the window, A → B, CONNECT B_02 → C_01, ROTATE +90°,
    /// B → C, EXIT pad — then "play again" (Reset Puzzle) and checks the start state is back. Every step and the verdict
    /// go to Player.log; the app quits with exit code 0 (pass) or 1 (fail).
    ///
    /// It steers the same components a player does (motor move intent, camera look, the CONNECT / ROTATE controllers),
    /// with device input switched off. Not a cheat: nothing is teleported or edited behind the systems' backs.
    /// Since S6B the build run is orchestrated by <see cref="AutoplaySession"/> (01 → 03, then this level).
    /// </summary>
    public class PrototypeAutoplay : AutoplayRunner
    {
        public const string Argument = AutoplaySession.Argument;
        public const string PrototypeLevelId = "Prototype_01";

        public override string LevelId => PrototypeLevelId;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. A: walk to the window and look at C_01");
            yield return WalkTo(new Vector3(1.8f, 0f, -0.8f), 0.3f, 6f);
            yield return Aim(m_Graph.FrameOf("Socket_C_01").Center);
            yield return Until(() => m_Graph.Graph.Socket("Socket_C_01").IsDiscovered, 3f);
            if (!Check(m_Graph.Graph.Socket("Socket_C_01").IsDiscovered, "C_01 discovered through the window")) yield break;

            Step("2. A -> B through A_01");
            yield return WalkThrough(new Vector3(0f, 0f, 8f), 1, 10f);
            if (!Check(m_Graph.PlayerRoom != null && m_Graph.PlayerRoom.RoomId == "Room_B", "arrived in Room_B")) yield break;

            Step("3. B: CONNECT B_02 -> C_01");
            yield return WalkTo(new Vector3(0f, 0f, 20.5f), 0.3f, 8f);
            yield return Aim(m_Graph.FrameOf("Socket_B_02").Center);
            if (!Check(m_Connect.Enter(), "entered CONNECT")) yield break;
            yield return null;
            if (!Check(m_Connect.AimedSocket == "Socket_B_02", $"aiming at B_02 (got {m_Connect.AimedSocket})")) yield break;
            m_Connect.Confirm();
            if (!Check(m_Connect.SelectTarget("Socket_C_01"), "C_01 offered as a target")) yield break;
            m_Connect.Confirm();
            if (!Check(m_Graph.Graph.PartnerOf("Socket_B_02") == "Socket_C_01", "B_02 linked to C_01")) yield break;

            Step("4. B: ROTATE +90 (ceiling rolls north)");
            m_Camera.SetPitch(0f);
            if (!Check(m_Rotation.RotateNow(+1), $"rotation accepted ({m_Rotation.LastRejection})")) yield break;
            yield return Until(() => m_Rotation.Mode == RotateMode.Idle, 5f);
            yield return Wait(0.3f);
            if (!Check(m_Graph.FrameOf("Socket_B_02").Class == DoorClass.LowWall, "B_02 now at the foot of the north wall")) yield break;

            Step("5. B -> C through B_02");
            yield return WalkThrough(new Vector3(0f, 0f, 26f), 2, 10f);
            if (!Check(m_Graph.PlayerRoom != null && m_Graph.PlayerRoom.RoomId == "Room_C", "arrived in Room_C")) yield break;

            Step("6. C: walk onto the EXIT pad");
            GoalZone goal = m_Puzzle.Goals.Count > 0 ? m_Puzzle.Goals[0] : null;
            if (!Check(goal != null, "level has a goal")) yield break;
            yield return WalkTo(goal.transform.position, 0.3f, 8f, () => m_Puzzle.State != PuzzleState.Playing);
            yield return Until(() => m_Puzzle.IsComplete, 4f);
            if (!Check(m_Puzzle.IsComplete, "PROTOTYPE COMPLETE")) yield break;
            Debug.Log($"[Autoplay] Completed in {m_Puzzle.CompletionSeconds:F1}s, rotations={m_Puzzle.Rotations}, links={m_Puzzle.Connects}");

            Step("7. Play again (Reset Puzzle)");
            yield return Wait(1f);
            m_Puzzle.RequestReset();
            yield return Until(() => m_Puzzle.State == PuzzleState.Playing, 3f);
            RoomShell b = m_Graph.RoomOf("Socket_B_02");
            bool resetOk = m_Puzzle.State == PuzzleState.Playing && b.QuarterTurns == 0
                           && m_Graph.Graph.IsSealed("Socket_B_02") && m_Graph.Graph.PartnerOf("Socket_A_01") == "Socket_B_01"
                           && m_Graph.PlayerRoom != null && m_Graph.PlayerRoom.RoomId == "Room_A";
            if (!Check(resetOk, "start state restored (B at 0, B_02 sealed, A_01-B_01, player in A)")) yield break;
            Pass();
        }

    }
}
