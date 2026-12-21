using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch5 §1.2 / §2.2 / §3.2: JsonUtility silently ignores unknown keys, but the chapter 5 contract wants them reported
    /// for its new data (room <c>scale</c>, <c>figures</c>, <c>pits</c>, <c>mirrors</c>, <c>shadowSurfaces</c>,
    /// <c>casters</c>). This reads the raw level JSON into a small tree (objects keep their key order and duplicates)
    /// and checks only those objects; every error names the level and the item (CLAUDE.md: name the container).
    /// Older data is not checked, so existing levels behave exactly as before.
    /// </summary>
    internal sealed class LevelJsonKeys
    {
        // A single FromJson call can inspect the same document for unknown keys,
        // optional lamp positions, sun, night requirements and act overrides.
        // Keep this tree local to one parse, including failed reads.
        readonly string json;
        bool m_Read;
        object m_Root;
        public LevelJsonKeys(string source) => json = source;

        object Root()
        {
            if (m_Read) return m_Root;
            m_Read = true;
            try { m_Root = new Reader(json).ReadDocument(); }
            catch (FormatException) { } // JsonUtility already accepted it. Keep the existing fallback.
            return m_Root;
        }

        static readonly string[] s_Ch5Keys =
        {
            "\"scale\"", "\"figures\"", "\"pits\"", "\"mirrors\"", "\"shadowSurfaces\"", "\"casters\"",
            "\"nightStars\"", "\"timeSwitch\"", "\"nightGoal\"", "\"night\"", "\"moonWells\""
        };

        // Ch6_Mechanics_Contract §1.3 / §2.3 / §3.3 (P0: keys only; the values are LevelLayout.ValidateCh6's)
        static readonly string[] s_Ch6Keys = { "\"ice\"", "\"iceFloors\"", "\"standingDoors\"", "\"footprints\"",
            "\"lamps\"", "\"lampSockets\"", "\"shoji\"", "\"platforms\"",
            "\"snowSources\"", "\"snowBuckets\"",
            "\"pools\"", "\"poolValves\"", "\"poolInlets\"",
            "\"acts\"", "\"sideQuests\"", // Ch6 phase 2 §1 / §3
            "\"boxTraps\"", // Issue #73
            "\"items\"", "\"itemSlots\"", // Ch7 carry §3
            "\"cueDesk\"", "\"cues\"", "\"followSpots\"" }; // Ch7 stage machinery

        static readonly string[] Vector = { "x", "y", "z" };
        static readonly string[] ScaleKeys = { "levels", "initial" };
        static readonly string[] FigureKeys =
        {
            "id", "shape", "socket", "eye", "lookAt", "posTolerance", "angleTolerance", "hold", "pose", "timed",
            "from", "to", "width", "pit", "time", "requires"
        };
        static readonly string[] RequiresKeys = { "nightStars" };
        static readonly string[] PoseKeys = { "roomId", "pose" };
        static readonly string[] PitKeys = { "id", "roomId", "center", "size", "returnTo" };
        static readonly string[] MirrorKeys = { "id", "roomId", "position", "tilt", "yawRange", "initialYaw", "wideRange", "cranks" };
        static readonly string[] CrankKeys = { "id", "position" };
        static readonly string[] SurfaceKeys = { "id", "roomId", "rule", "y", "area", "pitReturn", "mirror", "time" };
        static readonly string[] AreaKeys = { "xMin", "xMax", "zMin", "zMax" };
        static readonly string[] CasterKeys = { "id", "roomId", "center", "size" };
        // Ch5_Night_Amendment §3
        static readonly string[] NightSunKeys = { "direction" };
        static readonly string[] TimeSwitchKeys = { "roomId", "nightDoors", "keepDoors", "requires" };
        static readonly string[] TimeSwitchRequiresKeys = { "latched" };
        static readonly string[] StarKeys = { "id", "zone", "trigger", "sensor", "when" };
        static readonly string[] TriggerKeys = { "roomId", "center", "size" };
        static readonly string[] NightGoalKeys = { "roomId", "center", "size" };
        // Zone_D_Night_MoonRelay_v0.1.md §3.2 (user 2026-12-02, scheme B)
        static readonly string[] WellKeys = { "id", "time", "catch", "feeds", "direction" };
        static readonly string[] WellCatchKeys = { "mirror", "roomId", "center", "size", "planeY" };
        static readonly string[] WellCenterKeys = { "x", "z" };
        static readonly string[] IceKeys = { "id", "seal", "center", "size", "meltFrom" };
        static readonly string[] IceFloorKeys = { "id", "face", "center", "size" };
        static readonly string[] StandingDoorKeys = { "id", "center", "facing", "front", "back" };
        // Ch6 P2 §6.3 footprints in the snow
        static readonly string[] BoxTrapKeys = { "id", "roomId", "center", "size" }; // Issue #73
        static readonly string[] FootprintKeys = { "id", "lantern", "plate", "snow" };
        static readonly string[] FootprintSnowKeys = { "center", "size" };
        // Ch6 P2 §7.3 warm-lit shoji
        static readonly string[] LampKeys = { "id", "socket", "position", "yaw" };
        static readonly string[] LampSocketKeys = { "id", "position", "shoji" };
        // Ch7 carry §3
        static readonly string[] ItemKeys = { "id", "kind", "code", "slot", "keep", "spare" };
        static readonly string[] ItemSlotKeys = { "id", "position", "yaw", "accepts", "powers", "lock", "nameKey", "size" };
        static readonly string[] ItemAcceptsKeys = { "kind", "code" };
        // Ch7 stage machinery §1
        static readonly string[] CueDeskKeys = { "slots", "go" };
        static readonly string[] CueGoKeys = { "id", "roomId", "position", "yaw" };
        static readonly string[] CueKeys = { "code", "nameKey", "effects", "requires" };
        static readonly string[] CueEffectKeys = { "platform", "stop", "enable", "disable", "connect", "seal", "reveal", "conceal" };
        static readonly string[] CueRequireKeys = { "powered", "active", "revealed", "nameKey" };
        static readonly string[] FollowSpotKeys = { "id", "position", "aims", "initialAim", "gelSlot" };
        static readonly string[] SpotAimKeys = { "id", "yaw", "pitch" };
        static readonly string[] ShojiKeys = { "id", "wall", "offset", "elevation", "width", "height", "depth", "behind" };
        // Ch6 P2 §8.0.3 moving platforms
        static readonly string[] PlatformKeys = { "id", "center", "size", "axis", "stops", "initialStop", "speed", "drivenBy" };
        // Ch6 P2 §8.3 snow counterweights
        static readonly string[] SnowSourceKeys = { "id", "socket" };
        static readonly string[] SnowBucketKeys = { "id", "position", "from", "fillSeconds", "platform", "lever" };
        // Ch6 P2 §9.3 water levels and reflections
        static readonly string[] PoolKeys = { "id", "center", "size", "fullLevel", "floats" };
        static readonly string[] PoolValveKeys = { "id", "position", "pools", "full", "seconds" };
        static readonly string[] PoolInletKeys = { "id", "pool", "position", "spout", "open" };
        // Ch6 phase 2 §1.1 acts, §3.1 side quests
        static readonly string[] ActKeys =
            { "id", "nameKey", "startVia", "connections", "sockets", "bodies", "valves", "inlets", "frozen", "items", "platforms", "spots" };
        static readonly string[] ActConnectionKeys = { "a", "b" };
        static readonly string[] ActSocketKeys = { "id", "enabled", "powered", "discovered", "revealed" };
        static readonly string[] ActItemKeys = { "id", "slot" }; // Ch7 stage machinery §5
        static readonly string[] ActPlatformKeys = { "id", "stop" };
        static readonly string[] ActSpotKeys = { "id", "aim" };
        static readonly string[] ActBodyKeys = { "id", "roomId", "position", "yaw" };
        static readonly string[] ActValveKeys = { "id", "full", "locked" };
        static readonly string[] ActInletKeys = { "id", "open" };
        static readonly string[] SideQuestKeys = { "id", "nameKey", "act", "zone", "egg", "display", "eggSlot", "eggItem", "items", "cues" };
        static readonly string[] QuestBoxKeys = { "roomId", "center", "size" };
        static readonly string[] StandingDoorFaceKeys =
            { "socketId", "kind", "type", "enabled", "discovered", "powered", "passes", "maxObjectSize" };

        /// <summary>
        /// Ch5 night §10 rule C: whether the level JSON writes a <c>timeSwitch.requires</c> key (any value, null
        /// included). JsonUtility cannot tell an unwritten nested object from an empty one.
        /// </summary>
        public bool TimeSwitchWritesRequires()
        {
            if (string.IsNullOrEmpty(json) || json.IndexOf("\"timeSwitch\"", StringComparison.Ordinal) < 0
                || json.IndexOf("\"requires\"", StringComparison.Ordinal) < 0) return false;
            object rootValue = Root();
            return rootValue is Obj root && root.Get("timeSwitch") is Obj timeSwitch && timeSwitch.Has("requires")
                   && !IsSerializedDefault(timeSwitch);
        }

        /// <summary>
        /// The all-default timeSwitch <c>JsonUtility.ToJson</c> writes for any LevelLayout (no room, no night doors,
        /// <c>"requires": { "latched": [] }</c>): a round-tripped level, not an authored timeSwitch.
        /// </summary>
        static bool IsSerializedDefault(Obj timeSwitch)
        {
            object room = timeSwitch.Get("roomId");
            if (!(room == null || room is string r && r.Length == 0)) return false;
            object doors = timeSwitch.Get("nightDoors");
            if (!(doors == null || doors is List<object> d && d.Count == 0)) return false;
            object keep = timeSwitch.Get("keepDoors");
            if (!(keep == null || keep is List<object> k && k.Count == 0)) return false;
            return timeSwitch.Get("requires") is Obj req && req.Get("latched") is List<object> l && l.Count == 0;
        }

        /// <summary>
        /// Ch6 §3.3: whether the level JSON writes the top-level key <paramref name="key"/> (any value). JsonUtility gives a
        /// missing nested object as an all-default instance, so presence needs the raw text.
        /// </summary>
        public bool WritesRootKey(string key)
        {
            if (string.IsNullOrEmpty(json) || json.IndexOf("\"" + key + "\"", StringComparison.Ordinal) < 0) return false;
            object rootValue = Root();
            return rootValue is Obj root && root.Has(key);
        }

        /// <summary>Throws <see cref="FormatException"/> for an unknown or duplicate key inside chapter 5 data.</summary>
        public void Check()
        {
            if (string.IsNullOrEmpty(json)) return;
            bool any = false;
            foreach (string key in s_Ch5Keys)
                if (json.IndexOf(key, StringComparison.Ordinal) >= 0) { any = true; break; }
            foreach (string key in s_Ch6Keys)
                if (!any && json.IndexOf(key, StringComparison.Ordinal) >= 0) { any = true; break; }
            if (!any) return;

            object rootValue = Root();
            if (!(rootValue is Obj root)) return;
            string level = root.Get("levelId") as string ?? "?";

            if (root.Get("rooms") is List<object> rooms)
                foreach (object r in rooms)
                    if (r is Obj room)
                    {
                        if (room.Get("scale") is Obj scale)
                            Keys(scale, $"Level '{level}': room '{room.Get("roomId") as string}' scale", ScaleKeys);
                        CheckCh6Room(room, level);
                    }

            Each(root, "figures", level, "figure", FigureKeys, (o, where) =>
            {
                foreach (string v in new[] { "eye", "lookAt", "from", "to" }) Vec(o, v, where);
                if (o.Get("requires") is Obj requires) Keys(requires, where + " requires", RequiresKeys);
                if (o.Get("pose") is Obj pose) Keys(pose, where + " pose", PoseKeys);
            });
            Each(root, "pits", level, "pit", PitKeys, (o, where) =>
            {
                foreach (string v in new[] { "center", "size", "returnTo" }) Vec(o, v, where);
            });
            Each(root, "mirrors", level, "mirror", MirrorKeys, (o, where) =>
            {
                Vec(o, "position", where);
                if (o.Get("cranks") is List<object> cranks)
                    foreach (object c in cranks)
                        if (c is Obj crank)
                        {
                            string cw = $"{where} crank '{crank.Get("id") as string}'";
                            Keys(crank, cw, CrankKeys);
                            Vec(crank, "position", cw);
                        }
            });
            Each(root, "shadowSurfaces", level, "shadow surface", SurfaceKeys, (o, where) =>
            {
                if (o.Get("area") is Obj area) Keys(area, where + " area", AreaKeys);
            });
            Each(root, "casters", level, "caster", CasterKeys, (o, where) =>
            {
                Vec(o, "center", where);
                Vec(o, "size", where);
            });

            Each(root, "nightStars", level, "night star", StarKeys, (o, where) =>
            {
                if (!(o.Get("trigger") is Obj trigger)) return;
                Keys(trigger, where + " trigger", TriggerKeys);
                Vec(trigger, "center", where + " trigger");
                Vec(trigger, "size", where + " trigger");
            });
            Each(root, "moonWells", level, "moon well", WellKeys, (o, where) =>
            {
                if (o.Get("catch") is Obj c)
                {
                    Keys(c, where + " catch", WellCatchKeys);
                    if (c.Get("center") is Obj center) Keys(center, where + " catch center", WellCenterKeys);
                }
                Vec(o, "direction", where);
            });
            if (root.Get("sun") is Obj sun && sun.Get("night") is Obj night)
            {
                Keys(night, $"Level '{level}': sun night", NightSunKeys);
                Vec(night, "direction", $"Level '{level}': sun night");
            }
            if (root.Get("timeSwitch") is Obj timeSwitch)
            {
                Keys(timeSwitch, $"Level '{level}': timeSwitch", TimeSwitchKeys);
                // keys only: an empty / missing "latched" is LevelLayout.Validate's (after the room / door rules, as
                // check_ch5 orders it; FromJson marks the written "requires" via TimeSwitchWritesRequires)
                if (timeSwitch.Get("requires") is Obj requires) Keys(requires, $"Level '{level}': timeSwitch requires", TimeSwitchRequiresKeys);
            }
            Each(root, "acts", level, "act", ActKeys, (o, where) =>
            {
                Items(o, "connections", where + " connection", ActConnectionKeys, null);
                Items(o, "sockets", where + " socket", ActSocketKeys, null);
                Items(o, "bodies", where + " body", ActBodyKeys, (b, w) => Vec(b, "position", w));
                Items(o, "valves", where + " valve", ActValveKeys, null);
                Items(o, "inlets", where + " inlet", ActInletKeys, null);
                Items(o, "items", where + " item", ActItemKeys, null);
                Items(o, "platforms", where + " platform", ActPlatformKeys, null);
                Items(o, "spots", where + " spot", ActSpotKeys, null);
            });
            Each(root, "sideQuests", level, "side quest", SideQuestKeys, (o, where) =>
            {
                foreach (string box in new[] { "egg", "display" })
                    if (o.Get(box) is Obj b)
                    {
                        Keys(b, $"{where} {box}", QuestBoxKeys);
                        Vec(b, "center", $"{where} {box}");
                        Vec(b, "size", $"{where} {box}");
                    }
            });
            if (root.Get("cueDesk") is Obj desk) // Ch7 stage machinery §1
            {
                Keys(desk, $"Level '{level}': cueDesk", CueDeskKeys);
                Each(desk, "go", level, "cueDesk go", CueGoKeys, (o, where) => Vec(o, "position", where));
            }
            Each(root, "cues", level, "cue", CueKeys, (o, where) => { });
            if (root.Get("cues") is List<object> cueList)
                foreach (object c in cueList)
                    if (c is Obj cue)
                    {
                        string where = $"Level '{level}': cue '{cue.Get("code") as string}'";
                        if (cue.Get("effects") is List<object> effects)
                            for (int i = 0; i < effects.Count; i++)
                                if (effects[i] is Obj e) Keys(e, $"{where} effect #{i}", CueEffectKeys);
                        if (cue.Get("requires") is List<object> requires)
                            for (int i = 0; i < requires.Count; i++)
                                if (requires[i] is Obj r) Keys(r, $"{where} requires #{i}", CueRequireKeys);
                    }
            Each(root, "boxTraps", level, "box trap", BoxTrapKeys, (o, where) =>
            {
                Vec(o, "center", where);
                Vec(o, "size", where);
            });
            if (root.Get("nightGoal") is Obj nightGoal)
            {
                Keys(nightGoal, $"Level '{level}': nightGoal", NightGoalKeys);
                foreach (string v in new[] { "center", "size" }) Vec(nightGoal, v, $"Level '{level}': nightGoal");
            }
        }

        /// <summary>Ch6 P0: unknown / duplicate keys in a room's <c>ice</c>, <c>iceFloors</c> and <c>standingDoors</c>.</summary>
        static void CheckCh6Room(Obj room, string level)
        {
            string label = $"Level '{level}': room '{room.Get("roomId") as string}'";
            RoomEach(room, "ice", label, "ice", IceKeys, (o, where) =>
            {
                Vec(o, "center", where);
                Vec(o, "size", where);
            });
            RoomEach(room, "iceFloors", label, "ice floor", IceFloorKeys, (o, where) =>
            {
                Vec(o, "center", where);
                Vec(o, "size", where);
            });
            RoomEach(room, "standingDoors", label, "standing door", StandingDoorKeys, (o, where) =>
            {
                Vec(o, "center", where);
                foreach (string face in new[] { "front", "back" })
                    if (o.Get(face) is Obj f) Keys(f, $"{where} {face}", StandingDoorFaceKeys);
            });
            RoomEach(room, "footprints", label, "footprints", FootprintKeys, (o, where) =>
            {
                Vec(o, "lantern", where);
                if (!(o.Get("snow") is Obj snow)) return;
                Keys(snow, where + " snow", FootprintSnowKeys);
                Vec(snow, "center", where + " snow");
                Vec(snow, "size", where + " snow");
            });
            RoomEach(room, "lamps", label, "lamp", LampKeys, (o, where) => Vec(o, "position", where));
            RoomEach(room, "lampSockets", label, "lamp socket", LampSocketKeys, (o, where) => Vec(o, "position", where));
            RoomEach(room, "shoji", label, "shoji", ShojiKeys, (o, where) => { });
            RoomEach(room, "items", label, "item", ItemKeys, (o, where) => { });
            RoomEach(room, "followSpots", label, "follow spot", FollowSpotKeys, (o, where) =>
            {
                Vec(o, "position", where);
                if (o.Get("aims") is List<object> aims)
                    for (int i = 0; i < aims.Count; i++)
                        if (aims[i] is Obj a) Keys(a, $"{where} aim #{i}", SpotAimKeys);
            });
            RoomEach(room, "itemSlots", label, "item slot", ItemSlotKeys, (o, where) =>
            {
                Vec(o, "position", where);
                Vec(o, "size", where);
                if (o.Get("accepts") is Obj accepts) Keys(accepts, where + " accepts", ItemAcceptsKeys);
            });
            RoomEach(room, "platforms", label, "platform", PlatformKeys, (o, where) =>
            {
                Vec(o, "center", where);
                Vec(o, "size", where);
            });
            RoomEach(room, "snowSources", label, "snow source", SnowSourceKeys, (o, where) => { });
            RoomEach(room, "snowBuckets", label, "snow bucket", SnowBucketKeys, (o, where) =>
            {
                Vec(o, "position", where);
                Vec(o, "lever", where);
            });
            RoomEach(room, "pools", label, "pool", PoolKeys, (o, where) =>
            {
                Vec(o, "center", where);
                Vec(o, "size", where);
            });
            RoomEach(room, "poolValves", label, "pool valve", PoolValveKeys, (o, where) => Vec(o, "position", where));
            RoomEach(room, "poolInlets", label, "pool inlet", PoolInletKeys, (o, where) =>
            {
                Vec(o, "position", where);
                Vec(o, "spout", where);
            });
        }

        /// <summary>
        /// Ch6 P2 §7.3: sets <see cref="LampLayout.positionWritten"/> from the text (JsonUtility cannot tell an unwritten
        /// <c>position</c> from (0, 0, 0)). Rooms and lamps are matched by array index, the order JsonUtility keeps.
        /// </summary>
        public void MarkLampPositions(LevelLayout layout)
        {
            if (layout?.rooms == null || string.IsNullOrEmpty(json) || json.IndexOf("\"lamps\"", StringComparison.Ordinal) < 0) return;
            object rootValue = Root();
            if (!(rootValue is Obj root) || !(root.Get("rooms") is List<object> rooms)) return;
            for (int i = 0; i < rooms.Count && i < layout.rooms.Count; i++)
            {
                if (!(rooms[i] is Obj room) || !(room.Get("lamps") is List<object> lamps) || layout.rooms[i]?.lamps == null) continue;
                for (int j = 0; j < lamps.Count && j < layout.rooms[i].lamps.Count; j++)
                    if (lamps[j] is Obj lamp && layout.rooms[i].lamps[j] != null)
                        layout.rooms[i].lamps[j].positionWritten = lamp.Has("position") && lamp.Get("position") != null;
            }
        }

        /// <summary>
        /// Ch6 phase 2 §1.1: the optional <c>enabled / powered / discovered</c> (Ch7 §5: <c>revealed</c>) flags of each act's <c>sockets</c> entry
        /// (JsonUtility has no nullable bool: unwritten must stay null). Acts and entries are matched by array index.
        /// </summary>
        public void ReadActSocketFlags(LevelLayout layout)
        {
            if (layout?.acts == null || layout.acts.Count == 0 || string.IsNullOrEmpty(json)) return;
            object rootValue = Root();
            if (!(rootValue is Obj root) || !(root.Get("acts") is List<object> acts)) return;
            for (int i = 0; i < acts.Count && i < layout.acts.Count; i++)
            {
                if (!(acts[i] is Obj act) || !(act.Get("sockets") is List<object> sockets) || layout.acts[i]?.sockets == null) continue;
                for (int j = 0; j < sockets.Count && j < layout.acts[i].sockets.Count; j++)
                {
                    if (!(sockets[j] is Obj s) || layout.acts[i].sockets[j] == null) continue;
                    ActSocketLayout target = layout.acts[i].sockets[j];
                    target.enabled = s.Get("enabled") as bool?;
                    target.powered = s.Get("powered") as bool?;
                    target.discovered = s.Get("discovered") as bool?;
                    target.revealed = s.Get("revealed") as bool?; // Ch7 stage machinery §5
                }
            }
        }

        static void Items(Obj parent, string array, string what, string[] allowed, Action<Obj, string> inner)
        {
            if (!(parent.Get(array) is List<object> items)) return;
            for (int i = 0; i < items.Count; i++)
            {
                if (!(items[i] is Obj o)) continue;
                string id = o.Get("id") as string;
                string where = $"{what} '{(string.IsNullOrEmpty(id) ? "#" + i : id)}'";
                Keys(o, where, allowed);
                inner?.Invoke(o, where);
            }
        }

        static void RoomEach(Obj room, string array, string label, string what, string[] allowed, Action<Obj, string> inner)
        {
            if (!(room.Get(array) is List<object> items)) return;
            for (int i = 0; i < items.Count; i++)
            {
                if (!(items[i] is Obj o)) continue;
                string id = o.Get("id") as string;
                string where = $"{label} {what} '{(string.IsNullOrEmpty(id) ? "#" + i : id)}'";
                Keys(o, where, allowed);
                inner(o, where);
            }
        }

        static void Each(Obj root, string array, string level, string what, string[] allowed, Action<Obj, string> inner)
        {
            if (!(root.Get(array) is List<object> items)) return;
            for (int i = 0; i < items.Count; i++)
            {
                if (!(items[i] is Obj o)) continue;
                string id = o.Get("id") as string;
                string where = $"Level '{level}': {what} '{(string.IsNullOrEmpty(id) ? "#" + i : id)}'";
                if (what == "mirror" && o.Has("yawSteps"))
                    throw new FormatException($"{where}: yawSteps is no longer supported; use yawRange + initialYaw.");
                Keys(o, where, allowed);
                inner(o, where);
            }
        }

        static void Vec(Obj o, string key, string where)
        {
            if (o.Get(key) is Obj v) Keys(v, $"{where} '{key}'", Vector);
        }

        static void Keys(Obj o, string where, string[] allowed)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, object> pair in o.Pairs)
            {
                if (Array.IndexOf(allowed, pair.Key) < 0)
                    throw new FormatException($"{where} has unknown key '{pair.Key}' (allowed: {string.Join(", ", allowed)}).");
                if (!seen.Add(pair.Key))
                    throw new FormatException($"{where} has duplicate key '{pair.Key}'.");
            }
        }

        /// <summary>A JSON object that keeps key order and duplicates.</summary>
        sealed class Obj
        {
            public readonly List<KeyValuePair<string, object>> Pairs = new List<KeyValuePair<string, object>>();

            public object Get(string key)
            {
                foreach (KeyValuePair<string, object> pair in Pairs)
                    if (pair.Key == key) return pair.Value;
                return null;
            }

            public bool Has(string key)
            {
                foreach (KeyValuePair<string, object> pair in Pairs)
                    if (pair.Key == key) return true;
                return false;
            }
        }

        /// <summary>Tiny JSON reader: objects → <see cref="Obj"/>, arrays → List, numbers → double, true/false/null, strings.</summary>
        sealed class Reader
        {
            readonly string m_S;
            int m_I;
            public Reader(string s) => m_S = s;

            public object ReadDocument()
            {
                object value = ReadValue();
                Skip();
                return value;
            }

            object ReadValue()
            {
                Skip();
                if (m_I >= m_S.Length) throw new FormatException("Unexpected end of JSON.");
                char c = m_S[m_I];
                if (c == '{')
                {
                    m_I++;
                    var o = new Obj();
                    Skip();
                    if (Peek('}')) { m_I++; return o; }
                    while (true)
                    {
                        Skip();
                        string key = ReadString();
                        Skip();
                        Expect(':');
                        o.Pairs.Add(new KeyValuePair<string, object>(key, ReadValue()));
                        Skip();
                        if (Peek(',')) { m_I++; continue; }
                        Expect('}');
                        return o;
                    }
                }
                if (c == '[')
                {
                    m_I++;
                    var l = new List<object>();
                    Skip();
                    if (Peek(']')) { m_I++; return l; }
                    while (true)
                    {
                        l.Add(ReadValue());
                        Skip();
                        if (Peek(',')) { m_I++; continue; }
                        Expect(']');
                        return l;
                    }
                }
                if (c == '"') return ReadString();
                if (string.CompareOrdinal(m_S, m_I, "true", 0, 4) == 0) { m_I += 4; return true; }
                if (string.CompareOrdinal(m_S, m_I, "false", 0, 5) == 0) { m_I += 5; return false; }
                if (string.CompareOrdinal(m_S, m_I, "null", 0, 4) == 0) { m_I += 4; return null; }
                int start = m_I;
                while (m_I < m_S.Length && "+-0123456789.eE".IndexOf(m_S[m_I]) >= 0) m_I++;
                if (start == m_I) throw new FormatException($"Unexpected '{c}' at {m_I}.");
                return double.TryParse(m_S.Substring(start, m_I - start), NumberStyles.Float, CultureInfo.InvariantCulture,
                    out double number) ? number : throw new FormatException($"Bad number at {start}.");
            }

            string ReadString()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (m_I < m_S.Length && m_S[m_I] != '"')
                {
                    char c = m_S[m_I++];
                    if (c == '\\')
                    {
                        if (m_I >= m_S.Length) throw new FormatException("Unterminated string.");
                        char e = m_S[m_I++];
                        if (e == 'u')
                        {
                            if (m_I + 4 > m_S.Length) throw new FormatException("Bad \\u escape.");
                            sb.Append((char)Convert.ToInt32(m_S.Substring(m_I, 4), 16));
                            m_I += 4;
                        }
                        else sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e);
                    }
                    else sb.Append(c);
                }
                Expect('"');
                return sb.ToString();
            }

            void Skip()
            {
                while (m_I < m_S.Length && char.IsWhiteSpace(m_S[m_I])) m_I++;
            }

            bool Peek(char c) => m_I < m_S.Length && m_S[m_I] == c;

            void Expect(char c)
            {
                if (!Peek(c)) throw new FormatException($"Expected '{c}' at {m_I}.");
                m_I++;
            }
        }
    }
}
