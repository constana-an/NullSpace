using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch6 §3.4 one free-standing two-faced door at runtime (generated under the room's <c>InteractionPoints</c>; the
    /// transform sits at the sill midpoint, forward = +facing = towards the front side). The two faces are ordinary
    /// sockets (traversal, CONNECT, membranes, Reset are all the usual code); this component only keeps the player from
    /// colliding with the face on the other side:
    /// <list type="bullet">
    /// <item>It tracks which side the player is on (<see cref="StandingDoorSide"/>; an arrival through a face sets it).</item>
    /// <item>Before <see cref="PlayerMotor"/> steps (execution order −50), the far face's membrane collider is enabled only
    /// while the near face is solid as well (<see cref="StandingDoorSide.FarColliderEnabled"/>): walking into an open near
    /// face, the capsule's front half reaches past the centre plane before the centre crosses it, and must not meet the
    /// far film. <see cref="RoomGraphManager"/> still owns the colliders' active state (open = inactive); this only
    /// switches <see cref="Collider.enabled"/>, so both rules compose. <c>PlayerMotor</c> is not changed.</item>
    /// <item>Each film is drawn only for a player camera on its own side (SHD_MembraneView folds a film onto the far
    /// surface of its wall, so back-to-back films would otherwise both show from either side).</item>
    /// </list>
    /// Boxes never collide with the films (the colliders follow the <b>player's</b> side): <c>ObjectTraversal</c> keeps them on
    /// their own side by geometry (W3b), finding the doors through <see cref="All"/>.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class StandingDoor : MonoBehaviour
    {
        [SerializeField] string doorId;
        [SerializeField] string frontSocketId;
        [SerializeField] string backSocketId;
        [SerializeField] Collider frontCollider;
        [SerializeField] Collider backCollider;
        [SerializeField] Renderer frontFilm;
        [SerializeField] Renderer backFilm;
        [SerializeField] RoomGraphManager graph;
        [SerializeField] PlayerMotor player;
        [SerializeField] DoorTraversalController traversal;

        public string DoorId => doorId;
        public string FrontSocketId => frontSocketId;
        public string BackSocketId => backSocketId;
        public Collider FrontCollider => frontCollider;
        public Collider BackCollider => backCollider;

        /// <summary>The side the player is on (updated every frame before the motor).</summary>
        public StandingDoorFace PlayerSide { get; private set; }
        /// <summary>The side the player camera was on at its last render.</summary>
        public StandingDoorFace CameraSide { get; private set; }

        static readonly List<StandingDoor> s_All = new List<StandingDoor>();
        /// <summary>Every live standing door (empty in levels without any).</summary>
        public static IReadOnlyList<StandingDoor> All => s_All;

        /// <summary>The room the door stands in.</summary>
        public RoomShell Room => m_Room != null ? m_Room : m_Room = GetComponentInParent<RoomShell>();
        RoomShell m_Room;

        public string SocketOf(StandingDoorFace face) => face == StandingDoorFace.Front ? frontSocketId : backSocketId;

        /// <summary>The standing door <paramref name="socketId"/> is a face of (false for every ordinary door).</summary>
        public static bool TryFind(string socketId, out StandingDoor door, out StandingDoorFace face)
        {
            foreach (StandingDoor d in s_All)
            {
                if (d == null || (d.frontSocketId != socketId && d.backSocketId != socketId)) continue;
                door = d;
                face = d.frontSocketId == socketId ? StandingDoorFace.Front : StandingDoorFace.Back;
                return true;
            }
            door = null;
            face = default;
            return false;
        }

        /// <summary><paramref name="collider"/> is one of the films of a standing door.</summary>
        public static bool IsFilm(Collider collider)
        {
            foreach (StandingDoor d in s_All)
                if (d != null && (d.frontCollider == collider || d.backCollider == collider)) return true;
            return false;
        }

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        Camera m_PlayerCamera;
        bool m_Started;

        public void Configure(string id, string front, string back, Collider frontMembrane, Collider backMembrane,
            Renderer frontRenderer, Renderer backRenderer)
        {
            doorId = id;
            frontSocketId = front;
            backSocketId = back;
            frontCollider = frontMembrane;
            backCollider = backMembrane;
            frontFilm = frontRenderer;
            backFilm = backRenderer;
        }

        /// <summary>The door plane in world space (the room never rotates or scales, §3.3).</summary>
        public StandingDoorPlane Plane => new StandingDoorPlane(transform.position, transform.forward, transform.up,
            StandingDoorLayout.Opening, StandingDoorLayout.Opening);

        void Start()
        {
            if (graph == null) graph = FindAnyObjectByType<RoomGraphManager>();
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();
            if (traversal == null) traversal = FindAnyObjectByType<DoorTraversalController>();
            if (traversal != null) traversal.Traversed += OnTraversed;
            if (player != null)
            {
                PlayerSide = StandingDoorSide.Of(Plane.SignedDistance(player.transform.position));
                PlayerCamera pc = player.GetComponentInChildren<PlayerCamera>(true);
                m_PlayerCamera = pc != null ? pc.GetComponent<Camera>() : null;
            }
            CameraSide = PlayerSide;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            m_Started = true;
            Apply();
        }

        void OnDestroy()
        {
            if (traversal != null) traversal.Traversed -= OnTraversed;
            if (m_Started) RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        }

        void OnTraversed(string source, string target, TraversalResult result)
        {
            // Out of a face = on that face's side (the rigid map leaves the body right next to the plane).
            if (target == frontSocketId) PlayerSide = StandingDoorSide.ArrivalSide(StandingDoorFace.Front);
            else if (target == backSocketId) PlayerSide = StandingDoorSide.ArrivalSide(StandingDoorFace.Back);
            else return;
            Apply();
        }

        void Update()
        {
            if (player == null) return;
            PlayerSide = StandingDoorSide.Update(PlayerSide, player.transform.position, Plane, player.Tuning.radius);
            Apply();
        }

        /// <summary>Applies the collider rule for the current <see cref="PlayerSide"/> (also called by tests).</summary>
        public void Apply()
        {
            if (graph == null || graph.Graph == null) return;
            bool front = PlayerSide == StandingDoorFace.Front;
            string near = front ? frontSocketId : backSocketId;
            Collider nearCollider = front ? frontCollider : backCollider, farCollider = front ? backCollider : frontCollider;
            if (nearCollider != null) nearCollider.enabled = true;
            if (farCollider != null) farCollider.enabled = StandingDoorSide.FarColliderEnabled(graph.IsMembraneSolid(near));
        }

        /// <summary>True if the far face's membrane collider currently blocks the player.</summary>
        public bool FarColliderBlocks
        {
            get
            {
                Collider far = PlayerSide == StandingDoorFace.Front ? backCollider : frontCollider;
                return far != null && far.enabled && far.gameObject.activeInHierarchy;
            }
        }

        void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam == null || cam != m_PlayerCamera) return;
            float d = Plane.SignedDistance(cam.transform.position);
            if (Mathf.Abs(d) > 1e-3f) CameraSide = StandingDoorSide.Of(d);
            if (frontFilm != null) frontFilm.enabled = CameraSide == StandingDoorFace.Front;
            if (backFilm != null) backFilm.enabled = CameraSide == StandingDoorFace.Back;
        }
    }
}
