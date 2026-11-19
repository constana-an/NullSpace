using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Polish 2026-11-19 (chapter 1, level 04): light "spilling" out of a door into the room, so the way on and the way
    /// back read by light alone. The light sits just inside the door on its socket (so it turns with a shell) and
    /// shines into the room. Its intensity follows the door: <see cref="openIntensity"/> while the door can be walked
    /// through (connected and powered), <see cref="closedIntensity"/> otherwise, eased over <see cref="FadeSeconds"/>.
    /// Presentation only: reads the room graph, changes nothing but its own light. The generator adds the light
    /// disabled (so it is no bake input) and this component switches it on at runtime.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed class DoorLightSpill : MonoBehaviour
    {
        public const string Prefix = "DoorSpill_";
        public const float FadeSeconds = 0.6f;

        [SerializeField] string socketId;
        [SerializeField] Light spill;
        [SerializeField] float openIntensity = 1f;
        [SerializeField] float closedIntensity;

        RoomGraphManager m_Graph;

        public string SocketId => socketId;
        public Light Spill => spill;
        public float OpenIntensity => openIntensity;
        public float ClosedIntensity => closedIntensity;

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(string socket, Light light, float open, float closed)
        {
            socketId = socket;
            spill = light;
            openIntensity = open;
            closedIntensity = closed;
            if (spill != null) spill.enabled = false;
        }

        /// <summary>The intensity the light is easing towards now.</summary>
        public float TargetIntensity => m_Graph != null && m_Graph.Graph != null && m_Graph.IsTraversable(socketId) ? openIntensity : closedIntensity;

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            if (spill == null) return;
            spill.intensity = TargetIntensity;
            spill.enabled = spill.intensity > 0.001f;
        }

        void Update()
        {
            if (spill == null) return;
            float target = TargetIntensity;
            float step = Mathf.Max(openIntensity, closedIntensity) / FadeSeconds * Time.deltaTime;
            spill.intensity = Mathf.MoveTowards(spill.intensity, target, step);
            spill.enabled = spill.intensity > 0.001f;
        }
    }
}
