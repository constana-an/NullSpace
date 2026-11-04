using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Placeholder ROTATE sound synthesised at runtime (GDD 5.4 until recordings exist): a low mechanical rumble —
    /// a hum that spins up with the turn, brown-noise body, soft ratchet ticks — ending in a heavy "clunk" as the shell
    /// locks into place. The clip is generated for the exact animation length so the clunk lands on the commit.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class RoomRotationAudio : MonoBehaviour
    {
        const int SampleRate = 44100;
        const float Tail = 0.45f;
        const float TickInterval = 0.085f;

        [SerializeField, Range(0f, 1f)] float volume = 0.7f;

        /// <summary>Number of sounds started (for tests).</summary>
        public int PlayedCount { get; private set; }

        AudioSource m_Source;
        readonly Dictionary<int, AudioClip> m_Clips = new Dictionary<int, AudioClip>();

        void Awake()
        {
            m_Source = GetComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.spatialBlend = 0f;
        }

        /// <summary>Rumble lasting <paramref name="duration"/> seconds, then the lock clunk. 0 = clunk only (instant cut).</summary>
        public void Play(float duration)
        {
            int key = Mathf.RoundToInt(duration * 1000f);
            if (!m_Clips.TryGetValue(key, out AudioClip clip))
            {
                clip = Synthesize(duration);
                m_Clips[key] = clip;
            }
            m_Source.Stop();
            m_Source.PlayOneShot(clip, volume);
            PlayedCount++;
        }

        public void Stop() => m_Source.Stop();

        static AudioClip Synthesize(float duration)
        {
            int count = Mathf.CeilToInt((duration + Tail) * SampleRate);
            var data = new float[count];
            var random = new System.Random(4321);
            float phase = 0f, brown = 0f, tickNoise = 0f, peak = 0f;
            float brownAlpha = 1f - Mathf.Exp(-2f * Mathf.PI * 140f / SampleRate);
            float tickAlpha = 1f - Mathf.Exp(-2f * Mathf.PI * 1100f / SampleRate);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                float sample = 0f;

                if (duration > 0f && t < duration + 0.12f)
                {
                    float progress = Mathf.Clamp01(t / duration);
                    // Rises over 0.15 s, holds, and dies just after the lock.
                    float envelope = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((duration + 0.12f - t) / 0.2f);
                    // Spin-up: 38 → 48 Hz at mid-turn, settling back as it eases in.
                    float frequency = 38f + 10f * Mathf.Sin(progress * Mathf.PI);
                    phase += 2f * Mathf.PI * frequency / SampleRate;
                    float hum = Mathf.Sin(phase) + 0.35f * Mathf.Sin(2f * phase) + 0.15f * Mathf.Sin(3f * phase);
                    brown += brownAlpha * (white - brown);
                    float tickT = t % TickInterval;
                    tickNoise += tickAlpha * (white - tickNoise);
                    float tick = tickNoise * Mathf.Exp(-tickT / 0.006f) * Mathf.Sin(progress * Mathf.PI);
                    sample += envelope * (0.55f * hum + 2.2f * brown + 0.9f * tick);
                }

                // Clunk when the shell locks at exactly 90°.
                float c = t - duration;
                if (c >= 0f)
                {
                    float thump = Mathf.Sin(2f * Mathf.PI * 52f * c) * Mathf.Exp(-c / 0.12f);
                    float knock = tickNoise * Mathf.Exp(-c / 0.02f);
                    sample += 1.4f * thump + 1.2f * knock;
                }

                data[i] = sample;
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }

            float normalize = peak > 0f ? 0.85f / peak : 1f;
            for (int i = 0; i < count; i++) data[i] *= normalize;

            var clip = AudioClip.Create($"RoomRotate_{duration:0.00}", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
