using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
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
    ///
    /// S11 §6.3: each scene load also applies the level's mood from <see cref="LevelAudioMoods"/> (drone pitch /
    /// gain, wind cutoff / gain, fade-in); unlisted levels, the menu and sandboxes keep the S8C baseline.
    /// </summary>
    public sealed class AmbientDirector : MonoBehaviour
    {
        const string ObjectName = "AmbientDirector";
        const int SampleRate = 44100;
        const float LoopSeconds = 8f;          // contract: >= 8 s seamless loops (length after the crossfade trim)
        const int LoopCrossfade = SampleRate / 2; // 0.5 s synthesised past the loop end, crossfaded into the head
        const float EndingDuckSeconds = 2f;
        const float MenuSceneGainScale = 0.7f; // "main menu has a light ambient layer, quieter"
        const float PausedGainScale = 0.4f;
        /// <summary>The drone under a ch1–3 chamber score: kept as atmosphere, quieter than the drone-only mix.</summary>
        public const float ChamberDroneScale = 0.45f;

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

        static void OnAnySceneLoaded(Scene scene, LoadSceneMode mode) => Instance.OnSceneLoaded(scene, mode);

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

        /// <summary>S11 §6: the level whose mood table entry is applied; null = baseline (menu, unlisted level).</summary>
        public string CurrentMoodLevelId => m_Mood.LevelId;
        /// <summary>The mood in effect (gains, drone pitch, wind cutoff, fade-in).</summary>
        public LevelAudioMood CurrentMood => m_Mood;
        /// <summary>Drone fundamental of the playing loop (Hz; the mood value rounded to a whole cycle per 8 s).</summary>
        public float DroneHz { get; private set; }
        /// <summary>Wind bed low-pass centre of the playing loop (Hz).</summary>
        public float WindCutoffHz { get; private set; }
        /// <summary>Drone base level before fade, menu scale and bus factors (mood droneGain).</summary>
        public float DroneGainTarget => m_Mood.DroneGain;
        /// <summary>Wind bed base level before fade, menu scale and bus factors (mood windGain).</summary>
        public float WindGainTarget => m_Mood.WindGain;

        AudioSource m_Music;   // drone, Music bus
        AudioSource m_Wind;    // wind bed, Ambient bus
        AudioLowPassFilter m_WindFilter;
        LevelAudioMood m_Mood = LevelAudioMood.Baseline;
        AudioClip m_DroneClip, m_WindClip; // the loops currently on the sources (entries of the caches below)
        // Synthesised loops per pitch / cutoff, built the first time a mood needs them (at a scene load, under the
        // level fade) and kept, so going back to a level never synthesises again. Owned and destroyed here.
        readonly Dictionary<int, AudioClip> m_DroneClips = new Dictionary<int, AudioClip>();
        readonly Dictionary<int, AudioClip> m_WindClips = new Dictionary<int, AudioClip>();
        bool m_MusicOn = true;
        float m_Gain;                       // 0..1 fade-in state, shared by both layers
        EndingDirector m_Ending;
        RoomGraphManager m_Graph;
        bool m_IsMonument;
        bool m_IsSchool;
        bool m_IsSnowInn;
        bool m_MenuBackdropCh5;
        bool m_IsMainMenu;
        bool m_ReverbBuilt;
        float m_EndingDuckT = -1f;          // seconds since the ending started; -1 = no ending
        float m_FindCooldown;
        bool m_IsNight;
        float m_TimePitch = 1f;
        float m_TimeWind = 1f;
        float m_ZoneDrone = 1f;
        float m_ZoneWind = 1f;
        float m_ZoneWindCutoff = 22000f;
        float m_PauseScale = 1f;
        float m_WindGustGain = 1f;
        float m_WindGustFrom = 1f;
        float m_WindGustTo = 1f;
        float m_WindGustCutoffScale = 1f;
        float m_WindGustCutoffFrom = 1f;
        float m_WindGustCutoffTo = 1f;
        float m_WindGustElapsed;
        float m_WindGustDuration;

        public float PauseScale => m_PauseScale;
        public float WindGustGain => m_WindGustGain;
        public float WindGustDuration => m_WindGustDuration;

        void Awake()
        {
            m_Music = MakeSource("Drone", 8);
            m_Wind = MakeSource("WindBed", 10);
            m_WindFilter = m_Wind.gameObject.AddComponent<AudioLowPassFilter>();
            m_WindFilter.cutoffFrequency = 22000f;
            LevelTime.LevelChanged += OnTimeChanged;
            m_IsNight = LevelTime.LevelCurrent == TimeOfDay.Night;
            m_IsMainMenu = SceneManager.GetActiveScene().name == LevelSequence.MainMenuScene;
            PickNextWindGust();
            ApplyMood(); // the scene this director was created in
            PlayLayers();
        }

        AudioSource MakeSource(string name, int priority)
        {
            var go = new GameObject(name);
            // Awake runs during AddComponent, before s_Instance is assigned — use this instance, never the
            // Instance getter here, or Create() re-enters and recurses until the stack overflows.
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.loop = true;
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            source.priority = priority;
            return source;
        }

        void OnDestroy()
        {
            LevelTime.LevelChanged -= OnTimeChanged;
            if (s_Instance == this) s_Instance = null;
            foreach (AudioClip clip in m_DroneClips.Values) if (clip != null) Destroy(clip); // synthesised here
            foreach (AudioClip clip in m_WindClips.Values) if (clip != null) Destroy(clip);
        }

        void OnTimeChanged(TimeOfDay time) => m_IsNight = time == TimeOfDay.Night;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive)
            {
                if (scene.name == "MenuBackdrop_ch5" || scene.name == "MenuBackdrop_ch5_night")
                {
                    m_MenuBackdropCh5 = true;
                    m_IsNight = scene.name == "MenuBackdrop_ch5_night";
                    ApplyMenuBackdropMood();
                }
                return;
            }
            AudioBus.ResetDucks();       // ducks are per-scene (the ending's fade must not leak into the menu)
            m_Ending = null;
            m_Graph = null;
            m_ReverbBuilt = false;
            m_MenuBackdropCh5 = false;
            m_IsMainMenu = scene.name == LevelSequence.MainMenuScene;
            m_EndingDuckT = -1f;
            m_PauseScale = 1f;
            m_IsNight = LevelTime.LevelCurrent == TimeOfDay.Night;
            ApplyMood();
            Resume();
            EnsureChamberMusic(scene);
        }

        /// <summary>
        /// 2026-12-02: a level whose mood has a chamber score (chapters 1–3) gets a <see cref="ChamberMusicDirector"/>
        /// in its scene (destroyed with it). Chapters 4 / 5 keep their own directors, which the PuzzleDirector adds.
        /// </summary>
        void EnsureChamberMusic(Scene scene)
        {
            if (!m_Mood.Music.Enabled || m_IsMonument || m_IsSchool || m_IsSnowInn || !scene.IsValid()) return;
            if (FindAnyObjectByType<ChamberMusicDirector>() != null) return;
            var go = new GameObject("ChamberMusic");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<ChamberMusicDirector>().Configure(m_Mood.LevelId, m_Mood.Music);
        }

        void ApplyMenuBackdropMood()
        {
            if (!m_MenuBackdropCh5) return;
            m_ZoneDrone = 0.85f;
            m_ZoneWind = m_IsNight ? 0.95f : 1.15f;
            m_ZoneWindCutoff = m_IsNight ? 680f : 960f;
            if (m_WindFilter != null) m_WindFilter.cutoffFrequency = m_ZoneWindCutoff;
        }

        /// <summary>
        /// S11 §6.3: take the mood of the scene's level (<see cref="LevelInfo.LevelId"/>; baseline without one).
        /// Gains just retarget. A different drone pitch / wind cutoff swaps the loop on the same two sources (never
        /// a third source) and restarts the fade-in with the mood's fadeInSeconds; the same loops keep playing.
        /// </summary>
        void ApplyMood()
        {
            LevelInfo info = LevelInfo.Find();
            m_Mood = LevelAudioMoods.For(info != null ? info.LevelId : null);
            m_IsMonument = m_Mood.LevelId == "Level_C5_Monument";
            m_IsSchool = m_Mood.LevelId == "Level_C4_School";
            m_IsSnowInn = m_Mood.LevelId == "Level_C6_SnowInn";
            if (!m_IsMonument)
            {
                bool nightBackdrop = SceneManager.GetSceneByName("MenuBackdrop_ch5_night").isLoaded;
                bool dayBackdrop = !nightBackdrop && SceneManager.GetSceneByName("MenuBackdrop_ch5").isLoaded;
                m_MenuBackdropCh5 = nightBackdrop || dayBackdrop;
                if (m_MenuBackdropCh5)
                {
                    m_IsNight = nightBackdrop;
                    ApplyMenuBackdropMood();
                }
                else
                {
                    m_ZoneDrone = 1f;
                    m_ZoneWind = 1f;
                    m_ZoneWindCutoff = 22000f;
                    if (m_WindFilter != null) m_WindFilter.cutoffFrequency = 22000f;
                }
            }
            float droneHz = Mathf.Round(m_Mood.DroneHz * LoopSeconds) / LoopSeconds; // whole cycles per loop
            float cutoff = Mathf.Round(m_Mood.WindCutoffHz);
            bool swapped = SetClip(m_Music, Clip(m_DroneClips, Mathf.RoundToInt(droneHz * LoopSeconds),
                () => DroneForScene(droneHz)), SoundId.AmbientDrone, AudioBusId.Music);
            swapped |= SetClip(m_Wind, Clip(m_WindClips, Mathf.RoundToInt(cutoff),
                () => SynthesizeWindBedAt(cutoff)), SoundId.AmbientWind, AudioBusId.Ambient);
            m_DroneClip = m_Music.clip;
            m_WindClip = m_Wind.clip;
            DroneHz = droneHz;
            WindCutoffHz = cutoff;
            if (swapped) m_Gain = 0f;
        }

        static AudioClip Clip(Dictionary<int, AudioClip> cache, int key, Func<AudioClip> make)
        {
            if (!cache.TryGetValue(key, out AudioClip clip) || clip == null) cache[key] = clip = make();
            return clip;
        }

        /// <summary>Puts <paramref name="clip"/> on the source; a source that was playing another loop restarts it.</summary>
        static bool SetClip(AudioSource source, AudioClip clip, SoundId id, AudioBusId bus)
        {
            if (source.clip == clip) return false;
            bool wasPlaying = source.isPlaying;
            bool hadClip = source.clip != null;
            source.clip = clip;
            if (wasPlaying)
            {
                source.Play();
                SoundPlayer.LogPlay(id, "synth", bus); // contract §9: one line per playback trigger
            }
            return hadClip;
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
                t += AudioClock.Delta;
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

        /// <summary>Advance layer fade-in by <paramref name="rawDt"/>, capped by <see cref="AudioClock.MaxDeltaSeconds"/>.</summary>
        public static float AdvanceFade(float currentGain, float rawDt, float fadeInSeconds) =>
            Mathf.MoveTowards(currentGain, 1f, AudioClock.Clamp(rawDt) / Mathf.Max(0.01f, fadeInSeconds));

        void Update()
        {
            float dt = AudioClock.Delta;
            // --- ending duck (contract: Music / Ambient buses to 0 within 2 s of Detaching) ----------------------
            if (m_Ending == null)
            {
                m_FindCooldown -= dt;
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
                m_EndingDuckT += dt;
                float duck = 1f - Mathf.Clamp01(m_EndingDuckT / EndingDuckSeconds);
                AudioBus.SetDuck(AudioBusId.Music, duck);
                AudioBus.SetDuck(AudioBusId.Ambient, duck);
            }

            // --- per-frame levels ---------------------------------------------------------------------------------
            m_Gain = AdvanceFade(m_Gain, dt, m_Mood.FadeInSeconds);
            bool paused = GamePause.IsPaused || Time.timeScale <= 0f;
            m_PauseScale = Mathf.MoveTowards(m_PauseScale, paused ? PausedGainScale : 1f, dt * 8f);
            float sceneScale = m_IsMainMenu
                ? MenuSceneGainScale
                : 1f;
            float level = m_Gain * sceneScale * m_PauseScale;
            UpdateMonumentSoundscape(dt);
            UpdateSchoolSoundscape(dt);
            UpdateSnowInnSoundscape(dt);
            UpdateWindGust(dt);
            if (m_WindFilter != null)
            {
                float baseCutoff = m_ZoneWindCutoff < 20000f ? m_ZoneWindCutoff : m_Mood.WindCutoffHz;
                m_WindFilter.cutoffFrequency = Mathf.Clamp(baseCutoff * m_WindGustCutoffScale, 180f, 22000f);
            }
            float targetPitch = m_MenuBackdropCh5
                ? (m_IsNight ? 0.798f : 0.846f) // match Ch5 Monument D/A pitch on MainMenu backdrop
                : (m_IsNight ? 0.944f : 1f);
            if (m_IsMonument && m_IsNight && NightDirector.Active != null)
            {
                float starT = NightDirector.Active.StarTotal > 0
                    ? Mathf.Clamp01(NightDirector.Active.Stars.Count / (float)NightDirector.Active.StarTotal)
                    : 0f;
                targetPitch = Mathf.Lerp(0.944f, 0.968f, starT);
            }
            m_TimePitch = Mathf.MoveTowards(m_TimePitch, targetPitch, dt * 0.04f);
            m_TimeWind = Mathf.MoveTowards(m_TimeWind, m_IsNight ? 0.78f : 1f, dt * 0.12f);
            if (m_Music != null)
            {
                m_Music.pitch = m_TimePitch;
                float monumentSubScale = (m_IsMonument && MonumentMusicDirector.Active != null && MonumentMusicDirector.Active.isActiveAndEnabled)
                    || (m_IsSchool && SchoolMusicDirector.Active != null && SchoolMusicDirector.Active.isActiveAndEnabled)
                    || (m_IsSnowInn && SnowInnMusicDirector.Active != null && SnowInnMusicDirector.Active.isActiveAndEnabled) ? 0.25f
                    : ChamberMusicDirector.Active != null && ChamberMusicDirector.Active.isActiveAndEnabled ? ChamberDroneScale : 1f;
                m_Music.volume = m_Mood.DroneGain * m_ZoneDrone * monumentSubScale * level * m_MusicFade * AudioBus.Effective(AudioBusId.Music);
            }
            if (m_Wind != null)
                m_Wind.volume = m_Mood.WindGain * m_ZoneWind * level * m_TimeWind * m_WindGustGain * AudioBus.Effective(AudioBusId.Ambient);
        }

        void PickNextWindGust()
        {
            m_WindGustDuration = UnityEngine.Random.Range(5f, 11f);
            m_WindGustElapsed = 0f;
            m_WindGustFrom = m_WindGustGain;
            m_WindGustTo = UnityEngine.Random.Range(0.72f, 1.22f);
            m_WindGustCutoffFrom = m_WindGustCutoffScale;
            m_WindGustCutoffTo = UnityEngine.Random.Range(0.78f, 1.28f);
        }

        void UpdateWindGust(float dt)
        {
            if (m_WindGustDuration <= 0f) PickNextWindGust();
            m_WindGustElapsed += dt;
            if (m_WindGustElapsed >= m_WindGustDuration) PickNextWindGust();
            float t = Mathf.Clamp01(m_WindGustElapsed / Mathf.Max(0.01f, m_WindGustDuration));
            float smooth = t * t * (3f - 2f * t);
            m_WindGustGain = Mathf.Lerp(m_WindGustFrom, m_WindGustTo, smooth);
            m_WindGustCutoffScale = Mathf.Lerp(m_WindGustCutoffFrom, m_WindGustCutoffTo, smooth);
        }

        void UpdateMonumentSoundscape(float dt)
        {
            if (!m_IsMonument) return;
            if (m_Graph == null) m_Graph = FindAnyObjectByType<RoomGraphManager>();
            if (m_Graph == null) return;
            if (!m_ReverbBuilt)
            {
                m_ReverbBuilt = true;
                AttachMonumentReverb();
            }
            string roomId = m_Graph.PlayerRoom != null ? m_Graph.PlayerRoom.RoomId : null;
            string zone = roomId != null ? m_Graph.ZoneOfRoom(roomId) : null;

            float targetDrone = 1f, targetWind = 1f, targetCutoff = 1200f;
            switch (zone)
            {
                case "S":
                    if (roomId == "Room_S1") { targetDrone = 0.85f; targetWind = 1.25f; targetCutoff = 2600f; }
                    else { targetDrone = 0.95f; targetWind = 0.92f; targetCutoff = 1100f; }
                    break;
                case "H":
                    targetDrone = 1.05f; targetWind = 0.90f; targetCutoff = 1050f;
                    break;
                case "W":
                    targetDrone = 0.92f; targetWind = 0.72f; targetCutoff = 680f;
                    break;
                case "E":
                    targetDrone = 0.95f; targetWind = 1.08f; targetCutoff = 1400f;
                    break;
                case "D":
                    targetDrone = 1.08f; targetWind = 0.42f; targetCutoff = 280f;
                    break;
                case "N":
                    if (roomId == "Room_N5") { targetDrone = 1.12f; targetWind = 0.80f; targetCutoff = 1150f; }
                    else { targetDrone = 1.02f; targetWind = 0.76f; targetCutoff = 850f; }
                    break;
            }
            if (m_IsNight) targetCutoff *= 1.15f;

            m_ZoneDrone = Mathf.MoveTowards(m_ZoneDrone, targetDrone, dt * 0.25f);
            m_ZoneWind = Mathf.MoveTowards(m_ZoneWind, targetWind, dt * 0.35f);
            m_ZoneWindCutoff = Mathf.MoveTowards(m_ZoneWindCutoff, targetCutoff, dt * 650f);
            if (m_WindFilter != null) m_WindFilter.cutoffFrequency = m_ZoneWindCutoff;
        }

        void UpdateSchoolSoundscape(float dt)
        {
            if (!m_IsSchool) return;
            if (m_Graph == null) m_Graph = FindAnyObjectByType<RoomGraphManager>();
            if (m_Graph == null) return;
            if (!m_ReverbBuilt)
            {
                m_ReverbBuilt = true;
                AttachSchoolReverb();
            }
            string roomId = m_Graph.PlayerRoom != null ? m_Graph.PlayerRoom.RoomId : null;
            string zone = roomId != null ? m_Graph.ZoneOfRoom(roomId) : null;

            float targetDrone = 1f, targetWind = 1f, targetCutoff = 540f;
            if (roomId == "Room_YARD" || roomId == "Room_GATE")
            {
                targetDrone = 0.72f; targetWind = 1.45f; targetCutoff = 1850f;
            }
            else if (roomId != null && (roomId.StartsWith("Room_G", StringComparison.Ordinal) || roomId == "Room_BR3" || roomId == "Room_N3G"))
            {
                targetDrone = 0.88f; targetWind = 1.18f; targetCutoff = 1250f;
            }
            else if (zone == "D")
            {
                targetDrone = 1.08f; targetWind = 0.65f; targetCutoff = 420f;
            }
            else if (roomId == "Room_LOBBY")
            {
                targetDrone = 0.96f; targetWind = 0.85f; targetCutoff = 760f;
            }
            else
            {
                targetDrone = 0.92f; targetWind = 0.55f; targetCutoff = 480f;
            }

            m_ZoneDrone = Mathf.MoveTowards(m_ZoneDrone, targetDrone, dt * 0.25f);
            m_ZoneWind = Mathf.MoveTowards(m_ZoneWind, targetWind, dt * 0.35f);
            m_ZoneWindCutoff = Mathf.MoveTowards(m_ZoneWindCutoff, targetCutoff, dt * 650f);
            if (m_WindFilter != null) m_WindFilter.cutoffFrequency = m_ZoneWindCutoff;
        }

        void UpdateSnowInnSoundscape(float dt)
        {
            if (!m_IsSnowInn) return;
            if (m_Graph == null) m_Graph = FindAnyObjectByType<RoomGraphManager>();
            if (m_Graph == null) return;
            if (!m_ReverbBuilt)
            {
                m_ReverbBuilt = true;
                AttachSnowInnReverb();
            }
            string roomId = m_Graph.PlayerRoom != null ? m_Graph.PlayerRoom.RoomId : null;
            bool outdoors = IsSnowInnExterior(roomId);
            string act = ActDirector.CurrentActId;

            float targetDrone, targetWind, targetCutoff;
            switch (act)
            {
                case "night":
                    targetDrone = 0.90f;
                    targetWind = outdoors ? 0.58f : 0.30f;
                    targetCutoff = outdoors ? 420f : 310f;
                    break;
                case "dawn":
                    targetDrone = 0.85f;
                    targetWind = outdoors ? 0.14f : 0.08f;
                    targetCutoff = 340f;
                    break;
                default: // dusk
                    targetDrone = 1.0f;
                    targetWind = outdoors ? 1.05f : 0.52f;
                    targetCutoff = outdoors ? 780f : 420f;
                    break;
            }

            m_ZoneDrone = Mathf.MoveTowards(m_ZoneDrone, targetDrone, dt * 0.25f);
            m_ZoneWind = Mathf.MoveTowards(m_ZoneWind, targetWind, dt * 0.35f);
            m_ZoneWindCutoff = Mathf.MoveTowards(m_ZoneWindCutoff, targetCutoff, dt * 650f);
            if (m_WindFilter != null) m_WindFilter.cutoffFrequency = m_ZoneWindCutoff;
        }

        static bool IsSnowInnExterior(string roomId) => roomId switch
        {
            "Room_GATE" or "Room_YARD" or "Room_POND" or "Room_SIDE" or "Room_LEDGE"
                or "Room_DESCENT" or "Room_COURT" or "Room_BFRONT" or "Room_BYARD" => true,
            _ => false,
        };

        void AttachSnowInnReverb()
        {
            if (m_Graph == null || m_Graph.Rooms == null) return;
            foreach (RoomShell shell in m_Graph.Rooms)
            {
                if (shell == null || shell.GetComponent<AudioReverbZone>() != null) continue;
                switch (shell.RoomId)
                {
                    case "Room_BATH":
                        AddReverb(shell.gameObject, 5f, 12f, -850, -250, 1.65f, 0.70f);
                        break;
                    case "Room_POND":
                        AddReverb(shell.gameObject, 8f, 18f, -1100, -380, 1.35f, 0.68f);
                        break;
                    case "Room_HALL":
                    case "Room_COURT":
                        AddReverb(shell.gameObject, 8f, 16f, -1250, -450, 1.05f, 0.65f);
                        break;
                }
            }
        }

        void AttachSchoolReverb()
        {
            if (m_Graph == null || m_Graph.Rooms == null) return;
            foreach (RoomShell shell in m_Graph.Rooms)
            {
                if (shell == null || shell.GetComponent<AudioReverbZone>() != null) continue;
                string id = shell.RoomId;
                if (id == "Room_SHAFT")
                    AddReverb(shell.gameObject, 10f, 18f, -700, -250, 2.6f, 0.72f);
                else if (id == "Room_LOBBY")
                    AddReverb(shell.gameObject, 11f, 20f, -900, -350, 1.85f, 0.68f);
                else if (id == "Room_LT")
                    AddReverb(shell.gameObject, 7f, 14f, -1100, -400, 1.35f, 0.62f);
                else if (id.StartsWith("Room_G", StringComparison.Ordinal) || id == "Room_BR3" || id == "Room_N3G")
                    AddReverb(shell.gameObject, 12f, 24f, -1400, -300, 0.9f, 0.78f);
            }
        }

        void AttachMonumentReverb()
        {
            if (m_Graph == null || m_Graph.Rooms == null) return;
            foreach (RoomShell shell in m_Graph.Rooms)
            {
                if (shell == null || shell.GetComponent<AudioReverbZone>() != null) continue;
                switch (shell.RoomId)
                {
                    case "Room_H1":
                        AddReverb(shell.gameObject, 15f, 24f, -1200, -400, 3.0f, 0.72f);
                        break;
                    case "Room_W2":
                        AddReverb(shell.gameObject, 22f, 44f, -1350, -500, 2.4f, 0.65f);
                        break;
                    case "Room_D2":
                        AddReverb(shell.gameObject, 14f, 22f, -1100, -900, 2.8f, 0.45f);
                        break;
                    case "Room_N5":
                        AddReverb(shell.gameObject, 18f, 28f, -1000, -350, 3.6f, 0.78f);
                        break;
                }
            }
        }

        static void AddReverb(GameObject host, float minDist, float maxDist, int room, int roomHf, float decayTime, float decayHfRatio)
        {
            var zone = host.AddComponent<AudioReverbZone>();
            zone.reverbPreset = AudioReverbPreset.User;
            zone.minDistance = minDist;
            zone.maxDistance = maxDist;
            zone.room = room;
            zone.roomHF = roomHf;
            zone.decayTime = decayTime;
            zone.decayHFRatio = decayHfRatio;
            zone.reflections = -1200;
            zone.reverb = -800;
            zone.diffusion = 85f;
            zone.density = 90f;
        }

        // --- Synthesis -----------------------------------------------------------------------------------------

        readonly HandoffPcm<float[]> m_NextDrone = new HandoffPcm<float[]>();
        float m_NextDroneHz;

        internal static void PrepareDrone(string levelId, AsyncOperation loading)
        {
            var director = s_Instance;
            if (director == null) return;
            int cycles = Mathf.RoundToInt(LevelAudioMoods.For(levelId).DroneHz * LoopSeconds);
            if (director.m_DroneClips.TryGetValue(cycles, out var clip) && clip != null) return;
            float hz = cycles / LoopSeconds;
            director.m_NextDroneHz = hz;
            director.m_NextDrone.Begin(loading, () => DroneSamples(hz));
        }

        AudioClip DroneForScene(float hz)
        {
            if (hz != m_NextDroneHz) return SynthesizeDroneAt(hz);
            var data = m_NextDrone.Take("ambient-drone", () => DroneSamples(hz));
            return AsyncClipPool<int>.BuildClip("AmbientDrone", 1, SampleRate, data);
        }

        /// <summary>The baseline drone (52 Hz).</summary>
        static AudioClip SynthesizeDrone() => SynthesizeDroneAt(LevelAudioMoods.DefaultDroneHz);

        /// <summary>
        /// Low sustained drone: a <paramref name="hz"/> fundamental (whole cycles per 8 s) with a soft second
        /// harmonic, amplitude drifting slowly (loop-periodic LFOs, so the 8 s loop is seamless) over a quiet
        /// filtered-noise bed. No melody, no rhythm.
        /// </summary>
        static AudioClip SynthesizeDroneAt(float hz) =>
            AsyncClipPool<int>.BuildClip("AmbientDrone", 1, SampleRate, DroneSamples(hz));

        static float[] DroneSamples(float hz)
        {
            int count = (int)Math.Ceiling(LoopSeconds * SampleRate) + LoopCrossfade;
            var data = new float[count];
            var random = new System.Random(8108);
            float alpha = 1f - (float)Math.Exp(-2f * Mathf.PI * 240f / SampleRate);
            float low = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                // Loop-periodic drift: 0.125 Hz and 0.25 Hz are exact cycles over 8 s.
                float drift = 0.7f + 0.2f * (float)Math.Sin(2f * Mathf.PI * 0.125f * t)
                            + 0.1f * (float)Math.Sin(2f * Mathf.PI * 0.25f * t + 1.3f);
                float fundamental = (float)Math.Sin(2f * Mathf.PI * hz * t);
                float harmonic = 0.35f * (float)Math.Sin(2f * Mathf.PI * 2f * hz * t + 0.4f);
                low += alpha * ((float)(random.NextDouble() * 2.0 - 1.0) - low);
                data[i] = drift * (0.5f * (fundamental + harmonic) + 0.18f * low);
            }
            return LoopSamples(data);
        }

        /// <summary>The baseline wind bed (420 Hz centre).</summary>
        static AudioClip SynthesizeWindBed() => SynthesizeWindBedAt(LevelAudioMoods.DefaultWindCutoffHz);

        /// <summary>
        /// Soft stationary air bed around <paramref name="cutoffHz"/> (no fixed periodic gust cycle; runtime modulation
        /// handles randomized 5–11 s swells).
        /// </summary>
        static AudioClip SynthesizeWindBedAt(float cutoffHz)
        {
            int count = Mathf.CeilToInt(LoopSeconds * SampleRate) + LoopCrossfade;
            var data = new float[count];
            var random = new System.Random(4433);
            float brown = 0f, low = 0f;
            float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * cutoffHz / SampleRate);
            for (int i = 0; i < count; i++)
            {
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                brown += 0.02f * (white - brown);
                low += alpha * (brown - low);
                data[i] = low * 6f;
            }
            return AsyncClipPool<int>.BuildClip("AmbientWind", 1, SampleRate, LoopSamples(data));
        }

        /// <summary>Crossfade the overflow tail into the head (seamless, LoopSeconds long) and normalise.</summary>
        static float[] LoopSamples(float[] synthesized)
        {
            float[] data = SynthLoop.Trim(synthesized, LoopCrossfade);
            int count = data.Length;

            float peak = 0f;
            for (int i = 0; i < count; i++) peak = Math.Max(peak, Math.Abs(data[i]));
            float normalize = peak > 0f ? 0.8f / peak : 1f;
            for (int i = 0; i < count; i++) data[i] *= normalize;

            return data;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;
    }
}
