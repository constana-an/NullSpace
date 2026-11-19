using NullSpace.Audio;
using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Props
{
    /// <summary>
    /// One openable bay of the third-floor bridge's courtyard window (BR3). Interact: the steel catch flips over a short
    /// throw with a crisp metal snap, then the sash swings out a few centimetres. The courtyard air (wind, a far
    /// playground murmur, the odd ball bounce; <see cref="PropAudio.Courtyard"/>) is always faintly there behind the
    /// glass and comes closer and brighter while the gap is open. The glass collider of the window is never touched:
    /// the gap is a look, not a way out.
    /// </summary>
    public sealed class SchoolWindowSash : SchoolProp
    {
        [SerializeField] Transform latch;
        [SerializeField] Transform sash;
        /// <summary>Catch throw about the latch's local forward (degrees) and the sash opening about its local up.</summary>
        [SerializeField] float latchAngle = -80f;
        [SerializeField] float sashAngle = 9f;
        [SerializeField] float latchSeconds = 0.12f, sashSeconds = 0.6f;
        [SerializeField] float closedGain = 0.05f, openGain = 0.42f;

        AudioSource m_Click, m_Air;
        AudioLowPassFilter m_Muffle;
        float m_Latch, m_Sash;     // 0..1
        bool m_Target;
        bool m_ClickedClosed = true;

        public void Configure(Transform catchLever, Transform swing, float sashDegrees) { latch = catchLever; sash = swing; sashAngle = sashDegrees; }

        public bool IsOpen => m_Target;
        public float LatchOpenness => m_Latch;
        public float SashOpenness => m_Sash;
        /// <summary>Courtyard air gain before the bus (0..1).</summary>
        public float AirGain { get; private set; }
        public AudioSource Air => m_Air;
        public Transform Sash => sash;
        public Transform Latch => latch;

        public override string Verb => UiText.Get(m_Target ? "prop.window.close" : "prop.window.open");

        void Awake()
        {
            m_Click = PropAudio.Source(gameObject, 0.6f, 10f);
            var airGo = new GameObject("CourtyardAir");
            airGo.transform.SetParent(transform, false);
            m_Air = PropAudio.Source(airGo, 1.5f, 20f, loop: true);
            m_Air.spatialBlend = 0.85f;
            m_Muffle = airGo.AddComponent<AudioLowPassFilter>();
            m_Muffle.cutoffFrequency = 900f;
        }

        public override void Interact()
        {
            m_Target = !m_Target;
            if (m_Target)
            {
                PropAudio.OneShot(m_Click, PropAudio.WindowLatch, 0.9f, Random.Range(0.97f, 1.03f));
                m_ClickedClosed = false;
            }
            Debug.Log($"[Props] window {(m_Target ? "open" : "close")} room={roomId}");
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (m_Target)
            {
                m_Latch = Mathf.MoveTowards(m_Latch, 1f, dt / latchSeconds);
                if (m_Latch >= 1f) m_Sash = Mathf.MoveTowards(m_Sash, 1f, dt / sashSeconds);
            }
            else
            {
                m_Sash = Mathf.MoveTowards(m_Sash, 0f, dt / sashSeconds);
                if (m_Sash <= 0f)
                {
                    if (!m_ClickedClosed)
                    {
                        m_ClickedClosed = true;
                        PropAudio.OneShot(m_Click, PropAudio.WindowLatch, 0.8f, 1.08f);
                    }
                    m_Latch = Mathf.MoveTowards(m_Latch, 0f, dt / latchSeconds);
                }
            }
            Apply();
            AirGain = Mathf.Lerp(closedGain, openGain, Smooth(m_Sash));
            m_Muffle.cutoffFrequency = Mathf.Lerp(900f, 14000f, Smooth(m_Sash));
            PropAudio.LoopGain(m_Air, PropAudio.Courtyard, AirGain, AudioBusId.Ambient);
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        void Apply()
        {
            if (latch != null) latch.localRotation = Quaternion.AngleAxis(latchAngle * Smooth(m_Latch), Vector3.forward);
            if (sash != null) sash.localRotation = Quaternion.AngleAxis(sashAngle * Smooth(m_Sash), Vector3.up);
        }

        public override void ResetProp()
        {
            m_Target = false;
            m_Latch = m_Sash = 0f;
            m_ClickedClosed = true;
            Apply();
        }
    }
}
