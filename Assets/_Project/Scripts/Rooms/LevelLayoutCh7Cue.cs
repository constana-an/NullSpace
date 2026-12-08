using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch7 stage machinery §1 (<c>Architecture/Ch7_Stage_Machinery_Contract.md</c>): the level-level prompt book
    /// <c>cueDesk</c> (cue slots + GO levers) and <c>cues</c> (what each cue page declares). Missing = none, so every older
    /// level parses, validates and generates as before.
    /// </summary>
    public partial class LevelLayout
    {
        /// <summary>§1.2 the prompt book's slots and GO levers. An all-default instance (no slots) = no prompt book.</summary>
        public CueDeskLayout cueDesk = new CueDeskLayout();
        /// <summary>§1.2 what each cue page (item kind <c>score</c>, by code) declares.</summary>
        public List<CueLayout> cues = new List<CueLayout>();

        /// <summary>GO lever interaction box (room-local, bottom centre at the GO position).</summary>
        public static readonly Vector3 CueGoSize = new Vector3(0.35f, 1.1f, 0.35f);

        public bool HasCues => (cueDesk?.slots?.Count ?? 0) > 0 || (cues?.Count ?? 0) > 0;

        public CueLayout Cue(string code) => code == null ? null : cues?.Find(c => c != null && c.code == code);

        /// <summary>Some cue page reveals <paramref name="socketId"/> (a concealed door then needs no anamorph figure).</summary>
        public bool CueReveals(string socketId)
        {
            if (cues == null || socketId == null) return false;
            foreach (CueLayout c in cues)
                foreach (CueEffectLayout e in c?.effects ?? new List<CueEffectLayout>())
                    if (e != null && e.reveal == socketId) return true;
            return false;
        }

        /// <summary>Platforms some cue moves (they may not also be driven by a plate / sensor / slot).</summary>
        public HashSet<string> CuePlatformIds()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (cues != null)
                foreach (CueLayout c in cues)
                    foreach (CueEffectLayout e in c?.effects ?? new List<CueEffectLayout>())
                        if (!string.IsNullOrEmpty(e?.platform)) ids.Add(e.platform);
            return ids;
        }

        /// <summary>§1.2 / §2 validation; every message names the level and the entry.</summary>
        void ValidateCues(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            cueDesk ??= new CueDeskLayout();
            cueDesk.slots ??= new List<string>();
            cueDesk.go ??= new List<CueGoLayout>();
            cues ??= new List<CueLayout>();
            foreach (CueLayout c in cues)
                if (c != null)
                {
                    c.effects ??= new List<CueEffectLayout>();
                    c.requires ??= new List<CueRequireLayout>();
                    foreach (CueEffectLayout e in c.effects) if (e != null) e.connect ??= new List<string>();
                }
            if (!HasCues || rooms == null) return;
            string level = $"Level '{levelId}'";
            if (cueDesk.slots.Count == 0) throw new FormatException($"{level}: cues need a cueDesk with at least one slot.");
            if (cueDesk.go.Count == 0) throw new FormatException($"{level}: cueDesk needs at least one GO lever.");

            var seenSlots = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in cueDesk.slots)
            {
                string prefix = $"{level} cueDesk slot '{id}'";
                if (!seenSlots.Add(id ?? "")) throw new FormatException($"{prefix}: listed twice.");
                ItemSlotLayout slot = FindItemSlot(id).slot;
                if (slot == null) throw new FormatException($"{prefix}: is not an item slot of this level.");
                if (slot.accepts?.kind != "score" || !string.IsNullOrEmpty(slot.accepts?.code))
                    throw new FormatException($"{prefix}: a cue slot must accept kind 'score' (any code).");
                if (slot.@lock) throw new FormatException($"{prefix}: a cue slot cannot lock.");
                if (slot.powers?.Count > 0) throw new FormatException($"{prefix}: a cue slot powers nothing (pull GO instead).");
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomLayout room in rooms)
            {
                foreach (ItemLayout i in room.items ?? new List<ItemLayout>()) if (i?.id != null) ids.Add(i.id);
                foreach (ItemSlotLayout s in room.itemSlots ?? new List<ItemSlotLayout>()) if (s?.id != null) ids.Add(s.id);
            }
            for (int i = 0; i < cueDesk.go.Count; i++)
            {
                CueGoLayout go = cueDesk.go[i];
                if (go == null || string.IsNullOrEmpty(go.id)) throw new FormatException($"{level} cueDesk go '#{i}': is missing 'id'.");
                string prefix = $"{level} cueDesk go '{go.id}'";
                if (!ids.Add(go.id)) throw new FormatException($"{prefix}: duplicate id (GO levers share the item namespace).");
                RoomLayout room = Room(go.roomId);
                if (room == null) throw new FormatException($"{prefix}: room '{go.roomId}' is not a room of this level.");
                if (room.IsScalable) throw new FormatException($"{prefix}: GO levers need a room that cannot scale.");
                var b = new Bounds(go.position + Vector3.up * (CueGoSize.y * 0.5f), CueGoSize);
                const float eps = 1e-3f;
                if (b.min.x < -room.size.x * 0.5f - eps || b.max.x > room.size.x * 0.5f + eps || b.min.z < -room.size.z * 0.5f - eps
                    || b.max.z > room.size.z * 0.5f + eps || b.min.y < -eps || b.max.y > room.size.y + eps)
                    throw new FormatException($"{prefix}: at {go.position} it must stand inside room '{room.roomId}'.");
                foreach (DoorLayout door in room.doors)
                    if (door != null && Overlaps(GreyboxRoomSolver.DoorTriggerZone(room, door), b))
                        throw new FormatException($"{prefix}: overlaps door '{door.socketId}' or its trigger zone.");
                if (room.fixtures != null)
                    foreach (FixtureLayout fx in room.fixtures)
                        if (fx != null && Overlaps(fx.GetBounds(room), b))
                            throw new FormatException($"{prefix}: overlaps fixture '{fx.id}'.");
            }

            HashSet<string> sources = PowerSourceIds();
            var codes = new HashSet<string>(StringComparer.Ordinal);
            var drivenPlatforms = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomLayout room in rooms)
                foreach (PlatformLayout p in room.platforms ?? new List<PlatformLayout>())
                    if (!string.IsNullOrEmpty(p?.drivenBy)) drivenPlatforms.Add(p.id);
            for (int i = 0; i < cues.Count; i++)
            {
                CueLayout c = cues[i];
                if (c == null || string.IsNullOrEmpty(c.code)) throw new FormatException($"{level} cue '#{i}': is missing 'code'.");
                string prefix = $"{level} cue '{c.code}'";
                if (!codes.Add(c.code)) throw new FormatException($"{prefix}: duplicate code.");
                if (c.effects.Count == 0) throw new FormatException($"{prefix}: needs at least one effect.");
                for (int j = 0; j < c.effects.Count; j++)
                {
                    CueEffectLayout e = c.effects[j];
                    string where = $"{prefix} effect #{j}";
                    int kinds = (string.IsNullOrEmpty(e?.platform) ? 0 : 1) + (string.IsNullOrEmpty(e?.enable) ? 0 : 1)
                                + (string.IsNullOrEmpty(e?.disable) ? 0 : 1) + ((e?.connect?.Count ?? 0) > 0 ? 1 : 0)
                                + (string.IsNullOrEmpty(e?.seal) ? 0 : 1)
                                + (string.IsNullOrEmpty(e?.reveal) ? 0 : 1) + (string.IsNullOrEmpty(e?.conceal) ? 0 : 1);
                    if (kinds != 1) throw new FormatException($"{where}: needs exactly one of platform, enable, disable, connect, seal, reveal, conceal.");
                    foreach (string id in new[] { e.reveal, e.conceal })
                    {
                        if (string.IsNullOrEmpty(id)) continue;
                        if (!sockets.TryGetValue(id, out var hidden)) throw new FormatException($"{where}: socket '{id}' is not a door of this level.");
                        if (!hidden.door.concealed) throw new FormatException($"{where}: socket '{id}' must set \"concealed\": true to be revealed / concealed.");
                    }
                    if (!string.IsNullOrEmpty(e.platform))
                    {
                        PlatformLayout p = FindPlatform(e.platform).platform;
                        if (p == null) throw new FormatException($"{where}: platform '{e.platform}' is not a platform of this level.");
                        if (drivenPlatforms.Contains(p.id)) throw new FormatException($"{where}: platform '{p.id}' is already drivenBy a power source.");
                        if (e.stop < 0 || e.stop >= p.stops.Count) throw new FormatException($"{where}: stop {e.stop} (platform '{p.id}' has {p.stops.Count}).");
                    }
                    foreach (string id in new[] { e.enable, e.disable })
                        if (!string.IsNullOrEmpty(id) && !sockets.ContainsKey(id))
                            throw new FormatException($"{where}: socket '{id}' is not a door of this level.");
                    if (e.connect.Count > 0)
                    {
                        if (e.connect.Count != 2 || e.connect[0] == e.connect[1])
                            throw new FormatException($"{where}: connect needs two different Stage sockets.");
                        foreach (string id in e.connect) StageSocket(sockets, id, where);
                        if (ZoneOfSocket(sockets, e.connect[0]) != ZoneOfSocket(sockets, e.connect[1]))
                            throw new FormatException($"{where}: Stage sockets can only link within one zone.");
                    }
                    if (!string.IsNullOrEmpty(e.seal)) StageSocket(sockets, e.seal, where);
                }
                for (int j = 0; j < c.requires.Count; j++)
                {
                    CueRequireLayout r = c.requires[j];
                    string where = $"{prefix} requires #{j}";
                    bool powered = !string.IsNullOrEmpty(r?.powered), active = !string.IsNullOrEmpty(r?.active),
                        revealed = !string.IsNullOrEmpty(r?.revealed);
                    if ((powered ? 1 : 0) + (active ? 1 : 0) + (revealed ? 1 : 0) != 1)
                        throw new FormatException($"{where}: needs exactly one of powered, active, revealed.");
                    if (revealed)
                    {
                        if (!sockets.TryGetValue(r.revealed, out var hidden)) throw new FormatException($"{where}: socket '{r.revealed}' is not a door of this level.");
                        if (!hidden.door.concealed) throw new FormatException($"{where}: socket '{r.revealed}' must set \"concealed\": true to be required revealed.");
                    }
                    if (powered && !sockets.ContainsKey(r.powered)) throw new FormatException($"{where}: socket '{r.powered}' is not a door of this level.");
                    if (active && !sources.Contains(r.active)) throw new FormatException($"{where}: '{r.active}' is not a plate, light sensor or item slot of this level.");
                }
            }
        }

        static void StageSocket(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets, string id, string where)
        {
            if (!sockets.TryGetValue(id ?? "", out var s)) throw new FormatException($"{where}: socket '{id}' is not a door of this level.");
            if (!s.door.IsStage) throw new FormatException($"{where}: socket '{id}' is not a Stage door (kind 'Stage').");
        }

        string ZoneOfSocket(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets, string id) =>
            HasZones ? ZoneOf(sockets[id].room.roomId) : "";
    }

    /// <summary>Ch7 stage machinery §1.2 the prompt book: its cue slots (item slots taking <c>score</c>) and GO levers.</summary>
    [Serializable]
    public class CueDeskLayout
    {
        /// <summary>Item slot ids in slot order (a later slot overrides an earlier one on the same target).</summary>
        public List<string> slots = new List<string>();
        public List<CueGoLayout> go = new List<CueGoLayout>();
    }

    /// <summary>A GO lever (several = remote GO; all act the same).</summary>
    [Serializable]
    public class CueGoLayout
    {
        public string id;
        public string roomId;
        /// <summary>Room-local floor point (bottom centre of the lever box).</summary>
        public Vector3 position;
        public float yaw;
    }

    /// <summary>What one cue page (item kind <c>score</c> with this <see cref="code"/>) declares.</summary>
    [Serializable]
    public class CueLayout
    {
        public string code;
        /// <summary>UiText key of the cue's name (desk icons, HUD).</summary>
        public string nameKey;
        public List<CueEffectLayout> effects = new List<CueEffectLayout>();
        public List<CueRequireLayout> requires = new List<CueRequireLayout>();
    }

    /// <summary>One target state; exactly one of the fields is written.</summary>
    [Serializable]
    public class CueEffectLayout
    {
        /// <summary>Platform id to move to <see cref="stop"/>.</summary>
        public string platform;
        public int stop;
        /// <summary>Socket id to enable / disable.</summary>
        public string enable, disable;
        /// <summary>Two Stage socket ids to link (replace semantics).</summary>
        public List<string> connect = new List<string>();
        /// <summary>Stage socket id to unlink.</summary>
        public string seal;
        /// <summary>A door authored <c>concealed: true</c> to show (reads as a door) / hide again (reads as wall).</summary>
        public string reveal, conceal;
    }

    /// <summary>
    /// A precondition: a socket powered now, a power source active now, or a concealed door revealed (batch 1: by an
    /// earlier page of the same GO, or else already revealed on stage).
    /// </summary>
    [Serializable]
    public class CueRequireLayout
    {
        public string powered;
        public string active;
        public string revealed;
        /// <summary>UiText key of what is missing, for the refusal toast ("the painted door"); empty = the door's label / the source id.</summary>
        public string nameKey;
    }
}
