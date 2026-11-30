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
        const float LoopSeconds = 1.2f;
        const float ClicksPerLoop = 4f;

        [SerializeField, Range(0f, 1f)] float volume = 0.5f;

        /// <summary>Seconds the loop has been audible (tests).</summary>
        public float AudibleSeconds { get; private set; }
        public int StopKnocks { get; private set; }
        public int ReleaseClunks { get; private set; }

        AudioSource m_Loop;
        AudioSource m_Shots;
        AudioClip m_LoopClip, m_Knock, m_Clunk, m_LightCatchClip;
        MirrorSystem m_System;
        MirrorController m_LastCranked;
        bool m_WasAtLimit, m_HadLight, m_HasLightKnown;
        float m_Level;

        public void Bind(MirrorSystem system)
        {
            if (m_System != null)
            {
                m_System.TurnCommitted -= OnTurned;
                m_System.TurnRefused -= OnRefused;
                m_System.CrankGrabbed -= OnGrabbed;
            }
            m_System = system;
            if (m_System != null)
            {
                m_System.TurnCommitted += OnTurned;
                m_System.TurnRefused += OnRefused;
                m_System.CrankGrabbed += OnGrabbed;
            }
        }

        void Awake()
        {
            m_Shots = GetComponent<AudioSource>();
            m_Shots.playOnAwake = false;
            m_Shots.spatialBlend = 0.55f;
            m_Loop = gameObject.AddComponent<AudioSource>();
            m_Loop.playOnAwake = false;
            m_Loop.loop = true;
            m_Loop.spatialBlend = 0.55f;
            AudioBus.Register(m_Shots, AudioBusId.Sfx, 1f);
            // m_Loop volume changes every frame with crank rate, so it stays unregistered and multiplies AudioBus.Effective.
            m_LoopClip = SynthLoop(new System.Random(6201));
            m_Knock = SynthKnock(new System.Random(6202), 64f, 0.35f);
            m_Clunk = SynthKnock(new System.Random(6203), 104f, 0.25f);
            m_LightCatchClip = SynthLightCatch();
            m_Loop.clip = m_LoopClip;
            m_Loop.volume = 0f;
        }

        void OnDestroy()
        {
            Bind(null);
            AudioBus.Unregister(m_Shots);
            if (m_LoopClip != null) Destroy(m_LoopClip);
            if (m_Knock != null) Destroy(m_Knock);
            if (m_Clunk != null) Destroy(m_Clunk);
            if (m_LightCatchClip != null) Destroy(m_LightCatchClip);
        }

        void Update()
        {
            MirrorController cranking = null;
            if (m_System != null)
                foreach (MirrorController m in m_System.Mirrors)
                    if (m != null && m.IsCranking) { cranking = m; break; }
            bool paused = GamePause.IsPaused || Time.timeScale <= 0f;
            if (cranking != null)
            {
                transform.position = cranking.transform.position;
                if (cranking != m_LastCranked)
                {
                    m_LastCranked = cranking;
                    m_HadLight = cranking.HasLight;
                    m_HasLightKnown = true;
                }
                else if (m_HasLightKnown && cranking.HasLight != m_HadLight)
                {
                    m_HadLight = cranking.HasLight;
                    if (m_HadLight)
                    {
                        SoundPlayer.PlayAt(SoundId.MonumentStar, cranking.transform.position, volume * 0.65f, 0.88f, AudioBusId.Sfx);
                        m_Shots.PlayOneShot(m_LightCatchClip, volume * 0.55f);
                    }
                    else
                    {
                        m_Shots.PlayOneShot(m_Clunk, volume * 0.32f);
                    }
                }
            }
            else
            {
                m_LastCranked = null;
                m_HasLightKnown = false;
            }

            float rate = !paused && cranking != null && cranking.TurnSpeed > 0f
                ? Mathf.Clamp01(Mathf.Abs(cranking.CrankRate) / cranking.TurnSpeed)
                : 0f;
            m_Level = Mathf.MoveTowards(m_Level, rate, GameClock.UnscaledDeltaTime * 8f); // ~0.12 s attack / release, no clicks
            if (m_Level > 0.01f && !paused)
            {
                if (!m_Loop.isPlaying) m_Loop.Play();
                m_Loop.volume = volume * m_Level * AudioBus.Effective(AudioBusId.Sfx);
                m_Loop.pitch = Mathf.Lerp(0.84f, 1.08f, rate);
                AudibleSeconds += GameClock.UnscaledDeltaTime;
            }
            else if (m_Loop.isPlaying)
            {
                m_Loop.volume = 0f;
                m_Loop.Stop();
            }

            bool atLimit = cranking != null && cranking.AtLimit;
            if (atLimit && !m_WasAtLimit)
            {
                StopKnocks++;
                m_Shots.PlayOneShot(m_Knock, volume);
            }
            m_WasAtLimit = atLimit;
        }

        void OnGrabbed(MirrorController mirror)
        {
            if (mirror == null) return;
            transform.position = mirror.transform.position;
            SoundPlayer.PlayAt(SoundId.MonumentLatch, mirror.transform.position, volume * 0.45f, 0.92f, AudioBusId.Sfx);
            if (Mathf.Abs(mirror.CrankRate) > 0.01f)
                SoundPlayer.PlayAt(SoundId.MonumentCreak, mirror.transform.position, volume * 0.3f, 0.9f, AudioBusId.Sfx);
        }

        void OnRefused(MirrorController mirror, string _)
        {
            if (mirror == null) return;
            SoundPlayer.PlayAt(SoundId.MonumentStone, mirror.transform.position, volume * 0.55f, 0.65f, AudioBusId.Sfx, () => m_Knock);
        }

        void OnTurned(MirrorController mirror)
        {
            if (mirror == null) return;
            ReleaseClunks++;
            transform.position = mirror.transform.position;
            m_Shots.PlayOneShot(m_Clunk, volume * 0.7f);
            SoundPlayer.PlayAt(SoundId.MonumentStone, mirror.transform.position, volume * 0.35f, 0.85f, AudioBusId.Sfx);
        }

        static AudioClip SynthLoop(System.Random random)
        {
            int count = Mathf.RoundToInt(LoopSeconds * SampleRate);
            var data = new float[count];
            float noise = 0f, peak = 0f;
            float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * 950f / SampleRate);
            // Irregular mechanical bronze-pawl spacing (non-metronomic)
            float[] clickTimes = { 0.06f, 0.31f, 0.64f, 0.92f };
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                // whole cycles per 1.2 s so the stone-bearing hum loops seamlessly (45 Hz = 54 cycles, 90 Hz = 108 cycles)
                float hum = Mathf.Sin(2f * Mathf.PI * 45f * t) + 0.38f * Mathf.Sin(2f * Mathf.PI * 90f * t + 0.7f)
                            + 0.14f * Mathf.Sin(2f * Mathf.PI * 180f * t);
                noise += alpha * ((float)(random.NextDouble() * 2.0 - 1.0) - noise);
                float click = 0f;
                foreach (float ct in clickTimes)
                {
                    float dt = t - ct;
                    if (dt < 0f) dt += LoopSeconds;
                    if (dt < 0.03f)
                        click += Mathf.Exp(-dt / 0.0055f) * (noise * 1.8f + 0.65f * Mathf.Sin(2f * Mathf.PI * 620f * dt));
                }
                float sample = 0.42f * hum + 0.30f * noise + 0.55f * click;
                data[i] = sample;
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }
            return Finish("MirrorCrankLoop_Synth", data, peak);
        }

        static AudioClip SynthLightCatch()
        {
            const float seconds = 0.55f;
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            float peak = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-t / 0.18f);
                float s = env * (Mathf.Sin(2f * Mathf.PI * 392f * t)
                    + 0.45f * Mathf.Sin(2f * Mathf.PI * 587.33f * t)
                    + 0.20f * Mathf.Sin(2f * Mathf.PI * 784f * t));
                data[i] = s;
                peak = Mathf.Max(peak, Mathf.Abs(s));
            }
            return Finish("MirrorLightCatch_Synth", data, peak);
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
