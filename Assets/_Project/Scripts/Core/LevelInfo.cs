using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Core
{
    /// <summary>The player's spatial verbs that a level can switch off (SYS-02).</summary>
    public enum PlayerVerb
    {
        Scan,
        Rotate,
        Connect,
        Fold,
        Cut,
        /// <summary>Ch5 §5: room scale (SCALE mode). Appended last so existing numeric values never shift.</summary>
        Scale
    }

    /// <summary>
    /// Level JSON abilities. Original verbs default on; chapter 3 verbs opt in. A disabled verb is never hinted.
    /// </summary>
    [Serializable]
    public class LevelAbilities
    {
        public bool scan = true;
        public bool rotate = true;
        public bool connect = true;
        public bool fold;
        public bool cut;
        /// <summary>Ch5 §5: SCALE mode. Default false (opt in, like the chapter 3 verbs).</summary>
        public bool scale;

        public bool Allows(PlayerVerb verb)
        {
            switch (verb)
            {
                case PlayerVerb.Scan: return scan;
                case PlayerVerb.Rotate: return rotate;
                case PlayerVerb.Connect: return connect;
                case PlayerVerb.Fold: return fold;
                case PlayerVerb.Cut: return cut;
                case PlayerVerb.Scale: return scale;
                default: return true;
            }
        }
    }

    /// <summary>When a first-time HUD hint appears (SYS-02).</summary>
    public enum HintTrigger
    {
        /// <summary>At the start, until the player has walked a little.</summary>
        LevelStart,
        /// <summary>A door was discovered by looking at it through a window.</summary>
        DoorSpotted,
        /// <summary>A red (reconfigurable) door was discovered by looking at it.</summary>
        RedDoorSpotted,
        /// <summary>The first door traversal has finished.</summary>
        FirstTraversal,
        /// <summary>The player stands in a rotatable room for the first time.</summary>
        EnterRotatableRoom,
        FoldPanelSpotted,
        CutLineSpotted,
        /// <summary>Ch5 §5: the player stands in a scalable room for the first time (P2 raises it).</summary>
        EnterScalableRoom,
        /// <summary>Ch5 §5: an anamorph standpoint marker came into view (P2 raises it).</summary>
        FigureSpotted,
        /// <summary>Ch5 §5: a mirror (or its crank) came into view (P2 raises it).</summary>
        MirrorSpotted,
        /// <summary>Ch5_Night_Amendment §3: the level turned to night for the first time (needs <c>sun.night</c>; P2 raises it).</summary>
        NightFall
    }

    /// <summary>What a hint teaches.</summary>
    public enum HintVerb
    {
        Move,
        Scan,
        Rotate,
        Connect,
        Fold,
        Cut,
        /// <summary>Ch5 §5: SCALE mode (requires <see cref="LevelAbilities.scale"/>).</summary>
        Scale,
        /// <summary>Ch5 §5: turning a mirror at its crank (tap) and previewing (hold). Not a verb: no ability switch.</summary>
        Mirror,
        /// <summary>Ch5 §5: an anamorph stand marker — stand in the ring, look where the arrow points. Not a verb: no switch.</summary>
        Figure,
        /// <summary>Ch5_Night_Amendment §3: the first-night hint (needs <c>sun.night</c>). Not a verb: no ability switch.</summary>
        Night
    }

    /// <summary>Level JSON <c>hints: [{ "on": "FirstTraversal", "show": "Scan" }]</c>. Each fires once per level.</summary>
    [Serializable]
    public class LevelHint
    {
        public string on;
        public string show;

        public HintTrigger Trigger => Parse<HintTrigger>(on, "on");
        public HintVerb Verb => Parse<HintVerb>(show, "show");

        static T Parse<T>(string value, string field) where T : struct
        {
            if (Enum.TryParse(value, true, out T result)) return result;
            throw new FormatException($"Hint has unknown '{field}' value '{value}' ({string.Join(" | ", Enum.GetNames(typeof(T)))}).");
        }

        /// <summary>
        /// Hints for levels that list none: the Prototype_01 behaviour (move hint at the start, scan hint once a door
        /// has been spotted through a window).
        /// </summary>
        public static List<LevelHint> Defaults() => new List<LevelHint>
        {
            new LevelHint { on = nameof(HintTrigger.LevelStart), show = nameof(HintVerb.Move) },
            new LevelHint { on = nameof(HintTrigger.DoorSpotted), show = nameof(HintVerb.Scan) },
        };
    }

    /// <summary>
    /// Per-level runtime settings written by the generator into every level scene: id, verb abilities and hints.
    /// Readers find it with <see cref="Find"/>; a scene without one (hand-made test scenes) allows everything.
    /// </summary>
    public class LevelInfo : MonoBehaviour
    {
        [SerializeField] string levelId;
        [SerializeField] LevelAbilities abilities = new LevelAbilities();
        [SerializeField] List<LevelHint> hints = new List<LevelHint>();

        public string LevelId { get => levelId; set => levelId = value; }
        public LevelAbilities Abilities { get => abilities; set => abilities = value ?? new LevelAbilities(); }
        /// <summary>Hints as authored; <see cref="LevelHint.Defaults"/> when the level lists none.</summary>
        public List<LevelHint> Hints
        {
            get => hints != null && hints.Count > 0 ? hints : LevelHint.Defaults();
            set => hints = value ?? new List<LevelHint>();
        }

        public bool InSequence => LevelSequence.Contains(levelId);

        public bool Allows(PlayerVerb verb) => abilities == null || abilities.Allows(verb);

        public static LevelInfo Find() => FindAnyObjectByType<LevelInfo>();

        /// <summary>True when the current scene allows <paramref name="verb"/> (no LevelInfo = allowed).</summary>
        public static bool IsAllowed(LevelInfo info, PlayerVerb verb) => info == null || info.Allows(verb);
    }
}
