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
        PlayerMotor m_Player;
        NullSpace.Rendering.BoulleeHallVariant m_Hall;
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
            if (!TryPlan(layout, graph != null ? graph.Rooms : null, out Plan plan)) return null;
            var markers = host.AddComponent<NightLockMarkers>();
            markers.Build(plan, graph, puzzle, player);
            return markers;
        }

        /// <summary>Where the marks go (shell-local), from the level data and the generated room alone.</summary>
        public struct Plan
        {
            public RoomShell Room;
            public DoorOpening Door;
            public List<(string id, string zone, Vector3 at)> Ticks;
            public Vector3 Moon, Outward, Up;
        }

        public const string MoonName = "NightLock_Moon";
        /// <summary>
        /// The slab behind the crescent (c5-look3 r3, <c>edcfa99b</c>: BoulleeRooms.json Room_H1 / Room_H1@Night look2,
        /// fields H1Moon_Field0 x 10.2–12.6 y 12.6–13.2 and H1Moon_Field1 x 9.6–12.0 y 13.2–13.8 on the south wall, 4 mm
        /// proud): bpal key "loggia" = Ashlar, #77736C. The crescent (x 11, y 13.15, r 0.34) lies on both. Scene generation
        /// (the fill measure divides by this tint, so the unlit groove shows the slab's measured stone) and play read it.
        /// </summary>
        public static readonly MonumentGlyphs.StoneBacking MoonBacking =
            new MonumentGlyphs.StoneBacking("loggia", new Color(0x77 / 255f, 0x73 / 255f, 0x6C / 255f, 1f), 0.004f);
        public static string TickName(string lockId) => "NightLock_" + lockId;

        public static bool TryPlan(LevelLayout layout, IEnumerable<RoomShell> rooms, out Plan plan)
        {
            plan = default;
            TimeSwitchLayout ts = layout != null ? layout.timeSwitch : null;
            if (ts == null || !ts.IsPresent || ts.RequiredLatches.Count == 0 || ts.nightDoors == null || ts.nightDoors.Count == 0
                || rooms == null)
                return false;
            RoomShell room = null;
            foreach (RoomShell r in rooms) if (r != null && r.RoomId == ts.roomId) room = r;
            if (room == null) return false;
            DoorOpening door = default;
            bool found = false;
            foreach (DoorOpening d in room.Doors)
                if (d.socketId == ts.nightDoors[0] && d.socket != null) { door = d; found = true; }
            if (!found) return false;

            RoomLayout roomLayout = layout.Room(room.RoomId);
            float wall = roomLayout != null ? roomLayout.wallThickness : 0.25f;
            Transform shell = room.transform;
            // Socket frame in the shell's space: forward points out of the room, up from sill to lintel.
            Vector3 sill = shell.InverseTransformPoint(door.socket.position);
            Vector3 outward = shell.InverseTransformDirection(door.socket.forward).normalized;
            Vector3 up = shell.InverseTransformDirection(door.socket.up).normalized;
            Vector3 side = Vector3.Cross(up, outward).normalized;
            // The ticks go on the side towards the middle of the wall (more free wall, away from the corner).
            Vector3 wallMid = Vector3.ProjectOnPlane(Vector3.up * sill.y - sill, outward);
            if (Vector3.Dot(wallMid, side) < 0f) side = -side;
            Vector3 face = sill - outward * (wall * 0.5f); // the hall-side wall face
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
            var ticks = new List<(string id, string zone, Vector3 at)>();
            for (int i = 0; i < order.Count; i++)
                ticks.Add((order[i].id, order[i].zone, face + side * (halfWidth + 0.8f + 0.26f * i) + up * 1.5f));
            plan = new Plan
            {
                Room = room, Door = door, Ticks = ticks, Outward = outward, Up = up,
                // clear above the nameplate and the pediment the Boullée style puts on it
                Moon = face + up * (height + 1.95f),
            };
            return true;
        }

        /// <summary>The marks' places in world space (scene generation measures the wall light there).</summary>
        public static List<MonumentGlyphs.Spot> Spots(LevelLayout layout, IEnumerable<RoomShell> rooms)
        {
            var spots = new List<MonumentGlyphs.Spot>();
            if (!TryPlan(layout, rooms, out Plan plan)) return spots;
            Transform shell = plan.Room.transform;
            Vector3 normal = shell.TransformDirection(-plan.Outward).normalized;
            foreach ((string id, string _, Vector3 at) in plan.Ticks)
                spots.Add(new MonumentGlyphs.Spot { Glyph = TickName(id), RoomId = plan.Room.RoomId, Position = shell.TransformPoint(at), Normal = normal });
            spots.Add(new MonumentGlyphs.Spot { Glyph = MoonName, RoomId = plan.Room.RoomId, Position = shell.TransformPoint(plan.Moon), Normal = normal,
                Backing = MoonBacking });
            return spots;
        }

        void Build(Plan plan, RoomGraphManager graph, PuzzleDirector puzzle, PlayerMotor player)
        {
            m_Latch = graph.Latch;
            m_Player = player;
            m_Puzzle = puzzle;
            m_Door = plan.Door.socket;
            DoorSocketId = plan.Door.socketId;
            Active = this;

            Transform shell = plan.Room.transform;
            Transform parent = shell.Find("Geometry") ?? shell;
            var root = new GameObject("NightLockMarkers").transform;
            root.SetParent(parent, false);
            // Brass strips set in grooves cut into the stone (user 2026-11-29, lead review: metal, no outline, the groove's
            // lip shading it): dark bronze until their lock latches, then the chapter's gilt with a soft glow.
            foreach ((string id, string zone, Vector3 at) in plan.Ticks)
            {
                m_Locks.Add(id);
                m_Zones.Add(zone);
                m_Ticks.Add(MonumentGlyphs.Inlay(root, TickName(id), 0.06f, 0.42f, at, -plan.Outward, plan.Up, shell));
            }
            // A crescent cut into the stone, read by its lip's shadow; the groove's floor fills with a soft moon white once
            // every lock is lit.
            m_Moon = MonumentGlyphs.Crescent(root, MoonName, 0.34f, plan.Moon, -plan.Outward, plan.Up, shell, MoonBacking);
            m_Hall = FindHall(plan.Room);
            Refresh();
        }

        /// <summary>The hall look switcher whose hall holds <paramref name="room"/>, if any (night shell = night light).</summary>
        internal static NullSpace.Rendering.BoulleeHallVariant FindHall(RoomShell room)
        {
            if (room == null) return null;
            foreach (NullSpace.Rendering.BoulleeHallVariant v in FindObjectsByType<NullSpace.Rendering.BoulleeHallVariant>(FindObjectsSortMode.None))
                if (v != null && v.RoomId == room.RoomId) return v;
            return null;
        }

        /// <summary>Night light on the wall now: the hall's night shell is showing, or (no hall look) the level's night.</summary>
        internal static bool WallNight(NullSpace.Rendering.BoulleeHallVariant hall) =>
            hall != null ? hall.Night : LevelTime.LevelCurrent == TimeOfDay.Night;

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
                MonumentGlyphs.SetBrass(m_Ticks[i], on);
            }
            AllLatched = m_Locks.Count > 0 && latched == m_Locks.Count;
            MonumentGlyphs.SetGlow(m_Moon, AllLatched ? 1f : 0f);
            bool night = WallNight(m_Hall);
            foreach (MeshRenderer t in m_Ticks) MonumentGlyphs.SetNight(t, night);
            MonumentGlyphs.SetNight(m_Moon, night);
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
