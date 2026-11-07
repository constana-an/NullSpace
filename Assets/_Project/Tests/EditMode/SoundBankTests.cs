using System;
using System.Linq;
using System.Reflection;
using NullSpace.Audio;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class SoundBankTests
    {
        const string BankPath = "Assets/_Project/Resources/SO_SoundBank.asset";
        static bool Synth(SoundId id) => id == SoundId.BoxScrape || id == SoundId.FallWind
            || id == SoundId.AmbientDrone || id == SoundId.AmbientWind;

        static SO_SoundBank Bank()
        {
            SO_SoundBank bank = AssetDatabase.LoadAssetAtPath<SO_SoundBank>(BankPath);
            Assert.IsNotNull(bank, "generate SO_SoundBank before the tests");
            Assert.AreSame(bank, Resources.Load<SO_SoundBank>("SO_SoundBank"));
            return bank;
        }

        [Test]
        public void EverySoundId_HasExactlyOneRow_AndMatchesMaterialOrSynthContract()
        {
            SO_SoundBank bank = Bank();
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                Assert.AreEqual(1, bank.entries.Count(e => e != null && e.id == id), id.ToString());
                SoundBankEntry entry = bank.Find(id);
                Assert.IsNotNull(entry.clips, id.ToString());
                Assert.IsNotNull(entry.paths, id.ToString());
                Assert.AreEqual(entry.clips.Count, entry.paths.Count, id.ToString());
                if (Synth(id))
                {
                    Assert.IsEmpty(entry.clips, id.ToString());
                    Assert.IsFalse(SoundBank.HasClips(id), id.ToString());
                    Assert.IsNull(SoundBank.Pick(id), id.ToString());
                }
                else
                {
                    Assert.IsNotEmpty(entry.clips, id.ToString());
                    Assert.IsTrue(SoundBank.HasClips(id), id.ToString());
                    foreach (AudioClip clip in entry.clips) Assert.IsNotNull(clip, id.ToString());
                }
            }
            Assert.AreEqual(Enum.GetValues(typeof(SoundId)).Length, bank.entries.Count);
        }

        [Test]
        public void EveryClip_ComesFromApprovedKenneySelection_AndMatchesRecordedPath()
        {
            foreach (SoundBankEntry entry in Bank().entries)
            {
                Assert.IsNotNull(entry);
                Assert.AreEqual(entry.clips.Count, entry.paths.Count, entry.id.ToString());
                for (int i = 0; i < entry.clips.Count; i++)
                {
                    Assert.IsNotNull(entry.clips[i], entry.id.ToString());
                    string path = AssetDatabase.GetAssetPath(entry.clips[i]);
                    Assert.AreEqual(entry.paths[i], path, entry.id.ToString());
                    LicenseRegisterTests.AssertRegisteredAudioPath(path);
                }
            }
        }

        [TestCase(SoundId.BoxScrape, typeof(WorldFeedbackAudio), "SynthesizeScrape")]
        [TestCase(SoundId.FallWind, typeof(FallFeedback), "SynthesizeWindLoop")]
        [TestCase(SoundId.AmbientDrone, typeof(AmbientDirector), "SynthesizeDrone")]
        [TestCase(SoundId.AmbientWind, typeof(AmbientDirector), "SynthesizeWindBed")]
        public void SynthOnlyId_HasNoBankClip_AndItsExistingFactoryProducesFallback(SoundId id, Type owner, string factory)
        {
            Bank();
            Assert.IsFalse(SoundBank.HasClips(id));
            // There is no public unified fallback getter. Exercise the actual owner factory, without adding an API.
            MethodInfo method = owner.GetMethod(factory, BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(method, owner.Name + "." + factory);
            AudioClip clip = null;
            try
            {
                clip = method.Invoke(null, null) as AudioClip;
                Assert.IsNotNull(clip, id.ToString());
                Assert.Greater(clip.samples, 0, id.ToString());
            }
            finally
            {
                if (clip != null) UnityEngine.Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void Pick_ReturnsBankClip_RecordsName_AndNeverRepeatsAdjacentVariants()
        {
            UnityEngine.Random.State saved = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(8108);
                foreach (SoundBankEntry entry in Bank().entries.Where(e => !Synth(e.id)))
                {
                    Assert.IsNotEmpty(entry.clips, entry.id.ToString());
                    Assert.AreEqual(entry.clips.Count, entry.clips.Distinct().Count(), "duplicate variants: " + entry.id);
                    AudioClip previous = null;
                    for (int i = 0; i < 32; i++)
                    {
                        AudioClip clip = SoundBank.Pick(entry.id);
                        Assert.IsNotNull(clip, entry.id.ToString());
                        CollectionAssert.Contains(entry.clips, clip);
                        Assert.AreEqual(clip.name, SoundBank.LastPickedName(entry.id));
                        if (previous != null && entry.clips.Count > 1) Assert.AreNotSame(previous, clip, entry.id.ToString());
                        previous = clip;
                    }
                }
            }
            finally { UnityEngine.Random.state = saved; }
        }
    }
}
