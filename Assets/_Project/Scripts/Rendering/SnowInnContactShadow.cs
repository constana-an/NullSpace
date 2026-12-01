using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 6 SnowInn_v1 contact shadow (review r1 P1-3): the compiled rooms' light is baked, so a box that moves
    /// (pushed, sliding along an ice slot, dropped by a melt) has no shadow on the baked floor and floats. A soft dark
    /// quad under the box, laid on whatever is below it (a ray along world down, the box's own colliders and triggers
    /// skipped), fading as the box rises. Presentation only: a mesh renderer with no collider; never moves the box.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class SnowInnContactShadow : MonoBehaviour
    {
        public const string ObjectName = "SnowInnContactShadow";

        /// <summary>SHD_SnowInn_Blob material (set by the SnowInn style).</summary>
        public Material Material;
        /// <summary>How far above the floor (m, from the box's bottom) the shadow fades out.</summary>
        public float FadeHeight = 1.2f;

        Transform m_Blob;
        Renderer m_BlobRenderer;
        Collider[] m_Own;
        MaterialPropertyBlock m_Block;
        readonly RaycastHit[] m_Hits = new RaycastHit[8];
        static readonly int Strength = Shader.PropertyToID("_Strength");

        void Start()
        {
            m_Own = GetComponentsInChildren<Collider>(true);
            var go = new GameObject(ObjectName);
            go.transform.SetParent(transform.parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            m_Blob = go.transform;
            m_BlobRenderer = r;
            m_Block = new MaterialPropertyBlock();
        }

        void OnDestroy()
        {
            if (m_Blob != null) Destroy(m_Blob.gameObject);
        }

        void LateUpdate()
        {
            if (m_Blob == null) return;
            Bounds b = Bounds();
            float half = b.extents.y;
            int n = Physics.RaycastNonAlloc(b.center, Vector3.down, m_Hits, half + FadeHeight + 0.5f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            RaycastHit hit = default;
            for (int i = 0; i < n; i++)
            {
                if (IsOwn(m_Hits[i].collider) || m_Hits[i].distance >= best) continue;
                best = m_Hits[i].distance;
                hit = m_Hits[i];
            }
            bool show = best < float.MaxValue && gameObject.activeInHierarchy;
            m_BlobRenderer.enabled = show;
            if (!show) return;
            float height = Mathf.Max(0f, best - half);
            float fade = 1f - Mathf.Clamp01(height / FadeHeight);
            m_Blob.SetPositionAndRotation(hit.point + hit.normal * 0.006f, Quaternion.LookRotation(-hit.normal));
            float size = Mathf.Max(b.size.x, b.size.z) * (1.35f + height * 0.4f);
            m_Blob.localScale = new Vector3(size, size, 1f);
            m_Block.SetFloat(Strength, fade);
            m_BlobRenderer.SetPropertyBlock(m_Block);
        }

        bool IsOwn(Collider c)
        {
            foreach (Collider o in m_Own)
                if (o == c) return true;
            return false;
        }

        Bounds Bounds()
        {
            Bounds b = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            foreach (Collider c in m_Own)
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
            return b;
        }
    }
}
