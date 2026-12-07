using System;
using UnityEngine;

namespace NullSpace.Audio
{
    /// <summary>
    /// Two looping bed decks with an equal-power crossfade and a slewed low-pass (chapter 4's original deck law, also
    /// used by the ch1–3 and ch5–6 directors). <see cref="Tick"/> starts deck A with <c>initial()</c> on first use.
    /// </summary>
    public sealed class ChamberDecks
    {
        readonly AudioSource m_A, m_B;
        readonly AudioLowPassFilter m_FilterA, m_FilterB;
        bool m_AIsPrimary = true;
        float m_Blend = 1f;
        AudioClip m_PendingClip;

        public ChamberDecks(Transform parent, string prefix, float cutoff, int priority = ChamberEngine.BedPriority)
        {
            m_A = ChamberEngine.CreateStereo(parent, prefix + "A", true, cutoff, out m_FilterA, priority);
            m_B = ChamberEngine.CreateStereo(parent, prefix + "B", true, cutoff, out m_FilterB, priority);
        }

        public AudioSource A => m_A;
        public AudioSource B => m_B;
        public float Blend => m_Blend;
        public AudioSource Primary => m_AIsPrimary ? m_A : m_B;
        public AudioSource Secondary => m_AIsPrimary ? m_B : m_A;
        public bool HasPendingCrossfade => m_PendingClip != null;

        /// <summary>
        /// Crossfade cleanly to <paramref name="clip"/> without jumping either deck's volume:
        /// returning to the deck still fading out continues from <c>1 - m_Blend</c>; switching to a third
        /// clip while both decks are audible lets the quieter deck finish fading to 0 first before swapping.
        /// </summary>
        public void Crossfade(AudioClip clip)
        {
            if (clip == null) return;
            AudioSource primary = Primary;
            AudioSource idle = Secondary;

            if (primary.clip == null)
            {
                primary.clip = clip;
                primary.time = 0f;
                primary.Play();
                m_Blend = 1f;
                m_PendingClip = null;
                return;
            }
            if (primary.clip == clip)
            {
                m_PendingClip = null;
                if (!primary.isPlaying) primary.Play();
                return;
            }
            if (idle.clip == clip)
            {
                m_PendingClip = null;
                if (m_Blend >= 0.999f)
                {
                    idle.time = 0f;
                    if (!idle.isPlaying) idle.Play();
                    m_AIsPrimary = !m_AIsPrimary;
                    m_Blend = 0f;
                }
                else
                {
                    if (!idle.isPlaying) idle.Play();
                    m_AIsPrimary = !m_AIsPrimary;
                    m_Blend = 1f - m_Blend;
                }
                return;
            }

            // Switching to a third clip: if the idle deck is silent we can swap right away; otherwise fade the
            // quieter of the two decks smoothly down to 0 first so neither clip ever cuts or jumps in mid-air.
            if (m_Blend >= 0.999f)
            {
                m_PendingClip = null;
                idle.Stop();
                idle.clip = clip;
                idle.time = 0f;
                idle.Play();
                m_AIsPrimary = !m_AIsPrimary;
                m_Blend = 0f;
                return;
            }
            if (m_Blend < 0.5f)
            {
                m_AIsPrimary = !m_AIsPrimary;
                m_Blend = 1f - m_Blend;
            }
            m_PendingClip = clip;
        }

        public void Tick(float dt, float gain, float cutoff, float crossfadeSeconds, Func<AudioClip> initial,
            float cutoffSlew = 800f, float pitch = 1f)
        {
            dt = AudioClock.Clamp(dt);
            if (m_A.clip == null && initial != null)
            {
                AudioClip init = initial();
                if (init != null)
                {
                    m_A.clip = init;
                    m_A.Play();
                }
            }
            if (m_A.clip == null) return;

            m_Blend = Mathf.MoveTowards(m_Blend, 1f, dt / Mathf.Max(0.01f, crossfadeSeconds));
            if (m_Blend >= 0.999f)
            {
                AudioSource idle = Secondary;
                if (m_PendingClip != null)
                {
                    AudioClip next = m_PendingClip;
                    m_PendingClip = null;
                    idle.Stop();
                    idle.clip = next;
                    idle.time = 0f;
                    idle.Play();
                    m_AIsPrimary = !m_AIsPrimary;
                    m_Blend = 0f;
                }
                else if (idle.isPlaying)
                {
                    idle.Stop();
                }
            }

            float primaryW = Mathf.Sin(m_Blend * Mathf.PI * 0.5f);
            float secondaryW = Mathf.Cos(m_Blend * Mathf.PI * 0.5f);
            m_A.volume = (m_AIsPrimary ? primaryW : secondaryW) * gain;
            m_B.volume = (m_AIsPrimary ? secondaryW : primaryW) * gain;
            m_A.pitch = pitch;
            m_B.pitch = pitch;
            if (m_FilterA != null) m_FilterA.cutoffFrequency = Mathf.MoveTowards(m_FilterA.cutoffFrequency, cutoff, dt * cutoffSlew);
            if (m_FilterB != null) m_FilterB.cutoffFrequency = Mathf.MoveTowards(m_FilterB.cutoffFrequency, cutoff, dt * cutoffSlew);
        }

        public void SetPaused(bool paused)
        {
            ChamberEngine.TogglePause(m_A, paused);
            ChamberEngine.TogglePause(m_B, paused);
        }
    }
}
