using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 look pass 2 (c5-look2, 2026-11-29): a light that comes on with the game state, drawn over the baked
    /// stone as a multiplying wash (SHD_Boullee_LightWash on a quad the style placed 1-2 cm in front of it; no collider).
    /// Reads state only, never changes it:
    /// <list type="bullet">
    /// <item><see cref="Trigger.Latch"/>: lit while the power latch <see cref="source"/> is latched (N1-N3: the carved
    /// lintel of the lock that wing opens; W4: the dial's lit arc and the side door). Fades in over
    /// <see cref="fadeIn"/> s the moment it latches; already latched when the scene starts (a checkpoint) = lit at once;
    /// unlatched again (Reset) = fades out.</item>
    /// <item><see cref="Trigger.Lift"/>: D1's return lift (<see cref="D1ReturnLift"/>): while it rises, the walls the slab
    /// has passed brighten (_LiftY = the slab's top), a trail below it; at the top the whole shaft holds lit for a moment
    /// and fades. Descending draws nothing.</item>
    /// </list>
    /// Presentation only.
    /// </summary>
    public sealed class BoulleeLightWash : MonoBehaviour
    {
        public enum Trigger { Latch, Lift }

        static readonly int WashId = Shader.PropertyToID("_Wash");
        static readonly int LiftYId = Shader.PropertyToID("_LiftY");

        [SerializeField] Trigger trigger;
        [SerializeField] string source;
        [SerializeField] float fadeIn = 1.4f;
        [SerializeField] float fadeOut = 0.6f;
        [SerializeField] float delay;
        [SerializeField] Renderer[] targets = new Renderer[0];
        [SerializeField] D1ReturnLift lift;
        [SerializeField] float liftHold = 1.2f;
        [SerializeField] float liftFade = 3.5f;

        RoomGraphManager m_Graph;
        MaterialPropertyBlock m_Block;
        float m_Wash;
        float m_Since = -1f;          // Latch: seconds since it latched (-1 = not latched)
        bool m_Started;
        float m_LiftY = -10000f;
        float m_AfterRide = -1f;      // Lift: seconds since the ascent ended (-1 = none)
        bool m_Ascending;

        public float Wash => m_Wash;
        public string Source => source;
        public Trigger Kind => trigger;

        public void Configure(Trigger kind, string sourceId, Renderer[] renderers, float fadeInSeconds = 1.4f, float delaySeconds = 0f,
            D1ReturnLift d1Lift = null)
        {
            trigger = kind;
            source = sourceId;
            targets = renderers;
            fadeIn = fadeInSeconds;
            delay = delaySeconds;
            lift = d1Lift;
        }

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            if (trigger == Trigger.Lift && lift == null) lift = FindAnyObjectByType<D1ReturnLift>();
            Apply();
        }

        bool Latched() => m_Graph != null && m_Graph.Latch != null && m_Graph.Latch.IsLatched(source);

        void Update()
        {
            float dt = Time.deltaTime;
            if (trigger == Trigger.Latch)
            {
                bool on = Latched();
                if (!m_Started)
                {
                    m_Started = true;
                    if (on) { m_Since = 1000f; m_Wash = 1f; }       // latched before the scene began: no fade
                }
                if (on) m_Since = m_Since < 0f ? 0f : m_Since + dt;
                else m_Since = -1f;
                float target = on && m_Since >= delay ? 1f : 0f;
                float rate = target > m_Wash ? 1f / Mathf.Max(fadeIn, 1e-3f) : 1f / Mathf.Max(fadeOut, 1e-3f);
                m_Wash = Mathf.MoveTowards(m_Wash, target, rate * dt);
            }
            else if (lift != null)
            {
                float top = lift.transform.position.y + D1ReturnLift.HalfThickness;
                if (lift.IsMoving)
                {
                    if (!m_Ascending && top > m_LiftY + 1e-3f && m_LiftY > -9999f) m_Ascending = true;
                    if (m_Ascending)
                    {
                        m_AfterRide = -1f;
                        m_Wash = Mathf.MoveTowards(m_Wash, 1f, dt / 0.3f);
                    }
                    m_LiftY = top;
                }
                else
                {
                    if (m_Ascending) { m_Ascending = false; m_AfterRide = 0f; }
                    m_LiftY = top;
                    if (m_AfterRide >= 0f)
                    {
                        m_AfterRide += dt;
                        if (m_AfterRide > liftHold) m_Wash = Mathf.MoveTowards(m_Wash, 0f, dt / Mathf.Max(liftFade, 1e-3f));
                        if (m_Wash <= 0f) m_AfterRide = -1f;
                    }
                    else m_Wash = Mathf.MoveTowards(m_Wash, 0f, dt / 0.4f);
                }
            }
            Apply();
        }

        void Apply()
        {
            m_Block ??= new MaterialPropertyBlock();
            float w = m_Wash * m_Wash * (3f - 2f * m_Wash);
            foreach (Renderer r in targets)
            {
                if (r == null) continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetFloat(WashId, w);
                m_Block.SetFloat(LiftYId, trigger == Trigger.Lift ? m_LiftY + 0.6f : -10000f);
                r.SetPropertyBlock(m_Block);
                r.enabled = w > 1e-3f;
            }
        }
    }
}
