using System;
using System.Collections.Generic;
using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 carry §4 an item slot (<c>InteractionPoints/ItemSlot_&lt;id&gt;</c>: BoxCollider = the interaction box, renderer
    /// <c>_Base</c>; items set here are parented to <see cref="Seat"/>). With an item in hand: "place" (or "does not fit"
    /// with the reason toast); empty-handed with an item here that is not locked in: "take". While it holds an item it is
    /// an active <see cref="IPowerSource"/> (state set by <see cref="CarrySystem"/>).
    /// </summary>
    public class ItemSlot : MonoBehaviour, IInteractable, IPowerSource
    {
        [SerializeField] string slotId, roomId, acceptKind, acceptCode, nameKey;
        [SerializeField] bool locks;
        [SerializeField] List<string> powers = new List<string>();
        [SerializeField] Transform seat;

        public string Id => slotId;
        public string RoomId => roomId;
        public string AcceptKind => acceptKind;
        public string AcceptCode => acceptCode;
        public bool Locks => locks;
        public string NameKey => nameKey;
        public IReadOnlyList<string> Powers => powers;
        /// <summary>Where an item set here is parented (the place point, item bottom centre, yawed).</summary>
        public Transform Seat => seat != null ? seat : transform;

        public bool IsActive { get; private set; }
        public event Action<IPowerSource, bool> ActiveChanged;

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(string id, string room, string kind, string code, bool lockIn, string name, IEnumerable<string> targets, Transform seatPoint)
        {
            slotId = id;
            roomId = room;
            acceptKind = kind ?? "";
            acceptCode = code ?? "";
            locks = lockIn;
            nameKey = name ?? "";
            powers = new List<string>(targets ?? Array.Empty<string>());
            seat = seatPoint;
        }

        /// <summary><see cref="CarrySystem"/>: the slot holds an item (or no longer does).</summary>
        internal void SetActive(bool active)
        {
            if (active == IsActive) return;
            IsActive = active;
            ActiveChanged?.Invoke(this, active);
        }

        public string Verb
        {
            get
            {
                CarrySystem system = CarrySystem.Find();
                if (system == null) return "";
                string name = UiText.Get(string.IsNullOrEmpty(nameKey) ? "c7.slot.generic" : nameKey);
                if (system.Holding)
                    return system.Rejection(slotId) == ItemPlaceRejection.None
                        ? UiText.Get("verb.itemPlace", name)
                        : UiText.Get("verb.itemNoFit", name);
                return UiText.Get("verb.itemTake");
            }
        }

        public bool CanInteract
        {
            get
            {
                CarrySystem system = CarrySystem.Find();
                if (system == null) return false;
                if (system.Holding) return system.CanAim(slotId);
                string item = system.ItemIn(slotId);
                return item != null && system.CanTake(item);
            }
        }

        public void Interact()
        {
            CarrySystem system = CarrySystem.Find();
            if (system == null) return;
            if (system.Holding) system.Place(slotId);
            else if (system.ItemIn(slotId) is string item) system.Take(item);
        }
    }
}
