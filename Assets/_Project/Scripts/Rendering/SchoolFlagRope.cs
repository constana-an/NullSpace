using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// The courtyard flag pole's halyard (chapter 4: the flag is down for the afternoon). Two taut strands run from the
    /// pulley at the top of the pole to the cleat low on it; the snap hooks the flag was clipped to hang on the front
    /// strand. The wind moves the strands a few centimetres (zero at the ends, gusting), the hooks ride with them, and
    /// when a gust swings them onto the pole a quiet metal tap plays (<see cref="SchoolPropAudio"/>).
    /// Built by Editor/SchoolExterior.cs; presentation only (no collider).
    /// </summary>
    public sealed class SchoolFlagRope : MonoBehaviour
    {
        public const string ObjectName = "SchoolFlagRope";
        public const int Points = 18;

        [SerializeField] LineRenderer[] strands = new LineRenderer[0];
        [SerializeField] Vector3[] tops = new Vector3[0];
        [SerializeField] Vector3[] bottoms = new Vector3[0];
        [SerializeField] Transform[] hooks = new Transform[0];
        /// <summary>Position of each hook along strand 0 (0 = bottom, 1 = top).</summary>
        [SerializeField] float[] hookAt = new float[0];
        [SerializeField] Vector3 poleAxisPoint;
        [SerializeField] float sway = 0.035f;

        AudioSource m_Audio;
        float m_Time;
        float m_LastTap = -10f;
        float m_PrevSide;
        readonly Vector3[] m_Buffer = new Vector3[Points];

        public int Taps { get; private set; }
        /// <summary>Largest strand displacement of the last frame (m).</summary>
        public float Swing { get; private set; }

        public void Configure(LineRenderer[] lines, Vector3[] top, Vector3[] bottom, Transform[] hookTransforms, float[] hookPositions, Vector3 axisPoint)
        {
            strands = lines;
            tops = top;
            bottoms = bottom;
            hooks = hookTransforms;
            hookAt = hookPositions;
            poleAxisPoint = axisPoint;
            Pose(0f);
        }

        void Awake() => m_Audio = SchoolPropAudio.Source(gameObject, 22f);

        void Update()
        {
            m_Time += Time.deltaTime;
            Pose(m_Time);
        }

        /// <summary>Gust strength 0..1 at time t: slow swells with calm spells between.</summary>
        public static float Gust(float t) =>
            Mathf.Clamp01(0.45f + 0.35f * Mathf.Sin(t * 0.23f) + 0.2f * Mathf.Sin(t * 0.61f + 1.7f));

        public void Pose(float t)
        {
            float g = Gust(t);
            float max = 0f;
            float side0 = 0f;
            for (int s = 0; s < strands.Length && s < tops.Length && s < bottoms.Length; s++)
            {
                if (strands[s] == null) continue;
                Vector3 a = bottoms[s], b = tops[s];
                Vector3 along = (b - a).normalized;
                Vector3 radial = Vector3.ProjectOnPlane(a - poleAxisPoint, Vector3.up);
                radial = radial.sqrMagnitude > 1e-6f ? radial.normalized : Vector3.forward;
                Vector3 tangent = Vector3.Cross(along, radial).normalized;
                float phase = s * 1.9f;
                // a taut line: the first mode only, small, faster in gusts; radial part (toward / away from the pole)
                // is what makes it tap
                float w = 1.7f + 0.6f * g;
                float lateral = (Mathf.Sin(t * w + phase) * 0.7f + Mathf.Sin(t * w * 2.1f + phase * 1.3f) * 0.3f) * sway * (0.35f + 0.65f * g);
                float toward = Mathf.Sin(t * w * 0.8f + phase + 0.6f) * sway * 0.6f * g;
                if (s == 0) side0 = toward;
                for (int i = 0; i < Points; i++)
                {
                    float u = i / (float)(Points - 1);
                    float shape = Mathf.Sin(Mathf.PI * u);
                    m_Buffer[i] = Vector3.Lerp(a, b, u) + tangent * (lateral * shape) - radial * (Mathf.Max(0f, toward) * shape);
                }
                strands[s].positionCount = Points;
                strands[s].SetPositions(m_Buffer);
                max = Mathf.Max(max, Mathf.Abs(lateral), Mathf.Abs(toward));
                if (s == 0)
                    for (int h = 0; h < hooks.Length && h < hookAt.Length; h++)
                    {
                        if (hooks[h] == null) continue;
                        float u = hookAt[h];
                        float shape = Mathf.Sin(Mathf.PI * u);
                        hooks[h].position = Vector3.Lerp(a, b, u) + tangent * (lateral * shape) - radial * (Mathf.Max(0f, toward) * shape);
                    }
            }
            Swing = max;
            // the hooks meet the pole when the front strand swings in hard enough
            if (Application.isPlaying && side0 > sway * 0.42f && m_PrevSide <= sway * 0.42f && t - m_LastTap > 0.9f)
            {
                m_LastTap = t;
                Taps++;
                if (m_Audio != null)
                {
                    m_Audio.pitch = Random.Range(0.92f, 1.08f);
                    m_Audio.PlayOneShot(SchoolPropAudio.Clip(SchoolPropAudio.Kind.PoleTap), 0.22f + 0.2f * g);
                }
            }
            m_PrevSide = side0;
        }
    }
}
