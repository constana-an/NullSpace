namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch6 P2 §7.8 how a socket became "discovered" (scanner note, playtest log). New discovery paths add a value here
    /// and call <see cref="RoomGraphManager.DiscoverFrom"/> instead of <c>RoomGraph.Discover</c>.
    /// </summary>
    public enum DiscoverySource
    {
        /// <summary>Standing in its room, or authored <c>discovered: true</c> (the default for anything not recorded).</summary>
        Visit,
        /// <summary>Seen through a window (<see cref="SocketGazeDiscovery"/>).</summary>
        Window,
        /// <summary>Its outline on a lit shoji was looked at (Ch6 P2 §7).</summary>
        Shoji,
        /// <summary>Its reflection in calm water was looked at (Ch6 P2 §9).</summary>
        Reflection,
    }
}
