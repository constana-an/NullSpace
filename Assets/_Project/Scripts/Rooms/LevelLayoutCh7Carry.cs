using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch7 carry §3 (<c>Architecture/Ch7_Carry_Contract.md</c>): room-level <c>items</c> (hand-held things that always
    /// start in a slot) and <c>itemSlots</c> (place points; an occupied slot powers sockets). Missing = none, so every
    /// older level parses, validates and generates as before.
    /// </summary>
    public partial class LevelLayout
    {
        /// <summary>§3.1 item kinds. A new kind also needs a UiText key <c>item.kind.&lt;kind&gt;</c> and a greybox colour.</summary>
        public static readonly string[] ItemKinds = { "tag", "programme", "score", "prop", "ticket", "gel", "baton" };
        /// <summary>§3.2 default interaction box of a slot (above its place point).</summary>
        public static readonly Vector3 DefaultItemSlotSize = new Vector3(0.4f, 0.3f, 0.4f);
        public const float MinItemSlotSide = 0.1f, MaxItemSlotSide = 2f;

        /// <summary>The level has items or item slots.</summary>
        public bool HasCarry
        {
            get
            {
                if (rooms == null) return false;
                foreach (RoomLayout room in rooms)
                    if (room != null && (room.items?.Count > 0 || room.itemSlots?.Count > 0)) return true;
                return false;
            }
        }

        public static bool IsItemKind(string kind) => kind != null && Array.IndexOf(ItemKinds, kind) >= 0;

        public (RoomLayout room, ItemSlotLayout slot) FindItemSlot(string id)
        {
            if (rooms != null && id != null)
                foreach (RoomLayout room in rooms)
                    if (room?.itemSlots != null)
                        foreach (ItemSlotLayout s in room.itemSlots)
                            if (s != null && s.id == id) return (room, s);
            return (null, null);
        }

        public (RoomLayout room, ItemLayout item) FindItem(string id)
        {
            if (rooms != null && id != null)
                foreach (RoomLayout room in rooms)
                    if (room?.items != null)
                        foreach (ItemLayout i in room.items)
                            if (i != null && i.id == id) return (room, i);
            return (null, null);
        }

        /// <summary>§3 validation; every message names the level, the room and the entry.</summary>
        void ValidateCarry(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            if (rooms == null) return;
            foreach (RoomLayout room in rooms)
            {
                if (room == null) continue;
                room.items ??= new List<ItemLayout>();
                room.itemSlots ??= new List<ItemSlotLayout>();
                foreach (ItemSlotLayout s in room.itemSlots)
                    if (s != null)
                    {
                        s.accepts ??= new ItemAcceptsLayout();
                        s.powers ??= new List<string>();
                    }
            }
            if (!HasCarry) return;

            // one namespace with the ch6 lamps / lamp sockets / shoji, so a level may mix them without id clashes
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomLayout room in rooms)
            {
                if (room == null) continue;
                foreach (LampLayout l in room.lamps ?? new List<LampLayout>()) if (l?.id != null) ids.Add(l.id);
                foreach (LampSocketLayout l in room.lampSockets ?? new List<LampSocketLayout>()) if (l?.id != null) ids.Add(l.id);
                foreach (ShojiLayout l in room.shoji ?? new List<ShojiLayout>()) if (l?.id != null) ids.Add(l.id);
            }

            var slots = new Dictionary<string, (RoomLayout room, ItemSlotLayout slot)>(StringComparer.Ordinal);
            foreach (RoomLayout room in rooms)
            {
                if (room == null) continue;
                for (int i = 0; i < room.itemSlots.Count; i++)
                {
                    ItemSlotLayout s = room.itemSlots[i];
                    if (s == null || string.IsNullOrEmpty(s.id))
                        throw new FormatException($"Level '{levelId}' room '{room.roomId}' item slot '#{i}': is missing 'id'.");
                    string prefix = $"Level '{levelId}' room '{room.roomId}' item slot '{s.id}'";
                    if (!ids.Add(s.id)) throw new FormatException($"{prefix}: duplicate id '{s.id}' (items, item slots, lamps, lamp sockets and shoji share one namespace).");
                    ValidateItemSlot(room, s, sockets, prefix);
                    slots[s.id] = (room, s);
                }
                for (int i = 0; i < room.itemSlots.Count; i++)
                for (int j = i + 1; j < room.itemSlots.Count; j++)
                    if (Overlaps(room.itemSlots[i].Bounds, room.itemSlots[j].Bounds))
                        throw new FormatException(
                            $"Level '{levelId}' room '{room.roomId}' item slot '{room.itemSlots[j].id}': overlaps item slot '{room.itemSlots[i].id}'.");
            }

            var slotItem = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (RoomLayout room in rooms)
            {
                if (room == null) continue;
                for (int i = 0; i < room.items.Count; i++)
                {
                    ItemLayout item = room.items[i];
                    if (item == null || string.IsNullOrEmpty(item.id))
                        throw new FormatException($"Level '{levelId}' room '{room.roomId}' item '#{i}': is missing 'id'.");
                    string prefix = $"Level '{levelId}' room '{room.roomId}' item '{item.id}'";
                    if (!ids.Add(item.id)) throw new FormatException($"{prefix}: duplicate id '{item.id}' (items, item slots, lamps, lamp sockets and shoji share one namespace).");
                    if (!IsItemKind(item.kind))
                        throw new FormatException($"{prefix}: kind '{item.kind}' must be one of {string.Join(", ", ItemKinds)}.");
                    if (string.IsNullOrEmpty(item.slot))
                        throw new FormatException($"{prefix}: is missing 'slot' (chapter 7 items always start in a slot).");
                    if (!slots.TryGetValue(item.slot, out var home))
                        throw new FormatException($"{prefix}: slot '{item.slot}' is not an item slot of this level.");
                    if (!home.slot.Accepts(item.kind, item.code))
                        throw new FormatException($"{prefix}: slot '{item.slot}' does not take it ({home.slot.AcceptsText}).");
                    if (slotItem.TryGetValue(item.slot, out string other))
                        throw new FormatException($"{prefix}: slot '{item.slot}' already holds item '{other}'.");
                    slotItem[item.slot] = item.id;
                }
            }
            // side-quest items (keep / spare): checked once every authored slot is known
            foreach (RoomLayout room in rooms)
            {
                if (room == null) continue;
                foreach (ItemLayout item in room.items)
                {
                    if (string.IsNullOrEmpty(item.spare)) continue;
                    string prefix = $"Level '{levelId}' room '{room.roomId}' item '{item.id}'";
                    if (!item.keep)
                        throw new FormatException($"{prefix}: 'spare' needs \"keep\": true.");
                    if (!slots.TryGetValue(item.spare, out var spare))
                        throw new FormatException($"{prefix}: spare '{item.spare}' is not an item slot of this level.");
                    if (!spare.slot.Accepts(item.kind, item.code))
                        throw new FormatException($"{prefix}: spare '{item.spare}' does not take it ({spare.slot.AcceptsText}).");
                    if (slotItem.TryGetValue(item.spare, out string other) && other != item.id)
                        throw new FormatException($"{prefix}: spare '{item.spare}' already holds item '{other}'.");
                }
            }
        }

        void ValidateItemSlot(RoomLayout room, ItemSlotLayout s, Dictionary<string, (RoomLayout room, DoorLayout door)> sockets, string prefix)
        {
            if (room.IsScalable) throw new FormatException($"{prefix}: item slots need a room that cannot scale.");
            if (room.IsExterior) throw new FormatException($"{prefix}: item slots need an indoor room (not Exterior).");
            if (!string.IsNullOrEmpty(s.accepts.code) && string.IsNullOrEmpty(s.accepts.kind))
                throw new FormatException($"{prefix}: accepts.code '{s.accepts.code}' needs accepts.kind as well.");
            if (!string.IsNullOrEmpty(s.accepts.kind) && !IsItemKind(s.accepts.kind))
                throw new FormatException($"{prefix}: accepts.kind '{s.accepts.kind}' must be one of {string.Join(", ", ItemKinds)}.");
            Vector3 size = s.Size;
            if (!(size.x >= MinItemSlotSide) || !(size.y >= MinItemSlotSide) || !(size.z >= MinItemSlotSide)
                || size.x > MaxItemSlotSide || size.y > MaxItemSlotSide || size.z > MaxItemSlotSide)
                throw new FormatException($"{prefix}: size {size} must be within [{MinItemSlotSide.ToString(CultureInfo.InvariantCulture)}, {MaxItemSlotSide.ToString(CultureInfo.InvariantCulture)}] m on each axis.");
            if (float.IsNaN(s.yaw) || float.IsInfinity(s.yaw))
                throw new FormatException($"{prefix}: yaw must be a number.");
            Bounds b = s.Bounds;
            const float eps = 1e-3f;
            if (b.min.x < -room.size.x * 0.5f - eps || b.max.x > room.size.x * 0.5f + eps
                || b.min.z < -room.size.z * 0.5f - eps || b.max.z > room.size.z * 0.5f + eps
                || b.min.y < -eps || b.max.y > room.size.y + eps)
                throw new FormatException($"{prefix}: at {s.position} its box must lie inside room '{room.roomId}'.");
            if (room.fixtures != null)
                foreach (FixtureLayout fx in room.fixtures)
                    if (fx != null && Overlaps(fx.GetBounds(room), b))
                        throw new FormatException($"{prefix}: overlaps fixture '{fx.id}'.");
            foreach (DoorLayout door in room.doors)
                if (door != null && Overlaps(GreyboxRoomSolver.DoorTriggerZone(room, door), b))
                    throw new FormatException($"{prefix}: overlaps door '{door.socketId}' or its trigger zone.");
            if (room.lampSockets != null)
                foreach (LampSocketLayout l in room.lampSockets)
                    if (l != null && Overlaps(l.StandBounds, b))
                        throw new FormatException($"{prefix}: overlaps lamp socket '{l.id}'.");
            if (room.platforms != null)
                foreach (PlatformLayout p in room.platforms)
                    if (p != null && Overlaps(p.SweptBounds, b))
                        throw new FormatException($"{prefix}: overlaps the path of platform '{p.id}'.");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string target in s.powers)
            {
                if (string.IsNullOrEmpty(target)) throw new FormatException($"{prefix}: powers lists an empty socket id.");
                if (!seen.Add(target)) throw new FormatException($"{prefix}: powers lists socket '{target}' twice.");
                if (!sockets.ContainsKey(target)) throw new FormatException($"{prefix}: powers socket '{target}', which is not a door of this level.");
            }
            if (!string.IsNullOrEmpty(s.nameKey) && s.nameKey.Trim() != s.nameKey)
                throw new FormatException($"{prefix}: nameKey '{s.nameKey}' has surrounding spaces.");
        }
    }

    /// <summary>Ch7 carry §3.1 a hand-held item (<c>rooms[].items[]</c>); it starts in <see cref="slot"/> (any room).</summary>
    [Serializable]
    public class ItemLayout
    {
        public string id;
        /// <summary>One of <see cref="LevelLayout.ItemKinds"/>.</summary>
        public string kind;
        /// <summary>Within-kind value shown on the item (tag number, gel colour, prop name, page …). Empty = none.</summary>
        public string code;
        /// <summary>The item slot it starts in.</summary>
        public string slot;
        /// <summary>
        /// Side-quest item (<c>C7_SideQuests_Plan</c> Q0): an act start leaves it where it is instead of the act table
        /// placing it; in hand, or in a slot the act table gives another item, it goes to <see cref="spare"/> (else
        /// <see cref="slot"/>). Reset / zone reset return it to its place at the act start. Acts may not list it.
        /// </summary>
        public bool keep;
        /// <summary>With <see cref="keep"/>: where it goes at an act start when it cannot stay. Empty = <see cref="slot"/>.</summary>
        public string spare;

        /// <summary>The slot a kept item falls back to.</summary>
        public string SpareSlot => string.IsNullOrEmpty(spare) ? slot : spare;
    }

    /// <summary>Ch7 carry §3.2 what a slot takes: empty = any item; <see cref="kind"/> only that kind; plus <see cref="code"/> only that one.</summary>
    [Serializable]
    public class ItemAcceptsLayout
    {
        public string kind;
        public string code;
    }

    /// <summary>
    /// Ch7 carry §3.2 a place point for items (<c>rooms[].itemSlots[]</c>). While it holds an item it accepts, it powers
    /// <see cref="powers"/>. With <see cref="lock"/> the first item placed stays for good (until Reset / zone reset / Undo).
    /// </summary>
    [Serializable]
    public class ItemSlotLayout
    {
        public string id;
        /// <summary>Room-local place point: the bottom centre of an item set here (may be on a counter: y need not be 0).</summary>
        public Vector3 position;
        /// <summary>Yaw (degrees around +Y) of an item set here and of the slot's box.</summary>
        public float yaw;
        public ItemAcceptsLayout accepts = new ItemAcceptsLayout();
        /// <summary>Socket ids powered while the slot holds an item (any room, same OR rule as plates).</summary>
        public List<string> powers = new List<string>();
        /// <summary>The first item placed here is locked in and the slot keeps powering (the ticket gate).</summary>
        public bool @lock;
        /// <summary>UiText key of the slot's name in the HUD prompt; empty = the generic "slot".</summary>
        public string nameKey;
        /// <summary>Interaction box above the place point; (0, 0, 0) = <see cref="LevelLayout.DefaultItemSlotSize"/>.</summary>
        public Vector3 size;

        public Vector3 Size => size == Vector3.zero ? LevelLayout.DefaultItemSlotSize : size;

        /// <summary>Room-local axis-aligned bounds of the interaction box (rotated by yaw, then boxed).</summary>
        public Bounds Bounds
        {
            get
            {
                Vector3 s = Size;
                float r = yaw * Mathf.Deg2Rad, c = Mathf.Abs(Mathf.Cos(r)), n = Mathf.Abs(Mathf.Sin(r));
                var extent = new Vector3(s.x * c + s.z * n, s.y, s.x * n + s.z * c);
                return new Bounds(position + Vector3.up * (s.y * 0.5f), extent);
            }
        }

        public bool Accepts(string kind, string code) =>
            (string.IsNullOrEmpty(accepts?.kind) || accepts.kind == kind)
            && (string.IsNullOrEmpty(accepts?.code) || accepts.code == code);

        public string AcceptsText => string.IsNullOrEmpty(accepts?.kind) ? "any item"
            : string.IsNullOrEmpty(accepts.code) ? $"kind {accepts.kind}" : $"{accepts.kind} {accepts.code}";
    }
}
