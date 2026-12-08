using System;
using System.Collections.Generic;
using NullSpace.Rooms;

namespace NullSpace.Puzzles
{
    /// <summary>Ch7 stage machinery §1.1 what one cue slot means right now.</summary>
    public enum CuePageState
    {
        /// <summary>No page in the slot.</summary>
        Empty,
        /// <summary>A page no cue knows (a decoy): no effect.</summary>
        Blank,
        /// <summary>At least one of its targets ends as it says.</summary>
        Active,
        /// <summary>Every target it sets is set again by a later slot.</summary>
        Overridden,
        /// <summary>A precondition is not met: GO is refused while it sits here.</summary>
        Blocked
    }

    /// <summary>The stage the prompt book declares: platform stops, socket enabled flags, Stage-door partners.</summary>
    public sealed class CueStage
    {
        public readonly Dictionary<string, int> Platforms = new Dictionary<string, int>(StringComparer.Ordinal);
        public readonly Dictionary<string, bool> Enabled = new Dictionary<string, bool>(StringComparer.Ordinal);
        /// <summary>Doors a cue may reveal / conceal → concealed now.</summary>
        public readonly Dictionary<string, bool> Concealed = new Dictionary<string, bool>(StringComparer.Ordinal);
        /// <summary>Stage socket → partner (null = sealed). Every Stage socket of the level has an entry.</summary>
        public readonly Dictionary<string, string> Links = new Dictionary<string, string>(StringComparer.Ordinal);

        public CueStage Clone()
        {
            var c = new CueStage();
            foreach (var p in Platforms) c.Platforms[p.Key] = p.Value;
            foreach (var p in Enabled) c.Enabled[p.Key] = p.Value;
            foreach (var p in Concealed) c.Concealed[p.Key] = p.Value;
            foreach (var p in Links) c.Links[p.Key] = p.Value;
            return c;
        }
    }

    /// <summary>The result of reading the prompt book: the declared stage and each slot's state.</summary>
    public sealed class CueResolution
    {
        public CueStage Stage;
        public readonly List<CuePageState> Slots = new List<CuePageState>();
        /// <summary>First blocked page's code (null = none): GO is refused.</summary>
        public string BlockedCode;
        /// <summary>The first precondition of that page that does not hold (for the refusal toast).</summary>
        public CueRequireLayout BlockedRequire;
        public bool Blocked => BlockedCode != null;
    }

    /// <summary>
    /// Ch7 stage machinery §1.1 pure rules: the stage = the defaults with every page's effects applied in slot order
    /// (a later slot overrides an earlier one on the same target; links use replace semantics). EditMode tests.
    /// </summary>
    public static class CueRules
    {
        /// <param name="codes">Page code per slot, slot order (null = empty slot).</param>
        /// <param name="cueOf">The cue for a code (null = blank page).</param>
        /// <param name="defaults">The level's default stage (not changed).</param>
        /// <param name="met">
        /// Whether a precondition holds. Gets the stage declared so far in this GO (the defaults plus the earlier slots'
        /// pages), so <c>revealed</c> can count a door an earlier page reveals (batch 1, slice playtest 2026-12-08);
        /// conditions on live state (<c>powered</c>, <c>active</c>) ignore it.
        /// </param>
        public static CueResolution Resolve(IReadOnlyList<string> codes, Func<string, CueLayout> cueOf, CueStage defaults,
            Func<CueRequireLayout, CueStage, bool> met)
        {
            var result = new CueResolution { Stage = defaults.Clone() };
            var owner = new Dictionary<string, int>(StringComparer.Ordinal);
            var owns = new List<List<string>>();
            for (int i = 0; i < codes.Count; i++)
            {
                owns.Add(new List<string>());
                string code = codes[i];
                if (code == null) { result.Slots.Add(CuePageState.Empty); continue; }
                CueLayout cue = cueOf(code);
                if (cue == null) { result.Slots.Add(CuePageState.Blank); continue; }
                CueRequireLayout failed = null;
                foreach (CueRequireLayout r in cue.requires ?? new List<CueRequireLayout>())
                    if (r != null && !met(r, result.Stage)) { failed = r; break; }
                if (failed != null)
                {
                    result.Slots.Add(CuePageState.Blocked);
                    if (result.BlockedCode == null)
                    {
                        result.BlockedCode = code;
                        result.BlockedRequire = failed;
                    }
                    continue;
                }
                result.Slots.Add(CuePageState.Active); // may turn Overridden below
                foreach (CueEffectLayout e in cue.effects ?? new List<CueEffectLayout>())
                    Apply(result.Stage, e, key => { owner[key] = i; owns[i].Add(key); });
            }
            for (int i = 0; i < result.Slots.Count; i++)
            {
                if (result.Slots[i] != CuePageState.Active || owns[i].Count == 0) continue;
                bool any = false;
                foreach (string key in owns[i]) if (owner[key] == i) { any = true; break; }
                if (!any) result.Slots[i] = CuePageState.Overridden;
            }
            return result;
        }

        /// <summary>
        /// A <c>revealed</c> precondition against the stage declared so far: a door some cue reveals / conceals has an entry
        /// there (default or set by an earlier page); otherwise <paramref name="concealedNow"/> decides.
        /// </summary>
        public static bool Revealed(string socketId, CueStage soFar, Func<string, bool> concealedNow) =>
            soFar != null && soFar.Concealed.TryGetValue(socketId ?? "", out bool concealed) ? !concealed : !concealedNow(socketId);

        static void Apply(CueStage stage, CueEffectLayout e, Action<string> touched)
        {
            if (e == null) return;
            if (!string.IsNullOrEmpty(e.platform)) { stage.Platforms[e.platform] = e.stop; touched("p:" + e.platform); }
            else if (!string.IsNullOrEmpty(e.enable)) { stage.Enabled[e.enable] = true; touched("e:" + e.enable); }
            else if (!string.IsNullOrEmpty(e.disable)) { stage.Enabled[e.disable] = false; touched("e:" + e.disable); }
            else if (e.connect != null && e.connect.Count == 2) Link(stage, e.connect[0], e.connect[1], touched);
            else if (!string.IsNullOrEmpty(e.seal)) Link(stage, e.seal, null, touched);
            else if (!string.IsNullOrEmpty(e.reveal)) { stage.Concealed[e.reveal] = false; touched("c:" + e.reveal); }
            else if (!string.IsNullOrEmpty(e.conceal)) { stage.Concealed[e.conceal] = true; touched("c:" + e.conceal); }
        }

        /// <summary>Replace semantics: both ends lose their old partners (who become sealed), then a↔b.</summary>
        static void Link(CueStage stage, string a, string b, Action<string> touched)
        {
            foreach (string id in b != null ? new[] { a, b } : new[] { a })
            {
                if (stage.Links.TryGetValue(id, out string old) && old != null)
                {
                    stage.Links[old] = null;
                    touched("l:" + old);
                }
                stage.Links[id] = null;
                touched("l:" + id);
            }
            if (b == null) return;
            stage.Links[a] = b;
            stage.Links[b] = a;
        }
    }
}
