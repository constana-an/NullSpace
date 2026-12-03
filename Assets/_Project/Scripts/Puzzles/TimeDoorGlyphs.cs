using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Playtest 2026-12-02 (ch5, 97 min): the tester went back into the hall seven times without knowing which door
    /// would bring day or night. Beside every door that leads into <c>timeSwitch.roomId</c>, on the far side (the room
    /// the player walks from), a mark cut into the stone says what the hall will be on arrival:
    /// <list type="bullet">
    /// <item>a night door: a crescent, carved until every required lock is latched, then moon white;</item>
    /// <item>a door that sets day: a ring (the sun), gilt;</item>
    /// <item>a door that keeps the time (<c>keepDoors</c>): no mark.</item>
    /// </list>
    /// Only in levels whose time switch requires latches (rule C). Doors are taken from the level's initial connections. Runtime only (added by <see cref="PuzzleDirector"/>):
    /// renderers without colliders, parented to the far room's shell so they turn and scale with it.
    /// </summary>
    [DefaultExecutionOrder(70)]
    public sealed class TimeDoorGlyphs : MonoBehaviour
    {
        public const string MoonPrefix = "TimeDoor_Moon_", SunPrefix = "TimeDoor_Sun_";
        public const float MoonRadius = 0.3f, SunRadius = 0.2f, SunWidth = 0.07f;
        public static readonly Color SunGlow = MonumentGlyphs.BrassLit * 0.7f;

        public struct Mark
        {
            public RoomShell Room;
            /// <summary>The far side's socket (in <see cref="Room"/>).</summary>
            public string SocketId;
            public bool Night;
            public Vector3 At, Normal, Up;
        }

        readonly List<(Mark mark, MeshRenderer renderer)> m_Marks = new List<(Mark, MeshRenderer)>();
        PowerLatch m_Latch;
        TimeSwitchLayout m_Switch;

        public IReadOnlyList<(Mark mark, MeshRenderer renderer)> Marks => m_Marks;
        public static string NameOf(Mark m) => (m.Night ? MoonPrefix : SunPrefix) + m.SocketId;

        public static TimeDoorGlyphs Attach(GameObject host, RoomGraphManager graph)
        {
            LevelLayout layout = graph != null ? graph.Layout : null;
            List<Mark> plan = Plan(layout, graph != null ? graph.Rooms : null);
            if (plan.Count == 0) return null;
            var glyphs = host.AddComponent<TimeDoorGlyphs>();
            glyphs.Build(plan, graph, layout.timeSwitch);
            return glyphs;
        }

        /// <summary>The marks (shell-local) from the level data and the generated rooms alone.</summary>
        public static List<Mark> Plan(LevelLayout layout, IEnumerable<RoomShell> rooms)
        {
            var marks = new List<Mark>();
            TimeSwitchLayout ts = layout != null ? layout.timeSwitch : null;
            // only with rule C (locks), like NightLockMarkers: the marks belong to the monument's measured stone
            if (ts == null || !ts.IsPresent || ts.RequiredLatches.Count == 0 || rooms == null || layout.connections == null) return marks;
            var shells = new List<RoomShell>();
            foreach (RoomShell r in rooms) if (r != null) shells.Add(r);
            RoomShell hall = shells.Find(r => r.RoomId == ts.roomId);
            if (hall == null) return marks;
            foreach (DoorOpening hallDoor in hall.Doors)
            {
                if (ts.IsKeepDoor(hallDoor.socketId)) continue;
                string farId = PartnerOf(layout, hallDoor.socketId);
                if (farId == null) continue;
                foreach (RoomShell far in shells)
                {
                    if (far == hall) continue;
                    foreach (DoorOpening d in far.Doors)
                        if (d.socketId == farId && d.socket != null && TryPlace(layout, far, d, out Mark m))
                        {
                            m.Night = ts.IsNightDoor(hallDoor.socketId);
                            marks.Add(m);
                        }
                }
            }
            return marks;
        }

        static string PartnerOf(LevelLayout layout, string socketId)
        {
            foreach (ConnectionLayout c in layout.connections)
            {
                if (c == null) continue;
                if (c.a == socketId) return c.b;
                if (c.b == socketId) return c.a;
            }
            return null;
        }

        static bool TryPlace(LevelLayout layout, RoomShell room, DoorOpening door, out Mark mark)
        {
            mark = default;
            Transform shell = room.transform;
            Vector3 sill = shell.InverseTransformPoint(door.socket.position);
            Vector3 outward = shell.InverseTransformDirection(door.socket.forward).normalized;
            Vector3 up = shell.InverseTransformDirection(door.socket.up).normalized;
            if (Mathf.Abs(outward.y) > 0.5f) return false; // hatches: no wall beside them
            RoomLayout roomLayout = layout.Room(room.RoomId);
            float wall = roomLayout != null ? roomLayout.wallThickness : 0.25f;
            Vector3 side = Vector3.Cross(up, outward).normalized;
            // towards the middle of the wall (away from the corner), like the night-lock ticks
            Vector3 wallMid = Vector3.ProjectOnPlane(Vector3.up * sill.y - sill, outward);
            if (Vector3.Dot(wallMid, side) < 0f) side = -side;
            float scale = Mathf.Max(1e-3f, room.ScaleFactor);
            float halfWidth = door.width / scale * 0.5f;
            Vector3 face = sill - outward * (wall * 0.5f);
            mark = new Mark
            {
                Room = room, SocketId = door.socketId, Up = up, Normal = -outward,
                At = face + side * (halfWidth + 0.75f) + up * 1.7f,
            };
            return true;
        }

        /// <summary>The marks' places in world space (scene generation measures the wall light there).</summary>
        public static List<MonumentGlyphs.Spot> Spots(LevelLayout layout, IEnumerable<RoomShell> rooms)
        {
            var spots = new List<MonumentGlyphs.Spot>();
            foreach (Mark m in Plan(layout, rooms))
            {
                Transform shell = m.Room.transform;
                spots.Add(new MonumentGlyphs.Spot
                {
                    Glyph = NameOf(m), RoomId = m.Room.RoomId, Position = shell.TransformPoint(m.At),
                    Normal = shell.TransformDirection(m.Normal).normalized
                });
            }
            return spots;
        }

        void Build(List<Mark> plan, RoomGraphManager graph, TimeSwitchLayout ts)
        {
            m_Latch = graph.Latch;
            m_Switch = ts;
            foreach (Mark m in plan)
            {
                Transform shell = m.Room.transform;
                Transform parent = shell.Find("Geometry") ?? shell;
                var root = new GameObject("TimeDoorGlyph_" + m.SocketId).transform;
                root.SetParent(parent, false);
                MeshRenderer r = m.Night
                    ? MonumentGlyphs.Crescent(root, NameOf(m), MoonRadius, m.At, m.Normal, m.Up, shell)
                    : MonumentGlyphs.Ring(root, NameOf(m), SunRadius, SunWidth, m.At, m.Normal, m.Up, shell, SunGlow);
                m_Marks.Add((m, r));
            }
            Refresh();
        }

        /// <summary>True when the night door would bring night now (every required lock latched).</summary>
        public bool NightOpen => m_Switch != null && m_Switch.NightAllowed(m_Latch != null ? m_Latch.IsLatched : (System.Func<string, bool>)null);

        void Update() => Refresh();

        void Refresh()
        {
            bool night = LevelTime.LevelCurrent == TimeOfDay.Night;
            bool open = NightOpen;
            foreach ((Mark m, MeshRenderer r) in m_Marks)
            {
                if (r == null) continue;
                MonumentGlyphs.SetGlow(r, m.Night ? (open ? 1f : 0f) : 1f);
                MonumentGlyphs.SetNight(r, night);
            }
        }
    }
}
