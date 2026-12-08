using System;
using System.Collections.Generic;
using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 carry §4 an item slot (<c>InteractionPoints/ItemSlot_&lt;id&gt;</c>: BoxCollider = the interaction box, renderer
    /// <c>_Base</c>; items set here are parented to <see cref="Seat"/>). With an item in hand: "place", "swap" when it holds
    /// another item it would take the held one instead of (batch 1), or "does not fit" with the reason toast; empty-handed
    /// with an item here that is not locked in: "take"; empty-handed on an empty slot: its name + "(empty)", interact = a
    /// toast saying what it takes (batch 1, slice playtest 2026-12-08). While it holds an item it is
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

        /// <summary>The slot's HUD name (<c>nameKey</c>, or the generic "SLOT").</summary>
        public string DisplayName => UiText.Get(string.IsNullOrEmpty(nameKey) ? "c7.slot.generic" : nameKey);

        public string Verb
        {
            get
            {
                CarrySystem system = CarrySystem.Find();
                if (system == null) return "";
                string name = DisplayName;
                if (system.Holding)
                {
                    if (system.Rejection(slotId) == ItemPlaceRejection.None) return UiText.Get("verb.itemPlace", name);
                    if (system.CanSwap(slotId)) return UiText.Get("verb.itemSwap", system.KindName(system.ItemIn(slotId)).ToUpperInvariant());
                    return UiText.Get("verb.itemNoFit", name);
                }
                // batch 1 (slice playtest 2026-12-08): an empty slot names itself, so the player can find it
                return system.ItemIn(slotId) == null ? UiText.Get("verb.itemSlotEmpty", name) : UiText.Get("verb.itemTake");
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
                return item != null ? system.CanTake(item) : system.CanBrowse(slotId);
            }
        }

        public void Interact()
        {
            CarrySystem system = CarrySystem.Find();
            if (system == null) return;
            if (system.Holding) system.Place(slotId); // places, swaps, or says why not
            else if (system.ItemIn(slotId) is string item) system.Take(item);
            else system.DescribeSlot(slotId);
        }
    }
}
