using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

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
    /// at level start (under the fade-in), afterwards one cube face per frame with the finished cube swapped in whole, so
    /// no frame pays for more than one extra camera render. Also refreshed when a captured room's films change look (CONNECT, power, forced-solid), when its
    /// pose settles, and when the movable boxes in it come to rest somewhere else. While a room rotates, its films'
    /// remaps follow it every frame. Each film also gets its fold data (outer face) and centre plane for the shader.</para>
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class MembraneThroughView : MonoBehaviour
    {
        public enum CaptureMode { RoomCentre, PartnerDoor }

        public const string ObjectName = "MembraneThroughView";
        [SerializeField] int cubeSize = 256;
        [SerializeField] RoomGraphManager graph;
        [SerializeField] CaptureMode mode = CaptureMode.RoomCentre;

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
        RoomShell m_LastPlayerRoom;
        float m_NextBodyCheck;
        bool m_Ready;

        static readonly int ViewCube = Shader.PropertyToID("_ViewCube"), Remap = Shader.PropertyToID("_Remap"),
            BoxMin = Shader.PropertyToID("_BoxMin"), BoxMax = Shader.PropertyToID("_BoxMax"),
            CapturePos = Shader.PropertyToID("_CapturePos"), HasView = Shader.PropertyToID("_HasView"),
            HalfExtents = Shader.PropertyToID("_HalfExtents"), Fold = Shader.PropertyToID("_Fold"),
            PlaneWS = Shader.PropertyToID("_PlaneWS");

        public RoomGraphManager Graph { get => graph; set => graph = value; }
        public CaptureMode Mode { get => mode; set => mode = value; }
        public int CubeSize { get => cubeSize; set => cubeSize = value; }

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

        /// <summary>True when <paramref name="socketId"/>'s film currently shows its partner room.</summary>
        public bool HasViewFor(string socketId)
        {
            if (!m_BySocket.TryGetValue(socketId, out SocketEntry e) || e.Membrane == null || !e.Membrane.HasPropertyBlock()) return false;
            m_Block ??= new MaterialPropertyBlock();
            e.Membrane.GetPropertyBlock(m_Block);
            return m_Block.GetFloat(HasView) > 0.5f;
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
                    bool settled = room.ActiveTransaction == null;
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
            m_Bodies = FindObjectsByType<MovableBody>(FindObjectsSortMode.None);
            m_Player = FindAnyObjectByType<PlayerMotor>();
            m_Traversal = FindAnyObjectByType<DoorTraversalController>();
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
            Render(room.PivotWorld, rt);
            foreach (Renderer r in hidden) r.enabled = true;
            m_Cubes[room] = new Cube { Texture = rt, CapturePos = room.PivotWorld };
            return rt;
        }

        // ------------------------------------------------------------------------------------------ Art (partner door)

        void UpdatePartnerDoor()
        {
            bool dirty = false;
            foreach (SocketEntry s in m_Sockets)
            {
                string p = Traversable(s.Socket) ? PartnerOf(s.Socket) : null;
                if (!m_Partners.TryGetValue(s.Socket, out string old) || old != p) { m_Partners[s.Socket] = p; dirty = true; }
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
                if (m_Poses.TryGetValue(room, out Pose old) && old.position == pose.position && old.rotation == pose.rotation) continue;
                if (room.ActiveTransaction != null) { moving = true; continue; } // remaps follow below; capture on settle
                bool first = !m_Poses.ContainsKey(room);
                m_Poses[room] = pose;
                if (!first) MarkRoomDirty(room);
                dirty = true;
            }

            if (NullSpace.Core.GameClock.UnscaledTime >= m_NextBodyCheck)
            {
                m_NextBodyCheck = NullSpace.Core.GameClock.UnscaledTime + 0.25f;
                CheckBodies();
            }

            RoomShell playerRoom = graph != null ? graph.PlayerRoom : null;
            if (playerRoom == null && m_LastPlayerRoom == null && m_Player != null && graph != null)
                playerRoom = graph.FindRoomContaining(m_Player.transform.position, 0.6f);
            if (playerRoom != null && playerRoom != m_LastPlayerRoom) { m_LastPlayerRoom = playerRoom; dirty = true; }

            if (dirty) ComputeWanted();
            bool pending = false;
            foreach (string w in m_Wanted) pending |= !Fresh(w);
            if (!dirty && !pending && !moving && m_JobKey == null) return;
            // First pass renders everything wanted at once (level start, under the fade-in); later one face a frame.
            bool transitioning = m_Traversal != null && m_Traversal.IsTransitioning;
            ApplyPartnerDoor(transitioning ? 0 : CaptureCount == 0 ? int.MaxValue : 1);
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
            foreach (SocketEntry s in m_Sockets)
            {
                if (!rooms.Contains(s.Room)) continue;
                m_Partners.TryGetValue(s.Socket, out string p);
                if (p != null && m_BySocket.TryGetValue(p, out SocketEntry o) && o.Room != s.Room) m_Wanted.Add(p);
            }
        }

        void ApplyPartnerDoor(int captureBudget)
        {
            // Drop cubes no film needs any more.
            m_Scratch.Clear();
            foreach (object key in m_Cubes.Keys) if (!(key is string id) || !m_Wanted.Contains(id)) m_Scratch.Add(key);
            foreach (object key in m_Scratch) ReleaseKey(key);

            // A capture in progress is dropped if no film wants it any more or its room started turning.
            if (m_JobKey != null && (!m_Wanted.Contains(m_JobKey) || m_BySocket[m_JobKey].Room.ActiveTransaction != null
                                     || m_JobSize != SizeFor(m_JobKey)))
                AbortJob();

            if (captureBudget == int.MaxValue)
            {
                // Level start (under the fade-in) / editor capture: everything now, six faces at a time.
                AbortJob();
                foreach (string p in StaleInPriorityOrder()) Capture(p);
            }
            else if (captureBudget > 0)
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
                if (other != null && other.Room != s.Room && m_Cubes.TryGetValue(partner, out Cube cube) && cube.Texture != null)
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
                    if (m_BySocket[p].Room.ActiveTransaction != null) continue; // never capture a room mid-turn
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
            Render(m_JobPos, m_JobTemp, 1 << m_JobFace);
            s.Membrane.enabled = was;
            if (++m_JobFace < 6) return;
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
            m_JobKey = null;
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
            Render(pos, temp);
            for (int face = 0; face < 6; face++) Graphics.CopyTexture(temp, face, 0, c.Texture, face, 0);
            c.Texture.GenerateMips();
            RenderTexture.ReleaseTemporary(temp);
            s.Membrane.enabled = was;
            m_BodySignature[s.Room] = BodySignature(s.Room);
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
            Bounds box = RoomBox(other.Room);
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

        void Render(Vector3 position, RenderTexture target, int faceMask = 63)
        {
            if (m_Capture == null)
            {
                var go = new GameObject("ThroughViewCapture") { hideFlags = HideFlags.HideAndDontSave };
                m_Capture = go.AddComponent<Camera>();
                m_Capture.enabled = false;
                m_Capture.nearClipPlane = 0.05f;
                m_Capture.farClipPlane = 500f;
                m_Capture.clearFlags = CameraClearFlags.Skybox;
            }
            Camera main = Camera.main;
            if (main != null)
            {
                m_Capture.cullingMask = main.cullingMask;
                m_Capture.backgroundColor = main.backgroundColor;
            }
            m_Capture.allowHDR = true;
            m_Capture.transform.position = position;
            float start = Time.realtimeSinceStartup;
            m_Capture.RenderToCubemap(target, faceMask);
            LastCaptureMs = (Time.realtimeSinceStartup - start) * 1000f;
            CaptureCount++;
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
