using UnityEngine;

namespace NullSpace.Audio
{
    /// <summary>
    /// Small synthesised one-shots used as fallbacks when the <see cref="SoundBank"/> has no usable clip for an id
    /// (S8C: without assets every sound still plays something). Built on first use and cached by the caller.
    /// </summary>
    internal static class SynthTones
    {
        const int SampleRate = 44100;

        /// <summary>A decaying sine body plus a low-passed noise strike (knocks, thumps, clicks).</summary>
        internal static AudioClip Knock(string name, float seconds, float toneHz, float toneDecay, float noiseCutoff,
            float noiseDecay, float noiseMix, int seed)
        {
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            var random = new System.Random(seed);
            float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * noiseCutoff / SampleRate);
            float noise = 0f, peak = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.002f);
                noise += alpha * ((float)(random.NextDouble() * 2.0 - 1.0) - noise);
                float body = Mathf.Sin(2f * Mathf.PI * toneHz * t) * Mathf.Exp(-t / toneDecay);
                data[i] = attack * (body * (1f - noiseMix) + noise * Mathf.Exp(-t / noiseDecay) * noiseMix * 4f);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            float normalize = peak > 0f ? 0.8f / peak : 1f;
            for (int i = 0; i < count; i++) data[i] *= normalize;
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
