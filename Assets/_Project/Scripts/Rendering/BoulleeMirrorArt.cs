using NullSpace.Core;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 Boullée look of one mirror and its cranks (Blender props SM_Ch5_Mirror / SM_Ch5_Crank, ArtBible
    /// Chapter5_Props_A2.md §4). Presentation only: reads <see cref="MirrorController"/> (its greybox plate pivot, step,
    /// turn, refusal flash) and <see cref="MirrorCrank.ShowingRed"/>, and moves nothing but its own renderers' transforms:
    /// the mirror's <c>Mirror_Yaw</c> head follows the pivot's yaw (the tilt is a level constant, set at generation);
    /// each hand-wheel is geared to the continuous yaw. Only the handle coasts after input stops.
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

        float m_LastYaw, m_Velocity, m_SettleAge, m_Impulse;
        bool m_Sampled, m_WasCranking;
        public float CoastDegrees { get; private set; }
        const float Gear = WheelStepDegrees / MirrorController.DefaultTurnSpeed;
        public const float SettleSeconds = .52f;

        public static float Coast(float velocity, float seconds)
        {
            if (seconds <= 0 || seconds >= SettleSeconds) return 0;
            float t = seconds / SettleSeconds;
            return Mathf.Clamp(velocity, -145, 145) * .092f * Mathf.Sin(3 * Mathf.PI * t) * (1 - t) * (1 - t);
        }

        void OnDisable()
        {
            m_Sampled = false;
            m_Velocity = m_Impulse = CoastDegrees = 0;
        }

        void DriveWheel()
        {
            float dt = Time.deltaTime;
            if (GamePause.IsPaused || dt <= 0f) return;
            float delta = mirror.Yaw - m_LastYaw;
            bool drive = mirror.IsCranking && m_Sampled && Mathf.Abs(delta) > .0001f;
            bool restored = !mirror.IsCranking && Mathf.Abs(delta) > .0001f;
            if (restored || !m_Sampled || mirror.FlashUntil > Time.time ||
                ComfortSettings.Rotation == RotationComfort.ReducedMotion)
            {
                m_Impulse = m_Velocity = 0;
            }
            else if (drive)
            {
                m_Velocity = Gear * delta / dt;
                m_Impulse = 0;
            }
            else if (m_WasCranking && m_Velocity != 0)
            {
                m_Impulse = m_Velocity;
                m_Velocity = m_SettleAge = 0;
            }
            m_SettleAge += dt;
            CoastDegrees = Coast(m_Impulse, m_SettleAge);
            m_WasCranking = mirror.IsCranking;
            m_LastYaw = mirror.Yaw;
            m_Sampled = true;
        }
        float m_LastFlash = float.NegativeInfinity;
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

            DriveWheel();
            float shake = 0f;
            if (mirror.FlashUntil > Time.time)
            {
                float t = MirrorController.FlashSeconds - (mirror.FlashUntil - Time.time);
                shake = 8f * Mathf.Sin(t / MirrorController.FlashSeconds * Mathf.PI * 4f) * (1f - t / MirrorController.FlashSeconds);
            }
            WheelDegrees = (mirror.Yaw - mirror.InitialYaw) * Gear + CoastDegrees + shake;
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
