using System.Collections.Generic;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Through-view for connected membranes in levels with compiled paper rooms (presentation only, reads gameplay
    /// state, never changes it). Each partner room is captured once into a cubemap from its centre (membranes hidden
    /// during the capture); every open membrane gets, via MaterialPropertyBlock, the partner's cubemap, its box and
    /// the door-pair remap (this socket -> partner socket, 180 deg flip) for SHD_PaperMembraneView.
    /// Refresh: at start, when a partner changes (CONNECT, Reset) and when a room's pose changes (ROTATE).
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class MembraneThroughView : MonoBehaviour
    {
        public const string ObjectName = "MembraneThroughView";
        [SerializeField] int cubeSize = 256;
        [SerializeField] RoomGraphManager graph;

        readonly Dictionary<RoomShell, RenderTexture> m_Cubes = new Dictionary<RoomShell, RenderTexture>();
        readonly Dictionary<RoomShell, Pose> m_Poses = new Dictionary<RoomShell, Pose>();
        readonly Dictionary<string, string> m_Partners = new Dictionary<string, string>();
        readonly List<(string socket, RoomShell room, Transform t, Renderer membrane)> m_Sockets =
            new List<(string, RoomShell, Transform, Renderer)>();
        MaterialPropertyBlock m_Block;
        Camera m_Capture;
        bool m_Ready;

        static readonly int ViewCube = Shader.PropertyToID("_ViewCube"), Remap = Shader.PropertyToID("_Remap"),
            BoxMin = Shader.PropertyToID("_BoxMin"), BoxMax = Shader.PropertyToID("_BoxMax"),
            CapturePos = Shader.PropertyToID("_CapturePos"), HasView = Shader.PropertyToID("_HasView"),
            HalfExtents = Shader.PropertyToID("_HalfExtents");

        public RoomGraphManager Graph { get => graph; set => graph = value; }

        void LateUpdate()
        {
            if (!m_Ready) Collect();
            bool dirty = false;
            foreach (var (socket, _, _, _) in m_Sockets)
            {
                string p = PartnerOf(socket);
                if (!m_Partners.TryGetValue(socket, out string old) || old != p) { m_Partners[socket] = p; dirty = true; }
            }
            foreach (RoomShell room in RoomsOf())
            {
                var pose = new Pose(room.transform.position, room.transform.rotation);
                if (!m_Poses.TryGetValue(room, out Pose old) || old.position != pose.position || old.rotation != pose.rotation)
                {
                    bool settled = room.ActiveTransaction == null;
                    if (settled) { m_Poses[room] = pose; Release(room); dirty = true; }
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
            foreach (var (socket, _, _, _) in m_Sockets)
                if (!m_Partners.ContainsKey(socket)) m_Partners[socket] = null;
            Apply();
        }

        string PartnerOf(string socket) => graph != null && graph.Graph != null ? graph.Graph.PartnerOf(socket) : null;

        IEnumerable<RoomShell> RoomsOf()
        {
            var seen = new HashSet<RoomShell>();
            foreach (var s in m_Sockets) if (seen.Add(s.room)) yield return s.room;
        }

        void Collect()
        {
            m_Sockets.Clear();
            foreach (RoomShell room in FindObjectsByType<RoomShell>(FindObjectsSortMode.None))
            {
                Transform geometry = room.transform.Find(GreyboxRoomBuilder.GeometryName);
                foreach (DoorOpening door in room.Doors)
                {
                    Renderer r = geometry != null
                        ? geometry.Find(GreyboxRoomBuilder.MembranePrefix + door.socketId)?.GetComponent<Renderer>() : null;
                    if (r != null) m_Sockets.Add((door.socketId, room, door.socket, r));
                }
            }
            m_Ready = true;
        }

        void Apply()
        {
            m_Block ??= new MaterialPropertyBlock();
            foreach (var (socket, room, t, membrane) in m_Sockets)
            {
                m_Block.Clear();
                m_Partners.TryGetValue(socket, out string partner);
                var other = partner != null ? m_Sockets.Find(s => s.socket == partner) : default;
                if (partner == null || other.room == null || other.room == room)
                {
                    m_Block.SetFloat(HasView, 0f);
                }
                else
                {
                    RenderTexture cube = CubeOf(other.room);
                    Matrix4x4 remap = other.t.localToWorldMatrix * Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f)) *
                                      t.worldToLocalMatrix;
                    Bounds box = RoomBox(other.room);
                    m_Block.SetTexture(ViewCube, cube);
                    m_Block.SetMatrix(Remap, remap);
                    m_Block.SetVector(BoxMin, box.min);
                    m_Block.SetVector(BoxMax, box.max);
                    m_Block.SetVector(CapturePos, other.room.PivotWorld);
                    m_Block.SetFloat(HasView, 1f);
                }
                var mf = membrane.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) m_Block.SetVector(HalfExtents, mf.sharedMesh.bounds.extents);
                membrane.SetPropertyBlock(m_Block);
            }
        }

        static Bounds RoomBox(RoomShell room)
        {
            Vector3 size = room.transform.rotation * room.Size;
            return new Bounds(room.PivotWorld, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)));
        }

        RenderTexture CubeOf(RoomShell room)
        {
            if (m_Cubes.TryGetValue(room, out RenderTexture rt) && rt != null) return rt;
            rt = new RenderTexture(cubeSize, cubeSize, 24, RenderTextureFormat.ARGBHalf)
            {
                dimension = UnityEngine.Rendering.TextureDimension.Cube, useMipMap = false, name = $"ThroughView_{room.RoomId}",
            };
            rt.Create();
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
            if (main != null) m_Capture.cullingMask = main.cullingMask;
            m_Capture.transform.position = room.PivotWorld;
            var hidden = new List<Renderer>();
            foreach (var s in m_Sockets)
                if (s.membrane.enabled) { s.membrane.enabled = false; hidden.Add(s.membrane); }
            m_Capture.RenderToCubemap(rt, 63);
            foreach (Renderer r in hidden) r.enabled = true;
            m_Cubes[room] = rt;
            return rt;
        }

        void Release(RoomShell room)
        {
            if (m_Cubes.TryGetValue(room, out RenderTexture rt) && rt != null) rt.Release();
            m_Cubes.Remove(room);
        }

        void OnDestroy()
        {
            foreach (RenderTexture rt in m_Cubes.Values) if (rt != null) rt.Release();
            if (m_Capture != null) DestroyImmediate(m_Capture.gameObject);
        }
    }
}
