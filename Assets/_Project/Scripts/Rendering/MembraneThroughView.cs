using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Through-view for connected membranes (presentation only, reads gameplay state, never changes it). Every open
    /// membrane gets, via MaterialPropertyBlock, a cubemap of its partner's room, that room's box and the door-pair remap
    /// (this socket -> partner socket, 180 deg flip = the traversal map), for SHD_PaperMembraneView / SHD_MembraneView.
    /// <para><see cref="CaptureMode.RoomCentre"/> (Paper, user-approved look, unchanged): each partner room is captured
    /// once from its centre, all membranes hidden; refreshed when a partner changes (CONNECT, Reset) and when a room's
    /// pose settles (ROTATE).</para>
    /// <para><see cref="CaptureMode.PartnerDoor"/> (Art, step 1 seamless doors): one cubemap per partner socket, captured
    /// on that door's centre plane at eye height — where the camera lands when a seamless crossing swaps rooms — so the
    /// view through the film and the room just after the swap agree: box projection is exact for the room's walls, floor
    /// and ceiling from any eye point, and objects inside the room are exact from the capture point, so the residual
    /// error at the crossing comes only from the eye's offset from the capture point. Only the cubes the player can need
    /// soon are kept (films of the current room at full size, those of the rooms one door away at half size), all at once
    /// at level start (under the fade-in), afterwards one cube face per frame with the finished cube swapped in whole.
    /// Also refreshed when a captured room's films change look (CONNECT, power, forced-solid), when its
    /// pose settles, and when the movable boxes in it come to rest somewhere else. While a room rotates, its films'
    /// remaps follow it every frame. Each film also gets its fold data (outer face) and centre plane for the shader.</para>
    /// <para>Two exceptions to one-face-a-frame (step 2): a film of the player's room that becomes connected / passable
    /// and has no cube yet is captured whole (six faces) in that same frame, at most one per frame, so it never shows the
    /// plain open film for the six frames a face-by-face capture would take; and while a movable body moves in the room
    /// behind the nearest visible film of the player's room, only the cube faces that body covers (old and new place) are
    /// re-rendered into that film's live cube, all of them in the frame the body moved (a face left for the next frame
    /// shows the box torn along the cube-face boundary, one half a frame behind), so the box moves in the film instead of
    /// freezing and jumping. A box usually covers one to three faces (six only within its own radius of the capture
    /// point); the CONNECT frame: six.</para>
    /// <para>Chapters 3 and 4 (Comic_v2, School_v1) use the same PartnerDoor capture: the capture camera renders with
    /// the player camera's URP renderer (<see cref="RendererIndex"/>: the comic ink outline) and clear mode, and in a
    /// level with room culling (<see cref="RoomVisibility"/>) the captured room's visible set is shown for the
    /// duration of the capture only, so a film one door away never shows a culled (empty) room.</para>
    /// <para>Chapter 5 (Boullée, A9) adds three optional hooks, all unset elsewhere (chapters 1-4 unchanged):
    /// <see cref="CaptureStarting"/> / <see cref="CaptureEnded"/> around every capture render (the style puts the scene's
    /// light rig into the captured room's state: night moon vs the shadow hall's mirror sun; the dome reveal's end
    /// state), <see cref="ViewGradeOf"/> (each film gets its partner room's grade as <c>_ViewGrade</c>: exposure in EV,
    /// saturation factor; so a sunlit hall seen from a night room keeps its own exposure and colour) and <see cref="ViewBoxOf"/> (the box-projection box
    /// when a room's art reaches far beyond its gameplay box: the dome hall).</para>
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class MembraneThroughView : MonoBehaviour
    {
        public enum CaptureMode { RoomCentre, PartnerDoor }

        public const string ObjectName = "MembraneThroughView";
        [SerializeField] int cubeSize = 256;
        [SerializeField] RoomGraphManager graph;
        [SerializeField] CaptureMode mode = CaptureMode.RoomCentre;
        /// <summary>URP renderer index for the capture camera (-1 = the pipeline default); the player camera's.</summary>
        [SerializeField] int rendererIndex = -1;
        /// <summary>
        /// Impossible-space sandboxes (PartnerDoor only): a film whose partner is in its own room (a corridor whose ends
        /// are joined) shows that room too. Off everywhere else (chapter 1 05's shaft keeps its recursive film shader).
        /// </summary>
        [SerializeField] bool allowSameRoom;
        /// <summary>With <see cref="allowSameRoom"/>: extra re-captures of a self-joined room after its cubes are fresh,
        /// each one showing the film one more time inside itself (the "endless corridor" depth).</summary>
        [SerializeField] int sameRoomDepth = 4;

        /// <summary>The room the view is in while a presentation shows another room than the body's (Ch7 side quest N3: the
        /// stage, seen from the stalls). Null = the player's room, as everywhere else.</summary>
        public RoomShell ViewRoom { get; set; }

        sealed class SocketEntry
        {
            public string Socket;
            public RoomShell Room;
            public Transform T;
            public Renderer Membrane;
            public Material LastMaterial;
        }

        sealed class Cube
        {
            public RenderTexture Texture;
            public Vector3 CapturePos;
            public bool Dirty;
        }

        readonly Dictionary<object, Cube> m_Cubes = new Dictionary<object, Cube>();
        readonly Dictionary<RoomShell, Pose> m_Poses = new Dictionary<RoomShell, Pose>();
        readonly Dictionary<string, string> m_Partners = new Dictionary<string, string>();
        readonly List<SocketEntry> m_Sockets = new List<SocketEntry>();
        readonly Dictionary<string, SocketEntry> m_BySocket = new Dictionary<string, SocketEntry>();
        readonly Dictionary<RoomShell, Vector4> m_BodySignature = new Dictionary<RoomShell, Vector4>();
        readonly Dictionary<RoomShell, Vector4> m_PendingSignature = new Dictionary<RoomShell, Vector4>();
        readonly HashSet<string> m_Wanted = new HashSet<string>();
        readonly List<object> m_Scratch = new List<object>();
        readonly List<RoomShell> m_Rooms = new List<RoomShell>();
        MovableBody[] m_Bodies = new MovableBody[0];
        MaterialPropertyBlock m_Block;
        Camera m_Capture;
        PlayerMotor m_Player;
        DoorTraversalController m_Traversal;
        RoomVisibility m_Visibility;
        RoomShell m_CaptureRoom;
        string m_CaptureSocket;
        readonly List<StandingDoor> m_StandingDoors = new List<StandingDoor>();
        readonly List<(Renderer film, bool was)> m_FilmRestore = new List<(Renderer, bool)>();
        RoomShell m_LastPlayerRoom;
        float m_NextBodyCheck;
        bool m_Ready;

        static readonly int ViewCube = Shader.PropertyToID("_ViewCube"), Remap = Shader.PropertyToID("_Remap"),
            BoxMin = Shader.PropertyToID("_BoxMin"), BoxMax = Shader.PropertyToID("_BoxMax"),
            CapturePos = Shader.PropertyToID("_CapturePos"), HasView = Shader.PropertyToID("_HasView"),
            HalfExtents = Shader.PropertyToID("_HalfExtents"), Fold = Shader.PropertyToID("_Fold"),
            PlaneWS = Shader.PropertyToID("_PlaneWS"), ViewGrade = Shader.PropertyToID("_ViewGrade");

        /// <summary>Raised just before a capture renders <c>room</c> (may be null) from <c>position</c>.</summary>
        public static event System.Action<RoomShell, Vector3> CaptureStarting;
        /// <summary>Raised right after the capture render (always paired with <see cref="CaptureStarting"/>).</summary>
        public static event System.Action<RoomShell> CaptureEnded;
        /// <summary>Optional: a room's grade (x = exposure EV, y = saturation factor; sent to the films that show it as
        /// <c>_ViewGrade</c>).</summary>
        public System.Func<RoomShell, Vector4> ViewGradeOf { get; set; }
        // Applied to a fresh per-renderer block when the door pair is resolved.
        public event System.Action<string, string, MaterialPropertyBlock> PairAppearance;
        /// <summary>Optional: a room's box for the box projection (default: its gameplay size around its pivot).</summary>
        public System.Func<RoomShell, Bounds> ViewBoxOf { get; set; }

        /// <summary>The cubes that capture <paramref name="room"/> are stale (re-captured one face a frame).</summary>
        public void MarkRoomStale(RoomShell room) => MarkRoomDirty(room);

        /// <summary>Every cube is stale (C5M: the level's time changed, every room looks different).</summary>
        public void MarkAllStale()
        {
            foreach (Cube c in m_Cubes.Values) c.Dirty = true;
        }

        public RoomGraphManager Graph { get => graph; set => graph = value; }
        public CaptureMode Mode { get => mode; set => mode = value; }
        public int CubeSize { get => cubeSize; set => cubeSize = value; }
        public int RendererIndex { get => rendererIndex; set => rendererIndex = value; }
        public bool AllowSameRoom { get => allowSameRoom; set => allowSameRoom = value; }
        public int SameRoomDepth { get => sameRoomDepth; set => sameRoomDepth = value; }
        /// <summary>Re-captures of self-joined rooms made so far (for tests).</summary>
        public int SameRoomRecaptures { get; private set; }

        /// <summary>Cubemaps currently held (for tests and the memory report).</summary>
        public int CubeCount => m_Cubes.Count;
        /// <summary>Total cubemap memory in bytes, mips included (capture depth is a pooled temporary).</summary>
        public long CubeBytes
        {
            get
            {
                long total = 0;
                foreach (Cube c in m_Cubes.Values)
                {
                    if (c.Texture == null) continue;
                    long face = (long)c.Texture.width * c.Texture.height * BytesPerPixel(c.Texture.graphicsFormat);
                    total += (c.Texture.useMipMap ? face * 4 / 3 : face) * 6;
                }
                return total;
            }
        }
        /// <summary>Cube captures done so far (for tests and the cost report).</summary>
        public int CaptureCount { get; private set; }
        /// <summary>Wall-clock milliseconds of the last capture (CPU side of the six-face render).</summary>
        public float LastCaptureMs { get; private set; }
        /// <summary>Whole-cube captures made in the frame a film became connected (for tests and the cost report).</summary>
        public int ImmediateCaptureCount { get; private set; }
        /// <summary>Single cube faces re-rendered because a movable body moved behind a film (tests, cost report).</summary>
        public int MotionFaceRenders { get; private set; }
        /// <summary>Partner socket whose cube the motion refresh last updated (null before any).</summary>
        public string LastMotionSocket { get; private set; }

        /// <summary>
        /// Most cube faces the motion refresh renders in one frame: every face the moving bodies cover. Not fewer: with a
        /// budget of two, a box across three faces was drawn torn along the face boundary (step 2 sequence shots).
        /// </summary>
        public const int MotionFaceBudget = 6;

        /// <summary>True when <paramref name="socketId"/>'s film currently shows its partner room.</summary>
        public bool HasViewFor(string socketId)
        {
            if (!m_BySocket.TryGetValue(socketId, out SocketEntry e) || e.Membrane == null || !e.Membrane.HasPropertyBlock()) return false;
            m_Block ??= new MaterialPropertyBlock();
            e.Membrane.GetPropertyBlock(m_Block);
            return m_Block.GetFloat(HasView) > 0.5f;
        }

        /// <summary>Command-line switch (builds, frame-time comparisons): no through-view, films stay plain.</summary>
        public const string DisableArgument = "-nothroughview";

        void Awake()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), DisableArgument) >= 0) enabled = false;
        }

        static int BytesPerPixel(GraphicsFormat f) => f == GraphicsFormat.R16G16B16A16_SFloat ? 8 : 4;

        void LateUpdate()
        {
            if (!m_Ready) Collect();
            if (mode == CaptureMode.RoomCentre) UpdateRoomCentre();
            else UpdatePartnerDoor();
        }

        // ------------------------------------------------------------------------------------------ Paper (unchanged)

        void UpdateRoomCentre()
        {
            bool dirty = false;
            foreach (SocketEntry s in m_Sockets)
            {
                string p = PartnerOf(s.Socket);
                if (!m_Partners.TryGetValue(s.Socket, out string old) || old != p) { m_Partners[s.Socket] = p; dirty = true; }
            }
            foreach (RoomShell room in m_Rooms)
            {
                var pose = new Pose(room.transform.position, room.transform.rotation);
                if (!m_Poses.TryGetValue(room, out Pose old) || old.position != pose.position || old.rotation != pose.rotation)
                {
                    bool settled = room.ActiveTransaction == null && room.ActiveScale == null;
                    if (settled) { m_Poses[room] = pose; ReleaseKey(room); dirty = true; }
                }
            }
            if (dirty) Apply();
        }

        /// <summary>Edit-mode entry (art capture): partners from the level's initial connections.</summary>
        public void RefreshInEditor(LevelLayout level)
        {
            Collect();
            m_Partners.Clear();
            foreach (ConnectionLayout c in level.connections)
            {
                m_Partners[c.a] = c.b;
                m_Partners[c.b] = c.a;
            }
            foreach (SocketEntry s in m_Sockets)
                if (!m_Partners.ContainsKey(s.Socket)) m_Partners[s.Socket] = null;
            if (mode == CaptureMode.RoomCentre)
            {
                Apply();
                return;
            }
            m_Wanted.Clear();
            foreach (SocketEntry s in m_Sockets)
                if (m_Partners[s.Socket] != null) m_Wanted.Add(m_Partners[s.Socket]);
            ApplyPartnerDoor(int.MaxValue);
        }

        string PartnerOf(string socket) => graph != null && graph.Graph != null ? graph.Graph.PartnerOf(socket) : null;

        void Collect()
        {
            m_Sockets.Clear();
            m_BySocket.Clear();
            m_Rooms.Clear();
            foreach (RoomShell room in FindObjectsByType<RoomShell>(FindObjectsSortMode.None))
            {
                Transform geometry = room.transform.Find(GreyboxRoomBuilder.GeometryName);
                bool any = false;
                foreach (DoorOpening door in room.Doors)
                {
                    Renderer r = geometry != null
                        ? geometry.Find(GreyboxRoomBuilder.MembranePrefix + door.socketId)?.GetComponent<Renderer>() : null;
                    if (r == null) continue;
                    var e = new SocketEntry { Socket = door.socketId, Room = room, T = door.socket, Membrane = r, LastMaterial = r.sharedMaterial };
                    m_Sockets.Add(e);
                    m_BySocket[door.socketId] = e;
                    any = true;
                }
                if (any) m_Rooms.Add(room);
            }
            m_StandingDoors.Clear();
            m_StandingDoors.AddRange(FindObjectsByType<StandingDoor>(FindObjectsSortMode.None));
            m_Bodies = FindObjectsByType<MovableBody>(FindObjectsSortMode.None);
            m_Player = FindAnyObjectByType<PlayerMotor>();
            m_Traversal = FindAnyObjectByType<DoorTraversalController>();
            m_Visibility = FindAnyObjectByType<RoomVisibility>();
            m_Ready = true;
        }

        void Apply()
        {
            m_Block ??= new MaterialPropertyBlock();
            foreach (SocketEntry s in m_Sockets)
            {
                m_Block.Clear();
                m_Partners.TryGetValue(s.Socket, out string partner);
                SocketEntry other = partner != null && m_BySocket.TryGetValue(partner, out SocketEntry o) ? o : null;
                if (other == null || other.Room == s.Room)
                {
                    m_Block.SetFloat(HasView, 0f);
                }
                else
                {
                    m_Block.SetTexture(ViewCube, CubeOf(other.Room));
                    SetPairData(s, other, other.Room.PivotWorld);
                    m_Block.SetFloat(HasView, 1f);
                }
                SetExtents(s);
                s.Membrane.SetPropertyBlock(m_Block);
            }
        }

        RenderTexture CubeOf(RoomShell room)
        {
            if (m_Cubes.TryGetValue(room, out Cube c) && c.Texture != null) return c.Texture;
            RenderTexture rt = NewCube(cubeSize, GraphicsFormat.R16G16B16A16_SFloat, depth: true, mips: false, $"ThroughView_{room.RoomId}");
            var hidden = new List<Renderer>();
            foreach (SocketEntry s in m_Sockets)
                if (s.Membrane.enabled) { s.Membrane.enabled = false; hidden.Add(s.Membrane); }
            m_CaptureRoom = room;
            Render(room.PivotWorld, rt);
            foreach (Renderer r in hidden) r.enabled = true;
            m_Cubes[room] = new Cube { Texture = rt, CapturePos = room.PivotWorld };
            return rt;
        }

        // ------------------------------------------------------------------------------------------ Art (partner door)

        void UpdatePartnerDoor()
        {
            bool dirty = false;
            m_NewlyOpen.Clear();
            foreach (SocketEntry s in m_Sockets)
            {
                string p = Traversable(s.Socket) ? PartnerOf(s.Socket) : null;
                if (!m_Partners.TryGetValue(s.Socket, out string old) || old != p)
                {
                    m_Partners[s.Socket] = p;
                    dirty = true;
                    if (p != null) m_NewlyOpen.Add(s);
                }
                // A film in a captured room changed look (CONNECT, power, forced-solid): that room's cubes are stale.
                Material m = s.Membrane.sharedMaterial;
                if (m != s.LastMaterial)
                {
                    s.LastMaterial = m;
                    MarkRoomDirty(s.Room);
                }
            }

            bool moving = false;
            foreach (RoomShell room in m_Rooms)
            {
                var pose = new Pose(room.transform.position, room.transform.rotation);
                // Ch5 §1.4: a scalable room's size is part of its pose (its films' cubes are re-captured after a SCALE).
                float scale = room.ScaleFactor;
                if (m_Poses.TryGetValue(room, out Pose old) && old.position == pose.position && old.rotation == pose.rotation
                    && (!room.IsScalable || (m_ScalesSeen.TryGetValue(room, out float seen) && seen == scale))) continue;
                if (room.IsBusy) { moving = true; continue; } // remaps follow below; capture on settle
                bool first = !m_Poses.ContainsKey(room);
                m_Poses[room] = pose;
                if (room.IsScalable) m_ScalesSeen[room] = scale;
                if (!first) MarkRoomDirty(room);
                dirty = true;
            }

            MarkMovingPlatforms();

            if (NullSpace.Core.GameClock.UnscaledTime >= m_NextBodyCheck)
            {
                m_NextBodyCheck = NullSpace.Core.GameClock.UnscaledTime + 0.25f;
                CheckBodies();
            }

            RoomShell playerRoom = ViewRoom != null ? ViewRoom : graph != null ? graph.PlayerRoom : null;
            if (playerRoom == null && m_LastPlayerRoom == null && m_Player != null && graph != null)
                playerRoom = graph.FindRoomContaining(m_Player.transform.position, 0.6f);
            if (playerRoom != null && playerRoom != m_LastPlayerRoom) { m_LastPlayerRoom = playerRoom; dirty = true; }
            int cuts = OpenCutsOf(m_LastPlayerRoom);
            if (cuts != m_LastCuts) { m_LastCuts = cuts; dirty = true; }

            if (dirty) ComputeWanted();
            bool transitioning = m_Traversal != null && m_Traversal.IsTransitioning;
            // A film that just became connected in the player's room: whole cube now (once), not over the next six frames.
            bool immediate = !transitioning && CaptureCount > 0 && CaptureNewlyOpen();
            bool pending = false;
            foreach (string w in m_Wanted) pending |= !Fresh(w);
            // Boxes moving behind the film the player is looking through: refresh just the faces they cover.
            if (!transitioning && !immediate) RefreshMoving(MotionFaceBudget);
            else TrackBodies();
            if (!dirty && !pending && !moving && !immediate && m_JobKey == null)
            {
                if (allowSameRoom && SameRoomRecaptures < sameRoomDepth && CaptureCount > 0 && MarkSelfJoinedStale())
                {
                    SameRoomRecaptures++;
                    ApplyPartnerDoor(int.MaxValue); // whole cubes at once: the depth builds up in a few frames
                }
                return;
            }
            // First pass renders everything wanted at once (level start, under the fade-in); later one face a frame
            // (none in a frame that already paid for an immediate capture).
            ApplyPartnerDoor(transitioning || immediate ? 0 : CaptureCount == 0 ? int.MaxValue : 1);
        }

        readonly HashSet<MovingPlatform> m_PlatformsMoving = new HashSet<MovingPlatform>();

        /// <summary>
        /// Ch7 slice fix (2026-12-08): a moving platform (a scenery flat flying in on a cue) keeps the cubes that capture
        /// its room stale while it moves and once more when it stops, so a film onto that room shows the flat travelling
        /// (re-captured one face a frame) and then its final place. Rooms without platforms are untouched.
        /// </summary>
        void MarkMovingPlatforms()
        {
            IReadOnlyList<MovingPlatform> all = MovingPlatform.All;
            for (int i = 0; i < all.Count; i++)
            {
                MovingPlatform p = all[i];
                if (p == null) continue;
                bool moving = p.IsMoving;
                if (!moving && !m_PlatformsMoving.Remove(p)) continue; // at rest, and was at rest
                if (moving) m_PlatformsMoving.Add(p);
                RoomShell room = p.GetComponentInParent<RoomShell>();
                if (room == null) continue;
                MarkRoomDirty(room);
                PlatformStaleMarks++;
            }
        }

        /// <summary>Frames in which a moving platform marked its room's cubes stale (for tests).</summary>
        public int PlatformStaleMarks { get; private set; }

        readonly List<SocketEntry> m_NewlyOpen = new List<SocketEntry>();
        readonly Dictionary<RoomShell, float> m_ScalesSeen = new Dictionary<RoomShell, float>();
        int m_LastCuts = -1;

        /// <summary>Open cut openings (real holes, no film) in <paramref name="room"/>'s walls.</summary>
        int OpenCutsOf(RoomShell room)
        {
            if (room == null || graph == null || graph.Graph == null) return 0;
            int n = 0;
            foreach (DoorOpening d in room.Doors) if (graph.Graph.IsCut(d.socketId)) n++;
            return n;
        }

        /// <summary>
        /// Captures, whole and now, the cube of one film of the player's room that became connected / passable this
        /// frame and has no cube to show yet. Returns true if it captured (that frame then renders nothing else).
        /// </summary>
        bool CaptureNewlyOpen()
        {
            // GO can connect the painted door while the player is still in
            // the wing. On entering the stage that film is already open, but
            // the six-face job may not yet have supplied its first view.
            // Let it use the same one-cube budget as a newly opened door.
            const string painting = "Socket_STAGE_Paint";
            if (m_LastPlayerRoom != null && m_LastPlayerRoom.RoomId == "Room_STAGE" &&
                graph != null && graph.Layout?.levelId == NullSpace.Core.OperaSanctuaryProgress.Opera &&
                m_Partners.TryGetValue(painting, out string landing) && landing != null &&
                (!m_Cubes.TryGetValue(landing, out Cube view) || view.Texture == null) &&
                m_BySocket.TryGetValue(painting, out var frame) && !m_NewlyOpen.Contains(frame))
                m_NewlyOpen.Insert(0, frame);

            foreach (SocketEntry s in m_NewlyOpen)
            {
                if (s.Room != m_LastPlayerRoom) continue;
                string p = m_Partners[s.Socket];
                if (!m_Wanted.Contains(p) || !m_BySocket.TryGetValue(p, out SocketEntry o) || o.Room == s.Room) continue;
                if (o.Room.IsBusy) continue; // never capture a room mid-turn / mid-scale
                if (m_Cubes.TryGetValue(p, out Cube c) && c.Texture != null) continue; // has a look to keep meanwhile
                if (m_JobKey == p) AbortJob();
                Capture(p);
                FrameTimeProbe.DoorCapture(p, 1, LastCaptureMs);
                ImmediateCaptureCount++;
                return true; // at most one whole cube a frame; any other falls back to one face a frame
            }
            return false;
        }

        // ------------------------------------------------------------------------------------------ moving bodies

        readonly Dictionary<MovableBody, Pose> m_BodyPoses = new Dictionary<MovableBody, Pose>();
        readonly Dictionary<MovableBody, Pose> m_BodyPosesNext = new Dictionary<MovableBody, Pose>();
        readonly List<Vector4> m_Movers = new List<Vector4>(); // centre (xyz) + radius (w), old and new place
        readonly Plane[] m_Frustum = new Plane[6];
        string m_MotionKey;
        int m_MotionMask, m_MotionCursor;

        /// <summary>
        /// Pose of every live movable body against last frame's; fills <see cref="m_Movers"/> with the bounding spheres of
        /// the old and new place of each one that moved. A body seen for the first time has not moved.
        /// </summary>
        void TrackBodies()
        {
            m_Movers.Clear();
            m_BodyPosesNext.Clear();
            IReadOnlyList<MovableBody> all = MovableBody.All;
            for (int i = 0; i < all.Count; i++)
            {
                MovableBody b = all[i];
                if (b == null) continue;
                Transform t = b.transform;
                var pose = new Pose(t.position, t.rotation);
                m_BodyPosesNext[b] = pose;
                if (!m_BodyPoses.TryGetValue(b, out Pose was) || (was.position == pose.position && was.rotation == pose.rotation))
                    continue;
                float r = b.Size * 0.8661f * Mathf.Max(t.lossyScale.x, Mathf.Max(t.lossyScale.y, t.lossyScale.z)) + 0.05f;
                m_Movers.Add(new Vector4(was.position.x, was.position.y, was.position.z, r));
                m_Movers.Add(new Vector4(pose.position.x, pose.position.y, pose.position.z, r));
            }
            m_BodyPoses.Clear();
            foreach (var pair in m_BodyPosesNext) m_BodyPoses[pair.Key] = pair.Value;
        }

        /// <summary>
        /// Re-renders, into the live cube of the nearest visible film of the player's room, the faces covered by bodies
        /// that moved in that film's partner room since last frame (at most <paramref name="budget"/> faces, normally all of them; any rest waits
        /// for the next frames). Faces of other cubes stay as they are until the body comes to rest (CheckBodies).
        /// </summary>
        void RefreshMoving(int budget)
        {
            TrackBodies();
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return; // -nographics
            int mask = 0;
            string key = m_Movers.Count > 0 ? MotionFocus(out mask) : null;
            if (key != null)
            {
                if (m_MotionKey != null && m_MotionKey != key && m_MotionMask != 0) MarkDirty(m_MotionKey);
                if (m_MotionKey != key) m_MotionMask = 0;
                m_MotionKey = key;
                m_MotionMask |= mask;
            }
            if (m_MotionKey == null || m_MotionMask == 0) return;
            if (!m_Cubes.TryGetValue(m_MotionKey, out Cube cube) || cube.Texture == null
                || !m_BySocket.TryGetValue(m_MotionKey, out SocketEntry partner) || partner.Room.IsBusy)
            {
                m_MotionKey = null;
                m_MotionMask = 0;
                return;
            }

            int render = 0;
            for (int i = 0; i < 6 && budget > 0; i++)
            {
                int face = (m_MotionCursor + i) % 6;
                if ((m_MotionMask & (1 << face)) == 0) continue;
                render |= 1 << face;
                budget--;
            }
            if (render == 0) return;
            m_MotionCursor = (m_MotionCursor + 1) % 6;
            m_MotionMask &= ~render;

            int size = cube.Texture.width;
            // Rendering into the running capture of the same cube keeps its already-rendered faces current too, so the
            // swap at its end does not bring back an older pose of the box.
            bool intoJob = m_JobKey == m_MotionKey && m_JobTemp != null && m_JobSize == size && m_JobPos == cube.CapturePos;
            RenderTexture temp = intoJob ? m_JobTemp : RenderTexture.GetTemporary(CaptureDescriptor(size, cube.Texture.graphicsFormat));
            bool was = partner.Membrane.enabled;
            partner.Membrane.enabled = false;
            m_CaptureRoom = partner.Room;
            m_CaptureSocket = m_MotionKey;
            Render(cube.CapturePos, temp, render, count: false);
            partner.Membrane.enabled = was;
            for (int face = 0; face < 6; face++)
            {
                if ((render & (1 << face)) == 0) continue;
                Graphics.CopyTexture(temp, face, 0, cube.Texture, face, 0);
                MotionFaceRenders++;
            }
            cube.Texture.GenerateMips();
            if (!intoJob) RenderTexture.ReleaseTemporary(temp);
            LastMotionSocket = m_MotionKey;
        }

        /// <summary>
        /// The partner socket of the nearest film of the player's room that the main camera can see, whose cube is
        /// current (captured from where it would be captured now) and whose partner room has a moving body; and the cube
        /// faces those bodies cover. Null if none.
        /// </summary>
        string MotionFocus(out int mask)
        {
            mask = 0;
            Camera cam = Camera.main;
            if (cam == null && m_Player != null) cam = m_Player.GetComponentInChildren<Camera>();
            if (cam == null || m_LastPlayerRoom == null) return null;
            GeometryUtility.CalculateFrustumPlanes(cam, m_Frustum);
            Vector3 eye = cam.transform.position;
            string best = null;
            float bestDistance = float.PositiveInfinity;
            foreach (SocketEntry s in m_Sockets)
            {
                if (s.Room != m_LastPlayerRoom || !s.Membrane.enabled) continue;
                m_Partners.TryGetValue(s.Socket, out string p);
                if (p == null || !m_BySocket.TryGetValue(p, out SocketEntry o) || o.Room == s.Room) continue;
                if (!m_Cubes.TryGetValue(p, out Cube c) || c.Texture == null || o.Room.IsBusy) continue;
                if (!GeometryUtility.TestPlanesAABB(m_Frustum, s.Membrane.bounds)) continue;
                int faces = 0;
                foreach (Vector4 m in m_Movers)
                    if (o.Room.Contains((Vector3)m, m.w)) faces |= FaceMask((Vector3)m - c.CapturePos, m.w);
                if (faces == 0) continue;
                if ((CapturePoint(o) - c.CapturePos).sqrMagnitude > 1e-6f) continue; // stale pose: the regular capture fixes it
                float distance = (s.Membrane.bounds.center - eye).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = p;
                mask = faces;
            }
            return best;
        }

        /// <summary>
        /// Cube faces (bit = <see cref="CubemapFace"/> index) whose 90-degree view pyramid from the capture point meets a
        /// sphere at <paramref name="d"/> (relative to the capture point) of radius <paramref name="r"/>. Conservative.
        /// </summary>
        public static int FaceMask(Vector3 d, float r)
        {
            if (d.sqrMagnitude <= r * r) return 63;
            float k = -r * 1.41421356f; // side planes (axis +- tangent) / sqrt(2), so the sphere's reach scales by sqrt(2)
            float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z);
            int mask = 0;
            if (d.x - ay >= k && d.x - az >= k) mask |= 1 << (int)CubemapFace.PositiveX;
            if (-d.x - ay >= k && -d.x - az >= k) mask |= 1 << (int)CubemapFace.NegativeX;
            if (d.y - ax >= k && d.y - az >= k) mask |= 1 << (int)CubemapFace.PositiveY;
            if (-d.y - ax >= k && -d.y - az >= k) mask |= 1 << (int)CubemapFace.NegativeY;
            if (d.z - ax >= k && d.z - ay >= k) mask |= 1 << (int)CubemapFace.PositiveZ;
            if (-d.z - ax >= k && -d.z - ay >= k) mask |= 1 << (int)CubemapFace.NegativeZ;
            return mask;
        }

        void MarkDirty(string partnerSocket)
        {
            if (m_Cubes.TryGetValue(partnerSocket, out Cube c)) c.Dirty = true;
        }

        bool Traversable(string socket) => graph != null && graph.Graph != null && !graph.Graph.IsSealed(socket)
                                           && graph.IsTraversable(socket);

        /// <summary>Partner sockets whose cubes the films of the player's room and its door neighbours need.</summary>
        void ComputeWanted()
        {
            m_Wanted.Clear();
            RoomShell here = m_LastPlayerRoom;
            if (here == null) return;
            var rooms = new HashSet<RoomShell> { here };
            foreach (SocketEntry s in m_Sockets)
            {
                if (s.Room != here) continue;
                m_Partners.TryGetValue(s.Socket, out string p);
                if (p != null && m_BySocket.TryGetValue(p, out SocketEntry o)) rooms.Add(o.Room);
            }
            // The aligned partition windows in boxes 01 and 02 frame the
            // connected door in 03. Capture its view even before entering 03.
            if (graph != null && graph.Layout?.levelId == NullSpace.Core.OperaSanctuaryProgress.Opera &&
                (here.RoomId == "Room_LOGE01" || here.RoomId == "Room_LOGE02") &&
                m_BySocket.TryGetValue("Socket_L03_N", out var acrossGlass))
                rooms.Add(acrossGlass.Room);
            // Rooms through an open cut (a real hole, no film; chapter 4 classrooms open onto the corridor) are seen
            // directly: their films need their views too, or they show the plain film until the player walks in.
            if (graph != null && graph.Graph != null)
                foreach (DoorOpening d in here.Doors)
                {
                    if (!graph.Graph.IsCut(d.socketId)) continue;
                    RoomShell other = graph.RoomOf(graph.Graph.CutPartnerOf(d.socketId));
                    if (other != null) rooms.Add(other);
                }
            foreach (SocketEntry s in m_Sockets)
            {
                if (!rooms.Contains(s.Room)) continue;
                m_Partners.TryGetValue(s.Socket, out string p);
                if (p != null && m_BySocket.TryGetValue(p, out SocketEntry o) && (o.Room != s.Room || allowSameRoom)) m_Wanted.Add(p);
            }
        }

        // At the inn entrance the courtyard is visible only through the gate. Make
        // that view immediately. Stagger the secondary views while the entrance fades
        // in, then let FilmGotView refresh the gate once with the completed courtyard.
        readonly Queue<string> m_Warmup = new Queue<string>();
        RoomShell m_Entrance;

        bool WarmNextDoor()
        {
            if (m_Entrance != m_LastPlayerRoom) m_Warmup.Clear();
            while (m_Warmup.Count != 0)
            {
                string p = m_Warmup.Dequeue();
                if (!m_Wanted.Contains(p) || Fresh(p) || m_BySocket[p].Room.IsBusy) continue;
                Capture(p);
                FrameTimeProbe.DoorCapture(p, 1, LastCaptureMs);
                return true;
            }
            return false;
        }

        void ApplyPartnerDoor(int captureBudget)
        {
            // Drop cubes no film needs any more.
            m_Scratch.Clear();
            foreach (object key in m_Cubes.Keys) if (!(key is string id) || !m_Wanted.Contains(id)) m_Scratch.Add(key);
            foreach (object key in m_Scratch) ReleaseKey(key);

            // A capture in progress is dropped if no film wants it any more or its room started turning.
            if (m_JobKey != null && (!m_Wanted.Contains(m_JobKey) || m_BySocket[m_JobKey].Room.IsBusy
                                     || m_JobSize != SizeFor(m_JobKey)))
                AbortJob();

            if (captureBudget == int.MaxValue)
            {
                AbortJob();
                int before = CaptureCount;
                double start = Time.realtimeSinceStartupAsDouble;
                bool spread = Application.isPlaying && before == 0 && gameObject.scene.name == "Level_C6_SnowInn"
                              && m_LastPlayerRoom != null && m_LastPlayerRoom.RoomId == "Room_GATE";
                if (spread) m_Entrance = m_LastPlayerRoom;
                foreach (string p in StaleInPriorityOrder())
                {
                    if (spread && SizeFor(p) < cubeSize) m_Warmup.Enqueue(p);
                    else Capture(p);
                }
                FrameTimeProbe.DoorCapture("initial", CaptureCount - before,
                    (Time.realtimeSinceStartupAsDouble - start) * 1000);
            }
            else if (captureBudget > 0 && !WarmNextDoor())
            {
                // In play: one cube face a frame (each face is one extra camera render), the finished cube swapped in
                // whole, so a film never shows half old, half new faces and no frame pays for six renders.
                if (m_JobKey == null)
                    foreach (string p in StaleInPriorityOrder()) { BeginJob(p); break; }
                if (m_JobKey != null) StepJob();
            }

            m_Block ??= new MaterialPropertyBlock();
            foreach (SocketEntry s in m_Sockets)
            {
                m_Block.Clear();
                m_Partners.TryGetValue(s.Socket, out string partner);
                SocketEntry other = partner != null && m_BySocket.TryGetValue(partner, out SocketEntry o) ? o : null;
                if (other != null && (other.Room != s.Room || allowSameRoom) && m_Cubes.TryGetValue(partner, out Cube cube) && cube.Texture != null)
                {
                    m_Block.SetTexture(ViewCube, cube.Texture);
                    SetPairData(s, other, cube.CapturePos);
                    m_Block.SetFloat(HasView, 1f);
                    DoorFrame frame = s.Room.GetDoorFrame(s.Socket);
                    // Outer face of the wall / slab in the membrane's object space (4 mm inside it, never poking out).
                    Transform mt = s.Membrane.transform;
                    Vector3 axis = mt.InverseTransformDirection(frame.Normal).normalized;
                    float offset = mt.InverseTransformVector(frame.Normal * Mathf.Max(0f, frame.Thickness * 0.5f - 0.004f)).magnitude;
                    float centre = Vector3.Dot(mt.InverseTransformPoint(frame.Center), axis);
                    m_Block.SetVector(Fold, new Vector4(axis.x, axis.y, axis.z, centre + offset));
                    // The vertex shader moves the film to the outer face, outside the mesh's bounds: widen the culling
                    // bounds to cover it, or a camera past the centre plane culls the film and sees outside.
                    var mf = s.Membrane.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        Bounds lb = mf.sharedMesh.bounds;
                        lb.Encapsulate(lb.center + axis * (centre + offset + 0.01f - Vector3.Dot(lb.center, axis)));
                        s.Membrane.localBounds = lb;
                    }
                    m_Block.SetVector(PlaneWS, new Vector4(frame.Normal.x, frame.Normal.y, frame.Normal.z,
                        -Vector3.Dot(frame.Normal, frame.Center)));
                }
                else
                {
                    m_Block.SetFloat(HasView, 0f);
                    s.Membrane.ResetLocalBounds();
                }
                SetExtents(s);
                s.Membrane.SetPropertyBlock(m_Block);
            }
        }

        /// <summary>
        /// Full <see cref="cubeSize"/> for the films of the player's room (one of them fills the screen at a crossing);
        /// half for the films one door away (seen small through windows, upgraded one cube a frame on entering).
        /// </summary>
        int SizeFor(string partnerSocket)
        {
            m_Partners.TryGetValue(partnerSocket, out string film);
            bool own = film != null && m_BySocket.TryGetValue(film, out SocketEntry e) && e.Room == m_LastPlayerRoom;
            return own ? cubeSize : Mathf.Max(128, cubeSize / 2);
        }

        bool Fresh(string partnerSocket) => m_Cubes.TryGetValue(partnerSocket, out Cube c) && c.Texture != null && !c.Dirty
                                            && c.Texture.width == SizeFor(partnerSocket);

        /// <summary>Stale wanted partner sockets: the player's own room's films first, then the neighbours'.</summary>
        IEnumerable<string> StaleInPriorityOrder()
        {
            for (int pass = 0; pass < 2; pass++)
                foreach (SocketEntry s in m_Sockets)
                {
                    if ((s.Room == m_LastPlayerRoom) != (pass == 0)) continue;
                    m_Partners.TryGetValue(s.Socket, out string p);
                    if (p == null || !m_Wanted.Contains(p) || Fresh(p)) continue;
                    if (m_BySocket[p].Room.IsBusy) continue; // never capture a room mid-turn
                    yield return p;
                }
        }

        string m_JobKey;
        int m_JobFace, m_JobSize;
        Vector3 m_JobPos;
        RenderTexture m_JobTemp;

        /// <summary>True while a cube is being captured face by face (for tests).</summary>
        public bool Capturing => m_JobKey != null;

        void BeginJob(string socketId)
        {
            m_JobKey = socketId;
            m_JobFace = 0;
            m_JobSize = SizeFor(socketId);
            m_JobPos = CapturePoint(m_BySocket[socketId]);
            m_JobTemp = RenderTexture.GetTemporary(CaptureDescriptor(m_JobSize, CubeFormat()));
            // A change during the capture marks the cube dirty again and is picked up by the next one.
            if (m_Cubes.TryGetValue(socketId, out Cube c)) c.Dirty = false;
            m_BodySignature[m_BySocket[socketId].Room] = BodySignature(m_BySocket[socketId].Room);
        }

        void StepJob()
        {
            SocketEntry s = m_BySocket[m_JobKey];
            bool was = s.Membrane.enabled;
            s.Membrane.enabled = false;
            m_CaptureRoom = s.Room;
            m_CaptureSocket = s.Socket;
            Render(m_JobPos, m_JobTemp, 1 << m_JobFace);
            s.Membrane.enabled = was;
            if (++m_JobFace < 6) return;
            bool first = !m_Cubes.TryGetValue(m_JobKey, out Cube had) || had.Texture == null;
            if (m_Cubes.TryGetValue(m_JobKey, out Cube old) && old.Texture != null && old.Texture.width != m_JobSize)
            {
                bool dirty = old.Dirty;
                ReleaseKey(m_JobKey);
                m_Cubes[m_JobKey] = new Cube { Dirty = dirty };
            }
            if (!m_Cubes.TryGetValue(m_JobKey, out Cube c)) m_Cubes[m_JobKey] = c = new Cube();
            if (c.Texture == null) c.Texture = NewCube(m_JobSize, m_JobTemp.graphicsFormat, depth: false, mips: true, $"ThroughView_{m_JobKey}");
            for (int face = 0; face < 6; face++) Graphics.CopyTexture(m_JobTemp, face, 0, c.Texture, face, 0);
            c.Texture.GenerateMips();
            c.CapturePos = m_JobPos;
            RenderTexture.ReleaseTemporary(m_JobTemp);
            m_JobTemp = null;
            string done = m_JobKey;
            m_JobKey = null;
            if (first) FilmGotView(done);
        }

        void AbortJob()
        {
            if (m_JobTemp != null) RenderTexture.ReleaseTemporary(m_JobTemp);
            m_JobTemp = null;
            m_JobKey = null;
        }

        static GraphicsFormat CubeFormat() =>
            SystemInfo.IsFormatSupported(GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormatUsage.Render)
                ? GraphicsFormat.B10G11R11_UFloatPack32 : GraphicsFormat.R16G16B16A16_SFloat;

        static RenderTextureDescriptor CaptureDescriptor(int size, GraphicsFormat format) =>
            new RenderTextureDescriptor(size, size, format, 24)
            {
                dimension = UnityEngine.Rendering.TextureDimension.Cube, useMipMap = false, autoGenerateMips = false, msaaSamples = 1,
            };

        void Capture(string socketId)
        {
            SocketEntry s = m_BySocket[socketId];
            Vector3 pos = CapturePoint(s);
            int size = SizeFor(socketId);
            bool first = !m_Cubes.TryGetValue(socketId, out Cube had) || had.Texture == null;
            if (m_Cubes.TryGetValue(socketId, out Cube old) && old.Texture != null && old.Texture.width != size) ReleaseKey(socketId);
            if (!m_Cubes.TryGetValue(socketId, out Cube c) || c.Texture == null)
            {
                c = new Cube { Texture = NewCube(size, CubeFormat(), depth: false, mips: true, $"ThroughView_{socketId}") };
                m_Cubes[socketId] = c;
            }
            c.CapturePos = pos;
            c.Dirty = false;

            // The capture's own film sits on the camera: hide it; the room's other films show as they are.
            bool was = s.Membrane.enabled;
            s.Membrane.enabled = false;
            RenderTexture temp = RenderTexture.GetTemporary(CaptureDescriptor(size, c.Texture.graphicsFormat));
            m_CaptureRoom = s.Room;
            m_CaptureSocket = s.Socket;
            Render(pos, temp);
            for (int face = 0; face < 6; face++) Graphics.CopyTexture(temp, face, 0, c.Texture, face, 0);
            c.Texture.GenerateMips();
            RenderTexture.ReleaseTemporary(temp);
            s.Membrane.enabled = was;
            m_BodySignature[s.Room] = BodySignature(s.Room);
            if (first) FilmGotView(socketId);
        }

        /// <summary>
        /// A film that had no view gets one (its partner's first cube): the cubes that capture the film's room were
        /// rendered with the plain film in it and are re-captured, so the view through one door shows the next door's
        /// view too (at a crossing the real room shows it; school stair landing, 2026-11-18 door shots).
        /// </summary>
        void FilmGotView(string partnerSocket)
        {
            foreach (SocketEntry film in m_Sockets)
                if (m_Partners.TryGetValue(film.Socket, out string p) && p == partnerSocket) MarkRoomDirty(film.Room);
        }

        /// <summary>
        /// Where the camera is when a seamless crossing lands on this door: its centre plane, on the opening's centre
        /// line, at eye height above the sill for a wall door (clamped inside the opening); the opening centre for a
        /// hatch.
        /// </summary>
        Vector3 CapturePoint(SocketEntry s)
        {
            DoorFrame f = s.Room.GetDoorFrame(s.Socket);
            if (f.Category != DoorCategory.Wall) return f.Center;
            float eye = m_Player != null && m_Player.Tuning != null ? m_Player.Tuning.eyeHeight : 1.65f;
            float top = 2f * f.VerticalHalfExtent - 0.1f;
            return f.LowestPoint - f.Gravity * Mathf.Clamp(eye, 0.1f, Mathf.Max(0.1f, top));
        }

        /// <summary>Marks the cubes of films whose partner is in the same room stale; false when there are none.</summary>
        bool MarkSelfJoinedStale()
        {
            bool any = false;
            foreach (SocketEntry s in m_Sockets)
            {
                if (!m_Partners.TryGetValue(s.Socket, out string p) || p == null || !m_BySocket.TryGetValue(p, out SocketEntry o)
                    || o.Room != s.Room || !m_Cubes.TryGetValue(p, out Cube c)) continue;
                c.Dirty = true;
                any = true;
            }
            return any;
        }

        void MarkRoomDirty(RoomShell room)
        {
            foreach (var pair in m_Cubes)
                if (pair.Key is string id && m_BySocket.TryGetValue(id, out SocketEntry e) && e.Room == room) pair.Value.Dirty = true;
        }

        /// <summary>Boxes that moved and came to rest (same signature on two checks 0.25 s apart) re-capture their room.</summary>
        void CheckBodies()
        {
            if (m_Bodies.Length == 0) return;
            foreach (RoomShell room in m_Rooms)
            {
                if (!m_BodySignature.TryGetValue(room, out Vector4 captured)) continue;
                Vector4 now = BodySignature(room);
                if ((now - captured).sqrMagnitude < 1e-4f) { m_PendingSignature.Remove(room); continue; }
                if (m_PendingSignature.TryGetValue(room, out Vector4 last) && (now - last).sqrMagnitude < 1e-4f)
                {
                    m_PendingSignature.Remove(room);
                    MarkRoomDirty(room);
                }
                else m_PendingSignature[room] = now;
            }
        }

        Vector4 BodySignature(RoomShell room)
        {
            Vector4 sum = Vector4.zero;
            foreach (MovableBody b in m_Bodies)
            {
                if (b == null || !room.Contains(b.transform.position, 0.3f)) continue;
                Vector3 p = b.transform.position;
                Quaternion q = b.transform.rotation;
                sum += new Vector4(p.x + q.x, p.y + q.y, p.z + q.z, 1f + q.w);
            }
            return sum;
        }

        // ------------------------------------------------------------------------------------------ shared

        void SetPairData(SocketEntry s, SocketEntry other, Vector3 capturePos)
        {
            Matrix4x4 remap = other.T.localToWorldMatrix * Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f)) *
                              s.T.worldToLocalMatrix;
            Bounds box = ViewBoxOf != null ? ViewBoxOf(other.Room) : RoomBox(other.Room);
            if (ViewGradeOf != null) m_Block.SetVector(ViewGrade, ViewGradeOf(other.Room));
            PairAppearance?.Invoke(s.Socket, other.Socket, m_Block);
            m_Block.SetMatrix(Remap, remap);
            m_Block.SetVector(BoxMin, box.min);
            m_Block.SetVector(BoxMax, box.max);
            m_Block.SetVector(CapturePos, capturePos);
        }

        void SetExtents(SocketEntry s)
        {
            var mf = s.Membrane.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) m_Block.SetVector(HalfExtents, mf.sharedMesh.bounds.extents);
        }

        static Bounds RoomBox(RoomShell room)
        {
            Vector3 size = room.transform.rotation * room.Size;
            return new Bounds(room.PivotWorld, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)));
        }

        static RenderTexture NewCube(int size, GraphicsFormat format, bool depth, bool mips, string name)
        {
            var rt = new RenderTexture(size, size, depth ? 24 : 0, format)
            {
                dimension = UnityEngine.Rendering.TextureDimension.Cube, useMipMap = mips, autoGenerateMips = false, name = name,
            };
            rt.Create();
            return rt;
        }

        /// <param name="count">False for the motion refresh's single faces: they are not cube captures (CaptureCount,
        /// LastCaptureMs) and must not change the first-pass test (CaptureCount == 0).</param>
        void Render(Vector3 position, RenderTexture target, int faceMask = 63, bool count = true)
        {
            if (m_Capture == null)
            {
                var go = new GameObject("ThroughViewCapture") { hideFlags = HideFlags.HideAndDontSave };
                m_Capture = go.AddComponent<Camera>();
                m_Capture.enabled = false;
                m_Capture.nearClipPlane = 0.05f;
                m_Capture.farClipPlane = 500f;
                m_Capture.clearFlags = CameraClearFlags.Skybox;
                if (rendererIndex >= 0) m_Capture.GetUniversalAdditionalCameraData().SetRenderer(rendererIndex);
            }
            Camera main = Camera.main;
            if (main != null)
            {
                m_Capture.cullingMask = main.cullingMask;
                m_Capture.backgroundColor = main.backgroundColor;
                m_Capture.clearFlags = main.clearFlags == CameraClearFlags.SolidColor ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
            }
            m_Capture.allowHDR = true;
            m_Capture.transform.position = position;
            float start = Time.realtimeSinceStartup;
            RoomShell room = m_CaptureRoom;
            m_CaptureRoom = null;
            string socket = m_CaptureSocket;
            m_CaptureSocket = null;
            bool films = SetStandingFilms(position, socket);
            bool shown = m_Visibility != null && room != null && m_Visibility.ShowForCapture(room.RoomId);
            CaptureStarting?.Invoke(room, position);
            try { m_Capture.RenderToCubemap(target, faceMask); }
            finally
            {
                CaptureEnded?.Invoke(room);
                if (shown) m_Visibility.EndCapture();
                if (films) RestoreStandingFilms();
            }
            if (!count) return;
            LastCaptureMs = (Time.realtimeSinceStartup - start) * 1000f;
            CaptureCount++;
        }

        /// <summary>
        /// Ch6 §3.4 (Issue #63): a standing door's two films stand back to back on its plane, and
        /// <see cref="StandingDoor"/> switches them for the player camera only (the face toward that camera). A
        /// PartnerDoor capture sets them for its own eye instead: at the door it is captured at (<paramref name="socket"/>
        /// is one of its faces) neither film shows — the camera is on their plane and the other face's film, folded to
        /// its outer face 0.1 m in front of the camera, would fill the view, so the way back through the partner showed
        /// the other face's destination; at any other standing door only the face toward the capture point shows. False
        /// (nothing changed) without standing doors or outside a PartnerDoor capture.
        /// </summary>
        bool SetStandingFilms(Vector3 eye, string socket)
        {
            if (socket == null || m_StandingDoors.Count == 0) return false;
            m_FilmRestore.Clear();
            foreach (StandingDoor door in m_StandingDoors)
            {
                if (door == null) continue;
                bool here = socket == door.FrontSocketId || socket == door.BackSocketId;
                StandingDoorFace side = StandingDoorSide.Of(door.Plane.SignedDistance(eye));
                SetFilm(door.FrontSocketId, !here && side == StandingDoorFace.Front);
                SetFilm(door.BackSocketId, !here && side == StandingDoorFace.Back);
            }
            return true;
        }

        void SetFilm(string socket, bool on)
        {
            if (socket == null || !m_BySocket.TryGetValue(socket, out SocketEntry e) || e.Membrane == null) return;
            m_FilmRestore.Add((e.Membrane, e.Membrane.enabled));
            e.Membrane.enabled = on;
        }

        void RestoreStandingFilms()
        {
            for (int i = m_FilmRestore.Count - 1; i >= 0; i--) m_FilmRestore[i].film.enabled = m_FilmRestore[i].was;
            m_FilmRestore.Clear();
        }

        void ReleaseKey(object key)
        {
            if (m_Cubes.TryGetValue(key, out Cube c) && c.Texture != null)
            {
                c.Texture.Release();
                Destroy(c.Texture);
            }
            m_Cubes.Remove(key);
        }

        void OnDestroy()
        {
            AbortJob();
            foreach (Cube c in m_Cubes.Values)
                if (c.Texture != null) { c.Texture.Release(); DestroyImmediate(c.Texture); }
            m_Cubes.Clear();
            if (m_Capture != null) DestroyImmediate(m_Capture.gameObject);
        }
    }
}
