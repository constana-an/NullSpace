using System.Collections.Generic;
using NullSpace.Audio;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §1.4 placeholder sound for SCALE: a procedural low "stone slide" (brown-noise grind with slow grit bursts and a
    /// low rumble whose pitch drifts down when the room grows, up when it shrinks) for the length of the change, ending in
    /// a soft stone settle. Duration 0 plays only the settle (the reduced-motion cut). Synthesised here; no assets.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class RoomScaleAudio : MonoBehaviour
    {
        const int SampleRate = 44100;

        [SerializeField, Range(0f, 1f)] float volume = 0.65f;

        /// <summary>Number of sounds started (tests).</summary>
        public int PlayedCount { get; private set; }

        AudioSource m_Source;
        AudioClip m_Settle;
        readonly Dictionary<int, AudioClip> m_Slides = new Dictionary<int, AudioClip>();
        bool m_Paused;

        void Awake()
        {
            m_Source = GetComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.loop = false;
            m_Source.spatialBlend = 0f;
            AudioBus.Register(m_Source, AudioBusId.Sfx, volume);
            m_Settle = SynthSettle(new System.Random(5101));
        }

        void OnDestroy()
        {
            AudioBus.Unregister(m_Source);
            if (m_Settle != null) Destroy(m_Settle);
            foreach (AudioClip clip in m_Slides.Values) if (clip != null) Destroy(clip);
        }

        /// <summary>The slide for <paramref name="duration"/> seconds then the settle; 0 = settle only.</summary>
        public void Play(float duration, bool growing)
        {
            PlayedCount++;
            if (m_Source == null) return;
            m_Source.Stop();
            m_Paused = false;
            if (duration <= 0f)
            {
                AudioBus.Register(m_Source, AudioBusId.Sfx, volume);
                m_Source.PlayOneShot(m_Settle, 1f);
                return;
            }
            int key = Mathf.RoundToInt(duration * 100f) * 2 + (growing ? 1 : 0);
            if (!m_Slides.TryGetValue(key, out AudioClip clip) || clip == null)
                m_Slides[key] = clip = SynthSlide(duration, growing, new System.Random(5100 + key));
            m_Source.clip = clip;
            AudioBus.Register(m_Source, AudioBusId.Sfx, volume);
            m_Source.pitch = 1f;
            m_Source.Play();
        }

        /// <summary>Animation progress 0..1 (the grind swells in the middle of the change).</summary>
        public void SetProgress(float t)
        {
            if (m_Source != null && m_Source.isPlaying)
                AudioBus.Register(m_Source, AudioBusId.Sfx, volume * Mathf.Lerp(0.7f, 1f, Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI)));
        }

        void Update()
        {
            if (m_Source == null) return;
            bool paused = NullSpace.Core.GamePause.IsPaused || Time.timeScale <= 0f;
            if (paused && !m_Paused && m_Source.isPlaying)
            {
                m_Source.Pause();
                m_Paused = true;
            }
            else if (!paused && m_Paused)
            {
                m_Source.UnPause();
                m_Paused = false;
            }
        }

        /// <summary>Rollback / disabled mid-change: silence, no settle.</summary>
        public void Stop()
        {
            m_Paused = false;
            if (m_Source != null) m_Source.Stop();
        }

        static AudioClip SynthSlide(float duration, bool growing, System.Random random)
        {
            const float settle = 0.45f;
            int count = Mathf.CeilToInt((duration + settle) * SampleRate);
            var data = new float[count];
            float brown = 0f, grit = 0f, phase = 0f, peak = 0f;
            float brownAlpha = 1f - Mathf.Exp(-2f * Mathf.PI * 180f / SampleRate);
            float gritAlpha = 1f - Mathf.Exp(-2f * Mathf.PI * 900f / SampleRate);
            float burst = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = Mathf.Clamp01(t / duration);
                float slide = t < duration ? Mathf.Sin(u * Mathf.PI) * 0.8f + 0.2f : 0f;
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                brown += brownAlpha * (white - brown);
                if (random.NextDouble() < 0.0009) burst = 1f;      // a stone catching now and then
                burst *= 0.9994f;
                grit += gritAlpha * (white - grit);
                float frequency = growing ? Mathf.Lerp(48f, 34f, u) : Mathf.Lerp(34f, 48f, u);
                phase += 2f * Mathf.PI * frequency / SampleRate;
                float rumble = Mathf.Sin(phase) + 0.3f * Mathf.Sin(2f * phase);
                float sample = slide * (2.4f * brown + 0.35f * rumble + 0.5f * burst * grit);
                if (t >= duration)
                {
                    float s = t - duration;
                    sample += 1.3f * Mathf.Sin(2f * Mathf.PI * 46f * s) * Mathf.Exp(-s / 0.14f) + 0.5f * grit * Mathf.Exp(-s / 0.03f);
                }
                data[i] = sample;
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }
            return Finish("ScaleSlide_Synth", data, peak);
        }

        static AudioClip SynthSettle(System.Random random)
        {
            const float seconds = 0.45f;
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            float noise = 0f, peak = 0f;
            float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * 900f / SampleRate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                noise += alpha * ((float)(random.NextDouble() * 2.0 - 1.0) - noise);
                data[i] = 1.3f * Mathf.Sin(2f * Mathf.PI * 46f * t) * Mathf.Exp(-t / 0.14f) + 0.6f * noise * Mathf.Exp(-t / 0.03f);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            return Finish("ScaleSettle_Synth", data, peak);
        }

        static AudioClip Finish(string name, float[] data, float peak)
        {
            float normalize = peak > 0f ? 0.85f / peak : 1f;
            for (int i = 0; i < data.Length; i++) data[i] *= normalize;
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
