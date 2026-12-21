using System;
using System.Collections.Generic;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Ch4 §4 room culling, runtime side. The per-room visible sets are baked by <c>RoomVisibilityBake</c> from
    /// <see cref="NullSpace.Spatial.RoomVisibilitySolver"/> and do not depend on the puzzle state.
    ///
    ///  - Visible = the baked set of the room the player's body is in ∪ the set of the room the camera is in (they
    ///    differ for a moment inside a doorway). In no room (falling between rooms, out of the level): the last sets
    ///    stay; before any room is known everything renders.
    ///  - Hidden rooms: every <see cref="Renderer"/> under the room root gets <see cref="Renderer.forceRenderingOff"/>
    ///    and every enabled <see cref="Light"/> is disabled. Only what this component switched off is switched back on,
    ///    so renderers other code hides (Comic door leaves, beam shafts) keep their own state. Colliders, GameObject
    ///    active state and gameplay components are never touched: boxes, beams, sensors and plates keep simulating.
    ///  - <see cref="MovableBody"/> renderers follow the room the body is in (<see cref="MovableBody.Room"/>), not the
    ///    room they started in; a body in no room is always rendered.
    ///  - Not managed (always rendered): everything outside the room roots — light beams (<c>LightBeams</c>, their
    ///    segments cross rooms), the player, HUD, the sun, preview lines.
    ///  - Re-evaluated every <c>LateUpdate</c> (cheap: two room lookups) and immediately on door traversal, puzzle
    ///    reset and zone reset, so a seamless traversal never shows a frame with the new room hidden.
    ///  - <c>-noroomcull</c> on the command line (or <see cref="Enabled"/> = false) renders everything.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class RoomVisibility : MonoBehaviour
    {
        public const string DisableArgument = "-noroomcull";

        /// <summary>Tests: command-line arguments to read instead of the process's (null = the real ones).</summary>
        public static string[] ArgsOverride;

        [Serializable]
        public sealed class Entry
        {
            public string roomId;
            public List<string> visible = new List<string>();
        }

        [SerializeField] List<Entry> entries = new List<Entry>();
        [SerializeField] int probeWarmupFrames;

        sealed class RoomParts
        {
            public RoomShell Shell;
            public Renderer[] Renderers;
            public Light[] Lights;
            public bool Hidden;
            public readonly List<Renderer> HiddenRenderers = new List<Renderer>();
            public readonly List<Light> HiddenLights = new List<Light>();
        }

        sealed class BodyParts
        {
            public MovableBody Body;
            public Renderer[] Renderers;
            public bool Hidden;
            public readonly List<Renderer> HiddenRenderers = new List<Renderer>();
        }

        readonly Dictionary<string, RoomParts> m_Rooms = new Dictionary<string, RoomParts>();
        readonly Dictionary<string, HashSet<string>> m_Sets = new Dictionary<string, HashSet<string>>();
        readonly List<BodyParts> m_Bodies = new List<BodyParts>();
        readonly HashSet<string> m_Visible = new HashSet<string>();
        readonly List<RoomShell> m_VisibleShells = new List<RoomShell>();
        RoomGraphManager m_Graph;
        DoorTraversalController m_Traversal;
        PuzzleDirector m_Puzzle;
        Transform m_Body, m_Camera;
        string m_BodyRoom, m_CameraRoom;
        bool m_Enabled = true, m_Initialised, m_Dirty = true;

        /// <summary>The baked table (for the bake and the tests).</summary>
        public IReadOnlyList<Entry> Entries => entries;

        /// <summary>Rooms currently rendered (all rooms while disabled or before the player's room is known).</summary>
        public IReadOnlyCollection<RoomShell> Visible => m_VisibleShells;

        /// <summary>Room ids currently rendered.</summary>
        public IReadOnlyCollection<string> VisibleIds => m_Visible;

        /// <summary>False renders every room. Starts false when the command line has <see cref="DisableArgument"/>.</summary>
        public bool Enabled
        {
            get => m_Enabled;
            set
            {
                if (m_Enabled == value) return;
                m_Enabled = value;
                m_Dirty = true;
                if (m_Initialised) Refresh();
            }
        }

        /// <summary>Number of rooms whose renderers are switched off right now.</summary>
        public int HiddenRoomCount
        {
            get
            {
                int n = 0;
                foreach (RoomParts parts in m_Rooms.Values) if (parts.Hidden) n++;
                return n;
            }
        }

        /// <summary>One line for logs / the debug overlay.</summary>
        public string Describe() =>
            $"roomcull {(m_Enabled ? "on" : "off")} room={m_BodyRoom ?? "-"} cam={m_CameraRoom ?? "-"} " +
            $"visible={m_Visible.Count}/{m_Rooms.Count}";

        string m_ViewRoom;

        /// <summary>
        /// A cinematic look into another room from where the camera is (ch7 seat 13, <c>AudienceSeat</c>): culled as if
        /// the camera stood in this room. Null = the camera's own room.
        /// </summary>
        public string ViewRoom
        {
            get => m_ViewRoom;
            set
            {
                if (m_ViewRoom == value) return;
                m_ViewRoom = value;
                m_CameraRoom = null;
                m_Dirty = true;
                if (m_Initialised) Refresh();
            }
        }

        /// <summary>Editor bake: replace the table.</summary>
        public void SetEntries(IEnumerable<Entry> table, int warmupFrames = 0)
        {
            probeWarmupFrames = warmupFrames;
            entries = new List<Entry>(table);
        }

        /// <summary>The baked set of <paramref name="roomId"/> (null for an unknown room).</summary>
        public IReadOnlyCollection<string> SetOf(string roomId) =>
            roomId != null && m_Sets.TryGetValue(roomId, out HashSet<string> set) ? set : null;

        void Awake()
        {
            if (Array.IndexOf(ArgsOverride ?? Environment.GetCommandLineArgs(), DisableArgument) >= 0) m_Enabled = false;
            foreach (Entry entry in entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.roomId)) continue;
                var set = new HashSet<string>(entry.visible ?? new List<string>()) { entry.roomId };
                m_Sets[entry.roomId] = set;
            }
        }

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Traversal = FindAnyObjectByType<DoorTraversalController>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            var input = FindAnyObjectByType<NullSpace.Player.PlayerInputController>();
            if (input != null)
            {
                m_Body = input.transform;
                Camera camera = input.GetComponentInChildren<Camera>();
                if (camera != null) m_Camera = camera.transform;
            }
            foreach (RoomShell shell in FindObjectsByType<RoomShell>(FindObjectsSortMode.None))
            {
                if (shell == null || string.IsNullOrEmpty(shell.RoomId)) continue;
                m_Rooms[shell.RoomId] = new RoomParts
                {
                    Shell = shell,
                    Renderers = shell.GetComponentsInChildren<Renderer>(true),
                    Lights = shell.GetComponentsInChildren<Light>(true),
                };
            }
            foreach (MovableBody body in FindObjectsByType<MovableBody>(FindObjectsSortMode.None))
                m_Bodies.Add(new BodyParts { Body = body, Renderers = body.GetComponentsInChildren<Renderer>(true) });
            if (m_Traversal != null) m_Traversal.Traversed += OnTraversed;
            if (m_Puzzle != null)
            {
                m_Puzzle.PuzzleReset += MarkDirtyAndRefresh;
                m_Puzzle.ZoneReset += OnZoneReset;
                m_Puzzle.ReturnedToExplore += OnZoneReset; // post-game return: the player jumped
            }
            m_Initialised = true;
            Refresh();
        }

        void OnDestroy()
        {
            if (m_Traversal != null) m_Traversal.Traversed -= OnTraversed;
            if (m_Puzzle != null)
            {
                m_Puzzle.PuzzleReset -= MarkDirtyAndRefresh;
                m_Puzzle.ZoneReset -= OnZoneReset;
                m_Puzzle.ReturnedToExplore -= OnZoneReset; // post-game return: the player jumped
            }
        }

        void OnTraversed(string entry, string exit, TraversalResult result) => MarkDirtyAndRefresh();
        void OnZoneReset(string zone) => MarkDirtyAndRefresh();

        void MarkDirtyAndRefresh()
        {
            m_Dirty = true;
            if (m_Initialised) Refresh();
        }

        void LateUpdate()
        {
            // OnAwake probes capture all rooms before any distant geometry or lights are suppressed.
            if (probeWarmupFrames > 0 && --probeWarmupFrames == 0) m_Dirty = true;
            if (m_Initialised) Refresh();
        }

        /// <summary>Re-evaluate the player's rooms and apply the visible set now.</summary>
        public void Refresh()
        {
            string bodyRoom = RoomAt(m_Body), cameraRoom = m_ViewRoom ?? RoomAt(m_Camera);
            if (bodyRoom != null && bodyRoom != m_BodyRoom) { m_BodyRoom = bodyRoom; m_Dirty = true; }
            if (cameraRoom != null && cameraRoom != m_CameraRoom) { m_CameraRoom = cameraRoom; m_Dirty = true; }
            if (m_Dirty)
            {
                m_Dirty = false;
                ComputeVisible();
                foreach (RoomParts parts in m_Rooms.Values) SetRoomHidden(parts, !m_Visible.Contains(parts.Shell.RoomId));
            }
            foreach (BodyParts body in m_Bodies)
            {
                if (body.Body == null) continue;
                RoomShell room = body.Body.Room != null ? body.Body.Room
                    : m_Graph != null ? m_Graph.FindRoomContaining(body.Body.transform.position, 0.6f) : null;
                SetBodyHidden(body, room != null && !m_Visible.Contains(room.RoomId));
            }
        }

        string RoomAt(Transform t)
        {
            if (t == null || m_Graph == null) return null;
            RoomShell room = m_Graph.FindRoomContaining(t.position, 0.6f);
            return room != null ? room.RoomId : null;
        }

        void ComputeVisible()
        {
            m_Visible.Clear();
            m_Visible.UnionWith(VisibleFor(m_Sets, m_Rooms.Keys, m_Enabled && probeWarmupFrames == 0, m_BodyRoom, m_CameraRoom));
            m_VisibleShells.Clear();
            foreach (RoomParts parts in m_Rooms.Values)
                if (m_Visible.Contains(parts.Shell.RoomId)) m_VisibleShells.Add(parts.Shell);
        }

        /// <summary>
        /// The runtime relation: the rooms rendered when the body is in <paramref name="bodyRoom"/> and the camera in
        /// <paramref name="cameraRoom"/> (either may be null = in no room). Always contains both rooms; every room when
        /// disabled, when neither room is known, or when a room is missing from the table.
        /// </summary>
        public static HashSet<string> VisibleFor(IReadOnlyDictionary<string, HashSet<string>> sets,
            IEnumerable<string> allRooms, bool enabled, string bodyRoom, string cameraRoom)
        {
            var visible = new HashSet<string>();
            bool all = !enabled || (bodyRoom == null && cameraRoom == null);
            if (!all)
            {
                foreach (string room in new[] { bodyRoom, cameraRoom })
                {
                    if (room == null) continue;
                    visible.Add(room); // never hide the player's own room, even if the table missed it
                    if (sets != null && sets.TryGetValue(room, out HashSet<string> set)) visible.UnionWith(set);
                    else { all = true; break; } // a room the bake does not know: render everything
                }
            }
            if (all)
            {
                visible.Clear();
                foreach (string id in allRooms) visible.Add(id);
                if (bodyRoom != null) visible.Add(bodyRoom);
                if (cameraRoom != null) visible.Add(cameraRoom);
            }
            return visible;
        }

        readonly List<Renderer> m_CaptureRenderers = new List<Renderer>();
        readonly List<Light> m_CaptureLights = new List<Light>();

        /// <summary>
        /// Through-view capture (<see cref="MembraneThroughView"/>): for one render only, shows the hidden rooms of
        /// <paramref name="roomId"/>'s baked set (what a camera in that room can see) and the boxes in them. Returns
        /// false when nothing had to be shown; otherwise call <see cref="EndCapture"/> right after the render. Only
        /// touches renderers / lights this component hid, so other code's hidden state is kept.
        /// </summary>
        public bool ShowForCapture(string roomId)
        {
            EndCapture();
            if (!m_Initialised || roomId == null) return false;
            IReadOnlyCollection<string> set = SetOf(roomId);
            if (set == null) set = new[] { roomId };
            foreach (string id in set)
            {
                if (!m_Rooms.TryGetValue(id, out RoomParts parts) || !parts.Hidden) continue;
                foreach (Renderer r in parts.HiddenRenderers)
                    if (r != null && r.forceRenderingOff) { r.forceRenderingOff = false; m_CaptureRenderers.Add(r); }
                foreach (Light l in parts.HiddenLights)
                    if (l != null && !l.enabled) { l.enabled = true; m_CaptureLights.Add(l); }
            }
            foreach (BodyParts body in m_Bodies)
            {
                if (!body.Hidden || body.Body == null) continue;
                RoomShell room = body.Body.Room != null ? body.Body.Room
                    : m_Graph != null ? m_Graph.FindRoomContaining(body.Body.transform.position, 0.6f) : null;
                if (room == null || !Contains(set, room.RoomId)) continue;
                foreach (Renderer r in body.HiddenRenderers)
                    if (r != null && r.forceRenderingOff) { r.forceRenderingOff = false; m_CaptureRenderers.Add(r); }
            }
            return m_CaptureRenderers.Count > 0 || m_CaptureLights.Count > 0;
        }

        /// <summary>Hides again what <see cref="ShowForCapture"/> showed.</summary>
        public void EndCapture()
        {
            foreach (Renderer r in m_CaptureRenderers) if (r != null) r.forceRenderingOff = true;
            foreach (Light l in m_CaptureLights) if (l != null) l.enabled = false;
            m_CaptureRenderers.Clear();
            m_CaptureLights.Clear();
        }

        static bool Contains(IReadOnlyCollection<string> set, string id)
        {
            foreach (string s in set) if (s == id) return true;
            return false;
        }

        static void SetRoomHidden(RoomParts parts, bool hidden)
        {
            if (parts.Hidden == hidden) return;
            parts.Hidden = hidden;
            if (hidden)
            {
                foreach (Renderer r in parts.Renderers)
                    if (r != null && !r.forceRenderingOff) { r.forceRenderingOff = true; parts.HiddenRenderers.Add(r); }
                foreach (Light l in parts.Lights)
                    if (l != null && l.enabled) { l.enabled = false; parts.HiddenLights.Add(l); }
            }
            else
            {
                foreach (Renderer r in parts.HiddenRenderers) if (r != null) r.forceRenderingOff = false;
                foreach (Light l in parts.HiddenLights) if (l != null) l.enabled = true;
                parts.HiddenRenderers.Clear();
                parts.HiddenLights.Clear();
            }
        }

        static void SetBodyHidden(BodyParts parts, bool hidden)
        {
            if (parts.Hidden == hidden) return;
            parts.Hidden = hidden;
            if (hidden)
            {
                foreach (Renderer r in parts.Renderers)
                    if (r != null && !r.forceRenderingOff) { r.forceRenderingOff = true; parts.HiddenRenderers.Add(r); }
            }
            else
            {
                foreach (Renderer r in parts.HiddenRenderers) if (r != null) r.forceRenderingOff = false;
                parts.HiddenRenderers.Clear();
            }
        }
    }
}
