using UnityEngine;

namespace NullSpace.Rooms
{
    public enum SpatialCue
    {
        /// <summary>Source door picked.</summary>
        Select,
        /// <summary>Connection made: two rising tones over a soft swell.</summary>
        Connect,
        /// <summary>Request refused: short low buzz.</summary>
        Reject,
        /// <summary>Passing through a door, under the fade.</summary>
        Traverse,
        /// <summary>Puzzle solved: a slow rising major arpeggio.</summary>
        Complete,
        /// <summary>Reset Puzzle: a short falling pair.</summary>
        Reset
    }

    /// <summary>
    /// Placeholder CONNECT / traversal / puzzle sounds synthesised at startup (GDD 5.4 until recordings exist). Same idea as
    /// PlayerFootstepAudio and RoomRotationAudio: no audio assets, replace the clips later, keep the calls.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SpatialFeedbackAudio : MonoBehaviour
    {
        const int SampleRate = 44100;

        [SerializeField, Range(0f, 1f)] float volume = 0.6f;

        /// <summary>Number of cues played (for tests).</summary>
        public int PlayedCount { get; private set; }
        public SpatialCue LastCue { get; private set; }

        AudioSource m_Source;
        AudioClip[] m_Clips;

        void Awake()
        {
            m_Source = GetComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.spatialBlend = 0f;
            m_Clips = new[]
            {
                Tones("Cue_Select", 0.09f, new[] { 1320f }, 0.02f, 0f),
                Tones("Cue_Connect", 0.75f, new[] { 523f, 784f }, 0.28f, 0.35f),
                Tones("Cue_Reject", 0.22f, new[] { 110f, 116f }, 0.1f, 0f),
                Whoosh("Cue_Traverse", 0.35f),
                Tones("Cue_Complete", 2.6f, new[] { 392f, 523f, 659f, 784f }, 0.9f, 0.22f),
                Tones("Cue_Reset", 0.45f, new[] { 659f, 440f }, 0.12f, 0.12f),
            };
        }

        public void Play(SpatialCue cue)
        {
            m_Source.PlayOneShot(m_Clips[(int)cue], volume);
            PlayedCount++;
            LastCue = cue;
        }

        /// <summary>Tones start one after another every <paramref name="stagger"/> s (0 = together), each decaying.</summary>
        static AudioClip Tones(string name, float length, float[] frequencies, float decay, float stagger)
        {
            int count = Mathf.CeilToInt(length * SampleRate);
            var data = new float[count];
            float peak = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float sample = 0f;
                for (int k = 0; k < frequencies.Length; k++)
                {
                    float local = t - k * stagger;
                    if (local < 0f) continue;
                    float envelope = Mathf.Clamp01(local / 0.005f) * Mathf.Exp(-local / decay);
                    float f = frequencies[k];
                    sample += envelope * (Mathf.Sin(2f * Mathf.PI * f * local) + 0.3f * Mathf.Sin(4f * Mathf.PI * f * local));
                }
                data[i] = sample;
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }
            return Finish(name, data, peak);
        }

        static AudioClip Whoosh(string name, float length)
        {
            int count = Mathf.CeilToInt(length * SampleRate);
            var data = new float[count];
            var random = new System.Random(77);
            float low = 0f, peak = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float progress = t / length;
                // Band sweeps up then fades: air rushing past.
                float cutoff = Mathf.Lerp(300f, 2500f, progress);
                float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);
                low += alpha * ((float)(random.NextDouble() * 2.0 - 1.0) - low);
                data[i] = low * Mathf.Sin(progress * Mathf.PI);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            return Finish(name, data, peak);
        }

        static AudioClip Finish(string name, float[] data, float peak)
        {
            float normalize = peak > 0f ? 0.8f / peak : 1f;
            for (int i = 0; i < data.Length; i++) data[i] *= normalize;
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
