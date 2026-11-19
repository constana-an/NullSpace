using System;
using NullSpace.Player;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// The old football on the chapter 4 playground: walk into it and it is kicked along. It has NO collider (so the
    /// player's motor, the goal zone, the stuck detector and every other query never see it: it cannot be stood on, used
    /// as a step or block anything). Its own small integrator: gravity, sphere casts against the world's solid colliders
    /// (bounce + friction; triggers and the player ignored), rolling drag on the ground, and a contact test against the
    /// player's capsule that pushes it out and adds the player's approach speed as a kick. It is kept inside a world box
    /// (the playground's interior); anything odd (NaN, under the ground, out of the box) puts it back on its spot, and so
    /// does Reset Puzzle. Goal nets (<see cref="SchoolGoalNet"/>) catch it. Sounds: <see cref="SchoolPropAudio"/>.
    /// </summary>
    [DefaultExecutionOrder(120)]
    public sealed class SchoolFootball : MonoBehaviour
    {
        public const string ObjectName = "SchoolFootball";
        public const float Gravity = 9.81f;

        [SerializeField] float radius = 0.11f;
        [SerializeField] Vector3 boundsMin = new Vector3(-1000f, -1000f, -1000f);
        [SerializeField] Vector3 boundsMax = new Vector3(1000f, 1000f, 1000f);
        [SerializeField] Transform visual;
        [SerializeField] float kickGain = 1.35f;
        [SerializeField] float kickBoost = 1.2f;

        Vector3 m_Home;
        Vector3 m_Velocity;
        bool m_Grounded;
        PlayerMotor m_Player;
        CapsuleCollider m_Capsule;
        PuzzleDirector m_Director;
        AudioSource m_Audio;
        float m_LastSound = -10f;
        float m_Time;
        readonly RaycastHit[] m_Hits = new RaycastHit[16];
        SchoolGoalNet[] m_Nets = new SchoolGoalNet[0];

        public float Radius => radius;
        public Vector3 Velocity => m_Velocity;
        public Vector3 Home => m_Home;
        public bool Grounded => m_Grounded;
        public int KickCount { get; private set; }
        public int RespawnCount { get; private set; }
        /// <summary>Speed of the ball right after the kick (m/s).</summary>
        public event Action<float> Kicked;

        public void Configure(float r, Vector3 min, Vector3 max, Transform ballVisual)
        {
            radius = r;
            boundsMin = min;
            boundsMax = max;
            visual = ballVisual;
        }

        void Awake()
        {
            m_Home = transform.position;
            m_Audio = SchoolPropAudio.Source(gameObject, 28f);
        }

        void Start()
        {
            m_Player = FindAnyObjectByType<PlayerMotor>();
            if (m_Player != null) m_Capsule = m_Player.GetComponent<CapsuleCollider>();
            m_Director = FindAnyObjectByType<PuzzleDirector>();
            if (m_Director != null)
            {
                m_Director.PuzzleReset += ResetBall;
                m_Director.ZoneReset += OnZoneReset;
            }
            m_Nets = FindObjectsByType<SchoolGoalNet>(FindObjectsSortMode.None);
        }

        void OnDestroy()
        {
            if (m_Director == null) return;
            m_Director.PuzzleReset -= ResetBall;
            m_Director.ZoneReset -= OnZoneReset;
        }

        void OnZoneReset(string zone) => ResetBall();

        public void ResetBall()
        {
            transform.position = m_Home;
            m_Velocity = Vector3.zero;
            m_Grounded = false;
        }

        /// <summary>Tests and probes: sets the ball moving.</summary>
        public void Launch(Vector3 velocity) => m_Velocity = velocity;

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            m_Time += dt;
            int steps = Mathf.CeilToInt(dt / 0.01f);
            float h = dt / steps;
            for (int i = 0; i < steps; i++) Step(h);
            Guard();
        }

        void Step(float dt)
        {
            Vector3 p = transform.position;
            Touch(ref p);
            m_Velocity += Vector3.down * Gravity * dt;
            if (m_Grounded)
            {
                // rolling on grass / track: a little linear drag plus rolling resistance
                Vector3 flat = new Vector3(m_Velocity.x, 0f, m_Velocity.z);
                float speed = flat.magnitude;
                float slow = speed * (1f - Mathf.Exp(-0.55f * dt)) + 0.45f * dt;
                flat = speed > slow ? flat * ((speed - slow) / speed) : Vector3.zero;
                m_Velocity = new Vector3(flat.x, m_Velocity.y, flat.z);
            }
            Vector3 move = m_Velocity * dt;
            m_Grounded = false;
            for (int pass = 0; pass < 3 && move.sqrMagnitude > 1e-10f; pass++)
            {
                float dist = move.magnitude;
                Vector3 dir = move / dist;
                if (!Cast(p, dir, dist + 0.002f, out RaycastHit hit))
                {
                    p += move;
                    break;
                }
                float travel = Mathf.Max(0f, hit.distance - 0.002f);
                p += dir * travel;
                Vector3 n = hit.normal;
                float into = Vector3.Dot(m_Velocity, n);
                if (into < 0f)
                {
                    float bounce = n.y > 0.7f ? 0.45f : 0.55f;
                    Vector3 normalPart = n * into;
                    Vector3 tangent = (m_Velocity - normalPart) * (n.y > 0.7f ? 0.97f : 0.8f);
                    float impact = -into;
                    m_Velocity = tangent - normalPart * (impact > 0.6f ? bounce : 0f);
                    if (impact > 1.2f) Play(SchoolPropAudio.Kind.Bounce, Mathf.Clamp01(impact / 8f) * 0.6f);
                }
                if (n.y > 0.7f) m_Grounded = true;
                move = Vector3.ProjectOnPlane(move - dir * travel, n);
            }
            // resting on the ground: the probe keeps it there (no endless micro-bounces)
            if (!m_Grounded && m_Velocity.y <= 0.05f && Cast(p, Vector3.down, 0.02f, out RaycastHit ground) && ground.normal.y > 0.7f)
            {
                m_Grounded = true;
                p += Vector3.down * Mathf.Max(0f, ground.distance - 0.002f);
                if (m_Velocity.y < 0f) m_Velocity.y = 0f;
            }
            Keep(ref p);
            foreach (SchoolGoalNet net in m_Nets)
                if (net != null && net.Catch(p, radius, ref m_Velocity))
                    Play(SchoolPropAudio.Kind.Net, 0.5f, 0.4f);
            Vector3 travelled = p - transform.position;
            transform.position = p;
            if (visual != null)
            {
                Vector3 flatMove = new Vector3(travelled.x, 0f, travelled.z);
                float d = flatMove.magnitude;
                if (d > 1e-5f) visual.Rotate(Vector3.Cross(Vector3.up, flatMove / d), d / radius * Mathf.Rad2Deg, Space.World);
            }
        }

        bool Cast(Vector3 from, Vector3 dir, float dist, out RaycastHit best)
        {
            int count = Physics.SphereCastNonAlloc(from, radius, dir, m_Hits, dist, ~0, QueryTriggerInteraction.Ignore);
            best = default;
            float bestDist = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = m_Hits[i];
                if (hit.collider == null || hit.collider == m_Capsule || hit.distance <= 0f && hit.point == Vector3.zero) continue;
                if (hit.distance < bestDist)
                {
                    bestDist = hit.distance;
                    best = hit;
                }
            }
            return bestDist < float.PositiveInfinity;
        }

        /// <summary>Player contact: the ball is pushed clear of the capsule and takes the approach speed (plus a little).</summary>
        void Touch(ref Vector3 p)
        {
            if (m_Player == null || m_Capsule == null || !m_Player.isActiveAndEnabled) return;
            Transform body = m_Player.transform;
            Vector3 up = body.up;
            float half = Mathf.Max(0f, m_Capsule.height * 0.5f - m_Capsule.radius);
            Vector3 a = body.position - up * half, b = body.position + up * half;
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            Vector3 closest = a + ab * t;
            Vector3 off = p - closest;
            off.y = 0f;
            float reach = m_Capsule.radius + radius;
            float d = off.magnitude;
            if (d >= reach || Mathf.Abs(p.y - closest.y) > m_Capsule.radius + radius) return;
            Vector3 n;
            Vector3 pv = m_Player.Velocity;
            Vector3 pvFlat = new Vector3(pv.x, 0f, pv.z);
            if (d > 1e-4f) n = off / d;
            else n = pvFlat.sqrMagnitude > 1e-4f ? pvFlat.normalized : Vector3.ProjectOnPlane(body.forward, Vector3.up).normalized;
            p = new Vector3(closest.x, p.y, closest.z) + n * (reach + 0.003f);
            float approach = Vector3.Dot(pvFlat - new Vector3(m_Velocity.x, 0f, m_Velocity.z), n);
            if (approach <= 0.05f) return;
            Vector3 add = n * (approach * kickGain + kickBoost);
            m_Velocity += new Vector3(add.x, 0f, add.z) + Vector3.up * Mathf.Min(2.2f, 0.28f * approach + 0.6f);
            m_Grounded = false;
            KickCount++;
            float speed = m_Velocity.magnitude;
            Play(SchoolPropAudio.Kind.Kick, Mathf.Clamp(speed / 9f, 0.25f, 0.9f), 0.25f);
            Kicked?.Invoke(speed);
        }

        void Keep(ref Vector3 p)
        {
            for (int k = 0; k < 3; k += 2)
            {
                float lo = boundsMin[k] + radius, hi = boundsMax[k] - radius;
                if (p[k] < lo) { p[k] = lo; if (m_Velocity[k] < 0f) m_Velocity[k] *= -0.5f; }
                else if (p[k] > hi) { p[k] = hi; if (m_Velocity[k] > 0f) m_Velocity[k] *= -0.5f; }
            }
            if (p.y > boundsMax.y) { p.y = boundsMax.y; if (m_Velocity.y > 0f) m_Velocity.y = 0f; }
        }

        void Guard()
        {
            Vector3 p = transform.position;
            bool bad = float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || float.IsNaN(m_Velocity.x)
                       || p.y < boundsMin.y - 1f || p.x < boundsMin.x - 0.5f || p.x > boundsMax.x + 0.5f
                       || p.z < boundsMin.z - 0.5f || p.z > boundsMax.z + 0.5f || m_Velocity.sqrMagnitude > 900f;
            if (!bad) return;
            RespawnCount++;
            ResetBall();
        }

        void Play(SchoolPropAudio.Kind kind, float volume, float minGap = 0.08f)
        {
            if (m_Audio == null || m_Time - m_LastSound < minGap) return;
            m_LastSound = m_Time;
            m_Audio.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
            m_Audio.PlayOneShot(SchoolPropAudio.Clip(kind), volume);
        }
    }
}
