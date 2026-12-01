using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §7 a portable paper lantern (<c>Lamp_&lt;id&gt;</c>: its BoxCollider is on this object, the look is child
    /// renderers + a point light). Offered as "pick up" while the player's hands are free; everything else is
    /// <see cref="ShojiSystem"/>.
    /// </summary>
    public class ShojiLamp : MonoBehaviour, IInteractable
    {
        [SerializeField] string lampId;

        public string Id => lampId;

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(string id) => lampId = id;

        public string Verb => UiText.Get("verb.lampPickUp");

        public bool CanInteract
        {
            get
            {
                ShojiSystem system = ShojiSystem.Find();
                return system != null && system.CanPickUp(lampId);
            }
        }

        public void Interact() => ShojiSystem.Find()?.PickUp(lampId);
    }
}
