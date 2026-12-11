using System;
using System.Collections.Generic;
using System.Globalization;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 phase 2 §1 (<c>Ch6_Phase2_Systems_Contract.md</c>): the current act of a level with <c>acts</c>. Added at runtime
    /// by <see cref="PuzzleDirector"/> (no scene data; levels without acts never have one), like the chapter 5 night.
    /// <list type="bullet">
    /// <item>The only switch: arriving through the next act's <c>startVia</c> (<see cref="DoorTraversalController.Arriving"/>,
    /// seamless and veiled alike) while the previous act is current. It asks <see cref="PuzzleDirector.RequestActSwitch"/>,
    /// which applies the act start on its black frame and calls <see cref="EnterAct"/>.</item>
    /// <item>The exit hint (§3.3): once per act, near the open exit door while the act has a discovered side quest whose
    /// egg is not found. The last act has no exit door: the level's goal takes its place (Act3_Dawn §5.2 — the walk-down
    /// outro starts at the goal, Ch6 phase 2 §4), and the log's <c>exit=</c> field reads <c>goal</c>.</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(66)]
    public sealed class ActDirector : MonoBehaviour
    {
        /// <summary>§1.3: black fade into an act (each way); reduced motion uses <see cref="ReducedFadeSeconds"/>.</summary>
        public const float FadeSeconds = 0.8f;
        public const float ReducedFadeSeconds = 0.25f;
        /// <summary>§1.3: how long the act card stays up.</summary>
        public const float CardSeconds = 2.5f;
        /// <summary>§3.3: the exit hint fires within this distance (m) of the exit door's opening (the goal's centre in the last act).</summary>
        public const float ExitHintDistance = 4f;
        /// <summary>Review v2 §2-7: the hint waits until the feet are on the exit's own level (no more than this many metres
        /// below a wall door's sill, or the goal's floor): on the gallery in front of the pond's exit, not on the float
        /// below it, from where the player was through the door 1.5 s later.</summary>
        public const float ExitHintBelowSill = 0.35f;

        /// <summary>The director of the loaded level; null in levels without acts.</summary>
        public static ActDirector Active { get; private set; }
        /// <summary>The act changed: (act id, act name key, switched = true through a door, false on a load / restart).</summary>
        public static event Action<string, string, bool> Changed;
        /// <summary>§3.3: the exit hint (once per act).</summary>
        public static event Action ExitHint;

        /// <summary>The act id of the loaded level ("" without acts) — for art and music.</summary>
        public static string CurrentActId => Active != null ? Active.CurrentId : "";

        public LevelLayout Layout { get; private set; }
        public int Current { get; private set; }
        public string CurrentId => Layout != null && Layout.HasActs ? Layout.acts[Current].id : "";
        public ActLayout CurrentAct => Layout != null && Layout.HasActs ? Layout.acts[Current] : null;
        public int Count => Layout != null && Layout.HasActs ? Layout.acts.Count : 0;
        /// <summary>Door switches so far (tests).</summary>
        public int SwitchCount { get; private set; }
        /// <summary>Exit hints raised so far (tests).</summary>
        public int ExitHintCount { get; private set; }

        PuzzleDirector m_Puzzle;
        RoomGraphManager m_Graph;
        PlayerMotor m_Player;
        DoorTraversalController m_Traversal;
        SideQuestDirector m_Side;
        readonly HashSet<int> m_Hinted = new HashSet<int>();
        int m_Requested = -1;

        public void Init(PuzzleDirector puzzle, RoomGraphManager graph, PlayerMotor player, DoorTraversalController traversal,
            LevelLayout layout)
        {
            m_Puzzle = puzzle;
            m_Graph = graph;
            m_Player = player;
            m_Traversal = traversal;
            Layout = layout;
            Current = 0;
            Active = this;
            if (m_Traversal != null) m_Traversal.Arriving += OnArriving;
        }

        void OnDestroy()
        {
            if (m_Traversal != null) m_Traversal.Arriving -= OnArriving;
            if (Active == this) Active = null;
        }

        /// <summary>The act whose <c>startVia</c> is <paramref name="socketId"/>, or -1.</summary>
        public int ActStartedVia(string socketId)
        {
            if (Layout == null || socketId == null) return -1;
            for (int i = 1; i < Layout.acts.Count; i++)
                if (Layout.acts[i].startVia == socketId) return i;
            return -1;
        }

        void OnArriving(string roomId, string socketId)
        {
            int next = ActStartedVia(socketId);
            if (next != Current + 1 || m_Requested == next) return; // only forward, one act at a time
            m_Requested = next;
            Debug.Log($"[Acts] arriving via {socketId}: switch {CurrentId} → {Layout.acts[next].id} queued");
            m_Puzzle.RequestActSwitch(next, socketId);
        }

        /// <summary>
        /// Called by <see cref="PuzzleDirector"/> once act <paramref name="index"/>'s start state is applied (switch, load,
        /// restart). <paramref name="via"/> = the socket of a door switch, null otherwise.
        /// </summary>
        internal void EnterAct(int index, string via, float puzzleSeconds)
        {
            string from = CurrentId;
            Current = Mathf.Clamp(index, 0, Mathf.Max(0, Count - 1));
            m_Requested = -1;
            if (via != null)
            {
                SwitchCount++;
                PlaytestLog.Emit($"{PlaytestLog.Prefix} act level={Layout.levelId} from={from} to={CurrentId} via={via} " +
                                 $"time={puzzleSeconds.ToString("F2", CultureInfo.InvariantCulture)}");
            }
            Changed?.Invoke(CurrentId, CurrentAct?.nameKey, via != null);
        }

        /// <summary>The socket the player walks through to leave the current act (the next act's startVia's partner), or null.</summary>
        public string ExitDoor
        {
            get
            {
                if (Layout == null || Current + 1 >= Count) return null;
                string via = Layout.acts[Current + 1].startVia;
                return m_Graph != null ? m_Graph.Graph.PartnerOf(via) : null;
            }
        }

        /// <summary>
        /// What the player leaves the current act through, for the exit hint: the exit door's opening, or in the last
        /// act (no exit door) the level's goal. The log label is the socket id, or "goal" in the last act.
        /// </summary>
        bool TryGetExit(out RoomShell room, out Vector3 centre, out Vector3 sill, out string label)
        {
            room = null;
            centre = default;
            sill = default;
            label = null;
            if (m_Graph == null) return false;
            if (Current + 1 < Count)
            {
                string exit = ExitDoor;
                if (exit == null || !m_Graph.IsTraversable(exit)) return false;
                room = m_Graph.RoomOf(exit);
                if (room == null) return false;
                DoorFrame frame = m_Graph.FrameOf(exit);
                centre = frame.Center;
                sill = frame.Center - frame.Up * (frame.Height * 0.5f);
                label = exit;
                return true;
            }
            if (!Layout.HasGoal) return false;
            foreach (RoomShell shell in m_Graph.Rooms)
                if (shell.RoomId == Layout.goal.roomId) { room = shell; break; }
            if (room == null) return false;
            centre = room.transform.TransformPoint(Layout.goal.center);
            sill = centre; // the goal's centre is on its floor
            label = "goal";
            return true;
        }

        /// <summary>The feet are on the exit's level: not more than <see cref="ExitHintBelowSill"/> under a wall door's
        /// sill (or the goal's floor). A hatch exit has no "level" to stand on (its sill is beside it): always true.</summary>
        bool OnExitLevel(Vector3 centre, Vector3 sill)
        {
            Vector3 up = m_Player.transform.up;
            Vector3 toSill = sill - centre;
            if (toSill.sqrMagnitude > 1e-6f && Mathf.Abs(Vector3.Dot(toSill.normalized, up)) < 0.7f) return true;
            return Vector3.Dot(m_Player.FeetPosition - sill, up) >= -ExitHintBelowSill;
        }

        void Update()
        {
            if (Layout == null || m_Player == null || m_Hinted.Contains(Current)) return;
            if (m_Puzzle.State != PuzzleState.Playing || m_Puzzle.ResetPending) return;
            if (m_Side == null) m_Side = SideQuestDirector.Active;
            if (m_Side == null || !m_Side.HasUnfinishedDiscovered(CurrentId)) return;
            if (!TryGetExit(out RoomShell room, out Vector3 centre, out Vector3 sill, out string exit)) return;
            if (m_Graph.PlayerRoom != room) return;
            if ((m_Player.transform.position - centre).sqrMagnitude > ExitHintDistance * ExitHintDistance) return;
            if (!OnExitLevel(centre, sill)) return;
            m_Hinted.Add(Current);
            ExitHintCount++;
            PlaytestLog.Emit($"{PlaytestLog.Prefix} side_hint level={Layout.levelId} act={CurrentId} exit={exit}");
            ExitHint?.Invoke();
        }
    }
}
