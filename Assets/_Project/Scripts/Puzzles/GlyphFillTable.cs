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
    /// regenerated from scratch). Scene data only: nothing gameplay reads.
    /// </summary>
    public sealed class GlyphFillTable : MonoBehaviour
    {
        public const string ObjectName = "GlyphFills";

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
            /// <summary>No compiled wall could be measured: <see cref="MonumentGlyphs.FallbackDay"/> / Night.</summary>
            public bool fallback;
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
