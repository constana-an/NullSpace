using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// The chapter 4 lobby's high windows before / after the puzzle: while the lobby sensor (<see cref="sensorId"/>) is
    /// dark the blinds hang nearly shut and the windows read dim; when the sensor lights (the whole building's light has
    /// arrived) the slats turn open over a couple of seconds and the afternoon sun slants in: shafts from the windows and
    /// warm pools on the floor (SHD_School_SunShaft, <c>_Intensity</c>). Follows the sensor both ways (Reset, or a beam
    /// broken again, closes them). Built by Editor/SchoolExterior.cs; presentation only, reads the sensor's
    /// <see cref="IPowerSource.ActiveChanged"/> and never changes it.
    /// </summary>
    public sealed class SchoolLobbySun : MonoBehaviour
    {
        public const string ObjectName = "SchoolLobbySun";

        public string sensorId = "Sensor_LOBBY";
        [SerializeField] Transform[] slats = new Transform[0];
        [SerializeField] Renderer[] lights = new Renderer[0];
        [SerializeField] Renderer[] dimmers = new Renderer[0];
        [SerializeField] float closedAngle = 74f, openAngle = 8f;
        [SerializeField] float seconds = 2.4f;
        [SerializeField] float shaftIntensity = 0.55f;

        LightSensor m_Sensor;
        float m_Level;
        float m_Target;
        MaterialPropertyBlock m_Block;
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>0 = blinds shut, no sun; 1 = open, full sun.</summary>
        public float Level => m_Level;
        public bool SensorLit => m_Target > 0.5f;
        public bool HasSensor => m_Sensor != null;

        public void Configure(Transform[] slatTransforms, Renderer[] lightRenderers, Renderer[] dimRenderers)
        {
            slats = slatTransforms;
            lights = lightRenderers;
            dimmers = dimRenderers;
            Apply(0f);
        }

        void Start()
        {
            foreach (LightSensor s in FindObjectsByType<LightSensor>(FindObjectsSortMode.None))
                if (s.Id == sensorId) m_Sensor = s;
            if (m_Sensor != null)
            {
                m_Sensor.ActiveChanged += OnActive;
                m_Target = m_Sensor.IsActive ? 1f : 0f;
            }
            m_Level = m_Target;
            Apply(m_Level);
        }

        void OnDestroy()
        {
            if (m_Sensor != null) m_Sensor.ActiveChanged -= OnActive;
        }

        void OnActive(IPowerSource source, bool active) => Notify(active);

        /// <summary>The sensor went lit / dark (tests and captures call it directly).</summary>
        public void Notify(bool lit) => m_Target = lit ? 1f : 0f;

        void Update()
        {
            if (Mathf.Approximately(m_Level, m_Target)) return;
            m_Level = Mathf.MoveTowards(m_Level, m_Target, Time.deltaTime / Mathf.Max(0.01f, seconds));
            Apply(m_Level);
        }

        /// <summary>Poses the blinds and the sun (0..1); also the generator's / capture's way to show either state.</summary>
        public void Apply(float level)
        {
            m_Level = Mathf.Clamp01(level);
            float e = m_Level * m_Level * (3f - 2f * m_Level);
            foreach (Transform s in slats)
                if (s != null) s.localRotation = Quaternion.Euler(Mathf.Lerp(closedAngle, openAngle, e), 0f, 0f);
            m_Block ??= new MaterialPropertyBlock();
            // the sun arrives once the slats are mostly open
            float sun = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, m_Level)) * shaftIntensity;
            foreach (Renderer r in lights)
            {
                if (r == null) continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetFloat(IntensityId, sun);
                r.SetPropertyBlock(m_Block);
                r.enabled = sun > 0.001f;
            }
            // the glass behind closed blinds: a dim veil that lifts as they open
            foreach (Renderer r in dimmers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetColor(ColorId, new Color(0f, 0f, 0f, 0.55f * (1f - e)));
                r.SetPropertyBlock(m_Block);
                r.enabled = e < 0.999f;
            }
        }
    }
}
