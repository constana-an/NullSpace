using System;
using System.Collections.Generic;
using NullSpace.Audio;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Procedural one-shots for the chapter 4 outdoor props (no recorded material): the football's kick and bounce, the
    /// net catching it, the flag rope's metal snap hook tapping the steel pole. Clips are made once per kind and cached;
    /// each prop plays them through its own 3D source on the Sfx bus (<see cref="AudioBus"/>).
    /// </summary>
    public static class SchoolPropAudio
    {
        public enum Kind { Kick, Bounce, Net, PoleTap }

        public const int SampleRate = 44100;
        static readonly Dictionary<Kind, AudioClip> s_Clips = new Dictionary<Kind, AudioClip>();

        public static AudioClip Clip(Kind kind)
        {
            if (s_Clips.TryGetValue(kind, out AudioClip clip) && clip != null) return clip;
            float[] data = Synth(kind);
            clip = AudioClip.Create($"School_{kind}", data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            s_Clips[kind] = clip;
            return clip;
        }

        /// <summary>A 3D source for a prop: rolls off over a playground's distances, on the Sfx bus.</summary>
        public static AudioSource Source(GameObject host, float maxDistance)
        {
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            AudioBus.Register(source, AudioBusId.Sfx, 1f);
            return source;
        }

        public static float[] Synth(Kind kind)
        {
            var rng = new System.Random((int)kind * 7919 + 13);
            float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);
            switch (kind)
            {
                case Kind.Kick:
                {
                    // a leather thump: a falling low sine, a hollow mid "pock" and a short click of the boot
                    int n = (int)(SampleRate * 0.22f);
                    var d = new float[n];
                    float phase = 0f, phase2 = 0f, lp = 0f;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SampleRate;
                        float f = 70f + 110f * Mathf.Exp(-t * 38f);
                        phase += 2f * Mathf.PI * f / SampleRate;
                        phase2 += 2f * Mathf.PI * 540f / SampleRate;
                        lp += (Noise() - lp) * 0.35f;
                        d[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 22f) * 0.75f
                             + Mathf.Sin(phase2) * Mathf.Exp(-t * 70f) * 0.25f
                             + lp * Mathf.Exp(-t * 260f) * 0.5f;
                    }
                    return Fade(d);
                }
                case Kind.Bounce:
                {
                    int n = (int)(SampleRate * 0.12f);
                    var d = new float[n];
                    float phase = 0f, lp = 0f;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SampleRate;
                        phase += 2f * Mathf.PI * (95f + 60f * Mathf.Exp(-t * 50f)) / SampleRate;
                        lp += (Noise() - lp) * 0.2f;
                        d[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 40f) * 0.6f + lp * Mathf.Exp(-t * 180f) * 0.35f;
                    }
                    return Fade(d);
                }
                case Kind.Net:
                {
                    // a soft swish of cord: band-limited noise, quick rise, slow fall
                    int n = (int)(SampleRate * 0.45f);
                    var d = new float[n];
                    float lp = 0f, hp = 0f, prev = 0f;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SampleRate;
                        lp += (Noise() - lp) * 0.25f;
                        hp = 0.92f * (hp + lp - prev);
                        prev = lp;
                        float env = Mathf.Min(1f, t / 0.02f) * Mathf.Exp(-t * 7f);
                        d[i] = hp * env * 0.9f;
                    }
                    return Fade(d);
                }
                default:
                {
                    // a small steel clip on a steel tube: two inharmonic partials, a dull "tink"
                    int n = (int)(SampleRate * 0.35f);
                    var d = new float[n];
                    float p1 = 0f, p2 = 0f, p3 = 0f;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SampleRate;
                        p1 += 2f * Mathf.PI * 1840f / SampleRate;
                        p2 += 2f * Mathf.PI * 2930f / SampleRate;
                        p3 += 2f * Mathf.PI * 620f / SampleRate;
                        d[i] = Mathf.Sin(p1) * Mathf.Exp(-t * 18f) * 0.35f + Mathf.Sin(p2) * Mathf.Exp(-t * 30f) * 0.2f
                             + Mathf.Sin(p3) * Mathf.Exp(-t * 45f) * 0.3f + Noise() * Mathf.Exp(-t * 900f) * 0.3f;
                    }
                    return Fade(d);
                }
            }
        }

        static float[] Fade(float[] d)
        {
            int tail = Math.Min(d.Length, SampleRate / 200);
            for (int i = 0; i < tail; i++) d[d.Length - 1 - i] *= i / (float)tail;
            float peak = 0f;
            foreach (float x in d) peak = Mathf.Max(peak, Mathf.Abs(x));
            if (peak > 0.95f) for (int i = 0; i < d.Length; i++) d[i] *= 0.95f / peak;
            return d;
        }
    }
}
