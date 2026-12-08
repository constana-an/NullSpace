using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 carry §4 a hand-held item (<c>Item_&lt;id&gt;</c>: BoxCollider on this object, the look is child renderers and
    /// a runtime code label). Offered as "take" while the player's hands are free; everything else is <see cref="CarrySystem"/>.
    /// </summary>
    public class CarryItem : MonoBehaviour, IInteractable
    {
        [SerializeField] string itemId, kind, code;

        public string Id => itemId;
        public string Kind => kind;
        public string Code => code;

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(string id, string itemKind, string itemCode)
        {
            itemId = id;
            kind = itemKind;
            code = itemCode ?? "";
        }

        public string Verb => UiText.Get("verb.itemTake");

        public bool CanInteract
        {
            get
            {
                CarrySystem system = CarrySystem.Find();
                return system != null && system.CanTake(itemId);
            }
        }

        public void Interact() => CarrySystem.Find()?.Take(itemId);
    }
}
