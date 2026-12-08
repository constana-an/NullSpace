using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 stage machinery §1.3 a GO lever (<c>InteractionPoints/CueGo_&lt;id&gt;</c>: BoxCollider on this object, renderers
    /// <c>CueGo_&lt;id&gt;_Post</c> / <c>_Handle</c>). Interact = pull GO on the prompt book. With something in hand the
    /// carry system offers only slots, so it cannot be pulled then (one hand).
    /// </summary>
    public class CueGo : MonoBehaviour, IInteractable
    {
        [SerializeField] string leverId;
        [SerializeField] Transform handle;

        public string Id => leverId;

        public void Configure(string id, Transform handleTransform)
        {
            leverId = id;
            handle = handleTransform;
        }

        public string Verb
        {
            get
            {
                CueSystem system = CueSystem.Find();
                return UiText.Get(system != null && system.Busy ? "verb.cueBusy" : "verb.cueGo");
            }
        }

        public bool CanInteract => CueSystem.Find() != null;

        public void Interact()
        {
            CueSystem system = CueSystem.Find();
            if (system == null) return;
            if (system.Go(leverId) == CueGoRejection.None && handle != null) m_PullTime = Time.time;
        }

        float m_PullTime = -10f;

        void Update()
        {
            if (handle == null) return;
            // a short pull: down 50° and back over 0.6 s (presentation only)
            float t = Mathf.Clamp01((Time.time - m_PullTime) / 0.6f);
            float angle = Mathf.Sin(t * Mathf.PI) * 50f;
            handle.localRotation = Quaternion.Euler(angle, 0f, 0f);
        }
    }
}
