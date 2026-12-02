using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Audio
{
    /// <summary>The chamber instruments a level's score may use (<c>musicInstruments</c> in LevelAudioMoods.json).</summary>
    public enum ChamberInstrument
    {
        Piano,
        Harp,
        Cello,
        Organ,
        Bell,
        Glock,
        Marimba,
        Flute,
        Clarinet,
        Pizz
    }

    /// <summary>Scale / harmony family of a level's score (<c>musicMode</c>).</summary>
    public enum ChamberMode
    {
        Major,
        Lydian,
        Mixolydian,
        Dorian,
        Aeolian,
        /// <summary>Major harmony, melody kept to the major pentatonic (the brightest, most "nursery" colour).</summary>
        Pentatonic
    }

    /// <summary>
    /// A level's chamber-score parameters (2026-12-02): key, mode, tempo, instruments (first = lead), density, level.
    /// <see cref="Enabled"/> = the level listed a <c>musicKey</c>; otherwise the level keeps the drone-only ambience.
    /// </summary>
    public readonly struct ChamberMusicSpec : IEquatable<ChamberMusicSpec>
    {
        public readonly bool Enabled;
        public readonly int TonicPitchClass;      // 0 = C … 11 = B
        public readonly ChamberMode Mode;
        public readonly float Bpm;                // 40..120
        public readonly ChamberInstrument[] Instruments; // 1..4, unique; [0] = lead voice
        public readonly float Density;            // 0..1: notes per phrase / rests
        public readonly float Gain;               // 0..1: level against the bus

        public ChamberMusicSpec(int tonicPitchClass, ChamberMode mode, float bpm, ChamberInstrument[] instruments,
            float density, float gain)
        {
            Enabled = true;
            TonicPitchClass = tonicPitchClass;
            Mode = mode;
            Bpm = bpm;
            Instruments = instruments;
            Density = density;
            Gain = gain;
        }

        public float BeatSeconds => 60f / Bpm;
        public static ChamberMusicSpec None => default;

        /// <summary>Value equality, instruments compared element by element (a re-parsed table equals the cached one).</summary>
        public bool Equals(ChamberMusicSpec other)
        {
            if (Enabled != other.Enabled || TonicPitchClass != other.TonicPitchClass || Mode != other.Mode
                || !Bpm.Equals(other.Bpm) || !Density.Equals(other.Density) || !Gain.Equals(other.Gain)) return false;
            int n = Instruments?.Length ?? 0;
            if (n != (other.Instruments?.Length ?? 0)) return false;
            for (int i = 0; i < n; i++) if (Instruments[i] != other.Instruments[i]) return false;
            return true;
        }

        public override bool Equals(object obj) => obj is ChamberMusicSpec other && Equals(other);

        public override int GetHashCode()
        {
            int h = HashCode.Combine(Enabled, TonicPitchClass, Mode, Bpm, Density, Gain);
            if (Instruments != null) foreach (ChamberInstrument i in Instruments) h = HashCode.Combine(h, i);
            return h;
        }
    }

    /// <summary>One chord of a generated progression: a bass note and a melody pool (ascending, Hz).</summary>
    public readonly struct ChamberChord
    {
        public readonly float BassHz;
        public readonly float[] MelodyPoolHz;
        public readonly float[] SuspendedPoolHz;  // root, 2nd, 4th, 5th (+ octave): the colour inside a turning room

        public ChamberChord(float bassHz, float[] melodyPoolHz, float[] suspendedPoolHz)
        {
            BassHz = bassHz;
            MelodyPoolHz = melodyPoolHz;
            SuspendedPoolHz = suspendedPoolHz;
        }
    }

    /// <summary>
    /// Pure music theory for the data-driven chamber scores (EditMode-tested): key / mode / instrument parsing,
    /// diatonic four-chord progressions per mode, and nearest-sample resolution with octave folding.
    /// </summary>
    public static class ChamberScore
    {
        public const float MinBpm = 40f, MaxBpm = 120f;
        public const int MaxInstruments = 4;
        /// <summary>Melody pools stay inside C4..G5; bass inside A1..G#2.</summary>
        public const int MelodyLowMidi = 60, MelodyHighMidi = 79, BassLowMidi = 33, BassHighMidi = 44;

        static readonly string[] s_KeyNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
        static readonly Dictionary<string, int> s_Flats = new Dictionary<string, int>
            { { "Db", 1 }, { "Eb", 3 }, { "Gb", 6 }, { "Ab", 8 }, { "Bb", 10 } };

        static readonly int[] s_Major = { 0, 2, 4, 5, 7, 9, 11 };
        static readonly int[] s_Lydian = { 0, 2, 4, 6, 7, 9, 11 };
        static readonly int[] s_Mixolydian = { 0, 2, 4, 5, 7, 9, 10 };
        static readonly int[] s_Dorian = { 0, 2, 3, 5, 7, 9, 10 };
        static readonly int[] s_Aeolian = { 0, 2, 3, 5, 7, 8, 10 };
        static readonly int[] s_PentatonicPcs = { 0, 2, 4, 7, 9 };

        public static bool TryParseKey(string name, out int pitchClass)
        {
            pitchClass = Array.IndexOf(s_KeyNames, name);
            if (pitchClass >= 0) return true;
            return name != null && s_Flats.TryGetValue(name, out pitchClass);
        }

        public static bool TryParseMode(string name, out ChamberMode mode)
        {
            mode = ChamberMode.Major;
            if (string.IsNullOrEmpty(name)) return false;
            foreach (ChamberMode m in Enum.GetValues(typeof(ChamberMode)))
                if (string.Equals(m.ToString(), name, StringComparison.OrdinalIgnoreCase)) { mode = m; return true; }
            return false;
        }

        /// <summary>"piano+harp+cello" → instruments in order; throws <see cref="FormatException"/> with the reason.</summary>
        public static ChamberInstrument[] ParseInstruments(string list)
        {
            if (string.IsNullOrWhiteSpace(list)) throw new FormatException("empty instrument list");
            string[] parts = list.Split('+');
            if (parts.Length > MaxInstruments) throw new FormatException($"at most {MaxInstruments} instruments, got {parts.Length}");
            var result = new ChamberInstrument[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                string token = parts[i].Trim();
                bool found = false;
                foreach (ChamberInstrument inst in Enum.GetValues(typeof(ChamberInstrument)))
                    if (string.Equals(inst.ToString(), token, StringComparison.OrdinalIgnoreCase)) { result[i] = inst; found = true; break; }
                if (!found) throw new FormatException($"unknown instrument \"{token}\" (allowed: {string.Join(", ", Enum.GetNames(typeof(ChamberInstrument))).ToLowerInvariant()})");
                for (int j = 0; j < i; j++)
                    if (result[j] == result[i]) throw new FormatException($"instrument \"{token}\" listed twice");
            }
            bool melodic = false;
            foreach (ChamberInstrument inst in result) melodic |= !IsBass(inst);
            if (!melodic) throw new FormatException("needs at least one melodic instrument (cello / organ only play the bass)");
            return result;
        }

        /// <summary>Cello and organ hold the bass and the chord changes; every other instrument carries melody.</summary>
        public static bool IsBass(ChamberInstrument inst) => inst == ChamberInstrument.Cello || inst == ChamberInstrument.Organ;

        /// <summary>Struck / plucked (short attack) versus bowed / blown (slow attack).</summary>
        public static bool IsPlucked(ChamberInstrument inst) =>
            inst != ChamberInstrument.Cello && inst != ChamberInstrument.Organ
            && inst != ChamberInstrument.Flute && inst != ChamberInstrument.Clarinet;

        public static int[] Scale(ChamberMode mode) => mode switch
        {
            ChamberMode.Lydian => s_Lydian,
            ChamberMode.Mixolydian => s_Mixolydian,
            ChamberMode.Dorian => s_Dorian,
            ChamberMode.Aeolian => s_Aeolian,
            _ => s_Major,
        };

        /// <summary>The scale degrees (0-based) of the mode's four-chord loop.</summary>
        public static int[] Degrees(ChamberMode mode) => mode switch
        {
            ChamberMode.Lydian => new[] { 0, 1, 5, 4 },      // I – II – vi – V (the raised fourth lives in II)
            ChamberMode.Mixolydian => new[] { 0, 6, 3, 4 },  // I – bVII – IV – v
            ChamberMode.Dorian => new[] { 0, 3, 6, 4 },      // i – IV – bVII – v
            ChamberMode.Aeolian => new[] { 0, 5, 2, 6 },     // i – VI – III – VII
            ChamberMode.Pentatonic => new[] { 0, 3, 5, 4 },  // I – IV – vi – V
            _ => new[] { 0, 5, 3, 4 },                       // I – vi – IV – V
        };

        public static float MidiToHz(float midi) => 440f * Mathf.Pow(2f, (midi - 69f) / 12f);

        /// <summary>Four chords of <paramref name="mode"/> in <paramref name="tonicPc"/>; pools ascending, 4–5 notes each.</summary>
        public static ChamberChord[] Progression(int tonicPc, ChamberMode mode)
        {
            int[] scale = Scale(mode);
            int[] degrees = Degrees(mode);
            var chords = new ChamberChord[degrees.Length];
            for (int c = 0; c < degrees.Length; c++)
            {
                int d = degrees[c];
                int rootPc = Pc(tonicPc + scale[d % 7]);
                // Stacked diatonic thirds: root, 3rd, 5th, 7th, 9th.
                var pcs = new List<int>(5);
                foreach (int step in new[] { 0, 2, 4, 6, 1 })
                    pcs.Add(Pc(tonicPc + scale[(d + step) % 7]));
                if (mode == ChamberMode.Pentatonic) pcs = PentatonicFilter(pcs, tonicPc);
                var sus = new List<int> { rootPc, Pc(tonicPc + scale[(d + 1) % 7]), Pc(tonicPc + scale[(d + 3) % 7]), Pc(tonicPc + scale[(d + 4) % 7]) };
                chords[c] = new ChamberChord(MidiToHz(PlaceMidi(rootPc, BassLowMidi, BassHighMidi)), Pool(pcs), Pool(sus));
            }
            return chords;
        }

        static List<int> PentatonicFilter(List<int> chordPcs, int tonicPc)
        {
            var penta = new List<int>(5);
            foreach (int p in s_PentatonicPcs) penta.Add(Pc(tonicPc + p));
            var kept = chordPcs.FindAll(penta.Contains);
            // Keep at least four notes: add the pentatonic notes closest (in pitch class) to the chord root.
            int root = chordPcs[0];
            penta.Sort((a, b) => PcDistance(a, root).CompareTo(PcDistance(b, root)));
            foreach (int p in penta)
            {
                if (kept.Count >= 4) break;
                if (!kept.Contains(p)) kept.Add(p);
            }
            return kept;
        }

        static float[] Pool(List<int> pcs)
        {
            var midis = new List<int>(pcs.Count + 1);
            foreach (int pc in pcs)
            {
                int m = PlaceMidi(pc, MelodyLowMidi, MelodyHighMidi - 7);
                if (!midis.Contains(m)) midis.Add(m);
            }
            midis.Sort();
            // Close the pool with the root an octave up when it fits (a resolving top note).
            int top = midis[0] + 12;
            if (top <= MelodyHighMidi && !midis.Contains(top) && midis.Count < 6) midis.Add(top);
            var hz = new float[midis.Count];
            for (int i = 0; i < hz.Length; i++) hz[i] = MidiToHz(midis[i]);
            return hz;
        }

        /// <summary>The lowest midi note of pitch class <paramref name="pc"/> at or above <paramref name="low"/> (≤ high).</summary>
        static int PlaceMidi(int pc, int low, int high)
        {
            int m = low + Pc(pc - low);
            return m > high ? m - 12 : m;
        }

        static int Pc(int x) => ((x % 12) + 12) % 12;
        static int PcDistance(int a, int b) { int d = Pc(a - b); return Mathf.Min(d, 12 - d); }

        // --- instruments: which sample plays which pitch -------------------------------------------------------

        public readonly struct Sample
        {
            public readonly SoundId Id;
            public readonly float RefHz;
            public Sample(SoundId id, float refHz) { Id = id; RefHz = refHz; }
        }

        // Reference pitches: chapter 5's measured VSCO values; the ch1–3 additions measured 2026-12-02 (Goertzel, 2-cent
        // steps) on the processed files.
        static readonly Dictionary<ChamberInstrument, Sample[]> s_Samples = new Dictionary<ChamberInstrument, Sample[]>
        {
            { ChamberInstrument.Piano, new[] { new Sample(SoundId.MonumentPianoA3, 220.00f), new Sample(SoundId.MonumentPianoA4, 440.00f) } },
            { ChamberInstrument.Harp, new[] { new Sample(SoundId.MonumentHarpD4, 291.50f), new Sample(SoundId.MonumentHarpA4, 437.50f) } },
            { ChamberInstrument.Cello, new[] { new Sample(SoundId.MonumentCelloD2, 73.42f), new Sample(SoundId.MonumentCelloA2, 110.00f) } },
            { ChamberInstrument.Organ, new[] { new Sample(SoundId.MonumentOrganC3, 130.81f), new Sample(SoundId.MonumentOrganFs3, 185.00f) } },
            { ChamberInstrument.Bell, new[] { new Sample(SoundId.MonumentTubularBell, 392.00f) } },
            { ChamberInstrument.Glock, new[] { new Sample(SoundId.ChamberGlockG5, 787.62f), new Sample(SoundId.ChamberGlockC6, 1053.78f) } },
            { ChamberInstrument.Marimba, new[] { new Sample(SoundId.ChamberMarimbaF4, 349.23f), new Sample(SoundId.ChamberMarimbaC5, 524.46f) } },
            { ChamberInstrument.Flute, new[] { new Sample(SoundId.ChamberFluteA4, 440.00f), new Sample(SoundId.ChamberFluteE5, 659.26f) } },
            { ChamberInstrument.Clarinet, new[] { new Sample(SoundId.ChamberClarinetD4, 294.34f), new Sample(SoundId.ChamberClarinetAs4, 466.70f) } },
            { ChamberInstrument.Pizz, new[] { new Sample(SoundId.ChamberPizzD4, 290.96f), new Sample(SoundId.ChamberPizzC5, 526.89f) } },
        };

        public static IReadOnlyList<Sample> SamplesOf(ChamberInstrument inst) => s_Samples[inst];

        /// <summary>
        /// The sample (and pitch ratio) for <paramref name="hz"/> on <paramref name="inst"/>: the target is folded by
        /// octaves into the instrument's reach (0.6–1.7 × a sample), then the nearest sample (log distance) wins.
        /// </summary>
        public static Sample Resolve(ChamberInstrument inst, float hz, out float ratio)
        {
            Sample[] set = s_Samples[inst];
            float low = set[0].RefHz * 0.6f, high = set[set.Length - 1].RefHz * 1.7f;
            while (hz > high) hz *= 0.5f;
            while (hz < low) hz *= 2f;
            Sample best = set[0];
            float bestDist = float.MaxValue;
            foreach (Sample s in set)
            {
                float dist = Mathf.Abs(Mathf.Log(hz / s.RefHz));
                if (dist < bestDist) { bestDist = dist; best = s; }
            }
            ratio = hz / best.RefHz;
            return best;
        }

        /// <summary>Every instrument's samples are in the bank (otherwise the score plays only its synth bed).</summary>
        public static bool HasSamples(ChamberInstrument[] instruments)
        {
            if (instruments == null || instruments.Length == 0) return false;
            foreach (ChamberInstrument inst in instruments)
                foreach (Sample s in s_Samples[inst])
                    if (!SoundBank.HasClips(s.Id)) return false;
            return true;
        }
    }
}
