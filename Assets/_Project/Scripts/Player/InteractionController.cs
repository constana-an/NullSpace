using NullSpace.Core;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Player
{
    /// <summary>
    /// Ch6 P2 §7.4: takes over the choice of target while something is held (the shoji lantern). Gets the nearest
    /// non-trigger hit of the interaction ray (<paramref name="hasHit"/> false = nothing within reach) and the
    /// <see cref="IInteractable"/> on it (null if none, whether or not it can interact now); returns the target to offer.
    /// </summary>
    public interface IInteractionOverride
    {
        IInteractable Resolve(IInteractable probed, bool hasHit, in RaycastHit hit);
    }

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

        /// <summary>Ch6 P2 §7.4: while set, decides the target (one holder at a time; null = the normal rule).</summary>
        public IInteractionOverride Override { get; set; }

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
            int nearestIndex = -1;
            for (int i = 0; i < count; i++)
            {
                if (m_Hits[i].collider == ownCollider || m_Hits[i].distance >= best || PoolWater.Is(m_Hits[i].collider)) continue;
                best = m_Hits[i].distance;
                nearest = m_Hits[i].collider;
                nearestIndex = i;
            }

            if (Override != null)
            {
                IInteractable probed = nearest != null ? nearest.GetComponentInParent<IInteractable>() : null;
                RaycastHit hit = nearestIndex >= 0 ? m_Hits[nearestIndex] : default;
                IInteractable chosen = Override.Resolve(probed, nearest != null, hit);
                if (chosen != null) TargetDistance = nearest != null ? best : 0f;
                return chosen;
            }

            if (nearest == null) return null;
            var interactable = nearest.GetComponentInParent<IInteractable>();
            if (interactable == null || !interactable.CanInteract) return null;
            TargetDistance = best;
            return interactable;
        }
    }
}
