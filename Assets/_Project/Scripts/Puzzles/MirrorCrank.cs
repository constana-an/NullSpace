using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §3.3 / §5 a crank of a mirror: the interaction target (its collider is on this object). Interact (tap) turns
    /// the mirror one step; holding Interact for <see cref="HoldSeconds"/> previews the next step's shadow without
    /// turning. Refusals flash its renderers Signal Red. Its looks (child renderers) are a greybox placeholder.
    /// A crank of a continuous mirror (amendment §1) is grabbed instead (<see cref="IGrabTurnInteractable"/>): Interact
    /// takes hold, A / D turn, Interact / Esc lets go; the wheel turns while it is held.
    /// </summary>
    public class MirrorCrank : MonoBehaviour, IHoldPreviewInteractable, IGrabTurnInteractable
    {
        public const float HoldSeconds = 0.4f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] string crankId;
        [SerializeField] MirrorController mirror;
        [SerializeField] Renderer[] flashRenderers = new Renderer[0];

        MaterialPropertyBlock m_Block;
        bool m_Flashing;

        public string Id => crankId;
        public MirrorController Mirror => mirror;
        /// <summary>True while its refusal flash shows red (tests).</summary>
        public bool ShowingRed { get; private set; }

        public void Configure(string id, MirrorController controller, Renderer[] renderers)
        {
            crankId = id;
            mirror = controller;
            flashRenderers = renderers ?? new Renderer[0];
        }

        public string Verb => UiText.Get("verb.turnMirror");
        public bool CanInteract => mirror != null && !mirror.IsTurning && (!mirror.IsCranking || mirror.CrankId == crankId);

        // ---- continuous mirrors
        public bool GrabToTurn => mirror != null && mirror.IsContinuous;
        public bool IsGrabbed => mirror != null && mirror.IsCranking && mirror.CrankId == crankId;
        public bool TryGrab() => mirror != null && mirror.TryGrab(crankId) == MirrorTurnResult.Ok;
        public void Turn(float input, float deltaTime) { if (IsGrabbed) mirror.Crank(input, deltaTime); }
        public void TurnNotches(int notches) { if (IsGrabbed && notches != 0) mirror.TurnBy(notches * MirrorController.WheelNotchDegrees); }
        public void Release() { if (IsGrabbed) mirror.ReleaseCrank(); }
        public float PreviewHoldSeconds => HoldSeconds;

        public void Interact()
        {
            if (mirror == null) return;
            if (mirror.IsContinuous) { if (IsGrabbed) Release(); else TryGrab(); }
            else mirror.TryTurn(crankId);
        }

        public void BeginPreview()
        {
            if (mirror != null) mirror.BeginPreview();
        }

        public void EndPreview()
        {
            if (mirror != null) mirror.EndPreview();
        }

        void Update()
        {
            if (mirror == null) return;
            bool flash = Time.time < mirror.FlashUntil;
            bool red = flash && Mathf.Repeat((mirror.FlashUntil - Time.time) * 8f, 1f) < 0.5f;
            ShowingRed = red;
            if (!flash && !m_Flashing) return;
            m_Flashing = flash;
            m_Block ??= new MaterialPropertyBlock();
            foreach (Renderer r in flashRenderers)
            {
                if (r == null) continue;
                if (red)
                {
                    r.GetPropertyBlock(m_Block);
                    m_Block.SetColor(BaseColorId, NullSpacePalette.SignalRed * 1.6f);
                    r.SetPropertyBlock(m_Block);
                }
                else r.SetPropertyBlock(null);
            }
        }
    }
}
