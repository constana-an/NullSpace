using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NullSpace.Audio;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    public class AudioP3Tests
    {
        [Test]
        public void SplitFiles_ChamberBedAndChamberDecks_ExistInOwnSourceFiles()
        {
            string audioDir = Path.Combine(Application.dataPath, "_Project/Scripts/Audio");
            Assert.IsTrue(File.Exists(Path.Combine(audioDir, "ChamberBed.cs")), "ChamberBed.cs missing");
            Assert.IsTrue(File.Exists(Path.Combine(audioDir, "ChamberDecks.cs")), "ChamberDecks.cs missing");
            Assert.AreEqual(typeof(ChamberBed).Namespace, "NullSpace.Audio");
            Assert.AreEqual(typeof(ChamberDecks).Namespace, "NullSpace.Audio");
        }

        [Test]
        public void SnowSystem_ExposesConcreteHashSet_ForZeroGcEnumeration()
        {
            PropertyInfo prop = typeof(SnowSystem).GetProperty("FallingExitsSet", BindingFlags.Instance | BindingFlags.Public);
            Assert.IsNotNull(prop, "SnowSystem.FallingExitsSet property");
            Assert.AreEqual(typeof(HashSet<string>), prop.PropertyType);
        }

        [Test]
        public void WindBed_IsStationaryAirWithoutFixed4SecondPeriod()
        {
            MethodInfo synth = typeof(AmbientDirector).GetMethod("SynthesizeWindBedAt",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(synth, "AmbientDirector.SynthesizeWindBedAt");

            var clip = synth.Invoke(null, new object[] { 420f }) as AudioClip;
            Assert.IsNotNull(clip);
            try
            {
                Assert.AreEqual(8 * 44100, clip.samples, "Preserve 8-second sample contract");
                var samples = new float[clip.samples];
                Assert.IsTrue(clip.GetData(samples, 0));

                // Measure 0.5 s RMS buckets across the 8 s clip: without the baked 0.25 Hz sine wave,
                // dynamic range across half-second buckets stays compact (stationary noise bed).
                const int bucketLen = 22050;
                int buckets = samples.Length / bucketLen;
                float minRms = float.MaxValue, maxRms = 0f;
                for (int b = 0; b < buckets; b++)
                {
                    double sumSq = 0;
                    int offset = b * bucketLen;
                    for (int i = 0; i < bucketLen; i++)
                    {
                        float s = samples[offset + i];
                        sumSq += s * s;
                    }
                    float rms = (float)Math.Sqrt(sumSq / bucketLen);
                    if (rms < minRms) minRms = rms;
                    if (rms > maxRms) maxRms = rms;
                }
                Assert.Greater(minRms, 0f, "Wind bed should never drop silent");
                Assert.Less(maxRms / minRms, 2.2f,
                    $"Baked wind bed should be stationary (max/min RMS={maxRms / minRms:F2}), not a 4s sine pump");
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }
    }
}
