using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Ch6 P2 §9.2 a valve wheel (<c>InteractionPoints/PoolValve_&lt;id&gt;</c>, BoxCollider on this object). Always
    /// offered: while the water moves, turning it only says so.</summary>
    public sealed class PoolValve : MonoBehaviour, IInteractable
    {
        [SerializeField] string valveId;

        public string Id => valveId;
        public void Configure(string id) => valveId = id;
        public string Verb => UiText.Get("verb.turnValve");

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
            if (system != null) system.Turn(valveId);
        }
    }
}
