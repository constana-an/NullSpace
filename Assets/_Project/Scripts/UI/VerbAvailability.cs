using System.Collections.Generic;
using NullSpace.Core;

namespace NullSpace.UI
{
    /// <summary>How one verb chip in the HUD verb row looks.</summary>
    public enum VerbChipState
    {
        /// <summary>The level turns the verb off, or has nothing it could ever act on: no chip.</summary>
        Hidden,
        /// <summary>The level uses the verb, but not in the room the player stands in.</summary>
        Dim,
        /// <summary>The verb works here.</summary>
        Lit
    }

    /// <summary>What the room the player stands in (and the level as a whole) offers each room verb.</summary>
    public struct VerbFacts
    {
        public bool LevelHasRotatable, LevelHasRedDoor, LevelHasScalable, LevelHasFold;
        public bool RoomRotatable, RoomHasRedDoor, RoomScalable, RoomHasFold;
    }

    /// <summary>
    /// Playtest 2026-12-02 (ch5, 97 min): 10 ROTATE attempts in rooms that do not turn and 4 CONNECTs aimed at fixed
    /// doors. The HUD verb row says up front which room verbs work where the player stands. Pure: no scene access.
    /// </summary>
    public static class VerbAvailability
    {
        /// <summary>The row's verbs, left to right.</summary>
        public static readonly PlayerVerb[] RowVerbs = { PlayerVerb.Rotate, PlayerVerb.Connect, PlayerVerb.Scale, PlayerVerb.Fold };

        public static VerbChipState StateOf(PlayerVerb verb, LevelAbilities abilities, VerbFacts facts)
        {
            if (abilities != null && !abilities.Allows(verb)) return VerbChipState.Hidden;
            bool level, room;
            switch (verb)
            {
                case PlayerVerb.Rotate: level = facts.LevelHasRotatable; room = facts.RoomRotatable; break;
                case PlayerVerb.Connect: level = facts.LevelHasRedDoor; room = facts.RoomHasRedDoor; break;
                case PlayerVerb.Scale: level = facts.LevelHasScalable; room = facts.RoomScalable; break;
                case PlayerVerb.Fold: level = facts.LevelHasFold; room = facts.RoomHasFold; break;
                default: return VerbChipState.Hidden;
            }
            if (!level) return VerbChipState.Hidden;
            return room ? VerbChipState.Lit : VerbChipState.Dim;
        }

        /// <summary>The chips to show, in row order (hidden ones left out).</summary>
        public static List<(PlayerVerb verb, VerbChipState state)> Row(LevelAbilities abilities, VerbFacts facts)
        {
            var row = new List<(PlayerVerb, VerbChipState)>();
            foreach (PlayerVerb v in RowVerbs)
            {
                VerbChipState s = StateOf(v, abilities, facts);
                if (s != VerbChipState.Hidden) row.Add((v, s));
            }
            return row;
        }
    }
}
