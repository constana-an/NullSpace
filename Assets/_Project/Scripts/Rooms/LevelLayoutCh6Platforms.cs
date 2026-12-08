using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch6 P2 §8.0 moving platforms (<c>Ch6_P2_Mechanics_Contract.md</c>): room-level <c>platforms</c>. A platform is a
    /// solid box of the room shell that moves along one room axis between authored stops; the player and boxes standing
    /// on it ride along. Missing = none, so every older level parses, validates and generates as before.
    /// </summary>
    public partial class LevelLayout
    {
        public const float DefaultPlatformSpeed = 1f, MinPlatformSpeed = 0.25f, MaxPlatformSpeed = 4f;
        /// <summary>Smallest gap between two stops of one platform (m) and smallest platform edge.</summary>
        public const float MinPlatformStopGap = 0.05f, MinPlatformSize = 0.1f;

        /// <summary>The level has at least one moving platform.</summary>
        public bool HasPlatforms
        {
            get
            {
                if (rooms == null) return false;
                foreach (RoomLayout room in rooms)
                    if (room?.platforms != null && room.platforms.Count > 0) return true;
                return false;
            }
        }

        /// <summary>The platform <paramref name="id"/> and its room, or (null, null).</summary>
        public (RoomLayout room, PlatformLayout platform) FindPlatform(string id)
        {
            if (rooms != null && id != null)
                foreach (RoomLayout room in rooms)
                    if (room?.platforms != null)
                        foreach (PlatformLayout p in room.platforms)
                            if (p != null && p.id == id) return (room, p);
            return (null, null);
        }

        /// <summary>Ids of every power source a platform may name in <c>drivenBy</c>: tray plates, light sensors and (Ch7 carry
        /// §2.6) item slots.</summary>
        HashSet<string> PowerSourceIds()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (rooms == null) return ids;
            foreach (RoomLayout room in rooms)
            {
                if (room?.itemSlots != null)
                    foreach (ItemSlotLayout slot in room.itemSlots)
                        if (!string.IsNullOrEmpty(slot?.id)) ids.Add(slot.id);
                if (room?.fixtures == null) continue;
                foreach (FixtureLayout fx in room.fixtures)
                {
                    if (fx == null) continue;
                    if (fx.HasPlate) ids.Add(fx.plate.id);
                    if (fx.IsSensor && !string.IsNullOrEmpty(fx.id)) ids.Add(fx.id);
                }
            }
            return ids;
        }

        /// <summary>Ch6 P2 §8.0.3: ids, sizes, axis, stops, speed, room, swept volume, drivenBy.</summary>
        void ValidatePlatforms()
        {
            if (rooms == null) return;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> sources = null;
            var driven = new Dictionary<string, string>(StringComparer.Ordinal); // drivenBy source → platform
            foreach (RoomLayout room in rooms)
            {
                if (room?.platforms == null) continue;
                for (int i = 0; i < room.platforms.Count; i++)
                {
                    PlatformLayout p = room.platforms[i];
                    if (p == null || string.IsNullOrEmpty(p.id))
                        throw new FormatException($"Level '{levelId}' room '{room.roomId}' platform '#{i}': is missing 'id'.");
                    string prefix = $"Level '{levelId}' room '{room.roomId}' platform '{p.id}'";
                    if (!ids.Add(p.id))
                        throw new FormatException($"{prefix}: duplicate platform id '{p.id}'.");
                    if (room.IsScalable)
                        throw new FormatException($"{prefix}: platforms need a room that cannot scale.");
                    ValidatePlatformShape(room, p, prefix);
                    if (!string.IsNullOrEmpty(p.drivenBy))
                    {
                        sources ??= PowerSourceIds();
                        if (!sources.Contains(p.drivenBy))
                            throw new FormatException($"{prefix}: drivenBy '{p.drivenBy}' is not a plate, light sensor or item slot of this level.");
                        if (p.stops.Count != 2)
                            throw new FormatException($"{prefix}: a platform driven by '{p.drivenBy}' needs exactly 2 stops (off, on).");
                        if (p.initialStop != 0)
                            throw new FormatException($"{prefix}: a platform driven by '{p.drivenBy}' starts at stop 0.");
                        if (driven.TryGetValue(p.drivenBy, out string other))
                            throw new FormatException($"{prefix}: '{p.drivenBy}' already drives platform '{other}'.");
                        driven[p.drivenBy] = p.id;
                    }
                }
                if (objects != null)
                    foreach (ObjectLayout o in objects)
                    {
                        if (o == null || o.roomId != room.roomId) continue;
                        var box = new Bounds(o.position + Vector3.up * (o.size * 0.5f), Vector3.one * o.size);
                        foreach (PlatformLayout p in room.platforms)
                            if (p != null && p.stops != null && p.initialStop >= 0 && p.initialStop < p.stops.Count
                                && StrictlyOverlap(box, p.BoundsAt(p.initialStop)))
                                throw new FormatException(
                                    $"Level '{levelId}' room '{room.roomId}' platform '{p.id}': overlaps box '{o.id}' at its initial stop.");
                    }
                for (int i = 0; i < room.platforms.Count; i++)
                for (int j = i + 1; j < room.platforms.Count; j++)
                {
                    PlatformLayout a = room.platforms[i], b = room.platforms[j];
                    if (StrictlyOverlap(a.SweptBounds, b.SweptBounds))
                        throw new FormatException(
                            $"Level '{levelId}' room '{room.roomId}' platform '{b.id}': its path overlaps the path of platform '{a.id}'.");
                }
            }
        }

        void ValidatePlatformShape(RoomLayout room, PlatformLayout p, string prefix)
        {
            Vector3 s = p.size;
            if (!(s.x >= MinPlatformSize) || !(s.y >= MinPlatformSize) || !(s.z >= MinPlatformSize)
                || float.IsInfinity(s.x) || float.IsInfinity(s.y) || float.IsInfinity(s.z))
                throw new FormatException($"{prefix}: size {s} must be at least {MinPlatformSize:0.##} m on every axis.");
            if (!PlatformLayout.TryParseAxis(p.axis, out _))
                throw new FormatException($"{prefix}: axis '{p.axis}' must be X, Y or Z.");
            if (p.stops == null || p.stops.Count < 2)
                throw new FormatException($"{prefix}: needs at least 2 stops.");
            for (int i = 0; i < p.stops.Count; i++)
            {
                if (float.IsNaN(p.stops[i]) || float.IsInfinity(p.stops[i]))
                    throw new FormatException($"{prefix}: stop {i} is not a number.");
                if (i > 0 && p.stops[i] - p.stops[i - 1] < MinPlatformStopGap)
                    throw new FormatException($"{prefix}: stops must increase by at least {MinPlatformStopGap:0.##} m (stop {i}).");
            }
            if (p.initialStop < 0 || p.initialStop >= p.stops.Count)
                throw new FormatException($"{prefix}: initialStop {p.initialStop} is not one of its {p.stops.Count} stops.");
            if (float.IsNaN(p.speed) || p.speed < MinPlatformSpeed || p.speed > MaxPlatformSpeed)
                throw new FormatException(
                    $"{prefix}: speed {p.speed.ToString(CultureInfo.InvariantCulture)} must be in [{MinPlatformSpeed:0.##}, {MaxPlatformSpeed:0.##}] m/s.");

            Bounds swept = p.SweptBounds;
            Vector3 half = room.size * 0.5f;
            const float eps = 1e-3f;
            if (swept.min.x < -half.x - eps || swept.max.x > half.x + eps || swept.min.z < -half.z - eps || swept.max.z > half.z + eps
                || swept.min.y < -eps || swept.max.y > room.size.y + eps)
                throw new FormatException($"{prefix}: its path (every stop) must lie inside room '{room.roomId}'.");
            if (room.fixtures != null)
                foreach (FixtureLayout fx in room.fixtures)
                {
                    if (fx == null) continue;
                    if (StrictlyOverlap(fx.GetBounds(room), swept))
                        throw new FormatException($"{prefix}: its path overlaps fixture '{fx.id}'.");
                }
            foreach (DoorLayout door in room.doors)
                if (StrictlyOverlap(GreyboxRoomSolver.DoorTriggerZone(room, door), swept))
                    throw new FormatException($"{prefix}: its path overlaps door '{door.socketId}' or its trigger zone.");
        }

        /// <summary>Overlap with more than 1 mm of depth on every axis (faces that only touch are fine).</summary>
        internal static bool StrictlyOverlap(Bounds a, Bounds b)
        {
            const float eps = 1e-3f;
            return a.min.x < b.max.x - eps && b.min.x < a.max.x - eps
                && a.min.y < b.max.y - eps && b.min.y < a.max.y - eps
                && a.min.z < b.max.z - eps && b.min.z < a.max.z - eps;
        }
    }

    /// <summary>
    /// Ch6 P2 §8.0.3 one moving platform: a solid box (room-local, bottom centre <see cref="center"/> at offset 0) that
    /// moves along one room axis between <see cref="stops"/> (offsets along +axis, m, strictly increasing).
    /// </summary>
    [Serializable]
    public class PlatformLayout
    {
        /// <summary>Level-unique id (required).</summary>
        public string id;
        /// <summary>Room-local bottom centre of the box at offset 0.</summary>
        public Vector3 center;
        /// <summary>Box size (m, room axes).</summary>
        public Vector3 size;
        /// <summary>Room axis it moves along: X, Y (default) or Z.</summary>
        public string axis = "Y";
        /// <summary>Offsets along +axis (m) where it can stop; at least 2, strictly increasing.</summary>
        public List<float> stops = new List<float>();
        /// <summary>Index into <see cref="stops"/> at level start.</summary>
        public int initialStop;
        /// <summary>Cruise speed (m/s), eased in and out.</summary>
        public float speed = LevelLayout.DefaultPlatformSpeed;
        /// <summary>Optional plate / light sensor id: active = the last stop, inactive = stop 0 (exactly 2 stops).</summary>
        public string drivenBy;

        public static bool TryParseAxis(string text, out Vector3 axis)
        {
            switch (string.IsNullOrEmpty(text) ? "Y" : text.ToUpperInvariant())
            {
                case "X": axis = Vector3.right; return true;
                case "Y": axis = Vector3.up; return true;
                case "Z": axis = Vector3.forward; return true;
                default: axis = Vector3.zero; return false;
            }
        }

        /// <summary>Room-local unit axis (+Y when unparseable; validation rejects that).</summary>
        public Vector3 AxisVector => TryParseAxis(axis, out Vector3 a) ? a : Vector3.up;

        /// <summary>Room-local box at stop <paramref name="index"/>.</summary>
        public Bounds BoundsAt(int index) => BoundsAtOffset(stops != null && index >= 0 && index < stops.Count ? stops[index] : 0f);

        public Bounds BoundsAtOffset(float offset) => new Bounds(center + Vector3.up * (size.y * 0.5f) + AxisVector * offset, size);

        /// <summary>Room-local union of the box over its whole path.</summary>
        public Bounds SweptBounds
        {
            get
            {
                if (stops == null || stops.Count == 0) return BoundsAtOffset(0f);
                Bounds b = BoundsAtOffset(stops[0]);
                b.Encapsulate(BoundsAtOffset(stops[stops.Count - 1]));
                return b;
            }
        }
    }
}
