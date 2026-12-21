using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    // Read the resolved link, never the page the player put on the desk. A blocked or
    // half-finished cue must not promise a destination. Also covers undo and checkpoint loads.
    public sealed class OperaDoorLight : MonoBehaviour
    {
        public enum Landing { Closed, Foyer, Street, Box }
        const string Door = "Socket_STAGE_Paint";
        [SerializeField] RoomGraphManager graph;
        [SerializeField] Renderer spill, dust;
        [SerializeField] Light rake;
        CueSystem desk;
        Color idle;
        MaterialPropertyBlock properties;
        static readonly int Mood = Shader.PropertyToID("_Mood");
        public Landing Destination { get; private set; }
        float strength;
        bool quiet;

        public void Configure(RoomGraphManager rooms, Light key, Renderer floor, Renderer air)
        {
            graph = rooms;
            rake = key;
            spill = floor;
            dust = air;
        }

        MembraneThroughView throughView;

        void Awake()
        {
            throughView = FindAnyObjectByType<MembraneThroughView>();
            if (throughView) throughView.PairAppearance += GradeDoor;
        }

        void OnDestroy()
        {
            if (throughView) throughView.PairAppearance -= GradeDoor;
        }

        static void GradeDoor(string source, string target, MaterialPropertyBlock film)
        {
            if (source != Door) return;
            // Keep the shared film and its rim intact. The amber veil over other stage
            // doors should not turn the blue street or the red carpet brown at a distance.
            film.SetFloat("_StreetLanding", target == "Socket_STREET_S" ? 1f : 0f);
            film.SetFloat("_See", target == "Socket_STREET_S" ? .985f : .935f);
            film.SetFloat("_Tint", .055f);
        }

        void Start()
        {
            properties = new MaterialPropertyBlock();
            desk = CueSystem.Find();
            idle = rake.color;
            Apply(Read(), true);
        }

        Landing Read()
        {
            if (!desk || desk.Busy || !graph.IsTraversable(Door)) return Landing.Closed;
            return graph.Graph.PartnerOf(Door) switch
            {
                "Socket_FOY_Main" => Landing.Foyer,
                "Socket_STREET_S" => Landing.Street,
                "Socket_LX_14" => Landing.Box, // side quest N2: the box corridor, lit warm like the foyer
                _ => Landing.Closed
            };
        }

        void LateUpdate()
        {
            if (GamePause.IsPaused) return;
            var next = Read();
            if (next == Destination && (next == Landing.Closed || strength >= 1f)
                && quiet == (ComfortSettings.Rotation == RotationComfort.ReducedMotion)) return;
            Apply(next, false);
        }

        void Apply(Landing next, bool instant)
        {
            quiet = ComfortSettings.Rotation == RotationComfort.ReducedMotion;
            if (next != Destination) strength = 0f;
            Destination = next;
            bool open = next != Landing.Closed;
            bool street = next == Landing.Street;
            strength = !open ? 0f : instant || quiet ? 1f : Mathf.MoveTowards(strength, 1f, Time.deltaTime * 2.3f);
            float f = Mathf.SmoothStep(0f, 1f, strength);
            spill.enabled = open;
            dust.enabled = open && !quiet;
            properties.SetVector(Mood, new Vector4(street ? 1f : 0f, f, 0, 0));
            spill.SetPropertyBlock(properties);
            dust.SetPropertyBlock(properties);
            rake.color = Color.Lerp(idle, street ? new Color(.45f,.71f,1f) : new Color(1f,.60f,.32f), f);
            rake.intensity = 2f + (street ? 1.5f : .65f) * f;
        }
    }
}
