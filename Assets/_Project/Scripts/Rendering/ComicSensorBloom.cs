using System.Collections.Generic;
using NullSpace.Puzzles;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 3 comic sensor "flower" (2026-11-17 polish, chapter 3 review item 5: the finale's last picture was only a
    /// faint shaft on an empty floor). When the light sensor this sits on turns on, flat petals unfold round its ring
    /// (0.55 s, a small overshoot); when it turns off they fold back (0.3 s). A sensor already lit when the level starts
    /// shows the open flower at once. Same unit space as ComicBeamDecor's ring mesh (the sensor's unit cube, face plane
    /// normal to axis <see cref="thin"/>, both faces). Presentation only: no collider, never touches power.
    /// </summary>
    [RequireComponent(typeof(LightSensor))]
    public sealed class ComicSensorBloom : MonoBehaviour
    {
        public Material petalMaterial;
        /// <summary>The sensor cube's thin axis (0 = x, 1 = y, 2 = z), as ComicBeamDecor picks it.</summary>
        public int thin = 1;

        public const int Petals = 10;
        public const float Base = 1.0f, Length = 0.6f, HalfWidth = 0.17f, OpenSeconds = 0.55f, CloseSeconds = 0.3f;
        public const string ChildName = "Comic_SensorBloom";

        LightSensor m_Sensor;
        Mesh m_Mesh;
        MeshRenderer m_Renderer;
        readonly List<Vector3> m_Verts = new List<Vector3>();
        float m_Open, m_Target;

        /// <summary>0 = closed, 1 = open (for tests and captures).</summary>
        public float Openness => m_Open;

        void Start()
        {
            m_Sensor = GetComponent<LightSensor>();
            var go = new GameObject(ChildName);
            go.transform.SetParent(transform, false);
            m_Mesh = new Mesh { name = ChildName };
            m_Mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Renderer = go.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = petalMaterial;
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            BuildTopology();
            m_Target = m_Open = m_Sensor.IsActive ? 1f : 0f;   // no unfolding for a sensor lit from the start
            m_Sensor.ActiveChanged += OnActiveChanged;
            Apply();
        }

        void OnDestroy()
        {
            if (m_Sensor != null) m_Sensor.ActiveChanged -= OnActiveChanged;
            if (m_Mesh != null) Destroy(m_Mesh);
        }

        void OnActiveChanged(IPowerSource source, bool active) => m_Target = active ? 1f : 0f;

        void Update()
        {
            if (Mathf.Approximately(m_Open, m_Target)) return;
            float step = Time.deltaTime / (m_Target > m_Open ? OpenSeconds : CloseSeconds);
            m_Open = Mathf.MoveTowards(m_Open, m_Target, step);
            Apply();
        }

        /// <summary>Petal reach for openness t: ease-out with a 10 % overshoot near the end of opening.</summary>
        public static float Reach(float t)
        {
            t = Mathf.Clamp01(t);
            float ease = 1f - (1f - t) * (1f - t) * (1f - t);
            return ease + Mathf.Sin(t * Mathf.PI) * 0.1f * t;
        }

        void BuildTopology()
        {
            var tris = new List<int>();
            var normals = new List<Vector3>();
            var colours = new List<Color>();
            m_Verts.Clear();
            foreach (int side in new[] { 1, -1 })
            {
                Vector3 normal = Vector3.zero;
                normal[thin] = side;
                for (int i = 0; i < Petals; i++)
                {
                    int s = m_Verts.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        m_Verts.Add(Vector3.zero);
                        normals.Add(normal);
                        colours.Add(i % 2 == 0 ? new Color(0f, 0f, 0f, 1f) : new Color(1f, 0f, 0f, 1f)); // alternate base / alt tone
                    }
                    // diamond: base, left, tip, right; wound per side once positions exist (see Apply)
                    tris.AddRange(side > 0 ? new[] { s, s + 1, s + 2, s, s + 2, s + 3 } : new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
                }
            }
            Apply();
            m_Mesh.SetNormals(normals);
            m_Mesh.SetColors(colours);
            m_Mesh.SetTriangles(tris, 0);
            // winding check on the open shape: flip both sides' triangles if the +side faces away from its normal
            Vector3 n0 = Vector3.zero;
            n0[thin] = 1f;
            Vector3[] v = m_Mesh.vertices;
            if (Vector3.Dot(Vector3.Cross(v[1] - v[0], v[2] - v[0]), n0) < 0f)
            {
                for (int i = 0; i < tris.Count; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
                m_Mesh.SetTriangles(tris, 0);
            }
            m_Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f * (Base + Length * 1.1f));
        }

        void Apply()
        {
            if (m_Mesh == null) return;
            int a = (thin + 1) % 3, b = (thin + 2) % 3;
            // fully closed: petals collapse onto the ring's rim (invisible: zero area), and the renderer is off
            float reach = Reach(m_Open) * Length;
            int idx = 0;
            foreach (int side in new[] { 1, -1 })
                for (int i = 0; i < Petals; i++)
                {
                    float t = (i + 0.5f) / Petals * Mathf.PI * 2f;
                    Vector2 r = new Vector2(Mathf.Cos(t), Mathf.Sin(t)), q = new Vector2(-r.y, r.x);
                    Vector2 basePt = r * Base, tip = r * (Base + reach), mid = r * (Base + reach * 0.42f);
                    float w = HalfWidth * Mathf.Clamp01(reach / Length * 1.5f);
                    Vector2[] pts = { basePt, mid - q * w, tip, mid + q * w };
                    foreach (Vector2 p2 in pts)
                    {
                        Vector3 p = Vector3.zero;
                        p[a] = p2.x;
                        p[b] = p2.y;
                        p[thin] = side * 0.5f;
                        m_Verts[idx++] = p;
                    }
                }
            m_Mesh.SetVertices(m_Verts);
            if (m_Renderer != null) m_Renderer.enabled = m_Open > 0.001f;
        }
    }
}
