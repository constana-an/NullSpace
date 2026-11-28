using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 §1.4 one ice block (<c>rooms[].ice[]</c>): a solid <see cref="BoxCollider"/> in the room's <c>Collision/</c>
    /// (<c>Collision/Ice_&lt;id&gt;</c>: blocks the player, boxes, light and the crosshair) and a renderer
    /// <c>Geometry/Ice_&lt;id&gt;</c>. This component sits on <c>InteractionPoints/IceBlock_&lt;id&gt;</c> and only does the
    /// presentation; <see cref="SteamSystem"/> decides when it melts. <see cref="Melt"/> plays a 0.4 s fade (reduced
    /// motion: instant) and then turns the collider off; <see cref="Refreeze"/> puts it back at once.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IceBlock : MonoBehaviour
    {
        public const string ObjectPrefix = "IceBlock_";
        /// <summary>Name of the renderer (in <c>Geometry/</c>) and of the collider (in <c>Collision/</c>).</summary>
        public const string PartPrefix = "Ice_";
        public const float MeltAnimationSeconds = 0.4f;
        const float SolidAlpha = 0.82f, ProgressAlpha = 0.4f;

        [SerializeField] string m_Id;
        [SerializeField] string m_RoomId;
        [SerializeField] string m_Seal;
        [SerializeField] BoxCollider m_Collider;
        [SerializeField] Renderer m_Renderer;

        public string Id => m_Id;
        public string RoomId => m_RoomId;
        /// <summary>Socket id the block fills (empty for a box block).</summary>
        public string Seal => m_Seal;
        public BoxCollider Collider => m_Collider;
        public Renderer Renderer => m_Renderer;

        /// <summary>Melted (the collider is off or will be when the fade ends).</summary>
        public bool IsMelted { get; private set; }
        /// <summary>The collider still blocks (false once melted and the fade has ended).</summary>
        public bool IsSolid => m_Collider != null && m_Collider.enabled;
        /// <summary>Steam progress shown on the block, 0..1.</summary>
        public float ShownProgress { get; private set; }

        float m_MeltLeft;
        Material m_Material;
        Color m_BaseColor;
        Vector3 m_BaseScale;

        public void Configure(string id, string roomId, string seal, BoxCollider collider, Renderer renderer)
        {
            m_Id = id;
            m_RoomId = roomId;
            m_Seal = seal ?? "";
            m_Collider = collider;
            m_Renderer = renderer;
        }

        void Awake()
        {
            if (m_Renderer != null)
            {
                m_Material = m_Renderer.material; // per-block instance: alpha follows its own progress
                string property = ColorProperty(m_Material);
                m_BaseColor = property != null ? m_Material.GetColor(property) : Color.white;
                m_BaseScale = m_Renderer.transform.localScale;
            }
        }

        void OnDestroy()
        {
            if (m_Material != null) Destroy(m_Material);
        }

        static string ColorProperty(Material material) =>
            material == null ? null : material.HasProperty("_BaseColor") ? "_BaseColor" : material.HasProperty("_Color") ? "_Color" : null;

        /// <summary>Shows how far the steam has got (0 = solid look, 1 = about to melt). Ignored once melted.</summary>
        public void SetProgress(float progress01)
        {
            if (IsMelted) return;
            ShownProgress = Mathf.Clamp01(progress01);
            ApplyLook(Mathf.Lerp(SolidAlpha, ProgressAlpha, ShownProgress), 1f);
        }

        /// <summary>Starts melting: fade (instant in reduced motion or with <paramref name="instant"/>), then the collider goes.</summary>
        public void Melt(bool instant = false)
        {
            if (IsMelted) return;
            IsMelted = true;
            ShownProgress = 1f;
            if (instant || ComfortSettings.Rotation == RotationComfort.ReducedMotion) Finish();
            else m_MeltLeft = MeltAnimationSeconds;
        }

        /// <summary>Back to solid at once (Reset, zone reset, Undo, checkpoint load); a running fade is dropped.</summary>
        public void Refreeze()
        {
            IsMelted = false;
            m_MeltLeft = 0f;
            ShownProgress = 0f;
            if (m_Collider != null) m_Collider.enabled = true;
            if (m_Renderer != null) m_Renderer.enabled = true;
            ApplyLook(SolidAlpha, 1f);
        }

        void Update()
        {
            if (m_MeltLeft <= 0f) return;
            m_MeltLeft -= Time.deltaTime;
            if (m_MeltLeft <= 0f) { Finish(); return; }
            float t = 1f - m_MeltLeft / MeltAnimationSeconds;
            ApplyLook(Mathf.Lerp(ProgressAlpha, 0f, t), Mathf.Lerp(1f, 0.85f, t));
        }

        void Finish()
        {
            m_MeltLeft = 0f;
            if (m_Collider != null) m_Collider.enabled = false;
            if (m_Renderer != null) m_Renderer.enabled = false;
            ApplyLook(0f, 1f);
        }

        void ApplyLook(float alpha, float scale)
        {
            if (m_Material == null) return;
            string property = ColorProperty(m_Material);
            if (property != null)
            {
                Color c = m_BaseColor;
                c.a = alpha;
                m_Material.SetColor(property, c);
            }
            if (m_Renderer != null) m_Renderer.transform.localScale = m_BaseScale * scale;
        }
    }
}
