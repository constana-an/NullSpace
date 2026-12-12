using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Audio
{
    /// <summary>
    /// S8C world-object feedback (contract §3): box push three-phase (BoxContact once when a push starts — debounced: it
    /// re-arms only after the box has been neither pushed nor moving for 0.25 s, so one held push plays it once even
    /// though the body's PushStarted / PushStopped events churn), a BoxScrape
    /// loop whose loudness follows the push speed while it slides, BoxLand when a box lands hard) and the pressure
    /// plate clicks (PlatePress / PlateRelease on the debounced flip). One DontDestroyOnLoad object created at
    /// load; it subscribes to the <see cref="MovableBody"/> / <see cref="PressurePlate"/> events on every scene
    /// load and unsubscribes from the old ones. BoxScrape has no clip in the bank (contract: synthesised band-passed
    /// noise, generated here once); the contact / land / plate sounds prefer their Kenney clips.
    /// </summary>
    public sealed class WorldFeedbackAudio : MonoBehaviour
    {
        const string ObjectName = "WorldFeedbackAudio";
        const float BoxLandMinSpeed = 2.5f;   // m/s of falling: below this a landing is silent
        const float ScrapeMaxGain = 0.7f;
        const float ScrapeEasePerSecond = 5f;
        const float BoxContactRearmSeconds = 0.25f; // box must be unpushed and still this long before the next contact

        static WorldFeedbackAudio s_Instance;

        public static WorldFeedbackAudio Instance => s_Instance != null ? s_Instance : Create();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap() => _ = Instance;

        static WorldFeedbackAudio Create()
        {
            var go = new GameObject(ObjectName);
            s_Instance = go.AddComponent<WorldFeedbackAudio>();
            DontDestroyOnLoad(go);
            return s_Instance;
        }

        readonly List<MovableBody> m_Bodies = new List<MovableBody>();
        readonly List<PressurePlate> m_Plates = new List<PressurePlate>();
        readonly List<LightSensor> m_Sensors = new List<LightSensor>();
        readonly Dictionary<MovableBody, float> m_LastActive = new Dictionary<MovableBody, float>(); // last time pushed or moving
        readonly Dictionary<MovableBody, Vector3> m_LastPosition = new Dictionary<MovableBody, Vector3>();
        SoundPlayer.Loop m_Scrape;
        float m_ScrapeGain;
        MovableBody m_ScrapeBody;
        // Synthesised fallbacks: the scrape always (no bank clip, built up front — 4 s of samples is too much for a
        // mid-push frame); the short knocks lazily, only if the bank ever lacks them.
        AudioClip m_ScrapeClip, m_ContactClip, m_LandClip, m_PressClip, m_ReleaseClip;
        readonly AsyncClipPool<bool> m_TimeChimes = new AsyncClipPool<bool>();
        readonly AudioClip[] m_StarChimeClips = new AudioClip[5];
        AudioSource m_NightCueSource;
        bool m_IsMonument;

        void Awake() => m_ScrapeClip = SynthesizeScrape();

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            NightDirector.StarLit += OnStarLit;
            NightDirector.NightFell += OnNightFell;
            NightDirector.ReturnedToDay += OnReturnedToDay;
            NightDirector.NightRefused += OnNightRefused;
            NightLockMarkers.AllLit += OnNightLocksAllLit;
            EclipseGlyphs.Flashed += OnEclipseFlashed;
            FootprintSystem.TrailBroken += OnTrailBroken;
            Rescan(); // re-enabled mid-scene: pick the current boxes / plates up again
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            NightDirector.StarLit -= OnStarLit;
            NightDirector.NightFell -= OnNightFell;
            NightDirector.ReturnedToDay -= OnReturnedToDay;
            NightDirector.NightRefused -= OnNightRefused;
            NightLockMarkers.AllLit -= OnNightLocksAllLit;
            EclipseGlyphs.Flashed -= OnEclipseFlashed;
            FootprintSystem.TrailBroken -= OnTrailBroken;
            Cleanup();
        }

        void OnDestroy()
        {
            Cleanup();
            if (m_NightCueSource != null) AudioBus.Unregister(m_NightCueSource);
            m_TimeChimes.DisposeAll();
            for (int i = 0; i < m_StarChimeClips.Length; i++)
                if (m_StarChimeClips[i] != null) Destroy(m_StarChimeClips[i]);
            foreach (AudioClip clip in new[] { m_ScrapeClip, m_ContactClip, m_LandClip, m_PressClip, m_ReleaseClip })
                if (clip != null) Destroy(clip); // synthesised here, owned here
            if (s_Instance == this) s_Instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Rescan();

        /// <summary>Drop every object subscription and the scrape loop (disable / destroy / before a rescan).</summary>
        void Cleanup()
        {
            foreach (MovableBody body in m_Bodies)
                if (body != null) Unsubscribe(body);
            foreach (PressurePlate plate in m_Plates)
                if (plate != null) plate.Changed -= OnPlateChanged;
            foreach (LightSensor sensor in m_Sensors)
                if (sensor != null) sensor.ActiveChanged -= OnSensorChanged;
            m_Bodies.Clear();
            m_Plates.Clear();
            m_Sensors.Clear();
            m_LastActive.Clear();
            m_LastPosition.Clear();
            m_ScrapeBody = null;
            m_ScrapeGain = 0f;
            if (m_Scrape != null && m_Scrape.IsPlaying) m_Scrape.Stop(0f);
            m_Scrape = null;
        }

        void Rescan()
        {
            Cleanup();
            LevelInfo info = LevelInfo.Find();
            if (info != null && info.LevelId == "Level_C5_Monument")
            {
                m_TimeChimes.Enqueue(true, "NightBell", 1, 44100, () => ChimeData(110f, 2.4f, .82f, true));
                m_TimeChimes.Enqueue(false, "DayReturnChime", 1, 44100, () => ChimeData(293.66f, 1.4f, .42f, false));
            }
            m_IsMonument = info != null && (info.LevelId == "Level_C5_Monument" || info.LevelId == "Level_C4_School");

            foreach (MovableBody body in MovableBody.All)
            {
                if (body == null) continue;
                body.PushStarted += OnPushStarted;
                body.PushStopped += OnPushStopped;
                body.Landed += OnBodyLanded;
                m_Bodies.Add(body);
            }
            foreach (PressurePlate plate in FindObjectsByType<PressurePlate>(FindObjectsSortMode.None))
            {
                plate.Changed += OnPlateChanged;
                m_Plates.Add(plate);
            }
            if (m_IsMonument)
            {
                foreach (LightSensor sensor in FindObjectsByType<LightSensor>(FindObjectsSortMode.None))
                {
                    if (sensor == null) continue;
                    sensor.ActiveChanged += OnSensorChanged;
                    m_Sensors.Add(sensor);
                }
            }
        }

        void Unsubscribe(MovableBody body)
        {
            body.PushStarted -= OnPushStarted;
            body.PushStopped -= OnPushStopped;
            body.Landed -= OnBodyLanded;
        }

        void OnPushStarted(MovableBody body)
        {
            // Contract §3 "once when a push starts": the body's push events can end and restart every few frames
            // during one held push (363 contacts in one autoplay before this). The contact plays only when the box
            // had been unpushed and at rest for BoxContactRearmSeconds; otherwise this is the same push and the
            // scrape loop is the audible feedback.
            bool rested = !m_LastActive.TryGetValue(body, out float active)
                          || NullSpace.Core.GameClock.UnscaledTime - active >= BoxContactRearmSeconds;
            m_LastActive[body] = NullSpace.Core.GameClock.UnscaledTime;
            if (rested)
            {
                SoundPlayer.PlayAt(SoundId.BoxContact, body.transform.position, 0.7f,
                    Random.Range(0.94f, 1.06f), AudioBusId.Sfx, () => m_ContactClip != null ? m_ContactClip : m_ContactClip = SynthesizeContact());
            }
            m_ScrapeBody = body;
        }

        void OnPushStopped(MovableBody body)
        {
            if (m_ScrapeBody == body) m_ScrapeBody = null;
            m_LastActive[body] = NullSpace.Core.GameClock.UnscaledTime;
        }

        void OnBodyLanded(MovableBody body)
        {
            if (body.LastLandingSpeed < BoxLandMinSpeed) return;
            float strength = Mathf.InverseLerp(BoxLandMinSpeed, 12f, body.LastLandingSpeed);
            SoundPlayer.PlayAt(SoundId.BoxLand, body.transform.position, Mathf.Lerp(0.5f, 1f, strength),
                Random.Range(0.95f, 1.05f), AudioBusId.Sfx, () => m_LandClip != null ? m_LandClip
                    : m_LandClip = SynthTones.Knock("BoxLand_Synth", 0.35f, 58f, 0.11f, 900f, 0.03f, 0.45f, 3301));
        }

        void OnPlateChanged(PressurePlate plate, bool pressed)
        {
            SoundPlayer.PlayAt(pressed ? SoundId.PlatePress : SoundId.PlateRelease, plate.transform.position, 0.75f,
                Random.Range(0.96f, 1.04f), AudioBusId.Sfx, pressed
                    ? () => m_PressClip != null ? m_PressClip
                        : m_PressClip = SynthTones.Knock("PlatePress_Synth", 0.16f, 180f, 0.04f, 2400f, 0.012f, 0.5f, 3302)
                    : () => m_ReleaseClip != null ? m_ReleaseClip
                        : m_ReleaseClip = SynthTones.Knock("PlateRelease_Synth", 0.14f, 240f, 0.03f, 3000f, 0.01f, 0.5f, 3303));
        }

        void Update()
        {
            m_TimeChimes.PumpOne();
            // Debounce bookkeeping: a box that is being pushed or still moving (sliding, falling) is "active".
            foreach (MovableBody b in m_Bodies)
            {
                if (b == null) continue;
                Vector3 position = b.transform.position;
                bool moved = m_LastPosition.TryGetValue(b, out Vector3 last) && (position - last).sqrMagnitude > 1e-8f;
                m_LastPosition[b] = position;
                if (b.IsBeingPushed || moved) m_LastActive[b] = NullSpace.Core.GameClock.UnscaledTime;
            }

            // Scrape loop follows the pushed box; gain is the push speed fraction (kept 2D: a pushed box is always
            // right in front of the player, and the loop sources live on the SoundPlayer object).
            // Paused (timeScale 0): the box cannot move and may never get its PushStopped, so fade the scrape out
            // with the same unscaled easing; reading the real push resumes with the game.
            MovableBody body = m_ScrapeBody;
            if (body == null || !body.IsBeingPushed || GamePause.IsPaused || Time.timeScale <= 0f) body = null;
            float target = body != null
                ? Mathf.Clamp01(body.PushSpeed / MovableBodyMath.PushSpeed) * ScrapeMaxGain
                : 0f;
            m_ScrapeGain = Mathf.MoveTowards(m_ScrapeGain, target, ScrapeEasePerSecond * NullSpace.Core.GameClock.UnscaledDeltaTime);
            if (m_ScrapeGain > 0.01f)
            {
                if (m_Scrape == null || !m_Scrape.IsPlaying)
                    m_Scrape = SoundPlayer.PlayLoop(SoundId.BoxScrape, AudioBusId.Sfx, 1f, () => m_ScrapeClip);
                m_Scrape?.SetGain(m_ScrapeGain);
            }
            else
            {
                // Below audibility with nothing pushing: the loop takes over the last 0.12 s fade-out on its own, so
                // the easing state ends at exactly 0 (not a residual crumb that would restart nothing anyway).
                if (target <= 0f) m_ScrapeGain = 0f;
                if (m_Scrape != null && m_Scrape.IsPlaying) m_Scrape.Stop(0.12f); // letting go fades the scrape out
            }
        }

        // --- Synthesis -----------------------------------------------------------------------------------------

        /// <summary>Light knock for the synth fallback of a box being engaged: short filtered noise tap.</summary>
        static AudioClip SynthesizeContact()
        {
            const float seconds = 0.09f;
            int count = Mathf.CeilToInt(seconds * 44100);
            var data = new float[count];
            var random = new System.Random(5511);
            float low = 0f, peak = 0f;
            float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * 900f / 44100);
            for (int i = 0; i < count; i++)
            {
                float t = i / 44100f;
                low += alpha * ((float)(random.NextDouble() * 2.0 - 1.0) - low);
                data[i] = low * Mathf.Exp(-t / 0.018f);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            float normalize = peak > 0f ? 0.7f / peak : 1f;
            for (int i = 0; i < count; i++) data[i] *= normalize;
            var clip = AudioClip.Create("BoxContact", count, 1, 44100, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Band-passed noise loop (no clip exists for the scrape; contract §2). 4 s, crossfaded tail.</summary>
        static AudioClip SynthesizeScrape()
        {
            const int rate = 44100;
            const float seconds = 4f;
            const int crossfade = rate / 2;
            int count = Mathf.CeilToInt(seconds * rate) + crossfade; // trimmed back to 4 s below
            var data = new float[count];
            var random = new System.Random(8821);
            float band = 0f, low = 0f;
            float lowAlpha = 1f - Mathf.Exp(-2f * Mathf.PI * 1400f / rate);
            float highAlpha = 1f - Mathf.Exp(-2f * Mathf.PI * 300f / rate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                low += highAlpha * (white - low);            // high-pass-ish body
                band += lowAlpha * (low - band);             // band-pass around ~300–1400 Hz
                float grain = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 0.5f * t + 0.9f); // loop-periodic grit
                data[i] = band * grain * 3f;
            }
            data = SynthLoop.Trim(data, crossfade);
            count = data.Length;
            float peak = 0f;
            for (int i = 0; i < count; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float normalize = peak > 0f ? 0.8f / peak : 1f;
            for (int i = 0; i < count; i++) data[i] *= normalize;
            var clip = AudioClip.Create("BoxScrape", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void OnSensorChanged(IPowerSource source, bool active)
        {
            if (!(source is LightSensor sensor) || sensor.LastChangeImmediate || !active) return;
            // Sensor stars already play StarChime via NightDirector.StarLit; wing-lock / beam sensors play a light resonance.
            if (sensor.Id == "Sensor_E1_Moon") return;
            SoundPlayer.PlayAt(SoundId.MonumentStar, sensor.WorldCenter, 0.36f, 0.88f, AudioBusId.Sfx);
        }

        void OnStarLit(string _, int count, int __)
        {
            AudioSource src = EnsureNightCueSource();
            if (src == null) return;
            int idx = Mathf.Clamp(count - 1, 0, m_StarChimeClips.Length - 1);
            if (m_StarChimeClips[idx] == null)
            {
                float[] notes = { 523.25f, 587.33f, 659.25f, 783.99f, 880.0f };
                m_StarChimeClips[idx] = SynthesizeChime($"StarChime_{idx + 1}", notes[idx], 1.75f, 0.48f, warmBell: false);
            }
            src.PlayOneShot(m_StarChimeClips[idx], 0.52f);
            SoundPlayer.Play2D(SoundId.MonumentStar, 0.24f, 0.90f + idx * 0.04f, AudioBusId.Sfx);
        }

        void OnNightFell()
        {
            AudioSource src = EnsureNightCueSource();
            if (src == null) return;
            var bell = m_TimeChimes.GetOrBuild(true, "NightBell", 1, 44100, () => ChimeData(110f, 2.4f, .82f, true));
            src.PlayOneShot(bell, 0.45f);
            SoundPlayer.Play2D(SoundId.MonumentBell, 0.34f, 0.74f, AudioBusId.Sfx);
        }

        void OnReturnedToDay()
        {
            AudioSource src = EnsureNightCueSource();
            if (src == null) return;
            var chime = m_TimeChimes.GetOrBuild(false, "DayReturnChime", 1, 44100, () => ChimeData(293.66f, 1.4f, .42f, false));
            src.PlayOneShot(chime, 0.36f);
            SoundPlayer.LogPlay(SoundId.MonumentStar, "day_return_synth", AudioBusId.Sfx);
        }

        void OnNightRefused(int _, int __) =>
            SoundPlayer.Play2D(SoundId.MonumentStone, 0.45f, 0.65f, AudioBusId.Sfx);

        void OnNightLocksAllLit()
        {
            SoundPlayer.Play2D(SoundId.MonumentLatch, 0.42f, 0.95f, AudioBusId.Sfx);
            SoundPlayer.Play2D(SoundId.MonumentBell, 0.28f, 1.05f, AudioBusId.Sfx);
        }

        // Review v2 §2-10: a footprint trail broke (stepped off the snow / too long): a dull knock with the HUD line.
        void OnTrailBroken(string _, FootprintBreak __) =>
            SoundPlayer.Play2D(SoundId.Reject, 0.5f, 0.8f, AudioBusId.Sfx);

        void OnEclipseFlashed() =>
            SoundPlayer.Play2D(SoundId.MonumentStar, 0.22f, 0.76f, AudioBusId.Sfx);

        AudioSource EnsureNightCueSource()
        {
            if (m_NightCueSource != null) return m_NightCueSource;
            var go = new GameObject("NightCues");
            go.transform.SetParent(transform, false);
            m_NightCueSource = go.AddComponent<AudioSource>();
            m_NightCueSource.spatialBlend = 0f;
            m_NightCueSource.playOnAwake = false;
            AudioBus.Register(m_NightCueSource, AudioBusId.Sfx, 1f);
            return m_NightCueSource;
        }

        static AudioClip SynthesizeChime(string name, float fundamentalHz, float seconds, float decay, bool warmBell)
        {
            const int rate = 44100;
            var data = ChimeData(fundamentalHz, seconds, decay, warmBell);
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float[] ChimeData(float fundamentalHz, float seconds, float decay, bool warmBell)
        {
            const int rate = 44100;
            int count = Mathf.CeilToInt(seconds * rate);
            var data = new float[count];
            var rng = new System.Random(warmBell ? 9101 : 9102);
            float peak = 0f, strike = 0f;
            float strikeAlpha = 1f - Mathf.Exp(-2f * Mathf.PI * 1600f / rate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Clamp01(t / (warmBell ? 0.016f : 0.008f)) * Mathf.Exp(-t / decay);
                // Slight dual-partial beating + bell inharmonic partials (2.76x, 5.4x) for bronze astronomical instrument warmth
                float f1 = 0.65f * Mathf.Sin(2f * Mathf.PI * fundamentalHz * t)
                         + 0.35f * Mathf.Sin(2f * Mathf.PI * (fundamentalHz + 0.65f) * t);
                float f2 = (warmBell ? 0.50f : 0.32f) * Mathf.Sin(2f * Mathf.PI * (fundamentalHz * 2f) * t) * Mathf.Exp(-t / (decay * 0.68f));
                float f3 = (warmBell ? 0.28f : 0.20f) * Mathf.Sin(2f * Mathf.PI * (fundamentalHz * (warmBell ? 2.756f : 2.76f)) * t) * Mathf.Exp(-t / (decay * 0.42f));
                float f4 = (warmBell ? 0.12f : 0.10f) * Mathf.Sin(2f * Mathf.PI * (fundamentalHz * 5.4f) * t) * Mathf.Exp(-t / (decay * 0.18f));
                strike += strikeAlpha * (((float)rng.NextDouble() * 2f - 1f) - strike);
                float tap = 0.12f * strike * Mathf.Exp(-t / 0.014f);
                data[i] = env * (f1 + f2 + f3 + f4) + tap;
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            float norm = peak > 0f ? 0.78f / peak : 1f;
            for (int i = 0; i < count; i++) data[i] *= norm;
            return data;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;
    }
}
