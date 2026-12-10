using System;
using System.Collections.Generic;
using System.Globalization;
using NullSpace.Core;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch5_Night_Amendment §3 (night line) level data and validation. Every field is optional; a level without
    /// <c>sun.night</c> may use none of them and behaves exactly as before. Messages are the same as
    /// <c>Tools/LevelSolver/check_ch5.py</c> <c>_validate_night</c> / <c>check_aperture_margins</c>.
    /// </summary>
    public partial class LevelLayout
    {
        /// <summary>§1.2 the only time switch: arriving in <see cref="TimeSwitchLayout.roomId"/>. Required with <c>sun.night</c>.</summary>
        public TimeSwitchLayout timeSwitch = new TimeSwitchLayout();
        /// <summary>§3 / §4.3 night stars (at most one per zone).</summary>
        public List<NightStarLayout> nightStars = new List<NightStarLayout>();
        /// <summary>§4.6 the night ending's goal box (same convention as <see cref="goal"/>); only active at night.</summary>
        public RoomBoxLayout nightGoal = new RoomBoxLayout();

        /// <summary>The level declares <c>sun.night</c> (it has a night at all).</summary>
        public bool HasNight => sun != null && sun.HasNight;
        public bool HasTimeSwitch => timeSwitch != null && timeSwitch.IsPresent;
        public bool HasNightGoal => nightGoal != null && nightGoal.IsPresent;

        /// <summary>
        /// The light the mirrors, surfaces and beams read at <paramref name="time"/> (§2.1): Day = <c>sun.direction</c>
        /// (as <see cref="LightAt"/>; down when unset), Night = the normalized moon. Night in a level without one throws.
        /// </summary>
        public Vector3 LightDirection(TimeOfDay time)
        {
            if (time == TimeOfDay.Day)
                return sun != null && sun.direction.sqrMagnitude > 0f ? sun.direction : Vector3.down;
            if (!HasNight) throw new InvalidOperationException($"Level '{levelId}' has no sun.night.");
            return sun.night.direction.normalized;
        }

        /// <summary>
        /// §2.2 (check_ch5.light_at): the light falling on a mirror's surfaces at <paramref name="yaw"/>. Day: exactly
        /// <see cref="LightAt"/> (always true). Night: false = the mirror catches no moonlight (the surfaces are all fog).
        /// </summary>
        public bool TryLightAt(MirrorLayout mirror, float yaw, TimeOfDay time, out Vector3 light)
        {
            if (time == TimeOfDay.Day)
            {
                light = LightAt(mirror, yaw);
                return true;
            }
            return ShadowBridgeMath.TryLight(LightDirection(TimeOfDay.Night), mirror.tilt, yaw, true, out light);
        }

        /// <summary>§4.5: the aperture gets the occlusion query (the level's <c>sun.occlusion</c>, or its own flag).</summary>
        public bool ApertureTestsOcclusion(ApertureLayout aperture) =>
            (sun != null && sun.occlusion) || (aperture != null && aperture.occlusion);

        /// <summary>The runtime needs a <see cref="SunOcclusion"/> model: <c>sun.occlusion</c> or any aperture's flag.</summary>
        public bool NeedsSunOcclusionModel
        {
            get
            {
                if (sun != null && sun.occlusion) return true;
                if (rooms != null)
                    foreach (RoomLayout room in rooms)
                        if (room?.apertures != null)
                            foreach (ApertureLayout a in room.apertures)
                                if (a != null && a.occlusion) return true;
                return false;
            }
        }

        /// <summary>Ids of the power sources (sensors and plates) with <c>latch: true</c>, level order.</summary>
        public List<string> LatchSourceIds()
        {
            var ids = new List<string>();
            foreach (var (id, latch, _, _) in PowerSources())
                if (latch) ids.Add(id);
            return ids;
        }

        public NightStarLayout NightStar(string id) => nightStars?.Find(s => s != null && s.id == id);

        /// <summary>
        /// check_ch5._sources: every power source in level order (a later duplicate id replaces the earlier one there;
        /// plate ids are unique by validation): id, its latch flag, its room and whether it is a sensor.
        /// </summary>
        IEnumerable<(string id, bool latch, RoomLayout room, bool sensor)> PowerSources()
        {
            if (rooms == null) yield break;
            foreach (RoomLayout room in rooms)
            {
                if (room?.fixtures == null) continue;
                foreach (FixtureLayout f in room.fixtures)
                {
                    if (f == null) continue;
                    if (f.IsSensor && !string.IsNullOrEmpty(f.id)) yield return (f.id, f.latch, room, true);
                    else if (f.plate != null && !string.IsNullOrEmpty(f.plate.id)) yield return (f.plate.id, f.plate.latch, room, false);
                }
            }
        }

        /// <summary>
        /// §10 T2 (check_ch5.APERTURE_MARGIN_ACCEPTED): (level, aperture, pose index, time) whose facing within
        /// <see cref="ApertureMargin"/> of the threshold is explained as harmless. Keep in step with the Python table.
        /// </summary>
        public static readonly HashSet<(string level, string aperture, int pose, TimeOfDay time)> ApertureMarginAccepted =
            new HashSet<(string, string, int, TimeOfDay)>
            {
                // T2 lead ruling 2026-11-27: the wall normal fixes the facing (0.177 by day in pose 4, no light);
                // even forced in, the day ray misses Moon_W3 by 9.07 m. Same entry as check_ch5.
                ("Level_C5_Monument", "Sky_W3", 4, TimeOfDay.Day),
            };

        /// <summary>§10 T2: an aperture's facing may not sit this close to <see cref="LightBeamSolver.FacingThreshold"/>.</summary>
        public const float ApertureMargin = 0.05f;

        void ValidateNight()
        {
            nightStars ??= new List<NightStarLayout>();
            timeSwitch ??= new TimeSwitchLayout();
            nightGoal ??= new RoomBoxLayout();
            string lid = levelId;
            bool levelOcclusion = sun != null && sun.occlusion;
            foreach (RoomLayout room in rooms)
                foreach (ApertureLayout a in room.apertures)
                    if (a.occlusion && levelOcclusion)
                        throw new FormatException($"Level '{lid}': aperture '{a.id}' has occlusion, which cannot be combined with " +
                                                  "the level's sun.occlusion (§3).");

            // check_ch5._sources is a dict: the last source of an id wins, in the order the id first appeared.
            var sources = new Dictionary<string, (RoomLayout room, bool sensor, bool latch)>(StringComparer.Ordinal);
            var order = new List<string>();
            foreach (var (id, latch, room, sensor) in PowerSources())
            {
                if (!sources.ContainsKey(id)) order.Add(id);
                sources[id] = (room, sensor, latch);
            }
            var latchUsers = order.FindAll(id => sources[id].latch);

            // a figure's time is checked on every level (a day level too: "dusk" is no time), as check_ch5
            foreach (FigureLayout f in figures)
                if (f.TimeText != NightRules.DayFigure && f.TimeText != NightRules.NightFigure)
                    throw new FormatException($"Level '{lid}': figure '{f.id}' has unknown time '{f.time}' (day | night).");

            if (!HasNight)
            {
                var used = new List<string>();
                if (HasTimeSwitch) used.Add("timeSwitch");
                if (nightStars.Count > 0) used.Add("nightStars");
                if (HasNightGoal) used.Add("nightGoal");
                foreach (FigureLayout f in figures) if (f.IsNightFigure) used.Add($"figure '{f.id}' time night");
                foreach (FigureLayout f in figures) if (f.HasRequires) used.Add($"figure '{f.id}' requires");
                foreach (ShadowSurfaceLayout s in shadowSurfaces)
                    if (!string.IsNullOrEmpty(s.time)) used.Add($"shadow surface '{s.id}' time {s.time}");
                // Ch7 §8 (2026-12-09): chapter 7 levels latch without a night (no time switch, no stars)
                if (!IsCh7Level) foreach (string id in latchUsers) used.Add($"source '{id}' latch");
                if (hints != null)
                    foreach (LevelHint h in hints)
                        if (h != null && (IsNightFallHint(h) || IsNightVerbHint(h))) used.Add($"hint on {h.on}");
                if (used.Count > 0)
                    throw new FormatException($"Level '{lid}': {used[0]} needs sun.night (a level without night may not use night fields).");
                return;
            }

            Vector3 d = sun.night.direction;
            if (Mathf.Abs(d.magnitude - 1f) > 1e-3f || d.y >= 0f)
                throw new FormatException($"Level '{lid}': sun.night.direction {d} must be a unit vector pointing down (y < 0).");

            if (!HasTimeSwitch) throw new FormatException($"Level '{lid}': a level with sun.night needs timeSwitch.");
            RoomLayout switchRoom = Room(timeSwitch.roomId)
                                    ?? throw new FormatException($"Level '{lid}': timeSwitch names unknown room '{timeSwitch.roomId}'.");
            if (switchRoom.IsRotatable || switchRoom.IsScalable)
                throw new FormatException($"Level '{lid}': timeSwitch room '{switchRoom.roomId}' must be neither rotatable nor scalable.");
            List<string> doors = timeSwitch.nightDoors ?? new List<string>();
            if (doors.Count == 0)
                throw new FormatException($"Level '{lid}': timeSwitch.nightDoors must name at least one door of '{switchRoom.roomId}'.");
            foreach (string sid in doors)
                if (switchRoom.doors.Find(x => x.socketId == sid) == null)
                    throw new FormatException($"Level '{lid}': timeSwitch night door '{sid}' is not a door of room '{switchRoom.roomId}'.");
            if (new HashSet<string>(doors, StringComparer.Ordinal).Count != doors.Count)
                throw new FormatException($"Level '{lid}': timeSwitch.nightDoors lists a door twice.");
            // c5-p0 P0-1 (user 2026-11-30): keep doors leave the time as it is (no night door, no duplicate, own doors)
            List<string> keep = timeSwitch.keepDoors ?? new List<string>();
            foreach (string sid in keep)
            {
                if (switchRoom.doors.Find(x => x.socketId == sid) == null)
                    throw new FormatException($"Level '{lid}': timeSwitch keep door '{sid}' is not a door of room '{switchRoom.roomId}'.");
                if (doors.Contains(sid))
                    throw new FormatException($"Level '{lid}': timeSwitch door '{sid}' is both a night door and a keep door.");
            }
            if (new HashSet<string>(keep, StringComparer.Ordinal).Count != keep.Count)
                throw new FormatException($"Level '{lid}': timeSwitch.keepDoors lists a door twice.");
            // §10 rule C (user 2026-11-27): night only after the day locks. A written "requires" (FromJson marks it)
            // must list at least one source; LevelJsonKeys reports the same from the raw JSON.
            TimeSwitchRequiresLayout requires = timeSwitch.requires;
            if (requires != null && (requires.written || (requires.latched != null && requires.latched.Count > 0)))
            {
                List<string> need = requires.latched;
                if (need == null || need.Count == 0)
                    throw new FormatException($"Level '{lid}': timeSwitch.requires.latched must list at least one latch source.");
                if (new HashSet<string>(need, StringComparer.Ordinal).Count != need.Count)
                    throw new FormatException($"Level '{lid}': timeSwitch.requires.latched lists a source twice.");
                foreach (string sid in need)
                {
                    if (sid == null || !sources.TryGetValue(sid, out var src))
                        throw new FormatException($"Level '{lid}': timeSwitch requires unknown source '{sid}'.");
                    if (!src.latch)
                        throw new FormatException($"Level '{lid}': timeSwitch requires source '{sid}', which does not latch.");
                }
            }

            var starIds = new HashSet<string>(StringComparer.Ordinal);
            var starZones = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int k = 0; k < nightStars.Count; k++)
            {
                NightStarLayout st = nightStars[k];
                if (st == null || string.IsNullOrEmpty(st.id))
                    throw new FormatException($"Level '{lid}': night star #{k} is missing 'id'.");
                string label = $"Level '{lid}': night star '{st.id}'";
                if (!starIds.Add(st.id)) throw new FormatException($"Level '{lid}': duplicate night star id '{st.id}'.");
                ZoneLayout zone = null;
                if (HasZones)
                {
                    zone = zones.Find(z => z != null && z.id == st.zone)
                           ?? throw new FormatException($"{label} names unknown zone '{st.zone}'.");
                    if (starZones.TryGetValue(zone.id, out string other))
                        throw new FormatException($"{label}: zone '{zone.id}' already has night star '{other}' (at most one per zone).");
                    starZones[zone.id] = st.id;
                }
                if (st.HasTrigger == st.HasSensor)
                    throw new FormatException($"{label} needs exactly one of 'trigger' and 'sensor'.");
                if (st.HasTrigger)
                {
                    RoomLayout tr = Room(st.trigger.roomId)
                                    ?? throw new FormatException($"{label}: trigger names unknown room '{st.trigger.roomId}'.");
                    Vector3 size = st.trigger.size;
                    if (Mathf.Min(size.x, Mathf.Min(size.y, size.z)) <= 0f)
                        throw new FormatException($"{label}: trigger size must be positive.");
                    if (zone != null && (zone.rooms == null || !zone.rooms.Contains(tr.roomId)))
                        throw new FormatException($"{label}: trigger room '{tr.roomId}' is not in zone '{st.zone}'.");
                    if (!string.IsNullOrEmpty(st.when))
                        throw new FormatException($"{label}: 'when' is only for sensor stars.");
                }
                else
                {
                    if (!sources.TryGetValue(st.sensor, out var src) || !src.sensor)
                        throw new FormatException($"{label} names unknown sensor '{st.sensor}'.");
                    if (st.when != NightStarLayout.WhenLit && st.when != NightStarLayout.WhenDark)
                        throw new FormatException($"{label}: when must be 'lit' or 'dark'.");
                    if (zone != null && (zone.rooms == null || !zone.rooms.Contains(src.room.roomId)))
                        throw new FormatException($"{label}: sensor '{st.sensor}' is not in zone '{st.zone}'.");
                }
            }

            foreach (FigureLayout f in figures)
            {
                string label = $"Level '{lid}': figure '{f.id}'";
                if (f.TimeText != NightRules.DayFigure && f.TimeText != NightRules.NightFigure)
                    throw new FormatException($"{label} has unknown time '{f.time}' (day | night).");
                if (f.HasRequires)
                {
                    if (!f.IsNightFigure) throw new FormatException($"{label}: requires is only for night figures.");
                    foreach (string star in f.requires.nightStars)
                        if (star == null || !starIds.Contains(star))
                            throw new FormatException($"{label} requires unknown night star '{star}'.");
                }
            }
            foreach (ShadowSurfaceLayout s in shadowSurfaces)
            {
                string t = s.TimeText;
                if (t != NightRules.BothSurface && t != NightRules.DaySurface && t != NightRules.NightSurface)
                    throw new FormatException($"Level '{lid}': shadow surface '{s.id}' has unknown time '{s.time}' (both | day | night).");
            }

            if (HasNightGoal)
            {
                RoomLayout gr = Room(nightGoal.roomId)
                                ?? throw new FormatException($"Level '{lid}': nightGoal names unknown room '{nightGoal.roomId}'.");
                if (gr.IsRotatable) throw new FormatException($"Level '{lid}': nightGoal room '{gr.roomId}' must not be rotatable.");
                Vector3 size = nightGoal.size;
                if (Mathf.Min(size.x, Mathf.Min(size.y, size.z)) <= 0f)
                    throw new FormatException($"Level '{lid}': nightGoal size must be positive.");
            }
            ValidateApertureMargins();
        }

        /// <summary>
        /// §10 T2 (check_ch5.check_aperture_margins): in every reachable pose of its room and under each light, an
        /// aperture's facing dot(−light, normal) keeps <see cref="ApertureMargin"/> from the 0.2 threshold unless
        /// <see cref="ApertureMarginAccepted"/> explains it. Both lights normalized (the authored sun need not be unit),
        /// as check_ch5.light_direction.
        /// </summary>
        void ValidateApertureMargins()
        {
            Vector3 sunLight = LightDirection(TimeOfDay.Day).normalized, moon = LightDirection(TimeOfDay.Night);
            foreach (RoomLayout room in rooms)
            {
                if (room.apertures == null || room.apertures.Count == 0) continue;
                IEnumerable<RoomPose> poses = room.IsRotatable ? ReachablePoses(room) : new HashSet<RoomPose> { RoomPose.Identity };
                foreach (RoomPose pose in poses)
                    foreach (ApertureLayout a in room.apertures)
                    {
                        Vector3 n = pose.Rotation * FaceGeometry.Normal(a.Side);
                        foreach (TimeOfDay time in new[] { TimeOfDay.Day, TimeOfDay.Night })
                        {
                            float dot = Vector3.Dot(-(time == TimeOfDay.Day ? sunLight : moon), n);
                            if (Mathf.Abs(dot - LightBeamSolver.FacingThreshold) < ApertureMargin
                                && !ApertureMarginAccepted.Contains((levelId, a.id, pose.Index, time)))
                                throw new FormatException(
                                    $"Level '{levelId}': aperture '{a.id}' of room '{room.roomId}' in pose {pose.Index} faces the " +
                                    $"{(time == TimeOfDay.Day ? "sun" : "moon")} at {dot.ToString("0.000", CultureInfo.InvariantCulture)}, within " +
                                    $"{ApertureMargin.ToString(CultureInfo.InvariantCulture)} of the 0.2 threshold; move it or explain it in " +
                                    "APERTURE_MARGIN_ACCEPTED.");
                        }
                    }
            }
        }

        static bool IsNightFallHint(LevelHint h) =>
            Enum.TryParse(h.on, true, out HintTrigger t) && t == HintTrigger.NightFall;

        static bool IsNightVerbHint(LevelHint h) =>
            Enum.TryParse(h.show, true, out HintVerb v) && v == HintVerb.Night;
    }

    /// <summary>
    /// Ch5_Night_Amendment §1.2 / §3 / §10 rule C: <c>"timeSwitch": { "roomId": "Room_H1", "nightDoors": ["Socket_H1_D"],
    /// "requires": { "latched": ["Sensor_W4", "Plate_E5", "D3_Sensor"] } }</c>. A night door gives Night only once every
    /// <see cref="TimeSwitchRequiresLayout.latched"/> source is latched (user 2026-11-27: no night route around a day
    /// puzzle); without <c>requires</c> a night door always gives Night (as before).
    /// </summary>
    [Serializable]
    public class TimeSwitchLayout
    {
        public string roomId;
        public List<string> nightDoors = new List<string>();
        /// <summary>
        /// c5-p0 P0-1 (user 2026-11-30): doors of the switch room that leave the time as it is (chapter 5: the west and
        /// east wing doors, so a wing done at night comes home at night). Every other non-night door still gives Day.
        /// Empty = as before. Chapter 5 gets it from <see cref="TimeSwitchKeepDoors"/> until its JSON is next rebuilt.
        /// </summary>
        public List<string> keepDoors = new List<string>();
        /// <summary>Rule C gate. JsonUtility gives a missing <c>requires</c> as an empty one = no gate.</summary>
        /// <summary>
        /// Rule C gate (empty <c>latched</c> = no gate). JsonUtility gives an unwritten <c>requires</c> as an empty
        /// instance; <see cref="LevelLayout.FromJson"/> marks a written one (<see cref="TimeSwitchRequiresLayout.written"/>),
        /// so a written <c>requires</c> without a source is an error in <see cref="LevelLayout.Validate"/>.
        /// </summary>
        public TimeSwitchRequiresLayout requires = new TimeSwitchRequiresLayout();

        /// <summary>The latch sources a night door waits for (empty = no gate).</summary>
        public IReadOnlyList<string> RequiredLatches =>
            requires?.latched ?? (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>
        /// Rule C (ch5_model.time_after_arrival): every required source is latched. <paramref name="isLatched"/> null =
        /// nothing latched (so only a switch without <c>requires</c> passes).
        /// </summary>
        public bool NightAllowed(Func<string, bool> isLatched)
        {
            foreach (string id in RequiredLatches)
                if (isLatched == null || !isLatched(id)) return false;
            return true;
        }

        /// <summary>JsonUtility gives a missing <c>timeSwitch</c> as an all-default instance: present = anything written.</summary>
        public bool IsPresent => !string.IsNullOrEmpty(roomId) || (nightDoors != null && nightDoors.Count > 0)
                                 || (requires != null && (requires.written || (requires.latched != null && requires.latched.Count > 0)));

        public bool IsNightDoor(string socketId) =>
            socketId != null && nightDoors != null && nightDoors.Contains(socketId);

        public bool IsKeepDoor(string socketId) =>
            socketId != null && keepDoors != null && keepDoors.Contains(socketId);
    }

    /// <summary>Ch5_Night_Amendment §10 rule C: <c>timeSwitch.requires</c>.</summary>
    [Serializable]
    public class TimeSwitchRequiresLayout
    {
        public List<string> latched = new List<string>();

        /// <summary>The level JSON writes this <c>requires</c> (set by <see cref="LevelLayout.FromJson"/>; not serialized).</summary>
        [NonSerialized] public bool written;
    }

    /// <summary>
    /// A goal-style box (Ch5_Night_Amendment §3 star <c>trigger</c>, <c>nightGoal</c>): <see cref="center"/> is the
    /// room-local bottom centre (as <see cref="GoalLayout.center"/>), <see cref="size"/> the full extent. No default size.
    /// </summary>
    [Serializable]
    public class RoomBoxLayout
    {
        public string roomId;
        public Vector3 center;
        public Vector3 size;

        /// <summary>JsonUtility gives a missing box as an all-default instance: present = anything written.</summary>
        public bool IsPresent => !string.IsNullOrEmpty(roomId) || center != Vector3.zero || size != Vector3.zero;
    }

    /// <summary>
    /// Ch5_Night_Amendment §3 / §4.3 / §10 A: a night star. Either a <see cref="trigger"/> box (the player's feet in it at
    /// night) or a <see cref="sensor"/> + <see cref="when"/> ("lit" | "dark"), lit only on the edge a player action causes.
    /// </summary>
    [Serializable]
    public class NightStarLayout
    {
        public const string WhenLit = "lit", WhenDark = "dark";

        public string id;
        public string zone;
        public RoomBoxLayout trigger = new RoomBoxLayout();
        public string sensor;
        public string when;

        public bool HasTrigger => trigger != null && trigger.IsPresent;
        public bool HasSensor => !string.IsNullOrEmpty(sensor);
        /// <summary>Sensor stars: the wanted sensor state is lit (otherwise dark).</summary>
        public bool WantsLit => when == WhenLit;
    }
}
