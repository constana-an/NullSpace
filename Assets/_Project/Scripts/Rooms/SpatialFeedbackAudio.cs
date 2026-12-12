using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    public enum SpatialCue
    {
        /// <summary>Source door picked (S8C: Kenney select_001).</summary>
        Select,
        /// <summary>Connection made (S8C: Kenney forceField resonance over the synth rising swell).</summary>
        Connect,
        /// <summary>Request refused (S8C: Kenney error_001).</summary>
        Reject,
        /// <summary>Passing through a door: three phases — start, under the fade, on arrival (S8C contract §3).</summary>
        Traverse,
        /// <summary>Puzzle solved: a slow rising major arpeggio (synthesised; no SoundId).</summary>
        Complete,
        /// <summary>Reset Puzzle: a short falling pair (synthesised; no SoundId).</summary>
        Reset,
        /// <summary>S8C, appended at the end per the contract: an old partner sealed — Kenney doorClose.</summary>
        Seal
    }

    /// <summary>
    /// CONNECT / traversal / puzzle feedback (S8C: CC0 first, synth fallback). Bank ids go through
    /// <see cref="SoundPlayer"/> with the original startup-synthesised clips as fallbacks, so a missing bank behaves
    /// exactly like the old placeholder audio. Traversal is one cue call from the controller but three feedback
    /// phases that follow the controller's real transition (scaled time, so a pause holds them): the start when the
    /// fade-out begins, the pass once the screen is half dark, the arrive on the black frame where the player is
    /// placed and the fade-in starts (<see cref="DoorTraversalController.Traversed"/>). Always in that order; a
    /// transition that ends without arriving (controller disabled, Reset Puzzle, this component disabled) drops the
    /// pending phases.
    /// A successful connect that seals old partners (replace semantics) plays the seal sound through the
    /// <see cref="ConnectController.Connected"/> event — without changing <see cref="LastCue"/>, which stays
    /// <see cref="SpatialCue.Connect"/> for the existing tests.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SpatialFeedbackAudio : MonoBehaviour
    {
        const int SampleRate = 44100;
        const float TraversePassAlpha = 0.5f; // the pass plays once the traversal cover (veil) is half closed

        enum TraversePhase { None, Started, Passed }

        [SerializeField, Range(0f, 1f)] float volume = 0.6f;

        /// <summary>Number of cues played (for tests).</summary>
        public int PlayedCount { get; private set; }
        public SpatialCue LastCue { get; private set; }

        AudioSource m_Source;
        AudioClip[] m_Clips;
        AudioClip m_SealClip, m_PassClip, m_ArriveClip; // fallbacks built on first need
        AudioClip m_FoldClip, m_UnfoldClip, m_CutClip;
        AudioSource m_PaperReturn;
        AudioClip m_MonumentPassClip, m_MonumentConnectClip, m_MonumentCompleteDayClip, m_MonumentCompleteNightClip;
        ConnectController m_Connect;
        DoorTraversalController m_Traversal;
        PuzzleDirector m_Puzzle;
        TraversePhase m_Phase;
        bool m_IsMonument;

        void Awake()
        {
            m_Source = GetComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.spatialBlend = 0f;
            AudioBus.Register(m_Source, AudioBusId.Sfx, volume);
            m_Clips = SharedCues();
        }

        // V12 (01): the six cues are deterministic syntheses (fixed tones, fixed whoosh seed), so they are made once
        // per process and shared by every level instead of being rebuilt on each scene activation (~25 ms of the
        // snow inn's first frame). They survive scene switches (no Destroy, DontUnloadUnusedAsset).
        static AudioClip[] s_SharedCues;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSharedCues() => s_SharedCues = null;

        static AudioClip[] SharedCues()
        {
            if (s_SharedCues != null && System.Array.TrueForAll(s_SharedCues, c => c != null)) return s_SharedCues;
            s_SharedCues = new[]
            {
                Tones("Cue_Select", 0.09f, new[] { 1320f }, 0.02f, 0f),
                Tones("Cue_Connect", 0.75f, new[] { 523f, 784f }, 0.28f, 0.35f),
                Tones("Cue_Reject", 0.22f, new[] { 110f, 116f }, 0.1f, 0f),
                Whoosh("Cue_Traverse", 0.35f),
                Tones("Cue_Complete", 2.6f, new[] { 392f, 523f, 659f, 784f }, 0.9f, 0.22f),
                Tones("Cue_Reset", 0.45f, new[] { 659f, 440f }, 0.12f, 0.12f),
            };
            foreach (AudioClip clip in s_SharedCues) clip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return s_SharedCues;
        }

        void Start()
        {
            LevelInfo info = LevelInfo.Find();
            m_IsMonument = info != null && info.LevelId == "Level_C5_Monument";
            m_Connect = FindAnyObjectByType<ConnectController>();
            if (m_Connect != null) m_Connect.Connected += OnConnectFinished;
            m_Traversal = FindAnyObjectByType<DoorTraversalController>();
            if (m_Traversal != null) m_Traversal.Traversed += OnTraversed;
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (m_Puzzle != null)
            {
                m_Puzzle.PuzzleReset += CancelTraverse;
                m_Puzzle.ZoneReset += OnZoneReset;
                m_Puzzle.ReturnedToExplore += OnZoneReset; // post-game return: the player jumped
            }
        }

        void OnDisable() => CancelTraverse();

        void OnDestroy()
        {
            if (m_Connect != null) m_Connect.Connected -= OnConnectFinished;
            if (m_Traversal != null) m_Traversal.Traversed -= OnTraversed;
            if (m_Puzzle != null)
            {
                m_Puzzle.PuzzleReset -= CancelTraverse;
                m_Puzzle.ZoneReset -= OnZoneReset;
                m_Puzzle.ReturnedToExplore -= OnZoneReset; // post-game return: the player jumped
            }
            AudioBus.Unregister(m_Source);
            if (m_PaperReturn != null)
            {
                AudioBus.Unregister(m_PaperReturn);
                Destroy(m_PaperReturn);
            }
            // m_Clips are the shared cues (SharedCues): kept for the next level.
            foreach (AudioClip clip in new[] { m_SealClip, m_PassClip, m_ArriveClip, m_FoldClip, m_UnfoldClip, m_CutClip,
                         m_MonumentPassClip, m_MonumentConnectClip, m_MonumentCompleteDayClip, m_MonumentCompleteNightClip })
                if (clip != null) Destroy(clip);
        }

        void CancelTraverse() => m_Phase = TraversePhase.None;
        void OnZoneReset(string _) => CancelTraverse();

        void OnConnectFinished(ConnectResult result)
        {
            // Replace semantics: an old partner left without a connection seals — the muffled doorClose under the
            // commit resonance. Kept off Play() so LastCue stays Connect (existing PlayMode tests assert it).
            if (result == null || result.NewlySealed == null || result.NewlySealed.Count == 0) return;
            PlaySeal();
        }

        void PlaySeal()
        {
            if (m_IsMonument)
            {
                SoundPlayer.Play2D(SoundId.MonumentStone, 0.52f, Random.Range(0.75f, 0.82f), AudioBusId.Sfx,
                    () => m_SealClip != null ? m_SealClip
                        : m_SealClip = SynthTones.Knock("Cue_Seal", 0.3f, 90f, 0.08f, 700f, 0.03f, 0.5f, 4401));
                return;
            }
            SoundPlayer.Play2D(SoundId.ConnectSeal, 0.75f, Random.Range(0.96f, 1.04f), AudioBusId.Sfx,
                () => m_SealClip != null ? m_SealClip
                    : m_SealClip = SynthTones.Knock("Cue_Seal", 0.3f, 90f, 0.08f, 700f, 0.03f, 0.5f, 4401));
        }

        // S11 loudness pass: the pass clip (forceField, ~0.6 RMS) sat ~9 dB above the start / arrive clips (~0.2 RMS).
        void PlayTraversePhase(SoundId id) =>
            SoundPlayer.Play2D(id, id == SoundId.TraversePass ? 0.3f : 0.7f, Random.Range(0.97f, 1.03f), AudioBusId.Sfx, id switch
            {
                SoundId.TraverseStart => () => m_Clips[(int)SpatialCue.Traverse], // the original whoosh
                SoundId.TraversePass => () => m_PassClip != null ? m_PassClip
                    : m_PassClip = Tones("Cue_TraversePass", 0.25f, new[] { 196f }, 0.08f, 0f),
                _ => () => m_ArriveClip != null ? m_ArriveClip
                    : m_ArriveClip = Tones("Cue_TraverseArrive", 0.3f, new[] { 392f, 523f }, 0.09f, 0.05f),
            });

        /// <summary>The black frame: the player is placed and the fade-in starts — the pass (if a long frame
        /// skipped it) then the arrive, in that order.</summary>
        void OnTraversed(string source, string target, TraversalResult result)
        {
            if (m_Phase == TraversePhase.None) return; // seamless self-loop jumps have no traversal cue
            // Not arrivals: Reset Puzzle finishing a transition, or the controller finishing it from its OnDisable
            // (it is already reported disabled while that callback runs).
            if ((m_Puzzle != null && m_Puzzle.State == PuzzleState.Resetting)
                || (m_Traversal != null && !m_Traversal.isActiveAndEnabled))
            {
                CancelTraverse();
                return;
            }
            if (m_Phase == TraversePhase.Started) PlayTraversePhase(SoundId.TraversePass);
            PlayTraversePhase(SoundId.TraverseArrive);
            m_Phase = TraversePhase.None;
        }

        /// <summary>
        /// Step 1: a seamless (same-frame, no veil) door crossing — the bank's traverse pass alone, softer than in the
        /// three-phase transition, no start whoosh or arrival chime. Leaves the transition phase untouched.
        /// </summary>
        public void PlaySeamlessPass()
        {
            PlayedCount++;
            LastCue = SpatialCue.Traverse;
            if (m_IsMonument)
            {
                if (m_MonumentPassClip == null) m_MonumentPassClip = MonumentArchPass();
                m_Source.pitch = Random.Range(0.96f, 1.04f);
                m_Source.PlayOneShot(m_MonumentPassClip, 0.24f);
                SoundPlayer.LogPlay(SoundId.TraversePass, "synth_monument", AudioBusId.Sfx);
                return;
            }
            SoundPlayer.Play2D(SoundId.TraversePass, 0.22f, Random.Range(0.97f, 1.03f), AudioBusId.Sfx,
                () => m_PassClip != null ? m_PassClip
                    : m_PassClip = Tones("Cue_TraversePass", 0.25f, new[] { 196f }, 0.08f, 0f));
        }

        public void PlayCut()
        {
            if (m_CutClip == null)
            {
                int count = Mathf.CeilToInt(0.6f * SampleRate);
                var samples = new float[count];
                var random = new System.Random(403);
                float low = 0f, peak = 0f;
                for (int i = 0; i < count; i++)
                {
                    float p = i / (float)count;
                    float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                    low += 0.12f * (noise - low);
                    float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(p * Mathf.PI * 8f)), 3f);
                    samples[i] = (noise - low) * pulse * (1f - p);
                    peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
                }
                m_CutClip = Finish("Cue_Cut", samples, peak);
            }
            m_Source.PlayOneShot(m_CutClip, 0.3f);
        }

        public void PlayFold()
        {
            if (m_FoldClip == null) m_FoldClip = PaperSwish("Cue_Fold", false);
            m_Source.PlayOneShot(m_FoldClip, 0.35f);
        }

        // Pan only the distant leaf. The common source may already be playing the near fold or a door cue.
        public void PlayFoldTarget(float direction)
        {
            if (!m_PaperReturn)
            {
                m_PaperReturn = gameObject.AddComponent<AudioSource>();
                m_PaperReturn.playOnAwake = false;
                m_PaperReturn.pitch = 1.24f;
                AudioBus.Register(m_PaperReturn, AudioBusId.Sfx, volume);
            }
            m_PaperReturn.panStereo = Mathf.Clamp(direction, -1f, 1f) * .78f;
            if (m_FoldClip == null) m_FoldClip = PaperSwish("Cue_Fold", false);
            m_PaperReturn.PlayOneShot(m_FoldClip, .19f);
        }

        public void PlayUnfold()
        {
            if (m_UnfoldClip == null) m_UnfoldClip = PaperSwish("Cue_Unfold", true);
            m_Source.PlayOneShot(m_UnfoldClip, 0.25f);
        }

        static AudioClip PaperSwish(string name, bool reverse)
        {
            int count = Mathf.CeilToInt(0.4f * SampleRate);
            var data = new float[count];
            var random = new System.Random(303);
            float low = 0f, peak = 0f;
            for (int i = 0; i < count; i++)
            {
                float progress = i / (float)count;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                low += 0.18f * (noise - low);
                float envelope = Mathf.Pow(Mathf.Sin(progress * Mathf.PI), 2f);
                float grain = 0.7f + 0.3f * Mathf.Sin(i * 0.009f);
                float sample = (noise - low) * envelope * grain;
                data[reverse ? count - 1 - i : i] = sample;
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }
            return Finish(name, data, peak);
        }

        public void Play(SpatialCue cue)
        {
            PlayedCount++;
            LastCue = cue;
            switch (cue)
            {
                case SpatialCue.Select:
                    SoundPlayer.Play2D(SoundId.ConnectSelect, 0.7f, Random.Range(0.97f, 1.03f), AudioBusId.Sfx,
                        () => m_Clips[(int)SpatialCue.Select]);
                    break;
                case SpatialCue.Connect:
                    if (m_IsMonument)
                    {
                        SoundPlayer.Play2D(SoundId.MonumentStone, 0.32f, 0.85f, AudioBusId.Sfx);
                        if (m_MonumentConnectClip == null) m_MonumentConnectClip = Tones("Cue_MonumentConnect", 0.9f, new[] { 220f, 329.63f }, 0.34f, 0.18f);
                        m_Source.pitch = 1f;
                        m_Source.PlayOneShot(m_MonumentConnectClip, 0.45f);
                        break;
                    }
                    // The bank forceField resonance layers over the existing synth rising swell (contract §2).
                    // S11 loudness pass: forceField is ~0.6 RMS (3× the other cues' clips); 0.45 keeps it the
                    // loudest feedback cue by ~4 dB instead of ~10 dB.
                    SoundPlayer.Play2D(SoundId.ConnectCommit, 0.45f, 1f, AudioBusId.Sfx);
                    m_Source.PlayOneShot(m_Clips[(int)SpatialCue.Connect], 0.5f);
                    break;
                case SpatialCue.Reject:
                    SoundPlayer.Play2D(SoundId.Reject, 0.7f, 1f, AudioBusId.Sfx,
                        () => m_Clips[(int)SpatialCue.Reject]);
                    break;
                case SpatialCue.Traverse:
                    PlayTraversePhase(SoundId.TraverseStart);
                    m_Phase = TraversePhase.Started;
                    break;
                case SpatialCue.Seal:
                    PlaySeal();
                    break;
                case SpatialCue.Complete:
                    if (m_IsMonument)
                    {
                        bool night = LevelTime.LevelCurrent == TimeOfDay.Night;
                        SoundPlayer.Play2D(SoundId.MonumentBell, 0.48f, night ? 0.74f : 0.80f, AudioBusId.Sfx);
                        AudioClip completeClip = night
                            ? (m_MonumentCompleteNightClip != null ? m_MonumentCompleteNightClip
                                : m_MonumentCompleteNightClip = Tones("Cue_MonumentCompleteNight", 2.8f, new[] { 110.00f, 164.81f, 220.00f }, 1.2f, 0.22f))
                            : (m_MonumentCompleteDayClip != null ? m_MonumentCompleteDayClip
                                : m_MonumentCompleteDayClip = Tones("Cue_MonumentCompleteDay", 2.8f, new[] { 146.83f, 220.00f, 293.66f }, 1.2f, 0.22f));
                        m_Source.pitch = 1f;
                        m_Source.PlayOneShot(completeClip, 0.52f);
                        break;
                    }
                    m_Source.PlayOneShot(m_Clips[(int)cue], 1f);
                    break;
                default: // Reset stays synthesised (the SoundId table has no entry for it).
                    m_Source.PlayOneShot(m_Clips[(int)cue], 1f);
                    break;
            }
        }

        void Update()
        {
            if (m_Phase == TraversePhase.None) return;
            if (m_Traversal == null || !m_Traversal.isActiveAndEnabled || !m_Traversal.IsTransitioning)
            {
                // The transition ended without the black-frame arrival (controller disabled / reset): drop it. A
                // normal arrival clears the phase in OnTraversed before the controller leaves Transitioning.
                CancelTraverse();
                return;
            }
            // Step 1: incompatible crossings cover with the membrane-coloured veil instead of the black fade.
            if (m_Phase == TraversePhase.Started && Mathf.Max(m_Traversal.FadeAlpha, m_Traversal.VeilAlpha) >= TraversePassAlpha)
            {
                PlayTraversePhase(SoundId.TraversePass);
                m_Phase = TraversePhase.Passed;
            }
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

        static AudioClip MonumentArchPass()
        {
            const float length = 0.28f;
            int count = Mathf.CeilToInt(length * SampleRate);
            var data = new float[count];
            var random = new System.Random(5211);
            float brown = 0f, low = 0f, peak = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / length;
                float env = Mathf.Sin(u * Mathf.PI);
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                brown += 0.03f * (white - brown);
                float cutoff = Mathf.Lerp(260f, 540f, env);
                float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);
                low += alpha * (brown - low);
                float body = 0.14f * Mathf.Sin(2f * Mathf.PI * 68f * t) * Mathf.Exp(-t / 0.09f);
                data[i] = env * (low * 4.5f + body);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            return Finish("Cue_MonumentPass", data, peak);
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
