using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Audio
{
    /// <summary>
    /// S8C pooled sound player (contract §5): one DontDestroyOnLoad scene object created at load, so it exists in
    /// every scene including the main menu and never duplicates. Every clip playback goes through here; owners pass
    /// their synthesised fallback for ids the <see cref="SoundBank"/> has no clip for, keeping the old synth sound
    /// as the default behaviour without assets. One-shot pool steals the oldest playing source when full; looping
    /// (<see cref="Loop"/>) get dedicated sources, with an optional two-source triangle crossfade that masks the
    /// click at the loop boundary of the Kenney engine clips (verified non-seamless).
    ///
    /// Pooled sources are registered to the <see cref="AudioBus"/> per play, so AudioBus owns their volume; loop
    /// sources re-register on every gain change. The full one-shot pool, the loop-source cache and every bank clip
    /// are created at startup (see Prewarm), so playback never pays a synchronous load or AddComponent mid-frame.
    /// Nothing here throws without an audio device (batch mode, tests).
    /// </summary>
    public sealed class SoundPlayer : MonoBehaviour
    {
        public const int PoolSize = 16;
        const string ObjectName = "SoundPlayer";

        /// <summary>Number of clip playbacks started (tests).</summary>
        public static int PlayedCount { get; private set; }
        /// <summary>The last <see cref="SoundId"/> played (tests).</summary>
        public static SoundId LastId { get; private set; }

        static SoundPlayer s_Instance;

        readonly List<AudioSource> m_Pool = new List<AudioSource>();
        readonly Dictionary<AudioSource, float> m_StartedAt = new Dictionary<AudioSource, float>();
        readonly List<Loop> m_Loops = new List<Loop>();
        readonly List<AudioSource> m_FreeLoopSources = new List<AudioSource>();

        public static SoundPlayer Instance => s_Instance != null ? s_Instance : Create();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap() => _ = Instance; // exists before the first frame of every scene, including MainMenu

        static SoundPlayer Create()
        {
            var go = new GameObject(ObjectName);
            s_Instance = go.AddComponent<SoundPlayer>();
            s_Instance.Prewarm();
            DontDestroyOnLoad(go);
            return s_Instance;
        }

        // All sources and bank clips exist before the first frame, so no play ever pays a synchronous load or an
        // AddComponent mid-frame: a one-shot never blocks on pool growth and the Kenney clips are already loaded.
        void Prewarm()
        {
            for (int i = 0; i < PoolSize; i++)
                m_Pool.Add(NewPoolSource());
            const int preallocatedLoopSources = 8;
            for (int i = 0; i < preallocatedLoopSources; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.priority = ChamberEngine.SfxPriority;
                m_FreeLoopSources.Add(source);
            }
            SoundBank.Prewarm();
        }

        /// <summary>
        /// One child object per one-shot slot: a 3D play moves only its own slot, never the other sounds still
        /// ringing (all slots on one transform would drag every playing source to the newest position).
        /// </summary>
        AudioSource NewPoolSource()
        {
            var go = new GameObject("OneShot_" + m_Pool.Count);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.priority = ChamberEngine.SfxPriority;
            return source;
        }

        void OnDestroy()
        {
            // Invalidate every handle still held by an owner, so a later SetGain / Stop is a no-op, not a write to
            // a destroyed source.
            for (int i = m_Loops.Count - 1; i >= 0; i--)
                m_Loops[i]?.Invalidate();
            m_Loops.Clear();
            if (s_Instance == this) s_Instance = null;
        }

        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Owners stop their loops in OnDisable; this is the safety net for any loop left playing across a load.
            for (int i = m_Loops.Count - 1; i >= 0; i--)
                if (m_Loops[i] != null) m_Loops[i].Stop(0.1f);
        }

        // --- One-shots -----------------------------------------------------------------------------------------

        /// <summary>Pooled 3D playback (spatialBlend 0.6) at <paramref name="pos"/>; null when the id has no clip.</summary>
        public static AudioSource PlayAt(SoundId id, Vector3 pos, float volume = 1f, float pitch = 1f,
            AudioBusId bus = AudioBusId.Sfx) => Play(id, pos, true, volume, pitch, bus, null);

        /// <summary>PlayAt with a synthesised fallback: used when the bank has no usable clip for the id.</summary>
        public static AudioSource PlayAt(SoundId id, Vector3 pos, float volume, float pitch,
            AudioBusId bus, Func<AudioClip> synthFallback) => Play(id, pos, true, volume, pitch, bus, synthFallback);

        /// <summary>Pooled 2D playback (menus, player-local sounds); null when the id has no clip and no fallback.</summary>
        public static AudioSource Play2D(SoundId id, float volume = 1f, float pitch = 1f,
            AudioBusId bus = AudioBusId.Sfx) => Play(id, Vector3.zero, false, volume, pitch, bus, null);

        /// <summary>Play2D with a synthesised fallback: used when the bank has no usable clip for the id.</summary>
        public static AudioSource Play2D(SoundId id, float volume, float pitch,
            AudioBusId bus, Func<AudioClip> synthFallback) => Play(id, Vector3.zero, false, volume, pitch, bus, synthFallback);

        static AudioSource Play(SoundId id, Vector3 pos, bool spatial,
            float volume, float pitch, AudioBusId bus, Func<AudioClip> synthFallback)
        {
            if (volume <= 0f) return null;
            AudioClip clip = SoundBank.Pick(id);
            bool synth = clip == null;
            if (synth)
            {
                clip = synthFallback?.Invoke();
                if (clip == null) return null;
            }
            SoundPlayer player = Instance;
            AudioSource source = player.Acquire();
            if (source == null) return null; // defensive: never throw, with or without an audio device
            source.transform.position = spatial ? pos : player.transform.position;
            source.spatialBlend = spatial ? 0.6f : 0f;
            AudioBus.Register(source, bus, 1f); // AudioBus owns source.volume = Effective(bus)
            source.pitch = pitch;
            source.PlayOneShot(clip, volume);
            PlayedCount++;
            LastId = id;
            LogPlay(id, synth ? "synth" : clip.name, bus);
            return source;
        }

        AudioSource Acquire()
        {
            foreach (AudioSource source in m_Pool)
                if (!source.isPlaying)
                {
                    m_StartedAt[source] = NullSpace.Core.GameClock.UnscaledTime;
                    return source;
                }
            if (m_Pool.Count < PoolSize)
            {
                AudioSource source = NewPoolSource();
                m_Pool.Add(source);
                m_StartedAt[source] = NullSpace.Core.GameClock.UnscaledTime;
                return source;
            }
            // Pool full: steal the source that started longest ago (non-loop one-shots only live here).
            AudioSource oldest = m_Pool[0];
            foreach (AudioSource source in m_Pool)
                if (m_StartedAt[source] < m_StartedAt[oldest]) oldest = source;
            oldest.Stop();
            m_StartedAt[oldest] = NullSpace.Core.GameClock.UnscaledTime;
            return oldest;
        }

        // --- Loops ---------------------------------------------------------------------------------------------

        /// <summary>
        /// A dedicated looping playback. Owners drive it per frame with <see cref="SetGain"/> (volume/pitch follow
        /// game state) and end it with <see cref="Stop"/> (fade). Two triangle-crossfaded sources when started with
        /// <c>crossfade: true</c>, so clips that do not loop seamlessly (the Kenney engine loops) never click.
        /// </summary>
        public sealed class Loop
        {
            SoundPlayer m_Owner;
            AudioBusId m_Bus;
            AudioClip m_Clip;
            AudioSource m_A, m_B;
            float m_BaseVolume;
            float m_Gain = 1f;
            float m_FadeOutSpeed;

            bool m_Playing;

            /// <summary>False once stopped, or when the player that owned the sources was destroyed.</summary>
            public bool IsPlaying => m_Playing && m_Owner != null && m_A != null;

            internal static Loop Start(SoundPlayer owner, SoundId id, AudioBusId bus, float baseVolume,
                AudioClip clip, bool crossfade, bool synth)
            {
                var loop = new Loop { m_Owner = owner, m_Bus = bus, m_BaseVolume = baseVolume, m_Clip = clip };
                loop.m_A = owner.RentLoopSource();
                Prepare(loop.m_A, clip);
                loop.m_A.Play();
                if (crossfade)
                {
                    // The second playhead runs half a clip behind, so whenever one source crosses the (non-seamless)
                    // loop boundary its triangle weight is 0 and the other carries the sound. Same clip, same pitch,
                    // started the same frame: the half-clip offset holds for the whole loop.
                    loop.m_B = owner.RentLoopSource();
                    Prepare(loop.m_B, clip);
                    loop.m_B.Play();
                    if (clip.samples > 1) loop.m_B.timeSamples = clip.samples / 2;
                }
                loop.m_Playing = true;
                owner.m_Loops.Add(loop);
                loop.ApplyGains();
                PlayedCount++;
                LastId = id;
                LogPlay(id, synth ? "synth" : clip.name, bus);
                return loop;
            }

            static void Prepare(AudioSource source, AudioClip clip)
            {
                source.clip = clip;
                source.loop = true;
                source.spatialBlend = 0f;
                source.pitch = 1f;
            }

            /// <summary>Per-frame level: 0..1 loudness (multiplied by the base volume) and playback pitch.</summary>
            public void SetGain(float gain01, float pitch = 1f)
            {
                if (!IsPlaying) return;
                m_Gain = Mathf.Clamp01(gain01);
                m_A.pitch = pitch; // no iterator: this runs every frame of a turn / push
                if (m_B != null) m_B.pitch = pitch;
                ApplyGains();
            }

            /// <summary>The owning player is gone: forget the (destroyed) sources without touching them.</summary>
            internal void Invalidate()
            {
                m_Playing = false;
                m_A = m_B = null;
            }

            /// <summary>Fade to silence (unscaled time) and release the sources; 0 stops at once.</summary>
            public void Stop(float fadeSeconds)
            {
                if (!m_Playing) return;
                if (fadeSeconds <= 0f || !IsPlaying)
                {
                    Finish();
                    return;
                }
                m_FadeOutSpeed = 1f / fadeSeconds;
            }

            internal void Tick(float unscaledDt)
            {
                if (!IsPlaying)
                {
                    if (m_Playing) Finish(); // a source was destroyed under us: release the rest
                    return;
                }
                if (m_FadeOutSpeed <= 0f) return;
                m_Gain = Mathf.MoveTowards(m_Gain, 0f, m_FadeOutSpeed * unscaledDt);
                if (m_Gain <= 0f) Finish();
                else ApplyGains();
            }

            void ApplyGains()
            {
                float level = m_BaseVolume * m_Gain;
                if (m_B == null)
                {
                    AudioBus.Register(m_A, m_Bus, level);
                    return;
                }
                // Triangle crossfade: the source near its loop boundary fades out, the other (half a clip away) fades in.
                float phase = m_Clip != null && m_Clip.samples > 1
                    ? (m_A.timeSamples % m_Clip.samples) / (float)m_Clip.samples
                    : 0f;
                AudioBus.Register(m_A, m_Bus, level * Triangle(phase));
                AudioBus.Register(m_B, m_Bus, level * Triangle((phase + 0.5f) % 1f));
            }

            static float Triangle(float x) => 1f - Mathf.Abs(2f * x - 1f);

            void Finish()
            {
                bool ownerAlive = m_Owner != null;
                m_Playing = false;
                if (ownerAlive)
                {
                    if (m_A != null) m_Owner.ReturnLoopSource(m_A);
                    if (m_B != null) m_Owner.ReturnLoopSource(m_B);
                    m_Owner.m_Loops.Remove(this);
                }
                m_A = m_B = null;
            }
        }

        /// <summary>
        /// Start a dedicated loop for <paramref name="id"/>; null when there is neither a bank clip nor a fallback.
        /// <paramref name="crossfade"/> masks a non-seamless clip boundary with two triangle-crossfaded sources.
        /// </summary>
        public static Loop PlayLoop(SoundId id, AudioBusId bus, float baseVolume = 1f,
            Func<AudioClip> synthFallback = null, bool crossfade = false)
        {
            AudioClip clip = SoundBank.Pick(id);
            bool synth = clip == null;
            if (clip == null)
            {
                clip = synthFallback?.Invoke();
                if (clip == null) return null;
            }
            return Loop.Start(Instance, id, bus, baseVolume, clip, crossfade, synth);
        }

        AudioSource RentLoopSource()
        {
            if (m_FreeLoopSources.Count > 0)
            {
                AudioSource source = m_FreeLoopSources[m_FreeLoopSources.Count - 1];
                m_FreeLoopSources.RemoveAt(m_FreeLoopSources.Count - 1);
                return source;
            }
            var fresh = gameObject.AddComponent<AudioSource>();
            fresh.playOnAwake = false;
            fresh.priority = ChamberEngine.SfxPriority;
            return fresh;
        }

        void ReturnLoopSource(AudioSource source)
        {
            AudioBus.Unregister(source);
            source.Stop();
            source.clip = null;
            m_FreeLoopSources.Add(source);
        }

        void Update()
        {
            float dt = AudioClock.Delta;
            for (int i = m_Loops.Count - 1; i >= 0; i--)
                if (m_Loops[i] != null) m_Loops[i].Tick(dt);
        }

        // --- Logging / tests -----------------------------------------------------------------------------------

        /// <summary>The contract §9 log line: one per clip playback, Development builds only.</summary>
        internal static void LogPlay(SoundId id, string clipName, AudioBusId bus)
        {
            if (Debug.isDebugBuild)
                Debug.Log($"[Audio] play {id} clip={clipName} bus={bus}");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Instance = null;
            PlayedCount = 0;
            LastId = default;
        }
    }
}
