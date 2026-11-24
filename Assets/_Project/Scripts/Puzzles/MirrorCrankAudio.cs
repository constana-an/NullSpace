using NullSpace.Audio;
using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Continuous-mirror amendment §2 placeholder sound: while a crank is held and the mirror is moving, a looping
    /// procedural "gear and ratchet" (low geared hum + evenly spaced pawl clicks) whose loudness and pitch follow the turn
    /// rate; a dull stop knock when the mirror runs into its range limit; a soft clunk when the crank is let go after a turn (the turn commits).
    /// Synthesised here, no assets. Added at runtime by <see cref="MirrorSystem"/> in levels with a continuous mirror.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class MirrorCrankAudio : MonoBehaviour
    {
        const int SampleRate = 44100;
        const float LoopSeconds = 1.0f;
        const float ClicksPerLoop = 6f;

        [SerializeField, Range(0f, 1f)] float volume = 0.5f;

        /// <summary>Seconds the loop has been audible (tests).</summary>
        public float AudibleSeconds { get; private set; }
        public int StopKnocks { get; private set; }
        public int ReleaseClunks { get; private set; }

        AudioSource m_Loop;
        AudioSource m_Shots;
        AudioClip m_LoopClip, m_Knock, m_Clunk;
        MirrorSystem m_System;
        bool m_WasAtLimit;
        float m_Level;

        public void Bind(MirrorSystem system)
        {
            if (m_System != null) m_System.TurnCommitted -= OnTurned;
            m_System = system;
            if (m_System != null) m_System.TurnCommitted += OnTurned;
        }

        void Awake()
        {
            m_Shots = GetComponent<AudioSource>();
            m_Shots.playOnAwake = false;
            m_Shots.spatialBlend = 0f;
            m_Loop = gameObject.AddComponent<AudioSource>();
            m_Loop.playOnAwake = false;
            m_Loop.loop = true;
            m_Loop.spatialBlend = 0f;
            AudioBus.Register(m_Shots, AudioBusId.Sfx, 1f);
            AudioBus.Register(m_Loop, AudioBusId.Sfx, 1f);
            m_LoopClip = SynthLoop(new System.Random(6201));
            m_Knock = SynthKnock(new System.Random(6202), 70f, 0.35f);
            m_Clunk = SynthKnock(new System.Random(6203), 110f, 0.25f);
            m_Loop.clip = m_LoopClip;
            m_Loop.volume = 0f;
        }

        void OnDestroy()
        {
            Bind(null);
            AudioBus.Unregister(m_Shots);
            AudioBus.Unregister(m_Loop);
            if (m_LoopClip != null) Destroy(m_LoopClip);
            if (m_Knock != null) Destroy(m_Knock);
            if (m_Clunk != null) Destroy(m_Clunk);
        }

        void Update()
        {
            MirrorController cranking = null;
            if (m_System != null)
                foreach (MirrorController m in m_System.Mirrors)
                    if (m != null && m.IsCranking) { cranking = m; break; }
            float rate = cranking != null && cranking.TurnSpeed > 0f ? Mathf.Clamp01(Mathf.Abs(cranking.CrankRate) / cranking.TurnSpeed) : 0f;
            m_Level = Mathf.MoveTowards(m_Level, rate, GameClock.UnscaledDeltaTime * 8f); // ~0.12 s attack / release, no clicks
            if (m_Level > 0.01f)
            {
                if (!m_Loop.isPlaying) m_Loop.Play();
                m_Loop.volume = volume * m_Level;
                m_Loop.pitch = Mathf.Lerp(0.8f, 1.1f, rate);
                AudibleSeconds += GameClock.UnscaledDeltaTime;
            }
            else if (m_Loop.isPlaying) m_Loop.Stop();

            bool atLimit = cranking != null && cranking.AtLimit;
            if (atLimit && !m_WasAtLimit)
            {
                StopKnocks++;
                m_Shots.PlayOneShot(m_Knock, volume);
            }
            m_WasAtLimit = atLimit;
        }

        void OnTurned(MirrorController mirror)
        {
            if (mirror == null || !mirror.IsContinuous) return;
            ReleaseClunks++;
            m_Shots.PlayOneShot(m_Clunk, volume * 0.8f);
        }

        static AudioClip SynthLoop(System.Random random)
        {
            int count = Mathf.RoundToInt(LoopSeconds * SampleRate);
            var data = new float[count];
            float noise = 0f, peak = 0f;
            float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * 1400f / SampleRate);
            float clickPeriod = count / ClicksPerLoop;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                // whole cycles per loop so the hum loops seamlessly
                float hum = Mathf.Sin(2f * Mathf.PI * 55f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 110f * t + 0.7f)
                            + 0.15f * Mathf.Sin(2f * Mathf.PI * 330f * t);
                noise += alpha * ((float)(random.NextDouble() * 2.0 - 1.0) - noise);
                float sinceClick = (i % clickPeriod) / SampleRate;
                float click = Mathf.Exp(-sinceClick / 0.006f) * (noise * 2.5f + Mathf.Sin(2f * Mathf.PI * 900f * sinceClick));
                float sample = 0.35f * hum + 0.25f * noise + 0.8f * click;
                data[i] = sample;
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }
            return Finish("MirrorCrankLoop_Synth", data, peak);
        }

        static AudioClip SynthKnock(System.Random random, float frequency, float seconds)
        {
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            float noise = 0f, peak = 0f;
            float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * 700f / SampleRate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                noise += alpha * ((float)(random.NextDouble() * 2.0 - 1.0) - noise);
                data[i] = 1.2f * Mathf.Sin(2f * Mathf.PI * frequency * t) * Mathf.Exp(-t / 0.09f) + 0.7f * noise * Mathf.Exp(-t / 0.02f);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            return Finish("MirrorKnock_Synth", data, peak);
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
