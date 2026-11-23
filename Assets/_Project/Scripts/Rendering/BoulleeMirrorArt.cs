using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 Boullée look of one mirror and its cranks (Blender props SM_Ch5_Mirror / SM_Ch5_Crank, ArtBible
    /// Chapter5_Props_A2.md §4). Presentation only: reads <see cref="MirrorController"/> (its greybox plate pivot, step,
    /// turn, refusal flash) and <see cref="MirrorCrank.ShowingRed"/>, and moves nothing but its own renderers' transforms:
    /// the mirror's <c>Mirror_Yaw</c> head follows the pivot's yaw (the tilt is a level constant, set at generation);
    /// each crank's Signal-Red wheel (A4: a low horizontal hand-wheel) turns −90° per step with the 0.45 s turn, shakes ±8° on a refusal and flashes red.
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
        [SerializeField] Vector3[] wheelAxes = new Vector3[0];          // in the wheel's parent space (A4)
        [SerializeField] Quaternion[] wheelBase = new Quaternion[0];
        [SerializeField] Renderer beam;          // A10: the reflected shaft (SHD_Boullee_Beam), told the light's direction

        int m_Turns;
        float m_TurnStart = -1f, m_LastFlash = float.NegativeInfinity;
        MaterialPropertyBlock m_Block, m_BeamBlock;
        static readonly int BeamDirId = Shader.PropertyToID("_BeamDir");

        public float YawDegrees { get; private set; }
        public float WheelDegrees { get; private set; }

        public void Configure(MirrorController controller, Transform platePivot, Transform yaw, MirrorCrank[] crankList,
            Transform[] wheelList, Renderer[] wheelRendererList, Vector3[] wheelAxisList = null)
        {
            mirror = controller;
            pivot = platePivot;
            yawHead = yaw;
            cranks = crankList ?? new MirrorCrank[0];
            wheels = wheelList ?? new Transform[0];
            wheelRenderers = wheelRendererList ?? new Renderer[0];
            // A4: the low crank's hand-wheel is horizontal (spins about its parent's up); the A3 wheel spun about local z
            wheelAxes = new Vector3[wheels.Length];
            wheelBase = new Quaternion[wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
            {
                wheelAxes[i] = wheelAxisList != null && i < wheelAxisList.Length ? wheelAxisList[i].normalized : Vector3.forward;
                wheelBase[i] = wheels[i] != null ? wheels[i].localRotation : Quaternion.identity;
            }
        }

        /// <summary>A10 (Ch5_A10_Plan P0.3): the reflected shaft's renderer; its volume is shadowed by the casters along
        /// the mirror's current light direction (SHD_Boullee_Beam).</summary>
        public void ConfigureBeam(Renderer beamRenderer) => beam = beamRenderer;

        void LateUpdate()
        {
            if (mirror == null) return;
            if (beam != null)
            {
                m_BeamBlock ??= new MaterialPropertyBlock();
                beam.GetPropertyBlock(m_BeamBlock);
                m_BeamBlock.SetVector(BeamDirId, mirror.CurrentLight);
                beam.SetPropertyBlock(m_BeamBlock);
            }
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
            for (int i = 0; i < wheels.Length; i++)
            {
                if (wheels[i] == null) continue;
                Vector3 axis = i < wheelAxes.Length ? wheelAxes[i] : Vector3.forward;
                Quaternion b = i < wheelBase.Length ? wheelBase[i] : Quaternion.identity;
                wheels[i].localRotation = Quaternion.AngleAxis(WheelDegrees, axis) * b;
            }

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
