using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch6 P2 §8.3 snow counterweights (<c>Ch6_P2_Mechanics_Contract.md</c>): room-level <c>snowSources</c> (an eave's
    /// snow collector on a door) and <c>snowBuckets</c> (a hanging bucket fed through doors of its room; full = it sinks
    /// and its rope lifts a <see cref="PlatformLayout"/> of the same room; a hanging pull handle dumps it). Missing =
    /// none, so every older level parses, validates and generates as before.
    /// </summary>
    public partial class LevelLayout
    {
        public const float DefaultBucketFillSeconds = 3f, MinBucketFillSeconds = 0.5f, MaxBucketFillSeconds = 30f;
        /// <summary>Bucket box (m): square side and height; how far a full bucket hangs below an empty one.</summary>
        public const float BucketSide = 0.8f, BucketHeight = 0.7f, BucketDrop = 0.8f;
        /// <summary>
        /// The bucket has no collider, so its lowest bottom must hang above any head (§8.3: a walk-through bucket is a
        /// look, never a step).
        /// </summary>
        public const float BucketMinClearance = 2.0f;
        /// <summary>The pull handle: a cube of this side; it hangs at least this high (no foothold) and clears riding heads.</summary>
        public const float SnowLeverSize = 0.24f, SnowLeverMinHeight = 2.2f, SnowLeverRiderHeadroom = 2.0f, SnowLeverRiderMargin = 0.4f;

        /// <summary>The level has at least one snow source or bucket.</summary>
        public bool HasSnow
        {
            get
            {
                if (rooms == null) return false;
                foreach (RoomLayout room in rooms)
                    if (room?.snowSources?.Count > 0 || room?.snowBuckets?.Count > 0) return true;
                return false;
            }
        }

        /// <summary>The bucket <paramref name="id"/> and its room, or (null, null).</summary>
        public (RoomLayout room, SnowBucketLayout bucket) FindSnowBucket(string id)
        {
            if (rooms != null && id != null)
                foreach (RoomLayout room in rooms)
                    if (room?.snowBuckets != null)
                        foreach (SnowBucketLayout b in room.snowBuckets)
                            if (b != null && b.id == id) return (room, b);
            return (null, null);
        }

        /// <summary>
        /// §8.2 static form of the flow rule (the runtime judges live door frames): snow leaves a source through a wall
        /// door or a floor hatch, and comes out of a wall door (wall → wall) or a ceiling hatch (floor hatch → ceiling hatch).
        /// </summary>
        public static bool SnowCanFlow(DoorLayout source, DoorLayout exit)
        {
            if (source == null || exit == null) return false;
            WallSide s = source.Side, e = exit.Side;
            bool sourceWall = s != WallSide.Ceiling && s != WallSide.Floor, exitWall = e != WallSide.Ceiling && e != WallSide.Floor;
            return (sourceWall && exitWall) || (s == WallSide.Floor && e == WallSide.Ceiling);
        }

        /// <summary>Ch6 P2 §8.3: sources, buckets (room, box, from doors, fillSeconds, platform, pull handle).</summary>
        void ValidateSnow()
        {
            if (rooms == null) return;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var sourceDoors = new List<(RoomLayout room, DoorLayout door)>();
            var usedSockets = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomLayout room in rooms)
            {
                if (room?.snowSources == null) continue;
                for (int i = 0; i < room.snowSources.Count; i++)
                {
                    SnowSourceLayout src = room.snowSources[i];
                    if (src == null || string.IsNullOrEmpty(src.id))
                        throw new FormatException($"Level '{levelId}' room '{room.roomId}' snow source '#{i}': is missing 'id'.");
                    string prefix = $"Level '{levelId}' room '{room.roomId}' snow source '{src.id}'";
                    if (!ids.Add(src.id)) throw new FormatException($"{prefix}: duplicate snow id '{src.id}'.");
                    if (room.IsRotatable || room.IsScalable)
                        throw new FormatException($"{prefix}: snow sources need a room that cannot rotate or scale.");
                    if (room.GravityAxisDirection != Vector3.down)
                        throw new FormatException($"{prefix}: snow sources need gravity -Y.");
                    DoorLayout door = string.IsNullOrEmpty(src.socket) ? null : room.doors.Find(d => d.socketId == src.socket);
                    if (door == null)
                        throw new FormatException($"{prefix}: socket '{src.socket}' is not a door of room '{room.roomId}'.");
                    if (door.IsCut || door.IsFold)
                        throw new FormatException($"{prefix}: socket '{src.socket}' cannot have kind '{door.kind}' (must be Fixed or Reconfigurable).");
                    if (door.steam) throw new FormatException($"{prefix}: socket '{src.socket}' is already a steam door.");
                    if (door.concealed) throw new FormatException($"{prefix}: socket '{src.socket}' cannot be concealed.");
                    if (door.Side == WallSide.Ceiling)
                        throw new FormatException($"{prefix}: socket '{src.socket}' is a ceiling hatch; snow only falls down (use a wall door or a floor hatch).");
                    if (!usedSockets.Add(src.socket)) throw new FormatException($"{prefix}: socket '{src.socket}' already has a snow source.");
                    sourceDoors.Add((room, door));
                }
            }

            var drivenPlatforms = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (RoomLayout room in rooms)
            {
                if (room?.snowBuckets == null) continue;
                for (int i = 0; i < room.snowBuckets.Count; i++)
                {
                    SnowBucketLayout b = room.snowBuckets[i];
                    if (b == null || string.IsNullOrEmpty(b.id))
                        throw new FormatException($"Level '{levelId}' room '{room.roomId}' snow bucket '#{i}': is missing 'id'.");
                    string prefix = $"Level '{levelId}' room '{room.roomId}' snow bucket '{b.id}'";
                    if (!ids.Add(b.id)) throw new FormatException($"{prefix}: duplicate snow id '{b.id}'.");
                    if (room.IsRotatable || room.IsScalable)
                        throw new FormatException($"{prefix}: snow buckets need a room that cannot rotate or scale.");
                    if (room.GravityAxisDirection != Vector3.down)
                        throw new FormatException($"{prefix}: snow buckets need gravity -Y (room gravity {room.GravityAxisDirection}).");
                    ValidateBucketBox(room, b, prefix);
                    ValidateBucketFrom(room, b, prefix, sourceDoors);
                    if (float.IsNaN(b.fillSeconds) || b.fillSeconds < MinBucketFillSeconds || b.fillSeconds > MaxBucketFillSeconds)
                        throw new FormatException(
                            $"{prefix}: fillSeconds {b.fillSeconds.ToString(CultureInfo.InvariantCulture)} must be in [{MinBucketFillSeconds:0.##}, {MaxBucketFillSeconds:0.##}].");
                    PlatformLayout platform = ValidateBucketPlatform(room, b, prefix, drivenPlatforms);
                    ValidateBucketLever(room, b, platform, prefix);
                }
            }
        }

        void ValidateBucketBox(RoomLayout room, SnowBucketLayout b, string prefix)
        {
            Vector3 p = b.position;
            float half = BucketSide * 0.5f;
            if (Mathf.Abs(p.x) > room.size.x * 0.5f - half || Mathf.Abs(p.z) > room.size.z * 0.5f - half
                || p.y + BucketHeight > room.size.y + 1e-3f)
                throw new FormatException($"{prefix}: the bucket at {p} must hang inside room '{room.roomId}'.");
            if (p.y - BucketDrop < BucketMinClearance - 1e-3f)
                throw new FormatException(
                    $"{prefix}: a full bucket must hang at least {BucketMinClearance:0.##} m above the floor (bottom {p.y.ToString(CultureInfo.InvariantCulture)} m − drop {BucketDrop:0.##} m).");
        }

        void ValidateBucketFrom(RoomLayout room, SnowBucketLayout b, string prefix, List<(RoomLayout room, DoorLayout door)> sources)
        {
            if (b.from == null || b.from.Count == 0) throw new FormatException($"{prefix}: from must be non-empty.");
            foreach (string entry in b.from)
            {
                DoorLayout door = string.IsNullOrEmpty(entry) ? null : room.doors.Find(d => d.socketId == entry);
                if (door == null) throw new FormatException($"{prefix}: from names '{entry}', which is not a door of room '{room.roomId}'.");
                if (door.IsCut || door.IsFold)
                    throw new FormatException($"{prefix}: from door '{entry}' cannot have kind '{door.kind}' (must be Fixed or Reconfigurable).");
                bool reachable = false;
                foreach ((RoomLayout sRoom, DoorLayout sDoor) in sources)
                {
                    if (sDoor.socketId == door.socketId || !SnowCanFlow(sDoor, door)) continue;
                    if (HasInitialConnection(sDoor.socketId, door.socketId)
                        || (sDoor.IsReconfigurable && door.IsReconfigurable
                            && string.Equals(sDoor.type ?? "Standard", door.type ?? "Standard", StringComparison.Ordinal)
                            && (!HasZones || ZoneOf(sRoom.roomId) == ZoneOf(room.roomId))))
                    {
                        reachable = true;
                        break;
                    }
                }
                if (!reachable)
                    throw new FormatException(
                        $"{prefix}: from door '{entry}' can never get snow (no snow source can be linked to it so that the snow falls: wall → wall, floor hatch → ceiling hatch).");
            }
        }

        PlatformLayout ValidateBucketPlatform(RoomLayout room, SnowBucketLayout b, string prefix, Dictionary<string, string> driven)
        {
            if (string.IsNullOrEmpty(b.platform)) throw new FormatException($"{prefix}: is missing 'platform'.");
            PlatformLayout platform = room.platforms?.Find(p => p != null && p.id == b.platform);
            if (platform == null)
                throw new FormatException($"{prefix}: platform '{b.platform}' is not a platform of room '{room.roomId}' (the rope needs both in one room).");
            if (!string.IsNullOrEmpty(platform.drivenBy))
                throw new FormatException($"{prefix}: platform '{b.platform}' is already driven by '{platform.drivenBy}'.");
            if (platform.stops.Count != 2 || platform.initialStop != 0)
                throw new FormatException($"{prefix}: platform '{b.platform}' needs exactly 2 stops and to start at stop 0 (empty bucket = stop 0).");
            if (driven.TryGetValue(b.platform, out string other))
                throw new FormatException($"{prefix}: platform '{b.platform}' already hangs on bucket '{other}'.");
            driven[b.platform] = b.id;
            return platform;
        }

        void ValidateBucketLever(RoomLayout room, SnowBucketLayout b, PlatformLayout platform, string prefix)
        {
            Vector3 l = b.lever;
            float half = SnowLeverSize * 0.5f;
            if (Mathf.Abs(l.x) > room.size.x * 0.5f - half - 0.2f || Mathf.Abs(l.z) > room.size.z * 0.5f - half - 0.2f
                || l.y + half > room.size.y - 0.1f)
                throw new FormatException($"{prefix}: the pull handle at {l} must hang inside room '{room.roomId}', at least 0.2 m from the walls.");
            if (l.y - half < SnowLeverMinHeight - 1e-3f)
                throw new FormatException(
                    $"{prefix}: the pull handle must hang at least {SnowLeverMinHeight:0.##} m above the floor (bottom {(l.y - half).ToString(CultureInfo.InvariantCulture)} m), so it is never a foothold.");
            var handle = new Bounds(l, Vector3.one * SnowLeverSize);
            foreach (FixtureLayout fx in room.fixtures)
                if (fx != null && StrictlyOverlap(fx.GetBounds(room), handle))
                    throw new FormatException($"{prefix}: the pull handle overlaps fixture '{fx.id}'.");
            if (room.platforms != null)
                foreach (PlatformLayout p in room.platforms)
                {
                    if (p == null) continue;
                    Bounds riders = p.SweptBounds;
                    riders.Encapsulate(riders.max + Vector3.up * SnowLeverRiderHeadroom);
                    riders.Expand(new Vector3(2f * SnowLeverRiderMargin, 0f, 2f * SnowLeverRiderMargin));
                    if (StrictlyOverlap(riders, handle))
                        throw new FormatException(
                            $"{prefix}: the pull handle hangs over the path of platform '{p.id}' (keep {SnowLeverRiderMargin:0.##} m beside it, or {SnowLeverRiderHeadroom:0.##} m above its top stop).");
                }
        }
    }

    /// <summary>Ch6 P2 §8.3 an eave's snow collector on a door: snow falls out of that door's open partner.</summary>
    [Serializable]
    public class SnowSourceLayout
    {
        public string id;
        /// <summary>A door of this room (wall door or floor hatch; Fixed or Reconfigurable).</summary>
        public string socket;
    }

    /// <summary>
    /// Ch6 P2 §8.3 a hanging snow bucket: fills while snow falls out of one of its <see cref="from"/> doors, sinks at the
    /// mark (full) and lifts its <see cref="platform"/> to the top stop; its pull handle <see cref="lever"/> dumps it.
    /// </summary>
    [Serializable]
    public class SnowBucketLayout
    {
        public string id;
        /// <summary>Room-local bottom centre of the empty bucket (it hangs; a full one is <see cref="LevelLayout.BucketDrop"/> lower).</summary>
        public Vector3 position;
        /// <summary>Doors of this room whose falling snow lands in the bucket.</summary>
        public List<string> from = new List<string>();
        /// <summary>Seconds of falling snow from empty to the mark.</summary>
        public float fillSeconds = LevelLayout.DefaultBucketFillSeconds;
        /// <summary>A platform of this room (2 stops, starts at 0): empty = stop 0, full = stop 1.</summary>
        public string platform;
        /// <summary>Room-local centre of the hanging pull handle that dumps the bucket.</summary>
        public Vector3 lever;
    }
}
