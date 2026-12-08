namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 carry §4 (lead amendment 2026-12-07): "one thing in hand" shared by the chapter 6 lantern
    /// (<see cref="ShojiSystem"/>) and chapter 7 items (<see cref="CarrySystem"/>). Each system keeps its own state and
    /// look; this only records which one holds something, so neither picks up while the other is holding. Static: every
    /// holder clears itself when it lets go or is destroyed.
    /// </summary>
    public static class PlayerHands
    {
        /// <summary>The system holding something now (null = hands free).</summary>
        public static object Holder { get; private set; }

        public static bool Free => Holder == null;

        /// <summary>Hands are free, or <paramref name="who"/> already holds (it may swap what it holds).</summary>
        public static bool FreeFor(object who) => Holder == null || ReferenceEquals(Holder, who);

        /// <summary><paramref name="who"/> now holds (<paramref name="holding"/> true) or let go (false; only clears its own hold).</summary>
        public static void Set(object who, bool holding)
        {
            if (holding) Holder = who;
            else if (ReferenceEquals(Holder, who)) Holder = null;
        }
    }
}
