using NullSpace.Audio;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// ROTATE sound (S8C three-phase, contract §3): the Kenney impactMetal "start" when the transaction begins and
    /// the shell starts turning (pitched down for weight), an engineCircular loop while it turns — the clip files
    /// do not loop seamlessly (verified), so the loop runs through SoundPlayer's two-source triangle crossfade —
    /// with its gain and pitch following the turn progress, and an impactPlate "settle" the moment the commit
    /// lands. Duration 0 plays only the settle (the reduced-motion cut). Every id goes through
    /// <see cref="SoundPlayer"/>; the original synth clips are the fallbacks when the bank has no clips, so without
    /// assets the behaviour is the old placeholder rumble.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class RoomRotationAudio : MonoBehaviour
    {
        const int SampleRate = 44100;
        const float LoopSeconds = 4f;

        [SerializeField, Range(0f, 1f)] float volume = 0.7f;

        /// <summary>Number of sounds started (for tests).</summary>
        public int PlayedCount { get; private set; }

        AudioSource m_Source;
        AudioClip m_StartClip, m_SettleClip, m_LoopClip;
        SoundPlayer.Loop m_Loop;
        float m_Elapsed, m_Duration;
        bool m_Turning;

        void Awake()
        {
            m_Source = GetComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.spatialBlend = 0f;
            AudioBus.Register(m_Source, AudioBusId.Sfx, 1f);
            // The settle knock is always used (layered under the bank clip); start / loop are fallbacks only, built
            // the first time the bank lacks them.
            m_SettleClip = SynthSettle(new System.Random(4322));
        }

        AudioClip StartFallback() => m_StartClip != null ? m_StartClip : m_StartClip = SynthStart(new System.Random(4321));
        AudioClip LoopFallback() => m_LoopClip != null ? m_LoopClip : m_LoopClip = SynthLoop(new System.Random(4323));

        void OnDestroy()
        {
            Stop();
            AudioBus.Unregister(m_Source);
            foreach (AudioClip clip in new[] { m_StartClip, m_SettleClip, m_LoopClip })
                if (clip != null) Destroy(clip); // synthesised here, owned here
        }

        /// <summary>
        /// Start the turn sound: start cue + loop now, settle after <paramref name="duration"/> seconds.
        /// 0 = settle only (the reduced-motion cut plays just the lock clunk).
        /// </summary>
        public void Play(float duration)
        {
            PlayedCount++;
            StopTurn(); // never two turns at once
            if (duration <= 0f)
            {
                PlaySettle();
                return;
            }
            m_Turning = true;
            m_Elapsed = 0f;
            m_Duration = duration;
            // Start: heavy metal impact, pitched down so it reads as weight.
            SoundPlayer.Play2D(SoundId.RotateStart, volume, 0.85f, AudioBusId.Sfx, StartFallback);
            // Process: the engine loop, loudness / pitch following the turn.
            m_Loop = SoundPlayer.PlayLoop(SoundId.RotateLoop, AudioBusId.Sfx, volume, LoopFallback, crossfade: true);
        }

        /// <summary>Cancel a turn in progress (rollback / disabled mid-turn): no settle plays.</summary>
        public void Stop()
        {
            m_Turning = false;
            StopTurn();
            if (m_Source != null) m_Source.Stop();
        }

        void StopTurn()
        {
            if (m_Loop != null && m_Loop.IsPlaying) m_Loop.Stop(0.08f);
            m_Loop = null;
        }

        void Update()
        {
            if (!m_Turning) return;
            m_Elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(m_Elapsed / m_Duration);
            // The loop spins up a little with the turn and settles back as it eases in.
            m_Loop?.SetGain(Mathf.Lerp(0.55f, 1f, Mathf.Sin(progress * Mathf.PI)),
                            Mathf.Lerp(0.94f, 1.06f, progress));
            if (m_Elapsed >= m_Duration)
            {
                m_Turning = false;
                StopTurn();
                PlaySettle();
            }
        }

        void PlaySettle()
        {
            // Completion: the shell locks into place.
            bool hasBank = SoundBank.HasClips(SoundId.RotateSettle);
            SoundPlayer.Play2D(SoundId.RotateSettle, volume, Random.Range(0.97f, 1.03f), AudioBusId.Sfx,
                () => m_SettleClip);
            // With a bank clip, a quiet synth knock underneath gives the lock a little extra body; without one the
            // fallback above already is the synth clunk, so nothing is layered.
            if (hasBank)
                m_Source.PlayOneShot(m_SettleClip, 0.35f);
        }

        // --- Synth fallbacks (used only when the bank has no clips) --------------------------------------------

        /// <summary>Heavy engagement knock: low thump + a noise strike.</summary>
        static AudioClip SynthStart(System.Random random)
        {
            const float seconds = 0.35f;
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            float noise = 0f, peak = 0f;
            float noiseAlpha = 1f - Mathf.Exp(-2f * Mathf.PI * 1200f / SampleRate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float thump = Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t / 0.09f);
                noise += noiseAlpha * ((float)(random.NextDouble() * 2.0 - 1.0) - noise);
                float strike = noise * Mathf.Exp(-t / 0.02f);
                data[i] = thump + 0.8f * strike;
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            return Finish("RotateStart_Synth", data, peak);
        }

        /// <summary>The lock clunk when the shell snaps to 90°.</summary>
        static AudioClip SynthSettle(System.Random random)
        {
            const float seconds = 0.5f;
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            float noise = 0f, peak = 0f;
            float noiseAlpha = 1f - Mathf.Exp(-2f * Mathf.PI * 1100f / SampleRate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float thump = Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-t / 0.12f);
                noise += noiseAlpha * ((float)(random.NextDouble() * 2.0 - 1.0) - noise);
                float knock = noise * Mathf.Exp(-t / 0.02f);
                data[i] = 1.4f * thump + 1.2f * knock;
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            return Finish("RotateSettle_Synth", data, peak);
        }

        /// <summary>Seamless mechanical hum loop (brown-noise body + spinning low hum), the no-assets fallback.</summary>
        static AudioClip SynthLoop(System.Random random)
        {
            const int crossfade = SampleRate / 2;
            int count = Mathf.CeilToInt(LoopSeconds * SampleRate) + crossfade; // trimmed back to LoopSeconds below
            var data = new float[count];
            float phase = 0f, brown = 0f, peak = 0f;
            float brownAlpha = 1f - Mathf.Exp(-2f * Mathf.PI * 140f / SampleRate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                // 40 → 46 → 40 Hz over the loop: an exact loop-multiple sweep, so the loop point is inaudible.
                float frequency = 43f + 3f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);
                phase += 2f * Mathf.PI * frequency / SampleRate;
                float hum = Mathf.Sin(phase) + 0.35f * Mathf.Sin(2f * phase) + 0.15f * Mathf.Sin(3f * phase);
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                brown += brownAlpha * (white - brown);
                data[i] = 0.55f * hum + 2.2f * brown;
            }
            // Crossfade the overflow tail into the head and drop it, so the loop never clicks.
            float[] loop = NullSpace.Audio.SynthLoop.Trim(data, crossfade);
            foreach (float sample in loop) peak = Mathf.Max(peak, Mathf.Abs(sample));
            return Finish("RotateLoop_Synth", loop, peak);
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
