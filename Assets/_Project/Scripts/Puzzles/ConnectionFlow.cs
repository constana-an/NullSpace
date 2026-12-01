using System;
using System.Collections.Generic;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §8.2 "something that flows along links" (no UnityEngine types): a source door's stuff comes out of its open
    /// partner — one hop, never onward through a second door. Steam (P1 §1, <see cref="SteamMeltRules"/>) admits every
    /// open link; snow (<see cref="SnowRules"/>) only links where it can fall (<see cref="SnowFalls"/>).
    /// </summary>
    public static class ConnectionFlow
    {
        /// <summary>
        /// The exits (partner sockets) the stuff comes out of right now: for every source, its open partner
        /// (<paramref name="openPartnerOf"/>: null = closed / unlinked), kept when <paramref name="admits"/>(source, partner)
        /// is true (null = every open link).
        /// </summary>
        public static HashSet<string> Exits(IEnumerable<string> sources, Func<string, string> openPartnerOf,
            Func<string, string, bool> admits = null)
        {
            var exits = new HashSet<string>(StringComparer.Ordinal);
            if (sources == null || openPartnerOf == null) return exits;
            foreach (string source in sources)
            {
                if (string.IsNullOrEmpty(source)) continue;
                string partner = openPartnerOf(source);
                if (partner != null && (admits == null || admits(source, partner))) exits.Add(partner);
            }
            return exits;
        }

        /// <summary>
        /// §8.2 snow only falls: it leaves through a wall door or a floor hatch and comes out of a wall door
        /// (wall → wall) or a ceiling hatch (floor hatch → ceiling hatch), judged in each room's live gravity.
        /// </summary>
        public static bool SnowFalls(Spatial.DoorCategory source, Spatial.DoorCategory exit) =>
            (source == Spatial.DoorCategory.Wall && exit == Spatial.DoorCategory.Wall)
            || (source == Spatial.DoorCategory.Floor && exit == Spatial.DoorCategory.Ceiling);
    }
}
