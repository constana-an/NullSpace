using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch6 P2 §9.3 water levels and reflections (<c>Ch6_P2_Mechanics_Contract.md</c>): room-level <c>pools</c>,
    /// <c>poolValves</c> (one body of water moved between two pools) and <c>poolInlets</c> (a running inlet ripples its
    /// pool's surface). Missing = none, so every older level parses, validates and generates as before.
    /// </summary>
    public partial class LevelLayout
    {
        /// <summary>§9.1: water deeper than this (m) is solid to the player and boxes; shallower is waded through.</summary>
        public const float DeepWaterDepth = 0.6f;
        /// <summary>§9.1: the solid top of deep water lies this far under the surface (m).</summary>
        public const float WaterSolidInset = 0.05f;
        /// <summary>§9.1: a floor hatch is under water while its pool is deeper than this (m).</summary>
        public const float SubmergedDepth = 0.05f;
        public const float DefaultPoolSeconds = 4f, MinPoolSeconds = 1f, MaxPoolSeconds = 30f, MinPoolSide = 1f;
        /// <summary>A float's deck never sinks closer than this to the full surface (m): nobody on it is ever in the water.</summary>
        public const float FloatFreeboard = 0.1f;
        /// <summary>Valve wheel / inlet switch collider: a cube of this side.</summary>
        public const float PoolHandleSize = 0.36f;

        /// <summary>The level has at least one pool.</summary>
        public bool HasWater
        {
            get
            {
                if (rooms == null) return false;
                foreach (RoomLayout room in rooms)
                    if (room?.pools?.Count > 0 || room?.poolValves?.Count > 0 || room?.poolInlets?.Count > 0) return true;
                return false;
            }
        }

        /// <summary>The pool <paramref name="id"/> and its room, or (null, null).</summary>
        public (RoomLayout room, PoolLayout pool) FindPool(string id) => FindIn(id, r => r.pools, p => p.id);

        /// <summary>The valve <paramref name="id"/> and its room, or (null, null).</summary>
        public (RoomLayout room, PoolValveLayout valve) FindPoolValve(string id) => FindIn(id, r => r.poolValves, v => v.id);

        /// <summary>The inlet <paramref name="id"/> and its room, or (null, null).</summary>
        public (RoomLayout room, PoolInletLayout inlet) FindPoolInlet(string id) => FindIn(id, r => r.poolInlets, n => n.id);

        (RoomLayout, T) FindIn<T>(string id, Func<RoomLayout, List<T>> list, Func<T, string> idOf) where T : class
        {
            if (rooms != null && id != null)
                foreach (RoomLayout room in rooms)
                    if (room != null && list(room) != null)
                        foreach (T item in list(room))
                            if (item != null && idOf(item) == id) return (room, item);
            return (null, null);
        }

        /// <summary>Floor hatches of <paramref name="room"/> that open inside <paramref name="pool"/> (under water when it is filled).</summary>
        public static List<string> PoolHatches(RoomLayout room, PoolLayout pool)
        {
            var found = new List<string>();
            foreach (DoorLayout door in room.doors)
                if (door.Side == WallSide.Floor && StrictlyOverlap(HatchFootprint(door), pool.Bounds)) found.Add(door.socketId);
            return found;
        }

        static Bounds HatchFootprint(DoorLayout door) =>
            new Bounds(new Vector3(door.offset, 0f, door.offsetZ), new Vector3(door.width, 0.1f, door.height));

        /// <summary>Ch6 P2 §9.3: pools (shape, contents, hatches, floats), valves, inlets.</summary>
        void ValidateWater()
        {
            if (rooms == null) return;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var valveOf = new Dictionary<string, PoolValveLayout>(StringComparer.Ordinal);
            var floatOf = new Dictionary<string, string>(StringComparer.Ordinal);

            string Prefix(RoomLayout room, string what, int index, string id, bool missing)
            {
                if (missing || string.IsNullOrEmpty(id))
                    throw new FormatException($"Level '{levelId}' room '{room.roomId}' {what} '#{index}': is missing 'id'.");
                string prefix = $"Level '{levelId}' room '{room.roomId}' {what} '{id}'";
                if (!ids.Add(id)) throw new FormatException($"{prefix}: duplicate water id '{id}'.");
                if (room.IsRotatable || room.IsScalable)
                    throw new FormatException($"{prefix}: water needs a room that cannot rotate or scale.");
                if (room.GravityAxisDirection != Vector3.down)
                    throw new FormatException($"{prefix}: water needs gravity -Y.");
                return prefix;
            }

            foreach (RoomLayout room in rooms)
            {
                if (room?.pools == null) continue;
                for (int i = 0; i < room.pools.Count; i++)
                {
                    PoolLayout pool = room.pools[i];
                    string prefix = Prefix(room, "pool", i, pool?.id, pool == null);
                    ValidatePoolShape(room, pool, prefix);
                    for (int j = 0; j < i; j++)
                        if (StrictlyOverlap(room.pools[j].Bounds, pool.Bounds))
                            throw new FormatException($"{prefix}: overlaps pool '{room.pools[j].id}'.");
                }
            }
            foreach (RoomLayout room in rooms)
            {
                if (room?.poolValves == null) continue;
                for (int i = 0; i < room.poolValves.Count; i++)
                {
                    PoolValveLayout valve = room.poolValves[i];
                    string prefix = Prefix(room, "pool valve", i, valve?.id, valve == null);
                    if (valve.pools == null || valve.pools.Count != 2 || valve.pools[0] == valve.pools[1])
                        throw new FormatException($"{prefix}: pools must name exactly 2 different pools.");
                    foreach (string id in valve.pools)
                    {
                        if (room.pools == null || !room.pools.Exists(p => p.id == id))
                            throw new FormatException($"{prefix}: '{id}' is not a pool of room '{room.roomId}'.");
                        if (valveOf.TryGetValue(id, out PoolValveLayout other))
                            throw new FormatException($"{prefix}: pool '{id}' already belongs to valve '{other.id}'.");
                        valveOf[id] = valve;
                    }
                    if (!valve.pools.Contains(valve.full))
                        throw new FormatException($"{prefix}: full '{valve.full}' must be one of its two pools.");
                    if (float.IsNaN(valve.seconds) || valve.seconds < MinPoolSeconds || valve.seconds > MaxPoolSeconds)
                        throw new FormatException(
                            $"{prefix}: seconds {valve.seconds.ToString(CultureInfo.InvariantCulture)} must be in [{MinPoolSeconds:0.##}, {MaxPoolSeconds:0.##}].");
                    ValidatePoolHandle(room, valve.position, prefix);
                }
            }
            foreach (RoomLayout room in rooms)
            {
                if (room?.pools == null) continue;
                foreach (PoolLayout pool in room.pools)
                {
                    string prefix = $"Level '{levelId}' room '{room.roomId}' pool '{pool.id}'";
                    valveOf.TryGetValue(pool.id, out PoolValveLayout valve);
                    bool full = valve == null || valve.full == pool.id;
                    Vector3 spawn = playerSpawn.position - room.position;
                    if (full && pool.Contains(spawn) && spawn.y < pool.SurfaceY(pool.fullLevel))
                        throw new FormatException($"{prefix}: the player spawn is under its water.");
                    ValidateFloats(room, pool, valve, full, prefix, floatOf);
                }
            }
            foreach (RoomLayout room in rooms)
            {
                if (room?.poolInlets == null) continue;
                for (int i = 0; i < room.poolInlets.Count; i++)
                {
                    PoolInletLayout inlet = room.poolInlets[i];
                    string prefix = Prefix(room, "pool inlet", i, inlet?.id, inlet == null);
                    PoolLayout pool = room.pools?.Find(p => p.id == inlet.pool);
                    if (pool == null) throw new FormatException($"{prefix}: pool '{inlet.pool}' is not a pool of room '{room.roomId}'.");
                    if (!pool.Contains(inlet.spout) || inlet.spout.y < pool.SurfaceY(pool.fullLevel) || inlet.spout.y > room.size.y)
                        throw new FormatException($"{prefix}: the spout at {inlet.spout} must be over pool '{pool.id}', above its full surface.");
                    ValidatePoolHandle(room, inlet.position, prefix);
                }
            }
        }

        void ValidatePoolShape(RoomLayout room, PoolLayout pool, string prefix)
        {
            Vector3 s = pool.size;
            if (!(s.x >= MinPoolSide) || !(s.z >= MinPoolSide) || !(s.y > 0f)
                || float.IsInfinity(s.x) || float.IsInfinity(s.y) || float.IsInfinity(s.z))
                throw new FormatException($"{prefix}: size {s} must be at least {MinPoolSide:0.##} m wide and deep, with a positive depth.");
            if (!(pool.fullLevel > DeepWaterDepth) || pool.fullLevel > s.y + 1e-4f)
                throw new FormatException(
                    $"{prefix}: fullLevel {pool.fullLevel.ToString(CultureInfo.InvariantCulture)} must be deeper than {DeepWaterDepth:0.##} m and at most the pool's depth {s.y.ToString(CultureInfo.InvariantCulture)}.");
            Bounds box = pool.Bounds;
            const float eps = 1e-3f;
            if (box.min.x < -room.size.x * 0.5f - eps || box.max.x > room.size.x * 0.5f + eps
                || box.min.z < -room.size.z * 0.5f - eps || box.max.z > room.size.z * 0.5f + eps
                || box.min.y < -eps || box.max.y > room.size.y + eps)
                throw new FormatException($"{prefix}: must lie inside room '{room.roomId}'.");
            foreach (FixtureLayout fx in room.fixtures)
                if (fx != null && StrictlyOverlap(fx.GetBounds(room), box))
                    throw new FormatException($"{prefix}: overlaps fixture '{fx.id}'.");
            if (objects != null)
                foreach (ObjectLayout o in objects)
                    if (o != null && o.roomId == room.roomId
                        && StrictlyOverlap(new Bounds(o.position + Vector3.up * (o.size * 0.5f), Vector3.one * o.size), box))
                        throw new FormatException($"{prefix}: overlaps box '{o.id}'.");
            foreach (DoorLayout door in room.doors)
            {
                if (door.Side != WallSide.Floor)
                {
                    if (StrictlyOverlap(GreyboxRoomSolver.DoorTriggerZone(room, door), box))
                        throw new FormatException($"{prefix}: overlaps door '{door.socketId}' or its trigger zone (only floor hatches may be under water).");
                    continue;
                }
                Bounds hatch = HatchFootprint(door);
                if (!StrictlyOverlap(hatch, box)) continue;
                if (door.IsFold || door.IsCut)
                    throw new FormatException($"{prefix}: hatch '{door.socketId}' cannot have kind '{door.kind}' (must be Fixed or Reconfigurable).");
                if (box.min.y > eps || hatch.min.x < box.min.x - eps || hatch.max.x > box.max.x + eps
                    || hatch.min.z < box.min.z - eps || hatch.max.z > box.max.z + eps)
                    throw new FormatException($"{prefix}: hatch '{door.socketId}' must lie completely inside the pool, on its bottom.");
            }
        }

        void ValidateFloats(RoomLayout room, PoolLayout pool, PoolValveLayout valve, bool full, string prefix,
            Dictionary<string, string> floatOf)
        {
            foreach (string id in pool.floats)
            {
                PlatformLayout p = room.platforms?.Find(x => x != null && x.id == id);
                if (p == null) throw new FormatException($"{prefix}: float '{id}' is not a platform of room '{room.roomId}'.");
                if (valve == null) throw new FormatException($"{prefix}: float '{id}' needs a valve that moves the pool's water.");
                if (floatOf.TryGetValue(id, out string other)) throw new FormatException($"{prefix}: float '{id}' already floats in pool '{other}'.");
                floatOf[id] = pool.id;
                if (!string.IsNullOrEmpty(p.drivenBy)) throw new FormatException($"{prefix}: float '{id}' is already driven by '{p.drivenBy}'.");
                foreach (SnowBucketLayout bucket in room.snowBuckets)
                    if (bucket != null && bucket.platform == id)
                        throw new FormatException($"{prefix}: float '{id}' already hangs on bucket '{bucket.id}'.");
                if (p.AxisVector != Vector3.up || p.stops.Count != 2 || p.stops[0] != 0f)
                    throw new FormatException($"{prefix}: float '{id}' must move along Y between exactly 2 stops, the first at 0.");
                if (p.initialStop != (full ? 1 : 0))
                    throw new FormatException($"{prefix}: float '{id}' must start at stop {(full ? 1 : 0)} (the pool starts {(full ? "full" : "empty")}).");
                Bounds low = p.BoundsAt(0), box = pool.Bounds;
                const float eps = 1e-3f;
                if (low.min.x < box.min.x - eps || low.max.x > box.max.x + eps || low.min.z < box.min.z - eps || low.max.z > box.max.z + eps
                    || low.min.y < box.min.y - eps)
                    throw new FormatException($"{prefix}: float '{id}' must stand inside the pool.");
                float surface = pool.SurfaceY(pool.fullLevel);
                if (low.max.y < surface + FloatFreeboard - eps)
                    throw new FormatException(
                        $"{prefix}: the deck of float '{id}' must stay at least {FloatFreeboard:0.##} m above the full surface, even at stop 0.");
                if (p.BoundsAt(1).min.y > surface + eps)
                    throw new FormatException($"{prefix}: float '{id}' must touch the full pool's water at stop 1.");
                if (p.speed < p.stops[1] / valve.seconds - 1e-4f)
                    throw new FormatException($"{prefix}: float '{id}' must be at least as fast as the water (travel / valve seconds).");
            }
        }

        /// <summary>A wheel / switch: inside the room, clear of fixtures, pools and platform paths.</summary>
        void ValidatePoolHandle(RoomLayout room, Vector3 position, string prefix)
        {
            var handle = new Bounds(position, Vector3.one * PoolHandleSize);
            Vector3 half = room.size * 0.5f;
            if (handle.min.x < -half.x || handle.max.x > half.x || handle.min.z < -half.z || handle.max.z > half.z
                || handle.min.y < 0f || handle.max.y > room.size.y)
                throw new FormatException($"{prefix}: the handle at {position} must lie inside room '{room.roomId}'.");
            foreach (FixtureLayout fx in room.fixtures)
                if (fx != null && StrictlyOverlap(fx.GetBounds(room), handle))
                    throw new FormatException($"{prefix}: the handle overlaps fixture '{fx.id}'.");
            if (room.pools != null)
                foreach (PoolLayout pool in room.pools)
                    if (StrictlyOverlap(pool.Bounds, handle))
                        throw new FormatException($"{prefix}: the handle is inside pool '{pool.id}'.");
            if (room.platforms != null)
                foreach (PlatformLayout p in room.platforms)
                    if (p != null && StrictlyOverlap(p.SweptBounds, handle))
                        throw new FormatException($"{prefix}: the handle is in the path of platform '{p.id}'.");
        }
    }

    /// <summary>
    /// Ch6 P2 §9.3 a pool: the box the water can fill (its walls are ordinary fixtures / room walls). Without a valve it
    /// is always full.
    /// </summary>
    [Serializable]
    public class PoolLayout
    {
        public string id;
        /// <summary>Room-local bottom centre.</summary>
        public Vector3 center;
        /// <summary>Inner width, depth to the rim, inner length.</summary>
        public Vector3 size;
        /// <summary>Water depth when full (m above the bottom); empty = 0.</summary>
        public float fullLevel;
        /// <summary>Platforms of this room that float in it: stop 1 while its water is (or is becoming) full, otherwise stop 0.</summary>
        public List<string> floats = new List<string>();

        public Bounds Bounds => new Bounds(center + Vector3.up * (size.y * 0.5f), size);
        /// <summary>Room-local height of the surface at depth <paramref name="level"/>.</summary>
        public float SurfaceY(float level) => center.y + level;
        /// <summary>Room-local point over / in the pool (height ignored).</summary>
        public bool Contains(Vector3 local) =>
            Mathf.Abs(local.x - center.x) <= size.x * 0.5f && Mathf.Abs(local.z - center.z) <= size.z * 0.5f;
    }

    /// <summary>Ch6 P2 §9.3 a valve wheel: moves one body of water between its two pools (one full, the other empty).</summary>
    [Serializable]
    public class PoolValveLayout
    {
        public string id;
        /// <summary>Room-local centre of the wheel.</summary>
        public Vector3 position;
        /// <summary>The two pools (same room).</summary>
        public List<string> pools = new List<string>();
        /// <summary>The pool that is full at level start.</summary>
        public string full;
        /// <summary>Seconds one transfer takes, at constant speed.</summary>
        public float seconds = LevelLayout.DefaultPoolSeconds;
    }

    /// <summary>Ch6 P2 §9.3 an inlet switch: while open, water pours from <see cref="spout"/> and ripples the pool.</summary>
    [Serializable]
    public class PoolInletLayout
    {
        public string id;
        /// <summary>The pool (same room) it runs into.</summary>
        public string pool;
        /// <summary>Room-local centre of the switch.</summary>
        public Vector3 position;
        /// <summary>Room-local mouth of the pipe, over the pool.</summary>
        public Vector3 spout;
        /// <summary>Running at level start.</summary>
        public bool open = true;
    }
}
