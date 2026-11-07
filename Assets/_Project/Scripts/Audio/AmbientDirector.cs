using System;
using NullSpace.Core;
using NullSpace.Puzzles;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Audio
{
    /// <summary>
    /// S8C ambient layers (contract §4): a low synth drone on the Music bus plus a soft synth wind on the Ambient
    /// bus, both seamless loops generated at runtime (no melody, no rhythm — the only "music" the game has). One
    /// DontDestroyOnLoad object created at load, so every scene including the main menu has the layer; the main
    /// menu mix is a little quieter. Its sources are deliberately NOT registered to the <see cref="AudioBus"/>:
    /// their levels fade per frame, so the director multiplies <see cref="AudioBus.Effective"/> in itself.
    ///
    /// Scene flow: on every scene load the ducks are reset and the layers resume (one instance, never stacked).
    /// When an ending starts, the Music and Ambient buses duck to 0 within 2 s (the ending's own wind is a
    /// separate unregistered source and keeps playing); back in the main menu the layers fade in again.
    /// </summary>
    public sealed class AmbientDirector : MonoBehaviour
    {
        const string ObjectName = "AmbientDirector";
        const int SampleRate = 44100;
        const float LoopSeconds = 8f;          // contract: >= 8 s seamless loops (length after the crossfade trim)
        const int LoopCrossfade = SampleRate / 2; // 0.5 s synthesised past the loop end, crossfaded into the head
        const float FadeInSeconds = 2.5f;
        const float EndingDuckSeconds = 2f;
        const float DroneLevel = 0.5f;
        const float WindLevel = 0.22f;
        const float MenuSceneGainScale = 0.7f; // "main menu has a light ambient layer, quieter"

        public static AmbientDirector Instance => s_Instance != null ? s_Instance : Create();
        static AmbientDirector s_Instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap() => _ = Instance;

        // AfterSceneLoad runs once per play session; the director can be destroyed at runtime (tests tear down the
        // persistent object so it must not leak into the next test). The contract is "the layer exists in every
        // scene", so one named static handler re-ensures the singleton on every scene load and then runs the
        // per-scene reset on it — also on a director created by this very load, which would otherwise subscribe
        // too late to see it. Unsubscribe-then-subscribe keeps it single without a domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureInEveryScene()
        {
            SceneManager.sceneLoaded -= OnAnySceneLoaded;
            SceneManager.sceneLoaded += OnAnySceneLoaded;
        }

        static void OnAnySceneLoaded(Scene scene, LoadSceneMode mode) => Instance.OnSceneLoaded();

        static AmbientDirector Create()
        {
            var go = new GameObject(ObjectName);
            s_Instance = go.AddComponent<AmbientDirector>();
            DontDestroyOnLoad(go);
            return s_Instance;
        }

        /// <summary>The ambient layer is running (both loops playing).</summary>
        public bool IsPlaying => m_Music != null && m_Wind != null && m_Music.isPlaying && m_Wind.isPlaying;
        /// <summary>The Music bus carries sound: the drone loop is playing (false after <see cref="StopMusicLayer"/>).</summary>
        public bool MusicLayerActive => IsPlaying && m_MusicOn;

        AudioSource m_Music;   // drone, Music bus
        AudioSource m_Wind;    // wind bed, Ambient bus
        AudioClip m_DroneClip, m_WindClip;
        bool m_MusicOn = true;
        float m_Gain;                       // 0..1 fade-in state, shared by both layers
        EndingDirector m_Ending;
        float m_EndingDuckT = -1f;          // seconds since the ending started; -1 = no ending
        float m_FindCooldown;

        void Awake()
        {
            m_DroneClip = SynthesizeDrone();
            m_WindClip = SynthesizeWindBed();
            m_Music = MakeSource("Drone", m_DroneClip);
            m_Wind = MakeSource("WindBed", m_WindClip);
            PlayLayers();
        }

        AudioSource MakeSource(string name, AudioClip clip)
        {
            var go = new GameObject(name);
            // Awake runs during AddComponent, before s_Instance is assigned — use this instance, never the
            // Instance getter here, or Create() re-enters and recurses until the stack overflows.
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            return source;
        }

        void OnDestroy()
        {
            if (s_Instance == this) s_Instance = null;
            if (m_DroneClip != null) Destroy(m_DroneClip); // synthesised here, owned here
            if (m_WindClip != null) Destroy(m_WindClip);
        }

        void OnSceneLoaded()
        {
            AudioBus.ResetDucks();       // ducks are per-scene (the ending's fade must not leak into the menu)
            m_Ending = null;
            m_EndingDuckT = -1f;
            Resume();
        }

        void PlayLayers()
        {
            // Contract §9: one [Audio] play line per playback trigger, Development builds only (LogPlay guards).
            if (!m_Music.isPlaying) { m_Music.Play(); SoundPlayer.LogPlay(SoundId.AmbientDrone, "synth", AudioBusId.Music); }
            if (!m_Wind.isPlaying) { m_Wind.Play(); SoundPlayer.LogPlay(SoundId.AmbientWind, "synth", AudioBusId.Ambient); }
        }

        /// <summary>Bring the layers back (idempotent — the single director instance never stacks loops).</summary>
        public void Resume()
        {
            bool wasStopped = !m_MusicOn;
            if (m_FadeOut != null)
            {
                StopCoroutine(m_FadeOut); // a fade still running would keep writing m_MusicFade toward 0
                m_FadeOut = null;
            }
            m_MusicOn = true;
            m_MusicFade = 1f;
            // Coming back from a stopped / ducked layer (the ending): restart the promised fade-in instead of
            // snapping back to full. Between ordinary levels the layer simply carries on.
            if (wasStopped) m_Gain = 0f;
            PlayLayers();
        }

        /// <summary>Fade the drone out and stop it (the ending; contract §4). The wind bed ducks with the bus.</summary>
        public void StopMusicLayer(float fadeSeconds)
        {
            if (!m_MusicOn) return; // repeated calls must not stack fades
            m_MusicOn = false;
            m_FadeOut = StartCoroutine(FadeMusicOut(Mathf.Max(0.01f, fadeSeconds)));
        }

        Coroutine m_FadeOut;

        System.Collections.IEnumerator FadeMusicOut(float seconds)
        {
            float start = m_Music != null ? m_Music.volume : 0f;
            float t = 0f;
            while (t < seconds && m_Music != null)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Clamp01(t / seconds);
                // Keep the bus math consistent: write through the same formula as Update, with the fade factor.
                m_MusicFade = k;
                yield return null;
            }
            m_FadeOut = null;
            if (m_MusicOn) yield break; // defensive: Resume stops this coroutine before turning the layer on
            m_MusicFade = 0f;
            if (m_Music != null) m_Music.Stop();
        }

        float m_MusicFade = 1f;

        void Update()
        {
            // --- ending duck (contract: Music / Ambient buses to 0 within 2 s of Detaching) ----------------------
            if (m_Ending == null)
            {
                m_FindCooldown -= Time.unscaledDeltaTime;
                if (m_FindCooldown <= 0f)
                {
                    m_FindCooldown = 0.5f;
                    m_Ending = FindAnyObjectByType<EndingDirector>();
                }
            }
            if (m_Ending != null && m_Ending.IsActive)
            {
                if (m_EndingDuckT < 0f)
                {
                    m_EndingDuckT = 0f;
                    StopMusicLayer(EndingDuckSeconds); // reduced-motion / fade-out branches stop the layer too
                }
                m_EndingDuckT += Time.unscaledDeltaTime;
                float duck = 1f - Mathf.Clamp01(m_EndingDuckT / EndingDuckSeconds);
                AudioBus.SetDuck(AudioBusId.Music, duck);
                AudioBus.SetDuck(AudioBusId.Ambient, duck);
            }

            // --- per-frame levels ---------------------------------------------------------------------------------
            m_Gain = Mathf.MoveTowards(m_Gain, 1f, Time.unscaledDeltaTime / FadeInSeconds);
            float sceneScale = SceneManager.GetActiveScene().name == LevelSequence.MainMenuScene
                ? MenuSceneGainScale
                : 1f;
            float level = m_Gain * sceneScale;
            if (m_Music != null)
                m_Music.volume = DroneLevel * level * m_MusicFade * AudioBus.Effective(AudioBusId.Music);
            if (m_Wind != null)
                m_Wind.volume = WindLevel * level * AudioBus.Effective(AudioBusId.Ambient);
        }

        // --- Synthesis -----------------------------------------------------------------------------------------

        /// <summary>
        /// Low sustained drone: a 52 Hz fundamental with a soft second harmonic, amplitude drifting slowly
        /// (loop-periodic LFOs, so the 8 s loop is seamless) over a quiet filtered-noise bed. No melody, no rhythm.
        /// </summary>
        static AudioClip SynthesizeDrone()
        {
            int count = Mathf.CeilToInt(LoopSeconds * SampleRate) + LoopCrossfade;
            var data = new float[count];
            var random = new System.Random(8108);
            float low = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                // Loop-periodic drift: 0.125 Hz and 0.25 Hz are exact cycles over 8 s.
                float drift = 0.7f + 0.2f * Mathf.Sin(2f * Mathf.PI * 0.125f * t)
                            + 0.1f * Mathf.Sin(2f * Mathf.PI * 0.25f * t + 1.3f);
                float fundamental = Mathf.Sin(2f * Mathf.PI * 52f * t);
                float harmonic = 0.35f * Mathf.Sin(2f * Mathf.PI * 104f * t + 0.4f);
                float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * 240f / SampleRate);
                low += alpha * ((float)(random.NextDouble() * 2.0 - 1.0) - low);
                data[i] = drift * (0.5f * (fundamental + harmonic) + 0.18f * low);
            }
            return FinishLoop("AmbientDrone", data);
        }

        /// <summary>Soft air bed: loop-periodic gusts over brown noise, same recipe as the other wind loops.</summary>
        static AudioClip SynthesizeWindBed()
        {
            int count = Mathf.CeilToInt(LoopSeconds * SampleRate) + LoopCrossfade;
            var data = new float[count];
            var random = new System.Random(4433);
            float brown = 0f, low = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float gust = 0.6f + 0.26f * Mathf.Sin(2f * Mathf.PI * 0.25f * t)
                           + 0.14f * Mathf.Sin(2f * Mathf.PI * 0.5f * t + 1.7f);
                float cutoff = 420f + 180f * Mathf.Sin(2f * Mathf.PI * 0.25f * t + 0.6f);
                float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                brown += 0.02f * (white - brown);
                low += alpha * (brown - low);
                data[i] = gust * low * 6f;
            }
            return FinishLoop("AmbientWind", data);
        }

        /// <summary>Crossfade the overflow tail into the head (seamless, LoopSeconds long) and normalise.</summary>
        static AudioClip FinishLoop(string name, float[] synthesized)
        {
            float[] data = SynthLoop.Trim(synthesized, LoopCrossfade);
            int count = data.Length;

            float peak = 0f;
            for (int i = 0; i < count; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float normalize = peak > 0f ? 0.8f / peak : 1f;
            for (int i = 0; i < count; i++) data[i] *= normalize;

            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;
    }
}
