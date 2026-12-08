using System;

namespace NullSpace.Puzzles
{
    /// <summary>Ch7 carry §2: where an item is. Chapter 7 items are never on the floor.</summary>
    public enum ItemPlace { Slot, Hand }

    /// <summary>Ch7 carry §2.2 why the interact key could not place the held item.</summary>
    public enum ItemPlaceRejection { None, WrongKind, WrongCode, Occupied, Locked, NothingHeld }

    /// <summary>Ch7 carry: an item's place (in hand, or in a slot by id).</summary>
    public readonly struct ItemLocation : IEquatable<ItemLocation>
    {
        public readonly ItemPlace Place;
        public readonly string SlotId;

        ItemLocation(ItemPlace place, string slot) { Place = place; SlotId = slot; }

        public static ItemLocation Hand => new ItemLocation(ItemPlace.Hand, null);
        public static ItemLocation InSlot(string slotId) => new ItemLocation(ItemPlace.Slot, slotId);

        /// <summary>Log form: <c>hand</c> or <c>slot:Locker_03</c>.</summary>
        public override string ToString() => Place == ItemPlace.Hand ? "hand" : "slot:" + SlotId;

        public bool Equals(ItemLocation o) => Place == o.Place && (Place == ItemPlace.Hand || SlotId == o.SlotId);
        public override bool Equals(object obj) => obj is ItemLocation o && Equals(o);
        public override int GetHashCode() => Place == ItemPlace.Hand ? 1 : (SlotId ?? "").GetHashCode();
    }

    /// <summary>Ch7 carry pure rules (EditMode tests).</summary>
    public static class CarryRules
    {
        /// <summary>
        /// §2.2: may an item of <paramref name="kind"/> / <paramref name="code"/> go into a slot accepting
        /// <paramref name="acceptKind"/> / <paramref name="acceptCode"/> (empty = anything) that already holds
        /// <paramref name="occupant"/> (null = empty)? A locked slot holds its item for good.
        /// </summary>
        public static ItemPlaceRejection CanPlace(string acceptKind, string acceptCode, string kind, string code, string occupant, bool locked)
        {
            if (kind == null) return ItemPlaceRejection.NothingHeld;
            if (locked) return ItemPlaceRejection.Locked;
            if (occupant != null) return ItemPlaceRejection.Occupied;
            if (!string.IsNullOrEmpty(acceptKind) && acceptKind != kind) return ItemPlaceRejection.WrongKind;
            if (!string.IsNullOrEmpty(acceptCode) && acceptCode != code) return ItemPlaceRejection.WrongCode;
            return ItemPlaceRejection.None;
        }

        /// <summary>
        /// Batch 1 (slice playtest 2026-12-08, "one hand"): the held item may be swapped with <paramref name="occupant"/>
        /// (the held one goes in, the occupant comes to hand) when the slot is occupied, not locked and takes the held item.
        /// </summary>
        public static bool CanSwap(string acceptKind, string acceptCode, string kind, string code, string occupant, bool locked) =>
            kind != null && occupant != null && !locked && Accepts(acceptKind, acceptCode, kind, code);

        /// <summary>The kind-and-code tells apart only by code (a tag in the wrong locker): the HUD shows the code it wants.</summary>
        public static bool Accepts(string acceptKind, string acceptCode, string kind, string code) =>
            CanPlace(acceptKind, acceptCode, kind, code, null, false) == ItemPlaceRejection.None;

        /// <summary>Snapshot / log text of a place: <c>hand</c> or <c>slot</c>.</summary>
        public static string AtText(ItemPlace place) => place == ItemPlace.Hand ? "hand" : "slot";
    }
}
