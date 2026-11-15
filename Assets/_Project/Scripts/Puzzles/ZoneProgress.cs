using System;
using System.Collections.Generic;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch4 §5.1 / §8.1: which zones the level's light beams pass through right now. A zone is reached when a segment
    /// of any <see cref="LightBeamSystem.Traces"/> lies in one of its rooms. Recomputed whenever the beam system
    /// recomputes (rotation, every physics step, reset, checkpoint load); <see cref="Changed"/> fires only when the set
    /// differs. Generated only in levels with zones (scene object <c>ZoneProgress</c>); without light beams nothing is
    /// ever reached.
    /// </summary>
    [DefaultExecutionOrder(46)] // after LightBeamSystem (45) traced the level-start beams
    public class ZoneProgress : MonoBehaviour
    {
        public const string ObjectName = "ZoneProgress";

        RoomGraphManager m_Graph;
        LightBeamSystem m_Beams;
        readonly List<string> m_Zones = new List<string>();
        HashSet<string> m_Reached = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> m_Scratch = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The level has light beams (a sun line in the scanner makes sense).</summary>
        public bool HasBeams => m_Beams != null;
        /// <summary>Zone ids in JSON order.</summary>
        public IReadOnlyList<string> Zones => m_Zones;
        /// <summary>Times <see cref="Changed"/> fired (tests).</summary>
        public int ChangeCount { get; private set; }

        public event Action Changed;

        public bool LightReached(string zoneId) => zoneId != null && m_Reached.Contains(zoneId);

        /// <summary>Reached zones in JSON order.</summary>
        public List<string> ReachedZones()
        {
            var list = new List<string>();
            foreach (string zone in m_Zones) if (m_Reached.Contains(zone)) list.Add(zone);
            return list;
        }

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            if (m_Graph != null && m_Graph.LevelJson != null)
            {
                LevelLayout layout = LevelLayout.FromJson(m_Graph.LevelJson.text);
                if (layout.HasZones) foreach (ZoneLayout zone in layout.zones) m_Zones.Add(zone.id);
            }
            m_Beams = FindAnyObjectByType<LightBeamSystem>();
            if (m_Beams != null) m_Beams.Recomputed += Recompute;
            Recompute();
        }

        void OnDestroy()
        {
            if (m_Beams != null) m_Beams.Recomputed -= Recompute;
        }

        void Recompute()
        {
            if (m_Graph == null) return;
            m_Scratch.Clear();
            if (m_Beams != null)
                foreach (BeamTrace trace in m_Beams.Traces)
                    foreach (BeamSegment segment in trace.Segments)
                    {
                        string zone = m_Graph.ZoneOfRoom(segment.RoomId);
                        if (zone != null) m_Scratch.Add(zone);
                    }
            if (m_Scratch.SetEquals(m_Reached)) return;
            (m_Reached, m_Scratch) = (m_Scratch, m_Reached);
            ChangeCount++;
            Changed?.Invoke();
        }
    }
}
