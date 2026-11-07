using NullSpace.Audio;
using UnityEngine;

namespace NullSpace.Player
{
    /// <summary>
    /// Footstep and landing sounds (GDD 5.4, S8C: CC0-first). Each trigger prefers the Kenney clips in
    /// <see cref="SoundBank"/> (footstep_concrete variants / impactSoft_heavy, volume following the impact speed)
    /// routed through <see cref="SoundPlayer"/>; when the bank has no usable clip the original synthesised scuff +
    /// thump is SoundPlayer's fallback (same pool, counters, LastId and [Audio] log), so behaviour without assets is
    /// unchanged. The synth clips are only built if a fallback is ever needed.
    /// Footfalls come from <see cref="PlayerViewMotion.Footstep"/> so sound and head bob stay in sync.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class PlayerFootstepAudio : MonoBehaviour
    {
        const int SampleRate = 44100;
        const int FootstepVariants = 4;
        const float MinLandingSpeed = 1.5f;
        const float LandSoftBankTrim = 0.6f;

        [SerializeField] PlayerTuning tuning;
        [SerializeField] PlayerMotor motor;
        [SerializeField] PlayerViewMotion viewMotion;

        public PlayerTuning Tuning { get => tuning; set => tuning = value; }
        public PlayerMotor Motor { get => motor; set => motor = value; }
        public PlayerViewMotion ViewMotion { get => viewMotion; set => viewMotion = value; }

        /// <summary>Number of sounds triggered (for tests).</summary>
        public int PlayedCount { get; private set; }

        AudioSource m_Source;
        AudioClip[] m_Steps;   // synth fallbacks, built on first need
        AudioClip m_Land;
        int m_LastVariant = -1;

        void Awake()
        {
            m_Source = GetComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.spatialBlend = 0f;
            AudioBus.Register(m_Source, AudioBusId.Sfx, 1f); // AudioBus owns the source volume
        }

        void OnDestroy()
        {
            AudioBus.Unregister(m_Source);
            if (m_Steps != null)
                foreach (AudioClip clip in m_Steps) if (clip != null) Destroy(clip);
            if (m_Land != null) Destroy(m_Land);
        }

        void EnsureSynth()
        {
            if (m_Steps != null) return;
            var random = new System.Random(1234);
            m_Steps = new AudioClip[FootstepVariants];
            for (int i = 0; i < FootstepVariants; i++)
                m_Steps[i] = Synthesize($"Footstep_{i}", 0.11f, 0.028f, 900f + 150f * i, 85f, 0.45f, random);
            m_Land = Synthesize("Landing", 0.22f, 0.06f, 700f, 65f, 0.8f, random);
        }

        void OnEnable()
        {
            viewMotion.Footstep += OnFootstep;
            motor.Landed += OnLanded;
        }

        void OnDisable()
        {
            viewMotion.Footstep -= OnFootstep;
            motor.Landed -= OnLanded;
        }

        void OnFootstep()
        {
            int variant = Random.Range(0, FootstepVariants - 1);
            if (variant >= m_LastVariant) variant++; // never the same clip twice in a row
            m_LastVariant = variant;
            float speedWeight = Mathf.Clamp01(motor.Velocity.magnitude / Mathf.Max(0.01f, tuning.walkSpeed));
            float volume = tuning.footstepVolume * Mathf.Lerp(0.6f, 1f, speedWeight);
            // S8C mapping: footstep_concrete_000–004 with ±5 % volume / pitch wobble.
            float pitch = Random.Range(0.95f, 1.05f);
            SoundPlayer.Play2D(SoundId.FootstepConcrete, volume * Random.Range(0.95f, 1.05f), pitch, AudioBusId.Sfx,
                () => { EnsureSynth(); return m_Steps[variant]; });
            PlayedCount++;
        }

        void OnLanded(float impactSpeed)
        {
            if (impactSpeed < MinLandingSpeed) return;
            float strength = Mathf.InverseLerp(MinLandingSpeed, 9f, impactSpeed);
            float volume = tuning.landingVolume * Mathf.Lerp(0.5f, 1f, strength);
            float pitch = Random.Range(0.95f, 1.05f);
            // S8C mapping: impactSoft_heavy, loudness following the impact speed.
            // S11 loudness pass: impactSoft_heavy is ~4× the footstep clips' RMS; trim the bank clip (not the synth,
            // which was balanced against the synth steps) so a landing sits ~10 dB over a step, not ~15.
            if (SoundBank.HasClips(SoundId.LandSoft)) volume *= LandSoftBankTrim;
            SoundPlayer.Play2D(SoundId.LandSoft, volume, pitch, AudioBusId.Sfx, () => { EnsureSynth(); return m_Land; });
            PlayedCount++;
        }

        /// <param name="decay">Time constant of the noise envelope (s).</param>
        /// <param name="cutoff">One-pole low-pass cutoff for the scuff (Hz).</param>
        /// <param name="thumpHz">Frequency of the low body thump.</param>
        /// <param name="thumpMix">0..1 share of the thump in the mix.</param>
        static AudioClip Synthesize(string name, float length, float decay, float cutoff, float thumpHz, float thumpMix,
            System.Random random)
        {
            int count = Mathf.CeilToInt(length * SampleRate);
            var data = new float[count];
            float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);
            float lowPassed = 0f, peak = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.003f);
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                lowPassed += alpha * (noise - lowPassed);
                float scuff = lowPassed * Mathf.Exp(-t / decay);
                float thump = Mathf.Sin(2f * Mathf.PI * thumpHz * t) * Mathf.Exp(-t / (decay * 1.6f));
                data[i] = attack * Mathf.Lerp(scuff, thump, thumpMix);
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
