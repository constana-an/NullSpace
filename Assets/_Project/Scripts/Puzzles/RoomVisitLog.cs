using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch4 §5.2: the rooms the player has stood in this level session (the scanner's floor plan draws only those and
    /// the rooms with a discovered door). Generated only in levels with zones (scene object <c>RoomVisitLog</c>).
    /// Kept across a zone reset (like discovery); cleared by a full reset / restart (which also resets discovery);
    /// written into the checkpoint (<see cref="WorldSnapshot.visited"/>) and restored on load.
    /// </summary>
    public class RoomVisitLog : MonoBehaviour
    {
        public const string ObjectName = "RoomVisitLog";

        readonly HashSet<string> m_Visited = new HashSet<string>(StringComparer.Ordinal);
        RoomGraphManager m_Graph;
        PuzzleDirector m_Puzzle;

        public IReadOnlyCollection<string> Visited => m_Visited;
        public bool IsVisited(string roomId) => roomId != null && m_Visited.Contains(roomId);

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (m_Puzzle != null) m_Puzzle.PuzzleReset += OnPuzzleReset;
            Note();
        }

        void OnDestroy()
        {
            if (m_Puzzle != null) m_Puzzle.PuzzleReset -= OnPuzzleReset;
        }

        void Update() => Note();

        void Note()
        {
            RoomShell room = m_Graph != null ? m_Graph.PlayerRoom : null;
            if (room != null) m_Visited.Add(room.RoomId);
        }

        // The graph's PlayerRoom is still the pre-reset room in this frame; the next Update notes the spawn room.
        void OnPuzzleReset() => m_Visited.Clear();

        /// <summary>Sorted list for the checkpoint file.</summary>
        public List<string> Export() => m_Visited.OrderBy(r => r, StringComparer.Ordinal).ToList();

        /// <summary>Checkpoint load: the saved set replaces the session's.</summary>
        public void Restore(IEnumerable<string> rooms)
        {
            m_Visited.Clear();
            if (rooms != null) foreach (string room in rooms) if (!string.IsNullOrEmpty(room)) m_Visited.Add(room);
        }
    }
}
