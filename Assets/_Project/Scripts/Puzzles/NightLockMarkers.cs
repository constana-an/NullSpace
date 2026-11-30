using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 night rule C made readable at the night door (user 2026-11-29). Night falls only when the player comes back
    /// into <c>timeSwitch.roomId</c> through a night door once every <c>timeSwitch.requires.latched</c> source is latched;
    /// players who solve the crypt first used to light the last lock elsewhere and walk on to the north wing, never
    /// learning that the crypt door was the way into the night. So, beside the (first) night door, on the hall side:
    /// <list type="bullet">
    /// <item>one short tick per required lock, ordered across the wall the way their wings lie (a tick's sideways place
    /// follows its wing's room); carved while the lock is unlit, sun-gold once it is latched;</item>
    /// <item>a crescent above the door's nameplate: carved until all locks are latched, then moon white;</item>
    /// <item><see cref="Approached"/> when the player comes near the door by day (HUD: which wings are still unlit, or
    /// "return through the crypt door"), and <see cref="AllLit"/> the moment the last lock latches by day, wherever the player is
    /// (HUD: the same "return through the crypt door").</item>
    /// </list>
    /// Runtime only (added by <see cref="PuzzleDirector"/> in levels with a time switch that requires latches):
    /// renderers without colliders, nothing in the scene data, the level JSON or a compiled room.
    /// </summary>
    [DefaultExecutionOrder(70)] // after NightDirector (65): reads the latches the frame they change
    public sealed class NightLockMarkers : MonoBehaviour
    {
        /// <summary>Player feet within this distance of the door's sill (by day) raise <see cref="Approached"/>.</summary>
        public const float NearDistance = 4.5f;
        /// <summary>…and must go this far away before it can be raised again.</summary>
        public const float RearmDistance = 7f;

        /// <summary>The player came near the night door by day: the lock ids still unlatched (empty = all lit).</summary>
        public static event Action<IReadOnlyList<string>> Approached;
        /// <summary>The last required lock latched by day (not on a load or restore).</summary>
        public static event Action AllLit;

        public static NightLockMarkers Active { get; private set; }

        /// <summary>Required lock ids, in tick order.</summary>
        public IReadOnlyList<string> Locks => m_Locks;
        /// <summary>Zone of each lock's room ("" when unknown), same order as <see cref="Locks"/>.</summary>
        public IReadOnlyList<string> LockZones => m_Zones;
        public IReadOnlyList<MeshRenderer> Ticks => m_Ticks;
        public MeshRenderer Moon => m_Moon;
        /// <summary>Zone of a required lock's room ("" when unknown).</summary>
        public string ZoneOfLock(string lockId)
        {
            int i = m_Locks.IndexOf(lockId);
            return i >= 0 ? m_Zones[i] : "";
        }
        public bool IsLatched(string lockId) => m_Latch != null && m_Latch.IsLatched(lockId);
        public bool AllLatched { get; private set; }
        /// <summary>The ids still unlatched, in tick order.</summary>
        public List<string> Missing()
        {
            var missing = new List<string>();
            foreach (string id in m_Locks) if (!IsLatched(id)) missing.Add(id);
            return missing;
        }
        /// <summary>Times <see cref="Approached"/> / <see cref="AllLit"/> were raised (tests).</summary>
        public int ApproachCount { get; private set; }
        public int AllLitCount { get; private set; }
        /// <summary>The door the marks sit by.</summary>
        public string DoorSocketId { get; private set; }
        /// <summary>World position of the door's sill centre.</summary>
        public Vector3 DoorSill => m_Door != null ? m_Door.position : Vector3.zero;

        readonly List<string> m_Locks = new List<string>();
        readonly List<string> m_Zones = new List<string>();
        readonly List<MeshRenderer> m_Ticks = new List<MeshRenderer>();
        MeshRenderer m_Moon;
        PowerLatch m_Latch;
        Material m_BrassDark, m_BrassLit;
        PlayerMotor m_Player;
        PuzzleDirector m_Puzzle;
        Transform m_Door;
        bool m_Initialised, m_Near;
        int m_LastLatched = -1;

        /// <summary>
        /// Adds the marks for <paramref name="layout"/>'s time switch; null (nothing added) when the level has no time
        /// switch with required latches, or its room / door is missing.
        /// </summary>
        public static NightLockMarkers Attach(GameObject host, PuzzleDirector puzzle, RoomGraphManager graph, PlayerMotor player)
        {
            LevelLayout layout = graph != null ? graph.Layout : null;
            TimeSwitchLayout ts = layout != null ? layout.timeSwitch : null;
            if (ts == null || !ts.IsPresent || ts.RequiredLatches.Count == 0 || ts.nightDoors == null || ts.nightDoors.Count == 0)
                return null;
            RoomShell room = null;
            foreach (RoomShell r in graph.Rooms) if (r != null && r.RoomId == ts.roomId) room = r;
            if (room == null) return null;
            DoorOpening door = default;
            bool found = false;
            foreach (DoorOpening d in room.Doors)
                if (d.socketId == ts.nightDoors[0] && d.socket != null) { door = d; found = true; }
            if (!found) return null;
            var markers = host.AddComponent<NightLockMarkers>();
            markers.Build(layout, ts, room, door, graph, puzzle, player);
            return markers;
        }

        void Build(LevelLayout layout, TimeSwitchLayout ts, RoomShell room, DoorOpening door, RoomGraphManager graph,
            PuzzleDirector puzzle, PlayerMotor player)
        {
            m_Latch = graph.Latch;
            m_Player = player;
            m_Puzzle = puzzle;
            m_Door = door.socket;
            DoorSocketId = door.socketId;
            Active = this;

            RoomLayout roomLayout = layout.Room(room.RoomId);
            float wall = roomLayout != null ? roomLayout.wallThickness : 0.25f;
            Transform shell = room.transform;
            Transform parent = shell.Find("Geometry") ?? shell;
            var root = new GameObject("NightLockMarkers").transform;
            root.SetParent(parent, false);

            // Socket frame in the shell's space: forward points out of the room, up from sill to lintel.
            Vector3 sill = shell.InverseTransformPoint(door.socket.position);
            Vector3 outward = shell.InverseTransformDirection(door.socket.forward).normalized;
            Vector3 up = shell.InverseTransformDirection(door.socket.up).normalized;
            Vector3 side = Vector3.Cross(up, outward).normalized;
            // The ticks go on the side towards the middle of the wall (more free wall, away from the corner).
            Vector3 wallMid = Vector3.ProjectOnPlane(Vector3.up * sill.y - sill, outward);
            if (Vector3.Dot(wallMid, side) < 0f) side = -side;
            Vector3 face = sill - outward * (wall * 0.5f + MonumentGlyphs.Lift);
            float halfWidth = door.width / Mathf.Max(1e-3f, room.ScaleFactor) * 0.5f;
            float height = door.height / Mathf.Max(1e-3f, room.ScaleFactor);

            // Locks ordered by where their wing lies along the tick direction (nearest the door first).
            var order = new List<(string id, string zone, float along)>();
            foreach (string id in ts.RequiredLatches)
            {
                RoomLayout lockRoom = RoomOfSource(layout, id);
                string zone = lockRoom != null ? ZoneOf(layout, lockRoom.roomId) : "";
                float along = lockRoom != null ? Vector3.Dot(shell.InverseTransformPoint(lockRoom.position) - sill, side) : 0f;
                order.Add((id, zone, along));
            }
            order.Sort((a, b) => a.along.CompareTo(b.along));
            // Inlaid brass strips in dark grooves (user 2026-11-29: not painted tape): dark bronze metal until their lock
            // latches, then the chapter's gilt, unlit.
            Vector3 faceFlush = face - (-outward) * MonumentGlyphs.Lift; // the wall face itself
            m_BrassDark = MonumentGlyphs.Metal("MAT_NightLock_BrassDark", MonumentGlyphs.BrassDark);
            m_BrassLit = MonumentGlyphs.Unlit("MAT_NightLock_BrassLit", MonumentGlyphs.BrassLit);
            for (int i = 0; i < order.Count; i++)
            {
                m_Locks.Add(order[i].id);
                m_Zones.Add(order[i].zone);
                Vector3 at = faceFlush + side * (halfWidth + 0.8f + 0.26f * i) + up * 1.5f;
                m_Ticks.Add(MonumentGlyphs.Inlay(root, "NightLock_" + order[i].id, 0.06f, 0.42f, 0.014f, m_BrassDark, at, -outward, up));
            }
            // Clear above the nameplate and the pediment the Boullée style puts on it. Cut into the stone: a dark groove
            // with the crescent's floor set a little low inside it, so the shadow sits on the upper lip.
            Vector3 moonAt = face + up * (height + 1.95f);
            MonumentGlyphs.Place(root, "NightLock_Moon_Groove", MonumentGlyphs.Crescent(0.38f),
                MonumentGlyphs.Unlit("MAT_NightLock_Moon_Groove", MonumentGlyphs.Groove), moonAt - (-outward) * (MonumentGlyphs.Lift * 0.5f), -outward, up);
            m_Moon = MonumentGlyphs.Place(root, "NightLock_Moon", MonumentGlyphs.Crescent(0.34f),
                MonumentGlyphs.Unlit("MAT_NightLock_Moon", MonumentGlyphs.CarvedFloor),
                moonAt - up * 0.022f + side * 0.008f, -outward, up);
            Refresh();
        }

        static RoomLayout RoomOfSource(LevelLayout layout, string id)
        {
            foreach (RoomLayout r in layout.rooms)
            {
                if (r?.fixtures == null) continue;
                foreach (FixtureLayout f in r.fixtures)
                    if (f != null && (f.id == id || (f.HasPlate && f.plate.id == id))) return r; // a plate sits inside its tray
            }
            return null;
        }

        static string ZoneOf(LevelLayout layout, string roomId)
        {
            if (layout.zones == null) return "";
            foreach (ZoneLayout z in layout.zones)
                if (z?.rooms != null && z.rooms.Contains(roomId)) return z.id;
            return "";
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        void Update()
        {
            int latched = Refresh();
            bool day = LevelTime.LevelCurrent == TimeOfDay.Day;
            bool playing = m_Puzzle == null || (m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending);
            // The first frame (after a checkpoint load) only records the state: a restore lights nothing.
            if (m_Initialised && latched == m_Locks.Count && m_LastLatched >= 0 && m_LastLatched < latched && day && playing)
            {
                AllLitCount++;
                PlaytestLog.Emit($"{PlaytestLog.Prefix} night_locks level={LevelId} all_lit=true");
                AllLit?.Invoke();
            }
            m_LastLatched = latched;
            m_Initialised = true;

            if (m_Player == null || m_Door == null) return;
            float distance = Vector3.Distance(m_Player.FeetPosition, m_Door.position);
            if (m_Near && distance > RearmDistance) m_Near = false;
            if (!m_Near && distance < NearDistance && day && playing && !m_Player.InStasis)
            {
                m_Near = true;
                ApproachCount++;
                Approached?.Invoke(Missing());
            }
        }

        static string LevelId => LevelInfo.Find() != null ? LevelInfo.Find().LevelId : "";

        /// <summary>Colours from the latches now; returns how many are latched.</summary>
        int Refresh()
        {
            int latched = 0;
            for (int i = 0; i < m_Locks.Count; i++)
            {
                bool on = IsLatched(m_Locks[i]);
                if (on) latched++;
                if (m_Ticks[i] != null) m_Ticks[i].sharedMaterial = on ? m_BrassLit : m_BrassDark;
            }
            AllLatched = m_Locks.Count > 0 && latched == m_Locks.Count;
            MonumentGlyphs.SetColor(m_Moon, AllLatched ? MonumentGlyphs.MoonLit : MonumentGlyphs.CarvedFloor);
            return latched;
        }

        // Domain reload may be off in the Editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Active = null;
            Approached = null;
            AllLit = null;
        }
    }
}
