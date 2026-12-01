using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §8.4 a snow bucket's pull handle (<c>InteractionPoints/SnowLever_&lt;bucket&gt;</c>, its BoxCollider is on
    /// this object): hangs on a cord above head height, offered while the bucket holds snow; pulling it is
    /// <see cref="SnowSystem.Dump"/>. The handle dips for a moment when pulled (greybox look).
    /// </summary>
    public class SnowLever : MonoBehaviour, IInteractable
    {
        [SerializeField] string bucketId;
        [SerializeField] Transform handle;

        float m_Pull;
        Vector3 m_Rest;
        bool m_HasRest;

        public string Id => bucketId;
        public int PullCount { get; private set; }

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(string id, Transform handlePart)
        {
            bucketId = id;
            handle = handlePart;
        }

        public string Verb => UiText.Get("verb.dumpSnow");

        public bool CanInteract
        {
            get
            {
                SnowSystem system = SnowSystem.Find();
                return system != null && system.CanDump(bucketId);
            }
        }

        public void Interact()
        {
            SnowSystem system = SnowSystem.Find();
            if (system == null || !system.Dump(bucketId)) return;
            PullCount++;
            m_Pull = 1f;
        }

        void Update()
        {
            if (handle == null) return;
            if (!m_HasRest) { m_Rest = handle.localPosition; m_HasRest = true; }
            if (m_Pull <= 0f) return;
            m_Pull = Mathf.Max(0f, m_Pull - Time.deltaTime * 2.5f);
            handle.localPosition = m_Rest + Vector3.down * (0.18f * Mathf.Sin(m_Pull * Mathf.PI));
        }
    }
}
