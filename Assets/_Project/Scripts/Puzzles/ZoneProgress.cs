using System;
using System.Collections.Generic;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch4 §5.1 / §8.1: which zones the level's light beams pass through right now. A zone is reached when a segment
    /// of any <see cref="LightBeamSystem.Traces"/> passes through one of its rooms: every room along the segment counts,
    /// not only the room at its origin (a segment runs on through floor grilles and small holes without splitting;
    /// sampled every <see cref="SampleStep"/> m with the beam world's own room test, <see cref="AddZonesAlong"/>). Recomputed whenever the beam system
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
                LevelLayout layout = m_Graph.Layout ?? LevelLayout.FromJson(m_Graph.LevelJson.text);
                // Zones no progress lamp shows are not tracked (light there is not "progress"): chapter 4's sixth floor
                // (zones R / S, impossible spaces) has suns of its own, which must not show up as reached zones in the
                // scanner's sun line (a spoiler) nor in the music's progress count. Without lamps every zone counts.
                var shown = new HashSet<string>(StringComparer.Ordinal);
                if (layout.progressLamps != null)
                    foreach (ProgressLampLayout lamp in layout.progressLamps)
                        if (lamp.zones != null) shown.UnionWith(lamp.zones);
                if (layout.HasZones)
                    foreach (ZoneLayout zone in layout.zones)
                        if (shown.Count == 0 || shown.Contains(zone.id)) m_Zones.Add(zone.id);
            }
            m_Beams = FindAnyObjectByType<LightBeamSystem>();
            if (m_Beams != null) m_Beams.Recomputed += Recompute;
            Recompute();
        }

        /// <summary>Same room test as <see cref="PhysicsBeamWorld.RoomAt"/> (shell box + half a wall).</summary>
        string RoomAt(Vector3 p)
        {
            foreach (RoomShell room in m_Graph.Rooms)
                if (room.Contains(p, room.WallThickness * 0.5f + 0.002f)) return room.RoomId;
            return null;
        }

        /// <summary>Spacing of the samples <see cref="AddZonesAlong"/> takes along a segment, in metres.</summary>
        public const float SampleStep = 0.25f;

        /// <summary>
        /// Adds to <paramref name="into"/> the zone of every room the segment passes through: its origin room
        /// (<see cref="BeamSegment.RoomId"/>) and the room at each sample, spaced at most <see cref="SampleStep"/> m
        /// from <see cref="BeamSegment.From"/> to <see cref="BeamSegment.To"/> (both ends included). Pure logic.
        /// </summary>
        public static void AddZonesAlong(BeamSegment segment, Func<Vector3, string> roomAt, Func<string, string> zoneOfRoom,
            ISet<string> into)
        {
            string zone = zoneOfRoom(segment.RoomId);
            if (zone != null) into.Add(zone);
            float length = Vector3.Distance(segment.From, segment.To);
            int steps = Mathf.Max(1, Mathf.CeilToInt(length / SampleStep));
            for (int i = 0; i <= steps; i++)
            {
                zone = zoneOfRoom(roomAt(Vector3.Lerp(segment.From, segment.To, i / (float)steps)));
                if (zone != null) into.Add(zone);
            }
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
                        AddZonesAlong(segment, RoomAt, m_Graph.ZoneOfRoom, m_Scratch);
            m_Scratch.IntersectWith(m_Zones);
            if (m_Scratch.SetEquals(m_Reached)) return;
            (m_Reached, m_Scratch) = (m_Scratch, m_Reached);
            ChangeCount++;
            Changed?.Invoke();
        }
    }
}
