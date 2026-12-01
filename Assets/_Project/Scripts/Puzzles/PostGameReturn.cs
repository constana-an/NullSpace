namespace NullSpace.Puzzles
{
    /// <summary>
    /// Post-game "return to the hall" (user 2026-11-29). Chapter 5's day ending no longer throws the run away: the
    /// chapter-complete screen offers to go back to the domed hall's south platform with every mechanism and solved
    /// puzzle kept, so a player can still look for the second (night) ending after the first completion. The world at
    /// the day goal is also kept as this level's checkpoint (on the return point), so Main Menu / quit followed by
    /// Continue lands in the hall too; "replay from the start" (and Reset) clear it. Levels without an entry here keep
    /// the old behaviour (the checkpoint is cleared on completion). The night ending offers the same (user 2026-11-29):
    /// the player comes back still at night with the stars and latches kept; its record (night menu) is unchanged.
    /// Like <see cref="StagedOutroShot"/> this is per level in code, not in the level JSON (no layout change, no stale
    /// compiled rooms).
    /// </summary>
    public static class PostGameReturn
    {
        /// <summary>The checkpoint id the player returns to after either ending of <paramref name="levelId"/>; null = none.</summary>
        public static string CheckpointFor(string levelId)
        {
            switch (levelId)
            {
                case "Level_C5_Monument": return "cp_h";
                case "Level_C4_School": return "cp_l";
                default: return null;
            }
        }
    }
}
