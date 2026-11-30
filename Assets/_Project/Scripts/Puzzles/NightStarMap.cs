using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 5 night-star progress (lead 2026-11-30, round 3): once the first night star is lit, the hall shows what the
    /// five stars open. Carved into the hall's north wall above the north-wing door (the way to the star chart), in the
    /// same grooves as the night-door marks (<see cref="MonumentGlyphs"/>, stone light measured at generation):
    /// <list type="bullet">
    /// <item>a small plan of the hall: a ring for the hall itself with a spoke out to each other zone's door, in the
    /// direction that door really lies as the player faces the wall (west left, east right, south and the crypt door
    /// below); a star slot at the end of each spoke and one in the hall's ring, one per night star by its
    /// <c>zone</c>;</item>
    /// <item>a line from the hall ring up (north, through this door) to a double ring: the north wing's star chart;</item>
    /// <item>from the double ring, one groove out to the viewer's left, down outside every star slot and in to the frame of
    /// the north door itself: the chart is behind that door (one groove: a pair closes into a picture frame round the
    /// map). Double ring and groove stay dark until all the stars are lit.</item>
    /// </list>
    /// A lit star's slot fills with starlight; empty slots stay carved (a faint glow at night so their shapes read). The
    /// map stays hidden until a star is lit and follows <see cref="NightDirector.Stars"/> every frame, so loads (the hall
    /// checkpoint after either ending included), zone resets (stars kept) and the full restart (stars cleared: hidden) are
    /// right by construction. A newly lit slot (and the map itself) fades up the first time the player is back in the
    /// hall; a loaded state shows at once. Runtime only (added by <see cref="PuzzleDirector"/> in levels with night
    /// stars): renderers without colliders, nothing in the level JSON or a compiled room.
    /// </summary>
    [DefaultExecutionOrder(70)] // after NightDirector (65): reads the stars the frame they change
    public sealed class NightStarMap : MonoBehaviour
    {
        public const string RootName = "NightStarMap";
        public const string HubName = "StarMap_Hall", LineName = "StarMap_Line", ChartName = "StarMap_Chart", ChartInnerName = "StarMap_ChartInner";
        /// <summary>The groove from the chart to the door's frame.</summary>
        public const string RouteName = "StarMap_Route";
        public static string SlotName(string starId) => "StarMap_Slot_" + starId;
        public static string SpokeName(string zone) => "StarMap_Spoke_" + zone;

        // Sizes on the wall (metres). The panel above the north door: from the nameplate (≈ 1.3 m above the lintel) to the
        // cornice (≈ 4.1 m above it), between the pilasters (≈ ±3.5 m).
        public const float Groove = 0.1f;
        public const float HubRadius = 0.3f, SlotRadius = 0.22f, HallSlotRadius = 0.17f;
        public const float ChartRadius = 0.46f, ChartInnerRadius = 0.27f;
        /// <summary>Hub centre above the door's sill = door height + this.</summary>
        public const float HubAboveLintel = 2.45f;
        /// <summary>Chart centre above the hub centre.</summary>
        public const float ChartAboveHub = 1.12f;
        /// <summary>The route's upright: this far to the viewer's left (outside the west slot, inside the pilaster).</summary>
        public const float RouteAcross = 2.95f;
        /// <summary>Where the route meets the door's frame, above the sill.</summary>
        public const float RouteMeetsDoor = 1.9f;
        /// <summary>The compiled stone surround outside the door's frame (bshapes.py ARCH_W); the groove's end runs
        /// <see cref="RouteTuck"/> under its outer edge, so the two always touch.</summary>
        public const float Surround = 0.26f, RouteTuck = 0.03f;
        /// <summary>Spoke reach: across (west / east) and down (south / the crypt) — the panel is wide and low.</summary>
        public const float ReachAcross = 2.4f, ReachDown = 0.8f;

        /// <summary>Glow of the outline (hall ring, spokes, line) once shown; the chart and its route are 0 or <see cref="LitGlow"/>; of an empty slot; of a lit slot.</summary>
        public const float OutlineGlow = 0.35f, EmptyGlow = 0.08f, LitGlow = 1f;
        /// <summary>Glow per second while fading up in the hall.</summary>
        public const float FadeRate = 0.6f;
        /// <summary>A lit star: warm starlight (the hall crown's lit studs); the outline: the moon's cold white.</summary>
        public static readonly Color StarLight = new Color(1.6f, 1.42f, 1.0f, 1f);

        public static NightStarMap Active { get; private set; }

        public struct Part
        {
            public string Name;
            /// <summary>0 groove (bar), 2 ring, 3 star, 4 bracket (the route).</summary>
            public int Shape;
            /// <summary>Shell-local centre on the wall face.</summary>
            public Vector3 At;
            /// <summary>Shell-local direction of the part's up (a groove's long axis).</summary>
            public Vector3 Up;
            public float Size, Length;
            /// <summary>A bracket's half box, its lower end and its side (<see cref="MonumentGlyphs.Bracket"/>).</summary>
            public Vector2 Half;
            public float LowerEnd, Mirror;
            /// <summary>Dark until every star is lit (the chart and the route).</summary>
            public bool Goal;
            /// <summary>Night star id for a slot ("" otherwise).</summary>
            public string Star;
        }

        public struct Plan
        {
            public RoomShell Room;
            public string DoorSocketId;
            public Vector3 Outward, Up, Side;
            public List<Part> Parts;
            /// <summary>Wall-plane bounds of the map in the shell's space: (side min, side max), (up min, up max) from the sill.</summary>
            public Vector2 SideRange, UpRange;
        }

        /// <summary>Night star ids, in plan order (slots).</summary>
        public IReadOnlyList<string> Stars => m_Stars;
        public IReadOnlyList<string> Zones => m_Zones;
        public IReadOnlyList<MeshRenderer> Slots => m_Slots;
        /// <summary>The hall ring, the spokes and the line up to the chart.</summary>
        public IReadOnlyList<MeshRenderer> Outline => m_Outline;
        /// <summary>The star chart's rings and the route to the north door: lit only once every star is.</summary>
        public IReadOnlyList<MeshRenderer> Goal => m_Goal;
        public IEnumerable<MeshRenderer> AllParts
        {
            get
            {
                foreach (MeshRenderer r in m_Outline) yield return r;
                foreach (MeshRenderer r in m_Goal) yield return r;
                foreach (MeshRenderer r in m_Slots) yield return r;
            }
        }
        public MeshRenderer Slot(string starId)
        {
            int i = m_Stars.IndexOf(starId);
            return i >= 0 ? m_Slots[i] : null;
        }
        /// <summary>The map is shown (a star is lit).</summary>
        public bool Shown { get; private set; }
        public string RoomId { get; private set; }

        readonly List<string> m_Stars = new List<string>();
        readonly List<string> m_Zones = new List<string>();
        readonly List<MeshRenderer> m_Slots = new List<MeshRenderer>();
        readonly List<MeshRenderer> m_Outline = new List<MeshRenderer>();
        readonly List<MeshRenderer> m_Goal = new List<MeshRenderer>();
        readonly List<float> m_SlotLevel = new List<float>();
        float m_OutlineLevel, m_GoalLevel;
        bool m_Initialised;
        RoomGraphManager m_Graph;
        NullSpace.Rendering.BoulleeHallVariant m_Hall;

        public static NightStarMap Attach(GameObject host, RoomGraphManager graph)
        {
            LevelLayout layout = graph != null ? graph.Layout : null;
            if (!TryPlan(layout, graph != null ? graph.Rooms : null, out Plan plan)) return null;
            var map = host.AddComponent<NightStarMap>();
            map.Build(plan, graph);
            return map;
        }

        /// <summary>
        /// The map's parts in the night door's room (<c>timeSwitch.roomId</c>, the hall), above the door that leads to the
        /// night goal's zone; false when the level has no night stars, no night goal or no such door.
        /// </summary>
        public static bool TryPlan(LevelLayout layout, IEnumerable<RoomShell> rooms, out Plan plan)
        {
            plan = default;
            if (layout == null || rooms == null || layout.nightStars == null || layout.nightStars.Count == 0 || !layout.HasNightGoal
                || layout.timeSwitch == null || !layout.timeSwitch.IsPresent)
                return false;
            string hallId = layout.timeSwitch.roomId;
            RoomShell hall = null;
            foreach (RoomShell r in rooms) if (r != null && r.RoomId == hallId) hall = r;
            if (hall == null) return false;
            string hallZone = ZoneOf(layout, hallId);
            string goalZone = ZoneOf(layout, layout.nightGoal.roomId);
            Dictionary<string, DoorOpening> zoneDoor = ZoneDoors(layout, hall);
            if (goalZone.Length == 0 || !zoneDoor.TryGetValue(goalZone, out DoorOpening north)) return false;

            Transform shell = hall.transform;
            float scale = Mathf.Max(1e-3f, hall.ScaleFactor);
            RoomLayout hallLayout = layout.Room(hallId);
            float wall = hallLayout != null ? hallLayout.wallThickness : 0.25f;
            Vector3 sill = shell.InverseTransformPoint(north.socket.position);
            Vector3 outward = shell.InverseTransformDirection(north.socket.forward).normalized;
            Vector3 up = shell.InverseTransformDirection(north.socket.up).normalized;
            Vector3 side = Vector3.Cross(up, outward).normalized; // the viewer's right, facing the wall from the hall
            Vector3 face = sill - outward * (wall * 0.5f);
            float height = north.height / scale;
            Vector2 hub = new Vector2(0f, height + HubAboveLintel);
            Vector3 centre = shell.InverseTransformPoint(hall.transform.position); // the hall's floor centre (plan origin)

            var parts = new List<Part>();
            Vector3 At(Vector2 p) => face + side * p.x + up * p.y;
            void AddGroove(string name, Vector2 a, Vector2 b)
            {
                Vector2 d = b - a;
                if (d.magnitude < 0.05f) return;
                Vector2 n = d.normalized;
                parts.Add(new Part { Name = name, Shape = 0, At = At((a + b) * 0.5f), Up = (side * n.x + up * n.y).normalized, Size = Groove, Length = d.magnitude, Star = "" });
            }

            parts.Add(new Part { Name = HubName, Shape = 2, At = At(hub), Up = up, Size = HubRadius, Star = "" });
            Vector2 chart = hub + new Vector2(0f, ChartAboveHub);
            parts.Add(new Part { Name = ChartName, Shape = 2, At = At(chart), Up = up, Size = ChartRadius, Star = "", Goal = true });
            parts.Add(new Part { Name = ChartInnerName, Shape = 2, At = At(chart), Up = up, Size = ChartInnerRadius, Star = "", Goal = true });
            AddGroove(LineName, hub + new Vector2(0f, HubRadius + Groove * 0.5f), chart - new Vector2(0f, ChartRadius + Groove * 0.5f));

            // chart → out past the slots → down → in to the north door's own frame
            float frame = 0f;
            if (hallLayout?.doors != null)
                foreach (DoorLayout d in hallLayout.doors)
                    if (d != null && d.socketId == north.socketId) frame = d.frameThickness;
            float start = ChartRadius + Groove * 0.5f, end = north.width / scale * 0.5f + frame + Surround - RouteTuck;
            var half = new Vector2((RouteAcross - start) * 0.5f, (chart.y - RouteMeetsDoor) * 0.5f);
            var mid = new Vector2((RouteAcross + start) * 0.5f, (chart.y + RouteMeetsDoor) * 0.5f);
            parts.Add(new Part
            {
                Name = RouteName, Shape = 4, At = At(new Vector2(-mid.x, mid.y)), Up = up,
                Size = Groove, Half = half, LowerEnd = end - mid.x, Mirror = -1f, Star = "", Goal = true,
            });

            foreach (NightStarLayout star in layout.nightStars)
            {
                if (star == null || string.IsNullOrEmpty(star.id)) continue;
                string zone = star.zone ?? "";
                if (zone == hallZone || !zoneDoor.TryGetValue(zone, out DoorOpening door))
                {
                    parts.Add(new Part { Name = SlotName(star.id), Shape = 3, At = At(hub), Up = up, Size = HallSlotRadius, Star = star.id });
                    continue;
                }
                // The door's direction in the hall's plan, seen facing the north wall: x = towards the viewer's right,
                // y = north (up the wall). Spokes reach further across than down (the panel is wide and low).
                Vector3 p = shell.InverseTransformPoint(door.socket.position) - centre;
                var dir = new Vector2(Vector3.Dot(p, side), Vector3.Dot(p, outward));
                if (dir.sqrMagnitude < 1e-6f) dir = Vector2.down;
                dir.Normalize();
                Vector2 slot = hub + new Vector2(dir.x * ReachAcross, dir.y * (dir.y < 0f ? ReachDown : ReachAcross));
                Vector2 along = (slot - hub).normalized;
                parts.Add(new Part { Name = SlotName(star.id), Shape = 3, At = At(slot), Up = up, Size = SlotRadius, Star = star.id });
                AddGroove(SpokeName(zone), hub + along * (HubRadius + Groove * 0.5f), slot - along * (SlotRadius + 0.06f));
            }

            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (Part part in parts)
            {
                Vector3 q = part.At - face;
                Vector2 r = part.Shape == 4 ? part.Half + Vector2.one * (Groove * 0.5f)
                    : Vector2.one * (part.Shape == 0 ? part.Length * 0.5f : part.Size + Groove);
                var c = new Vector2(Vector3.Dot(q, side), Vector3.Dot(q, up));
                min = Vector2.Min(min, c - r);
                max = Vector2.Max(max, c + r);
            }
            plan = new Plan
            {
                Room = hall, DoorSocketId = north.socketId, Outward = outward, Up = up, Side = side, Parts = parts,
                SideRange = new Vector2(min.x, max.x), UpRange = new Vector2(min.y, max.y),
            };
            return true;
        }

        /// <summary>The parts' places in world space (scene generation measures the wall light there).</summary>
        public static List<MonumentGlyphs.Spot> Spots(LevelLayout layout, IEnumerable<RoomShell> rooms)
        {
            var spots = new List<MonumentGlyphs.Spot>();
            if (!TryPlan(layout, rooms, out Plan plan)) return spots;
            Transform shell = plan.Room.transform;
            Vector3 normal = shell.TransformDirection(-plan.Outward).normalized;
            foreach (Part part in plan.Parts)
                spots.Add(new MonumentGlyphs.Spot { Glyph = part.Name, RoomId = plan.Room.RoomId, Position = shell.TransformPoint(part.At), Normal = normal });
            return spots;
        }

        /// <summary>
        /// Each other zone's door out of <paramref name="hall"/> (initial connections: the zone of the room on the other
        /// side). Also places the hall's star studs (Editor BoulleeLevelStyle.AddStarCrown).
        /// </summary>
        public static Dictionary<string, DoorOpening> ZoneDoors(LevelLayout layout, RoomShell hall)
        {
            var zoneDoor = new Dictionary<string, DoorOpening>(StringComparer.Ordinal);
            string hallZone = ZoneOf(layout, hall.RoomId);
            foreach (DoorOpening d in hall.Doors)
            {
                if (d.socket == null) continue;
                string other = Partner(layout, d.socketId);
                string zone = other != null ? ZoneOf(layout, RoomOfSocket(layout, other)) : "";
                if (zone.Length > 0 && zone != hallZone && !zoneDoor.ContainsKey(zone)) zoneDoor[zone] = d;
            }
            return zoneDoor;
        }

        static string Partner(LevelLayout layout, string socketId)
        {
            if (layout.connections == null) return null;
            foreach (ConnectionLayout c in layout.connections)
            {
                if (c == null) continue;
                if (c.a == socketId) return c.b;
                if (c.b == socketId) return c.a;
            }
            return null;
        }

        static string RoomOfSocket(LevelLayout layout, string socketId)
        {
            foreach (RoomLayout r in layout.rooms)
                if (r?.doors != null)
                    foreach (DoorLayout d in r.doors)
                        if (d != null && d.socketId == socketId) return r.roomId;
            return null;
        }

        static string ZoneOf(LevelLayout layout, string roomId)
        {
            if (roomId == null || layout.zones == null) return "";
            foreach (ZoneLayout z in layout.zones)
                if (z?.rooms != null && z.rooms.Contains(roomId)) return z.id ?? "";
            return "";
        }

        void Build(Plan plan, RoomGraphManager graph)
        {
            m_Graph = graph;
            RoomId = plan.Room.RoomId;
            Active = this;
            Transform shell = plan.Room.transform;
            Transform parent = shell.Find("Geometry") ?? shell;
            var root = new GameObject(RootName).transform;
            root.SetParent(parent, false);
            Vector3 n = -plan.Outward;
            Color outline = MonumentGlyphs.MoonGlow;
            foreach (Part part in plan.Parts)
            {
                MeshRenderer r;
                switch (part.Shape)
                {
                    case 2: r = MonumentGlyphs.Ring(root, part.Name, part.Size, Groove, part.At, n, part.Up, shell, outline); break;
                    case 3: r = MonumentGlyphs.Star(root, part.Name, part.Size, part.At, n, part.Up, shell, StarLight); break;
                    case 4: r = MonumentGlyphs.Bracket(root, part.Name, part.Half, part.LowerEnd, part.Mirror, part.Size, part.At, n, part.Up, shell, outline); break;
                    default: r = MonumentGlyphs.Groove(root, part.Name, part.Size, part.Length, part.At, n, part.Up, shell, outline); break;
                }
                if (part.Star.Length > 0)
                {
                    m_Stars.Add(part.Star);
                    m_Zones.Add(StarZone(graph.Layout, part.Star));
                    m_Slots.Add(r);
                    m_SlotLevel.Add(0f);
                }
                else if (part.Goal) m_Goal.Add(r);
                else m_Outline.Add(r);
            }
            m_Hall = NightLockMarkers.FindHall(plan.Room);
            Refresh(snap: true);
        }

        static string StarZone(LevelLayout layout, string starId)
        {
            foreach (NightStarLayout s in layout.nightStars) if (s != null && s.id == starId) return s.zone ?? "";
            return "";
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        /// <summary>A level or checkpoint load settles in its first moments: what it restores shows at once.</summary>
        public const float SettleSeconds = 1f;
        float m_Age;

        void Update()
        {
            m_Age += Time.deltaTime;
            Refresh(snap: !m_Initialised || m_Age < SettleSeconds);
        }

        /// <summary>Glow of a slot right now (tests).</summary>
        public float SlotGlow(string starId) => MonumentGlyphs.GlowOf(Slot(starId));
        public float OutlineGlowNow => m_Outline.Count > 0 ? MonumentGlyphs.GlowOf(m_Outline[0]) : 0f;

        bool PlayerInHall => m_Graph != null && m_Graph.PlayerRoom != null && m_Graph.PlayerRoom.RoomId == RoomId;

        void Refresh(bool snap)
        {
            NightDirector night = NightDirector.Active;
            NightStarSet lit = night != null ? night.Stars : null;
            bool shown = lit != null && lit.Count > 0;
            Shown = shown;
            foreach (MeshRenderer r in AllParts) if (r != null && r.enabled != shown) r.enabled = shown;
            // Fading up only while the player is in the hall to see it; anything going down (restart) is at once.
            float step = PlayerInHall ? FadeRate * Time.deltaTime : 0f;
            m_OutlineLevel = Approach(m_OutlineLevel, shown ? OutlineGlow : 0f, step, snap);
            foreach (MeshRenderer r in m_Outline) MonumentGlyphs.SetGlow(r, m_OutlineLevel);
            m_GoalLevel = Approach(m_GoalLevel, shown && lit.ContainsAll(m_Stars) ? LitGlow : 0f, step, snap);
            foreach (MeshRenderer r in m_Goal) MonumentGlyphs.SetGlow(r, m_GoalLevel);
            for (int i = 0; i < m_Slots.Count; i++)
            {
                float target = !shown ? 0f : lit.Contains(m_Stars[i]) ? LitGlow : EmptyGlow;
                m_SlotLevel[i] = Approach(m_SlotLevel[i], target, step, snap);
                MonumentGlyphs.SetGlow(m_Slots[i], m_SlotLevel[i]);
            }
            bool wallNight = NightLockMarkers.WallNight(m_Hall);
            foreach (MeshRenderer r in AllParts) MonumentGlyphs.SetNight(r, wallNight);
            m_Initialised = true;
        }

        static float Approach(float level, float target, float step, bool snap)
        {
            if (snap || target <= level) return target;
            return Mathf.Min(target, level + step);
        }

        /// <summary>Tests: the levels the map would show after the fade (no waiting in the hall).</summary>
        public void SnapForTest() => Refresh(snap: true);

        // Domain reload may be off in the Editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = null;
    }
}
