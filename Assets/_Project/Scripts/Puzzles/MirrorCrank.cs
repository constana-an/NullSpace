using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §3.3 / §5 a crank of a mirror (amendment §1): the interaction target (its collider is on this object),
    /// grabbed via <see cref="IGrabTurnInteractable"/> — Interact takes hold, A / D turn, Interact / Esc lets go; the
    /// wheel turns while it is held. Refusals flash its renderers Signal Red. Its looks (child renderers) are a greybox
    /// placeholder.
    /// </summary>
    public class MirrorCrank : MonoBehaviour, IGrabTurnInteractable
    {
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
        public bool CanInteract => mirror != null && (!mirror.IsCranking || mirror.CrankId == crankId);

        public bool GrabToTurn => mirror != null;
        public bool IsGrabbed => mirror != null && mirror.IsCranking && mirror.CrankId == crankId;
        public bool TryGrab() => mirror != null && mirror.TryGrab(crankId) == MirrorTurnResult.Ok;
        public void Turn(float input, float deltaTime) { if (IsGrabbed) mirror.Crank(input, deltaTime); }
        public void TurnNotches(int notches) { if (IsGrabbed && notches != 0) mirror.TurnBy(notches * MirrorController.WheelNotchDegrees); }
        public void Release() { if (IsGrabbed) mirror.ReleaseCrank(); }

        public void Interact()
        {
            if (mirror == null) return;
            if (IsGrabbed) Release(); else TryGrab();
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
