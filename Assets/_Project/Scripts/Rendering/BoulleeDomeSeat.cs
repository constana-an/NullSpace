using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Rendering
{
    /// <summary>
    /// c5-look3 (user 2026-11-29): the last ring of the closing dome takes its seat. While its rim closes on its
    /// neighbour, the light still between them is a bright line round the joint; once it touches, the line runs out along
    /// the circumference (<see cref="BoulleeDomeTimeline.SeatArc"/>) and leaves a fine dark joint, and only then do the
    /// stars come. A thin band on the sphere at the joint, built at run time (SHD_Boullee_DomeSeam). It only reads the
    /// reveal's clock: no timing of its own, no collider.
    /// </summary>
    [DefaultExecutionOrder(130)]
    public sealed class BoulleeDomeSeat : MonoBehaviour
    {
        const int Segments = 256;
        static readonly int ArcId = Shader.PropertyToID("_Arc");
        static readonly int GlowId = Shader.PropertyToID("_Glow");

        [SerializeField] BoulleeDomeReveal reveal;
        [SerializeField] Material material;
        [SerializeField] float radius = 15.4f;
        [SerializeField] float phi = 66f;          // degrees: the joint's elevation from the dome's centre
        [SerializeField] float width = 0.09f;

        MeshRenderer m_Renderer;
        Mesh m_Mesh;
        MaterialPropertyBlock m_Block;

        /// <summary>The line's share of the circumference now (tests / captures).</summary>
        public float Arc { get; private set; }
        public bool Shown => m_Renderer != null && m_Renderer.enabled;

        public void Configure(BoulleeDomeReveal domeReveal, Material mat, float domeRadius, float jointPhi)
        {
            reveal = domeReveal;
            material = mat;
            radius = domeRadius;
            phi = jointPhi;
        }

        void Awake()
        {
            m_Block = new MaterialPropertyBlock();
            m_Mesh = new Mesh { name = "BoulleeDomeSeam", hideFlags = HideFlags.DontSave };
            var verts = new Vector3[(Segments + 1) * 2];
            var uv = new Vector2[verts.Length];
            var tris = new int[Segments * 6];
            float r = radius - 0.015f, half = 0.5f * width / radius;
            for (int i = 0; i <= Segments; i++)
            {
                float u = (float)i / Segments, a = u * 2f * Mathf.PI;
                for (int k = 0; k < 2; k++)
                {
                    float p = phi * Mathf.Deg2Rad + (k == 0 ? -half : half);
                    verts[i * 2 + k] = new Vector3(Mathf.Cos(p) * Mathf.Cos(a), Mathf.Sin(p), Mathf.Cos(p) * Mathf.Sin(a)) * r;
                    uv[i * 2 + k] = new Vector2(u, k);
                }
                if (i == Segments) break;
                int t = i * 6, v = i * 2;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                tris[t + 3] = v + 2; tris[t + 4] = v + 1; tris[t + 5] = v + 3;
            }
            m_Mesh.vertices = verts;
            m_Mesh.uv = uv;
            m_Mesh.triangles = tris;
            m_Mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Renderer = gameObject.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = material;
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            m_Renderer.lightProbeUsage = LightProbeUsage.Off;
            m_Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            m_Renderer.enabled = false;
        }

        void OnDestroy()
        {
            if (m_Mesh != null) Destroy(m_Mesh);
        }

        void LateUpdate()
        {
            if (reveal == null) return;
            BoulleeDomeTimeline tl = reveal.Timeline;
            bool timed = reveal.State == BoulleeDomeReveal.Phase.Playing || reveal.Previewing;
            float t = reveal.Elapsed;
            // closed (a save that has seen it): just the dark joint; waiting (open): nothing
            m_Renderer.enabled = timed ? tl.SeatShown(t) : reveal.State == BoulleeDomeReveal.Phase.Done;
            Arc = timed ? tl.SeatArc(t) : 0f;
            if (!m_Renderer.enabled) return;
            m_Block.SetFloat(ArcId, Arc);
            // the day moment's dark grade (exposure) would swallow the line: it glows through it
            m_Block.SetFloat(GlowId, Mathf.Pow(2f, -BoulleeDomeReveal.DayDarkExposure * reveal.DarkTarget));
            m_Renderer.SetPropertyBlock(m_Block);
        }
    }
}
