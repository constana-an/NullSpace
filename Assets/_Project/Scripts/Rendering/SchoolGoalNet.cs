using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// A goal net on the chapter 4 playground (mesh + SHD_School_Net made by Editor/SchoolExterior.cs). The cords sway in
    /// the shader; this keeps the net's box so <see cref="SchoolFootball"/> is caught by it (no collider: the net is
    /// presentation only) and feeds the shader a decaying bulge where the ball struck.
    /// Net frame: <see cref="mouth"/> = centre of the goal line on the ground, <see cref="outward"/> = horizontal unit
    /// from the pitch into the net; the box is <see cref="width"/> wide, <see cref="height"/> tall and
    /// <see cref="depthBottom"/> deep at the ground narrowing to <see cref="depthTop"/> under the top.
    /// </summary>
    public sealed class SchoolGoalNet : MonoBehaviour
    {
        public Vector3 mouth;
        public Vector3 outward = Vector3.right;
        public float width = 3f, height = 2f, depthBottom = 1.2f, depthTop = 0.8f;
        [SerializeField] Renderer netRenderer;

        Material m_Material;
        Vector4 m_Hit = new Vector4(0f, -100f, 0f, 0f);
        static readonly int HitId = Shader.PropertyToID("_Hit");

        public float HitStrength => m_Hit.w;
        public int Catches { get; private set; }

        public void Configure(Vector3 mouthCentre, Vector3 outwardDir, float w, float h, float dBottom, float dTop, Renderer r)
        {
            mouth = mouthCentre;
            outward = outwardDir.normalized;
            width = w;
            height = h;
            depthBottom = dBottom;
            depthTop = dTop;
            netRenderer = r;
        }

        void Start()
        {
            if (netRenderer != null) m_Material = netRenderer.material;   // per-net instance: each bulges on its own
        }

        void Update()
        {
            if (m_Hit.w <= 0.001f) return;
            m_Hit.w *= Mathf.Exp(-Time.deltaTime * 2.6f);
            if (m_Hit.w <= 0.001f) m_Hit.w = 0f;
            if (m_Material != null) m_Material.SetVector(HitId, m_Hit);
        }

        /// <summary>Inside the net's box (with the ball's radius)?</summary>
        public bool Inside(Vector3 p, float r, out float depth, out float side, out float up)
        {
            Vector3 s = Vector3.Cross(Vector3.up, outward);
            Vector3 d = p - mouth;
            depth = Vector3.Dot(d, outward);
            side = Vector3.Dot(d, s);
            up = d.y;
            float reach = Mathf.Lerp(depthBottom, depthTop, Mathf.Clamp01(up / height));
            return depth > 0f && depth < reach + r && Mathf.Abs(side) < width * 0.5f + r && up < height + r;
        }

        /// <summary>Stops a ball that runs into the cords from inside: most of its speed goes into the net, which bulges.
        /// True when it caught the ball this step.</summary>
        public bool Catch(Vector3 p, float r, ref Vector3 velocity)
        {
            if (!Inside(p, r, out float depth, out float side, out float up)) return false;
            Vector3 s = Vector3.Cross(Vector3.up, outward);
            float reach = Mathf.Lerp(depthBottom, depthTop, Mathf.Clamp01(up / height));
            bool caught = false;
            float speed = velocity.magnitude;
            float outv = Vector3.Dot(velocity, outward);
            if (depth > reach - r && outv > 0f)
            {
                velocity -= outward * outv * 1.15f;
                caught = true;
            }
            float sidev = Vector3.Dot(velocity, s);
            if (Mathf.Abs(side) > width * 0.5f - r && sidev * side > 0f)
            {
                velocity -= s * sidev * 1.15f;
                caught = true;
            }
            if (up > height - r && velocity.y > 0f)
            {
                velocity.y *= -0.1f;
                caught = true;
            }
            if (!caught) return false;
            velocity *= 0.45f;
            Catches++;
            float k = Mathf.Clamp01(speed / 7f);
            if (k > m_Hit.w) m_Hit = new Vector4(p.x, p.y, p.z, k);
            if (m_Material != null) m_Material.SetVector(HitId, m_Hit);
            return speed > 1.5f;
        }
    }
}
