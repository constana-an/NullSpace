using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter outro (global front, 2026-11-18). When the last level of a chapter is solved (a chapter end without an
    /// ending goal: the chapter-complete screen follows), the camera leaves the player's eye instead of fading to black:
    /// it rises straight up looking down at the player, out through the ceiling, and swings out to a high three-quarter
    /// view of the whole level — every room floating in the void (the school from above in chapter 4) — then keeps
    /// circling slowly under the chapter-complete band. Letterbox bars (<c>ChapterOutroView</c>) frame the move.
    /// <see cref="PuzzleDirector"/> starts it from <c>BeginComplete</c> and enters Complete after
    /// <see cref="MoveSeconds"/> with no black fade. The level's 06-style ending goal (<see cref="EndingDirector"/>)
    /// and "reduced motion" keep the old behaviour (fade to black). Runtime only: added by the PuzzleDirector, no
    /// scene data. A level with its own <see cref="StagedOutroShot"/> (chapter 5) plays that instead, with the same
    /// timing, letterbox and hand-back; every other level keeps the overview.
    /// </summary>
    [DefaultExecutionOrder(200)] // after PlayerCamera / PlayerViewMotion: the pose written here is the final one each frame
    public sealed class ChapterOutroDirector : MonoBehaviour
    {
        /// <summary>The move from the eye to the overview; the chapter-complete screen appears when it ends.</summary>
        public const float MoveSeconds = 4.5f;
        /// <summary>The first part: straight up, looking down at the player.</summary>
        public const float RiseSeconds = 1.3f;
        public const float RiseHeight = 7f;
        /// <summary>The overview: elevation, lens, slow orbit and the extra yaw from the player's heading.</summary>
        public const float Elevation = 32f, FinalFieldOfView = 38f, OrbitDegreesPerSecond = 3.5f, YawOffset = 30f;
        /// <summary>Overview distance = bounds radius / sin(FOV/2) × this.</summary>
        public const float Framing = 0.82f;

        Camera m_Camera;
        Transform m_CameraParent;
        Vector3 m_LocalPosition;
        Quaternion m_LocalRotation;
        float m_FarClip, m_StartFieldOfView;
        Vector3 m_Start, m_Feet, m_Focus, m_Heading;
        public const string ExitCutawayLevel = "Level_C3_F3_Origami";
        const float CutawayRiseHeight = 22f;
        bool m_CutawayArc;
        /// <summary>The Origami exit roof is held open (tests).</summary>
        public bool ExitCutawayOpen => m_Cutaway != null;
        /// <summary>The pull-back rises to <see cref="CutawayRiseHeight"/> instead of the standard height (tests).</summary>
        public bool HighArc => m_CutawayArc;
        Renderer m_CutawayShell;
        Material m_Cutaway, m_CutawayStock;
        void StartExitCutaway()
        {
            // V26 (adopted V25 r2): the Origami pull-back opens the exit roof for 3.4 s and rises to 22 m,
            // so neither the exit roof nor the 4 m higher neighbour fills the frame.
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!=ExitCutawayLevel) return;
            foreach (var room in FindObjectsByType<RoomShell>(FindObjectsSortMode.None))
            {
                if (room.RoomId!="Room_Z" || (room.transform.position-new Vector3(36,4,10)).sqrMagnitude>.01f) continue;
                var roof=room.transform.Find("Geometry/ComicShell");
                if (roof==null) break;
                foreach (Renderer r in roof.GetComponentsInChildren<Renderer>())
                {
                    if (!r.sharedMaterial || !r.sharedMaterial.HasProperty("_ExitOpening")) continue;
                    m_CutawayShell=r;
                    m_CutawayStock=r.sharedMaterial;
                    m_Cutaway=new Material(m_CutawayStock);
                    m_Cutaway.EnableKeyword("_EXIT_CUTAWAY");
                    r.sharedMaterial=m_Cutaway;
                    Debug.Log("[OutroCutaway] open "+r.name);
                    return;
                }
            }
            Debug.LogWarning("[OutroCutaway] missing exit shell");
        }
        void StopExitCutaway()
        {
            if (m_Cutaway==null) return;
            if (m_CutawayShell && m_CutawayShell.sharedMaterial==m_Cutaway) m_CutawayShell.sharedMaterial=m_CutawayStock;
            Destroy(m_Cutaway);
            m_Cutaway=null;
            Debug.Log("[OutroCutaway] restored");
        }

        Quaternion m_StartRotation;
        float m_Radius;
        RoomVisibility m_Culling;
        bool m_CullingWasEnabled;
        AudioSource m_OutroSource;
        AsyncClipPool<bool> m_MonumentPads;
        bool m_PadPending;

        internal void PrepareMonumentPads()
        {
            if (m_MonumentPads != null) return;
            m_MonumentPads = new AsyncClipPool<bool>();
            m_MonumentPads.Enqueue(false, "MonumentOutro_Day", 2, 44100, () => MonumentPadData(false));
            m_MonumentPads.Enqueue(true, "MonumentOutro_Night", 2, 44100, () => MonumentPadData(true));
        }

        void TryStartMonumentPad()
        {
            if (!m_MonumentPads.TryGetReadyOrCompleted(m_OutroNight, out var clip, GameClock.FixedStep)) return;
            m_PadPending = false;
            m_OutroSource.clip = clip;
            m_OutroSource.time = Seconds % clip.length;
            m_OutroSource.Play();
        }
        AudioClip m_OutroClip, m_OutroChimeClip;
        AudioSource[] m_OutroVoices;
        float[] m_OutroVoiceGains;
        bool m_OutroNight, m_OutroSchool, m_OutroComic, m_OutroPaused, m_CutCuePlayed, m_OutroHasChamber, m_OutroHasComicChamber;
        bool m_OutroComicEndedLogged;
        bool m_OutroDucking;
        int m_OutroStep;
        float m_OutroGain;

        public bool IsPlaying { get; private set; }
        /// <summary>Seconds since <see cref="Begin"/>.</summary>
        public float Seconds { get; private set; }
        public bool MoveDone => IsPlaying && Seconds >= MoveSeconds;
        /// <summary>0..1 letterbox amount (the view draws it).</summary>
        public float Letterbox => IsPlaying ? Smooth(Mathf.Clamp01(Seconds / 0.7f)) : 0f;
        /// <summary>The overview's look point and the radius it frames (tests).</summary>
        public Vector3 Focus => m_Focus;
        public float Radius => m_Radius;
        public Camera OutroCamera => m_Camera;
        /// <summary>The staged shot being played; null during the generic overview.</summary>
        public StagedOutroShot Shot { get; private set; }
        /// <summary>Black over the picture: the dip around a staged shot's cut, always 0 in the generic overview.</summary>
        public float FadeAlpha => IsPlaying && Shot != null ? Shot.Fade(Seconds) : 0f;

        /// <summary>
        /// True for the last level of a chapter in the sequence, outside the 06-style ending, unless the comfort
        /// setting is reduced motion.
        /// </summary>
        public static bool ShouldPlay(string levelId, bool endingGoal)
        {
            if (endingGoal || string.IsNullOrEmpty(levelId) || !LevelSequence.Contains(levelId)) return false;
            if (Chapters.Of(levelId) == null || Chapters.NextLevelInChapter(levelId) != null) return false;
            return ComfortSettings.Rotation != RotationComfort.ReducedMotion;
        }

        /// <summary>
        /// Takes the player camera for <paramref name="shot"/> (null = the generic overview). Returns false (nothing
        /// changed) without a camera.
        /// </summary>
        public bool Begin(PlayerMotor player, StagedOutroShot shot = null)
        {
            if (IsPlaying || player == null) return false;
            var playerCamera = player.GetComponentInChildren<PlayerCamera>();
            Camera camera = playerCamera != null && playerCamera.ViewCamera != null
                ? playerCamera.ViewCamera : player.GetComponentInChildren<Camera>();
            if (camera == null) return false;
            m_Camera = camera;
            m_CameraParent = camera.transform.parent;
            m_LocalPosition = camera.transform.localPosition;
            m_LocalRotation = camera.transform.localRotation;
            m_FarClip = camera.farClipPlane;
            m_StartFieldOfView = camera.fieldOfView;
            m_Start = camera.transform.position;
            m_StartRotation = camera.transform.rotation;
            Shot = shot;
            if (shot != null)
            {
                bool schoolShot = shot.Name == "school" || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Level_C4_School";
                if (schoolShot)
                {
                    m_Culling = FindAnyObjectByType<RoomVisibility>();
                    if (m_Culling != null)
                    {
                        m_CullingWasEnabled = m_Culling.Enabled;
                        m_Culling.Enabled = false;
                    }
                    camera.farClipPlane = Mathf.Max(camera.farClipPlane, 300f);
                }
                else
                {
                    // One room, so its culling set stays on (it follows the camera); no bounds, no longer far clip.
                    m_Culling = null;
                    ShowDomeClosed(shot.RoomId);
                    if (shot.Coda != null) ShowDomeClosed(shot.Coda.RoomId);
                }
                Seconds = 0f;
                IsPlaying = true;
                if (schoolShot) StartSchoolOutroAudio();
                else StartOutroAudio(shot.IsNight);
                Debug.Log($"[ChapterOutro] Begin shot={shot.Name}");
                return true;
            }
            m_Feet = player.FeetPosition;
            StartExitCutaway();
            m_CutawayArc = m_Cutaway != null;
            m_Heading = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
            if (m_Heading.sqrMagnitude < 1e-4f) m_Heading = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            if (m_Heading.sqrMagnitude < 1e-4f) m_Heading = Vector3.forward;
            m_Heading.Normalize();
            m_Culling = FindAnyObjectByType<RoomVisibility>();
            if (m_Culling != null)
            {
                m_CullingWasEnabled = m_Culling.Enabled;
                m_Culling.Enabled = false; // the overview sees every room
            }
            LevelBounds(out m_Focus, out m_Radius);
            ChapterInfo chapter = Chapters.Of(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            int lookNumber = Chapters.LookNumberOf(chapter);
            m_Radius *= ChapterFraming(lookNumber);
            camera.farClipPlane = Mathf.Max(camera.farClipPlane, OverviewDistance(m_Radius) * 4f);
            Seconds = 0f;
            IsPlaying = true;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Level_C4_School")
                StartSchoolOutroAudio();
            else if (lookNumber == 3)
                StartComicOutroAudio();
            Debug.Log($"[ChapterOutro] Begin focus={m_Focus} radius={m_Radius:F1}");
            return true;
        }

        /// <summary>Seconds into the dome reveal that are past its whole timeline (the closed dome, stars lit).</summary>
        public const float DomeClosedSeconds = 600f;

        /// <summary>
        /// A staged shot in a hall whose dome reveal has not played (a save that skipped it) or is still playing shows
        /// the dome as it ends: closed, coffers and stars lit. Normally it has played long before the ending.
        /// </summary>
        static void ShowDomeClosed(string roomId)
        {
            foreach (BoulleeDomeReveal reveal in FindObjectsByType<BoulleeDomeReveal>(FindObjectsSortMode.None))
            {
                RoomShell room = reveal.GetComponentInParent<RoomShell>();
                if (reveal.State == BoulleeDomeReveal.Phase.Done || room == null || room.RoomId != roomId) continue;
                Debug.Log($"[ChapterOutro] {roomId}: dome reveal was {reveal.State}, shown closed for the ending");
                reveal.PreviewAt(DomeClosedSeconds);
            }
        }

        /// <summary>Gives the camera back to the player (Reset from the completion screen, scene teardown).</summary>
        public void Stop()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            StopExitCutaway();
            if (m_Camera != null)
            {
                m_Camera.transform.SetParent(m_CameraParent, false);
                m_Camera.transform.localPosition = m_LocalPosition;
                m_Camera.transform.localRotation = m_LocalRotation;
                m_Camera.farClipPlane = m_FarClip;
                m_Camera.fieldOfView = m_StartFieldOfView;
            }
            if (m_Culling != null) m_Culling.Enabled = m_CullingWasEnabled;
            StopOutroAudio();
        }

        void OnDisable() => Stop();

        void OnDestroy()
        {
            StopOutroAudio();
            m_MonumentPads?.DisposeAll();
            if (m_OutroClip != null) Destroy(m_OutroClip);
            if (m_OutroChimeClip != null) Destroy(m_OutroChimeClip);
            if (m_OutroVoices != null)
                foreach (AudioSource v in m_OutroVoices)
                    if (v != null) Destroy(v.gameObject);
        }

        void Update()
        {
            m_MonumentPads?.PumpOne();
            if (!IsPlaying) return;
            if (m_PadPending && !GamePause.IsPaused) TryStartMonumentPad();
            Seconds += Time.deltaTime;
            UpdateOutroAudio();
        }

        void LateUpdate()
        {
            if (!IsPlaying || m_Camera == null) return;
            if (Shot != null)
            {
                bool cut = Seconds >= StagedOutroShot.CutSeconds;
                Pose staged = cut ? Shot.PoseAt(Seconds) : new Pose(m_Start, m_StartRotation);
                m_Camera.transform.SetPositionAndRotation(staged.position, staged.rotation);
                m_Camera.fieldOfView = cut ? Shot.FieldOfViewAt(Seconds) : m_StartFieldOfView;
                return;
            }
            if (m_Cutaway)
            {
                float open = Mathf.SmoothStep(0f, 1f, (Seconds-(m_CutawayArc ? .16f : .55f))/.56f);
                float close = Mathf.SmoothStep(0f, 1f, (Seconds-2.42f)/.96f);
                m_Cutaway.SetFloat("_ExitOpening",5f*open*(1f-close));
                if (Seconds>=3.4f) StopExitCutaway();
            }
            Pose pose = PoseAt(m_Start, m_StartRotation, m_Feet, m_Focus, m_Radius, m_Heading, Seconds, out float fovBlend, m_CutawayArc ? CutawayRiseHeight : RiseHeight);
            m_Camera.transform.SetPositionAndRotation(pose.position, pose.rotation);
            m_Camera.fieldOfView = Mathf.Lerp(m_StartFieldOfView, FinalFieldOfView, fovBlend);
        }

        /// <summary>The level's rooms (every <see cref="RoomShell"/>'s renderers): centre and bounding radius.</summary>
        void LevelBounds(out Vector3 center, out float radius)
        {
            Bounds bounds = CalculateLevelBounds(FindObjectsByType<RoomShell>(FindObjectsSortMode.None), m_Feet);
            center = bounds.center;
            radius = Mathf.Max(6f, bounds.extents.magnitude);
        }

        internal static Bounds CalculateLevelBounds(RoomShell[] shells, Vector3 feet)
        {
            bool any = false;
            bool anyVisible = false;
            Bounds allBounds = default;
            Bounds visibleBounds = default;
            foreach (RoomShell shell in shells)
            foreach (Renderer r in shell.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                Bounds bounds = r.bounds;
                if (!any) { allBounds = bounds; any = true; }
                else allBounds.Encapsulate(bounds);

                if (!r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                if (!anyVisible) { visibleBounds = bounds; anyVisible = true; }
                else visibleBounds.Encapsulate(bounds);
            }
            if (anyVisible) return visibleBounds;
            return any ? allBounds : new Bounds(feet, Vector3.one * 8f);
        }

        /// <summary>
        /// Per-chapter pull-in on the overview distance (user 2026-11-18: chapter 3 read too far away). Chapter 3's
        /// rooms float far apart in a tall volume (F3: 8 rooms over 59 × 24 × 36 m), so the bounding sphere is mostly
        /// empty air; 0.75 keeps the whole set in frame through the orbit.
        /// </summary>
        public static float ChapterFraming(int chapterNumber) => chapterNumber == 3 ? 0.75f : 1f;

        public static float OverviewDistance(float radius) =>
            radius / Mathf.Sin(FinalFieldOfView * 0.5f * Mathf.Deg2Rad) * Framing;

        /// <summary>
        /// The outro camera at <paramref name="t"/> seconds (pure; tests and probes). Position: a quadratic Bézier from
        /// the eye, over a point <see cref="RiseHeight"/> straight above it, to the overview (which keeps orbiting the
        /// focus). Aim: from the eye's rotation down at the feet over the rise, then over to the level's centre.
        /// <paramref name="fovBlend"/> 0..1 eases the lens to <see cref="FinalFieldOfView"/>.
        /// </summary>
        public static Pose PoseAt(Vector3 start, Quaternion startRotation, Vector3 feet, Vector3 focus, float radius,
            Vector3 heading, float t, out float fovBlend, float riseHeight = RiseHeight)
        {
            float x = Mathf.Clamp01(t / MoveSeconds);
            float s = Smoother(x);
            fovBlend = s;
            float yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg + YawOffset + OrbitDegreesPerSecond * t;
            Vector3 end = focus - Quaternion.Euler(Elevation, yaw, 0f) * Vector3.forward * OverviewDistance(radius);
            Vector3 rise = start + Vector3.up * riseHeight;
            Vector3 position = (1 - s) * (1 - s) * start + 2f * (1 - s) * s * rise + s * s * end;

            Vector3 target = Vector3.Lerp(feet, focus, Smooth(Mathf.Clamp01((t - RiseSeconds * 0.6f) / (MoveSeconds - RiseSeconds))));
            Vector3 look = target - position;
            if (look.sqrMagnitude < 1e-6f) look = Vector3.down;
            look.Normalize();
            // Screen-up: world up nudged towards the heading while the camera looks (nearly) straight down over the
            // player, so the frame never spins at the vertical; the nudge fades out before the overview (no roll).
            float headingWeight = 2f * (1f - Smooth(Mathf.Clamp01((t - RiseSeconds * 1.4f) / (MoveSeconds * 0.4f))));
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up + heading * headingWeight, look);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.ProjectOnPlane(heading, look);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.ProjectOnPlane(Vector3.forward, look);
            Quaternion aim = Quaternion.LookRotation(look, up.normalized);
            float turn = Smooth(Mathf.Clamp01(t / RiseSeconds));
            return new Pose(position, Quaternion.Slerp(startRotation, aim, turn));
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);
        static float Smoother(float x) => x * x * x * (x * (x * 6f - 15f) + 10f);

        void StartSchoolOutroAudio()
        {
            m_OutroSchool = true;
            m_OutroComic = false;
            m_OutroNight = false;
            m_OutroGain = 0f;
            m_OutroPaused = false;
            m_CutCuePlayed = false;
            m_OutroStep = 0;
            m_OutroHasChamber = SoundBank.HasClips(SoundId.MonumentPianoA3) && SoundBank.HasClips(SoundId.MonumentCelloD2);
            EnsureOutroPadSource();
            EnsureOutroVoices();
            if (m_OutroClip != null) Destroy(m_OutroClip);
            m_OutroClip = SynthesizeSchoolOutroPad();
            m_OutroSource.clip = m_OutroClip;
            m_OutroSource.volume = 0f;
            m_OutroSource.Play();
            SoundPlayer.LogPlay(SoundId.AmbientDrone, "school_outro", AudioBusId.Music);
        }

        void StartComicOutroAudio()
        {
            m_OutroComic = true;
            m_OutroSchool = false;
            m_OutroNight = false;
            m_OutroGain = 0f;
            m_OutroPaused = false;
            m_CutCuePlayed = false;
            m_OutroComicEndedLogged = false;
            m_OutroStep = 0;
            m_OutroHasComicChamber = SoundBank.HasClips(SoundId.MonumentHarpD4) && SoundBank.HasClips(SoundId.ChamberGlockC6);
            EnsureOutroPadSource();
            EnsureOutroVoices();
            if (m_OutroClip != null) Destroy(m_OutroClip);
            m_OutroClip = SynthesizeComicOutroPad();
            m_OutroSource.clip = m_OutroClip;
            m_OutroSource.volume = 0f;
            m_OutroSource.Play();
            SoundPlayer.LogPlay(SoundId.AmbientDrone, "comic_outro", AudioBusId.Music);
        }

        void StartOutroAudio(bool night)
        {
            m_OutroSchool = false;
            m_OutroComic = false;
            m_OutroNight = night;
            m_OutroGain = 0f;
            m_OutroPaused = false;
            m_CutCuePlayed = false;
            m_OutroStep = 0;
            m_OutroHasChamber = SoundBank.HasClips(SoundId.MonumentPianoA3) && SoundBank.HasClips(SoundId.MonumentCelloD2);
            EnsureOutroPadSource();
            EnsureOutroVoices();
            PrepareMonumentPads();
            m_OutroSource.volume = 0f;
            m_PadPending = true;
            TryStartMonumentPad();
            SoundPlayer.LogPlay(SoundId.AmbientDrone, night ? "monument_outro_night" : "monument_outro_day", AudioBusId.Music);
        }

        void EnsureOutroPadSource()
        {
            if (m_OutroSource != null) return;
            m_OutroSource = gameObject.AddComponent<AudioSource>();
            m_OutroSource.playOnAwake = false;
            m_OutroSource.loop = true;
            m_OutroSource.spatialBlend = 0f;
            m_OutroSource.priority = 14;
        }

        void EnsureOutroVoices()
        {
            if (m_OutroVoices != null) return;
            m_OutroVoices = new AudioSource[8];
            m_OutroVoiceGains = new float[m_OutroVoices.Length];
            for (int i = 0; i < m_OutroVoices.Length; i++)
            {
                var go = new GameObject($"OutroChamberVoice_{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.priority = 70;
                m_OutroVoices[i] = src;
            }
        }

        void UpdateOutroAudio()
        {
            if (m_OutroSource == null || (Shot == null && !m_OutroSchool && !m_OutroComic)) return;
            bool paused = GamePause.IsPaused || Time.timeScale <= 0f;
            if (paused && !m_OutroPaused)
            {
                if (m_OutroSource.isPlaying) m_OutroSource.Pause();
                if (m_OutroVoices != null)
                    foreach (AudioSource v in m_OutroVoices) if (v != null && v.isPlaying) v.Pause();
                m_OutroPaused = true;
            }
            else if (!paused && m_OutroPaused)
            {
                m_OutroSource.UnPause();
                if (m_OutroVoices != null)
                    foreach (AudioSource v in m_OutroVoices) if (v != null) v.UnPause();
                m_OutroPaused = false;
            }

            float duckT = Mathf.Clamp01(Seconds / 1.5f);
            float duck = Mathf.Lerp(1f, 0.22f, duckT);
            m_OutroDucking = true;
            AudioBus.SetDuck(AudioBusId.Music, duck);
            AudioBus.SetDuck(AudioBusId.Ambient, duck);

            m_OutroGain = Mathf.Clamp01((Seconds - 0.35f) / 1.8f);
            float padMax = m_OutroHasChamber ? 0.24f : 0.40f;
            float musicSetting = OutroMusicSetting;
            m_OutroSource.volume = padMax * m_OutroGain * musicSetting;
            for (int i = 0; i < m_OutroVoices.Length; i++)
                if (m_OutroVoices[i] != null) m_OutroVoices[i].volume = m_OutroVoiceGains[i] * musicSetting;

            if (m_OutroComic)
            {
                UpdateComicOutroAudio(paused, musicSetting);
                return;
            }

            if (m_OutroSchool)
            {
                if (!m_OutroHasChamber || paused) return;
                if (m_OutroStep == 0 && Seconds >= 0.2f)
                {
                    m_OutroStep = 1;
                    PlayOutroVoice(0, SoundId.MonumentCelloD2, 87.31f / 73.42f, 0.24f, -0.10f);
                    PlayOutroVoice(1, SoundId.MonumentPianoA3, 261.63f / 220.00f, 0.24f, -0.18f);
                    PlayOutroVoice(2, SoundId.MonumentHarpA4, 349.23f / 437.50f, 0.22f, 0.16f);
                }
                else if (m_OutroStep == 1 && Seconds >= 1.25f)
                {
                    m_OutroStep = 2;
                    PlayOutroVoice(3, SoundId.MonumentPianoA4, 440.00f / 440.00f, 0.25f, -0.12f);
                }
                else if (m_OutroStep == 2 && Seconds >= 2.25f)
                {
                    m_OutroStep = 3;
                    PlayOutroVoice(4, SoundId.MonumentHarpA4, 523.25f / 437.50f, 0.24f, 0.22f);
                }
                else if (m_OutroStep == 3 && Seconds >= 3.35f)
                {
                    m_OutroStep = 4;
                    PlayOutroVoice(5, SoundId.MonumentTubularBell, 349.23f / 392.00f, 0.18f, 0f);
                    PlayOutroVoice(6, SoundId.MonumentPianoA4, 659.25f / 440.00f, 0.22f, 0.08f);
                }
                return;
            }

            if (!m_CutCuePlayed && Seconds >= StagedOutroShot.CutSeconds)
            {
                m_CutCuePlayed = true;
                if (!m_OutroHasChamber)
                {
                    if (m_OutroNight) SoundPlayer.Play2D(SoundId.MonumentStar, 0.28f, 0.86f, AudioBusId.Music);
                    else SoundPlayer.Play2D(SoundId.MonumentBell, 0.22f, 0.82f, AudioBusId.Music);
                }
            }

            if (!m_OutroHasChamber || paused) return;

            if (m_OutroStep == 0 && Seconds >= StagedOutroShot.CutSeconds)
            {
                m_OutroStep = 1;
                if (m_OutroNight)
                {
                    PlayOutroVoice(0, SoundId.MonumentCelloD2, 55.00f / 73.42f, 0.32f, -0.10f);
                    PlayOutroVoice(1, SoundId.MonumentOrganFs3, 164.81f / 185.00f, 0.18f, 0.10f);
                    PlayOutroVoice(2, SoundId.MonumentBowedCymbal, 0.94f, 0.14f, 0f);
                    PlayOutroVoice(3, SoundId.MonumentPianoA3, 1f, 0.28f, -0.22f);
                }
                else
                {
                    PlayOutroVoice(0, SoundId.MonumentCelloD2, 1f, 0.32f, -0.10f);
                    PlayOutroVoice(1, SoundId.MonumentOrganFs3, 1f, 0.18f, 0.10f);
                    PlayOutroVoice(2, SoundId.MonumentTubularBell, 293.66f / 392.00f, 0.20f, 0f);
                    PlayOutroVoice(3, SoundId.MonumentPianoA3, 293.66f / 220.00f, 0.28f, -0.20f);
                }
            }
            else if (m_OutroStep == 1 && Seconds >= 1.95f)
            {
                m_OutroStep = 2;
                float ratio = m_OutroNight ? 329.63f / 440.00f : 1f; // E4 night vs A3 day
                PlayOutroVoice(4, m_OutroNight ? SoundId.MonumentPianoA4 : SoundId.MonumentPianoA3, ratio, 0.27f, 0.24f);
            }
            else if (m_OutroStep == 2 && Seconds >= 3.20f)
            {
                m_OutroStep = 3;
                float hz = m_OutroNight ? 493.88f : 329.63f; // B4 night vs E4 day
                PlayOutroVoice(5, SoundId.MonumentHarpA4, hz / 437.50f, 0.25f, -0.28f);
            }
            else if (m_OutroStep == 3 && Seconds >= 4.45f)
            {
                m_OutroStep = 4;
                float hz = m_OutroNight ? 554.37f : 369.99f; // C#5 night vs F#4 day
                PlayOutroVoice(6, SoundId.MonumentPianoA4, hz / 440.00f, 0.28f, 0.16f);
            }
            else if (m_OutroStep == 4 && Seconds >= 5.85f)
            {
                m_OutroStep = 5;
                float hz = m_OutroNight ? 440.00f : 440.00f;
                PlayOutroVoice(4, SoundId.MonumentHarpA4, hz / 437.50f, 0.26f, -0.14f);
            }
            else if (m_OutroStep == 5 && Seconds >= 7.30f)
            {
                m_OutroStep = 6;
                float hz = m_OutroNight ? 659.25f : 587.33f; // E5 night vs D5 day
                PlayOutroVoice(5, SoundId.MonumentHarpA4, hz / 437.50f, 0.26f, 0.22f);
            }
            else if (m_OutroStep == 6 && Seconds >= 8.75f)
            {
                m_OutroStep = 7;
                float hz = m_OutroNight ? 440.00f : 369.99f;
                PlayOutroVoice(7, SoundId.MonumentTubularBell, hz / 392.00f, 0.22f, 0f);
                PlayOutroVoice(3, SoundId.MonumentPianoA4, m_OutroNight ? 1f : 440.00f / 440.00f, 0.25f, 0f);
            }
        }

        static float OutroMusicSetting => GameSettings.MasterVolume * GameSettings.MusicVolume;

        void PlayOutroVoice(int slot, SoundId id, float pitch, float volume, float pan)
        {
            if (m_OutroVoices == null || slot < 0 || slot >= m_OutroVoices.Length) return;
            AudioSource src = m_OutroVoices[slot];
            AudioClip clip = SoundBank.Pick(id);
            if (src == null || clip == null) return;
            src.Stop();
            src.clip = clip;
            src.pitch = Mathf.Clamp(pitch, 0.55f, 1.85f);
            src.panStereo = Mathf.Clamp(pan, -0.6f, 0.6f);
            m_OutroVoiceGains[slot] = volume;
            src.volume = volume * OutroMusicSetting;
            src.Play();
        }

        void UpdateComicOutroAudio(bool paused, float musicSetting)
        {
            // 8.5 s Chapter 3 outro cadence in C Lydian / Pentatonic (Glock, Harp, Flute, soft Organ) rising
            // as the camera leaves the eye (t = 0.05 s) and resolving on C tonic when the chapter-complete band enters (4.5 s).
            const float ComicOutroEndSeconds = 8.5f;
            float fadeIn = Mathf.Clamp01((Seconds - 0.05f) / 1.35f);
            float fadeOut = Seconds > 5.8f ? Mathf.Clamp01((ComicOutroEndSeconds - Seconds) / (ComicOutroEndSeconds - 5.8f)) : 1f;
            float padMax = m_OutroHasComicChamber ? 0.22f : 0.36f;
            m_OutroSource.volume = padMax * fadeIn * fadeOut * musicSetting;
            if (Seconds >= ComicOutroEndSeconds)
            {
                if (m_OutroSource.isPlaying) m_OutroSource.Stop();
                if (!m_OutroComicEndedLogged)
                {
                    m_OutroComicEndedLogged = true;
                    SoundPlayer.LogPlay(SoundId.ChamberGlockC6, "comic_outro_end", AudioBusId.Music);
                }
            }
            if (paused) return;

            if (!m_OutroHasComicChamber)
            {
                if (m_OutroStep == 0 && Seconds >= 0.05f)
                {
                    m_OutroStep = 1;
                    if (m_OutroChimeClip == null) m_OutroChimeClip = SynthesizeComicOutroChime();
                    AudioSource s = m_OutroVoices[0];
                    s.Stop();
                    s.clip = m_OutroChimeClip;
                    s.pitch = 1f;
                    s.panStereo = 0f;
                    m_OutroVoiceGains[0] = 0.24f;
                    s.volume = 0.24f * musicSetting;
                    s.Play();
                    SoundPlayer.LogPlay(SoundId.ChamberGlockC6, "comic_outro_synth", AudioBusId.Music);
                }
                return;
            }

            if (m_OutroStep == 0 && Seconds >= 0.05f)
            {
                m_OutroStep = 1;
                PlayOutroVoice(0, SoundId.MonumentOrganC3, 1f, 0.08f, -0.08f);
                PlayOutroVoice(1, SoundId.MonumentHarpD4, 261.63f / 291.50f, 0.23f, -0.22f); // C4
                PlayOutroVoice(2, SoundId.MonumentHarpA4, 392.00f / 437.50f, 0.22f, 0.16f);  // G4
                SoundPlayer.LogPlay(SoundId.MonumentHarpD4, "comic_outro_start", AudioBusId.Music);
            }
            else if (m_OutroStep == 1 && Seconds >= 1.15f)
            {
                m_OutroStep = 2;
                PlayOutroVoice(3, SoundId.ChamberFluteE5, 1f, 0.145f, 0.10f);                 // E5
                PlayOutroVoice(4, SoundId.MonumentHarpD4, 293.66f / 291.50f, 0.23f, -0.18f); // D4
            }
            else if (m_OutroStep == 2 && Seconds >= 2.30f)
            {
                m_OutroStep = 3;
                PlayOutroVoice(5, SoundId.ChamberGlockG5, 1f, 0.16f, 0.22f);                  // G5
                PlayOutroVoice(1, SoundId.MonumentHarpA4, 440.00f / 437.50f, 0.23f, -0.14f); // A4
            }
            else if (m_OutroStep == 3 && Seconds >= 3.45f)
            {
                m_OutroStep = 4;
                PlayOutroVoice(6, SoundId.ChamberFluteA4, 587.33f / 440.00f, 0.14f, -0.12f); // D5
                PlayOutroVoice(2, SoundId.MonumentHarpD4, 329.63f / 291.50f, 0.22f, 0.20f);  // E4
            }
            else if (m_OutroStep == 4 && Seconds >= MoveSeconds)
            {
                m_OutroStep = 5;
                PlayOutroVoice(4, SoundId.MonumentHarpD4, 261.63f / 291.50f, 0.24f, -0.20f); // C4 tonic
                PlayOutroVoice(7, SoundId.ChamberGlockC6, 1f, 0.165f, 0.12f);                 // C6
                PlayOutroVoice(3, SoundId.ChamberFluteA4, 523.25f / 440.00f, 0.14f, 0f);     // C5
            }
        }

        void StopOutroAudio()
        {
            m_PadPending = false;
            m_OutroSchool = false;
            m_OutroComic = false;
            if (m_OutroSource != null) m_OutroSource.Stop();
            if (m_OutroVoices != null)
                foreach (AudioSource v in m_OutroVoices) if (v != null) v.Stop();
            m_OutroPaused = false;
            if (m_OutroDucking)
            {
                m_OutroDucking = false;
                AudioBus.SetDuck(AudioBusId.Music, 1f);
                AudioBus.SetDuck(AudioBusId.Ambient, 1f);
            }
        }

        /// <summary>Seamless 8 s stereo F-major pad for the chapter 4 school outro.</summary>
        static AudioClip SynthesizeSchoolOutroPad()
        {
            const int rate = 44100;
            const int channels = 2;
            const float loopSeconds = 8f;
            const int crossfadeFrames = rate / 2;
            int frames = Mathf.CeilToInt(loopSeconds * rate) + crossfadeFrames;
            var raw = new float[frames * channels];
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)rate;
                float swell = 0.78f + 0.14f * Mathf.Sin(2f * Mathf.PI * 0.125f * t) + 0.08f * Mathf.Sin(2f * Mathf.PI * 0.25f * t + 0.6f);
                float l = 0.45f * Mathf.Sin(2f * Mathf.PI * 87.31f * t) + 0.28f * Mathf.Sin(2f * Mathf.PI * 130.81f * t)
                        + 0.16f * Mathf.Sin(2f * Mathf.PI * 220.00f * t) + 0.10f * Mathf.Sin(2f * Mathf.PI * 261.63f * t);
                float r = 0.45f * Mathf.Sin(2f * Mathf.PI * 87.31f * t + 0.12f) + 0.28f * Mathf.Sin(2f * Mathf.PI * 130.94f * t)
                        + 0.16f * Mathf.Sin(2f * Mathf.PI * 219.88f * t) + 0.10f * Mathf.Sin(2f * Mathf.PI * 261.63f * t + 0.3f);
                raw[i * 2] = swell * l;
                raw[i * 2 + 1] = swell * r;
            }
            float[] data = SynthLoop.Trim(raw, crossfadeFrames * channels);
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float norm = peak > 0f ? 0.74f / peak : 1f;
            for (int i = 0; i < data.Length; i++) data[i] *= norm;
            var clip = AudioClip.Create("SchoolOutro_Pad", data.Length / channels, channels, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Seamless 8 s stereo C-Lydian / pentatonic pad for chapter 3's overview outro.</summary>
        static AudioClip SynthesizeComicOutroPad()
        {
            const int rate = 44100;
            const int channels = 2;
            const float loopSeconds = 8f;
            const int crossfadeFrames = rate / 2;
            int frames = Mathf.CeilToInt(loopSeconds * rate) + crossfadeFrames;
            var raw = new float[frames * channels];
            const float df = 0.125f; // 1 cycle per 8 s
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)rate;
                float swell = 0.76f + 0.16f * Mathf.Sin(2f * Mathf.PI * 0.125f * t) + 0.08f * Mathf.Sin(2f * Mathf.PI * 0.25f * t + 0.8f);
                float l = 0.44f * OutroEnsemble(130.81f, df, t, 0f) + 0.28f * OutroEnsemble(196.00f, df, t, 0.3f)
                        + 0.18f * OutroEnsemble(293.66f, df, t, 0.9f) + 0.10f * OutroEnsemble(329.63f, df, t, 1.5f);
                float r = 0.44f * OutroEnsemble(130.81f, df, t, 0.2f) + 0.28f * OutroEnsemble(196.00f + df, df, t, 0.7f)
                        + 0.18f * OutroEnsemble(293.66f - df, df, t, 1.2f) + 0.10f * OutroEnsemble(329.63f + df, df, t, 2.0f);
                raw[i * 2] = swell * l;
                raw[i * 2 + 1] = swell * r;
            }
            float[] data = SynthLoop.Trim(raw, crossfadeFrames * channels);
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float norm = peak > 0f ? 0.74f / peak : 1f;
            for (int i = 0; i < data.Length; i++) data[i] *= norm;
            var clip = AudioClip.Create("ComicOutro_Pad", data.Length / channels, channels, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip SynthesizeComicOutroChime()
        {
            const int rate = 44100;
            const int channels = 2;
            const float dur = 7.8f;
            float[] notes = { 261.63f, 392.00f, 659.25f, 783.99f, 587.33f, 523.25f };
            float[] times = { 0.05f, 0.55f, 1.15f, 2.30f, 3.45f, 4.50f };
            int frames = Mathf.CeilToInt(dur * rate);
            var data = new float[frames * channels];
            for (int n = 0; n < notes.Length; n++)
            {
                int start = Mathf.RoundToInt(times[n] * rate);
                float pan = Mathf.Lerp(-0.22f, 0.22f, n / (float)(notes.Length - 1));
                float gL = Mathf.Cos((pan + 1f) * Mathf.PI * 0.25f);
                float gR = Mathf.Sin((pan + 1f) * Mathf.PI * 0.25f);
                for (int i = start; i < frames; i++)
                {
                    float lt = (i - start) / (float)rate;
                    float env = Mathf.Clamp01(lt / 0.015f) * Mathf.Exp(-lt / 1.25f) * Mathf.Clamp01((dur - i / (float)rate) / 0.5f);
                    float s = (0.72f * Mathf.Sin(2f * Mathf.PI * notes[n] * lt) + 0.26f * Mathf.Sin(2f * Mathf.PI * notes[n] * 2f * lt)) * env;
                    data[i * 2] += s * gL;
                    data[i * 2 + 1] += s * gR;
                }
            }
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float norm = peak > 0f ? 0.74f / peak : 1f;
            for (int i = 0; i < data.Length; i++) data[i] *= norm;
            var clip = AudioClip.Create("ComicOutro_Chime", frames, channels, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Non-melodic seamless 8 s stereo harmonic pad for Ch5 staged outro: aligned with <see cref="MonumentMusicDirector"/>'s
        /// D-day / A-night tonal centres so completion chimes flow directly into the monument outro.
        /// </summary>
        static float[] MonumentPadData(bool night)
        {
            const int rate = 44100;
            const int channels = 2;
            const float loopSeconds = 8f;
            const int crossfadeFrames = rate / 2;
            int totalFrames = Mathf.CeilToInt(loopSeconds * rate) + crossfadeFrames;
            var raw = new float[totalFrames * channels];
            var rng = new System.Random(night ? 7711 : 7701);
            float brownL = 0f, brownR = 0f, airL = 0f, airR = 0f;
            // Whole cycles per 8 s for zero-seam stereo looping; Day = D Lydian / fifth, Night = A celestial fifth
            float detune = 1f / loopSeconds;
            float f1 = night ? 55.00f : 73.375f;
            float f2 = night ? 82.50f : 110.00f;
            float f3 = night ? 165.00f : 146.75f;
            float f4 = night ? 277.125f : 185.00f;
            float f5 = night ? 330.00f : 293.50f;
            float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * (night ? 520f : 420f) / rate);
            for (int i = 0; i < totalFrames; i++)
            {
                float t = i / (float)rate;
                float b1 = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 0.125f * t);
                float b2 = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 0.25f * t + 1.4f);
                float sub = 0.42f * OutroEnsemble(f1, detune, t, 0f) + 0.06f * Mathf.Sin(2f * Mathf.PI * (2f * f1) * t);
                float fifthL = 0.28f * b1 * OutroEnsemble(f2, detune, t, 0.3f);
                float fifthR = 0.28f * b2 * OutroEnsemble(f2 + detune, detune, t, 0.9f);
                float octL = 0.20f * b2 * OutroEnsemble(f3 - detune, detune, t, 1.1f);
                float octR = 0.20f * b1 * OutroEnsemble(f3, detune, t, 1.8f);
                float colorL = 0.14f * b1 * OutroEnsemble(f4, detune, t, 2.0f);
                float colorR = 0.14f * b2 * OutroEnsemble(f4 + detune, detune, t, 0.7f);
                float shimmer = (night ? 0.11f : 0.08f) * b2 * Mathf.Sin(2f * Mathf.PI * f5 * t);

                brownL += 0.02f * (((float)rng.NextDouble() * 2f - 1f) - brownL);
                brownR += 0.02f * (((float)rng.NextDouble() * 2f - 1f) - brownR);
                airL += alpha * (brownL - airL);
                airR += alpha * (brownR - airR);

                raw[i * 2] = sub + fifthL + octL + colorL + shimmer + airL * 1.6f;
                raw[i * 2 + 1] = sub + fifthR + octR + colorR + shimmer + airR * 1.6f;
            }
            float[] data = SynthLoop.Trim(raw, crossfadeFrames * channels);
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float norm = peak > 0f ? 0.78f / peak : 1f;
            for (int i = 0; i < data.Length; i++) data[i] *= norm;
            return data;
        }

        static float OutroEnsemble(float f, float detune, float t, float phase) =>
            0.56f * Mathf.Sin(2f * Mathf.PI * f * t + phase)
            + 0.22f * Mathf.Sin(2f * Mathf.PI * (f - detune) * t + phase + 0.7f)
            + 0.22f * Mathf.Sin(2f * Mathf.PI * (f + detune) * t + phase + 1.3f)
            + 0.10f * Mathf.Sin(2f * Mathf.PI * (2f * f) * t + phase);
    }
}
