using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §6.1 the stone lantern's bell (<c>InteractionPoints/Lantern_&lt;id&gt;</c>, its BoxCollider is on this
    /// object): offered while the player stands in the start circle and the trail is not replaying / held; pulling it is
    /// <see cref="FootprintSystem.Ring"/>. The bell part swings for a moment when pulled (greybox look).
    /// </summary>
    public class FootprintBell : MonoBehaviour, IInteractable
    {
        [SerializeField] string trailId;
        [SerializeField] Transform bell;

        float m_Swing;

        public string Id => trailId;
        public Transform BellPart => bell;

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(string id, Transform bellPart)
        {
            trailId = id;
            bell = bellPart;
        }

        public string Verb => UiText.Get("verb.ringBell");

        public bool CanInteract
        {
            get
            {
                FootprintSystem system = FootprintSystem.Find();
                return system != null && system.CanRing(trailId);
            }
        }

        public void Interact()
        {
            FootprintSystem system = FootprintSystem.Find();
            if (system == null) return;
            system.Ring(trailId);
            m_Swing = 1f;
        }

        void Update()
        {
            if (bell == null || m_Swing <= 0f) return;
            m_Swing = Mathf.Max(0f, m_Swing - Time.deltaTime * 1.2f);
            float angle = Mathf.Sin((1f - m_Swing) * 18f) * 20f * m_Swing;
            bell.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
