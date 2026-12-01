using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Props;
using NullSpace.Rendering;
using NullSpace.UI;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 4 optional "After School Memories" tracker: notices when the player engages with the school's lived-in
    /// details (501 chalk, N302 specimen cabinet, BR3 window, 504 cassette tape, T5 washroom tap, playground football
    /// goal), rewarding each discovery with a quiet localized toast and chime (and a celebration when all 6 are found).
    /// Also announces football goals scored in the yard. Pure feedback, never blocks or alters puzzle state.
    /// </summary>
    public sealed class SchoolMemoryTracker : MonoBehaviour
    {
        public const int TotalMemories = 6;

        readonly HashSet<string> m_Found = new HashSet<string>();
        HUDController m_Hud;
        PuzzleDirector m_Puzzle;
        SchoolChalkboard m_Chalk;
        SchoolCabinetDoor m_Cabinet;
        SchoolWindowSash m_Window;
        SchoolTapeRecorder m_Recorder;
        SchoolTap m_Tap;
        SchoolGoalNet[] m_Nets;
        int m_KnownCatches;
        float m_ScanTimer;
        AudioSource m_Audio;
        AudioClip m_ChimeClip;

        public int FoundCount => m_Found.Count;

        void Start()
        {
            m_Hud = FindAnyObjectByType<HUDController>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (m_Puzzle != null) m_Puzzle.PuzzleReset += OnPuzzleReset;
            ResolveProps();
            m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = 0f;
            AudioBus.Register(m_Audio, AudioBusId.Sfx, 0.35f);
        }

        void OnDestroy()
        {
            if (m_Puzzle != null) m_Puzzle.PuzzleReset -= OnPuzzleReset;
            if (m_Audio != null) AudioBus.Unregister(m_Audio);
            if (m_ChimeClip != null) Destroy(m_ChimeClip);
        }

        void OnPuzzleReset()
        {
            m_Found.Clear();
            m_KnownCatches = 0;
        }

        void ResolveProps()
        {
            m_Chalk = SchoolProp.Find<SchoolChalkboard>("Room_501");
            m_Cabinet = SchoolProp.Find<SchoolCabinetDoor>("Room_N302");
            m_Window = SchoolProp.Find<SchoolWindowSash>("Room_BR3");
            m_Recorder = SchoolProp.Find<SchoolTapeRecorder>("Room_504");
            m_Tap = SchoolProp.Find<SchoolTap>("Room_T5");
            m_Nets = FindObjectsByType<SchoolGoalNet>(FindObjectsSortMode.None);
        }

        void Update()
        {
            m_ScanTimer -= Time.deltaTime;
            if (m_ScanTimer > 0f) return;
            m_ScanTimer = 0.2f;

            if (m_Chalk != null && m_Chalk.DabCount > 0) Discover("chalk", "school.memory.chalk");
            if (m_Cabinet != null && m_Cabinet.IsOpen) Discover("specimen", "school.memory.specimen");
            if (m_Window != null && m_Window.IsOpen) Discover("window", "school.memory.window");
            if (m_Recorder != null && m_Recorder.IsPlaying) Discover("recorder", "school.memory.recorder");
            if (m_Tap != null && m_Tap.IsRunning) Discover("tap", "school.memory.tap");

            if (m_Nets != null && m_Nets.Length > 0)
            {
                int total = 0;
                for (int i = 0; i < m_Nets.Length; i++)
                    if (m_Nets[i] != null) total += m_Nets[i].Catches;
                if (total > m_KnownCatches)
                {
                    m_KnownCatches = total;
                    if (!Discover("goal", "school.memory.goal"))
                    {
                        int goalNum = total; m_Hud?.ShowInfoToast(() => UiText.Get("school.yard.goal", goalNum), 2.5f);
                        PlayChime(1.18f);
                    }
                }
            }
        }

        bool Discover(string id, string labelKey)
        {
            if (!m_Found.Add(id)) return false;
            int count = m_Found.Count;
            if (count >= TotalMemories)
            {
                m_Hud?.ShowInfoToast(() => UiText.Get("school.memory.complete", TotalMemories), 4.0f);
                PlayChime(1.33f);
            }
            else
            {
                string k = labelKey; int c = count; m_Hud?.ShowInfoToast(() => UiText.Get("school.memory.found", UiText.Get(k), c, TotalMemories), 3.0f);
                PlayChime(0.95f + count * 0.05f);
            }
            return true;
        }

        void PlayChime(float pitch)
        {
            if (m_Audio == null) return;
            AudioClip clip = SoundBank.Pick(SoundId.MonumentStar);
            if (clip == null)
            {
                if (m_ChimeClip == null) m_ChimeClip = SynthNote();
                clip = m_ChimeClip;
            }
            m_Audio.pitch = pitch;
            m_Audio.PlayOneShot(clip, 1f);
        }

        static AudioClip SynthNote()
        {
            const int rate = 44100;
            const float secs = 1.1f;
            int n = Mathf.CeilToInt(secs * rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-t / 0.38f);
                d[i] = env * (0.7f * Mathf.Sin(2f * Mathf.PI * 587.33f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 1174.66f * t)) * 0.7f;
            }
            var clip = AudioClip.Create("MemoryChime", n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
