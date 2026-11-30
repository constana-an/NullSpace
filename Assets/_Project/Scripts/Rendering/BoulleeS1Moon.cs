using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 look pass 2 (c5-look2, 2026-11-29; user: "S1's night moon is a glowing disc, give it H1's moon face"):
    /// S1's night moon drawn with the hall's SHD_Boullee_Moon (disc, maria, aureole) instead of the compiled emissive
    /// disc (S1@Night is compiled with moonDisc 0). The shader reads its direction and strength from
    /// <c>_BoulleeDomeMoon</c>; here that value is set on this renderer only (a property block), so the global the H1
    /// dome reveal drives is never touched. Drawn only for the player camera, at night, while the player is in S1.
    /// Presentation only.
    /// </summary>
    public sealed class BoulleeS1Moon : MonoBehaviour
    {
        static readonly int MoonId = Shader.PropertyToID("_BoulleeDomeMoon");

        [SerializeField] Renderer target;
        [SerializeField] Vector3 towardsMoon = new Vector3(0.457f, 0.407f, -0.791f);
        [SerializeField] float strength = 0.10f;
        [SerializeField] Bounds room;

        Camera m_Player;
        PlayerMotor m_Body;
        MaterialPropertyBlock m_Block;

        public bool ShownLastFrame { get; private set; }

        public void Configure(Renderer moon, Vector3 towards, float peak, Bounds s1)
        {
            target = moon;
            towardsMoon = towards;
            strength = peak;
            room = s1;
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBegin;
            RenderPipelineManager.endCameraRendering += OnEnd;
            m_Block ??= new MaterialPropertyBlock();
            if (target != null)
            {
                m_Block.SetVector(MoonId, new Vector4(towardsMoon.x, towardsMoon.y, towardsMoon.z, strength));
                target.SetPropertyBlock(m_Block);
                target.enabled = false;
            }
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBegin;
            RenderPipelineManager.endCameraRendering -= OnEnd;
        }

        void OnBegin(ScriptableRenderContext _, Camera cam)
        {
            if (target == null) return;
            if (m_Player == null)
            {
                PlayerCamera pc = FindAnyObjectByType<PlayerCamera>();
                if (pc != null) m_Player = pc.GetComponent<Camera>();
            }
            if (m_Body == null) m_Body = FindAnyObjectByType<PlayerMotor>();
            bool show = cam != null && cam == m_Player && LevelTime.LevelCurrent == TimeOfDay.Night
                        && m_Body != null && room.Contains(m_Body.transform.position);
            target.enabled = show;
            if (cam == m_Player) ShownLastFrame = show;
        }

        void OnEnd(ScriptableRenderContext _, Camera cam)
        {
            if (target != null) target.enabled = false;
        }
    }
}
