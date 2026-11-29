using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 look pass (E3 to E4): while a box straddles an open door, the part past the door plane shows in the far
    /// room's light: on the near side through the opening (over the film), on the far side at the rigid door map's pose.
    /// After the crossing the door's bevel light sweeps over the box once. Draws only; reads the same door test as
    /// <see cref="ObjectTraversal"/> and never moves the box. No collider.
    /// </summary>
    [RequireComponent(typeof(MovableBody))]
    [DefaultExecutionOrder(60)] // after movable bodies (10) and traversal (50)
    public sealed class BoulleeBoxPassage : MonoBehaviour
    {
        public const float SweepSeconds = 0.7f;
        static readonly int PlaneId = Shader.PropertyToID("_Plane"), DoorCId = Shader.PropertyToID("_DoorC"),
            DoorRId = Shader.PropertyToID("_DoorR"), DoorUId = Shader.PropertyToID("_DoorU"),
            LampDirId = Shader.PropertyToID("_LampDir"), BandId = Shader.PropertyToID("_Band");

        [SerializeField] Renderer near;    // at the box's own pose, seen through the opening
        [SerializeField] Renderer far;     // at the mapped pose in the far room
        [SerializeField] Renderer sweep;   // at the box's own pose, additive

        MaterialPropertyBlock m_Block;
        MovableBody m_Body;
        float m_SweepTime = -1f;
        Vector3 m_SweepNormal;

        /// <summary>The box straddles an open door right now.</summary>
        public bool IsStraddling { get; private set; }
        public bool IsSweeping => m_SweepTime >= 0f;

        public void Configure(Renderer nearPart, Renderer farPart, Renderer sweepPart)
        {
            near = nearPart;
            far = farPart;
            sweep = sweepPart;
        }

        /// <summary>The box (centre before the door plane by <paramref name="signed"/> &lt; 0) reaches past the plane.</summary>
        public static bool Straddles(float signed, float half) => signed < 0f && signed > -half;

        void OnEnable()
        {
            m_Body = GetComponent<MovableBody>();
            m_Block ??= new MaterialPropertyBlock();
            ObjectTraversal.Traversed += OnTraversed;
            Hide();
        }

        void OnDisable()
        {
            ObjectTraversal.Traversed -= OnTraversed;
            m_SweepTime = -1f;
            Hide();
        }

        void Hide()
        {
            IsStraddling = false;
            if (near != null) near.enabled = false;
            if (far != null) far.enabled = false;
            if (sweep != null) sweep.enabled = false;
        }

        void OnTraversed(MovableBody body, string source, string target)
        {
            if (body != m_Body || m_Body.Graph == null) return;
            RoomShell room = m_Body.Graph.RoomOf(target);
            if (room == null) return;
            m_SweepNormal = -room.GetDoorFrame(target).Normal; // into the far room
            m_SweepTime = 0f;
        }

        void Update()
        {
            IsStraddling = false;
            RoomShell room = m_Body.Room;
            if (room != null && m_Body.Graph != null && m_Body.Graph.Graph != null)
                foreach (DoorOpening door in room.Doors)
                    if (TryShow(room, door)) break;
            if (near != null) near.enabled = IsStraddling;
            if (far != null) far.enabled = IsStraddling;
            UpdateSweep();
        }

        bool TryShow(RoomShell room, DoorOpening door)
        {
            RoomGraph graph = m_Body.Graph.Graph;
            if (door.socket == null || graph.IsPhysical(door.socketId) || !m_Body.Traversal.IsOpen(door.socketId)) return false;
            DoorFrame frame = room.GetDoorFrame(door.socketId);
            Vector3 centre = transform.position;
            float half = m_Body.Size * 0.5f;
            if (!Straddles(Vector3.Dot(centre - frame.Center, frame.Normal), half)
                || !ObjectTraversal.Fits(frame, centre, m_Body.Size)) return false;
            string partner = graph.PartnerOf(door.socketId);
            RoomShell farRoom = m_Body.Graph.RoomOf(partner);
            if (farRoom == null) return false;
            DoorFrame target = farRoom.GetDoorFrame(partner);
            IsStraddling = true;

            Quaternion map = DoorTraversalSolver.RigidRotation(frame, target);
            Vector3 farCentre = DoorTraversalSolver.RigidPoint(frame, target, centre);
            Vector3 toLamp = (farRoom.PivotWorld + target.Up * (target.Height * 0.5f) - farCentre).normalized;
            if (far != null)
            {
                far.transform.SetPositionAndRotation(farCentre, map * transform.rotation);
                Apply(far, target, -target.Normal, toLamp);
            }
            if (near != null) Apply(near, frame, frame.Normal, Quaternion.Inverse(map) * toLamp);
            return true;
        }

        void Apply(Renderer r, in DoorFrame frame, Vector3 keep, Vector3 toLamp)
        {
            m_Block.Clear();
            m_Block.SetVector(PlaneId, new Vector4(keep.x, keep.y, keep.z, Vector3.Dot(keep, frame.Center)));
            m_Block.SetVector(DoorCId, frame.Center);
            m_Block.SetVector(DoorRId, new Vector4(frame.Right.x, frame.Right.y, frame.Right.z, frame.Width * 0.5f));
            m_Block.SetVector(DoorUId, new Vector4(frame.Up.x, frame.Up.y, frame.Up.z, frame.Height * 0.5f));
            m_Block.SetVector(LampDirId, toLamp);
            r.SetPropertyBlock(m_Block);
        }

        void UpdateSweep()
        {
            if (sweep == null) return;
            if (m_SweepTime >= 0f) m_SweepTime += Time.deltaTime;
            if (m_SweepTime < 0f || m_SweepTime > SweepSeconds)
            {
                m_SweepTime = -1f;
                sweep.enabled = false;
                return;
            }
            float half = m_Body.Size * 0.5f;
            float x = Mathf.Lerp(half * 1.3f, -half * 1.3f, m_SweepTime / SweepSeconds);
            m_Block.Clear();
            m_Block.SetVector(PlaneId, new Vector4(m_SweepNormal.x, m_SweepNormal.y, m_SweepNormal.z,
                Vector3.Dot(m_SweepNormal, transform.position)));
            m_Block.SetVector(BandId, new Vector4(x, 0.09f, 0f, 0f));
            sweep.SetPropertyBlock(m_Block);
            sweep.enabled = true;
        }
    }
}
