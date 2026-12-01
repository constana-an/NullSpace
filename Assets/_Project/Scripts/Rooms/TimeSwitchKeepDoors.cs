using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// c5-p0 P0-1 (user 2026-11-30): the time switch's keep doors for levels whose JSON does not write
    /// <c>timeSwitch.keepDoors</c> yet. Chapter 5's level JSON feeds every compiled Boullée room's input hash, so editing
    /// it makes them all STALE; the rule lives in <c>Resources/TimeSwitchKeepDoors.json</c> until the JSON is next
    /// rebuilt (then move the row into <c>gen_c5_monument.py</c>'s TIME_SWITCH and delete it here). The solver reads the
    /// same file (<c>check_ch5.keep_doors</c>). A level that writes <c>keepDoors</c> itself is never overridden.
    /// </summary>
    public static class TimeSwitchKeepDoors
    {
        [Serializable] class Row { public string levelId; public List<string> keepDoors; }
        [Serializable] class Table { public Row[] levels; }

        static Row[] s_Rows;

        static Row[] Rows
        {
            get
            {
                if (s_Rows != null) return s_Rows;
                var asset = Resources.Load<TextAsset>("TimeSwitchKeepDoors");
                s_Rows = asset != null ? JsonUtility.FromJson<Table>(asset.text)?.levels ?? Array.Empty<Row>() : Array.Empty<Row>();
                return s_Rows;
            }
        }

        /// <summary>The keep doors listed for <paramref name="levelId"/> (null = none).</summary>
        public static IReadOnlyList<string> For(string levelId)
        {
            foreach (Row r in Rows)
                if (r != null && r.levelId == levelId) return r.keepDoors;
            return null;
        }

        /// <summary>Fills <c>timeSwitch.keepDoors</c> from the table when the level has a time switch and writes none.</summary>
        public static void Apply(LevelLayout layout)
        {
            TimeSwitchLayout ts = layout?.timeSwitch;
            if (ts == null || !ts.IsPresent || (ts.keepDoors != null && ts.keepDoors.Count > 0)) return;
            IReadOnlyList<string> doors = For(layout.levelId);
            if (doors != null) ts.keepDoors = new List<string>(doors);
        }
    }
}
