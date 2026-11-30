using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// The light the stone around each chapter 5 flow mark receives (<see cref="MonumentGlyphs"/>), measured at scene
    /// generation (<c>Editor/GlyphFillBake</c>) by rendering that patch of the compiled wall with its own shader, in the
    /// room's day look and (for a hall with a night shell) its night look. The compiled walls are baked, so URP's lights do
    /// not light them; the groove's stone uses these values to match the wall around it. Each entry keeps the compiled
    /// room's manifest hash it was measured from, so a recompiled room is re-measured at the next generation (the scene is
    /// regenerated from scratch). The measured values are checked in (<c>Data/Styles/GlyphFills.json</c>), so a generation
    /// without a graphics device reads them instead. Scene data only: nothing gameplay reads.
    /// </summary>
    public sealed class GlyphFillTable : MonoBehaviour
    {
        public const string ObjectName = "GlyphFills";

        /// <summary>Where an entry's values come from (0 = fallback, so an unset entry never passes as measured).</summary>
        public enum Source
        {
            /// <summary>No compiled wall could be measured: <see cref="MonumentGlyphs.FallbackDay"/> / Night.</summary>
            Fallback = 0,
            /// <summary>Measured in this generation: the data file has no current value (or is being re-measured). Not for builds.</summary>
            Measured = 1,
            /// <summary>Read from the data file: its key is the current one.</summary>
            Stored = 2,
        }

        [Serializable]
        public struct Entry
        {
            public string glyph;
            public string roomId;
            /// <summary>Manifest hash of the compiled room(s) measured ("day|night"); empty for a fallback.</summary>
            public string hash;
            /// <summary>Light on the wall per unit albedo (linear HDR, before exposure).</summary>
            public Color day;
            public Color night;
            public Source source;
            /// <summary>Hash of everything the measure depends on (<c>GlyphFillBake</c>); empty for a fallback.</summary>
            public string key;
            public bool fallback => source == Source.Fallback;
        }

        [SerializeField] List<Entry> entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => entries;

        public void Set(IEnumerable<Entry> list)
        {
            entries = new List<Entry>(list);
        }

        public bool TryGet(string glyph, out Entry entry)
        {
            foreach (Entry e in entries)
                if (e.glyph == glyph) { entry = e; return true; }
            entry = default;
            return false;
        }

        public static GlyphFillTable Find() => FindAnyObjectByType<GlyphFillTable>();
    }
}
