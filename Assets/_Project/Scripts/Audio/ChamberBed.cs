using System;
using UnityEngine;

namespace NullSpace.Audio
{
    /// <summary>Generic synthesised beds and motifs for the chamber scores (seamless stereo loops; the no-sample fallback).</summary>
    public static class ChamberBed
    {
        const int SampleRate = 44100;
        const int Channels = 2;
        const float LoopSeconds = 16f;
        const int CrossfadeFrames = SampleRate;

        /// <summary>
        /// A 16 s stereo bed: three slowly breathing partials (<paramref name="f1"/> bass, <paramref name="f2"/>,
        /// <paramref name="f3"/>) with low-passed air, made seamless by <see cref="SynthLoop.Trim"/>. Chapter 4's bed
        /// recipe, parameterised.
        /// </summary>
        public static AudioClip Synthesize(string name, float f1, float f2, float f3, float air, int seed)
        {
            float[] trimmed = SynthesizeData(f1, f2, f3, air, seed);
            var clip = AudioClip.Create(name, trimmed.Length / Channels, Channels, SampleRate, false);
            clip.SetData(trimmed, 0);
            return clip;
        }

        /// <summary>Thread-safe PCM synthesis for <see cref="AsyncClipPool{TKey}"/> (no Unity API calls).</summary>
        internal static float[] SynthesizeData(float f1, float f2, float f3, float air, int seed)
        {
            int frames = (int)Math.Ceiling(LoopSeconds * SampleRate) + CrossfadeFrames;
            var raw = new float[frames * Channels];
            var rng = new System.Random(seed);
            float lpL = 0f, lpR = 0f;
            float alpha = 1f - MathF.Exp(-2f * MathF.PI * 340f / SampleRate);
            const float df = 0.0625f; // 1/16 Hz: exact whole cycle over 16s LoopSeconds for clean SynthLoop seam
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)SampleRate;
                float driftA = 0.72f + 0.18f * MathF.Sin(2f * MathF.PI * 0.125f * t) + 0.10f * MathF.Sin(2f * MathF.PI * 0.25f * t + 0.9f);
                float driftB = 0.70f + 0.20f * MathF.Sin(2f * MathF.PI * 0.0625f * t + 1.4f) + 0.10f * MathF.Sin(2f * MathF.PI * 0.1875f * t + 2.2f);
                float l = 0.44f * PadVoice(f1, df, t, 0f) + 0.30f * PadVoice(f2, df, t, 0.35f) + 0.17f * PadVoice(f3, df, t, 0.85f);
                float r = 0.44f * PadVoice(f1, df, t, 0.22f) + 0.30f * PadVoice(f2, df, t, 0.65f) + 0.17f * PadVoice(f3, df, t, 1.20f);
                lpL += alpha * (((float)rng.NextDouble() * 2f - 1f) - lpL);
                lpR += alpha * (((float)rng.NextDouble() * 2f - 1f) - lpR);
                raw[i * 2] = driftA * (l + air * lpL);
                raw[i * 2 + 1] = driftB * (r + air * lpR);
            }
            float[] trimmed = SynthLoop.Trim(raw, CrossfadeFrames * Channels);
            AsyncClipPool<int>.NormalizePeak(trimmed, 0.78f);
            return trimmed;
        }

        static float PadVoice(float hz, float df, float t, float ph)
        {
            float c = MathF.Sin(2f * MathF.PI * hz * t + ph);
            float m = MathF.Sin(2f * MathF.PI * (hz - df) * t + ph + 0.4f);
            float p = MathF.Sin(2f * MathF.PI * (hz + df) * t + ph + 1.1f);
            float h2 = MathF.Sin(2f * MathF.PI * (hz * 2f) * t + ph * 1.3f);
            return 0.44f * c + 0.24f * m + 0.24f * p + 0.08f * h2;
        }

        /// <summary>A soft sine-and-octave arpeggio of <paramref name="notes"/> (stereo spread), the motif fallback.</summary>
        public static AudioClip SynthesizeMotif(string name, float[] notes)
        {
            const float gap = 0.42f;
            float dur = notes.Length * gap + 1.8f;
            int frames = Mathf.CeilToInt(dur * SampleRate);
            var data = new float[frames * Channels];
            for (int n = 0; n < notes.Length; n++)
            {
                int start = Mathf.RoundToInt(n * gap * SampleRate);
                float pan = notes.Length > 1 ? Mathf.Lerp(-0.22f, 0.22f, n / (float)(notes.Length - 1)) : 0f;
                float gL = Mathf.Cos((pan + 1f) * Mathf.PI * 0.25f), gR = Mathf.Sin((pan + 1f) * Mathf.PI * 0.25f);
                for (int i = start; i < frames; i++)
                {
                    float lt = (i - start) / (float)SampleRate;
                    float env = Mathf.Clamp01(lt / 0.014f) * Mathf.Exp(-lt / 0.72f);
                    float s = (0.72f * Mathf.Sin(2f * Mathf.PI * notes[n] * lt) + 0.28f * Mathf.Sin(2f * Mathf.PI * notes[n] * 2f * lt)) * env;
                    data[i * 2] += s * gL;
                    data[i * 2 + 1] += s * gR;
                }
            }
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float norm = peak > 0f ? 0.76f / peak : 1f;
            for (int i = 0; i < data.Length; i++) data[i] *= norm;
            var clip = AudioClip.Create(name, frames, Channels, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
