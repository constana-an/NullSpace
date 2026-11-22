using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 Boullée look of one mirror and its cranks (Blender props SM_Ch5_Mirror / SM_Ch5_Crank, ArtBible
    /// Chapter5_Props_A2.md §4). Presentation only: reads <see cref="MirrorController"/> (its greybox plate pivot, step,
    /// turn, refusal flash) and <see cref="MirrorCrank.ShowingRed"/>, and moves nothing but its own renderers' transforms:
    /// the mirror's <c>Mirror_Yaw</c> head follows the pivot's yaw (the tilt is a level constant, set at generation);
    /// each crank's Signal-Red wheel turns −90° per step with the 0.45 s turn, shakes ±8° on a refusal and flashes red.
    /// </summary>
    [DefaultExecutionOrder(60)] // after MirrorController (30)
    public sealed class BoulleeMirrorArt : MonoBehaviour
    {
        public const float WheelStepDegrees = -90f;
        static readonly int FlashId = Shader.PropertyToID("_Flash");

        [SerializeField] MirrorController mirror;
        [SerializeField] Transform pivot;
        [SerializeField] Transform yawHead;
        [SerializeField] MirrorCrank[] cranks = new MirrorCrank[0];
        [SerializeField] Transform[] wheels = new Transform[0];
        [SerializeField] Renderer[] wheelRenderers = new Renderer[0];

        int m_Turns;
        float m_TurnStart = -1f, m_LastFlash = float.NegativeInfinity;
        MaterialPropertyBlock m_Block;

        public float YawDegrees { get; private set; }
        public float WheelDegrees { get; private set; }

        public void Configure(MirrorController controller, Transform platePivot, Transform yaw, MirrorCrank[] crankList,
            Transform[] wheelList, Renderer[] wheelRendererList)
        {
            mirror = controller;
            pivot = platePivot;
            yawHead = yaw;
            cranks = crankList ?? new MirrorCrank[0];
            wheels = wheelList ?? new Transform[0];
            wheelRenderers = wheelRendererList ?? new Renderer[0];
        }

        void LateUpdate()
        {
            if (mirror == null) return;
            if (pivot != null && yawHead != null)
            {
                Vector3 f = pivot.forward;
                YawDegrees = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                yawHead.localRotation = Quaternion.Euler(0f, YawDegrees, 0f);
            }

            // wheel: whole steps done (TurnCount) plus the running turn's eased fraction
            if (mirror.IsTurning && m_TurnStart < 0f) m_TurnStart = Time.time;
            if (!mirror.IsTurning) m_TurnStart = -1f;
            m_Turns = mirror.TurnCount;
            float running = m_TurnStart >= 0f ? Mathf.SmoothStep(0f, 1f, (Time.time - m_TurnStart) / 0.45f) : 0f;
            float shake = 0f;
            if (mirror.FlashUntil > Time.time)
            {
                float t = MirrorController.FlashSeconds - (mirror.FlashUntil - Time.time);
                shake = 8f * Mathf.Sin(t / MirrorController.FlashSeconds * Mathf.PI * 4f) * (1f - t / MirrorController.FlashSeconds);
            }
            WheelDegrees = (m_Turns + running) * WheelStepDegrees + shake;
            foreach (Transform w in wheels)
                if (w != null) w.localRotation = Quaternion.Euler(0f, 0f, WheelDegrees);

            bool red = false;
            foreach (MirrorCrank c in cranks) red |= c != null && c.ShowingRed;
            if (!red && m_LastFlash < 0f) return;
            m_Block ??= new MaterialPropertyBlock();
            foreach (Renderer r in wheelRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetFloat(FlashId, red ? 1f : 0f);
                r.SetPropertyBlock(m_Block);
            }
            m_LastFlash = red ? Time.time : -1f;
        }
    }
}
