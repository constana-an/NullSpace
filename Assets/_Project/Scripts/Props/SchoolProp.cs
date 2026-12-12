using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Props
{
    /// <summary>
    /// A chapter 4 interactive prop (chalk, specimen cabinet, corridor window, tape recorder, wash-room tap): flavour
    /// only, never part of a puzzle. Built by the generator (Editor/SchoolProps.cs) with a small collider that sits
    /// on furniture or a wall, so it never blocks a path. Ordinary props reset with their own zone. Chapter progress resets only
    /// when the whole chapter restarts.
    /// </summary>
    public abstract class SchoolProp : MonoBehaviour, IInteractable
    {
        static readonly List<SchoolProp> s_All = new List<SchoolProp>();
        public static IReadOnlyList<SchoolProp> All => s_All;

        [SerializeField] protected string roomId;

        PuzzleDirector m_Puzzle;

        public string RoomId { get => roomId; set => roomId = value; }

        public abstract string Verb { get; }
        public virtual bool CanInteract => isActiveAndEnabled;
        public abstract void Interact();

        /// <summary>Back to the generated state (sounds stop, doors close, strokes cleared).</summary>
        public abstract void ResetProp();

        /// <summary>Number of resets this prop has seen (tests).</summary>
        public int ResetCount { get; private set; }

        protected virtual void OnEnable() => s_All.Add(this);
        protected virtual void OnDisable() => s_All.Remove(this);

        protected virtual void Start()
        {
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (m_Puzzle == null) return;
            m_Puzzle.PuzzleReset += OnReset;
            m_Puzzle.ZoneReset += OnZoneReset;
        }

        protected virtual void OnDestroy()
        {
            if (m_Puzzle == null) return;
            m_Puzzle.PuzzleReset -= OnReset;
            m_Puzzle.ZoneReset -= OnZoneReset;
        }

        protected virtual bool ResetWithZone => true;

        void OnZoneReset(string zone)
        {
            if (ResetWithZone && zone != null && m_Puzzle.Graph != null && m_Puzzle.Graph.ZoneOfRoom(roomId) == zone)
                OnReset();
        }

        void OnReset()
        {
            ResetCount++;
            ResetProp();
        }

        public static T Find<T>(string room) where T : SchoolProp
        {
            foreach (SchoolProp p in s_All)
                if (p is T t && (room == null || p.roomId == room)) return t;
            return null;
        }
    }
}
