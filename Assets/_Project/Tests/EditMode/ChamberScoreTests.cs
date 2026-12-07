using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Audio;
using NullSpace.Core;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    /// <summary>2026-12-02 ch1–3 chamber scores: mood data integrity, the music theory, and the director's pure rules.</summary>
    public class ChamberScoreTests
    {
        static Dictionary<string, LevelAudioMood> Shipped() => LevelAudioMoods.Parse(
            File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/LevelAudioMoods.json")));

        static IEnumerable<string> ChapterLevels(params string[] chapterIds) =>
            chapterIds.SelectMany(id => Chapters.ById(id).Levels);

        [Test]
        public void EveryChapter1To3Level_HasAScoredMood()
        {
            Dictionary<string, LevelAudioMood> table = Shipped();
            string[] levels = ChapterLevels("ch1", "ch3").ToArray();
            Assert.AreEqual(16 + 12, levels.Length, "chapter table changed: add / remove the mood rows too");
            foreach (string level in levels)
            {
                Assert.IsTrue(table.ContainsKey(level), level + " has no LevelAudioMoods entry");
                ChamberMusicSpec spec = table[level].Music;
                Assert.IsTrue(spec.Enabled, level + " has no musicKey");
                Assert.That(spec.Bpm, Is.InRange(ChamberScore.MinBpm, ChamberScore.MaxBpm), level);
                Assert.That(spec.Instruments.Length, Is.InRange(1, ChamberScore.MaxInstruments), level);
                Assert.IsTrue(spec.Instruments.Any(i => !ChamberScore.IsBass(i)), level + " needs a melodic instrument");
                Assert.That(spec.Gain, Is.InRange(0.2f, 0.7f), level + " gain sits with the rest of the mix");
            }
        }

        [Test]
        public void Chapters4And5_KeepTheirOwnDirectors_NoChamberScore()
        {
            Dictionary<string, LevelAudioMood> table = Shipped();
            Assert.IsFalse(table["Level_C4_School"].Music.Enabled);
            Assert.IsFalse(table["Level_C5_Monument"].Music.Enabled);
        }

        [Test]
        public void EachChapter_HasItsOwnInstrumentColour()
        {
            Dictionary<string, LevelAudioMood> table = Shipped();
            HashSet<ChamberInstrument> Used(string ch) => new HashSet<ChamberInstrument>(ChapterLevels(ch).SelectMany(l => table[l].Music.Instruments));
            Assert.IsTrue(Used("ch1").Contains(ChamberInstrument.Piano), "ch1 gallery: piano");
            Assert.IsTrue(Used("ch1").Contains(ChamberInstrument.Marimba), "merged ch1 cargo levels: marimba");
            Assert.IsTrue(Used("ch3").Contains(ChamberInstrument.Glock), "ch3 comic: glockenspiel");
            Assert.IsFalse(Used("ch1").Contains(ChamberInstrument.Glock), "glock stays ch3's signature");
        }

        [TestCase("\"musicMode\":\"lydian\"", "musicKey")]
        [TestCase("\"musicKey\":\"H\"", "musicKey")]
        [TestCase("\"musicKey\":\"D\",\"musicMode\":\"phrygian\"", "musicMode")]
        [TestCase("\"musicKey\":\"D\",\"musicTempo\":30", "musicTempo")]
        [TestCase("\"musicKey\":\"D\",\"musicTempo\":\"fast\"", "musicTempo")]
        [TestCase("\"musicKey\":\"D\",\"musicInstruments\":\"piano+banjo\"", "musicInstruments")]
        [TestCase("\"musicKey\":\"D\",\"musicInstruments\":\"cello+organ\"", "musicInstruments")]
        [TestCase("\"musicKey\":\"D\",\"musicInstruments\":\"piano+piano\"", "musicInstruments")]
        [TestCase("\"musicKey\":\"D\",\"musicInstruments\":\"piano+harp+flute+glock+pizz\"", "musicInstruments")]
        [TestCase("\"musicKey\":\"D\",\"musicDensity\":1.5", "musicDensity")]
        [TestCase("\"musicKey\":\"D\",\"musicGain\":-0.1", "musicGain")]
        [TestCase("\"musicKey\":4", "musicKey")]
        public void Parse_InvalidMusicField_NamesLevelAndKey(string fields, string key)
        {
            const string level = "Level_C3_T1_FirstCrease";
            FormatException e = Assert.Throws<FormatException>(() =>
                LevelAudioMoods.Parse("{\"levels\":[{\"levelId\":\"" + level + "\"," + fields + "}]}"));
            StringAssert.Contains(level, e.Message);
            StringAssert.Contains(key, e.Message);
        }

        [Test]
        public void Parse_MusicDefaults_AndFlats()
        {
            LevelAudioMood mood = LevelAudioMoods.Parse("{\"levels\":[{\"levelId\":\"X\",\"musicKey\":\"Bb\"}]}")["X"];
            Assert.IsTrue(mood.Music.Enabled);
            Assert.AreEqual(10, mood.Music.TonicPitchClass);
            Assert.AreEqual(ChamberMode.Major, mood.Music.Mode);
            Assert.AreEqual(LevelAudioMoods.DefaultMusicTempo, mood.Music.Bpm);
            CollectionAssert.AreEqual(new[] { ChamberInstrument.Piano, ChamberInstrument.Harp, ChamberInstrument.Cello }, mood.Music.Instruments);
            Assert.AreEqual(LevelAudioMoods.DefaultMusicDensity, mood.Music.Density);
            Assert.AreEqual(LevelAudioMoods.DefaultMusicGain, mood.Music.Gain);
            Assert.IsFalse(LevelAudioMoods.Parse("{\"levels\":[{\"levelId\":\"X\"}]}")["X"].Music.Enabled);
        }

        [Test]
        public void Moods_AreValueEqual_AcrossParses()
        {
            Assert.AreEqual(Shipped()["Level_C2_T1_Parcel"], Shipped()["Level_C2_T1_Parcel"]);
            Assert.AreEqual(Shipped()["Level_C2_T1_Parcel"], LevelAudioMoods.For("Level_C2_T1_Parcel"));
            Assert.AreNotEqual(Shipped()["Level_C2_T1_Parcel"], Shipped()["Level_C2_T2_Chute"]);
        }

        [Test]
        public void Progressions_StayInRange_AscendingPools_PentatonicStaysPentatonic()
        {
            foreach (ChamberMode mode in Enum.GetValues(typeof(ChamberMode)))
                for (int tonic = 0; tonic < 12; tonic++)
                {
                    ChamberChord[] chords = ChamberScore.Progression(tonic, mode);
                    Assert.AreEqual(4, chords.Length);
                    foreach (ChamberChord c in chords)
                    {
                        Assert.That(c.BassHz, Is.InRange(54f, 105f), $"{mode} {tonic} bass");
                        foreach (float[] pool in new[] { c.MelodyPoolHz, c.SuspendedPoolHz })
                        {
                            Assert.GreaterOrEqual(pool.Length, 4, $"{mode} {tonic} pool size");
                            for (int i = 0; i < pool.Length; i++)
                            {
                                Assert.That(pool[i], Is.InRange(260f, 800f), $"{mode} {tonic} pool note");
                                if (i > 0) Assert.Greater(pool[i], pool[i - 1], "ascending, no duplicates");
                            }
                        }
                        if (mode == ChamberMode.Pentatonic)
                            foreach (float hz in c.MelodyPoolHz)
                            {
                                int pc = ((Mathf.RoundToInt(69f + 12f * Mathf.Log(hz / 440f, 2f)) - tonic) % 12 + 12) % 12;
                                CollectionAssert.Contains(new[] { 0, 2, 4, 7, 9 }, pc, $"{tonic} pentatonic note {hz}");
                            }
                    }
                }
        }

        [Test]
        public void TonicChord_OfDMajor_IsDFsAWithSeventhAndNinth()
        {
            ChamberChord tonic = ChamberScore.Progression(2, ChamberMode.Major)[0];
            Assert.AreEqual(73.42f, tonic.BassHz, 0.05f, "D2");
            Assert.AreEqual(277.18f, tonic.MelodyPoolHz[0], 0.05f, "C#4 (the major 7th) is the lowest pool note");
            CollectionAssert.IsSubsetOf(new[] { 293.66f, 369.99f, 440f }.Select(Mathf.Round),
                tonic.MelodyPoolHz.Select(Mathf.Round));
        }

        [Test]
        public void Resolve_EveryInstrument_KeepsPitchInsideTheEngineClamp()
        {
            foreach (ChamberInstrument inst in Enum.GetValues(typeof(ChamberInstrument)))
                for (float hz = 50f; hz < 2500f; hz *= 1.031f)
                {
                    ChamberScore.Sample s = ChamberScore.Resolve(inst, hz, out float ratio);
                    Assert.That(ratio, Is.InRange(ChamberEngine.MinPitch, ChamberEngine.MaxPitch), $"{inst} {hz}");
                    Assert.IsTrue(ChamberScore.SamplesOf(inst).Any(x => x.Id == s.Id));
                    // octave folding keeps the pitch class
                    float folded = s.RefHz * ratio;
                    float octaves = Mathf.Log(folded / hz, 2f);
                    Assert.AreEqual(Mathf.Round(octaves), octaves, 1e-3f, $"{inst} {hz} folds by whole octaves");
                }
        }

        [Test]
        public void ParseInstruments_OrderAndCase()
        {
            CollectionAssert.AreEqual(new[] { ChamberInstrument.Glock, ChamberInstrument.Pizz },
                ChamberScore.ParseInstruments(" Glock + pizz"));
        }

        [Test]
        public void DirectorRules_ProgressUnlocksDensityCutoff()
        {
            Assert.AreEqual(0f, ChamberMusicDirector.ProgressOf(1, 5));
            Assert.AreEqual(1f, ChamberMusicDirector.ProgressOf(5, 5));
            Assert.AreEqual(1f, ChamberMusicDirector.ProgressOf(1, 1), "a one-room level is complete");
            var spec = new ChamberMusicSpec(0, ChamberMode.Major, 60f,
                new[] { ChamberInstrument.Harp, ChamberInstrument.Flute, ChamberInstrument.Glock, ChamberInstrument.Cello }, 0.5f, 0.5f);
            Assert.AreEqual(1, ChamberMusicDirector.UnlockedCount(spec, 0f));
            Assert.AreEqual(2, ChamberMusicDirector.UnlockedCount(spec, 0.4f));
            Assert.AreEqual(3, ChamberMusicDirector.UnlockedCount(spec, 0.9f), "cello is bass, never a lead");
            Assert.AreEqual(2, ChamberMusicDirector.PhraseLength(1f, 1f, true, 0.99), "standing still thins phrases");
            Assert.LessOrEqual(ChamberMusicDirector.PhraseLength(0f, 0f, false, 0.0), ChamberMusicDirector.PhraseLength(1f, 1f, false, 0.0));
            for (double r = 0; r < 1; r += 0.1) Assert.That(ChamberMusicDirector.PhraseLength(1f, 1f, false, r), Is.InRange(2, 5));
            Assert.Less(ChamberMusicDirector.BedCutoff(true, false, 1f), ChamberMusicDirector.BedCutoff(false, false, 0f), "turning room is darker");
            Assert.Greater(ChamberMusicDirector.BedCutoff(false, true, 0f), ChamberMusicDirector.BedCutoff(false, false, 1f), "goal room is brightest");
            Assert.Less(ChamberMusicDirector.GainOf(ChamberInstrument.Clarinet), ChamberMusicDirector.GainOf(ChamberInstrument.Harp),
                "hotter clarinet/organ VSCO samples stay tamed below quieter plucked harp");
        }

        [Test]
        public void ChamberBed_IsSeamlessStereoLoop_AndMotifFinite()
        {
            AudioClip bed = null, motif = null;
            try
            {
                bed = ChamberBed.Synthesize("TestBed", 73.42f, 110.13f, 92.5f, 0.02f, 5150);
                Assert.AreEqual(2, bed.channels);
                Assert.GreaterOrEqual(bed.length, 15.9f);
                var d = new float[bed.samples * 2];
                bed.GetData(d, 0);
                Assert.IsTrue(d.All(x => !float.IsNaN(x) && Mathf.Abs(x) <= 1f));
                float step = 0f;
                for (int i = 2; i < d.Length; i += 2) step = Mathf.Max(step, Mathf.Abs(d[i] - d[i - 2]));
                Assert.LessOrEqual(Mathf.Abs(d[0] - d[d.Length - 2]), step * 1.5f, "loop seam no larger than an ordinary sample step");
                motif = ChamberBed.SynthesizeMotif("TestMotif", new[] { 293.66f, 369.99f, 440f });
                var m = new float[motif.samples * 2];
                motif.GetData(m, 0);
                Assert.Greater(m.Max(Mathf.Abs), 0.1f);
            }
            finally
            {
                if (bed != null) Object.DestroyImmediate(bed);
                if (motif != null) Object.DestroyImmediate(motif);
            }
        }
    }
}
