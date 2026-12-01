using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Ch6 P2 §9.5 an inlet switch (<c>InteractionPoints/PoolInlet_&lt;id&gt;</c>, BoxCollider on this object).</summary>
    public sealed class PoolInlet : MonoBehaviour, IInteractable
    {
        [SerializeField] string inletId;

        public string Id => inletId;
        public void Configure(string id) => inletId = id;

        public string Verb
        {
            get
            {
                WaterSystem system = WaterSystem.Find();
                bool open = system != null && system.Rules != null && system.Rules.IsOpen(inletId);
                return UiText.Get(open ? "verb.inletClose" : "verb.inletOpen");
            }
        }

        public bool CanInteract
        {
            get
            {
                WaterSystem system = WaterSystem.Find();
                return system != null && system.CanUse;
            }
        }

        public void Interact()
        {
            WaterSystem system = WaterSystem.Find();
            if (system != null) system.Toggle(inletId);
        }
    }
}
