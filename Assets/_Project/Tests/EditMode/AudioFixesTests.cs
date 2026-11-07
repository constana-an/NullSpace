using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NullSpace.Audio;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    public class AudioFixesTests
    {
        const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

        [TestCase(typeof(AmbientDirector), "SynthesizeDrone", true)]
        [TestCase(typeof(AmbientDirector), "SynthesizeWindBed", true)]
        [TestCase(typeof(FallFeedback), "SynthesizeWindLoop", false)]
        [TestCase(typeof(WorldFeedbackAudio), "SynthesizeScrape", false)]
        [TestCase(typeof(RoomRotationAudio), "SynthLoop", false)]
        public void SynthLoopFactories_KeepLoopAndOverlapSeamsBelowThreeTimesP99(Type owner, string factory, bool ambient)
        {
            MethodInfo method = owner.GetMethod(factory, StaticPrivate);
            Assert.IsNotNull(method, owner.Name + "." + factory);
            AudioClip clip = null;
            try
            {
                object[] args = method.GetParameters().Length == 0 ? null : new object[] { new System.Random(4323) };
                clip = (AudioClip)method.Invoke(null, args);
                Assert.IsNotNull(clip);
                Assert.AreEqual(44100, clip.frequency);
                Assert.AreEqual(1, clip.channels);
                if (ambient)
                {
                    Assert.GreaterOrEqual(clip.samples, 8 * 44100);
                    Assert.AreEqual(8 * 44100, clip.samples, "duration after trimming the overlap");
                }
                var data = new float[clip.samples];
                Assert.IsTrue(clip.GetData(data, 0));
                Assert.IsTrue(data.All(x => !float.IsNaN(x) && !float.IsInfinity(x)));
                var differences = new float[data.Length - 1];
                for (int i = 1; i < data.Length; i++) differences[i - 1] = Mathf.Abs(data[i] - data[i - 1]);
                Array.Sort(differences);
                float p99 = differences[(int)((differences.Length - 1) * 0.99f)];
                Assert.Greater(p99, 0f, "not a silent/constant buffer");
                float limit = 3f * p99;
                Assert.Less(Mathf.Abs(data[0] - data[data.Length - 1]), limit, "loop boundary");
                int crossfade = 44100 / 2;
                Assert.Less(Mathf.Abs(data[crossfade] - data[crossfade - 1]), limit, "overlap ends at the head");
                Assert.Less(Mathf.Abs(data[data.Length - crossfade] - data[data.Length - crossfade - 1]), limit,
                    "old tail-copy boundary must not introduce a jump");
            }
            finally { if (clip != null) Object.DestroyImmediate(clip); }
        }

        [TestCase(100, 10)]
        [TestCase(1000, 100)]
        [TestCase(120, 20)]
        public void Trim_Ramp_DropsOverlapWithoutRewindingAtTailOrLoopBoundary(int count, int crossfade)
        {
            var ramp = Enumerable.Range(0, count).Select(i => (float)i).ToArray();
            Type type = typeof(SoundPlayer).Assembly.GetType("NullSpace.Audio.SynthLoop", true);
            MethodInfo trim = type.GetMethod("Trim", StaticPrivate);
            Assert.IsNotNull(trim);
            var loop = (float[])trim.Invoke(null, new object[] { ramp, crossfade });
            int length = count - crossfade;
            Assert.AreEqual(length, loop.Length);
            CollectionAssert.AreEqual(Enumerable.Range(0, count).Select(i => (float)i).ToArray(), ramp,
                "input is not overwritten");
            Assert.AreEqual(1f, loop[0] - loop[length - 1], 1e-5f, "end continues into the overflow at the head");
            // The head deliberately blends back into the ramp. Outside that overlap every increment stays +1.
            for (int i = crossfade + 1; i < length; i++) Assert.AreEqual(1f, loop[i] - loop[i - 1], 1e-5f, "tail " + i);
            Assert.AreEqual(length, loop[0]);
            Assert.AreEqual(crossfade, loop[crossfade]);
            Assert.LessOrEqual(Mathf.Abs(loop[crossfade] - loop[crossfade - 1]), length / (float)crossfade + 1e-4f,
                "no extra jump when leaving the overlap");
        }

        [Test]
        public void Knock_ProducesNamedFiniteDeterministicNonSilentFallback()
        {
            Type type = typeof(SoundPlayer).Assembly.GetType("NullSpace.Audio.SynthTones", true);
            MethodInfo knock = type.GetMethod("Knock", StaticPrivate);
            Assert.IsNotNull(knock);
            AudioClip a = null, b = null;
            try
            {
                object[] args = { "Knock_Test", 0.12f, 988f, 0.035f, 3000f, 0.006f, 0.25f, 5502 };
                a = (AudioClip)knock.Invoke(null, args);
                b = (AudioClip)knock.Invoke(null, args);
                Assert.AreEqual("Knock_Test", a.name);
                Assert.AreEqual(Mathf.CeilToInt(0.12f * 44100), a.samples);
                Assert.AreEqual(44100, a.frequency);
                Assert.AreEqual(1, a.channels);
                var first = new float[a.samples];
                var second = new float[b.samples];
                Assert.IsTrue(a.GetData(first, 0));
                Assert.IsTrue(b.GetData(second, 0));
                Assert.IsTrue(first.All(x => !float.IsNaN(x) && !float.IsInfinity(x)));
                Assert.AreEqual(0f, first[0], 1e-6f, "short attack starts at zero");
                Assert.AreEqual(0.8f, first.Max(x => Mathf.Abs(x)), 1e-5f);
                CollectionAssert.AreEqual(first, second, "same seed reproduces PCM");
            }
            finally
            {
                if (a != null) Object.DestroyImmediate(a);
                if (b != null) Object.DestroyImmediate(b);
            }
        }

        [Test]
        public void Bank_NullVariantsAreSkipped_AndAllNullClearsLastPickedName()
        {
            FieldInfo bankField = typeof(SoundBank).GetField("s_Bank", StaticPrivate);
            FieldInfo loadedField = typeof(SoundBank).GetField("s_Loaded", StaticPrivate);
            var variants = (int[])typeof(SoundBank).GetField("s_LastVariant", StaticPrivate).GetValue(null);
            var names = (string[])typeof(SoundBank).GetField("s_LastPickedName", StaticPrivate).GetValue(null);
            object savedBank = bankField.GetValue(null), savedLoaded = loadedField.GetValue(null);
            var savedVariants = (int[])variants.Clone();
            var savedNames = (string[])names.Clone();
            UnityEngine.Random.State savedRandom = UnityEngine.Random.state;
            var bank = ScriptableObject.CreateInstance<SO_SoundBank>();
            AudioClip a = AudioClip.Create("Variant_A", 32, 1, 44100, false);
            AudioClip b = AudioClip.Create("Variant_B", 32, 1, 44100, false);
            try
            {
                var row = new SoundBankEntry { id = SoundId.FootstepConcrete,
                    clips = new List<AudioClip> { null, a, null, b } };
                bank.entries.Add(row);
                bankField.SetValue(null, bank);
                loadedField.SetValue(null, true);
                UnityEngine.Random.InitState(8108);
                Assert.IsTrue(SoundBank.HasClips(row.id));
                AudioClip previous = null;
                for (int i = 0; i < 50; i++)
                {
                    AudioClip picked = SoundBank.Pick(row.id);
                    Assert.IsNotNull(picked);
                    Assert.IsTrue(picked == a || picked == b);
                    Assert.AreNotSame(previous, picked);
                    Assert.AreEqual(picked.name, SoundBank.LastPickedName(row.id));
                    previous = picked;
                }
                row.clips = new List<AudioClip> { null, null, null, null };
                Assert.IsFalse(SoundBank.HasClips(row.id));
                Assert.IsNull(SoundBank.Pick(row.id));
                Assert.IsNull(SoundBank.LastPickedName(row.id), "a missing pick must not retain the previous clip name");
            }
            finally
            {
                bankField.SetValue(null, savedBank);
                loadedField.SetValue(null, savedLoaded);
                Array.Copy(savedVariants, variants, variants.Length);
                Array.Copy(savedNames, names, names.Length);
                UnityEngine.Random.state = savedRandom;
                Object.DestroyImmediate(bank);
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
        }
    }
}
