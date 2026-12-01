using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §7 a lamp stand (<c>LampSocket_&lt;id&gt;</c>, BoxCollider on this object). With a lantern in hand and the
    /// stand empty: "set on stand"; empty-handed with a lantern on it: "pick up" (the stand forwards to that lantern).
    /// </summary>
    public class LampSocket : MonoBehaviour, IInteractable
    {
        /// <summary>A lantern on a stand stands this high (the stand's top).</summary>
        public const float TopHeight = 0.15f;

        [SerializeField] string socketId;

        public string Id => socketId;

        public void Configure(string id) => socketId = id;

        /// <summary>Where a lantern on this stand is parented (the stand's top centre).</summary>
        public Transform Seat => transform;

        public string Verb
        {
            get
            {
                ShojiSystem system = ShojiSystem.Find();
                return UiText.Get(system != null && system.Carrying ? "verb.lampSocket" : "verb.lampPickUp");
            }
        }

        public bool CanInteract
        {
            get
            {
                ShojiSystem system = ShojiSystem.Find();
                if (system == null) return false;
                if (system.Carrying) return system.CanSetOn(socketId);
                string lamp = system.LampOn(socketId);
                return lamp != null && system.CanPickUp(lamp);
            }
        }

        public void Interact()
        {
            ShojiSystem system = ShojiSystem.Find();
            if (system == null) return;
            if (system.Carrying) system.SetOn(socketId);
            else if (system.LampOn(socketId) is string lamp) system.PickUp(lamp);
        }
    }
}
