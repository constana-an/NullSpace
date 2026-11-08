using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Player
{
    /// <summary>
    /// Interaction ray from the view centre. Tracks the <see cref="IInteractable"/> under the crosshair for the HUD
    /// and fires it on request. The nearest non-trigger hit blocks the ray, so walls hide what is behind them.
    /// </summary>
    public class InteractionController : MonoBehaviour
    {
        [SerializeField] PlayerTuning tuning;
        [SerializeField] Transform viewOrigin;
        [SerializeField] Collider ownCollider;

        readonly RaycastHit[] m_Hits = new RaycastHit[16];

        public PlayerTuning Tuning { get => tuning; set => tuning = value; }
        public Transform ViewOrigin { get => viewOrigin; set => viewOrigin = value; }
        public Collider OwnCollider { get => ownCollider; set => ownCollider = value; }

        public IInteractable CurrentTarget { get; private set; }

        public float TargetDistance { get; private set; } = float.PositiveInfinity;
        public void RefreshTarget() => CurrentTarget = Probe();

        void Update() => RefreshTarget();

        public bool TryInteract()
        {
            CurrentTarget = Probe();
            if (CurrentTarget == null) return false;
            CurrentTarget.Interact();
            return true;
        }

        IInteractable Probe()
        {
            TargetDistance = float.PositiveInfinity;
            int count = Physics.RaycastNonAlloc(viewOrigin.position, viewOrigin.forward, m_Hits, tuning.interactDistance,
                ~0, QueryTriggerInteraction.Ignore);

            Collider nearest = null;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (m_Hits[i].collider == ownCollider || m_Hits[i].distance >= best) continue;
                best = m_Hits[i].distance;
                nearest = m_Hits[i].collider;
            }

            if (nearest == null) return null;
            var interactable = nearest.GetComponentInParent<IInteractable>();
            if (interactable == null || !interactable.CanInteract) return null;
            TargetDistance = best;
            return interactable;
        }
    }
}
